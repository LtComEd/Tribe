using System.Collections;
using UnityEngine;

/// <summary>
/// How a character looks: size, colour by needs, facing, death fade.
/// Listens to Core Character events; no game rules here.
///
/// Look-and-feel values are Inspector fields (not JSON) because they are
/// presentation, not simulation rules.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class CharacterVisuals : MonoBehaviour
{
    [Header("Size & layering")]
    [Tooltip("Width of the sprite in tiles (1 = fills a tile), whatever the sprite's pixel size.")]
    public float tileSize = 0.5f;
    [Tooltip("The standing objects' order (WorldRenderer.objectSortingOrder): people, trees and buildings sort together by how far up the screen they stand.")]
    public int sortingOrder = 5;
    [Tooltip("Where the feet are, from the bottom of the sprite (0..1). The character stands there on its tile.")]
    public float footHeight = 0.08f;

    [Header("Colours")]
    public Color maleColor      = new Color(0.6f, 0.75f, 1.0f);
    public Color femaleColor    = new Color(1.0f, 0.7f, 0.65f);
    public Color starvingColor  = Color.red;
    public Color exhaustedColor = new Color(0.5f, 0.5f, 1f);

    [Header("Death")]
    public float deathFadeSeconds = 1.5f;

    private SpriteRenderer _sprite;
    private Character _character;

    public void Bind(Character character)
    {
        _character = character;
        _sprite    = GetComponent<SpriteRenderer>();

        _sprite.sortingLayerName = "Default";
        _sprite.sortingOrder     = sortingOrder;
        StandOnFeet();
        FitToTile();

        character.NeedsChanged       += RefreshTint;
        character.Body.FacingChanged += OnFacingChanged;
        RefreshTint();
    }

    // Move the sprite's pivot to its feet, so the character stands on the
    // point it is at (not centred on it), and sorts by that point.
    void StandOnFeet()
    {
        _sprite.spriteSortPoint = SpriteSortPoint.Pivot;
        var s = _sprite.sprite;
        if (s == null) return;
        var feet = new Vector2(0.5f, footHeight);
        if (Mathf.Abs(s.pivot.x / s.rect.width - feet.x) < 0.01f && Mathf.Abs(s.pivot.y / s.rect.height - feet.y) < 0.01f) return;
        _sprite.sprite = Sprite.Create(s.texture, s.rect, feet, s.pixelsPerUnit);
    }

    /// Where the middle of the drawn sprite is, above the feet (world units).
    public float CentreHeight { get { return tileSize * (0.5f - footHeight); } }

    // Scale so the sprite is tileSize tiles across; the click area matches it.
    void FitToTile()
    {
        float spriteSize = 1f;
        if (_sprite.sprite != null)
        {
            var b = _sprite.sprite.bounds.size;
            spriteSize = Mathf.Max(b.x, b.y);
            if (spriteSize <= 0f) spriteSize = 1f;
        }
        float scale = tileSize / spriteSize;
        transform.localScale = new Vector3(scale, scale, 1f);

        var col = GetComponent<CircleCollider2D>();
        if (col != null)
        {
            col.radius = spriteSize * 0.5f;
            col.offset = new Vector2(0f, spriteSize * (0.5f - footHeight));   // round the drawn sprite, above the feet
        }
    }

    void OnDestroy()
    {
        if (_character == null) return;
        _character.NeedsChanged       -= RefreshTint;
        _character.Body.FacingChanged -= OnFacingChanged;
    }

    void RefreshTint()
    {
        var sheet = _character.Sheet;
        if (!sheet.isAlive) return;

        if (sheet.IsStarving)       _sprite.color = starvingColor;
        else if (sheet.IsExhausted) _sprite.color = exhaustedColor;
        else                        _sprite.color = sheet.gender == Gender.Male ? maleColor : femaleColor;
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
