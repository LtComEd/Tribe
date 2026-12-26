using System;

/// <summary>
/// Turns real time into simulation ticks. Each frame, call Advance(realSeconds):
/// it adds realSeconds × TimeScale of game time and runs as many whole
/// one-minute ticks as fit. The leftover fraction (InterpolationAlpha) lets a
/// renderer draw positions between the previous and current tick.
///
/// Because the simulation only ever moves in whole ticks, the outcome is the
/// same at any speed or frame rate. Speed only changes how fast it plays.
/// </summary>
public class SimulationRunner
{
    public SimulationContext Sim;

    /// Real seconds per game hour at TimeScale 1.
    public float SecondsPerGameHour = 1f;
    public float TimeScale = 1f;
    public bool  Paused;

    /// Safety cap so a slow frame cannot trigger an ever-growing catch-up.
    public int MaxTicksPerFrame = 1200;

    private double _pendingTicks;

    public SimulationRunner(SimulationContext sim) { Sim = sim; }

    /// Fraction (0..1) of the next tick already elapsed in real time.
    public float InterpolationAlpha { get { return (float)Math.Min(1.0, _pendingTicks); } }

    /// Game minutes per real second at the current settings.
    public double TicksPerSecond
    {
        get { return SecondsPerGameHour > 0f ? TimeScale * GameCalendar.MinutesPerHour / SecondsPerGameHour : 0.0; }
    }

    /// Run the ticks due for this much real time. Returns how many ran.
    public int Advance(float realSeconds)
    {
        if (Paused || Sim == null || realSeconds <= 0f) return 0;

        _pendingTicks += realSeconds * TicksPerSecond;
        int ticks = (int)Math.Floor(_pendingTicks);
        if (ticks > MaxTicksPerFrame)
        {
            ticks = MaxTicksPerFrame;
            _pendingTicks = ticks;            // drop the backlog rather than spiral
        }

        for (int i = 0; i < ticks; i++) Sim.Tick();
        _pendingTicks -= ticks;
        return ticks;
    }

    /// Forget partial progress (e.g. after loading a game).
    public void Reset() { _pendingTicks = 0.0; }
}
