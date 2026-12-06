using DemaConsulting.HelpCards.Catalog;
using DemaConsulting.HelpCards.Loading;
using DemaConsulting.HelpCards.Tests.TestSupport;

namespace DemaConsulting.HelpCards.Tests.Catalog;

/// <summary>
///     Unit tests for <see cref="PathResolver"/>.
/// </summary>
public class PathResolverTests
{
    /// <summary>
    ///     Gets the scope of a small tree where <c>a</c> has the alias <c>first</c> and <c>a/b</c> the alias <c>second</c>.
    /// </summary>
    /// <returns>The scope.</returns>
    private static CatalogScope TreeScope()
    {
        return CatalogScope.All(CatalogBuilding.Compose(
            ("a.md", SourceReading.Card(extraFrontMatter: "aliases:\n  - first\n")),
            ("a/b.md", SourceReading.Card(extraFrontMatter: "aliases:\n  - second\n")),
            ("c.md", SourceReading.Card())).Data!);
    }

    /// <summary>
    ///     Proves that segments match names and aliases ignoring case and may be separated by slashes or white space.
    /// </summary>
    [Fact]
    public void PathResolver_Find_Forms_ReturnsCard()
    {
        // Arrange
        var scope = TreeScope();
        (string Path, string ExpectedId)[] cases =
        [
            ("a/b", "a/b"), ("First Second", "a/b"), ("a\tSECOND", "a/b"), ("/a//b/", "a/b"), ("c", "c")
        ];

        // Act / Assert
        foreach (var (path, expectedId) in cases)
        {
            Assert.Equal(expectedId, PathResolver.Find(scope, path)?.Id);
        }
    }

    /// <summary>
    ///     Proves that a failure names the parent, the segment, and the valid names at that level.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_UnknownSegment_ReportsParentSegmentAndNames()
    {
        // Arrange / Act
        var match = PathResolver.Resolve(TreeScope(), "a x");

        // Assert
        Assert.Null(match.Card);
        Assert.Equal("a", match.ParentId);
        Assert.Equal("x", match.UnknownSegment);
        Assert.Equal(["b"], match.ValidNames);
    }

    /// <summary>
    ///     Proves that an empty path names nothing and lists the root names.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_EmptyPath_ListsRoots()
    {
        // Arrange / Act
        var match = PathResolver.Resolve(TreeScope(), "  ");

        // Assert
        Assert.Null(match.Card);
        Assert.Null(match.ParentId);
        Assert.Null(match.UnknownSegment);
        Assert.Equal(["a", "c"], match.ValidNames);
    }

    /// <summary>
    ///     Proves that a hidden target is reported like an unknown segment and a hidden parent is walked through.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_HiddenTarget_IsReportedAsUnknownAndHiddenParentIsWalkedThrough()
    {
        // Arrange
        var scope = TreeScope().Restrict(node => node.Id != "a");

        // Act
        var hiddenTarget = PathResolver.Resolve(scope, "a");
        var throughHidden = PathResolver.Resolve(scope, "a b");

        // Assert
        Assert.Null(hiddenTarget.Card);
        Assert.Equal("a", hiddenTarget.UnknownSegment);
        Assert.Equal(["c"], hiddenTarget.ValidNames);
        Assert.Equal("a/b", throughHidden.Card?.Id);
    }

    /// <summary>
    ///     Proves that a hidden nested target reports its real parent and the visible siblings.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_HiddenNestedTarget_ReportsRealParent()
    {
        // Arrange
        var scope = TreeScope().Restrict(node => node.Id != "a/b");

        // Act
        var match = PathResolver.Resolve(scope, "a b");

        // Assert
        Assert.Null(match.Card);
        Assert.Equal("a", match.ParentId);
        Assert.Equal("b", match.UnknownSegment);
        Assert.Empty(match.ValidNames);
    }

    /// <summary>
    ///     Proves that a failed segment below a hidden parent never names the hidden parent, and that the names of the
    ///     level are the visible children of the hidden card.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_FailureBelowHiddenParent_NamesNearestVisibleAncestor()
    {
        // Arrange
        var scope = TreeScope().Restrict(node => node.Id != "a");

        // Act
        var match = PathResolver.Resolve(scope, "a x");

        // Assert
        Assert.Null(match.Card);
        Assert.Null(match.ParentId);
        Assert.Equal("x", match.UnknownSegment);
        Assert.Equal(["b"], match.ValidNames);
    }

