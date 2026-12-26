using System;
using UnityEngine;

/// <summary>
/// Placeholder art for buildings, painted in code at 64 px per tile: a house
/// as walls and a hipped roof with a chimney over its footprint, a stockpile
/// as a low fence round a heap in 4 fill levels (or a bare yard), the camp
/// fire as a ring of stones with flames (or burnt-out logs), and a site under
/// construction as corner posts and a half-built frame. Fields (FarmPlot) are
/// flat and drawn with the ground, not here. Smoke is drawn apart, over the
/// chimney's top (<see cref="Picture.chimneyTop"/>), by ChimneySmoke.
///
/// A picture covers the footprint's diamond plus the height above it. Its
/// pivot is the footprint's bottom corner (tile-space point x, y of the
/// building's position), which is also where it sorts: everything standing
/// on its footprint is drawn behind it, so people indoors are hidden.
/// </summary>
public static class BuildingArt
{
    const int Px = 32;   // half a tile's width in pixels (64 px per tile)
    const int Pad = 2;

    /// Is this building flat (drawn on the ground layer, not standing)?
    public static bool IsFlat(BuildingType type) { return type == BuildingType.FarmPlot || type == BuildingType.Road; }

    /// A picture of a building: its pixels, size and pivot (0..1).
    public struct Picture
    {
        public Color32[] pixels;
        public int width, height;
        public Vector2 pivot;
        /// Where smoke rises from, in world units from the pivot; null without a chimney.
        public Vector2? chimneyTop;
    }

    /// Does this building have a chimney (houses and workshops, not stores or towers)?
    public static bool HasChimney(BuildingType t)
    {
        return !IsStockpile(t) && !IsFlat(t) && t != BuildingType.CampFire
            && t != BuildingType.GrainStore && t != BuildingType.WatchTower && t != BuildingType.Well;
    }

    /// Is it drawn by how full it is (BuildingLook.FillLevel)?
    public static bool ShowsFill(BuildingType t) { return IsStockpile(t); }

    /// `fill` 0 (empty) to 4 (full) for stockpiles; `lit` for the camp fire.
    public static Picture Paint(BuildingType type, int w, int h, bool built, Color main, int fill = BuildingLook.FillLevels, bool lit = true)
    {
        int wallPx = WallHeight(type), roofPx = RoofHeight(type, w, h);
        int width  = (w + h) * Px;
        int height = (w + h) * Px / 2 + wallPx + roofPx + Pad * 2 + 8;
        var c = new Paint2D(width, height, h * Px, Pad);
        var rng = new System.Random((int)type * 131 + w * 17 + h);

        Vector2? chimney = null;
        if (!built)                        Site(c, w, h, wallPx, main);
        else if (IsStockpile(type))        Stockpile(c, w, h, type, main, rng, fill);
        else if (type == BuildingType.CampFire) CampFire(c, rng, lit);
        else if (type == BuildingType.Well) c.Well(w * 0.5f, h * 0.5f, new Color(0.62f, 0.60f, 0.56f));
        else                               chimney = House(c, w, h, wallPx, roofPx, type, main, rng);

        var pivot = new Vector2((float)(h * Px) / width, (float)Pad / height);
        Vector2? top = null;
        if (chimney.HasValue)
            top = new Vector2((chimney.Value.x - pivot.x * width) / (2 * Px), (chimney.Value.y - pivot.y * height) / (2 * Px));
        return new Picture { pixels = c.ToColor32(), width = width, height = height, pivot = pivot, chimneyTop = top };
    }

    static bool IsStockpile(BuildingType t)
    {
        return t == BuildingType.Woodpile || t == BuildingType.FoodStockpile || t == BuildingType.MaterialStockpile
            || t == BuildingType.ToolStockpile || t == BuildingType.StoneYard;
    }

    static int WallHeight(BuildingType t)
    {
        switch (t)
        {
            case BuildingType.WatchTower: return 70;
            case BuildingType.GrainStore: return 30;
            case BuildingType.Hut:        return 22;
            default:                      return 24;
        }
    }

