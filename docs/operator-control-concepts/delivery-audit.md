# Delivery audit

**Status: PASS**

- Checks passed: 49
- Checks failed: 0
- Pack entries: 15
- Manifest member hashes verified: 14
- Pack SHA-256: `3e21412633fca02388621a0d97c1a2a1aae380d73508b1fd8acb155772e20cd5`
- Native SHA-256: `1db22dbbd5ad01908b0541d99a9dd0009b48d54c676414ec192c9427882fe694`

Actual pack CRC, exact members, every manifest hash, native identity, SVG XML, README labels and limits, report hashes, and exact base64 decode bytes.

## Base64 members

| Member | Text bytes | Text SHA-256 | Decoded SHA-256 |
| --- | ---: | --- | --- |
| pluginjobrunner-operator-control-concepts.penpot.base64 | 715322 | `cbd90d5d6a2558309e5f18050be9e0ea7cebeef91a6a112f4f8f47784a79d0d4` | `1db22dbbd5ad01908b0541d99a9dd0009b48d54c676414ec192c9427882fe694` |
| pluginjobrunner-operator-control-concepts-pack.zip.base64 | 528881 | `c8aa360c3e6d9312c446453f1182687eeaf1bd7dd0a3db06b9da2477913e757b` | `3e21412633fca02388621a0d97c1a2a1aae380d73508b1fd8acb155772e20cd5` |

## Pack members

| Member | Bytes | SHA-256 |
| --- | ---: | --- |
| archive-audit.json | 2931 | `d2a39089e865aefbdf5b7817ceea7a892d47a944e203fda835d9a9ed0ba5048f` |
| archive-audit.md | 1029 | `74e5ba8bc746f96ef265d8e372d56e91d979095c10afa2f85e79a3b0094c9134` |
| pluginjobrunner-operator-control-concepts-README.md | 12541 | `c0b5d9f15d6482f8d0159814f67032d810757888483cd2b4774e7d4baee63cec` |
| pluginjobrunner-operator-control-concepts.penpot | 529522 | `1db22dbbd5ad01908b0541d99a9dd0009b48d54c676414ec192c9427882fe694` |
| preview.html | 2789 | `df602b47b992c5c89a808e4a4aaaa0f9eba39b817841b2fd22e4be6dade2242a` |
| previews/00.svg | 16168 | `10a4e7a1a6b66b5c3fa08cd6b7c6d4849241d74d2552fc292e423ba100e2fb70` |
| previews/01.svg | 17654 | `e9da46d4fe88d8c99b030f9b49fa1042da2d040138af56a47967ef884b00dc0f` |
| previews/02.svg | 20765 | `d093aa88d184b69c8ba21b387329d22bfdf3c74b1beb1bef0a656060f3f109ee` |
| previews/03.svg | 15282 | `fcc839977234c666eddcb574d0724cd285583aa446ff2fafe6b88325ad8f209e` |
| previews/04.svg | 11451 | `fa4b0a7f081eda2bd39ad83a75e655e7e8e1ecd08f4db9f1eb84b85a2de36386` |
| previews/05.svg | 17199 | `edf5dc09bd7f58c385fb2dc70a93f534a19ebe0221b0ecced96c682456924a37` |
| previews/06.svg | 18428 | `801d9fd5c4f8001314c62f1bdd6e2764be68458615283138fc9f50f305916c79` |
| validation-report.json | 2521 | `d6afeb17fe728bf8581b0ef58ffe21bf98db112c372f06975ea4db2371180019` |
| validation-report.md | 1071 | `8729bfbda54fd3059c0a93a2c419ee8839584d4ce0ce44b82f45dab9972369d7` |

## Limitations

- Raw binaries are omitted from the PR tree; base64 siblings plus decode_binaries.py are committed by explicit delivery choice.
- Delivery audit is outside the pack to avoid self-referential hashes.
- No official @penpot/library execution, Penpot import or Penpot visual rendering was performed.