    /// <summary>
    ///     Proves that an alias of a translation is matched in its normalized form, whichever form the path uses.
    /// </summary>
    [Fact]
    public void PathResolver_Find_TranslationAliasInDecomposedForm_MatchesNormalizedAlias()
    {
        // Arrange: the translation lists the alias with a combining accent (decomposed)
        var files = SourceReading.Files(
            ("a.md", SourceReading.Card()),
            ("a.de.md", SourceReading.Card(extraFrontMatter: "aliases:\n  - cafe\u0301\n")));
        var source = HelpSource.FromFiles(files, "test");
        var data = CatalogBuilding.Compose(source, builder => builder.Culture(CatalogBuilding.Culture("de"))).Data!;
        var scope = CatalogScope.All(data);

        // Act / Assert
        Assert.Equal("a", PathResolver.Find(scope, "caf\u00e9")?.Id);
        Assert.Equal("a", PathResolver.Find(scope, "cafe\u0301")?.Id);
    }

    /// <summary>
    ///     Proves that a failed walk suggests the global id of the closest visible card, the valid prefix when a later
    ///     segment is far from every card, and none when the first segment is far from every card.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_UnknownSegment_SuggestsGlobalIdOfClosestCard()
    {
        // Arrange
        var scope = TreeScope();

        // Act
        var close = PathResolver.Resolve(scope, "a bx");
        var farBelow = PathResolver.Resolve(scope, "a qqqqqq");
        var farTop = PathResolver.Resolve(scope, "qqqqqq");
        var empty = PathResolver.Resolve(scope, string.Empty);

        // Assert
        Assert.Equal("a/b", close.Suggestion);
        Assert.Equal("a", farBelow.Suggestion);
        Assert.Null(farTop.Suggestion);
        Assert.Null(empty.Suggestion);
    }

    /// <summary>
    ///     Gets the scope of a diagram tree in which <c>diagram/chart/settings</c> and <c>diagram/class/settings</c>
    ///     are cousins, with an <c>svg/arrows</c> card elsewhere.
    /// </summary>
    /// <returns>The scope.</returns>
    private static CatalogScope DiagramScope()
    {
        return CatalogScope.All(CatalogBuilding.Compose(
            ("diagram.md", SourceReading.Card()),
            ("diagram/chart.md", SourceReading.Card()),
            ("diagram/chart/settings.md", SourceReading.Card()),
            ("diagram/class.md", SourceReading.Card()),
            ("diagram/class/settings.md", SourceReading.Card()),
            ("svg.md", SourceReading.Card()),
            ("svg/arrows.md", SourceReading.Card())).Data!);
    }

    /// <summary>
    ///     Proves that an unknown word after a valid path suggests the longest valid prefix, not a cousin of it whose id
    ///     is close to the whole typed path, and reports the words after the prefix.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_UnknownWordAfterValidPath_SuggestsTheLongestValidPrefix()
    {
        // Arrange
        var scope = DiagramScope();

        // Act
        var match = PathResolver.Resolve(scope, "diagram chart settings more");

        // Assert
        Assert.Null(match.Card);
        Assert.Equal(("diagram/chart/settings", "more"), (match.ParentId, match.UnknownSegment));
        Assert.Equal(["diagram/chart/settings"], match.Suggestions);
        Assert.Equal(["more"], match.Remainder);
    }

    /// <summary>
    ///     Proves that a name typed below a valid path that names a card elsewhere exactly still suggests that card.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_ExactNameElsewhereAfterValidPath_IsStillSuggested()
    {
        // Arrange
        var scope = DiagramScope();

        // Act
        var match = PathResolver.Resolve(scope, "diagram arrows");

        // Assert
        Assert.Equal(["svg/arrows"], match.Suggestions);
    }

    /// <summary>
    ///     Gets the scope of a tree with a card <c>reports/matrix</c> that has the alias <c>trace-matrix</c>, below a
    ///     root whose name is not close to either word.
    /// </summary>
    /// <returns>The scope.</returns>
    private static CatalogScope ReportsScope()
    {
        return CatalogScope.All(CatalogBuilding.Compose(
            ("reports.md", SourceReading.Card()),
            ("reports/matrix.md", SourceReading.Card(extraFrontMatter: "aliases:\n  - trace-matrix\n")),
            ("lint.md", SourceReading.Card())).Data!);
    }

    /// <summary>
    ///     Proves that an alias of a card below another card, typed at the top level, suggests the global id of that card.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_AliasOfDeeperCard_SuggestsItsGlobalId()
    {
        // Arrange / Act
        var match = PathResolver.Resolve(ReportsScope(), "trace-matrix");

        // Assert
        Assert.Null(match.Card);
        Assert.Equal("reports/matrix", match.Suggestion);
    }

