using System;
using UnityEngine;

/// <summary>
/// The settlers' pictures, painted in code with ObjectArt's canvas
/// (docs/ART_STYLE.md: 64 px per tile, light from the upper left, no
/// outlines, soft shadow to the right). 40 × 64 px with the foot at (20, 6),
/// looking right; mirrored for the other way. A grown man is 45 px tall.
///
/// Two genders × four ages (LifeStage) × four variants. A variant is one
/// person's look for life: skin, hair and the colour of the clothes stay, the
/// hair turns grey. Free of game state.
/// </summary>
public static class SettlerArt
{
    public const int Width = 40, Height = 64, FootX = 20, FootY = 6;

    //                                        brown and moss            fair and blue             red and rust              black and undyed wool
    static readonly Color[] Skin  = { C(0.86f, 0.66f, 0.50f), C(0.92f, 0.75f, 0.61f), C(0.93f, 0.74f, 0.60f), C(0.74f, 0.54f, 0.39f) };
    static readonly Color[] Hair  = { C(0.36f, 0.23f, 0.13f), C(0.82f, 0.66f, 0.36f), C(0.68f, 0.32f, 0.14f), C(0.17f, 0.14f, 0.14f) };
    static readonly Color[] Grey  = { C(0.66f, 0.62f, 0.57f), C(0.88f, 0.85f, 0.77f), C(0.80f, 0.72f, 0.64f), C(0.55f, 0.54f, 0.55f) };
    static readonly Color[] Cloth = { C(0.42f, 0.49f, 0.26f), C(0.34f, 0.44f, 0.60f), C(0.66f, 0.33f, 0.21f), C(0.68f, 0.60f, 0.47f) };
    static readonly Color[] Under = { C(0.45f, 0.34f, 0.23f), C(0.42f, 0.38f, 0.34f), C(0.36f, 0.29f, 0.24f), C(0.38f, 0.29f, 0.20f) };
    static readonly Color Linen   = C(0.87f, 0.82f, 0.71f);
    static readonly Color Leather = C(0.35f, 0.23f, 0.14f);
    static readonly Color Wood    = C(0.50f, 0.35f, 0.21f);
    static readonly Color Straw   = C(0.84f, 0.71f, 0.40f);
    static readonly Color Eye     = C(0.17f, 0.12f, 0.10f);

    /// How tall the figures are, in pixels above the foot.
    public static int TallOf(LifeStage stage)
    {
        return stage == LifeStage.SmallChild ? 25 : stage == LifeStage.Teenager ? 38 : stage == LifeStage.Adult ? 44 : 40;
    }

    /// Paint one picture (row by row from the bottom left), with or without its shadow on the ground.
    public static Color32[] Paint(Gender gender, LifeStage stage, int variant, bool shadow = true)
    {
        var c = new ObjectArt.Canvas(Width, Height);
        int v = variant & 3;
        bool man = gender == Gender.Male;
        switch (stage)
        {
            case LifeStage.SmallChild: if (shadow) c.Shadow(22, 6, 8f, 3f);  if (man) Boy(c, v);   else Girl(c, v);   break;
            case LifeStage.Teenager:   if (shadow) c.Shadow(23, 6, 10f, 4f); if (man) Lad(c, v);   else Lass(c, v);   break;
            case LifeStage.Adult:      if (shadow) c.Shadow(23, 6, 11f, 4f); if (man) Man(c, v);   else Woman(c, v);  break;
            default:                   if (shadow) c.Shadow(24, 6, 12f, 4f); if (man) OldMan(c, v); else OldWoman(c, v); break;
        }
        return c.ToColor32();
    }

    // ── Grown up ─────────────────────────────────────────────────────────────

