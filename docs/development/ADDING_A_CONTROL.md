# Adding a control type

The first contribution can be a property table. [Issue #10](https://github.com/Elguajo/Extron-GUI-Studio/issues/10) requests research only. Agree on a stage and a sample before adding a type.

## Trace Volume first

Open [Home](../../studio/extron/home.json). Find the slider key, range and identifiers. Follow creation in [Document.Editing](../../desktop/Core/Model/Document.Editing.cs), drawing in [Canvas](../../desktop/Canvas), property editing in [Windows](../../desktop/Windows) and the allowed fields in [NativeHomeExport](../../integrations/extron/Export/NativeHomeExport.cs). Search for `"slider"` in your checkout. Where ControlCatalog and LayerPainters exist, extend those entries for defaults and drawing.

## Add one property

Describe it once in the control's card in [ControlCatalog](../../desktop/Core/Model/ControlCatalog.cs): its path in the layer, its label and the rule for typed values. Write its first value in the same entry's `Fill`. Add the label as `<Label>Key`, and a new section title as `<Title>Head`, in both languages to [Loc](../../desktop/Windows/Loc.cs). The inspector, editing, undo and saving follow from the description. A new kind also needs its name, `Kind.<key>`, and its plural for the Control Panel, `Kinds.<key>`. Drawing it ([LayerPainters](../../desktop/Canvas/Rendering/LayerPainters.cs)) and carrying it to GDL are separate steps.

## Split the work

1. Record a native GUI Designer example, version, supported states and events, required IDs and unknowns. Keep licensed material private.
2. Define defaults and valid values in Core. Test create, duplicate, undo and save/reopen. A duplicate gets fresh IDs. The original retains its IDs.
3. Add rendering, inspector fields and localized labels. Compare Design with Try and verify that preview state stays out of saved JSON.
4. Add export support only for verified combinations. Test refusal of unsupported data without a partial file. Run [native checks](TESTING.md) and request a separate GUI Designer review for native editing, Verify and Save and Build.

Link each step to the same fixture. Each patch should leave the current editor usable.
