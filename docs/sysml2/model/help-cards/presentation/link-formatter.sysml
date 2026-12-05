package HelpCards_LinkFormatter {
    private import SoftwareItemMetadata::*;
    private import HelpCards_HelpRenderOptions::*;
    private import HelpCards_HelpCard::*;

    part def LinkFormatter {
        doc /* Writes links, card labels, and commands in the plain, command, and Markdown styles, or through the callback of the caller, and writes the body of a card from its parsed pieces with every visible link formatted, starting a link that starts a sentence (at the start of the body, after a blank line, after only a block marker on its line, or after a sentence end other than the period of e.g. or i.e.) with a capital letter: the plain style capitalizes its words, the command style writes The card or The example with the name of the target followed by the command in parentheses, and the Markdown style writes The example before a link to an example without display text. A link to an example is the full command or a link that names the card in the command and Markdown styles; the short example form is written only in the plain style, for an example of the card that holds the link. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.HelpCards/Presentation/LinkFormatter.cs");
            testFiles = (
                "test/DemaConsulting.HelpCards.Tests/Presentation/LinkFormatterTests.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/CatalogBuilding.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/SourceReading.cs"
            );
            designFiles = ("docs/design/help-cards/presentation/link-formatter.md");
            verificationFiles = ("docs/verification/help-cards/presentation/link-formatter.md");
            requirementFiles = ("docs/reqstream/help-cards/presentation/link-formatter.yaml");
        }

        // The formatter reads the options through the per-call context and the body pieces of the card.
        dependency readsContext from LinkFormatter to HelpRenderOptions;
        dependency readsBodyPieces from LinkFormatter to HelpCard;
    }
}
