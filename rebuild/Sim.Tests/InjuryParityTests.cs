using System.Globalization;

namespace Survival.Tests;

/// The table in Fixtures/injury-parity.txt was written by the code before #343, when each tissue stored its
/// condition: blows of each kind, size and aim, three to a body, then a day of healing a person and mending a wolf.
/// The condition read from injuries must give it back: conditions and effect severities at 1e-12 (a sum of losses
/// is a different float from a running subtraction), and destroyed, whole, the regions hit and the effects' kinds exactly.
public class InjuryParityTests
{
    static readonly string FixturePath = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "Fixtures", "injury-parity.txt");

    [Fact]
    public void TheConditionReadFromInjuries_GivesBackTheTableRecordedBeforeThem()
    {
        var lines = Table();
        if (Environment.GetEnvironmentVariable("SURVIVAL_WRITE_INJURY_PARITY") == "1")
        {
            File.WriteAllLines(FixturePath, lines);
            return;
        }
        var expected = File.ReadAllLines(FixturePath);
        Assert.Equal(expected.Length, lines.Count);
        for (int i = 0; i < expected.Length; i++) AssertSameLine(expected[i], lines[i]);
    }

    static void AssertSameLine(string expected, string actual)
    {
        char[] separators = [' ', ',', ':'];
        var e = expected.Split(separators);
        var a = actual.Split(separators);
        Assert.True(e.Length == a.Length, $"{expected}\n{actual}");
        for (int i = 0; i < e.Length; i++)
        {
            if (e[i] == a[i]) continue;
            bool numbers = double.TryParse(e[i], CultureInfo.InvariantCulture, out double x)
                & double.TryParse(a[i], CultureInfo.InvariantCulture, out double y);
            // Whole stays exactly whole. A tissue the old running subtraction left a few ulps above zero reads 0:
            // destroyed in arithmetic, so long as every effect and later line still agrees.
            Assert.True(numbers && x != 1 && y != 1 && Math.Abs(x - y) < 1e-12,
                $"field {i}: {e[i]} became {a[i]}\n{expected}\n{actual}");
        }
    }

    static readonly DamageType[] Types = [DamageType.Blunt, DamageType.Sharp, DamageType.Pierce, DamageType.Burn];
    static readonly double[] Amounts = [0.05, 0.4, 1.5, 4, 9];
    static readonly BodyTarget[] Targets = [BodyTarget.Random, BodyTarget.LeftArm, BodyTarget.Head, BodyTarget.Chest, BodyTarget.Abdomen, BodyTarget.AnyLeg];

    static List<string> Table()
    {
        var lines = new List<string>();
        int seed = 0;
        foreach (var type in Types)
            foreach (double amount in Amounts)
                foreach (var target in Targets)
                {
                    var body = BodyState.Create(BodyKind.Human, 68, 0.12, 0.38);
                    var rng = Rng.ForSystem(seed++, "parity");
                    for (int blow = 0; blow < 3 && Body.IsAlive(body); blow++)
                    {
                        var r = Body.Damage(body, new DamageInfo(amount, type, target), rng);
                        lines.Add($"{type} {R(amount)} {target} #{blow} {r.HitRegion} {r.OrganHit ?? "-"} {Effects(r)} | {Conditions(body)}");
                    }
                }

        var starving = BodyState.Create(BodyKind.Human, 68, 0.12, 0.38);
        var srng = Rng.ForSystem(1, "parity-internal");
        for (int m = 0; m < 120; m++)
        {
            Body.Damage(starving, new DamageInfo(0.004, DamageType.Internal, BodyTarget.Liver), srng);
            Body.Damage(starving, new DamageInfo(0.003, DamageType.Internal, m % 2 == 0 ? BodyTarget.Stomach : BodyTarget.Brain), srng);
            if (m % 30 == 29) lines.Add($"internal {m} | {Conditions(starving)}");
        }

        var person = Wounded(BodyState.Create(BodyKind.Human, 68, 0.12, 0.38), 7);
        lines.Add($"heal start | {Conditions(person)}");
        for (int m = 1; m <= 24 * 60; m++)
        {
            Body.Heal(person, 0.004);
            if (m % 60 == 0) lines.Add($"heal {m} | {Conditions(person)}");
        }

        var wolf = Wounded(BodyState.Create(BodyKind.Quadruped, 40, 0.1, 0.4), 11);
        lines.Add($"mend start | {Conditions(wolf)}");
        for (int m = 1; m <= 24 * 60; m++)
        {
            if (Body.IsMended(wolf)) break;
            Fauna.Mend(wolf);
            if (m % 60 == 0) lines.Add($"mend {m} | {Conditions(wolf)}");
        }
        return lines;
    }

    /// A spread of blows a fight might leave, short of death.
    static BodyState Wounded(BodyState body, int seed)
    {
        var rng = Rng.ForSystem(seed, "parity-wounds");
        DamageInfo[] blows =
        [
            new(1.2, DamageType.Sharp, BodyTarget.AnyLeg), new(0.8, DamageType.Blunt, BodyTarget.Random),
            new(2.5, DamageType.Blunt, BodyTarget.AnyLeg), new(0.6, DamageType.Pierce, BodyTarget.Random),
            new(1.0, DamageType.Sharp, BodyTarget.AnyLeg), new(0.3, DamageType.Burn, BodyTarget.Random),
        ];
        foreach (var hit in blows) if (Body.IsAlive(body)) Body.Damage(body, hit, rng);
        return body;
    }

    /// The blow's bleeding first, where the Bleeding effect it replaced was triggered.
    static string Effects(DamageResult r) => string.Join(",", (r.BleedingLevel > 0 ? [$"Bleeding:{R(r.BleedingLevel)}"] : Array.Empty<string>())
        .Concat(r.TriggeredEffects.Select(e => $"{e.Kind}:{R(e.Severity)}"))) is { Length: > 0 } s ? s : "-";

    static string Conditions(BodyState body) => string.Join(" ", body.Regions.SelectMany(r => r.Layers.Concat(r.Organs).Select(t => R(t.Condition))))
        + $" blood {R(body.BloodPct)} mended {Body.IsMended(body)} alive {Body.IsAlive(body)}";

    static string R(double x) => x.ToString("R", CultureInfo.InvariantCulture);
}
