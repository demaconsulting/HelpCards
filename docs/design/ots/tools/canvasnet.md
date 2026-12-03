## CanvasNet

### Purpose

DemaConsulting.CanvasNet.Tool draws the diagrams and images of the documentation. It renders the diagram
blocks of the Markdown documents during the Pandoc conversion and draws the README hero image.

### Features Used

- Pandoc filter: `docs/filters/canvasnet.lua` starts `canvasnet pandoc-filter` once per document to render
  diagram blocks into the HTML
- Rendering: `docs/images/render-hero.ps1` renders `docs/images/hero.svg` to PNG
- Image comparison: `docs/images/render-hero.ps1 -Check` (run by `lint.ps1`) compares the committed PNG with a
  fresh drawing
- Self-validation mode (`--validate --results`), which runs the built-in test suite

### Integration Pattern

CanvasNet is invoked as a `dotnet tool` restored from `.config/dotnet-tools.json`. Every document definition
lists `docs/filters/canvasnet.lua` as a Pandoc filter, so each Pandoc step of the build-docs job uses it. The
build-docs job runs the self-validation before the first document is compiled and stores
`artifacts/canvasnet-self-validation.trx` as OTS evidence.
