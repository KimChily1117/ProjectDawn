using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Server.DB;

namespace Server.Game.Storage
{
    // 2026-12-06: one read-committed transaction over raw SQL for the vault / mail tables (both SQL Server and MySQL).
    //  Every mutation first takes the owner locks (account row, then character row: UPDLOCK/HOLDLOCK on SQL Server, FOR UPDATE on MySQL),
    //  so two requests of one character / account run one after the other, across connections and processes.
    public sealed class StorageTx : IDisposable
    {
        readonly AppDbContext db;
        readonly DbConnection connection;
        readonly System.Data.Common.DbTransaction tx;
        public static bool MySql => DatabaseSettings.IsMySql;

        public StorageTx()
        {
            db = new AppDbContext();
            db.Database.OpenConnection();
            connection = db.Database.GetDbConnection();
            tx = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        }

        // table name for the provider: SQL Server dbo.Name, MySQL lowercase (001_initial.sql / 005_vault_mail.sql)
        public static string T(string name) => MySql ? name.ToLowerInvariant() : "dbo." + name;
        public static string Now => MySql ? "UTC_TIMESTAMP(6)" : "SYSUTCDATETIME()";

        DbCommand Cmd(string sql, object[] args)
        {
            var c = connection.CreateCommand();
            c.Transaction = tx;
            c.CommandText = sql;
            c.CommandTimeout = 10;

            for (int i = 0; i + 1 < args.Length; i += 2)
            {
                var p = c.CreateParameter();
                p.ParameterName = (string)args[i];
                p.Value = args[i + 1] ?? DBNull.Value;
                c.Parameters.Add(p);
            }

            return c;
        }

        public int Exec(string sql, params object[] args)
        {
            using (var c = Cmd(sql, args))
            {
                return c.ExecuteNonQuery();
            }
        }

        public object Scalar(string sql, params object[] args)
        {
            using (var c = Cmd(sql, args))
            {
                var v = c.ExecuteScalar();
                return v == DBNull.Value ? null : v;
            }
        }

        public List<object[]> Rows(string sql, params object[] args)
        {
            var list = new List<object[]>();
            using (var c = Cmd(sql, args))
            using (var r = c.ExecuteReader())
            {
                while (r.Read())
                {
                    var row = new object[r.FieldCount];
                    r.GetValues(row);
                    list.Add(row);
                }
            }

            return list;
        }

        public long Insert(string sql, params object[] args)
        {
            if (MySql)
            {
                Exec(sql, args);
                return Convert.ToInt64(Scalar("SELECT LAST_INSERT_ID()"));
            }

            return Convert.ToInt64(Scalar(sql + "; SELECT CAST(SCOPE_IDENTITY() AS bigint)", args));
        }

        // row lock on a parent row; false when the row does not exist (or the filter does not match)
        public bool Lock(string table, string key, object id, string extraFilter = null, params object[] extraArgs)
        {
            string where = key + "=@lockId" + (extraFilter == null ? "" : " AND " + extraFilter);
            var args = new List<object> { "@lockId", id };
            args.AddRange(extraArgs);
            string sql = MySql
                ? $"SELECT {key} FROM {T(table)} WHERE {where} FOR UPDATE"
                : $"SELECT {key} FROM {T(table)} WITH(UPDLOCK,HOLDLOCK) WHERE {where}";
            return Scalar(sql, args.ToArray()) != null;
        }

        public void Commit() => tx.Commit();

        public void Dispose()
        {
            tx.Dispose();
            db.Dispose();
        }

        public static bool IsDeadlock(Exception e)
        {
            for (; e != null; e = e.InnerException)
            {
                var number = e.GetType().GetProperty("Number")?.GetValue(e);

                if (number is int n && (n == 1205 || n == 1213))
                {
                    return true; // SQL Server deadlock victim / MySQL ER_LOCK_DEADLOCK
                }
            }

            return false;
        }

        // runs body in a fresh transaction; a deadlock victim is retried (up to three tries)
        public static R Run<R>(Func<StorageTx, R> body)
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    using (var t = new StorageTx())
                    {
                        return body(t);
                    }
                }
                catch (Exception e) when (attempt < 3 && IsDeadlock(e))
                {
                    System.Threading.Thread.Sleep(20 * attempt);
                }
            }
        }
    }

    // vault / mail tables present? (migrations 20261206_VaultMail.sql / MySql 005_vault_mail.sql). Checked once, retried every 30 s while missing.
    public static class StorageSchema
    {
        static volatile bool ready;
        static DateTime nextCheck = DateTime.MinValue;
        static readonly object gate = new object();

        public static bool Ready
        {
            get
            {
                if (ready)
                {
                    return true;
                }

                lock (gate)
                {
                    if (ready || DateTime.UtcNow < nextCheck)
                    {
                        return ready;
                    }

                    nextCheck = DateTime.UtcNow.AddSeconds(30);

                    try
                    {
                        using (var t = new StorageTx())
                        {
                            foreach (var table in new[] { "CharacterStorage", "AccountStorage", "StorageItem", "StorageGear", "Mail", "MailItem" })
                            {
                                t.Exec("SELECT COUNT(*) FROM " + StorageTx.T(table) + " WHERE 1=0");
                            }
                        }
                        ready = true;
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine("[VAULT_MAIL_SCHEMA_MISSING] " + e.GetType().Name + " (apply 20261206_VaultMail.sql / MySql 005_vault_mail.sql)");
                    }

                    return ready;
                }
            }
        }

        public static void Reset()
        {
            lock (gate)
            {
                ready = false;
                nextCheck = DateTime.MinValue;
            }
        }
    }
}
