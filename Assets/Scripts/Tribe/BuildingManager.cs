using UnityEngine;

/// <summary>
/// Unity view of Core construction: draws a sprite when a building is placed
/// and offers a Vector2Int-friendly PlaceBuilding. Rules live in ConstructionService.
/// </summary>
public class BuildingManager : MonoBehaviour
{
    public static BuildingManager Instance { get; private set; }

    [Header("References")]
    public WorldRenderer worldRenderer;

    public ConstructionService Construction { get { return GameRoot.Context.Construction; } }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private ConstructionService _subscribed;

    void Start()
    {
        if (worldRenderer == null) worldRenderer = FindFirstObjectByType<WorldRenderer>();
        SubscribeTo(Construction);
        GameRoot.ContextReplaced += OnContextReplaced;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        SubscribeTo(null);
        GameRoot.ContextReplaced -= OnContextReplaced;
    }

    void SubscribeTo(ConstructionService construction)
    {
        if (_subscribed != null)
        {
            _subscribed.BuildingPlaced    -= OnBuildingPlaced;
            _subscribed.BuildingCompleted -= OnBuildingPlaced;   // redraw: sites are drawn paler
            _subscribed.BuildingRemoved   -= OnBuildingRemoved;
        }
        _subscribed = construction;
        if (construction != null)
        {
            construction.BuildingPlaced    += OnBuildingPlaced;
            construction.BuildingCompleted += OnBuildingPlaced;
            construction.BuildingRemoved   += OnBuildingRemoved;   // torn down, given up, or a finished road tile
        }
    }

    /// A game was loaded: listen to its construction and redraw its buildings.
    void OnContextReplaced(SimulationContext ctx)
    {
        SubscribeTo(ctx.Construction);
        if (worldRenderer != null) worldRenderer.RedrawBuildings(ctx.Grid.Buildings);
    }

    void OnBuildingPlaced(BuildingData building)
    {
        if (worldRenderer != null) worldRenderer.PlaceBuildingSprite(building);
    }

    void OnBuildingRemoved(BuildingData building)
    {
        if (worldRenderer != null) worldRenderer.RemoveBuildingSprite(building);
    }

    /// Try to place a building. Returns the BuildingData or null if invalid.
    public BuildingData PlaceBuilding(BuildingType type, Vector2Int pos, bool skipResourceCheck = false)
    {
        return Construction.PlaceBuilding(type, pos.ToGridPos(), skipResourceCheck);
    }
}
