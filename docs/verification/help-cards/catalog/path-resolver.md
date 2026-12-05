### PathResolver Verification Design

#### Verification Approach

The resolver is tested directly in `PathResolverTests.cs` with scopes over a small tree composed from in-memory files,
including aliases and a translation with a decomposed alias. No mocks.

#### Test Environment

Standard xUnit v3 runner; in-memory files; the `de` culture for the alias scenario.

#### Acceptance Criteria

All tests in `PathResolverTests.cs` pass.

#### Test Scenarios

- **Path forms**: slashes, spaces, tabs, repeated and leading separators, names and aliases, and mixed case.
- **Failures**: an unknown segment names its parent and the valid names; an empty path lists the roots.
- **Suggestions**: a misspelled segment gets the global id of the closest card; an alias (`trace-matrix`) and a leaf
  name (`matrix`) typed at the top level, and a misspelled leaf at its own level, get the global id of the card below;
  at the same distance a card at the failing level wins, then the shallower card, then the id; a hidden card is never
  suggested, even for its exact alias; a far segment, an empty path, and a resolved path get none.
- **Names anywhere**: the cards named by a word or having it as an alias are found in any case, visible ones only, by
  depth and then by id.
- **Hidden cards**: a hidden target is reported like an unknown segment with the visible names at its level; a hidden
  parent is walked through; a hidden nested target names its real parent; a failure below a hidden parent names the
  nearest visible ancestor.
- **Normalization**: an alias written with a combining accent is found with the composed and the decomposed form.
- **Arguments**: null arguments throw.
