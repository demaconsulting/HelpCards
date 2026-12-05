package HelpCards_BodyReflower {
    private import SoftwareItemMetadata::*;
    private import HelpCards_TextWrapper::*;
    private import HelpCards_BodyParser::*;

    part def BodyReflower {
        doc /* Re-flows the paragraphs and list items of a formatted card body to a width in the text format, after its links are written: it joins and breaks the words of each paragraph and item, keeps list markers and indentation and aligns continuation lines under the item text, moves an inline code span such as an expanded command whole when it fits a line and breaks a longer span only at its single inner spaces, keeps the break of a line that ends with two spaces or a backslash, copies fenced and indented code, pipe tables, headings, block quotes, thematic breaks, setext headings, and blank lines unchanged, and returns the body unchanged when the width is zero. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.HelpCards/Presentation/BodyReflower.cs");
            testFiles = ("test/DemaConsulting.HelpCards.Tests/Presentation/BodyReflowerTests.cs");
            designFiles = ("docs/design/help-cards/presentation/body-reflower.md");
            verificationFiles = ("docs/verification/help-cards/presentation/body-reflower.md");
            requirementFiles = ("docs/reqstream/help-cards/presentation/body-reflower.yaml");
        }

        // The reflower fills the words of each block with the wrapper, and finds fences and code spans with the rules of
        // the body parser, so that it and the link parser agree on what is code.
        dependency fillsWords from BodyReflower to TextWrapper;
        dependency sharesCodeRule from BodyReflower to BodyParser;
    }
}
