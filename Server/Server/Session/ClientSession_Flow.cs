using System;
using System.Linq;
using Google.Protobuf.Protocol;
using Server.DB;
using Server.Game.Room;
namespace Server
{
    public partial class ClientSession
    {
        public void HandleFarmShop(C_FarmShop packet)
        {
            var player = MyPlayer;
            var room = player?.Room;

            bool ShopReady() => player != null && MyPlayer == player && player.Session == this && player.Room == room &&
                room?.RoomType == RoomType.Town && !player.IsInPublicTownArea && RaidProtocolVersion == 3 && AccountDbId > 0 && !IsTransferring && !RaidMatchRequested;

            if (!ShopReady())
            {
                Send(new S_FarmShop { Result = "TownOnly" });
                return;
            }

            room.Push(() =>
            {
                if (!ShopReady())
                {
                    Send(new S_FarmShop { Result = "TownOnly" });
                    return;
                }

                try
                {
                    Send(Server.Game.Object.FarmShop.Execute(player, packet.Action, packet.Product));
                }
                catch (Exception e)
                {
                    Console.WriteLine("[FARM_SHOP] " + e.GetType().Name);
                    Send(new S_FarmShop { Result = "SaveFailed" });
                }
            });
        }

        public void HandleClaimWeapon(C_ClaimWeapon packet)
        {
            if (packet == null)
            {
                return;
            }

            var p = MyPlayer;
            var room = p?.Room;

            if (p == null
                || p.Session != this
                || AccountDbId <= 0
                || room == null
                || room.RoomType != RoomType.Town
                || IsTransferring
                || RaidMatchRequested)
            {
                Send(new S_ClaimWeapon { TemplateId = packet.TemplateId, Result = "TownOnly" });
                return;
            }

            room.Push(() =>
            {
                if (MyPlayer != p || p.Room != room || p.Session != this || IsTransferring || RaidMatchRequested)
                {
                    Send(new S_ClaimWeapon { TemplateId = packet.TemplateId, Result = "TownOnly" });
                    return;
                }

                Server.Game.Object.PcWeaponCollection.Claim(this, packet.TemplateId);
            });
        }

        public void HandleCinematicSkip(C_RaidCinematicSkip packet)
        {
            var room = MyPlayer?.Room;

            if (packet == null || room == null || !room.UsesRaidCore || IsTransferring)
            {
                return;
            }

            room.Push(() => room.RequestCinematicSkip(this, packet.Encounter));
        }

        private void GrantIntegrationStarterItems(AppDbContext db, PlayerDb player)
        {
            if (RaidProtocolVersion != 3)
            {
                return;
            }

            // PC equipment round 2 (2026-11-19): the job's default PC weapon (equipped) + the Dawn coat 100; the set tokens follow (Ensure)
            int slot = 0;
            int weapon = Server.Game.Object.PcLoadoutItems.DefaultWeapon(player.Job);

            foreach (int id in new[] { weapon, 100 })
            {
                if (!Data.DataManager.ItemDict.ContainsKey(id))
                {
                    continue;
                }

                db.Items.Add(new ItemDb { OwnerDbId = player.PlayerDbId, TemplateId = id, Count = 1, Slot = slot++, Equipped = true });
            }

            db.SaveChanges();
            var rows = db.Items.Where(x => x.OwnerDbId == player.PlayerDbId).ToList();

            if (Server.Game.Object.PcLoadoutItems.Ensure(db, player.PlayerDbId, player.Job, rows))
            {
                db.SaveChanges();
            }

            // the starter weapon's look (Muse: her bow on the PC default body)
            // 2026-12-01: the new jobs' starter weapon wears its own look too (EquipmentAppearance.WeaponCode; Berserker / Muse unchanged)
            var look = Data.AppearanceCatalog.WithWeapon(
                player.Job,
                player.Appearance,
                Data.DataManager.ItemDict.TryGetValue(weapon, out var w)
                    ? Server.Game.Object.EquipmentAppearance.WeaponCode(player.Job, w as Data.WeaponData)
                    : null);

            if (look != null)
            {
                player.Appearance = look;
                db.SaveChanges();
            }
        }

