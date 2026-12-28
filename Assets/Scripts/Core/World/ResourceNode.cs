/// <summary>
/// A harvestable stock on a tile (trees, berries, ore, a herd of game) that
/// regrows per day. Trees and bushes also have a life stage and an age
/// (PlantRules); a sapling or stump can't be harvested.
/// </summary>
public class ResourceNode
{
    public ResourceType resourceType;
    public float quantity;
    public float maxQuantity;
    public float regenRate;     // units per game-day

    public PlantStage stage = PlantStage.None;
    /// Days in this life: the plant's age; for a dead tree or stump, days since it died or was felled.
    public float ageDays;

    public bool isDepleted
    {
        get { return quantity <= 0 || stage == PlantStage.Sapling || stage == PlantStage.Stump || stage == PlantStage.DeadBush; }
    }

    public bool IsTree  { get { return stage >= PlantStage.Sapling && stage <= PlantStage.Stump; } }
    public bool IsBush  { get { return stage == PlantStage.YoungBush || stage == PlantStage.OldBush; } }   // a living one
    /// A living tree or bush: something that can still wither.
    public bool IsLivingPlant { get { return IsBush || (stage >= PlantStage.Sapling && stage <= PlantStage.OldTree); } }

    public ResourceNode(ResourceType type, float max, float regen)
    {
        resourceType = type;
        maxQuantity  = max;
        quantity     = max;
        regenRate    = regen;
    }

    /// Take up to amount; returns what was actually taken.
    public float Harvest(float amount)
    {
        float harvested = System.Math.Min(amount, quantity);
        quantity -= harvested;
        return harvested;
    }

    public void Regenerate(float days)
    {
        quantity = System.Math.Min(maxQuantity, quantity + regenRate * days);
    }
}
