using ProjectDawn.View;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace DnfRaidDemo
{
    // v66 mob room between named encounters (server: RaidSimulation.NabelCorridor). Mobs use the raid's own monsters;
    // v130: their clips are the original ANIs (frame order, DELAY, IMAGE POS) except the iceman (no source ANI found).
    public sealed partial class RaidDemoApp
    {
        // The mob objectives themselves mark the room on the client (independent of the replicated flag).
        bool NabelCorridorActive => sim != null
            && sim.IsNabel
            && (sim.NabelCorridor || sim.NabelObjectives.Exists(o => o.Kind == NabelObjectiveKind.CorridorMob));

        bool NabelCorridorRoomCleared => NabelCorridorActive
            && !sim.NabelObjectives.Exists(o => o.Kind == NabelObjectiveKind.CorridorMob && o.Active);
        bool corridorArtLoaded, corridorTravelSent;
        float nabelQaGateSince = -1, corridorGateSince = -1;

        void LoadCorridorArt()
        {
            if (corridorArtLoaded)
            {
                return;
            }

            corridorArtLoaded = true;
            var doc = Resources.Load<TextAsset>("NabelCorridor/manifest");

            if (doc != null)
            {
                foreach (var e in JsonUtility.FromJson<BkDoc>(doc.text).effects)
                {
                    fx[e.id] = e;
                    SheetSoon(e);
                }
            }
        }

        // Raid monsters from Tools/ImportCorridorMobArt.py (source art faces left). Scales put normal mobs at ~140 px
        // and Traumat elites at ~220 px on screen, at or above player height (user rule, v69).
        static string CorridorMobArt(int v) => v == RaidSimulation.MobNightmare ? "nightmare" : v == RaidSimulation.MobBot ? "bot" : v == RaidSimulation.MobIceman ? "iceman" : v == RaidSimulation.MobDestruction ? "destruction" :
         v == RaidSimulation.MobGrasping ? "grasping" : v == RaidSimulation.MobTragedy ? "tragedy" : "seeker";

        static float CorridorMobScale(int v) => v == RaidSimulation.MobNightmare ? .9f : v == RaidSimulation.MobBot ? 1.6f : v == RaidSimulation.MobIceman ? 1.08f : v == RaidSimulation.MobDestruction ? .95f :
         v == RaidSimulation.MobGrasping ? .7f : v == RaidSimulation.MobTragedy ? .8f : 1.05f;

        static string CorridorMobName(int v) => v == RaidSimulation.MobNightmare
            ? "무의식의 사념" /* 2026-12-07 live .mob <7::AG_Subconsciousness_green_name> */: v == RaidSimulation.MobDestruction
                ? "파멸의 트라우마트"
                : v == RaidSimulation.MobGrasping ? "집착의 트라우마트" : v == RaidSimulation.MobTragedy ? "참혹의 트라우마트" : null;

        // v101 mob reactions (server: RaidSimulation.MobReact): a launched mob is drawn StartHeight px above its shadow in the hit
        //  pose, a mob on the floor holds the last frame of its down clip, a struck mob flashes white for a moment.
        static string MobReactAnim(NabelObjective o, string other) => o.State == RaidSimulation.MobAir
            ? "hit"
            : o.State == RaidSimulation.MobLying ? "down" : other;

        float MobHoldLast(string id, float age)
        {
            BkEffect e;
            return fx.TryGetValue(id, out e) && !HasSequence(e) && e.fps > 0 ? Mathf.Min(age, (e.frameCount - .5f) / e.fps) : age;
        } // source clips hold their last frame themselves
          // v130 (user: monster animations too fast): the Nabel mobs' clips are their original ANIs (Tools/ImportCorridorMobArt.py).
          //  The attack clip runs on its own DELAYs from the swing start, shifted so the source hit frame ('hit', from the action's
          //  [FRAME] trigger) meets the server's hit (NabelMobSwing zone: tell 0.5 s, elites 0.8 s); a hit that comes earlier in the
          //  source holds the first frame for the difference. It plays to its end after the swing state is over unless the mob
          //  is struck or walks off. The server swing timing itself is still the v66 one, not the source's.
        static float MobServerHitSeconds(int variant) => RaidSimulation.NabelCorridorTellTicks * RaidSimulation.FixedStep * (RaidSimulation.NabelMobElite(variant)
            ? 1.6f
            : 1f);

        float MobAttackClock(string id, int variant, float sinceSwing)
        {
            BkEffect e;

            if (!fx.TryGetValue(id, out e) || !HasSequence(e))
            {
                return sinceSwing;
            }

            return Mathf.Max(0, sinceSwing + e.hit - MobServerHitSeconds(variant));
        }

        bool MobAttackRunning(string id, int variant, float sinceSwing)
        {
            BkEffect e;
            return fx.TryGetValue(id, out e)
                && HasSequence(e)
                && sinceSwing >= 0
                && MobAttackClock(id, variant, sinceSwing) < EffectLength(e);
        }
        static readonly Color MobHitFlash = new Color(1.6f, 1.6f, 1.6f);
        //   Bakal drake / drake soldier / drake rider / dragon soldier: [apply absolute time] 200, [shaking] min 1 max 3,
        //    [apply hitstun shaking power rate] 1.0, [shaking frequency] 30, [use shaking dissipation],
        //    [layer effect] [frequency rate] 1.0 [alpha max] 100 [body only]
        //   Teana engineer bot: the same with time 50, min 1 max 1.  Engraved genesis seekers: no block -> none.
        //  On hit:  power = (int)(attack hit stun ms * power rate * 0.01), raised to min, capped at max; lasts the absolute time.
        //  Per frame: power fades power*(1-t)^2 (ease mode 2, dissipation) and is clamped to [min,max] again;
        //   the body is moved +-power px on x only, the sign flipping as a square wave of period 2*frequency ms
        //   (negative for the first and last quarter); a white layer of alpha |sin(ms * rate deg)| * alpha max / 255 covers the body.
        //  Attack hit stun: the .atk [force hit stun time] (Fatal Blood 1/2/3hit.atk 1000) or else the weapon row of
        //   swordman.chr [weapon hit info] -- great sword: cut, blood, 120, 1.4.
        //  Not read from the engine yet: the (2 - character stat) factor applied to hit stun, taken as 1.
        public const int GreatSwordHitStunMs = 120;

        static int HitStunMs(int skill) => skill == (int)SkillId.FatalBlood ? 1000 : GreatSwordHitStunMs;

        static bool MobDamagedEffect(int variant, out int time, out int min, out int max)
        {
            time = min = max = 0;

            if (variant >= 20 && variant < 30)
            {
                time = 200;
                min = 1;
                max = 3;
                return true;
            }

            if (variant == RaidSimulation.MobBot)
            {
                time = 50;
                min = 1;
                max = 1;
                return true;
            }

            return false;
        }
        const int MobShakeFrequencyMs = 30, MobLayerAlphaMax = 100;
        const float MobShakePowerRate = 1f, MobLayerRate = 1f;
        float mobHitAgeNow = 99;
        int mobHitStunNow = GreatSwordHitStunMs;
        readonly Dictionary<int, int> predictedMobHitSkill = new Dictionary<int, int>();

        // Newest hit on this mob inside the feedback time: the local player's pre-shown hit or anyone's confirmed one.
        void MobHitClock(NabelObjective o, bool pre, float preAge)
        {
            CombatEvent ev = MobHitEvent(o.Id);
            int skill;

            if (pre && (ev == null || preAge <= ev.Age))
            {
                mobHitAgeNow = preAge;
                mobHitStunNow = HitStunMs(predictedMobHitSkill.TryGetValue(o.Id, out skill) ? skill : -1);
            }
            else if (ev != null)
            {
                mobHitAgeNow = ev.Age;
                mobHitStunNow = HitStunMs(ev.Skill);
            }
            else
            {
                mobHitAgeNow = 99;
            }
        }
        // v108 (300 fps): one pass over the events per frame instead of one search per mob (27 mobs x 300 events x string work).
        int mobHitCacheFrame = -1;
        readonly Dictionary<int, CombatEvent> mobHitNewest = new Dictionary<int, CombatEvent>();

        CombatEvent MobHitEvent(int mobId)
        {
            if (mobHitCacheFrame != Time.frameCount)
            {
                mobHitCacheFrame = Time.frameCount;
                mobHitNewest.Clear();

                foreach (var e in sim.Events)
                {
                    if (e.Age >= .25f
                        || e.Kind != "NabelMobHit"
                        || string.IsNullOrEmpty(e.FeedbackKey)
                        || !e.FeedbackKey.StartsWith("mob/", System.StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int slash = e.FeedbackKey.IndexOf('/', 4), id = 0;

                    if (slash <= 4)
                    {
                        continue;
                    }

                    for (int i = 4; i < slash; i++)
                    {
                        int c = e.FeedbackKey[i] - '0';

                        if (c < 0 || c > 9)
                        {
                            id = -1;
                            break;
                        }

                        id = id * 10 + c;
                    }

                    if (id < 0)
                    {
                        continue;
                    }

                    CombatEvent old;

                    if (!mobHitNewest.TryGetValue(id, out old) || e.Age < old.Age)
                    {
                        mobHitNewest[id] = e;
                    }
                }
            }

            CombatEvent hit;
            return mobHitNewest.TryGetValue(mobId, out hit) ? hit : null;
        }

        PlayerState NearestAlive(Vector2 at)
        {
            PlayerState best = null;
            float bd = float.MaxValue;

            foreach (var p in sim.Players)
            {
                if (p.Hp <= 0)
                {
                    continue;
                }

                float d = ((Vector2)p.Position - at).sqrMagnitude;

                if (d < bd)
                {
                    bd = d;
                    best = p;
                }
            }

            return best;
        }
        // Source px -> screen px (rooms are laid out 56 source px per world unit).
        float SourcePx => (ScreenPoint(new Vector2(1, 0)).x - ScreenPoint(Vector2.zero).x) / 56f;

        public static int MobShakePx(int hitStunMs, int ms, int time, int min, int max)
        {
            if (ms < 0 || ms >= time)
            {
                return 0;
            }

            int power = Mathf.Min(Mathf.Max(min, (int)(hitStunMs * MobShakePowerRate * .01f)), max);
            float t = ms / (float)time;
            power = (int)(power * (1 - t) * (1 - t));
            power = Mathf.Min(Mathf.Max(min, power), max);
            int r = ms % (2 * MobShakeFrequencyMs);
            float tri = r < MobShakeFrequencyMs ? 2f * r / MobShakeFrequencyMs : 2f - 2f * (r - MobShakeFrequencyMs) / MobShakeFrequencyMs;
            return (int)tri == 0 ? -power : power;
        }

        public static float MobLayerAlpha(int ms, int time) => ms < 0 || ms >= time
            ? 0
            : (int)(Mathf.Abs(Mathf.Sin(ms * MobLayerRate * Mathf.Deg2Rad)) * MobLayerAlphaMax) / 255f;

        float MobShake(int variant)
        {
            int time, min, max;

            if (!MobDamagedEffect(variant, out time, out min, out max) || mobHitAgeNow < 0)
            {
                return 0;
            }

            return MobShakePx(mobHitStunNow, Mathf.FloorToInt(mobHitAgeNow * 1000), time, min, max) * SourcePx;
        }

        float MobWhiteLayer(int variant)
        {
            int time, min, max;

            if (!MobDamagedEffect(variant, out time, out min, out max) || mobHitAgeNow < 0)
            {
                return 0;
            }

            return MobLayerAlpha(Mathf.FloorToInt(mobHitAgeNow * 1000), time);
        }

        // The same frame once more as a white silhouette (source layer effect, body only).
        void DrawMobWhiteLayer(string id, float time, Vector2 point, float scale, int facing, float alpha, bool loop)
        {
            if (alpha <= 0 || Event.current.type != EventType.Repaint)
            {
                return;
            }

            BkEffect effect;

            if (time < 0 || !fx.TryGetValue(id, out effect))
            {
                return;
            }

            var sheet = GetSheet(effect.resource, effect.width, effect.height, effect.frames);

            if (sheet.Order.Length == 0 || sheet.Texture == null)
            {
                return;
            }

            int count = effect.frameCount > 0 ? effect.frameCount : sheet.Order[sheet.Order.Length - 1] + 1;
            int frame = EffectFrameAt(effect, count, time, loop, 0);
            int row;

            if (frame < 0 || !sheet.ByFrame.TryGetValue(frame, out row))
            {
                return;
            }

            if (animaColorize == null)
            {
                var shader = Resources.Load<Shader>("AnimaOriginalMechanics/Colorize");

                if (shader != null)
                {
                    animaColorize = new Material(shader);
                }
            }

            if (animaColorize == null)
            {
                return;
            }

            scale *= BerserkerFxSize(id);
            int[] r = sheet.Rows;
            float w = r[row + 3], h = r[row + 4];
            var screen = new Rect(
                point.x + (r[row + 5] - effect.anchor[0]) * scale,
                point.y + (r[row + 6] - effect.anchor[1]) * scale,
                w * scale,
                h * scale);
            var uv = new Rect(r[row + 1] / (float)sheet.Width, 1f - (r[row + 2] + h) / sheet.Height, w / sheet.Width, h / sheet.Height);
            var saved = GUI.matrix;

            if (facing < 0)
            {
                GUIUtility.ScaleAroundPivot(new Vector2(-1, 1), point);
            }

            animaColorize.SetVector("_Hsl", new Vector4(0, 0, 1, 0));
            animaColorize.SetVector("_Mono", new Vector4(1, 1, 1, 1));
            animaColorize.SetFloat("_Additive", 0);
            WorldDraw.DrawTexture(screen, sheet.Texture, uv, 0, 0, 0, 0, new Color(1, 1, 1, alpha * partySkillOpacity), animaColorize);
            GUI.matrix = saved;
        }

        void DrawCorridorSeeker(NabelObjective o, string anim, float age, Color tint)
        {
            var at = ScreenPoint(o.Position);
            bool elite = RaidSimulation.NabelMobElite(o.Variant);
            float w = elite ? 110 : 60, up = Mathf.Max(0, o.StartHeight), sh = 1f / (1f + up / 120f);
            TintTexture(ring, new Rect(at.x - w * sh * .5f, at.y - w * sh * .15f, w * sh, w * sh * .3f), new Color(0, 0, 0, .4f * tint.a));
            var lift = Vector2.zero; // v130: the engineer bot's hover is its source [floating height] 90, baked into its anchor (was 40 screen px)
            string id = "corridor_" + CorridorMobArt(o.Variant) + "_" + anim;
            float clip = anim == "down" ? MobHoldLast(id, age) : age;
            var body = at + lift - new Vector2(MobShake(o.Variant), up);
            DrawEffect(
                id,
                clip,
                body,
                CorridorMobScale(o.Variant),
                o.Direction < 0 ? 1 : -1,
                tint,
                anim != "down"); // hit loops for the whole stun (a 1-frame clip would otherwise end and vanish)
            DrawMobWhiteLayer(
                id,
                clip,
                body,
                CorridorMobScale(o.Variant),
                o.Direction < 0 ? 1 : -1,
                MobWhiteLayer(o.Variant) * tint.a,
                anim != "down");
            DrawMobFreeze(o, body, 1.15f); // 2026-11-21 freeze (RaidDemoApp.ElementStatus.cs)
            DrawMobConfuse(o, body); // 2026-12-10 CONFUSE from 드랍 더 비트 VP2 (RaidDemoApp.MuseVp.cs)
        }

        bool DrawNabelCorridorObjective(NabelObjective o)
        {
            if (o.Kind != NabelObjectiveKind.CorridorMob)
            {
                return false;
            }

            LoadCorridorArt();
            var at = ScreenPoint(o.Position);
            bool swing = o.State == 1;
            float stateAge = (PresentationVisualTick - o.StateStartTick) / 60f;
            var hitEv = MobHitEvent(o.Id);

            if (hitEv != null && hitEv.Age >= .18f)
            {
                hitEv = null;
            }

            bool hit = hitEv != null; // v108: by the hit's mob id, cached per frame
            var near = NearestAlive(o.Position);
            bool walking = near != null
                && ((Vector2)near.Position - (Vector2)o.Position).magnitude > RaidSimulation.NabelCorridorMobReach * .9f;
            float preAge;
            bool pre = PredictedMobHit(o.Id, out preAge);
            bool stunned = o.State == 2 || pre;

            if (stunned)
            {
                hit = true; // v72 hit stun (server state), v73 own hits pre-shown
            }

            bool thrown = o.State == RaidSimulation.MobAir || o.State == RaidSimulation.MobLying;
            // v130: the attack clip keeps its own clock from the swing start (see MobAttackClock)
            // 2026-11-30: the swing clock is the sim's (NabelObjective.BodyTick, RaidMonsterPose.cs); own predicted hits still cut it here
            float sinceSwing = swing
                ? (PresentationVisualTick - o.StateStartTick) / 60f
                : !(hit || thrown) && o.BodyTick >= 0 ? (PresentationVisualTick - o.BodyTick) / 60f : -1;
            string attackId = "corridor_" + CorridorMobArt(o.Variant) + "_attack";
            bool attacking = swing || sinceSwing >= 0 && !walking && MobAttackRunning(attackId, o.Variant, sinceSwing);
            string anim = MobReactAnim(o, attacking ? "attack" : hit ? "hit" : walking ? "walk" : "idle");
            // A one-shot "hit" clip plays from the hit itself (was the encounter clock: past its end, so the mob vanished).
            MobHitClock(o, pre, preAge);
            int ft, fa, fb;
            bool sourceFlash = MobDamagedEffect(
                o.Variant,
                out ft,
                out fa,
                out fb); // v104: mobs with a source block flash through the white layer instead
            DrawCorridorSeeker(
                o,
                anim,
                thrown
                    ? stateAge
                    : attacking
                        ? MobAttackClock(attackId, o.Variant, swing ? stateAge : sinceSwing)
                        : hit ? (pre ? preAge : o.State == 2 ? stateAge : hitEv.Age) : sim.Elapsed + o.Id * .37f,
                swing
                    ? new Color(1, .8f, .8f)
                    : !sourceFlash && (hitEv != null && hitEv.Age < .1f || pre && preAge < .1f) ? MobHitFlash : Color.white);
            mobHitAgeNow = 99;
            float hp = Mathf.Clamp01(o.Hp / Mathf.Max(1, o.MaxHp));
            bool elite = RaidSimulation.NabelMobElite(o.Variant);
            float bw = elite ? 120 : 56, top = elite ? 235 : 150;

            // 2026-12-07: the nightmare monster ([use boss hp gague ui]) is on the original boss bar (RaidDemoApp.UiHud.cs UhNightmareMob); this head
            //  bar + name are project-made (no original nameplate data) and sat over the centre stay notice, so it has none
            if (o.Variant == RaidSimulation.MobNightmare)
            {
                if (swing && stateAge < .5f)
                {
                    Label(new Rect(at.x - 20, at.y - top - 50, 40, 24), "!", 22, new Color(1, .4f, .3f), true, TextAnchor.MiddleCenter);
                }

                return true;
            }

            Fill(new Rect(at.x - bw * .5f, at.y - top, bw, elite ? 7 : 5), Color.black);
            Fill(new Rect(at.x - bw * .5f, at.y - top, bw * hp, elite ? 7 : 5), new Color(.95f, .3f, .25f));
            var name = CorridorMobName(o.Variant);

            if (name != null)
            {
                Label(new Rect(at.x - 110, at.y - top - 24, 220, 22), name, 15, new Color(1, .75f, .55f), true, TextAnchor.MiddleCenter);
            }

            if (swing && stateAge < .5f)
            {
                Label(new Rect(at.x - 20, at.y - top - 50, 40, 24), "!", 22, new Color(1, .4f, .3f), true, TextAnchor.MiddleCenter);
            }

            return true;
        }

        // v96: a killed mob bursts with the project's explosion sprite (Resources/Art/boss_explosion, 10 frames at 16 fps)
        //  -- user: 터지는 느낌, 기존 스프라이트.
        void DrawMobDeathBursts()
        {
            if (sim == null)
            {
                return;
            }

            foreach (var e in sim.Events)
            {
                if (e.Kind != "NabelMobDown" || e.RoomId != ViewedRoom || e.Age > .7f)
                {
                    continue;
                }

                var mob = sim.NabelObjectives.Find(o => o.Id == (int)e.Value && o.Kind == NabelObjectiveKind.CorridorMob);
                bool elite = mob != null && RaidSimulation.NabelMobElite(mob.Variant);
                Sprite(
                    "boss_explosion",
                    "play",
                    ScreenPoint(e.Position) + new Vector2(0, 6),
                    elite ? .75f : .42f,
                    1,
                    e.Age,
                    Color.white,
                    true);
            }
        }

        void DrawCorridorFallen()
        {
            if (!NabelCorridorActive)
            {
                return;
            }

            LoadCorridorArt();
            var view = GUI.matrix;
            ApplyNabelCamera(NabelCombatZoom);

            foreach (var o in sim.NabelObjectives)
            {
                if (!o.Active && o.Kind == NabelObjectiveKind.CorridorMob && o.State == 9)
                {
                    float age = (PresentationVisualTick - o.StateStartTick) / 60f;
                    bool flying = o.StartHeight > 0;

                    if (age > .7f && !flying)
                    {
                        continue; // a thrown body stays until it lands
                    }

                    {
                        float pa;
                        bool pr = PredictedMobHit(o.Id, out pa);
                        MobHitClock(o, pr, pa);
                    } // v104: the killing blow shakes and flashes the body too (the engine sets it up before the HP check)
                    DrawCorridorSeeker(o, flying ? "hit" : "down", age, new Color(1, 1, 1, flying ? 1 : Mathf.Clamp01(1.4f - age * 2f)));
                }
            }

            GUI.matrix = view;
        }

        void DrawNabelCorridorOverlay()
        {
            if (!NabelCorridorActive)
            {
                return;
            }

            DrawCorridorFallen();
            int total = sim.NabelObjectives.Count(o => o.Kind == NabelObjectiveKind.CorridorMob),
                left = sim.NabelObjectives.Count(o => o.Active
                && o.Kind == NabelObjectiveKind.CorridorMob);

            if (sim.NabelInCamp || sim.NabelInNightmare)
            {
                return;
            }

            if (sim.NabelReturning)
            {
                return; // v97: the kill banner is on screen
            }

            // 2026-12-06 4.9 cleanup (user: "지금 정리"): the IMGUI gold line is gone; the status shows as the original centre notice
            //  (ui/noticetext/noticetextwindow.xui on the Hud layer, StampUrNotice). The "Insert/N 상황판" key hints are dropped (the original
            //  notices carry no key hint). Strings:
            //   - field / boss room cleared: "전장 정리 완료" kept (no original field-clear notice found: NOT FOUND; the boss name is not repeated,
            //     the original kill banner "<boss> 저지!" (DrawNabelKillBanner) already showed it) + the board's own hint
            //     <artificial_god_raid_main_board_00> "원하는 전장에 우클릭하여 순간이동할 수 있습니다." as the sub line (it names the board action);
            //   - plain cell cleared: "방 정리 완료" kept (NOT FOUND);
            //   - gate open: "게이트 개방" kept (NOT FOUND), sub "중앙의 원 안으로 들어가 입장" kept;
            //   - "잔당 처치  n / m" kept (NOT FOUND).
            const string board = "원하는 전장에 우클릭하여 순간이동할 수 있습니다."; // <artificial_god_raid_main_board_00>
            if (sim.NabelLocation == RaidSimulation.NabelPlainCell && NabelCorridorRoomCleared)
            {
                StampUrNotice("방 정리 완료", null);
            }
            else if (sim.NabelGateOpen)
            {
                StampUrNotice("게이트 개방", "중앙의 원 안으로 들어가 입장");
            }
            else if (sim.NabelBossRoomCleared || NabelCorridorRoomCleared)
            {
                StampUrNotice("전장 정리 완료", board);
            }
            else
            {
                StampUrNotice(NabelCorridorCountText(total - left, total), null);
            }
        }
        // "잔당 처치  n / m", cached so a drawn frame allocates nothing while the numbers stay the same
        string nabelCorridorCountText;
        int nabelCorridorCountKey = -1;

        string NabelCorridorCountText(int done, int total)
        {
            int key = done | total << 12;

            if (key != nabelCorridorCountKey)
            {
                nabelCorridorCountKey = key;
                nabelCorridorCountText = "잔당 처치  " + done + " / " + total;
            }

            return nabelCorridorCountText;
        }

        static string NabelBossName(int stage) => stage <= 0 ? "아니마" : stage == 1 ? "엘디르" : "나벨";

    }
}
