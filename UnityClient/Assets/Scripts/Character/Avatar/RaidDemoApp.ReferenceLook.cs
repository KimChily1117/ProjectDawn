using System;
using System.Collections.Generic;
using UnityEngine;

namespace DnfRaidDemo
{
    // 2026-12-11 (user: "크리처 칭호 오라까지 끼고있는거만 가지고와서 껴주면 좋을거같아"): the title / creature / aura the user's live characters
    //  wear, one fixed look per job. Data: Resources/ReferenceLook/manifest.json + atlases (Tools/ImportReferenceLook.py, original
    //
    //  Where (user 2026-12-11): aura + title in the town and the aura in the inventory preview; the raid / dungeon draws only the creature.
    //  Drawn -- the AURA (an aura skin replaces the aura's graphic):
    //   .equ [aurora graphic effects] <layer> <ani> ...: layer 0 = behind the character, 1 = in front (1,067 aura .equ agree with the
    //   Back / Front file names); each .ani is the whole .ani.als layer stack with the original blend modes, composed in source pixels.
    //   The ANIs are written in the character's own picture space ([IMAGE POS] about the feet, like the body ANIs), so they are drawn
    //   at the body's foot point, at the body's scale (1.15) and mirrored with the body.
    //   object constructor 146978d63) + 34 x object scale (1469a7e10; 12 instead of 34 in another UI mode) -> name line Y. The title
    //   ANI is drawn unmirrored with its top-left at (x - width of ANI frame 0 / 2, Y - 26) (146990bce..146990c38). The name text
    //   itself is not drawn here: this client keeps its own "1P" label under the feet.
    //  Drawn -- the CREATURE (IRDCreature follow 14162d3a0 / setVelocity 141646a90 / state handler / creature proc 141640730):
    //   every 200 ms the target is the owner's x -/+ [character span] (span -70 = 70 px behind the owner's back), the owner's y,
    //   z = [floating height]; per axis speed = 600 px/s at >= 200 px (x) and 400 px/s at >= 100 px (y), linear below, 0 when <= 15 px/s
    //   (land creature); state walk when it moves, run when a speed is over 100, else rest; [between states animation] rows play the
    //   stop ANI (run -> walk / run -> rest) and then go to rest; it faces its move direction while |vx| > 5 ([direction correct] 1)
    //   and the owner's facing otherwise; the rest ANI restarts whenever it ends.
    //   Not applied (unproven): [random motion] (its timer reset is not traced), the call / skill motions, where it appears after a
    //   map change (placed at its target), the draw order when it stands on the owner's own y (drawn behind), town / dungeon gate
    //   (142261da0 == 7), [move speed] (read by the directional move 141645cf0, not by the follow).
    //  Not drawn:
    //   Berserker aura skin 검은 대지의 심판자: its .equ lists eight layer-0 ANIs and one of them has an ALS that lists the other seven
    //            again in the reverse order -> two readings; pick one with --reference-look-ozma=als|listed (or
    //            PROJECT_DAWN_REFERENCE_LOOK_OZMA) to compare with the live game. Off by default: the Berserker shows no aura.
    //  Switch: --no-reference-look or PROJECT_DAWN_REFERENCE_LOOK=0 (nothing is loaded or drawn);
    //   --no-reference-creature / PROJECT_DAWN_REFERENCE_CREATURE=0 and --no-reference-title / PROJECT_DAWN_REFERENCE_TITLE=0 for one part.
    //  Per-character choice later: RlLookOf(PlayerState) is the only lookup -- replace the job table by the character's worn item ids
    //  (server character row) and resolve them to the same manifest rows.
    public sealed partial class RaidDemoApp
    {
        [Serializable]
        class RlAura
        {
            public string back, front;
        }

        [Serializable]
        class RlCreature
        {
            public string idle, move, stop;
            public string[] random;
            public int span, floating, directionCorrect, randomRate, randomRateUp;
            public int[] moveSpeed;
            public RlBetween[] between;
        }

        // one [between states animation] row: going from -> to plays ani, then the state becomes next; valid = states that keep it playing
        [Serializable]
        class RlBetween
        {
            public string from, to, ani, next;
            public string[] valid;
        }

        // client-only picture state of one player's creature (never simulated, never sent)
        sealed class RlPet
        {
            public int room = int.MinValue, state, facing = 1;
            public float seen = -1f, nextCalc, aniStart;
            public Vector2 pos; // world units
            public Vector2 vel; // map px / s (x across, y = world depth)
            public string ani;
            public RlBetween between;
        }

