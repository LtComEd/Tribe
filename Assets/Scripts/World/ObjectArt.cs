using System;
using UnityEngine;

/// <summary>The kinds of standing object drawn on the map.</summary>
public enum ObjectKind
{
    Sapling, YoungTree, Tree, OldTree, DeadTree, Stump,
    YoungBush, Bush,
    RockSmall, RockMedium, RockLarge,
    Herd, Clay, Wheat, Pile,
    Grave, Gravestone, Body,
    DeadBush
}

/// <summary>
/// Placeholder art for standing objects, painted in code as pixel art at the
/// ground's resolution (64 px per tile). Every picture is <see cref="Width"/> ×
/// <see cref="Height"/> pixels with its foot at <see cref="FootX"/>,
/// <see cref="FootY"/>: the point that stands on the tile's centre. Light
/// comes from the upper left; trees cast a soft shadow.
///
/// Real art replaces <see cref="Paint"/>: anything that fills a picture of
/// this size per kind and variant works.
/// </summary>
public static class ObjectArt
{
    public const int Width  = 64;
    public const int Height = 96;
    public const int FootX  = 32;
    public const int FootY  = 12;

    /// How many variants each kind has (trees, bushes and rocks 16, others 4).
    public static int VariantsOf(ObjectKind kind)
    {
        switch (kind)
        {
            case ObjectKind.Herd: case ObjectKind.Clay: case ObjectKind.Wheat: case ObjectKind.Pile:
            case ObjectKind.Grave: case ObjectKind.Gravestone: case ObjectKind.Body:
                return 4;
            default:
                return 16;
        }
    }

    /// Paint one picture (row by row from the bottom left).
    public static Color32[] Paint(ObjectKind kind, int variant)
    {
        var c   = new Canvas(Width, Height);
        var rng = new System.Random((int)kind * 7907 + variant * 3571 + 101);
        switch (kind)
        {
            case ObjectKind.Sapling:    Sapling(c, rng); break;
            case ObjectKind.YoungTree:  LeafTree(c, rng, variant, 0.55f, false); break;
            case ObjectKind.Tree:       if (variant >= 12) Conifer(c, rng, 1f); else LeafTree(c, rng, variant, 1f, false); break;
            case ObjectKind.OldTree:    if (variant >= 12) Conifer(c, rng, 1.2f); else LeafTree(c, rng, variant, 1.2f, true); break;
            case ObjectKind.DeadTree:   DeadTree(c, rng); break;
            case ObjectKind.Stump:      Stump(c, rng); break;
            case ObjectKind.YoungBush:  Bush(c, rng, 0.65f, false); break;
            case ObjectKind.Bush:       Bush(c, rng, 1f, true); break;
            case ObjectKind.RockSmall:  Rocks(c, rng, 0.55f); break;
            case ObjectKind.RockMedium: Rocks(c, rng, 0.8f); break;
            case ObjectKind.RockLarge:  Rocks(c, rng, 1.05f); break;
            case ObjectKind.Herd:       Herd(c, rng); break;
            case ObjectKind.Clay:       Clay(c, rng); break;
            case ObjectKind.Wheat:      Wheat(c, rng); break;
            case ObjectKind.Pile:       Pile(c, rng); break;
            case ObjectKind.Grave:      Grave(c, rng, false); break;
            case ObjectKind.Gravestone: Grave(c, rng, true); break;
            case ObjectKind.Body:       Body(c, rng); break;
            case ObjectKind.DeadBush:   DeadBush(c, rng); break;
        }
        return c.ToColor32();
    }

    // ── Objects ─────────────────────────────────────────────────────────────

    static readonly Color Bark     = new Color(0.40f, 0.27f, 0.16f);
    static readonly Color DeadBark = new Color(0.52f, 0.47f, 0.42f);