    static void Man(ObjectArt.Canvas c, int v)
    {
        Arm(c, 26, 35, 28, 23, Cloth[v] * 0.72f, Skin[v] * 0.85f, 4f);
        Legs(c, 20, 21, 4, Under[v], true);
        Body(c, 20, 17, 8f, 20, 37, 6.5f, Cloth[v]);
        c.Rect(13, 24, 28, 26, Leather); c.Rect(21, 24, 23, 26, Straw * 0.9f);
        if (v == 1) c.Rect(19, 27, 22, 37, Linen * 0.95f);                          // an open collar, laced
        if (v == 3) Body(c, 20, 26, 7.6f, 20, 37, 6.6f, Leather * 1.35f);            // a leather jerkin
        Arm(c, 14, 35, 12, 23, Cloth[v] * 1.08f, Skin[v], 4f);
        Neck(c, 21, 36, v);
        Head(c, 21, 43, 5f, 5.6f, Skin[v]);
        var h = Hair[v];
        switch (v)
        {
            case 0: Crop(c, 21, 43, h); Beard(c, 21, 43, h, 3); break;
            case 1: Crop(c, 21, 43, h); c.Blob(16.5f, 41, 2.6f, 5f, h * 0.92f, 0.2f); break;   // to the shoulder
            case 2: Crop(c, 21, 43, h); Beard(c, 21, 43, h, 7); Cap(c, 20.5f, 47, Under[1]); break;
            default: Crop(c, 21, 43, h); c.Rect(22, 40, 26, 41, h); break;             // a moustache
        }
        Face(c, 21, 43);
    }

    static void Woman(ObjectArt.Canvas c, int v)
    {
        Arm(c, 25, 33, 27, 22, Cloth[v] * 0.72f, Skin[v] * 0.85f, 3f);
        Shoes(c, 20, 3);
        Body(c, 20, 8, 9.5f, 20, 24, 5.4f, Cloth[v]);
        Body(c, 20, 24, 5.4f, 20, 35, 5.6f, Cloth[v] * 1.06f);
        if (v == 0 || v == 2) Body(c, 21, 9, 5.5f, 21, 24, 3.6f, Linen);             // an apron
        c.Rect(15, 23, 26, 25, v == 1 ? Straw * 0.85f : Leather);
        if (v == 3) { Body(c, 20, 28, 7.4f, 20, 35, 5f, C(0.52f, 0.24f, 0.22f)); }    // a shawl
        Arm(c, 15, 33, 13, 22, Cloth[v] * 1.1f, Skin[v], 3f);
        Neck(c, 21, 34, v);
        var h = Hair[v];
        if (v == 2) { c.Blob(17.5f, 36, 4.4f, 8f, h * 0.92f, 0.25f); }               // loose, down the back
        Head(c, 21, 41, 4.7f, 5.3f, Skin[v]);
        switch (v)
        {
            case 0: Crop(c, 21, 41, h); Plait(c, 16, 40, 27, h); break;
            case 1: Scarf(c, 21, 41, Linen); c.Rect(20, 44, 25, 45, h); c.Rect(19, 42, 20, 44, h * 0.92f); break;
            case 2: Crop(c, 21, 41, h); c.Line(17, 44, 25, 45, Straw, 1f); break;     // a ribbon
            default: Crop(c, 21, 41, h); c.Blob(15.5f, 45, 3.3f, 3.1f, h * 1.15f, 0.3f); break;   // a bun
        }
        Face(c, 21, 41);
    }

    // ── Half grown: slimmer, longer limbs ────────────────────────────────────

    static void Lad(ObjectArt.Canvas c, int v)
    {
        Arm(c, 24, 30, 26, 19, Cloth[v] * 0.72f, Skin[v] * 0.85f, 3f);
        Legs(c, 20, 19, 3, Under[v], v != 0);
        Body(c, 20, 16, 5.8f, 20, 32, 4.8f, Cloth[v]);
        c.Rect(15, 21, 26, 22, Leather);
        if (v == 3) c.Line(16, 31, 24, 22, Leather * 1.3f, 2f);                       // a bag on a strap
        if (v == 3) c.Blob(25, 20, 3f, 3f, Leather * 1.5f, 0.3f);
        Arm(c, 15, 30, 13, 20, v == 0 ? Linen : Cloth[v] * 1.08f, Skin[v], 3f);
        Neck(c, 20, 31, v);
        Head(c, 21, 37.5f, 4.6f, 5.1f, Skin[v]);
        var h = Hair[v];
        Crop(c, 21, 37.5f, h);
        if (v == 0) { c.Line(20, 43, 23, 45, h, 1f); c.Line(18, 43, 17, 45, h, 1f); }  // it won't lie flat
        if (v == 1) StrawHat(c, 20.5f, 41);
        if (v == 2) c.Blob(24, 41, 2.6f, 2f, h * 1.1f, 0.2f);                         // a forelock
        Face(c, 21, 37.5f);
        if (v == 2) { c.Dot(23, 36, Skin[v] * 0.8f); c.Dot(25, 35, Skin[v] * 0.8f); }  // freckles
    }

