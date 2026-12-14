using System.Globalization;
using System.Text.Json;
using Survival.Web;

namespace Survival.Cli;

/// The band as text, over BandHost: the leader reads the band and sets each person a job for the day.
sealed class BandFrontEnd
{
    public const string Commands = """
        Band commands (--band), one to an argument (or a line of stdin):
          band                 the day, the people and their needs, the grounds the band knows, the jobs they can be set
          day JOB...          asks each named person a job and plays the day to dusk and the night to dawn; JOB is
                               NAME=JOB[:ARG][/AMOUNT], JOB and ARG as band lists them: forage:food, build:lean_to,
                               water/30. AMOUNT is in the job's unit; left out, its default. A job held is kept until
                               it is met: asked the same again, it carries on. Anyone not named is let go, free
          quit
        """;

    readonly BandHost _host = new();
    readonly TextWriter _out;
    BandViewDto _view = null!;

    public BandFrontEnd(TextWriter output) => _out = output;

    public bool Over => _view.Over;

    public void Start(int seed)
    {
        _view = Read(_host.New(seed));
        Show();
    }

    /// Whether to go on.
    public bool Run(string line)
    {
        var words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return true;
        switch (words[0])
        {
            case "band": Show(); return true;
            case "help": _out.WriteLine(Commands); return true;
            case "quit": return false;
            case "day":
                _view = Read(_host.Day(JsonSerializer.Serialize(new DayDto([.. words.Skip(1).Select(Job).OfType<BandJobDto>()]), HostJson.Default.DayDto)));
                foreach (var l in _view.Report) _out.WriteLine(l);
                if (_view.Over) _out.WriteLine("No one is left.");
                return !_view.Over;
            default: throw new ArgumentException($"No band command '{words[0]}': try help");
        }
    }

    /// Null for the dead, told so: a script set before a death goes on.
    BandJobDto? Job(string word)
    {
        int eq = word.IndexOf('=');
        if (eq < 1) throw new FormatException($"'{word}' is not NAME=KIND");
        string name = word[..eq], rest = word[(eq + 1)..];
        var who = _view.People.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"No one in the band is called {name}");
        if (!who.Alive)
        {
            _out.WriteLine($"{who.Name} is dead: no job.");
            return null;
        }
        double? amount = null;
        if (rest.IndexOf('/') is var slash and >= 0)
            (amount, rest) = (double.Parse(rest[(slash + 1)..], CultureInfo.InvariantCulture), rest[..slash]);
        bool Is(string a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        var job = _view.Jobs.FirstOrDefault(j => Is(rest, j.Id) && j.Choices.Count == 0)
            ?? _view.Jobs.FirstOrDefault(j => j.Choices.Count > 0 && rest.StartsWith(j.Id + ":", StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"No job '{rest}': band lists them");
        if (job.Choices.Count == 0) return new BandJobDto(who.Id, job.Id, Amount: amount);
        string arg = rest[(job.Id.Length + 1)..];
        var choice = job.Choices.FirstOrDefault(c => Is(arg, c.Id)) ?? throw new ArgumentException($"No {job.Id} '{arg}': band lists them");
        return new BandJobDto(who.Id, job.Id, choice.Id, amount);
    }

    static string Word(AskableJobDto j) => j.Id + (j.Choices.Count > 0 ? ":ARG" : "");

    void Show()
    {
        _out.WriteLine(_view.When);
        foreach (var p in _view.People)
            _out.WriteLine($"  {p.Name}: {(p.Alive ? p.Wants.Count > 0 ? string.Join(", ", p.Wants) : "well" : "dead")}{(p.Progress is { } progress ? $"; on {p.Job!.Job}: {progress}" : "")}");
        _out.WriteLine("  Grounds: " + string.Join("; ", _view.Grounds.Select(g => $"{g.Terrain} @{g.X},{g.Y}")));
        foreach (var j in _view.Jobs)
            _out.WriteLine($"  {Word(j)}: {j.Label}{(j.Amount is { } a ? $" (AMOUNT {AskableJobs.Amount(a, j.Unit)} unless given)" : "")}{(j.Choices.Count > 0 ? $" (ARG {string.Join(", ", j.Choices.Select(c => c.Id))})" : "")}");
    }

    static BandViewDto Read(string json) => JsonSerializer.Deserialize(json, HostJson.Default.BandViewDto) ?? throw new JsonException("The host gave no view");
}
