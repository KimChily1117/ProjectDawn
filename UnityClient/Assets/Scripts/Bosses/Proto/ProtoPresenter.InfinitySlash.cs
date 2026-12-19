using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v201: presentation of the prototype's (선각자 엘디르, Eldir phase 2) Infinity_Slash group (server RaidSimulation.ProtoInfinitySlash.cs; spec
    //  Research/prototype-ai-20261115/INFINITY-SLASH-SPEC.md 2-6 and 8-6, NORMAL-SLASH-SPEC.md, SPINNING-SPEC.md). Draws only what the server syncs:
    //  the clock zone ProtoNsClock (SourceAction 80 + action: 0 Attack_On, 1 / 2 / 3 Inifinity_Slash_0 / _1 / _2, 4 Inifinity_Slash_Parry, 5
    //  Attack_Off; Facing; Offset = (boss z px, Parrying_Attack); Age) and the EldirObjects kind ProtoLastAttackWarning. The group's other objects are
    //  drawn by the earlier code from their synced fields: scrren_slash_thin (ProtoScreenSlash, Target_ID mode Progress 1: Variant = the aimed
    //  angle, Direction = the aimed player's) by v194 (PusleLine_01 / PusleLine_Front00 turned by Rotate, PusleLine_End_00), screen_slash_ex
    //  (ProtoScreenSlashEx, Follow_Time mode: synced Position / StartHeight follow the player until 2500) by v196, normal_slash_ring_effecter
    //  (ProtoRingEffecter, ARG 200 900 500 2) by v196 -- v201 reads the synced ARG instead of Spinning's 600 / 2500 / 500 / 5 -- and spinning_hit
    //  (DUMMY ANI) has no picture. Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py Artifacts/proto-infinityslash-20261115/stages.json,
    //  9 stages, ids pis_*); Attack_On / Off, Dash_Effect Boost_00 / BoostStartSmoke_00 / BoostEndSmoke_00 and JustFrameEffect are the v194 pns_*
    //  paths. Every placement is the act script's own [CREATE ANIMATION OBJECT] / [CREATE SIMPLE WARNING] (action/464653-464656, pobj/586309).
    //   body    the actions' BASE ANIs slash_start / slash_loop (LOOP) / slash_end / infslash_parry on the clock's age (original frame order / DELAY /
    //           IMAGE POS), at the boss's floor point lifted by the synced z (Pre's Stay.ani is never a clock action).
    //   _1      f0 / f7 / f12 / f18 (0 / 420 / 720 / 1080 + 1380 k: the looping ANI re-arms its [FRAME] triggers, spec 3 -- 15 times in 5017 ms)
    //           Slash/Effect/Slash_0_00 / _1_00 / _2_00 / _3_00 (POS 0 0 0, MY DIRECTION, NORMAL, not following).
    //   _2      f2 (240) Casting_02 (TARGET 0 1 0) / Casting_00 (TARGET 0 -1 0, behind the body), both FOLLOW AXIS 1 1 1, deleted at f5 (3980);
    //           f5 Casting_End_01 (TARGET 0 1 0) / Casting_End_00 (TARGET 0 -1 0), not following; f9 (4580) Dash_Front_Body (ID Dash_Effet, TARGET
    //           0 0 0, FOLLOW AXIS 1 1 1, deleted at f10 4880), Boost_00 / BoostStartSmoke_00 (TARGET 0 1 0, NORMAL, not following); f10 (4880)
    //           Slash_Last_00 (POS 0 0 0), BoostEndSmoke_00 (TARGET 0 1 0, NORMAL).
    //   Parry   f0 Counter_Effect_00 / _Cover_00 (TARGET 30 1 70, COVER for the second); T3 [CHECK TIME] 150 on at f0, off at f5 (580): JustFrameEffect
    //           BoostEndSmoke_00 (TARGET 0 1 0, BOTTOM) at 150 / 300 / 450.
    //   last_attack_warning  (original SIMPLE WARNING renderer, all following the object, POS XY PARENT 0 PARENT 0): Parring_Object 0 -- CIRCLE 900
    //           TIME Warning_Time (4880) POST 200 Clositer_Red, CIRCLE 630 TIME Follow_Time (3380) POST 0 NO GAUGE BG ALPHA 0; Parring_Object 1 --
    //           CIRCLE 600 TIME 3380 POST Warning_Time - Follow_Time + 200 (1700) Clositer_Red, RING 900 / 600 TIME 4880 POST 0 VIOLET NO GAUGE.
    // Readings (not engine-confirmed): as v194-v200 (an effect that does not follow is placed where the boss is on the frame this client first sees
    //  its moment; BOTTOM and TARGET y < 0 parts in the floor pass, NORMAL / COVER parts in the cover pass); the mark's warnings keep their [TIME] +
    //  [POST TIME] after the object's DESTROY at 4880 (spec 5-3: the violet inner circle shows until 5080), at the object's last synced point;
    //  the violet ring's [BG ALPHA] 150 fill is not drawn (the warning sheets' fill is a whole ellipse; only the two edges -- as Spinning_3, v196).
    // Not drawn: background_object Attack_Loop / Attack_Crash; the parry checker ANI ([CHECKER ANI] has no file, SP[미확인 7]); last_attack_warning's
    //  warning_dummy.ani (DUMMY); sounds / voices, SHAKING, FLASH SCREEN.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            static readonly string[] PisBodyIds = { "pns_body_on", "pis_body_0", "pis_body_1", "pis_body_2", "pis_body_p", "pns_body_off" };
            static readonly string[] PisSlashFx = { "pcf_fx_slash0", "pcf_fx_slash1", "pis_fx_slash2", "pcf_fx_slash3" };
            static readonly int[] PisSlashMs = { 0, 420, 720, 1080 };
            const int PisSlashLoopMs = 1380; // slash_loop.ani: 23 frames x 60
            static readonly int[] PisParrySmoke = { 150, 300, 450 };
            const int ProtoIsGroupClient = RaidSimulation.ProtoIsGroup;
            // ---------------- the body (actor pass; called from DrawProtoNsBody for group 8) ----------------
            int pisCapKey = -1, pisCapSlot = -1;

            bool DrawProtoIsBody(AttackZone clock, int a)
            {
                if (a < 0 || a > 5)
                {
                    return false;
                }

                int phase = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var body = A.ScreenAt(A.sim.Boss.Position, z);
                PnsConverterCast(body, face, false);

                if (a == 3)
                {
                    PspWindow(
                        "pis_fx_casting00",
                        age,
                        .24f,
                        3.98f,
                        body,
                        face);   // _2 f2 Casting_00 TARGET 0 -1 0 (behind the body), follows, deleted at f5
                }

                bool drawn = A.AnimaClip(PisBodyIds[a], age, body, 1.05f * face, 1.05f);

                if (a == 3)
                {
                    PspWindow(
                        "pis_fx_casting02",
                        age,
                        .24f,
                        3.98f,
                        body,
                        face);          // f2 Casting_02 TARGET 0 1 0, follows, deleted at f5
                    PspWindow(
                        "pls_dash_front_body",
                        age,
                        4.58f,
                        4.88f,
                        body,
                        face);      // f9 Dash_Front_Body (Dash_Effet) TARGET 0 0 0, follows; f10 DELETE ANIMATION OBJECT
                }

                PnsConverterCast(body, face, true);

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 128 + phase;

                    if (key != pisCapKey)
                    {
                        pisCapKey = key;
                        pisCapSlot = -1;
                    }

                    if (slot != pisCapSlot)
                    {
                        pisCapSlot = slot;
                        Qa.Capture("proto-is-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("00") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // ---------------- boss effects that stay where they were made (added from the floor pass, before PnsDrawFx) ----------------
            void PisAddFx(AttackZone clock)
            {
                int phase = clock.SourceAction, a = phase - 80;

                if (a < 2 || a > 4)
                {
                    return;
                }

                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                long baseKey = (((long)startTick * 64 + phase) * 256) + (1L << 58);
                var boss = (Vector2)A.sim.Boss.Position;

                if (a == 2)
                {
                    // T2-T5 [FRAME] 0 / 7 / 12 / 18 -> Slash_k_00, re-armed every 1380 ms of the looping slash_loop.ani
                    for (int c = 0; c < 8; c++)
                    {
                        bool any = false;

                        for (int j = 0; j < 4; j++)
                        {
                            int ms = c * PisSlashLoopMs + PisSlashMs[j];

                            if (ms > age * 1000f)
                            {
                                break;
                            }

                            any = true;

                            if (PdaDue(age, ms, PisSlashFx[j]))
                            {
                                PnsAdd(baseKey + 1 + c * 4 + j, PisSlashFx[j], boss, z, startTick + ms * .06f, face, 2);
                            }
                        }

                        if (!any)
                        {
                            break;
                        }
                    }
                }
                else if (a == 3)
                {
                    if (PdaDue(age, 3980, "pis_fx_castingend01"))
                    {
                        PnsAdd(
                            baseKey + 40,
                            "pis_fx_castingend01",
                            boss,
                            z,
                            startTick + 3980 * .06f,
                            face,
                            2);           // f5 B24 TARGET 0 1 0
                    }

                    if (PdaDue(age, 3980, "pis_fx_castingend00"))
                    {
                        PnsAdd(baseKey + 41, "pis_fx_castingend00", boss, z, startTick + 3980 * .06f, face, 1);           // TARGET 0 -1 0
                    }

                    if (PdaDue(age, 4580, "pns_dash_boost_00"))
                    {
                        PnsAdd(
                            baseKey + 42,
                            "pns_dash_boost_00",
                            boss,
                            z,
                            startTick + 4580 * .06f,
                            face,
                            2);               // f9 B14 Boost_00 TARGET 0 1 0
                    }

                    if (PdaDue(age, 4580, "pns_dash_booststartsmoke_00"))
                    {
                        PnsAdd(
                            baseKey + 43,
                            "pns_dash_booststartsmoke_00",
                            boss,
                            z,
                            startTick + 4580 * .06f,
                            face,
                            2); // BoostStartSmoke_00 TARGET 0 1 0
                    }

                    if (PdaDue(age, 4880, "pcf_fx_slashlast"))
                    {
                        PnsAdd(
                            baseKey + 44,
                            "pcf_fx_slashlast",
                            boss,
                            z,
                            startTick + 4880 * .06f,
                            face,
                            2);                 // f10 B7 Slash_Last_00 POS 0 0 0
                    }

                    if (PdaDue(age, 4880, "pns_dash_boostendsmoke_00"))
                    {
                        PnsAdd(
                            baseKey + 45,
                            "pns_dash_boostendsmoke_00",
                            boss,
                            z,
                            startTick + 4880 * .06f,
                            face,
                            2); // BoostEndSmoke_00 TARGET 0 1 0
                    }
                }
                else
                {
                    if (PdaDue(age, 0, "pns_jf_counter_effect_00"))
                    {
                        var w = PnsOff(boss, face * 30f, 0); // B2 TARGET 30 1 70
                        PnsAdd(baseKey + 50, "pns_jf_counter_effect_00", w, z + 70, startTick, face, 2);
                        PnsAdd(baseKey + 51, "pns_jf_counter_effect_cover_00", w, z + 70, startTick, face, 3);
                    }

                    for (int k = 0; k < PisParrySmoke.Length; k++)
                    {
                        if (PdaDue(age, PisParrySmoke[k], "pns_jf_boostendsmoke_00"))
                        {
                            PnsAdd(
                                baseKey + 52 + k,
                                "pns_jf_boostendsmoke_00",
                                boss,
                                z,
                                startTick + PisParrySmoke[k] * .06f,
                                face,
                                0); // T3 BOTTOM
                        }
                    }
                }
            }

            // ---------------- floor pass: last_attack_warning's SIMPLE WARNINGs (called at the end of DrawProtoNsGround) ----------------
            struct PisMark
            {
                public int Id, SpawnTick, Tone;
                public Vector2 World;
                public bool Seen;
            }
            readonly PisMark[] pisMarks = new PisMark[8];
            int pisMarkN;

            void DrawProtoIsGround()
            {
                for (int i = 0; i < pisMarkN; i++)
                {
                    pisMarks[i].Seen = false;
                }

                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoLastAttackWarning)
                    {
                        continue;
                    }

                    int slot = -1;

                    for (int k = 0; k < pisMarkN; k++)
                    {
                        if (pisMarks[k].Id == o.Id)
                        {
                            slot = k;
                            break;
                        }
                    }

                    if (slot < 0)
                    {
                        if (pisMarkN >= pisMarks.Length)
                        {
                            continue;
                        }

                        slot = pisMarkN++;
                    }

                    pisMarks[slot] = new PisMark
                    {
                        Id = o.Id,
                        SpawnTick = o.SpawnTick,
                        Tone = o.Progress == 1 ? 1 : 0,
                        World = o.Position,
                        Seen = true
                    };
                } // follows the object (synced position)
                int n = 0;

                for (int i = 0; i < pisMarkN; i++)
                {
                    var m = pisMarks[i];
                    float life = (A.PresentationVisualTick - m.SpawnTick) / 60f;
                    float end = m.Tone == 1
                        ? (ProtoInfinityRules.MarkFollowMs + (ProtoInfinityRules.MarkWarnMs - ProtoInfinityRules.MarkFollowMs + 200)) / 1000f
                        : (ProtoInfinityRules.MarkWarnMs + 200) / 1000f;

                    if (life > end || life < -1f)
                    {
                        continue;
                    }

                    pisMarks[n++] = m;
                    var c = A.ScreenAt(m.World, 0);
                    const float warn = ProtoInfinityRules.MarkWarnMs / 1000f, follow = ProtoInfinityRules.MarkFollowMs / 1000f;

                    if (m.Tone == 0)
                    {
                        A.DrawSimpleWarningCircle(
                            c,
                            900,
                            life,
                            warn,
                            .2f,
                            0);                                  // B0 CIRCLE 900 TIME Warning_Time POST 200 Clositer_Red
                        A.DrawSimpleWarningCircleAlpha(
                            c,
                            630,
                            life,
                            follow,
                            0f,
                            0,
                            0f,
                            0f);                      // CIRCLE 630 TIME Follow_Time POST 0 NO GAUGE BG ALPHA 0
                    }
                    else
                    {
                        A.DrawSimpleWarningCircle(
                            c,
                            ProtoInfinityRules.RingInner,
                            life,
                            follow,
                            warn - follow + .2f,
                            0); // B1 CIRCLE 600 TIME Follow_Time POST Warning - Follow + 200
                        A.DrawSimpleWarningCircle(
                            c,
                            ProtoInfinityRules.RingDiameter,
                            life,
                            warn,
                            0f,
                            1,
                            true);  // RING 900 / 600 TIME Warning_Time POST 0 VIOLET NO GAUGE
                        A.DrawSimpleWarningCircle(c, ProtoInfinityRules.RingInner, life, warn, 0f, 1, true);
                    }
                }

                for (int i = n; i < pisMarkN; i++)
                {
                    pisMarks[i] = default(PisMark);
                }

                pisMarkN = n;
            }

            void ResetProtoIsClient()
            {
                pisMarkN = 0;
            }
        }
    }
}
