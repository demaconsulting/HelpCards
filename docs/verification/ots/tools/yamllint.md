## YamlLint Verification

This document provides the verification evidence for the YamlLint OTS software item. Requirements
for this OTS item are defined in the YamlLint OTS Software Requirements document.

### Required Functionality

DemaConsulting.YamlLint.Tool reports YAML files that violate the rules of `.yamllint.yaml` in the lint gate, and
repairs fixable problems in place when developers run `fix.ps1` locally.

### Verification Approach

YamlLint is verified by its self-validation. The CI quality-checks job runs
`dotnet yamllint --validate --results artifacts/yamllint-self-validation.trx`, which exercises the built-in test
suite and records the results for ReqStream. The same job then runs `lint.ps1 -All`, which lints every YAML file
of the repository and fails the build on any reported problem; CI repairs nothing.

### Test Scenarios

#### YamlLintTool_LintDetectsProblems

**Scenario**: YamlLint self-validation lints a file with rule violations.

**Expected**: The problems are reported and the exit code is 1.

**Requirement coverage**: `HelpCards-OTS-YamlLint-Lint`.

#### YamlLintTool_LintAcceptsCleanFile

**Scenario**: YamlLint self-validation lints a clean file.

**Expected**: Nothing is reported and the exit code is 0.

**Requirement coverage**: `HelpCards-OTS-YamlLint-Lint`.

#### YamlLintTool_LintHonorsConfiguration

**Scenario**: YamlLint self-validation lints a file with a configuration file that changes rule levels.

**Expected**: The rule levels of the configuration file are applied.

**Requirement coverage**: `HelpCards-OTS-YamlLint-Lint`.

#### YamlLintTool_FixRepairsProblems

**Scenario**: YamlLint self-validation runs `--fix` on a file with fixable problems.

**Expected**: The problems are repaired and the file then lints clean.

**Requirement coverage**: `HelpCards-OTS-YamlLint-Fix`.

### Requirements Coverage

- **`HelpCards-OTS-YamlLint-Lint`**: YamlLintTool_LintDetectsProblems, YamlLintTool_LintAcceptsCleanFile,
  YamlLintTool_LintHonorsConfiguration
- **`HelpCards-OTS-YamlLint-Fix`**: YamlLintTool_FixRepairsProblems
