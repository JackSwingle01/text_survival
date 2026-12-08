using System.Text.RegularExpressions;

namespace Survival.Web.Tests;

/// The page feels the body from the view's effects by name (body-feel.js): every name it reads must be one the view can
/// send, or the feeling it drives would never show.
public class BodyFeelNamesTests
{
    [Fact]
    public void Every_effect_the_page_feels_is_one_the_view_names()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Web", "App", "wwwroot", "body-feel.js"))) dir = dir.Parent;
        Assert.NotNull(dir);
        string source = File.ReadAllText(Path.Combine(dir.FullName, "Web", "App", "wwwroot", "body-feel.js"));
        var read = Regex.Matches(source, @"severity\(v, '([^']+)'\)").Select(m => m.Groups[1].Value).ToList();
        var named = Enum.GetValues<EffectKind>().Select(k => Names.Title(k))
            .Concat(Enum.GetValues<Deprivation>().Select(d => Names.Title(d)))
            .Append("Bleeding").ToHashSet();
        Assert.NotEmpty(read);
        Assert.All(read, name => Assert.Contains(name, named));
    }
}
