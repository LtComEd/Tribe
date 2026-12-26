using System;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>One tile to draw in a ground layer, with its colour.</summary>
public struct GroundPiece
{
    public Tile  tile;
    public Color color;
}

/// <summary>
/// Works out what each drawn ground cell shows on the dual grid (see
/// <see cref="GroundTransitions"/>): the lowest terrain among its 4 corner
/// tiles in full, then each higher one cut to its corners with a soft edge.
/// Each piece is tinted with the average tint of the corners of its terrain,
/// so colours flow across cells. Keeps every tile's tint so a changed tile
/// only recomputes its own.
/// </summary>
public class GroundComposer
{
    readonly GroundTiles        _ground;
    readonly TransitionTiles    _edges;
    readonly GroundLookSettings _look;

    Func<int, int, TileData> _tileAt;
    int        _width, _height;
    TileTint[] _tints;   // per game tile
    TileType[] _types;   // per game tile

    readonly GroundLayer[] _layers  = new GroundLayer[GroundTransitions.MaxLayers];
    readonly GridPos[]     _corners = new GridPos[4];

    public GroundComposer(GroundTiles ground, TransitionTiles edges, GroundLookSettings look)
    {
        _ground = ground; _edges = edges; _look = look;
    }

    /// Drawn cells run from 0 to width and 0 to height (one more than tiles each way).
    public int CellsWide { get { return _width + 1; } }
    public int CellsHigh { get { return _height + 1; } }

    /// Read every tile of a new world.
    public void Load(int width, int height, Func<int, int, TileData> tileAt)
    {
        _width = width; _height = height; _tileAt = tileAt;
        _tints = new TileTint[width * height];
        _types = new TileType[width * height];
        for (int x = 0; x < width; x++)
        for (int y = 0; y < height; y++)
            Refresh(x, y);
    }

    /// Re-read one tile (its terrain or climate changed).
    public void Refresh(int x, int y)
    {
        if (x < 0 || y < 0 || x >= _width || y >= _height) return;
        var td = _tileAt(x, y);
        int k = y * _width + x;
        _types[k] = td != null ? td.type : TileType.Grass;
        _tints[k] = td != null ? GroundLook.Tint(td, _look) : new TileTint(1f, 1f, 1f);
    }

    /// The pieces drawn cell (i, j) shows, lowest first. Fills `pieces`
    /// (at least MaxLayers long) and returns how many (1 to 4).
    public int Compose(int i, int j, GroundPiece[] pieces)
    {
        for (int bit = 0; bit < 4; bit++)
            _corners[bit] = GroundTransitions.Corner(i, j, bit, _width, _height);
        var c0 = TypeAt(_corners[0]); var c1 = TypeAt(_corners[1]);
        var c2 = TypeAt(_corners[2]); var c3 = TypeAt(_corners[3]);

        int n = GroundTransitions.Layers(c0, c1, c2, c3, _layers);
        var baseType = _layers[0].type;
        bool overWater = GroundTransitions.IsWater(baseType);

        for (int k = 0; k < n; k++)
        {
            var layer = _layers[k];
            Tile tile;
            if (k == 0)
                tile = _ground.Get(layer.type, GroundLook.Variant(i, j, GroundLook.SaltGround + (int)layer.type));
            else
                tile = _edges.Get(layer.type, layer.mask, GroundTransitions.EdgeVariant(i, j, layer.type),
                                  overWater && !GroundTransitions.IsWater(layer.type));
            pieces[k].tile  = tile;
            pieces[k].color = AverageTint(layer.type);
        }
        return n;
    }

    TileType TypeAt(GridPos p) { return _types[p.y * _width + p.x]; }

    // The average tint of the corner tiles of this terrain.
    Color AverageTint(TileType type)
    {
        float r = 0f, g = 0f, b = 0f; int n = 0;
        for (int bit = 0; bit < 4; bit++)
        {
            var p = _corners[bit];
            int k = p.y * _width + p.x;
            if (_types[k] != type) continue;
            r += _tints[k].r; g += _tints[k].g; b += _tints[k].b; n++;
        }
        if (n == 0) return Color.white;
        return new Color(r / n, g / n, b / n, 1f);
    }
}
