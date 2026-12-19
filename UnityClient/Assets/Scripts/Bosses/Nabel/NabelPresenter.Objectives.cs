using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        internal sealed partial class NabelPresenter
        { // phase 5i: moved from RaidDemoApp
            void DrawNabelObjectives()
            {
                if (!A.sim.IsNabel)
                {
                    return;
                }

                var view = GUI.matrix;
                A.ApplyNabelCamera(A.NabelCombatZoom);
                float saved = A.partySkillOpacity;
                A.partySkillOpacity = 1;
                GUI.matrix = view;
                A.AnimaView.DrawAnimaSecondClone();
                A.AnimaView.DrawAnimaFindSub();
                A.AnimaView.DrawAnimaSurviveEvents(false);
                A.ApplyNabelCamera(A.NabelCombatZoom);

                foreach (var o in A.sim.NabelObjectives)
                {
                    if (!o.Active || o.RoomId != A.ViewedRoom)
                    {
                        continue;
                    }

                    if (A.BossViews.Objective(o))
                    {
                        continue; // phase 5 boss slot (Eldir v133 Scan_Survival walls)
                    }

                    if (A.AnimaView.DrawAnimaFirstObjective(o))
                    {
                        continue;
                    }

                    if (A.AnimaView.DrawAnimaFindObjective(o))
                    {
                        continue;
                    }

                    if (A.AnimaView.DrawAnimaSurviveObjective(o))
                    {
                        continue;
                    }

                    if (A.AnimaView.DrawAnimaScreenObjective(o))
                    {
                        continue;
                    }

                    if (A.DrawNabelCorridorObjective(o))
                    {
                        continue;
                    }

                    Vector2 position = o.Kind == NabelObjectiveKind.Dice
                        ? (Vector2)RaidSimulation.AnimaOrbitPosition(
                            o.OwnerId,
                            A.sim.Players.Count,
                            A.PresentationVisualTick,
                            A.sim.NabelMechanicStartTick)
                        : (Vector2)o.Position;
                    var at = A.ScreenPoint(position);
                    string kind = o.Kind.ToString();

                    if (A.AnimaView.DrawAnimaSecondCube(o, at))
                    {
                        continue; // source cube_defense art, no Dawn label
                    }

                    Color color = o.OwnerId == A.net.LocalPlayerId ? A.gold : new Color(.4f, .85f, 1);
                    float ringScale = kind == "Dice" ? 1.5f : 1f;
                    TintTexture(
                        A.ring,
                        new Rect(at.x - 45 * ringScale, at.y - 23 * ringScale, 90 * ringScale, 46 * ringScale),
                        WithAlpha(color, .85f));

                    if (kind == "Dice")
                    {
                        // The source footage shows the yellow polyhedron floating above its floor
                        // marker. Keep the ring on the server's actual XY hit location.
                        var floating = at - new Vector2(0, 70);
                        float animationTime = A.sim.Elapsed * (10f / 9f); // 16 source frames per 900 ms.
                        A.DrawEffect("anima2_cube", animationTime, floating, 2.25f, 1, Color.white, true);
                        A.DrawEffect("anima2_cube_glow", animationTime, floating, 2.25f, 1, Color.white, true);
                    }
                    else if (kind == "SecurityTower")
                    {
                        A.DrawEffect("eldir2_tower", A.sim.Elapsed, at, .65f, 1, Color.white, true);
                    }
                    else if (kind == "DirectionNode")
                    {
                        A.DrawEffect("anima2_ground_mark", A.sim.Elapsed, at, .45f, 1, WithAlpha(Color.white, .7f), true);
                    }
                    // The researcher source has not been identified. Keep its explicit marker
                    // and label rather than silently drawing an unrelated security-tower core.
                    else
                    {
                        A.DrawEffect("eldir2_researcher", A.sim.Elapsed, at, .65f, 1, Color.white, true);
                    }

                    string name = kind == "Dice"
                        ? "회전 큐브에 부채꼴을 유도"
                        : kind == "DirectionNode" ? "방향 표식" : kind == "SecurityTower" ? "보안탑 · 공격으로 파괴" : "연구원 · 등을 돌려 유도";
                    A.Label(new Rect(at.x - 115, at.y - 120, 230, 28), name, 15, color, true, TextAnchor.MiddleCenter);

                    if (o.OwnerId >= 0)
                    {
                        A.Label(
                            new Rect(at.x - 110, at.y - 146, 220, 24),
                            o.OwnerId == A.net.LocalPlayerId ? "내 담당 표식" : "파티원 담당 표식",
                            13,
                            color,
                            false,
                            TextAnchor.MiddleCenter);
                    }

                    if (o.MaxHp > 0)
                    {
                        Fill(new Rect(at.x - 40, at.y - 88, 80, 5), Color.black);
                        Fill(new Rect(at.x - 40, at.y - 88, 80 * Mathf.Clamp01(o.Hp / o.MaxHp), 5), color);
                    }
                }

                foreach (var e in A.sim.Events)
                {
                    if (e.RoomId == A.ViewedRoom
                        && e.Kind == "NabelObjectiveBroken"
                        && e.Age < FxSpan(.7f)
                        && !(A.sim.NabelStage == 0 && A.sim.NabelBossPhase == 1))
                    {
                        using (A.FxSlow())
                        {
                            A.DrawEffect(
                                A.sim.NabelStage == 0
                                    ? (A.sim.NabelBossPhase == 1 ? "anima1_tracker_break" : "anima2_cube_explosion")
                                    : "eldir_electric_sphere",
                                e.Age,
                                A.ScreenPoint(e.Position),
                                .6f,
                                1,
                                Color.white,
                                false);
                        }
                    }
                }

                foreach (var e in A.sim.Events)
                {
                    if (e.RoomId == A.ViewedRoom && e.Age < FxSpan(2f))
                    {
                        using (A.FxSlow())
                        {
                            A.AnimaView.DrawAnimaOriginalEvent(e); // 2026-12-03 effect playback rate
                        }
                    }
                }

                foreach (var o in A.sim.NabelObjectives)
                {
                    if (o.RoomId == A.ViewedRoom && !o.Active && o.State == 2 && o.OwnerId >= 0 && o.OwnerId < A.sim.Players.Count &&
                             (o.Kind == NabelObjectiveKind.AnimaSplitPickup || o.Kind == NabelObjectiveKind.AnimaPickup) &&
                             // v174 (live run: the mark stayed on its player through the whole groggy): attack_8 groogy_before.act FRAME 0 destroys the
                             //  TARGET marks (passive 109128880 is in its [IS INDEX] list), so they end with the split's success
                             !(o.Kind == NabelObjectiveKind.AnimaSplitPickup
                                 && (A.sim.NabelMechanicKind == 8 ? A.sim.NabelMechanicPulse == -2 : A.sim.NabelMechanicVulnerable)))
                    {
                        A.AnimaClip(
                            "split_target_loop",
                            A.AnimaView.AnimaStateAge(o),
                            A.ScreenPoint(A.sim.Players[o.OwnerId].Position),
                            .7f,
                            .7f);
                    }
                }

                A.partySkillOpacity = saved;
                GUI.matrix = view;
                A.BossViews.ObjectiveHud();
                A.AnimaView.DrawAnimaSplitCount(); // phase 5 boss slot (Eldir v133 Scan_Survival value + gauge)
                                                   // The source phase-one footage uses its boss HUD and in-world art, rather than
                                                   // an additional large instructional sentence covering the action.
                if (A.sim.NabelMajorMechanicActive
                    && A.sim.NabelMechanicKind != 6
                    && A.sim.NabelMechanicKind != 10
                    && !(A.sim.NabelStage == 0 && A.sim.NabelBossPhase == 1)
                    && !A.AnimaView.AnimaSecondCubeActive
                    && !A.AnimaView.AnimaFindActive
                    && !A.AnimaView.AnimaScreenActive)
                {
                    string[] hints =
                    {
                        "회전 큐브에 부채꼴 유도 · 붉은 영역이 차기 전에 이탈",
                        "자신의 표식을 지정 지점에 유도",
                        "표식은 바깥으로 · 파동은 점프로",
                        "연구원을 등지고 폭발 지점으로 유도",
                        "보안탑 파괴 · 마지막 폭발에서 이탈",
                        "지상 파동은 점프 · 흰 빛은 Tab 패링"
                    };
                    string hint = A.sim.NabelMechanicKind == 8
                        ? "구체 2개씩 · 세로 공격에 유도하거나 보라 착지에 Tab"
                        : A.sim.NabelMechanicKind == 9
                            ? (A.sim.NabelMechanicPulse == 0 ? "빨강 제거 → 노랑 설치 · 11시와 5시 연결" : "노란 길을 11시부터 건너 5시에서 베리어 획득")
                            : A.sim.NabelMechanicKind == 7
                                ? "초록 주사위 획득 → 내 번호의 큰 큐브로 유도 · 파동은 점프/Tab"
                                : hints[Mathf.Clamp(A.sim.NabelMechanicKind, 0, hints.Length - 1)];
                    int deadline = A.sim.NabelMechanicEndTick;

                    if (A.sim.NabelMechanicKind == 7)
                    {
                        deadline = A.sim.NabelMechanicStartTick + RaidSimulation.AnimaTrackerIntroTicks + RaidSimulation.AnimaTrackerLimitTicks;
                    }

                    if (A.sim.NabelMechanicKind == 9)
                    {
                        deadline = A.sim.NabelMechanicPulse == 0
                            ? A.sim.NabelMechanicStartTick + RaidSimulation.AnimaPathBuildTicks
                            : A.sim.NabelMechanicNextPulse;
                    }

                    A.Label(
                        new Rect(230, 205, 820, 30),
                        hint + "  " + A.sim.NabelMechanicProgress + " / " + A.sim.NabelMechanicRequired + "  ·  " + Mathf.Max(
                            0,
                            (deadline - A.sim.TickIndex) / 60f)
                            .ToString("0.0") + "초",
                        17,
                        A.gold,
                        true,
                        TextAnchor.MiddleCenter);
                }

                if (A.sim.NabelVulnerableUntilTick > A.sim.TickIndex)
                {
                    A.Label(
                        new Rect(300, 195, 680, 35),
                        "파훼 성공 · 받는 피해 " + Mathf.RoundToInt(A.sim.NabelVulnerableRate * 100f) + "%  " + ((A.sim.NabelVulnerableUntilTick - A.sim.TickIndex) / 60f).ToString("0.0") + "초",
                        23,
                        new Color(.6f, 1, .85f),
                        true,
                        TextAnchor.MiddleCenter);
                }

                var local = A.sim.Players[A.net.LocalPlayerId];

                if (local.NabelClashDamageUntilTick > A.sim.TickIndex)
                {
                    A.Label(
                        new Rect(370, 345, 540, 28),
                        "격돌 성공 · 내 데미지 +20%  " + ((local.NabelClashDamageUntilTick - A.sim.TickIndex) / 60f).ToString("0.0") + "초",
                        18,
                        new Color(.6f, 1, .85f),
                        true,
                        TextAnchor.MiddleCenter);
                }
            }
        }
    }
}
