using System;
using System.Collections.Generic;

/// <summary>
/// HousingSystem, second part: who lives where. Moving in and out
/// (AssignHomes once a day and when a home is finished), households
/// (grandparents, grown couples and old parents moving), and how many homes
/// the tribe still needs (HomesWanted, for the planner). Heating, cooking
/// and supplies are in HousingSystem.cs.
/// </summary>
public partial class HousingSystem
{
    // ── Moving in and out ────────────────────────────────────────────────────

    public void OnDay() { AssignHomes(); }

    void OnBuildingCompleted(BuildingData b) { if (IsHome(b)) AssignHomes(); }

    void OnMemberDied(Character c, string cause)
    {
        foreach (var b in _ctx.Grid.Buildings) b.occupantIds.Remove(c.Id);
    }

    /// Households and homes, once a day and when a home is finished:
    ///   1. those who want a home of their own move into an empty one (MovesWanted),
    ///   2. elderly parents may move in with a grown child,
    ///   3. partners move together, and the homeless move in — with their
    ///      partner, their parents, into an empty home, or wherever there is room.
    public void AssignHomes()
    {
        if (_cfg.homeSearchRadius <= 0) return;   // housing not configured
        if (Homes().Count == 0) return;

        foreach (var group in MovesWanted())
        {
            var from = HomeOf(group[0].Id);
            var empty = NearestEmptyHome(from != null ? from.position : group[0].Body.TilePosition);
            if (empty == null) break;   // the planner builds more
            foreach (var c in group) MoveIn(c, empty, HomeOf(c.Id));
        }

        ElderlyMoveIn();

        // Adults first, so children find their parents housed (handed out
        // in joining order, a child often got a place in another hut before
        // its parents had one, and stayed there).
        foreach (var c in _ctx.Tribe.Members)
            if (c.Sheet.isAlive && c.Sheet.IsAdult) HouseAdult(c);
        foreach (var c in _ctx.Tribe.Members)
            if (c.Sheet.isAlive && !c.Sheet.IsAdult) HouseChild(c);
    }

    /// A child lives with a parent where there is room; one whose parent is
    /// still homeless waits with them rather than take a place elsewhere;
    /// one without a living parent goes wherever there is room.
    void HouseChild(Character c)
    {
        var current = HomeOf(c.Id);
        var parents = ParentsHome(c.Sheet);
        if (parents != null && parents != current) { MoveIn(c, parents, current); return; }
        if (current != null) return;
        if (Member(c.Sheet.motherId) != null || Member(c.Sheet.fatherId) != null) return;
        var home = NearestHomeWithRoom(c);
        if (home != null) MoveIn(c, home, null);
    }

    /// An adult moves in with their partner where there is room; one without
    /// a home takes their parents' (room there), an empty one, or any with room.
    void HouseAdult(Character c)
    {
        var current = HomeOf(c.Id);
        var partnerHome = c.Sheet.spouseId >= 0 ? HomeOf(c.Sheet.spouseId) : null;
        if (partnerHome != null && partnerHome != current && RoomFor(partnerHome, c.Sheet, 1))
        {
            MoveIn(c, partnerHome, current);
            return;
        }
        if (current != null) return;

        var home = ParentsHome(c.Sheet) ?? NearestEmptyHome(c.Body.TilePosition) ?? NearestHomeWithRoom(c);
        if (home != null) MoveIn(c, home, null);
    }

    // ── Households ───────────────────────────────────────────────────────────

    int AdultLimit(BuildingData home) { return Def(home).adultLimit > 0 ? Def(home).adultLimit : home.occupantLimit; }

    public int AdultsIn(BuildingData home)
    {
        int n = 0;
        foreach (int id in home.occupantIds)
        {
            var m = _ctx.Tribe.FindMember(id);
            if (m != null && m.Sheet.IsAdult) n++;
        }
        return n;
    }

    /// Room in this home for `count` more like this one: at most adultLimit
    /// adults and occupantLimit people in all.
    public bool RoomFor(BuildingData home, CharacterSheet s, int count = 1)
    {
        if (home.occupantIds.Count + count > home.occupantLimit) return false;
        return !s.IsAdult || AdultsIn(home) + count <= AdultLimit(home);
    }

    bool IsEmptyHome(BuildingData b) { return IsHome(b) && b.occupantIds.Count == 0; }

    BuildingData NearestEmptyHome(GridPos from)
    {
        return _ctx.Grid.NearestBuilding(from, IsEmptyHome, _cfg.homeSearchRadius);
    }

