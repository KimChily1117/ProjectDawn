using System.Collections;
using Google.Protobuf.Protocol;
using UnityEngine;

namespace ProjectDawn.App
{
    // Matching window + countdown. An S_SceneMove that arrives while the countdown still runs is kept here and
    // delivered (as if it had just arrived) when the countdown ends.
    public sealed class MatchingState : AppStateBase
    {
        S_SceneMove held;
        Coroutine waiter;

        public MatchingState(AppContext c) : base(c) { }

        public override FlowStateId Id
        {
            get
            {
                return FlowStateId.Matching;
            }
        }

        public override string RequiredScene
        {
            get
            {
                return "DawnTown";
            }
        }

        public override string LegacyName
        {
            get
            {
                return "Matching";
            }
        }

        // 4.9 follow-up 5: the town stays drawn behind the original matching window (Hud UI layer); then the window's row faces and the
        //  original countdown ANIs (RaidDemoApp.UiFlow.cs FlowDrawMatching).
        public override GuiResult OnGUI()
        {
            var result = App.FlowDrawTown();
            App.FlowDrawMatching();
            return result;
        }

        public override void Enter(bool audit)
        {
            held = null;
            base.Enter(audit);
        }

        public override void Exit()
        {
            held = null;

            if (waiter != null)
            {
                Flow.StopCoroutine(waiter);
            }

            waiter = null;
            base.Exit();
        }

        public void Hold(S_SceneMove move)
        {
            if (held != null)
            {
                return;
            }

            held = move.Clone();
            waiter = Flow.StartCoroutine(WaitCountdown());
        }

        IEnumerator WaitCountdown()
        {
            while (Flow.Is(FlowStateId.Matching) && App.FlowMatchingCountdownActive)
            {
                yield return null;
            }

            var move = held;
            held = null;
            waiter = null;

            if (move != null && Flow.Is(FlowStateId.Matching))
            {
                App.FlowRecord("MatchingCountdownEnd");
                App.FlowReplayPacket(move);
            }
        }
    }
}
