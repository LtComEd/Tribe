using System;
using UnityEngine;

/// <summary>
/// Placeholder art for the dungeon entrances, painted in code with
/// ObjectArt's canvas (docs/ART_STYLE.md: 64 px per tile, light from the
/// upper left, no outlines, soft shadow to the right). An entrance is a
/// landmark about two tiles wide, so its picture is larger than an object's:
/// 128 × 128 px with the foot at (64, 24), the centre of its tile.
/// 4 variants of each kind; free of game state.
/// </summary>
public static class EntranceArt
{
    public const int Width = 128, Height = 128, FootX = 64, FootY = 24;
    public const int Variants = 4;
    /// Hash salt for choosing the variant (GroundLook.Variant).
    public const int SaltEntrance = 0x3E5A17C3;

    static readonly Color Bark    = new Color(0.40f, 0.27f, 0.16f);
    static readonly Color Leaf    = new Color(0.24f, 0.36f, 0.14f);
    static readonly Color Stone   = new Color(0.60f, 0.58f, 0.55f);
    static readonly Color Rock    = new Color(0.54f, 0.51f, 0.47f);
    static readonly Color Marble  = new Color(0.80f, 0.74f, 0.60f);
    static readonly Color Earth   = new Color(0.42f, 0.30f, 0.20f);
    static readonly Color Timber  = new Color(0.52f, 0.36f, 0.22f);
    static readonly Color Moss    = new Color(0.36f, 0.48f, 0.22f);
    static readonly Color Opening = new Color(0.18f, 0.14f, 0.12f);
    static readonly Color Puddle  = new Color(0.26f, 0.34f, 0.38f);

    /// Paint one picture (row by row from the bottom left).
    public static Color32[] Paint(EntranceType type, int variant)
    {
        var c   = new ObjectArt.Canvas(Width, Height);
        var rng = new System.Random((int)type * 7907 + variant * 3571 + 101);
        c.Shadow(FootX + 4, FootY, 50f, 17f);
        switch (type)
        {
            case EntranceType.GiantTree:   GiantTree(c, rng); break;
            case EntranceType.OldGraveyard: Graveyard(c, rng); break;
            case EntranceType.TempleRuins: Temple(c, rng); break;
            case EntranceType.AncientGate: Gate(c, rng); break;
            case EntranceType.CaveMouth:   Cave(c, rng); break;
            case EntranceType.StoneCircle: Circle(c, rng); break;
            case EntranceType.DryWell:     Well(c, rng); break;
            default:                       Crypt(c, rng); break;
        }
        return c.ToColor32();
    }

    static void GiantTree(ObjectArt.Canvas c, System.Random rng)
    {
        for (int i = -3; i <= 3; i++) c.Blob(64 + i * 11, 23 - Math.Abs(i), 11f, 5f, Bark * 0.9f, 0.3f);   // roots
        for (int i = 0; i < 9; i++) c.Trunk(64 + (i - 4) * 4.6f, 20, 62f + R(rng, -3f, 3f), 7f, Bark * (1.18f - 0.07f * i));
        Dark(c, 64 + R(rng, -3f, 3f), 35, 11f, 16f);
        int n = 7;
        var x = new float[n]; var y = new float[n]; var r = new float[n];
        for (int i = 0; i < n; i++)
        {
            double a = Math.PI * 2 * i / n + rng.NextDouble();
            x[i] = 64 + (float)Math.Cos(a) * 29f; y[i] = 93 + (float)Math.Sin(a) * 11f; r[i] = 19f + R(rng, -3f, 3f);
        }
        c.Crown(x, y, r, 64, 93, 34f, Leaf, rng, 0.14f);
    }

    static void Graveyard(ObjectArt.Canvas c, System.Random rng)
    {
        c.Blob(64, 26, 46f, 15f, Earth, 0.2f);
        int[] at = { 28, 46, 86, 103 };
        for (int i = 0; i < at.Length; i++) Slab(c, rng, at[i], i == 0 || i == 3 ? 32 : 39, 16f + R(rng, 0f, 9f));
        Dark(c, 66, 25, 19f, 8f);
        c.Rect(54, 17, 78, 19, Stone * 0.9f); c.Rect(57, 20, 75, 21, Stone * 0.55f);   // the first steps
        c.Trunk(101, 12, 24f, 4f, Timber * 0.8f); c.Line(94, 28, 108, 28 + rng.Next(3), Timber * 0.75f, 3f);   // a crooked cross
    }

