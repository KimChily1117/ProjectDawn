#nullable disable
using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
#if NETSTANDARD2_1 && !UNITY_5_3_OR_NEWER
using System.Linq.Expressions;
#endif
using System.Text;
using DnfRaidDemo;
namespace ProjectDawn.Combat
{
    // Schema is compiled and finite; payloads never name CLR types. Float bits are preserved across Mono/CoreCLR.
    public static class RaidSnapshotCodec
    {
        private static readonly ConcurrentDictionary<Type, FieldInfo[]> Fields = new ConcurrentDictionary<Type, FieldInfo[]>();

        private const int BerserkerLungeKeyVersion = 113; // see Read: PlayerState.LungeKey (2026-12-11); set to the new Version when it is bumped
        private const int MuseVpRound2Version = 113; // see Read: PlayerState.MuseVpStageBuffMask / MuseVpStageBuffTick, NabelObjective.MuseVpPullOwner / MuseVpPullState
        private static FieldInfo[] GetFields(Type t) => Fields.GetOrAdd(
            t,
            k => k.GetFields(BindingFlags.Public | BindingFlags.Instance).OrderBy(f => f.Name, StringComparer.Ordinal).ToArray());
        public const int Version = 127, MaxRawBytes = 4 << 20;
        // Scratch never escapes its worker. Pack returns an owned array for async send/replay.
        [ThreadStatic] static MemoryStream scratch;
        [ThreadStatic] static MemoryStream packedScratch;
        internal static MemoryStream Serialize(RaidSimulation s)
        {
            var stream = scratch ??= new MemoryStream(32768);
            stream.SetLength(0);
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
#if NETSTANDARD2_1 && !UNITY_5_3_OR_NEWER
                Writer<RaidCheckpoint>.Emit(writer, s.Checkpoint());
#else
                Write(writer, typeof(RaidCheckpoint), s.Checkpoint());
#endif
            }
            if (stream.Capacity > 262144) scratch = null;
            return stream;
        }

        public static byte[] Encode(RaidSimulation s)
        {
            var stream = Serialize(s);
            return Pack(stream.GetBuffer(), checked((int)stream.Length));
        }

        internal static byte[] Pack(byte[] raw, int length)
        {
            var output = packedScratch ??= new MemoryStream(4096);
            output.SetLength(0);
            using (var header = new BinaryWriter(output, Encoding.UTF8, true))
            {
                header.Write(Version);
                header.Write(length);
            }
            using (var deflate = new DeflateStream(output, CompressionLevel.Fastest, true))
                deflate.Write(raw, 0, length);
            if (output.Capacity > 65536) packedScratch = null;
            return output.ToArray();
        }

