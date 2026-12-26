using System;
/// <summary>
/// Fallback when nothing else applies: go idle and sometimes stroll to a
/// random nearby tile (a Wander task); single adults go to the camp fire
/// instead (IdleBehaviour.TrySitByTheFire). Always "starts" (it is asked last).
/// Strolls stay within twice wander.radius of home (or the camp fire for the
/// homeless): someone further off strolls back towards it. Strolls used to
/// drift without end, and little children, who don't fetch food, starved
/// 40 tiles from the camp.
/// </summary>
public class WanderBehaviour : IBrainBehaviour
{
    private readonly BrainAgent _a;
    private readonly IdleBehaviour _idle;

    public WanderBehaviour(BrainAgent agent, IdleBehaviour idle) { _a = agent; _idle = idle; }

    public bool TryStart()
    {
        if (_idle.TrySitByTheFire()) return true;
        _a.SetState(BrainState.Idle);
        var w = _a.Config.wander;
        if (_a.Sim.Random.Value >= w.chance) return true;

        var here   = _a.Body.TilePosition;
        var home   = _a.Home;
        var anchor = home != null ? home.position : (_a.Sim.Planner.CampCentre ?? here);
        int leash  = Math.Max(1, w.radius) * 2;
        var centre = GridPos.Distance(here, anchor) > leash ? anchor : here;   // too far out: back towards home
        for (int attempt = 0; attempt < w.attempts; attempt++)
        {
            var target = centre
                       + new GridPos(_a.Sim.Random.Range(-w.radius, w.radius + 1), _a.Sim.Random.Range(-w.radius, w.radius + 1));
            if (centre == here && GridPos.Distance(target, anchor) > leash) continue;   // not further away from home
            var tile = _a.Sim.Grid.GetTile(target);
            // A failed stroll is not worth remembering as unreachable.
            if (tile != null && tile.IsStandable && _a.StartTask(BrainTask.Wander(target), rememberIfUnreachable: false))
                return true;
        }
        return true;
    }
}
