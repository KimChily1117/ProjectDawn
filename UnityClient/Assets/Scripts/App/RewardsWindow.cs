using System;
using System.Collections.Generic;
using DnfRaidDemo;
using Google.Protobuf.Protocol;
using ProjectDawn.Combat;

namespace ProjectDawn.App
{
    // The result / reward record window (phase 4c). It is a UI window over the Raid and over the Town, not a state
    // (flow-transition-table-20261204.md, decision 2): the same window shows the clear receipt (S_RaidRewards Pending / Saved) after a
    // raid and the character's last receipt (Status "History", "최근 보상" button) in the town.
    // Plain C# class owned by the AppContext (no scene lifecycle of its own): the data and the open / close state live here, the card /
    // title / Nabel page pixels (DrawRaidRewards / DrawNabelRewards) and the reveal sounds stay in RaidDemoApp's Rewards partials
    // until the original-UI renderer is split out, and are reached through Draw() / Update().
    // Closing is the signal the after-town reservation (Esc menu while leaving the raid) waits on: Closed fires, IsOpen turns false.
    public sealed class RewardsWindow
    {
        readonly AppContext ctx;
        readonly RaidDemoApp owner;

        public RewardsWindow(AppContext context)
        {
            ctx = context;
        }

        // Editor checks that create a RaidDemoApp without an AppRoot.
        public RewardsWindow(RaidDemoApp app)
        {
            owner = app;
        }

        RaidDemoApp App
        {
            get
            {
                return ctx != null ? ctx.Legacy : owner;
            }
        }

        // The receipt on screen (null when nothing was shown yet).
        public S_RaidRewards Packet
        {
            get; private set;
        }

        // The last "History" receipt the server sent at login; opened only by a user action.
        public S_RaidRewards History
        {
            get; set;
        }

        // A clear receipt that arrived while the clear cinematic still plays: opened when the cinematic ends.
        public S_RaidRewards Deferred
        {
            get; set;
        }

        public bool Visible
        {
            get; private set;
        }

        public bool IsOpen
        {
            get
            {
                return Visible;
            }
        }

        public int ContentId
        {
            get; private set;
        }

        public bool IsNabel
        {
            get
            {
                return ContentId == RaidCatalog.Nabel;
            }
        }

        public float OpenedAt
        {
            get; private set;
        }
        // Time (realtimeSinceStartup) the cards start to open; -1 while the receipt is still Pending.
        public float RevealAt { get; set; } = -1;
        // Nabel result page chosen by the player (-1 = automatic).
        public int NabelPage { get; set; } = -1;
        public readonly HashSet<int> Revealed = new HashSet<int>();
        public readonly HashSet<string> SoundEvents = new HashSet<string>();

        public float Age
        {
            get
            {
                return UnityEngine.Time.realtimeSinceStartup - OpenedAt;
            }
        }

        public event Action Closed;

        // Opens (or refreshes) the window with a receipt. Returns false when the packet is ignored (a Pending receipt after the Saved one).
        // same = the window already showed this encounter; wasSaved = it already showed the Saved receipt.
        public bool TryOpen(S_RaidRewards packet, int fallbackContentId, float now, out bool same, out bool wasSaved)
        {
            same = Packet != null && Packet.Encounter == packet.Encounter && Visible;
            wasSaved = same && Packet.Status != "Pending";

            if (wasSaved && packet.Status == "Pending")
            {
                return false;
            }

            if (!same)
            {
                ContentId = packet.Summary != null ? packet.Summary.ContentId : (packet.Status == "History" ? 0 : fallbackContentId);
            }

            Packet = packet.Clone();
            Visible = true;

            if (!same)
            {
                NabelPage = -1;
                OpenedAt = now;
                RevealAt = -1;
                Revealed.Clear();
                SoundEvents.Clear();
            }

            return true;
        }

        // Keeps the newest receipt of a clear while the cinematic plays (a Pending one never replaces a Saved one).
        public void Defer(S_RaidRewards packet)
        {
            if (Deferred == null || Deferred.Status == "Pending" || packet.Status != "Pending")
            {
                Deferred = packet.Clone();
            }
        }

        public void Close()
        {
            bool was = Visible;
            Visible = false;

            if (was && Closed != null)
            {
                Closed();
            }
        }

        // Account / character switch: nothing of the old character may stay.
        public void Forget()
        {
            History = null;
            Packet = null;
        }

        // Drawn before the screen state, over the raid and over the town. True = the window covers the screen this frame.
        public bool Draw()
        {
            return Visible && Packet != null && App.DrawRaidRewards();
        }

        // Reveal sounds / card timing (every frame, also under the clear cinematic return paths of Update).
        public void Update()
        {
            if (Visible)
            {
                App.UpdateRewardPresentation();
            }
        }
    }
}