    static int RoofHeight(BuildingType t, int w, int h)
    {
        if (IsStockpile(t) || t == BuildingType.CampFire) return 24;
        // Steep enough that the peak stands above the back eaves from this angle.
        return 8 + Mathf.Min(w, h) * 26;
    }

    // ── Kinds ───────────────────────────────────────────────────────────────

    static readonly Color Timber = new Color(0.52f, 0.36f, 0.22f);
    static readonly Color Daub   = new Color(0.80f, 0.70f, 0.52f);
    static readonly Color Thatch = new Color(0.78f, 0.64f, 0.34f);

    // Returns the chimney's top in pixels, if it has one.
    static Vector2? House(Paint2D c, int w, int h, int wallPx, int roofPx, BuildingType type, Color main, System.Random rng)
    {
        // Walls: daub between timber, the left face lit, the right in shade.
        var wall = type == BuildingType.Forge || type == BuildingType.WatchTower ? new Color(0.60f, 0.58f, 0.55f) : Daub;
        c.Wall(0, 0, 0, h, 0, wallPx, wall * 1.05f, Timber);    // left face: along y
        c.Wall(0, 0, w, 0, 0, wallPx, wall * 0.78f, Timber * 0.8f);   // right face: along x
        // A door on the left face, a window on the right.
        c.Opening(0f, h * 0.5f - 0.18f, 0f, h * 0.5f + 0.18f, 0, (int)(wallPx * 0.75f), new Color(0.22f, 0.15f, 0.10f));
        if (w >= 2) c.Opening(w * 0.5f - 0.12f, 0f, w * 0.5f + 0.12f, 0f, wallPx / 2 - 3, wallPx / 2 + 5, new Color(0.18f, 0.14f, 0.12f));

        // Hipped roof with eaves: thatch for huts, the building's colour otherwise.
        var roof = type == BuildingType.Hut ? Thatch : Color.Lerp(main, Thatch, 0.25f);
        c.HipRoof(w, h, wallPx, roofPx, 0.18f, roof, rng, type == BuildingType.Hut);
        if (!HasChimney(type)) return null;
        // On the right slope, a little below the ridge, so it stands clear of the roof.
        float cu = w * 0.72f, cv = h * 0.45f;
        int up = wallPx + (int)(roofPx * 0.55f);
        return c.Chimney(cu, cv, up, new Color(0.50f, 0.44f, 0.40f));
    }

    // `fill` 0 (a bare yard) to 4 (full): more logs or sacks, piled higher.
    static void Stockpile(Paint2D c, int w, int h, BuildingType type, Color main, System.Random rng, int fill)
    {
        c.Floor(w, h, new Color(0.45f, 0.36f, 0.26f, 0.55f));
        // A heap of what it holds, then the fence's front posts and rails.
        float cu = w * 0.5f, cv = h * 0.5f;
        if (fill <= 0) { c.Fence(w, h, 12, Timber); return; }
        float share = (float)fill / BuildingLook.FillLevels;
        if (type == BuildingType.Woodpile)
        {
            // Stacks of logs, lying along tile y, in rows on top of each other:
            // the back stack first fills up, then the front one.
            int rowsTotal = 8, rowsShown = Mathf.Max(1, Mathf.RoundToInt(rowsTotal * share));
            for (int stack = 1; stack >= 0; stack--)
            for (int row = 0; row < 4; row++)
            {
                int index = (1 - stack) * 4 + row;
                if (index >= rowsShown) continue;
                for (int i = 0; i < 5 - row; i++)
                    c.Log(cu + (stack - 0.5f) * w * 0.38f + (i - (4 - row) * 0.5f) * 0.15f, cv, row * 5 + 3, h * 0.55f,
                          Timber * (0.9f + 0.15f * (float)rng.NextDouble()));
            }
        }
        else
        {
            // A heap: back sacks first, higher ones in the middle; fuller is
            // more sacks over more of the yard, piled higher.
            int n = Mathf.Max(3, Mathf.RoundToInt((14 + w * h * 3) * share));
            var us = new float[n]; var vs = new float[n];
            for (int i = 0; i < n; i++)
            {
                float spread = 0.35f + 0.3f * share;
                us[i] = cu + (float)(rng.NextDouble() - 0.5) * w * spread;
                vs[i] = cv + (float)(rng.NextDouble() - 0.5) * h * spread;
            }
            var depth = new float[n];
            for (int i = 0; i < n; i++) depth[i] = -(us[i] + vs[i]);
            System.Array.Sort(depth, us); 
            for (int i = 0; i < n; i++) vs[i] = -depth[i] - us[i];
            for (int i = 0; i < n; i++)
            {
                float mid = 1f - Mathf.Min(1f, (Math.Abs(us[i] - cu) / w + Math.Abs(vs[i] - cv) / h) * 2f);
                c.Sack(us[i], vs[i], 2 + (int)(mid * 12f * share), main * (0.8f + 0.3f * (float)rng.NextDouble()));
            }
        }
        c.Fence(w, h, 12, Timber);
    }

