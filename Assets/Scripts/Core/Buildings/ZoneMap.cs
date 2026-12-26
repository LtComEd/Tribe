using System;
using System.Collections.Generic;

/// <summary>Which buildings or resources a zone is about: all of them, a category, or one type.</summary>
public enum ZoneScope { Any, Category, Type }   // append only (saved as a number)

/// <summary>
/// What a zone does (saved as a number, append only):
///   Build       allows or forbids (forbid) buildings: any, a category or a type
///   Gather      gathering: anything, or one resource (Type + resource)
///   Hunt        hunting wild game
///   Fish        fishing
///   Graveyard   where the dead are buried; nothing is built there
///   NoEntry     nobody walks in; nothing is built or gathered there
///   NoChildren  children stay out (adults may go in)
/// </summary>
public enum ZoneKind { Build, Gather, Hunt, Fish, Graveyard, NoEntry, NoChildren }

/// <summary>
/// Zones are drawn and edited on separate layers, so zones of different
/// layers lie on the same tiles without touching each other (a gathering
/// zone inside a building zone). Adding to, reducing and erasing work on
/// one layer only. Not saved: it follows from the kind.
///   Building    Build zones and graveyards (what the land is used for)
///   Gathering   gathering, hunting and fishing zones
///   Access      no-entry and no-children zones
/// </summary>
public enum ZoneLayer { Building, Gathering, Access }

/// <summary>One rectangle of a zone: tiles x..x+width-1, y..y+height-1.</summary>
[Serializable]
public class ZoneRect
{
    public int x, y, width, height;

    public ZoneRect() { }
    public ZoneRect(int x, int y, int width, int height) { this.x = x; this.y = y; this.width = width; this.height = height; }

    public bool Contains(int tx, int ty) { return tx >= x && ty >= y && tx < x + width && ty < y + height; }
    public bool Overlaps(int ox, int oy, int ow, int oh) { return ox < x + width && x < ox + ow && oy < y + height && y < oy + oh; }
    public int  Area { get { return width * height; } }
}

/// <summary>
/// An area the player drew: one or more rectangles (grown by adding to it,
/// cut by reducing). `x`, `y`, `width`, `height` hold their bounding box.
/// </summary>
[Serializable]
public class Zone
{
    public int  id;
    public int  x, y, width, height;   // bounding box of `rects`
    public bool forbid;                // Build zones: forbids instead of allows
    public int  scope;                 // ZoneScope
    public int  category;              // BuildingCategory, for Build zones of scope Category
    public int  buildingType;          // BuildingType, for Build zones of scope Type
    public int  kind;                  // ZoneKind
    public int  resource;              // ResourceType, for Gather zones of scope Type
    public ZoneRect[] rects;           // the area

    public ZoneScope Scope { get { return (ZoneScope)scope; } }
    public ZoneKind  Kind  { get { return (ZoneKind)kind; } }
    public ZoneLayer Layer { get { return ZoneMap.LayerOf(Kind); } }

    /// The rectangles (never null).
    public ZoneRect[] Rects
    {
        get
        {
            if (rects == null) rects = new ZoneRect[0];
            return rects;
        }
    }

    public int Area { get { int a = 0; foreach (var r in Rects) a += r.Area; return a; } }

    public bool Contains(int tx, int ty)
    {
        if (tx < x || ty < y || tx >= x + width || ty >= y + height) return false;
        foreach (var r in Rects) if (r.Contains(tx, ty)) return true;
        return false;
    }

    public bool Overlaps(int ox, int oy, int ow, int oh)
    {
        if (!(ox < x + width && x < ox + ow && oy < y + height && y < oy + oh)) return false;
        foreach (var r in Rects) if (r.Overlaps(ox, oy, ow, oh)) return true;
        return false;
    }

    /// Recompute the bounding box after the rectangles changed.
    public void Fit()
    {
        var rs = Rects;
        int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
        foreach (var r in rs)
        {
            x0 = Math.Min(x0, r.x); y0 = Math.Min(y0, r.y);
            x1 = Math.Max(x1, r.x + r.width); y1 = Math.Max(y1, r.y + r.height);
        }
        if (rs.Length == 0) { x = y = width = height = 0; return; }
        x = x0; y = y0; width = x1 - x0; height = y1 - y0;
    }