    static void Lass(ObjectArt.Canvas c, int v)
    {
        Arm(c, 23, 29, 25, 19, Cloth[v] * 0.72f, Skin[v] * 0.85f, 3f);
        c.Rect(17, 8, 19, 13, Skin[v] * 0.95f); c.Rect(21, 8, 23, 13, Skin[v] * 0.8f);
        Shoes(c, 20, 2);
        Body(c, 20, 11, 7.2f, 20, 22, 4.4f, Cloth[v]);
        Body(c, 20, 22, 4.4f, 20, 31, 4.6f, v == 1 || v == 3 ? Linen : Cloth[v] * 1.06f);
        if (v == 1 || v == 3) { c.Rect(17, 22, 18, 31, Cloth[v]); c.Rect(22, 22, 23, 31, Cloth[v] * 0.85f); }   // a pinafore
        c.Rect(16, 21, 25, 22, Leather);
        Arm(c, 16, 29, 14, 19, v == 1 || v == 3 ? Linen : Cloth[v] * 1.1f, Skin[v], 3f);
        Neck(c, 20, 30, v);
        var h = Hair[v];
        if (v == 1) c.Blob(17.5f, 33, 3.8f, 6.5f, h * 0.92f, 0.25f);
        Head(c, 21, 36.5f, 4.5f, 5f, Skin[v]);
        Crop(c, 21, 36.5f, h);
        if (v == 0) { Plait(c, 16, 35, 26, h); c.Rect(15, 26, 18, 27, C(0.62f, 0.25f, 0.22f)); }
        if (v == 1) for (int i = 0; i < 5; i++) c.Rect(17 + i * 2, 40 + (i == 2 ? 1 : 0), 18 + i * 2, 41 + (i == 2 ? 1 : 0), i % 2 == 0 ? C(0.92f, 0.90f, 0.84f) : Leaf);   // a daisy chain
        if (v == 2) { c.Blob(15.5f, 38, 2.6f, 4.4f, h, 0.3f); c.Blob(15, 33, 2f, 3f, h * 0.9f, 0.3f); }          // a tail
        if (v == 3) { Plait(c, 16, 35, 27, h); Plait(c, 26, 34, 28, h * 1.1f); }
        Face(c, 21, 36.5f);
        if (v == 2) { c.Dot(23, 35, Skin[v] * 0.8f); c.Dot(25, 34, Skin[v] * 0.8f); }
    }

    static readonly Color Leaf = C(0.40f, 0.54f, 0.24f);

    // ── Small children: a large head on a smock, bare feet ───────────────────

    static void Boy(ObjectArt.Canvas c, int v)
    {
        SmallLegs(c, v);
        Body(c, 20, 10, 5.6f, 20, 20, 3.8f, v == 3 ? Linen : Cloth[v]);
        if (v == 0) { c.Line(25, 12, 30, 24, Wood * 1.1f, 1f); c.Line(24, 16, 29, 14, Wood * 1.1f, 1f); }   // a wooden sword
        if (v == 2) c.Blob(26.5f, 14, 2.4f, 2.4f, Wood * 1.3f, 0.35f);                         // a ball
        Arm(c, 23, 19, 25, 14, (v == 3 ? Linen : Cloth[v]) * 0.78f, Skin[v] * 0.9f, 2f);
        Arm(c, 17, 19, 15, 13, (v == 3 ? Linen : Cloth[v]) * 1.08f, Skin[v], 2f);
        Head(c, 20.5f, 25, 4.8f, 5f, Skin[v]);
        Crop(c, 20.5f, 25, Hair[v]);
        if (v == 0) c.Line(19, 30, 18, 32, Hair[v], 1f);
        if (v == 1) c.Blob(16, 24, 1.8f, 3f, Hair[v] * 0.95f, 0.2f);
        if (v == 3) Cap(c, 20, 28, Cloth[0]);
        Face(c, 20.5f, 25);
    }

