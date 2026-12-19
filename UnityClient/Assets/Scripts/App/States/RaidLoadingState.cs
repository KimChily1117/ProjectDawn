using System.Collections;
using System.Linq;
using Google.Protobuf;
using Google.Protobuf.Protocol;
using ProjectDawn.Combat;
using UnityEngine;

namespace ProjectDawn.App
{
    // The raid loading screen state (phase 4a): everything between "the server moved us to a raid room" and "the raid started".
    //  - Prepare: atlas preload up to the loading deadline, Muse warm-up, Nabel music (the control flow is here, the pool / warm-up
    //    code it calls stays in RaidDemoApp behind the Flow* bridge).
    //  - PrepareReady + the C_SceneReady send are the Ready action of the S_SceneMove row (FlowPacket hands them to the transition).
    //  - OnRaidStart: the S_RaidStart packet: round bookkeeping, snapshot logs, raid view reset, then the RaidStart event (row 13).
    public sealed class RaidLoadingState : AppStateBase
    {
        public RaidLoadingState(AppContext c) : base(c) { }

        public override FlowStateId Id
        {
            get
            {
                return FlowStateId.RaidLoading;
            }
        }

        public override string RequiredScene
        {
            get
            {
                return "Demo";
            }
        }

        public override string LegacyName
        {
            get
            {
                return "RaidLoading";
            }
        }

        // 2026-12-06 no-loading entry: after a black hold that ran out (a slow member), the party loading cards instead of the town drawing.
        public override GuiResult OnGUI()
        {
            if (App.FlowSeamlessCards)
            {
                App.FlowDrawLoading();
                return GuiResult.Done;
            }

            return App.FlowDrawTown();
        }

        // v162 / 2026-11-21: atlas preload up to the loading deadline, Muse warm-up, Nabel music (frame for frame as the old FlowRaidLoadingPrepare).
        public override IEnumerator Prepare(FlowArgs args)
        {
            PrepareScene();

            if (App.FlowSeamlessEntry)
            {
                var seamless = PrepareSeamless();

                while (seamless.MoveNext())
                {
                    yield return seamless.Current;
                }

                yield break;
            }

            float deadline = App.FlowRaidLoadingDeadline();
            yield return App.FlowPreloadRaidAtlases(deadline);
            var warm = App.FlowMuseWarm();
            float warmBegin = Time.realtimeSinceStartup;

            while (Time.realtimeSinceStartup < deadline + 2f && warm.MoveNext())
            {
                yield return warm.Current;
            }

            if (App.FlowMuseWarmLeft > 0)
            {
                Debug.Log("[ATLAS_POOL] museWarmup cut at deadline left=" + App.FlowMuseWarmLeft);
            }

            // the two Anima tracks are decompressed on load (import setting), a blocking call -- on this screen
            if (App.FlowRaidIsNabel)
            {
                var w = System.Diagnostics.Stopwatch.StartNew();
                App.FlowPreloadAnimaMusic();
                Debug.Log("[ATLAS_POOL] loading nabelMusicMs=" + w.Elapsed.TotalMilliseconds.ToString(
                    "F0",
                    System.Globalization.CultureInfo.InvariantCulture)
                    + " museWarmMs=" + ((Time.realtimeSinceStartup - warmBegin) * 1000).ToString(
                        "F0",
                        System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        // 2026-12-06 no-loading entry (RaidDemoApp.SeamlessEntry): the entry set only, bounded by SeamlessEntryWaitSeconds; the Muse
        //  warm-up and the Anima music under the same deadline (+ 0.5 s for the warm-up). Everything else streams in the camp.
        IEnumerator PrepareSeamless()
        {
            float begin = Time.realtimeSinceStartup, deadline = App.FlowSeamlessDeadline();
            yield return App.FlowPreloadRaidEntry(deadline);
            var warm = App.FlowMuseWarm();
            float warmBegin = Time.realtimeSinceStartup;

            while (Time.realtimeSinceStartup < deadline + .5f && warm.MoveNext())
            {
                yield return warm.Current;
            }

            if (App.FlowMuseWarmLeft > 0)
            {
                Debug.Log("[ATLAS_POOL] museWarmup cut at seamless deadline left=" + App.FlowMuseWarmLeft);
            }

            if (App.FlowRaidIsNabel)
            {
                App.FlowPreloadAnimaMusic();
            }

            Debug.Log("[SEAMLESS_ENTRY] prepared seconds=" + (Time.realtimeSinceStartup - begin).ToString(
                "F2",
                System.Globalization.CultureInfo.InvariantCulture)
                            + " museWarmMs=" + ((Time.realtimeSinceStartup - warmBegin) * 1000).ToString(
                                "F0",
                                System.Globalization.CultureInfo.InvariantCulture));
        }

        public override void Exit()
        {
            App.FlowSeamlessCards = false;
            base.Exit();
        }

        public override void AfterReady(float milliseconds)
        {
            App.FlowRaidReadyLog(milliseconds);
        }

        public override void Enter(bool audit)
        {
            App.FlowRaidLoadingEntered();
            base.Enter(audit);
        }

        // Ready action of a raid S_SceneMove, before C_SceneReady: the blocking asset / decode work the party barrier must not wait on.
        public void PrepareReady()
        {
            App.FlowRaidReadyPrepare();
        }

        // S_RaidStart. The server snapshot is decoded here only for the flow log lines; the raid view itself starts in FlowRaidStartApply.
        public void OnRaidStart(S_RaidStart start)
        {
            App.FlowRaidStartBegin(start);
            var equipment = RaidSnapshotCodec.Decode(start.Content.ToByteArray());
            App.FlowRecord("ServerLoadout " + string.Join(
                ",",
                equipment.Players.Select(p => p.PhysicalAttack.ToString(
                    "R",
                    System.Globalization.CultureInfo.InvariantCulture) + "/" + p.EquipmentDefence)));
            string look = equipment.Players[start.PlayerSlots.IndexOf(start.Self)].Look;
            App.FlowFirstRaidLook = look;
            App.FlowRecord("RaidAppearance " + look);
            App.FlowRecord("ServerJobRoster " + string.Join(",", equipment.Players.Select(p => p.Job.ToString())));
            App.FlowRaidStartApply();
            Flow.Fire(FlowEvent.RaidStart);
        }
    }
}