    /// Is this building about this (Build) zone? Roads never are.
    public bool Matches(BuildingDefinition def)
    {
        if (Kind != ZoneKind.Build || def == null || def.category == BuildingCategory.Road) return false;
        switch (Scope)
        {
            case ZoneScope.Any:      return true;
            case ZoneScope.Category: return (int)def.category == category;
            case ZoneScope.Type:     return (int)def.type == buildingType;
            default:                 return false;
        }
    }

    /// Is gathering this resource about this zone? Game belongs to hunting
    /// zones, fish to fishing zones, everything else to gathering zones.
    public bool MatchesGather(ResourceType r)
    {
        switch (Kind)
        {
            case ZoneKind.Hunt:   return r == ResourceType.WildGame;
            case ZoneKind.Fish:   return r == ResourceType.Fish;
            case ZoneKind.Gather:
                if (r == ResourceType.WildGame || r == ResourceType.Fish) return false;
                return Scope != ZoneScope.Type || (int)r == resource;
            default: return false;
        }
    }

    /// "build Housing", "gather Wood", "no entry": for logs and the HUD.
    public string Subject
    {
        get
        {
            switch (Kind)
            {
                case ZoneKind.Gather:     return "gather " + (Scope == ZoneScope.Type ? ((ResourceType)resource).ToString() : "anything");
                case ZoneKind.Hunt:       return "hunting";
                case ZoneKind.Fish:       return "fishing";
                case ZoneKind.Graveyard:  return "graveyard";
                case ZoneKind.NoEntry:    return "no entry";
                case ZoneKind.NoChildren: return "no children";
            }
            string what;
            switch (Scope)
            {
                case ZoneScope.Category: what = ((BuildingCategory)category).ToString(); break;
                case ZoneScope.Type:     what = ((BuildingType)buildingType).ToString(); break;
                default:                 what = "anything"; break;
            }
            return (forbid ? "no building of " : "build ") + what;
        }
    }
}

/// <summary>
/// The player's zones (SimulationContext.Zones), and the rules they make:
///
///   Building
///   • A building may not stand on any tile of a Build zone that forbids it,
///     nor in a graveyard or no-entry zone.
///   • If any Build zone allows a building's type (by type, its category, or
///     anything), new buildings of that type must stand wholly inside such
///     zones. If none does, they may go anywhere. Forbidding wins. Roads are
///     never zoned (but stay out of no-entry and graveyard zones).
///   Gathering
///   • If any gathering zone (hunting for game, fishing for fish) matches a
///     resource, it is only gathered inside such zones. Never in no-entry zones.
///   Graveyard: graves go into graveyard zones if there are any (BurialSystem).
///   No entry: nobody walks in, children not into no-children zones
///   (TileData.noEntry, Pathfinder).
///
/// A zone grows by adding a rectangle to it (AddTo) and shrinks by reducing
/// (Reduce), which cuts the rectangle out of every zone it touches.
/// </summary>
public class ZoneMap
{
    private readonly List<Zone> _zones = new List<Zone>();
    private readonly BuildingCatalog _catalog;
    private int _nextId = 1;
    private WorldGrid _grid;   // keeps TileData.noEntry in step (Attach)

    /// Something was drawn, grown, cut or erased (the view redraws its overlay).
    public event Action Changed;

    public ZoneMap(BuildingCatalog catalog) { _catalog = catalog; }

    /// Mark the no-entry tiles on this grid whenever zones change.
    public void Attach(WorldGrid grid) { _grid = grid; MarkNoEntry(); }

    public IList<Zone> All { get { return _zones.AsReadOnly(); } }

