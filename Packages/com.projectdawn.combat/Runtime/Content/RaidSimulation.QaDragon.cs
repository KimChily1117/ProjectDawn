#nullable disable
using System;
using Vector2 = ProjectDawn.Combat.RaidVector;
namespace DnfRaidDemo
{
    // 2026-12-09 QA only (default OFF): live captures of the restored dragon patterns / phase 2 (user "빌드해서 캡처해서 개발된거보여줘";
    //  the flow-auto bots die in Bakal's room and never reach the dragons).
    // PROJECT_DAWN_QA_DRAGON=<d>[:p2][:g]   read once by the process that runs the simulation (the LOCAL SERVER only; clients see everything
    //  through confirmed state; a client process that also has it predicts the same steps, so every step here must be idempotent on a
    //  snapshot-decoded sim -- see the entry below). d = 0 Skasa, 1 Hismar, 2 Spirazzi.
    //   * 1 s into the live Bakal raid the party enters dragon d's dungeon (EnterDragonDungeon) and goes straight to its boss room
    //     (BeginDragonRoom(boss room)) -- the same calls the doors make;
    //   * p2: 40 s after the dragon's entry its HP is set to 51 % so the original phase-2 trigger runs soon (the HP lock floors at 50 %);
    //   * g : players in the dragon room are refilled to max HP every tick (QA bots stay up to keep fighting).
    //   * poison (2026-12-09 restore round 8, d = 2): Spirazzi's PoisonFume main 3 s after entry and 5 s after each main ends
    //     (RaidSimulation.SpirazziMain.cs QaSpzPoison) instead of att_7_cooltime 20000 / 60000.
    //  Unset / invalid = off; nothing here runs.
    public partial class RaidSimulation
    {
        public static readonly int QaDragon = ParseQaDragon(Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_DRAGON"), out QaDragonP2Read, out QaDragonGodRead);
        public static readonly bool QaDragonP2 = QaDragonP2Read, QaDragonGod = QaDragonGodRead;
        static bool QaDragonP2Read, QaDragonGodRead;
        bool qaDragonEntered, qaDragonHpSet;

        public static int ParseQaDragon(string v, out bool p2, out bool god)
        {
            p2 = god = false;

            if (string.IsNullOrWhiteSpace(v))
            {
                return -1;
            }

            var parts = v.Trim().Split(':');

            if (parts[0].Length != 1 || parts[0][0] < '0' || parts[0][0] > '2')
            {
                return -1;
            }

            for (int i = 1; i < parts.Length; i++)
            {
                p2 |= parts[i] == "p2";
                god |= parts[i] == "g";
            }

            return parts[0][0] - '0';
        }

        void ApplyQaDragon()
        {
            if (QaDragon < 0 || IsNabel || Mode != EncounterMode.Fighting)
            {
                return;
            }

            if (!qaDragonEntered)
            {
                if (TickIndex < 60 || Boss.MaxHp <= 0)
                {
                    return;
                }

                // 2026-12-09 (maze live run qamain-maze3-173328): qaDragonEntered is not checkpointed, so a client whose process also has the
                //  variable re-ran the entry in every prediction (a snapshot-decoded sim starts with false): BeginDragonRoom put the local player
                //  back in room 4 at the start point while the confirmed party was in the maze room -> the view showed 100007439 with nobody in it.
                //  The entry now keys off the state itself: a sim already in that dragon's dungeon never re-enters.
                if (InDragon && BakalDragon == QaDragon)
                {
                    qaDragonEntered = true;
                    return;
                }

                qaDragonEntered = true;
                EnterDragonDungeon(QaDragon);
                BeginDragonRoom(CurrentDragonBossRoom, new Vector2(1, 0));
                Emit("QaDragonStart", Boss.Position, QaDragon, -1);
                return;
            }

            if (!InDragonBossRoom || BakalDragon != QaDragon)
            {
                return;
            }

            if (QaDragonGod)
            {
                foreach (var p in Players)
                {
                    if (!p.Departed && p.Hp > 0)
                    {
                        p.Hp = p.MaxHp;
                    }
                }
            }

            if (QaDragonP2 && !qaDragonHpSet && DragonEntryTick >= 0 && TickIndex - DragonEntryTick >= 40 * 60 && Boss.Phase == 1 && Boss.Hp > RaidHp.PercentOf(Boss.MaxHp, 50.05))
            {
                qaDragonHpSet = true;
                Boss.Hp = RaidHp.PercentOf(Boss.MaxHp, 50.05); // 2026-12-09: was .51 - weak live bots needed ~3 min for the last 1 %
                Emit("QaDragonPhase2", Boss.Position, QaDragon, -1);
            }
        }
    }
}