        public void HandleTownGate(C_TownGate packet)
        {
            var p = MyPlayer;
            var room = p?.Room;

            if (packet == null || room == null || room.RoomType != RoomType.Town || IsTransferring || RaidMatchRequested)
            {
                return;
            }

            room.Push(() =>
            {
                if (MyPlayer != p || p.Session != this || p.Room != room || IsTransferring || RaidMatchRequested)
                {
                    return;
                }

                var position = p.Info.PosInfo;
                bool selected = packet.RaidContentId != 0;

                if (position == null || (selected ? !DnfRaidDemo.TownTravelRules.CanSelectDestination(
                    p.IsInPublicTownArea,
                    packet.PublicArea,
                    packet.RaidContentId,
                    position.PosX,
                    position.PosY) : !DnfRaidDemo.TownTravelRules.CanTravel(p.IsInPublicTownArea, packet.PublicArea,
                    position.PosX, position.PosY, position.State == Google.Protobuf.Protocol.PlayerState.Moving,
                    position.MoveDir == MoveDir.Left ? -1 : position.MoveDir == MoveDir.Right ? 1 : 0)))
                {
                    // Refresh the authoritative position so the fade can recover immediately.
                    Send(new S_EnterGame { Player = p.Info.Clone() });
                    return;
                }

                TownSpawnService.ApplyGateArrival(p, packet.PublicArea, packet.RaidContentId);
                Console.WriteLine("[TOWN_GATE] Walk accepted Player=" + p.Id + " Public=" + packet.PublicArea);
                // Use room re-entry to refresh AOI after the authoritative portal teleport.
                room.LeaveRoom(p.Id, false);
                room.EnterRoom(p);
            });
        }

        public void HandleAppearance(C_Appearance packet)
        {
            var player = MyPlayer;
            var room = player?.Room;

            if (packet == null || player == null)
            {
                return;
            }

            Action<string> reject = error => Send(new S_Appearance { PlayerId = player.Id, Look = player.Info.Appearance, Error = error });

            if (room == null || room.RoomType != RoomType.Town || IsTransferring || RaidMatchRequested)
            {
                reject("TownOnly");
                return;
            }

            // round 2: a Berserker avatar-window change keeps the chosen weapon look; the Muse (no wardrobe) keeps her equipped bow's look
            if (!Data.AppearanceCatalog.Valid(packet.Look, player.Info.Job))
            {
                reject("InvalidLook");
                return;
            }

            room.Push(() =>
            {
                if (player.Room != room || MyPlayer != player || IsTransferring || RaidMatchRequested)
                {
                    reject("TownOnly");
                    return;
                }

                try
                {
                    string saved;
                    using (var db = new AppDbContext())
                    {
                        saved = AppearanceStore.Save(
                            db,
                            AccountDbId,
                            player.PlayerDbId,
                            Server.Game.Object.EquipmentAppearance.Resolve(
                                player.Info.Job,
                                packet.Look,
                                player.Info.Job == 1 ? Server.Game.Object.EquipmentAppearance.EquippedWeapon(player) : null),
                            packet.InitializeOnly);
                    }

                    player.Info.Appearance = saved;
                    room.Broadcast(new S_Appearance { PlayerId = player.Id, Look = saved });
                }
                catch (Exception e)
                {
                    Console.WriteLine("[APPEARANCE][SAVE_FAILED] " + e.GetType().Name);
                    reject("SaveFailed");
                }
            });
        }

        public void HandleRaidLeave(C_RaidLeave packet)
        {
            var room = MyPlayer?.Room;

            if (packet == null || room == null || !room.UsesRaidCore || IsTransferring)
            {
                return;
            }

            room.Push(() => room.RequestRaidReturn(this, packet.Encounter));
        }
    }
}
