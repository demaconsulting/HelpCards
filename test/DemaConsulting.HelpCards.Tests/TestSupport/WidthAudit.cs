using System.Reflection;
using System.Text.RegularExpressions;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;

namespace DemaConsulting.HelpCards.Tests.TestSupport;

/// <summary>
///     Checks rendered text against a width: the catalogs of every sample source and the lines that are too wide.
/// </summary>
/// <remarks>
///     <para>
///         A line wider than the width is accepted only when no renderer could have made it narrower without changing
///         its meaning: a line inside a fenced code block (and its fence lines), a line of a table, a heading, a line
///         of an indented code block, or a line that holds one unbreakable word after its indentation and list
///         marker, where a code span counts as one word however many spaces it has, and so does the command of a
///         card (such as <c>tool help guide setup --examples</c>), which the renderers never break so that it can be
///         copied.
///     </para>
///     <para>
///         The sample sources are the embedded fixture sources of the test project and the source of the
///         default-embedding fixture library, composed as the tests compose them, so every card of the repository is
///         audited.
///     </para>
/// </remarks>
internal static partial class WidthAudit
{
    /// <summary>
    ///     The name of the assembly that embeds its cards with the default settings.
    /// </summary>
    private const string DefaultEmbeddingAssemblyName = "DemaConsulting.HelpCards.Tests.EmbeddingDefault";

    /// <summary>
    ///     The number of spaces that makes a line after a blank line an indented code block.
    /// </summary>
    private const int CodeIndent = 4;

