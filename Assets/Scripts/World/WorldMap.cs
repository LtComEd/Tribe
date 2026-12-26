using UnityEngine;

/// <summary>
/// Unity-facing access to the Core WorldGrid. Holds no data of its own.
/// Renderers use GetTile; anything else should use <see cref="Grid"/>.
/// </summary>
[DefaultExecutionOrder(-90)]
public class WorldMap : MonoBehaviour
{
    public static WorldMap Instance { get; private set; }

    public const int WIDTH  = GameRoot.WorldWidth;
    public const int HEIGHT = GameRoot.WorldHeight;

    public WorldGrid Grid { get { return GameRoot.Context.Grid; } }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public TileData GetTile(int x, int y)        { return Grid.GetTile(x, y); }
    public TileData GetTile(Vector2Int pos)      { return Grid.GetTile(pos.x, pos.y); }
}
