## CanvasNet Verification

This document provides the verification evidence for the CanvasNet OTS software item. Requirements
for this OTS item are defined in the CanvasNet OTS Software Requirements document.

### Required Functionality

DemaConsulting.CanvasNet.Tool renders the diagram blocks of every Markdown document through its Pandoc filter,
draws the README hero image, and compares the committed hero image with a fresh drawing.

### Verification Approach

CanvasNet is verified by its self-validation. The CI build-docs job runs
`dotnet canvasnet --validate --results artifacts/canvasnet-self-validation.trx` before the first document is
compiled, which exercises the built-in test suite and records the results for ReqStream. Every Pandoc step of
the job then runs the CanvasNet filter, and FileAssert checks each generated document.

### Test Scenarios

#### CanvasNetTool_PandocFilter

**Scenario**: CanvasNet self-validation runs the Pandoc filter on a document with a diagram block.

**Expected**: The diagram block is replaced by the rendered drawing.

**Requirement coverage**: `HelpCards-OTS-CanvasNet-PandocFilter`.

#### CanvasNetTool_RenderMermaid

**Scenario**: CanvasNet self-validation renders a Mermaid diagram.

**Expected**: A drawing of the diagram is written.

**Requirement coverage**: `HelpCards-OTS-CanvasNet-PandocFilter`.

#### CanvasNetTool_RenderSvg

**Scenario**: CanvasNet self-validation renders a drawing to SVG.

**Expected**: A well-formed SVG file is written.

**Requirement coverage**: `HelpCards-OTS-CanvasNet-PandocFilter`.

#### CanvasNetTool_RenderPng

**Scenario**: CanvasNet self-validation renders an SVG drawing to PNG.

**Expected**: A PNG file of the requested size is written.

**Requirement coverage**: `HelpCards-OTS-CanvasNet-Render`.

#### CanvasNetTool_Compare

**Scenario**: CanvasNet self-validation compares two images against thresholds.

**Expected**: Matching images pass and differing images fail.

**Requirement coverage**: `HelpCards-OTS-CanvasNet-Render`.

### Requirements Coverage

- **`HelpCards-OTS-CanvasNet-PandocFilter`**: CanvasNetTool_PandocFilter, CanvasNetTool_RenderMermaid,
  CanvasNetTool_RenderSvg
- **`HelpCards-OTS-CanvasNet-Render`**: CanvasNetTool_RenderPng, CanvasNetTool_Compare
