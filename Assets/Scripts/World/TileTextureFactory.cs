using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Generates placeholder fog tiles and character sprites at runtime.
/// (Ground tiles for the isometric map come from GroundTiles.)
/// Attach to any GameObject. Call GenerateAll() once before WorldRenderer uses tiles.
///
/// This lets the game boot and run visually without any imported art.
/// Swap textures for real sprites at any time — nothing else changes.
/// </summary>
[CreateAssetMenu(fileName = "TilePalette", menuName = "TribeGame/Tile Palette")]
public class TilePalette : ScriptableObject
{
    // Filled at runtime by TileTextureFactory, OR assigned in Inspector with real sprites
    [Header("Overlay Tiles")]
    public Tile fogUnexplored;
    public Tile fogRemembered;

    [Header("Character Sprites (auto-filled if null)")]
    public Sprite spriteAdult;
    public Sprite spriteChild;
    public Sprite spriteElder;
}

/// <summary>
/// Generates all tile and sprite assets procedurally.
/// Call GenerateAll() during bootstrap before world generation starts.
/// </summary>
public static class TileTextureFactory
{
    const int TILE_SIZE = 16; // pixels per tile texture

    // ── Public API ────────────────────────────────────────────────────────────

    // Keep an assigned asset, otherwise generate one. Compared with != null on
    // purpose: the null-coalescing operator skips Unity's missing-object check.
    static T OrMake<T>(T existing, System.Func<T> make) where T : Object
    {
        return existing != null ? existing : make();
    }

    public static void GenerateAll(TilePalette palette)
    {
        if (palette == null) { Debug.LogError("[TileFactory] Palette is null"); return; }

        // Fog overlays
        palette.fogUnexplored    = OrMake(palette.fogUnexplored,    () => MakeTile(new Color(0f, 0f, 0f, 1f)));
        palette.fogRemembered    = OrMake(palette.fogRemembered,    () => MakeTile(new Color(0f, 0f, 0f, 0.55f)));

        // Character sprites
        palette.spriteAdult  = OrMake(palette.spriteAdult,  () => MakeCharacterSprite(new Color(0.9f, 0.75f, 0.55f)));
        palette.spriteChild  = OrMake(palette.spriteChild,  () => MakeCharacterSprite(new Color(0.8f, 0.65f, 0.45f), 0.7f));
        palette.spriteElder  = OrMake(palette.spriteElder,  () => MakeCharacterSprite(new Color(0.75f, 0.72f, 0.70f)));

        Debug.Log("[TileFactory] Placeholder tiles generated.");
    }

    // ── Tile Builders ─────────────────────────────────────────────────────────

    static Tile MakeTile(Color color)
    {
        var tile = ScriptableObject.CreateInstance<Tile>();
        tile.sprite = SpriteFromTexture(SolidTexture(color));
        tile.colliderType = Tile.ColliderType.None;
        return tile;
    }

    // ── Character Sprite ──────────────────────────────────────────────────────

    /// Simple silhouette: circle head + rectangle body
    static Sprite MakeCharacterSprite(Color skinColor, float scale = 1f)
    {
        int size = 16;
        var tex  = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };

        var pixels = new Color[size * size];
        // transparent background
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.clear;

        Color bodyColor  = new Color(skinColor.r * 0.6f, skinColor.g * 0.5f, skinColor.b * 0.4f);
        Color shirtColor = new Color(0.3f, 0.45f, 0.7f);

        // Head: rows 10-14, cols 5-10
        for (int y = 10; y <= 14; y++)
        for (int x = 5;  x <= 10; x++)
            pixels[y * size + x] = skinColor;

        // Body/shirt: rows 4-9, cols 4-11
        for (int y = 4; y <= 9; y++)
        for (int x = 4; x <= 11; x++)
            pixels[y * size + x] = shirtColor;

        // Legs: rows 0-3
        for (int y = 0; y <= 3; y++)
        {
            pixels[y * size + 5]  = bodyColor;
            pixels[y * size + 6]  = bodyColor;
            pixels[y * size + 9]  = bodyColor;
            pixels[y * size + 10] = bodyColor;
        }

        tex.SetPixels(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f), size / scale);
    }

    // ── Texture Helpers ───────────────────────────────────────────────────────

    static Texture2D SolidTexture(Color color)
    {
        var tex = new Texture2D(TILE_SIZE, TILE_SIZE, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode   = TextureWrapMode.Clamp
        };

        var pixels = new Color[TILE_SIZE * TILE_SIZE];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    static Sprite SpriteFromTexture(Texture2D tex)
    {
        return Sprite.Create(tex,
            new Rect(0, 0, tex.width, tex.height),
            new Vector2(0.5f, 0.5f),
            tex.width); // PPU = tile size → 1 tile = 1 Unity unit
    }
}
