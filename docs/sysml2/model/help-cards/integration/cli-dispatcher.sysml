package HelpCards_CliDispatcher {
    private import SoftwareItemMetadata::*;
    private import HelpCards_CliArgumentParser::*;
    private import HelpCards_HelpCatalog::*;

    part def CliDispatcher {
        doc /* Runs one help command: it reads the arguments, offers a card command to the fallback resolver of the tool, builds the catalog with the configuration or the factory of the tool only then, selects the answer of the mode (index, card, examples, example, search, or tags) with the command link style, and writes it, to the writer or the provider of the options at that moment, with the exit code of the contract. In text the index lists the topics as paths to type under a heading that shows the command and ends with one line of every option, search results are listed as paths under a heading that shows the command once, in rank order with the weak matches that rank after the last strong one under Possibly related (after a blank line under No strong matches; possibly related when every match is weak), a card leaves out its tags and aliases, and an unknown card is reported with one hint sentence per line (the command of the suggested card, or of the valid prefix with the words to leave out, the valid names, how to list them unless the suggestion is the prefix, and how to search), while a bare name that several cards share is reported as ambiguous with their global ids. The exit codes are 0 for success, 2 for wrong arguments and unknown names, 70 for a defective catalog, unless the tool maps the exit codes in its options. A tool with a JSON contract of its own also supplies the envelope of every JSON document and the body of a JSON error, and a tool with a text layout of its own the text of an error in text and Markdown, which the dispatcher passes through; the hints are built unwrapped and wrapped only when the dispatcher writes its default text. The class is partial: the flow, the answers of the modes, and the lookups. Supporting types: CliOutcome and CliFailure. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.HelpCards/Integration/CliDispatcher.cs",
                "src/DemaConsulting.HelpCards/Integration/CliDispatcher.Modes.cs",
                "src/DemaConsulting.HelpCards/Integration/CliDispatcher.Lookup.cs",
                "src/DemaConsulting.HelpCards/Integration/CliOutcome.cs",
                "src/DemaConsulting.HelpCards/Integration/CliFailure.cs"
            );
            testFiles = (
                "test/DemaConsulting.HelpCards.Tests/Integration/CliDispatcherTests.cs",
                "test/DemaConsulting.HelpCards.Tests/Integration/CliDispatcherTests.Modes.cs",
                "test/DemaConsulting.HelpCards.Tests/Integration/CliDispatcherTests.Contract.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/CliHarness.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/GoldenFiles.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/ToolContract.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/CatalogBuilding.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/SourceReading.cs"
            );
            designFiles = ("docs/design/help-cards/integration/cli-dispatcher.md");
            verificationFiles = ("docs/verification/help-cards/integration/cli-dispatcher.md");
            requirementFiles = ("docs/reqstream/help-cards/integration/cli-dispatcher.yaml");
        }

        // The dispatcher reads its request from the parser and answers from the catalog; the units of the Presentation
        // subsystem are named by qualified name because they import the Catalog package.
        dependency readsRequestFrom from CliDispatcher to CliArgumentParser;
        dependency answersFrom from CliDispatcher to HelpCatalog;
        dependency writesErrorsThrough from CliDispatcher to HelpCards_JsonDocumentWriter::JsonDocumentWriter;
        dependency readsOptions from CliDispatcher to HelpCards_HelpRenderOptions::HelpRenderOptions;
        dependency takesChromeFrom from CliDispatcher to HelpCards_HelpStrings::HelpStrings;
        dependency wrapsLinesWith from CliDispatcher to HelpCards_TextWrapper::TextWrapper;
    }
}