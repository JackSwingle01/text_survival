using System.Reflection;
using System.Reflection.Emit;

namespace Survival.Tests;

/// Every agent acts through Verbs.At: the NPC mind and the animal mind choose among the verbs' offers and build no
/// activity themselves; their walks, their work and the forecasts they judge trips by never construct one. Read from the compiled code, so closures, iterators and local
/// functions count. An amount set on an offered act (a `with` copy, as a verb's own ways set one) is not a construction.
public class MindsBuildNoActivityTests
{
    const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!).ToDictionary(o => o.Value);

    static IEnumerable<Type> WithNested(Type t) => t.GetNestedTypes(Declared).SelectMany(WithNested).Prepend(t);

    /// "Type.Method builds Activity" for each `newobj` of an Activity type in these types' code.
    static List<string> Constructions(IEnumerable<Type> types)
    {
        var found = new List<string>();
        foreach (var type in types)
            foreach (var method in type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)))
            {
                if (method.GetMethodBody()?.GetILAsByteArray() is not { } il) continue;
                for (int i = 0; i < il.Length;)
                {
                    short value = il[i] == 0xFE ? (short)(0xFE00 | il[i + 1]) : il[i];
                    var op = OpCodesByValue[value];
                    i += op.Size;
                    if (op == OpCodes.Newobj && type.Module.ResolveMethod(BitConverter.ToInt32(il, i), type.GetGenericArguments(),
                        method.IsGenericMethod ? method.GetGenericArguments() : null) is { DeclaringType: { } made } && typeof(Activity).IsAssignableFrom(made))
                        found.Add($"{type.Name}.{method.Name} builds {made.Name}");
                    i += Operand(op, il, i);
                }
            }
        return found;
    }

    static int Operand(OpCode op, byte[] il, int at) => op.OperandType switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, at),
        _ => 4,
    };

    /// The one decide and the class behind it (Minds, Deciding), the animals' forecasts (Fauna), the planner and the runner.
    internal static IEnumerable<Type> MindTypes() =>
        new[] { typeof(Minds), typeof(Minds).Assembly.GetType("Survival.Deciding")!, typeof(Npc), typeof(Fauna), typeof(Planner), typeof(PlanRunner), typeof(Mind) }.SelectMany(WithNested);

    [Fact]
    public void NoMind_BuildsAnActivity() => Assert.Empty(Constructions(MindTypes()));

    /// The scan sees what it looks for: the verbs build every act they offer, in closures among them.
    [Fact]
    public void TheScan_FindsTheVerbsBuildingActivities()
    {
        var found = Constructions(WithNested(typeof(Verbs)));
        Assert.Contains(found, f => f.EndsWith("builds Travel", StringComparison.Ordinal));
        Assert.Contains(found, f => f.EndsWith("builds Rest", StringComparison.Ordinal));
    }
}
