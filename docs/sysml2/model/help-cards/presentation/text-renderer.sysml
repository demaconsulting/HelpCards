package HelpCards_TextRenderer {
    private import SoftwareItemMetadata::*;
    private import HelpCards_HelpRenderOptions::*;
    private import HelpCards_LinkFormatter::*;
    private import HelpCards_TextWrapper::*;
    private import HelpCards_BodyReflower::*;
    private import HelpCards_HelpStrings::*;
    private import HelpCards_HelpCard::*;

    part def TextRenderer {
        doc /* Renders cards, indexes, example documents, search results, and card lists as text and Markdown: the card layout with sections that are left out when empty (the children under Subtopics, the related cards that are not children under See also, and the aliases and tags unless the options turn them off), the examples as bullets with their name and file but without their kind, or as fenced sections, the hint for printing examples in the command style, the examples document with the cards below listed by name, one example as exactly its content, the expected exit code and output after the fence of a command, and the two-column lists, which are stacked with each summary below its label when the width leaves too little room beside the widest label, with the search results in rank order and the weak results that rank after the last strong one under Possibly related (or, when every result is weak, under No strong matches; possibly related), in the same label column. In text, the body is re-flowed after its links are written, at the width of the generated lines. Markdown is the same layout without wrapping and with bold labels, and keeps the body as the links are written. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.HelpCards/Presentation/TextRenderer.cs",
                "src/DemaConsulting.HelpCards/Presentation/TextRenderer.Examples.cs",
                "src/DemaConsulting.HelpCards/Presentation/TextRenderer.Lists.cs"
            );
            testFiles = (
                "test/DemaConsulting.HelpCards.Tests/Presentation/TextRendererTests.cs",
                "test/DemaConsulting.HelpCards.Tests/Presentation/TextRendererTests.Examples.cs",
                "test/DemaConsulting.HelpCards.Tests/Presentation/TextRendererTests.Lists.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/CatalogBuilding.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/SourceReading.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/GoldenFiles.cs"
            );
            designFiles = ("docs/design/help-cards/presentation/text-renderer.md");
            verificationFiles = ("docs/verification/help-cards/presentation/text-renderer.md");
            requirementFiles = ("docs/reqstream/help-cards/presentation/text-renderer.yaml");
        }

        // The renderer takes its settings from the context, writes links through the formatter, wraps with the wrapper,
        // re-flows the body in text with the reflower, and takes its headings and hints from the strings.
        dependency readsContext from TextRenderer to HelpRenderOptions;
        dependency writesLinks from TextRenderer to LinkFormatter;
        dependency wrapsLines from TextRenderer to TextWrapper;
        dependency reflowsBody from TextRenderer to BodyReflower;
        dependency writesChrome from TextRenderer to HelpStrings;
        dependency rendersCards from TextRenderer to HelpCard;
    }
}
