using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Integration;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Presentation;
using DemaConsulting.HelpCards.Testing;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests;

/// <summary>
///     System-level integration tests for the HelpCards system.
/// </summary>
/// <remarks>
///     The tests in this file prove user-visible capabilities of the whole library. Each test
///     name starts with the system name followed by the capability under test.
/// </remarks>
public class HelpCardsTests
{
    /// <summary>
    ///     The assembly name of the source-less project that embeds a default Help folder.
    /// </summary>
    private const string DefaultEmbeddingAssemblyName = "DemaConsulting.HelpCards.Tests.EmbeddingDefault";

    /// <summary>
    ///     Proves that the packaged build files embed a <c>Help</c> folder under the default logical
    ///     name prefix <c>{AssemblyName}.Help</c> when the project overrides nothing.
    /// </summary>
    [Fact]
    public void HelpCards_Embedding_DefaultDirectory_UsesAssemblyNamePrefix()
    {
        // Arrange: load the project that imports the packaged files and keeps every default
        var assembly = Assembly.Load(DefaultEmbeddingAssemblyName);

        // Act: list the embedded resources in the deterministic order the loader uses
        var names = assembly.GetManifestResourceNames()
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        // Assert: every file of the Help folder is embedded under "{AssemblyName}.Help/"
        Assert.Equal(
            [
                $"{DefaultEmbeddingAssemblyName}.Help/_source.md",
                $"{DefaultEmbeddingAssemblyName}.Help/first.md"
            ],
            names);
    }

    /// <summary>
    ///     Proves that a project-body override of <c>HelpCardsDirectory</c> is honored by the packaged
    ///     targets: every file below the overridden folder is embedded, including nested folders and
    ///     data files, with forward slashes in the logical names.
    /// </summary>
    [Fact]
    public void HelpCards_Embedding_OverriddenDirectory_EmbedsEveryFileUnderPrefix()
    {
        // Arrange: this test project sets HelpCardsDirectory to "Fixtures" in its project body
        var assembly = typeof(HelpCardsTests).Assembly;
        const string prefix = "DemaConsulting.HelpCards.Tests.Help/embedding/Help/";

        // Act: select the resources of the embedding fixture in deterministic order, converting
        // the backslashes MSBuild writes for RecursiveDir exactly as the loader does
        var names = assembly.GetManifestResourceNames()
            .Select(name => name.Replace('\\', '/'))
            .Where(name => name.StartsWith(prefix, StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        // Assert: nested folders and non-Markdown data files are embedded with "/" separators
        Assert.Equal(
            [
                prefix + "_source.md",
                prefix + "guide.md",
                prefix + "guide/diagram.mmd",
                prefix + "guide/setup.md"
            ],
            names);
    }

    /// <summary>
    ///     Proves that an embedded resource can be read back as UTF-8 text with the authored content.
    /// </summary>
    [Fact]
    public void HelpCards_Embedding_EmbeddedResource_ReadsAuthoredContent()
    {
        // Arrange: pick one embedded card of the overridden fixture directory
        var assembly = typeof(HelpCardsTests).Assembly;
        const string name = "DemaConsulting.HelpCards.Tests.Help/embedding/Help/guide/setup.md";

        // Act: find the resource whose normalized name matches (MSBuild writes backslashes on
        // Windows) and read it as text
        var resourceName = assembly.GetManifestResourceNames()
            .Single(candidate => candidate.Replace('\\', '/') == name);
        using var stream = assembly.GetManifestResourceStream(resourceName);
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
        var text = reader.ReadToEnd();

        // Assert: the card text is the authored file content
        Assert.Contains("title: Setup", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that embedded cards, with their nested folders and example files, are read from an assembly.
    /// </summary>
    [Fact]
    public void HelpCards_Sources_Assembly_ReadsEmbeddedCards()
    {
        // Arrange: the embedded fixture of this test assembly as a source
        var source = HelpSource.FromAssembly(typeof(HelpCardsTests).Assembly, "DemaConsulting.HelpCards.Tests.Help/embedding/Help");

        // Act
        var catalog = CatalogBuilding.Create(source);

        // Assert: both cards, the source name, and the example read from the embedded data file
        Assert.Empty(catalog.Diagnostics);
        Assert.Equal("embedding", Assert.Single(catalog.Sources).Name);
        Assert.Equal(["guide", "guide/setup"], catalog.Cards.Select(card => card.Id));
        Assert.Equal("graph TD\n  A --> B", Assert.Single(catalog.Find("guide")!.Examples).Content);
    }

    /// <summary>
    ///     Proves that cards are read from in-memory text.
    /// </summary>
    [Fact]
    public void HelpCards_Sources_Memory_ReadsFiles()
    {
        // Arrange / Act
        var catalog = CatalogBuilding.FromFiles(("note.md", SourceReading.Card(title: "In memory")));

        // Assert
        Assert.Equal("In memory", Assert.Single(catalog.Cards).Title);
    }

    /// <summary>
    ///     Proves that creating a source performs no I/O: a source over a directory provider (the internal one of the
    ///     validator) that does not exist yet can be created and derived from without failing, and reads the directory
    ///     only when a catalog is created.
    /// </summary>
    [Fact]
    public void HelpCards_Sources_Construction_PerformsNoIo()
    {
        // Arrange: the path of a directory that does not exist yet
        using var parent = new TemporaryDirectory();
        var path = Path.Join(parent.FullPath, "later");

        // Act: create sources and derive others from them while the directory is absent
        var source = HelpSource.FromProvider(new DirectoryFileProvider(path))
            .WithName("lib")
            .WithTokens(new Dictionary<string, string> { ["a"] = "1" })
            .Imports(HelpSource.FromProvider(new DirectoryFileProvider(path)).WithName("other"));
        var assemblySource = HelpSource.FromAssembly(typeof(HelpCardsTests).Assembly, "No.Such.Prefix");
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Join(path, "note.md"), SourceReading.Card(title: "Created later"));

        // Assert: nothing was read before the catalog was created, so the card that appeared later is found
        Assert.NotNull(assemblySource);
        Assert.Equal("Created later", Assert.Single(CatalogBuilding.Create(HelpSource.FromProvider(new DirectoryFileProvider(path)).WithName("lib")).Cards).Title);
        Assert.NotNull(source);
    }

    /// <summary>
    ///     Proves that a card that uses every construct of the front-matter subset is read.
    /// </summary>
    [Fact]
    public void HelpCards_FrontMatter_ValidSubset_ReadsCard()
    {
        // Arrange: comments, quoted values, lists, a list of maps, and a literal block for example content
        const string text = """
            ---
            # A comment between entries
            title: 'It''s a "card"'
            summary: "Quoted \\ summary."
            tags:
              - authoring
            examples:
              - name: config
                kind: source
                language: yaml
                file: settings.yaml
                content: |
                  title: Demo
                    nested: true
                description: An inline file.
            x-audience: agent
            ---
            Body.
            """;

        // Act
        var catalog = CatalogBuilding.FromFiles(("card.md", text));

        // Assert
        var card = Assert.Single(catalog.Cards);
        Assert.Equal("It's a \"card\"", card.Title);
        Assert.Equal("Quoted \\ summary.", card.Summary);
        Assert.Equal("title: Demo\n  nested: true", Assert.Single(card.Examples).Content);
        Assert.Equal("agent", card.Extensions["x-audience"]);
    }

    /// <summary>
    ///     Proves that a construct outside the subset is rejected with the file and the line.
    /// </summary>
    [Fact]
    public void HelpCards_FrontMatter_UnsupportedConstruct_ReportsFileAndLine()
    {
        // Arrange / Act: a flow sequence on line 3
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(("docs/card.md", "---\ntitle: A\ntags: [a, b]\n---\n")));
        var problem = Assert.Single(exception.Problems);

        // Assert
        Assert.Equal((HelpSeverity.Error, "syntax", "docs/card.md", 3), (problem.Severity, problem.RuleId, problem.File, problem.Line));
    }

    /// <summary>
    ///     Proves that an unknown key names itself and the keys that are allowed.
    /// </summary>
    [Fact]
    public void HelpCards_FrontMatter_UnknownKey_ReportsKeyAndAllowedKeys()
    {
        // Arrange / Act
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(("card.md", SourceReading.Card(extraFrontMatter: "tag: x\n"))));
        var problem = Assert.Single(exception.Problems);

        // Assert
        Assert.Equal("key-unknown", problem.RuleId);
        Assert.Contains("'tag'", problem.Message, StringComparison.Ordinal);
        Assert.Contains("tags", problem.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the extension keys that start with <c>x-</c> are kept as extensions of the card and that the
    ///     schema of a source is 1 when omitted, 1 and 2 are read, and a higher one is rejected.
    /// </summary>
    [Fact]
    public void HelpCards_FrontMatter_ExtensionKeysAndSchema_AreKeptAndEnforced()
    {
        // Arrange / Act
        var catalog = CatalogBuilding.FromFiles(
            ("_source.md", "---\ntitle: Source\nsummary: A source.\nschema: 1\n---\n"),
            ("card.md", SourceReading.Card(extraFrontMatter: "x-owner: docs\nx-review: 2026\n")));
        var higher = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(
            ("_source.md", "---\ntitle: Source\nsummary: A source.\nschema: 3\n---\n"),
            ("card.md", SourceReading.Card())));
        var schemaTwo = CatalogBuilding.FromFiles(("_source.md", "---\ntitle: Source\nsummary: A source.\nschema: 2\n---\n"), ("card.md", SourceReading.Card()));
        var omitted = CatalogBuilding.FromFiles(("_source.md", "---\ntitle: Source\nsummary: A source.\n---\n"), ("card.md", SourceReading.Card()));

        // Assert
        var extensions = catalog.Find("card")!.Extensions;
        Assert.Equal(["x-owner", "x-review"], extensions.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("docs", extensions["x-owner"]);
        Assert.Equal(1, catalog.Sources.Single().Schema);
        Assert.Equal(1, omitted.Sources.Single().Schema);
        Assert.Equal(2, schemaTwo.Sources.Single().Schema);
        Assert.Equal("schema-unsupported", Assert.Single(higher.Problems).RuleId);
    }

    /// <summary>
    ///     Proves that schema 2 separates <c>save-as</c> (the name to save a source as) from <c>file</c> (a companion data
    ///     file), that schema 1 sources still read as before, and that mixing the two is reported with a message that says what
    ///     to change.
    /// </summary>
    [Fact]
    public void HelpCards_Examples_SaveAsAndFile_Schema2SplitsAndSchema1StillReads()
    {
        // Arrange: a schema 2 fixture, a schema 1 fixture, and defective in-memory sources
        var two = CatalogBuilding.Runnable();
        var one = CatalogBuilding.Simple();
        const string Inline = "  - name: x\n    kind: source\n    language: yaml\n    content: 'a: b'\n    description: D.\n";
        static IReadOnlyList<HelpProblem> Errors(string schema, string examples) => CatalogBuilding.Errors(
            ("_source.md", $"---\nname: test\n{schema}---\n"),
            ("a.md", SourceReading.Card(extraFrontMatter: "examples:\n" + examples)));

        // Act
        var twoNames = two.Find("check")!.Examples.Where(example => example.Kind == HelpExample.SourceKind).Select(example => example.FileName);
        var oneNames = one.Find("guide")!.Examples.Where(example => example.Kind != HelpExample.CommandKind).Select(example => example.FileName);
        var missingSaveAs = Assert.Single(Errors("schema: 2\n", Inline));
        var both = Assert.Single(Errors("schema: 2\n", Inline.Replace("    content", "    file: a.yaml\n    save-as: a.yaml\n    content")));
        var schema1 = Assert.Single(Errors(string.Empty, Inline.Replace("    content", "    file: a.yaml\n    save-as: a.yaml\n    content")));

        // Assert: schema 2 names, schema 1 names (the whole path of the file), and the three messages
        Assert.Equal(["check/config.yaml", "limits.yaml", "notes.txt"], twoNames);
        Assert.Equal(["guide/settings.yaml", "fragment.yaml"], oneNames);
        Assert.Equal((2, 1), (two.Sources.Single().Schema, one.Sources.Single().Schema));
        Assert.Equal("key-missing", missingSaveAs.RuleId);
        Assert.Contains("'save-as'", missingSaveAs.Message, StringComparison.Ordinal);
        Assert.Equal("value-invalid", both.RuleId);
        Assert.Contains("companion data file", both.Message, StringComparison.Ordinal);
        Assert.Equal("key-unknown", schema1.RuleId);
        Assert.Contains("schema 2", schema1.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the built-in tokens and the tokens of the source are replaced in the text of a card.
    /// </summary>
    [Fact]
    public void HelpCards_Tokens_BuiltInAndSourceTokens_AreReplaced()
    {
        // Arrange
        var source = CatalogBuilding.Named("test", ("card.md", SourceReading.Card(title: "'{{tool}} {{maxDpi}}'", body: "Version {{version}}.")))
            .WithTokens(new Dictionary<string, string> { ["maxDpi"] = "600" });

        // Act
        var catalog = CatalogBuilding.Create(source, builder => builder.ToolName("demo").ToolVersion("1.2"));

        // Assert
        var card = Assert.Single(catalog.Cards);
        Assert.Equal("demo 600", card.Title);
        Assert.Equal("Version 1.2.", card.Body);
    }

    /// <summary>
    ///     Proves that an unknown token is an error that names its file and line.
    /// </summary>
    [Fact]
    public void HelpCards_Tokens_UnknownToken_ReportsFileAndLine()
    {
        // Arrange / Act: the token is on body line 2, which is file line 6
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(("card.md", SourceReading.Card(body: "one\n{{nope}}"))));
        var problem = Assert.Single(exception.Problems);

        // Assert
        Assert.Equal(("token-unknown", "card.md", 6), (problem.RuleId, problem.File, problem.Line));
    }

    /// <summary>
    ///     Proves that an escape and a per-example opt-out show literal braces end to end, while a real unknown token
    ///     still fails.
    /// </summary>
    [Fact]
    public void HelpCards_Tokens_EscapeAndOptOut_ShowLiteralBraces()
    {
        // Arrange: data files with an escaped name and with tokens turned off, and an escape in the body
        var catalog = CatalogBuilding.FromFiles(
            ("card.md", SourceReading.Card(
                extraFrontMatter: "examples:\n"
                    + "  - name: escaped\n    kind: snippet\n    language: mermaid\n    file: escaped.mmd\n    description: D.\n"
                    + "  - name: raw\n    kind: snippet\n    language: mermaid\n    file: raw.mmd\n    tokens: false\n    description: D.\n",
                body: "Write \\{{Package}} for a literal.")),
            ("escaped.mmd", "graph TD\n  pkg\\{{Package}}\n"),
            ("raw.mmd", "graph TD\n  pkg{{Package}}\n"));

        // Act
        var card = catalog.Find("card")!;
        var escaped = catalog.FindExample(card, "escaped");
        var raw = catalog.FindExample(card, "raw");

        // Assert: both examples and the body show the braces
        Assert.Equal("graph TD\n  pkg{{Package}}", escaped?.Example.Content);
        Assert.Equal("graph TD\n  pkg{{Package}}", raw?.Example.Content);
        Assert.Equal("Write {{Package}} for a literal.", card.Body);

        // Assert: a real unknown token is still an error
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(("card.md", SourceReading.Card(body: "\\{{a}} {{nope}}"))));
        Assert.Equal("token-unknown", Assert.Single(exception.Problems).RuleId);
    }

    /// <summary>
    ///     Proves that translations are chosen per file with fallback to less specific cultures and the neutral file.
    /// </summary>
    [Fact]
    public void HelpCards_Cultures_Translation_IsSelectedPerFileWithFallback()
    {
        // Arrange: a card with a German translation, a card without, and the culture de-DE
        var source = CatalogBuilding.Named(
            "test",
            ("a.md", SourceReading.Card(title: "One")),
            ("a.de.md", "---\ntitle: Translated one\n---\nText."),
            ("b.md", SourceReading.Card(title: "Two")));

        // Act
        var german = CatalogBuilding.Create(source, builder => builder.Culture(CultureInfo.GetCultureInfo("de-DE")));
        var neutral = CatalogBuilding.Create(source, builder => builder.Culture(CultureInfo.InvariantCulture));

        // Assert: the language translation is used for a, the neutral file for b, and the neutral culture ignores translations
        Assert.Equal(["Translated one", "Two"], german.Cards.Select(card => card.Title));
        Assert.Equal(["One", "Two"], neutral.Cards.Select(card => card.Title));
    }

    /// <summary>
    ///     Proves that links are recognized outside code and that a typo is reported at its line.
    /// </summary>
    [Fact]
    public void HelpCards_Links_OutsideCode_AreRecognizedAndTyposReported()
    {
        // Arrange: a local link, a link to a source that is absent, a link in code, and a typo
        var body = "Local [[b]] and [[lib:c|the c card]].\n`[[no]]`";
        var typo = "Local [[b]].\n`[[no]]`\nTypo [[B]].";

        // Act
        var catalog = CatalogBuilding.FromFiles(("a.md", SourceReading.Card(body: body)), ("b.md", SourceReading.Card()));
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(
            ("card.md", SourceReading.Card(body: typo)),
            ("b.md", SourceReading.Card())));

        // Assert: both links are recognized, the code is left as written, and the typo is an error at its line
        Assert.Equal("Local the card `b` and the c card.\n`[[no]]`", catalog.Find("a")!.Body);
        var problem = Assert.Single(exception.Problems);
        Assert.Equal(("link-syntax", 7), (problem.RuleId, problem.Line));
    }

    /// <summary>
    ///     Proves that every defect of a source is reported with severity, rule, source, file, line, and message.
    /// </summary>
    [Fact]
    public void HelpCards_Diagnostics_Defects_AreReportedWithAllFields()
    {
        // Arrange / Act
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(("Bad.md", SourceReading.Card())));
        var problem = Assert.Single(exception.Problems);

        // Assert: all six fields of a problem are filled
        Assert.Equal(HelpSeverity.Error, problem.Severity);
        Assert.Equal("file-name", problem.RuleId);
        Assert.Equal("test", problem.SourceName);
        Assert.Equal("Bad.md", problem.File);
        Assert.Equal(0, problem.Line);
        Assert.False(string.IsNullOrWhiteSpace(problem.Message));
    }

    /// <summary>
    ///     Proves that all defects of several files are collected instead of stopping at the first.
    /// </summary>
    [Fact]
    public void HelpCards_Diagnostics_SeveralDefectiveFiles_AreAllCollected()
    {
        // Arrange / Act: three different defects in three files, and one valid card
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(
            ("a.md", "not front matter"),
            ("b.md", SourceReading.Card(extraFrontMatter: "bogus: 1\n")),
            ("c.md", SourceReading.Card(body: "{{nope}}")),
            ("d.md", SourceReading.Card())));
        var files = exception.Problems.Select(problem => problem.File).Order(StringComparer.Ordinal).ToList();

        // Assert: every defective file is reported and the valid file is not
        Assert.Equal(["a.md", "b.md", "c.md"], files);
    }