    static void Slab(ObjectArt.Canvas c, System.Random rng, float x, float y, float h)
    {
        c.Rect(x - 6, y, x + 4, y + h, Stone * 1.05f); c.Rect(x + 4, y, x + 7, y + h, Stone * 0.78f);
        c.Blob(x, y + h, 6.5f, 4.5f, Stone * 1.05f, 0.25f);
        c.Line(x - 3, y + h - 4, x + R(rng, 0f, 3f), y + h - 10, Stone * 0.7f, 1f);
        c.Blob(x - 1, y + 1, 8f, 3f, Moss, 0.25f);
    }

    static void Column(ObjectArt.Canvas c, float x, float y, float h, float w, Color col)
    {
        c.Trunk(x, y, h, w, col);
        for (float v = y + 8; v < y + h - 3; v += 12) c.Rect(x - w * 0.4f, v, x + w * 0.4f, v + 1, col * 0.8f);   // courses
        c.Rect(x - w / 2 - 1, y, x + w / 2 + 1, y + 3, col * 0.95f);
    }

    static void Steps(ObjectArt.Canvas c, float x, float y, float w, float h)
    {
        c.Rect(x - w / 2, y, x + w / 2, y + h, Opening);
        for (int i = 0; i < 3; i++) c.Rect(x - w / 2 + i * 2, y + i * 5, x + w / 2 - i * 2, y + i * 5 + 2, Stone * (0.95f - 0.24f * i));
    }

    static void Temple(ObjectArt.Canvas c, System.Random rng)
    {
        c.Rect(14, 14, 114, 20, Marble * 0.85f); c.Rect(21, 20, 107, 27, Marble);
        Steps(c, 64, 27, 26, 34);
        Column(c, 30, 27, 56f + R(rng, -14f, 4f), 13, Marble * 1.02f);
        Column(c, 48, 27, 62, 13, Marble * 1.02f); Column(c, 82, 27, 62, 13, Marble * 0.94f);
        Column(c, 100, 27, 18f + R(rng, 0f, 16f), 13, Marble * 0.9f);      // broken
        c.Rect(38, 88, 74, 97, Marble * 1.06f); c.Rect(74, 88, 92, 97, Marble * 0.85f);
        c.Boulder(108, 13, 9f, 5f, Marble * 0.9f, rng); c.Blob(31, 28, 9f, 3f, Moss, 0.2f);
    }

    static void Gate(ObjectArt.Canvas c, System.Random rng)
    {
        c.Rect(46, 20, 82, 86, Opening);
        var glow = new Color(0.34f, 0.30f, 0.46f);                          // a dull, cold light: no neon
        for (int i = 0; i < 4; i++) c.Blob(64, 50, 15f - i * 3f, 26f - i * 5f, Color.Lerp(Opening, glow, 0.3f + 0.23f * i), 0f);
        Column(c, 37, 18, 72, 20, Rock * 1.1f); Column(c, 91, 18, 72, 20, Rock * 0.95f);
        c.Rect(25, 86, 66, 100, Rock * 1.15f); c.Rect(66, 86, 103, 100, Rock * 0.9f);
        c.Blob(64, 93, 5f, 5f, glow, 0.2f);
        for (int i = 0; i < 3; i++) { float x = 32 + R(rng, 0f, 64f); c.Line(x, 98, x + 4, 91, Rock * 0.65f, 1f); }
        c.Blob(36, 20, 14f, 4f, Moss, 0.25f); c.Blob(92, 20, 12f, 4f, Moss, 0.25f);
    }

    static void Cave(ObjectArt.Canvas c, System.Random rng)
    {
        c.Boulder(64, 16, 50f, 28f, Rock, rng);
        c.Boulder(38 + R(rng, -4f, 4f), 16, 25f, 29f, Rock * 1.06f, rng); c.Boulder(92 + R(rng, -4f, 4f), 15, 24f, 24f, Rock * 0.95f, rng);
        Dark(c, 64, 33, 20f, 21f);
        c.Blob(64, 15, 30f, 4f, Earth, 0.2f);
        for (int i = -1; i <= 1; i++)
            for (int k = 0; k < 9; k++) c.Rect(64 + i * 10 - (9 - k) / 3f, 52 - Math.Abs(i) * 4 - k, 65 + i * 10 + (9 - k) / 3f, 53 - Math.Abs(i) * 4 - k, Rock * 0.8f);
        c.Blob(38, 71, 13f, 4f, Moss, 0.25f);
    }

