using UnityEngine;
namespace DnfRaidDemo
{
    // 2026-11-20 round 2 (user: "Frenzy solo count 5 -- check with a scripted QA input"): QA bots in the prototype's Frenzy rooms
    //  (server RaidSimulation.ProtoFrenzy.cs). Ordinary Move / Run input only, the same rule as BalanceTests frenzy-script:
    //   * catch circle anchored (stopped following after 2860 ms) -> run 260 px out of it, away from the nightmare;
    //   * circle still following -> walk (so facing them) to 120 px beside the nearest held (Stay) nightmare;
    //   * otherwise hold them with the 120-degree sight (floor depth .29): face the nearest chasing one, sidestep when it is too steep.
    //  No per-frame allocation (plain loops over sim.EldirObjects).
    public sealed partial class RaidDemoApp
    {
        // live clients have no ProtoNsGroup (not in DawnRaidTransport's copy list): a frenzy_manager in the bot's room marks the Frenzy room
        bool FrenzyQaActive(PlayerState p)
        {
            if (p.RoomId == RaidSimulation.BossRoom || !sim.IsNabel)
            {
                return false;
            }

            var list = sim.EldirObjects;

            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];

                if (o.Active && o.RoomId == p.RoomId && o.Kind == NabelObjectiveKind.ProtoFzManager)
                {
                    return true;
                }
            }

            return false;
        }

        PlayerCommand FrenzyQaCommand(PlayerState p, PlayerCommand c)
        {
            c.Basic = false;
            c.Skills = 0;
            c.Move = Vector2.zero;
            var pp = RaidSimulation.EldirPx(p.Position);
            var list = sim.EldirObjects;
            NabelObjective near = null, catchT = null, held = null, chase = null;
            float bd = 1e9f, hd = 1e9f, cd = 1e9f;

            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];

                if (!o.Active || o.RoomId != p.RoomId)
                {
                    continue;
                }

                if (o.Kind == NabelObjectiveKind.ProtoFzCatch && o.OwnerId == p.Id && o.State == 0)
                {
                    catchT = o;
                }

                if (o.Kind != NabelObjectiveKind.ProtoFzNightmare || o.State > 2)
                {
                    continue;
                }

                var op = RaidSimulation.EldirPx(o.Position);
                float d = Mathf.Abs(op.x - pp.x) + Mathf.Abs(op.y - pp.y);

                if (d < bd)
                {
                    bd = d;
                    near = o;
                }

                if (o.State == 2 && Mathf.Abs(op.x - pp.x) < hd)
                {
                    hd = Mathf.Abs(op.x - pp.x);
                    held = o;
                }

                if (o.State == 1)
                {
                    float f = Mathf.Sqrt((op.x - pp.x) * (op.x - pp.x) + (op.y - pp.y) * (op.y - pp.y) / (.29f * .29f));

                    if (f < cd)
                    {
                        cd = f;
                        chase = o;
                    }
                }
            }

            if (near == null)
            {
                return c;
            }

            var np = RaidSimulation.EldirPx(near.Position);

            if (catchT != null && (catchT.Progress & 1) == 0)
            {
                var cp = RaidSimulation.EldirPx(catchT.Position);
                float side = cp.x >= np.x ? 1 : -1;
                var g = (Vector2)RaidSimulation.EldirMap(Mathf.Clamp(cp.x + side * 260, 140, 1430), cp.y) - (Vector2)p.Position;

                if (g.magnitude > .08f)
                {
                    c.Move = g.normalized;
                    c.Run = true;
                }

                return c;
            }

            if (catchT != null && held != null)
            {
                var hp = RaidSimulation.EldirPx(held.Position);
                float side = pp.x >= hp.x ? 1 : -1;
                var g = (Vector2)RaidSimulation.EldirMap(hp.x + side * 120, hp.y) - (Vector2)p.Position;

                if (g.magnitude > .1f)
                {
                    c.Move = g.normalized;
                    c.Run = true;
                    return c;
                }
            }

            if (chase != null)
            {
                var q = RaidSimulation.EldirPx(chase.Position);
                int want = q.x >= pp.x ? 1 : -1;

                if (Mathf.Abs(q.x - pp.x) < 260 && cd < 520)
                {
                    c.Move = new Vector2(pp.x > 700 ? -1 : 1, 0);
                    c.Run = true;
                    return c;
                }

                if (p.Facing != want && cd < 520)
                {
                    c.Move = new Vector2(want * .2f, 0);
                }
            }

            return c;
        }
    }
}
