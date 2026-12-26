using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws the dungeon entrances as standing objects, in the same sorting order
/// as trees, buildings and people. View only (see EntranceArt, DungeonPlacer).
/// </summary>
public class DungeonEntranceViews
{
    readonly List<GameObject> _views = new List<GameObject>();

    /// Show these entrances instead of the ones before; `sortingOrder` is WorldRenderer.objectSortingOrder.
    public void Show(IList<DungeonEntrance> entrances, int sortingOrder)
    {
        Clear();
        foreach (var e in entrances)
        {
            int variant = GroundLook.Variant(e.position.x, e.position.y, EntranceArt.SaltEntrance) % EntranceArt.Variants;
            var tex = new Texture2D(EntranceArt.Width, EntranceArt.Height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode   = TextureWrapMode.Clamp
            };
            tex.SetPixels32(EntranceArt.Paint(e.type, variant));
            tex.Apply();

            var go = new GameObject("Dungeon entrance: " + e.config.displayName);
            go.transform.position = IsoView.TileCentre(e.position.x, e.position.y);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = Sprite.Create(tex, new Rect(0, 0, EntranceArt.Width, EntranceArt.Height),
                                     new Vector2((float)EntranceArt.FootX / EntranceArt.Width, (float)EntranceArt.FootY / EntranceArt.Height),
                                     GroundTiles.Width, 0, SpriteMeshType.FullRect);
            r.spriteSortPoint = SpriteSortPoint.Pivot;
            r.sortingOrder    = sortingOrder;
            _views.Add(go);
        }
    }

    public void Clear()
    {
        foreach (var go in _views)
        {
            if (go == null) continue;
            var sprite = go.GetComponent<SpriteRenderer>().sprite;
            Object.Destroy(sprite.texture);
            Object.Destroy(sprite);
            Object.Destroy(go);
        }
        _views.Clear();
    }
}