        public static RaidSimulation Decode(byte[] bytes)
        {
            if (bytes.Length > 60000)
            {
                throw new InvalidDataException("Raid snapshot size");
            }

            byte[] raw;
            int version;
            using (var packed = new MemoryStream(bytes))
            using (var header = new BinaryReader(packed, Encoding.UTF8, true))
            {
                if (bytes.Length < 8)
                {
                    throw new InvalidDataException("Raid snapshot version");
                }

                version = header.ReadInt32();

                if (version < 70 || version > Version)
                {
                    throw new InvalidDataException("Raid snapshot version");
                }

                int length = header.ReadInt32();

                if (length <= 0 || length > MaxRawBytes)
                {
                    throw new InvalidDataException("Raid snapshot raw size");
                }

                raw = new byte[length];
                int read = 0;
                using (var inflate = new DeflateStream(packed, CompressionMode.Decompress, true))
                {
                    while (read < length)
                    {
                        int n = inflate.Read(raw, read, length - read);

                        if (n <= 0)
                        {
                            break;
                        }

                        read += n;
                    }

                    if (read != length || inflate.ReadByte() >= 0)
                    {
                        throw new InvalidDataException("Raid snapshot framing");
                    }
                }
            }
            using (var stream = new MemoryStream(raw))
            using (var reader = new BinaryReader(stream, Encoding.UTF8))
            { // schema history (56 and older, raw): 2026-11-20 original-% damage: PlayerState.PcWeaponAttack / PcFinalDamage / IkiAccum, set proc damage zones // 2026-11-20 PlayerState set options (SetProcReady / Set* / Iki*) // v215 PlayerState.PcSetId/PcWeaponId/PcSetTiers/PcDamageFactor/PcMainStat // v213 Anima2LowI 25 ints + Anima2 low kinds 3..6 // v212 Anima2LowI / Anima2LowF + Anima2* low kinds // v211 Anima2* (Anima phase-2 scheduler) // v205 Proto Tower_Calling (RaidCheckpoint ProtoTc*, new NabelObjectiveKind values) // v204 Proto Frenzy // v203 Proto Sword_Dance // v202 Proto Overload // v201 Proto Infinity_Slash // v199 Proto Dril_Drop // v198 Proto Crack_Field // v196 Proto Spinning // v195 Proto Dash_Attack // v194 Proto Normal_Slash // v193 Proto* // v192 EldirDa* // v184 EldirBu* / EldirNormal* // v138 PlayerState.LungeDecel / TripleStep; v139 VP state; v140 Kazan area
                var state = (RaidCheckpoint)Read(reader, typeof(RaidCheckpoint), version);

                if (stream.Position != stream.Length || state.Players.Length < 1 || state.Players.Length > InterfereRules.MaxSeats)
                {
                    throw new InvalidDataException("Raid snapshot framing");
                }

                int savedCount = version == 70 ? SkillBook.LegacySkillCount : version < 77 ? 173 : version < 89 ? 177 : version < 108 ? 179 : SkillBook.Count;

                if (state.Buffers.Length != state.Players.Length)
                {
                    throw new InvalidDataException("Raid input buffer count");
                }

                for (int i = 0; i < state.Players.Length; i++)
                {
                    var player = state.Players[i];

                    if (!MuseRules.ValidJob(player.Job) || (version == 70 && (int)player.Job > 1)
                        || player.Cooldowns.Length != savedCount || player.SkillVp.Length != savedCount
                        || player.ChargesUsed.Length != savedCount || state.Buffers[i].Length != savedCount + 1)
                    {
                        throw new InvalidDataException("Raid player job/skill schema");
                    }

                    if (savedCount != SkillBook.Count)
                    {
                        Array.Resize(ref player.Cooldowns, SkillBook.Count);
                        Array.Resize(ref player.SkillVp, SkillBook.Count);
                        Array.Resize(ref player.ChargesUsed, SkillBook.Count);
                        // Jump's pending expiry always follows the last skill, including in v70 checkpoints.
                        float jump = state.Buffers[i][savedCount];
                        Array.Resize(ref state.Buffers[i], SkillBook.Count + 1);
                        state.Buffers[i][savedCount] = 0f;
                        state.Buffers[i][SkillBook.Count] = jump;
                    }
                }

                return RaidSimulation.Restore(state);
            }
        }

#if NETSTANDARD2_1 && !UNITY_5_3_OR_NEWER
        // Compile once per schema type on the server. Same sorted fields and primitive layout
        // as the reflection reference writer used on Unity/AOT.
        private static class Writer<T>
        {
            public static readonly Action<BinaryWriter,T> Emit = Build();
            private static Action<BinaryWriter,T> Build()
            {
                var w = Expression.Parameter(typeof(BinaryWriter));
                var v = Expression.Parameter(typeof(T));
                var type = typeof(T);
                Expression Call(Type child, Expression value) =>
                    Expression.Call(typeof(RaidSnapshotCodec), nameof(WriteTyped), new[] { child }, w, value);
                Expression body;
                if (type.IsArray)
                    body = Expression.Call(typeof(RaidSnapshotCodec), nameof(WriteArray), new[] { type.GetElementType() }, w, v);
                else if (type.IsEnum)
                    body = Call(typeof(int), Expression.ConvertChecked(v,typeof(int)));
                else if (type.IsPrimitive || type == typeof(string))
                    body = Expression.Call(w, typeof(BinaryWriter).GetMethod("Write", new[]{type}),
                        type == typeof(string) ? (Expression)Expression.Coalesce(v,Expression.Constant("")) : v);
                else
                    body = Expression.Block(GetFields(type).Select(f => Call(f.FieldType,Expression.Field(v,f))));
                return Expression.Lambda<Action<BinaryWriter,T>>(body,w,v).Compile();
            }
        }

