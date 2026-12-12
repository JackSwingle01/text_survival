namespace Survival;

/// PROTOTYPE: a herd's lead is the eldest, the lowest id, of its kind on its tile; setting out, it gives each younger kin it makes
/// out a Follow the lead job on it, on the job machinery any agent can be given a job by.
public static class Herding
{
    const int SetOutTiles = 2;

    public static Agent LeadOf(World world, Agent animal) => Company.HerdOfKind(world, animal).MinBy(k => k.Id)!;

    internal static void SetOut(World world, Agent lead, Move move)
    {
        if (!Company.FormsHerds(lead.Species) || SpeciesTable.Of(lead.Species).Cohesion <= 0 || move.Activity is not Travel) return;
        if (lead.Mind.Job is { Closed: null } || lead.Mind.Plan is null or { Stat: Stat.Company } || LeadOf(world, lead) != lead) return;
        if (MapGen.Chebyshev(Company.Headed(lead), lead.Tile) < SetOutTiles) return;
        foreach (var mate in Company.CompanyNear(world, lead))
            if (mate.Species == lead.Species && mate.Id.CompareTo(lead.Id) > 0 && Company.IsKin(mate, lead) && Company.IsKin(lead, mate)
                && mate.Mind.Job is not { Closed: null })
                Give(mate, new Job(JobKind.FollowLead, null, AskedBy: lead.Id));
    }

    public static void Give(Agent to, Job job)
    {
        to.Mind.Job = job;
        to.Mind.OnTheJob = false;
    }
}