    /// <summary>
    ///     Proves that the name of a card below another card, typed at the top level or misspelled at its own level,
    ///     suggests the global id of that card.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_LeafNameOfDeeperCard_SuggestsItsGlobalId()
    {
        // Arrange
        var scope = ReportsScope();

        // Act
        var leaf = PathResolver.Resolve(scope, "matrix");
        var misspelled = PathResolver.Resolve(scope, "reports matrix2");

        // Assert
        Assert.Equal(("reports/matrix", "reports/matrix"), (leaf.Suggestion, misspelled.Suggestion));
    }

    /// <summary>
    ///     Proves that among cards at the same distance, a card at the level that failed wins, then the shallower card,
    ///     then the card whose global id comes first in ordinal order, at the top level and inside the subtree of a
    ///     valid prefix, and that a close card outside that subtree is not a candidate.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_EqualDistance_PrefersSiblingThenShallowerThenId()
    {
        // Arrange: bz, bw, by, and bv are each one change from bx
        static CatalogScope Scope(params string[] files) => CatalogScope.All(CatalogBuilding.Compose(
            files.Select(file => (file, SourceReading.Card())).ToArray()).Data!);
        var sibling = Scope("a.md", "a/long-name.md", "a/bz.md", "a/c.md", "a/c/by.md", "bw.md");
        var deeper = Scope("a.md", "a/long-name.md", "a/d.md", "a/d/bv.md", "a/c.md", "a/c/by.md", "bw.md");
        var topRoot = Scope("a.md", "a/long-name.md", "a/bz.md", "bw.md");
        var topDeep = Scope("a.md", "a/long-name.md", "r.md", "r/bv.md", "q.md", "q/by.md");

        // Act
        var below = new[] { sibling, deeper }.Select(scope => PathResolver.Resolve(scope, "a bx").Suggestion);
        var top = new[] { topRoot, topDeep }.Select(scope => PathResolver.Resolve(scope, "bx").Suggestion);

        // Assert: below a, the sibling a/bz wins, then a/c/by by id; the root bw is outside the subtree
        Assert.Equal(["a/bz", "a/c/by"], below);
        Assert.Equal(["bw", "q/by"], top);
    }

    /// <summary>
    ///     Proves that a card hidden by a view is never suggested, even when its alias is typed exactly.
    /// </summary>
    [Fact]
    public void PathResolver_Resolve_HiddenCard_IsNeverSuggested()
    {
        // Arrange
        var scope = ReportsScope().Restrict(node => node.Id != "reports/matrix");

        // Act
        var alias = PathResolver.Resolve(scope, "trace-matrix");
        var name = PathResolver.Resolve(scope, "matrix");

        // Assert
        Assert.Equal((null, null), (alias.Suggestion, name.Suggestion));
    }

    /// <summary>
    ///     Proves that the cards named by a word anywhere in the tree are found by name or alias, ignoring case, visible
    ///     cards only, ordered by depth and then by global id.
    /// </summary>
    [Fact]
    public void PathResolver_FindByName_NameOrAlias_FindsVisibleCardsByDepthThenId()
    {
        // Arrange: y/deep/marks is deeper than x/marks, and the root card z has the alias marks
        var scope = CatalogScope.All(CatalogBuilding.Compose(
            ("x.md", SourceReading.Card()),
            ("x/marks.md", SourceReading.Card()),
            ("y.md", SourceReading.Card()),
            ("y/deep.md", SourceReading.Card()),
            ("y/deep/marks.md", SourceReading.Card()),
            ("w.md", SourceReading.Card()),
            ("w/marks.md", SourceReading.Card()),
            ("z.md", SourceReading.Card(extraFrontMatter: "aliases:\n  - marks\n"))).Data!);
        var view = scope.Restrict(node => node.Id != "w/marks");

        // Act
        var found = PathResolver.FindByName(view, "MARKS").Select(node => node.Id);
        var none = PathResolver.FindByName(view, "nothing");

        // Assert
        Assert.Equal(["z", "x/marks", "y/deep/marks"], found);
        Assert.Empty(none);
    }

    /// <summary>
    ///     Proves that null arguments are rejected.
    /// </summary>
    [Fact]
    public void PathResolver_NullArguments_ThrowArgumentNullException()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => PathResolver.Resolve(null!, "a"));
        Assert.Throws<ArgumentNullException>(() => PathResolver.Resolve(TreeScope(), null!));
    }
}