        [Serializable]
        class RlPending
        {
            public string auraBackAls, auraBackListed;
        }

        [Serializable]
        class RlLook
        {
            public string job, titleName, title, creatureName, auraName, auraSkinName;
            public int titleItem, creatureItem, creatureSpecies, auraItem, auraSkinItem;
            public RlAura aura;
            public RlCreature creature;
            public RlPending pending;
        }

        [Serializable]
        class RlDoc
        {
            public BkEffect[] effects;
            public RlLook[] looks;
        }

        internal static readonly bool ReferenceLookOn = Array.IndexOf(Environment.GetCommandLineArgs(), "--no-reference-look") < 0
            && Environment.GetEnvironmentVariable("PROJECT_DAWN_REFERENCE_LOOK") != "0";
        internal static readonly bool ReferenceCreatureOn = ReferenceLookOn
            && Array.IndexOf(Environment.GetCommandLineArgs(), "--no-reference-creature") < 0
            && Environment.GetEnvironmentVariable("PROJECT_DAWN_REFERENCE_CREATURE") != "0";
        internal static readonly bool ReferenceTitleOn = ReferenceLookOn
            && Array.IndexOf(Environment.GetCommandLineArgs(), "--no-reference-title") < 0
            && Environment.GetEnvironmentVariable("PROJECT_DAWN_REFERENCE_TITLE") != "0";
        // "als" / "listed" / "" (default: not drawn) -- the two unproven readings of the 검은 대지의 심판자 aura skin
        static readonly string referenceLookOzma = RlOzmaChoice();
        // the body draw scale of every job (DrawAvatar / DrawMuse / DrawImportedPlayer all use 1.15 source px)
        const float RlBodyScale = 1.15f;
        const float RlNameLift = 130f + 34f, RlTitleLift = 26f;
        //  land dead zone 15, run over 100, facing dead zone 5 (1469a7bc0)
        const float RlPetCalcStep = .2f, RlPetDistX = 200f, RlPetSpeedX = 600f, RlPetDistY = 100f, RlPetSpeedY = 400f,
            RlPetStill = 15f, RlPetRun = 100f, RlPetTurn = 5f;
        // not from the original: a creature that was not drawn for this long (hidden owner, other screen) is placed at its target again
        const float RlPetGap = .5f;
        static readonly string[] RlPetStates = { "rest", "walk", "run" };
        readonly Dictionary<int, RlPet> rlPets = new Dictionary<int, RlPet>();
        readonly Dictionary<CharacterJob, RlLook> rlLooks = new Dictionary<CharacterJob, RlLook>();
        bool rlLoaded;

        static string RlOzmaChoice()
        {
            string v = Environment.GetEnvironmentVariable("PROJECT_DAWN_REFERENCE_LOOK_OZMA") ?? "";

            foreach (string a in Environment.GetCommandLineArgs())
            {
                if (a.StartsWith("--reference-look-ozma=", StringComparison.Ordinal))
                {
                    v = a.Substring("--reference-look-ozma=".Length);
                }
            }

            return v == "als" || v == "listed" ? v : "";
        }

        void LoadReferenceLook()
        {
            if (rlLoaded)
            {
                return;
            }

            rlLoaded = true;

            if (!ReferenceLookOn)
            {
                return;
            }

            var doc = Resources.Load<TextAsset>("ReferenceLook/manifest");

            if (doc == null)
            {
                return;
            }

            var d = JsonUtility.FromJson<RlDoc>(doc.text);

            if (d == null || d.effects == null || d.looks == null)
            {
                return;
            }

            foreach (var e in d.effects)
            {
                fx[e.id] = e; // atlases are read when a look first needs them (RlDraw), not here
            }

            foreach (var look in d.looks)
            {
                CharacterJob job;

                if (Enum.TryParse(look.job, out job))
                {
                    rlLooks[job] = look;
                }
            }
        }

        // The one lookup of a player's reference look (today: by job).
        RlLook RlLookOf(PlayerState p) => p == null ? null : RlLookOf(p.Job);

        RlLook RlLookOf(CharacterJob job)
        {
            LoadReferenceLook();
            RlLook look;
            return rlLooks.TryGetValue(job, out look) ? look : null;
        }