        private static void WriteTyped<T>(BinaryWriter w,T v) => Writer<T>.Emit(w,v);
        private static void WriteArray<T>(BinaryWriter w,T[] values)
        {
            w.Write(values.Length);
            var emit = Writer<T>.Emit;
            foreach (var value in values) emit(w,value);
        }
#endif

        private static void Write(BinaryWriter w, Type t, object v)
        {
            if (t == typeof(int) || t.IsEnum)
            {
                w.Write(Convert.ToInt32(v));
                return;
            }

            if (t == typeof(uint))
            {
                w.Write((uint)v);
                return;
            }

            if (t == typeof(long))
            {
                w.Write((long)v);
                return;
            }

            if (t == typeof(float))
            {
                w.Write((float)v);
                return;
            }

            if (t == typeof(bool))
            {
                w.Write((bool)v);
                return;
            }

            if (t == typeof(string))
            {
                w.Write((string)v ?? "");
                return;
            }

            if (t.IsArray)
            {
                var a = (Array)v;
                w.Write(a.Length);

                foreach (var x in a)
                {
                    Write(w, t.GetElementType(), x);
                }

                return;
            }

            foreach (var f in GetFields(t))
            {
                Write(w, f.FieldType, f.GetValue(v));
            }
        }

        // 2026-12-11 snapshot v115: the enemy HP fields that changed float -> long (RaidHp). An older snapshot wrote them as a float.
        private const int IntegerHpVersion = 115;
        private const int ErgonStage2Version = 119; // RaidCheckpoint.ErgonAiVar 104 -> 112 (RaidSimulation.ErgonAi.cs stage 2)
        private const int ErgonStage3Version = 120; // RaidCheckpoint.ErgonAiVar 112 -> 128 (RaidSimulation.ErgonMains.cs stage 3)
        private const int ErgonP1DoneVersion = 121; // RaidCheckpoint.ErgonOccLive (RaidSimulation.ErgonField.cs)
        private const int ErgonP2Version = 122; // RaidCheckpoint.ErgonP2Var (RaidSimulation.ErgonP2.cs)

        private static bool IntegerHpField(Type t, string name) =>
            t == typeof(BossState) && (name == nameof(BossState.Hp) || name == nameof(BossState.MaxHp))
            || t == typeof(RaidCheckpoint) && name == nameof(RaidCheckpoint.NabelMainStartHp)
            || t == typeof(NabelCoopState) && name == nameof(NabelCoopState.Shield);

        // Each live row contains its slot index plus the simulation fields.
        // Only these two checkpoint arrays can exceed the general limit.
        // The wire layout is unchanged, including for older snapshots.
        private static int CollectionLimit(FieldInfo field, out int rowWidth)
        {
            rowWidth = 1;
            if (field?.DeclaringType == typeof(RaidCheckpoint))
            {
                if (field.Name == nameof(RaidCheckpoint.ErgonObjLive))
                {
                    rowWidth = ErgonObjRules.Stride + 1;
                    return ErgonObjRules.Cap * rowWidth;
                }
                if (field.Name == nameof(RaidCheckpoint.ErgonOccLive))
                {
                    rowWidth = ErgonOccRules.Stride + 1;
                    return ErgonOccRules.Cap * rowWidth;
                }
            }
            return 4096;
        }

        private static object Read(BinaryReader r, Type t, int version, FieldInfo field = null)
        {
            if (t.IsEnum)
            {
                return Enum.ToObject(t, r.ReadInt32());
            }

            if (t == typeof(int))
            {
                return r.ReadInt32();
            }

            if (t == typeof(uint))
            {
                return r.ReadUInt32();
            }

            if (t == typeof(long))
            {
                return r.ReadInt64();
            }

            if (t == typeof(float))
            {
                return r.ReadSingle();
            }

