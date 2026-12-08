using static Survival.Priorities;

namespace Survival;

internal sealed partial class Deciding
{
    // ---- the verbs offered here, asked once a decision (deciding changes nothing): every act here is one ----

    /// Kept on the mind for the minute: the forecasts read what it is offered here too (Fauna.SmallGameHere).
    Here Offered => mind.Offered ??= Verbs.At(world, Id);

    Verb? Offer<T>(Func<T, bool>? match = null) where T : Activity =>
        Offered.All.FirstOrDefault(v => v.Activity is T a && (match == null || match(a)));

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
