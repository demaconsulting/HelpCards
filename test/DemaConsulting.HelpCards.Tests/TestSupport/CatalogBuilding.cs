using System.Globalization;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Composition;
using DemaConsulting.HelpCards.Loading;

namespace DemaConsulting.HelpCards.Tests.TestSupport;

/// <summary>
///     Helpers that create catalogs from the embedded fixtures and from in-memory files, shared by the tests.
/// </summary>
/// <remarks>
///     The embedded fixtures are compiled into the test assembly by the packaged MSBuild targets, so loading them
///     exercises the same path an adopter's embedded cards take. Error sources live in memory and are never checked
///     in as files, so deliberately defective cards never reach the repository lint gates.
/// </remarks>
internal static class CatalogBuilding
{
    /// <summary>
    ///     The resource prefix under which the fixtures of this test assembly are embedded.
    /// </summary>
    private const string FixturePrefix = "DemaConsulting.HelpCards.Tests.Help";

    /// <summary>
    ///     Creates a source over an embedded fixture.
    /// </summary>
    /// <param name="fixture">The name of the fixture folder, such as <c>simple</c>.</param>
    /// <param name="tokens">The tokens of the source, or <see langword="null"/> for none.</param>
    /// <returns>The source.</returns>
    public static HelpSource Fixture(string fixture, Dictionary<string, string>? tokens = null)
    {
        var source = HelpSource.FromAssembly(typeof(CatalogBuilding).Assembly, $"{FixturePrefix}/{fixture}/Help");
        return tokens is null ? source : source.WithTokens(tokens);
    }

    /// <summary>
    ///     Creates the source of the first fixture library, with its <c>limit</c> token.
    /// </summary>
    /// <returns>The source <c>lib-a</c>.</returns>
    public static HelpSource LibA()
    {
        return Fixture("lib-a", new Dictionary<string, string> { ["limit"] = "10" });
    }

    /// <summary>
    ///     Creates the source of the second fixture library, with its <c>palette</c> token.
    /// </summary>
    /// <returns>The source <c>lib-b</c>.</returns>
    public static HelpSource LibB()
    {
        return Fixture("lib-b", new Dictionary<string, string> { ["palette"] = "blue" });
    }

    /// <summary>
    ///     Creates the source of the fixture application, which imports a library.
    /// </summary>
    /// <param name="imported">The library source the application imports.</param>
    /// <returns>The source <c>app</c>.</returns>
    public static HelpSource App(HelpSource imported)
    {
        return Fixture("app").Imports(imported);
    }

    /// <summary>
    ///     Creates the source of the fixture tool, which imports its companion library.
    /// </summary>
    /// <param name="imported">The library source the tool imports.</param>
    /// <returns>The source <c>tool</c>.</returns>
    public static HelpSource Tool(HelpSource imported)
    {
        return Fixture("tool", new Dictionary<string, string> { ["schemaVersion"] = "2" }).Imports(imported);
    }

    /// <summary>
    ///     Creates a source from in-memory files with a declared name.
    /// </summary>
    /// <param name="name">The declared name.</param>
    /// <param name="files">The path and text of each file.</param>
    /// <returns>The source.</returns>
    public static HelpSource Named(string name, params (string Path, string Text)[] files)
    {
        return HelpSource.FromFiles(SourceReading.Files(files), name);
    }

    /// <summary>
    ///     Creates the catalog of the <c>simple</c> fixture with its <c>limit</c> token and tool version 2.5.
    /// </summary>
    /// <returns>The catalog.</returns>
    public static HelpCatalog Simple()
    {
        return Create(
            Fixture("simple", new Dictionary<string, string> { ["limit"] = "42" }),
            builder => builder.ToolVersion("2.5"));
    }

    /// <summary>
    ///     Creates the catalog of the <c>runnable</c> fixture, whose command examples state their expected results, with
    ///     the tool name <c>demo</c>.
    /// </summary>
    /// <returns>The catalog.</returns>
    public static HelpCatalog Runnable()
    {
        return Create(Fixture("runnable"), builder => builder.ToolName("demo"));
    }

    /// <summary>
    ///     Creates a catalog from a source.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="configure">Further configuration of the builder, or <see langword="null"/>.</param>
    /// <returns>The catalog.</returns>
    public static HelpCatalog Create(HelpSource source, Action<HelpCatalogBuilder>? configure = null)
    {
        return HelpCatalog.Create(builder =>
        {
            builder.AddSource(source);
            configure?.Invoke(builder);
        });
    }