            if (t == typeof(bool))
            {
                return r.ReadBoolean();
            }

            if (t == typeof(string))
            {
                return r.ReadString();
            }

            if (t.IsArray)
            {
                int n = r.ReadInt32();

                int limit = CollectionLimit(field, out int rowWidth);
                if (n < 0 || n > limit || n % rowWidth != 0)
                {
                    throw new InvalidDataException($"Raid collection limit: {field?.Name ?? t.Name} count={n} max={limit} width={rowWidth}");
                }

                var a = Array.CreateInstance(t.GetElementType(), n);

                for (int i = 0; i < n; i++)
                {
                    a.SetValue(Read(r, t.GetElementType(), version), i);
                }

                return a;
            }

            object value = Activator.CreateInstance(t);

            foreach (var f in GetFields(t))
            {
                if (version < 127 && t == typeof(RaidPcLoadout.FarmEquipment) && f.Name == nameof(RaidPcLoadout.FarmEquipment.Parts))
                    continue;
                if (version < 103 && t == typeof(BossState) && f.Name.StartsWith("DragonP", StringComparison.Ordinal) || version < 103 && t == typeof(BossState) && f.Name == nameof(BossState.DragonInvincibleUntil))
                {
                    continue; // 2026-12-09 restore round 4 (RaidSimulation.DragonPhase.cs)
                }

                if (version < 82 && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.BakalAiVar))
                {
                    continue;
                }

                if (version < 118 && t == typeof(RaidCheckpoint) && (f.Name == nameof(RaidCheckpoint.ErgonAiVar) || f.Name == nameof(RaidCheckpoint.ErgonObjLive)))
                {
                    continue;
                }

                if (version < ErgonP1DoneVersion && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.ErgonOccLive))
                {
                    continue; // v121 p1done
                }