    /// Draw a building zone; returns it. Width and height are at least 1.
    public Zone Add(int x, int y, int width, int height, bool forbid, ZoneScope scope,
                    BuildingCategory category = BuildingCategory.Other, BuildingType type = default(BuildingType))
    {
        return AddZone(ZoneKind.Build, x, y, width, height, forbid, scope, (int)category, (int)type, 0);
    }

    /// Draw a zone of another kind (gathering: scope Type with a resource).
    public Zone AddKind(ZoneKind kind, int x, int y, int width, int height,
                        ZoneScope scope = ZoneScope.Any, ResourceType resource = default(ResourceType))
    {
        return AddZone(kind, x, y, width, height, false, scope, 0, 0, (int)resource);
    }

    Zone AddZone(ZoneKind kind, int x, int y, int width, int height, bool forbid, ZoneScope scope, int category, int type, int resource)
    {
        var z = new Zone
        {
            id = _nextId++, kind = (int)kind, forbid = forbid, scope = (int)scope,
            category = category, buildingType = type, resource = resource,
            rects = new[] { new ZoneRect(x, y, Math.Max(1, width), Math.Max(1, height)) }
        };
        z.Fit();
        _zones.Add(z);
        Raise();
        return z;
    }

    public static ZoneLayer LayerOf(ZoneKind kind)
    {
        switch (kind)
        {
            case ZoneKind.Gather: case ZoneKind.Hunt: case ZoneKind.Fish: return ZoneLayer.Gathering;
            case ZoneKind.NoEntry: case ZoneKind.NoChildren:              return ZoneLayer.Access;
            default:                                                      return ZoneLayer.Building;
        }
    }

    /// The zones of one layer.
    public IEnumerable<Zone> On(ZoneLayer layer)
    {
        foreach (var z in _zones) if (z.Layer == layer) yield return z;
    }

    /// The zone drawn last that covers this tile (the one on top), or null;
    /// with a layer, the one on top in that layer.
    public Zone ZoneAt(int tx, int ty, ZoneLayer? layer = null)
    {
        for (int i = _zones.Count - 1; i >= 0; i--)
            if ((layer == null || _zones[i].Layer == layer.Value) && _zones[i].Contains(tx, ty)) return _zones[i];
        return null;
    }

    /// Grow the zone on top at (startX, startY) by this rectangle; returns it,
    /// or null if no zone lies there (adding must start on a zone). With a
    /// layer, only that layer's zones are looked at.
    public Zone AddTo(int startX, int startY, int x, int y, int width, int height, ZoneLayer? layer = null)
    {
        var z = ZoneAt(startX, startY, layer);
        if (z == null) return null;
        // Only the part not yet in the zone is added, so rectangles don't pile up.
        var parts = new List<ZoneRect> { new ZoneRect(x, y, Math.Max(1, width), Math.Max(1, height)) };
        foreach (var r in z.Rects) parts = Subtract(parts, r);
        if (parts.Count == 0) return z;
        var all = new List<ZoneRect>(z.Rects);
        all.AddRange(parts);
        z.rects = all.ToArray();
        z.Fit();
        Raise();
        return z;
    }

    /// Cut this rectangle out of every zone it touches (with a layer: every
    /// zone of that layer); zones left empty are removed. Returns how many changed.
    public int Reduce(int x, int y, int width, int height, ZoneLayer? layer = null)
    {
        var cut = new ZoneRect(x, y, Math.Max(1, width), Math.Max(1, height));
        int changed = 0;
        for (int i = _zones.Count - 1; i >= 0; i--)
        {
            var z = _zones[i];
            if (layer != null && z.Layer != layer.Value) continue;
            if (!z.Overlaps(cut.x, cut.y, cut.width, cut.height)) continue;
            var left = Subtract(new List<ZoneRect>(z.Rects), cut);
            changed++;
            if (left.Count == 0) { _zones.RemoveAt(i); continue; }
            z.rects = left.ToArray();
            z.Fit();
        }
        if (changed > 0) Raise();
        return changed;
    }

