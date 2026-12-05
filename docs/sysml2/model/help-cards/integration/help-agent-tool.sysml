package HelpCards_HelpAgentTool {
    private import SoftwareItemMetadata::*;
    private import HelpCards_AgentArgumentReader::*;
    private import HelpCards_AgentDispatcher::*;

    part def HelpAgentTool {
        doc /* The knowledge tool that gives an AI agent one way to read the help of a whole catalog, independent of any agent framework: it has a name, a generated or given description, and the exact one-line JSON schema of its arguments; Invoke reads the arguments, answers, keeps every text within the output limit by serving a long answer in parts that each end with the exact call that continues it, and turns the recoverable exceptions into a message that names only the exception type. InvokeResult gives the same text with the kind of the answer and whether the call failed. The static factory Create checks the options and creates the tool. Supporting types: HelpAgentToolOptions, HelpAgentResult, and HelpAgentErrorKind. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.HelpCards/Integration/HelpAgentTool.cs",
                "src/DemaConsulting.HelpCards/Integration/HelpAgentTool.Paging.cs",
                "src/DemaConsulting.HelpCards/Integration/HelpAgentToolOptions.cs",
                "src/DemaConsulting.HelpCards/Integration/HelpAgentResult.cs",
                "src/DemaConsulting.HelpCards/Integration/HelpAgentErrorKind.cs"
            );
            testFiles = (
                "test/DemaConsulting.HelpCards.Tests/Integration/HelpAgentToolTests.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/CountingFileProvider.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/CatalogBuilding.cs",
                "test/DemaConsulting.HelpCards.Tests/TestSupport/SourceReading.cs"
            );
            designFiles = ("docs/design/help-cards/integration/help-agent-tool.md");
            verificationFiles = ("docs/verification/help-cards/integration/help-agent-tool.md");
            requirementFiles = ("docs/reqstream/help-cards/integration/help-agent-tool.yaml");
        }

        // The tool reads its arguments with the reader and answers through the dispatcher.
        dependency readsArgumentsWith from HelpAgentTool to AgentArgumentReader;
        dependency answersThrough from HelpAgentTool to AgentDispatcher;
    }
}