                if (version < ErgonP2Version && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.ErgonP2Var))
                {
                    continue; // v122 phase 2 (the default array = phase 1)
                }

                if (version < ErgonStage3Version && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.ErgonAiVar)) // v118 (104) / v119 (112): grown to the v120 128 (ErgonStage2Version, ErgonStage3Version)
                {
                    var old = (int[])Read(r, f.FieldType, version); // v118: 104 slots; Restore copies it into the first slots of the v119 112
                    var grown = RaidSimulation.NewErgonAiVar();
                    Array.Copy(old ?? Array.Empty<int>(), grown, Math.Min(old?.Length ?? 0, grown.Length));
                    f.SetValue(value, grown);
                    continue;
                }

                if (version < 83 && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.BakalObjLive))
                {
                    continue;
                }

                if (version < 84 && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.BakalMainVar))
                {
                    continue;
                }

                if (version < 85 && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.BakalBossRoom))
                {
                    continue;
                }

                if (version < 92 && t == typeof(PlayerState) && f.Name.StartsWith("HismarBerserk", StringComparison.Ordinal))
                {
                    continue;
                }

                if (version < 93 && t == typeof(RaidCheckpoint) && (f.Name == "HismarGp" || f.Name == "HismarGpN"))
                {
                    continue;
                }

                if (version < 94 && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.AllianceShare))
                {
                    continue;
                }

                if (version < 95 && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.Interfere))
                {
                    continue;
                }

                if (version < 96 && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.NabelShare))
                {
                    continue;
                }

                if (version < 98 && t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.Training))
                {
                    continue;
                }

                if (version < 108 && t == typeof(AttackZone) && f.Name == nameof(AttackZone.TargetMaxZPx))
                {
                    continue; // 2026-12-10 RaidSimulation.JumpZ.cs
                }

                if (version < 112 && (t == typeof(PlayerState) || t == typeof(NabelObjective) || t == typeof(BossState))
                    && f.Name.StartsWith("MuseVp", StringComparison.Ordinal))
                {
                    continue; // 2026-12-10 Muse VP2 objects / confusion; an older state restores with none
                }

                // 2026-12-10 round 2 Muse VP2 fields (stage buff mask / next check, mob attraction). INTEGRATION: the writer always writes
                //  every field, so this bound must equal the Version that first contains them -- set MuseVpRound2Version to the new
                //  Version when it is bumped (left at the current 112 so that today's writer and reader agree).
                if (version < MuseVpRound2Version
                    && (t == typeof(PlayerState) && (f.Name == nameof(PlayerState.MuseVpStageBuffMask) || f.Name == nameof(PlayerState.MuseVpStageBuffTick)
                            || f.Name.StartsWith("MuseVpEq", StringComparison.Ordinal))
                        || t == typeof(NabelObjective)
                        && (f.Name == nameof(NabelObjective.MuseVpPullOwner) || f.Name == nameof(NabelObjective.MuseVpPullState))))
                {
                    continue;
                }

                // 2026-12-11 Berserker body moves: the sideways key latched for a staged lunge (RaidPcLunge). INTEGRATION: same rule as
                //  MuseVpRound2Version -- this bound must equal the Version that first contains the field.
                if (version < BerserkerLungeKeyVersion && t == typeof(PlayerState) && f.Name == nameof(PlayerState.LungeKey))
                {
                    continue;
                }

                if (version < IntegerHpVersion && f.FieldType == typeof(long) && IntegerHpField(t, f.Name))
                {
                    f.SetValue(value, RaidHp.Round(r.ReadSingle())); // 2026-12-11 v115: the field was a float before
                    continue;
                }

                if (version < 117 && t == typeof(PlayerState) && (f.Name == "Cubes" || f.Name == "ElEnchant" || f.Name.StartsWith("SetSkill", StringComparison.Ordinal)))
                {
                    continue;
                }

                if (version < 116 && t == typeof(PlayerState) && f.Name.StartsWith("Holy", StringComparison.Ordinal))
                {
                    continue; // 2026-12-11 16205 칠흑의 정화
                }

                if (version < 114 && t == typeof(PlayerState) && f.Name == nameof(PlayerState.PieceFx))
                {
                    continue;
                }

                if (version < 113 && t == typeof(PlayerState)
                    && (f.Name.StartsWith("NenAbsorbClone", StringComparison.Ordinal) || f.Name.StartsWith("NenRoarClone", StringComparison.Ordinal)
                        || f.Name == nameof(PlayerState.NenDragonCloneAction)))
                {
                    continue; // 2026-12-11 Nen Master VP clones round 2 (Absorb VP1 / Roar VP2 clones, dragon clone action)
                }

                if (version < 111 && t == typeof(PlayerState)
                    && (f.Name.StartsWith("NenSaintClone", StringComparison.Ordinal) || f.Name.StartsWith("NenDragonClone", StringComparison.Ordinal)))
                {
                    continue; // 2026-12-10 Nen Master VP clones (presentation only); an older player restores with none
                }

                if (version < 110 && t == typeof(PlayerState) && f.Name == nameof(PlayerState.HitImmunity))
                {
                    continue; // 2026-12-10 Anima ring after-hit immunity split; an older player restores with none
                }

                if (version < 109 && t == typeof(PlayerState) && f.Name == nameof(PlayerState.JumpSpeedGravity))
                {
                    continue; // 2026-12-10 original jump gravity (RaidSimulation.JumpZ.cs); an older airborne player falls with the base gravity
                }

                if (version < 95 && t == typeof(AttackZone) && f.Name == nameof(AttackZone.OnlyParty))
                {
                    continue;
                }

                if (version < 91
                    && t == typeof(PlayerState)
                    && (f.Name == nameof(PlayerState.NenStandingIllusion) || f.Name.StartsWith("NenIllusion", StringComparison.Ordinal)))
                {
                    continue;
                }

                if (version < 90
                    && t == typeof(MusePerformanceState)
                    && (f.Name == nameof(MusePerformanceState.StageCdTrimmed) || f.Name == nameof(MusePerformanceState.SensationReadyTick)))
                {
                    continue;
                }

                if (version < 89 && ((t == typeof(NenShockDose) && f.Name == "PeriodicBurn") ||
                                    (t == typeof(AttackZone) && (f.Name == "ElementEvolution" || f.Name == "ElementRuneMask")) ||
                                    (t == typeof(PlayerState) && (f.Name == "ElementVeilUntil" || f.Name == "VpHealTargets" ||
                                    f.Name == "NenRoarProtectionUntil" || f.Name == "NenFlowerReadyTick" ||
                                    f.Name.StartsWith(
                                        "DarkEvolution",
                                        StringComparison.Ordinal) || f.Name.StartsWith("VpBerserker", StringComparison.Ordinal))) ||
                                    (t == typeof(NabelObjective) && (f.Name == "ElementBlindUntil" || f.Name == "ElementShockUntil" || f.Name == "ElementBurnUntil"))))
                {
                    continue;
                }

                if (version < 88 && t == typeof(NabelObjective) && f.Name == nameof(NabelObjective.RestoredPullZone))
                {
                    continue;
                }

                if (version < 87 && t == typeof(PlayerState) && f.Name.StartsWith("RestoredAstral", StringComparison.Ordinal))
                {
                    continue;
                }

                if (version < 86 && t == typeof(PlayerState) && (f.Name == nameof(PlayerState.RestoredPressBits) || f.Name == nameof(PlayerState.RestoredPressHeld) ||
                                    f.Name == nameof(PlayerState.RestoredArcticPhase) || f.Name == nameof(PlayerState.RestoredArcticRate)))
                {
                    continue;
                }

                if (version < 83
                    && t == typeof(PlayerState)
                    && (f.Name == nameof(PlayerState.MotionSkill) || f.Name == nameof(PlayerState.MotionLandUntil)))
                {
                    continue;
                }

                if (version < 80
                    && ((t == typeof(RaidCheckpoint) && f.Name == nameof(RaidCheckpoint.MonsterPose)) || (t == typeof(NabelObjective) && f.Name == nameof(NabelObjective.BodyTick))))
                {
                    continue;
                }

                if (version < 81 && t == typeof(AttackZone) && (f.Name == nameof(AttackZone.BoxEntry) || f.Name == nameof(AttackZone.BoxHeightPx) ||
                                    f.Name == nameof(AttackZone.GateIndex) || f.Name == nameof(AttackZone.GateBorn) || f.Name == nameof(AttackZone.GateFrom) || f.Name == nameof(AttackZone.GateZ0) || f.Name == nameof(AttackZone.GateZ)))
                {
                    continue;
                }

                if (version < 79 && t == typeof(AttackZone) && f.Name == nameof(AttackZone.RestoredSingleGate))
                {
                    continue;
                }

                if (version < 78
                    && t == typeof(PlayerState)
                    && (f.Name == nameof(PlayerState.CastSpeedScale) || f.Name == nameof(PlayerState.ActionCastScale)))
                {
                    continue;
                }

                if (version < 77
                    && t == typeof(PlayerState)
                    && (f.Name == nameof(PlayerState.FarmGear) || f.Name == nameof(PlayerState.EnhancedBackstepUntil)))
                {
                    continue;
                }

                if (version < 76 && t == typeof(AttackZone) && f.Name == nameof(AttackZone.IndependentAttack))
                {
                    continue;
                }

                if (version < 75 && f.Name.StartsWith("RestoredLate", StringComparison.Ordinal))
                {
                    continue;
                }

                if (version < 74
                    && (t == typeof(PlayerState) || t == typeof(AttackZone) || t == typeof(BossState) || t == typeof(NabelObjective))
                    && f.Name.StartsWith("Restored", StringComparison.Ordinal))
                {
                    continue;
                }

                if (version < 73 && t == typeof(PlayerState) && (f.Name == nameof(PlayerState.JumpPowerUntilTick) ||
                                    f.Name == nameof(PlayerState.ShowtimeUntilTick) || f.Name == nameof(PlayerState.ActionShowtime)))
                {
                    continue;
                }

                if (version < 72 && t == typeof(AttackZone) && f.Name == nameof(AttackZone.Contacts))
                {
                    continue;
                }

                f.SetValue(value, Read(r, f.FieldType, version, f));
            }

            return value;
        }
    }
}

