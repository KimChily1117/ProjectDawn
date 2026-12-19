using System;
using UnityEngine;
namespace DnfRaidDemo
{
    // v198: presentation of the prototype's (선각자 엘디르, Eldir phase 2) Crack_Field group (server RaidSimulation.ProtoCrackField.cs; spec
    //  Research/prototype-ai-20261115/CRACK-FIELD-SPEC.md, NORMAL-SLASH-SPEC.md). Draws only what the server syncs: the clock zone ProtoNsClock
    //  (SourceAction 50 + action: 0 Attack_On, 1 / 2 / 3 Crack_Field_0 / 1 / 2, 5 Attack_Off; Facing; Offset = (boss z px, 0); Age), the event
    //  ProtoDashAngle (Dash_Angle deg, positive = screen up; _0 f3 and _2 f0) and the EldirObjects kinds ProtoCrackWarning / ProtoScreenSlashArea
    //  (scrren_slash_thin = ProtoScreenSlash is drawn by the v194 code). Clips imported unchanged (Tools/ImportAnimaNeutralizeArt.py
    //  Artifacts/proto-crackfield-20261115/stages.json, 17 stages, ids pcf_*; Attack_On / Off and Dash_Effect Boost_00 / Boost_Dodge /
    //  ANIMATION OBJECT] / [CREATE SIMPLE WARNING] (action/464635-464637, pobj/580388, 592678 / 592679).
    //   body    the actions' BASE ANIs crackfield_0 / 1 / 2 on the clock's age (original frame order / DELAY / IMAGE POS), at the boss's floor point
    //           lifted by the synced z (Pre's Stay.ani has no length; crackfield_parry is unreachable, spec [미확인 5]).
    //   _0      f3 (2200, only when the dash ran = ProtoDashAngle) Boost_00 (TARGET 0 1 100, MY DIRECTION, ROTATE o:Dash_Angle, follows), Boost_Dodge
    //           (follows), BoostStartSmoke_00 (TARGET 0 0 MAP 0, BOTTOM); f5 (2700) Slash/Effect/Slash_0_00 (TARGET 0 1 0) + the same (TARGET 25 1 0),
    //           Slash_0_Bottom_00 (TARGET 25 0 MAP 0, BOTTOM).
    //   _1      f7 (560) BoostEndSmoke_00 (TARGET 0 0 MAP 0, BOTTOM), Slash_1_00 (TARGET 25 1 0), Slash_1_Bottom_00 (BOTTOM); f19 (3420) the same with
    //           Slash_3_00 / Slash_3_Bottom_00.
    //   _2      f0 Boost_00 (ROTATE o:Dash_Angle, follows), Boost_Dodge (follows), BoostStartSmoke_00 (BOTTOM); f23 (5820) Slash_Last_00 (POS 0 1 0).
    //   crack_field_warning  CIRCLE o:Distance TIME Warning_Time POST 200 Clositer_Red + CIRCLE Chasing_Distance TIME Chasing_Time NO GAUGE BG ALPHA 0,
    //           both following the warning (which follows its player until Chasing_Time); Popup2Start_00 (TARGET 0 -60 0, CONTACT, ROTATE, follows,
    //           MY DIRECTION), Popup2NormalLoop_00 from 600 ms until the warning goes, Popup2End_00 where it went (DESTROY at Warning_Time + 200).
    //           Screen_Warning_On 1: ROTATE o:Screen_Warning_Angle; 2: ROTATE -1 x (angle + 180) with the warning's synced direction (turned toward
    //           the boss every 100 ms by the server).
    //   scrren_slash_area  Start: PusleLineArea_Back (COVER level -1), PusleLineArea_Start_00 (Loop_Slash, deleted at End), PusleLineArea_Front00
    //           (level 1), all SCALE o:Scale, ROTATE o:Rotate, MY DIRECTION; End f0: PusleLineArea_09 (COVER, SCALE, ROTATE) -- outlives the object.
    // Readings (not engine-confirmed): as v194-v196 (an effect that does not follow is placed where the boss is on the frame this client first sees
    //  its moment; BOTTOM parts in the floor pass, NORMAL / COVER parts in the cover pass); DRAW LAYER CONTACT (the popups) is drawn in the cover
    //  pass; [FOLLOWING TARGET FLIP] 1 (spec [미확인 7]) is read as the popup taking the warning's facing (MY DIRECTION); an animation object made
    //  by the destroying behaviour (Popup2End_00, whose ALS children field_end_03..08 loop) lives for its own BASE ANI's length (396 ms).
    // Not drawn: [MAP EDGE CLIPPING Y POS] of the warning circles (its drawing is not engine-confirmed, spec [미확인 8] -- as v194-v196);
    //  background_object Attack_Loop, sounds, SHAKING.
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class ProtoPresenter
        { // phase 5j: moved from RaidDemoApp
            static readonly string[] PcfBodyIds = { "pns_body_on", "pcf_body_0", "pcf_body_1", "pcf_body_2", null, "pns_body_off" };
            const int ProtoCfGroupClient = RaidSimulation.ProtoCfGroup;
            const float PcfPopupLoopFrom = .6f, PcfPopupEndLen = .396f, PcfPopupDy = -60f;
            // ---------------- the body (actor pass; called from DrawProtoNsBody for group 5) ----------------
            int pcfCapKey = -1, pcfCapSlot = -1;

            bool DrawProtoCfBody(AttackZone clock, int a)
            {
                if (a < 0 || a > 5 || PcfBodyIds[a] == null)
                {
                    return false;
                }

                int phase = clock.SourceAction;
                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                var body = A.ScreenAt(A.sim.Boss.Position, z);
                bool drawn = A.AnimaClip(PcfBodyIds[a], age, body, 1.05f * face, 1.05f);

                if (a == 1)
                {
                    PdaBoostFollow(clock, 2200, age, z, face);      // _0 f3 ME B2 Boost_00 (ROTATE o:Dash_Angle) + Boost_Dodge, follow
                }
                else if (a == 3)
                {
                    PdaBoostFollow(clock, 0, age, z, face);    // _2 f0 ME B2
                }

                if (Qa.StateCaptures)
                {
                    int slot = (int)(age / .5f);
                    int key = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f) * 64 + phase;

                    if (key != pcfCapKey)
                    {
                        pcfCapKey = key;
                        pcfCapSlot = -1;
                    }

                    if (slot != pcfCapSlot)
                    {
                        pcfCapSlot = slot;
                        Qa.Capture("proto-cf-" + A.sim.TickIndex.ToString("000000") + "-p" + phase.ToString("00") + "-" + (slot * 500).ToString("00000") + ".png");
                    }
                }

                return drawn;
            }

