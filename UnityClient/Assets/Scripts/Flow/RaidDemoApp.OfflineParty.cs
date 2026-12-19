using System;
using System.Linq;
using UnityEngine;

namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly bool offlineMusePlayer = Array.IndexOf(Environment.GetCommandLineArgs(), "--offline-muse-player") >= 0;
        readonly bool offlineDealerBot = Array.IndexOf(Environment.GetCommandLineArgs(), "--offline-dealer-bot") >= 0;
        bool OfflineParty => offlineMusePlayer || offlineDealerBot;
        int offlineBotCastTick = -1000;

        void ConfigureOfflineParty(bool localFlow)
        {
            if (!OfflineParty)
            {
                return;
            }

            if (!localFlow || (hostAddress != "127.0.0.1" && hostAddress != "localhost"))
            {
                throw new InvalidOperationException("Offline party requires a loopback local server.");
            }

            // Login/character creation/matching may be automated; the player's combat never is.
            dawnAuto = offlineDealerBot;
            flowReturnAfter = float.MaxValue;
            FlowRecord("OfflineParty manualMuse=" + offlineMusePlayer + " dealerBot=" + offlineDealerBot + " loopback=true");
        }

        PlayerCommand OfflineDealerCommand(PlayerCommand command)
        {
            if (!offlineDealerBot || sim == null)
            {
                return command;
            }

            var p = sim.Players[command.PlayerId];

            if (p.Hp <= 0 || sim.CinematicActive)
            {
                return command;
            }

            // The ordinary movement/parry/limited-potion driver remains in charge of mechanics.
            if (sim.IsNabel && sim.NabelMajorMechanicActive && !sim.NabelMechanicVulnerable)
            {
                return command;
            }

            command.Basic = false;
            command.Skills = 0;

            if (p.AttackTime > 0 || p.JumpHeight > .01f || NabelGuard.InStance(p.Guard, sim.TickIndex))
            {
                return command;
            }

            var goal = (Vector2)sim.Boss.Position + new Vector2(-1.6f, 0);
            Vector2 delta = goal - (Vector2)p.Position;
            command.Run = true;
            command.Move = delta.magnitude > .2f ? delta.normalized : p.Facing < 0 ? new Vector2(.02f, 0) : Vector2.zero;
            SkillId desired = SkillId.Basic;

            if (p.FrenzyTime <= 0 && p.Cooldowns[(int)SkillId.Frenzy] <= 0)
            {
                desired = SkillId.Frenzy;
            }
            else if (p.BerserkTime <= 0 && p.Cooldowns[(int)SkillId.Berserk] <= 0)
            {
                desired = SkillId.Berserk;
            }
            else
            {
                var muse = sim.Players.FirstOrDefault(a => a.Job == CharacterJob.Muse && a.RoomId == p.RoomId);
                bool opening = sim.IsNabel && sim.NabelStage == 0 && sim.NabelBossPhase == 1;

                // Practice the buffer's burst: wait for the actual performance and optional Encore.
                // All decisions read server-projected gameplay state and send regular skill inputs.
                if (opening && (!sim.NabelMechanicVulnerable || muse == null || p.MuseBuffs.AwakeningUntil <= sim.TickIndex ||
                   MuseRules.IsPlaying(muse) || muse.Muse.EncoreAvailable || muse.AttackTime > 0))
                {
                    return command;
                }

                if (delta.magnitude > .65f)
                {
                    return command;
                }

                foreach (var skill in new[]
                {
                    SkillId.BloodRiven,
                    SkillId.Destruction,
                    SkillId.BloodSnatch,
                    SkillId.FatalBlood,
                    SkillId.RampantMadness,
                    SkillId.BloodBoom,
                    SkillId.BloodSword,
                    SkillId.Rage,
                    SkillId.GoreCross
                })
                {
                    if (p.Cooldowns[(int)skill] <= 0 && p.Mp >= SkillBook.Get(skill).Mp)
                    {
                        desired = skill;
                        break;
                    }
                }

                if (desired == SkillId.Basic)
                {
                    command.Move = Vector2.right;
                    command.Run = false;
                    command.Basic = true;
                    return command;
                }
            }

            if (sim.TickIndex - offlineBotCastTick >= 12 && p.Mp >= SkillBook.Get(desired).Mp)
            {
                command.Move = Vector2.right;
                command.Run = false;
                command.Skills = PlayerCommand.Bit(desired);
                offlineBotCastTick = sim.TickIndex;
                FlowRecord("OfflineBotCast " + desired + " tick=" + sim.TickIndex);
            }

            return command;
        }

        void DrawOfflinePartyHint()
        {
            if (!offlineMusePlayer)
            {
                return;
            }

            Fill(new Rect(752, 174, 508, 60), new Color(.015f, .025f, .04f, .78f));
            Label(new Rect(764, 179, 484, 22), "로컬 연습 · 뮤즈 직접 조작 / 버서커 봇 3명", 16, cyan, true);
            Label(new Rect(764, 204, 484, 22), "E 템포 · T FINALE · A/S/D 음표 · V 앵콜 · Esc 음량", 13, Color.white);
        }
    }
}
