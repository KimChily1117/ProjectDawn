#nullable disable
using System;
using System.Globalization;
namespace DnfRaidDemo
{
    // 2026-12-07 QA only (default OFF): reach one Bakal main pattern in a live solo run (the FarBreath meteor-look check, user "기존 메테오 모양이 아니네?").
    // PROJECT_DAWN_QA_BAKAL_MAIN=<phase>:<atk>   read once by the process that runs the simulation (the LOCAL SERVER: set it only for
    //  Start-FlowServer, never for the clients, so everything below reaches them through confirmed state).
    //  In Bakal's own room, with the original AI running and no main active:
    //   * phase 1 target: after 25 s of fight, ForceBakalMain(atk) once;
    //   * phase 2 target: after 25 s of phase-1 fight (the 15 s CastMeteo loop has run by then) the boss HP is set to 49 % (the ContentTests
    //     Phase2 helper's way; the HP lock only floors damage), the ordinary phase transition runs, and 5 s into phase 2 ForceBakalMain(atk) once.
    //  Unset / invalid = off; nothing here runs (ParseQaBakalMain is the only part the tests reach).
    public partial class RaidSimulation
    {
        public static readonly int QaBakalMainAtk = ParseQaBakalMain(
            Environment.GetEnvironmentVariable("PROJECT_DAWN_QA_BAKAL_MAIN"),
            out QaBakalMainPhaseRead),
            QaBakalMainPhase = QaBakalMainPhaseRead;
        static int QaBakalMainPhaseRead;

        public static int ParseQaBakalMain(string v, out int phase)
        {
            phase = -1;

            if (string.IsNullOrWhiteSpace(v))
            {
                return -1;
            }

            var p = v.Trim().Split(':');

            if (p.Length != 2
                || !int.TryParse(p[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int ph)
                || !int.TryParse(p[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int atk))
            {
                return -1;
            }

            if (ph < 1 || ph > 2 || !BakalMainRules.Built(ph, atk))
            {
                return -1;
            }

            phase = ph;
            return atk;
        }
        int qaBakalMainSeen = -1, qaBakalMainP2Seen = -1;
        bool qaBakalMainDone, qaBakalMainHpSet;

        void ApplyBakalQaMain()
        {
            if (QaBakalMainAtk < 0 || qaBakalMainDone || IsNabel || !BakalAiActive || PhaseTransitionActive || Boss.TransitionTime > 0)
            {
                return;
            }

            if (qaBakalMainSeen < 0)
            {
                qaBakalMainSeen = TickIndex;
            }

            if (BakalMainActive >= 0)
            {
                return;
            }

            if (QaBakalMainPhase == 2 && Boss.Phase != 2)
            {
                if (!qaBakalMainHpSet && TickIndex - qaBakalMainSeen >= 25 * 60)
                {
                    qaBakalMainHpSet = true;
                    Boss.Hp = RaidHp.PercentOf(Boss.MaxHp, 49);
                    Emit("QaBakalMainPhase", Boss.Position, 2, -1);
                }

                return;
            }

            if (QaBakalMainPhase == 2)
            {
                if (qaBakalMainP2Seen < 0)
                {
                    qaBakalMainP2Seen = TickIndex;
                }

                if (TickIndex - qaBakalMainP2Seen < 5 * 60)
                {
                    return;
                }
            }
            else if (TickIndex - qaBakalMainSeen < 25 * 60)
            {
                return;
            }

            qaBakalMainDone = true;
            bool ok = ForceBakalMain(QaBakalMainAtk);
            Emit(ok ? "QaBakalMainForced" : "QaBakalMainFailed", Boss.Position, QaBakalMainPhase * 100 + QaBakalMainAtk, -1);
        }
    }
}
