using System;
using UnityEngine;

/// <summary>
/// Placeholder art for the foes, painted in code with ObjectArt's canvas
/// (docs/ART_STYLE.md: 64 px per tile, light from the upper left, no
/// outlines, soft shadow to the right). 64 × 72 px with the foot at (32, 10).
/// People are about 32 px across, so an imp is small and a ghoul is large.
/// One picture for each entrance's foe, facing left; free of game state.
/// All eight are designs of our own.
/// </summary>
public static class FoeArt
{
    public const int Width = 64, Height = 72, FootX = 32, FootY = 10;

    static readonly Color Bark   = new Color(0.46f, 0.32f, 0.20f);
    static readonly Color Leaf   = new Color(0.44f, 0.52f, 0.20f);
    static readonly Color Amber  = new Color(0.95f, 0.74f, 0.30f);
    static readonly Color Shroud = new Color(0.62f, 0.62f, 0.56f);
    static readonly Color Bone   = new Color(0.86f, 0.82f, 0.70f);
    static readonly Color Pale   = new Color(0.88f, 0.85f, 0.80f);
    static readonly Color Gloom  = new Color(0.20f, 0.19f, 0.27f);
    static readonly Color Frost  = new Color(0.72f, 0.80f, 0.90f);
    static readonly Color Skin   = new Color(0.48f, 0.53f, 0.35f);
    static readonly Color Hide   = new Color(0.48f, 0.34f, 0.22f);
    static readonly Color Glow   = new Color(0.86f, 0.92f, 0.62f);
    static readonly Color Slime  = new Color(0.20f, 0.29f, 0.25f);
    static readonly Color Weed   = new Color(0.29f, 0.42f, 0.24f);
    static readonly Color Dead   = new Color(0.50f, 0.49f, 0.49f);
    static readonly Color Mud    = new Color(0.33f, 0.26f, 0.19f);
    static readonly Color Dark   = new Color(0.16f, 0.13f, 0.12f);

    /// Paint the foe of this entrance (row by row from the bottom left).
    public static Color32[] Paint(EntranceType type)
    {
        var c   = new ObjectArt.Canvas(Width, Height);
        var rng = new System.Random((int)type * 6101 + 17);
        switch (type)
        {
            case EntranceType.GiantTree:    Imp(c); break;
            case EntranceType.OldGraveyard: Restless(c); break;
            case EntranceType.TempleRuins:  Crawler(c); break;
            case EntranceType.AncientGate:  Shade(c, rng); break;
            case EntranceType.CaveMouth:    Goblin(c); break;
            case EntranceType.StoneCircle:  Wisps(c); break;
            case EntranceType.DryWell:      Creeper(c); break;
            default:                        Ghoul(c, rng); break;
        }
        return c.ToColor32();
    }

    // A bundle of twigs with a face: thin limbs, a leaf for a tuft, one arm up.
    static void Imp(ObjectArt.Canvas c)
    {
        c.Shadow(35, 10, 11f, 4f);
        c.Line(29, 20, 26, 10, Bark * 0.85f, 2f); c.Line(34, 20, 37, 10, Bark * 0.7f, 2f);
        c.Line(26, 10, 23, 9, Bark * 0.8f, 1f);   c.Line(37, 10, 34, 9, Bark * 0.7f, 1f);
        c.Blob(31, 23, 5f, 6.5f, Bark, 0.3f);
        c.Line(28, 26, 20, 33, Bark * 0.95f, 2f); c.Line(20, 33, 18, 38, Bark * 0.95f, 1f); c.Line(20, 33, 16, 35, Bark * 0.95f, 1f);
        c.Line(35, 25, 41, 18, Bark * 0.75f, 2f); c.Line(41, 18, 44, 17, Bark * 0.7f, 1f);
        c.Blob(30, 34, 7f, 6f, Bark * 1.12f, 0.3f);
        c.Line(25, 37, 20, 43, Bark, 1f); c.Line(34, 38, 41, 43, Bark * 0.8f, 1f);     // twig ears
        c.Blob(31, 42, 3f, 4.5f, Leaf, 0.25f); c.Blob(35, 41, 3.5f, 2f, Leaf * 0.85f, 0.2f);
        c.Rect(26, 34, 28, 36, Amber); c.Rect(31, 34, 33, 36, Amber);
        c.Line(26, 31, 32, 30, Dark, 1f);
    }