    static void Girl(ObjectArt.Canvas c, int v)
    {
        SmallLegs(c, v);
        Body(c, 20, 9, 6.4f, 20, 20, 3.6f, Cloth[v]);
        if (v != 1) c.Rect(17, 16, 24, 17, Linen);
        if (v == 1) { c.Blob(26, 16, 1.8f, 1.8f, Linen, 0.2f); c.Rect(25, 11, 28, 15, C(0.62f, 0.25f, 0.22f)); }   // a rag doll
        Arm(c, 23, 19, 25, 14, Cloth[v] * 0.78f, Skin[v] * 0.9f, 2f);
        Arm(c, 17, 19, 15, 13, Cloth[v] * 1.1f, Skin[v], 2f);
        Head(c, 20.5f, 25, 4.8f, 5f, Skin[v]);
        var h = Hair[v];
        Crop(c, 20.5f, 25, h);
        if (v == 0) { c.Blob(14.8f, 24, 2f, 3f, h, 0.3f); c.Blob(26f, 24, 1.6f, 2.8f, h * 0.9f, 0.3f); }           // bunches
        if (v == 1) c.Blob(16, 22.5f, 2.4f, 4.4f, h * 0.95f, 0.2f);
        if (v == 2) { c.Blob(15.5f, 28.5f, 2.4f, 2.2f, h * 1.1f, 0.3f); c.Rect(16, 27, 18, 28, Straw); }
        if (v == 3) Scarf(c, 20.5f, 25, C(0.62f, 0.25f, 0.22f));
        Face(c, 20.5f, 25);
    }

    // ── Old: bent forward, grey, on a stick ──────────────────────────────────

    static void OldMan(ObjectArt.Canvas c, int v)
    {
        Stick(c, 31, 26, v);
        Arm(c, 25, 31, 31, 24, Cloth[v] * 0.72f, Skin[v] * 0.9f, 3f);
        Legs(c, 19, 17, 3, Under[v], true);
        Body(c, 19, v == 1 || v == 3 ? 10 : 15, 7.4f, 22, 34, 5.6f, Cloth[v] * 0.92f);
        c.Rect(13, 22, 27, 23, Leather);
        Arm(c, 17, 32, 14, 21, Cloth[v] * 1.02f, Skin[v], 3f);
        Neck(c, 23, 33, v);
        Head(c, 24, 38.5f, 4.8f, 5.3f, Skin[v] * 0.98f);
        var h = Grey[v];
        switch (v)
        {
            case 0: c.Blob(19.5f, 38, 2f, 3.4f, h, 0.2f); Beard(c, 24, 38.5f, h, 5); break;                        // bald
            case 1: Crop(c, 24, 38.5f, h); c.Blob(19.5f, 36, 2.6f, 5f, h * 0.94f, 0.2f); Beard(c, 24, 38.5f, h, 12); break;   // to the belt
            case 2: Crop(c, 24, 38.5f, h); Beard(c, 24, 38.5f, h, 6); Cap(c, 23.5f, 42.5f, Under[1]); break;
            default: c.Blob(19.5f, 38, 2f, 3.4f, h, 0.2f); c.Rect(25, 35, 29, 36, h); Hood(c, 23, 39, Cloth[v] * 0.8f); break;
        }
        Face(c, 24, 38.5f);
        c.Line(25, 41, 28, 41, h * 0.95f, 1f);                                        // brows
    }

