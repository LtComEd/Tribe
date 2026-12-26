using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Unity view of the Core Tribe: spawns a prefab for every new member,
/// removes it when they die, and keeps the list the HUD shows.
/// All tribe rules (settling, births, deaths) live in Tribe.
/// </summary>
public class TribeManager : MonoBehaviour
{
    public static TribeManager Instance { get; private set; }

    [Header("References — auto-found if null")]
    public WorldGenerator worldGenerator;
    public GameObject     characterPrefab;

    [Header("Starting Population")]
    [Tooltip("Settlers in a new game (renamed from startingCount so scenes pick up the new default)")]
    public int settlerCount = 12;

    // The settlers' goods come from config: individuals.json generation.startingStock.

    /// Views of living members, for the HUD.
    public List<CharacterController2D> Characters { get; private set; }
    /// Where the tribe's goods lie (the dump and the stockpiles).
    public Goods             Goods      { get { return GameRoot.Context.Goods; } }
    public Tribe             Tribe      { get { return GameRoot.Context.Tribe; } }
    public int               Population { get { return Characters.Count; } }

    private readonly Dictionary<int, CharacterController2D> _views = new Dictionary<int, CharacterController2D>();
    private Tribe _subscribedTribe;   // the Core tribe whose events we listen to

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance   = this;
        Characters = new List<CharacterController2D>();
    }

    void Start()
    {
        if (worldGenerator == null) worldGenerator = FindFirstObjectByType<WorldGenerator>();
        if (characterPrefab == null) characterPrefab = Resources.Load<GameObject>("Character");

        if (characterPrefab == null)
            Debug.LogError("[TribeManager] characterPrefab not assigned and Resources/Character.prefab not found.");

        SubscribeTo(Tribe);
        GameRoot.ContextReplaced += OnContextReplaced;

        if (worldGenerator != null) worldGenerator.OnWorldReady += OnWorldReady;
        else Debug.LogError("[TribeManager] WorldGenerator not found!");
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        SubscribeTo(null);
        GameRoot.ContextReplaced -= OnContextReplaced;
    }

    void SubscribeTo(Tribe tribe)
    {
        if (_subscribedTribe != null)
        {
            _subscribedTribe.MemberAdded -= OnMemberAdded;
            _subscribedTribe.MemberDied  -= OnMemberDied;
        }
        _subscribedTribe = tribe;
        if (tribe == null) return;
        tribe.MemberAdded += OnMemberAdded;
        tribe.MemberDied  += OnMemberDied;
    }

    /// A game was loaded: drop every view and build one per loaded member.
    void OnContextReplaced(SimulationContext ctx)
    {
        foreach (var view in Characters)
            if (view != null) Destroy(view.gameObject);
        Characters.Clear();
        _views.Clear();

        SubscribeTo(ctx.Tribe);
        foreach (var member in ctx.Tribe.Members) OnMemberAdded(member);
    }

    void OnWorldReady(Vector2Int startPos)
    {
        // A loaded game already has its people.
        if (Tribe.Population > 0) return;

        var stock = GameRoot.Context.Config.Individuals.generation.parsedStartingStock;   // individuals.json
        Tribe.Settle(startPos.ToGridPos(), settlerCount, stock);
    }

    // ── Views ─────────────────────────────────────────────────────────────────

    void OnMemberAdded(Character character)
    {
        if (characterPrefab == null) return;

        var pos  = IsoView.TileToWorld(character.Body.WorldX, character.Body.WorldY);
        var go   = Instantiate(characterPrefab, pos, Quaternion.identity, transform);
        var view = go.GetComponent<CharacterController2D>();
        if (view == null) { Debug.LogError("[TribeManager] CharacterController2D missing on prefab!"); return; }

        view.Bind(character);
        Characters.Add(view);
        _views[character.Id] = view;
    }

    void OnMemberDied(Character character, string cause)
    {
        CharacterController2D view;
        if (!_views.TryGetValue(character.Id, out view)) return;
        _views.Remove(character.Id);
        Characters.Remove(view);
        view.PlayDeath();
    }

    // ── Lookups ───────────────────────────────────────────────────────────────

    /// The view for a character id, or null.
    public CharacterController2D FindController(int id)
    {
        CharacterController2D view;
        return _views.TryGetValue(id, out view) ? view : null;
    }
}
