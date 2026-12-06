using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Catalog;

/// <summary>
///     Unit tests for <see cref="SearchIndex"/>: the scoring of search and the suggestions for unknown names.
/// </summary>
public class SearchIndexTests
{
    /// <summary>
    ///     Searches a catalog through its index, over every visible card.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="query">The query.</param>
    /// <returns>All results, best first.</returns>
    private static IReadOnlyList<HelpSearchResult> SearchAll(HelpCatalog catalog, string query)
    {
        return catalog.Scope.Data.Search.Search(catalog.Scope.Cards, query);
    }

    /// <summary>
    ///     Creates the catalog of the twelve-card fixture.
    /// </summary>
    /// <returns>The catalog.</returns>
    private static HelpCatalog Big()
    {
        return CatalogBuilding.Create(CatalogBuilding.Fixture("big"));
    }

    /// <summary>
    ///     Proves that the ranking of the queries of the report equals the golden file, which pins every weight, bonus,
    ///     matched field, and tie-break.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_BigFixtureQueries_MatchRankingGolden()
    {
        // Arrange
        var catalog = Big();

        // Act
        var report = RankingReport.Describe(catalog);

        // Assert
        GoldenFiles.AssertEqual("cli", "ranking.expected.txt", report);
    }

    /// <summary>
    ///     Proves that an exact word scores by field: alias, id, example, title, tag, and summary, and that the bonus for
    ///     all words is added once.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_ExactMatchPerField_ScoresTheWeightOfTheField()
    {
        // Arrange: one card for each field, so that only the tested field can match the word
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", extraFrontMatter: "aliases:\n  - zeta\n")),
            ("b.md", SourceReading.Card(title: "Plain", summary: "Plain words.", extraFrontMatter: "tags:\n  - zeta\n")),
            ("c.md", SourceReading.Card(title: "Zeta", summary: "Plain words.")),
            ("d.md", SourceReading.Card(title: "Plain", summary: "A zeta here.")),
            ("e.md", SourceReading.Card(
                title: "Plain",
                summary: "Plain words.",
                extraFrontMatter: "examples:\n  - name: zeta\n    kind: command\n    language: shell\n    content: test zeta\n    description: An example.\n")));

        // Act
        var scores = SearchAll(catalog, "zeta").ToDictionary(result => result.Id, result => result.Score);

