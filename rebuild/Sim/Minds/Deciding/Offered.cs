using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    /// Kept on the mind for the minute: the forecasts read what it is offered here too (Fauna.SmallGameHere).
    Here Offered => mind.Offered ??= Verbs.At(world, Id);

    /// The first offered act that matches, in Here.All's order, built alone: a verb passed over is never built, its
    /// refusal and forecasts unread (a walk's trip, a fire's pack, which a body without one is never asked).
    Verb? Offer<T>(Func<T, bool>? match = null) where T : Activity
    {
        bool Is(Activity a) => a is T t && (match == null || match(t));
        foreach (var feature in Offered.LocationFeatures)
            if ((feature.Conditions.Select(c => c.Clear).OfType<Verb>().FirstOrDefault(c => Is(c.Activity)) ?? feature.Menu.First(Is)) is { } v) return v;
        foreach (var offers in new[] { Offered.Walk, Offered.Tile, Offered.Pack, Offered.Make, Offered.Fight })
            if (offers.First(Is) is { } v) return v;
        return null;
    }

    /// The offered act and its refusal; given an amount (its own choice, as a verb's ways choose one), refused at that amount.
    (T Act, Refusal? Refused)? Pick<T>(Func<T, bool>? match = null, Func<T, T>? amount = null) where T : Activity
    {
        if (Offer(match) is not { } v) return null;
        if (amount == null) return ((T)v.Activity, v.Refused);
        var act = amount((T)v.Activity);
        return (act, Sim.Refusal(world, act));
    }

    T? Allowed<T>(Func<T, bool>? match = null, Func<T, T>? amount = null) where T : Activity =>
        Pick(match, amount) is { Refused: null } p ? p.Act : null;

    static bool MakesIt(Make m, string recipe, string? target = null) => m.Recipe == recipe && m.Target == target && m.Prefer == null;

    // Idling goes on as it was without asking the verbs again: a wait or a rest is offered anywhere, refused nowhere.
    Activity WaitHere => mind.Choice as Wait ?? Offer<Wait>()?.Activity ?? throw new InvalidOperationException($"{Id} is offered no Wait at {Here}");

    Next RestHere() => new(mind.Choice as Rest ?? Offer<Rest>()?.Activity ?? throw new InvalidOperationException($"{Id} is offered no Rest at {Here}"), StintMinutes, StintMinutes);
}