    BuildingData NearestHomeWithRoom(Character c)
    {
        return _ctx.Grid.NearestBuilding(c.Body.TilePosition, h => IsHome(h) && RoomFor(h, c.Sheet), _cfg.homeSearchRadius);
    }

    BuildingData ParentsHome(CharacterSheet s)
    {
        foreach (int parentId in new[] { s.motherId, s.fatherId })
        {
            if (parentId < 0) continue;
            var home = HomeOf(parentId);
            if (home != null && RoomFor(home, s)) return home;
        }
        return null;
    }

    Character Member(int id) { return id >= 0 ? _ctx.Tribe.FindMember(id) : null; }

    bool IsChildOf(CharacterSheet child, int parentId) { return parentId >= 0 && (child.motherId == parentId || child.fatherId == parentId); }

    /// This person's children who aren't grown, living in this home.
    List<Character> YoungChildrenIn(BuildingData home, int parentId)
    {
        var list = new List<Character>();
        foreach (int id in home.occupantIds)
        {
            var m = Member(id);
            if (m != null && !m.Sheet.IsAdult && IsChildOf(m.Sheet, parentId)) list.Add(m);
        }
        return list;
    }

    bool AllChildrenGrown(CharacterSheet s)
    {
        foreach (var m in _ctx.Tribe.Members)
            if (IsChildOf(m.Sheet, s.id) && !m.Sheet.IsAdult) return false;
        return true;
    }

    /// Groups that want a home of their own, each to move together:
    ///   • grandparents, when the children of the home (living there, or
    ///     homeless for want of room) are more than leave room for them;
    ///   • a grown child with a partner, living with a parent who is younger
    ///     than elderAge or still has children to raise — with their own children.
    /// No side effects: the planner counts them too.
    public List<List<Character>> MovesWanted()
    {
        var groups = new List<List<Character>>();
        var moving = new HashSet<int>();
        foreach (var home in Homes())
        {
            int kids = 0;
            foreach (int id in home.occupantIds) { var m = Member(id); if (m != null && !m.Sheet.IsAdult) kids++; }
            foreach (var m in _ctx.Tribe.Members)
                if (!m.Sheet.IsAdult && HomeOf(m.Id) == null && LivesHere(home, m.Sheet.motherId, m.Sheet.fatherId)) kids++;

            foreach (int id in home.occupantIds)
            {
                var a = Member(id);
                if (a == null || !a.Sheet.IsAdult || moving.Contains(a.Id)) continue;
                var group = new List<Character> { a };
                var partner = Member(a.Sheet.spouseId);
                if (partner != null && home.occupantIds.Contains(partner.Id)) group.Add(partner);

                bool grandparents = HasGrownChildWithChildrenHere(home, group)
                                 && kids > home.occupantLimit - AdultLimit(home);
                bool grownCouple = partner != null && group.Count == 2 && LivesWithActiveParent(home, group);
                if (!grandparents && !grownCouple) continue;
                if (grownCouple)
                    foreach (var p in group.ToArray()) group.AddRange(YoungChildrenIn(home, p.Id).FindAll(k => !group.Contains(k)));
                foreach (var g in group) moving.Add(g.Id);
                groups.Add(group);
            }
        }
        return groups;
    }

    bool LivesHere(BuildingData home, params int[] ids)
    {
        foreach (int id in ids) if (id >= 0 && home.occupantIds.Contains(id)) return true;
        return false;
    }

    // Grandparents: one of their grown children lives here with children of their own.
    bool HasGrownChildWithChildrenHere(BuildingData home, List<Character> elders)
    {
        foreach (int id in home.occupantIds)
        {
            var m = Member(id);
            if (m == null || !m.Sheet.IsAdult) continue;
            foreach (var e in elders)
                if (IsChildOf(m.Sheet, e.Id) && YoungChildrenIn(home, m.Id).Count > 0) return true;
        }
        return false;
    }

    // A couple living with a parent of either who is still active: younger than
    // elderAge, or with children of their own still to raise.
    bool LivesWithActiveParent(BuildingData home, List<Character> couple)
    {
        foreach (var c in couple)
            foreach (int parentId in new[] { c.Sheet.motherId, c.Sheet.fatherId })
            {
                if (!home.occupantIds.Contains(parentId)) continue;
                var p = Member(parentId);
                if (p == null) continue;
                if (p.Sheet.age < _cfg.elderAge || !AllChildrenGrown(p.Sheet)) return true;
            }
        return false;
    }