    static void OldWoman(ObjectArt.Canvas c, int v)
    {
        Stick(c, 30, 24, v);
        Arm(c, 24, 28, 30, 22, Cloth[v] * 0.72f, Skin[v] * 0.9f, 3f);
        Shoes(c, 19, 3);
        Body(c, 19, 8, 9f, 20, 21, 5.6f, Cloth[v] * 0.92f);
        Body(c, 20, 21, 5.6f, 22, 31, 5f, Cloth[v] * 0.98f);
        if (v == 0) Body(c, 20, 9, 5f, 20, 21, 3.4f, Linen * 0.95f);
        var shawl = v == 0 ? C(0.52f, 0.26f, 0.23f) : v == 1 ? C(0.46f, 0.42f, 0.38f) : v == 2 ? C(0.40f, 0.42f, 0.30f) : C(0.36f, 0.33f, 0.42f);
        Body(c, 20, 22, 8f, 22, 32, 4.6f, shawl);
        for (int i = 0; i < 4; i++) c.Line(13 + i * 4, 21, 13 + i * 4, 19, shawl * (1.05f - 0.08f * i), 1f);       // its fringe
        Arm(c, 16, 26, 15, 18, Cloth[v] * 1.02f, Skin[v], 3f);
        Neck(c, 22, 31, v);
        Head(c, 23, 36, 4.6f, 5f, Skin[v] * 0.98f);
        var h = Grey[v];
        switch (v)
        {
            case 0: Crop(c, 23, 36, h); c.Blob(17.5f, 39.5f, 3f, 2.8f, h * 1.05f, 0.3f); break;
            case 1: Crop(c, 23, 36, h); Scarf(c, 23, 36, Linen * 0.95f); break;
            case 2: Crop(c, 23, 36, h); Plait(c, 18, 35, 23, h); break;
            default: Scarf(c, 23, 36, C(0.36f, 0.33f, 0.42f)); break;
        }
        Face(c, 23, 36);
    }

    // ── Parts ────────────────────────────────────────────────────────────────

    /// A piece of clothing: lighter on the left, folds down its length.
    static void Body(ObjectArt.Canvas c, float x0, float y0, float half0, float x1, float y1, float half1, Color col)
    {
        for (int y = (int)y0; y < (int)y1; y++)
        {
            float t = (y - y0) / Math.Max(1f, y1 - y0), x = x0 + (x1 - x0) * t, half = half0 + (half1 - half0) * t;
            for (int px = (int)(x - half); px < (int)(x + half + 0.5f); px++)
            {
                float u = (px + 0.5f - x + half) / Math.Max(1f, 2f * half);
                float light = 1.14f - 0.36f * u;
                if (y - y0 < 1f) light *= 0.8f;                                                                     // the hem
                else if (half > 5f && (int)(u * 7f) % 3 == 1 && t < 0.6f) light *= 0.91f;                            // folds
                c.Dot(px, y, col * light);
            }
        }
    }

    static void Legs(ObjectArt.Canvas c, float x, float hip, int wide, Color col, bool boots)
    {
        c.Rect(x + 1, 8, x + 1 + wide, hip, col * 0.78f);
        c.Rect(x - 1 - wide, 8, x - 1, hip, col * 1.05f);
        var shoe = boots ? Leather : Leather * 1.5f;
        int up = boots ? 11 : 8;
        c.Rect(x + 1, 6, x + 1 + wide, up, shoe * 0.8f); c.Rect(x + 1 + wide, 6, x + 2 + wide, 8, shoe * 0.75f);
        c.Rect(x - 1 - wide, 6, x - 1, up, shoe * 1.1f); c.Rect(x - 1, 6, x, 8, shoe);
    }

    static void Shoes(ObjectArt.Canvas c, float x, int wide)
    {
        c.Rect(x + 1, 6, x + 2 + wide, 8, Leather * 0.85f);
        c.Rect(x - 1 - wide, 6, x, 8, Leather * 1.1f);
    }

    static void SmallLegs(ObjectArt.Canvas c, int v)
    {
        c.Rect(21, 6, 23, 11, Skin[v] * 0.82f); c.Rect(23, 6, 24, 7, Skin[v] * 0.8f);
        c.Rect(17, 6, 19, 11, Skin[v]); c.Rect(19, 6, 20, 7, Skin[v] * 0.96f);
    }

    static void Arm(ObjectArt.Canvas c, float x0, float y0, float x1, float y1, Color sleeve, Color hand, float wide)
    {
        c.Line(x0, y0, x1, y1, sleeve, wide);
        c.Rect(x1 - 1, y1 - 2, x1 + 1.5f, y1 + 0.5f, hand);
    }

    static void Neck(ObjectArt.Canvas c, float x, float y, int v) { c.Rect(x - 2, y, x + 2, y + 4, Skin[v] * 0.82f); }

    static void Head(ObjectArt.Canvas c, float x, float y, float rx, float ry, Color skin) { c.Blob(x, y, rx, ry, skin, 0.16f); }

