using System;
using System.Collections.Generic;

/// <summary>
/// Tile-based A* pathfinder. Uses TileData.MovementCost for weighted movement.
/// Returns a list of tile positions from start (exclusive) to goal (inclusive).
/// An empty list means start == goal. Null means no path was found.
///
/// Search limits and the diagonal cost come from tiles.json (PathfindingConfig).
/// </summary>
public class Pathfinder
{
    private readonly WorldGrid _map;
    private readonly PathfindingConfig _settings;

    public Pathfinder(WorldGrid map, PathfindingConfig settings)
    {
        _map      = map;
        _settings = settings;
    }

    /// <summary>
    /// Find a path from start to goal. Returns null if no path found
    /// (unreachable, out of bounds, or the search hit maxIterations).
    /// </summary>
    public List<GridPos> FindPath(
        GridPos start,
        GridPos goal,
        bool allowDiagonal = false,
        bool ignoreImpassable = false,
        bool child = false)
    {
        var map = _map;
        var startTile = map.GetTile(start);
        var goalTile  = map.GetTile(goal);
        if (startTile == null || goalTile == null) return null;
        if (!ignoreImpassable && !goalTile.IsPassable) return null;
        // Zones nobody (or no child) may enter: never walked into. Someone
        // already inside may walk out (a step from a closed tile is fine).
        if (!ignoreImpassable && !goalTile.MayEnter(child) && startTile.MayEnter(child)) return null;
        if (start == goal) return new List<GridPos>();

        var settings      = _settings;
        float diagonalMul = settings.diagonalCostMultiplier;
        // With roads a step can cost less than 1: shrink the estimate so it
        // never overshoots and a road worth the detour is found.
        float hScale      = map.RoadCount > 0 ? 1f / settings.RoadSpeed : 1f;

        var open    = new MinHeap<Node>();
        var closed  = new HashSet<GridPos>();
        var nodeMap = new Dictionary<GridPos, Node>();

        var startNode = new Node(start, 0f, Heuristic(start, goal, diagonalMul) * hScale, null);
        open.Push(startNode);
        nodeMap[start] = startNode;

        int iter = 0;
        while (open.Count > 0 && iter++ < settings.maxIterations)
        {
            var current = open.Pop();

            if (current.pos == goal)
                return ReconstructPath(current);

            closed.Add(current.pos);

            foreach (var neighbour in map.GetNeighbours(current.pos.x, current.pos.y, allowDiagonal))
            {
                var npos = neighbour.Position;
                if (closed.Contains(npos)) continue;
                if (!ignoreImpassable && !neighbour.IsPassable) continue;
                if (!ignoreImpassable && !neighbour.MayEnter(child) && map.GetTile(current.pos).MayEnter(child)) continue;

                float moveCost = neighbour.MovementCost;
                if (neighbour.road) moveCost /= settings.RoadSpeed;   // roads are quicker to walk
                bool isDiagonal = npos.x != current.pos.x && npos.y != current.pos.y;
                if (isDiagonal) moveCost *= diagonalMul;

                float gCost = current.gCost + moveCost;

                Node existing;
                if (nodeMap.TryGetValue(npos, out existing))
                {
                    // Already in the open set: if this route is cheaper, update the
                    // node in place and restore heap order. (The old code pushed the
                    // same node a second time, which corrupted the heap.)
                    if (gCost < existing.gCost)
                    {
                        existing.gCost  = gCost;
                        existing.fCost  = gCost + existing.hCost;
                        existing.parent = current;
                        open.DecreaseKey(existing);
                    }
                }
                else
                {
                    var newNode = new Node(npos, gCost, Heuristic(npos, goal, diagonalMul) * hScale, current);
                    open.Push(newNode);
                    nodeMap[npos] = newNode;
                }
            }
        }

        return null; // No path, or search budget exhausted
    }

    /// How much faster than normal one walks on this tile (roads: pathfinding.roadSpeedFactor).
    public float SpeedFactorAt(GridPos p)
    {
        var t = _map.GetTile(p);
        return t != null && t.road ? _settings.RoadSpeed : 1f;
    }

    // ── Heuristic: Octile distance (good for 8-dir, admissible for 4-dir too) ─

    static float Heuristic(GridPos a, GridPos b, float diagonalMul)
    {
        int dx = Math.Abs(a.x - b.x);
        int dy = Math.Abs(a.y - b.y);
        return dx + dy + (diagonalMul - 2f) * Math.Min(dx, dy);
    }

    static List<GridPos> ReconstructPath(Node end)
    {
        var path = new List<GridPos>();
        var node = end;
        while (node.parent != null)
        {
            path.Add(node.pos);
            node = node.parent;
        }
        path.Reverse();
        return path;
    }

    // ── Node ─────────────────────────────────────────────────────────────────

    class Node : IHeapItem<Node>
    {
        public GridPos pos;
        public float gCost, hCost, fCost;
        public Node parent;
        public int HeapIndex { get; set; }

        public Node(GridPos pos, float g, float h, Node parent)
        {
            this.pos    = pos;
            this.gCost  = g;
            this.hCost  = h;
            this.fCost  = g + h;
            this.parent = parent;
        }

        // Ties broken on hCost so the search prefers nodes closer to the goal.
        public int CompareTo(Node other)
        {
            int c = fCost.CompareTo(other.fCost);
            return c != 0 ? c : hCost.CompareTo(other.hCost);
        }
    }
}