    static void CampFire(Paint2D c, System.Random rng, bool lit)
    {
        float u = 0.5f, v = 0.5f;
        var stone = new Color(0.55f, 0.53f, 0.50f);
        for (int i = 0; i < 9; i++)
        {
            double a = i * Math.PI * 2 / 9;
            c.Stone(u + (float)Math.Cos(a) * 0.32f, v + (float)Math.Sin(a) * 0.32f, stone * (0.85f + 0.2f * (float)rng.NextDouble()));
        }
        if (!lit)
        {
            // Burnt out: grey ash and charred ends.
            c.Ash(u, v);
            c.Log(u - 0.1f, v, 2, 0.4f, new Color(0.18f, 0.15f, 0.13f));
            c.Log(u + 0.1f, v, 3, 0.35f, new Color(0.22f, 0.18f, 0.15f));
            return;
        }
        c.Log(u - 0.1f, v, 2, 0.5f, Timber);
        c.Log(u + 0.1f, v, 4, 0.5f, Timber * 0.85f);
        c.Flame(u, v, 22);
    }

    static void Site(Paint2D c, int w, int h, int wallPx, Color main)
    {
        c.Floor(w, h, new Color(main.r, main.g, main.b, 0.35f));
        int frame = wallPx / 2;
        // Corner posts, and the half-built frame along the front.
        c.Post(0, 0, wallPx, Timber); c.Post(w, 0, wallPx, Timber * 0.85f);
        c.Post(0, h, wallPx, Timber); c.Post(w, h, wallPx, Timber * 0.7f);
        c.Rail(0, 0, 0, h, frame, Timber);
        c.Rail(0, 0, w, 0, frame, Timber * 0.85f);
        c.Rail(0, h, w, h, frame, Timber * 0.7f);
        c.Rail(w, 0, w, h, frame, Timber * 0.7f);
    }

    // ── Painting in footprint coordinates ───────────────────────────────────

    /// Pixels with alpha; positions given in tile space (u along x, v along
    /// y, from the footprint's bottom corner) and a height in pixels.
    class Paint2D
    {
        readonly int _w, _hgt, _ox, _oy;
        readonly Color[] _px;

        public Paint2D(int width, int height, int originX, int originY)
        {
            _w = width; _hgt = height; _ox = originX; _oy = originY; _px = new Color[width * height];
        }

        // Pixel position of a footprint point raised by `up` pixels.
        void At(float u, float v, float up, out float x, out float y)
        {
            x = _ox + (u - v) * Px;
            y = _oy + (u + v) * Px * 0.5f + up;
        }

        void Put(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= _w || y >= _hgt || c.a <= 0f) return;
            int i = y * _w + x;
            var d = _px[i];
            float a = c.a + d.a * (1f - c.a);
            _px[i] = new Color((c.r * c.a + d.r * d.a * (1f - c.a)) / a, (c.g * c.a + d.g * d.a * (1f - c.a)) / a,
                               (c.b * c.a + d.b * d.a * (1f - c.a)) / a, a);
        }

