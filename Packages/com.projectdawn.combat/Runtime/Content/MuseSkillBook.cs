using ProjectDawn.Combat;
namespace DnfRaidDemo
{
    public static partial class MuseRules
    {
        // Cooldowns are from the installed PC SKL. Hit damage/shape/physical travel are
        // explicitly Dawn values until the native independent-attack resolver is recovered.
        static SkillDef MuseDef(
            SkillId id,
            string key,
            string name,
            string slot,
            float cooldown,
            float duration,
            SkillKind kind = SkillKind.Active,
            int tier = 0)
        {
            return new SkillDef
            {
                Id = id,
                Key = "muse_" + key,
                Name = name,
                Group = "뮤즈",
                Slot = slot,
                Icon = "muse_" + key,
                Clip = kind == SkillKind.Buff ? "muse_power_song" : "muse_performance",
                Kind = kind,
                Tier = tier,
                Cooldown = cooldown,
                Lock = duration,
                Duration = duration,
                Mp = kind == SkillKind.Awakening ? 30 : 10,
                Fx = new[] { new FxCue { Effect = "muse_" + key, Duration = duration } },
                Description = name
            };
        }

        static void Attack(
            SkillDef d,
            float damage,
            float delay,
            float forward,
            float width,
            float height,
            int repeat = 1,
            float interval = .15f,
            float velocity = 0)
        {
            d.Hits = new[]{new HitSpec{Damage=damage,Delay=delay,Offset=new RaidVector(forward,0),Half=new RaidVector(width,height),
    Repeat=repeat,Interval=interval,Velocity=new RaidVector(velocity,0),Active=velocity!=0?.7f:.14f,Recovery=.12f}};
        }

