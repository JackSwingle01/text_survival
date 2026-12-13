namespace Survival;

/// What differs between agents in running a plan: how it steps onto a tile, and the step's verb on arrival (StepWork).
public interface IStepper
{
    Move? Cross(Direction dir);

    StepWork Work(PlanStep step);

    bool HandsBack(PlanStep step) => false;

    /// One whose failing, out of time or with no way there, marks its source.
    bool IsSource(PlanStep step);

    /// The mind's own news that ends its plan, read in order after the runner's own rules (PlanRunner.Interrupt).
    IReadOnlyList<Interruption> Interrupts => [];

    IReadOnlyList<Detour> Detours => [];
}