    /// <summary>
    ///     Matches a fence line of a code block, with any indentation: the fence and the text after it.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(@"^\s*(?<fence>`{3,}|~{3,})(?<rest>.*)$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex FencePattern();
#else
    private static Regex FencePattern() => FencePatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="FencePattern"/> on .NET Framework, which has no source generator.
    /// </summary>
    private static readonly Regex FencePatternRegex = new(@"^\s*(?<fence>`{3,}|~{3,})(?<rest>.*)$", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Matches the list marker at the start of a line, after its indentation.
    /// </summary>
    /// <returns>The pattern.</returns>
#if NET
    [GeneratedRegex(@"^(?:[-*+]|\d{1,9}[.)])[ ]+", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex ListMarkerPattern();
#else
    private static Regex ListMarkerPattern() => ListMarkerPatternRegex;

    /// <summary>
    ///     The cached expression of <see cref="ListMarkerPattern"/> on .NET Framework, which has no source generator.
    /// </summary>
    private static readonly Regex ListMarkerPatternRegex = new(@"^(?:[-*+]|\d{1,9}[.)])[ ]+", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(1000));
#endif

    /// <summary>
    ///     Creates the catalogs of every sample source, each with a name for the messages of a test.
    /// </summary>
    /// <returns>The named catalogs.</returns>
    public static IReadOnlyList<(string Name, HelpCatalog Catalog)> SampleCatalogs()
    {
        var libA = CatalogBuilding.LibA();
        return
        [
            ("simple", CatalogBuilding.Simple()),
            ("big", CatalogBuilding.Create(CatalogBuilding.Fixture("big"))),
            ("libraries", HelpCatalog.Create(builder => builder
                .ToolName("demo")
                .AddMountedSource(libA)
                .AddMountedSource(CatalogBuilding.LibB())
                .AddSource(CatalogBuilding.App(libA)))),
            ("tool", HelpCatalog.Create(builder => builder.AddSource(libA).AddSource(CatalogBuilding.Tool(libA)))),
            ("order", CatalogBuilding.Create(CatalogBuilding.Fixture("order"))),
            ("embedding", CatalogBuilding.Create(CatalogBuilding.Fixture("embedding"))),
            ("runnable", CatalogBuilding.Runnable()),
            ("i18n", CatalogBuilding.Create(CatalogBuilding.Fixture("i18n"))),
            ("search", CatalogBuilding.Create(CatalogBuilding.Fixture("search"))),
            ("embedding-default", CatalogBuilding.Create(HelpSource.FromAssembly(Assembly.Load(DefaultEmbeddingAssemblyName)))),
        ];
    }

    /// <summary>
    ///     Gets the commands that print the cards of a catalog, their examples, and one example (with the placeholder of
    ///     its name, as the hints write it), for the default command template.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="toolName">The name of the tool in the commands.</param>
    /// <returns>The commands, longest first.</returns>
    public static IReadOnlyList<string> Commands(HelpCatalog catalog, string toolName)
    {
        return catalog.Cards
            .Select(card => $"{toolName} help {card.Id.Replace('/', ' ')}")
            .SelectMany(command => new[] { command + " --examples", command + " --example <name>", command })
            .OrderByDescending(command => command.Length)
            .ToList();
    }

    /// <summary>
    ///     Finds the lines of a text that are wider than a width and not exempt.
    /// </summary>
    /// <param name="text">The text, with LF line endings.</param>
    /// <param name="width">The width.</param>
    /// <param name="commands">The commands that count as one word each, longest first.</param>
    /// <returns>Each offending line, quoted with its length; empty when every line fits.</returns>
    public static IReadOnlyList<string> FindOverflows(string text, int width, IReadOnlyList<string> commands)
    {
        var overflows = new List<string>();
        string? openFence = null;
        var inIndentedCode = false;
        var previousBlank = true;
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
        {
            // Fenced code is copied as written, so its lines and the fence lines are exempt; as in Markdown, only a
            // fence of the same character, at least as long as the opening one and with nothing after it, closes it
            var fence = FencePattern().Match(line);
            if (fence.Success && IsFenceTransition(fence, openFence))
            {
                openFence = openFence is null ? fence.Groups["fence"].Value : null;
                previousBlank = false;
                continue;
            }

            var inFence = openFence is not null;

            // An indented code block starts after a blank line and lasts until a line that is not indented enough
            var indent = line.Length - line.TrimStart(' ').Length;
            var blank = line.Trim().Length == 0;
            inIndentedCode = !blank && indent >= CodeIndent && (inIndentedCode || previousBlank);
            previousBlank = blank;
            if (inFence || inIndentedCode || line.Length <= width || IsExempt(line, commands))
            {
                continue;
            }

            overflows.Add($"[{line.Length}] {line}");
        }

        return overflows;
    }

    /// <summary>
    ///     Determines whether a fence line opens a code block, or closes the open one.
    /// </summary>
    /// <param name="fence">The match of <see cref="FencePattern"/>.</param>
    /// <param name="openFence">The fence that opened the open code block, or <see langword="null"/> outside one.</param>
    /// <returns><see langword="true"/> when the line opens or closes a block; otherwise it is a line of code.</returns>
    private static bool IsFenceTransition(Match fence, string? openFence)
    {
        var marker = fence.Groups["fence"].Value;
        if (openFence is null)
        {
            return true;
        }

        return marker[0] == openFence[0]
            && marker.Length >= openFence.Length
            && fence.Groups["rest"].Value.Trim().Length == 0;
    }

    /// <summary>
    ///     Determines whether a wide line is a table row, a heading, or one unbreakable word.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <param name="commands">The commands that count as one word each, longest first.</param>
    /// <returns><see langword="true"/> when the line may be wider than the width.</returns>
    private static bool IsExempt(string line, IReadOnlyList<string> commands)
    {
        var content = line.TrimStart(' ');
        if (content.StartsWith('|') || content.StartsWith('#'))
        {
            return true;
        }

        // After the list marker, a line of one word (a code span counting as one) cannot be broken
        content = ListMarkerPattern().Replace(content, string.Empty, 1);
        foreach (var command in commands)
        {
            content = content.Replace(command, command.Replace(' ', '_'));
        }

        return CountWords(content) <= 1;
    }

    /// <summary>
    ///     Counts the words of a text, where a code span is one word and spaces inside it do not separate words.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The number of words.</returns>
    private static int CountWords(string text)
    {
        var words = 0;
        var inWord = false;
        var inCode = false;
        foreach (var character in text)
        {
            if (character == '`')
            {
                inCode = !inCode;
            }

            if (character == ' ' && !inCode)
            {
                inWord = false;
                continue;
            }

            if (!inWord)
            {
                words++;
                inWord = true;
            }
        }

        return words;
    }
}