    /// <summary>
    ///     Creates a catalog from in-memory files of a source named <c>test</c>.
    /// </summary>
    /// <param name="files">The path and text of each file.</param>
    /// <returns>The catalog.</returns>
    public static HelpCatalog FromFiles(params (string Path, string Text)[] files)
    {
        return Create(HelpSource.FromFiles(SourceReading.Files(files), "test"));
    }

    /// <summary>
    ///     Creates a catalog from a source named <c>test</c> that is made of valid cards, one per given id.
    /// </summary>
    /// <param name="ids">The local ids of the cards, such as <c>a</c> and <c>a/b</c>.</param>
    /// <returns>The catalog.</returns>
    public static HelpCatalog FromIds(params string[] ids)
    {
        return FromFiles(ids.Select(id => ($"{id}.md", SourceReading.Card(title: id, summary: $"The card {id}."))).ToArray());
    }

    /// <summary>
    ///     Creates the catalog of a search in which one word of the query is on most cards: the title cards
    ///     (<c>options1</c> to <c>options9</c> unless given) have <c>Render</c> in their title, and the card
    ///     <c>supported</c> has both <c>render</c> and <c>turbulence</c> only in its body.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         With nine title cards and no other card, <c>render</c> is on ten of ten cards and is common, so for the
    ///         query <c>render turbulence</c> (weights 1 and 4) each title card scores 30 / 4 + 50 * 1 / 5 = 7 + 10 = 17
    ///         and the body card 4 / 4 + 4 + 50 = 55, and every result is weak: no discriminating word matched any
    ///         metadata.
    ///     </para>
    ///     <para>
    ///         With twelve other cards (<c>other01</c> to <c>other12</c>, which carry neither word), <c>render</c> is on
    ///         ten of twenty-two cards and is not common, so each title card scores 30 + 50 * 1 / 2 = 55 and is strong,
    ///         and the body card scores 4 + 4 + 50 = 58 and is weak: the best result is weak, and there are more title
    ///         cards than the eight results of a default search.
    ///     </para>
    /// </remarks>
    /// <param name="titleCards">The number of title cards.</param>
    /// <param name="otherCards">The number of cards that carry neither word of the query.</param>
    /// <returns>The catalog.</returns>
    public static HelpCatalog GenericTitlesAndOneFullMatch(int titleCards = 9, int otherCards = 0)
    {
        var files = Enumerable.Range(1, titleCards)
            .Select(number => ($"options{number}.md", SourceReading.Card(title: $"Render options {number}", summary: $"Size and background of format {number}.")))
            .Append(("supported.md", SourceReading.Card(title: "Supported features", summary: "What is drawn and what is not.", body: "Render filters such as turbulence are drawn.")))
            .Concat(Enumerable.Range(1, otherCards)
                .Select(number => ($"other{number:D2}.md", SourceReading.Card(title: $"Other topic {number}", summary: $"Plain words about topic {number}."))))
            .ToArray();
        return FromFiles(files);
    }

    /// <summary>
    ///     Creates the catalog of <see cref="GenericTitlesAndOneFullMatch"/> with twelve other cards, in which
    ///     <c>render</c> is not common, so the title cards are strong and the best result, the body card, is weak.
    /// </summary>
    /// <returns>The catalog.</returns>
    public static HelpCatalog GenericTitlesAmongOthers()
    {
        return GenericTitlesAndOneFullMatch(otherCards: 12);
    }

    /// <summary>
    ///     Creates the catalog of a requirements tool in miniature: ten cards that all mention <c>requirement</c> and
    ///     <c>file</c>, among them <c>requirements-file/sections</c>, which has both words in its id, and
    ///     <c>includes/hierarchy</c>, whose summary covers the question of splitting requirements across files.
    /// </summary>
    /// <remarks>
    ///     For the query <c>split requirements across multiple files</c> the words <c>requirement</c> and <c>file</c>
    ///     are common (weight 1 of 4). <c>includes/hierarchy</c> scores split 10 + requirement 30 / 4 + across 10 +
    ///     file 10 / 4 + 50 * 10 / 14 = 10 + 7 + 10 + 2 + 35 = 64, and <c>requirements-file/sections</c> scores
    ///     requirement 40 / 4 + file 40 / 4 + across 10 + 50 * 6 / 14 = 10 + 10 + 10 + 21 = 51. Without the rule the
    ///     scores were 100 and 120, so the id of common words outranked the summary that answers the question.
    /// </remarks>
    /// <returns>The catalog.</returns>
    public static HelpCatalog RequirementsLike()
    {
        return FromFiles(
            ("requirements-file.md", SourceReading.Card(title: "Requirements file", summary: "The layout of a requirement file.")),
            ("requirements-file/sections.md", SourceReading.Card(title: "Sections", summary: "Nest sections and merge sections that repeat across files.")),
            ("requirements-file/ids.md", SourceReading.Card(title: "Identifiers", summary: "Name each requirement uniquely in its file.")),
            ("requirements-file/tests.md", SourceReading.Card(title: "Tests", summary: "Link tests to a requirement in the file.")),
            ("includes.md", SourceReading.Card(title: "Includes", summary: "Read more requirement files from one root file.")),
            ("includes/hierarchy.md", SourceReading.Card(title: "Three-level requirement tree", summary: "Split system, subsystem and unit requirements across files.")),
            ("orphans.md", SourceReading.Card(title: "Orphans", summary: "Find orphaned requirements in a file.")),
            ("enforcement.md", SourceReading.Card(title: "Enforcement", summary: "Fail when a requirement in the file is not satisfied.")),
            ("reports.md", SourceReading.Card(title: "Reports", summary: "Write a report of each requirement file.")),
            ("matrix.md", SourceReading.Card(title: "Trace matrix", summary: "Trace every requirement of the file to its tests.")));
    }

