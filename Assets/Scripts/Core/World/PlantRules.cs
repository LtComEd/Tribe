using System;
/// <summary>
/// Pure rules for the life of trees and berry bushes (tiles.json "plants").
/// A plant is a ResourceNode with a PlantStage and an age in days.
/// </summary>
public static class PlantRules
{
    /// Played days in a year: plant ages and yearly chances run per played day.
    public static float DaysPerYear { get { return GameCalendar.PlayedDaysPerYear; } }

    /// What happens to a plant on its tile after a day.
    public enum DayOutcome { Stays, Gone, BecomesSapling }

    // ── Trees ────────────────────────────────────────────────────────────────

    public static PlantStage TreeStageAt(float ageYears, TreeConfig c)
    {
        if (ageYears < c.youngAtYears)  return PlantStage.Sapling;
        if (ageYears < c.matureAtYears) return PlantStage.YoungTree;
        if (ageYears < c.oldAtYears)    return PlantStage.Tree;
        return PlantStage.OldTree;
    }

    /// How much wood a living tree of this age holds when uncut: it grows from
    /// the previous stage's amount to its own over each stage.
    public static float TreeWoodAt(float ageYears, TreeConfig c)
    {
        if (ageYears < c.youngAtYears)  return Lerp(0f, c.saplingWood, ageYears / c.youngAtYears);
        if (ageYears < c.matureAtYears) return Lerp(c.saplingWood, c.youngWood, (ageYears - c.youngAtYears) / (c.matureAtYears - c.youngAtYears));
        if (ageYears < c.oldAtYears)    return Lerp(c.youngWood, c.treeWood, (ageYears - c.matureAtYears) / (c.oldAtYears - c.matureAtYears));
        return c.oldWood;
    }

    public static ResourceNode NewTree(float ageYears, TreeConfig c)
    {
        float wood = TreeWoodAt(ageYears, c);
        return new ResourceNode(ResourceType.Wood, wood, c.woodRegrowPerYear / DaysPerYear)
        {
            stage = TreeStageAt(ageYears, c), ageDays = ageYears * DaysPerYear
        };
    }

    public static ResourceNode NewDeadTree(TreeConfig c, float yearsDead)
    {
        float wood = c.oldWood * c.deadWoodShare;
        return new ResourceNode(ResourceType.Wood, wood, 0f) { stage = PlantStage.DeadTree, ageDays = yearsDead * DaysPerYear };
    }

    public enum Felling { NotFelled, LeavesStump, Gone }

    /// After someone cut wood from it: cut below felledBelowWood, a tree is
    /// felled (what was left is lost). A grown, old or dead tree leaves a
    /// stump; a young tree is gone without one (the caller removes the node).
    public static Felling AfterHarvest(ResourceNode n, TreeConfig c)
    {
        if (!n.IsTree || n.stage == PlantStage.Stump || n.stage == PlantStage.Sapling) return Felling.NotFelled;
        if (n.quantity >= c.felledBelowWood) return Felling.NotFelled;
        if (n.stage == PlantStage.YoungTree) return Felling.Gone;
        n.stage = PlantStage.Stump; n.ageDays = 0f;
        n.quantity = 0f; n.maxQuantity = 0f; n.regenRate = 0f;   // a stump's quantity: hours dug at it
        return Felling.LeavesStump;
    }

    /// Dig at a stump for `hours`; its dig progress is kept in `quantity`
    /// (a stump holds no wood). True when it is out (the caller removes it).
    public static bool DigStump(ResourceNode stump, float hours, float hoursNeeded)
    {
        if (stump == null || stump.stage != PlantStage.Stump) return false;
        stump.quantity += Math.Max(0f, hours);
        return stump.quantity >= hoursNeeded - 0.001f;
    }

