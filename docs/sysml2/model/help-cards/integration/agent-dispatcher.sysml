package HelpCards_AgentDispatcher {
    private import SoftwareItemMetadata::*;
    private import HelpCards_HelpCatalog::*;
    private import HelpCards_SearchIndex::*;

    part def AgentDispatcher {
        doc /* Answers one call of the knowledge tool from checked arguments: an example (limited to the card of a topic when both are given), else a topic, else a query, else the index. A topic is a path, a global id, an unqualified local id, or the name or an alias of one card anywhere in the tree, answered as the card in Markdown with the content of its examples, and ambiguous when several cards have the local id, name, or alias; an example is a description line and a fenced block; a query lists the best cards in rank order with the weak matches that rank after the last strong one under Possibly related, or under No strong matches; possibly related when every match is weak; every miss says what to send instead, with suggestions (the valid prefix and the word that is not below it when nothing below is close) or the valid names. Every reply carries its kind: an answer, a name that matches nothing, or a name that matches several. The class is partial: the choice of the answer and the index, and the lookups. Supporting type: AgentReply. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.HelpCards/Integration/AgentDispatcher.cs",
                "src/DemaConsulting.HelpCards/Integration/AgentDispatcher.Lookup.cs",
                "src/DemaConsulting.HelpCards/Integration/AgentReply.cs"
            );
            testFiles = (
                "test/DemaConsulting.HelpCards.Tests/Integration/AgentDispatcherTests.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/CatalogBuilding.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/SourceReading.cs"
            );
            designFiles = ("docs/design/help-cards/integration/agent-dispatcher.md");
            verificationFiles = ("docs/verification/help-cards/integration/agent-dispatcher.md");
            requirementFiles = ("docs/reqstream/help-cards/integration/agent-dispatcher.yaml");
        }

        // The dispatcher answers from the catalog and suggests example names with the same rules as card names.
        dependency answersFrom from AgentDispatcher to HelpCatalog;
        dependency suggestsThrough from AgentDispatcher to SearchIndex;
    }
}