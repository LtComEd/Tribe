using UnityEngine;

/// <summary>
/// Unity heartbeat. Every frame it hands the elapsed real time to a Core
/// SimulationRunner, which runs as many fixed one-game-minute ticks as are due.
/// Walking, needs and decisions therefore play out the same at every speed;
/// timeScale only changes how fast. Views smooth movement between ticks with
/// InterpolationAlpha.
/// </summary>
[DefaultExecutionOrder(-100)]
public class SimulationManager : MonoBehaviour
{
    public static SimulationManager Instance { get; private set; }

    [Header("Time Settings")]
    [Tooltip("How many real seconds = 1 game hour at time scale 1")]
    public float secondsPerGameHour = 1f;
    [Range(0.1f, 20f)]
    public float timeScale = 1f;
    public bool isPaused = false;

    [Header("Fights")]
    [Tooltip("While the village fights, time runs at fightTimeScale (a fight would be over in a few seconds). Choosing a speed switches this off until the fight is over.")]
    public bool  slowFights = true;
    [Range(0.05f, 1f)]
    public float fightTimeScale = 0.1f;
    private bool _speedChosen;

    private SimulationRunner _runner;

    /// Game time and its tick events (hour/day/month/season/year).
    public GameCalendar Calendar { get { return GameRoot.Context.Calendar; } }

    /// 0..1: how far real time has got towards the next tick. For smoothing.
    public float InterpolationAlpha { get { return _runner != null ? _runner.InterpolationAlpha : 1f; } }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        GameRoot.EnsureCreated();   // build the simulation before anyone else needs it
        _runner = new SimulationRunner(GameRoot.Context);
        GameRoot.ContextReplaced += OnContextReplaced;
    }

    void OnDestroy()
    {
        if (Instance == this) GameRoot.ContextReplaced -= OnContextReplaced;
    }

    void OnContextReplaced(SimulationContext ctx)
    {
        _runner.Sim = ctx;
        _runner.Reset();
    }

    void Update()
    {
        _runner.SecondsPerGameHour = secondsPerGameHour;
        if (GameRoot.Context.Emissary.IsHere) isPaused = true;   // the game stands still (Tick does nothing either)
        if (!GameRoot.Context.Fights.IsOn) _speedChosen = false;
        _runner.TimeScale          = IsSlowed ? fightTimeScale : timeScale;
        _runner.Paused             = isPaused;
        _runner.Advance(Time.deltaTime);
    }

    public void SetPaused(bool paused)    { isPaused = paused; }
    public void SetTimeScale(float scale)
    {
        timeScale = Mathf.Clamp(scale, 0.1f, 20f);
        _speedChosen = true;
    }

    /// Slowed down by itself because of a fight.
    public bool IsSlowed { get { return slowFights && !_speedChosen && timeScale > fightTimeScale && GameRoot.Context.Fights.IsOn; } }
    public string GetDateString()         { return Calendar.GetDateString(); }
}