    /// One day of a tree's life: age, grow, die, rot. Doesn't seed (see SeedsToday).
    public static DayOutcome TreeDay(ResourceNode n, TreeConfig c, IRandom rng)
    {
        n.ageDays += 1f;
        float years = n.ageDays / DaysPerYear;
        switch (n.stage)
        {
            case PlantStage.DeadTree:
                return years >= c.deadRotYears ? RotAway(c, rng) : DayOutcome.Stays;
            case PlantStage.Stump:
                return years >= c.stumpRotYears ? RotAway(c, rng) : DayOutcome.Stays;
            case PlantStage.OldTree:
                if (rng.Value < c.oldDeathChancePerYear / DaysPerYear)
                {
                    Die(n, c);
                    return DayOutcome.Stays;
                }
                break;
        }
        // Living: grow into the next stage; uncut wood grows with age, cut wood regrows.
        n.stage = TreeStageAt(years, c);
        float capacity = TreeWoodAt(years, c);
        bool uncut = n.quantity >= n.maxQuantity;
        n.maxQuantity = capacity;
        n.regenRate   = c.woodRegrowPerYear / DaysPerYear;
        n.quantity    = uncut ? capacity : System.Math.Min(capacity, n.quantity + n.regenRate);
        return DayOutcome.Stays;
    }

    /// A living tree or bush dies where it stands: a tree keeps part of its
    /// wood (dry), a bush loses its berries. False for a sapling: nothing is
    /// left of it (the caller removes it).
    public static bool Die(ResourceNode n, TreeConfig c)
    {
        if (!n.IsLivingPlant) return true;
        if (n.stage == PlantStage.Sapling) return false;
        bool bush = n.IsBush;
        n.stage = bush ? PlantStage.DeadBush : PlantStage.DeadTree;
        n.ageDays = 0f;
        n.quantity = bush ? 0f : n.quantity * c.deadWoodShare;
        n.maxQuantity = n.quantity; n.regenRate = 0f;
        return true;
    }

    /// Does this tree drop a seed that takes root today?
    public static bool SeedsToday(ResourceNode n, TreeConfig c, IRandom rng)
    {
        if (n.stage != PlantStage.Tree && n.stage != PlantStage.OldTree) return false;
        return rng.Value < c.offspringChancePerYear / DaysPerYear;
    }

    static DayOutcome RotAway(TreeConfig c, IRandom rng)
    {
        return rng.Value < c.sproutChance ? DayOutcome.BecomesSapling : DayOutcome.Gone;
    }

    // ── Bushes ───────────────────────────────────────────────────────────────

    public static ResourceNode NewBush(float ageYears, BushConfig c)
    {
        var n = new ResourceNode(ResourceType.Berries, 0f, 0f) { ageDays = ageYears * DaysPerYear };
        SetBushStage(n, c);
        n.quantity = n.maxQuantity;
        return n;
    }

    /// One day of a bush's life: age and, once old, hold and regrow more.
    public static void BushDay(ResourceNode n, BushConfig c)
    {
        n.ageDays += 1f;
        SetBushStage(n, c);
        n.Regenerate(1f);
    }

    /// One day of a withered bush. True when it has crumbled away (the caller removes it).
    public static bool DeadBushDay(ResourceNode n, BushConfig c)
    {
        n.ageDays += 1f;
        return n.ageDays >= c.deadRotYears * DaysPerYear;
    }

    public static bool SpreadsToday(ResourceNode n, BushConfig c, IRandom rng)
    {
        return n.IsBush && rng.Value < c.spreadChancePerYear / DaysPerYear;
    }

    static void SetBushStage(ResourceNode n, BushConfig c)
    {
        bool old = n.ageDays / DaysPerYear >= c.oldAtYears;
        n.stage       = old ? PlantStage.OldBush : PlantStage.YoungBush;
        n.maxQuantity = old ? c.oldBerries : c.youngBerries;
        n.regenRate   = old ? c.oldRegrowPerDay : c.youngRegrowPerDay;
        if (n.quantity > n.maxQuantity) n.quantity = n.maxQuantity;
    }

    // ── Labels ───────────────────────────────────────────────────────────────

    public static string StageName(PlantStage s)
    {
        switch (s)
        {
            case PlantStage.Sapling:   return "Sapling";
            case PlantStage.YoungTree: return "Young tree";
            case PlantStage.Tree:      return "Tree";
            case PlantStage.OldTree:   return "Old tree";
            case PlantStage.DeadTree:  return "Dead tree";
            case PlantStage.Stump:     return "Stump";
            case PlantStage.YoungBush: return "Young berry bush";
            case PlantStage.OldBush:   return "Old berry bush";
            case PlantStage.DeadBush:  return "Withered berry bush";
            default:                   return s.ToString();
        }
    }

    static float Lerp(float a, float b, float t)
    {
        if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
        return a + (b - a) * t;
    }
}