        internal static void FillSkills(SkillDef[] all)
        {
            foreach (var old in new[] { SkillId.MusePerformance, SkillId.MusePowerSong, SkillId.MuseHealSong })
            {
                all[(int)old] = new SkillDef
                {
                    Id = old,
                    Key = "retired_muse_" + (int)old,
                    Name = "이전 뮤즈 스킬",
                    Group = "사용 종료",
                    Clip = "muse_idle",
                    Kind = SkillKind.Buff
                };
            }

            all[24] = MuseDef(SkillId.MuseHandRelax, "warmingup", "손 풀기", "", 4, .4f);
            Attack(all[24], 110, .12f, 1.3f, 1.2f, .6f);
            all[25] = MuseDef(SkillId.MuseEqualizer, "activeequalizer", "액티브 이퀄라이저", "", 5, .55f);
            Attack(all[25], 180, .2f, 1.3f, 1.2f, .7f, 1, .1f, 9);
            all[26] = MuseDef(SkillId.MuseNightDream, "nightanddream", "밤과 꿈", "R", 10, .65f, SkillKind.Buff);
            all[26].Description = "가까운 파티원의 HP를 회복합니다.";
            all[27] = MuseDef(SkillId.MuseHotDebut, "hotdebut", "핫 데뷔", "", 5, .35f);
            all[27].Advance = 12;
            all[27].AdvanceUntil = .25f;
            all[27].Invulnerable = .35f;
            Attack(all[27], 160, .27f, 2.6f, 1.6f, .8f);
            all[28] = MuseDef(SkillId.MuseEffectorPower, "effectorpower", "이펙터 온 : 파워", "Q", 0, .3f, SkillKind.Buff);
            all[28].Mp = 0;
            all[28].Description = "파워 악보를 펼칩니다. A·S·D 음표로 속도·화력·범위 연주를 완성하세요.";
            all[29] = MuseDef(SkillId.MuseCultureShock, "cultureshock", "컬쳐 쇼크", "A", 5, 1.47f);
            Attack(all[29], 95, .48f, 1.6f, 1.8f, .8f, 3, .29f);
            all[30] = MuseDef(SkillId.MuseEffectorGroove, "effectorgroove", "이펙터 온 : 그루브", "W", 0, .3f, SkillKind.Buff);
            all[30].Mp = 0;
            all[30].Description = "그루브 악보를 펼칩니다. A·S·D 음표로 해제·보호막·회복 연주를 완성하세요.";
            all[31] = MuseDef(SkillId.MuseStreetPerformance, "busking", "거리 공연", "S", 10, .8f);
            Attack(all[31], 100, .18f, 1.4f, 2.1f, 1, 4, .14f);
            all[32] = MuseDef(SkillId.MuseVivid, "vivid", "비비드", "", 7, .65f);
            Attack(all[32], 240, .18f, 1, 1, .8f, 1, .1f, 11);
            all[33] = MuseDef(SkillId.MuseLovelyTempo, "lovelytempo", "러블리 템포", "E", 10, .7f, SkillKind.Buff);
            all[33].BuffSeconds = 300;
            all[33].Description = "같은 방의 파티원에게 힘·지능과 공격력 버프를 제공합니다.";
            all[34] = MuseDef(SkillId.MusePoppingSpectrum, "poppingspectrum", "파핑파핑 스펙트럼", "D", 15, 1.44f);
            Attack(all[34], 135, .44f, 300f / 56f, 1.8f, 1.7f, 4, .18f);
            all[35] = MuseDef(SkillId.MuseDaCapo, "dacapo", "다 카포", "", 15, 1);
            Attack(all[35], 240, .22f, 2.5f, 2.6f, .9f, 2, .4f);
            all[36] = MuseDef(SkillId.MusePowerForte, "powerforte", "파워 포르테", "", 20, 1);
            Attack(all[36], 180, .24f, 1.5f, 1.4f, 1, 5, .11f, 7);
            all[37] = MuseDef(SkillId.MuseSoundOfMuse, "soundofmuse", "사운드 오브 뮤즈", "F", 45, 3.38f);
            all[37].Hits = new[]
            {
                new HitSpec { Delay = .36f, Offset = new RaidVector(1.8f, 0), Half = new RaidVector(3.2f, 1.5f), Damage = 435 },
                new HitSpec
                {
                    Delay = .9f,
                    Repeat = 7,
                    Interval = .32f,
                    Offset = new RaidVector(1.8f, 0),
                    Half = new RaidVector(3.2f, 1.5f),
                    Damage = 145
                }
            };
            all[38] = MuseDef(SkillId.MuseOnTheStage, "onthestage", "온 더 스테이지", "Y", 160, 6.8f, SkillKind.Awakening, 1);
            all[38].Invulnerable = 6.8f;
            all[38].Description = "25초 힘·지능 버프. 연주 중 음표 3개 이상 성공하면 앵콜을 획득합니다.";
            Attack(all[38], 150, .8f, 1.6f, 6, 2.7f, 12, .4f);
            all[39] = MuseDef(SkillId.MuseDropTheBeat, "dropthebeat", "드랍 더 비트", "G", 30, 1.1f);
            Attack(all[39], 900, .68f, 3, 2.5f, 1.3f);
            all[40] = MuseDef(SkillId.MuseFanService, "fanservice", "팬 서비스", "U", 30, 1, SkillKind.Buff);
            all[40].Description = "같은 방에서 쓰러진 파티원을 회복시킵니다. 파티 공용 부활 횟수를 사용합니다.";
            all[41] = MuseDef(SkillId.MuseDazzlingScene, "dazzlingscene", "눈부신 광경", "", 40, 1.6f);
            Attack(all[41], 160, .3f, 2, 4, 1.6f, 8, .15f);
            all[42] = MuseDef(SkillId.MuseSpecialOpening, "specialopening", "스페셜 오프닝", "J", 40, 1.4f);
            Attack(all[42], 300, .3f, 1.5f, 3, 1.7f, 4, .24f);
            all[43] = MuseDef(SkillId.MuseVariationOfLight, "variationoflight", "빛의 변주", "", 50, 1.6f);
            Attack(all[43], 240, .3f, 2, 4, 1.9f, 6, .18f);
            all[44] = MuseDef(SkillId.MuseIntro, "introshineonme", "INTRO : 샤인 온 미", "", 170, 4.1f, SkillKind.Awakening, 2);
            all[44].Invulnerable = 4.1f;
            Attack(all[44], 400, .7f, 2, 6, 2.7f, 6, .45f);
            all[45] = MuseDef(SkillId.MuseDreamingTrilogy, "dreamingtrilogy", "꿈꾸는 트릴로지", "H", 60, 1.9f);
            Attack(all[45], 440, .3f, 2.4f, 4.5f, 2.1f, 3, .5f);
            all[46] = MuseDef(SkillId.MuseFinale, "finale", "FINALE : 특별한 이야기", "T", 270, 8.1f, SkillKind.Awakening, 3);
            all[46].Invulnerable = 8.1f;
            all[46].Description = "온 더 스테이지와 연동하는 35초 파티 화력 강화. 음표 성공으로 앵콜을 준비합니다.";
            all[46].Hits = new[]
            {
                new HitSpec
                {
                    Delay = 4.26f,
                    Repeat = 11,
                    Interval = .1f,
                    Offset = new RaidVector(1, 0),
                    Half = new RaidVector(7, 3),
                    Damage = 3120 * .35f / 11
                },
                new HitSpec
                {
                    Delay = 5.96f,
                    Repeat = 3,
                    Interval = .05f,
                    Offset = new RaidVector(1, 0),
                    Half = new RaidVector(7, 3),
                    Damage = 3120 * .65f / 3
                }
            };
            all[47] = MuseDef(SkillId.MuseEncore, "encore", "앵콜", "", 0, 1.08f, SkillKind.Buff);
            all[47].Invulnerable = 1.08f;
            all[47].Mp = 0;
            all[47].Description = "각성 연주 음표 3개 이상 성공 후 60초 이내 사용. 성공 개수에 따라 버프를 5~8초 연장하거나 다시 적용합니다.";
            all[48] = MuseDef(SkillId.MuseMainStar, "mainstar", "오늘의 주인공", "", 10, .65f, SkillKind.Buff);
            all[48].Description = "파티원의 최대 HP를 높입니다.";
            // v145 (user 2026-11-12: "원작에 맞추면서"): action length = the skill's PC body chain (character/archer/animation, per-frame DELAY;
            //  Tools/ImportMusePcBodies.py CHAINS / Resources/MusePc/manifest.json). The awakenings (On the Stage, Intro, Finale, Encore) and the
            //  two Effector scores keep their source-callback timing; Lock = the whole chain as before (the Muse has no separate recovery rule yet).
            PcLength(all[24], .66f);   // warmingupbody_body
            PcLength(all[25], .52f);   // activeequalizerbody_00
            PcLength(all[26], .672f);  // nightanddreambody_body
            PcLength(all[27], .59f);   // hotdebutdisappear_body + hotdebutappear_body
            PcLength(all[31], .9f);    // busking_body
            PcLength(all[32], 1.04f);  // vividjump_body + vividshoot_body
            PcLength(all[33], 1.088f); // lovelytempocast_body + lovelytempo_body
            PcLength(all[35], .8f);    // dacapobodya_04
            PcLength(all[36], .84f);   // powerforte start + charge + shoot
            PcLength(all[39], .85f);   // dropthebeat start + loop + end
            PcLength(all[40], 1.149f); // fanservice_body
            PcLength(all[41], 1.596f); // dazzlingscene cast + 01 + 02 + 03
            PcLength(all[42], .88f);   // specialopeningsolobody_04
            PcLength(all[43], .55f);   // variationoflightcasting_body (the amp object plays on)
            PcLength(all[45], 5.302f); // dreamingtrilogybody_00 + 02 .. 07
            PcLength(all[48], .76f);   // mainstar_cast_body + mainstar_shot_body
                                       // v152 (user 2026-11-12: "타격시점 개선"): the first hit lands when the original creates the hitting object -- the body ANI's
                                       //  [OFFSET] event (Research/muse-pc-20261112/offsets-*.json) plus the object ANI's first [ATTACK BOX] frame. Hit counts, intervals,
                                       //  areas and damage are still Dawn values (the .skl multi-hit rules are a later step). Already on source moments: Culture Shock
                                       //  (hand effects .48 / .77 / 1.06), Sound of Muse (wave .36, ResetHit .9 + n x .32), Finale (play / climax attack boxes).
            PcHit(all[24], .24f);   // warmingup: 'create Warming Up Wave'
            PcHit(all[25], .27f);   // activeequalizer: 'create wave'
            PcHit(all[27], .21f);   // hotdebut: 'CreatePassive' (start of the appear body)
            PcHit(all[32], .56f);   // vivid: 'Shoot' (vividshoot_body 180 ms)
            PcHit(all[34], .5f);    // poppingspectrum: 'CreateEqualizer' .44 + the object's first attack frame 60 ms
            PcHit(all[35], .15f);   // dacapo: 'create Equalizer'
            PcHit(all[36], .48f);   // powerforte: 'Shoot' (powerforteshoot_body 240 ms)
            PcHit(all[38], .84f);   // onthestage: 'CreateAttackObject'
            PcHit(all[39], .48f);   // dropthebeat: the amp lands (dropthebeatshockwave.obj)
            PcHit(all[41], .586f);  // dazzlingscene: 'shoot1'
            PcHit(all[42], .45f);   // specialopening: 'create Special Opening Light Effect'
            PcHit(all[43], .37f);   // variationoflight: 'shoot'
            PcHit(all[44], .78f);   // introshineonme: 'BrillianceAttack'
            PcHitRules(all);

            // 2026-11-20 "스킬 값을 원작 %로 재구성": hit damage = the original % (RaidSkillRates, Tools/ImportPcSkillDamage.py)
            for (int i = 24; i <= 48; i++)
            {
                RaidSkillRates.ApplyMuse(all[i]);
            }
        }

