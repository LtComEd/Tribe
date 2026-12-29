using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What every panel on the screen shares: how large the text is, the styles,
/// where the panels and the buttons of the top bar stand, and whether the
/// mouse is on one of them. Change Scale to make all of it larger or smaller.
///
/// Rows are as high as the font needs (Row, Line), never a fixed number of
/// pixels: Unity's own label style adds space above and below the text, which
/// cut the lower part off in tight rows. Long text wraps.
///
/// Call Begin() first in every OnGUI.
/// </summary>
public static class Hud
{
    public const float Scale = 1.5f;
    public const float Gap = 6f;

    /// A length, scaled like the text.
    public static float S(float v) { return Mathf.Round(v * Scale); }

    static int Font(float size) { return Mathf.RoundToInt(size * Scale); }

    // ── Styles ───────────────────────────────────────────────────────────────

    public static GUIStyle Panel, Title, Label, Small, Bright, Button, ButtonOn, ListItem, Jump, Toggle;

    public static readonly Color Warm = new Color(1f, 0.9f, 0.6f);

    public static void Begin()
    {
        _mouse = Event.current.mousePosition;
        if (Panel != null && Panel.normal.background != null) return;

        Panel  = Background(new Color(0.05f, 0.05f, 0.08f, 0.90f));
        Title  = Text(12, Warm, FontStyle.Bold);
        Label  = Text(11, new Color(0.88f, 0.88f, 0.82f), FontStyle.Normal);
        Small  = Text(10, new Color(0.80f, 0.82f, 0.78f), FontStyle.Normal);
        Bright = Text(11, Color.white, FontStyle.Normal);

        int side = (int)S(3f);
        Button   = new GUIStyle(GUI.skin.button) { fontSize = Font(10), padding = new RectOffset(side, side, 1, 1), margin = new RectOffset(0, 0, 0, 0) };
        ButtonOn = new GUIStyle(Button) { fontStyle = FontStyle.Bold };
        ButtonOn.normal.textColor = ButtonOn.hover.textColor = new Color(1f, 0.85f, 0.3f);
        ListItem = new GUIStyle(Button) { alignment = TextAnchor.MiddleLeft };
        Jump     = new GUIStyle(Button) { fontSize = Font(9) };
        Jump.normal.textColor = new Color(0.6f, 1f, 0.6f);
        Toggle   = new GUIStyle(GUI.skin.toggle) { fontSize = Font(10) };
        Toggle.normal.textColor = Toggle.onNormal.textColor = new Color(0.85f, 0.85f, 0.85f);
    }

    /// A text style without the default label's space round it: it wraps, and nothing is cut off.
    static GUIStyle Text(float size, Color colour, FontStyle look)
    {
        var s = new GUIStyle(GUI.skin.label)
        {
            fontSize = Font(size), fontStyle = look, wordWrap = true,
            padding = new RectOffset(0, 0, 1, 1), margin = new RectOffset(0, 0, 0, 0)
        };
        s.normal.textColor = colour;
        return s;
    }

    public static GUIStyle Background(Color colour)
    {
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        t.SetPixels32(new Color32[] { colour });
        t.Apply();
        var s = new GUIStyle(GUI.skin.box);
        s.normal.background = t;
        return s;
    }

    // ── Rows of text ─────────────────────────────────────────────────────────

    /// The height of one line in this style.
    public static float Row(GUIStyle style) { return Mathf.Ceil(style.CalcHeight(new GUIContent("Ag"), 1000f)); }

    public static float Height(string text, float width, GUIStyle style) { return Mathf.Ceil(style.CalcHeight(new GUIContent(text), width)); }

    public static float Width(string text, GUIStyle style) { return Mathf.Ceil(style.CalcSize(new GUIContent(text)).x) + 1f; }

    /// Writes the text over as many lines as it needs and moves y below it.
    public static void Line(float x, ref float y, float width, string text, GUIStyle style)
    {
        float h = Height(text, width, style);
        GUI.Label(new Rect(x, y, width, h), text, style);
        y += h;
    }

    // ── Places ───────────────────────────────────────────────────────────────

    public static float BarHeight  { get { return S(28f); } }
    public static float Top        { get { return BarHeight + 4f; } }      // panels start here
    public static float LeftWidth  { get { return S(200f); } }             // the tribe list
    public static float RightWidth { get { return S(212f); } }             // character sheet, tile panel
    public static float MiddleX    { get { return Gap + LeftWidth + Gap; } }
    public static float LogHeight  { get { return S(142f); } }
    public static float LogTop     { get { return Screen.height - Gap - LogHeight; } }

    /// Where the middle ends: the left edge of the panels on the right (OnScreenUI sets it).
    public static float MiddleEnd = 10000f;
    /// Below the stock graph; Top while it is hidden (OnScreenUI sets it).
    public static float BelowGraph;

    // ── Top bar ──────────────────────────────────────────────────────────────

    /// The buttons of the top bar, from the right edge to the left.
    public enum Bar { Exit, X20, X10, X3, X1, Pause, State, Stocks, Zones, Talk, Elder, Dev }

    static readonly string[] Widest = { "Exit", "x20", "x10", "x3", "x1", "||", "PAUSED", "Stocks", "Zones", "Close", "Elder (99)", "Close" };
    static float[] _barWidths;

    public static Rect BarRect(Bar slot)
    {
        if (_barWidths == null)
        {
            _barWidths = new float[Widest.Length];
            for (int i = 0; i < Widest.Length; i++) _barWidths[i] = Mathf.Max(S(20f), Width(Widest[i], ButtonOn) + 6f);
        }
        float right = Screen.width - Gap;
        for (int i = 0; i < (int)slot; i++)
            right -= _barWidths[i] + (i == (int)Bar.Exit || i == (int)Bar.State ? 12f : 4f);
        float w = _barWidths[(int)slot], h = S(18f);
        return new Rect(right - w, Mathf.Round((BarHeight - h) / 2f), w, h);
    }

    // ── The mouse ────────────────────────────────────────────────────────────

    class Area { public Rect rect; public int frame; }
    static readonly Dictionary<string, Area> _areas = new Dictionary<string, Area>();
    static Vector2 _mouse;

    /// A panel covers this part of the screen. Call it in every OnGUI while the panel shows.
    public static void Cover(string panel, Rect rect)
    {
        Area a;
        if (!_areas.TryGetValue(panel, out a)) _areas[panel] = a = new Area();
        a.rect = rect;
        a.frame = Time.frameCount;
    }

    /// Is the mouse on a panel? Then clicks and the wheel aren't meant for the map.
    public static bool HasMouse
    {
        get
        {
            foreach (var a in _areas.Values)
                if (Time.frameCount - a.frame <= 1 && a.rect.Contains(_mouse)) return true;
            return false;
        }
    }

    /// Call after drawing a panel that lies over others: what is under it doesn't get the click.
    public static void KeepClicks(Rect rect)
    {
        var e = Event.current;
        if ((e.type == EventType.MouseDown || e.type == EventType.MouseUp || e.type == EventType.ScrollWheel) && rect.Contains(e.mousePosition)) e.Use();
    }
}
