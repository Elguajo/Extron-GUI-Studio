# Project files of every format version

Frozen samples: each one must open in every later Studio, and its copy must keep Object IDs, Control IDs and links.
Never edit a file here. When the format gets a new version, add a sample saved by that version and the step that
converts the version before it.

| File | Format | Saved by |
| --- | --- | --- |
| home-no-envelope.json | Home before `schema` | the JS prototype, 15.12.2026 |
| home-studio-1.json | `extron-studio/1` | one page without links |
| audio-studio-2.json | `extron-studio/2` | pages, a popup, the Offline Page, resources and links, from 17.12.2026 |
| canvas-studio-3.json | `extron-studio/3` | a canvas of its own size instead of the profile, from 24.12.2026 |
| audio-studio-2.sgdl | `extron-studio/2` as JSON under the `.sgdl` extension | the code of 0.3.6, the first release that wrote `.sgdl` |
| canvas-studio-3.sgdl | `extron-studio/3` as JSON under the `.sgdl` extension | the code of 0.3.6 |
| groups-studio-2.sgdl | `extron-studio/2` with a group, a lock and a hidden layer | the code of 0.4.0 |

The next `.sgdl` is a ZIP ([specification, RU](../../../docs/format/SGDL_SPEC.ru.md#compatibility)). Files like the last three must
still open then: Studio tells them apart by the first byte, `{` or `PK`, not by the extension.

`extron-studio/2` files of 16.12.2026 have no Offline Page and no resources. That format was never released and is not read.
