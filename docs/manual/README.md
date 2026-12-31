# Extron GUI Studio documentation

Design a TouchLink Pro panel, link its screens and press its buttons on your computer. You need neither a panel nor GUI Designer to start.

[Install Studio](installation.md) · [Your first project](first-project.md) · [The editor window](window.md) · [Design](design.md) · [Logic and Try](logic-and-try.md) · [Popups](popups.md) · [Projects and files](projects.md) · [Export to GDL](export.md) · [Coming from GUI Designer](gui-designer.md) · [Troubleshooting](troubleshooting.md) · [FAQ](faq.md) · [Control properties](properties.md) · [Keyboard shortcuts](shortcuts.md)

Studio is a development preview. You can build, link, try and save projects with many screens. Export to GDL covers the pages of a TLP Pro 1025M project, without popups for now. If you know GUI Designer, start with [what is different](gui-designer.md).

## Panels and canvases

A project is made for one touch panel. You can also draw a canvas of any size first and choose the panel later.

| Panel | Edit and Try | Export to GDL |
| --- | --- | --- |
| **TLP Pro 1025M**, 1280 × 800 | Yes, the reference panel | Pages, without popups |
| **TLP Pro 300M**, 320 × 480 | New projects get the right size, the canvas is not checked yet | Not yet |
| **Your own canvas size** | Yes | After you choose a panel, within the limits above |

No file has been tested on a physical panel yet. [Compatibility](../../COMPATIBILITY.md) lists the evidence for every check.

## What Studio cannot do yet

- Export popups or the Offline Page to GDL, or open a GDL file.
- Delete a page or popup.
- Change the font, its weight or, except by a flip, the alignment of text.
- Turn a control by an angle other than 90°.
- Use images.

This manual describes Dev version 0.5.1. The [release notes](../../RELEASE_NOTES.md) list what changed since.

## Where your work stays

Projects are files on your computer. Studio saves them as `.sgdl` and keeps a draft of unsaved changes, so a crash does not take your work with it. [Projects and files](projects.md) explains both.