    /// <summary>
    ///     Creates the catalog of a diagram tool in miniature, in which <c>diagram/chart/settings</c> and
    ///     <c>diagram/class/settings</c> are cousins and <c>svg/arrows</c> is elsewhere.
    /// </summary>
    /// <remarks>
    ///     The typed path <c>diagram/chart/settings/more</c> is eight changes from the id <c>diagram/class/settings</c>,
    ///     which a third of its 27 characters accepts, so a search of the whole view would suggest that cousin.
    /// </remarks>
    /// <returns>The catalog.</returns>
    public static HelpCatalog Diagrams()
    {
        return FromIds("diagram", "diagram/chart", "diagram/chart/settings", "diagram/class", "diagram/class/settings", "svg", "svg/arrows");
    }

    /// <summary>
    ///     Creates a catalog with one card, <c>gallery</c>, that has eight examples with long names, so that the hint of
    ///     an example that does not exist lists them in a sentence much wider than 80 columns.
    /// </summary>
    /// <returns>The catalog.</returns>
    public static HelpCatalog LongExampleNames()
    {
        var examples = string.Concat(Enumerable.Range(1, 8).Select(number =>
            $"  - name: render-a-diagram-with-a-long-example-name-{number}\n    kind: command\n    language: shell\n"
            + $"    content: tool render {number}\n    description: Renders diagram {number}.\n"));
        return FromFiles(("gallery.md", SourceReading.Card(title: "Gallery", summary: "Examples to copy.", extraFrontMatter: "examples:\n" + examples)));
    }

    /// <summary>
    ///     Composes in-memory files and returns every problem, whether or not composition succeeds.
    /// </summary>
    /// <param name="files">The path and text of each file.</param>
    /// <returns>The result of composition.</returns>
    public static CompositionResult Compose(params (string Path, string Text)[] files)
    {
        return Compose(HelpSource.FromFiles(SourceReading.Files(files), "test"));
    }

    /// <summary>
    ///     Composes a source and returns every problem, whether or not composition succeeds.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="configure">Further configuration of the builder, or <see langword="null"/>.</param>
    /// <returns>The result of composition.</returns>
    public static CompositionResult Compose(HelpSource source, Action<HelpCatalogBuilder>? configure = null)
    {
        var builder = new HelpCatalogBuilder();
        builder.AddSource(source);
        configure?.Invoke(builder);
        return builder.Compose();
    }

    /// <summary>
    ///     Composes the sources a callback adds and returns every problem, whether or not composition succeeds.
    /// </summary>
    /// <param name="configure">Configures the builder.</param>
    /// <returns>The result of composition.</returns>
    public static CompositionResult Compose(Action<HelpCatalogBuilder> configure)
    {
        var builder = new HelpCatalogBuilder();
        configure(builder);
        return builder.Compose();
    }

    /// <summary>
    ///     Gets the problems that make creation fail for in-memory files.
    /// </summary>
    /// <param name="files">The path and text of each file.</param>
    /// <returns>The errors in display order.</returns>
    public static IReadOnlyList<HelpProblem> Errors(params (string Path, string Text)[] files)
    {
        return Compose(files).Errors;
    }

    /// <summary>
    ///     Gets the culture the tests use for the translated fixture.
    /// </summary>
    /// <param name="name">The culture name.</param>
    /// <returns>The culture.</returns>
    public static CultureInfo Culture(string name)
    {
        return CultureInfo.GetCultureInfo(name);
    }
}
