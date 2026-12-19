using System.Collections.Generic;
using DnfRaidDemo;
using UnityEngine;

namespace ProjectDawn.Bosses
{
    // Phase 5: the presenters of the raid client, called slot by slot from the legacy draw code (see BossPresenterBase). Registration order
    //  is call order within a slot. Today: Eldir, Bakal. The legacy order of the next ones is noted where they will join:
    //   GroundEffects / CoverEffects: Eldir, then the prototype, then Anima phase 2 (RaidDemoApp.DrawGame);
    //   BossBody: the Nabel / Anima chain first, then the prototype, then Eldir (RaidDemoApp.Nabel.cs DrawNabelBoss) -- the stage gates
    //   make these exclusive, but keep the order when they move.
    //   BeginActors / ActorsTo: Eldir, then Bakal; inside the y-sorted loop the legacy order was Bakal's fire-floor flames, then Eldir's
    //   structures -- Eldir's are drawn only in the Nabel raid (EldirBuildShown) and Bakal's only outside it (BeginBakalEmbers), so at
    //   most one of them draws in a frame and the order between them cannot show.
    // No allocation per call (index loops over a fixed list).
    public sealed class BossPresenterSet
    {
        readonly List<BossPresenterBase> presenters = new List<BossPresenterBase>();

        public void Add(BossPresenterBase presenter)
        {
            if (presenter != null && !presenters.Contains(presenter))
            {
                presenters.Add(presenter);
            }
        }

        public int Count
        {
            get
            {
                return presenters.Count;
            }
        }
        public BossPresenterBase this[int index]
        {
            get
            {
                return presenters[index];
            }
        }

        public void RoomGround()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].RoomGround();
            }
        }

        public void GroundFloor()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].GroundFloor();
            }
        }

        public void GroundEffects()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].GroundEffects();
            }
        }

        public void GroundObjects()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].GroundObjects();
            }
        }

        public void BeginActors()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].BeginActors();
            }
        }

        public void ActorsTo(float floorY)
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].ActorsTo(floorY);
            }
        }

        public bool BossBody(Vector2 at)
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                if (presenters[i].BossBody(at))
                {
                    return true;
                }
            }

            return false;
        }

        public bool BossActor()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                if (presenters[i].BossActor())
                {
                    return true;
                }
            }

            return false;
        }

        public bool MainBody(Vector2 at)
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                if (presenters[i].MainBody(at))
                {
                    return true;
                }
            }

            return false;
        }

        public void BossStatus()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].BossStatus();
            }
        }

        public void PlayerPose(int playerId, Vector2 foot)
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].PlayerPose(playerId, foot);
            }
        }

        public bool Zone(AttackZone zone)
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                if (presenters[i].Zone(zone))
                {
                    return true;
                }
            }

            return false;
        }

        public void PlayerShields(PlayerState player, bool front)
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].PlayerShields(player, front);
            }
        }

        public void RaidEffects()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].RaidEffects();
            }
        }

        public void WarningsOver()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].WarningsOver();
            }
        }

        public void CoverEffects()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].CoverEffects();
            }
        }

        public bool MeteorZone(AttackZone zone, Vector2 at)
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                if (presenters[i].MeteorZone(zone, at))
                {
                    return true;
                }
            }

            return false;
        }

        public bool PatternZone(AttackZone zone)
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                if (presenters[i].PatternZone(zone))
                {
                    return true;
                }
            }

            return false;
        }

        public void PatternOver()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].PatternOver();
            }
        }

        public void Warnings()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].Warnings();
            }
        }

        public bool Objective(NabelObjective objective)
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                if (presenters[i].Objective(objective))
                {
                    return true;
                }
            }

            return false;
        }

        public void ObjectiveHud()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].ObjectiveHud();
            }
        }

        // 2026-12-12 screen cinematics (BossPresenterBase.CinemaScopeOpen / CameraOverride): the first presenter that has one
        public float CinemaScopeOpen()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                float k = presenters[i].CinemaScopeOpen();

                if (k >= 0f)
                {
                    return k;
                }
            }

            return -1f;
        }

        public bool CameraOverride(out Vector2 focus, out float weight, out float zoom)
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                if (presenters[i].CameraOverride(out focus, out weight, out zoom))
                {
                    return true;
                }
            }

            focus = Vector2.zero;
            weight = 0f;
            zoom = 1f;
            return false;
        }

        public void PatternHud()
        {
            for (int i = 0; i < presenters.Count; i++)
            {
                presenters[i].PatternHud();
            }
        }
    }
}
