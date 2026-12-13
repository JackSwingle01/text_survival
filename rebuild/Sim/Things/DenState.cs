namespace Survival;

/// A den raided: whoever was home is caught or gone, and it stands empty until it fills again.
public sealed class DenState : PoolState
{
    public long RaidedMinute { get; set; }
}
