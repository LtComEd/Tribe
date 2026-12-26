using System;
using System.Collections.Generic;

/// <summary>
/// Who does what.
///
///   • Builders: while there are building sites, someone is a carpenter; the
///     sites' Build tasks are on the TaskBoard (BuildingTasks). An existing carpenter
///     takes it, else the idle adult with the best Carpentry becomes one. A
///     site whose builder died gets a new one.
///   • Job quotas (individuals.json labour.quotas): for each group, a share
///     of the living adults (rounded up) holds one of its jobs; open slots go
///     to idle adults with the best matching skill, the group's roles in
///     turn. Nobody is taken off a job, so the counts only grow.
///   • Workplaces (labour.workplaces): one worker per workplace building,
///     planned or finished — a butcher for the butchery.
///   • Tools: whoever gets a job is handed its tool (items.json "tools").
///
/// Runs on settling, when sites are laid out, and every day (adults come of age, people die). All
/// state lives on the sheets (job, tool).
/// </summary>
public class LabourSystem
{
    private readonly SimulationContext _ctx;

    public LabourSystem(SimulationContext ctx) { _ctx = ctx; }

    LabourConfig Cfg { get { return _ctx.Config.Individuals.labour; } }

    public void OnDay()
    {
        AssignBuilders();
        AssignWorkplaces();
        AssignJobs();
    }

    // ── Settling ─────────────────────────────────────────────────────────────

    /// After the planner laid out the first sites: builders, workplaces, jobs.
    public void OnSettled()
    {
        AssignSettlerJobs();   // (already done by Tribe.Settle before planning; does nothing then)
        OnSitesChanged();
        AssignJobs();
    }

    /// The jobs every new tribe starts with (labour.settlerJobs), each to the
    /// idle adult best at its skill; a job someone already holds is skipped.
    /// Tribe.Settle runs this before the planner lays out the butchery, whose
    /// butcher is also chosen by hunting skill, so the best hunter hunts.
    public void AssignSettlerJobs()
    {
        foreach (var role in Cfg.settlerJobs ?? new JobRoleConfig[0])
        {
            bool held = false;
            foreach (var c in Adults()) if (c.Sheet.currentJob == role.parsedJob) held = true;
            if (held) continue;
            var who = BestCandidate(role.parsedJob, role.parsedSkill, includeCarpenters: false);
            if (who == null) return;
            GiveJob(who, role.parsedJob);
        }
    }

    /// New building sites: give them builders, and workplaces their workers.
    public void OnSitesChanged()
    {
        AssignBuilders();
        AssignWorkplaces();
    }

    // ── Workplaces ───────────────────────────────────────────────────────────

    /// One worker per workplace building (planned or finished), e.g. a
    /// butcher for the butchery: the idle adult best at the skill.
    public void AssignWorkplaces()
    {
        var adults = Adults();
        foreach (var w in Cfg.workplaces)
        {
            int places = 0;
            foreach (var b in _ctx.Grid.Buildings) if (b.buildingType == w.parsedBuilding) places++;
            int workers = 0;
            foreach (var c in adults) if (c.Sheet.currentJob == w.parsedJob) workers++;
            while (workers < places)
            {
                var who = BestCandidate(w.parsedJob, w.parsedSkill, includeCarpenters: false);
                if (who == null) return;
                GiveJob(who, w.parsedJob);
                workers++;
            }
        }
    }

    // ── Builders ─────────────────────────────────────────────────────────────

    /// While there are building sites, make sure someone is a carpenter (the
    /// idle adult best at Carpentry). The sites post Build tasks on the board
    /// (BuildingTasks); carpenters take them from there.
    public void AssignBuilders()
    {
        bool anySite = false;
        foreach (var b in _ctx.Grid.Buildings)
            if (!b.isConstructed && !FarmSystem.IsField(b.buildingType)) { anySite = true; break; }   // farmers sow fields themselves
        if (!anySite && !_ctx.Burials.NeedsBuilder && !_ctx.Demolition.AnyPending) return;   // gravestones and tearing down are a carpenter's work too

        foreach (var c in Adults()) if (c.Sheet.currentJob == JobType.Carpenter) return;
        var builder = BestCandidate(JobType.Carpenter, SkillType.Carpentry, includeCarpenters: false);
        if (builder != null) GiveJob(builder, JobType.Carpenter);
    }