    static void LeafTree(Canvas c, System.Random rng, int variant, float size, bool old)
    {
        float crownR = (13f + (float)rng.NextDouble() * 4f) * size;
        float height = (30f + (float)rng.NextDouble() * 7f) * size;
        float x = FootX + R(rng, -2f, 2f), y = FootY;
        Shadow(c, x + 4f, y, crownR * 0.95f);

        // Leaves: a few greens, older trees darker and more olive.
        Color[] greens = old
            ? new[] { new Color(0.24f, 0.36f, 0.14f), new Color(0.30f, 0.36f, 0.12f), new Color(0.20f, 0.32f, 0.16f) }
            : new[] { new Color(0.26f, 0.50f, 0.18f), new Color(0.32f, 0.54f, 0.16f), new Color(0.22f, 0.46f, 0.22f), new Color(0.36f, 0.52f, 0.20f) };
        var leaf = greens[variant % greens.Length];

        float trunkW = (old ? 5.5f : 3.5f) * Mathf.Max(0.7f, size);
        c.Trunk(x, y, height - crownR * 0.4f, trunkW, Bark);

        // The crown: overlapping blobs around its centre, shaded as one ball.
        float cx = x + R(rng, -1.5f, 1.5f), cy = y + height;
        int blobs = 5 + rng.Next(3);
        var bx = new float[blobs]; var by = new float[blobs]; var br = new float[blobs];
        for (int i = 0; i < blobs; i++)
        {
            double a = rng.NextDouble() * Math.PI * 2;
            float d = crownR * (0.35f + 0.35f * (float)rng.NextDouble());
            bx[i] = cx + (float)Math.Cos(a) * d * 1.1f;
            by[i] = cy + (float)Math.Sin(a) * d * 0.8f;
            br[i] = crownR * (0.55f + 0.25f * (float)rng.NextDouble());
        }
        c.Crown(bx, by, br, cx, cy, crownR, leaf, rng, old ? 0.12f : 0.18f);
    }

    static void Conifer(Canvas c, System.Random rng, float size)
    {
        float x = FootX + R(rng, -1.5f, 1.5f), y = FootY;
        float height = (44f + (float)rng.NextDouble() * 10f) * size;
        float baseW  = (12f + (float)rng.NextDouble() * 3f) * size;
        Shadow(c, x + 3f, y, baseW * 0.9f);
        c.Trunk(x, y, 8f * size, 3.5f, Bark);
        var needle = new Color(0.14f + R(rng, 0f, 0.04f), 0.34f + R(rng, 0f, 0.06f), 0.20f);
        int tiers = 4;
        for (int t = 0; t < tiers; t++)
        {
            float bottom = y + 5f * size + t * (height - 8f * size) / (tiers + 0.5f);
            float top    = bottom + height * 0.42f;
            float w      = baseW * (1f - t * 0.2f);
            c.Cone(x, bottom, top, w, needle, rng);
        }
    }

    static void Sapling(Canvas c, System.Random rng)
    {
        float x = FootX + R(rng, -2f, 2f), y = FootY;
        float h = 10f + (float)rng.NextDouble() * 6f;
        c.Line(x, y, x + R(rng, -1f, 1f), y + h, new Color(0.38f, 0.30f, 0.16f), 1f);
        var green = new Color(0.40f, 0.68f, 0.22f);
        int leaves = 4 + rng.Next(4);
        for (int i = 0; i < leaves; i++)
            c.Blob(x + R(rng, -4f, 4f), y + h * (0.5f + 0.5f * (float)rng.NextDouble()), 2f + (float)rng.NextDouble() * 1.5f, 1.6f, green, 0.25f);
    }

    static void DeadTree(Canvas c, System.Random rng)
    {
        float x = FootX + R(rng, -2f, 2f), y = FootY;
        float h = 34f + (float)rng.NextDouble() * 10f;
        Shadow(c, x + 3f, y, 6f);
        c.Trunk(x, y, h, 4f, DeadBark);
        int branches = 3 + rng.Next(3);
        for (int i = 0; i < branches; i++)
        {
            float by = y + h * (0.45f + 0.5f * (float)rng.NextDouble());
            float dir = (i % 2 == 0 ? -1f : 1f);
            float len = 7f + (float)rng.NextDouble() * 8f;
            float ex = x + dir * len, ey = by + len * (0.5f + 0.4f * (float)rng.NextDouble());
            c.Line(x, by, ex, ey, DeadBark * 0.9f, 1.5f);
            c.Line(ex, ey, ex + dir * 3f, ey + 4f, DeadBark * 0.85f, 1f);
        }
    }

