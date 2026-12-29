using UnityEngine;

/// <summary>
/// Unity view of one Core Character: copies its position to the Transform,
/// handles clicks, and plays the death fade. No game rules here — the
/// Character (Core) moves, thinks and lives; this only shows it.
/// To act on the character, use <see cref="Character"/> directly.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
[DisallowMultipleComponent]
public class CharacterController2D : MonoBehaviour
{
    public Character        Character { get; private set; }
    public CharacterSheet   Sheet     { get { return Character != null ? Character.Sheet : null; } }
    public CharacterVisuals Visuals   { get; private set; }

    /// Connect this view to a Core character. Called by TribeManager.
    public void Bind(Character character)
    {
        Character = character;
        name      = character.Sheet.FullName;

        Visuals = GetComponent<CharacterVisuals>();
        if (Visuals == null) Visuals = gameObject.AddComponent<CharacterVisuals>();
        Visuals.Bind(character);

        var brainView = GetComponent<BrainController>();
        if (brainView != null) brainView.Bind(character);

        SyncTransform();
    }

    void LateUpdate()
    {
        if (Character == null || !Character.IsAlive) return;
        SyncTransform();
        if (Visuals != null) Visuals.SetLying(Character.Brain != null && Character.Brain.State == BrainState.Unconscious);
    }

    // The simulation moves in one-minute ticks; draw between the last two
    // positions so movement looks smooth at any speed.
    void SyncTransform()
    {
        var sim   = SimulationManager.Instance;
        float t   = sim != null ? sim.InterpolationAlpha : 1f;
        var body  = Character.Body;
        float x   = Mathf.Lerp(body.PrevWorldX, body.WorldX, t);
        float y   = Mathf.Lerp(body.PrevWorldY, body.WorldY, t);
        transform.position = IsoView.TileToWorld(x, y, transform.position.z) + (Visuals != null ? Visuals.Offset : Vector3.zero);
    }

    /// Fade out, then remove the GameObject.
    public void PlayDeath()
    {
        if (Visuals != null) Visuals.FadeOut(() => Destroy(gameObject));
        else Destroy(gameObject);
    }

    // ── Selection ─────────────────────────────────────────────────────────────

    void OnMouseDown()           { if (!Hud.HasMouse && !DevView.Busy) ShowSheet(); }   // not through a panel
    public void OnPointerClick() { ShowSheet(); }

    void ShowSheet()
    {
        var ui = UIManager.Instance;
        if (ui != null) ui.ShowCharacterSheet(this);
    }
}
