using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the player sees of a fight besides the figures: a line under the top
/// bar with a button that takes the camera there, health bars over foes and
/// over people who take part, and the damage of each blow rising from whoever
/// it was aimed at. Only once the village knows of the foes.
///
/// Creates itself when the game starts, so scenes need no change. View only.
/// </summary>
public class FightView : MonoBehaviour
{
    const float ShowSeconds = 1.1f;

    class Mark { public Vector3 at; public float from; public string text; public Color colour; }

    readonly List<Mark> _marks = new List<Mark>();
    SimulationContext _ctx;
    WorldRenderer _world;
    GUIStyle _number, _banner;
    Texture2D _white;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Fights");
        DontDestroyOnLoad(go);
        go.AddComponent<FightView>();
    }

    void OnDestroy() { if (_ctx != null) _ctx.Fights.Struck -= OnStruck; }

    void Update()
    {
        var ctx = GameRoot.Context;
        if (ctx == null || ReferenceEquals(ctx, _ctx)) return;
        if (_ctx != null) _ctx.Fights.Struck -= OnStruck;
        _ctx = ctx;
        _marks.Clear();
        ctx.Fights.Struck += OnStruck;
        _world = FindFirstObjectByType<WorldRenderer>();
    }

    void OnStruck(Blow b)
    {
        Vector3 at;
        if (b.byFoe)
        {
            var c = _ctx.Tribe.FindMember(b.personId);
            if (c == null) return;
            at = IsoView.TileToWorld(c.Body.WorldX, c.Body.WorldY);
        }
        else
        {
            var foe = Find(b.foeId);
            if (foe == null || !FoeView.IsShown(_ctx, foe)) return;
            at = FoeView.PlaceOf(foe);
        }
        if (_marks.Count > 40) _marks.RemoveAt(0);
        _marks.Add(new Mark
        {
            at = new Vector3(at.x, at.y + 0.8f, 0f), from = Time.unscaledTime,
            text = b.damage > 0 ? "-" + b.damage : "miss",
            colour = b.damage == 0 ? new Color(0.85f, 0.85f, 0.85f) : b.byFoe ? new Color(1f, 0.45f, 0.35f) : new Color(1f, 0.9f, 0.45f)
        });
    }

    Foe Find(int id) { foreach (var f in _ctx.Fights.Foes) if (f.id == id) return f; return null; }

    void OnGUI()
    {
        var cam = Camera.main;
        if (_ctx == null || cam == null || !ReferenceEquals(GameRoot.Context, _ctx)) return;
        Hud.Begin();
        GUI.depth = 1;   // under the panels
        if (_number == null)
        {
            _white = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            _white.SetPixels32(new Color32[] { Color.white });
            _white.Apply();
            _number = new GUIStyle(Hud.Title) { wordWrap = false };
            _number.normal.textColor = Color.white;
            _banner = new GUIStyle(Hud.Bright) { wordWrap = false };
        }

        foreach (var f in _ctx.Fights.Foes)
            if (f.IsAlive && FoeView.IsShown(_ctx, f))
                Bar(cam, FoeView.PlaceOf(f), 0.95f, (float)f.hp / _ctx.Fights.AttackOf(f.type).hp, new Color(0.9f, 0.3f, 0.25f));
        foreach (var f in _ctx.Fights.Fighters)
        {
            var c = _ctx.Tribe.FindMember(f.id);
            if (c == null || !c.IsAlive || (f.Stance != Stance.Fight && c.Sheet.CurrentHP >= c.Sheet.MaxHP)) continue;
            Bar(cam, IsoView.TileToWorld(c.Body.WorldX, c.Body.WorldY), 0.85f, (float)c.Sheet.CurrentHP / c.Sheet.MaxHP, new Color(0.35f, 0.85f, 0.35f));
        }

        for (int i = _marks.Count - 1; i >= 0; i--)
        {
            var m = _marks[i];
            float t = (Time.unscaledTime - m.from) / ShowSeconds;
            if (t >= 1f) { _marks.RemoveAt(i); continue; }
            var at = cam.WorldToScreenPoint(new Vector3(m.at.x, m.at.y + 0.35f * t, 0f));
            float w = Hud.Width(m.text, _number), h = Hud.Row(_number);
            if (at.x < w || at.y < 0f || at.x > Screen.width - w || at.y > Screen.height - h) continue;   // out of view
            var old = GUI.color;
            GUI.color = new Color(m.colour.r, m.colour.g, m.colour.b, 1f - t * t);
            GUI.Label(new Rect(at.x - w / 2f, Screen.height - at.y - h, w, h), m.text, _number);
            GUI.color = old;
        }
        if (_ctx.Fights.IsOn && !_ctx.Emissary.IsHere) Banner();
    }

    void Bar(Camera cam, Vector3 foot, float above, float share, Color colour)
    {
        var at = cam.WorldToScreenPoint(new Vector3(foot.x, foot.y + above, 0f));
        if (at.x < 0f || at.y < 0f || at.x > Screen.width || at.y > Screen.height) return;
        float w = Hud.S(22f), h = Hud.S(3f), x = Mathf.Round(at.x - w / 2f), y = Mathf.Round(Screen.height - at.y);
        var old = GUI.color;
        GUI.color = new Color(0.08f, 0.06f, 0.06f, 0.8f);
        GUI.DrawTexture(new Rect(x - 1f, y - 1f, w + 2f, h + 2f), _white);
        GUI.color = colour;
        GUI.DrawTexture(new Rect(x, y, w * Mathf.Clamp01(share), h), _white);
        GUI.color = old;
    }

    void Banner()
    {
        Raid raid = null;
        foreach (var r in _ctx.Fights.Raids) if (r.seen && !r.over) raid = r;
        if (raid == null) return;
        var sim = SimulationManager.Instance;
        string text = "ALARM!" + (sim != null && sim.IsSlowed ? "  The game runs slowly; press a speed to change that." : "");
        float pad = Hud.S(6f), b = Hud.S(18f), show = Hud.Width("Show", Hud.Button) + 10f;
        float room = Hud.MiddleEnd - Hud.MiddleX - 3f * pad - show;
        if (Hud.Width(text, _banner) > room) text = "ALARM!";
        float w = Hud.Width(text, _banner), row = Hud.Row(_banner);
        var box = new Rect(Hud.MiddleX, Hud.LogTop - b - 2f * pad - Hud.Gap, w + show + 3f * pad, b + 2f * pad);
        Hud.Cover("alarm", box);
        GUI.Box(box, GUIContent.none, Hud.Panel);
        var old = GUI.color;
        GUI.color = new Color(1f, 0.75f, 0.55f);
        GUI.Label(new Rect(box.x + pad, box.y + Mathf.Round((box.height - row) / 2f), w, row), text, _banner);
        GUI.color = old;
        if (!GUI.Button(new Rect(box.xMax - pad - show, box.y + pad, show, b), "Show", Hud.Button) || _world == null) return;
        foreach (var f in _ctx.Fights.Foes)
            if (f.raidId == raid.id && f.IsAlive) { _world.StopFollowing(); _world.JumpToTile(f.Tile.ToVector2Int()); break; }
    }
}
