using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;

namespace Server.DB
{
    public static class DatabaseStartup
    {
        public static void Verify(bool initializeDatabase)
        {
            using (AppDbContext db = new AppDbContext())
            {
                // Existing databases are never dropped or recreated.
                if (initializeDatabase)
                {
                    if (DatabaseSettings.IsMySql)
                    {
                        // DDL requires a separate migration account; normal startup performs no DDL.
                        // 2026-12-06: + the vault / mail tables (005_vault_mail.sql) and the shop / trade logs (006_gold_trade.sql); existing databases: MySqlTools vault-mail
                        foreach (var resource in new[]
                        {
                            "Server.MySqlInitial.sql",
                            "Server.MySqlVaultMail.sql",
                            "Server.MySqlGoldTrade.sql",
                            "Server.MySqlRaidRewardGold.sql", // 2026-12-12 clear reward gold
                            "Server.MySqlAccountSettings.sql" // 2026-12-17 personal settings
                        })
                        {
                            using (var script = new System.IO.StreamReader(typeof(DatabaseStartup).Assembly.GetManifestResourceStream(resource)))
                            {
                                foreach (var statement in script.ReadToEnd().Split(';'))
                                {
                                    if (!string.IsNullOrWhiteSpace(statement))
                                    {
                                        db.Database.ExecuteSqlRaw(statement);
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        bool created = db.Database.EnsureCreated();
                        using (var script = new System.IO.StreamReader(typeof(DatabaseStartup).Assembly.GetManifestResourceStream("Server.RaidRewards.sql")))
                        {
                            db.Database.ExecuteSqlRaw(script.ReadToEnd());
                        }
                        // 2026-12-06 vault / mail tables (idempotent; existing databases: Tools/scripts/Migrate-VaultMail.ps1)
                        using (var script = new System.IO.StreamReader(typeof(DatabaseStartup).Assembly.GetManifestResourceStream("Server.VaultMail.sql")))
                        {
                            db.Database.ExecuteSqlRaw(script.ReadToEnd());
                        }
                        // 2026-12-06 shop / trade logs (gold-trade-20261206.md; existing databases: Tools/scripts/Migrate-VaultMail.ps1 runs it too)
                        using (var script = new System.IO.StreamReader(typeof(DatabaseStartup).Assembly.GetManifestResourceStream("Server.GoldTrade.sql")))
                        {
                            db.Database.ExecuteSqlRaw(script.ReadToEnd());
                        }

                        // 2026-12-12 clear reward gold (idempotent; existing databases: Tools/scripts/Migrate-VaultMail.ps1)
                        using (var script = new System.IO.StreamReader(typeof(DatabaseStartup).Assembly.GetManifestResourceStream("Server.RaidRewardGold.sql")))
                        {
                            db.Database.ExecuteSqlRaw(script.ReadToEnd());
                        }

                        using (var script = new System.IO.StreamReader(typeof(DatabaseStartup).Assembly.GetManifestResourceStream("Server.AccountSettings.sql")))
                        {
                            db.Database.ExecuteSqlRaw(script.ReadToEnd());
                        }

                        Console.WriteLine($"[DB] Initialize complete. Created={created}, Provider=SqlServer");
                    }
                }

                db.Database.OpenConnection();
                db.Accounts.AsNoTracking().Take(1).ToList();
                db.Players.AsNoTracking().Take(1).ToList();
                db.Items.AsNoTracking().Take(1).ToList();
                db.MatchHistories.AsNoTracking().Take(1).ToList();
                db.MatchHistoryMembers.AsNoTracking().Take(1).ToList();

                if (DatabaseSettings.IsMySql)
                {
                    db.Database.ExecuteSqlRaw("SELECT Encounter FROM raidrewardencounter LIMIT 0");
                    db.Database.ExecuteSqlRaw("SELECT PlayerDbId,EquipmentTemplate,EquipmentItemDbId FROM raidrewardgrant LIMIT 0");
                }
                else
                {
                    db.Database.ExecuteSqlRaw("SELECT TOP(0) Encounter FROM dbo.RaidRewardEncounter; SELECT TOP(0) PlayerDbId,EquipmentTemplate,EquipmentItemDbId FROM dbo.RaidRewardGrant;");
                }
            }

            // vault / mail tables are optional at startup: without them the feature answers "Unavailable" (Game/Storage/StorageDb.cs)
            if (!Server.Game.Storage.StorageSchema.Ready)
            {
                Console.WriteLine("[DB] Vault/mail tables missing: run Tools/scripts/Migrate-VaultMail.ps1 (SQL Server) or MySqlTools vault-mail (MySQL)");
            }

            if (!Server.Game.Storage.AccountSettings.Ready)
            {
                Console.WriteLine("[DB] Account settings table missing: run Tools/scripts/Migrate-VaultMail.ps1 (SQL Server) or MySqlTools vault-mail (MySQL)");
            }

            if (!RaidRewardGoldSchema.Ready)
            {
                Console.WriteLine("[DB] Clear reward gold table missing: run Tools/scripts/Migrate-VaultMail.ps1 (SQL Server) or MySqlTools vault-mail (MySQL)");
            }

            if (!Server.Game.Storage.GoldTradeSchema.Ready)
            {
                Console.WriteLine("[DB] Shop/trade log tables missing: run Tools/scripts/Migrate-VaultMail.ps1 (SQL Server) or MySqlTools vault-mail (MySQL)");
            }

            Console.WriteLine("[DB] Ready. Provider=" + DatabaseSettings.Provider);
        }
    }
}