    // Bent under its shroud, one bony hand forward.
    static void Restless(ObjectArt.Canvas c)
    {
        c.Shadow(36, 10, 15f, 5f);
        for (int i = 0; i < 26; i++)                                   // the shroud, wider and torn below
        {
            float half = 10.5f - i * 0.17f, y = 10 + i;
            for (float x = 33 - half; x < 33 + half; x++)
            {
                if (i < 4 && ((int)x * 7 % 5) > i) continue;
                float fold = ((int)(x + i * 0.15f)) % 5 == 0 ? 0.84f : 1f;
                c.Dot(x, y, Shroud * (1.12f - 0.32f * (x - 33 + half) / (2 * half)) * fold);
            }
        }
        c.Blob(30, 37, 9.5f, 7f, Shroud * 1.05f, 0.25f);
        c.Blob(25, 43, 7.5f, 8f, Shroud * 1.1f, 0.25f);                // the hood, bent forward
        c.Blob(22.5f, 41.5f, 4.6f, 5.4f, Dark, 0f);
        c.Blob(22f, 42f, 3.4f, 4.2f, Bone, 0.25f);
        c.Rect(19, 42, 21, 44, Dark); c.Rect(23, 42, 25, 44, Dark); c.Rect(21, 38, 24, 39, Dark);
        c.Line(26, 32, 14, 29, Shroud * 0.95f, 4f); c.Line(14, 29, 9, 28, Bone, 2f);
        c.Line(9, 28, 6, 30, Bone, 1f); c.Line(9, 28, 5, 27, Bone, 1f); c.Line(9, 28, 7, 25, Bone, 1f);
    }

    // Long, low and white: rings of a body on many thin legs, its front lifted.
    static void Crawler(ObjectArt.Canvas c)
    {
        c.Shadow(34, 10, 25f, 5f);
        for (int i = 0; i < 7; i++)
        {
            float x = 55 - i * 5.6f, y = 17 + (i > 4 ? (i - 4) * 2.4f : 0f);
            c.Line(x + 1, y, x + 5, 17, Pale * 0.66f, 1f); c.Line(x + 5, 17, x + 6, 11, Pale * 0.62f, 1f);
            c.Line(x - 2, y - 2, x - 5, 14, Pale * 0.82f, 1f); c.Line(x - 5, 14, x - 5, 8, Pale * 0.8f, 1f);
        }
        for (int i = 0; i < 8; i++)
        {
            float x = 56 - i * 5.4f, y = 17 + (i > 4 ? (i - 4) * 2.8f : 0f), r = i == 0 ? 3.5f : 5.4f + (i == 4 || i == 5 ? 0.8f : 0f);
            c.Blob(x, y, r, r * 0.95f, Pale * (0.92f + 0.015f * i), 0.32f);
            c.Line(x + 3, y + 3, x + 3.5f, y - 3, Pale * 0.72f, 1f);
        }
        c.Blob(14, 28, 6.5f, 5.5f, Pale * 1.05f, 0.28f);
        c.Line(11, 32, 6, 39, Pale * 0.8f, 1f); c.Line(14, 33, 12, 41, Pale * 0.8f, 1f);   // feelers
        c.Line(9, 25, 5, 23, Bone * 0.7f, 2f); c.Line(9, 25, 6, 20, Bone * 0.6f, 1f);       // jaws; it has no eyes
    }

