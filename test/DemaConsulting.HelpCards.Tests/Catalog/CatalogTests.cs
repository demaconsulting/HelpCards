using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Catalog;

/// <summary>
///     Subsystem tests for Catalog: the catalog, its cards, views, lookups, and problem model working together.
/// </summary>
/// <remarks>
///     These tests create catalogs with the builder of the Composition subsystem and a source of the Loading
///     subsystem, as the subsystem design documents, and then use only the public face of the Catalog subsystem.
/// </remarks>
public class CatalogTests
{
    /// <summary>
    ///     Proves that a catalog exposes the tree, the sources, and the tags of a source as immutable values.
    /// </summary>
    [Fact]
    public void Catalog_Model_SimpleFixture_ExposesImmutableTreeSourcesAndTags()
    {
        // Arrange / Act
        var catalog = CatalogBuilding.Simple();
        var guide = catalog.Find("guide")!;

        // Assert
        Assert.Equal(["guide", "reference"], catalog.Roots.Select(card => card.Id));
        Assert.Equal(5, catalog.Cards.Count);
        Assert.Equal("simple", Assert.Single(catalog.Sources).Name);
        Assert.Equal(["authoring", "reference", "tutorial"], catalog.TagNames);
        Assert.Equal(["run", "settings", "fragment"], guide.Examples.Select(example => example.Name));
        Assert.True(((ICollection<HelpCard>)catalog.Cards).IsReadOnly);
        Assert.Same(guide, catalog.Find("guide"));
    }

    /// <summary>
    ///     Proves that lookups find cards by path and alias, report failures, and find examples.
    /// </summary>
    [Fact]
    public void Catalog_Lookup_PathsAliasesAndExamples_FindCardsAndReportFailures()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();

        // Act
        var found = catalog.Find("start usage");
        var failed = catalog.Resolve("start nothing");
        var examples = catalog.FindExamples("settings");

        // Assert
        Assert.Equal("guide/usage", found?.Id);
        Assert.Equal(("guide", "nothing"), (failed.ParentId, failed.UnknownSegment));
        Assert.Equal(["setup", "usage"], failed.ValidNames);
        Assert.Equal("guide", Assert.Single(examples).CardId);
        Assert.Equal("settings", catalog.FindExample(catalog.Find("guide")!, "settings")?.Example.Name);

