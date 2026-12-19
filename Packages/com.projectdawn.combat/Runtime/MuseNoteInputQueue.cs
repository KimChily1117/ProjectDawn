using System;
using DnfRaidDemo;

namespace ProjectDawn.Combat
{
    // Input-order preservation only. Song choice, resource costs, success and buffs
    // remain server-side simulation decisions. Four ticks is Dawn's input pacing,
    // not a recovered original-game rhythm grading interval.
    public static class MuseNoteInputQueue
    {
        public const int MaxPending = 32;
        public const int ConsumeIntervalTicks = 4;
        private const int NoteBits = 3 << 10;

        public static bool Enqueue(PlayerState player, int note)
        {
            if (note < 1 || note > 3 || player.Job != CharacterJob.Muse ||
                player.Hp <= 0 || player.Departed || player.Disconnected ||
                player.MuseQueuedNotes.Length >= MaxPending)
            {
                return false;
            }

            var pending = new int[player.MuseQueuedNotes.Length + 1];
            Array.Copy(player.MuseQueuedNotes, pending, player.MuseQueuedNotes.Length);
            pending[pending.Length - 1] = note;
            player.MuseQueuedNotes = pending;
            return true;
        }

        public static void Clear(PlayerState player)
        {
            player.MuseQueuedNotes = Array.Empty<int>();
            player.MuseQueuedNextTick = 0;
        }

        // Last held movement/basic state wins, while distinct edge inputs survive.
        // Notes are handled by Enqueue, never combined with bitwise OR (1|2==3).
        // 2026-12-10: the 수련의 방 op (bit 30) and the VP loadout carry a value in the skills slot. Re-encoding them as buttons
        //  turned the merged value into the skills OR (0 for an op), so a held lease swallowed every training op (map / summon /
        //  remove / reset); the payload bits are kept out of the re-encode and the values move field by field.
        const int PayloadBits = RaidContentState.ButtonTrainingReset | RaidVp.ButtonVpLoadout;

        public static PlayerCommand Merge(PlayerCommand previous, PlayerCommand next)
        {
            int buttons = ((RaidContentState.Buttons(previous) & ~3 & ~NoteBits) |
                (RaidContentState.Buttons(next) & ~NoteBits)) & ~PayloadBits;
            var merged = RaidContentState.CommandButtons(next.PlayerId, next.Move,
                previous.Skills | next.Skills, buttons);
            merged.TrainingOp = next.TrainingOp != 0 ? next.TrainingOp : previous.TrainingOp;
            merged.VpLoadout = next.VpLoadout || previous.VpLoadout;
            merged.VpPacked = next.VpLoadout ? next.VpPacked : previous.VpPacked;
            return merged;
        }

        public static void Consume(PlayerState player, PlayerCommand command, int tick, bool blocked = false)
        {
            command.MuseNote = 0;

            if (blocked || command.CancelMusePerformance || player.Job != CharacterJob.Muse ||
                player.Hp <= 0 || player.Departed || player.Disconnected)
            {
                Clear(player);
                return;
            }

            if (player.MuseQueuedNotes.Length == 0 || tick < player.MuseQueuedNextTick)
            {
                return;
            }

            command.MuseNote = player.MuseQueuedNotes[0];
            var remaining = new int[player.MuseQueuedNotes.Length - 1];
            Array.Copy(player.MuseQueuedNotes, 1, remaining, 0, remaining.Length);
            player.MuseQueuedNotes = remaining;
            player.MuseQueuedNextTick = tick + ConsumeIntervalTicks;
        }
    }
}
