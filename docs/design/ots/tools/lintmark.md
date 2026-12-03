## LintMark

### Purpose

DemaConsulting.LintMark lints and auto-fixes the Markdown files of the repository, so the documentation
compiled into the release documents keeps a consistent structure and formatting.

### Features Used

- Linting against the rules in `.lintmark.yaml`
- Auto-fix mode, which rewrites fixable problems to the canonical form in place
- Self-validation mode (`--validate --results`), which runs the built-in test suite

### Integration Pattern

LintMark is invoked as a `dotnet tool` restored from `.config/dotnet-tools.json`. `lint.ps1` runs it and fails
the lint gate on any finding; CI only lints. Developers run `fix.ps1` locally, which runs LintMark in fix mode
on the changed Markdown files or on the whole repository. The CI quality-checks job runs the self-validation
and stores `artifacts/lintmark-self-validation.trx` as OTS evidence.
