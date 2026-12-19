using ProjectDawn.View;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        Material roomDissolve;

        void DrawRoomDissolve(Rect rect, float coverage)
        {
            if (Event.current.type != EventType.Repaint || coverage <= 0)
            {
                return;
            }

            if (roomDissolve == null)
            {
                var shader = Resources.Load<Shader>("RoomDissolve");

                if (shader != null)
                {
                    roomDissolve = new Material(shader);
                }
            }

            if (roomDissolve == null)
            {
                Fill(rect, new Color(0, 0, 0, coverage));
                return;
            }

            roomDissolve.SetFloat("_Progress", Mathf.Clamp01(coverage));
            WorldDraw.DrawTexture(rect, Texture2D.whiteTexture, new Rect(0, 0, 1, 1), 0, 0, 0, 0, Color.white, roomDissolve);
        }
        Vector2 roomTravelIntent;
        readonly RoomTravelFade roomTravelFade = new RoomTravelFade();

        void DrawRoomTravelFade()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }

            FlickerTick(); // --trace-flicker: default OFF (RaidDemoApp.FlickerProbe.cs); this is the one call every repaint reaches
            if (!inGame
                || sim == null
                || (!sim.RoomsEnabled && !sim.IsNabel)
                || sim.CinematicActive
                || ClearCinematicActive
                || RaidRewardsVisible
                || sim.Players.Count == 0)
            {
                roomTravelFade.Reset();
                roomTravelIntent = Vector2.zero;
                return;
            }

            int slot = Mathf.Clamp(net.LocalPlayerId, 0, sim.Players.Count - 1);
            var player = sim.Players[slot];
            float approach = 0;

            if (player.Hp > 0
                && player.StunTime <= 0
                && player.AttackTime <= 0
                && player.DashTime <= 0
                && player.JumpHeight <= 0
                && sim.TickIndex - player.RoomChangedTick >= 45)
            {
                int dx = roomTravelIntent.x > .5f ? 1 : roomTravelIntent.x < -.5f ? -1 : 0;
                int dy = roomTravelIntent.y > .5f ? -1 : roomTravelIntent.y < -.5f ? 1 : 0;

                // 2026-12-01 (user: "패턴 공격중 화면 전체가 검게 깜빡", Nabel raid bosses): the door fade is drawn only where the server can take this
                //  player through that side now (RoomTravelFade.DoorOpen). Until now every Nabel room counted as room 4 of a 3 x 3 grid, so walking left /
                //  right on the middle lane beyond |x| 7.65 (or up / down on the centre column beyond |y| 1.85) blacked the whole window
                //  although those positions are ordinary floor of the 1568 px source maps (D:/ProjectDawnRuns/fl-4p-animaP1-160235).
                if (dx != 0
                    && Mathf.Abs(player.Position.y) < .75f
                    && dx * player.Position.x > 7.65f
                    && RoomTravelFade.DoorOpen(sim, slot, dx, 0))
                {
                    approach = Mathf.InverseLerp(7.65f, 8.60f, dx * player.Position.x);
                }

                if (dy != 0
                    && Mathf.Abs(player.Position.x) < .85f
                    && -dy * player.Position.y > 1.85f
                    && RoomTravelFade.DoorOpen(sim, slot, 0, dy))
                {
                    approach = Mathf.Max(approach, Mathf.InverseLerp(1.85f, 2.70f, -dy * player.Position.y));
                }
            }

            int confirmed = net.IsDawn ? net.Dawn.ConfirmedLocalRoom : player.RoomId;
            float alpha = roomTravelFade.Sample(player.RoomId, confirmed, approach, Time.unscaledTime);
            FlickerNote(FlickerRoomFade, alpha); // --trace-flicker (RaidDemoApp.FlickerProbe.cs)
            if (alpha <= 0)
            {
                return;
            }

            // Cover the physical window, including aspect-ratio margins. Presentation only:
            // never stop server ticks, grant immunity, or delay the actual room transfer.
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUI.matrix = Matrix4x4.identity;
            GUI.color = Color.white;
            // Ordinary room travel is a uniform black fade, independent of the
            // Anima phase-change dissolve. This never blocks controls or ticks.
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, alpha));
            GUI.matrix = matrix;
            GUI.color = color;
        }
    }

    public sealed class RoomTravelFade
    {
        int room = -1;
        float changedAt = -1, revealAt = -1;

        public void Reset()
        {
            room = -1;
            changedAt = revealAt = -1;
        }

        public float Sample(int displayedRoom, int confirmedRoom, float approach, float now)
        {
            if (room < 0)
            {
                room = displayedRoom;
                return 0;
            }

            if (room != displayedRoom)
            {
                room = displayedRoom;
                changedAt = now;
                revealAt = -1;
            }

            if (changedAt >= 0)
            {
                // A bounded wait also recovers from a rejected prediction or transport stall.
                if (revealAt < 0 && (confirmedRoom == room || now - changedAt >= .8f))
                {
                    revealAt = now + .06f;
                }

                if (revealAt < 0 || now < revealAt)
                {
                    return 1;
                }

                float progress = Mathf.Clamp01((now - revealAt) / .22f);

                if (progress < 1)
                {
                    return 1 - progress * progress * (3 - 2 * progress);
                }

                changedAt = revealAt = -1;
            }

            float value = Mathf.Clamp01(approach);
            return value * value * (3 - 2 * value);
        }

        // 2026-12-01: is there a door this player can walk through on that side now? The server's rule (RaidSimulation.Rooms.cs
        //  UpdateRoomTravel): room travel exists only in Bakal's 3 x 3 rooms (RoomsEnabled) and in the Nabel raid's personal-room mechanics
        //  (NabelCoopRooms), to a neighbour of the 3 x 3 grid whose gate is open for this player (BakalGateClosed = the Bakal mains' GATE
        //  ENABLE OFF; CanNabelTravel = the mechanic's own door rule). Reads only fields the display sim carries (RoomsEnabled,
        //  NabelMechanicKind / TargetId, EldirObjects, NabelObjectives, BakalMainVar -- DawnRaidTransport.Poll). Checked by
        //  RoomTravelFadeChecks (Unity build).
        public static bool DoorOpen(RaidSimulation sim, int slot, int dx, int dy)
        {
            if (sim == null || slot < 0 || slot >= sim.Players.Count || (!sim.RoomsEnabled && !sim.NabelCoopRooms))
            {
                return false;
            }

            int from = sim.Players[slot].RoomId, next = RaidSimulation.NeighborRoom(from, dx, dy);

            // 2026-12-07: the server's one door rule (RaidSimulation.BakalDoorPassable = GATE ENABLE + the path gate: out of Bakal's room only
            //  with a meteor / bead mark unless the gate is GREEN); BakalMainVar and BakalObj are copied to the display sim
            if (next < 0 || !sim.BakalDoorPassable(sim.Players[slot].Id, from, dx, dy))
            {
                return false;
            }

            return !sim.NabelCoopRooms || sim.CanNabelTravel(slot, next);
        }
    }
}
