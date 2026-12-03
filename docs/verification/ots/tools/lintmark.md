## LintMark Verification

This document provides the verification evidence for the LintMark OTS software item. Requirements
for this OTS item are defined in the LintMark OTS Software Requirements document.

### Required Functionality

DemaConsulting.LintMark reports Markdown files that violate the rules of `.lintmark.yaml` in the lint gate, and
rewrites fixable problems in place when developers run `fix.ps1` locally.

### Verification Approach

LintMark is verified by its self-validation. The CI quality-checks job runs
`dotnet lintmark --validate --results artifacts/lintmark-self-validation.trx`, which exercises the built-in test
suite and records the results for ReqStream. The same job then runs `lint.ps1 -All`, which lints every Markdown
file of the repository and fails the build on any finding; CI repairs nothing.

### Test Scenarios

#### LintMark_CleanFileNoFindings

**Scenario**: LintMark self-validation lints a clean Markdown file.

**Expected**: No finding is reported.

**Requirement coverage**: `HelpCards-OTS-LintMark-Lint`.

#### LintMark_ViolationsReported

**Scenario**: LintMark self-validation lints a file with rule violations.

**Expected**: Each violation is reported.

**Requirement coverage**: `HelpCards-OTS-LintMark-Lint`.

#### LintMark_ConfigurationHonored

**Scenario**: LintMark self-validation lints a file with a configuration file that changes the rules.

**Expected**: The settings of the configuration file are applied.

**Requirement coverage**: `HelpCards-OTS-LintMark-Lint`.

#### LintMark_FixRewritesToCanonicalForm

**Scenario**: LintMark self-validation runs fix mode on a file with fixable problems.

**Expected**: The file is rewritten to the canonical form.

**Requirement coverage**: `HelpCards-OTS-LintMark-Fix`.

### Requirements Coverage

- **`HelpCards-OTS-LintMark-Lint`**: LintMark_CleanFileNoFindings, LintMark_ViolationsReported,
  LintMark_ConfigurationHonored
- **`HelpCards-OTS-LintMark-Fix`**: LintMark_FixRewritesToCanonicalForm
