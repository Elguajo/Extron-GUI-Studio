using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using SkiaSharp;

// 05-019: an edit reads again only what it changed, and a draft is written without the window waiting for it. What is
// kept from before must be what a full reading gives.
internal static partial class Program
{
    static void CheckSpeed(string dir)
    {
        CheckProjectText(dir);
        CheckSharedVersions();
        CheckKeptViews();
        CheckLaterDrafts(dir);
    }

    // Git compares these files line by line, and a revision is their hash: the text stays as it was to the byte
    static void CheckProjectText(string dir)
    {
        var data = JsonNode.Parse(ReadHome())!.AsObject();
        data["layers"]![0]!["native"] = JsonNode.Parse("""
            { "words": "Звук \"1\" <b>&'+ \\ / \n\u0001\u2028 \ud83d\ude00", "a \"name\"": null, "numbers": [1.50, 1E+2, -0, 123456789012345678901], "none": [], "empty": {},
              "flat": [{}, [], true, "x"], "lists": [[1, 2], [], [{ "a": [] }]] }
            """);
        string path = Path.Combine(dir, "Text.studio.json");
        using (var file = ProjectFile.Create(path, StudioDocument.Read(data.ToJsonString())))
        {
            string text = File.ReadAllText(path), start = "        \"native\": {\n";
            string native = text[text.IndexOf(start, StringComparison.Ordinal)..];
            string expected = start + string.Concat(new[]
            {
                """  "words": "Звук \"1\" <b>&'+ \\ / \n\u0001\u2028 \uD83D\uDE00",""",
                """  "a \"name\"": null,""", """  "numbers": [1.50, 1E+2, -0, 123456789012345678901],""", """  "none": [],""", """  "empty": {},""",
                """  "flat": [{}, [], true, "x"],""", """  "lists": [""", """    [1, 2],""", """    [],""", """    [""", """      {""", """        "a": []""", """      }""", """    ]""", """  ]""", """}"""
            }.Select(line => $"        {line}\n"));
            Check(native.StartsWith(expected[..^1], StringComparison.Ordinal), $"project text: odd words, numbers and lists are written as before {native[..Math.Min(native.Length, expected.Length)]}");
            Check(StudioDocument.Read(text).Serialize() == StudioDocument.Read(data.ToJsonString()).Serialize(), "project text: they are read back the same");
        }
        File.Delete(path);
    }

