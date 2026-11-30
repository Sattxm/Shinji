using System.Text.RegularExpressions;
using Shinji.App;
using Shinji.Engine.Share;
using Shinji.Settings;

namespace Shinji.Tests;

/// <summary>The README (and each translation there is) says what Shinji really does: its keys and Copy's sizes come from the code.</summary>
public static class ReadmeTests
{
    /// <summary>One README per app language: README.md for English, docs/README.&lt;code&gt;.md for the others.</summary>
    static List<(string Name, string Text)> Readmes()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root != null && !File.Exists(Path.Combine(root.FullName, "Shinji.sln")))
            root = root.Parent;
        return [.. Text.Languages.Select(l => l.Code == "en" ? "README.md" : Path.Combine("docs", $"README.{l.Code}.md"))
            .Where(name => File.Exists(Path.Combine(root!.FullName, name)))
            .Select(name => (name, File.ReadAllText(Path.Combine(root!.FullName, name))))];
    }

    /// <summary>Shinji's README is English (README.md); a translation in docs/README.&lt;code&gt;.md is checked like it when there is one.</summary>
    [Test]
    public static void The_english_readme_is_there() =>
        Assert.True(Readmes().Any(r => r.Name == "README.md"), "README.md");

    [Test]
    public static void Every_readme_names_the_save_key_new_installs_get()
    {
        var keys = new HotkeySettings();
        string[] known = [.. keys.ByAction().Select(k => k.Key).Where(k => k.Length > 0)];
        foreach (var (name, text) in Readmes())
        {
            Assert.True(Regex.Matches(text, "`" + Regex.Escape(keys.Save) + "`").Count >= 2, $"{name}: the save key in the features and the download steps");
            foreach (Match m in Regex.Matches(text, @"`((?:Ctrl|Alt|Shift|Win)\+[^`]+)`"))
                Assert.True(known.Contains(m.Groups[1].Value), $"{name}: {m.Value} is not a key Shinji sets for new installs");
        }
    }

    [Test]
    public static void Every_readme_names_the_copy_sizes_shinji_offers()
    {
        int[] sizes = [.. SharePlanner.CopyTiers.Where(t => t.Mb > 0).Select(t => t.Mb)];
        var line = new Regex(string.Join(@"\D{1,12}", sizes.Select(s => $@"(?<!\d){s}(?!\d)")));
        foreach (var (name, text) in Readmes())
            Assert.True(line.IsMatch(text), $"{name}: Copy's sizes {string.Join(", ", sizes)}");
    }
}