        // 2026-12-11 (user: "오라 칭호는 마을에서만 보여도돼. 던전에서는 안보여도됨. 인벤에서 보이기만해도"): aura and title are drawn in
        //  the town (DrawFlowPersonBody) and the aura in the inventory previews (OriginalCharacterPreview, 캐릭터 정보 PiCharacter); the raid draws only the creature.
        //  scale = the body's draw scale at that place. Project rule, not from the original.
        void DrawReferenceAuraAt(CharacterJob job, Vector2 foot, float scale, int facing, bool front)
        {
            if (!ReferenceLookOn)
            {
                return;
            }

            var look = RlLookOf(job);

            if (look != null)
            {
                RlDraw(RlAuraId(look, front), Time.unscaledTime, foot, scale, facing);
            }
        }

        void DrawReferenceTitleAt(CharacterJob job, Vector2 foot, float scale)
        {
            if (!ReferenceTitleOn)
            {
                return;
            }

            var look = RlLookOf(job);
            BkEffect e;

            if (look == null || string.IsNullOrEmpty(look.title) || !fx.TryGetValue(look.title, out e) || e.frames == null || e.frames.Length < 7)
            {
                return;
            }

            int half = e.frames[3] / 2;
            RlDraw(look.title, Time.unscaledTime, foot - new Vector2(half, RlNameLift + RlTitleLift) * scale, scale, 1);
        }

        string RlAuraId(RlLook look, bool front)
        {
            string id = look.aura == null ? null : front ? look.aura.front : look.aura.back;

            if (string.IsNullOrEmpty(id) && !front && look.pending != null && referenceLookOzma.Length > 0)
            {
                id = referenceLookOzma == "als" ? look.pending.auraBackAls : look.pending.auraBackListed;
            }

            return id;
        }

        // Worn creature. front = false: advances the follow (once per frame time) and draws it when it stands behind the owner or on
        //  the owner's y; front = true: draws it when it stands in front. 'owner' = the owner's displayed world position.
        void DrawReferenceCreature(PlayerState p, Vector2 owner, int ownerFacing, bool front)
        {
            if (!ReferenceCreatureOn)
            {
                return;
            }

            var look = RlLookOf(p);
            var c = look == null ? null : look.creature;

            // a floating creature uses the fly state, which this client does not carry
            if (c == null || string.IsNullOrEmpty(c.idle) || c.floating != 0)
            {
                return;
            }

            RlPet pet;

            if (!front)
            {
                pet = RlPetStep(p, c, owner, ownerFacing);
            }
            else if (!rlPets.TryGetValue(p.Id, out pet))
            {
                return;
            }

            if (pet.pos.y < owner.y != front || string.IsNullOrEmpty(pet.ani))
            {
                return;
            }

            RlDraw(pet.ani, Time.unscaledTime - pet.aniStart, ScreenAt(pet.pos, c.floating), RlBodyScale, pet.facing);
        }

        static int RlPetStateOf(string name) => Array.IndexOf(RlPetStates, name);

        // setVelocity's per-axis speed (14731ce60): full speed from 'dist' px on, linear below
        static float RlPetSpeed(float delta, float dist, float speed)
        {
            int d = (int)Mathf.Abs(delta);
            float v = d <= 0 ? 0f : d >= dist ? speed : speed * d / dist;
            return v <= RlPetStill ? 0f : delta < 0f ? -v : v;
        }

        void RlPetMotion(RlPet pet, string ani, float now)
        {
            pet.ani = ani;
            pet.aniStart = now;
        }

        bool RlPetAniEnded(RlPet pet, float now)
        {
            BkEffect e;
            return string.IsNullOrEmpty(pet.ani) || !fx.TryGetValue(pet.ani, out e) || now - pet.aniStart >= EffectLength(e);
        }

        // the creature state handler: a [between states animation] row of (old, new) plays instead of the state's motion; a playing
        //  row stays while the new state is one of its valid states; entering a state asks for a follow recalculation at once
        void RlPetSetState(RlPet pet, RlCreature c, int state, float now)
        {
            RlBetween row = null;

            if (c.between != null)
            {
                foreach (var b in c.between)
                {
                    if (b != null && RlPetStateOf(b.from) == pet.state && RlPetStateOf(b.to) == state && !string.IsNullOrEmpty(b.ani))
                    {
                        row = b;
                        break;
                    }
                }
            }

            bool keep = pet.between != null && pet.between.valid != null && Array.IndexOf(pet.between.valid, RlPetStates[state]) >= 0;
            pet.state = state;
            pet.nextCalc = now;

            if (row != null)
            {
                pet.between = row;
                RlPetMotion(pet, row.ani, now);
            }
            else if (!keep)
            {
                pet.between = null;
                RlPetMotion(pet, state == 0 ? c.idle : c.move, now); // [walk motion] = [run motion] in the four .cre
            }
        }

