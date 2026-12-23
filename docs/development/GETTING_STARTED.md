# Your first Studio contribution

[Choose by time](../../CONTRIBUTING.md#first-contributions) · [Project map](PROJECT_STRUCTURE.md) · [Architecture](ARCHITECTURE.md) · [Troubleshooting](DEBUGGING.md)

**No development tools?** Open the [website on your phone](https://github.com/Elguajo/Extron-GUI-Studio/issues/5) or use a [Windows build](https://elguajo.github.io/Extron-GUI-Studio/download/) for the [Hand check](https://github.com/Elguajo/Extron-GUI-Studio/issues/14). A comment in English or Russian is enough.

## Build a copy

Use Windows x64, Git and the .NET 10 SDK x64. No panel, license files or ExporterKit are needed. Open PowerShell in a folder where you keep projects. If you already have a checkout, start at the repository root and skip the first two lines.

```powershell
git clone https://github.com/Elguajo/Extron-GUI-Studio.git
cd Extron-GUI-Studio
git rev-parse --short HEAD
dotnet --version
dotnet run --project desktop/CoreTests -c Release
$LASTEXITCODE
dotnet run --project desktop/Tests -c Release
$LASTEXITCODE
dotnet publish desktop/Windows -c Release -o build/Studio
$LASTEXITCODE
.\build\Studio\Extron.Studio.exe
```

Run one command at a time. Expect exit code 0 after each test run and publish. The desktop runner includes Core checks. Without the kit, a SKIP for the comparison is expected. See [test scopes](TESTING.md).

## Check one interaction

1. Choose **Home** under **Examples**. If a previous project reopened, use Ctrl+O and open `build/Studio/Samples/Home.json`.
2. Select **Mute** and switch to **Logic**. Find Control ID **8101** in the inspector.
3. Start **Try** and press Esc. Check that Logic returns with Mute selected.
4. Click the Studio icon and choose **Export GDL…**, or press Ctrl+Alt+E. With the unmodified Home sample, native GDL export should be available. The comparison section explains a missing kit. Close the dialog.
5. Use Ctrl+O to open [Audio](../../desktop/Samples/Audio.studio.json). Check that you can see Home, Audio and the Volume popup in Logic.

Reply to [#3](https://github.com/Elguajo/Extron-GUI-Studio/issues/3) with what you tried. Say whether this was a first build or a machine with an existing SDK cache.

```text
Commit or build / Windows / SDK
Sample and steps tried
Expected / observed / exit code or first error
Skipped steps and anything unclear
```

## Working with an AI assistant

Give the assistant a public issue and a bundled example. Try this prompt before editing.

> Read CONTRIBUTING.md and the issue. Explain the expected result in my language. Find the smallest relevant test, show me its command and explain what passing means. Make no changes yet.

Then ask for one focused change and a test. Read the diff and run the check yourself. Never send customer projects, tokens or vendor files. You decide what to submit. See [review rules](CODING_STANDARDS.md).