            // ---------------- boss effects that stay where they were made (added from the floor pass, before PnsDrawFx) ----------------
            void PcfAddFx(AttackZone clock)
            {
                int phase = clock.SourceAction, a = phase - 50;

                if (a < 1 || a > 3)
                {
                    return;
                }

                float age = clock.Age + A.PresentationExtrapolation(), z = clock.Offset.x;
                int face = clock.Facing < 0 ? -1 : 1;
                int startTick = Mathf.RoundToInt(A.sim.TickIndex - clock.Age * 60f);
                long baseKey = (((long)startTick * 64 + phase) * 256) + (1L << 55);
                var boss = (Vector2)A.sim.Boss.Position;
                const string start = "pns_dash_booststartsmoke_00", end = "pns_dash_boostendsmoke_00";

                if (a == 1)
                {
                    if (PdaDue(age, 2200, start) && !float.IsNaN(PdaAngle(clock, 2200)))
                    {
                        PnsAdd(baseKey + 1, start, boss, 0, startTick + 2200 * .06f, face, 0); // f3 TARGET 0 0 MAP 0, BOTTOM
                    }

                    PcfSlash(baseKey + 2, age, 2700, "pcf_fx_slash0", "pcf_fx_slash0_b", boss, z, face, startTick, true); // f5 B3
                }
                else if (a == 2)
                {
                    if (PdaDue(age, 560, end))
                    {
                        PnsAdd(
                            baseKey + 10,
                            end,
                            boss,
                            0,
                            startTick + 560 * .06f,
                            face,
                            0);       // f7 B2 BoostEndSmoke_00 TARGET 0 0 MAP 0, BOTTOM
                    }

                    PcfSlash(baseKey + 11, age, 560, "pcf_fx_slash1", "pcf_fx_slash1_b", boss, z, face, startTick, false);

                    if (PdaDue(age, 3420, end))
                    {
                        PnsAdd(baseKey + 20, end, boss, 0, startTick + 3420 * .06f, face, 0);     // f19 B7
                    }

                    PcfSlash(baseKey + 21, age, 3420, "pcf_fx_slash3", "pcf_fx_slash3_b", boss, z, face, startTick, false);
                }
                else
                {
                    if (PdaDue(age, 0, start))
                    {
                        PnsAdd(baseKey + 30, start, boss, 0, startTick, face, 0);              // f0 B2 BoostStartSmoke_00, BOTTOM
                    }

                    if (PdaDue(age, 5820, "pcf_fx_slashlast"))
                    {
                        PnsAdd(
                            baseKey + 31,
                            "pcf_fx_slashlast",
                            boss,
                            z,
                            startTick + 5820 * .06f,
                            face,
                            2); // f23 B9 Slash_Last_00 POS 0 1 0
                    }
                }
            }

