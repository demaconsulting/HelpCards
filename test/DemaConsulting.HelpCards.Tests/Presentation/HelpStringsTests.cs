using System.Globalization;
using DemaConsulting.HelpCards.Presentation;

namespace DemaConsulting.HelpCards.Tests.Presentation;

/// <summary>
///     Unit tests for <see cref="HelpStrings"/>.
/// </summary>
public class HelpStringsTests
{
    /// <summary>
    ///     Proves that the headings and labels of the chrome are the English words of the layout.
    /// </summary>
    [Fact]
    public void HelpStrings_Chrome_HeadingsAndLabels_AreEnglish()
    {
        // Assert
        Assert.Equal("Subtopics", HelpStrings.SubtopicsHeading);
        Assert.Equal("Examples", HelpStrings.ExamplesHeading);
        Assert.Equal("See also", HelpStrings.SeeAlsoHeading);
        Assert.Equal("Subtopics with examples", HelpStrings.ExamplesBelowHeading);
        Assert.Equal("Examples", HelpStrings.ExampleNamesLabel);
        Assert.Equal("This card has no examples of its own.", HelpStrings.NoOwnExamples);
        Assert.Equal("There are no help cards.", HelpStrings.NoCards);
        Assert.Equal("## Subtopics", HelpStrings.Heading(HelpStrings.SubtopicsHeading));
        Assert.Equal("# Tags: examples", HelpStrings.ExamplesTitle("Tags"));
        Assert.Equal("Also known as:", HelpStrings.Label(HelpStrings.AliasesLabel, false));
        Assert.Equal("**Tags:**", HelpStrings.Label(HelpStrings.TagsLabel, true));
    }

    /// <summary>
    ///     Proves that the hint sentences name the command and the placeholder of the example name.
    /// </summary>
    [Fact]
    public void HelpStrings_Hints_NameTheCommand()
    {
        // Act
        var many = HelpStrings.PrintExamplesHint("tool help a");
        var one = HelpStrings.PrintOneExampleHint("tool help a");

        // Assert
        Assert.Equal("Print them in full with: tool help a --examples", many);
        Assert.Equal("Print one alone with: tool help a --example <name>", one);
        Assert.Equal("No help cards match 'x y'.", HelpStrings.NoResults("x y"));
    }

    /// <summary>
    ///     Proves that the sentences of the index and of a path that names nothing name the commands and the names they
    ///     are given, one sentence each.
    /// </summary>
    [Fact]
    public void HelpStrings_LookupHints_IndexAndNotFound_NameTheCommandsAndNames()
    {
        // Act
        var search = HelpStrings.SearchCommand("tool help", HelpStrings.SearchWordsPlaceholder);

        // Assert
        Assert.Equal("Options", HelpStrings.OptionsLabel);
        Assert.Equal("Help topics (tool help <topic>):", HelpStrings.TopicsHeading("tool help <topic>"));
        Assert.Equal("Did you mean 'tool help setup'?", HelpStrings.DidYouMean("tool help setup"));
        Assert.Equal("Did you mean 'tool help a b', without 'c d'?", HelpStrings.DidYouMeanWithout("tool help a b", "c d"));
        Assert.Equal("Topics: a, b.", HelpStrings.ValidNames(null, ["a", "b"], 10));
        Assert.Equal("Subtopics of 'a': b, c.", HelpStrings.ValidNames("a", ["b", "c"], 10));
        Assert.Equal("Topics: a, b, and 2 more.", HelpStrings.ValidNames(null, ["a", "b", "c", "d"], 2));
        Assert.Equal("Examples: a, and 2 more.", HelpStrings.ExampleNames(["a", "b", "c"], 1));
        Assert.Equal("tool help --search \"<words>\"", search);
        Assert.Equal("List the topics with 'tool help'.", HelpStrings.ListHint(null, "tool help"));
        Assert.Equal("List the subtopics of 'a' with 'tool help a'.", HelpStrings.ListHint("a", "tool help a"));
        Assert.Equal("List the examples of 'a' with 'tool help a --examples'.", HelpStrings.ExamplesListHint("a", "tool help a --examples"));
        Assert.Equal("'a/b' has no subtopics.", HelpStrings.NoSubtopics("a/b"));
        Assert.Equal("Search with 'tool help --search \"<words>\"'.", HelpStrings.SearchHint(search));
    }

    /// <summary>
    ///     Proves that a list one name over the maximum lists every name instead of counting the last one, and that two
    ///     names over the maximum are counted.
    /// </summary>
    [Fact]
    public void HelpStrings_ValidNames_OneOverTheMaximum_ListsEveryName()
    {
        // Arrange
        var eleven = Enumerable.Range(1, 11).Select(number => $"n{number}").ToList();
        var twelve = Enumerable.Range(1, 12).Select(number => $"n{number}").ToList();

        // Act
        var all = HelpStrings.ValidNames(null, eleven, 10);
        var counted = HelpStrings.ValidNames(null, twelve, 10);
        var examples = HelpStrings.ExampleNames(eleven, 10);

        // Assert
        Assert.Equal($"Topics: {string.Join(", ", eleven)}.", all);
        Assert.Equal($"Topics: {string.Join(", ", twelve.Take(10))}, and 2 more.", counted);
        Assert.Equal($"Examples: {string.Join(", ", eleven)}.", examples);
    }

    /// <summary>
    ///     Proves that the words of the search heading join to the heading line and keep the command in parentheses as
    ///     one word.
    /// </summary>
    [Fact]
    public void HelpStrings_SearchHeadingWords_KeepTheCommandAsOneWord()
    {
        // Act
        var words = HelpStrings.SearchHeadingWords("two  words", "tool help <topic>");

        // Assert
        Assert.Equal(["Help", "cards", "matching", "'two", "words'", "(tool help <topic>):"], words);
    }

    /// <summary>
    ///     Proves that the lines for the expected result of a command example name the exit code and the fragment.
    /// </summary>
    [Fact]
    public void HelpStrings_ExpectedResult_Text()
    {
        // Act / Assert
        Assert.Equal("Expected exit code: 2", HelpStrings.ExpectedExitCode(2));
        Assert.Equal("Expected exit code: 255", HelpStrings.ExpectedExitCode(255));
        Assert.Equal("Expected output contains: No problems", HelpStrings.ExpectedOutputContains("No problems"));
    }

    /// <summary>
    ///     Proves that the chrome does not depend on the current culture of the machine.
    /// </summary>
    [Fact]
    public void HelpStrings_Chrome_DoesNotDependOnCurrentCulture()
    {
        // Arrange: a culture with unusual casing and formatting rules
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");

            // Act
            var heading = HelpStrings.Heading(HelpStrings.SeeAlsoHeading);
            var title = HelpStrings.ExamplesTitle("INFO");

            // Assert
            Assert.Equal("## See also", heading);
            Assert.Equal("# INFO: examples", title);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