    /// <summary>
    ///     Proves that a catalog exposes the tree, aliases, tags, see-also entries, examples, and links of a source.
    /// </summary>
    [Fact]
    public void HelpCards_Catalog_SimpleFixture_ExposesTreeAliasesTagsExamplesAndLinks()
    {
        // Arrange / Act: the embedded simple fixture, loaded the way an adopter loads embedded cards
        var catalog = CatalogBuilding.Simple();
        var guide = catalog.Find("start")!;

        // Assert: tree and aliases
        Assert.Equal(["guide", "guide/setup", "guide/usage", "reference", "reference/limits"], catalog.Cards.Select(card => card.Id));
        Assert.Equal(["guide/setup", "guide/usage"], guide.ChildIds);
        Assert.Equal(["tutorial", "authoring"], guide.Tags);

        // Assert: see-also, examples, and links (the link to another library is plain text)
        Assert.Equal(["reference/limits"], catalog.GetSeeAlso(guide).Select(card => card.Id));
        Assert.Equal([HelpExample.CommandKind, HelpExample.SourceKind, HelpExample.SnippetKind], guide.Examples.Select(example => example.Kind));
        Assert.Contains("the card `guide/setup`", guide.Body, StringComparison.Ordinal);
        Assert.Contains("the thing lives in another library", guide.Body, StringComparison.Ordinal);
        Assert.Contains("A code span such as `[[x]]` is not a link.", guide.Body, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a created catalog never changes and never reads a file again.
    /// </summary>
    [Fact]
    public void HelpCards_Catalog_Create_IsImmutableAndReadsNoFilesAfterwards()
    {
        // Arrange: a directory source, so that a read after creation could be noticed by deleting the files
        using var directory = new TemporaryDirectory();
        directory.Write("a.md", SourceReading.Card());
        directory.Write("a/b.md", SourceReading.Card());
        var catalog = CatalogBuilding.Create(HelpSource.FromProvider(new DirectoryFileProvider(directory.FullPath)).WithName("test"));
        var expected = catalog.Cards.Select(card => $"{card.Id}:{card.Title}:{card.Body}").ToList();
        Directory.Delete(directory.FullPath, recursive: true);
        Directory.CreateDirectory(directory.FullPath);

        // Act: use every kind of member and make views, with the files gone
        _ = catalog.Cards.Select(card => card.Body).ToList();
        _ = catalog.Filter(["x"]).Without(["a"]).Where(_ => true).Find("a b");
        var rendered = catalog.RenderIndex() + catalog.Render(catalog.Find("a")!);
        var cards = catalog.Cards.ToList();

        // Assert: the catalog still answers, it cannot be changed, and it did not change
        Assert.Contains("a", rendered, StringComparison.Ordinal);
        Assert.True(((ICollection<HelpCard>)catalog.Cards).IsReadOnly);
        Assert.Equal(cards, catalog.Cards);
        Assert.Equal(expected, catalog.Cards.Select(card => $"{card.Id}:{card.Title}:{card.Body}"));
    }

    /// <summary>
    ///     Proves that siblings are ordered by the children list, then by order value, then by name.
    /// </summary>
    [Fact]
    public void HelpCards_Ordering_OrderFixture_FollowsChildrenOrderThenName()
    {
        // Arrange / Act
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("order"));

        // Assert
        Assert.Equal(["zeta", "alpha", "beta", "delta", "eta", "gamma"], catalog.Roots.Select(card => card.Id));
        Assert.Equal(["alpha/three", "alpha/two", "alpha/one", "alpha/four"], catalog.Find("alpha")!.ChildIds);
    }

    /// <summary>
    ///     Proves that libraries mounted under their names and an application that imports one of them compose into
    ///     one catalog with global ids, shared tokens, bare links, overlays, and cross-library links.
    /// </summary>
    [Fact]
    public void HelpCards_MultiSource_MountedLibrariesAndApp_ComposeOneCatalog()
    {
        // Arrange
        var libA = CatalogBuilding.LibA();

        // Act
        var catalog = HelpCatalog.Create(builder => builder
            .ToolName("demo")
            .AddMountedSource(libA)
            .AddMountedSource(CatalogBuilding.LibB())
            .AddSource(CatalogBuilding.App(libA)));

        // Assert: one tree grouped by source, with the application's cards after the libraries
        Assert.Equal(["lib-a", "lib-b", "start"], catalog.Roots.Select(card => card.Id));
        Assert.Equal(["lib-a", "lib-b", "app"], catalog.Sources.Select(info => info.Name));

        // Assert: the application sees the tokens and bare ids of the library it imports and extends its cards
        Assert.Contains("at most 10 nodes", catalog.Find("start")!.Body, StringComparison.Ordinal);
        Assert.Equal("Graph in the app", catalog.Find("lib-a/graph")!.Title);
        Assert.Contains("In the application, begin at the card `start`", catalog.Find("lib-a/graph")!.Body, StringComparison.Ordinal);

        // Assert: links between the libraries resolve because both are present
        Assert.Equal(["lib-b/chart", "start"], catalog.Find("lib-a/graph")!.SeeAlsoIds);
        Assert.Contains("the card `lib-a/graph`", catalog.Find("lib-b/chart")!.Body, StringComparison.Ordinal);
        Assert.Contains("lib-b", catalog.RenderIndex(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that links and optional overlays that name a source that is not present degrade without failing.
    /// </summary>
    [Fact]
    public void HelpCards_MultiSource_AbsentSources_DegradeToDisplayTextAndSkipOptionalOverlays()
    {
        // Arrange
        var source = CatalogBuilding.Named(
            "app",
            ("a.md", SourceReading.Card(body: "See [[other:thing|the thing]].", extraFrontMatter: "see-also:\n  - other:thing\n")),
            ("o.md", "---\nextends: other:thing\noptional: true\n---\nExtra."));

        // Act
        var catalog = HelpCatalog.Create(builder => builder.AddSource(source));

        // Assert
        Assert.Equal("See the thing.", catalog.Find("a")!.Body);
        Assert.Empty(catalog.GetSeeAlso(catalog.Find("a")!));
        Assert.Equal(
            ["external-source-absent", "external-source-absent", "overlay-optional-skipped"],
            catalog.Diagnostics.Select(problem => problem.RuleId).Order(StringComparer.Ordinal));
    }

    /// <summary>
    ///     Proves that clashes between sources are reported together in one exception that names the sources that
    ///     clash: a card id, a mount, and a source name that two sources share.
    /// </summary>
    [Fact]
    public void HelpCards_MultiSource_Collisions_AreCollectedInOneException()
    {
        // Arrange: a shared card id (flat), a shared mount, and a shared source name
        var one = CatalogBuilding.Named("one", ("a.md", SourceReading.Card()));
        var two = CatalogBuilding.Named("two", ("a.md", SourceReading.Card()));
        var three = CatalogBuilding.Named("one", ("c.md", SourceReading.Card()));
        var four = CatalogBuilding.Named("four", ("d.md", SourceReading.Card()));
        var five = CatalogBuilding.Named("five", ("e.md", SourceReading.Card()));

        // Act
        var exception = Assert.Throws<HelpCatalogException>(() => HelpCatalog.Create(builder => builder
            .AddSource(one)
            .AddSource(two)
            .AddMountedSource(three, "x")
            .AddMountedSource(four, "y")
            .AddMountedSource(five, "y")));

        // Assert: every clash is one problem, and the problems that clash name both sources
        Assert.Equal(
            [("two", "collision"), ("one", "source-name-duplicate"), ("five", "collision")],
            exception.Problems.Select(problem => (problem.SourceName, problem.RuleId)));
        Assert.Contains("(and 2 more)", exception.Message, StringComparison.Ordinal);
        var cardClash = exception.Problems[0];
        var mountClash = exception.Problems[2];
        Assert.Contains("'one'", cardClash.Message, StringComparison.Ordinal);
        Assert.Contains("'four'", mountClash.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that forward references are valid and broken references are reported with file and line.
    /// </summary>
    [Fact]
    public void HelpCards_References_BrokenAndForwardReferences_AreHandled()
    {
        // Arrange: a forward link, a broken card link, a broken example link, and a broken see-also entry
        var valid = CatalogBuilding.FromFiles(("a.md", SourceReading.Card(body: "Forward [[z]].")), ("z.md", SourceReading.Card()));
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(extraFrontMatter: "see-also:\n  - nope\n", body: "[[missing]]\n[[a#none]]"))));

        // Act / Assert
        Assert.Equal("Forward the card `z`.", valid.Find("a")!.Body);
        Assert.Equal(
            [("see-also-target", 5), ("link-target", 7), ("example-target", 8)],
            exception.Problems.Select(problem => (problem.RuleId, problem.Line)));
    }

    /// <summary>
    ///     Proves that an example name is unique within a card, not within a family of cards, that a link finds the
    ///     card's own example first, and that a name that several cards below a card use is an ambiguous reference.
    /// </summary>
    [Fact]
    public void HelpCards_Examples_Names_AreUniquePerCardAndResolveOwnCardFirst()
    {
        // Arrange: p and its child both have the example same; q has none, and its children r and s both have it
        const string example = "examples:\n  - name: same\n    kind: command\n    language: shell\n    content: run {0}\n    description: Run it.\n";
        string Own(string text) => string.Format(System.Globalization.CultureInfo.InvariantCulture, example, text);
        var catalog = CatalogBuilding.FromFiles(
            ("p.md", SourceReading.Card(extraFrontMatter: Own("p"), body: "Run [[#same]] or [[p/child#same]].")),
            ("p/child.md", SourceReading.Card(extraFrontMatter: Own("child"))),
            ("q/r.md", SourceReading.Card(extraFrontMatter: Own("r"))),
            ("q/s.md", SourceReading.Card(extraFrontMatter: Own("s"))),
            ("q.md", SourceReading.Card()));
        var repeated = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(extraFrontMatter: Own("one") + Own("two").Replace("examples:\n", string.Empty)))));
        var ambiguous = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(
            ("q.md", SourceReading.Card(body: "Run [[#same]].")),
            ("q/r.md", SourceReading.Card(extraFrontMatter: Own("r"))),
            ("q/s.md", SourceReading.Card(extraFrontMatter: Own("s")))));
        var json = new HelpRenderOptions { Format = HelpFormat.Json };

