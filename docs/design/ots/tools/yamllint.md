## YamlLint

### Purpose

DemaConsulting.YamlLint.Tool lints and auto-fixes the YAML files of the repository (workflows, requirements,
review, and tool configuration). It reads `.yamllint.yaml` and runs on .NET, so the toolchain needs no Python
environment.

### Features Used

- Linting against the rules in `.yamllint.yaml` (`dotnet yamllint .`)
- Auto-fix mode (`--fix`), which repairs fixable problems in place with LF line endings
- Self-validation mode (`--validate --results`), which runs the built-in test suite

### Integration Pattern

YamlLint is invoked as a `dotnet tool` restored from `.config/dotnet-tools.json`. `lint.ps1` runs it and fails
the lint gate on any reported problem; CI only lints. Developers run `fix.ps1` locally, which runs
`dotnet yamllint --fix` on the changed YAML files or on the whole repository. The CI quality-checks job runs the
self-validation and stores `artifacts/yamllint-self-validation.trx` as OTS evidence.