    static void Stump(Canvas c, System.Random rng)
    {
        float x = FootX + R(rng, -2f, 2f), y = FootY;
        float rx = 5f + (float)rng.NextDouble() * 2f, h = 4f + (float)rng.NextDouble() * 2f;
        Shadow(c, x + 2f, y, rx + 1f);
        c.Cylinder(x, y, rx, rx * 0.5f, h, Bark, new Color(0.78f, 0.62f, 0.40f));
    }

    static void Bush(Canvas c, System.Random rng, float size, bool berries)
    {
        float x = FootX + R(rng, -3f, 3f), y = FootY;
        float r = (8f + (float)rng.NextDouble() * 2f) * size;
        Shadow(c, x + 2f, y, r * 1.2f);
        var leaf = new Color(0.24f + R(rng, 0f, 0.06f), 0.46f + R(rng, 0f, 0.08f), 0.20f);
        int blobs = 3 + rng.Next(3);
        var bx = new float[blobs]; var by = new float[blobs]; var br = new float[blobs];
        for (int i = 0; i < blobs; i++)
        {
            bx[i] = x + R(rng, -r * 0.7f, r * 0.7f);
            by[i] = y + r * 0.7f + R(rng, -r * 0.2f, r * 0.3f);
            br[i] = r * (0.55f + 0.3f * (float)rng.NextDouble());
        }
        c.Crown(bx, by, br, x, y + r * 0.8f, r, leaf, rng, 0.2f);
        if (!berries) return;
        int n = 8 + rng.Next(8);
        var red = new Color(0.78f, 0.10f, 0.20f);
        for (int i = 0; i < n; i++)
        {
            float px = x + R(rng, -r, r), py = y + r * 0.8f + R(rng, -r * 0.5f, r * 0.6f);
            if (!c.IsSet(px, py)) continue;
            c.Dot(px, py, red);
            c.Dot(px - 1f, py + 1f, new Color(1f, 0.55f, 0.55f));
        }
    }

    // Bare twigs and a few brown leaves.
    static void DeadBush(Canvas c, System.Random rng)
    {
        float x = FootX + R(rng, -3f, 3f), y = FootY;
        Shadow(c, x + 2f, y, 6f);
        int twigs = 6 + rng.Next(4);
        for (int i = 0; i < twigs; i++)
        {
            float lean = -1f + 2f * i / (twigs - 1);
            float ex = x + lean * (7f + R(rng, 0f, 3f)), ey = y + 13f - Math.Abs(lean) * 5f + R(rng, -2f, 2f);
            c.Line(x + lean * 1.5f, y, ex, ey, DeadBark * R(rng, 0.75f, 0.95f), 1f);
            if (rng.Next(2) == 0) c.Blob(ex, ey, 1.6f, 1.2f, new Color(0.45f, 0.31f, 0.16f), 0.2f);
        }
    }

    static void Rocks(Canvas c, System.Random rng, float size)
    {
        int stones = size < 0.7f ? 1 + rng.Next(2) : 2 + rng.Next(2);
        float g = R(rng, -0.06f, 0.06f), warm = R(rng, 0f, 0.03f);
        var grey = new Color(0.56f + g + warm, 0.54f + g, 0.50f + g - warm);
        Shadow(c, FootX + 2f, FootY, 12f * size);
        // Back stones first (higher up), front ones last.
        var sx = new float[stones]; var sy = new float[stones];
        for (int i = 0; i < stones; i++) { sx[i] = FootX + R(rng, -9f, 9f) * size; sy[i] = FootY + R(rng, -3f, 4f) * size; }
        Array.Sort(sy, sx); Array.Reverse(sy); Array.Reverse(sx);
        for (int i = 0; i < stones; i++)
        {
            float rx = (5f + (float)rng.NextDouble() * 6f) * size, ry = rx * (0.6f + 0.3f * (float)rng.NextDouble());
            c.Boulder(sx[i], sy[i], rx, ry, grey * (0.9f + 0.15f * (float)rng.NextDouble()), rng);
        }
    }