        // Act
        var own = catalog.Render(catalog.Find("p")!, json);

        // Assert: the same name in related cards is valid and the links name their owners
        Assert.Contains("\"exampleName\":\"same\",\"exampleCardId\":\"p\"", own, StringComparison.Ordinal);
        Assert.Contains("\"cardId\":\"p/child\",\"exampleName\":\"same\",\"exampleCardId\":\"p/child\"", own, StringComparison.Ordinal);
        Assert.Equal(["p", "p/child", "q/r", "q/s"], catalog.FindExamples("same").Select(reference => reference.CardId));
        Assert.Equal(["p"], catalog.FindExamples("same", "p").Select(reference => reference.CardId));
        Assert.Equal(["q/r", "q/s"], catalog.FindExamples("same", "q").Select(reference => reference.CardId));
        Assert.Equal("duplicate-example", Assert.Single(repeated.Problems).RuleId);
        Assert.Equal("ambiguous-reference", Assert.Single(ambiguous.Problems).RuleId);
    }

    /// <summary>
    ///     Proves that paths, aliases, and example names find cards and examples and failures say what was valid.
    /// </summary>
    [Fact]
    public void HelpCards_Lookup_PathsAndExamples_FindCardsAndExamples()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();

        // Act / Assert
        Assert.Equal("reference/limits", catalog.Find("ref limits")?.Id);
        Assert.Null(catalog.Find("limits"));
        Assert.Equal(["setup", "usage"], catalog.Resolve("guide x").ValidNames);
        Assert.Equal(["guide"], catalog.FindExamples("run").Select(reference => reference.CardId));
        Assert.Equal(["guide/setup"], catalog.FindExamples("guide#check").Select(reference => reference.CardId));
        Assert.Equal("check", catalog.FindExample(catalog.Find("guide")!, "check")?.Example.Name);
    }

    /// <summary>
    ///     Proves that views show subsets, compose, lift children of hidden cards, and hide targets in bodies.
    /// </summary>
    [Fact]
    public void HelpCards_Views_FilterSourceWhereWithout_ShowSubsetsAndHideTargets()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();

        // Act
        var view = catalog.Filter(["tutorial"]).Without(["guide"]);

        // Assert
        Assert.Equal(["guide/setup", "guide/usage"], view.Roots.Select(card => card.Id));
        Assert.Equal(["guide", "reference"], catalog.Roots.Select(card => card.Id));
        Assert.Contains("Look at Guide for", catalog.Without(["guide"]).Find("reference")!.Body, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => catalog.Without(["nothing"]));
    }

    /// <summary>
    ///     Proves that a tag vocabulary and expected roots are enforced.
    /// </summary>
    [Fact]
    public void HelpCards_Tags_VocabularyAndExpectedRoots_AreEnforced()
    {
        // Arrange
        var source = CatalogBuilding.Fixture("simple", new Dictionary<string, string> { ["limit"] = "42" });

        // Act
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.Create(
            source,
            builder => builder.TagVocabulary(["tutorial"], ["tutorial"]).ExpectedRoots(["guide", "other"])));

        // Assert: the roots mismatch, then per file the unknown tags and the missing required tag
        Assert.Equal(
            ["roots-mismatch", "tag-unknown", "tag-required", "tag-unknown", "tag-required", "tag-unknown"],
            exception.Problems.Select(problem => problem.RuleId));
    }

    /// <summary>
    ///     Proves that defects throw the catalog exception with all problems and misuse throws argument exceptions.
    /// </summary>
    [Fact]
    public void HelpCards_Diagnostics_CreateFailure_ThrowsCatalogExceptionForDefectsAndArgumentExceptionForMisuse()
    {
        // Arrange
        var defective = HelpSource.FromFiles(SourceReading.Files(("a.md", SourceReading.Card(body: "[[x]]")), ("b.md", "no front matter")), "test");

        // Act
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.Create(defective));

        // Assert
        Assert.Equal(["link-target", "syntax"], exception.Problems.Select(problem => problem.RuleId));
        Assert.All(exception.Problems, problem => Assert.Equal(HelpSeverity.Error, problem.Severity));
        Assert.Throws<ArgumentNullException>(() => HelpCatalog.Create(null!));
        Assert.Throws<ArgumentException>(() => HelpCatalog.Create(_ => { }));
    }

    /// <summary>
    ///     Proves that many threads can use one catalog at the same time with consistent results.
    /// </summary>
    [Fact]
    public void HelpCards_ThreadSafety_ParallelUse_IsConsistent()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var expected = string.Join("|", catalog.Cards.Select(card => card.Body));
        var expectedSearch = DescribeSearch(catalog);
        var calls = 0;
        var inconsistent = 0;

        // Act
        Parallel.For(0, 50, _ =>
        {
            var view = catalog.Where(card =>
            {
                Interlocked.Increment(ref calls);
                return true;
            });
            if (string.Join("|", view.Cards.Select(card => card.Body)) != expected
                || catalog.Find("guide setup") is null
                || DescribeSearch(catalog) != expectedSearch
                || DescribeSearch(view) != expectedSearch)
            {
                Interlocked.Increment(ref inconsistent);
            }
        });

        // Assert
        Assert.Equal(0, inconsistent);
        Assert.Equal(250, calls);
        Assert.StartsWith("guide/setup", expectedSearch, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Describes the answers of a search, a suggestion, and a failed path of a catalog, for comparing the answers
    ///     of concurrent callers.
    /// </summary>
    /// <param name="catalog">The catalog or view to ask.</param>
    /// <returns>The answers as one line.</returns>
    private static string DescribeSearch(HelpCatalog catalog)
    {
        var search = string.Join(",", catalog.Search("setup").Select(result => $"{result.Id}:{result.Score}"));
        return $"{search}|{string.Join(",", catalog.Suggest("setups"))}|{catalog.Resolve("guide setups").Suggestion}";
    }

    /// <summary>
    ///     Proves that creating a catalog twice gives equal results whatever the current culture is.
    /// </summary>
    [Fact]
    public void HelpCards_Determinism_CreateTwice_IsEqualRegardlessOfCurrentCulture()
    {
        // Arrange
        var original = CultureInfo.CurrentCulture;
        static string Describe(HelpCatalog catalog) => string.Join("|", catalog.Cards.Select(card => $"{card.Id}:{string.Join(",", card.ChildIds)}:{card.Body}"));

        try
        {
            // Act
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var first = Describe(CatalogBuilding.Simple());
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var second = Describe(CatalogBuilding.Simple());

            // Assert
            Assert.Equal(first, second);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>
    ///     Proves that the library references only framework assemblies.
    /// </summary>
    [Fact]
    public void HelpCards_NoDependencies_ReferencedAssemblies_AreFrameworkOnly()
    {
        // Arrange / Act
        var referenced = typeof(HelpCatalog).Assembly.GetReferencedAssemblies().Select(name => name.Name!).ToList();

        // Assert: only the base class library, never a package
        Assert.NotEmpty(referenced);
        Assert.All(referenced, name => Assert.True(
            name is "netstandard" or "System" || name.StartsWith("System.", StringComparison.Ordinal),
            $"The library references '{name}', which is not part of the framework."));
    }

    /// <summary>
    ///     Proves that a catalog exposes the translation selected for its culture and the culture of each body.
    /// </summary>
    [Fact]
    public void HelpCards_Cultures_Catalog_ExposesTranslatedCardsWithBodyCulture()
    {
        // Arrange / Act
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("i18n"), builder => builder.Culture(CultureInfo.GetCultureInfo("de-DE")));

        // Assert
        Assert.Equal(("Welcome (culture de-DE)", "de-DE"), (catalog.Find("welcome")!.Title, catalog.Find("welcome")!.Culture));
        Assert.Equal(("Farewell (language de)", "de"), (catalog.Find("farewell")!.Title, catalog.Find("farewell")!.Culture));
        Assert.Equal(("Plain", "en"), (catalog.Find("plain")!.Title, catalog.Find("plain")!.Culture));
    }

    /// <summary>
    ///     Proves that the guide card of the simple fixture renders as text equal to the golden file.
    /// </summary>
    [Fact]
    public void HelpCards_Rendering_SimpleFixtureText_EqualsGolden()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();

        // Act
        var card = catalog.Render(catalog.Find("guide")!);
        var index = catalog.RenderIndex();

        // Assert
        GoldenFiles.AssertEqual("guide.text.expected.txt", card);
        GoldenFiles.AssertEqual("index.text.expected.txt", index);
    }

    /// <summary>
    ///     Proves that the guide card of the simple fixture renders as Markdown equal to the golden file.
    /// </summary>
    [Fact]
    public void HelpCards_Rendering_SimpleFixtureMarkdown_EqualsGolden()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var options = new HelpRenderOptions { Format = HelpFormat.Markdown };

        // Act
        var card = catalog.Render(catalog.Find("guide")!, options);
        var index = catalog.RenderIndex(options);

        // Assert
        GoldenFiles.AssertEqual("guide.markdown.expected.txt", card);
        GoldenFiles.AssertEqual("index.markdown.expected.txt", index);
    }

    /// <summary>
    ///     Proves that the guide card of the simple fixture renders as JSON equal to the golden file.
    /// </summary>
    [Fact]
    public void HelpCards_Rendering_SimpleFixtureJson_EqualsGolden()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var options = new HelpRenderOptions { Format = HelpFormat.Json };

        // Act
        var card = catalog.Render(catalog.Find("guide")!, options);
        var index = catalog.RenderIndex(options);

        // Assert
        GoldenFiles.AssertEqual("guide.expected.json", card);
        GoldenFiles.AssertEqual("index.expected.json", index);
    }

    /// <summary>
    ///     Proves that links are written in the plain, command, and Markdown styles and by a callback.
    /// </summary>
    [Fact]
    public void HelpCards_Rendering_LinkStyles_WriteTargetsInEachStyle()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var guide = catalog.Find("guide")!;

        // Act
        var plain = catalog.FormatBody(guide);
        var command = catalog.FormatBody(guide, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command });
        var markdown = catalog.FormatBody(guide, new HelpRenderOptions { LinkStyle = HelpLinkStyle.Markdown });
        var custom = catalog.FormatBody(guide, new HelpRenderOptions { LinkFormatter = link => $"<{link.CardId}>" });

        // Assert
        Assert.Contains("Start with the card `guide/setup`", plain, StringComparison.Ordinal);
        Assert.Contains("Start with `simple help guide setup`", command, StringComparison.Ordinal);
        Assert.Contains("Start with [Setup](guide/setup)", markdown, StringComparison.Ordinal);
        Assert.Contains("Start with <guide/setup> and then read <guide/usage>.", custom, StringComparison.Ordinal);

        // Assert: an example of the card that holds the link is the full command or a link that names the card
        Assert.Contains("Run it with the example `run` or", plain, StringComparison.Ordinal);
        Assert.Contains("Run it with `simple help guide --example run` or", command, StringComparison.Ordinal);
        Assert.Contains("Run it with [run](guide#run) or", markdown, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a card's examples are printed in full, the cards below are only listed, and one example is
    ///     printed alone as its exact content.
    /// </summary>
    [Fact]
    public void HelpCards_Rendering_Examples_ArePrintedInFullOrAlone()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var guide = catalog.Find("guide")!;
        var options = new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command };

        // Act
        var examples = catalog.RenderExamples(guide, options);
        var alone = catalog.RenderExample(guide, "check");

        // Assert
        GoldenFiles.AssertEqual("examples.guide.expected.txt", examples);
        Assert.Equal("simple --version", alone);
    }

    /// <summary>
    ///     Proves that a command example can state the exit code and the output it expects, that the catalog exposes
    ///     them, and that the examples document and the JSON document show them, while printing one example alone still
    ///     gives exactly its content.
    /// </summary>
    [Fact]
    public void HelpCards_Examples_ExpectedResults_AreReadExposedAndShown()
    {
        // Arrange
        var catalog = CatalogBuilding.Runnable();
        var check = catalog.Find("check")!;

        // Act
        var ok = check.Examples.Single(example => example.Name == "ok");
        var missing = check.Examples.Single(example => example.Name == "missing");
        var text = catalog.RenderExamples(check);
        var json = catalog.RenderExample(check, "missing", new HelpRenderOptions { Format = HelpFormat.Json });
        var alone = catalog.RenderExample(check, "missing");
        var invalid = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(extraFrontMatter: "examples:\n  - name: x\n    kind: command\n    language: shell\n    content: run\n    exit: 300\n    description: D.\n"))));

        // Assert
        Assert.Equal(0, ok.ExitCode);
        Assert.Equal(["Checked 1 file", "No problems"], ok.Expect);
        Assert.Equal(2, missing.ExitCode);
        Assert.Equal(["Cannot open absent.yaml"], missing.Expect);
        Assert.Contains("Expected exit code: 2\nExpected output contains: Cannot open absent.yaml", text, StringComparison.Ordinal);
        Assert.Contains("\"exitCode\":2,\"expect\":[\"Cannot open absent.yaml\"]", json, StringComparison.Ordinal);
        Assert.Equal("demo check absent.yaml", alone);
        Assert.Equal("value-invalid", Assert.Single(invalid.Problems).RuleId);
    }

    /// <summary>
    ///     Proves that a list of cards renders in text and in Markdown without a trailing line feed, that the lines the
    ///     library generates and the body of a card are wrapped at one width in text, and that Markdown is never
    ///     wrapped.
    /// </summary>
    [Fact]
    public void HelpCards_Rendering_CardListsAndWrapping_WrapTextToOneWidth()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var guide = catalog.Find("guide")!;
        var narrow = new HelpRenderOptions { Width = 30 };
        var markdown = new HelpRenderOptions { Format = HelpFormat.Markdown };

        // Act
        var list = catalog.RenderCardList(catalog.Cards);
        var markdownList = catalog.RenderCardList(catalog.Cards, markdown);
        var wrappedIndex = catalog.RenderIndex(narrow);
        var markdownIndex = catalog.RenderIndex(new HelpRenderOptions { Format = HelpFormat.Markdown, Width = 30 });
        var wrappedCard = catalog.Render(guide, narrow);

        // Assert: the list has one aligned line per card, in both formats, with LF only and no trailing line feed
        Assert.Equal(
            "guide             How to set up and use the tool.\n"
            + "guide/setup       Prepare the tool before the first run.\n"
            + "guide/usage       Everyday use of the tool.\n"
            + "reference         Facts about limits and options.\n"
            + "reference/limits  The numbers the tool enforces.",
            list);
        Assert.Equal(list, markdownList);

        // Assert: generated lines wrap at the width in text, never in Markdown
        Assert.NotEqual(catalog.RenderIndex(), wrappedIndex);
        Assert.All(wrappedIndex.Split('\n'), line => Assert.True(line.Length <= 30, line));
        Assert.Equal(catalog.RenderIndex(markdown), markdownIndex);

        // Assert: every line of the narrow card fits the width unless it is one unbreakable word, and the Markdown card
        // keeps its body as written
        Assert.All(wrappedCard.Split('\n'), line => Assert.True(line.Length <= 30 || !line.Trim().Contains(' '), line));
        GoldenFiles.AssertEqual("guide.markdown.expected.txt", catalog.Render(guide, new HelpRenderOptions { Format = HelpFormat.Markdown, Width = 30 }));
    }

    /// <summary>
    ///     Proves that the body of a card is re-flowed after its links are expanded in text only: a command-style card
    ///     fits the default width, while the Markdown card and the JSON body keep the body exactly as written.
    /// </summary>
    [Fact]
    public void HelpCards_Rendering_ExpandedLinks_ReflowInTextOnly()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var guide = catalog.Find("guide")!;
        var command = new HelpRenderOptions { LinkStyle = HelpLinkStyle.Command };

        // Act
        var text = catalog.Render(guide, command);
        var markdown = catalog.Render(guide, new HelpRenderOptions { Format = HelpFormat.Markdown, LinkStyle = HelpLinkStyle.Markdown });
        var json = catalog.Render(guide, new HelpRenderOptions { Format = HelpFormat.Json, LinkStyle = HelpLinkStyle.Command });

        // Assert: the expanded commands made a source line wider than 78, and the text card now fits 78 columns
        Assert.Contains(catalog.FormatBody(guide, command).Split('\n'), line => line.Length > 78);
        Assert.All(text.Split('\n'), line => Assert.True(line.Length <= 78 || !line.Trim().Contains(' '), line));
        Assert.Contains("`simple help guide --example settings`", text, StringComparison.Ordinal);

        // Assert: Markdown and JSON are unchanged byte for byte
        GoldenFiles.AssertEqual("guide.markdown-links.expected.txt", markdown);
        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(catalog.FormatBody(guide, command), document.RootElement.GetProperty("body").GetString());
    }

    /// <summary>
    ///     Proves that the JSON documents follow the contract: one line, ASCII only, version 1, and no null.
    /// </summary>
    [Fact]
    public void HelpCards_JsonContract_Documents_AreOneAsciiLineWithoutNull()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var options = new HelpRenderOptions { Format = HelpFormat.Json, LinkStyle = HelpLinkStyle.Command };
        var guide = catalog.Find("guide")!;
        var documents = new List<string>
        {
            catalog.RenderIndex(options),
            catalog.Render(guide, options),
            catalog.RenderExamples(guide, options),
            catalog.RenderExample(guide, "run", options),
            catalog.RenderSearch("tool", [new("guide", "Guide", "Summary.", "simple", 7, ["title"])], options),
            catalog.RenderCardList(catalog.Cards, options),
        };

        // Act / Assert
        foreach (var json in documents)
        {
            using var document = System.Text.Json.JsonDocument.Parse(json);
            Assert.Equal(1, document.RootElement.GetProperty("helpSchemaVersion").GetInt32());
            Assert.True(document.RootElement.GetProperty("ok").GetBoolean());
            Assert.DoesNotContain("null", json, StringComparison.Ordinal);
            Assert.All(json, character => Assert.True(character is >= ' ' and < '\u007F'));
        }

        Assert.Equal(
            ["index", "card", "examples", "example", "search", "cards"],
            documents.Select(json => System.Text.Json.JsonDocument.Parse(json).RootElement.GetProperty("kind").GetString()));
    }

    /// <summary>
    ///     Proves that many threads can render from one catalog at the same time with consistent results and that the
    ///     callbacks of the caller are counted, not serialized.
    /// </summary>
    [Fact]
    public void HelpCards_ThreadSafety_ParallelRendering_IsConsistent()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var guide = catalog.Find("guide")!;
        var expectedText = catalog.Render(guide);
        var expectedJson = catalog.Render(guide, new HelpRenderOptions { Format = HelpFormat.Json });
        var linkCalls = 0;
        var linkOptions = new HelpRenderOptions
        {
            LinkFormatter = link =>
            {
                Interlocked.Increment(ref linkCalls);
                return link.CardId ?? "local";
            },
        };
        var inconsistent = 0;

        // Act
        Parallel.For(0, 40, _ =>
        {
            var view = catalog.Where(card => card.Id != "reference");
            var text = catalog.Render(guide);
            var json = catalog.Render(guide, new HelpRenderOptions { Format = HelpFormat.Json });
            var viewText = view.Render(guide, linkOptions);
            if (text != expectedText || json != expectedJson || viewText.Length == 0 || catalog.RenderIndex().Length == 0)
            {
                Interlocked.Increment(ref inconsistent);
            }
        });

        // Assert: every render by every worker called the callback for the same visible links and labels
        Assert.Equal(0, inconsistent);
        Assert.True(linkCalls > 0);
        Assert.Equal(0, linkCalls % 40);
    }

    /// <summary>
    ///     Proves that the public types and members of the library are exactly the part of the frozen surface of the
    ///     specification that this release implements, so that nothing else becomes public by accident, and that the
    ///     experimental types and members carry their diagnostic id.
    /// </summary>
    [Fact]
    public void HelpCards_PublicApi_ExportedTypes_MatchTheFrozenSurface()
    {
        // Arrange: the surface of the specification, which this release implements entirely
        string[] expected =
        [
            "DemaConsulting.HelpCards.Catalog.HelpCard: Aliases, Body, ChildIds, Culture, Examples, Extensions, Id, LocalId, Name, ParentId, SeeAlsoIds, SourceName, Summary, Tags, Title",
            "DemaConsulting.HelpCards.Catalog.HelpCatalog: Cards, Create, Culture, Diagnostics, Filter, FilterSource [HELPCARDS001], Find, FindExample, FindExamples, FormatBody, GetChildren, GetSeeAlso, Render, RenderCardList, RenderExample, RenderExamples, RenderIndex, RenderSearch, Resolve, Roots, Search, Sources, Suggest, TagNames, Where, Without",
            "DemaConsulting.HelpCards.Catalog.HelpCatalogException: Problems",
            "DemaConsulting.HelpCards.Catalog.HelpExample: CommandKind, Content, Description, ExitCode, Expect, FileName, Kind, Language, Name, SnippetKind, SourceKind, SourceName",
            "DemaConsulting.HelpCards.Catalog.HelpExampleReference: CardId, Example",
            "DemaConsulting.HelpCards.Catalog.HelpLink: CardId, ExampleCardId, ExampleName, SourceName, Text, Title",
            "DemaConsulting.HelpCards.Catalog.HelpPathResolution: Card, ParentId, Suggestion, UnknownSegment, ValidNames",
            "DemaConsulting.HelpCards.Catalog.HelpProblem: .ctor, File, Line, Message, RuleId, Severity, SourceName",
            "DemaConsulting.HelpCards.Catalog.HelpSearchOptions: .ctor, MaxResults, Sources, Tags",
            "DemaConsulting.HelpCards.Catalog.HelpSearchResult: Id, IsWeak, MatchedOn, Score, SourceName, Summary, Title",
            "DemaConsulting.HelpCards.Catalog.HelpSeverity: Error, Info, Warning",
            "DemaConsulting.HelpCards.Catalog.HelpSourceInfo: Language, Mount, Name, Schema, Summary, Title",
            "DemaConsulting.HelpCards.Composition.HelpCatalogBuilder: AddMountedSource, AddSource, Culture, ExpectedRoots, TagVocabulary, ToolName, ToolVersion",
            "DemaConsulting.HelpCards.Integration.HelpAgentErrorKind: Ambiguous, InternalError, InvalidArguments, None, NotFound",
            "DemaConsulting.HelpCards.Integration.HelpAgentResult: ErrorKind, IsError, NextOffset, Text",
            "DemaConsulting.HelpCards.Integration.HelpAgentTool: Create, Description, Invoke, InvokeResult, Name, ParametersSchema",
            "DemaConsulting.HelpCards.Integration.HelpAgentToolOptions: .ctor, Description, IndexDepth, MaxOutputChars, MaxResults, Name, ToolName",
            "DemaConsulting.HelpCards.Integration.HelpCli: Create, Footer, Run, TryRun",
            "DemaConsulting.HelpCards.Integration.HelpCliAnswer: .ctor, ExitCode, Text",
            "DemaConsulting.HelpCards.Integration.HelpCliError: Candidates, Code, FormatHint, Hint, Message, Width",
            "DemaConsulting.HelpCards.Integration.HelpCliExitCodes: .ctor, InternalError, Success, UsageError",
#if NET
            "DemaConsulting.HelpCards.Integration.HelpCliOptions: .ctor, CatalogFactory, CommandTemplate, ConfigureCatalog, DefaultWidth, EnableLanguageOption [HELPCARDS002], Error, ErrorProvider, ExitCodes, FallbackResolver, GetCatalogConfiguration, IndexPreamble, IndexSections, JsonEnvelope, JsonError, Output, OutputProvider, OutputWidthProvider [HELPCARDS003], TextError, ToolName, UsageLines, Verb, Version",
#else
            "DemaConsulting.HelpCards.Integration.HelpCliOptions: .ctor, CatalogFactory, CommandTemplate, ConfigureCatalog, DefaultWidth, EnableLanguageOption [HELPCARDS002], Error, ErrorProvider, ExitCodes, FallbackResolver, GetCatalogConfiguration, IndexPreamble, IndexSections, Output, OutputProvider, OutputWidthProvider [HELPCARDS003], TextError, ToolName, UsageLines, Verb, Version",
#endif
            "DemaConsulting.HelpCards.Integration.HelpCliSection: .ctor, Heading, Lines",
            "DemaConsulting.HelpCards.Loading.HelpSource: FromAssembly, FromFiles, Imports, WithName, WithTokens",
            "DemaConsulting.HelpCards.Presentation.HelpFormat: Json, Markdown, Text",
            "DemaConsulting.HelpCards.Presentation.HelpLinkStyle: Command, Markdown, Plain",
#if NET
            "DemaConsulting.HelpCards.Presentation.HelpRenderOptions: .ctor, CommandTemplate, Format, IncludeAliases, IncludeExampleContent, IncludeTags, JsonEnvelope, LinkFormatter, LinkStyle, Width",
#else
            "DemaConsulting.HelpCards.Presentation.HelpRenderOptions: .ctor, CommandTemplate, Format, IncludeAliases, IncludeExampleContent, IncludeTags, LinkFormatter, LinkStyle, Width",
#endif
            "DemaConsulting.HelpCards.Testing.ExampleCommandLine: TryParse",
            "DemaConsulting.HelpCards.Testing.HelpCardMarkdown [HELPCARDS007]: Bullets, GetSection, Headings",
            "DemaConsulting.HelpCards.Testing.HelpCardValidator: AssertValid, CompareToDirectory [HELPCARDS004], Validate",
            "DemaConsulting.HelpCards.Testing.HelpExampleInvocation: Arguments, Card, Example, WorkingDirectory",
            "DemaConsulting.HelpCards.Testing.HelpExampleOutcome: .ctor, ExitCode, Output",
            "DemaConsulting.HelpCards.Testing.HelpExampleRunReport: AssertSucceeded, CommandsRun, Problems, Succeeded",
            "DemaConsulting.HelpCards.Testing.HelpExampleRunner: Materialize [HELPCARDS005], Run",
            "DemaConsulting.HelpCards.Testing.HelpExamples: Enumerate",
            "DemaConsulting.HelpCards.Testing.HelpValidationOptions: .ctor, MaxCardChars, MaxFenceLineLength, MaxLineLength, MaxRootIndexChars, MaxRootSummaryChars, MaxSummaryChars, RequireExternalSources [HELPCARDS006], Rules, WarningsAreErrors",
            "DemaConsulting.HelpCards.Testing.IHelpCardRule: Check"
        ];

        // Act
        var actual = DescribePublicSurface(typeof(HelpCatalog).Assembly).ToList();

        // Assert
        Assert.Equal(expected, actual);
    }

    /// <summary>
    ///     Describes every exported type with the names of its public members, without the members that the compiler
    ///     writes for records and for properties. An experimental type or member is followed by its diagnostic id in
    ///     brackets.
    /// </summary>
    /// <param name="assembly">The assembly.</param>
    /// <returns>One line per exported type in ordinal order of the type name.</returns>
    private static IEnumerable<string> DescribePublicSurface(Assembly assembly)
    {
        var generated = new HashSet<string>(StringComparer.Ordinal) { "Equals", "GetHashCode", "ToString", "Deconstruct", "<Clone>$", "value__" };
        foreach (var type in assembly.GetExportedTypes().OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            var members = type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .Where(member => member is not MethodBase { IsSpecialName: true } || member is ConstructorInfo)
                .Where(member => !generated.Contains(member.Name))
                .Select(member => Mark(member, member.Name))
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal);
            yield return $"{Mark(type, type.FullName!)}: {string.Join(", ", members)}";
        }
    }

    /// <summary>
    ///     Writes the name of a type or member, followed by its experimental diagnostic id in brackets when it has one.
    /// </summary>
    /// <param name="member">The type or member.</param>
    /// <param name="name">The name to write.</param>
    /// <returns>The name, marked when the type or member is experimental.</returns>
    private static string Mark(MemberInfo member, string name)
    {
        var experimental = member.GetCustomAttribute<ExperimentalAttribute>();
        return experimental is null ? name : $"{name} [{experimental.DiagnosticId}]";
    }

    /// <summary>
    ///     Proves that rendering twice gives equal output whatever the current culture of the machine is.
    /// </summary>
    [Fact]
    public void HelpCards_Determinism_RenderTwice_IsEqualRegardlessOfCurrentCulture()
    {
        // Arrange
        var original = CultureInfo.CurrentCulture;
        static string Describe(HelpCatalog catalog)
        {
            var guide = catalog.Find("guide")!;
            return string.Join(
                "\n=====\n",
                catalog.Render(guide),
                catalog.Render(guide, new HelpRenderOptions { Format = HelpFormat.Markdown, LinkStyle = HelpLinkStyle.Markdown }),
                catalog.Render(guide, new HelpRenderOptions { Format = HelpFormat.Json }),
                catalog.RenderIndex(),
                catalog.RenderExamples(guide));
        }

        try
        {
            // Act
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var first = Describe(CatalogBuilding.Simple());
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var second = Describe(CatalogBuilding.Simple());

            // Assert
            Assert.Equal(first, second);
            Assert.DoesNotContain('\r', first);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>
    ///     Proves that the validator accepts the embedded simple source, reports a defective source as problems
    ///     without throwing, and fails an assertion with one exception for the errors.
    /// </summary>
    [Fact]
    public void HelpCards_Validation_SourcesAndCatalogs_ReportProblemsAndAssert()
    {
        // Arrange: a valid embedded source and a source with a broken link and a summary that is too long
        var valid = CatalogBuilding.Fixture("simple", new Dictionary<string, string> { ["limit"] = "42" });
        var broken = HelpSource.FromFiles(
            SourceReading.Files(("a.md", SourceReading.Card(body: "See [[missing]].")), ("b.md", SourceReading.Card(summary: new string('x', 90)))),
            "test");
        var longSummary = HelpSource.FromFiles(SourceReading.Files(("b.md", SourceReading.Card(summary: new string('x', 90)))), "test");
        var wide = HelpSource.FromFiles(SourceReading.Files(("c.md", SourceReading.Card(body: $"```text\n{new string('c', 100)}\n```"))), "test");

        // Act
        var validProblems = HelpCardValidator.Validate(valid);
        var errors = HelpCardValidator.Validate(broken);
        var warnings = HelpCardValidator.Validate(longSummary);
        var exception = Assert.Throws<HelpCatalogException>(() => HelpCardValidator.AssertValid(broken));
        var proseLimitOnly = HelpCardValidator.Validate(wide, new HelpValidationOptions { MaxLineLength = 40 });
        var withFenceLimit = HelpCardValidator.Validate(wide, new HelpValidationOptions { MaxLineLength = 40, MaxFenceLineLength = 120 });

        // Assert
        Assert.Empty(validProblems);
        Assert.Equal("link-target", Assert.Single(errors).RuleId);
        Assert.Equal(HelpSeverity.Warning, Assert.Single(warnings).Severity);
        Assert.Equal(errors, exception.Problems);
        HelpCardValidator.AssertValid(CatalogBuilding.Create(longSummary));

        // A long line of a fenced block is a warning of the line limit and is accepted with a fence limit of its own
        Assert.Equal("line-length", Assert.Single(proseLimitOnly).RuleId);
        Assert.Empty(withFenceLimit);
    }

    /// <summary>
    ///     Proves that examples are enumerated with their cards and that command examples parse into the arguments
    ///     an adopter would pass to its own entry point.
    /// </summary>
    [Fact]
    public void HelpCards_Validation_Examples_AreEnumeratedAndCommandsParsed()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();

        // Act
        var all = HelpExamples.Enumerate(catalog).ToList();
        var commands = HelpExamples.Enumerate(catalog, [HelpExample.CommandKind]).ToList();
        var command = commands[0];
        var parsed = ExampleCommandLine.TryParse(command.Example.Content, "simple", out var arguments, out var error);
        var rejected = ExampleCommandLine.TryParse("simple run | more", "simple", out _, out var rejection);

        // Assert
        Assert.Equal(catalog.Cards.Sum(card => card.Examples.Count), all.Count);
        Assert.Equal(2, commands.Count);
        Assert.Equal("guide", command.Card.Id);
        Assert.True(parsed, error);
        Assert.Equal(["run", "input.txt"], arguments);
        Assert.False(rejected);
        Assert.Contains("shell operator '|'", rejection);
    }

    /// <summary>
    ///     Proves that a product can run every command example of its catalog through its own delegate: the source
    ///     examples are saved, the commands run in order with the arguments after the tool name, the stated exit codes
    ///     and output are compared, every difference is reported, and the library starts no process itself.
    /// </summary>
    [Fact]
    public void HelpCards_Validation_RunExamples_MaterializesRunsAndReportsMismatches()
    {
        // Arrange: the runnable fixture, whose commands state their results
        var catalog = CatalogBuilding.Runnable();
        var arguments = new List<string>();

        // Act: a correct run, then a run in which one command exits with another code and another prints other text
        var correct = HelpExampleRunner.Run(catalog, invocation =>
        {
            arguments.Add(string.Join(' ', invocation.Arguments));
            Assert.True(File.Exists(Path.Join(invocation.WorkingDirectory, "notes.txt")) || invocation.Card.Id == "check/details");
            return invocation.Example.Name switch
            {
                "ok" => new HelpExampleOutcome(0, "Checked 1 file\r\nNo problems\r\n"),
                "missing" => new HelpExampleOutcome(2, "Cannot open absent.yaml"),
                _ => new HelpExampleOutcome(0, "Verbose output for demo"),
            };
        });
        var broken = HelpExampleRunner.Run(catalog, invocation => invocation.Example.Name switch
        {
            "ok" => new HelpExampleOutcome(0, "Checked 1 file\nNo problems"),
            "missing" => new HelpExampleOutcome(0, "Cannot open absent.yaml"),
            _ => new HelpExampleOutcome(0, "Something else"),
        });

        // Assert
        Assert.Equal(3, correct.CommandsRun);
        correct.AssertSucceeded();
        Assert.Equal(["check check/config.yaml", "check absent.yaml", "check --verbose check/config.yaml"], arguments);
        Assert.Equal(["example-exit-code", "example-output"], broken.Problems.Select(problem => problem.RuleId));
        var exception = Assert.Throws<HelpCatalogException>(broken.AssertSucceeded);
        Assert.Equal(broken.Problems, exception.Problems);
    }

    /// <summary>
    ///     Proves that the Markdown helpers read headings, sections, and bullets, ignoring fenced blocks.
    /// </summary>
    [Fact]
    public void HelpCards_Validation_MarkdownHelpers_ReadHeadingsSectionsAndBullets()
    {
        // Arrange
        var body = "## Items\n\n- First: one.\n- Second: two.\n\n```text\n## Hidden\n```\n\n## Other\n\nText.";

        // Act
        var headings = HelpCardMarkdown.Headings(body);
        var bullets = HelpCardMarkdown.Bullets(body, "Items");
        var section = HelpCardMarkdown.GetSection(body, "Other");

        // Assert
        Assert.Equal(["Items", "Other"], headings);
        Assert.Equal(["First: one.", "Second: two."], bullets);
        Assert.Equal("Text.", section);
    }

    /// <summary>
    ///     Proves that embedded resources and a directory on disk are compared in both directions.
    /// </summary>
    [Fact]
    public void HelpCards_Validation_CompareToDirectory_ReportsFilesOnOneSideOnly()
    {
        // Arrange: a directory with every embedded file of the simple source, one of them removed and one added
        var assembly = typeof(HelpCardsTests).Assembly;
        const string prefix = "DemaConsulting.HelpCards.Tests.Help/simple/Help/";
        var source = CatalogBuilding.Fixture("simple");
        using var directory = new TemporaryDirectory();
        foreach (var resourceName in assembly.GetManifestResourceNames())
        {
            var path = resourceName.Replace('\\', '/');
            if (!path.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            using var stream = assembly.GetManifestResourceStream(resourceName)!;
            using var reader = new StreamReader(stream, System.Text.Encoding.UTF8);
            directory.Write(path[prefix.Length..], reader.ReadToEnd());
        }

        File.Delete(Path.Join(directory.FullPath, "guide.md"));
        directory.Write("added.md", "text");

        // Act
        var problems = HelpCardValidator.CompareToDirectory(source, directory.FullPath);

        // Assert
        Assert.Equal(["added.md", "guide.md"], problems.Select(problem => problem.File));
        Assert.All(problems, problem => Assert.Equal("resources-mismatch", problem.RuleId));
    }

    /// <summary>
    ///     Proves that search ranks the cards of a twelve-card catalog exactly as the golden report pins, whatever the
    ///     current culture of the machine is.
    /// </summary>
    [Fact]
    public void HelpCards_Search_BigFixture_MatchesRankingGolden()
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("big"));
        var original = CultureInfo.CurrentCulture;

        try
        {
            // Act: the Turkish culture changes the case of the letter i, which must not change a ranking
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
            var report = RankingReport.Describe(catalog);

            // Assert
            GoldenFiles.AssertEqual("cli", "ranking.expected.txt", report);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    /// <summary>
    ///     Proves that a search finds a card by an inflected word and by a word of its body text, and marks a card found
    ///     only by its body as a weak match.
    /// </summary>
    [Fact]
    public void HelpCards_Search_InflectedAndBodyWords_FindCardsAndFlagWeakMatches()
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("search"));

        // Act
        var inflected = catalog.Search("suppressing");
        var body = catalog.Search("mappings");

        // Assert
        Assert.Equal(("suppression", false), (inflected[0].Id, inflected[0].IsWeak));
        Assert.Equal(("test-linking", true), (body[0].Id, body[0].IsWeak));
        Assert.Equal(["body"], body[0].MatchedOn);
    }

    /// <summary>
    ///     Proves that a question in natural language ranks the card it names first and strong: connective words are
    ///     ignored, and a card is not weak because a word of the question is missing from it.
    /// </summary>
    [Fact]
    public void HelpCards_Search_NaturalLanguageQuestion_FindsTheNamedCardFirstAndStrong()
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("search"));

        // Act
        var wrap = catalog.Search("how should I wrap lines between paragraphs");
        var pdf = catalog.Search("pdf of the mappings");

        // Assert
        Assert.Equal(("wrapping", false), (wrap[0].Id, wrap[0].IsWeak));
        Assert.Equal(("evidence", false), (pdf[0].Id, pdf[0].IsWeak));
    }

    /// <summary>
    ///     Proves that a search keeps the card that matches every word of a query when many cards match only a word that
    ///     most cards share, and that such a word does not make those cards strong, for the catalog and for the
    ///     knowledge tool.
    /// </summary>
    [Fact]
    public void HelpCards_Search_GenericWordQuery_KeepsTheCardThatMatchesEveryWord()
    {
        // Arrange: render is on every card, turbulence on one
        var catalog = CatalogBuilding.GenericTitlesAndOneFullMatch();
        var tool = HelpAgentTool.Create(catalog);

        // Act
        var results = catalog.Search("render turbulence");
        var answer = tool.Invoke("{\"query\":\"render turbulence\"}");

        // Assert: every result is weak, so the reply is one group that says so, with the full match first
        Assert.Equal("supported", results[0].Id);
        Assert.All(results, result => Assert.True(result.IsWeak));
        Assert.StartsWith(
            "Cards matching 'render turbulence':\n\n**No strong matches; possibly related:**\nsupported",
            answer,
            StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a result that ranks below a weak result is weak too, so that the text list keeps the rank order and
    ///     splits cleanly into the strong results and the possibly related ones, and that the JSON weak flags agree.
    /// </summary>
    [Fact]
    public void HelpCards_Search_ResultBelowAWeakResult_IsWeakInEveryFormat()
    {
        // Arrange: top names alpha in its title; body has every word in its body only; title names gamma in its title
        var catalog = CatalogBuilding.FromFiles(
            ("top.md", SourceReading.Card(title: "Alpha", summary: "The top card.", body: "Beta and gamma.")),
            ("body.md", SourceReading.Card(title: "Plain", summary: "The body card.", body: "Alpha, beta, and gamma.")),
            ("title.md", SourceReading.Card(title: "Gamma", summary: "The title card.")));

        // Act
        var results = catalog.Search("alpha beta gamma");
        var text = catalog.RenderSearch("alpha beta gamma", results);
        var json = catalog.RenderSearch("alpha beta gamma", results, new HelpRenderOptions { Format = HelpFormat.Json });

        // Assert: the title card matched its metadata but ranks below the weak body card, so it is possibly related
        Assert.Equal([("top", false), ("body", true), ("title", true)], results.Select(result => (result.Id, result.IsWeak)));
        Assert.Equal("top    The top card.\n\nPossibly related:\nbody   The body card.\ntitle  The title card.", text);
        using var document = System.Text.Json.JsonDocument.Parse(json);
        Assert.Equal(
            [false, true, true],
            document.RootElement.GetProperty("results").EnumerateArray().Select(result => result.GetProperty("weak").GetBoolean()));
    }

    /// <summary>
    ///     Proves that a search is limited by count, source, and tag, and never returns a card that a view hides.
    /// </summary>
    [Fact]
    public void HelpCards_Search_LimitsAndViews_RestrictResults()
    {
        // Arrange: the twelve-card catalog and a catalog of two mounted libraries
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("big"));
        var libraries = MountedLibraries();

        // Act
        var everything = catalog.Search("program", new HelpSearchOptions { MaxResults = 20 });
        var limited = catalog.Search("program", new HelpSearchOptions { MaxResults = 2 });
        var tagged = catalog.Search("program", new HelpSearchOptions { MaxResults = 20, Tags = ["quality"] });
        var fromSource = libraries.Search("draw", new HelpSearchOptions { Sources = ["lib-b"] });
        var hidden = catalog.Without(["build"]).Search("build", new HelpSearchOptions { MaxResults = 20 });

        // Assert: the count limit keeps the best results, the tag limit keeps only tagged cards, and the source limit
        // keeps only the cards of that source
        Assert.True(everything.Count > 2);
        Assert.Equal(everything.Take(2).Select(result => result.Id), limited.Select(result => result.Id));
        Assert.NotEmpty(tagged);
        Assert.All(tagged, result => Assert.Contains("quality", catalog.Find(result.Id)!.Tags));
        Assert.Contains(everything, result => !catalog.Find(result.Id)!.Tags.Contains("quality"));
        Assert.Equal("lib-b/chart", fromSource[0].Id);
        Assert.All(fromSource, result => Assert.Equal("lib-b", result.SourceName));
        Assert.Contains(libraries.Search("draw"), result => result.SourceName == "lib-a");

        // Assert: a card that a view hides is not found
        Assert.DoesNotContain(hidden, result => result.Id == "build");
        Assert.Contains(catalog.Search("build"), result => result.Id == "build");
    }

    /// <summary>
    ///     Proves that a word that was not found gets the closest names, aliases, and ids of visible cards, that a
    ///     failed path suggests the global id of the closest card anywhere in the catalog, that the start of a name is
    ///     completed even when it is too far for a typo, and that an unknown word after a valid path suggests the longest
    ///     valid prefix rather than a cousin of it.
    /// </summary>
    [Fact]
    public void HelpCards_Suggestions_UnknownNames_SuggestClosest()
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("big"));

        // Act
        var name = catalog.Suggest("built");
        var alias = catalog.Suggest("shop");
        var id = catalog.Suggest("deploy/rollbacks");
        var path = catalog.Resolve("deploy stagings");

        // Assert
        Assert.Equal("build", name[0]);
        Assert.Equal(["ship"], alias);
        Assert.Equal(["deploy/rollback"], id);
        Assert.Equal("deploy/staging", path.Suggestion);
        Assert.Equal("deploy/rollback", catalog.Resolve("rollback").Suggestion);
        Assert.Equal("deploy/rollback", catalog.Resolve("deploy roll").Suggestion);
        Assert.Equal(["rollback", "deploy/rollback"], catalog.Suggest("roll").Take(2));
        Assert.Empty(catalog.Suggest("qqqqqqqq"));
        Assert.Equal("diagram/chart/settings", CatalogBuilding.Diagrams().Resolve("diagram chart settings more").Suggestion);
    }

    /// <summary>
    ///     Proves that a tool answers the help verb with the helper and leaves every other command alone, without ever
    ///     creating its catalog for those.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_HelpVerb_RunsHelpAndLeavesOtherCommandsAlone()
    {
        // Arrange
        var harness = new CliHarness(factory: _ => throw new InvalidOperationException("No catalog is needed."));
        var simple = new CliHarness(CatalogBuilding.Simple());

        // Act
        string[][] commands = [[], ["--help"], ["build"]];
        var others = commands.Select(args => harness.Cli.TryRun(args, out _)).ToList();
        var handled = simple.Cli.TryRun(["help", "guide"], out var exitCode);

        // Assert
        Assert.All(others, Assert.False);
        Assert.Equal("Run 'tool help' for topics and examples.", harness.Cli.Footer);
        Assert.Equal(0, harness.FactoryCalls);
        Assert.True(handled);
        Assert.Equal(0, exitCode);
        GoldenFiles.AssertEqual("cli", "card.text.expected.txt", simple.Output.ToString().TrimEnd('\n'));
    }

    /// <summary>
    ///     Proves that the options of the help command select the index, a card, examples, an example, a search, and a
    ///     tag listing, in text, Markdown, and JSON, as the golden files record.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_Options_SelectModesAndFormats()
    {
        // Arrange
        var simple = new CliHarness(CatalogBuilding.Simple(), usage: ["tool [options]", "tool help [PATH]"]);
        var examples = new CliHarness(CatalogBuilding.Simple());
        var search = new CliHarness(CatalogBuilding.Create(CatalogBuilding.Fixture("big")));
        var tags = new CliHarness(CatalogBuilding.Create(CatalogBuilding.Fixture("big")));
        var markdown = new CliHarness(CatalogBuilding.Simple());
        var example = new CliHarness(CatalogBuilding.Simple());

        // Act
        simple.Run("--json");
        examples.Run("guide", "--examples");
        search.Run("--search", "build", "--json");
        tags.Run("--tag", "quality", "--json");
        markdown.Run("guide", "--format", "markdown");
        example.Run("guide", "--example", "check");

        // Assert
        GoldenFiles.AssertEqual("cli", "index.expected.json", simple.Output.ToString().TrimEnd('\n'));
        GoldenFiles.AssertEqual("cli", "examples.text.expected.txt", examples.Output.ToString().TrimEnd('\n'));
        GoldenFiles.AssertEqual("cli", "search.expected.json", search.Output.ToString().TrimEnd('\n'));
        GoldenFiles.AssertEqual("cli", "tags.expected.json", tags.Output.ToString().TrimEnd('\n'));
        Assert.StartsWith("# Guide\n\nHow to set up and use the tool.\n\n", markdown.Output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("**Tags:**", markdown.Output.ToString(), StringComparison.Ordinal);
        Assert.Equal("simple --version", example.Output.ToString().TrimEnd('\n'));
    }

    /// <summary>
    ///     Proves that a person who asks the help command for help with <c>--help</c> or <c>-h</c> gets the index, and
    ///     that a search of several words needs no quotes.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_HelpOption_PrintsIndex()
    {
        // Arrange
        var help = new CliHarness(CatalogBuilding.Simple());
        var shortHelp = new CliHarness(CatalogBuilding.Simple());
        var search = new CliHarness(CatalogBuilding.Simple());

        // Act
        var helpCode = help.Cli.TryRun(["help", "--help"], out var helpExit);
        var shortCode = shortHelp.Cli.TryRun(["help", "-h"], out var shortExit);
        var searchCode = search.Run("--search", "limits", "enforces");

        // Assert
        Assert.True(helpCode && shortCode);
        Assert.Equal((0, 0, 0), (helpExit, shortExit, searchCode));
        Assert.Equal(help.Output.ToString(), shortHelp.Output.ToString());
        Assert.StartsWith("Help topics (tool help <topic>):\n", help.Output.ToString(), StringComparison.Ordinal);
        Assert.StartsWith("Help cards matching 'limits enforces' (tool help <topic>):\nreference limits", search.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the options that cannot be combined are usage errors that name the pair, that the options that
    ///     may be combined are accepted, and that <c>--source</c> restricts the index, a search, and a tag listing.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_OptionRules_RejectConflictsAndFilterBySource()
    {
        // Arrange
        var simple = CatalogBuilding.Simple();
        var libraries = MountedLibraries();
        (string[] Arguments, string Message)[] conflicts =
        [
            (["guide", "--examples", "--tag", "x"], "Options '--examples' and '--tag' cannot be combined."),
            (["guide", "--examples", "--all"], "Options '--examples' and '--all' cannot be combined."),
            (["guide", "--examples", "--example", "check"], "Options '--examples' and '--example' cannot be combined."),
            (["guide", "--example", "check", "--search", "x"], "Options '--example' and '--search' cannot be combined."),
            (["--search", "x", "--all"], "Options '--search' and '--all' cannot be combined."),
            (["--tag", "tutorial", "--all"], "Options '--tag' and '--all' cannot be combined."),
            (["guide", "--tag", "tutorial"], "Option '--tag' cannot be used with a card path."),
            (["guide", "--source", "test"], "Option '--source' cannot be used with a card path."),
            (["guide", "--all"], "Option '--all' cannot be used with a card path."),
        ];

        // Act
        var conflicting = conflicts.Select(conflict =>
        {
            var harness = new CliHarness(simple);
            return (Code: harness.Run(conflict.Arguments), Error: harness.Error.ToString().TrimEnd('\n'), Output: harness.Output.ToString());
        }).ToList();
        var bySource = new CliHarness(libraries);
        var bySourceCode = bySource.Run("--source", "lib-b");
        var searched = new CliHarness(libraries);
        var searchedCode = searched.Run("--search", "draw", "--source", "lib-b");
        var tagged = new CliHarness(libraries);
        var taggedCode = tagged.Run("--search", "draw", "--tag", "reference");
        var unknown = new CliHarness(libraries);
        var unknownCode = unknown.Run("--source", "nope");

        // Assert: every conflict exits 2 with its message on the error output and nothing on the output
        Assert.All(conflicting, result => Assert.Equal((2, string.Empty), (result.Code, result.Output)));
        Assert.Equal(
            conflicts.Select(conflict => "Error: " + conflict.Message),
            conflicting.Select(result => result.Error));

        // Assert: a search may be combined with a tag or a source, and a source restricts the index and the search
        Assert.Equal((0, 0, 0), (bySourceCode, searchedCode, taggedCode));
        Assert.Contains("lib-b  Chart cards", bySource.Output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("lib-a", bySource.Output.ToString(), StringComparison.Ordinal);
        Assert.Equal(
            "Help cards matching 'draw' (tool help <topic>):\nlib-b chart  Draw a chart in the blue palette.\n\nPossibly related:\n"
                + "lib-b        Chart cards of the second fixture library.",
            searched.Output.ToString().TrimEnd('\n'));
        Assert.Contains("\nlib-a shapes  Draw circles and rectangles.", tagged.Output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("chart", tagged.Output.ToString(), StringComparison.Ordinal);
        Assert.Equal(2, unknownCode);
        Assert.Contains("Unknown help source 'nope'.\nKnown sources: lib-a, lib-b, app.", unknown.Error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that wrong arguments and unknown names exit with 2, a defective catalog exits with 70, and the error is
    ///     written to the channel of the format.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_Failures_UseExitCodes()
    {
        // Arrange
        var broken = HelpSource.FromFiles(SourceReading.Files(("a.md", SourceReading.Card(body: "See [[missing]]."))), "test");
        var unknown = new CliHarness(CatalogBuilding.Simple());
        var json = new CliHarness(CatalogBuilding.Simple());
        var defective = new CliHarness(factory: _ => CatalogBuilding.Create(broken));

        // Act
        var unknownCode = unknown.Run("guide", "usages");
        var jsonCode = json.Run("guide", "setups", "--json");
        var defectiveCode = defective.Run("--json");

        // Assert
        Assert.Equal((2, 2, 70), (unknownCode, jsonCode, defectiveCode));
        GoldenFiles.AssertEqual("cli", "notfound.text.expected.txt", unknown.Error.ToString().TrimEnd('\n'));
        GoldenFiles.AssertEqual("cli", "notfound.expected.json", json.Output.ToString().TrimEnd('\n'));
        Assert.Contains("\"code\":\"catalog-error\"", defective.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the tool name and the version are set once in the options of the help command, reach the cards and
    ///     the JSON documents, and that the tests of the tool can validate exactly the catalog that the command builds.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_Configuration_ToolNameAndVersionAreSetOnce()
    {
        // Arrange
        var output = new StringWriter();
        var options = new HelpCliOptions
        {
            ToolName = "mytool",
            Version = "3.1",
            ConfigureCatalog = (builder, culture) => builder.AddSource(
                CatalogBuilding.Fixture("simple", new Dictionary<string, string> { ["limit"] = "42" })),
            Output = output,
        };
        var cli = HelpCli.Create(options);

        // Act
        var card = cli.Run(["guide"]);
        var json = cli.Run(["--json"]);
        var problems = HelpCardValidator.Validate(options.GetCatalogConfiguration());

        // Assert: one setting is the token of the cards, the command of the links, and the version of the JSON
        Assert.Equal((0, 0), (card, json));
        // The text format re-flows the body, so the sentence is read with its line breaks as spaces
        Assert.Contains("Version 3.1 of mytool accepts", output.ToString().Replace('\n', ' '), StringComparison.Ordinal);
        Assert.Contains("Start with `mytool help guide setup`", output.ToString(), StringComparison.Ordinal);
        Assert.Contains("\"version\":\"3.1\"", output.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(problems, problem => problem.Severity == HelpSeverity.Error);
        Assert.Throws<ArgumentException>(() => HelpCli.Create(new HelpCliOptions
        {
            ToolName = "mytool",
            ConfigureCatalog = options.ConfigureCatalog,
            CatalogFactory = _ => CatalogBuilding.Simple(),
        }));
    }

#if NET
    /// <summary>
    ///     Proves that a tool with an established JSON contract uses the help command end to end: its envelope wraps every
    ///     document, its error shape is written inside that envelope, its exit code is used for every failure, and the
    ///     answers still go to the writers the host gave.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_ToolContract_EnvelopeErrorBodyAndExitCodesFollowTheTool()
    {
        // Arrange
        using var output = new StringWriter();
        using var errors = new StringWriter();
        var cli = HelpCli.Create(new HelpCliOptions
        {
            ToolName = "tool",
            ConfigureCatalog = (builder, culture) => builder.AddSource(
                CatalogBuilding.Fixture("simple", new Dictionary<string, string> { ["limit"] = "42" })),
            OutputProvider = () => output,
            ErrorProvider = () => errors,
            JsonEnvelope = ToolContract.Envelope,
            JsonError = ToolContract.ErrorBody,
            ExitCodes = ToolContract.ExitCodes,
        });

        // Act
        var handledCard = cli.TryRun(["help", "guide", "--json"], out var cardCode);
        var cardDocument = output.ToString();
        output.GetStringBuilder().Clear();
        var handledUsage = cli.TryRun(["help", "--json", "--search", "a", "--examples"], out var usageCode);
        var usageDocument = output.ToString();
        var handledText = cli.TryRun(["help", "nothing"], out var textCode);

        // Assert
        Assert.True(handledCard && handledUsage && handledText);
        Assert.Equal((0, 1, 1), (cardCode, usageCode, textCode));
        Assert.StartsWith("{\"schemaVersion\":2,\"ok\":true,\"command\":\"help\",\"kind\":\"card\",", cardDocument, StringComparison.Ordinal);
        Assert.Equal(
            "{\"schemaVersion\":2,\"ok\":false,\"command\":\"help\",\"kind\":\"error\","
                + "\"error\":{\"code\":\"usage-error\",\"message\":\"Options '--examples' and '--search' cannot be combined.\"}}\n",
            usageDocument);
        Assert.StartsWith("Error: Unknown help card 'nothing'.", errors.ToString(), StringComparison.Ordinal);
    }
#endif

    /// <summary>
    ///     Proves that the help command of a tool that sets none of the contract settings keeps the default envelope,
    ///     the default error body, and the exit codes 0, 2, and 70.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_ToolContract_UnsetKeepsTheDefaultDocumentsAndExitCodes()
    {
        // Arrange
        var broken = HelpSource.FromFiles(SourceReading.Files(("a.md", SourceReading.Card(body: "See [[missing]]."))), "test");
        var harness = new CliHarness(CatalogBuilding.Simple());
        var defective = new CliHarness(factory: _ => CatalogBuilding.Create(broken));

        // Act
        var success = harness.Run("guide", "--json");
        var usage = harness.Run("--json", "--search", "a", "--examples");
        var internalError = defective.Run("--json");

        // Assert
        Assert.Equal((0, 2, 70), (success, usage, internalError));
        Assert.StartsWith("{\"helpSchemaVersion\":1,\"ok\":true,\"kind\":\"card\",", harness.Output.ToString(), StringComparison.Ordinal);
        Assert.Contains(
            "{\"helpSchemaVersion\":1,\"ok\":false,\"kind\":\"error\",\"code\":\"usage-error\",\"message\":\"Options '--examples' and '--search' cannot be combined.\"}\n",
            harness.Output.ToString(),
            StringComparison.Ordinal);
        Assert.StartsWith("{\"helpSchemaVersion\":1,\"ok\":false,\"kind\":\"error\",\"code\":\"catalog-error\"", defective.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a tool can route the output and the errors of the help command when the command writes, which
    ///     follows a quiet mode that is read after the command was created.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_Writers_ProvidersRouteOutputAtCommandTime()
    {
        // Arrange
        using var output = new StringWriter();
        using var errors = new StringWriter();
        var silent = false;
        var cli = HelpCli.Create(new HelpCliOptions
        {
            ToolName = "tool",
            ConfigureCatalog = (builder, culture) => builder.AddSource(
                CatalogBuilding.Fixture("simple", new Dictionary<string, string> { ["limit"] = "42" })),
            OutputProvider = () => silent ? TextWriter.Null : output,
            ErrorProvider = () => silent ? TextWriter.Null : errors,
        });

        // Act
        var first = cli.Run(["guide"]);
        var second = cli.Run(["nothing"]);
        var written = (output.ToString().Length, errors.ToString().Length);
        silent = true;
        cli.Run(["reference"]);
        cli.Run(["nothing"]);

        // Assert: the first two commands wrote to their writers, and the silent ones wrote nothing more
        Assert.Equal((0, 2), (first, second));
        Assert.True(written.Item1 > 0 && written.Item2 > 0);
        Assert.Equal(written, (output.ToString().Length, errors.ToString().Length));
    }

    /// <summary>
    ///     Proves that a tool can add sections to the index, answer subjects of its own, choose the width, and pass a
    ///     culture to its catalog factory.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_Extensions_FallbackSectionsWidthAndLanguage()
    {
        // Arrange
        var harness = new CliHarness(
            CatalogBuilding.Simple(),
            language: true,
            sections: [new HelpCliSection("Commands:", ["run  Run the tool"])],
            fallback: words => words[0] == "run" ? new HelpCliAnswer("Help of run.", 5) : null,
            width: () => 50);
        var decorated = new CliHarness(
            CatalogBuilding.Simple(),
            usage: ["tool [options]"],
            preamble: "About the tool.",
            template: "demo help {path}");

        // Act
        var index = harness.Run("--lang", "de-DE", "--width", "auto");
        var answered = harness.Run("run");
        var decoratedIndex = decorated.Run();
        var decoratedCard = decorated.Run("guide");

        // Assert
        Assert.Equal((0, 5), (index, answered));
        Assert.Contains("Commands:\n  run  Run the tool\n\nHelp topics (tool help <topic>):", harness.Output.ToString(), StringComparison.Ordinal);
        Assert.EndsWith("Help of run.\n", harness.Output.ToString(), StringComparison.Ordinal);
        Assert.Equal("de-DE", harness.LastCulture!.Name);

        // Assert: the usage lines and the preamble lead the index and the command template writes the commands of topics and links
        Assert.Equal((0, 0), (decoratedIndex, decoratedCard));
        var decoratedText = decorated.Output.ToString();
        Assert.StartsWith("Usage:\n  tool [options]\n\nAbout the tool.\n\nHelp topics (demo help <topic>):\n", decoratedText, StringComparison.Ordinal);
        Assert.Contains("\nguide      How to set up and use the tool.", decoratedText, StringComparison.Ordinal);
        Assert.Contains("Start with `demo help guide setup` and then read `demo help guide usage`.", decoratedText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that one knowledge tool gives an agent the index, a card, an example, and search results for the whole
    ///     catalog, with the name a host chooses.
    /// </summary>
    [Fact]
    public void HelpCards_AgentTool_Calls_AnswerIndexCardExampleAndSearch()
    {
        // Arrange
        var tool = HelpAgentTool.Create(CatalogBuilding.Simple(), new HelpAgentToolOptions { Name = "canvasnet_help" });

        // Act
        var index = tool.Invoke(null);
        var card = tool.Invoke("{\"topic\":\"guide/setup\"}");
        var example = tool.Invoke("{\"example\":\"check\"}");
        var search = tool.Invoke("{\"query\":\"setup\"}");

        // Assert
        Assert.Equal("canvasnet_help", tool.Name);
        Assert.StartsWith("Help index.", index, StringComparison.Ordinal);
        Assert.StartsWith("# Setup\n", card, StringComparison.Ordinal);
        Assert.Contains("simple --version", example, StringComparison.Ordinal);
        Assert.Contains("guide/setup", search, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the schema of the tool is the text of the contract, with no unknown property allowed.
    /// </summary>
    [Fact]
    public void HelpCards_AgentTool_Schema_IsTheSpecifiedText()
    {
        // Arrange
        var tool = HelpAgentTool.Create(CatalogBuilding.Simple());

        // Act
        var schema = tool.ParametersSchema;

        // Assert
        Assert.Equal(
            "{\"type\":\"object\",\"properties\":{\"topic\":{\"type\":\"string\",\"description\":\"Card id or path as listed by the index; names and aliases work, case does not matter.\"},\"example\":{\"type\":\"string\",\"description\":\"Example name, or card-id#name when several cards have an example of that name. With topic, only that card and the cards below it are searched.\"},\"query\":{\"type\":\"string\",\"description\":\"Words to search the cards for; they are matched against card ids, aliases, titles, summaries, tags, example names, headings, and body text. Not together with topic or example.\"},\"source\":{\"type\":\"string\",\"description\":\"Restrict the index or the search to one source (library) name.\"},\"tag\":{\"type\":\"string\",\"description\":\"Restrict the index or the search to cards with this tag.\"},\"maxResults\":{\"type\":\"integer\",\"minimum\":1,\"maximum\":20,\"description\":\"The most search results to return.\"},\"offset\":{\"type\":\"integer\",\"minimum\":0,\"description\":\"Where to continue a long answer: copy the offset from the Truncated line of the previous answer. Omit it to start at the beginning.\"}},\"additionalProperties\":false}",
            schema);
        Assert.StartsWith("Unknown argument 'x'.", tool.Invoke("{\"x\":1}"), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the knowledge tool tells a host whether and why a call failed, so the host can refuse a mistake of
    ///     the model and still give it the text that says what to send instead.
    /// </summary>
    [Fact]
    public void HelpCards_AgentTool_Result_TellsTheHostWhetherAndWhyACallFailed()
    {
        // Arrange
        var tool = HelpAgentTool.Create(MountedLibraries());

        // Act
        var answer = tool.InvokeResult("{\"topic\":\"lib-a\"}");
        var noHits = tool.InvokeResult("{\"query\":\"qqq\"}");
        var invalid = tool.InvokeResult("{\"maxResults\":99}");
        var missing = tool.InvokeResult("{\"topic\":\"nope\"}");

        // Assert
        Assert.Equal((false, HelpAgentErrorKind.None), (answer.IsError, answer.ErrorKind));
        Assert.Equal((false, HelpAgentErrorKind.None), (noHits.IsError, noHits.ErrorKind));
        Assert.Equal((true, HelpAgentErrorKind.InvalidArguments), (invalid.IsError, invalid.ErrorKind));
        Assert.Equal((true, HelpAgentErrorKind.NotFound), (missing.IsError, missing.ErrorKind));
        Assert.Equal(tool.Invoke("{\"topic\":\"nope\"}"), missing.Text);
    }

    /// <summary>
    ///     Proves that an answer over the output limit is cut and says so, and that bad input never makes the tool throw.
    /// </summary>
    [Fact]
    public void HelpCards_AgentTool_BudgetAndBoundary_CutAnswersAndNeverThrowForBadInput()
    {
        // Arrange
        var body = string.Join("\n", Enumerable.Range(1, 300).Select(number => $"Line {number} of a long card body."));
        var catalog = CatalogBuilding.FromFiles(("long.md", SourceReading.Card(title: "Long", body: body)));
        var tool = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 1000 });

        // Act
        var cut = tool.Invoke("{\"topic\":\"long\"}");
        var answers = new[] { "{", "[]", "\uD800", "{\"topic\":[]}", "{\"maxResults\":\"x\"}" }.Select(tool.Invoke).ToList();

        // Assert
        Assert.Contains("[Truncated: ", cut, StringComparison.Ordinal);
        Assert.True(cut.Length <= 1000);
        Assert.All(answers, answer => Assert.False(string.IsNullOrWhiteSpace(answer)));
    }

    /// <summary>
    ///     Proves that an agent reads a card longer than the output limit completely by following the calls that the
    ///     answers name, each part within the limit.
    /// </summary>
    [Fact]
    public void HelpCards_AgentTool_LongCard_IsReadCompletelyInParts()
    {
        // Arrange
        var body = string.Join("\n", Enumerable.Range(1, 300).Select(number => $"Line {number} of a long card body."));
        var catalog = CatalogBuilding.FromFiles(("long.md", SourceReading.Card(title: "Long", body: body)));
        var tool = HelpAgentTool.Create(catalog, new HelpAgentToolOptions { MaxOutputChars = 1000 });
        var read = new List<string>();

        // Act: follow the call that each trailer names, as an agent does
        var call = "{\"topic\":\"long\"}";
        while (call is not null)
        {
            var answer = tool.Invoke(call);
            read.Add(answer);
            var marker = answer.IndexOf("Continue with: ", StringComparison.Ordinal);
            call = marker < 0 ? null : answer[(marker + "Continue with: ".Length)..^1];
            Assert.True(read.Count < 100);
        }

        // Assert
        Assert.True(read.Count > 3);
        Assert.All(read, answer => Assert.True(answer.Length <= 1000));
        Assert.All(Enumerable.Range(1, 300), number => Assert.Single(read, answer => answer.Contains($"Line {number} of", StringComparison.Ordinal)));
        Assert.Contains("Line 300 of a long card body.", read[^1], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the knowledge tool restricts the index and the search to a source or a tag, answers an unknown
    ///     source or tag with the valid ones, and scopes an example to the card named with it.
    /// </summary>
    [Fact]
    public void HelpCards_AgentTool_SourceAndTag_RestrictIndexAndSearch()
    {
        // Arrange
        var tool = HelpAgentTool.Create(MountedLibraries());

        // Act
        var bySource = tool.Invoke("{\"source\":\"lib-b\"}");
        var byTag = tool.Invoke("{\"tag\":\"reference\"}");
        var searchSource = tool.Invoke("{\"query\":\"draw\",\"source\":\"lib-b\"}");
        var searchTag = tool.Invoke("{\"query\":\"draw\",\"tag\":\"reference\"}");
        var unknownSource = tool.Invoke("{\"query\":\"draw\",\"source\":\"nope\"}");
        var unknownTag = tool.Invoke("{\"query\":\"draw\",\"tag\":\"nope\"}");
        var scoped = tool.Invoke("{\"topic\":\"lib-a\",\"example\":\"render\"}");

        // Assert: the index lists only the cards of the source or with the tag
        Assert.Contains("lib-b/chart/axis", bySource, StringComparison.Ordinal);
        Assert.DoesNotContain("lib-a", bySource, StringComparison.Ordinal);
        Assert.Contains("lib-a/shapes", byTag, StringComparison.Ordinal);
        Assert.Contains("lib-b/chart/axis", byTag, StringComparison.Ordinal);
        Assert.DoesNotContain("lib-a/graph", byTag, StringComparison.Ordinal);

        // Assert: a search finds only the cards of the source or with the tag
        Assert.Contains("lib-b/chart  Draw a chart", searchSource, StringComparison.Ordinal);
        Assert.DoesNotContain("lib-a", searchSource, StringComparison.Ordinal);
        Assert.Contains("lib-a/shapes  Draw circles and rectangles.", searchTag, StringComparison.Ordinal);
        Assert.DoesNotContain("lib-b", searchTag, StringComparison.Ordinal);

        // Assert: an unknown restriction names the valid values, and a topic scopes the example it is searched in
        Assert.Equal("Unknown source 'nope'. Valid sources: lib-a, lib-b, app.", unknownSource);
        Assert.Equal("Unknown tag 'nope'. Valid tags: authoring, reference.", unknownTag);
        Assert.Contains("Example `render` of `lib-a/graph`", scoped, StringComparison.Ordinal);
        Assert.Contains("demo render graph.json", scoped, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a card whose body holds a command in a code span longer than a whole line is written within the
    ///     width, the span broken at its spaces, while a span without spaces keeps its line.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_LongCommandSpanInBody_FitsWidth()
    {
        // Arrange: the body holds a command of more than eighty characters
        const string body = "Apply a style with "
            + "`tool render input.svg --output out.png --background white --scale 2 --style project.css --verbose`"
            + " and check the result.";
        var harness = new CliHarness(CatalogBuilding.FromFiles(("style.md", SourceReading.Card(title: "Style", summary: "Styles.", body: body))));

        // Act
        var code = harness.Run("style", "--width", "80");

        // Assert
        var lines = harness.Output.ToString().TrimEnd('\n').Split('\n');
        Assert.Equal(0, code);
        Assert.All(lines, line => Assert.True(line.Length <= 80, line));
        Assert.Contains("--verbose`", harness.Output.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a tool that writes its own text errors, with its code before the message and the hint after a
    ///     <c>Hint: </c> label, keeps every line within the width of the request for an unknown example and an unknown
    ///     card, so the label never pushes a hint past the width.
    /// </summary>
    [Fact]
    public void HelpCards_Cli_HostHintLabel_FitsWidth()
    {
        // Arrange: the host layout of a tool that labels the hint
        static string HostLayout(HelpCliError error)
        {
            var hint = error.FormatHint("Hint: ");
            return hint is null ? $"Error: {error.Code}: {error.Message}" : $"Error: {error.Code}: {error.Message}\n{hint}";
        }

        var example = new CliHarness(CatalogBuilding.LongExampleNames(), textError: HostLayout);
        var card = new CliHarness(CatalogBuilding.Diagrams(), textError: HostLayout);

        // Act
        var exampleCode = example.Run("gallery", "--example", "missing", "--width", "80");
        var cardCode = card.Run("diagram", "chart", "settings", "more", "--width", "80");

        // Assert
        var lines = (example.Error.ToString() + card.Error.ToString()).TrimEnd('\n').Split('\n');
        Assert.Equal((2, 2), (exampleCode, cardCode));
        Assert.All(lines, line => Assert.True(line.Length <= 80, line));
        Assert.Contains("\nHint: Did you mean 'tool help diagram chart settings', without 'more'?\n", card.Error.ToString(), StringComparison.Ordinal);
        Assert.StartsWith("Error: not-found: The help card 'gallery' has no example 'missing'.\nHint: Examples: ", example.Error.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the command-line helper keeps every prose line of every sample card within the width at a
    ///     common and at a narrow width: the index, the full index, each card, each examples document, an unknown
    ///     topic, and a search. Only a heading, a table, code, or one word longer than the width may be wider.
    /// </summary>
    /// <param name="width">The width given with <c>--width</c>.</param>
    [Theory]
    [InlineData(80)]
    [InlineData(40)]
    public void HelpCards_Cli_EveryFixtureCard_FitsWidth(int width)
    {
        // Arrange: every page that a reader can ask for, for every sample catalog
        var widthOption = width.ToString(CultureInfo.InvariantCulture);
        var overflows = new List<string>();
        foreach (var (name, catalog) in WidthAudit.SampleCatalogs())
        {
            var commands = WidthAudit.Commands(catalog, "tool");
            List<string[]> pages = [[], ["--all"], ["no-such-topic"], ["--search", "card"]];
            foreach (var card in catalog.Cards)
            {
                pages.Add([card.Id]);
                pages.Add([card.Id, "--examples"]);
            }

            // Act: run each page and audit what it writes on both outputs
            foreach (var page in pages)
            {
                var harness = new CliHarness(catalog);
                harness.Run([.. page, "--width", widthOption]);
                var written = $"{harness.Output}{harness.Error}";
                overflows.AddRange(WidthAudit.FindOverflows(written, width, commands)
                    .Select(line => $"{name} help {string.Join(' ', page)}: {line}"));
            }
        }

        // Assert: every offending line is listed in the message
        Assert.True(overflows.Count == 0, string.Join('\n', overflows));
    }

    /// <summary>
    ///     Creates the catalog of the two fixture libraries, mounted under their names, with the application that
    ///     imports the first one.
    /// </summary>
    /// <returns>The catalog with the sources <c>lib-a</c>, <c>lib-b</c>, and <c>app</c>.</returns>
    private static HelpCatalog MountedLibraries()
    {
        var libA = CatalogBuilding.LibA();
        return HelpCatalog.Create(builder => builder
            .ToolName("demo")
            .AddMountedSource(libA)
            .AddMountedSource(CatalogBuilding.LibB())
            .AddSource(CatalogBuilding.App(libA)));
    }
}
