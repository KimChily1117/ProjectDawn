#nullable disable
using System;
using System.Collections.Generic;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-11-30 (user via coordinator: "몬스터 본체 포즈를 sim으로"): the body pose every monster shows, decided from simulation state only,
    //  so judgements can read the original [DAMAGE BOX] of the monster's current ANI frame (RaidMonsterDamageBoxes.Generated.cs).
    //
    //  API (allocation-free, no LINQ; safe to call for every target on every tick):
    //   sim.MonsterBodyFrame(target, out clip, out frame)      -> the clip and its frame index (box rows: RaidDamageBoxes.MonsterBox)
    //   sim.MonsterBodyPose(target, out MonsterPose pose)      -> + world position, height px, mirror sign, draw scale
    //   target: -1 = the boss of the current fight (Nabel stages, Anima, Eldir / Prototype, the dragons; Bakal -> false, see below),
    //           -1000 - NabelObjective.Id = an objective (CorridorMob of every raid, ProtoTcTower) -- the same encoding as the gate targets.
    //   false = no proven pose (unmapped monster / action, hidden, between bodies): the caller must not invent one.
    //  Frame timing: the ANI's own [DELAY]s (Clip.StartMs), [LOOP] wraps, a one-shot holds its last frame, and an in-ANI
    //   [LOOP START]/[LOOP END] N section (MonsterInnerLoops) plays N + 1 times -- computed arithmetically, nothing is expanded.
    //  Every choice below copies the client renderer named next to it (the client and this code read the same sim fields); where the
    //   client used a client-only clock it was moved here (MonsterPoseState, NabelObjective.BodyTick) and the client now reads it.
    public struct MonsterPose
    {
        public int ClipHandle;                 // MonsterPoseClips handle (-1 = none)
        public RaidDamageBoxes.Clip Clip;      // the original body ANI
        public int Frame;                      // frame index into Clip (file order)
        public float ClipMs;                   // ms into the ANI's own timeline (inner loops counted, before [LOOP] wrap)
        public int Flip;                       // +1 drawn as authored, -1 mirrored: a box x maps to Flip * x around Position
        public Vector2 Position;               // world feet position (sim units)
        public float HeightPx;                 // map px above the feet (Nabel float height, Eldir hook lift, Prototype / Anima z offset, mob launch)
        public float Scale;                    // the client's draw scale of the body art (1 = source px)
        public bool Assumed;                   // the pose kind has no proven original action (fallback poses); boxes are the stay ANI's
    }

    // Original body ANIs addressed by small integer handles (resolved once); timing incl. in-ANI repeat sections.
    public static class MonsterPoseClips
    {
        static RaidDamageBoxes.Clip[] clips = new RaidDamageBoxes.Clip[64];
        static int count;
        static int[] secA = new int[64], secB = new int[64], secN = new int[64], secEnd = new int[64], secLen = new int[64];
        static long[] total = new long[64];
        static Dictionary<string, RaidDamageBoxes.Clip> all;
        static Dictionary<string, int> handles;
        static readonly object gate = new object();
        public static int Count => count;

        // "anima1/1phase/stay/stay" -> handle of "monster/anima1/1phase/stay/stay"; -1 when the generated table has no such clip
        public static int Id(string shortId)
        {
            lock (gate)
            {
                if (all == null)
                {
                    all = new Dictionary<string, RaidDamageBoxes.Clip>(StringComparer.Ordinal);

                    foreach (var c in RaidDamageBoxes.MonsterClips)
                    {
                        all[c.Id] = c;
                    }

                    handles = new Dictionary<string, int>(StringComparer.Ordinal);
                }

                string id = "monster/" + shortId;
                int h;

                if (handles.TryGetValue(id, out h))
                {
                    return h;
                }

                RaidDamageBoxes.Clip clip;

                if (!all.TryGetValue(id, out clip))
                {
                    return -1;
                }

                if (count == clips.Length)
                {
                    int n = count * 2;
                    Array.Resize(ref clips, n);
                    Array.Resize(ref secA, n);
                    Array.Resize(ref secB, n);
                    Array.Resize(ref secN, n);
                    Array.Resize(ref secEnd, n);
                    Array.Resize(ref secLen, n);
                    Array.Resize(ref total, n);
                }

                h = count++;
                clips[h] = clip;
                secA[h] = -1;
                total[h] = clip.TotalMs;

                foreach (var s in RaidDamageBoxes.MonsterInnerLoops)
                {
                    if (s.Clip != clip.Id || s.A < 0 || s.B < s.A || s.B >= clip.Frames || s.N <= 0)
                    {
                        continue;
                    }

                    int end = s.B + 1 < clip.Frames ? clip.StartMs[s.B + 1] : clip.TotalMs, len = end - clip.StartMs[s.A];

                    if (len <= 0)
                    {
                        continue;
                    }

                    secA[h] = s.A;
                    secB[h] = s.B;
                    secN[h] = s.N;
                    secEnd[h] = end;
                    secLen[h] = len;
                    total[h] = clip.TotalMs + (long)s.N * len;
                    break; // one section per clip in the table
                }

                handles[id] = h;
                return h;
            }
        }

        public static RaidDamageBoxes.Clip Clip(int h) => h >= 0 && h < count ? clips[h] : null;

        public static bool Loop(int h) => h >= 0 && h < count && clips[h].Loop;

        // the whole timeline length in ms with the repeat section played N + 1 times
        public static long TotalMs(int h) => h >= 0 && h < count ? total[h] : 0;

        public static bool HasSection(int h) => h >= 0 && h < count && secA[h] >= 0;

        // the frame shown `ms` into the clip; loop: wrap (the ANI's [LOOP]), otherwise hold the last frame
        public static int FrameAt(int h, double ms, bool loop)
        {
            if (h < 0 || h >= count)
            {
                return -1;
            }

            var c = clips[h];
            var st = c.StartMs;

            if (st.Length == 0)
            {
                return -1;
            }

            long tot = total[h];

            if (ms < 0 || double.IsNaN(ms))
            {
                ms = 0;
            }

            if (loop && tot > 0)
            {
                ms %= tot;
            }
            else if (ms >= tot)
            {
                return st.Length - 1;
            }

            int a = secA[h];

            if (a < 0)
            {
                return Search(st, ms);
            }

            int endB = secEnd[h];

            if (ms < endB)
            {
                return Search(st, ms);
            }

            double m2 = ms - endB, rep = (double)secN[h] * secLen[h];

            if (m2 < rep)
            {
                return Search(st, st[a] + m2 % secLen[h]);
            }

            return Search(st, endB + (m2 - rep));
        }

        static int Search(int[] st, double ms)
        {
            int lo = 0, hi = st.Length - 1;

            while (lo < hi)
            {
                int mid = (lo + hi + 1) >> 1;

                if (st[mid] <= ms)
                {
                    lo = mid;
                }
                else
                {
                    hi = mid - 1;
                }
            }

            return lo;
        }

        // sum of the first n frames' DELAYs (an action's [FRAME] trigger time)
        public static int MsBeforeFrame(int h, int n)
        {
            var c = Clip(h);

            if (c == null || n <= 0)
            {
                return 0;
            }

            return n < c.Frames ? c.StartMs[n] : c.TotalMs;
        }
    }

    public static partial class RaidDamageBoxes
    {
        // the box rows of a monster pose frame: MonsterBox(pose, i) for i < pose.Clip.BoxCount(pose.Frame)
        public static Box MonsterBox(in MonsterPose pose, int index) => Get(
            new Result { Clip = pose.Clip, Frame = pose.Frame, Count = pose.Clip.BoxCount(pose.Frame) },
            index);
    }

    public sealed partial class NabelObjective
    {
        // 2026-11-30 monster pose: the Nabel mob's attack-clip clock (its last swing start; -1 none) -- was the client's mobSwingTick (snapshot v80)
        public int BodyTick = -1;
    }

    // handles of every clip a resolver can pick (resolved once at first use)
    public static partial class MonsterPoseTables
    {
        static int I(string s) => MonsterPoseClips.Id(s);

        static int[] A(params string[] s)
        {
            var r = new int[s.Length];

            for (int i = 0; i < s.Length; i++)
            {
                r[i] = s[i] == null ? -1 : I(s[i]);
            }

            return r;
        }
        // ---- stay ANIs (fallback idle; Assumed for the non-idle fallback poses)
        public static readonly int Anima1Stay = I("anima1/1phase/stay/stay"),
            Anima2Stay = I("anima2/2phase/stay/stay"),
            EldirStay = I("eldir/stay/stay"),
         ProtoStay = I("prototype/stay/stay"),
            Nabel1Stay = I("nabel1/common/stay"),
            Nabel2Stay = I("nabel2/stay"),
            Nabel2Move = I("nabel2/move");
        // ---- Nabel phase 1 (RaidDemoApp.NabelP1Body.cs; np1_<id> -> BASE ANI matched by name + every frame DELAY, 112 of 115 art clips;
        //      etc_31 / etc_82 have no body clip in the generated table)
        public static readonly int Nabel1Neutralize = I("nabel1/common/neutralize");
        public static readonly int[] Nabel1Attack = new int[40], Nabel1Etc = new int[90];
        // ---- Nabel phase 2 (RaidDemoApp.NabelFire.cs NfBodyClip, ImportNabelFireArt.py BODY)
        public static readonly int[] Nabel2Body = A("nabel2/fire_normal_0/fire_normal_0", "nabel2/fire_normal_1/fire_normal_1", "nabel2/fire_normal_2/fire_normal_2",
         "nabel2/fire_normal_3/fire_normal_3", "nabel2/fire_middle_0/fire_middle_0", "nabel2/fire_clear/fire_clear", "nabel2/fire_p_change/fire_p_change",
         "nabel2/main_groggy/firegroggy", "nabel2/parryingus/parryingussuccess", "nabel2/clearstart/clearstart", "nabel2/clearstart/clearend");
        public static readonly int[] Nabel2Main2 = A(
            "nabel2/fire_main_2/fire_main_2_0/fire0nabelbody_13",
            "nabel2/fire_main_2/fire_main_2_1/fire0nabelbody_13",
            "nabel2/fire_main_2/fire_main_2_2/fire0nabelbody_13");
        // ---- Anima phase 1 (RaidDemoApp.AnimaFirst.cs DrawAnimaSourceBoss, AnimaBody.cs; Research/boss-motion-20261113/anima-body-provenance.json)
        const string A1 = "anima1/1phase/attack/";
        public static readonly int TrackerIntro = I(A1 + "attack_6/rescue_pattern_1"),
            TrackerCast = I(A1 + "attack_6/rescue_pattern_2"),
            SplitTimeout = I(A1 + "attack_8/attack_8_2"),
         SplitBefore = I(A1 + "attack_8/groogy"),
            SplitPrep = I(A1 + "attack_8/attack_8_0"),
            SplitMain = I(A1 + "attack_8/attack_8_1"),
         PathBuild = I(A1 + "attack_12/attack_12_1"),
            PathTransition = I(A1 + "attack_12/attack_12_2"),
            PathTravel = I(A1 + "attack_12/attack_12_3"),
            PathFinal = I(A1 + "attack_12/attack_12_4"),
         Groggy0 = I("anima1/1phase/custom/groggy/groogy_0"),
            Groggy1 = I("anima1/1phase/custom/groggy/groogy_1"),
            Anima1Neutralize = I("anima1/1phase/neutralize/neutralize");
        // AbChains (RaidDemoApp.AnimaBody.cs): tag, clips, step starts (s), total (s), facing mode
        public static readonly string[] ChainTags ={RaidSimulation.AnimaWlClock,RaidSimulation.AnimaFtClock,RaidSimulation.AnimaBcClock,RaidSimulation.AnimaCsClock,RaidSimulation.AnimaOcClock,
   RaidSimulation.AnimaClClock,RaidSimulation.AnimaDsClock,RaidSimulation.AnimaA10Clock,RaidSimulation.AnimaA9Clock,RaidSimulation.AnimaA11Clock};
        public static readonly int[][] ChainClips ={A(A1+"attack_4/width_laser_00"),A(A1+"attack_7/front_throw_0"),A(
            A1+"attack_1/big_cube_1",
            A1+"attack_1/big_cube_2",
            A1+"attack_1/big_cube_3"),
   A(
       A1+"attack_0/attack_0_0",
       A1+"attack_0/attack_0_1",
       A1+"attack_0/attack_0_2"),A(A1+"attack_5/out_corn_1",A1+"attack_5/out_corn_2",A1+"attack_5/out_corn_3"),
   A(A1+"attack_3/cube_laser_1",A1+"attack_3/cube_laser_1"),A(
       A1+"attack_2/diagonal_spear_1",
       A1+"attack_2/diagonal_spear_2",
       A1+"attack_2/diagonal_spear_3"),
   A(A1+"attack_10/attack_10_0"),A(
       A1+"attack_9/attack_9_0",
       A1+"attack_9/attack_9_1",
       A1+"attack_9/attack_9_2"),A(A1+"attack_11/attack_11_0",A1+"attack_11/attack_11_1")};
        public static readonly float[][] ChainStarts ={new[]{0f},new[]{0f},new[]{0f,2.6f,7.03f},new[]{0f,5.38f,9.79f},new[]
        {
            0f,
            RaidSimulation.AnimaOutCornAct,
            RaidSimulation.AnimaOutCornAct*2
        },
   new[]{0f,RaidSimulation.AnimaCubeLaserAct},new[]{0f,RaidSimulation.AnimaDiagonalAct2,RaidSimulation.AnimaDiagonalAct3},new[]{0f},
   new[]{0f,RaidSimulation.AnimaAttack9Act1,RaidSimulation.AnimaAttack9Act2},new[]{0f,RaidSimulation.AnimaA11Act1}};
        public static readonly float[] ChainTotal ={RaidSimulation.AnimaWidthLaserSeconds,RaidSimulation.AnimaFrontThrowSeconds,RaidSimulation.AnimaBigCubeSeconds,RaidSimulation.AnimaCubeSpearSeconds,
   RaidSimulation.AnimaOutCornSeconds,RaidSimulation.AnimaCubeLaserSeconds,RaidSimulation.AnimaDiagonalSpearSeconds,RaidSimulation.AnimaAttack10Seconds,RaidSimulation.AnimaAttack9Seconds,RaidSimulation.AnimaA11Seconds};
        public static readonly int[] ChainFacing = { 0, 0, 0, 3, 0, 1, 2, 0, 0, 4 };
        // ---- Anima phase 2 (RaidDemoApp.Anima2Low.cs A2BodyId; Artifacts/anima2-low-a-20261119/stages.json)
        const string A2 = "anima2/2phase/";
        public static readonly int[] Anima2Low = A(
            A2 + "incoming/incoming",
            A2 + "custom/custom_00/custom_00",
            A2 + "custom/groggy/groogy_0",
            A2 + "custom/groggy/groogy_1",
            A2 + "attack/attack_8/kick"); // codes 1..5
        public static readonly int[] Anima2High = A(A2 + "attack/attack_0/attack_0_0", A2 + "attack/attack_0/attack_0_1", A2 + "attack/attack_0/attack_0_2", A2 + "attack/attack_1/attack_1_0",
         A2 + "attack/attack_1/attack_1_1", A2 + "attack/attack_2/attack_2_0", A2 + "attack/attack_2/attack_2_1"); // codes 100..106
                                                                                                                   // ---- Eldir phase 1 (RaidDemoApp.Eldir*.cs; Artifacts/eldir-*-20261114/stages.json)
        public static readonly int ENormalCast = I("eldir/normal_casting/normal_casting_0"),
            EHookStart = I("eldir/hook_air/hook_air_start"),
            EHookMove = I("eldir/hook_air/hook_air_move"),
         EHookEnd = I("eldir/hook_air/hook_air_end"),
            EAir0 = I("eldir/attack_scanner_air/air_scanner_0"),
            EAir1 = I("eldir/attack_scanner_air/air_scanner_1"),
            EAir2 = I("eldir/attack_scanner_air/air_scanner_2"),
         EScanH = I("eldir/attack_scanner_h/attack_scanner_0"),
            EScanV = I("eldir/attack_scanner_v/upattack_scanner_0"),
            EExtra = I("eldir/normal_casting/extra_casting"),
         EExtraEnd = I("eldir/normal_casting/extra_casting_end"),
            EScanLoop = I("eldir/scan_survival/scan_survival_loop"),
            EGroggy = I("eldir/groggy/groggy"),
         ESgCast0 = I("eldir/supergun_casting/supergun_casting_0"),
            ESgCast2 = I("eldir/supergun_casting/supergun_casting_2"),
            ESgAim = I("eldir/supergun_casting/supergun_aim"),
         ESgShot = I("eldir/supergun_casting/supergun_shot"),
            ESgReload = I("eldir/supergun_casting/supergun_reload");
        // ---- The Prototype (Eldir stage phase 2; RaidDemoApp.Proto*.cs body id tables; Artifacts/proto-*/stages.json)
        const string P = "prototype/";
        static readonly string On = P + "attack_onoff/attack_on", Off = P + "attack_onoff/attack_off";
        public static readonly int[] ProtoNs = A(On, P + "normal_slash/normal_slash_0_00", P + "normal_slash/normal_slash_0_01", P + "normal_slash/normal_slash_0_02_nonparry", P + "normal_slash/normal_slash_0_02_parry", Off,
         On, P + "normal_slash/normal_slash_1_00", P + "normal_slash/normal_slash_1_01", P + "normal_slash/normal_slash_1_02_nonparry", P + "normal_slash/normal_slash_1_02_parry", Off,
         On, P + "normal_slash/normal_slash_2_00", P + "normal_slash/normal_slash_2_01", P + "normal_slash/normal_slash_2_02_nonparry", P + "normal_slash/normal_slash_2_02_parry", Off);
        public static readonly int[] ProtoDa = A(
            On,
            P + "dash_attack/dash_attack_0",
            P + "dash_attack/dash_attack_1",
            P + "dash_attack/dash_attack_2",
            P + "dash_attack/dash_attack_parry",
            Off,
            P + "dash_attack/dash_attack_3");
        public static readonly int[] ProtoSp = A(
            On,
            P + "spinning/spinning_0",
            P + "spinning/spinning_1",
            P + "spinning/spinning_2",
            P + "spinning/spinning_parry",
            Off,
            P + "spinning/spinning_3");
        public static readonly int[] ProtoCf = A(
            On,
            P + "crackfield/crackfield_0",
            P + "crackfield/crackfield_1",
            P + "crackfield/crackfield_2",
            null,
            Off);
        public static readonly int[] ProtoDd = A(
            On,
            P + "drill_drop/dril_drop_0",
            P + "drill_drop/dril_drop_1",
            P + "drill_drop/dril_drop_2",
            P + "drill_drop/dril_drop_parry",
            Off);
        public static readonly int[] ProtoLs = A(
            On,
            P + "full_circuit/full_circuit_0",
            P + "full_circuit/full_circuit_1",
            P + "full_circuit/full_circuit_3",
            null,
            Off);
        public static readonly int[] ProtoIs = A(
            On,
            P + "slash/slash_start",
            P + "slash/slash_loop",
            P + "slash/slash_end",
            P + "slash/infslash_parry",
            Off);
        public static readonly int[] ProtoOl = A(On, P + "overload/overload_0", P + "overload/overload_1", P + "overload/overload_2", P + "overload/overload_parry", Off, P + "overload/overload_loop",
         P + "overload/overload_2_0", P + "overload/overload_2_1", P + "overload/overload_2_2", P + "overload/overload_2_4");
        const string Sd = P + "sworddance_hard/";
        public static readonly int[] ProtoSd = A(On, Sd + "sowrddance_0_00", Sd + "sowrddance_1_00", Sd + "sowrddance_1_01", Sd + "sowrddance_1_01_parry", Off, Sd + "sowrddance_2_00", Sd + "sowrddance_2_01",
         Sd + "sowrddance_2_01_parry", Sd + "sowrddance_3_00", Sd + "sowrddance_3_01", Sd + "sowrddance_3_01_parry", Sd + "sowrddance_4_00", Sd + "sowrddance_4_01_parry", Sd + "sowrddance_5", Sd + "sowrddance_groggy");
        // Frenzy a = 1..7 (a 3 = frenzy_loop.ani: the client draws nothing, the action's own ANI is still the body)
        public static readonly int[] ProtoFz = A(null, P + "frenzy/frenzy_start_0", P + "frenzy/effect/frenzystart_body", P + "frenzy/frenzy_loop", P + "frenzy/frenzy_last_0_00", Off,
         P + "frenzy/effect/end/frenzyendcast_body", P + "frenzy/effect/end/frenzyendlast_body");
        const string Tc = P + "tower_attack/";
        public static readonly int[] ProtoTc = A(On, Tc + "towerattack_0", Tc + "towerattack_1", Tc + "towerattack_2", Tc + "towerattack_2_loop", Off, Tc + "towerattack_2_0", Tc + "towerattack_2_1", Tc + "towerattack_2_2",
         Tc + "towerattack_3_0", Tc + "towerattack_3_1", Tc + "towerattack_3_2", Tc + "towerattack_4", Tc + "towerattack_4_parry", Tc + "towerattack_5_fail", Tc + "towerattack_5_fail_0", Tc + "towerattack_5_fail_1",
         Tc + "towerattack_5_success", P + "map_out/map_out");
        // the Prototype's towers by NabelObjective.State (RaidDemoApp.ProtoTowerCalling.cs PtcTowerBody: the base layer = the tower body)
        const string T = "prototype_tower/";
        public static readonly int[] Tower = A(T + "incomming/incomming_core", T + "stay", T + "attack/towerstart_tower", T + "attack/towerloop_tower", T + "attack/towerend_tower", T + "attack_1/towerstart_tower",
         T + "attack_1/towerloop_tower", T + "attack_1/towerend_tower", T + "stay", T + "destroy/attack_destroy", T + "end/incomming_core");
        // ---- dragons (RaidDemoApp.BakalSkasa.cs base actions; ImportBakalSkasa.py BODY, ImportBakalDragons.py BODIES)
        public static readonly int[] Skasa = A(
            "skasa/stay",
            "skasa/incoming/incoming_body",
            "skasa/attack_00_normalattack/attack00_body",
            "skasa/attack_01_tailattack/attack01_body",
            "skasa/turn",
            "skasa/neutralize",
            "skasa/last");
        public static readonly int[] Hismar = A("hismar/stay/stay", "hismar/incomming/incomming", "hismar/swingtail/swingtailready", "hismar/chomping/chompingfirst", "hismar/rotate/rotate", "hismar/groggy/groggy", "hismar/last/last",
         "hismar/swingtail/swingtail", "hismar/swingtail/swingtailreadysecond");
        public static readonly int[] Spirazzi = A(
            "spirazzi/00_raid/stay",
            "spirazzi/00_raid/incomming",
            "spirazzi/00_raid/normal_att_0",
            "spirazzi/00_raid/normal_att_2",
            "spirazzi/00_raid/rotate",
            "spirazzi/00_raid/groggy_loop",
            "spirazzi/00_raid/last_1phase");
        // ---- corridor / road mobs: idle, walk, hit, down, attack (ImportCorridorMobArt.py SRC; Bakal road mobs: their stay / move / damage / down / attack_0 ANIs)
        public static readonly int[] Seeker = A("seeker/stay", "seeker/run", "seeker/damage1", "seeker/down", "seeker/attack"),
            SeekerB = A(
            "seeker_b/stay",
            "seeker_b/run",
            "seeker_b/damage1",
            "seeker_b/down",
            "seeker_b/attack"),
         Bot = A("bot/stay", "bot/move", "bot/damage0", "bot/last", "bot/attack_1"),
            Nightmare = A(
             "nightmare/stay",
             "nightmare/move",
             "nightmare/damage1",
             "nightmare/last",
             "nightmare/stay"),
         DragonSoldier = A(
             "dragon_soldier/stay",
             "dragon_soldier/move",
             "dragon_soldier/damage",
             "dragon_soldier/down",
             "dragon_soldier/attack_0"),
         Drake = A("drake/stay", "drake/move", "drake/damage0", "drake/down", "drake/attack_0"),
            DrakeSoldier = A(
             "drake_soldier/stay",
             "drake_soldier/move",
             "drake_soldier/damage",
             "drake_soldier/down",
             "drake_soldier/attack_0"),
         DrakeRider = A("drake_rider/stay", "drake_rider/move", "drake_rider/damage", "drake_rider/down", "drake_rider/attack_0");
        // the attack action's damage [FRAME] (ImportCorridorMobArt.py SRC 'attack' frame): seeker 2, bot 9 -> ms before that frame
        public static readonly int SeekerHitMs = MonsterPoseClips.MsBeforeFrame(Seeker[4], 2),
            SeekerBHitMs = MonsterPoseClips.MsBeforeFrame(
            SeekerB[4],
            2),
            BotHitMs = MonsterPoseClips.MsBeforeFrame(Bot[4], 9);

        static MonsterPoseTables()
        {
            for (int i = 0; i < Nabel1Attack.Length; i++)
            {
                Nabel1Attack[i] = -1;
            }

            for (int i = 0; i < Nabel1Etc.Length; i++)
            {
                Nabel1Etc[i] = -1;
            }

            // np1_a<N> / np1_e<N> -> body ANI (verified by name and every frame DELAY against the client manifest, 2026-11-30)
            // the clip named attack_N / etc_N under nabel1/attack/ or nabel1/etc/ (unique by name; the 2026-11-30 check matched every one with
            //  a client np1_* art clip frame by frame DELAY: 112 of 115, etc_31 / etc_82 have no body clip)
            foreach (var c in RaidDamageBoxes.MonsterClips)
            {
                string id = c.Id;
                int slash = id.LastIndexOf('/');
                string name = id.Substring(slash + 1);
                int n;

                if (id.StartsWith("monster/nabel1/attack/", StringComparison.Ordinal)
                    && name.StartsWith("attack_", StringComparison.Ordinal)
                    && int.TryParse(name.Substring(7), out n)
                    && n >= 0
                    && n < Nabel1Attack.Length)
                {
                    Nabel1Attack[n] = I(id.Substring(8));
                }
                else if (id.StartsWith("monster/nabel1/etc/", StringComparison.Ordinal)
                    && name.StartsWith("etc_", StringComparison.Ordinal)
                    && int.TryParse(name.Substring(4), out n)
                    && n >= 0
                    && n < Nabel1Etc.Length)
                {
                    Nabel1Etc[n] = I(id.Substring(8));
                }
            }
        }

        public static int Nabel1Code(int code)
        {
            if (code >= RaidSimulation.P1BodyEtc && code - RaidSimulation.P1BodyEtc < Nabel1Etc.Length)
            {
                return Nabel1Etc[code - RaidSimulation.P1BodyEtc];
            }

            if (code >= RaidSimulation.P1BodyAttack && code - RaidSimulation.P1BodyAttack < Nabel1Attack.Length)
            {
                return Nabel1Attack[code - RaidSimulation.P1BodyAttack];
            }

            return -1;
        }

        // every handle of the tables (tests: all must resolve)
        public static IEnumerable<(string Name, int Handle)> Named()
        {
            foreach (var f in typeof(MonsterPoseTables).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            {
                var v = f.GetValue(null);

                if (v is int h)
                {
                    if (!f.Name.EndsWith("HitMs", StringComparison.Ordinal))
                    {
                        yield return (f.Name, h);
                    }
                }
                else if (v is int[] a)
                {
                    for (int i = 0; i < a.Length; i++)
                    {
                        yield return (f.Name + "[" + i + "]", a[i]);
                    }
                }
                else if (v is int[][] aa)
                {
                    for (int i = 0; i < aa.Length; i++)
                    {
                        for (int j = 0; j < aa[i].Length; j++)
                        {
                            yield return (f.Name + "[" + i + "][" + j + "]", aa[i][j]);
                        }
                    }
                }
            }
        }
    }

    public partial class RaidSimulation
    {
        // 2026-11-30 pose state the client kept on its own until now (checkpointed as RaidCheckpoint.MonsterPose, live display list):
        //  [0] fallback pose kind (0 idle 1 cast 2 attack 3 stagger) [1] its start tick [2] its actor (stage * 2 + phase - 1)
        //  [3] Anima phase-1 body facing (client abFacing) [4] the cube_spear facing step key  [5] the groggy end tick seen [6] that groggy is Att_2_Groogy
        public const int PoseKind = 0,
            PoseKindTick = 1,
            PoseActor = 2,
            PoseAnimaFacing = 3,
            PoseAnimaStep = 4,
            PoseGroggyUntil = 5,
            PoseGroggyAtt2 = 6,
            PoseStateLength = 8;
        public int[] MonsterPoseState = NewMonsterPoseState();

        public static int[] NewMonsterPoseState() => new[] { 0, 0, -1, -1, -1, -1, 0, 0 };
        public int BossPoseKind => MonsterPoseState[PoseKind];
        public int BossPoseStartTick => MonsterPoseState[PoseKindTick];
        public int AnimaBodyFacing => MonsterPoseState[PoseAnimaFacing];

        public int AnimaGroggyStartTick => MonsterPoseState[PoseGroggyUntil] - (MonsterPoseState[PoseGroggyAtt2] != 0
            ? AnimaAtt2GroggyTicks
            : NabelGroggyTicks);
        public bool AnimaGroggyAtt2 => MonsterPoseState[PoseGroggyAtt2] != 0;
        public const float AnimaNeutralizeSecondsPose = 3.5f,
            AnimaNeutralizeToLoopPose = 1.08f,
            AnimaNeutralizeRatePose = (1.08f + 9f) / AnimaNeutralizeSecondsPose,
         AnimaAtt2GroggyRatePose = (.6f + 4f) / (AnimaAtt2GroggyTicks / 60f);

        static float Rep(float t, float len) => t - (float)Math.Floor(t / len) * len;

        // ---------------- per-tick pose state (called after each Step) ----------------
        void UpdateMonsterPoseState()
        {
            var s = MonsterPoseState;

            if (s == null || s.Length < PoseStateLength)
            {
                MonsterPoseState = s = NewMonsterPoseState();
            }

            if (IsNabel)
            {
                // fallback pose (RaidDemoApp.Nabel.cs): restarts from its first frame when the pose or the actor changes
                int kind = Boss.StaggerTime > 0
                    ? 3
                    : Boss.AttackTime > 0 ? 2 : EnemyTelegraphing() ? 1 : 0,
                    actor = NabelStage * 2 + NabelBossPhase - 1;

                if (kind != s[PoseKind] || actor != s[PoseActor])
                {
                    s[PoseKind] = kind;
                    s[PoseActor] = actor;
                    s[PoseKindTick] = TickIndex;
                }

                if (NabelStage == 0 && NabelBossPhase == 1)
                {
                    // groggy kind, decided once per groggy (client AnimaGroggyStartTick)
                    if (NabelVulnerableUntilTick != s[PoseGroggyUntil])
                    {
                        s[PoseGroggyUntil] = NabelVulnerableUntilTick;
                        s[PoseGroggyAtt2] = 0;

                        for (int i = 0; i < Zones.Count; i++)
                        {
                            if (Zones[i].SourceAction == 9 && Zones[i].Tag == AnimaDsClock)
                            {
                                s[PoseGroggyAtt2] = 1;
                                break;
                            }
                        }
                    }

                    // body facing of the attack chains (client UpdateAnimaBodyFacing)
                    if (!(Boss.StaggerTime > 0 || NabelMechanicVulnerable) && AnimaChain(0f, out var clock, out int c))
                    {
                        float age = clock.Age;
                        int step = AnimaChainStep(c, age), mode = MonsterPoseTables.ChainFacing[c];

                        if (mode == 0)
                        {
                            if (clock.Facing != 0)
                            {
                                s[PoseAnimaFacing] = clock.Facing < 0 ? -1 : 1;
                            }
                        }
                        else if (mode == 1)
                        {
                            s[PoseAnimaFacing] = 1;
                        }
                        else if (mode == 3)
                        {
                            int key = (int)Math.Round(TickIndex - clock.Age * 60f) * 4 + step;

                            if (key != s[PoseAnimaStep])
                            {
                                s[PoseAnimaStep] = key;
                                float best = -1, bx = Boss.Position.x;

                                for (int i = 0; i < Players.Count; i++)
                                {
                                    var p = Players[i];

                                    if (p.Hp <= 0 || p.Departed)
                                    {
                                        continue;
                                    }

                                    float dx = p.Position.x - Boss.Position.x, dy = p.Position.y - Boss.Position.y, d = dx * dx + dy * dy;

                                    if (d > best)
                                    {
                                        best = d;
                                        s[PoseAnimaFacing] = p.Position.x < bx ? -1 : 1;
                                    }
                                }
                            }
                        }
                        else if (mode == 4 && age >= 2.07f)
                        {
                            PlayerState held = null;

                            for (int i = 0; i < Players.Count; i++)
                            {
                                if (Players[i].Id == clock.TargetId)
                                {
                                    held = Players[i];
                                }
                            }

                            if (held != null)
                            {
                                int side = AnimaLowPx(held.Position).x > AnimaA11CentreX ? -1 : 1;
                                s[PoseAnimaFacing] = age < 2.94f ? side : -side;
                            }
                        }
                    }
                }
            }
            else
            {
                UpdateBakalPose(s); // 2026-11-30 Bakal body (RaidSimulation.BakalBody.cs; reuses the Nabel-only slots)
            }

            // the Nabel mobs' attack clip outlives the swing state (client mobSwingTick)
            for (int i = 0; i < NabelObjectives.Count; i++)
            {
                var o = NabelObjectives[i];

                if (o.Kind != NabelObjectiveKind.CorridorMob)
                {
                    continue;
                }

                if (!o.Active || !IsNabel)
                {
                    o.BodyTick = -1;
                    continue;
                }

                bool swing = o.State == 1, thrown = o.State == MobAir || o.State == MobLying, hit = o.State == 2;

                if (swing)
                {
                    o.BodyTick = o.StateStartTick;
                }
                else if (hit || thrown)
                {
                    o.BodyTick = -1;
                }

                if (!swing
                    && o.BodyTick >= 0
                    && (MobWalking(o, NabelCorridorMobReach) || !MobAttackRunning(o, (TickIndex - o.BodyTick) * FixedStep)))
                {
                    o.BodyTick = -1;
                }
            }
        }

        bool EnemyTelegraphing()
        {
            for (int i = 0; i < Zones.Count; i++)
            {
                var z = Zones[i];

                if (!z.FromPlayer && z.Age >= 0 && z.Age < z.Telegraph)
                {
                    return true;
                }
            }

            return false;
        }

        // ---------------- API ----------------
        public bool MonsterBodyFrame(int target, out RaidDamageBoxes.Clip clip, out int frameIndex)
        {
            if (MonsterBodyPose(target, 0f, out var p))
            {
                clip = p.Clip;
                frameIndex = p.Frame;
                return true;
            }

            clip = null;
            frameIndex = -1;
            return false;
        }

        public bool MonsterBodyPose(int target, out MonsterPose pose) => MonsterBodyPose(target, 0f, out pose);

        // aheadSeconds: a presentation lead (the client's render extrapolation, at most one tick); judgements pass 0
        public bool MonsterBodyPose(int target, float aheadSeconds, out MonsterPose pose)
        {
            pose = default;
            pose.ClipHandle = -1;
            pose.Flip = 1;
            pose.Scale = 1f;
            bool ok = false;
            float ms = 0;
            bool loop = false;

            if (target == -1)
            {
                pose.Position = Boss.Position;
                ok = BossBody(aheadSeconds, ref pose, ref ms, ref loop);
            }
            else if (target <= -1000)
            {
                int id = -1000 - target;

                for (int i = 0; i < NabelObjectives.Count; i++)
                {
                    var o = NabelObjectives[i];

                    if (o.Id != id)
                    {
                        continue;
                    }

                    if (o.Active)
                    {
                        pose.Position = o.Position;
                        ok = ObjectiveBody(o, aheadSeconds, ref pose, ref ms, ref loop);
                    }

                    break;
                }
            }

            if (!ok || pose.ClipHandle < 0)
            {
                pose.ClipHandle = -1;
                return false;
            }

            pose.Clip = MonsterPoseClips.Clip(pose.ClipHandle);
            pose.ClipMs = ms;
            pose.Frame = MonsterPoseClips.FrameAt(pose.ClipHandle, ms, loop);
            return pose.Clip != null && pose.Frame >= 0;
        }

        static bool Use(ref MonsterPose p, ref float ms, ref bool loop, int h, float seconds)
        {
            if (h < 0)
            {
                return false;
            }

            p.ClipHandle = h;
            ms = seconds * 1000f;
            loop = MonsterPoseClips.Loop(h);
            return true;
        }

        static bool UseLoop(ref MonsterPose p, ref float ms, ref bool loop, int h, float seconds, bool forceLoop)
        {
            if (!Use(ref p, ref ms, ref loop, h, seconds))
            {
                return false;
            }

            loop = forceLoop;
            return true;
        }

        AttackZone ClockZone(string tag)
        {
            for (int i = 0; i < Zones.Count; i++)
            {
                if (Zones[i].Tag == tag)
                {
                    return Zones[i];
                }
            }

            return null;
        }

        bool BossBody(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            if (IsNabel)
            {
                if (NabelCorridor)
                {
                    return false;
                }

                if (NabelStage == 0 && NabelBossPhase == 1)
                {
                    if (AnimaMechanicBody(ahead, ref p, ref ms, ref loop))
                    {
                        return true;
                    }

                    if (Boss.StaggerTime > 0)
                    {
                        return AnimaNeutralizeBody(ahead, ref p, ref ms, ref loop);
                    }

                    if (AnimaAttackBody(ahead, ref p, ref ms, ref loop))
                    {
                        return true;
                    }

                    return NabelFallbackBody(ahead, ref p, ref ms, ref loop);
                }

                if (NabelStage == 0 && NabelBossPhase == 2 && !NabelPhaseTransitionActive)
                {
                    if (Anima2Body(ahead, ref p, ref ms, ref loop))
                    {
                        return true;
                    }

                    return NabelFallbackBody(ahead, ref p, ref ms, ref loop);
                }

                if (NabelStage == 1 && NabelBossPhase == 1)
                {
                    if (EldirBody(ahead, ref p, ref ms, ref loop))
                    {
                        return true;
                    }

                    return NabelFallbackBody(ahead, ref p, ref ms, ref loop);
                }

                if (NabelStage == 1 && NabelBossPhase == 2)
                {
                    if (ProtoBody(ahead, ref p, ref ms, ref loop))
                    {
                        return true;
                    }

                    return NabelFallbackBody(ahead, ref p, ref ms, ref loop);
                }

                if (NabelStage == 2 && NabelBossPhase == 2)
                {
                    return NabelFireBody(ahead, ref p, ref ms, ref loop);
                }

                if (NabelPhase1Active)
                {
                    return NabelP1Body(ahead, ref p, ref ms, ref loop);
                }

                return false;
            }

            if (InDragonBossRoom)
            {
                return DragonBody(ahead, ref p, ref ms, ref loop);
            }

            if (IsTraining || IsErgon)
            {
                return false; // 수련의 방: the sandbag is hit through its 2D box (RaidSimulation.Training.cs); 2026-12-11 Ergon: no pose table yet, the Stay.ani box in 2D
            }

            return BakalBody(ahead, ref p, ref ms, ref loop); // 2026-11-30 Bakal 1 / 2: original actions (RaidSimulation.BakalBody.cs)
        }

        // RaidDemoApp.Nabel.cs fallback (no dedicated body): idle = the monster's stay ANI; cast / attack / stagger show hand-picked frame
        //  ranges (PackNabelExpansion.py) without an original action -> the stay ANI, marked Assumed
        bool NabelFallbackBody(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            int h = NabelStage == 0
                ? (NabelBossPhase == 1 ? MonsterPoseTables.Anima1Stay : MonsterPoseTables.Anima2Stay)
                : NabelStage == 1 ? (NabelBossPhase == 1 ? MonsterPoseTables.EldirStay : MonsterPoseTables.ProtoStay) : -1;

            if (h < 0)
            {
                return false;
            }

            p.Scale = 1.05f;
            p.Flip = NabelStage == 0 && NabelBossPhase == 1 ? (AnimaBodyFacing < 0 ? -1 : 1) : -1;
            p.Assumed = Boss.StaggerTime > 0
                || Boss.AttackTime > 0
                || EnemyTelegraphing(); // the pose kind now (BossPoseKind is the one the clock started with)
            return UseLoop(ref p, ref ms, ref loop, h, Math.Max(0, (TickIndex - BossPoseStartTick) * FixedStep + ahead), true);
        }

        // ---- Nabel phase 1 (RaidDemoApp.NabelP1Body.cs)
        bool NabelP1Body(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            if (NabelP1Wx != null && NabelP1Wx.Length > SmHidden && NabelP1Wx[SmHidden] != 0)
            {
                return false; // 혹한의 회랑: the body is gone
            }

            if (NabelP1IncomingShown())
            {
                return false; // the incoming stack replaces the body (etc_91 composed art, no single body ANI)
            }

            p.Flip = NabelBossFacing < 0 ? -1 : 1;
            p.HeightPx = NabelBossZ;

            if (Boss.StaggerTime > 0)
            {
                return UseLoop(ref p, ref ms, ref loop, MonsterPoseTables.Nabel1Neutralize, Elapsed + ahead, true);
            }

            int clip = NabelBodyClip;
            float ageMs = (TickIndex - NabelBodyClipTick) * 1000f / 60f + ahead * 1000f;

            if (clip == P1BodyGroggy && NabelVulnerableUntilTick > TickIndex + ahead * 60f)
            {
                float left = (NabelVulnerableUntilTick - TickIndex) * 1000f / 60f - ahead * 1000f;

                if (ageMs < 1700f)
                {
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.Nabel1Etc[59], ageMs / 1000f);
                }

                if (left > 2960f)
                {
                    return UseLoop(ref p, ref ms, ref loop, MonsterPoseTables.Nabel1Etc[60], (ageMs - 1700f) / 1000f, true);
                }

                return Use(ref p, ref ms, ref loop, MonsterPoseTables.Nabel1Etc[61], (2960f - left) / 1000f);
            }

            int h = MonsterPoseTables.Nabel1Code(clip);

            if (h >= 0 && ageMs >= 0)
            {
                float t = NabelP1BodyAgeMs(clip, ageMs);

                if (MonsterPoseClips.Loop(h) || t < MonsterPoseClips.TotalMs(h))
                {
                    return Use(ref p, ref ms, ref loop, h, t / 1000f);
                }
            }

            return UseLoop(ref p, ref ms, ref loop, MonsterPoseTables.Nabel1Stay, Elapsed + ahead, true);
        }

        bool NabelP1IncomingShown()
        {
            float a = NabelP1IncomingAge(TickIndex);
            return a >= 0 && a - NabelP1IncomingCutSeconds < NabelP1IncomingBodySeconds;
        }

        // ---- Nabel phase 2 (RaidDemoApp.NabelFire.cs DrawNabelFireBody)
        bool NabelFireBody(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            p.HeightPx = NabelBossZ;

            if (NabelM2Active && NabelM2[1] <= 2)
            { // RaidDemoApp.NabelFireMain2.cs: Fire_Main_2_0 / _1 / _2 body (the client draws the act's composed stack)
                float ph = (TickIndex - NabelM2[2]) * FixedStep + ahead;
                p.Flip = NabelBossFacing < 0 ? -1 : 1;

                if (NabelM2[1] == 0)
                {
                    if (ph >= 1.2f)
                    {
                        return Use(ref p, ref ms, ref loop, MonsterPoseTables.Nabel2Main2[0], ph - 1.2f);
                    }
                }
                else
                {
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.Nabel2Main2[NabelM2[1]], ph);
                }
            }

            if (NabelM0Hidden)
            {
                return false;              // Fire_Main_0: the boss is gone while its clone acts
            }

            p.Flip = NabelArenaActive ? (NabelBossFacing < 0 ? -1 : 1) : NearestPlayerSide();
            float age = (TickIndex - NabelBodyClipTick) * 1000f / 60f + ahead * 1000f;
            int b = NabelBodyClip;

            if (b >= 0 && b < MonsterPoseTables.Nabel2Body.Length)
            {
                int h = MonsterPoseTables.Nabel2Body[b];

                if (h >= 0 && age >= 0 && (MonsterPoseClips.Loop(h) || age < MonsterPoseClips.TotalMs(h)))
                {
                    return Use(ref p, ref ms, ref loop, h, age / 1000f);
                }
            }

            bool moving = TickIndex < BossMoveUntil;
            return UseLoop(
                ref p,
                ref ms,
                ref loop,
                moving ? MonsterPoseTables.Nabel2Move : MonsterPoseTables.Nabel2Stay,
                Elapsed + ahead,
                true);
        }

        // client NabelFacing(): the nearest living, present player (first in list order on a tie); -1 without one
        int NearestPlayerSide()
        {
            PlayerState best = null;
            float bd = float.MaxValue;

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp <= 0 || q.Departed)
                {
                    continue;
                }

                float dx = q.Position.x - Boss.Position.x, dy = q.Position.y - Boss.Position.y, d = dx * dx + dy * dy;

                if (d < bd)
                {
                    bd = d;
                    best = q;
                }
            }

            return best == null ? -1 : best.Position.x < Boss.Position.x ? -1 : 1;
        }

        // ---- Anima phase 1
        bool AnimaMechanicBody(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            float tick = TickIndex + ahead * 60f;
            p.Scale = 1.05f;
            p.Flip = 1;
            int h;
            float start;

            if (NabelMechanicKind == 7)
            {
                bool intro = tick < NabelMechanicStartTick + AnimaTrackerIntroTicks;
                h = intro ? MonsterPoseTables.TrackerIntro : MonsterPoseTables.TrackerCast;
                start = NabelMechanicStartTick + (intro ? 0 : AnimaTrackerIntroTicks);
            }
            else if (AnimaSplitFailing)
            {
                h = MonsterPoseTables.SplitTimeout;
                start = NabelMechanicStartTick;
            }
            else if (NabelMechanicKind == 8)
            {
                h = NabelMechanicPulse == -2
                    ? MonsterPoseTables.SplitBefore
                    : NabelMechanicPulse < 0 ? MonsterPoseTables.SplitPrep : MonsterPoseTables.SplitMain;
                start = NabelMechanicPulse == -2 ? NabelMechanicNextPulse - AnimaSplitSuccessBeforeTicks : NabelMechanicStartTick;
            }
            else if (NabelMechanicKind == 9)
            {
                h = NabelMechanicPulse == 0
                    ? MonsterPoseTables.PathBuild
                    : NabelMechanicPulse == 1
                        ? MonsterPoseTables.PathTransition
                        : NabelMechanicPulse == 2 ? MonsterPoseTables.PathTravel : MonsterPoseTables.PathFinal;
                start = NabelMechanicStartTick + (NabelMechanicPulse > 0 ? AnimaPathBuildTicks : 0) + (NabelMechanicPulse > 1
                    ? AnimaPathTransitionTicks
                    : 0) + (NabelMechanicPulse > 2 ? AnimaPathTravelTicks : 0);
            }
            else if (AnimaTrackerGroggyStart(tick, out start))
            {
                float age = (tick - start) / 60f;

                if (!NabelMechanicVulnerable && age >= 1.2f)
                {
                    return false;
                }

                return age < .6f
                    ? Use(ref p, ref ms, ref loop, MonsterPoseTables.Groggy0, Math.Max(0, age))
                    : Use(ref p, ref ms, ref loop, MonsterPoseTables.Groggy1, age - .6f);
            }
            else if (NabelMechanicVulnerable)
            {
                float age = (tick - AnimaGroggyStartTick) / 60f;
                bool att2 = AnimaGroggyAtt2;

                if (att2)
                {
                    p.Flip = AnimaBodyFacing < 0 ? -1 : 1;
                }

                age *= att2 ? AnimaAtt2GroggyRatePose : 1f;
                return age < .6f
                    ? Use(ref p, ref ms, ref loop, MonsterPoseTables.Groggy0, Math.Max(0, age))
                    : Use(
                        ref p,
                        ref ms,
                        ref loop,
                        MonsterPoseTables.Groggy1,
                        age - .6f); // path_groggy_loop / split_boss_groggy = groogy_1.ani
            }
            else
            {
                return false;
            }

            return Use(ref p, ref ms, ref loop, h, Math.Max(0, (tick - start) / 60f));
        }

        bool AnimaTrackerGroggyStart(float tick, out float start)
        {
            start = 0;

            if (NabelMechanicProgress != 3)
            {
                return false;
            }

            bool any = false;

            for (int k = 0; k < NabelObjectives.Count; k++)
            {
                if (NabelObjectives[k].Kind == NabelObjectiveKind.AnimaTarget)
                {
                    any = true;

                    if (NabelObjectives[k].StateStartTick > start)
                    {
                        start = NabelObjectives[k].StateStartTick;
                    }
                }
            }

            return any && tick < start + 36f + NabelGroggyTicks + 12f;
        }

        bool AnimaNeutralizeBody(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            float start = (float)Math.Round(TickIndex - (AnimaNeutralizeSecondsPose - Boss.StaggerTime) * 60f);
            float t = Math.Max(0, (TickIndex + ahead * 60f - start) / 60f) * AnimaNeutralizeRatePose;
            p.Scale = 1.05f;
            p.Flip = AnimaBodyFacing < 0 ? -1 : 1;
            return t < AnimaNeutralizeToLoopPose
                ? Use(ref p, ref ms, ref loop, MonsterPoseTables.Anima1Neutralize, t)
                : Use(ref p, ref ms, ref loop, MonsterPoseTables.Groggy1, t - AnimaNeutralizeToLoopPose);
        }

        // the youngest running clock of the AbChains (client DrawAnimaAttackBody, without its snapshot-jitter latch)
        bool AnimaChain(float ahead, out AttackZone clock, out int chain)
        {
            clock = null;
            chain = -1;
            var tags = MonsterPoseTables.ChainTags;

            for (int i = 0; i < Zones.Count; i++)
            {
                var z = Zones[i];

                if (z.FromPlayer || z.Age < 0 || z.Tag == null || z.Tag.Length < 12 || z.Tag[z.Tag.Length - 1] != 'k')
                {
                    continue;
                }

                for (int c = 0; c < tags.Length; c++)
                {
                    if (z.Tag == tags[c])
                    {
                        if (z.Age + ahead < MonsterPoseTables.ChainTotal[c]
                            && !(z.SourceAction == 9 && MonsterPoseTables.ChainFacing[c] == 2)
                            && (clock == null || z.Age < clock.Age))
                        {
                            clock = z;
                            chain = c;
                        }

                        break;
                    }
                }
            }

            return clock != null;
        }

        static int AnimaChainStep(int c, float age)
        {
            var st = MonsterPoseTables.ChainStarts[c];
            int step = 0;

            for (int i = 1; i < st.Length; i++)
            {
                if (age >= st[i])
                {
                    step = i;
                }
            }

            return step;
        }

        bool AnimaAttackBody(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            if (NabelMechanicVulnerable || !AnimaChain(ahead, out var clock, out int c))
            {
                return false;
            }

            float age = Math.Max(0, clock.Age + ahead);
            int step = AnimaChainStep(c, age);
            p.Scale = 1.05f;
            p.Flip = AnimaBodyFacing < 0 ? -1 : 1;
            return Use(ref p, ref ms, ref loop, MonsterPoseTables.ChainClips[c][step], age - MonsterPoseTables.ChainStarts[c][step]);
        }

        // ---- Anima phase 2 (RaidDemoApp.Anima2Low.cs DrawAnima2Body)
        bool Anima2Body(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            var clock = ClockZone(Anima2ClockTag);

            if (clock == null || clock.Age < 0 || Boss.StaggerTime > 0)
            {
                return false;
            }

            int code = clock.SourceAction,
                h = code >= 1 && code <= 5
                ? MonsterPoseTables.Anima2Low[code - 1]
                : code >= 100 && code <= 106 ? MonsterPoseTables.Anima2High[code - 100] : -1;
            p.Scale = 1.05f;
            p.Flip = clock.Facing < 0 ? -1 : 1;
            p.HeightPx = code >= 100 ? clock.Offset.x : 0;
            return Use(ref p, ref ms, ref loop, h, clock.Age + ahead);
        }

        // ---- Eldir phase 1 (RaidDemoApp.EldirNormal.cs DrawEldirAttackBody and the per-attack body functions)
        bool EldirBody(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            if (Boss.StaggerTime > 0)
            {
                return false;
            }

            if (NabelMechanicVulnerable)
            {
                var g = ClockZone(EldirDaClock);
                return g != null && g.SourceAction == 20 && EldirArc(g, ahead, ref p, ref ms, ref loop);
            }

            var z = ClockZone(EldirDlClock);

            if (z != null && z.Age >= 0 && EldirLaser(z, ahead, ref p, ref ms, ref loop))
            {
                return true;
            }

            z = ClockZone(EldirSpClock);

            if (z != null && z.Age >= 0)
            {
                EldirFace(z, ref p);
                return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, Rep(z.Age + ahead, .84f));
            }

            z = ClockZone(EldirDmClock);

            if (z != null && z.Age >= 0 && EldirMissile(z, ahead, ref p, ref ms, ref loop))
            {
                return true;
            }

            z = ClockZone(EldirDaClock);

            if (z != null && z.Age >= 0 && EldirArc(z, ahead, ref p, ref ms, ref loop))
            {
                return true;
            }

            z = ClockZone(EldirPuClock);

            if (z != null && z.Age >= 0 && EldirPop(z, ahead, ref p, ref ms, ref loop))
            {
                return true;
            }

            z = ClockZone(EldirBuClock);

            if (z != null && z.Age >= 0 && EldirBuild(z, ahead, ref p, ref ms, ref loop))
            {
                return true;
            }

            z = ClockZone(EldirMsClock);

            if (z == null || z.Age < 0 || z.Age >= EldirMsSeconds)
            {
                return false;
            }

            float age = z.Age + ahead;
            EldirFace(z, ref p);

            if (age < EldirMsAct1)
            {
                return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, age);
            }

            if (age < EldirMsAct2)
            {
                return Use(ref p, ref ms, ref loop, MonsterPoseTables.EScanH, age - EldirMsAct1);
            }

            if (age < EldirMsAct3)
            {
                return Use(ref p, ref ms, ref loop, MonsterPoseTables.EScanV, age - EldirMsAct2);
            }

            return Use(ref p, ref ms, ref loop, MonsterPoseTables.EScanV, age - EldirMsAct3);
        }

        static void EldirFace(AttackZone z, ref MonsterPose p)
        {
            p.Scale = 1.05f;
            p.Flip = z.Facing < 0 ? -1 : 1;
        }

        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;

        bool EldirHook(int phase, float age, float h, ref MonsterPose p, ref float ms, ref bool loop)
        { // phases 2 / 3 / 4|7 of the hook trip shared by D_L / D_M / D_A / Pop_Up
            if (phase == 2)
            {
                p.HeightPx = h * Clamp01((age - .69f) / .24f);
                return Use(ref p, ref ms, ref loop, MonsterPoseTables.EHookStart, age);
            }

            if (phase == 3)
            {
                p.HeightPx = h;
                return Use(ref p, ref ms, ref loop, MonsterPoseTables.EHookMove, Rep(age, 1.44f));
            }

            p.HeightPx = h * (1 - Clamp01(age / .36f));
            return Use(ref p, ref ms, ref loop, MonsterPoseTables.EHookEnd, age);
        }

        bool EldirLaser(AttackZone z, float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            float age = z.Age + ahead, h = EldirLaserRules.HookHeight;
            EldirFace(z, ref p);

            switch (z.SourceAction)
            {
                case 1:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, age);
                case 2:
                case 3:
                    return EldirHook(z.SourceAction, age, h, ref p, ref ms, ref loop);
                case 4:
                    p.HeightPx = h;
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EAir0, age);
                case 5:
                    p.HeightPx = h;
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EAir1, Rep(age, .72f));
                case 6:
                    p.HeightPx = h;
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EAir2, age);
                case 7:
                    return EldirHook(4, age, h, ref p, ref ms, ref loop);
                case 8:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, age < 3f ? Rep(age, .84f) : .48f + (age - 3f));
            }

            return false;
        }

        bool EldirMissile(AttackZone z, float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            float age = z.Age + ahead;
            EldirFace(z, ref p);

            switch (z.SourceAction)
            {
                case 1:
                case 5:
                case 6:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, age);
                case 2:
                case 3:
                case 4:
                    return EldirHook(z.SourceAction, age, EldirMissileRules.HookHeight, ref p, ref ms, ref loop);
                case 10:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, age < 8.4f ? Rep(age, .84f) : .84f + (age - 8.4f));
            }

            return false;
        }

        bool EldirArc(AttackZone z, float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            if (z.Age < 0)
            {
                return false;
            }

            float age = z.Age + ahead;
            EldirFace(z, ref p);

            switch (z.SourceAction)
            {
                case 10:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, Rep(age, .85f));
                case 11:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, z.RotationDegrees / 1000f + age);
                case 1:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, age);
                case 2:
                case 3:
                case 4:
                    return EldirHook(z.SourceAction, age, EldirArcRules.HookHeight, ref p, ref ms, ref loop);
                case 5:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EExtra, age);
                case 6:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EScanLoop, Rep(age, 1.2f));
                case 7:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EExtraEnd, age);
                case 20:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EGroggy, age < 3.9f ? Rep(age, 1.2f) : 1.36f + (age - 3.9f));
            }

            return false;
        }

        bool EldirPop(AttackZone z, float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            float age = z.Age + ahead;
            EldirFace(z, ref p);

            switch (z.SourceAction)
            {
                case 1:
                case 5:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, age);
                case 2:
                case 3:
                case 4:
                    return EldirHook(z.SourceAction, age, EldirPopRules.HookHeight, ref p, ref ms, ref loop);
                case 6:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ESgCast0, age < .75f ? age : .3f + Rep(age - .75f, .45f));
                case 7:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ESgCast2, age);
                case 8:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ESgAim, Rep(age, .45f));
                case 9:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ESgShot, age);
                case 10:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ESgReload, age);
            }

            return false;
        }

        bool EldirBuild(AttackZone z, float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            float age = z.Age + ahead, hook = EldirPulseRules.HookHeight, air = EldirPulseRules.AirHeight;
            EldirFace(z, ref p);

            switch (z.SourceAction)
            {
                case 1:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.ENormalCast, age);
                case 2:
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EScanH, age);
                case 3:
                    return EldirHook(2, age, hook, ref p, ref ms, ref loop);
                case 4:
                    p.HeightPx = hook + (air - hook) * Clamp01(age / .5f);
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EHookMove, Rep(age, 1.44f));
                case 5:
                    p.HeightPx = air;
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EAir0, age);
                case 6:
                    p.HeightPx = air;
                    return Use(ref p, ref ms, ref loop, MonsterPoseTables.EAir2, age);
                case 7:
                    return EldirHook(4, age, air, ref p, ref ms, ref loop);
            }

            return false;
        }

        // ---- the Prototype (RaidDemoApp.ProtoNormalSlash.cs DrawProtoNsBody dispatch)
        bool ProtoBody(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            if (Boss.StaggerTime > 0)
            {
                return false;
            }

            var clock = ClockZone("ProtoNsClock");

            if (clock == null || clock.Age < 0)
            {
                return false;
            }

            int phase = clock.SourceAction;
            float age = clock.Age + ahead;
            p.Scale = 1.05f;
            p.Flip = clock.Facing < 0 ? -1 : 1;
            p.HeightPx = clock.Offset.x;
            int[] table;
            int a;

            if (phase >= ProtoTowerRules.SrcBase)
            {
                table = MonsterPoseTables.ProtoTc;
                a = phase - ProtoTowerRules.SrcBase;
            }
            else if (phase >= ProtoFrenzyRules.SrcBase)
            {
                table = MonsterPoseTables.ProtoFz;
                a = phase - ProtoFrenzyRules.SrcBase;
            }
            else
            {
                int g = phase >= 110 ? ProtoSdGroup : phase == 100 ? 9 : phase / 10;
                a = phase >= 110 ? phase - 110 : phase == 100 ? 10 : phase % 10;

                if (g == ProtoSdGroup)
                {
                    table = MonsterPoseTables.ProtoSd;
                }
                else if (g == ProtoOlGroup)
                {
                    table = MonsterPoseTables.ProtoOl;
                    a = phase - 90;
                }
                else if (g == ProtoDaGroup)
                {
                    table = MonsterPoseTables.ProtoDa;
                }
                else if (g == ProtoSpGroup)
                {
                    table = MonsterPoseTables.ProtoSp;
                }
                else if (g == ProtoCfGroup)
                {
                    table = MonsterPoseTables.ProtoCf;
                }
                else if (g == ProtoDdGroup)
                {
                    table = MonsterPoseTables.ProtoDd;
                }
                else if (g == ProtoLsGroup)
                {
                    table = MonsterPoseTables.ProtoLs;
                }
                else if (g == ProtoIsGroup)
                {
                    table = MonsterPoseTables.ProtoIs;
                }
                else
                {
                    if (g < 0 || g > 2 || a < 0 || a > 5)
                    {
                        return false;
                    }

                    table = MonsterPoseTables.ProtoNs;
                    a = g * 6 + a;
                }
            }

            if (a < 0 || a >= table.Length)
            {
                return false;
            }

            return Use(ref p, ref ms, ref loop, table[a], age);
        }

        // ---- the dragons' base actions (RaidDemoApp.BakalSkasa.cs); the later rounds' actions are listed in the handoff (not mapped yet)
        bool DragonBody(float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            int a = DragonAction;

            if (a == DragonActNone)
            {
                return false;
            }

            int slot = a == DragonActStay
                ? 0
                : a == DragonActIncoming
                    ? 1
                    : a == DragonActAttack0
                        ? 2
                        : a == DragonActAttack1 ? 3 : a == DragonActTurn ? 4 : a == DragonActNeutralize ? 5 : a == DragonActLast ? 6 : -1;

            if (slot < 0)
            {
                return false;
            }

            p.Flip = DragonFacing < 0 ? -1 : 1;
            float t = (TickIndex - DragonActionTick) * FixedStep + ahead;

            if (BakalDragon == DragonRules.Hismar)
            {
                if (a == DragonActAttack0)
                {
                    float st = (TickIndex - DragonSubTick) * FixedStep + ahead;
                    int sub = DragonSub;
                    return Use(
                        ref p,
                        ref ms,
                        ref loop,
                        sub == 0 ? MonsterPoseTables.Hismar[2] : sub == 2 ? MonsterPoseTables.Hismar[8] : MonsterPoseTables.Hismar[7],
                        st);
                }

                return Use(ref p, ref ms, ref loop, MonsterPoseTables.Hismar[slot], t);
            }

            if (BakalDragon == DragonRules.Spirazzi)
            {
                return Use(ref p, ref ms, ref loop, MonsterPoseTables.Spirazzi[slot], t);
            }

            return Use(ref p, ref ms, ref loop, MonsterPoseTables.Skasa[slot], t);
        }

        // ---------------- objectives ----------------
        bool ObjectiveBody(NabelObjective o, float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            if (o.Kind == NabelObjectiveKind.CorridorMob)
            {
                return MobBody(o, ahead, ref p, ref ms, ref loop);
            }

            if (o.Kind == NabelObjectiveKind.ProtoTcTower)
            {
                if (o.State < 0 || o.State >= MonsterPoseTables.Tower.Length)
                {
                    return false;
                }

                p.Flip = o.Direction < 0 ? -1 : 1;
                p.HeightPx = o.StartHeight;
                p.Scale = 1f;
                return Use(ref p, ref ms, ref loop, MonsterPoseTables.Tower[o.State], (TickIndex - o.StateStartTick) * FixedStep + ahead);
            }

            return false;
        }

        static int[] MobClips(int v) => v == MobSeeker ? MonsterPoseTables.Seeker : v == MobSeekerB ? MonsterPoseTables.SeekerB : v == MobBot ? MonsterPoseTables.Bot : v == MobNightmare ? MonsterPoseTables.Nightmare :
         v == MobDrake
             ? MonsterPoseTables.Drake
             : v == MobDrakeSoldier
                 ? MonsterPoseTables.DrakeSoldier
                 : v == MobDrakeRider
                     ? MonsterPoseTables.DrakeRider
                     : v == MobDragonSoldier || v == MobDragonSoldierBoss ? MonsterPoseTables.DragonSoldier : null;

        // client CorridorMobScale / BakalMobScale (project sizes, v69 user rule -- not original)
        static float MobScale(int v, bool bakal) => bakal
            ? (v == MobDragonSoldierBoss ? 1.05f : v == MobDragonSoldier ? .72f : v == MobDrakeSoldier ? 1.18f : .85f)
            : v == MobNightmare ? .9f : v == MobBot ? 1.6f : 1.05f;

        static int MobHitMs(int v) => v == MobSeeker
            ? MonsterPoseTables.SeekerHitMs
            : v == MobSeekerB ? MonsterPoseTables.SeekerBHitMs : v == MobBot ? MonsterPoseTables.BotHitMs : 0;

        // client NearestAlive (no room filter) farther than 0.9 x reach
        bool MobWalking(NabelObjective o, float reach)
        {
            PlayerState best = null;
            float bd = float.MaxValue;

            for (int i = 0; i < Players.Count; i++)
            {
                var q = Players[i];

                if (q.Hp <= 0)
                {
                    continue;
                }

                float dx = q.Position.x - o.Position.x, dy = q.Position.y - o.Position.y, d = dx * dx + dy * dy;

                if (d < bd)
                {
                    bd = d;
                    best = q;
                }
            }

            return best != null && (float)Math.Sqrt(bd) > reach * .9f;
        }

        // client MobAttackClock / MobAttackRunning: the attack ANI is shifted so its damage frame meets the server's hit
        static float MobAttackSeconds(NabelObjective o, float sinceSwing) => Math.Max(
            0,
            sinceSwing + MobHitMs(o.Variant) / 1000f - NabelCorridorTellTicks * FixedStep * (NabelMobElite(o.Variant) ? 1.6f : 1f));

        static bool MobAttackRunning(NabelObjective o, float sinceSwing)
        {
            var c = MobClips(o.Variant);

            if (c == null || o.Variant == MobNightmare)
            {
                return false;
            }

            return sinceSwing >= 0 && MobAttackSeconds(o, sinceSwing) * 1000f < MonsterPoseClips.TotalMs(c[4]);
        }

        bool MobBody(NabelObjective o, float ahead, ref MonsterPose p, ref float ms, ref bool loop)
        {
            var c = MobClips(o.Variant);

            if (c == null)
            {
                return false; // destruction / grasping / tragedy / iceman: no generated body clips
            }

            bool bakal = !IsNabel;
            p.Flip = o.Direction < 0 ? 1 : -1;
            p.HeightPx = Math.Max(0, o.StartHeight);
            p.Scale = MobScale(o.Variant, bakal);
            float stateAge = (TickIndex - o.StateStartTick) * FixedStep + ahead;
            bool swing = o.State == 1, hit = o.State == 2, air = o.State == MobAir, lying = o.State == MobLying;

            if (air)
            {
                return Use(ref p, ref ms, ref loop, c[2], stateAge);
            }

            if (lying)
            {
                return UseLoop(ref p, ref ms, ref loop, c[3], stateAge, false);
            }

            if (bakal)
            {
                if (swing)
                {
                    return Use(ref p, ref ms, ref loop, c[4], stateAge);
                }

                if (hit)
                {
                    return Use(ref p, ref ms, ref loop, c[2], stateAge);
                }

                return MobWalking(o, NabelMobReach(o.Variant))
                    ? UseLoop(ref p, ref ms, ref loop, c[1], Elapsed + o.Id * .37f + ahead, true)
                    : UseLoop(ref p, ref ms, ref loop, c[0], Elapsed + o.Id * .37f + ahead, true);
            }

            float since = o.BodyTick >= 0 ? (TickIndex - o.BodyTick) * FixedStep + ahead : -1;
            bool walking = MobWalking(o, NabelCorridorMobReach);
            bool attacking = swing || since >= 0 && !walking && MobAttackRunning(o, since);

            if (attacking)
            {
                return o.Variant == MobNightmare
                    ? UseLoop(ref p, ref ms, ref loop, c[4], Elapsed + o.Id * .37f + ahead, true)
                    : Use(ref p, ref ms, ref loop, c[4], MobAttackSeconds(o, swing ? stateAge : since));
            }

            if (hit)
            {
                return Use(ref p, ref ms, ref loop, c[2], stateAge);
            }

            return UseLoop(ref p, ref ms, ref loop, walking ? c[1] : c[0], Elapsed + o.Id * .37f + ahead, true);
        }
    }
}