        static void PcHit(SkillDef d, float delay)
        {
            d.Hits[0].Delay = delay;
        }

        // v153 (user 2026-11-12: "횟수 간격 범위 수정"): hit counts / intervals / shares from each .skl's default [damage group]
        //  ([base attack] share per attack, [multi hit] attack default|code <count> <interval ms>); the cast's total damage is unchanged.
        //  Each part: start (s), count, interval (s), share of the cast. Areas (source px, x 1.15 / 56 / 32 per world unit) only where the
        //  hitting object stands still and its ANI has [ATTACK BOX] frames; travelling objects keep their Dawn area.
        static HitSpec Clone(HitSpec h) => new HitSpec
        {
            Delay = h.Delay,
            Telegraph = h.Telegraph,
            Active = h.Active,
            Recovery = h.Recovery,
            Damage = h.Damage,
            Radius = h.Radius,
            Shape = h.Shape,
            Offset = h.Offset,
            Half = h.Half,
            Velocity = h.Velocity,
            Follow = h.Follow,
            Repeat = h.Repeat,
            Interval = h.Interval,
            Push = h.Push,
            Lift = h.Lift,
            Reaction = h.Reaction
        };

        static void PcHits(SkillDef d, params float[] parts)
        {
            float total = 0;

            foreach (var h in d.Hits)
            {
                total += h.Damage * System.Math.Max(1, h.Repeat);
            }

            var list = new HitSpec[parts.Length / 4];

            for (int i = 0; i < list.Length; i++)
            {
                var h = Clone(d.Hits[0]);
                int n = (int)parts[i * 4 + 1];
                h.Delay = parts[i * 4];
                h.Repeat = n;
                h.Interval = parts[i * 4 + 2];
                h.Damage = total * parts[i * 4 + 3] / n;
                list[i] = h;
            }

            d.Hits = list;
        }