    // Each rectangle minus `cut`: up to four pieces each (below, above, left, right).
    static List<ZoneRect> Subtract(List<ZoneRect> rects, ZoneRect cut)
    {
        var result = new List<ZoneRect>();
        foreach (var r in rects)
        {
            if (!r.Overlaps(cut.x, cut.y, cut.width, cut.height)) { result.Add(r); continue; }
            int rx1 = r.x + r.width, ry1 = r.y + r.height, cx1 = cut.x + cut.width, cy1 = cut.y + cut.height;
            int iy0 = Math.Max(r.y, cut.y), iy1 = Math.Min(ry1, cy1);
            if (cut.y > r.y) result.Add(new ZoneRect(r.x, r.y, r.width, cut.y - r.y));          // below
            if (cy1 < ry1)   result.Add(new ZoneRect(r.x, cy1, r.width, ry1 - cy1));            // above
            if (cut.x > r.x) result.Add(new ZoneRect(r.x, iy0, cut.x - r.x, iy1 - iy0));         // left
            if (cx1 < rx1)   result.Add(new ZoneRect(cx1, iy0, rx1 - cx1, iy1 - iy0));           // right
        }
        return result;
    }

    /// Erase every zone that touches this rectangle (with a layer: of that
    /// layer only); returns how many.
    public int EraseOverlapping(int x, int y, int width, int height, ZoneLayer? layer = null)
    {
        int n = _zones.RemoveAll(z => (layer == null || z.Layer == layer.Value)
                                      && z.Overlaps(x, y, Math.Max(1, width), Math.Max(1, height)));
        if (n > 0) Raise();
        return n;
    }

    public void Clear() { if (_zones.Count == 0) return; _zones.Clear(); Raise(); }

    // ── Building ─────────────────────────────────────────────────────────────

    /// Does any zone allow this type (so new ones must go there)?
    public bool HasAllowFor(BuildingType type)
    {
        var def = _catalog.Get(type);
        foreach (var z in _zones) if (!z.forbid && z.Matches(def)) return true;
        return false;
    }

    /// May a building of this type stand with its bottom-left tile at (x, y)?
    public bool Allows(BuildingType type, int x, int y, int width, int height)
    {
        if (_zones.Count == 0) return true;
        var def = _catalog.Get(type);
        bool road = def.category == BuildingCategory.Road;
        bool mustBeInZone = !road && HasAllowFor(type);
        for (int dx = 0; dx < width; dx++)
            for (int dy = 0; dy < height; dy++)
            {
                int tx = x + dx, ty = y + dy;
                bool allowed = false;
                foreach (var z in _zones)
                {
                    if (!z.Contains(tx, ty)) continue;
                    if (z.Kind == ZoneKind.NoEntry || z.Kind == ZoneKind.Graveyard) return false;
                    if (road || !z.Matches(def)) continue;
                    if (z.forbid) return false;
                    allowed = true;
                }
                if (mustBeInZone && !allowed) return false;
            }
        return true;
    }

    /// Does a forbid zone (or a no-entry or graveyard zone) cover any tile of this building?
    public bool Forbids(BuildingData b)
    {
        if (b == null) return false;
        var def = _catalog.Get(b.buildingType);
        if (def.category == BuildingCategory.Road) return false;   // roads are taken up by the player
        foreach (var z in _zones)
        {
            bool against = z.Kind == ZoneKind.NoEntry || z.Kind == ZoneKind.Graveyard || (z.forbid && z.Matches(def));
            if (against && z.Overlaps(b.position.x, b.position.y, b.width, b.height)) return true;
        }
        return false;
    }

    /// Inside a building zone that allows something (and not forbidden for
    /// everything)? Trees there are kept for now: only those on planned sites
    /// are felled, so the land isn't left full of stumps.
    public bool IsBuildingLand(GridPos at)
    {
        bool allowed = false;
        foreach (var z in _zones)
        {
            if (z.Kind != ZoneKind.Build || !z.Contains(at.x, at.y)) continue;
            if (z.forbid && z.Scope == ZoneScope.Any) return false;
            if (!z.forbid) allowed = true;
        }
        return allowed;
    }

