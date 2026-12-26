/// <summary>
/// Keeping house: when the home's food or firewood has fallen below its
/// restock line and some lies somewhere, fetch a load and carry it home.
/// The home posts a Restock task on the TaskBoard for its tenants
/// (BuildingTasks); BoardBehaviour runs it through TryStartFor.
///
///   the nearest place (settlers' goods, stockpile, ground) holding the emptier stock: FetchSupplies
///   there (pick up), then StockHome (put away); before there is a camp fire
///   the dump is at hand: pick up on the spot, StockHome
///
/// One load is at most the character's comfortable carrying limit (weight and size). Only starts with
/// empty hands, so a gatherer's harvest goes to the stockpile, not home.
/// Whatever doesn't fit at home stays in the cargo and is handed in later.
/// </summary>
public class HomeBehaviour
{
    private readonly BrainAgent _a;

    public HomeBehaviour(BrainAgent agent) { _a = agent; }

    /// Fetch what this home lacks (a Restock task from the board).
    public bool TryStartFor(BuildingData home)
    {
        if (home == null || !_a.Cargo.IsEmpty) return false;
        var housing = _a.Sim.Housing;
        if (!housing.NeedsSupplies(home)) return false;

        bool wood = housing.WoodFirst(home);
        var from  = _a.Body.TilePosition;
        var goods = _a.Sim.Goods;
        var src   = wood ? goods.NearestWith(ResourceType.Wood, from) : FoodSource(housing.HomeFoods(home), from);

        if (src != null)
        {
            if (!_a.StartTask(src.Value.Mark(BrainTask.FetchSupplies(src.Value.Position, -1, wood)), rememberIfUnreachable: false))
                return false;
        }
        else
        {
            if (!goods.AtHand) return false;
            if (housing.PickUp(home, _a.Cargo, t => _a.RoomFor(t, comfortable: true), true, true) <= 0f) return false;
            if (!_a.StartTask(BrainTask.StockHome(home.position, home.id), rememberIfUnreachable: false))
                return false;   // keep the load; it is handed in or delivered later
        }
        _a.SetState(BrainState.Housekeeping);
        return true;
    }

    // Where to fetch food: the nearest place holding the first food the home
    // wants, in its order (raw meat and wheat to cook and bake first, then the
    // best food), so the grain store isn't passed over for the berry pile.
    GoodsPlace? FoodSource(System.Collections.Generic.IList<ResourceType> foods, GridPos from)
    {
        foreach (var food in foods)
        {
            var c = _a.Sim.Goods.NearestWith(food, from, _a.Config.housing.minCarry);
            if (c != null) return c;
        }
        return _a.Sim.Goods.NearestWith(foods, from);
    }

    /// FetchSupplies task finished: pick up firewood or food here, then carry it home.
    public void CompleteFetch(BrainTask task)
    {
        var home = _a.Home;
        if (home == null) return;
        bool wood = task.resource == ResourceType.Wood;
        var src = _a.Sim.Goods.PlaceOf(task);
        if (!src.OnGround && !_a.Sim.Goods.IsContainer(src.building)) return;
        if (_a.Sim.Housing.PickUp(home, _a.Cargo, t => _a.RoomFor(t, comfortable: true), wood, !wood, src) <= 0f) return;
        _a.StartTask(BrainTask.StockHome(home.position, home.id), rememberIfUnreachable: false);
    }

    /// StockHome task finished: put the load away (if this is still home).
    public void CompleteStockHome(BrainTask task)
    {
        var home = _a.Home;
        if (home == null || home.id != task.buildingId) return;

        float stored = _a.Sim.Housing.Deliver(home, _a.Cargo);
        if (stored <= 0f) return;
        _a.Note(LogCategory.Food, "home.restocked", _a.Sheet.FullName + " brought " + stored.ToString("F0") + " units of supplies home. (Food "
               + _a.Sim.Housing.FoodStored(home).ToString("F0") + ", wood "
               + home.GetStored(ResourceType.Wood).ToString("F0") + ")");
    }
}
