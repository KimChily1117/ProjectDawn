using System.Collections.Generic;
using UnityEngine;
using ProjectDawn.Network;
namespace DnfRaidDemo
{
    public sealed partial class RaidDemoApp
    {
        readonly Dictionary<string, Vector2> contactAnchors = new Dictionary<string, Vector2>();
        readonly Dictionary<int, PersonalHitFeedback> partyHits = new Dictionary<int, PersonalHitFeedback>();

        sealed class HurtCue
        {
            public float At;
            public int Action, Room, Facing;
        }
        readonly Dictionary<int, HurtCue> partyHurts = new Dictionary<int, HurtCue>();
        float bossContactAt = -10;
        int partyContactCount, partyHurtCount;

        void ResetPartyFeedback()
        {
            contactAnchors.Clear();
            partyHits.Clear();
            partyHurts.Clear();
            bossContactAt = -10;
            partyContactCount = partyHurtCount = 0;
        }

        Vector2 ContactWorld(CombatEvent e)
        {
            if (!string.IsNullOrEmpty(e.FeedbackKey) && contactAnchors.TryGetValue(e.FeedbackKey, out var anchor))
            {
                return anchor;
            }

            var attacker = PlayerById(e.SourceId);

            if (attacker == null || attacker.RoomId != e.RoomId)
            {
                return e.Position;
            }

            // Lower torso on the approaching side, rather than an unrelated point at the feet.
            var zone = sim.Zones.Find(z => z.FromPlayer
                && z.OwnerId == e.SourceId
                && z.SourceAction == e.SourceAction
                && z.HitIndex == e.HitIndex);
            var delta = (zone != null ? zone.Center : attacker.Position) - e.Position;
            var point = e.Position + new Vector2(
                Mathf.Clamp(delta.x, -sim.CurrentBossHurtboxHalfSize.x * .75f, sim.CurrentBossHurtboxHalfSize.x * .75f),
                Mathf.Clamp(delta.y, -.25f, .25f));

            if (!string.IsNullOrEmpty(e.FeedbackKey))
            {
                if (contactAnchors.Count > 2048)
                {
                    contactAnchors.Clear();
                }

                contactAnchors[e.FeedbackKey] = point;
            }

            return point;
        }

        void PartyContact(CombatEvent e)
        {
            if (e.Kind != "Damage" || e.Value <= 0)
            {
                return;
            }

            if (e.TargetId >= 0)
            {
                var victim = PlayerById(e.TargetId);

                if (victim == null || victim.Hp <= 0)
                {
                    return;
                }

                int facing = victim.Position.x < sim.Boss.Position.x ? -1 : 1;
                partyHurts[victim.Id] = new HurtCue
                {
                    At = HitPresentationClock,
                    Action = victim.ActionSequence,
                    Room = e.RoomId,
                    Facing = facing
                };
                contacts.Add(new ContactFlash
                {
                    Position = e.Position,
                    Room = e.RoomId,
                    Facing = facing,
                    At = HitPresentationClock,
                    Height = 64,
                    Hurt = true,
                    Profile = new PersonalHitFeedback.Profile("hurt", 0, 0, .5f, .5f, .16f)
                });

                if (victim.Id == net.LocalPlayerId)
                {
                    contactShakeAt = HitPresentationClock;
                    contactShakePower = 3.5f;
                    contactShakeFacing = -facing;
                }

                if (contacts.Count > 16)
                {
                    contacts.RemoveAt(0);
                }

                partyHurtCount++;

                if (flowMode)
                {
                    Debug.Log("[PARTY_HURT] local=" + net.LocalPlayerId + " victim=" + victim.Id + " action=" + victim.ActionSequence + " hp=" + victim.Hp);
                }

                return;
            }

            bossContactAt = HitPresentationClock;

            if (e.SourceId == net.LocalPlayerId)
            {
                return;
            }

            if (!partyHits.TryGetValue(e.SourceId, out var hit))
            {
                hit = new PersonalHitFeedback();
                partyHits[e.SourceId] = hit;
            }

            if (!hit.Accept(e, e.SourceId, HitPresentationClock, out var profile, true))
            {
                return;
            }

            float delay = e.Skill == (int)SkillId.ExtremeOverkill && e.HitIndex == 0 ? RaidOverkillTiming.FlashDelay : 0;
            contacts.Add(new ContactFlash
            {
                Position = ContactWorld(e),
                Height = sim.Boss.Phase == 2 ? 145 : 95,
                Room = e.RoomId,
                Facing = e.Facing,
                Variant = (e.Combo + e.HitIndex) % 3,
                At = HitPresentationClock + delay,
                Profile = profile,
                Remote = true,
                Key = e.FeedbackKey
            });

            if (contacts.Count > 16)
            {
                contacts.RemoveAt(0);
            }

            // Remote attacks never stack a full-strength camera shake on the local player's hit.
            if (HitPresentationClock - contactShakeAt > .15f)
            {
                contactShakeAt = HitPresentationClock;
                contactShakePower = Mathf.Min(RaidPartyPresentationPolicy.RemoteShakeLimit, profile.Shake * .25f);
                contactShakeFacing = e.Facing;
            }

            partyContactCount++;

            if (flowMode)
            {
                Debug.Log("[PARTY_CONTACT] local=" + net.LocalPlayerId + " source=" + e.SourceId + " skill=" + e.Skill + " key=" + e.FeedbackKey);
            }
        }

        PlayerState PartyVisualPose(PlayerState actor)
        {
            if (!partyHits.TryGetValue(actor.Id, out var hit))
            {
                return actor;
            }

            if (actor.JumpHeight > .001f || actor.StunTime > 0 || actor.Hp <= 0 || actor.ActionDuration <= 0)
            {
                hit.CancelHold();
                return actor;
            }

            var copy = actor.Clone();
            copy.ActionElapsed = hit.VisualAge(actor.ActionSequence, actor.ActionElapsed, HitPresentationClock);
            return copy;
        }

        float PartyEffectAge(int actor, int sequence, float age) => partyHits.TryGetValue(actor, out var hit)
            ? hit.VisualAge(sequence, age, HitPresentationClock)
            : age;

        bool ActiveHurt(int actor, out HurtCue cue) => partyHurts.TryGetValue(actor, out cue)
            && cue.Room == ViewedRoom
            && HitPresentationClock - cue.At < .16f;

        PlayerState PartyHurtPose(PlayerState actor)
        {
            if (!ActiveHurt(actor.Id, out var cue)
                || actor.Hp <= 0
                || actor.JumpHeight > .001f
                || actor.ActionSequence != cue.Action
                || actor.ActionDuration > 0)
            {
                return actor;
            }

            var copy = actor.Clone();
            copy.StunTime = Mathf.Max(copy.StunTime, .16f - (HitPresentationClock - cue.At));
            return copy;
        }

        Vector2 PartyHurtOffset(int id) => ActiveHurt(id, out var cue)
            ? new Vector2(cue.Facing * 5f * Mathf.Sin(Mathf.Clamp01((HitPresentationClock - cue.At) / .16f) * Mathf.PI), 0)
            : Vector2.zero;

        Color PartyHurtTint(int id, Color original) => ActiveHurt(id, out var cue)
            ? Color.Lerp(new Color(1, .5f, .45f, original.a), original, Mathf.Clamp01((HitPresentationClock - cue.At) / .16f))
            : original;

        Color BossContactTint() => Color.Lerp(
            new Color(1, .82f, .76f),
            Color.white,
            Mathf.Clamp01((HitPresentationClock - bossContactAt) / .085f));
    }
}
