using System;
using Server.Data;

namespace Server.Game.Storage
{
    // 2026-12-06 vault + mailbox rules taken from the original data (Research/vault-mailbox-20261206, Docs/architecture/vault-mailbox-20261206.md).
    //  Values marked 판독 / 미확인 are read from the data but their meaning (or the value itself) is not confirmed.
    public static class StorageRules
    {
        public const int CharacterVault1 = 1, CharacterVault2 = 2, AccountVault = 3;

        public static bool ValidKind(int kind) => kind == CharacterVault1 || kind == CharacterVault2 || kind == AccountVault;

        public const int CharacterVaultMaxGrade = 16;

        public static int CharacterVaultSlots(int grade) => 8 + 16 * Math.Clamp(grade, 0, CharacterVaultMaxGrade);

        public static long CharacterVaultGoldLimit(int grade) => grade <= 0 ? 8000 : int.MaxValue;
        // 내금고 Ⅱ: cerashop [cargo 2] sells 15 kits 40 ... 264, so the base is 24 slots (판독: inferred from the kit steps).
        //  Grade -1 = not opened (the original opens it with a cera item; no gold path found).
        public const int CharacterVault2MaxGrade = 15;

        public static int CharacterVault2Slots(int grade) => grade < 0 ? 0 : 24 + 16 * Math.Clamp(grade, 0, CharacterVault2MaxGrade);

        // etc/accountcargo.etc: [required level] 60, [upgrade info] rows = slots, gold limit, material item, material count, gold cost, kit item.
        //  Row 1 (creation) costs 100 x item 3262 and no gold; rows 2..7 cost gold; rows 8.. cost -1 (cera only, not sold here).
        public const int AccountVaultRequiredLevel = 0;
        public static readonly int[] AccountVaultSlotTable =
        {
            8,
            16,
            24,
            32,
            40,
            48,
            56,
            64,
            72,
            80,
            88,
            96,
            104,
            112,
            120,
            128,
            136,
            144,
            152,
            160,
            168,
            176,
            184,
            192,
            200,
            208,
            216,
            224,
            232,
            240,
            248,
            256,
            264,
            272,
            280,
            288,
            296,
            304,
            312,
            320
        };
        public static readonly long[] AccountVaultGoldLimitTable ={100000000,150000000,200000000,250000000,300000000,350000000,400000000,500000000,600000000,700000000,
            800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,
            800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000,800000000};
        // gold cost to reach row (index+1); -1 = not purchasable with gold. Row 1 is created with the material instead.
        public static readonly long[] AccountVaultUpgradeGold =
        {
            0,
            100000,
            150000,
            200000,
            250000,
            300000,
            350000,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1,
            -1
        };
        public static int AccountVaultMaxGrade => AccountVaultSlotTable.Length;

        public static int AccountVaultSlots(int grade) => grade <= 0 ? 0 : AccountVaultSlotTable[Math.Min(grade, AccountVaultMaxGrade) - 1];

        public static long AccountVaultGoldLimit(int grade) => grade <= 0
            ? 0
            : AccountVaultGoldLimitTable[Math.Min(grade, AccountVaultMaxGrade) - 1];

        public static long AccountVaultNextGold(int grade) => grade >= AccountVaultMaxGrade ? -1 : AccountVaultUpgradeGold[grade];

        // Characters here fight at Lv115 (PlayerDb.Level is not used by the raid build).
        public const int CharacterLevel = 115;

        // etc/goldlimitbylevel.etc row 115 = 400,000,000 / 600,000,000 / 800,000,000. Column 1 is taken as the carried-gold limit (판독:
        //  the three columns' meaning is not named in the data).
        public static long InventoryGoldLimit(int level) => level >= 60 ? 400000000L : GoldLimitBelow60(level);

        static long GoldLimitBelow60(int level)
        {
            long[] t =
            {
                0,
                100000,
                200000,
                300000,
                500000,
                700000,
                1000000,
                1200000,
                1500000,
                1800000,
                2200000,
                2700000,
                3100000,
                3800000,
                4400000,
                5100000,
                6000000,
                6900000,
                7800000,
                8900000
            };

            if (level < 0)
            {
                return 0;
            }

            if (level < t.Length)
            {
                return t[level];
            }

            if (level < 25)
            {
                return 30000000;
            }

            if (level < 30)
            {
                return 60000000;
            }

            if (level < 35)
            {
                return 100000000;
            }

            if (level < 40)
            {
                return 150000000;
            }

            if (level < 45)
            {
                return 200000000;
            }

            if (level < 47)
            {
                return 250000000;
            }

            if (level < 55)
            {
                return 300000000;
            }

            return 350000000;
        }

        // Mail: createmailframe2.xui / mailcontentwindow.xui have 10 attachment areas (IDC_AREA0..9); recipient edit max 12 characters.
        public const int MailMaxItems = 10, MailRecipientMaxLength = 12;
        // Player-mail keep period is not in the client data; 15 days = the original system mail ([mail period] 15 in event/eventgift.evt,
        //  "우편은 15일간 유지됩니다"). 미확인 for player mail.
        public static TimeSpan MailKeep => TimeSpan.FromDays(MailKeepDays);
        public const int MailKeepDays = 15;
        // Postage: no fee found in the client data (server-side in the original). 0 here, 미확인.
        public const long MailPostage = 0;
        public const int MailListLimit = 100;

        public static bool IsStackable(int template, out int max)
        {
            max = 1;

            if (!DataManager.ItemDict.TryGetValue(template, out var d) || !(d is ConsumableData c))
            {
                return false;
            }

            max = Math.Max(1, c.maxCount);
            return max > 1;
        }

        // Items that may leave the inventory (vault / mail). Rows the server re-grants or tracks per character stay put:
        //  hidden ledger rows (slot = Inventory.Capacity, ids 909190000+ that are not weapons), set tokens (PcLoadoutItems.Ensure re-adds the default
        //  one; tokens are per-character collection marks), collection weapons (claimable for free) and every job's default weapon (Ensure re-adds it).
        public static string Storable(int template, int slot, bool accountVault = false)
        {
            if (template == DnfRaidDemo.RaidGoldShop.StarterId) return "NotStorable";
            if (slot < 0 || slot >= Inventory.Capacity)
            {
                return "NotStorable";
            }

            if (!DataManager.ItemDict.TryGetValue(template, out var d))
            {
                return "NotStorable";
            }

            if (d.pcSet > 0)
            {
                return "NotStorable";
            }

            if (d is WeaponData w && w.collectionWeapon && !accountVault)
            {
                return "NotStorable";
            }

            for (int job = 0; job <= 4; job++)
            {
                if (Server.Game.Object.PcLoadoutItems.DefaultWeapon(job) == template)
                {
                    return "NotStorable";
                }
            }

            return null;
        }

        public static bool TryAdd(long a, long b, long limit, out long sum)
        {
            sum = 0;

            if (a < 0 || b < 0)
            {
                return false;
            }

            try
            {
                sum = checked(a + b);
            }
            catch (OverflowException)
            {
                return false;
            }

            return limit < 0 || sum <= limit;
        }
    }
}
