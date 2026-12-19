using ProjectDawn.Combat;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-12 p3 B2 -- the NORMAL / COVER band of the phase-3 normal attacks (see ErgonPresenter.P3Normals.cs for sources and rules):
        //  the boss's act effects + every passive object of slots 0..12 that has a picture. Object acts -> composed clips
        //  'ergon3_po_<folder>_<action>' by the row's Cur (sim comments name the act of each Cur); times = the row's state clock (Cnt) or age.
        internal sealed partial class ErgonPresenter
        {
            // Keep short-lived effects on the map after their parent leaves. A recycled
            // row is a different object. Never keep screen coordinates across camera moves.
            struct P3Tail
            {
                public int Row, Born, Start, Facing, Detached;
                public float X, Y;
                public bool Avatar;
            }

            readonly System.Collections.Generic.List<P3Tail> p3Tails = new System.Collections.Generic.List<P3Tail>(96);
            readonly int[] p3TailStamp = new int[ErgonObjRules.Cap];
            int p3TailTick = -1, p3TailBattle = -1;

            void RememberP3Tail(RaidSimulation s, int row, bool avatar)
            {
                if (Event.current.type != EventType.Repaint) return;
                int born = s.ErgonObjField(row, ErgonObjRules.Born);
                if (p3TailStamp[row] == born + 1) return;
                p3TailStamp[row] = born + 1;
                p3Tails.Add(new P3Tail {
                    Row=row, Born=born, Start=s.ErgonObjField(row, ErgonObjRules.Cnt),
                    Facing=s.ErgonObjDir(row), X=s.ErgonObjX(row), Y=s.ErgonObjY(row), Avatar=avatar
                });
            }

            void P3DetachedFx(RaidSimulation s, float ex)
            {
                if (Event.current.type != EventType.Repaint) return;
                for (int j=p3Tails.Count-1; j>=0; --j)
                {
                    var t = p3Tails[j];
                    bool same = s.ErgonObjField(t.Row, ErgonObjRules.Born)==t.Born;
                    if (t.Avatar)
                    {
                        // The normal attachment handles the last frame while the row
                        // is present. Att_Shoot ends at 2180 ms or on the E34 cleanup.
                        if (same && s.ErgonObjKind(t.Row)==ErgonP3Obj.Avatar8) continue;
                        if (t.Detached == 0)
                        {
                            int end = t.Start + Mathf.CeilToInt(2.18f * 60f);
                            if (s.ErgonAction==ErgonP3Rules.Act8_04)
                                end = Mathf.Min(end,s.TickIndex-Mathf.FloorToInt(P3ActMs(s,s.ErgonAction)*.06f));
                            if (s.TickIndex < end) { p3Tails.RemoveAt(j); continue; }
                            t.Detached = end;
                            p3Tails[j] = t;
                        }
                        float age = (s.TickIndex - t.Detached) * (1000f/60f) + ex*1000f;
                        if (age >= 1620f) { p3Tails.RemoveAt(j); continue; }
                        if (p3Attachments != null && p3Attachments.TryGetValue(
                            "ergon3_po_attack_8_attack_8_avatar_att_shoot", out var clips))
                            P3Attached(clips,2180f+age,P3At(t.X,t.Y),t.Facing,false);
                    }
                    else
                    {
                        float age = (s.TickIndex-t.Start) * (1000f/60f) + ex*1000f - 160f;
                        if (age >= 1080f) { p3Tails.RemoveAt(j); continue; }
                        if (age < 0f) continue;
                        P3Fx(Passive+"bullet_boom_exp_bullet_explosionbulletend_09",age,P3At(t.X,t.Y+1),1);
                    }
                }
            }

            void P3DroneStart(RaidSimulation sim, int i, float st, Vector2 at)
            {
                P3Nx("ergon3_po_water_laser_chasedrone_start", st, at, 1, false, 1f);
                P3Fx(Passive+"water_laser_drone_drone_laser_start_effect_00",st-560f,
                    P3At(sim.ErgonObjX(i),sim.ErgonObjY(i)+1),1);
            }

            // Sample the same eased path as the movement rows. A tail stays where
            // its 50 ms sample was emitted, instead of following the drone head.
            readonly Vector2[] droneOrigins = new Vector2[ErgonObjRules.Cap];
            readonly int[] droneStarts = new int[ErgonObjRules.Cap];
            void P3DroneTrail(RaidSimulation s, int row, int cur, float age, float st, bool mapTarget)
            {
                if (age > 1550f || Event.current.type != EventType.Repaint) return;
                int born = s.ErgonObjField(row, ErgonObjRules.Born);
                float x = s.ErgonObjP(row,8);
                if (cur == 0)
                {
                    droneStarts[row] = born+1;
                    droneOrigins[row] = new Vector2(s.ErgonObjP(row,mapTarget ? 11 : 9), age-st);
                }
                if (droneStarts[row] != born+1) return;
                float y = droneOrigins[row].x, elapsed = age-droneOrigins[row].y;
                float dx = s.ErgonObjP(row,6) - (mapTarget ? x : 0);
                float dy = s.ErgonObjP(row,7) - (mapTarget ? y : 0);
                for (int time=50;time<=550 && time<=elapsed;time+=50)
                {
                    if (elapsed-time>=960f) continue;
                    float u=time/560f;
                    float travel=u*(2f-u);
                    P3Fx(Passive+"water_laser_drone_2dbulletdrawtail_00",elapsed-time,
                        P3At(x+dx*travel,y+dy*travel),1);
                }
            }

            void P3NormalCover(RaidSimulation sim, float ex)
            {
                if (sim.ErgonObj == null)
                {
                    return;
                }

                if (sim.TickIndex<p3TailTick || sim.ErgonP3BattleTick!=p3TailBattle)
                {
                    p3Tails.Clear();
                    System.Array.Clear(p3TailStamp,0,p3TailStamp.Length);
                    System.Array.Clear(droneStarts,0,droneStarts.Length);
                    p3TailBattle=sim.ErgonP3BattleTick;
                }
                p3TailTick=sim.TickIndex;
                P3DashTrail(sim, ex);
                P3ActFxPass(sim, false);

                for (int i = 0; i < ErgonObjRules.Cap; i++)
                {
                    int k = sim.ErgonObjKind(i);

                    if (k < ErgonP3Obj.Bullet || k > ErgonP3Obj.NormalBLast)
                    {
                        continue;
                    }

                    P3NormalRow(sim, i, k, ex);
                }
                P3DetachedFx(sim, ex);
            }

            void P3DroneAim(RaidSimulation sim, int row, Vector2 at, float stateMs)
            {
                if (Event.current.type != EventType.Repaint || !sim.ErgonDroneAim(row, out float angle, out float length))
                    return;
                float left = sim.ErgonObjP(row, 2) - stateMs;
                float hot = Mathf.Clamp01(1f - left / 250f);
                var color = Alpha(Color.Lerp(HazardClock, HazardEdge, hot), .52f + .36f * hot);
                var saved = A.MapSpace(at);
                try
                {
                    RotateLocal(-angle, at);
                    CueLine(at.x, at.y, length, 1.5f, color);
                }
                finally { GUI.matrix = saved; }
            }

            void P3NormalRow(RaidSimulation sim, int i, int k, float ex)
            {
                float x = sim.ErgonObjX(i), y = sim.ErgonObjY(i), age = sim.ErgonObjMs(i) + ex * 1000f;
                int dir = sim.ErgonObjDir(i), cur = sim.ErgonObjField(i, ErgonObjRules.Cur);
                var at = P3At(x, y);

                switch (k)
                {
                    // ---- common (RaidSimulation.ErgonP3Common.cs) ----
                    case ErgonP3Obj.Bullet:
                    {
                        if (sim.ErgonAction == ErgonP3Rules.X6E16) p3RetiringBullets.Add(new Vector3(x, y, sim.ErgonObjP(i, 4)));
                        // 109119009 bullet: Orbit_Bullet (stand) / Bullet_Slow / Bullet_Last (1340, Cnt = its tick); z = P4
                        var p = P3At(x, y, sim.ErgonObjP(i, 4));
                        if (cur == 0) P3Nx("ergon3_po_bullet_orbit_bullet", age, p, 1, true, 1f);
                        else if (cur == 1) P3Nx("ergon3_po_bullet_bullet_slow", age, p, 1, true, 1f);
                        else P3Nx("ergon3_po_bullet_bullet_last", P3RowMs(sim, i, ex), p, 1, false, 1f);
                        break;
                    }
                    case ErgonP3Obj.LineBoom:
                    {
                        // 109120195 line_boom: Line_Boom_0 / _1 (720) after Pre_Delay (the warning is in the ground band), SET CUSTOM ROTATE o:Angle
                        float pre = sim.ErgonObjP(i, 2);

                        if (age >= pre)
                        {
                            P3LineFire(cur, age - pre, P3At(x, y, sim.ErgonObjP(i, 4)), dir, sim.ErgonObjP(i, 0));
                        }

                        break;
                    }
                    case ErgonP3Obj.HoldMark:
                        // 109119284 timebomb_hold_object: Time_Bomb_Hold (+ TimeHold_Start_01 CONTACT) on the held character
                        P3Nx("ergon3_po_time_bomb_time_bomb_hold", age, at, 1, false, 1f);
                        P3Nx("ergon3_a_passiveobject_time_bomb_hold_timehold_start_01", age, at, 1, false, 1f);
                        break;

                    // ---- slots 0..6 (RaidSimulation.ErgonP3NormalsA.cs) ----
                    case ErgonP3Obj.NaAvatar0:
                    {
                        // 109123562 attack_0_avatar: Avatar_Start (760) -> Avatar_Loop (500) -> Avatar_Attack (620); SET DIRECTION REVERSE in the row
                        float st = P3RowMs(sim, i, ex);
                        if (cur == 0) P3Nx("ergon3_po_attack_0_avatar_start", st, at, dir, false, 1f);
                        else if (cur == 1) P3Nx("ergon3_po_attack_0_avatar_loop", st, at, dir, true, 1f);
                        else P3Nx("ergon3_po_attack_0_avatar_attack", st, at, dir, false, 1f);
                        break;
                    }
                    case ErgonP3Obj.NaBead1:
                    {
                        // 109119018 attack_1_bead: Bead_Start (900) -> Bead_Loop -> Bead_Drop_0 (660) -> Bead_Drop_1 (falls 400 in the row)
                        float st = cur == 0 ? age : P3RowMs(sim, i, ex);
                        if (cur == 0) P3Nx("ergon3_po_attack_1_bead_start", st, at, dir, false, 1f);
                        else if (cur == 1) P3Nx("ergon3_po_attack_1_bead_loop", st, at, dir, true, 1f);
                        else if (cur == 2) P3Nx("ergon3_po_attack_1_bead_drop_0", st, at, dir, false, 1f);
                        else P3Nx("ergon3_po_attack_1_bead_drop_1", st, at, dir, true, 1f);
                        if (cur==2 || cur==3)
                            P3Fx(Passive+"attack_1_bead_2dlaunchsphereatt_start_effect_00",
                                st+(cur==3 ? ErgonP3Rules.BeadDropStartMs : 0)-360f,P3At(x,y+1),dir);
                        break;
                    }
                    case ErgonP3Obj.NaBoom1:
                        // 109119019 attack_1_boom Boom (1440); Cnt counts hits -> age
                        P3Nx("ergon3_po_attack_1_boom", age, at, dir, false, 1f);
                        break;
                    case ErgonP3Obj.NaBoomOut1:
                        // 109120185 attack_1_boom_out Boom_Out (1550); its RING warning is in the ground band
                        P3OuterBurst(x, y, age, false);
                        break;
                    case ErgonP3Obj.NaAnimal1:
                    {
                        // 109119300 attack_1_animal: Animal_Start (640) -> Animal_Loop (SET ROTATE BY RADIAN o:Angle_Current = P4) -> Animal_End (360)
                        float st = P3RowMs(sim, i, ex);
                        if (cur == 0) P3Nx("ergon3_po_attack_1_animal_start", st, at, dir, false, 1f);
                        else if (cur == 1) P3Rot("ergon3_po_attack_1_animal_loop", st, at, dir, true, sim.ErgonObjP(i, 4));
                        else P3Nx("ergon3_po_attack_1_animal_end", st, at, dir, false, 1f);
                        break;
                    }
                    case ErgonP3Obj.NaBead2:
                    {
                        // 109120508 attack_2_bead (SET DIRECTION RIGHT): Start (900) -> Loop -> Last (960)
                        float st = cur == 0 ? age : P3RowMs(sim, i, ex);
                        if (cur == 0) P3Nx("ergon3_po_attack_2_attack_2_bead_start", st, at, 1, false, 1f);
                        else if (cur == 1) P3Nx("ergon3_po_attack_2_attack_2_bead_loop", st, at, 1, true, 1f);
                        else P3Nx("ergon3_po_attack_2_attack_2_bead_last", st, at, 1, false, 1f);
                        break;
                    }
                    case ErgonP3Obj.NaAvatar3:
                        // 109119006 attack_3_avatar: Avatar_Attack_3 (1740, DESTROY 1660)
                        P3Nx("ergon3_po_attack_3_avatar_attack_3", age, at, dir, false, 1f);
                        break;
                    case ErgonP3Obj.NaDrone:
                    {
                        // 109119031 chase_drone (A5 / A6 values): 0 Start / 1 Loop / 2 delay / 3 pre / 4 move / 5 post (Loop picture) / 6 End / 7 Off
                        float st = P3RowMs(sim, i, ex);
                        if (cur == 2) P3DroneAim(sim, i, at, st);
                        P3DroneTrail(sim,i,cur,age,st,true);
                        if (cur == 0) P3DroneStart(sim,i,st,at);
                        else if (cur == 6) P3Nx("ergon3_po_water_laser_chasedrone_end", st, at, 1, false, 1f);
                        else if (cur == 7) P3Nx("ergon3_po_water_laser_chasedrone_off", st, at, 1, true, 1f);
                        else P3Nx("ergon3_po_water_laser_chasedrone_loop", age, at, 1, true, 1f);
                        break;
                    }
                    case ErgonP3Obj.NaLaser:
                    case ErgonP3Obj.ChaseLaser:
                    {
                        // 109119032 chase_laser (SET DIRECTION RIGHT, SET ROTATE o:Current_Angle = P1): Chase_Laser -> Laser_End (360)
                        float st = P3RowMs(sim, i, ex), a = sim.ErgonObjP(i, 1);
                        P3Beam(sim, i, st, cur != 0, false, a);
                        break;
                    }
                    case ErgonP3Obj.NaDeer5:
                        // 109123375 attack_5_deer: Deer_Bullet (loop) -> Deer_Bullet_Last (400)
                        if (cur == 0) P3Nx("ergon3_po_attack_5_deer_bullet", age, at, dir, true, 1f);
                        else P3Nx("ergon3_po_attack_5_deer_bullet_last", P3RowMs(sim, i, ex), at, dir, false, 1f);
                        break;
                    case ErgonP3Obj.NaExpRing:
                    case ErgonP3Obj.ExpRing:
                    {
                        // 109120189 attack_9_exp_ring (SET DIRECTION RIGHT, OBJECT SCALE o:Size = P1, SET CUSTOM ROTATE o:Ring_Angle = B's P4):
                        //  Exp_Ring_Start (1200) -> Exp_Ring_Loop (Ring_Time) -> Exp_Ring_Last (960)
                        float st = cur == 0 ? age : P3RowMs(sim, i, ex), size = sim.ErgonObjP(i, 1);
                        float a = k == ErgonP3Obj.ExpRing ? sim.ErgonObjP(i, 4) : 0f;
                        size = size > 0f ? size : 1f;
                        if (cur == 0) P3Rot("ergon3_po_attack_9_exp_ring_start", st, at, 1, false, a, size);
                        else if (cur == 1) P3Rot("ergon3_po_attack_9_exp_ring_loop", st, at, 1, true, a, size);
                        else P3Rot("ergon3_po_attack_9_exp_ring_last", st, at, 1, false, a, size);
                        break;
                    }

                    // ---- slots 7..12 (RaidSimulation.ErgonP3NormalsB.cs) ----
                    case ErgonP3Obj.BigLaser:
                    {
                        // 109120193 attack_7_laser: Big_Laser_Warning (Warning_Time) -> Start (1740) -> Loop (Laser_Time) -> End (1200); RECT angle 0
                        float st = P3RowMs(sim, i, ex);
                        // The attached flower enters its closing animation 500 ms
                        // before Start and remains visible during the opening blast.
                        float closeAge = age - (sim.ErgonObjP(i, 1) - 500f);
                        if (closeAge < 0f)
                            P3Fx(Passive+"attack_7_biglaser_warningbiglaser_00",age,at,dir,true);
                        else if (closeAge < 1540f)
                            P3Fx(Passive+"attack_7_biglaser_warningbiglaser_last_00",closeAge,at,dir);
                        if (cur == 0) P3Nx("ergon3_po_attack_7_big_laser_warning", st, at, dir, false, 1f);
                        else if (cur == 1) P3Nx("ergon3_po_attack_7_big_laser_start", st, at, dir, false, 1f);
                        else if (cur == 2) P3Nx("ergon3_po_attack_7_big_laser_loop", st, at, dir, true, 1f);
                        else P3Nx("ergon3_po_attack_7_big_laser_end", st, at, dir, false, 1f);
                        break;
                    }
                    case ErgonP3Obj.Drone:
                    {
                        // 109119031 chase_drone (A7 values): 0 Start / 1 Loop / 2 Pre / 3 Move / 4 Post (Loop picture) / 5 End (1200)
                        float st = P3RowMs(sim, i, ex);
                        P3DroneTrail(sim,i,cur,age,st,false);
                        if (cur == 0) P3DroneStart(sim,i,st,at);
                        else if (cur == 5) P3Nx("ergon3_po_water_laser_chasedrone_end", st, at, 1, false, 1f);
                        else P3Nx("ergon3_po_water_laser_chasedrone_loop", age, at, 1, true, 1f);
                        break;
                    }
                    case ErgonP3Obj.MeteorMgr:
                    {
                        // 109119287 attack_8_meteor_manager: Start (960) -> Loop -> End (960)
                        float st = P3RowMs(sim, i, ex);
                        if (cur == 0) P3Nx("ergon3_po_attack_8_attack_8_meteor_manager_start", st, at, 1, false, 1f);
                        else if (cur == 1) P3Nx("ergon3_po_attack_8_attack_8_meteor_manager_loop", st, at, 1, true, 1f);
                        else P3Nx("ergon3_po_attack_8_attack_8_meteor_manager_end", st, at, 1, false, 1f);
                        break;
                    }
                    case ErgonP3Obj.MeteorWarn:
                        if (cur == 0) meteorFlights.Add(i);
                        else DrawP3MeteorImpact(sim, i, at, P3RowMs(sim, i, ex));
                        break;
                    case ErgonP3Obj.Avatar8:
                    {
                        // 109119292 attack_8_avatar: Start (1120) -> Wait -> Wait_Shoot -> Att_Shoot (2180)
                        float st = cur == 0 ? age : P3RowMs(sim, i, ex);
                        if (cur == 0) P3Nx("ergon3_po_attack_8_attack_8_avatar_start", st, at, dir, false, 1f);
                        else if (cur == 1) P3Nx("ergon3_po_attack_8_attack_8_avatar_wait", st, at, dir, true, 1f);
                        else if (cur == 2) P3Nx("ergon3_po_attack_8_attack_8_avatar_wait_shoot", st, at, dir, true, 1f);
                        else
                        {
                            P3Nx("ergon3_po_attack_8_attack_8_avatar_att_shoot", st, at, dir, false, 1f);
                            RememberP3Tail(sim,i,true);
                        }
                        break;
                    }
                    case ErgonP3Obj.Staff8:
                        // 109119290 attack_8_staff (FIX RIGHT, SET CUSTOM ROTATE o:Shoot_Angle + 90)
                        float shotAngle = sim.ErgonObjP(i, 0);
                        P3Rot(Passive+"attack_8_staff_ex3_2_backloop_00", age, P3At(x,y-1), 1, false, shotAngle);
                        P3Rot("ergon3_po_attack_8_attack_8_staff", age, at, 1, true, shotAngle + 90f);
                        P3Rot(Passive+"attack_8_staff_ex3_2_effect_00", age, P3At(x,y+1), 1, false, shotAngle);
                        break;
                    case ErgonP3Obj.ExpBullet:
                        // 109119279 boombullet: Bullet_Boom_Loop -> Bullet_Boom_End (560)
                        if (cur == 0) P3Nx("ergon3_po_bullet_boom_bullet_boom_loop", age, at, 1, false, 1f);
                        else
                        {
                            float st = P3RowMs(sim,i,ex);
                            P3Nx("ergon3_po_bullet_boom_bullet_boom_end",st,at,1,false,1f);
                            P3Fx(Passive+"bullet_boom_exp_bullet_bullet_end_warning",st,P3At(x,y+1),1);
                            if (st >= 160f) RememberP3Tail(sim,i,false);
                        }
                        break;
                    case ErgonP3Obj.Avatar9:
                    {
                        // 109120190 attack_9_avatar: Avatar_00 (900) -> Avatar_01 (820) -> Avatar_02 (1120)
                        float st = P3RowMs(sim, i, ex);
                        P3Nx(cur == 0 ? "ergon3_po_attack_9_avatar_00" : cur == 1 ? "ergon3_po_attack_9_avatar_01" : "ergon3_po_attack_9_avatar_02",
                            st, at, dir, false, 1f);
                        break;
                    }
                    case ErgonP3Obj.Deer:
                    {
                        // 109120525 attack_10_avatar (SET ROTATE BY RADIAN o:Angle = P3): Deer_Bullet -> Deer_Bullet_Last (400)
                        float a = sim.ErgonObjP(i, 3);
                        if (cur == 0) P3Rot("ergon3_po_attack_10_deer_bullet", age, at, dir, true, a);
                        else P3Rot("ergon3_po_attack_10_deer_bullet_last", P3RowMs(sim, i, ex), at, dir, false, a);
                        break;
                    }
                    case ErgonP3Obj.StaffStart11:
                        // 109119030 attack_11_staff_start (DESTROY 500)
                        P3Nx("ergon3_po_attack_11_attack_11_staff_start", age, at, dir, false, 1f);
                        break;
                    case ErgonP3Obj.Staff11:
                    {
                        // 109119277 attack_11_staff (SET CUSTOM ROTATE o:My_Angle = P3): Rotate -> Return / Return_Limit (380)
                        float st = cur == 0 ? age : P3RowMs(sim, i, ex), a = sim.ErgonObjP(i, 3);
                        if (cur == 0) P3Rot("ergon3_po_attack_11_attack_11_staff_rotate", st, at, dir, true, a);
                        else P3Rot(cur == 1 ? "ergon3_po_attack_11_attack_11_staff_return" : "ergon3_po_attack_11_attack_11_staff_return_limit",
                            st, at, dir, false, a);
                        break;
                    }
                    case ErgonP3Obj.Staff12:
                    {
                        // 109120522 attack_12_staff: Rotate -> Return (1400)
                        float st = cur == 0 ? age : P3RowMs(sim, i, ex);
                        if (cur == 0) P3Nx("ergon3_po_attack_12_attack_12_staff_rotate", st, at, dir, true, 1f);
                        else P3Nx("ergon3_po_attack_12_attack_12_staff_return", st, at, dir, false, 1f);
                        break;
                    }
                    case ErgonP3Obj.SplitStaff:
                    {
                        // 109120523 attack_12_staff_split (FIX RIGHT, SET ROTATE BY RADIAN o:Start_Angle + 90): Start (1000) -> Rotate (1500)
                        float st = cur == 0 ? age : P3RowMs(sim, i, ex), a = sim.ErgonObjP(i, 0) + 90f;
                        if (cur == 0) P3Rot("ergon3_po_attack_12_attack_12_splitstaff_start", st, at, 1, false, a);
                        else P3Rot("ergon3_po_attack_12_attack_12_splitstaff_rotate", st, at, 1, true, a);
                        break;
                    }
                }
            }
        }
    }
}
