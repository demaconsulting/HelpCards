# OTS Verification Evidence

This document describes the overall Off-The-Shelf (OTS) verification strategy for HelpCards
repository.

## Overview

Every OTS item used to build and verify this repository is verified through a combination of
self-validation CLI flags (where the tool provides a `--validate` or equivalent self-test mode)
and pipeline-evidence-based verification (where a passing CI pipeline run, having produced and
validated the expected output at each stage, constitutes proof that the tool executed correctly).
HelpCards has no runtime OTS items; every OTS item is an OTS tool that never ships. Each tool's individual
verification document (`docs/verification/ots/tools/{tool-name}.md`) records the
detailed approach and named test scenarios.

## OTS Items

| OTS Item | Verification Approach |
| --- | --- |
| ApiMark | Pipeline evidence: FileAssert assertions on the API reference packed into the NuGet package |
| BuildMark | Self-validation CLI suite plus pipeline evidence via build-notes document |
| CanvasNet | Self-validation CLI suite plus pipeline evidence via the diagrams of every document |
| FileAssert | Self-validation CLI suite plus transitive evidence from document assertions |
| LintMark | Self-validation CLI suite plus pipeline evidence via the lint gate |
| Pandoc | Pipeline evidence: FileAssert assertions on each generated HTML document |
| ReqStream | Self-validation CLI suite plus pipeline evidence via --enforce traceability |
| ReviewMark | Self-validation CLI suite plus pipeline evidence via review plan/report |
| SarifMark | Self-validation CLI suite plus pipeline evidence via SARIF markdown report |
| SbomMark | `sbommark verify` and `check` on the package plus a FileAssert assertion on the SBOMs embedded in it |
| SonarMark | Self-validation CLI suite plus pipeline evidence via SonarCloud report |
| SonarScanner | Pipeline evidence: FileAssert assertion on the analysis task recorded after the `end` step |
| SysML2Tools | Self-validation CLI suite plus pipeline evidence via lint and rendered SVGs |
| TextLint | Self-validation CLI suite plus pipeline evidence via the lint gate |
| VersionMark | Self-validation CLI suite plus pipeline evidence via version data |
| WeasyPrint | Pipeline evidence: FileAssert assertions on each generated PDF document |
| xUnit | Self-validation via discovery, execution, and TRX reporting of tests |
| YamlLint | Self-validation CLI suite plus pipeline evidence via the lint gate |
