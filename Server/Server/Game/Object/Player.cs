using Google.Protobuf.Protocol;
using Server.DB;
using Server.Game.Room;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Server.Game.Object
{
    public class Player : GameObject
    {
        public int PlayerDbId
        {
            get; set;
        }

        public ClientSession Session
        {
            get; set;
        }

        // Town starts in a per-player private MyRoom. A player participates in
        // public Town AOI only after crossing into the lobby walkable area.
        public bool IsInPublicTownArea
        {
            get; set;
        }

        public int WeaponDamage
        {
            get; private set;
        }

        public int ArmorDefence
        {
            get; private set;
        }


        public float PhysicalAttack => Math.Clamp(100f + WeaponDamage, 1f, 10000f);
        public float MoveSpeedScale { get; private set; } = 1f;
        public float AttackSpeedScale { get; private set; } = 1f;

        public S_EquipmentStats EquipmentStats() => new S_EquipmentStats
        {
            PhysicalAttack = PhysicalAttack,
            PhysicalDefence = ArmorDefence,
            MoveSpeedScale = MoveSpeedScale,
            AttackSpeedScale = AttackSpeedScale
        };

        public int TotalDamage
        {
            get
            {
                return (int)PhysicalAttack;
            }
        }

        public int TotalDefence
        {
            get
            {
                return ArmorDefence;
            }
        }

        private const float CombatAnchorOffsetX = 0.05f;
        private const float CombatAnchorOffsetY = -0.15f;

        public SkillCastState SkillCastState { get; } = new SkillCastState();
        public MoveDir LastFacingDir { get; private set; } = MoveDir.Right;
        public float CombatAnchorX => Info?.PosInfo == null ? 0f : Info.PosInfo.PosX + CombatAnchorOffsetX;
        public float CombatAnchorY => Info?.PosInfo == null ? 0f : Info.PosInfo.PosY + CombatAnchorOffsetY;

        public Inventory Inven { get; private set; } = new Inventory();

        public Player()
        {
            ObjectType = GameObjectType.Player;
            CurrentPlayerState = PlayerState.Idle;
            MaxHP = 100;
            HP = MaxHP;
        }

        public void UpdateFacing(MoveDir moveDir)
        {
            if (moveDir == MoveDir.Left || moveDir == MoveDir.Right)
            {
                LastFacingDir = moveDir;
            }
        }

        public override void OnDead(GameObject attacker)
        {
            S_Die s_Die = new S_Die();
            s_Die.Player = Info;
            Room.Broadcast(s_Die);

            //GameRoom room = Room;
            //room.LeaveRoom(Id);
        }



        public void HandleEquipItem(C_EquipItem equipPacket)
        {
            Item item = Inven.Get(equipPacket.ItemDbId);

            // 일단 Item을 Get해옴

            if (item == null || item.ItemType == ItemType.Consumable || PcLoadoutItems.IsSetToken(item.TemplateId))
            {
                Console.WriteLine($"소모품입니다. 돌아가세요 (아직 미구현)");
                return;
            }

            // 착용 요청이라면, 겹치는 부위 해제
            if (equipPacket.Equipped)
            {
                // 2026-11-30 / 12-01: set tokens replace only the token of the same kind (full set / armour / accessory / special group)
                foreach (Item unequipItem in PcLoadoutItems.ReplacedBy(item, Inven.Items.Values))
                {
                    // 메모리 선적용
                    unequipItem.Equipped = false;

                    // DB에 Noti
                    DbTransaction.EquipItemNoti(this, unequipItem);

                    // 클라에 통보
                    S_EquipItem equipOkItem = new S_EquipItem();
                    equipOkItem.ItemDbId = unequipItem.ItemDbId;
                    equipOkItem.Equipped = unequipItem.Equipped;
                    Session.Send(equipOkItem);
                }
            }


            {
                // 메모리 선적용
                item.Equipped = equipPacket.Equipped;

                // DB에 Noti
                DbTransaction.EquipItemNoti(this, item);

                // 클라에 통보
                S_EquipItem equipOkItem = new S_EquipItem();
                equipOkItem.ItemDbId = equipPacket.ItemDbId;
                equipOkItem.Equipped = equipPacket.Equipped;
                Session.Send(equipOkItem);
            }
            RefreshAdditionalStat();
        }


        public void RefreshAdditionalStat()
        {
            WeaponDamage = 0;
            ArmorDefence = 0;
            float move = 0, attack = 0;

            foreach (Item item in Inven.Items.Values)
            {
                if (item.Equipped == false)
                {
                    continue;
                }

                move += item.Info.MoveSpeedPercent;
                attack += item.Info.AttackSpeedPercent;

                switch (item.ItemType)
                {
                    case ItemType.Weapon:
                        WeaponDamage += item.Info.PhysicalAttack;
                        break;
                    case ItemType.Armor:
                        ArmorDefence += ((Armor)item).Defence;
                        break;
                }
            }

            if (Inven.Items.Values.Any(i => i.Equipped && i.TemplateId == FarmShop.EpicCoat) &&
                Inven.Items.Values.Any(i => i.Equipped && i.TemplateId == FarmShop.EpicBoots))
            {
                WeaponDamage += 4;
            }

            ArmorDefence = Math.Clamp(ArmorDefence, 0, 10000);
            // 2026-11-30 (user: "이동 공격 캐스팅 속도들 방어구 스텟 영향받도록"): a job with an original PC loadout moves / attacks in town with
            //  the same equipment speeds the raid applies (RaidPcLoadout: worn set pieces + group sets + weapon + farm items, [add * speed]
            //  included); the Dawn item percents stay for the other jobs. The clamp below is the Dawn movement-check guard (not original).
            var job = (DnfRaidDemo.CharacterJob)Info.Job;

            if (DnfRaidDemo.RaidPcLoadout.Has(job))
            {
                var farm = default(DnfRaidDemo.RaidPcLoadout.FarmEquipment);

                foreach (Item item in Inven.Items.Values)
                {
                    if (item.Equipped)
                    {
                        farm.Include(item.TemplateId, item.Info.Reinforcement);
                    }
                }

                var gear = DnfRaidDemo.RaidPcLoadout.Compute(
                    job,
                    PcLoadoutItems.EquippedSet(this),
                    PcLoadoutItems.EquippedWeapon(this),
                    farm);
                move = gear.MoveSpeed
                    + DnfRaidDemo.RaidReferenceLoadout.Of(job).TownMoveSpeed; // 2026-12-11 reference loadout "마을 이동 속도 증가" (칭호 / 오라): this scale is the town one only (the raid fighter takes RaidPcLoadout.Apply)
                attack = gear.AttackSpeed;
            }

            MoveSpeedScale = Math.Clamp(1 + move / 100f, .5f, 2f);
            AttackSpeedScale = Math.Clamp(1 + attack / 100f, .5f, 2.5f);
        }

    }
}