        RlPet RlPetStep(PlayerState p, RlCreature c, Vector2 owner, int ownerFacing)
        {
            float now = Time.unscaledTime;
            RlPet pet;

            if (!rlPets.TryGetValue(p.Id, out pet))
            {
                rlPets[p.Id] = pet = new RlPet();
            }

            // owner looking left: owner x - span, else owner x + span (14162d3a0); same y
            Vector2 target = owner + new Vector2((ownerFacing < 0 ? -c.span : c.span) / 56f, 0f);

            if (pet.seen < 0f || pet.room != p.RoomId || now - pet.seen > RlPetGap)
            {
                pet.room = p.RoomId;
                pet.pos = target;
                pet.vel = Vector2.zero;
                pet.state = 0;
                pet.facing = ownerFacing < 0 ? -1 : 1;
                pet.between = null;
                pet.nextCalc = now;
                pet.seen = now;
                RlPetMotion(pet, c.idle, now);
                return pet;
            }

            float dt = now - pet.seen;

            if (dt <= 0f)
            {
                return pet; // the same frame time again (IMGUI layout + repaint)
            }

            pet.seen = now;
            pet.pos += new Vector2(pet.vel.x / 56f, pet.vel.y / 32f) * dt;

            if (now >= pet.nextCalc)
            {
                pet.nextCalc = now + RlPetCalcStep;
                Vector2 d = MapPx(target, 0f) - MapPx(pet.pos, 0f); // map px, y down the screen
                pet.vel = new Vector2(RlPetSpeed(d.x, RlPetDistX, RlPetSpeedX), -RlPetSpeed(d.y, RlPetDistY, RlPetSpeedY));
                float ax = Mathf.Abs(pet.vel.x), ay = Mathf.Abs(pet.vel.y);
                int state = ax > RlPetRun || ay > RlPetRun ? 2 : ax > 0f || ay > 0f ? 1 : 0;

                if (state != pet.state)
                {
                    RlPetSetState(pet, c, state, now);
                }
            }

            if (pet.vel.x > RlPetTurn)
            {
                if (c.directionCorrect != 0)
                {
                    pet.facing = 1;
                }
            }
            else if (pet.vel.x < -RlPetTurn)
            {
                if (c.directionCorrect != 0)
                {
                    pet.facing = -1;
                }
            }
            else
            {
                pet.facing = ownerFacing < 0 ? -1 : 1;
            }

            if (pet.between != null)
            {
                if (pet.between.valid == null || Array.IndexOf(pet.between.valid, RlPetStates[pet.state]) < 0)
                {
                    pet.between = null; // the state left the row's valid states: its own motion is already playing
                }
                else if (RlPetAniEnded(pet, now))
                {
                    int next = RlPetStateOf(pet.between.next);
                    pet.between = null;
                    RlPetSetState(pet, c, next < 0 ? 0 : next, now);
                }
            }
            else if (pet.state == 0 && RlPetAniEnded(pet, now))
            {
                RlPetMotion(pet, c.idle, now); // the rest ANI ended: rest is entered again (141649660; the random motion roll is not applied)
            }

            return pet;
        }

        // One composed layer stack at its source timing. The atlas is decoded on the worker pool the first time it is wanted; until it
        //  is uploaded nothing is drawn (no decode hitch in the middle of a fight).
        bool RlDraw(string id, float time, Vector2 point, float scale, int facing)
        {
            BkEffect e;

            if (string.IsNullOrEmpty(id) || !fx.TryGetValue(id, out e))
            {
                return false;
            }

            // RequestAtlas is true while a worker job for the atlas is queued or running (asking again is free); false = already
            //  here, missing or the pool is off -> DrawEffect reads it the usual way.
            // 2026-12-11: the priority queue (first = true). On the ordinary queue the request sat behind ~1,400 read-ahead jobs for the
            //  whole raid (4-client run refcap-132910: no ReferenceLook atlas ever loaded; with --no-atlas-pool all of them did).
            if (atlasPoolOn
                && !sheets.ContainsKey(e.resource)
                && !atlasPool.ContainsKey(e.resource)
                && RequestAtlas(e.resource, _ => GetSheet(e.resource, e.width, e.height, e.frames), true))
            {
                return false;
            }

            // an avatar picture, not a skill effect: no party-skill fading, no effect playback rate
            float savedOpacity = partySkillOpacity, savedRate = fxRate;
            partySkillOpacity = 1f;
            fxRate = 1f;
            bool drawn = DrawEffect(id, time, point, scale, facing, Color.white, true);
            partySkillOpacity = savedOpacity;
            fxRate = savedRate;
            return drawn;
        }
    }
}