    // Upright darkness that thins out towards the ground.
    static void Shade(ObjectArt.Canvas c, System.Random rng)
    {
        for (int y = 8; y < 62; y++)
        {
            float t = (y - 8) / 54f;
            float half = t < 0.62f ? 5.5f + 5.5f * t : t < 0.76f ? 9f - (t - 0.62f) * 26f : 5.6f * (float)Math.Sqrt(Math.Max(0f, 1f - Math.Pow((t - 0.87f) / 0.13f, 2)));
            float sway = 1.6f * (float)Math.Sin(y * 0.19f);
            for (float x = 32 + sway - half; x < 32 + sway + half; x++)
            {
                if (rng.NextDouble() > 0.12 + t * 2.2) continue;          // it frays below
                float side = (x - 32 - sway + half) / Math.Max(1f, 2 * half);
                c.Dot(x, y, Gloom * (1.25f - 0.5f * side));
            }
        }
        for (int i = 0; i < 16; i++) c.Dot(24 + rng.Next(17), 8 + rng.Next(8), Gloom * 1.2f);
        c.Line(23, 44, 17, 30, Gloom * 1.15f, 3f); c.Line(17, 30, 15, 22, Gloom * 1.1f, 1f); c.Line(17, 30, 18, 22, Gloom * 1.1f, 1f);
        c.Line(41, 43, 45, 30, Gloom * 0.85f, 3f); c.Line(45, 30, 44, 22, Gloom * 0.85f, 1f);
        c.Rect(28, 55, 30, 57, Frost); c.Rect(33, 55, 35, 57, Frost * 0.92f);
    }

    // Small, bow-legged and big-eared, a sack over its shoulder.
    static void Goblin(ObjectArt.Canvas c)
    {
        c.Shadow(36, 10, 14f, 4.5f);
        c.Blob(43, 28, 9f, 10f, Hide * 1.15f, 0.3f); c.Rect(38, 36, 43, 38, Hide * 0.7f);         // the sack
        c.Line(28, 19, 25, 11, Skin * 0.95f, 3f); c.Line(35, 19, 38, 11, Skin * 0.75f, 3f);
        c.Line(25, 11, 21, 10, Skin * 0.9f, 2f);  c.Line(38, 11, 34, 10, Skin * 0.72f, 2f);
        c.Blob(31, 24, 7f, 7.5f, Skin, 0.3f);
        c.Rect(26, 17, 37, 21, Hide * 0.85f); c.Rect(29, 14, 34, 17, Hide * 0.75f);
        c.Line(26, 27, 20, 20, Skin * 1.0f, 3f); c.Line(35, 28, 39, 35, Skin * 0.8f, 3f);
        c.Line(20, 20, 17, 19, Skin, 1f);
        c.Blob(28, 37, 8f, 7f, Skin * 1.08f, 0.3f);
        for (int i = 0; i < 9; i++)                                                              // ears like sails
        {
            c.Line(21 - i, 37 + i * 0.7f, 21 - i, 42 + i * 0.25f, Skin * (1.05f - i * 0.02f), 1f);
            c.Line(35 + i, 37 + i * 0.7f, 35 + i, 42 + i * 0.25f, Skin * 0.8f, 1f);
        }
        c.Rect(23, 37, 26, 39, Amber); c.Rect(29, 37, 32, 39, Amber); c.Dot(24, 37, Dark); c.Dot(30, 37, Dark);
        c.Blob(26, 35, 2f, 1.8f, Skin * 0.85f, 0.2f);
        c.Line(23, 32, 31, 32, Dark, 1f); c.Dot(25, 32, Bone); c.Dot(28, 32, Bone);
    }

    // Three small lights over the grass: soft, not glaring.
    static void Wisps(ObjectArt.Canvas c)
    {
        float[] x = { 20, 40, 31 }, y = { 27, 34, 49 }, r = { 5.5f, 7f, 4.5f };
        for (int i = 0; i < 3; i++)
        {
            c.Blob(x[i], 11, r[i] * 1.1f, 2f, Glow * 0.72f, 0f);                                  // its light on the ground
            for (int k = 0; k < 9; k++) if (k % 2 == 0) c.Dot(x[i] + 2f * (float)Math.Sin(k * 1.1f + i), y[i] - r[i] - 1 - k, Glow * (0.9f - 0.04f * k));
            c.Blob(x[i], y[i], r[i], r[i] * 1.08f, Glow * 0.82f, 0.1f);
            c.Blob(x[i] - 0.5f, y[i] + 0.5f, r[i] * 0.68f, r[i] * 0.72f, Glow * 0.95f, 0.05f);
            c.Blob(x[i] - 1f, y[i] + 1f, r[i] * 0.34f, r[i] * 0.36f, new Color(0.98f, 0.98f, 0.88f), 0f);
        }
    }

