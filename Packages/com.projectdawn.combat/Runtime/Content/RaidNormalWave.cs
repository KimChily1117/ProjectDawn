using System.Collections.Generic;
using ProjectDawn.Combat;

namespace DnfRaidDemo
{
    public static class RaidNormalWave
    {
        public const float Release = .051f, BodySeconds = .25f, FrameSeconds = .065f, Scale = 1.91f;
        const float WorldX = 1.15f / 56f, WorldY = 1.15f / 32f;
        // wave.ani's Create Wave offset. Each ANI attack box is relative to this object, then scaled.
        public const float SpawnX = 30f * WorldX;
        static readonly int[] Left = { 11, 14, 19 }, Width = { 238, 244, 245 };
        public static readonly int[] BodyFrames = { 14, 15, 16, 17, 18, 19, 20, 20, 20 };
        // The engine releases the ten-second placeholder opening frame. Retain the ANI order, using the SKL's
        // tool PreDelay / SkillPlayTime to fit the body before and after the Create Wave marker (frame 3).
        public static readonly float[] BodyTimes = { .017f, .017f, .017f, .025f, .025f, .025f, .025f, .025f, .074f };

        internal static void Register(List<SkillDef> skills)
        {
            var hit = new HitSpec
            {
                Delay = Release,
                Active = 3 * FrameSeconds,
                Recovery = 2 * FrameSeconds,
                Damage = 66.22f,
                Half = new RaidVector(Width[0] * .5f * Scale * WorldX, 20f * Scale * WorldY),
                Offset = new RaidVector(SpawnX + (Left[0] + Width[0] * .5f) * Scale * WorldX, 0),
                Reaction = HitReaction.Down,
                Lift = 200f,
                Push = 300f
            };
            skills.Add(new SkillDef
            {
                Id = SkillId.NormalWave,
                OwnerJob = CharacterJob.Berserker,
                InputIndex = 62,
                ReservedInputIndex = 62,
                Key = "normalwave",
                Name = "파동검 지열",
                Group = "공통 스킬",
                SourcePath = "skill/swordman/normalwave.skl",
                SourceListIndex = 20,
                SourceCombatLevel = 1,
                Kind = SkillKind.Active,
                Clip = "pc_normalwave",
                Icon = "normalwave",
                Duration = BodySeconds,
                Lock = BodySeconds,
                Mp = 17f,
                Cooldown = 3f,
                Hits = new[] { hit },
                Description = "파동 에너지를 검에 담아 전방으로 빠르게 발사한다."
            });
        }

        public static RaidVector Origin(AttackZone z) =>
            new RaidVector(z.Center.x - z.Offset.x + SpawnX * z.Facing, z.Center.y);

        internal static void UpdateBox(AttackZone z)
        {
            if (z.Age < FrameSeconds || z.Age >= 3 * FrameSeconds)
            {
                return;
            }

            var origin = Origin(z);
            int frame = z.Age < 2 * FrameSeconds ? 1 : 2;
            var next = (Left[frame] + Width[frame] * .5f) * Scale * WorldX * z.Facing;
            // Keep range equipment scaling from the initial rectangle when changing authored frames.
            float half = z.HalfSize.y / (20f * Scale * WorldY) * Width[frame] * .5f * Scale * WorldX;
            z.HalfSize = new RaidVector(half, z.HalfSize.y);
            z.Offset.x = SpawnX * z.Facing + next;
            z.Center.x = origin.x + next;
        }
    }
}
