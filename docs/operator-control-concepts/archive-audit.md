# Independent native archive audit

**Status: PASS**

- Checks passed: 25394
- Checks failed: 0
- Native ZIP entries: 650
- Shape entries including roots/boards: 641
- Editable child layers: 627
- Text layers: 341
- Largest entry: 5209 bytes
- Total JSON text: 650324 bytes
- Native SHA-256: `1db22dbbd5ad01908b0541d99a9dd0009b48d54c676414ec192c9427882fe694`

Actual ZIP bytes were opened; CRC, paths, every JSON entry, graph references, implemented schema subset, geometry, text budgets and collisions were checked.

## Static schema notes

- Required base and geometry keys checked for every emitted shape.
- Frame, rect, circle and text attributes checked for the implemented subset.
- All layout and layout-child attributes are optional in the referenced schema; none are emitted.
- This is not execution of official Malli schemas or @penpot/library.

## Limitations

- No official @penpot/library execution.
- No actual Penpot import.
- No Penpot rendering or visual inspection.
- Generated SVGs are not Penpot screenshots.