    /// Hair over the top and the back of the head.
    static void Crop(ObjectArt.Canvas c, float x, float y, Color h)
    {
        for (int py = (int)y - 3; py <= (int)y + 6; py++)
            for (int px = (int)x - 7; px <= (int)x + 6; px++)
            {
                float dx = (px + 0.5f - x + 0.4f) / 5.4f, dy = (py + 0.5f - y - 0.3f) / 6f;
                if (dx * dx + dy * dy > 1f) continue;
                if (px + 0.5f > x - 2.5f && py + 0.5f < y + 2.2f + (px + 0.5f < x ? 0.8f : 0f)) continue;           // the face stays free
                c.Dot(px, py, h * (1.08f - 0.22f * dx + 0.18f * dy) );
            }
    }

    static void Beard(ObjectArt.Canvas c, float x, float y, Color h, int length)
    {
        for (int i = 0; i < length + 2; i++)
        {
            float half = i < 3 ? 3.8f : 3.8f * (1f - (i - 2f) / (length + 1f));
            int py = (int)(y - 2.5f) - i;
            for (float px = x + 0.8f - half; px < x + 0.8f + half; px++) c.Dot(px, py, h * (1.06f - 0.03f * (px - x) - 0.015f * i));
        }
    }

    static void Face(ObjectArt.Canvas c, float x, float y)
    {
        c.Rect(x, y, x + 1, y + 1.5f, Eye); c.Rect(x + 3, y, x + 4, y + 1.5f, Eye);
    }

    static void Plait(ObjectArt.Canvas c, float x, float top, float bottom, Color h)
    {
        for (int py = (int)top; py >= (int)bottom; py--)
            c.Rect(x - 1.5f + (py / 2 % 2) * 0.6f, py, x + 1.5f, py + 1, h * (py / 2 % 2 == 0 ? 1.12f : 0.86f));
    }

    static void Scarf(ObjectArt.Canvas c, float x, float y, Color col)
    {
        for (int py = (int)y - 5; py <= (int)y + 6; py++)
            for (int px = (int)x - 7; px <= (int)x + 6; px++)
            {
                float dx = (px + 0.5f - x + 0.3f) / 5.8f, dy = (py + 0.5f - y) / 6.4f;
                if (dx * dx + dy * dy > 1f) continue;
                float fx = (px + 0.5f - x - 1.6f) / 3.6f, fy = (py + 0.5f - y + 0.2f) / 3.9f;
                if (fx * fx + fy * fy < 1f) continue;                                                              // the face
                c.Dot(px, py, col * (1.04f - 0.16f * dx + 0.14f * dy));
            }
        c.Rect(x - 1, y - 7, x + 3, y - 5, col * 0.86f);                                                            // the knot
    }

    static void Hood(ObjectArt.Canvas c, float x, float y, Color col)
    {
        Scarf(c, x + 0.6f, y, col);
        c.Line(x - 4, y + 4, x - 7, y + 2, col * 0.95f, 3f);
        c.Rect(x - 5, y - 8, x + 5, y - 6, col * 0.9f);
    }

    static void Cap(ObjectArt.Canvas c, float x, float y, Color col)
    {
        c.Blob(x, y + 1.5f, 5.4f, 3.2f, col * 1.1f, 0.3f);
        c.Rect(x - 5.5f, y - 1, x + 5.5f, y + 1, col * 0.85f);
    }

    static void StrawHat(ObjectArt.Canvas c, float x, float y)
    {
        c.Blob(x, y, 9f, 2.4f, Straw * 0.95f, 0.15f);
        c.Blob(x, y + 2.5f, 4.8f, 3.4f, Straw * 1.06f, 0.25f);
        c.Rect(x - 4.5f, y + 1, x + 4.5f, y + 2, Leather * 1.2f);
    }

    static void Stick(ObjectArt.Canvas c, float x, float top, int v)
    {
        c.Line(x, top, x + 1, 6, Wood * 0.9f, 1f);
        if (v % 2 == 0) c.Line(x - 2, top + 1, x + 1, top + 1, Wood, 1f);                                           // a crook
        else c.Dot(x, top + 1, Wood * 1.2f);
    }

    static Color C(float r, float g, float b) { return new Color(r, g, b); }
}