        // Assert: a card's own example wins over one of the same name below it
        var family = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(extraFrontMatter: "examples:\n  - name: same\n    kind: command\n    language: shell\n    content: run\n    description: Run.\n")),
            ("a/b.md", SourceReading.Card(extraFrontMatter: "examples:\n  - name: same\n    kind: command\n    language: shell\n    content: run b\n    description: Run b.\n")));
        Assert.Equal(["a"], family.FindExamples("same", "a").Select(reference => reference.CardId));
        Assert.Equal(["a", "a/b"], family.FindExamples("same").Select(reference => reference.CardId));
    }

    /// <summary>
    ///     Proves that views filter by tag, source, predicate, and id, compose, and lift children of hidden parents.
    /// </summary>
    [Fact]
    public void Catalog_Views_FilterSourceWhereWithout_ComposeAndLiftHiddenParents()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();

        // Act
        var tagged = catalog.Filter(["reference"]);
        var composed = catalog.FilterSource(["simple"]).Where(card => card.Name != "guide").Without(["reference"]);

        // Assert
        Assert.Equal(["reference", "reference/limits"], tagged.Cards.Select(card => card.Id));
        Assert.Equal(["guide/setup", "guide/usage", "reference/limits"], composed.Roots.Select(card => card.Id));
        Assert.Equal(5, catalog.Cards.Count);
    }

    /// <summary>
    ///     Proves that links to hidden targets are written as text and see-also entries to hidden cards are dropped.
    /// </summary>
    [Fact]
    public void Catalog_Views_HiddenTargets_AreWrittenAsTextAndDroppedFromSeeAlso()
    {
        // Arrange
        var view = CatalogBuilding.Simple().Without(["reference/limits", "guide/setup"]);

        // Act
        var guide = view.Find("guide")!;

        // Assert
        Assert.Contains("Start with Setup and then read the card `guide/usage`.", guide.Body, StringComparison.Ordinal);
        Assert.Contains("described in the limits card, and", guide.Body, StringComparison.Ordinal);
        Assert.Empty(guide.SeeAlsoIds);
    }

    /// <summary>
    ///     Proves that defects throw the catalog exception with every error and misuse throws argument exceptions.
    /// </summary>
    [Fact]
    public void Catalog_Failures_DefectsAndMisuse_ThrowTheDocumentedExceptions()
    {
        // Arrange
        var defective = HelpSource.FromFiles(
            SourceReading.Files(("a.md", SourceReading.Card(body: "[[x]] [[y]]")), ("b.md", SourceReading.Card(body: "[[z]]"))),
            "test");
        var catalog = CatalogBuilding.Simple();

        // Act
        var exception = Assert.Throws<HelpCatalogException>(() => CatalogBuilding.Create(defective));

        // Assert
        Assert.Equal(["link-target", "link-target", "link-target"], exception.Problems.Select(problem => problem.RuleId));
        Assert.EndsWith("(and 2 more)", exception.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentNullException>(() => HelpCatalog.Create(null!));
        Assert.Throws<ArgumentException>(() => catalog.Without(["nothing"]));
        Assert.Throws<ArgumentException>(() => catalog.FilterSource(["nothing"]));
        Assert.Throws<ArgumentNullException>(() => catalog.Find(null!));
    }

    /// <summary>
    ///     Proves that problems are plain values that can be compared and printed.
    /// </summary>
    [Fact]
    public void Catalog_Problems_Records_CompareByValueAndPrintOneSentence()
    {
        // Arrange
        var first = new HelpProblem(HelpSeverity.Error, "syntax", "demo", "a.md", 3, "Bad.");
        var second = new HelpProblem(HelpSeverity.Error, "syntax", "demo", "a.md", 3, "Bad.");

        // Act / Assert
        Assert.Equal(first, second);
        Assert.Equal("Help card 'a.md' of source 'demo', line 3: Bad.", new HelpCatalogException([first]).Message);
        Assert.True(HelpSeverity.Info < HelpSeverity.Warning && HelpSeverity.Warning < HelpSeverity.Error);
    }

    /// <summary>
    ///     Proves that one catalog serves many threads at once with consistent results.
    /// </summary>
    [Fact]
    public void Catalog_Concurrency_ParallelUseOfOneCatalog_IsConsistent()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var expected = catalog.Cards.Select(card => card.Body).ToList();
        var calls = 0;
        var wrong = 0;

        // Act
        Parallel.For(0, 100, _ =>
        {
            var view = catalog.Where(card =>
            {
                Interlocked.Increment(ref calls);
                return true;
            });
            var bodies = view.Cards.Select(card => card.Body).ToList();
            if (!bodies.SequenceEqual(expected) || catalog.Find("guide usage") is null || catalog.FindExamples("run").Count != 1)
            {
                Interlocked.Increment(ref wrong);
            }
        });

        // Assert: every call of the predicate is counted and no worker saw a different result
        Assert.Equal(0, wrong);
        Assert.Equal(500, calls);
    }

    /// <summary>
    ///     Proves that translations are selected per card and fall back to less specific cultures and neutral text.
    /// </summary>
    [Fact]
    public void Catalog_Cultures_I18nFixture_SelectsTranslationPerCardWithFallback()
    {
        // Arrange
        var source = CatalogBuilding.Fixture("i18n");

        // Act
        var neutral = CatalogBuilding.Create(source);
        var german = CatalogBuilding.Create(source, builder => builder.Culture(CatalogBuilding.Culture("de")));
        var germany = CatalogBuilding.Create(source, builder => builder.Culture(CatalogBuilding.Culture("de-DE")));

        // Assert: the specific translation, the language translation, and neutral text, with the body culture
        Assert.Equal(("Welcome", "en"), (neutral.Find("welcome")!.Title, neutral.Find("welcome")!.Culture));
        Assert.Equal(("Welcome (language de)", "de"), (german.Find("welcome")!.Title, german.Find("welcome")!.Culture));
        Assert.Equal(("Welcome (culture de-DE)", "de-DE"), (germany.Find("welcome")!.Title, germany.Find("welcome")!.Culture));
        Assert.Equal("Farewell (language de)", germany.Find("farewell")!.Title);
        Assert.Equal(("Plain", "en"), (germany.Find("plain")!.Title, germany.Find("plain")!.Culture));
        Assert.Equal(["hello", "greeting-de"], german.Find("welcome")!.Aliases);
        Assert.Equal(["hello"], germany.Find("welcome")!.Aliases);
        Assert.Equal("Greet with the text of the language de.", german.Find("welcome")!.Examples[0].Description);
        Assert.Equal("de", german.Culture.Name);
    }

    /// <summary>
    ///     Proves that the words a reader of the real tool cards searches for, in any inflection and found only in the
    ///     body text, rank the intended card first.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="expected">The id of the card that must rank first.</param>
    [Theory]
    [InlineData("suppressed", "suppression")]
    [InlineData("suppressing", "suppression")]
    [InlineData("suppression", "suppression")]
    [InlineData("MD013", "wrapping")]
    [InlineData("mappings", "test-linking")]
    [InlineData("CppUnitTest", "test-linking")]
    public void Catalog_Search_ToolCardExcerpts_RankTheIntendedCardFirst(string query, string expected)
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("search"));

        // Act
        var results = catalog.Search(query);

        // Assert
        Assert.Equal(expected, results[0].Id);
    }

    /// <summary>
    ///     Proves that a word found only in the body of two cards finds both, first, as weak matches, and that a card
    ///     named by an alias ranks above a card that only mentions the word in its body.
    /// </summary>
    [Fact]
    public void Catalog_Search_BodyOnlyWords_AreFoundAsWeakMatchesBelowNamedCards()
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("search"));

        // Act
        var stale = catalog.Search("stale");
        var suppressed = catalog.Search("suppressed");

        // Assert
        Assert.Equal(["evidence", "plan-and-report"], stale.Take(2).Select(result => result.Id).Order(StringComparer.Ordinal));
        Assert.All(stale, result => Assert.True(result.IsWeak));
        Assert.Equal(["suppression", "wrapping"], suppressed.Select(result => result.Id));
        Assert.Equal([false, true], suppressed.Select(result => result.IsWeak));
    }

    /// <summary>
    ///     Proves that a word that most cards of the catalog carry does not make a result strong: for a query of that
    ///     word and a rare one, the card that matches both words in its body ranks first and every result is weak.
    /// </summary>
    [Fact]
    public void Catalog_Search_WordOnMostCards_LeavesEveryResultWeak()
    {
        // Arrange: render is on every card, turbulence on one
        var catalog = CatalogBuilding.GenericTitlesAndOneFullMatch();

        // Act
        var results = catalog.Search("render turbulence");

        // Assert
        Assert.Equal("supported", results[0].Id);
        Assert.All(results, result => Assert.True(result.IsWeak));
    }

    /// <summary>
    ///     Proves that a card whose summary covers the rare words of a question ranks above a card whose id holds only
    ///     words that every card of the catalog shares.
    /// </summary>
    [Fact]
    public void Catalog_Search_SummaryCoverage_OutranksIdOfWordsOnEveryCard()
    {
        // Arrange
        var catalog = CatalogBuilding.RequirementsLike();

        // Act
        var results = catalog.Search("split requirements across multiple files");

        // Assert
        Assert.Equal(("includes/hierarchy", false), (results[0].Id, results[0].IsWeak));
        Assert.True(
            results.ToList().FindIndex(result => result.Id == "includes/hierarchy")
            < results.ToList().FindIndex(result => result.Id == "requirements-file/sections"));
    }

    /// <summary>
    ///     Proves that the card that matches more words of a query ranks above the card that matches fewer, and that
    ///     both are strong because each matched a word in its metadata.
    /// </summary>
    [Fact]
    public void Catalog_Search_SeveralWords_RankCardsThatMatchMoreWordsFirst()
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("search"));

        // Act
        var results = catalog.Search("wrap suppressed");

        // Assert
        Assert.Equal(["wrapping", "suppression"], results.Select(result => result.Id));
        Assert.Equal([false, false], results.Select(result => result.IsWeak));
    }

    /// <summary>
    ///     Proves that a question whose words are partly in the metadata of a card ranks that card first and strong,
    ///     and lists a card that has another of the words only in its body after it as a weak match.
    /// </summary>
    [Fact]
    public void Catalog_Search_PartialQuestion_RanksMetadataMatchAboveBodyMatches()
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("search"));

        // Act: pdf is an alias of the evidence card; mappings appears only in the body of the test-linking card
        var results = catalog.Search("pdf of the mappings");

        // Assert
        Assert.Equal(
            [("evidence", false), ("test-linking", true)],
            results.Select(result => (result.Id, result.IsWeak)));
    }

    /// <summary>
    ///     Proves that the big fixture loads as three groups of three below three roots.
    /// </summary>
    [Fact]
    public void Catalog_Model_BigFixture_HasTwelveCardsInThreeGroups()
    {
        // Arrange / Act
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("big"));

        // Assert
        Assert.Equal(12, catalog.Cards.Count);
        Assert.Equal(["build", "deploy", "test"], catalog.Roots.Select(card => card.Id));
        Assert.All(catalog.Roots, root => Assert.Equal(3, root.ChildIds.Count));
        Assert.Equal(["build", "quality", "release"], catalog.TagNames);
        Assert.Equal("deploy", catalog.Find("ship")!.Id);
    }

    /// <summary>
    ///     Proves that the rendering members write what the catalog view shows: a card, the index, examples, and a
    ///     link to a hidden card written as its title.
    /// </summary>
    [Fact]
    public void Catalog_Rendering_RenderMembers_WriteDocumentsOfTheCatalogView()
    {
        // Arrange
        var catalog = CatalogBuilding.Simple();
        var view = catalog.Without(["reference", "reference/limits"]);
        var guide = catalog.Find("guide")!;

        // Act
        var card = view.Render(guide);
        var index = view.RenderIndex();
        var examples = view.RenderExamples(guide);
        var example = view.RenderExample(guide, "settings");

        // Assert: the view neither lists nor points at the hidden card, and the example content is exact
        Assert.Equal(3, index.Split('\n').Length);
        Assert.DoesNotContain("reference", index, StringComparison.Ordinal);
        Assert.DoesNotContain("## See also", card, StringComparison.Ordinal);
        Assert.Contains("The limits are described in the card `reference/limits`", catalog.Render(guide), StringComparison.Ordinal);
        Assert.Contains("The limits are described in the limits card, and", card, StringComparison.Ordinal);
        Assert.StartsWith("# Guide: examples", examples, StringComparison.Ordinal);
        Assert.Equal("---\nlimit: 42\nmode: fast", example);
        Assert.Throws<ArgumentException>(() => view.Render(catalog.Find("reference")!));
    }

    /// <summary>
    ///     Proves that search ranks the visible cards of the twelve-card fixture, restricts them by source, tag, and view,
    ///     and limits the results.
    /// </summary>
    [Fact]
    public void Catalog_Search_BigFixture_RanksAndRestrictsVisibleCards()
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("big"));
        var view = catalog.Without(["build/clean"]);

        // Act
        var ranked = catalog.Search("build");
        var limited = catalog.Search("build", new HelpSearchOptions { MaxResults = 2 });
        var tagged = catalog.Search("build", new HelpSearchOptions { Tags = ["quality"] });
        var seen = view.Search("build");

        // Assert
        Assert.Equal(["build", "build/clean", "build/compile", "build/package"], ranked.Select(result => result.Id));
        Assert.Equal([190, 90, 90, 90], ranked.Select(result => result.Score));
        Assert.Equal(["id", "title", "tag"], ranked[0].MatchedOn);
        Assert.Equal(["build", "build/clean"], limited.Select(result => result.Id));
        Assert.Empty(tagged);
        Assert.DoesNotContain(seen, result => result.Id == "build/clean");
    }

    /// <summary>
    ///     Proves that a name that several cards share is found on every visible card that has it, wherever it is, and
    ///     that a name typed at the wrong level resolves to a suggestion of the card that has it.
    /// </summary>
    [Fact]
    public void Catalog_Lookup_NameAnywhere_FindsEveryVisibleCardWithIt()
    {
        // Arrange
        var catalog = CatalogBuilding.FromIds("x", "x/marks", "y", "y/marks", "y/marks/deep");

        // Act
        var shared = catalog.FindByName("marks").Select(card => card.Id);
        var leaf = catalog.Resolve("deep");

        // Assert
        Assert.Equal(["x/marks", "y/marks"], shared);
        Assert.Equal("y/marks/deep", leaf.Suggestion);
    }

    /// <summary>
    ///     Proves that suggestions offer the closest visible name for a word that was not found, and path resolution the
    ///     global id of the closest visible card.
    /// </summary>
    [Fact]
    public void Catalog_Suggestions_UnknownNames_AreTheClosestVisibleNames()
    {
        // Arrange
        var catalog = CatalogBuilding.Create(CatalogBuilding.Fixture("big"));
        var view = catalog.Without(["build/clean"]);

        // Act
        var suggested = catalog.Suggest("shop");
        var resolved = catalog.Resolve("build compiled");
        var hidden = view.Suggest("lean");

        // Assert
        Assert.Equal(["ship"], suggested);
        Assert.Equal("build/compile", resolved.Suggestion);
        Assert.Equal("build", resolved.ParentId);
        Assert.DoesNotContain("clean", hidden);
    }
}
