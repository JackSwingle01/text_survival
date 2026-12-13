using System.Globalization;

namespace Survival.Cli;

/// What `--settle` asks of the settling pass: its days and its band size, each taken from the arguments after it when
/// they are whole numbers, so a command that follows is never read as one.
public sealed record SettleOptions(int Days, int People)
{
    /// The most days whose minutes an int holds.
    const int Largest = int.MaxValue / 1440;

    public static SettleOptions Take(List<string> args)
    {
        int days = TakeNumber(args) ?? SettlingPass.Days;
        return new(days, TakeNumber(args) ?? SettlingPass.People);
    }

    static int? TakeNumber(List<string> args)
    {
        if (args.Count == 0 || args[0].Length == 0 || !args[0].All(char.IsAsciiDigit)) return null;
        var number = args[0];
        args.RemoveAt(0);
        return int.TryParse(number, CultureInfo.InvariantCulture, out int n) && n <= Largest ? n : 0;
    }
}