    static void Herd(Canvas c, System.Random rng)
    {
        int n = 2 + rng.Next(2);
        var fur = new Color(0.55f, 0.38f, 0.22f);
        for (int i = 0; i < n; i++)
        {
            float x = FootX + R(rng, -12f, 12f), y = FootY + R(rng, -2f, 6f);
            bool left = rng.Next(2) == 0;
            float dir = left ? -1f : 1f;
            Shadow(c, x, y, 6f);
            c.Line(x - 3f, y, x - 3f, y + 5f, fur * 0.6f, 1f);   // legs
            c.Line(x + 3f, y, x + 3f, y + 5f, fur * 0.6f, 1f);
            c.Blob(x, y + 7f, 5.5f, 3f, fur, 0.25f);                // body
            c.Line(x + dir * 4f, y + 8f, x + dir * 6f, y + 12f, fur, 2f);   // neck
            c.Blob(x + dir * 7f, y + 12.5f, 2.2f, 1.6f, fur, 0.2f);         // head
            c.Dot(x - dir * 5.5f, y + 8f, new Color(0.95f, 0.92f, 0.85f));  // tail
        }
    }

    static void Clay(Canvas c, System.Random rng)
    {
        float x = FootX + R(rng, -2f, 2f), y = FootY;
        var clay = new Color(0.66f, 0.38f, 0.24f);
        c.Blob(x, y + 2f, 12f + R(rng, 0f, 3f), 4.5f, clay, 0.3f);
        for (int i = 0; i < 4; i++) c.Dot(x + R(rng, -8f, 8f), y + 3f + R(rng, -1f, 2f), clay * 1.25f);   // wet sheen
    }

    static void Wheat(Canvas c, System.Random rng)
    {
        var stalk = new Color(0.80f, 0.68f, 0.30f);
        var ear   = new Color(0.92f, 0.76f, 0.30f);
        int n = 18 + rng.Next(10);
        for (int i = 0; i < n; i++)
        {
            float x = FootX + R(rng, -14f, 14f), y = FootY + R(rng, -5f, 5f);
            float h = 9f + (float)rng.NextDouble() * 6f, lean = R(rng, -2f, 2f);
            c.Line(x, y, x + lean, y + h, stalk * (0.8f + 0.2f * (float)rng.NextDouble()), 1f);
            c.Line(x + lean, y + h, x + lean * 1.2f, y + h + 3f, ear, 1.5f);
        }
    }

    static void Pile(Canvas c, System.Random rng)
    {
        Shadow(c, FootX + 2f, FootY, 12f);
        var sack = new Color(0.74f, 0.64f, 0.46f);
        int logs = 1 + rng.Next(2);
        for (int i = 0; i < logs; i++)
        {
            float y = FootY + 2f + i * 3f;
            c.Line(FootX - 10f, y, FootX + 4f, y + 2f, Bark, 3f);
            c.Dot(FootX + 4.5f, y + 2f, new Color(0.78f, 0.62f, 0.40f));
        }
        int sacks = 2 + rng.Next(3);
        for (int i = 0; i < sacks; i++)
            c.Blob(FootX + R(rng, -6f, 9f), FootY + 4f + R(rng, 0f, 5f), 4f, 3.5f, sack * (0.9f + 0.15f * (float)rng.NextDouble()), 0.3f);
    }

    static void Grave(Canvas c, System.Random rng, bool stone)
    {
        var earth = new Color(0.42f, 0.30f, 0.20f);
        c.Blob(FootX, FootY + 1f, 10f, 4f, earth, 0.3f);
        if (!stone) return;
        var grey = new Color(0.68f, 0.68f, 0.70f);
        float x = FootX + R(rng, -1f, 1f), y = FootY + 4f;
        c.Rect(x - 3f, y, x + 3f, y + 10f, grey);
        c.Blob(x, y + 10f, 3f, 2f, grey, 0.2f);
        c.Rect(x + 2f, y, x + 3f, y + 10f, grey * 0.75f);   // shaded side
    }

    static void Body(Canvas c, System.Random rng)
    {
        Shadow(c, FootX + 1f, FootY, 9f);
        c.Blob(FootX, FootY + 2.5f, 10f, 2.8f, new Color(0.45f, 0.25f, 0.20f), 0.3f);
        c.Blob(FootX + 8f, FootY + 3f, 2.5f, 2.2f, new Color(0.62f, 0.50f, 0.42f), 0.2f);
    }

