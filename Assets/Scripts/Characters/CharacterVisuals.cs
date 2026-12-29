using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How a character looks: the picture for gender, age and person
/// (CharacterLook, SettlerArt), a tint for hunger and exhaustion, facing,
/// death fade. Listens to Core Character events; no game rules here.
///
/// Look-and-feel values are Inspector fields (not JSON) because they are
/// presentation, not simulation rules.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class CharacterVisuals : MonoBehaviour
{
    [Tooltip("The standing objects' order (WorldRenderer.objectSortingOrder): people, trees and buildings sort together by how far up the screen they stand.")]
    public int sortingOrder = 5;

    [Header("Tints over the picture")]
    public Color starvingTint  = new Color(1f, 0.50f, 0.45f);
    public Color exhaustedTint = new Color(0.62f, 0.66f, 1f);

    [Header("Death")]
    public float deathFadeSeconds = 1.5f;

    // A little one on someone's back: beside the carrier's shoulder, drawn behind them.
    const float CarriedAside = 0.13f, CarriedUp = 0.24f;

    private SpriteRenderer _sprite;
    private Character _character;
    private LifeStage _stage;
    private bool      _carried, _shown, _lying;

    public void Bind(Character character)
    {
        _character = character;
        _sprite    = GetComponent<SpriteRenderer>();

        _sprite.sortingLayerName = "Default";
        _sprite.sortingOrder     = sortingOrder;
        _sprite.spriteSortPoint  = SpriteSortPoint.Pivot;   // the feet
        transform.localScale     = Vector3.one;             // the pictures have the map's pixel size

        character.NeedsChanged       += Refresh;
        character.Body.FacingChanged += OnFacingChanged;
        _sprite.flipX = character.Body.FacingLeft;     // a loaded game
        Refresh();
    }

    /// Height of the figure in world units.
    public float Height { get { return (float)SettlerArt.TallOf(_stage) / GroundTiles.Width; } }

    /// Half the size of the area that counts as the person when clicked.
    public float HalfSize { get { return Mathf.Max(0.2f, Height * 0.45f); } }

    /// Where the middle of the figure is, above the feet (world units).
    public float CentreHeight { get { return Height * 0.5f; } }

    /// Where the picture stands relative to the person's place: not at it only while carried.
    public Vector3 Offset
    {
        get
        {
            if (_character == null || _character.Sheet.carriedById < 0) return Vector3.zero;
            var carrier = GameRoot.Context.Tribe.FindMember(_character.Sheet.carriedById);
            if (carrier == null) return Vector3.zero;
            _sprite.flipX = carrier.Body.FacingLeft;
            return new Vector3(carrier.Body.FacingLeft ? CarriedAside : -CarriedAside, CarriedUp, 0f);
        }
    }

    /// Struck down in a fight: lies on the ground.
    public void SetLying(bool lying)
    {
        if (lying == _lying) return;
        _lying = lying;
        transform.rotation = Quaternion.Euler(0f, 0f, lying ? 90f : 0f);
    }

    // Once an hour: another age, put down or picked up, hungry or tired.
    void Refresh()
    {
        var sheet = _character.Sheet;
        if (!sheet.isAlive) return;

        var  stage   = CharacterLook.StageOf(sheet.AgeGroup);
        bool carried = sheet.carriedById >= 0;
        if (!_shown || stage != _stage || carried != _carried)
        {
            _shown = true; _stage = stage; _carried = carried;
            _sprite.sprite = SettlerPictures.Of(sheet.gender, stage, CharacterLook.VariantOf(sheet.id), !carried);
            var col = GetComponent<CircleCollider2D>();
            if (col != null)
            {
                col.radius = HalfSize;
                col.offset = new Vector2(0f, CentreHeight);
            }
        }
        _sprite.color = sheet.IsStarving ? starvingTint : sheet.IsExhausted ? exhaustedTint : Color.white;
    }

    void OnDestroy()
    {
        if (_character == null) return;
        _character.NeedsChanged       -= Refresh;
        _character.Body.FacingChanged -= OnFacingChanged;
    }

    void OnFacingChanged(bool facingLeft) { _sprite.flipX = facingLeft; }

    public void FadeOut(System.Action onComplete) { StartCoroutine(FadeRoutine(onComplete)); }

    IEnumerator FadeRoutine(System.Action onComplete)
    {
        float t = 0f;
        Color c = _sprite.color;
        while (t < deathFadeSeconds)
        {
            t += Time.deltaTime;
            c.a = Mathf.Lerp(1f, 0f, t / deathFadeSeconds);
            _sprite.color = c;
            yield return null;
        }
        if (onComplete != null) onComplete();
    }
}

/// <summary>The settlers' pictures (SettlerArt) as sprites, painted once and kept.</summary>
public static class SettlerPictures
{
    static readonly Dictionary<int, Sprite> Sprites = new Dictionary<int, Sprite>();

    public static Sprite Of(Gender gender, LifeStage stage, int variant, bool shadow)
    {
        int key = ((int)gender * 8 + (int)stage) * CharacterLook.Variants * 2 + variant * 2 + (shadow ? 1 : 0);
        Sprite s;
        if (Sprites.TryGetValue(key, out s) && s != null) return s;
        var tex = new Texture2D(SettlerArt.Width, SettlerArt.Height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(SettlerArt.Paint(gender, stage, variant, shadow));
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, SettlerArt.Width, SettlerArt.Height),
                          new Vector2((float)SettlerArt.FootX / SettlerArt.Width, (float)SettlerArt.FootY / SettlerArt.Height),
                          GroundTiles.Width, 0, SpriteMeshType.FullRect);
        Sprites[key] = s;
        return s;
    }
}
