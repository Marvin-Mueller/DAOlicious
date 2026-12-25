using System.Globalization;

namespace DAOlicious.Web.Tests;

/// <summary>
/// Every text, line and verdict token keeps the contrast of WCAG AA on every surface it is used
/// on, in both themes, with every accent and with "Increase contrast" (docs/design/README.md, "Contrast").
/// </summary>
public sealed class TokenContrastTests
{
    private const double Text = 4.5;
    private const double Control = 3;

    private static readonly bool[] OffAndOn = [false, true];
    private static readonly string[] Lines = ["--color-line", "--color-line-strong"];
    private static readonly string[] Surfaces = ["--color-bg", "--color-surface", "--color-surface-2"];

    /// <summary>Which colour has to stand out from which backgrounds, and by how much.</summary>
    private static readonly (string[] Colors, string[] On, double Minimum)[] Pairs =
    [
        (["--color-text", "--color-text-2", "--color-accent", "--color-accent-hover"], [.. Surfaces, "--color-accent-soft"], Text),
        (["--color-ok", "--color-warn", "--color-stop"], Surfaces, Text),
        (["--color-text", "--color-ok"], ["--color-ok-bg"], Text),
        (["--color-text", "--color-warn"], ["--color-warn-bg"], Text),
        (["--color-text", "--color-stop"], ["--color-stop-bg"], Text),
        (["--color-text"], ["--color-control-on"], Text),
        (["--color-on-ink"], ["--color-ink", "--color-ink-hover"], Text),
        (["--color-on-accent"], ["--color-accent", "--color-accent-hover"], Text),
        (["--color-on-media"], ["--color-media"], Text),
        (["--chain-on-dark"], ["--chain-aldi", "--chain-denner", "--chain-dm", "--chain-edeka", "--chain-kaufland", "--chain-lidl", "--chain-penny", "--chain-rewe", "--chain-rossmann", "--chain-spar"], Text),
        (["--chain-on-bright"], ["--chain-coop", "--chain-migros", "--chain-netto"], Text),
        (["--color-control-line", "--color-focus", "--color-ink"], Surfaces, Control),
        (["--color-ok-dot", "--color-warn-dot", "--color-stop-dot"], Surfaces, Control),
        (["--color-switch-off"], ["--color-bg"], Control),
        (["--color-knob"], ["--color-switch-off"], Control),
    ];

    /// <summary>
    /// Glass over anything: the tint alone must carry the text, so the content behind is taken
    /// as the worst case, pure black in light and pure white in dark mode.
    /// </summary>
    private static readonly (string[] Colors, string Glass, double Minimum)[] OnGlass =
    [
        (["--color-text", "--color-text-2", "--color-accent"], "--glass-bg", Text),
        (["--color-text"], "--glass-bg-control", Text),
        (["--color-text"], "--glass-bg-icon", Text),
    ];

    /// <summary>Colour tokens that carry no information of their own, with the reason.</summary>
    private static readonly Dictionary<string, string> Decorative = new()
    {
        ["--color-shimmer"] = "loading sweep over a placeholder",
        ["--color-line"] = "hairline between rows; checked with more contrast",
        ["--color-line-strong"] = "decorative border; checked with more contrast",
        ["--color-overlay"] = "press feedback",
        ["--color-scrim"] = "dims the page behind a sheet",
    };

    private static readonly TokenColors Tokens = new(File.ReadAllText(
        Path.Combine(FindRoot(), "src", "DAOlicious.Web", "wwwroot", "css", "tokens.css")));

    private static IEnumerable<TokenSetting> Settings =>
        from dark in OffAndOn
        from accent in Tokens.Accents.Prepend(null)
        from more in OffAndOn
        select new TokenSetting(dark, accent, more);

    [Fact]
    public void EveryPair_KeepsItsContrast_InEverySetting()
    {
        var failures = new List<string>();
        foreach (var setting in Settings)
        {
            var values = Tokens.Values(setting);
            TokenColor Color(string token)
            {
                return TokenColors.Resolve($"var({token})", values, setting.Dark);
            }

            void Check(string color, string on, TokenColor background, double minimum)
            {
                var ratio = TokenColor.Contrast(Color(color).Over(background), background);
                if (ratio < minimum)
                {
                    failures.Add(string.Create(CultureInfo.InvariantCulture, $"{color} on {on} ({setting}): {ratio:0.00}, needs {minimum}"));
                }
            }

            foreach (var (colors, surfaces, minimum) in Pairs)
            {
                foreach (var (color, surface) in from c in colors from s in surfaces select (c, s))
                {
                    Check(color, surface, Color(surface), minimum);
                }
            }

            foreach (var (colors, glass, minimum) in OnGlass)
            {
                var background = Color(glass).Over(setting.Dark ? TokenColor.White : TokenColor.Black);
                foreach (var color in colors)
                {
                    Check(color, glass, background, minimum);
                }
            }

            if (setting.MoreContrast)
            {
                foreach (var (line, surface) in from l in Lines from s in Surfaces select (l, s))
                {
                    Check(line, surface, Color(surface), Control);
                }
            }
        }

        Assert.True(failures.Count == 0, string.Join('\n', failures));
    }

    [Fact]
    public void EveryColorToken_IsCheckedOrNamedAsDecorative()
    {
        var known = Pairs.SelectMany(p => p.Colors.Concat(p.On)).Concat(Decorative.Keys).ToHashSet();
        var tokens = Tokens.Values(new(Dark: false, Accent: null, MoreContrast: false)).Keys
            .Where(t => t.StartsWith("--color-", StringComparison.Ordinal));

        Assert.Equal([], tokens.Except(known));
    }

    [Fact]
    public void Settings_CoverEveryAccentOfThePalette()
    {
        var palette = Tokens.Values(new(Dark: false, Accent: null, MoreContrast: false)).Keys
            .Where(t => t.StartsWith("--accent-", StringComparison.Ordinal) && t.Count(c => c == '-') == 3)
            .Select(t => t["--accent-".Length..]);

        // The default accent has no data-accent block of its own.
        Assert.Equal(Tokens.Accents.Append("blueberry").Order(), palette.Order());
    }

    [Theory]
    [InlineData("#000000", "#FFFFFF", 21)]
    [InlineData("#767676", "#FFFFFF", 4.54)]
    [InlineData("light-dark(var(--a), #FFFFFF)", "rgb(255 255 255 / 0.5)", 5.28)]
    public void Contrast_MatchesTheWcagFormula(string color, string background, double expected)
    {
        var values = new Dictionary<string, string> { ["--a"] = "#000000" };
        var below = TokenColors.Resolve(background, values, dark: false).Over(TokenColor.Black);

        Assert.Equal(expected, TokenColor.Contrast(TokenColors.Resolve(color, values, dark: false), below), 0.01);
    }

    [Fact]
    public void Resolve_UnknownNotation_Throws() =>
        Assert.Throws<FormatException>(() => TokenColors.Resolve("oklch(0.5 0.1 20)", new Dictionary<string, string>(), dark: false));

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