    static void Shadow(Canvas c, float x, float y, float rx)
    {
        c.Shadow(x, y, rx, rx * 0.45f);
    }

    static float R(System.Random rng, float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    // ── A small pixel canvas ────────────────────────────────────────────────

    /// Pixels with alpha blending and a few shapes; y grows upwards.
    public class Canvas
    {
        readonly int _w, _h;
        readonly Color[] _px;

        public Canvas(int w, int h) { _w = w; _h = h; _px = new Color[w * h]; }

        public bool IsSet(float x, float y)
        {
            int ix = (int)x, iy = (int)y;
            return ix >= 0 && iy >= 0 && ix < _w && iy < _h && _px[iy * _w + ix].a > 0.5f;
        }

        public void Put(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= _w || y >= _h) return;
            int i = y * _w + x;
            var d = _px[i];
            float a = c.a + d.a * (1f - c.a);
            if (a <= 0f) return;
            _px[i] = new Color((c.r * c.a + d.r * d.a * (1f - c.a)) / a,
                               (c.g * c.a + d.g * d.a * (1f - c.a)) / a,
                               (c.b * c.a + d.b * d.a * (1f - c.a)) / a, a);
        }

        public void Dot(float x, float y, Color c) { Put((int)x, (int)y, Opaque(c)); }

        public void Rect(float x0, float y0, float x1, float y1, Color c)
        {
            for (int y = (int)y0; y < (int)y1; y++)
            for (int x = (int)x0; x < (int)x1; x++)
                Put(x, y, Opaque(c));
        }

        public void Line(float x0, float y0, float x1, float y1, Color c, float width)
        {
            float len = Mathf.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0));
            int steps = Mathf.Max(1, (int)(len * 2f));
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                float x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t;
                for (float dx = -width / 2f + 0.5f; dx <= width / 2f; dx += 1f)
                    Put((int)(x + dx), (int)y, Opaque(c));
            }
        }

        /// A soft dark ellipse on the ground.
        public void Shadow(float cx, float cy, float rx, float ry)
        {
            for (int y = (int)(cy - ry); y <= (int)(cy + ry); y++)
            for (int x = (int)(cx - rx); x <= (int)(cx + rx); x++)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry, d = dx * dx + dy * dy;
                if (d <= 1f) Put(x, y, new Color(0f, 0f, 0f, 0.28f * (1f - d * 0.6f)));
            }
        }

        /// A trunk: a column lighter on the left, from y up `height` pixels.
        public void Trunk(float x, float y, float height, float width, Color bark)
        {
            for (int py = (int)y; py < (int)(y + height); py++)
            {
                float taper = width * (1f - 0.35f * (py - y) / Mathf.Max(1f, height));
                for (int px = (int)(x - taper / 2f); px < (int)(x + taper / 2f + 0.5f); px++)
                {
                    float u = (px + 0.5f - (x - taper / 2f)) / Mathf.Max(1f, taper);   // 0 left .. 1 right
                    Put(px, py, Opaque(bark * (1.15f - 0.4f * u)));
                }
            }
        }

        /// A shaded ellipse (light from the upper left).
        public void Blob(float cx, float cy, float rx, float ry, Color c, float shade)
        {
            for (int y = (int)(cy - ry - 1); y <= (int)(cy + ry + 1); y++)
            for (int x = (int)(cx - rx - 1); x <= (int)(cx + rx + 1); x++)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry, d = dx * dx + dy * dy;
                if (d > 1f) continue;
                float light = 1f + shade * (-dx * 0.6f + dy * 0.8f);
                if (d > 0.75f && (dx > 0f || dy < 0f)) light *= 0.82f;   // darker rim, lower right
                Put(x, y, Opaque(c * light));
            }
        }

        /// A leafy crown: the union of blobs, shaded as one ball around (cx, cy).
        public void Crown(float[] bx, float[] by, float[] br, float cx, float cy, float radius, Color leaf,
                          System.Random rng, float speckle)
        {
            int x0 = (int)(cx - radius * 2f), x1 = (int)(cx + radius * 2f);
            int y0 = (int)(cy - radius * 2f), y1 = (int)(cy + radius * 2f);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float depth = 0f;
                for (int i = 0; i < bx.Length; i++)
                {
                    float dx = (x + 0.5f - bx[i]) / br[i], dy = (y + 0.5f - by[i]) / (br[i] * 0.9f);
                    float d = 1f - (dx * dx + dy * dy);
                    if (d > depth) depth = d;
                }
                if (depth <= 0f) continue;
                float nx = (x + 0.5f - cx) / (radius * 1.3f), ny = (y + 0.5f - cy) / (radius * 1.2f);
                float light = 0.82f + 0.32f * Mathf.Clamp(-nx * 0.6f + ny * 0.8f, -1f, 1f) + 0.18f * depth;
                if (depth < 0.12f && (nx > 0f || ny < 0f)) light *= 0.78f;
                float r = (float)rng.NextDouble();
                if (r < speckle) light *= r < speckle * 0.5f ? 0.85f : 1.12f;   // leaves
                Put(x, y, Opaque(leaf * light));
            }
        }

        /// One tier of a fir: a triangle from `bottom` to `top`, `width` across at its base.
        public void Cone(float x, float bottom, float top, float width, Color c, System.Random rng)
        {
            for (int y = (int)bottom; y < (int)top; y++)
            {
                float t = (y - bottom) / Mathf.Max(1f, top - bottom);
                float half = width * (1f - t);
                for (int px = (int)(x - half); px <= (int)(x + half); px++)
                {
                    float u = (px + 0.5f - x) / Mathf.Max(1f, half);   // -1 left .. 1 right
                    float light = 1.1f - 0.3f * u;
                    if (t < 0.12f) light *= 0.8f;   // the tier's shadowed underside
                    if (rng.NextDouble() < 0.15) light *= 0.88f;
                    Put(px, y, Opaque(c * light));
                }
            }
        }

        /// A short cylinder seen from above at 30°: side band, then the top.
        public void Cylinder(float x, float y, float rx, float ry, float h, Color side, Color top)
        {
            for (int py = (int)y; py < (int)(y + h); py++)
                for (int px = (int)(x - rx); px <= (int)(x + rx); px++)
                {
                    float u = (px + 0.5f - x) / rx;
                    if (Math.Abs(u) > 1f) continue;
                    Put(px, py, Opaque(side * (1.1f - 0.35f * u)));
                }
            Blob(x, y, rx, ry, side * 0.9f, 0.2f);       // rounded bottom
            Blob(x, y + h, rx, ry, top, 0.15f);          // cut face
            Blob(x, y + h, rx * 0.45f, ry * 0.45f, top * 0.85f, 0f);   // rings
        }

        /// A boulder: a shaded lump with a flat-ish bottom and a crack or two.
        public void Boulder(float cx, float cy, float rx, float ry, Color c, System.Random rng)
        {
            float wob = (float)rng.NextDouble() * 6.28f;
            for (int y = (int)(cy - 2); y <= (int)(cy + ry * 2f); y++)
            for (int x = (int)(cx - rx - 1); x <= (int)(cx + rx + 1); x++)
            {
                float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - (cy + ry)) / ry;
                float edge = 1f + 0.12f * (float)Math.Sin(Math.Atan2(dy, dx) * 3 + wob);
                float d = dx * dx + dy * dy;
                if (d > edge || y < cy) continue;
                float light = 1f + 0.35f * (-dx * 0.6f + dy * 0.8f);
                if (d > edge * 0.8f && (dx > 0f || dy < 0f)) light *= 0.75f;
                Put(x, y, Opaque(c * light));
            }
            int cracks = rng.Next(3);
            for (int i = 0; i < cracks; i++)
            {
                float x0 = cx + (float)(rng.NextDouble() - 0.5) * rx, y0 = cy + ry * (0.6f + (float)rng.NextDouble());
                Line(x0, y0, x0 + 3f, y0 - 2f, c * 0.65f, 1f);
            }
        }

        static Color Opaque(Color c) { return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f); }

        public Color32[] ToColor32()
        {
            var o = new Color32[_px.Length];
            for (int i = 0; i < _px.Length; i++) o[i] = _px[i];
            return o;
        }
    }
}
