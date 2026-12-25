## CanvasNet

### Purpose

The CanvasNet tool (`DemaConsulting.CanvasNet.Tool`) draws the pictures of the repository at authoring time: it
renders the SVG source of the README hero image (`docs/images/hero.svg`) to the PNG image that the README shows,
and compares a fresh drawing with the committed PNG. The documents of the repository are compiled by PrintMark,
which embeds the CanvasNet drawing library itself, so the CanvasNet command-line tool is not a part of the document
pipeline.

### Features Used

- SVG picture rendering to PNG (`canvasnet render`): `docs/images/render-hero.ps1` renders `docs/images/hero.svg`
- Image comparison with thresholds (`canvasnet compare`): `docs/images/render-hero.ps1 -Check` (run by `lint.ps1`)
  compares the committed PNG with a fresh drawing
- Self-validation mode (`--validate --results`), which runs the built-in test suite

### Integration Pattern

CanvasNet is invoked as a `dotnet tool` restored from `.config/dotnet-tools.json`. `docs/images/render-hero.ps1`
runs `dotnet canvasnet render` to draw the hero image and `dotnet canvasnet compare` to check that the committed
image is current; `lint.ps1` runs the check, so the quality-checks job fails when the committed `hero.png` is stale.
The build-docs job runs the self-validation before the first document is compiled and stores
`artifacts/canvasnet-self-validation.trx` as OTS evidence.
