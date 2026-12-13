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
          day JOB...          sets each named person a job and plays the day to dusk and the night to dawn; JOB is
                               NAME=KIND[:ARG][@X,Y], KIND and ARG as band lists the jobs: forage:food, build:lean_to.
                               X,Y is where; left out, a forager, trapper or hunter picks the ground, anyone else works
                               at camp, and an explorer always picks. Anyone not named is free for the day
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
        int? x = null, y = null;
        if (rest.IndexOf('@') is var at and >= 0)
        {
            var xy = rest[(at + 1)..].Split(',');
            if (xy.Length != 2) throw new FormatException($"'{rest[at..]}' is not @X,Y");
            (x, y, rest) = (int.Parse(xy[0], CultureInfo.InvariantCulture), int.Parse(xy[1], CultureInfo.InvariantCulture), rest[..at]);
        }
        var parts = rest.Split(':', 2);
        string kind = parts[0], arg = parts.Length > 1 ? parts[1] : "";
        bool Is(string a, string? b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        var job = _view.Jobs.FirstOrDefault(j => Is(kind, j.Kind) && (j.Focus == null || Is(arg, j.Focus)))
            ?? throw new ArgumentException($"No job '{rest}': band lists them");
        if (job.Choices.Count == 0) return new BandJobDto(who.Id, job.Kind, x, y, job.Focus);
        var choice = job.Choices.FirstOrDefault(c => Is(arg, c.Id)) ?? throw new ArgumentException($"No {kind} '{arg}': band lists them");
        return new BandJobDto(who.Id, job.Kind, x, y, Recipe: choice.Id);
    }

    static string Word(AskableJobDto j) => j.Kind.ToLowerInvariant() + (j.Focus is { } f ? ":" + f.ToLowerInvariant() : j.Choices.Count > 0 ? ":ARG" : "");

    void Show()
    {
        _out.WriteLine(_view.When);
        foreach (var p in _view.People)
            _out.WriteLine($"  {p.Name}: {(p.Alive ? p.Wants.Count > 0 ? string.Join(", ", p.Wants) : "well" : "dead")}{(p.Knows.Count > 0 ? $", knows {string.Join(", ", p.Knows)}" : "")}");
        _out.WriteLine("  Grounds: " + string.Join("; ", _view.Grounds.Select(g => $"{g.Terrain} @{g.X},{g.Y}")));
        foreach (var j in _view.Jobs)
            _out.WriteLine($"  {Word(j)}: {j.Label}{(j.Choices.Count > 0 ? $" (ARG {string.Join(", ", j.Choices.Select(c => c.Id))})" : "")}");
    }

    static BandViewDto Read(string json) => JsonSerializer.Deserialize(json, HostJson.Default.BandViewDto) ?? throw new JsonException("The host gave no view");
}