    // Crouching, black and wet, hair of weed, fingers down to the ground.
    static void Creeper(ObjectArt.Canvas c)
    {
        c.Blob(33, 9, 18f, 3.4f, new Color(0.26f, 0.34f, 0.38f), 0.1f);                          // it stands in its own puddle
        c.Line(39, 20, 47, 25, Slime * 0.85f, 5f); c.Line(47, 25, 44, 11, Slime * 0.8f, 4f);
        c.Line(29, 18, 24, 11, Slime, 4f);
        c.Blob(35, 24, 11f, 9.5f, Slime * 1.12f, 0.38f);
        c.Line(29, 28, 17, 26, Slime * 1.15f, 4f); c.Line(17, 26, 13, 12, Slime * 1.15f, 3f);
        for (int i = -1; i <= 2; i++) c.Line(13, 12, 9 + i * 3, 7, Slime * 1.25f, 1f);
        c.Blob(25, 35, 7.5f, 7f, Slime * 1.2f, 0.35f);
        for (int i = 0; i < 8; i++)                                                              // weed
        {
            float x = 22 + i * 2f;
            c.Line(x, 41 - Math.Abs(i - 3) * 0.6f, x + (i - 2) * 0.8f, 25 + (i % 3) * 3, Weed * (1.15f - 0.05f * i), 1f);
        }
        c.Rect(19, 35, 22, 37, Glow); c.Rect(24, 35, 26, 37, Glow * 0.9f);
        c.Line(28, 30, 31, 34, Slime * 1.9f, 1f);                                                // a wet gleam
    }

    // Too big for a man, bent double, sickles for fingers, mud to the knees.
    static void Ghoul(ObjectArt.Canvas c, System.Random rng)
    {
        c.Shadow(37, 10, 22f, 6f);
        c.Line(41, 26, 44, 11, Dead * 0.72f, 8f); c.Line(29, 25, 26, 11, Dead * 0.9f, 8f);
        c.Rect(22, 9, 31, 15, Mud * 1.1f); c.Rect(40, 9, 49, 15, Mud * 0.85f);
        c.Blob(37, 34, 14.5f, 13f, Dead, 0.36f);
        c.Blob(33, 43, 11.5f, 7.5f, Dead * 1.06f, 0.3f);                                         // the hump
        for (int i = 0; i < 4; i++) c.Line(30 + i * 3, 36 - i, 34 + i * 3, 30 - i, Dead * 0.74f, 1f);   // ribs
        c.Line(45, 40, 53, 27, Dead * 0.76f, 6f); c.Line(53, 27, 52, 19, Dead * 0.72f, 4f);
        c.Line(26, 41, 14, 30, Dead * 1.05f, 6f); c.Line(14, 30, 12, 20, Dead * 1.02f, 5f);
        for (int i = 0; i < 3; i++)
        {
            c.Line(11 + i * 2, 19, 6 + i * 3, 13, Bone, 1f); c.Line(6 + i * 3, 13, 8 + i * 3, 10, Bone * 0.9f, 1f);
            c.Line(51 + i * 2, 18, 49 + i * 3, 12, Bone * 0.8f, 1f);
        }
        c.Blob(19, 43, 7f, 6.5f, Dead * 1.1f, 0.3f);
        c.Rect(14, 44, 16, 46, Amber); c.Rect(19, 44, 21, 46, Amber * 0.9f);
        c.Rect(13, 38, 21, 41, Dark); for (int i = 0; i < 4; i++) c.Dot(13 + i * 2, 40, Bone);
        for (int i = 0; i < 14; i++) c.Blob(28 + rng.Next(20), 24 + rng.Next(18), 1.6f, 1.1f, Mud * 1.1f, 0.1f);
    }
}
