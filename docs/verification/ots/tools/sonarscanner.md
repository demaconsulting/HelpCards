## SonarScanner Verification

This document provides the verification evidence for the SonarScanner OTS software item. Requirements
for this OTS item are defined in the SonarScanner OTS Software Requirements document.

### Required Functionality

SonarScanner for .NET submits the static analysis and code coverage of the build to SonarCloud, whose quality
gate SonarMark reports in the Code Quality document.

### Verification Approach

SonarScanner has no self-validation, so it is verified by the evidence of its CI run. After the
`dotnet dotnet-sonarscanner end` step, the CI build job runs
`dotnet fileassert --results artifacts/fileassert-sonarscanner-{os}.trx sonarscanner`, which asserts that the
scanner wrote its `report-task.txt` file with the identifier of the analysis task it submitted to SonarCloud.
The build job runs on Windows, Ubuntu, and macOS with network access to SonarCloud and a valid `SONAR_TOKEN`.

### Test Scenarios

#### SonarScanner_AnalysisSubmitted

**Scenario**: After the scanner `end` step, FileAssert reads `.sonarqube/**/report-task.txt`.

**Expected**: Exactly one report-task file exists and it contains `ceTaskId=`, the identifier of the
submitted analysis task.

**Requirement coverage**: `HelpCards-OTS-SonarScanner-Analysis`.

### Requirements Coverage

- **`HelpCards-OTS-SonarScanner-Analysis`**: SonarScanner_AnalysisSubmitted
