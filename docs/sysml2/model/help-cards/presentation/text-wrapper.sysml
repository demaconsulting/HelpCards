package HelpCards_TextWrapper {
    private import SoftwareItemMetadata::*;

    part def TextWrapper {
        doc /* Wraps generated text, and the words of body paragraphs that the body reflower gives it, to a width with a prefix on the first line and a hanging indent on the others: it breaks only between words, never splits a word even when the word contains spaces (such as a code span), counts the prefix toward the width, puts a word that is longer than the width on its own line, writes one line when the width is zero, and writes nothing for text without a word. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.HelpCards/Presentation/TextWrapper.cs");
            testFiles = ("test/DemaConsulting.HelpCards.Tests/Presentation/TextWrapperTests.cs");
            designFiles = ("docs/design/help-cards/presentation/text-wrapper.md");
            verificationFiles = ("docs/verification/help-cards/presentation/text-wrapper.md");
            requirementFiles = ("docs/reqstream/help-cards/presentation/text-wrapper.yaml");
        }
    }
}
