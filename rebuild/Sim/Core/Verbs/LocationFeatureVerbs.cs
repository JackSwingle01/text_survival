namespace Survival;

/// Conditions are outermost first. Action is the one shown, as emergent-world-design §3.5 lays down: the outermost
/// blocking condition's clearing verb; otherwise the only verb its body could ever do; otherwise null, which is
/// Interact when there are several and nothing to do when there are none. Worked out when first read.
public sealed class LocationFeatureVerbs(LocationFeature locationFeature, Func<string> name, Func<IReadOnlyList<Condition>> conditions, Func<Offers> menu)
{
    readonly Lazy<string> name = new(name, LazyThreadSafetyMode.None);
    readonly Lazy<IReadOnlyList<Condition>> conditions = new(conditions, LazyThreadSafetyMode.None);
    readonly Lazy<Offers> menu = new(menu, LazyThreadSafetyMode.None);

    public LocationFeature LocationFeature => locationFeature;
    public string Name => name.Value;
    public IReadOnlyList<Condition> Conditions => conditions.Value;
    public Offers Menu => menu.Value;
    public Verb? Action => Conditions.FirstOrDefault(c => c.Blocking && c.Clear != null)?.Clear ?? (Possible is [var only] ? only : null);
    public bool Interact => Action == null && Possible.Count > 1;
    public IEnumerable<Verb> Verbs => Conditions.Select(c => c.Clear).OfType<Verb>().Concat(Menu);
    List<Verb> Possible => [.. Menu.Where(v => v.Refused?.Never != true).Take(2)];
}
