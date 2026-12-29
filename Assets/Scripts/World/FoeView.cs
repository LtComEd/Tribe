using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws the foes near the village (DungeonSystem.Lurkers) and those that
/// attack it (FightSystem.Foes), but only those a villager has seen (or all,
/// if the developer menu says so). Once it is gone, a faint picture stays for a day where
/// it was seen, as people remember it: a sighting lasts only seconds.
///
/// Creates itself when the game starts, so scenes need no change. View only.
/// </summary>
public class FoeView : MonoBehaviour
{
    const int   RememberHours = 24;
    const float MemoryAlpha   = 0.45f, TilesPerSecond = 6f;

    class Shown { public GameObject go; public SpriteRenderer sprite; public bool used; public Vector3 at; }

    // Keyed by the Core object they show.
    readonly Dictionary<object, Shown> _views = new Dictionary<object, Shown>();
    SimulationContext _ctx;
    int _sortingOrder = 5;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("Foes");
        DontDestroyOnLoad(go);
        go.AddComponent<FoeView>();
    }

    void Update()
    {
        var ctx = GameRoot.Context;
        if (ctx == null) return;
        if (!ReferenceEquals(ctx, _ctx))       // a new or loaded game
        {
            foreach (var v in _views.Values) Destroy(v.go);
            _views.Clear();
            _ctx = ctx;
            var world = FindFirstObjectByType<WorldRenderer>();
            if (world != null) _sortingOrder = world.objectSortingOrder;
        }
        foreach (var v in _views.Values) v.used = false;

        long now = ctx.Calendar.TotalHours;
        bool about = false;
        foreach (var l in ctx.Dungeon.Lurkers)
        {
            if (l.seenAt < 0 && !DevView.ShowUnseen) continue;
            about = true;
            var v = Show(l, l.type, l.tile, 1f);
            var to = IsoView.TileCentre(l.tile.x, l.tile.y);
            if (to.x != v.at.x) v.sprite.flipX = to.x > v.at.x;                    // the pictures look left
            v.at = Vector3.MoveTowards(v.at, to, TilesPerSecond * Time.deltaTime);
            v.go.transform.position = v.at;
        }
        foreach (var f in ctx.Fights.Foes)
        {
            if (!IsShown(ctx, f)) continue;
            about = true;
            var v = Show(f, f.type, f.Tile, 1f);
            v.go.transform.position = v.at = PlaceOf(f);
            v.sprite.flipX = !f.walk.FacingLeft;
            if (f.IsAlive) continue;
            v.go.transform.rotation = Quaternion.Euler(0f, 0f, 90f);      // it lies there
            v.sprite.color = new Color(0.75f, 0.72f, 0.72f, 0.9f);
        }
        var sightings = ctx.Dungeon.Sightings;
        for (int i = sightings.Count - 1; i >= 0 && now - sightings[i].hour < RememberHours; i--)
            if (!about || i < sightings.Count - 1)                                // the newest is still there itself
                Show(sightings[i], sightings[i].type, sightings[i].tile, MemoryAlpha);

        List<object> gone = null;
        foreach (var kv in _views)
        {
            if (kv.Value.used) continue;
            Destroy(kv.Value.go);
            if (gone == null) gone = new List<object>();
            gone.Add(kv.Key);
        }
        if (gone != null) foreach (var key in gone) _views.Remove(key);
    }

    public static bool IsShown(SimulationContext ctx, Foe f)
    {
        var raid = ctx.Fights.RaidOf(f);
        return raid != null && (raid.seen || DevView.ShowUnseen);
    }

    /// Where its feet are, smoothly between two ticks.
    public static Vector3 PlaceOf(Foe f)
    {
        var sim = SimulationManager.Instance;
        float t = sim != null ? sim.InterpolationAlpha : 1f;
        return IsoView.TileToWorld(Mathf.Lerp(f.walk.PrevX, f.walk.X, t), Mathf.Lerp(f.walk.PrevY, f.walk.Y, t));
    }

    Shown Show(object key, int type, GridPos tile, float alpha)
    {
        Shown v;
        if (!_views.TryGetValue(key, out v))
        {
            var go = new GameObject("Foe");
            v = new Shown { go = go, at = IsoView.TileCentre(tile.x, tile.y), sprite = go.AddComponent<SpriteRenderer>() };
            go.transform.position = v.at;
            v.sprite.sprite          = FoePictures.SpriteOf((EntranceType)type);
            v.sprite.spriteSortPoint = SpriteSortPoint.Pivot;
            v.sprite.sortingOrder    = _sortingOrder;
            v.sprite.color           = new Color(1f, 1f, 1f, alpha);
            _views[key] = v;
        }
        v.used = true;
        return v;
    }
}

/// <summary>The foes' pictures (FoeArt), painted once and kept.</summary>
public static class FoePictures
{
    public const int Width = FoeArt.Width, Height = FoeArt.Height;

    static readonly Dictionary<EntranceType, Texture2D> Textures = new Dictionary<EntranceType, Texture2D>();
    static readonly Dictionary<EntranceType, Sprite>    Sprites  = new Dictionary<EntranceType, Sprite>();

    public static Texture2D Of(EntranceType type)
    {
        Texture2D tex;
        if (Textures.TryGetValue(type, out tex) && tex != null) return tex;
        tex = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(FoeArt.Paint(type));
        tex.Apply();
        Textures[type] = tex;
        return tex;
    }

    public static Sprite SpriteOf(EntranceType type)
    {
        Sprite s;
        if (Sprites.TryGetValue(type, out s) && s != null) return s;
        s = Sprite.Create(Of(type), new Rect(0, 0, Width, Height), new Vector2((float)FoeArt.FootX / Width, (float)FoeArt.FootY / Height),
                          GroundTiles.Width, 0, SpriteMeshType.FullRect);
        Sprites[type] = s;
        return s;
    }
}