        static void PcArea(SkillDef d, int hit, float x0, float x1, float halfDepth)
        {
            const float k = 1.15f;
            d.Hits[hit].Offset = new RaidVector((x0 + x1) * .5f * k / 56f, 0);
            d.Hits[hit].Half = new RaidVector((x1 - x0) * .5f * k / 56f, halfDepth * k / 32f);
        }

        static void PcHitRules(SkillDef[] all)
        {
            PcHits(all[24], .24f, 3, .19f, 1f);                                   // warmingup: attack1 code 3 190
            PcHits(
                all[29],
                .48f,
                1,
                .1f,
                .2f,
                .77f,
                1,
                .1f,
                .3f,
                1.06f,
                1,
                .1f,
                .5f); // cultureshock: attack1 / 2 / 3 = .2 / .3 / .5 on the three hand effects
            PcHits(all[32], .56f, 4, .08f, 1f);                                   // vivid: default 4 80
            PcHits(all[34], .5f, 4, .06f, 1f);
            PcArea(all[34], 0, 20, 600, 60);        // poppingspectrum: default 4 60; equalizer boxes at 300 px
            PcHits(
                all[35],
                .15f,
                5,
                .08f,
                .5f,
                .55f,
                5,
                .08f,
                .5f);                 // dacapo: attack1 / attack2 code 5 80 each (attack2 right after attack1: assumption)
            PcHits(all[36], .48f, 4, .1f, 1f);                                    // powerforte: default 4 100
            PcHits(all[38], .84f, 13, .24f, 1f);                                  // onthestage: default 13 240
            PcHits(
                all[39],
                .48f,
                1,
                .1f,
                .15f,
                .58f,
                4,
                .1f,
                .85f);                 // dropthebeat: attack1 .15 (amp), finish .85 default 4 100 (explosion 100 ms later)
            PcArea(all[39], 0, -75, 475, 60);
            PcArea(all[39], 1, 0, 400, 60);
            PcHits(
                all[41],
                .586f,
                3,
                .12f,
                1f / 3,
                .936f,
                3,
                .12f,
                1f / 3,
                1.266f,
                3,
                .12f,
                1f / 3); // dazzlingscene: attack1-3 code 3 120 on shoot1-3
            PcHits(all[42], .45f, 1, .1f, 1f);
            PcArea(all[42], 0, -392, 308, 100);     // specialopening: attack1 once; the light effect's box
            PcHits(
                all[43],
                .69f,
                1,
                .1f,
                .3f,
                .97f,
                13,
                .384f,
                .2f,
                5.87f,
                1,
                .1f,
                .5f);
            //  'shoot' 340 ms creates the butterfly 0x680ed9f; at its ANI time > const 1 = 350 ms it sets the amp 0x680ed9e to state 3
            //  (144ef6530) = LoopStart 180 ms with "attack1" (144ef9e1e) -> 690 ms; ANI end -> state 4 (144ef66d2) 870 ms, "attack2"
            //  enabled at ANI time >= const 6 = 100 ms (144ef672d) -> 970 ms; ANI time > static 2 = 5000 ms -> state 5 "finish" 5870 ms
            PcArea(all[43], 0, 0, 700, 90);    // the amp const 0 = 350 px ahead (144efd422), its ANIs' [ATTACK BOX] -350 -90 / 700 180
            PcArea(all[43], 1, 0, 700, 90);
            PcArea(all[43], 2, 0, 700, 90);
            PcHits(
                all[44],
                .78f,
                5,
                .12f,
                .3f,
                1.14f,
                7,
                .17f,
                .4f,
                3.54f,
                1,
                .1f,
                .3f); // introshineonme: attack1 default 5 120 (Brilliance), attack2 7 170 (SpotLight), finish
            PcArea(all[44], 0, -750, 750, 450);
            PcArea(all[44], 1, -750, 750, 450);
            PcArea(all[44], 2, -750, 750, 450);
            PcArea(all[27], 0, -90, 90, 30);                                      // hotdebut: its object's box
            foreach (var h in all[37].Hits)
            {
                h.Offset = new RaidVector(0, 0);
                h.Half = new RaidVector(375 * 1.15f / 56f, 90 * 1.15f / 32f);
            } // soundofmuse: wave box 750 x 180 on the caster
        }

        static void PcLength(SkillDef d, float seconds)
        {
            d.Duration = d.Lock = seconds;

            if (d.Fx != null && d.Fx.Length > 0)
            {
                d.Fx[0].Duration = seconds;
            }
        }
    }
}