    /// The bottom-left tiles where a building of this type could stand
    /// wholly inside the zones that allow it (each tile once).
    public IEnumerable<GridPos> CandidateTiles(BuildingType type)
    {
        var def  = _catalog.Get(type);
        var seen = new HashSet<GridPos>();
        foreach (var z in _zones)
        {
            if (z.forbid || !z.Matches(def)) continue;
            for (int tx = z.x; tx < z.x + z.width; tx++)
                for (int ty = z.y; ty < z.y + z.height; ty++)
                {
                    if (!z.Contains(tx, ty)) continue;
                    var p = new GridPos(tx, ty);
                    if (seen.Add(p)) yield return p;
                }
        }
    }

    // ── Gathering, graves, entering ──────────────────────────────────────────

    /// Does any zone say where this resource is gathered?
    public bool HasGatherFor(ResourceType r)
    {
        foreach (var z in _zones) if (z.MatchesGather(r)) return true;
        return false;
    }

    /// May this resource be gathered (hunted, fished) on this tile?
    public bool AllowsGather(ResourceType r, GridPos at)
    {
        if (_zones.Count == 0) return true;
        bool must = false, inside = false;
        foreach (var z in _zones)
        {
            bool here = z.Contains(at.x, at.y);
            if (here && z.Kind == ZoneKind.NoEntry) return false;
            if (!z.MatchesGather(r)) continue;
            must = true;
            if (here) inside = true;
        }
        return !must || inside;
    }

    public bool HasGraveyard
    {
        get { foreach (var z in _zones) if (z.Kind == ZoneKind.Graveyard) return true; return false; }
    }

    /// The tiles of all graveyard zones.
    public IEnumerable<GridPos> GraveyardTiles()
    {
        foreach (var z in _zones)
        {
            if (z.Kind != ZoneKind.Graveyard) continue;
            foreach (var r in z.Rects)
                for (int tx = r.x; tx < r.x + r.width; tx++)
                    for (int ty = r.y; ty < r.y + r.height; ty++)
                        yield return new GridPos(tx, ty);
        }
    }

    /// 0 free, 1 nobody may enter, 2 children may not enter.
    public byte NoEntryAt(int tx, int ty)
    {
        byte n = 0;
        foreach (var z in _zones)
        {
            if (!z.Contains(tx, ty)) continue;
            if (z.Kind == ZoneKind.NoEntry) return 1;
            if (z.Kind == ZoneKind.NoChildren) n = 2;
        }
        return n;
    }

    // Copy the no-entry rules onto the tiles, where the pathfinder looks.
    void MarkNoEntry()
    {
        if (_grid == null) return;
        for (int tx = 0; tx < _grid.Width; tx++)
            for (int ty = 0; ty < _grid.Height; ty++)
            {
                var t = _grid.GetTile(tx, ty);
                if (t != null) t.noEntry = 0;
            }
        foreach (var z in _zones)
        {
            if (z.Kind != ZoneKind.NoEntry && z.Kind != ZoneKind.NoChildren) continue;
            byte v = z.Kind == ZoneKind.NoEntry ? (byte)1 : (byte)2;
            foreach (var r in z.Rects)
                for (int tx = r.x; tx < r.x + r.width; tx++)
                    for (int ty = r.y; ty < r.y + r.height; ty++)
                    {
                        var t = _grid.GetTile(tx, ty);
                        if (t != null && (t.noEntry == 0 || v == 1)) t.noEntry = v;
                    }
        }
    }

    // ── Persistence ─────────────────────────────────────────────────────────

    public Zone[] Capture() { return _zones.ToArray(); }

    public void Restore(Zone[] zones)
    {
        _zones.Clear();
        _nextId = 1;
        foreach (var z in zones ?? new Zone[0])
        {
            if (z.Rects.Length == 0) throw new SaveFormatException("A zone in the save has no area.");
            _zones.Add(z);
            _nextId = Math.Max(_nextId, z.id + 1);
        }
        Raise();
    }

    void Raise()
    {
        MarkNoEntry();
        if (Changed != null) Changed();
    }
}
