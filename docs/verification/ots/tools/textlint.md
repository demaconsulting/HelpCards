## TextLint Verification

This document provides the verification evidence for the TextLint OTS software item. Requirements
for this OTS item are defined in the TextLint OTS Software Requirements document.

### Required Functionality

DemaConsulting.TextLint.Tool reports misspelled words in the files configured in `.textlint.yaml`, accepting the
technical terms of its dictionary.

### Verification Approach

TextLint is verified by its self-validation. The CI quality-checks job runs
`dotnet textlint --validate --results artifacts/textlint-self-validation.trx`, which exercises the built-in test
suite and records the results for ReqStream. The same job then runs `lint.ps1 -All`, which spell-checks the
repository and fails the build on any reported issue.

### Test Scenarios

#### TextLintTool_CheckCleanFile

**Scenario**: TextLint self-validation checks a correctly spelled file.

**Expected**: No issue is reported.

**Requirement coverage**: `HelpCards-OTS-TextLint-SpellCheck`.

#### TextLintTool_CheckMisspelling

**Scenario**: TextLint self-validation checks a file with a misspelled word.

**Expected**: The misspelled word is reported.

**Requirement coverage**: `HelpCards-OTS-TextLint-SpellCheck`.

#### TextLintTool_CheckSettingsFile

**Scenario**: TextLint self-validation checks files with a settings file.

**Expected**: The settings of the file are applied.

**Requirement coverage**: `HelpCards-OTS-TextLint-SpellCheck`.

#### TextLintTool_CheckTechnicalTerms

**Scenario**: TextLint self-validation checks a file that uses the words of a technical-term dictionary.

**Expected**: The dictionary words are accepted.

**Requirement coverage**: `HelpCards-OTS-TextLint-SpellCheck`.

### Requirements Coverage

- **`HelpCards-OTS-TextLint-SpellCheck`**: TextLintTool_CheckCleanFile, TextLintTool_CheckMisspelling,
  TextLintTool_CheckSettingsFile, TextLintTool_CheckTechnicalTerms
