using UnityEngine;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        int ViewedRoom => sim == null || sim.Players.Count == 0
            ? 4
            : sim.Players[Mathf.Clamp(net.LocalPlayerId, 0, sim.Players.Count - 1)].RoomId;

        Vector2 MarkScreenPoint(PlayerState player)
        {
            Vector2 shown;
            return ScreenPoint(displayPositions.TryGetValue(player.Id, out shown) ? shown : player.Position);
        }

        // Phase 4.5: the backdrop (map picture / base colour layers) is GameObjects (RaidWorldView, RaidDemoApp.FloorView.cs); this draws only what goes above it.
        //  imguiBackdrop = the one caller that still lays the picture with IMGUI (the Bakal intro's last shot, which has its own camera matrix).
        void DrawRoomFloor(bool imguiBackdrop = false)
        {
            ProjectDawn.Network.AnimaSourceVisualRules.SourceMapOneToOne = sim != null
                && (sim.AnimaRoomActive || sim.Anima2RoomActive || sim.EldirRoomActive); // v128, v132 Anima phase 2 + Eldir
            var pick = imguiBackdrop ? PickFloor() : FloorPickNow();
            FloorBackdrop(pick, imguiBackdrop);

            if (!imguiBackdrop)
            {
                FloorCompareStep(pick); // --qa-floor-compare (RaidDemoApp.FloorCompare.cs), off by default
            }

            if (!imguiBackdrop)
            {
                GroundCompareBegin(pick); // --qa-ground-compare (RaidDemoApp.GroundPass.cs), off by default
            }

            if (NabelView.DrawNabelFloor(pick) || DrawBakalRouteFloor(pick) || DrawBakalPreludeFloor(pick))
            {
                return;
            }

            if (!sim.RoomsEnabled)
            {
                return;
            }

            int activeFires = 0, lastFireEnd = 0;

            foreach (var fire in sim.RoomFires)
            {
                if (fire.RoomId != ViewedRoom || sim.TickIndex < fire.StartTick || sim.TickIndex >= fire.EndTick)
                {
                    continue;
                }

                activeFires++;
                lastFireEnd = Mathf.Max(lastFireEnd, fire.EndTick);
                float age = (sim.TickIndex - fire.StartTick) / 60f;
                float alpha = Mathf.Clamp01((fire.EndTick - sim.TickIndex) / 30f);

                for (int y = -2; y <= 2; y += 2)
                {
                    for (int x = -8; x <= 8; x += 2)
                    {
                        var at = ScreenPoint(new Vector2(x, y));
                        float phase = age + (x + 8) * .13f + (y + 2) * .19f;
                        OriginalWorld("world_ground_magic", at, .44f, phase, new Color(1, 1, 1, .65f * alpha));
                        OriginalWorld("world_ground_flame", at, .38f, phase, new Color(1, 1, 1, .8f * alpha));
                    }
                }
            }

            if (activeFires > 0)
            {
                Label(
                    new Rect(355, 228, 570, 26),
                    "불바다 " + activeFires + "곳 · 모두 소멸까지 " + Mathf.CeilToInt((lastFireEnd - sim.TickIndex) / 60f) + "초 · 다른 방으로 이동",
                    17,
                    new Color(1, .6f, .3f),
                    true,
                    TextAnchor.MiddleCenter);
            }

            DrawRoomDoor(-1, 0, new Vector2(-8.8f, 0), "◀");
            DrawRoomDoor(1, 0, new Vector2(8.8f, 0), "▶");
            DrawRoomDoor(0, -1, new Vector2(0, 2.85f), "▲");
            DrawRoomDoor(0, 1, new Vector2(0, -2.85f), "▼");
            DrawRoomMarkGauges();
        }
        Texture2D meteorMarkOutline;

        void DrawRoomMarkGauges()
        {
            // Same projected server tick used by the falling meteor. No local wall-clock timer.
            float progress = Mathf.Clamp01(1 - (sim.MarkDeadline - sim.TickIndex) / (float)RaidSimulation.MarkTicks);

            foreach (int id in sim.MarkTargets)
            {
                var player = sim.Players[id];

                if (player.RoomId != ViewedRoom)
                {
                    continue;
                }

                var at = MarkScreenPoint(player);
                // User-confirmed reference: a large ground ellipse, filled radially
                // from its centre, not an angular countdown or a white sprite wipe.
                // This is a timing indicator; its size does not change the hit area.
                const float width = 320, height = 134;

                if (meteorMarkOutline == null)
                {
                    meteorMarkOutline = Radial(256, .975f, false);
                }

                if (progress > 0)
                {
                    TintTexture(
                        disc,
                        new Rect(at.x - width * progress * .5f, at.y - height * progress * .5f, width * progress, height * progress),
                        new Color(1, .025f, .015f, .36f));
                }

                TintTexture(
                    meteorMarkOutline,
                    new Rect(at.x - width * .5f, at.y - height * .5f, width, height),
                    new Color(1, .06f, .035f, .95f));
            }
        }

        void DrawRoomDoor(int dx, int dy, Vector2 world, string arrow)
        {
            int next = RaidSimulation.NeighborRoom(ViewedRoom, dx, dy);

            if (next < 0)
            {
                return;
            }

            if (sim.NabelCoopRooms && !sim.CanNabelTravel(net.LocalPlayerId, next))
            {
                return;
            }

            Vector2 at = ScreenPoint(world);
            var rect = new Rect(at.x - 28, at.y - 23, 56, 46);
            OriginalWorld("world_room_portal", at + new Vector2(0, 18), .38f, sim.TickIndex / 60f, Color.white);
            Label(rect, arrow, 23, Color.white, true, TextAnchor.MiddleCenter);
        }

        // phase 4.9 follow-up 5: the self-made 3 x 3 room panel, its captions / legend, the mark sentence and the seconds over the marked
        //  player are removed; the original Bakal minimap (minimapmain.xui) is uGUI in RaidDemoApp.UiBakal.cs (this pass stamps the frame).
        //  The original target mark over a marked player in the viewed room stays.
        void DrawRoomOverlay()
        {
            if (!sim.RoomsEnabled)
            {
                return;
            }

            if (UhRepaint)
            {
                bkMiniStamp = Time.frameCount;
            }

            for (int k = 0; k < sim.MarkTargets.Length; k++)
            {
                int id = sim.MarkTargets[k];

                if (id < 0 || id >= sim.Players.Count)
                {
                    continue;
                }

                var target = sim.Players[id];

                if (target.RoomId != ViewedRoom)
                {
                    continue;
                }

                var at = MarkScreenPoint(target);
                OriginalWorld("world_target_mark", at - new Vector2(0, 172), 1f, sim.TickIndex / 60f, Color.white);
            }
        }
        int autoMarkDeadline, autoDepositRoom = -1;

        int AutoNextRoom(int from, int destination)
        {
            var me = sim.Players[net.LocalPlayerId];
            int best = -1;
            float bestCost = float.MaxValue;
            int distance = Mathf.Abs(from % 3 - destination % 3) + Mathf.Abs(from / 3 - destination / 3);

            foreach (int delta in new[] { -3, 3, -1, 1 })
            {
                int next = RaidSimulation.NeighborRoom(from, delta == -1 ? -1 : delta == 1 ? 1 : 0, delta == -3 ? -1 : delta == 3 ? 1 : 0);

                if (next < 0 || Mathf.Abs(next % 3 - destination % 3) + Mathf.Abs(next / 3 - destination / 3) >= distance)
                {
                    continue;
                }

                int dx = next % 3 - from % 3, dy = next / 3 - from / 3;
                float cost = dx != 0
                    ? Mathf.Abs(me.Position.y) + 8.7f - dx * me.Position.x
                    : Mathf.Abs(me.Position.x) + 2.8f + dy * me.Position.y;

                foreach (var fire in sim.RoomFires)
                {
                    if (fire.RoomId == next && fire.EndTick > sim.TickIndex)
                    {
                        cost += 100;
                    }
                }

                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = next;
                }
            }

            return best;
        }

        PlayerCommand RoomAutoCommand(PlayerCommand command)
        {
            if (!sim.RoomsEnabled)
            {
                return command;
            }

            var p = sim.Players[net.LocalPlayerId];
            int index = System.Array.IndexOf(sim.MarkTargets, p.Id);
            bool marked = index >= 0;

            if (marked && autoMarkDeadline != sim.MarkDeadline)
            {
                autoMarkDeadline = sim.MarkDeadline;
                int wave = Mathf.Max(0, (sim.MarkDeadline - RaidSimulation.MarkTicks - 300) / RaidSimulation.RoomMarkInterval);
                autoDepositRoom = wave % 2 == 0 ? (index == 0 ? 0 : 8) : (index == 0 ? 2 : 6);
            }

            bool bossBurning = sim.RoomFires.Exists(f => f.RoomId == 4 && f.EndTick > sim.TickIndex);
            bool currentBurning = sim.RoomFires.Exists(f => f.RoomId == p.RoomId && f.EndTick > sim.TickIndex);

            if (!marked && p.RoomId == 4 && !bossBurning)
            {
                return command;
            }

            command.Skills = 0;
            command.Basic = command.Jump = command.Dash = false;
            command.Run = p.DashTime <= 0 && p.StunTime <= 0 && p.AttackTime <= 0;

            if (marked && p.AttackTime > 0 && p.Cooldowns[(int)SkillId.Dash] <= 0)
            {
                command.Dash = true;
            }

            if (marked && p.RoomId == autoDepositRoom)
            {
                command.Run = false;
                float x = p.RoomId % 3 == 0 ? 6f : -6f;
                command.Move = Mathf.Abs(p.Position.x - x) > .12f
                    ? new Vector2(Mathf.Sign(x - p.Position.x), 0)
                    : Mathf.Abs(p.Position.y) > .12f ? new Vector2(0, -Mathf.Sign(p.Position.y)) : Vector2.zero;
                return command;
            }

            // First wave shows the actual fire briefly after dodging the impact vertically.
            // All commands still pass through the ordinary authoritative input path.
            var fire = sim.RoomFires.FindLast(f => f.RoomId == p.RoomId);

            if (!marked && autoMarkDeadline == 720 && p.RoomId == autoDepositRoom && fire != null && sim.TickIndex < fire.StartTick + 8)
            {
                command.Move = p.Position.y < 2.05f ? Vector2.up : Vector2.zero;
                return command;
            }

            int destination = marked ? autoDepositRoom : 4;

            // QA uses ordinary doors to wait out a failed meteor deposit; never walk back into known room fire.
            if (!marked && bossBurning)
            {
                if (p.RoomId != 4 && !currentBurning)
                {
                    command.Move = Vector2.zero;
                    command.Run = false;
                    return command;
                }

                int[] refuges = { 1, 3, 5, 7, 0, 2, 6, 8 };

                foreach (int candidate in refuges)
                {
                    if (!sim.RoomFires.Exists(f => f.RoomId == candidate && f.EndTick > sim.TickIndex))
                    {
                        destination = candidate;
                        break;
                    }
                }
            }

            int next = AutoNextRoom(p.RoomId, destination);

            if (next < 0)
            {
                command.Move = Vector2.zero;
                return command;
            }

            int dx = next % 3 - p.RoomId % 3, dy = next / 3 - p.RoomId / 3;

            if (marked && next == autoDepositRoom && sim.RoomFires.Exists(f => f.RoomId == next && f.EndTick > sim.TickIndex))
            {
                // The previous fire expires before this mark locks. Wait outside its door.
                Vector2 waitAt = dx != 0 ? new Vector2(dx * 7.7f, 0) : new Vector2(0, -dy * 2f);
                Vector2 offset = waitAt - p.Position;
                command.Move = offset.magnitude > .12f ? offset.normalized : Vector2.zero;
                command.Dash = false;
                return command;
            }

            command.Move = dx != 0 ? (Mathf.Abs(p.Position.y) > .12f ? new Vector2(0, -Mathf.Sign(p.Position.y)) : new Vector2(dx, 0)) :
                (Mathf.Abs(p.Position.x) > .12f ? new Vector2(-Mathf.Sign(p.Position.x), 0) : new Vector2(0, -dy));
            return command;
        }
    }
}