            // Slash_k_00 at TARGET 25 1 0 (and, for _0, also TARGET 0 1 0), Slash_k_Bottom_00 at TARGET 25 0 MAP 0 (BOTTOM); MY DIRECTION, not following
            void PcfSlash(
                long key,
                float age,
                int ms,
                string id,
                string bottom,
                Vector2 boss,
                float z,
                int face,
                int startTick,
                bool atZero)
            {
                float t0 = startTick + ms * .06f;
                var fwd = PnsOff(boss, face * 25f, 0);

                if (atZero && PdaDue(age, ms, id))
                {
                    PnsAdd(key, id, boss, z, t0, face, 2);
                }

                if (PdaDue(age, ms, id))
                {
                    PnsAdd(key + 1, id, fwd, z, t0, face, 2);
                }

                if (PdaDue(age, ms, bottom))
                {
                    PnsAdd(key + 2, bottom, fwd, 0, t0, face, 0);
                }
            }

            // ---------------- crack_field_warning: the popup's turn and the warnings that went (Popup2End_00) ----------------
            static float PcfPopupDeg(NabelObjective o) => o.Variant == 2
                ? -(o.TrackingOffset.y + 180f)
                : o.TrackingOffset.y; // B6 / B0 ROTATE BY DEGREE
            struct PcfSeenWarn
            {
                public int Id;
                public Vector2 World;
                public int Dir;
                public float Deg, Life, Until;
                public bool Mark;
            }
            readonly PcfSeenWarn[] pcfSeen = new PcfSeenWarn[8];
            int pcfSeenN;

            struct PcfEnd
            {
                public Vector2 World;
                public int Dir;
                public float Deg, Start;
            }
            readonly PcfEnd[] pcfEnds = new PcfEnd[8];
            int pcfEndN;

            void PcfTrackWarnings()
            {
                for (int i = 0; i < pcfSeenN; i++)
                {
                    pcfSeen[i].Mark = false;
                }

                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoCrackWarning)
                    {
                        continue;
                    }

                    int slot = -1;

                    for (int k = 0; k < pcfSeenN; k++)
                    {
                        if (pcfSeen[k].Id == o.Id)
                        {
                            slot = k;
                            break;
                        }
                    }

                    if (slot < 0)
                    {
                        if (pcfSeenN >= pcfSeen.Length)
                        {
                            continue;
                        }

                        slot = pcfSeenN++;
                    }

