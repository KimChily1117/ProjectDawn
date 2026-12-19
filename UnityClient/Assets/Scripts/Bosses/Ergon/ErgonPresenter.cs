using ProjectDawn.Bosses;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-11 깨어난 숲 (극) phase-1 skeleton (raid content 4, RaidSimulation.Ergon.cs; Research/ergon-extreme-20261211/skeleton).
        //  The boss slot draws 은자 에르곤 (ergon_phase_1.mob, monster 109016918) standing in Stay.ani (Tools/ImportErgonArt.py ->
        //  Resources/Ergon: 12 frames x 120 ms of HermitErgon_01_chara.img, [IMAGE POS] -300 -463, [RGBA] 156 156 156 255).
        //  PROJECT RULE (skeleton): the .mob [waiting action] is Stay_Nobox.act whose ANI is drawn with [RGBA] alpha 0 and the .mob has
        //  [init visible hide] -- the original keeps the body hidden until its AI shows it (미확인 how / when). The skeleton draws the visible
        //  Stay.ani (Stay.act BASE ANI, the one carrying the [DAMAGE BOX]) so the boss can be seen and hit. The Stay.act [SUB ANI] layers
        //  (Common_Stone_0_1 / Common_Stone_0 / Common_Stone_1 / Stay_Ora / Stay_Ora_01) are not drawn.
        //  2026-12-11 stage 1 (Research/ergon-extreme-20261211/stage1/STAGE1.md): the body clip = RaidSimulation.ErgonAction (Stay / Move /
        //  Incoming_Extreme / Rest / Rest_Short / Attack_Normal_1,3,4,5,7,8,9 BASE ANIs), its clock ErgonActionSeconds, the facing ErgonFacing
        //  (the sim's PROJECT RULE: face the target when idle / at an attack start, N3 / N7 f15 turn); hidden while ErgonHidden. The art is
        //  drawn unflipped when facing right (the engine's default object direction). Objects / warnings: ErgonPresenter.Objects.cs.
        //  Phase 5 layout (Docs/architecture/client-skeleton-20261204.md, 5단계): nested presenter, slot MainBody (DrawBoss, inside the actor
        //  pass Boss actor: DrawEffect becomes PartViews like the Bakal original body), registered before Bakal in CreateBossViews so
        //  neither the Bakal body nor the legacy boss sprite is drawn. No QA switches here (IBossQaHooks only; none needed yet).
        //  The room camera / floor / music / HUD feed are not the presenter's (Raid/Ergon/RaidDemoApp.ErgonRoom.cs, FloorView, Sound, UiHud).
        internal sealed partial class ErgonPresenter : BossPresenterBase
        {
            readonly RaidDemoApp A;
            bool artLoaded;
            static readonly Color StayTint = new Color(156f / 255f, 156f / 255f, 156f / 255f, 1f); // Stay.ani [RGBA] 156 156 156 255

            internal ErgonPresenter(RaidDemoApp app) : base(app.BossQa)
            {
                A = app;
            }

            public override string Name
            {
                get
                {
                    return "Ergon";
                }
            }

            void LoadArt()
            {
                if (artLoaded)
                {
                    return;
                }

                artLoaded = true;
                var doc = Resources.Load<TextAsset>("Ergon/manifest");

                if (doc == null)
                {
                    Debug.LogError("[ERGON] Resources/Ergon/manifest missing (Tools/ImportErgonArt.py)");
                    return;
                }

                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                {
                    A.fx[e.id] = e;
                    A.SheetSoon(e);
                }

                // 2026-12-12 phase 2 stage 1 (Tools/ImportErgonP2Art.py): the phase-2 BASE ANIs ("ergon2_*"), phase 1's Last_PhaseShift
                //  ("ergon_last_phaseshift") and the moon-object ANIs. Registered only (sheets read when first drawn).
                var p2 = Resources.Load<TextAsset>("Ergon/manifest_p2");

                if (p2 == null)
                {
                    Debug.LogWarning("[ERGON] Resources/Ergon/manifest_p2 missing (Tools/ImportErgonP2Art.py): phase 2 draws the phase-1 stay");
                }
                else
                {
                    foreach (var e in JsonUtility.FromJson<BkDoc>(p2.text).effects)
                    {
                        A.fx[e.id] = e;
                    }
                }

                // p1done: the composed full-stack clips (Tools/ImportErgonLayers.py, "_full" ids: SUB ANI / ALS layers / engine shaders baked,
                //  premultiplied). Register all clips, queue only the common P1 impact sheets and measured cold loads.
                var layers = Resources.Load<TextAsset>("Ergon/manifest_layers");

                if (layers == null)
                {
                    Debug.LogWarning("[ERGON] Resources/Ergon/manifest_layers missing (Tools/ImportErgonLayers.py): BASE-only clips");
                    return;
                }

                foreach (var e in JsonUtility.FromJson<BkDoc>(layers.text).effects)
                {
                    e.resource = ErgonAtlasPlan.SharedResource(e.resource);
                    A.fx[e.id] = e;
                }
                var p3 = Resources.Load<TextAsset>("Ergon/manifest_p3");
                if (p3 != null)
                {
                    foreach (var entry in JsonUtility.FromJson<BkDoc>(p3.text).effects)
                        A.fx[entry.id] = entry;
                }
                QueueImpactArt();
            }

            // the clip of an action = ErgonRules.Act.Clip (Tools/ImportErgonArt.py CLIPS; stage 2 adds the normal-pool picks and Neutralize)
            static string ErgonClip(int act) => ErgonRules.Get(act)?.Clip ?? "ergon_stay";

            // stage 2 (coordinator shot 07): while the body is hidden ([init visible hide] + Incoming_Extreme before f3 SET VISIBILITY 1,
            //  N4 / OnePiece NAME HIDE) the whole boss actor is skipped, so the shadow (RaidDemoApp.DrawBoss world_actor_shadow) is not drawn
            //  without its body either. The original's shadow while hidden is 미확인; body and shadow are kept consistent (PROJECT RULE).
            public override bool BossActor()
            {
                var sim = A.sim;
                return sim != null && sim.IsErgon && sim.Boss.Hp > 0 && sim.ErgonHidden;
            }

            public override bool MainBody(Vector2 at)
            {
                var sim = A.sim;

                if (sim == null || !sim.IsErgon)
                {
                    return false;
                }

                LoadArt();

                // HP reaches zero at the start of the 3.5 s exit, not its end.
                if (sim.ErgonP3InLast && sim.ErgonAction == ErgonP3Rules.ActLast && sim.Mode == EncounterMode.Fighting)
                {
                    return P3Body(sim, at);
                }

                if (sim.Boss.Hp <= 0 && !sim.ErgonShifting)
                {
                    return true; // The two inter-phase actions remain visible until their direct move.
                }

                if (sim.ErgonHidden)
                {
                    return true; // N4 f37..f52 / OnePiece f6 .. _3 f2 NAME HIDE, Incoming before f3 SET VISIBILITY 1
                }

                if (sim.ErgonPhase3)
                {
                    return P3Body(sim, at); // 2026-12-12 p3: the composed phase-3 bodies (ErgonPresenter.P3.cs)
                }
                if (sim.ErgonGiant)
                {
                    GiantBossBody(sim, at); // 2026-12-12 p2 giant: E20 / E21 bodies + magatama (ErgonPresenter.P2Giant.cs)
                    return true;
                }
                if (sim.ErgonGiantLast)
                { // 2026-12-12 p2 giant: E155 etc_155.act (changebody2pto3p_01 giantlast + SUB, 10930 ms) composed clip, not the Codex "ergon2_last" x2
                    ErFull("ergon2_etc_155_full", sim.ErgonActionSeconds + A.PresentationExtrapolation(), at, sim.ErgonFacing, false);
                    return true;
                }

                if (ErgonFailBodyDeferred(sim, at))
                {
                    return true; // 2026-12-12 p2 stage 4: E33 / E34 CHANGE LAYER COVER 3 -> drawn over the black (ErgonPresenter.P2Mains2.cs)
                }

                // stage 1: the clip of the AI's current action (Tools/ImportErgonArt.py CLIPS), its own clock, the sim's facing
                int act = sim.ErgonAction;
                string clip = ErgonClip(act);
                var def = ErgonRules.Get(act);
                bool loop = def == null || def.Loop;
                // frame-0 [RGBA] of each ANI (incoming 255, the rest 156); 2026-12-12 phase-2 clips (ids >= 1000, the shift included) carry their
                //  per-frame [RGBA] baked premultiplied (Tools/ImportErgonP2Art.py) -> no tint
                var tint = act == ErgonRules.ActIncoming || act >= 1000 ? Color.white : StayTint;
                float t = sim.ErgonActionSeconds + A.PresentationExtrapolation();

                // p1done: the action's composed clip (BASE + SUB ANI + ALS layers, per-frame [RGBA] baked -> no StayTint) when imported
                string full = clip + "_full";

                if (A.fx.ContainsKey(full) && A.DrawEffect(full, t, at, A.NfK(full), sim.ErgonFacing, A.BossContactTint(), loop))
                {
                    return true;
                }

                if (!A.DrawEffect(clip, t, at, 1f, sim.ErgonFacing, tint * A.BossContactTint(), loop))
                {
                    A.DrawEffect("ergon_stay", t, at, 1f, sim.ErgonFacing, StayTint * A.BossContactTint(), true); // art not imported yet
                }

                return true;
            }
        }
    }
}