        // Assert: the best field of one word plus the 50 for all words matched; the alias also equals the whole query, +100
        Assert.Equal(40 + 50 + 100, scores["a"]);
        Assert.Equal(20 + 50, scores["b"]);
        Assert.Equal(30 + 50, scores["c"]);
        Assert.Equal(10 + 50, scores["d"]);
        Assert.Equal(25 + 50, scores["e"]);
    }

    /// <summary>
    ///     Proves that the start of a word scores less than the whole word, only from three letters, and never for tags.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_Prefixes_ScoreLessNeedThreeLettersAndSkipTags()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("alpha.md", SourceReading.Card(title: "Different", summary: "Plain words.", extraFrontMatter: "aliases:\n  - gamma\ntags:\n  - gambit\n")),
            ("gamut.md", SourceReading.Card(title: "Gamuts", summary: "Gamut and range.")));

        // Act
        var gam = SearchAll(catalog, "gam").ToDictionary(result => result.Id, result => result);
        var ga = SearchAll(catalog, "ga");
        var tag = SearchAll(catalog, "gamb");

        // Assert: the best prefix of "gam" is the alias or the id (20); the other fields prefix-match too and are reported
        Assert.Equal(20 + 50, gam["alpha"].Score);
        Assert.Equal(["alias"], gam["alpha"].MatchedOn);
        Assert.Equal(20 + 50, gam["gamut"].Score);
        Assert.Equal(["id", "title", "summary"], gam["gamut"].MatchedOn);
        Assert.Empty(ga);
        Assert.Empty(tag);
    }
    /// <summary>
    ///     Proves that a plural <c>s</c> is removed from long words for an English or neutral catalog and from no other.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_Plurals_AreStemmedOnlyForEnglishAndNeutralCatalogs()
    {
        // Arrange
        var files = new[] { ("test.md", SourceReading.Card(title: "Test", summary: "One check.")) };
        var source = HelpSource.FromFiles(SourceReading.Files(files), "test");
        var neutral = CatalogBuilding.Create(source);
        var english = CatalogBuilding.Create(source, builder => builder.Culture(CatalogBuilding.Culture("en-US")));
        var german = CatalogBuilding.Create(source, builder => builder.Culture(CatalogBuilding.Culture("de-DE")));

        // Act
        var neutralScore = SearchAll(neutral, "tests").Single().Score;
        var englishScore = SearchAll(english, "tests").Single().Score;
        var germanResults = SearchAll(german, "tests");

        // Assert: the word "tests" becomes "test" and matches id and title exactly
        Assert.Equal(40 + 50, neutralScore);
        Assert.Equal(40 + 50, englishScore);
        Assert.Empty(germanResults);
    }

    /// <summary>
    ///     Proves that a word of three letters or fewer keeps its final <c>s</c>.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_ShortWordEndingInS_IsNotStemmed()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(("bus.md", SourceReading.Card(title: "Bus", summary: "A vehicle.")));

        // Act
        var result = SearchAll(catalog, "bus").Single();

        // Assert
        Assert.Equal(40 + 50 + 100, result.Score);
    }

    /// <summary>
    ///     Proves that a repeated word does not count twice and that case, punctuation, and extra spaces do not matter.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_RepeatedWordsCaseAndPunctuation_AreNormalized()
    {
        // Arrange
        var catalog = Big();

        // Act
        var once = SearchAll(catalog, "build");
        var messy = SearchAll(catalog, "  BUILD, build!  ");

        // Assert
        // The whole-query bonus belongs to the plain query only, so compare a card that does not get it
        Assert.Equal(once.Select(result => result.Id), messy.Select(result => result.Id));
        Assert.Equal(90, messy.Single(result => result.Id == "build/clean").Score);
    }

    /// <summary>
    ///     Proves that a query without a word gives no result, and that a null query throws.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_QueryWithoutWord_GivesNothingAndNullThrows()
    {
        // Arrange
        var catalog = Big();
        var index = catalog.Scope.Data.Search;

        // Act
        var empty = SearchAll(catalog, string.Empty);
        var punctuation = SearchAll(catalog, " / - ");

        // Assert
        Assert.Empty(empty);
        Assert.Empty(punctuation);
        Assert.Throws<ArgumentNullException>(() => index.Search(catalog.Scope.Cards, null!));
        Assert.Throws<ArgumentNullException>(() => index.Search(null!, "x"));
        Assert.Throws<ArgumentNullException>(() => SearchIndex.Build(null!));
    }

    /// <summary>
    ///     Proves that the name of a mount does not boost the cards below it, because the local id is indexed.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_MountedSource_DoesNotBoostChildrenByTheMountName()
    {
        // Arrange
        var catalog = HelpCatalog.Create(builder => builder.AddMountedSource(CatalogBuilding.Fixture("big"), "zebra"));

        // Act
        var byMount = SearchAll(catalog, "zebra");
        var byLocalId = SearchAll(catalog, "clean");

        // Assert
        Assert.DoesNotContain(byMount, result => result.Id.StartsWith("zebra/", StringComparison.Ordinal));
        Assert.Contains(byLocalId, result => result.Id == "zebra/build/clean");
    }

    /// <summary>
    ///     Proves that results are ordered by score, then by depth within the source, then by global id.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_EqualScores_OrderByDepthThenId()
    {
        // Arrange: three cards that all score the same for the word "word"
        var catalog = CatalogBuilding.FromFiles(
            ("z.md", SourceReading.Card(title: "Other", summary: "A word.")),
            ("a/child.md", SourceReading.Card(title: "Other", summary: "A word.")),
            ("a.md", SourceReading.Card(title: "Other", summary: "A word.")),
            ("b.md", SourceReading.Card(title: "Other", summary: "A word.")));

        // Act
        var ids = SearchAll(catalog, "word").Select(result => result.Id).ToList();

        // Assert
        Assert.Equal(["a", "b", "z", "a/child"], ids);
    }

    /// <summary>
    ///     Proves that a word of the body text is found with the body weight and reported as <c>body</c>.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_BodyWord_MatchesOnBody()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "The fingerprint of the files.")));

        // Act
        var result = SearchAll(catalog, "fingerprint").Single();

        // Assert
        Assert.Equal(4 + 50, result.Score);
        Assert.Equal(["body"], result.MatchedOn);
    }

    /// <summary>
    ///     Proves that a word of a heading is found with the heading weight, above the body weight, and reported as
    ///     <c>heading</c>, while a number sign inside fenced code is body text.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_HeadingWord_MatchesOnHeading()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "Intro.\n\n## Fingerprints\n\nText.")),
            ("b.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "```shell\n# fingerprint\n```")));

        // Act
        var results = SearchAll(catalog, "fingerprint");

        // Assert
        Assert.Equal(["a", "b"], results.Select(result => result.Id));
        Assert.Equal(8 + 50, results[0].Score);
        Assert.Equal(["heading"], results[0].MatchedOn);
        Assert.Equal(4 + 50, results[1].Score);
        Assert.Equal(["body"], results[1].MatchedOn);
    }

    /// <summary>
    ///     Proves that the description of an example is searched as body text.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_ExampleDescription_MatchesOnBody()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(("e.md", SourceReading.Card(
            title: "Plain",
            summary: "Plain words.",
            extraFrontMatter: "examples:\n  - name: run\n    kind: command\n    language: shell\n    content: test run\n    description: Writes the trace matrix.\n")));

        // Act
        var result = SearchAll(catalog, "matrix").Single();

        // Assert
        Assert.Equal(["body"], result.MatchedOn);
    }

    /// <summary>
    ///     Proves that a word in the title or an alias ranks a card above a card that has the word only in its body.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_TitleMatch_RanksAboveBodyMatch()
    {
        // Arrange: the body card is listed first and repeats the word, but only its body has it
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "Stale here, stale there, stale everywhere.")),
            ("b.md", SourceReading.Card(title: "Stale sets", summary: "Plain words.")),
            ("c.md", SourceReading.Card(title: "Plain", summary: "Plain words.", extraFrontMatter: "aliases:\n  - stale\n")));

        // Act
        var ids = SearchAll(catalog, "stale").Select(result => result.Id);

        // Assert
        Assert.Equal(["c", "b", "a"], ids);
    }

    /// <summary>
    ///     Proves that inflected forms of a word in the query and in the card reduce to the same stem in an English
    ///     catalog, and that a word with a digit is kept as written.
    /// </summary>
    /// <param name="cardWord">The word written in the body of the card.</param>
    /// <param name="query">The word searched for.</param>
    [Theory]
    [InlineData("suppress", "suppressed")]
    [InlineData("suppress", "suppressing")]
    [InlineData("suppress", "suppression")]
    [InlineData("suppressed", "suppresses")]
    [InlineData("mapping", "mappings")]
    [InlineData("mappings", "map")]
    [InlineData("mapped", "map")]
    [InlineData("library", "libraries")]
    [InlineData("matches", "match")]
    [InlineData("configured", "configure")]
    [InlineData("stale", "Stale")]
    [InlineData("MD013", "md013")]
    public void SearchIndex_Search_InflectedForms_MatchTheirStem(string cardWord, string query)
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: $"Some {cardWord} here.")));

        // Act
        var result = SearchAll(catalog, query).Single();

        // Assert: an exact body match plus the bonus for all words
        Assert.Equal(4 + 50, result.Score);
    }

    /// <summary>
    ///     Proves that plural folding is symmetric: the singular and the plural of a word find each other in both
    ///     directions, also where the plural adds <c>es</c> to a word that ends in <c>s</c>.
    /// </summary>
    /// <param name="singular">The singular form.</param>
    /// <param name="plural">The plural form.</param>
    [Theory]
    [InlineData("bus", "buses")]
    [InlineData("status", "statuses")]
    [InlineData("class", "classes")]
    [InlineData("analysis", "analyses")]
    [InlineData("release", "releases")]
    [InlineData("box", "boxes")]
    [InlineData("policy", "policies")]
    [InlineData("rule", "rules")]
    public void SearchIndex_Search_SingularAndPlural_FindEachOther(string singular, string plural)
    {
        // Arrange
        var singularCard = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: $"One {singular} here.")));
        var pluralCard = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: $"Two {plural} here.")));

        // Act
        var byPlural = SearchAll(singularCard, plural).Single().Score;
        var bySingular = SearchAll(pluralCard, singular).Single().Score;

        // Assert: an exact body match plus the bonus for all words, both ways
        Assert.Equal((4 + 50, 4 + 50), (byPlural, bySingular));
    }

    /// <summary>
    ///     Proves that a final <c>s</c> that is not a plural ending is kept, so a short word or a word that ends in
    ///     <c>us</c>, <c>is</c>, or <c>ss</c> is not folded into another word.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_NonPluralFinalS_IsNotFolded()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "A new tool.")),
            ("b.md", SourceReading.Card(title: "Other", summary: "Other words.", body: "A basic statue.")));

        // Act
        var news = SearchAll(catalog, "news");
        var basis = SearchAll(catalog, "basis");
        var status = SearchAll(catalog, "status");

        // Assert: news is not new, basis does not start basic, and status is not statue
        Assert.Empty(news);
        Assert.Empty(basis);
        Assert.Empty(status);
    }

    /// <summary>
    ///     Proves that a decomposed and a precomposed accented letter, a full-width form, and a letter outside the Basic
    ///     Multilingual Plane are found, in either case, because the index and the query are normalized to form KC and
    ///     read by Unicode scalar value.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_UnicodeForms_AreNormalizedAndReadByScalarValue()
    {
        // Arrange: e + U+0301, the precomposed e-acute, full-width letters and digits, and the capital letter U+10400,
        // which is outside the Basic Multilingual Plane
        const string decomposed = "cafe\u0301";
        const string precomposed = "caf\u00E9";
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: $"A {decomposed} here.")),
            ("b.md", SourceReading.Card(title: "Other", summary: "Other words.", body: "Rule \uFF2D\uFF24\uFF10\uFF11\uFF13.")),
            ("c.md", SourceReading.Card(title: "Third", summary: "Third words.", body: "The \U00010400x letter.")));

        // Act
        var cafe = SearchAll(catalog, precomposed).Single();
        var rule = SearchAll(catalog, "md013").Single();
        var supplementary = SearchAll(catalog, "\U00010428X").Single();

        // Assert: each word is an exact body match; the small letter U+10428 finds the capital U+10400
        Assert.Equal(("a", 4 + 50), (cafe.Id, cafe.Score));
        Assert.Equal(("b", 4 + 50), (rule.Id, rule.Score));
        Assert.Equal(("c", 4 + 50), (supplementary.Id, supplementary.Score));
    }

    /// <summary>
    ///     Proves that normalization and tokenization give the same tokens on every target framework, the .NET
    ///     Standard 2.0 build (tested on .NET Framework 4.8.1) reading scalar values without <c>Rune</c>: a ligature
    ///     and mathematical letters fold to plain letters, digits of another script are a word, a combining tilde
    ///     composes with its letter, and a lone surrogate ends a word.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_UnicodeTokens_AreTheSameOnEveryTarget()
    {
        // Arrange: U+FB01 (fi ligature), U+1D407 U+1D41E U+1D425 U+1D429 (bold Help), U+0663 U+0664 (Arabic-Indic 34),
        // n + U+0303 (combining tilde), and a lone high surrogate between two words (that body cannot be normalized,
        // so it is searched as written)
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "First", summary: "First card.", body: "The \uFB01le and \U0001D407\U0001D41E\U0001D425\U0001D429 text.")),
            ("b.md", SourceReading.Card(title: "Second", summary: "Second card.", body: "Count \u0663\u0664 items ma\u006E\u0303ana.")),
            ("c.md", SourceReading.Card(title: "Third", summary: "Third card.", body: "Split\uD800here and there.")));

        // Act
        var found = new[] { "FILE", "help", "\u0663\u0664", "split", "here", "ma\u00F1ana" }
            .Select(query => string.Join(",", SearchAll(catalog, query).Select(result => $"{result.Id}:{result.Score}:{result.IsWeak}")))
            .ToList();

        // Assert
        Assert.Equal(["a:54:True", "a:54:True", "b:54:True", "c:54:True", "c:54:True", "b:54:True"], found);
    }

    /// <summary>
    ///     Proves that a word that only shares its start with another stem is not stemmed into it, and that stemming is
    ///     not applied for a catalog of another language.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_StemmingRules_KeepUnrelatedWordsAndOtherLanguagesApart()
    {
        // Arrange
        var english = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "The class of the address.")));
        var source = HelpSource.FromFiles(
            SourceReading.Files(("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "Die mappings."))),
            "test");
        var german = CatalogBuilding.Create(source, builder => builder.Culture(CatalogBuilding.Culture("de-DE")));

        // Act
        var classes = SearchAll(english, "classes").Single().Score;
        var addressing = SearchAll(english, "addressing").Single().Score;
        var mapping = SearchAll(german, "mapping");

        // Assert: "classes" and "addressing" keep their double s; a German word only matches the start of a word
        Assert.Equal(4 + 50, classes);
        Assert.Equal(4 + 50, addressing);
        Assert.Equal(2 + 50, mapping.Single().Score);
    }

    /// <summary>
    ///     Proves that English stop words are dropped from a query unless the query has nothing else.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_StopWords_AreIgnored()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Suppress rules", summary: "Plain words.")),
            ("b.md", SourceReading.Card(title: "Plain", summary: "How to do it.")));

        // Act
        var question = SearchAll(catalog, "how do I suppress a rule");
        var onlyStopWords = SearchAll(catalog, "how to");

        // Assert: the question scores the two content words and is not weak; "how to" is searched as written
        Assert.Equal((30 + 30 + 50, false), (question.Single().Score, question.Single().IsWeak));
        Assert.Equal("b", onlyStopWords.Single().Id);
    }

    /// <summary>
    ///     Proves that a card found only by its body or headings is a weak match.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_BodyOnlyMatch_IsWeak()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "## Stale\n\nA stale set.")));

        // Act
        var result = SearchAll(catalog, "stale").Single();

        // Assert
        Assert.True(result.IsWeak);
    }

    /// <summary>
    ///     Proves that a card whose metadata matches some but not all significant words of the query is not weak: it
    ///     scores less than a card that matches every word, but it is about the query.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_PartialWordsWithMetadataMatch_IsNotWeak()
    {
        // Arrange: the views card names the camera and the model but never the word angle
        var catalog = CatalogBuilding.FromFiles(
            ("views.md", SourceReading.Card(title: "Camera views", summary: "Point the camera at the 3d model.")),
            ("other.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "An angle of the light.")));

        // Act
        var results = SearchAll(catalog, "camera angle for 3d model");

        // Assert: the views card is first and strong; the card found only by its body is weak
        Assert.Equal(["views", "other"], results.Select(result => result.Id));
        Assert.False(results[0].IsWeak);
        Assert.True(results[1].IsWeak);
    }

    /// <summary>
    ///     Proves that connective words such as <c>between</c> are stop words, so a question that names a card by its
    ///     title ranks that card first and strong above cards that only contain every word of the question in their
    ///     body.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_ConnectiveWords_AreStopWords()
    {
        // Arrange: the arrows card has no word between; the style card has every word, but only in its body
        var catalog = CatalogBuilding.FromFiles(
            ("arrows.md", SourceReading.Card(title: "Arrows", summary: "Arrowheads and connector lines.", body: "Connect two boxes.")),
            ("style.md", SourceReading.Card(title: "Style", summary: "Colors and strokes.", body: "## Arrow styles\n\nA line between two boxes.")));

        // Act
        var results = SearchAll(catalog, "arrow between boxes");

        // Assert: arrow in the id (40) and box in the body (4) are every significant word, +50
        Assert.Equal(("arrows", 40 + 4 + 50, false), (results[0].Id, results[0].Score, results[0].IsWeak));
    }

    /// <summary>
    ///     Proves that a card that matches part of the significant words of a query gains the same fraction of the
    ///     coverage bonus, rounded down.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_PartialCoverage_ScoresAFractionOfTheBonus()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Alpha beta", summary: "Plain words.")));

        // Act
        var result = SearchAll(catalog, "alpha beta gamma").Single();

        // Assert: two title words of three, plus 50 * 2 / 3 rounded down
        Assert.Equal(30 + 30 + 33, result.Score);
        Assert.False(result.IsWeak);
    }

    /// <summary>
    ///     Proves that the results above the first weak result keep their strong flag and every result below it is marked
    ///     weak, so the strong results are the run at the top of the rank order.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_StrongResultsAboveFirstWeak_StayStrong()
    {
        // Arrange: the top card names alpha in its title, the body card has every word in its body only
        var catalog = CatalogBuilding.FromFiles(
            ("top.md", SourceReading.Card(title: "Alpha", summary: "Plain words.", body: "Beta and gamma.")),
            ("body.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "Alpha, beta, and gamma.")),
            ("title.md", SourceReading.Card(title: "Gamma", summary: "Other words.")));

        // Act
        var results = SearchAll(catalog, "alpha beta gamma");

        // Assert: top 30 + 4 + 4 + 50 = 88 strong, body 62 weak, title 46 below the weak card and so weak
        Assert.Equal(
            [("top", 88, false), ("body", 62, true), ("title", 46, true)],
            results.Select(result => (result.Id, result.Score, result.IsWeak)));
    }

    /// <summary>
    ///     Proves that the weak flag does not move a result: a weak result that scores more ranks above a result whose
    ///     metadata matched, and that result is then marked weak too, so the strong results are a run at the top.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_WeakResultAboveStrongResult_KeepsRankAndDemotesTheLowerResult()
    {
        // Arrange: the body card has all three words in its body; the title card has one word in its title
        var catalog = CatalogBuilding.FromFiles(
            ("body.md", SourceReading.Card(title: "Plain", summary: "Plain words.", body: "Alpha, beta, and gamma.")),
            ("title.md", SourceReading.Card(title: "Gamma", summary: "Other words.")));

        // Act
        var results = SearchAll(catalog, "alpha beta gamma");

        // Assert: the body card scores 4 * 3 + 50 = 62 and the title card 30 + 16 = 46, so the weak card is first and
        // the title card below it is weak as well
        Assert.Equal(
            [("body", 62, true), ("title", 46, true)],
            results.Select(result => (result.Id, result.Score, result.IsWeak)));
    }

    /// <summary>
    ///     Proves that a card that matches every word of a query in its body ranks above the cards that match only a
    ///     generic word of the query in their metadata.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_FullCoverageBodyMatch_RanksAbovePartialMetadataMatches()
    {
        // Arrange: render is on ten of twenty-two cards, so it is not common
        var catalog = CatalogBuilding.GenericTitlesAmongOthers();

        // Act
        var results = SearchAll(catalog, "render turbulence");

        // Assert: the body card scores 4 + 4 + 50 = 58, each title card 30 + 25 = 55; the title cards rank below a
        // weak card, so they are weak too
        Assert.Equal(("supported", 58, true), (results[0].Id, results[0].Score, results[0].IsWeak));
        Assert.Equal(
            Enumerable.Range(1, 9).Select(number => ($"options{number}", 55, true)),
            results.Skip(1).Select(result => (result.Id, result.Score, result.IsWeak)));
    }

    /// <summary>
    ///     Proves that a word on most cards of the catalog does not make a result strong: when the only word that
    ///     matched the metadata of a card is common, the card is weak.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_WordOnMostCards_DoesNotMakeAResultStrong()
    {
        // Arrange: render is on ten of ten cards, so it is common; turbulence is on one
        var catalog = CatalogBuilding.GenericTitlesAndOneFullMatch();

        // Act
        var results = SearchAll(catalog, "render turbulence");

        // Assert: the card with both words is first and every result is weak
        Assert.Equal("supported", results[0].Id);
        Assert.All(results, result => Assert.True(result.IsWeak));
    }

    /// <summary>
    ///     Proves that a common word counts a quarter of its field score and a quarter of the share of a discriminating
    ///     word in the coverage bonus, and that it is still reported in the matched fields.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_CommonWord_CountsAQuarterOfItsWeight()
    {
        // Arrange
        var catalog = CatalogBuilding.GenericTitlesAndOneFullMatch();

        // Act
        var results = SearchAll(catalog, "render turbulence");

        // Assert: body card 4 / 4 + 4 + 50 * 5 / 5 = 55; each title card 30 / 4 + 50 * 1 / 5 = 7 + 10 = 17
        Assert.Equal(("supported", 55, true), (results[0].Id, results[0].Score, results[0].IsWeak));
        Assert.Equal(
            Enumerable.Range(1, 9).Select(number => ($"options{number}", 17, true, "title")),
            results.Skip(1).Select(result => (result.Id, result.Score, result.IsWeak, string.Join(",", result.MatchedOn))));
    }

    /// <summary>
    ///     Proves that a query whose words are all common keeps their full weights, so a one-word query of the main noun
    ///     of a tool ranks and labels the results as without the rule.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_QueryOfCommonWordsOnly_KeepsFullWeights()
    {
        // Arrange
        var catalog = CatalogBuilding.GenericTitlesAndOneFullMatch();

        // Act
        var results = SearchAll(catalog, "render");

        // Assert: each title card 30 + 50 and strong, the body card 4 + 50 and weak
        Assert.Equal(
            Enumerable.Range(1, 9).Select(number => ($"options{number}", 80, false)).Append(("supported", 54, true)),
            results.Select(result => (result.Id, result.Score, result.IsWeak)));
    }

    /// <summary>
    ///     Proves that a catalog of fewer than five cards has no common word, and that from five cards on a word on
    ///     every card is common.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_SmallCatalog_HasNoCommonWords()
    {
        // Arrange: render is on four of four cards in the first catalog and on five of five in the second
        var four = CatalogBuilding.GenericTitlesAndOneFullMatch(titleCards: 3);
        var five = CatalogBuilding.GenericTitlesAndOneFullMatch(titleCards: 4);

        // Act: a view of the title card alone, so that the weak body card does not rank above it
        var fourTitle = SearchAll(four.Where(card => card.Id == "options1"), "render turbulence").Single();
        var fiveTitle = SearchAll(five.Where(card => card.Id == "options1"), "render turbulence").Single();

        // Assert: four cards keep the full weight (30 + 25), five cards make render common (7 + 10)
        Assert.Equal((55, false), (fourTitle.Score, fourTitle.IsWeak));
        Assert.Equal((17, true), (fiveTitle.Score, fiveTitle.IsWeak));
    }

    /// <summary>
    ///     Proves that the common words are counted on the whole catalog, not on the view that is searched, so a view
    ///     that hides cards gives the same scores.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_CommonWordsAcrossViews_AreCountedOnTheWholeCatalog()
    {
        // Arrange: the view shows only two of the ten cards, on which render would not be common alone
        var catalog = CatalogBuilding.GenericTitlesAndOneFullMatch();
        var view = catalog.Where(card => card.Id is "options1" or "supported");

        // Act
        var whole = SearchAll(catalog, "render turbulence").Where(result => result.Id is "options1" or "supported");
        var shown = SearchAll(view, "render turbulence");

        // Assert
        Assert.Equal(
            whole.Select(result => (result.Id, result.Score, result.IsWeak)),
            shown.Select(result => (result.Id, result.Score, result.IsWeak)));
    }

    /// <summary>
    ///     Proves that a card whose summary covers the rare words of a question outranks a card whose id holds only words
    ///     that every card shares.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_CoverageOfRareWords_OutranksIdMatchOfCommonWords()
    {
        // Arrange
        var catalog = CatalogBuilding.RequirementsLike();

        // Act
        var results = SearchAll(catalog, "split requirements across multiple files");

        // Assert: the summary card scores 64 and comes first; the id card scores 51
        Assert.Equal(("includes/hierarchy", 64, false), (results[0].Id, results[0].Score, results[0].IsWeak));
        var sections = results.Single(result => result.Id == "requirements-file/sections");
        Assert.Equal(51, sections.Score);
    }

    /// <summary>
    ///     Proves that a query whose words name a card in its metadata keeps that card first, as before the coverage
    ///     ranking: a regression guard for questions that already ranked well.
    /// </summary>
    /// <param name="query">The query.</param>
    /// <param name="expected">The id of the card that must be first.</param>
    [Theory]
    [InlineData("orphaned requirements", "orphans")]
    [InlineData("child requirement not found", "errors")]
    public void SearchIndex_Search_EarlierWins_StillRankFirst(string query, string expected)
    {
        // Arrange: cards shaped like the orphans and requirement-errors cards of a requirements tool
        var catalog = CatalogBuilding.FromFiles(
            ("orphans.md", SourceReading.Card(title: "Orphans", summary: "Find orphaned requirements.")),
            ("requirements.md", SourceReading.Card(title: "Requirements", summary: "The requirements file.", body: "A child requirement and orphaned items.")),
            ("errors.md", SourceReading.Card(title: "Requirement errors", summary: "Child requirement not found and other errors.")));

        // Act
        var first = SearchAll(catalog, query)[0];

        // Assert
        Assert.Equal((expected, false), (first.Id, first.IsWeak));
    }

    /// <summary>
    ///     Proves that a card whose metadata matches the query is not weak even when a heading or its body scores more
    ///     for the same word, such as a prefix of a summary word below an exact heading word.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_MetadataPrefixBelowExactHeading_IsNotWeak()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Plain", summary: "Configure the tool.", body: "## Config\n\nText.")),
            ("b.md", SourceReading.Card(title: "Other", summary: "The runner starts.", body: "## Run\n\nText.")));

        // Act
        var config = SearchAll(catalog, "config").Single();
        var run = SearchAll(catalog, "run").Single();

        // Assert: the summary matched as a prefix, so neither card is weak
        Assert.Equal((false, true), (config.IsWeak, config.MatchedOn.Contains("summary")));
        Assert.Equal((false, true), (run.IsWeak, run.MatchedOn.Contains("summary")));
    }

    /// <summary>
    ///     Proves that a card that matches every word in its title is not weak, even when its body has the words too.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_TitleMatch_IsNotWeak()
    {
        // Arrange
        var catalog = CatalogBuilding.FromFiles(
            ("a.md", SourceReading.Card(title: "Evidence", summary: "Plain words.", body: "Evidence is recorded.")));

        // Act
        var result = SearchAll(catalog, "evidence").Single();

        // Assert: the body repeats the word, but only the title is reported
        Assert.False(result.IsWeak);
        Assert.Equal(["title"], result.MatchedOn);
    }

    /// <summary>
    ///     Proves that a catalog of two hundred cards with a paragraph of body each is indexed and finds every card by
    ///     the one word that only its body has, first.
    /// </summary>
    [Fact]
    public void SearchIndex_Search_TwoHundredCards_FindEachCardByItsBodyWord()
    {
        // Arrange: every card shares a paragraph of common words and has one word of its own
        const string common = "The tool reads the settings, checks every file, and writes a report of the results. ";
        var files = Enumerable.Range(0, 200)
            .Select(number => ($"card{number:D3}.md", SourceReading.Card(
                title: $"Card {number}",
                summary: "One of many cards.",
                body: string.Concat(Enumerable.Repeat(common, 5)) + $"Only here: unique{number:D3}.")))
            .ToArray();
        var catalog = CatalogBuilding.FromFiles(files);

        // Act
        var firsts = Enumerable.Range(0, 200).Select(number => SearchAll(catalog, $"unique{number:D3}")[0].Id).ToList();
        var shared = SearchAll(catalog, "reports");

        // Assert
        Assert.Equal(Enumerable.Range(0, 200).Select(number => $"card{number:D3}"), firsts);
        Assert.Equal(200, shared.Count);
    }

    /// <summary>
    ///     Proves that suggestions are the closest names within the distance rule, ordered by distance and then by the ordinal order of the candidates.
    /// </summary>
    [Fact]
    public void SearchIndex_Suggest_Candidates_AreFilteredByDistanceAndOrdered()
    {
        // Arrange
        string[] candidates = ["tags", "tests", "tag", "build", "Tags", "stage"];

        // Act
        var close = SearchIndex.Suggest("tab", candidates, 3);
        var limited = SearchIndex.Suggest("tab", candidates, 1);
        var none = SearchIndex.Suggest("zzzzzz", candidates, 3);

        // Assert: "tag" is one change away, "Tags" and "tags" are two; "stage" and "tests" are too far
        Assert.Equal(["tag", "Tags", "tags"], close);
        Assert.Equal(["tag"], limited);
        Assert.Empty(none);
    }

    /// <summary>
    ///     Proves that the accepted distance grows with the length of the word: two for short words, a third of the length
    ///     for longer ones, ignoring case.
    /// </summary>
    [Fact]
    public void SearchIndex_Suggest_LongWords_AcceptAThirdOfTheLength()
    {
        // Arrange
        string[] candidates = ["configuration"];

        // Act: "configuration" has 13 letters, so 4 changes are accepted for a 13-letter word, 2 for a short one
        var four = SearchIndex.Suggest("configuration".Remove(10).ToUpperInvariant() + new string('X', 3), candidates, 3);
        var five = SearchIndex.Suggest("configuration".Remove(9) + new string('X', 5), candidates, 3);
        var shortWord = SearchIndex.Suggest("tags".Remove(3) + "zz", ["tags"], 3);
        var tooFar = SearchIndex.Suggest("tags".Remove(3) + "zzz", ["tags"], 3);

        // Assert
        Assert.Equal(["configuration"], four);
        Assert.Empty(five);
        Assert.Equal(["tags"], shortWord);
        Assert.Empty(tooFar);
    }

    /// <summary>
    ///     Proves that a word that is the start of one segment of the candidates ranks those candidates ahead of the
    ///     candidates that are closer by edit distance, the shortest first, with the typos after them.
    /// </summary>
    [Fact]
    public void SearchIndex_Suggest_UniquePrefix_RanksAheadOfTypos()
    {
        // Arrange: "seq" is two changes from "er" and the start of "sequence"
        string[] candidates = ["er", "pie", "mermaid/sequence", "sequence"];

        // Act
        var suggestions = SearchIndex.Suggest("seq", candidates, 3);

        // Assert
        Assert.Equal(["sequence", "mermaid/sequence", "er"], suggestions);
    }

    /// <summary>
    ///     Proves that a prefix match counts for any segment of an id, including the first and the last, and that a word
    ///     of several segments completes a candidate of as many segments one segment at a time.
    /// </summary>
    [Fact]
    public void SearchIndex_Suggest_PrefixOfAnySegment_FindsTheCandidate()
    {
        // Arrange
        string[] candidates = ["app", "app/deliverables", "vega-lite", "vega-lite/data", "diagram/er", "diagram/sequence"];

        // Act
        var last = SearchIndex.Suggest("deliver", candidates, 3);
        var first = SearchIndex.Suggest("VEGA", candidates, 3);
        var path = SearchIndex.Suggest("diag/seq", candidates, 3);

        // Assert
        Assert.Equal(["app/deliverables"], last);
        Assert.Equal(["vega-lite", "vega-lite/data"], first);
        Assert.Equal(["diagram/sequence"], path);
    }

    /// <summary>
    ///     Proves that a prefix that completes to more than three different words does not rank its completions ahead,
    ///     so they count only by their edit distance, while a prefix that completes to three words does.
    /// </summary>
    [Fact]
    public void SearchIndex_Suggest_AmbiguousPrefix_CountsOnlyByDistance()
    {
        // Arrange: "con" starts four words in the first list and three in the second; each is more than two changes away
        string[] four = ["configuration", "console", "connect", "contour"];
        string[] three = ["configuration", "console", "connect"];

        // Act
        var ambiguous = SearchIndex.Suggest("con", four, 3);
        var nearUnique = SearchIndex.Suggest("con", three, 3);

        // Assert
        Assert.Empty(ambiguous);
        Assert.Equal(["configuration", "connect", "console"], nearUnique);
    }

    /// <summary>
    ///     Proves that invalid arguments are rejected.
    /// </summary>
    [Fact]
    public void SearchIndex_Suggest_InvalidArguments_Throw()
    {
        // Arrange / Act / Assert
        Assert.Throws<ArgumentNullException>(() => SearchIndex.Suggest(null!, [], 3));
        Assert.Throws<ArgumentNullException>(() => SearchIndex.Suggest("a", null!, 3));
        Assert.Throws<ArgumentOutOfRangeException>(() => SearchIndex.Suggest("a", [], 0));
    }

    /// <summary>
    ///     Proves that the coverage bonus of huge aggregate weights is the share of the matched weight, computed without
    ///     wrapping: a weight of 100 million of 100 million earns the full bonus of 50, and 200 million of 300 million
    ///     earns 33.
    /// </summary>
    [Fact]
    public void SearchIndex_CombineScore_HugeMatchedWeight_KeepsTheShareOfTheCoverageBonus()
    {
        // Act
        var full = SearchIndex.CombineScore(0, 100_000_000, 100_000_000, false);
        var twoThirds = SearchIndex.CombineScore(0, 200_000_000, 300_000_000, false);

        // Assert
        Assert.Equal(50, full);
        Assert.Equal(33, twoThirds);
    }

    /// <summary>
    ///     Proves that a score whose sum is beyond the largest 32-bit integer saturates at that value instead of wrapping
    ///     negative, and that a sum just below it is not clamped early.
    /// </summary>
    [Fact]
    public void SearchIndex_CombineScore_SumBeyondTheIntRange_SaturatesAtMaxValue()
    {
        // Act
        var beyond = SearchIndex.CombineScore(int.MaxValue, 4, 4, true);
        var below = SearchIndex.CombineScore(int.MaxValue - 200, 4, 4, true);

        // Assert: the coverage bonus of 50 and the whole-query bonus of 100 are added in full below the limit
        Assert.Equal(int.MaxValue, beyond);
        Assert.Equal(int.MaxValue - 50, below);
    }
}
