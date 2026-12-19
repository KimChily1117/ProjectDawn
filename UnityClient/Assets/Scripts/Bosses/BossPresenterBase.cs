using DnfRaidDemo;
using ProjectDawn.App;
using UnityEngine;

namespace ProjectDawn.Bosses
{
    // Client skeleton phase 5 (decision 4): one presenter per boss (Eldir, Bakal, Nabel with Anima, the prototype), derived from this base,
    //  at most two levels deep; shared pieces (warning circles, neutralize gauge, cast gauge) are composed parts, not base-class code.
    //
    // What a boss presenter owns: everything the client draws for that boss and nothing the server decides -- the body frame choice
    //  (which source ANI and age), its pattern visuals (ground parts, structures sorted with the actors, cover parts), its zone art, its
    //  objectives and the boss-only HUD bits drawn with them, its QA captures (through IBossQaHooks), and the state that drawing keeps
    //  (art-loaded flags, capture keys, sort lists). It reads the sim; it never writes it.
    //
    // How it plugs in (strangler, behaviour unchanged): the world is drawn by RaidDemoApp.DrawGame in four bands (ground, actor, cover, HUD)
    //  and the boss code used to be called at fixed places inside them. Each such place is now a *slot*: the legacy caller calls
    //  BossPresenterSet.<Slot>() at exactly the old position, and the set calls the presenters in their registration order. So the draw
    //  order, the effect-rate scopes (FxSlow) and the band (ground / actor / cover pass) of every call stay what they were. RaidState's
    //  layer list is too coarse for this (the slots are inside one layer, DrawGame), so DrawRaidLayers is not split in phase 5.
    //
    // Lifecycle: the presenters live as long as the RaidDemoApp (as the partial-class fields they replace did) and are not attached to
    //  RaidState: the offline, direct and QA modes draw the raid without the flow states and must get the same pictures. The IRaidPresenter
    //  members are here for whole-frame work a boss may need later; they are empty and nothing calls them yet.
    public abstract class BossPresenterBase : IRaidPresenter
    {
        protected BossPresenterBase(IBossQaHooks qa)
        {
            Qa = qa ?? BossQaHooks.None;
        }

        public abstract string Name
        {
            get;
        }

        protected IBossQaHooks Qa
        {
            get;
        }

        // ---- whole-frame lifecycle (IRaidPresenter): unused in phase 5 ----
        public virtual void Enter(AppContext context)
        {
        }

        public virtual void Update()
        {
        }

        public virtual void Draw()
        {
        }

        public virtual void Exit()
        {
        }

        // ---- slots inside DrawGame, in band order ----
        // Ground band, right after the room floor (before the imported ground objects), outside the effect-rate scope.
        public virtual void RoomGround()
        {
        }

        // Ground band (after the room floor and the imported ground objects, before the zones), outside the effect-rate scope.
        public virtual void GroundFloor()
        {
        }

        // Ground band, inside the effect-rate scope (FxSlow) of the boss ground parts.
        public virtual void GroundEffects()
        {
        }

        // Ground band, after GroundEffects and the other bosses' ground parts, in its own effect-rate scope (FxSlow at the call site).
        public virtual void GroundObjects()
        {
        }

        // Actor band: once before the y-sorted loop, then "everything standing at floor y >= floorY" before each player / the boss
        //  (float.MinValue at the end for the rest).
        public virtual void BeginActors()
        {
        }

        public virtual void ActorsTo(float floorY)
        {
        }

        // Actor band, the boss actor: return true when this presenter drew the body (the legacy idle / cast pose is then skipped).
        //  Called from the Nabel body chain (RaidDemoApp.Nabel.cs DrawNabelBoss).
        public virtual bool BossBody(Vector2 at)
        {
            return false;
        }

        // Actor band, the boss actor of the other raids (RaidDemoApp.DrawBoss): BossActor first -- return true when this presenter drew a
        //  whole actor of its own in place of the main boss (e.g. a dragon); then, after the shadow, MainBody -- return true when it drew
        //  the main boss's body (the caller then draws the debug hurtbox and stops).
        public virtual bool BossActor()
        {
            return false;
        }

        public virtual bool MainBody(Vector2 at)
        {
            return false;
        }

        // Actor band, inside the boss actor's Status group, after the body (RaidDemoApp.DrawBossActor).
        public virtual void BossStatus()
        {
        }

        // Actor band, a player actor: may tilt GUI.matrix about the foot before the player's parts are drawn (the caller restores it).
        public virtual void PlayerPose(int playerId, Vector2 foot)
        {
        }

        // Actor band, a player actor inside its Status group: front=false before the player's own parts (behind the body), front=true
        //  after them (over the body). Called for every player of the viewed room in the y-sorted loop.
        public virtual void PlayerShields(PlayerState player, bool front)
        {
        }

        // Zone art (the raid's warning dispatch): return true when the zone is this boss's (drawn here or deliberately not drawn).
        public virtual bool Zone(AttackZone zone)
        {
            return false;
        }

        // Cover band, Covers section, inside the effect-rate scope: the boss's parts over the actors.
        public virtual void CoverEffects()
        {
        }

        // Cover band, PatternEffects section: the meteor zones (RaidDemoApp.DrawDawnMeteor; return true when drawn here), then each enemy
        //  zone of the viewed room inside the effect-rate scope (return true when this presenter drew its active part), then PatternOver
        //  (FxSlow at the call site) after the zone loop.
        public virtual bool MeteorZone(AttackZone zone, Vector2 at)
        {
            return false;
        }

        public virtual bool PatternZone(AttackZone zone)
        {
            return false;
        }

        public virtual void PatternOver()
        {
        }

        // Cover band, NabelEffects section (the raid's own effect pass over the actors; effect-rate scopes inside the presenter).
        public virtual void RaidEffects()
        {
        }

        // Cover band, Warnings section, first: the boss's own pending warnings and passive objects (before the generic zone telegraphs).
        public virtual void Warnings()
        {
        }

        // Cover band, Warnings section, last: after the generic zone telegraphs (effect-rate scopes inside the presenter).
        public virtual void WarningsOver()
        {
        }

        // Objectives (in the room being viewed): return true when this presenter drew it.
        public virtual bool Objective(NabelObjective objective)
        {
            return false;
        }

        // After the objectives, in the screen matrix: the boss's own HUD bits drawn with them (pattern gauges, screen warnings).
        public virtual void ObjectiveHud()
        {
        }

        // HUD (after the cover band, in the screen matrix), at the boss's place in the HUD line of DrawGame.
        public virtual void PatternHud()
        {
        }

        // 2026-12-12 screen cinematics (Ergon start / phase change, Bosses/Ergon/ErgonPresenter.Cinematic.cs):
        //  does not hide the main HUD for it), -1 = none. Called once per repaint; the first presenter returning >= 0 wins.
        public virtual float CinemaScopeOpen()
        {
            return -1f;
        }

        // CameraOverride: a boss camera move of the room camera that is current (today RaidDemoApp.ErgonCameraMatrix): focus = the point to
        //  look at in that camera's map px, weight 0..1 = how far the camera has moved from its own follow position to the focus, zoom =
        //  the camera scale (1 = none). Return false = no override. The first presenter returning true wins.
        public virtual bool CameraOverride(out Vector2 focus, out float weight, out float zoom)
        {
            focus = Vector2.zero;
            weight = 0f;
            zoom = 1f;
            return false;
        }
    }
}