    // ── Jobs ─────────────────────────────────────────────────────────────────

    /// Living adults the quotas count.
    public List<Character> Adults()
    {
        var list = new List<Character>();
        foreach (var c in _ctx.Tribe.Members)
            if (c.Sheet.isAlive && c.Sheet.IsAdult) list.Add(c);
        return list;
    }

    /// Slots a quota asks for with this many adults: share × adults, rounded up.
    public static int Slots(float share, int adults)
    {
        if (share <= 0f || adults <= 0) return 0;
        return Math.Min(adults, (int)Math.Ceiling(share * adults - 1e-4));
    }

    /// Fill every quota's open slots.
    public void AssignJobs()
    {
        var adults = Adults();
        foreach (var quota in Cfg.quotas)
        {
            if (quota.roles.Length == 0) continue;
            int target = Slots(quota.share, adults.Count);
            int filled = CountHolding(adults, quota);
            while (filled < target)
            {
                var role = NextRole(quota, target, adults);
                if (role == null) break;   // the roles wanted are all held (by people counted already)
                var who  = BestCandidate(role.parsedJob, role.parsedSkill, includeCarpenters: false);
                if (who == null) return;   // no idle adults left
                GiveJob(who, role.parsedJob);
                filled++;
            }
        }
    }

    // The first role, among the quota's first `target` roles (repeating the
    // list), that has fewer holders than it appears there.
    static JobRoleConfig NextRole(JobQuotaConfig quota, int target, List<Character> adults)
    {
        var wanted = new Dictionary<JobType, int>();
        for (int i = 0; i < target; i++)
        {
            var r = quota.roles[i % quota.roles.Length];
            int n; wanted.TryGetValue(r.parsedJob, out n); wanted[r.parsedJob] = n + 1;
        }
        for (int i = 0; i < target; i++)
        {
            var r = quota.roles[i % quota.roles.Length];
            int held = 0;
            foreach (var c in adults) if (c.Sheet.currentJob == r.parsedJob) held++;
            if (held < wanted[r.parsedJob]) return r;
        }
        return null;
    }

    static int CountHolding(List<Character> adults, JobQuotaConfig quota)
    {
        int n = 0;
        foreach (var c in adults)
            foreach (var r in quota.roles)
                if (c.Sheet.currentJob == r.parsedJob) { n++; break; }
        return n;
    }

    /// The idle adult (or, for builders, an existing carpenter first) best at `skill`.
    Character BestCandidate(JobType job, SkillType skill, bool includeCarpenters)
    {
        Character best = null;
        foreach (var c in Adults())
        {
            bool carpenter = includeCarpenters && c.Sheet.currentJob == JobType.Carpenter;
            if (c.Sheet.currentJob != JobType.Idle && !carpenter) continue;
            if (best == null) { best = c; continue; }

            bool bestCarpenter = includeCarpenters && best.Sheet.currentJob == JobType.Carpenter;
            if (carpenter != bestCarpenter) { if (carpenter) best = c; continue; }
            if (c.Sheet.GetSkill(skill) > best.Sheet.GetSkill(skill)) best = c;
        }
        return best;
    }

    /// Set the job and hand over its tool.
    public void GiveJob(Character c, JobType job)
    {
        c.Sheet.currentJob = job;
        var tool = _ctx.Config.ToolForJob(job);
        string with = "";
        if (tool != ToolType.None && c.Sheet.tool != tool)
        {
            c.Sheet.tool = tool;
            string name = tool.ToString().ToLowerInvariant();
            with = " and is given " + ("aeiou".IndexOf(name[0]) >= 0 ? "an " : "a ") + name;
        }
        _ctx.EventLog.Note(LogCategory.Work, "job.assigned", About.Creature(c.Id), c.Sheet.FullName + " becomes a " + job + with + ".");
    }

    Character FindAdult(int id)
    {
        if (id < 0) return null;
        var c = _ctx.Tribe.FindMember(id);
        return c != null && c.Sheet.isAlive && c.Sheet.IsAdult ? c : null;
    }
}
