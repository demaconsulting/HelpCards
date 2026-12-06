### HelpStrings Verification Design

#### Verification Approach

The strings are tested directly in `HelpStringsTests.cs` by comparing each heading, label, and hint with its expected
English text. No mocks.

#### Test Environment

Standard xUnit v3 runner; the culture scenario sets the current culture of the test thread to Turkish and restores it.

#### Acceptance Criteria

All tests in `HelpStringsTests.cs` pass.

#### Test Scenarios

- **Chrome**: the headings, the labels in plain and bold form, the title of an examples document, and the hint
  sentences.
- **Expected results**: the lines for the expected exit code and for one expected output fragment.
- **Lookup hints**: the options label and the heading of the help index, and the lines of a path that names nothing:
  the closest name, the valid prefix with the words to leave out, the topics and the subtopics of a card, how to list
  them, a card without subtopics, and how to search with the words quoted.
- **Culture**: the headings and titles are the same under a culture with unusual casing rules.