        static Color Solid(Color c) { return new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), c.a <= 0f ? 1f : Mathf.Clamp01(c.a)); }

        void Triangle(float x0, float y0, float x1, float y1, float x2, float y2, Color c)
        {
            int minX = (int)Math.Floor(Math.Min(x0, Math.Min(x1, x2))), maxX = (int)Math.Ceiling(Math.Max(x0, Math.Max(x1, x2)));
            int minY = (int)Math.Floor(Math.Min(y0, Math.Min(y1, y2))), maxY = (int)Math.Ceiling(Math.Max(y0, Math.Max(y1, y2)));
            float area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
            if (Math.Abs(area) < 1e-4f) return;
            for (int y = minY; y <= maxY; y++)
            for (int x = minX; x <= maxX; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float a = ((x1 - px) * (y2 - py) - (x2 - px) * (y1 - py)) / area;
                float b = ((x2 - px) * (y0 - py) - (x0 - px) * (y2 - py)) / area;
                float g = 1f - a - b;
                if (a >= -1e-4f && b >= -1e-4f && g >= -1e-4f) Put(x, y, c);
            }
        }

        void Quad(float[] xs, float[] ys, Color c)
        {
            Triangle(xs[0], ys[0], xs[1], ys[1], xs[2], ys[2], c);
            Triangle(xs[0], ys[0], xs[2], ys[2], xs[3], ys[3], c);
        }

        void Line(float x0, float y0, float x1, float y1, Color c, int width)
        {
            int steps = Mathf.Max(1, (int)(Math.Max(Math.Abs(x1 - x0), Math.Abs(y1 - y0)) * 2));
            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps, x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t;
                for (int k = 0; k < width; k++) Put((int)x + k - width / 2, (int)y, c);
            }
        }

        /// A wall from footprint point (u0, v0) to (u1, v1), from `bottom` to `top` pixels up.
        public void Wall(float u0, float v0, float u1, float v1, int bottom, int top, Color fill, Color beams)
        {
            float ax, ay, bx, by, cx, cy, dx, dy;
            At(u0, v0, bottom, out ax, out ay); At(u1, v1, bottom, out bx, out by);
            At(u1, v1, top, out cx, out cy);    At(u0, v0, top, out dx, out dy);
            Quad(new[] { ax, bx, cx, dx }, new[] { ay, by, cy, dy }, Solid(fill));
            // Timber frame: sill, plate and posts.
            Line(ax, ay, bx, by, Solid(beams), 2); Line(dx, dy, cx, cy, Solid(beams), 2);
            int posts = Mathf.Max(1, (int)Math.Round(Math.Max(Math.Abs(u1 - u0), Math.Abs(v1 - v0)) * 2));
            for (int i = 0; i <= posts; i++)
            {
                float t = (float)i / posts, px, py, qx, qy;
                At(u0 + (u1 - u0) * t, v0 + (v1 - v0) * t, bottom, out px, out py);
                At(u0 + (u1 - u0) * t, v0 + (v1 - v0) * t, top, out qx, out qy);
                Line(px, py, qx, qy, Solid(beams), 2);
            }
        }

        /// A dark opening (door, window) on a face between two points, from `bottom` to `top` pixels up.
        public void Opening(float u0, float v0, float u1, float v1, int bottom, int top, Color c)
        {
            float ax, ay, bx, by, cx, cy, dx, dy;
            At(u0, v0, bottom, out ax, out ay); At(u1, v1, bottom, out bx, out by);
            At(u1, v1, top, out cx, out cy);    At(u0, v0, top, out dx, out dy);
            Quad(new[] { ax, bx, cx, dx }, new[] { ay, by, cy, dy }, Solid(c));
        }

        /// A hipped roof over the footprint, its eaves `overhang` tiles out.
        public void HipRoof(int w, int h, int wallPx, int roofPx, float overhang, Color c, System.Random rng, bool thatch)
        {
            float o = overhang, top = wallPx + roofPx;
            // Eave corners: bottom, right, top, left (raised to the wall top, dropping a little at the eaves).
            float bx, by, rx, ry, tx, ty, lx, ly;
            At(-o, -o, wallPx - 3, out bx, out by);
            At(w + o, -o, wallPx - 3, out rx, out ry);
            At(w + o, h + o, wallPx - 3, out tx, out ty);
            At(-o, h + o, wallPx - 3, out lx, out ly);
            // Ridge along the longer side.
            float r0x, r0y, r1x, r1y;
            if (h >= w) { At(w * 0.5f, Math.Min(w * 0.5f, h * 0.5f), top, out r0x, out r0y); At(w * 0.5f, h - Math.Min(w * 0.5f, h * 0.5f), top, out r1x, out r1y); }
            else        { At(Math.Min(w * 0.5f, h * 0.5f), h * 0.5f, top, out r0x, out r0y); At(w - Math.Min(w * 0.5f, h * 0.5f), h * 0.5f, top, out r1x, out r1y); }

            // Back faces first, then the two front ones (left lit, right shaded).
            var back = Solid(c * 0.7f);
            if (h >= w)
            {
                Triangle(tx, ty, lx, ly, r1x, r1y, back);                              // back-left end
                Quad(new[] { rx, tx, r1x, r0x }, new[] { ry, ty, r1y, r0y }, Solid(c * 0.72f));   // right slope
                Triangle(bx, by, rx, ry, r0x, r0y, Solid(c * 0.85f));                  // front end
                Quad(new[] { lx, bx, r0x, r1x }, new[] { ly, by, r0y, r1y }, Solid(c * 1.08f));   // left slope
            }
            else
            {
                Triangle(rx, ry, tx, ty, r1x, r1y, back);
                Quad(new[] { tx, lx, r0x, r1x }, new[] { ty, ly, r0y, r1y }, Solid(c * 0.95f));
                Triangle(lx, ly, bx, by, r0x, r0y, Solid(c * 1.08f));
                Quad(new[] { bx, rx, r1x, r0x }, new[] { by, ry, r1y, r0y }, Solid(c * 0.78f));
            }
            Line(r0x, r0y, r1x, r1y, Solid(c * 0.6f), 2);   // ridge
            if (!thatch) return;
            // Thatch: short darker strokes across the slopes.
            for (int i = 0; i < 70 * (w + h); i++)
            {
                float x = bx + (float)(rng.NextDouble() * (rx - lx)) - (bx - lx), y = by + (float)(rng.NextDouble() * (top + (w + h) * Px * 0.5f));
                int ix = (int)x, iy = (int)y;
                if (ix < 0 || iy < 0 || ix >= _w || iy >= _hgt || _px[iy * _w + ix].a < 0.9f) continue;
                Put(ix, iy, new Color(0.45f, 0.35f, 0.15f, 0.35f));
                Put(ix, iy - 1, new Color(0.45f, 0.35f, 0.15f, 0.25f));
            }
        }

        /// A stone chimney standing on the roof; returns its top's centre in pixels.
        public Vector2 Chimney(float u, float v, int up, Color c)
        {
            float x, y; At(u, v, up, out x, out y);
            const int tall = 16;
            for (int py = 0; py < tall; py++)
            for (int px = -4; px <= 4; px++)
            {
                float light = px < 0 ? 1.08f : 0.78f;
                if ((py + (px < 0 ? 0 : 2)) % 5 == 0) light *= 0.85f;    // courses of stone
                Put((int)x + px, (int)y + py, Solid(c * light));
            }
            for (int px = -5; px <= 5; px++) Put((int)x + px, (int)y + tall, Solid(c * 0.9f));    // cap
            for (int px = -3; px <= 3; px++) Put((int)x + px, (int)y + tall + 1, Solid(new Color(0.12f, 0.10f, 0.09f)));   // the flue
            return new Vector2(x, y + tall + 1);
        }

        /// A low grey bed of ash.
        public void Ash(float u, float v)
        {
            float x, y; At(u, v, 0, out x, out y);
            for (int py = -3; py <= 3; py++)
            for (int px = -8; px <= 8; px++)
                if (px * px / 64f + py * py / 9f <= 1f)
                    Put((int)x + px, (int)y + py + 2, Solid(new Color(0.42f, 0.40f, 0.38f) * (0.9f + 0.05f * ((px + py) & 3))));
        }

        /// The footprint's diamond, filled.
        public void Floor(int w, int h, Color c)
        {
            float bx, by, rx, ry, tx, ty, lx, ly;
            At(0, 0, 0, out bx, out by); At(w, 0, 0, out rx, out ry); At(w, h, 0, out tx, out ty); At(0, h, 0, out lx, out ly);
            Quad(new[] { bx, rx, tx, lx }, new[] { by, ry, ty, ly }, c);
        }

        public void Post(float u, float v, int height, Color c)
        {
            float x0, y0; At(u, v, 0, out x0, out y0);
            for (int y = 0; y < height; y++) { Put((int)x0 - 1, (int)y0 + y, Solid(c * 1.1f)); Put((int)x0, (int)y0 + y, Solid(c * 0.85f)); }
        }

        public void Rail(float u0, float v0, float u1, float v1, int up, Color c)
        {
            float ax, ay, bx, by; At(u0, v0, up, out ax, out ay); At(u1, v1, up, out bx, out by);
            Line(ax, ay, bx, by, Solid(c), 2);
        }

        /// A low fence round the footprint: back sides first, then the front.
        public void Fence(int w, int h, int height, Color c)
        {
            Rail(w, 0, w, h, height - 3, c * 0.75f); Rail(0, h, w, h, height - 3, c * 0.75f);
            for (int i = 0; i <= w; i++) Post(i, h, height, c * 0.75f);
            for (int i = 0; i <= h; i++) Post(w, i, height, c * 0.75f);
            Rail(0, 0, 0, h, height - 3, c); Rail(0, 0, w, 0, height - 3, c * 0.9f);
            Rail(0, 0, 0, h, height - 8, c); Rail(0, 0, w, 0, height - 8, c * 0.9f);
            for (int i = 0; i <= h; i++) Post(0, i, height, c);
            for (int i = 0; i <= w; i++) Post(i, 0, height, c * 0.9f);
        }

        /// A log lying along tile y, its centre at (u, v), `up` pixels up.
        public void Log(float u, float v, int up, float length, Color c)
        {
            float ax, ay, bx, by; At(u, v - length * 0.5f, up, out ax, out ay); At(u, v + length * 0.5f, up, out bx, out by);
            for (int k = -2; k <= 2; k++)
                Line(ax, ay + k, bx, by + k, Solid(c * (1f + 0.07f * k)), 1);
            for (int py = -2; py <= 2; py++)          // cut end, facing the viewer
            for (int px = -2; px <= 2; px++)
                if (px * px + py * py <= 5) Put((int)ax + px, (int)ay + py, Solid(new Color(0.80f, 0.64f, 0.42f) * (px * px + py * py <= 1 ? 0.85f : 1f)));
        }

        public void Sack(float u, float v, int up, Color c)
        {
            float x, y; At(u, v, up, out x, out y);
            for (int py = -4; py <= 6; py++)
            for (int px = -6; px <= 6; px++)
            {
                float d = px * px / 36f + py * py / (py > 0 ? 36f : 16f);
                if (d > 1f) continue;
                float light = 1f + 0.3f * (-px * 0.6f + py * 0.8f) / 6f;
                if (d > 0.8f && (px > 0 || py < 0)) light *= 0.8f;
                Put((int)x + px, (int)y + py, Solid(c * light));
            }
        }

        public void Stone(float u, float v, Color c)
        {
            float x, y; At(u, v, 0, out x, out y);
            for (int py = 0; py <= 4; py++)
            for (int px = -3; px <= 3; px++)
            {
                float d = px * px / 9f + (py - 2) * (py - 2) / 5f;
                if (d <= 1f) Put((int)x + px, (int)y + py, Solid(c * (1.1f - 0.08f * px + 0.04f * py)));
            }
        }

        /// A well: a round stone shaft with dark water, two posts, a windlass
        /// beam with its rope and bucket, and a small pitched roof.
        public void Well(float u, float v, Color stone)
        {
            float cx, cy; At(u, v, 0, out cx, out cy);
            int x0 = (int)cx, y0 = (int)cy;
            const int rx = 15, ry = 7, height = 11;
            // The shaft's side, in courses of stone, lit from the left.
            for (int px = -rx; px <= rx; px++)
            {
                float e = (float)Math.Sqrt(Math.Max(0.0, 1.0 - px * px / (double)(rx * rx))) * ry;
                int bottom = y0 - (int)e;
                for (int y = bottom; y <= bottom + height; y++)
                {
                    int row = (y - bottom) / 3;
                    bool joint = (y - bottom) % 3 == 0 || (px + rx + (row % 2) * 3) % 6 == 0;
                    float shade = 1.08f - 0.32f * (px + rx) / (2f * rx);
                    Put(x0 + px, y, Solid((joint ? stone * 0.62f : stone) * shade));
                }
            }
            // The top: a light rim round the dark water.
            for (int py = -ry; py <= ry; py++)
            for (int px = -rx; px <= rx; px++)
            {
                float d = px * px / (float)(rx * rx) + py * py / (float)(ry * ry);
                if (d > 1f) continue;
                var col = d > 0.5f ? stone * (1.18f - 0.1f * px / rx) : Color.Lerp(new Color(0.10f, 0.17f, 0.24f), new Color(0.22f, 0.34f, 0.42f), Math.Max(0f, -py / (float)ry));
                Put(x0 + px, y0 + height + py, Solid(col));
            }
            // Posts, beam, rope and bucket.
            var wood = new Color(0.45f, 0.30f, 0.17f);
            int top = y0 + height + 22;
            for (int y = y0 + height; y <= top; y++)
            {
                Put(x0 - rx + 2, y, Solid(wood * 1.1f)); Put(x0 - rx + 3, y, Solid(wood * 0.85f));
                Put(x0 + rx - 3, y, Solid(wood * 0.9f)); Put(x0 + rx - 2, y, Solid(wood * 0.7f));
            }
            Line(x0 - rx + 1, top - 2, x0 + rx - 1, top - 2, Solid(wood), 2);
            Line(x0, top - 3, x0, y0 + height + 6, Solid(new Color(0.75f, 0.68f, 0.50f)), 1);
            for (int py = 0; py < 4; py++)
            for (int px = -2; px <= 2; px++)
                Put(x0 + px, y0 + height + 3 + py, Solid(wood * (px < 0 ? 1.05f : 0.8f)));
            // A small pitched roof over the windlass.
            var roof = new Color(0.55f, 0.38f, 0.22f);
            Triangle(x0 - rx - 3, top, x0 + rx + 3, top, x0, top + 9, Solid(roof));
            Line(x0 - rx - 3, top, x0, top + 9, Solid(roof * 1.2f), 1);
            Line(x0, top + 9, x0 + rx + 3, top, Solid(roof * 0.75f), 1);
        }

        public void Flame(float u, float v, int height)
        {
            float x, y; At(u, v, 2, out x, out y);
            for (int py = 0; py < height; py++)
            {
                float t = (float)py / height, half = 6f * (float)Math.Sin(Math.PI * Math.Min(1.0, t * 1.4 + 0.1)) * (1f - t * 0.6f);
                for (int px = (int)-half; px <= (int)half; px++)
                {
                    float k = Math.Abs(px) / Math.Max(1f, half);
                    var col = Color.Lerp(new Color(1f, 0.92f, 0.45f), new Color(0.95f, 0.35f, 0.08f), Math.Max(k, t));
                    Put((int)x + px, (int)y + py, Solid(col));
                }
            }
        }

        public Color32[] ToColor32()
        {
            var o = new Color32[_px.Length];
            for (int i = 0; i < _px.Length; i++) o[i] = _px[i];
            return o;
        }
    }
}
