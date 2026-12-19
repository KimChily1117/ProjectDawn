using System;
using System.IO;
using System.Linq;
using System.Collections;
using Google.Protobuf.Protocol;
using UnityEngine;
using UnityEngine.UI;

using ProjectDawn.App;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        LobbyPlayerInfo[] matchingMembers = new LobbyPlayerInfo[0];
        bool matchingPreview;
        readonly float[] matchingJoinAt = new float[4];
        readonly string[] matchingSlotNames = new string[4];
        float matchingOpenedAt, flowMatchAt = -1;
        bool matchingServerAccepted, matchingCancelPending;
        bool CanCancelMatch => AtMatching && matchingServerAccepted && matchingCountdownAt < 0
            && !matchingCancelPending && !matchingPreview && !flowTrainingPending && flowPartySize > 1;

        void CancelWaitingMatch()
        {
            if (!CanCancelMatch) return;
            matchingCancelPending = true;
            net.Dawn.SendFlow(new C_CancelMatch());
        }

        // 4.9 follow-up 5 (flow): the matching window is the original PC raid matching window on the Hud UI layer (RaidDemoApp.UiFlow.cs).
        //  The DNF Mobile PartyPopUp prefab view, its full-screen raid picture, the self-made title / status sentences and the large IMGUI
        //  avatars are removed; the town stays drawn behind the window (MatchingState.OnGUI). A roster packet only stores the members.
        void UpdateFlowParty(LobbyPlayerInfo[] members)
        {
            var copy = new LobbyPlayerInfo[members.Length];

            for (int i = 0; i < members.Length; i++)
            {
                copy[i] = members[i].Clone();
            }

            matchingMembers = copy;

            if (!matchingOpen)
            {
                matchingOpen = true;
                matchingOpenedAt = Time.realtimeSinceStartup;
                matchingServerAccepted = matchingPreview;
                Array.Clear(matchingSlotNames, 0, matchingSlotNames.Length);
            }

            for (int i = 0; i < 4; i++)
            {
                string identity = i < members.Length ? members[i].Name : null;

                if (matchingSlotNames[i] != identity)
                {
                    matchingJoinAt[i] = Time.realtimeSinceStartup;
                    matchingSlotNames[i] = identity;
                }
            }

            if (flowAuto)
            {
                StartCoroutine(CaptureMatchingRoster(members.Length));
            }
        }

        // Per frame (Update, before the preview early-return): the uGUI flow views -- matching window, login notice, loading (RaidDemoApp.UiFlow.cs).
        void UpdateMatchingPresentation()
        {
            SyncUiFlow();
        }

        // The old IMGUI matching view. RaidDemoApp.cs still calls it behind `AtMatching&&flowParty!=null`; flowParty is no longer created,
        //  so that branch never runs (the line can go).
        void DrawMatchingParty()
        {
        }

        IEnumerator CaptureMatchingRoster(int count)
        {
            yield return new WaitForEndOfFrame();

            if (AtMatching && !flowBusy)
            {
                Capture("matching-" + count + ".png");
                FlowRecord("MatchingRoster " + string.Join("|", matchingMembers.Select(m => m.Name + ":" + m.Appearance)));
            }
        }

        bool StartMatchingPreview(string[] args)
        {
            bool uxReview = Array.IndexOf(args, "--matching-ux-review") >= 0;

            if (!uxReview && Array.IndexOf(args, "--matching-layout-review") < 0)
            {
                return false;
            }

            matchingPreview = true;
            flowMode = true;
            flow.ForceState(FlowStateId.Matching);
            UpdateFlowParty(Enumerable.Range(0, 4)
                .Select(i =>
            {
                var look = ParseLook(localLook);

                foreach (var part in bk.parts)
                {
                    if (new[] { "hair", "coat", "pants", "shoes", "cap" }.Contains(part.part))
                    {
                        look[part.part] = part.options[part.options.Length - 1 - i % 3].code;
                    }
                }

                return new LobbyPlayerInfo { Name = new[] { "새벽의 버서커", "붉은달", "카잔의 후예", "폭룡왕 도전자" }[i], Appearance = JoinLook(look) };
            })
                .ToArray());
            StartCoroutine(uxReview ? CaptureMatchingUx() : CaptureMatchingLayouts());
            return true;
        }

        IEnumerator CaptureMatchingUx()
        {
            Directory.CreateDirectory(smokeDirectory);
            var roster = matchingMembers.Select(m => m.Clone()).ToArray();
            Screen.SetResolution(1280, 800, false);
            flowPartySize = 4;
            matchingCountdownAt = -1;
            UpdateFlowParty(roster.Take(1).ToArray());
            matchingServerAccepted = false;
            yield return new WaitForSecondsRealtime(.8f);
            yield return new WaitForEndOfFrame();
            Capture("ux-request.png");
            FlowPacket(new S_CreateRoom { ResponseCode = 1, PartySize = 4 });

            for (int count = 1; count <= 3; count++)
            {
                var packet = new S_EnterParty { ResponseCode = 1 };
                packet.PartyMembers.AddRange(roster.Take(count));
                FlowPacket(packet);
                float joined = matchingJoinAt[count - 1];
                FlowPacket(packet.Clone());

                if (matchingJoinAt[count - 1] != joined)
                {
                    throw new InvalidOperationException("Duplicate roster replayed join animation");
                }

                yield return new WaitForSecondsRealtime(.8f);
                yield return new WaitForEndOfFrame();
                Capture("ux-wait-" + count + ".png");
            }

            var rejected = new S_EnterParty { ResponseCode = 0 };
            rejected.PartyMembers.AddRange(roster);
            FlowPacket(rejected);

            if (matchingMembers.Length != 3 || matchingCountdownAt >= 0)
            {
                throw new InvalidOperationException("Rejected roster changed matching");
            }

            flow.ForceState(FlowStateId.Town);
            var late = new S_EnterParty { ResponseCode = 1 };
            late.PartyMembers.AddRange(roster);
            FlowPacket(late);
            FlowPacket(new S_CreateRoom { ResponseCode = 0 });

            if (matchingMembers.Length != 3 || matchingCountdownAt >= 0 || !AtTown)
            {
                throw new InvalidOperationException("Late matching packet changed state");
            }

            flow.ForceState(FlowStateId.Matching);
            PreloadCountdownArt();
            FlowPacket(late);
            yield return new WaitForSecondsRealtime(.4f);
            yield return new WaitForEndOfFrame();
            Capture("ux-complete.png");

            if (matchingCountdownAt < 0)
            {
                throw new InvalidOperationException("Confirmed roster did not start countdown");
            }

            yield return new WaitForSecondsRealtime(3.8f);
            matchingCountdownAt = -1;

            for (int size = 1; size <= 4; size++)
            {
                flowPartySize = size;
                UpdateFlowParty(roster.Take(size).ToArray());
                yield return new WaitForSecondsRealtime(.4f);
                yield return new WaitForEndOfFrame();
                Capture("ux-party-size-" + size + ".png");
            }

            FlowRecord("MatchingUxChecks PASS duplicate-roster,rejected-roster,late-roster,confirmed-countdown,party-size-1-4");
            File.WriteAllText(
                Path.Combine(smokeDirectory, "ux-result.txt"),
                "PASS: duplicate roster; rejected roster; out-of-state roster/create; confirmed countdown; party sizes 1-4. UI-only packet fixture, not live server matching.");
            yield return CaptureMatchingLayouts();
        }

        IEnumerator CaptureMatchingLayouts()
        {
            Directory.CreateDirectory(smokeDirectory);

            foreach (var size in new[]
            {
                new Vector2Int(1280, 800),
                new Vector2Int(1280, 720),
                new Vector2Int(1024, 768),
                new Vector2Int(1600, 686)
            })
            {
                Screen.SetResolution(size.x, size.y, false);
                yield return new WaitForSecondsRealtime(1.2f);
                yield return new WaitForEndOfFrame();
                Capture("matching-" + Screen.width + "x" + Screen.height + ".png");
                FlowRecord("MatchingViewport " + Screen.width + "x" + Screen.height + " slots=4");
            }

            File.WriteAllLines(Path.Combine(smokeDirectory, "layout-audit.txt"), flowAudit);
            File.WriteAllText(
                Path.Combine(smokeDirectory, "FIXTURE.txt"),
                "Original PC matching window (artificialgodraidmatchingwindow.xui), four sample appearances, live window resize. UI-only fixture; not network matching evidence.");
            yield return new WaitForSecondsRealtime(.5f);
            Application.Quit(errors == 0 ? 0 : 1);
        }
    }
}