                    pcfSeen[slot] = new PcfSeenWarn
                    {
                        Id = o.Id,
                        World = o.Position,
                        Dir = o.Direction < 0 ? -1 : 1,
                        Deg = PcfPopupDeg(o),
                        Life = A.PnsLife(o),
                        Until = (o.Required + ProtoCrackRules.WarnPostMs) / 1000f,
                        Mark = true
                    };
                }

                // gone since the last frame: T2 [CHECK TIME] Warning_Time + 200 -> B3 / B9 Popup2End_00 + DESTROY (a warning removed early -- parent died -- makes none)
                int n = 0;

                for (int i = 0; i < pcfSeenN; i++)
                {
                    var s = pcfSeen[i];

                    if (s.Mark)
                    {
                        pcfSeen[n++] = s;
                        continue;
                    }

                    if (s.Life >= s.Until - .1f && pcfEndN < pcfEnds.Length)
                    {
                        pcfEnds[pcfEndN++] = new PcfEnd { World = s.World, Dir = s.Dir, Deg = s.Deg, Start = A.sim.TickIndex };
                    }
                }

                pcfSeenN = n;
                n = 0;

                for (int i = 0; i < pcfEndN; i++)
                {
                    if ((A.PresentationVisualTick - pcfEnds[i].Start) / 60f < PcfPopupEndLen)
                    {
                        pcfEnds[n++] = pcfEnds[i];
                    }
                }

                pcfEndN = n;
            }

            // ---------------- floor pass: the warning circles (called at the end of DrawProtoNsGround) ----------------
            void DrawProtoCfGround()
            {
                PcfTrackWarnings();
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoCrackWarning)
                    {
                        continue;
                    }

                    var c = A.ScreenAt(o.Position, 0);
                    float life = A.PnsLife(o);
                    A.DrawSimpleWarningCircle(
                        c,
                        o.MaxHp,
                        life,
                        o.Required / 1000f,
                        ProtoCrackRules.WarnPostMs / 1000f,
                        0);           // CIRCLE o:Distance, TIME Warning_Time, POST 200
                    A.DrawSimpleWarningCircleAlpha(
                        c,
                        o.TrackingOffset.x,
                        life,
                        o.Hp / 1000f,
                        0f,
                        0,
                        0f,
                        0f);                         // CIRCLE Chasing_Distance, TIME Chasing_Time, POST 0, NO GAUGE, BG ALPHA 0
                }
            }

            // ---------------- cover pass: the popups (CONTACT) and scrren_slash_area (COVER) ----------------
            void DrawProtoCfCover()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active)
                    {
                        continue;
                    }

                    int face = o.Direction < 0 ? -1 : 1;

                    if (o.Kind == NabelObjectiveKind.ProtoCrackWarning)
                    {
                        float life = A.PnsLife(o), deg = PcfPopupDeg(o);
                        var at = A.ScreenAt(PnsOff(o.Position, 0, PcfPopupDy), 0); // TARGET 0 -60 0, follows
                        A.PnsTurned("pcf_cw_popup2start_00", life, at, face, deg);

                        if (life >= PcfPopupLoopFrom)
                        {
                            float t = life - PcfPopupLoopFrom;
                            var saved = A.MapSpace(at); // DELAY DO BEHAVIOR ME 1 / 7 600: Popup2NormalLoop_00 (LOOP) until the warning goes
                            if (face < 0)
                            {
                                GUI.matrix = GUI.matrix * Matrix4x4.TRS(
                                    at,
                                    Quaternion.identity,
                                    Vector3.one) * Matrix4x4.Scale(new Vector3(-1, 1, 1)) * Matrix4x4.TRS(
                                    -(Vector3)at,
                                    Quaternion.identity,
                                    Vector3.one);
                            }

                            if (deg != 0)
                            {
                                RotateLocal(-deg, at);
                            }

                            A.AnimaClip("pcf_cw_popup2normalloop_00", t, at, 1, 1);
                            GUI.matrix = saved;
                        }
                    }
                    else if (o.Kind == NabelObjectiveKind.ProtoScreenSlashArea)
                    {
                        float life = A.PnsLife(o), s = o.Hp > 0 ? o.Hp : 1f, deg = o.Variant;
                        var at = A.ScreenAt(o.Position, o.StartHeight);
                        PspTurned("pcf_sa_back", life, at, face, deg, s, s);                       // DRAW LAYER LEVEL -1
                        if (o.State == 0)
                        {
                            PspTurned(
                                "pcf_sa_start_00",
                                life,
                                at,
                                face,
                                deg,
                                s,
                                s);    // Loop_Slash, deleted at End (DELETE ANIMATION OBJECT)
                        }

                        PspTurned("pcf_sa_front00", life, at, face, deg, s, s);                    // DRAW LAYER LEVEL 1
                    }
                }

                for (int i = 0; i < pcfEndN; i++)
                {
                    var e = pcfEnds[i];
                    float t = (A.PresentationVisualTick - e.Start) / 60f;

                    if (t < 0 || t >= PcfPopupEndLen)
                    {
                        continue;
                    }

                    var at = A.ScreenAt(PnsOff(e.World, 0, PcfPopupDy), 0);
                    var saved = A.MapSpace(at);

                    if (e.Dir < 0)
                    {
                        GUI.matrix = GUI.matrix * Matrix4x4.TRS(
                            at,
                            Quaternion.identity,
                            Vector3.one) * Matrix4x4.Scale(new Vector3(-1, 1, 1)) * Matrix4x4.TRS(
                            -(Vector3)at,
                            Quaternion.identity,
                            Vector3.one);
                    }

                    if (e.Deg != 0)
                    {
                        RotateLocal(-e.Deg, at);
                    }

                    A.AnimaClip("pcf_cw_popup2end_00", t, at, 1, 1);
                    GUI.matrix = saved;
                }
            }

            // ---------------- per object: End's PusleLineArea_09 (outlives the object's DESTROY at 80 ms; called from PnsObjectFx's pass) ----------------
            void PcfObjectFx()
            {
                var list = A.sim.EldirObjects;

                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];

                    if (!o.Active || o.Kind != NabelObjectiveKind.ProtoScreenSlashArea || o.State != 1)
                    {
                        continue;
                    }

                    PnsAdd(
                        PnsObjKey(o, 1, 0),
                        "pcf_sa_09",
                        o.Position,
                        o.StartHeight,
                        o.StateStartTick,
                        o.Direction < 0 ? -1 : 1,
                        3,
                        o.Hp > 0 ? o.Hp : 1f,
                        o.Variant);
                }
            }
        }
    }
}
