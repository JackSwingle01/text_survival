using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Survival.Web;

namespace Survival.Cli;

/// `--log FILE`, the CLI's playtest log: a run as JSON Lines, appended, so a run spread over many CLI processes builds up in
/// one file. Each process writes a session line, then a line per command after it runs. Each line is
/// appended and the file closed at once, so a process that exits next loses nothing. Lines from two
/// processes writing at the same time may interleave; a run is one process after another.
sealed class PlaytestLog(string file)
{
    public const string Ok = "ok", Skipped = "skipped", Error = "error", Ended = "ended";

    public void Session(NewGameDto game, bool dev) => Append(new SessionEntry("session", Now(), game.Seed, dev,
        game.Settle ? new SettleOptions(game.Days, game.People) : null, game.Camp == GameStart.Companions ? null : game.Camp,
        GameHost.SeasonNamed(game.Season) == Season.Summer ? null : game.Season, Commit()));

    /// One command after it ran. message: why it skipped or failed, or the ending; path: the file load or save read or wrote.
    public void Command(string command, ViewDto before, ViewDto after, string outcome, string? message, IReadOnlyList<string> journal, string? path) =>
        Append(new CommandEntry("command", Now(), command, outcome, message, Time(before), Time(after),
            new TileLine(after.Place.X, after.Place.Y), after.Place.Name, journal, path));

    void Append<T>(T line) => File.AppendAllText(file, JsonSerializer.Serialize(line, Options) + "\n");

    static GameTime Time(ViewDto v) => new(v.Minute, ViewText.Clock(v, v.Minute));

    static string Now() => DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    /// The commit the CLI was built from, stamped by the SDK from git into the informational version after a '+'; Cli.csproj marks a build from a changed tree +dirty.
    static string Commit()
    {
        string? version = typeof(PlaytestLog).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        int plus = version?.IndexOf('+') ?? -1;
        return plus >= 0 ? version![(plus + 1)..] : "unknown";
    }

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// Settle: the pass's days and band size, only when the session began with one; People and Season only when they are
    /// not the game's own start: so other sessions' lines stay as they were.
    record SessionEntry(string Type, string Time, int Seed, bool Dev, SettleOptions? Settle, int? People, string? Season, string Commit);
    record CommandEntry(string Type, string Time, string Command, string Outcome, string? Message, GameTime Before, GameTime After,
        TileLine Tile, string Place, IReadOnlyList<string> Journal, string? Path);
    record GameTime(long Minute, string Clock);
    record TileLine(int X, int Y);
}
