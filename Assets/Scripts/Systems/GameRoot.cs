using System;
using UnityEngine;

/// <summary>
/// Composition root: the one place where the Unity game creates (or, after
/// loading a save, replaces) its SimulationContext. MonoBehaviours read their
/// Core objects from here, and listen to ContextReplaced to rebuild views.
/// </summary>
public static class GameRoot
{
    public const int WorldWidth  = 400;
    public const int WorldHeight = 400;
    public const int SimulationSeed = 42;   // only until the world is generated (WorldGenerator reseeds from the world seed)

    /// Raised after Replace (e.g. a game was loaded). Views must drop
    /// everything they built for the old simulation and rebuild.
    public static event Action<SimulationContext> ContextReplaced;

    private static SimulationContext _context;

    public static SimulationContext Context
    {
        get
        {
            if (_context == null) _context = CreateContext();
            return _context;
        }
    }

    /// Create the simulation now if it does not exist yet.
    public static void EnsureCreated()
    {
        if (_context == null) _context = CreateContext();
    }

    /// Swap in another simulation (a loaded game) and tell everyone.
    public static void Replace(SimulationContext context)
    {
        if (context == null) throw new ArgumentNullException("context");
        _context = context;
        EventLog.Current = context.EventLog;
        LogFiles.Attach(context, "game loaded");
        if (ContextReplaced != null) ContextReplaced(context);
    }

    static SimulationContext CreateContext()
    {
        var ctx = new SimulationContext(GameConfig.Current, WorldWidth, WorldHeight,
                                        new SeededRandom(SimulationSeed), new UnityLog());
        EventLog.Current = ctx.EventLog;   // HUD and legacy callers use the static shortcut
        LogFiles.Attach(ctx, "new game");  // Logs/diagnostics.log and chronicle.log
        return ctx;
    }

    /// Clear statics when entering Play Mode (needed if domain reload is disabled).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        LogFiles.Close();
        _context = null;
        ContextReplaced = null;
        GameConfig.Reload();
        EventLog.ResetForNewSession();
    }
}