    // Versions of the document share what an edit left alone, so an edit must never reach an earlier one
    static void CheckSharedVersions()
    {
        var audio = StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")));
        var page = audio.Behavior!.StartPage;
        (string Name, Func<StudioDocument, StudioDocument> Do)[] edits =
        [
            ("a move", d => d.MoveLayer("open-audio", 3, 4)),
            ("a size", d => d.WithRect("open-audio", new(1, 2, 30, 40))),
            ("a text", d => d.WithProperty("open-audio", "states.normal.text", "Sound")),
            ("a page's background", d => d.WithProperty(page, "background", "#112233", screen: true)),
            ("a place on the map", d => d.PlaceScreen(page, 0, 3000)),
            ("a copy", d => d.DuplicateLayer("open-audio").Document),
            ("a new layer", d => d.AddLayer(page, "slider", new(5, 5, 50, 20)).Document),
            ("a transfer", d => d.MoveLayersToScreen(["open-audio", "open-audio-2"], "audio")),
            ("the back", d => d.StackLayers(["open-audio"], front: false)),
            ("a group", d => d.GroupLayers(["open-audio", "open-audio-2"])),
            ("ungrouped", d => d.UngroupLayers(["open-audio"])),
            ("a lock", d => d.LockLayers(["open-audio"], true)),
            ("unlocked", d => d.LockLayers(["open-audio"], false)),
            ("hidden", d => d.HideLayers(["open-audio-2"], true)),
            ("another's colour", d => d.WithProperty("open-volume", "states.normal.fill", "#336699")),
            ("a look", d => d.WithLook(["open-audio"], d.LookOf("open-volume"))),
            ("pasted", d => d.PasteLayers(d.TakeLayers(["open-audio"], "here"), [page, "audio"], 7, 7, home: true).Document),
            ("a page", d => d.AddPage("Hall").Document),
            ("a popup", d => d.AddPopup("Sources").Document),
            ("a link", d => d.AddLink("open-audio-2", ControlEvent.Press, StudioAction.Navigate, page).Document),
            ("a deleted link's button", d => d.DeleteLayer("open-audio")),
            ("the Offline Page", d => d.WithOfflinePage(true)),
            ("the start page", d => d.WithStartPage("audio")),
            ("a name", d => d.WithName("Other")),
            ("the panel's view", d => d.ForPanel()),
        ];
        var history = new EditHistory(audio);
        var versions = new List<(string Name, StudioDocument Document, string Text)> { ("the file", audio, audio.Serialize()) };
        var wrong = new List<string>();
        foreach (var (name, act) in edits)
        {
            var made = history.Apply(act);
            if (ReferenceEquals(made, versions[^1].Document)) wrong.Add($"{name}: no edit");
            versions.Add((name, made, made.Serialize()));
            // What was not checked again must hold for the whole
            var read = StudioDocument.Read(made.Serialize());
            if (!read.Behavior!.Links.SequenceEqual(made.Behavior!.Links) || !read.Behavior.Issues.SequenceEqual(made.Behavior.Issues) ||
                read.Behavior.StartPage != made.Behavior.StartPage || read.Size != made.Size || Run(read) != Run(made)) wrong.Add($"{name}: links");
        }
        wrong.AddRange(versions.Where(version => version.Document.Serialize() != version.Text).Select(version => $"{version.Name}: changed later"));
        for (int i = versions.Count - 2; i >= 0; i--) if (!history.Undo() || !ReferenceEquals(history.Current, versions[i].Document)) wrong.Add($"undo to {versions[i].Name}");
        for (int i = 1; i < versions.Count; i++) if (!history.Redo() || !ReferenceEquals(history.Current, versions[i].Document)) wrong.Add($"redo to {versions[i].Name}");
        Check(wrong.Count == 0, $"versions: no edit reaches an earlier version, undo and redo go to the very same one {string.Join(", ", wrong)}");

        // What every link does from every page
        static string Run(StudioDocument document) => string.Join(' ', from page in document.Snapshot()["pages"]!.AsArray()
            from link in document.Behavior!.Links
            let preview = document.Behavior!.StartPreview(page!["page"]!["key"]!.GetValue<string>())
            select $"{preview.Dispatch(link.Source, link.Event)} {preview.Page} {preview.Popup}");

        var copy = audio.Snapshot();
        copy["pages"]![0]!["layers"]![0]!["name"] = "Changed outside";
        copy["name"] = "Changed outside";
        Check(audio.Serialize() == versions[0].Text, "versions: a snapshot is the caller's own");

        // Edits of very many layers: the far steps are packed, and nobody sees it
        var wide = LargeProject(pages: 1, perPage: 1000);
        string[] all = [.. wide.Snapshot()["pages"]![0]!["layers"]!.AsArray().Select(layer => layer!["key"]!.GetValue<string>())];
        long before = GC.GetTotalMemory(true);
        history = new EditHistory(wide);
        var texts = new List<string> { Hash(wide) };
        for (int i = 0; i < 24; i++) { history.Apply(d => i % 7 == 3 ? d.WithProperty("p1-l5", "name", $"Name {i}") : d.MoveLayers(all, 1, i % 3)); texts.Add(Hash(history.Current)); }
        bool same = true;
        for (int i = 23; i >= 0; i--) same &= history.Undo() && Hash(history.Current) == texts[i];
        same &= !history.Undo();
        for (int i = 1; i <= 24; i++) same &= history.Redo() && Hash(history.Current) == texts[i];
        for (int i = 23; i >= 8; i--) same &= history.Undo();
        double mb = (GC.GetTotalMemory(true) - before) / 1048576.0;
        Console.WriteLine($"MEASURE 24 edits of 1000 layers at once: {mb:F0} MB");
        Check(same && mb < 100, "history: edits of 1000 layers at once go back and forth unchanged and stay under 100 MB");
        history.Rename("Named");
        same = true;
        for (int i = 7; i >= 0; i--) same &= history.Undo() && history.Current.Name == "Named" && Hash(history.Current.WithName(wide.Name)) == texts[i];
        for (int i = 1; i <= 24; i++) same &= history.Redo() && history.Current.Name == "Named" && Hash(history.Current.WithName(wide.Name)) == texts[i];
        Check(same, "history: a new name reaches the packed steps too");
        GC.KeepAlive(history);

        var broken = JsonNode.Parse(ReadHome())!.AsObject();
        broken["layers"]!.AsArray().Add(5);
        Reject(() => StudioDocument.Read(broken.ToJsonString()), "a file whose layer is not a layer");

        static string Hash(StudioDocument document) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(document.Serialize())));
    }

    static void CheckKeptViews()
    {
        var session = new EditorSession(LargeProject(pages: 4, perPage: 12));
        // The session against a new one of the same document: every view and, where Studio draws, every pixel
        bool Whole()
        {
            var fresh = new EditorSession(session.Document);
            fresh.ShowScreen(session.ActiveScreen);
            return session.Screens.Count == fresh.Screens.Count && session.Screens.Zip(fresh.Screens).All(pair =>
                (pair.First.Key, pair.First.Name, pair.First.Kind, pair.First.Background) == (pair.Second.Key, pair.Second.Name, pair.Second.Kind, pair.Second.Background) &&
                JsonNode.DeepEquals(pair.First.Page, pair.Second.Page) && pair.First.Layers.Count == pair.Second.Layers.Count &&
                pair.First.Layers.Zip(pair.Second.Layers).All(two => (two.First.Key, two.First.Kind, two.First.Name, two.First.Rect, two.First.Locked, two.First.Hidden, two.First.Group) ==
                    (two.Second.Key, two.Second.Kind, two.Second.Name, two.Second.Rect, two.Second.Locked, two.Second.Hidden, two.Second.Group) &&
                    two.First.Data.ToJsonString() == two.Second.Data.ToJsonString())) &&
                (!Draws || PagesDrawn(session, new Camera(.2, 10, 10)).SequenceEqual(PagesDrawn(fresh, new Camera(.2, 10, 10))));
        }

        var before = session.Screens;
        string old = session.Document.Serialize();
        var document = session.Document;
        session.SetRect("p2-l3", session.RectOf("p2-l3") with { X = 5, Width = 77 });
        Check(!ReferenceEquals(before, session.Screens) && ReferenceEquals(before[0], session.Screens[0]) && ReferenceEquals(before[2], session.Screens[2]) &&
            !ReferenceEquals(before[1], session.Screens[1]) && before[1].Layers.Where((layer, i) => !ReferenceEquals(layer, session.Screens[1].Layers[i])).Single().Key == "p2-l3",
            "views: a move makes one layer and its page anew, the other pages stay the same views");
        Check(document.Serialize() == old && before[1].Layers.Single(layer => layer.Key == "p2-l3").X != 5, "views: the version before the move is as it was");

        var edited = session.Screens;
        session.Undo();
        Check(ReferenceEquals(edited[0], session.Screens[0]) && session.RectOf("p2-l3") == before[1].Layers.Single(layer => layer.Key == "p2-l3").Rect && Whole(),
            "views: an undo keeps the other pages too");

        (string Name, Action Do)[] steps =
        [
            ("select and nudge a group", () => { session.SelectMany(["p1-l1", "p1-l2", "p1-l3"]); session.Nudge(3, 4); }),
            ("the same again", () => session.Nudge(1, 0)),
            ("undo", () => session.Undo()),
            ("redo", () => session.Redo()),
            ("a move that a gesture takes back", () =>
            {
                var rect = session.RectOf("p1-l1");
                session.BeginGesture(); session.SetRect("p1-l1", rect with { X = 900 }); session.SetRect("p1-l1", rect); session.EndGesture();
            }),
            ("copies", () => session.DuplicateSelection()),
            ("copies dragged to another page", () => { session.Select("p1-l4"); session.CopyLayers(new Dictionary<string, PixelRect> { ["p1-l4"] = new(1, 2, 30, 40) }, "p3"); }),
            ("a transfer", () => { session.Select("p1-l5"); session.TransferLayers(new Dictionary<string, PixelRect> { ["p1-l5"] = new(9, 8, 70, 60) }, "p2"); }),
            ("undo of the transfer", () => session.Undo()),
            ("a property", () => { session.Select("p2-l1"); session.EditProperty("p2-l1", "name", "Another"); }),
            ("a page's background", () => session.EditProperty("p2", "background", "#112233", screen: true)),
            ("lock", () => session.Lock(["p2-l1"], true)),
            ("hide", () => session.Hide(["p2-l2"], true)),
            ("to the front", () => { session.Select("p2-l4"); session.StackSelection(front: true); }),
            ("delete", () => { session.Select("p2-l6"); session.DeleteSelection(); }),
            ("a popup", () => session.AddScreen(popup: true)),
            ("a new layer", () => session.AddLayer("button", new(10, 10, 100, 50))),
            ("the Offline Page", () => session.ToggleOfflinePage()),
        ];
        var wrong = new List<string>();
        foreach (var (name, act) in steps) { act(); if (!Whole()) wrong.Add(name); }
        int back = 0;
        while (session.Undo()) { back++; if (!Whole()) wrong.Add($"undo {back}"); }
        while (session.Redo()) if (!Whole()) wrong.Add("redo");
        Check(back > 10 && wrong.Count == 0, $"views: after every edit, undo and redo they are what a full reading gives {string.Join(", ", wrong)}");

        if (!Draws) return;
        // A page out of sight is not drawn; it is there once the canvas is moved to it
        var fresh = new EditorSession(session.Document);
        PagesDrawn(fresh, new Camera(1, 0, 0));
        fresh.SetRect("p4-l2", new(20, 30, 200, 90));
        PagesDrawn(fresh, new Camera(1, 0, 0));
        var there = new Camera(1, -3 * (fresh.Size.Width + SceneLayout.Gap), 0);
        fresh.ShowScreen("p1");
        Check(PagesDrawn(fresh, there).SequenceEqual(PagesDrawn(new EditorSession(fresh.Document), there)) && !PagesDrawn(fresh, there).SequenceEqual(PagesDrawn(fresh, new Camera(1, 0, 0))),
            "canvas: a page changed out of sight is right when it comes into view");
    }

    static byte[] PagesDrawn(EditorSession session, Camera camera)
    {
        using var bitmap = new SKBitmap(1200, 300);
        using (var canvas = new SKCanvas(bitmap)) CanvasRenderer.Draw(canvas, session, camera, hover: null, frames: false);
        return bitmap.Bytes;
    }

    static void CheckLaterDrafts(string dir)
    {
        dir = Directory.CreateDirectory(Path.Combine(dir, "Later")).FullName;
        string path = Path.Combine(dir, "Room.sgdl");
        var start = LargeProject(pages: 10, perPage: 50);
        var one = start.MoveLayer("p1-l1", 1, 0);
        var two = one.MoveLayer("p1-l1", 1, 0);
        string[] Drafts() => Directory.GetFiles(dir, "*.draft");

        var file = ProjectFile.Create(path, start);
        file.KeepDraftLater(one).Wait();
        string later = File.ReadAllText(Drafts().Single());
        file.KeepDraft(one);
        Check(File.ReadAllText(Drafts().Single()) == later, "draft: written later it is the same draft");

        // Several under way: the last one stands, whichever thread comes first
        for (int i = 0; i < 10; i++) _ = file.KeepDraftLater(i % 2 == 0 ? one : start);
        file.KeepDraftLater(two).Wait();
        file.Dispose();
        using (var after = ProjectFile.Open(path))
        {
            Check(after.Recovered.Single().Document.Serialize() == two.Serialize(), "draft: the newest of several is the one kept");
            after.DiscardRecovered();
        }

        file = ProjectFile.Open(path);
        bool clean = true;
        for (int i = 0; i < 10; i++) { _ = file.KeepDraftLater(one); file.DiscardDraft(); Thread.Sleep(2); clean &= Drafts().Length == 0; }
        Check(clean, "draft: one still under way does not come back after it was discarded");

        var draft = file.KeepDraftLater(one);
        file.Save(two);
        draft.Wait();
        Check(Drafts().Length == 0 && ProjectFile.Peek(path).Serialize() == two.Serialize(), "draft: a save leaves none behind");

        var older = file.SaveLater(one);
        file.Save(start);
        older.Wait();
        Check(ProjectFile.Peek(path).Serialize() == start.Serialize() && file.Saved.SameText(start), "save: an older one under way does not come over a newer one");

        // The edit goes on while the draft of the same document is written
        var read = StudioDocument.Read(start.Serialize());
        var writing = file.KeepDraftLater(read);
        var next = read;
        for (int i = 0; i < 20; i++) next = next.MoveLayer("p2-l1", 1, 0);
        writing.Wait();
        file.Dispose();
        using (var after = ProjectFile.Open(path))
            Check(after.Recovered.Single().Document.SameText(start) && next.Serialize() != start.Serialize(), "draft: edits made meanwhile do not reach it");

        file = ProjectFile.Open(path);
        file.DiscardRecovered();
        _ = file.KeepDraftLater(one);
        file.Dispose();
        Check(Drafts().Length == 1, "draft: closing waits for the one under way");

        Directory.Delete(dir, true);
        string gone = Path.Combine(Directory.CreateDirectory(dir).FullName, "Gone.sgdl");
        var lost = ProjectFile.Create(gone, start);
        bool told = false;
        // The draft has no place: a folder has its name
        Directory.CreateDirectory(Path.Combine(dir, Path.GetFileName(Directory.GetFiles(dir, "*.owner").Single()).Replace(".owner", ".draft")));
        try { lost.KeepDraftLater(one).GetAwaiter().GetResult(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { told = true; }
        lost.Dispose();
        Check(told, "draft: a failure reaches the one who waits for it");
    }

    static bool SameText(this StudioDocument document, StudioDocument other) => document.Serialize() == other.Serialize();
}
