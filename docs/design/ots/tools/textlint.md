## TextLint

### Purpose

DemaConsulting.TextLint.Tool spell-checks the documentation, configuration, and source files of the
repository, so spelling errors do not reach the release documents.

### Features Used

- Spell checking of the files selected by the `files` globs of `.textlint.yaml`
- Technical-term dictionary: accepts the project terms listed in `.textlint.yaml`
- Self-validation mode (`--validate --results`), which runs the built-in test suite

### Integration Pattern

TextLint is invoked as a `dotnet tool` restored from `.config/dotnet-tools.json`. `lint.ps1` runs it with the
settings of `.textlint.yaml` and fails the lint gate on any reported issue. The CI quality-checks job runs the
self-validation and stores `artifacts/textlint-self-validation.trx` as OTS evidence.
