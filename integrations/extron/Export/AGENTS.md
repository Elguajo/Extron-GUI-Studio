# Export

- Start with [Project structure](../../../docs/development/PROJECT_STRUCTURE.md) and the [format status](../../../docs/format/README.ru.md). Use Serena symbols and references, falling back to `rg -n` and targeted reads as needed.
- Preserve native GDL behavior, supported properties, Object ID, Control ID and ordering. Use the existing document-to-native mapping and `lib/ExtronStudio.GDL`. Diagnose unsupported content before publishing the file. Links to the equipment program and editor-only hiding follow the [decisions](../../../docs/development/DECISIONS.md).
- Keep export independent of WPF. GUI Designer compatibility is verified through its native file behavior and existing export tests.
- From the repository root use `./dev.ps1 test export` and `./dev.ps1 test gdl`. Record automated results, A/B hashes and GUI Designer Verify / Save and Build results separately according to [TESTING](../../../docs/development/TESTING.md).