    static void Circle(ObjectArt.Canvas c, System.Random rng)
    {
        c.Blob(64, 34, 46f, 20f, Moss, 0.12f);
        int[] back = { 40, 64, 88 }, front = { 21, 107, 40, 90 };
        foreach (int x in back) Standing(c, rng, x, 46, 24f + R(rng, 0f, 10f));
        c.Blob(64, 33, 22f, 10f, Earth, 0.2f); Dark(c, 64, 33, 18f, 7.5f);
        for (int i = 0; i < front.Length; i++) Standing(c, rng, front[i], i < 2 ? 29 : 14, 20f + R(rng, 0f, 11f));
    }

    static void Standing(ObjectArt.Canvas c, System.Random rng, float x, float y, float h)
    {
        c.Shadow(x + 3, y, 9f, 4f);
        c.Trunk(x, y, h, 14f, Stone); c.Blob(x, y + h, 4.6f, 3f, Stone * 1.1f, 0.25f);
        c.Line(x - 3, y + h * 0.7f, x + 1, y + h * 0.5f, Stone * 0.7f, 1f); c.Blob(x - 1, y + 1, 8f, 2.5f, Moss, 0.2f);
    }

    static void Well(ObjectArt.Canvas c, System.Random rng)
    {
        c.Blob(64, 21, 24f, 8f, Stone * 0.8f, 0.2f);
        for (int row = 0; row < 5; row++)
            for (int i = 0; i < 6; i++)
            {
                float x = 40 + i * 8 + (row % 2) * 3, shade = 1.1f - 0.065f * i;
                if (rng.NextDouble() < 0.07) continue;                       // a stone fallen out
                c.Rect(x, 21 + row * 4, Math.Min(88, x + 7), 24 + row * 4, Stone * shade * (0.94f + 0.1f * (float)rng.NextDouble()));
            }
        c.Blob(64, 41, 24f, 9f, Stone * 1.12f, 0.15f); Dark(c, 64, 41, 18f, 6f);
        c.Trunk(43, 38, 40f, 5f, Timber); c.Trunk(86, 38, 34f, 5f, Timber * 0.85f);
        int sag = 4 + rng.Next(5);
        for (int k = 0; k < 9; k++) c.Line(36, 80 + k, 94, 80 + k - sag, new Color(0.55f, 0.38f, 0.22f) * (0.8f + 0.05f * k), 1f);
        c.Line(70, 74, 70, 46, new Color(0.75f, 0.68f, 0.50f), 1f);
        c.Boulder(101, 16, 6f, 4f, Stone * 0.9f, rng); c.Blob(44, 22, 9f, 3f, Moss, 0.25f);
    }

    static void Crypt(ObjectArt.Canvas c, System.Random rng)
    {
        c.Blob(64, 24, 54f, 15f, new Color(0.32f, 0.40f, 0.24f), 0.15f);
        c.Blob(28, 19 + rng.Next(3), 14f, 4f, Puddle, 0.1f); c.Blob(100, 15 + rng.Next(3), 16f, 4f, Puddle, 0.1f);
        int tilt = 6 + rng.Next(4);                                          // sinking on its left
        for (int x = 32; x < 98; x++)
        {
            int up = (x - 32) / tilt;
            for (int y = 20; y < 62; y++)
                c.Rect(x, y + up, x + 1, y + up + 1, Stone * ((y % 8 == 0 || (x + (y / 8 % 2) * 6) % 13 == 0 ? 0.8f : 1f) * (1.08f - 0.3f * (x - 32) / 66f)));
        }
        for (int k = 0; k < 20; k++)
            for (int x = 28 + k * 2; x < 102 - k * 2; x++) c.Rect(x, 62 + k + (x - 32) / tilt, x + 1, 63 + k + (x - 32) / tilt, Rock * (x < 65 ? 1.0f : 0.78f));
        Steps(c, 64, 21, 22, 35);
        c.Blob(43, 21, 14f, 5f, Moss, 0.25f); c.Blob(88, 24, 11f, 4f, Moss, 0.25f);
    }

    // The way down: dark, never pure black, a little lighter at the lower rim.
    static void Dark(ObjectArt.Canvas c, float x, float y, float rx, float ry)
    {
        c.Blob(x, y, rx, ry, Opening * 1.5f, 0f);
        c.Blob(x, y + 1, rx - 1.5f, ry - 1.5f, Opening, 0f);
    }

    static float R(System.Random rng, float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
}
