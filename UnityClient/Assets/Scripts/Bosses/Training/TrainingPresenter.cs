using ProjectDawn.Bosses;
using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        // 2026-12-08 수련의 방 (raid content 3, RaidSimulation.Training.cs): the sandbag in the boss slot.
        //  Original: monster 107010505 sandbag.mob, Monster/Sandbag/Sandbag.img 57 frames, 80 ms a frame, [IMAGE POS] -213 -380
        //  (Tools/ImportTrainingRoomArt.py -> Resources/TrainingRoom: training_sandbag_stay 0..3, front_0 4..10, back_0 11..17,
        //  front_1 18..31, back_1 32..45, last 46..56). Proc.act plays Front / Back by the attacker's side.
        //  Registered first in BossViews: its MainBody returns true, so the Bakal body and the legacy boss sprite are not drawn.
        //  미확인 (Research/training-room-20261208/REPORT.md): which way the sandbag faces (drawn unflipped: Front = hit from the right
        //  side of the screen), the damage rule that picks Front_1 / Back_1 (not played), the Last clip's trigger (not played).
        internal sealed class TrainingPresenter : BossPresenterBase
        {
            readonly RaidDemoApp A;
            bool artLoaded;
            int hitTick = int.MinValue;
            float hitAt = -10f;
            bool hitFront = true;
            int seq = -1;
            const float ReactSeconds = 7 * .08f;
            internal TrainingPresenter(RaidDemoApp app) : base(app.BossQa)
            {
                A = app;
            }
            public override string Name
            {
                get
                {
                    return "Training";
                }
            }
            void LoadArt()
            {
                if (artLoaded)
                {
                    return;
                }
                artLoaded = true;
                var doc = Resources.Load<TextAsset>("TrainingRoom/manifest");
                if (doc == null)
                {
                    Debug.LogError("[TRAINING] Resources/TrainingRoom/manifest missing (Tools/ImportTrainingRoomArt.py)");
                    return;
                }
                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                {
                    A.fx[e.id] = e;
                    A.SheetSoon(e);
                }
            }
            // the newest hit on the sandbag in the event list restarts the reaction clip (events age out after 1.6 s)
            void ReadHits()
            {
                var sim = A.sim;
                int newest = hitTick;
                bool front = hitFront;
                foreach (var e in sim.Events)
                {
                    if (e.Kind != "Damage" || e.TargetId >= 0)
                    {
                        continue;
                    }
                    int tick = sim.TickIndex - Mathf.RoundToInt(e.Age / RaidSimulation.FixedStep);
                    if (tick <= newest)
                    {
                        continue;
                    }
                    newest = tick;
                    var from = A.PlayerById(e.SourceId);
                    front = from == null || from.Position.x >= sim.Boss.Position.x;
                }
                if (newest != hitTick)
                {
                    // a roll-back may bring the tick counter below the remembered one: start over from what is listed now
                    hitTick = newest;
                    hitFront = front;
                    hitAt = Time.time;
                }
                else if (hitTick > sim.TickIndex)
                {
                    hitTick = int.MinValue;
                }
            }
            public override bool MainBody(Vector2 at)
            {
                if (A.sim == null || !A.sim.IsTraining)
                {
                    return false;
                }
                LoadArt();
                // 2026-12-09 소환 / 제거: nothing while no monster is summoned; 황금 샌드백 (GoldSandbag.img, the same clips); an emptied
                //  finite gauge plays Last once (PROJECT RULE: the original trigger of Last is 미확인) before the body goes.
                var tr = A.sim.Training;
                int kind = tr[RaidSimulation.TrKind];
                if (kind == 0)
                {
                    hitAt = -10f;
                    return true;
                }
                string body = kind == 2 ? "training_goldsandbag_" : "training_sandbag_";
                if (tr[RaidSimulation.TrDeadTick] > 0)
                {
                    float dead = Mathf.Max(0, A.sim.TickIndex - tr[RaidSimulation.TrDeadTick]) * RaidSimulation.FixedStep;
                    A.DrawEffect(body + "last", dead, at, 1f, 1, Color.white, false);
                    return true;
                }
                if (tr[RaidSimulation.TrSeq] != seq)
                {
                    seq = tr[RaidSimulation.TrSeq];
                    hitTick = A.sim.TickIndex; // hits listed from the monster before are not this one's
                    hitAt = -10f;
                }
                ReadHits();
                float since = Time.time - hitAt;
                if (since >= 0 && since < ReactSeconds)
                {
                    A.DrawEffect(body + (hitFront ? "front_0" : "back_0"), since, at, 1f, 1, Color.white, false);
                }
                else
                {
                    A.DrawEffect(body + "stay", Time.time, at, 1f, 1, Color.white, true);
                }
                return true;
            }
        }
        TrainingPresenter trainingView;
        internal TrainingPresenter TrainingView
        {
            get
            {
                return trainingView ?? (trainingView = new TrainingPresenter(this));
            }
        }
    }
}
