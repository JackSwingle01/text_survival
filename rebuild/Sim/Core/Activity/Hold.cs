namespace Survival;

/// How an activity holds the body; ActivityFactor: burn over basal, the Compendium of Physical Activities' METs; Resting: where shock fades faster by a fire.
public readonly record struct Hold(double ActivityFactor, double FireProximityFactor, bool Sleeping, bool Stationary, bool Resting)
{
    public static readonly Hold Asleep = new(0.95, 2.0, true, true, true);
    public static readonly Hold Idle = new(1.3, 2.0, false, true, true);
    public static readonly Hold Busy = new(1.8, 2.0, false, true, false);
    public static readonly Hold Walking = new(3.5, 0.0, false, false, false);
    /// Fighting is basal only: a fight's strikes, dodges and sprints pay their own work as they happen (Body.Burst, Body.Sprint).
    public static readonly Hold Fighting = new(1.0, 0.0, false, true, false);
    public static readonly Hold Labouring = new(3.5, 0.0, false, false, false);
    public static readonly Hold Chopping = new(5.0, 0.0, false, false, false);
}
