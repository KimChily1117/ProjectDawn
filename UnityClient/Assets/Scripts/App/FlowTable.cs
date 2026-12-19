using System;
using System.Collections.Generic;

namespace ProjectDawn.App
{
    // One row: (current state, event) -> next state. From == None is the wildcard "any state except Except".
    public sealed class FlowRow
    {
        public string Label;               // row number in flow-transition-table-20261204.md ("S" = row added for the code's real behaviour)
        public FlowStateId From;
        public FlowStateId[] Except;
        public FlowEvent Event;
        public FlowStateId To;
        public bool ViaLoading;            // fade -> DawnLoading -> scene load -> To.Prepare -> To.Enter
        public bool Audit = true;          // write the arrival into flow-audit as the old FlowState(...) did

        public bool Matches(FlowStateId state)
        {
            if (From == FlowStateId.None)
            {
                if (Except != null)
                {
                    foreach (var e in Except)
                    {
                        if (e == state)
                        {
                            return false;
                        }
                    }
                }

                return true;
            }

            return From == state;
        }
    }

    // The single place that says which event leads where. States never decide transitions.
    public sealed class FlowTable
    {
        readonly List<FlowRow> rows = new List<FlowRow>();

        public IList<FlowRow> Rows
        {
            get
            {
                return rows;
            }
        }

        void Add(
            string label,
            FlowStateId from,
            FlowEvent ev,
            FlowStateId to,
            bool via = false,
            bool audit = true,
            params FlowStateId[] except)
        {
            rows.Add(new FlowRow
            {
                Label = label,
                From = from,
                Event = ev,
                To = to,
                ViaLoading = via,
                Audit = audit,
                Except = except.Length == 0 ? null : except
            });
        }

        // Exact rows win over wildcard rows.
        public FlowRow Find(FlowStateId state, FlowEvent ev)
        {
            FlowRow wildcard = null;

            foreach (var row in rows)
            {
                if (row.Event != ev || !row.Matches(state))
                {
                    continue;
                }

                if (row.From != FlowStateId.None)
                {
                    return row;
                }

                if (wildcard == null)
                {
                    wildcard = row;
                }
            }

            return wildcard;
        }

        public static FlowTable CreateDefault()
        {
            var t = new FlowTable();
            const FlowStateId Any = FlowStateId.None;
            // 1
            t.Add("1", FlowStateId.Boot, FlowEvent.AppReady, FlowStateId.Login, via: true);
            // 2, 3: the sign-up form is its own state; the old flow wrote nothing when the form was toggled
            t.Add("2", FlowStateId.Login, FlowEvent.OpenRegister, FlowStateId.Register, audit: false);
            t.Add("3", FlowStateId.Register, FlowEvent.RegisterDone, FlowStateId.Login);
            t.Add("3", FlowStateId.Register, FlowEvent.Cancel, FlowStateId.Login, audit: false);
            // 4 (+ S: the same LoginOk after the Esc return refreshed the list and wrote "Characters" again; a reconnect from the Disconnected screen goes straight to the list)
            t.Add("4", FlowStateId.Login, FlowEvent.LoginOk, FlowStateId.CharacterSelect);
            t.Add("S", FlowStateId.Disconnected, FlowEvent.LoginOk, FlowStateId.CharacterSelect);
            t.Add("S", FlowStateId.CharacterSelect, FlowEvent.LoginOk, FlowStateId.CharacterSelect);
            // S: failed connect / login (the old flow wrote "Login" from wherever the form was)
            t.Add("S", FlowStateId.Login, FlowEvent.LoginFailed, FlowStateId.Login);
            t.Add("S", FlowStateId.Disconnected, FlowEvent.LoginFailed, FlowStateId.Login);
            // S: S_RaidResume that is not "Loading" put the stage back to "Characters"
            t.Add("S", FlowStateId.CharacterSelect, FlowEvent.ResumeFailed, FlowStateId.CharacterSelect);
            t.Add("S", FlowStateId.Login, FlowEvent.ResumeFailed, FlowStateId.CharacterSelect);
            // 5, 6
            t.Add("5", FlowStateId.CharacterSelect, FlowEvent.OpenCreate, FlowStateId.CharacterCreate, audit: false);
            t.Add("6", FlowStateId.CharacterCreate, FlowEvent.Cancel, FlowStateId.CharacterSelect, audit: false);
            // 7 (+ S: the --flow-auto client sends C_CreatePlayer from the list; friend mode failure returns to the list)
            t.Add("7", FlowStateId.CharacterCreate, FlowEvent.CreateOk, FlowStateId.Town, via: true);
            t.Add("S", FlowStateId.CharacterSelect, FlowEvent.CreateOk, FlowStateId.Town, via: true);
            t.Add("S", FlowStateId.CharacterCreate, FlowEvent.CreateFailed, FlowStateId.CharacterSelect);
            // 8, 9
            t.Add("8", FlowStateId.CharacterSelect, FlowEvent.EnterCharacter, FlowStateId.Town, via: true);
            t.Add("9", FlowStateId.CharacterSelect, FlowEvent.SceneMoveRaid, FlowStateId.RaidLoading, via: true);
            // 10, 11, 12
            t.Add("10", FlowStateId.Town, FlowEvent.MatchRequest, FlowStateId.Matching);
            t.Add("11", FlowStateId.Matching, FlowEvent.MatchFail, FlowStateId.Town);
            t.Add("12", FlowStateId.Matching, FlowEvent.SceneMoveRaid, FlowStateId.RaidLoading, via: true);
            // 13 (+ S: a second S_RaidStart while fighting wrote "Raid" again)
            t.Add("13", FlowStateId.RaidLoading, FlowEvent.RaidStart, FlowStateId.Raid);
            t.Add("S", FlowStateId.Raid, FlowEvent.RaidStart, FlowStateId.Raid);
            // I (2026-12-06 Nabel 꿈의 간섭): a seat move to another party's dungeon / back home is a raid S_SceneMove while fighting
            t.Add("I", FlowStateId.Raid, FlowEvent.SceneMoveRaid, FlowStateId.RaidLoading, via: true);
            // 14 (the old handler took S_SceneMove(Town) in every stage, not only from Raid)
            t.Add("14", Any, FlowEvent.SceneMoveTown, FlowStateId.Town, via: true, audit: true, except: FlowStateId.Disconnected);
            // 15, 16, 16b
            t.Add("15", FlowStateId.Town, FlowEvent.MenuCharacterSelect, FlowStateId.CharacterSelect, via: true);
            t.Add("16", FlowStateId.CharacterSelect, FlowEvent.Logout, FlowStateId.Login);
            t.Add("16", FlowStateId.Town, FlowEvent.Logout, FlowStateId.Login, via: true);
            // 16a / 16c have no row: the raid stays, FlowManager only holds the reserved after-town action (phase 3f).
            // 17
            t.Add("17", Any, FlowEvent.ConnectionLost, FlowStateId.Disconnected, audit: true, except: FlowStateId.Disconnected);
            // 18 (Reconnect -> Login via loading) is not in the table: the old Disconnected screen shows the login form and
            //  FlowLogin connects from there (rows S: Disconnected + LoginOk / LoginFailed).
            return t;
        }
    }

    // Optional payload of Fire(): what the old call sites passed to FlowTransition and what ran before it.
    public sealed class FlowArgs
    {
        public Action Begin;      // runs only when a row accepted the event, right before the transition starts
        public Action Ready;      // runs after the destination scene is prepared (C_EnterGame / C_SceneReady / C_CharacterSelect)
        public object Payload;    // e.g. the S_SceneMove
    }
}
