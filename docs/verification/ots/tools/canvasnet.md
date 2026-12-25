## CanvasNet Verification

This document provides the verification evidence for the CanvasNet OTS software item. Requirements
for this OTS item are defined in the CanvasNet OTS Software Requirements document.

### Required Functionality

DemaConsulting.CanvasNet.Tool renders the README hero image from its SVG source and compares images, which
`docs/images/render-hero.ps1` uses to draw the hero image and to check that the committed image is current.

### Verification Approach

CanvasNet is verified by its self-validation. The CI build-docs job runs
`dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx` before the first document is
compiled, which exercises the built-in test suite and records the results for ReqStream. The quality-checks job
runs `lint.ps1 -All`, whose hero banner check (`docs/images/render-hero.ps1 -Check`) draws `docs/images/hero.svg`
again and compares it with the committed `hero.png`, failing the job when they differ.

### Test Scenarios

#### CanvasNetTool_RenderPng

**Scenario**: CanvasNet self-validation renders an SVG drawing to PNG.

**Expected**: A PNG file of the requested size is written.

**Requirement coverage**: `HelpCards-OTS-CanvasNet-Render`.

#### CanvasNetTool_Compare

**Scenario**: CanvasNet self-validation compares two images against thresholds.

**Expected**: Matching images pass and differing images fail.

**Requirement coverage**: `HelpCards-OTS-CanvasNet-Render`.

### Requirements Coverage

- **`HelpCards-OTS-CanvasNet-Render`**: CanvasNetTool_RenderPng, CanvasNetTool_Compare
