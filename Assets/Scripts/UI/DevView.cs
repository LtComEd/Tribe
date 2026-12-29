using UnityEngine;

/// <summary>
/// The developer menu (F10, or the "Dev" button in the editor and in
/// development builds): pick a kind of foe and click the map to put it there,
/// attacking at once or only standing about; let this map's own foe attack
/// now; call their emissary; clear all foes (and the emissary); heal everyone. For testing, but it does nothing the
/// simulation wouldn't: what it places is saved like everything else.
///
/// Creates itself when the game starts, so scenes need no change.
/// </summary>
public class DevView : MonoBehaviour
{
    static DevView _instance;

    /// Foes nobody in the village has seen are drawn too (switched on by opening the menu).
    public static bool ShowUnseen { get { return _instance != null && _instance._showUnseen; } }
    /// A foe is in hand: clicks on the map put it down.
    public static bool Busy { get { return _instance != null && (_instance._picked >= 0 || _instance._busyFrame == Time.frameCount); } }

    int      _picked = -1, _count = 3, _busyFrame = -1;
    bool     _open, _stand, _showUnseen, _used;
    string   _said = "";

    /// The button in the top bar is only for developers; F10 works everywhere.
    public static bool HasButton { get { return Application.isEditor || Debug.isDebugBuild; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Developer menu");
        DontDestroyOnLoad(go);
        _instance = go.AddComponent<DevView>();
    }

    void Update()
    {
        Vector2 screen;
        bool key, left, drop;
#if ENABLE_LEGACY_INPUT_MANAGER
        screen = Input.mousePosition;
        key    = Input.GetKeyDown(KeyCode.F10);
        left   = Input.GetMouseButtonDown(0);
        drop   = Input.GetMouseButtonUp(1) || Input.GetKeyDown(KeyCode.Escape);
#else
        var mouse = UnityEngine.InputSystem.Mouse.current;
        var kb    = UnityEngine.InputSystem.Keyboard.current;
        if (mouse == null) return;
        screen = mouse.position.ReadValue();
        key    = kb != null && kb.f10Key.wasPressedThisFrame;
        left   = mouse.leftButton.wasPressedThisFrame;
        drop   = mouse.rightButton.wasReleasedThisFrame || (kb != null && kb.escapeKey.wasPressedThisFrame);
#endif
        if (key) Toggle();
        if (_picked < 0) return;
        _busyFrame = Time.frameCount;              // this frame's click is ours even if it lets go of the foe
        if (drop) { _picked = -1; return; }
        if (left && !Hud.HasMouse && Camera.main != null) Place(IsoView.TileUnderScreen(Camera.main, screen));
    }

    void Toggle()
    {
        _open = !_open;
        _picked = -1;
        _said = "";
        if (_open && !_used) { _used = true; _showUnseen = true; }
    }

    void Place(GridPos at)
    {
        var ctx  = GameRoot.Context;
        var kind = ctx.Config.Dungeon.entrances[_picked];
        var tile = ctx.Grid.GetTile(at);
        if (tile == null) return;
        if (_stand)
        {
            if (!tile.IsStandable) { _said = "Nothing can stand there."; return; }
            ctx.Dungeon.PlaceLurker(kind.parsedType, at);
            _said = "One of the " + kind.foe + " stands at " + at + ".";
            return;
        }
        var raid = ctx.Fights.Place(kind.parsedType, at, _count);
        _said = raid != null ? raid.count + " " + kind.foe + " attack from " + at + "." : "Nothing can stand there.";
    }

    void OnGUI()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        Hud.Begin();
        if (HasButton && GUI.Button(Hud.BarRect(Hud.Bar.Dev), _open ? "Close" : "Dev", _open ? Hud.ButtonOn : Hud.Button)) Toggle();
        if (!_open) return;

        var kinds = ctx.Config.Dungeon.entrances;
        const float Gap = 4f;
        float pad = Hud.S(6f), b = Hud.S(18f), row = b + Gap;
        float pw = Mathf.Min(Hud.S(270f), Screen.width - 2f * Hud.Gap), inner = pw - 2f * pad;
        string hint = _said != "" ? _said : _picked >= 0 ? "Now click the map. Right click or Esc: put it away." : "Pick a foe, then click the map.";
        float line = Hud.Height(hint, inner, Hud.Small);
        float ph = pad + b + Gap + Mathf.Max(line, 2f * Hud.Row(Hud.Small)) + Gap + (kinds.Length + 1) / 2 * row + 8f * row + pad;
        var r = new Rect(Mathf.Max(Hud.Gap, Mathf.Min(Hud.MiddleEnd, Screen.width - Hud.Gap) - pw), Hud.Top + Hud.Row(Hud.Bright) + Hud.Gap, pw, ph);
        Hud.Cover("dev", r);
        GUI.depth = -1;
        GUI.Box(r, GUIContent.none, Hud.Panel);

        float x = r.x + pad, y = r.y + pad, half = Mathf.Floor((inner - Gap) / 2f);
        GUI.Label(new Rect(x, y, inner - b, Hud.Row(Hud.Title)), "DEVELOPER (F10)", Hud.Title);
        if (GUI.Button(new Rect(r.xMax - pad - b, y, b, b), "x", Hud.Button)) Toggle();
        y += b + Gap;
        GUI.Label(new Rect(x, y, inner, line), hint, Hud.Small);
        y += Mathf.Max(line, 2f * Hud.Row(Hud.Small)) + Gap;

        for (int i = 0; i < kinds.Length; i++)
        {
            var at = new Rect(x + (i % 2) * (half + Gap), y + i / 2 * row, half, b);
            if (GUI.Button(at, kinds[i].foe, i == _picked ? Hud.ButtonOn : Hud.Button)) { _picked = i == _picked ? -1 : i; _said = ""; }
        }
        y += (kinds.Length + 1) / 2 * row;

        // How many, and what they do
        GUI.Label(new Rect(x, y, half - 2f * row, b), "How many: " + _count, Hud.Small);
        if (GUI.Button(new Rect(x + half - 2f * b - Gap, y, b, b), "-", Hud.Button)) _count = Mathf.Max(1, _count - 1);
        if (GUI.Button(new Rect(x + half - b, y, b, b), "+", Hud.Button)) _count = Mathf.Min(12, _count + 1);
        y += row;
        if (GUI.Button(new Rect(x, y, half, b), "They attack", _stand ? Hud.Button : Hud.ButtonOn)) _stand = false;
        if (GUI.Button(new Rect(x + half + Gap, y, half, b), "One just stands", _stand ? Hud.ButtonOn : Hud.Button)) _stand = true;
        y += row;

        if (GUI.Button(new Rect(x, y, inner, b), "This map's foe attacks now", Hud.Button))
        {
            DungeonEntrance e = null;
            foreach (var o in ctx.Dungeon.Entrances) if (o.active) { e = o; break; }
            _said = e == null ? "No entrance yet: wait an hour." : ctx.Fights.Start(e) ? "The " + e.config.foe + " are on their way." : "They found no way or nothing to attack.";
        }
        y += row;
        if (GUI.Button(new Rect(x, y, inner, b), "Their emissary comes now", Hud.Button))
        {
            int type = _picked >= 0 ? (int)kinds[_picked].parsedType : ctx.Dungeon.Entrances.Count > 0 ? (int)ctx.Dungeon.Entrances[0].type : (int)kinds[0].parsedType;
            _picked = -1;
            ctx.Emissary.Send(type, EmissaryWhy.TooStrong);
            _said = "\"Remove all foes\" sends it away; then press pause to go on.";
        }
        y += row;
        if (GUI.Button(new Rect(x, y, inner, b), "Remove all foes", Hud.Button)) { ctx.Fights.Clear(); ctx.Dungeon.ClearLurkers(); ctx.Emissary.Dismiss(); _said = "All foes are gone."; }
        y += row;
        if (GUI.Button(new Rect(x, y, inner, b), "Heal everyone", Hud.Button))
        {
            foreach (var c in ctx.Tribe.Members)
            {
                if (!c.IsAlive) continue;
                c.Sheet.CurrentHP = c.Sheet.MaxHP;
                c.Sheet.RemoveStatus(StatusEffect.Wounded);
            }
            _said = "Everyone is well.";
        }
        y += row;
        _showUnseen = GUI.Toggle(new Rect(x, y, inner, b), _showUnseen, " Show foes nobody has seen", Hud.Toggle);
        y += row;
        var sim = SimulationManager.Instance;
        if (sim != null) sim.slowFights = GUI.Toggle(new Rect(x, y, inner, b), sim.slowFights, " Slow the game during fights", Hud.Toggle);
        Hud.KeepClicks(r);
    }
}