    /// Parents older than elderAge whose children are all grown, living by
    /// themselves, may move in with a grown child who has room for them.
    void ElderlyMoveIn()
    {
        foreach (var home in Homes())
        {
            if (home.occupantIds.Count == 0 || home.occupantIds.Count > 2) continue;
            var elders = new List<Character>();
            foreach (int id in home.occupantIds) { var m = Member(id); if (m != null) elders.Add(m); }
            bool old = true;
            foreach (var e in elders) old &= e.Sheet.IsAdult && e.Sheet.age >= _cfg.elderAge && AllChildrenGrown(e.Sheet);
            if (!old || elders.Count == 0) continue;
            if (elders.Count == 2 && elders[0].Sheet.spouseId != elders[1].Id) continue;

            var target = ChildsHomeWithRoom(elders, home);
            if (target == null || _ctx.Random.Value >= _cfg.elderMoveInChancePerDay) continue;
            foreach (var e in elders) MoveIn(e, target, home);
        }
    }

    BuildingData ChildsHomeWithRoom(List<Character> elders, BuildingData own)
    {
        foreach (var m in _ctx.Tribe.Members)
        {
            if (!m.Sheet.IsAdult) continue;
            bool child = false;
            foreach (var e in elders) child |= IsChildOf(m.Sheet, e.Id);
            if (!child) continue;
            var h = HomeOf(m.Id);
            if (h != null && h != own && RoomFor(h, elders[0].Sheet, elders.Count)) return h;
        }
        return null;
    }

    /// Homes still to build: groups waiting to move out, plus the homeless
    /// families that can't move in with family (each by its adults and size),
    /// less empty homes and homes being built.
    public int HomesWanted()
    {
        int wanted = MovesWanted().Count + HomelessHouseholds();
        int ready = 0;
        foreach (var b in _ctx.Grid.Buildings)
        {
            if (!Def(b).dwelling) continue;
            if (!b.isConstructed || b.occupantIds.Count == 0) ready++;
        }
        return Math.Max(0, wanted - ready);
    }

    // Homes the homeless need: families linked by partner and parent, counting
    // only those with an adult, and none who can join family with room.
    int HomelessHouseholds()
    {
        var homeless = new List<Character>();
        foreach (var m in _ctx.Tribe.Members)
            if (m.Sheet.isAlive && HomeOf(m.Id) == null && JoinableHome(m.Sheet) == null) homeless.Add(m);
        var seen = new HashSet<int>();
        int needed = 0;
        var hut = _ctx.Construction.Catalog.Get(_ctx.Config.Construction.parsedHousingBuilding);   // what the planner builds
        int cap = hut.occupantLimit, adultCap = hut.adultLimit > 0 ? hut.adultLimit : cap;
        foreach (var m in homeless)
        {
            if (seen.Contains(m.Id)) continue;
            int adults = 0, size = 0;
            var stack = new Stack<Character>();
            stack.Push(m); seen.Add(m.Id);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                size++;
                if (c.Sheet.IsAdult) adults++;
                foreach (var o in homeless)
                {
                    if (seen.Contains(o.Id)) continue;
                    bool linked = o.Sheet.spouseId == c.Id || IsChildOf(o.Sheet, c.Id) || IsChildOf(c.Sheet, o.Id);
                    if (!linked) continue;
                    seen.Add(o.Id);
                    stack.Push(o);
                }
            }
            if (adults == 0) continue;
            needed += Math.Max((adults + adultCap - 1) / Math.Max(1, adultCap), (size + cap - 1) / Math.Max(1, cap));
        }
        return needed;
    }

    BuildingData JoinableHome(CharacterSheet s)
    {
        var partner = s.spouseId >= 0 ? HomeOf(s.spouseId) : null;
        if (partner != null && RoomFor(partner, s)) return partner;
        return ParentsHome(s);
    }

    void MoveIn(Character c, BuildingData home, BuildingData oldHome)
    {
        if (oldHome != null) oldHome.occupantIds.Remove(c.Id);
        home.occupantIds.Add(c.Id);
        _ctx.EventLog.Note(LogCategory.Life, "home.moved-in", About.Creature(c.Id).AndBuilding(home.id).At(home.position), c.Sheet.FullName + " moves into the " + Def(home).displayName + " at " + home.position + ".");
    }
}
