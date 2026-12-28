using System.IO;
using System.Text.Json.Nodes;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;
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
        CheckDenseSelection();
        CheckKeptSelection();
        if (Draws) { CheckDenseFrames(); CheckKeptInk(); }
        CheckLaterDrafts(dir);
    }

    static void CheckDenseFrames()
    {
        var session = new EditorSession(LargeProject(3, 500));
        using var target = SKSurface.Create(new SKImageInfo(970, 680));
        var camera = new Camera(.65, 17.25, 23.5);
        byte[] Pixels(SKSurface surface)
        {
            CanvasRenderer.Draw(surface.Canvas, session, camera, hover: null, dots: true, frames: false);
            using var image = surface.Snapshot();
            using var bitmap = SKBitmap.FromImage(image);
            return bitmap.Bytes;
        }
        bool Matches()
        {
            using var fresh = SKSurface.Create(new SKImageInfo(970, 680));
            var expected = Pixels(fresh);
            Pixels(target);
            Pixels(target);
            return Pixels(target).SequenceEqual(expected);
        }
        Check(Matches(), "dense paint: cached frame matches a fresh draw");
        session.Select("p1-l1");
        session.Nudge(1, 0);
        Check(Matches(), "dense paint: move invalidates the frame");
        bool MatchesUnpartitioned()
        {
            var reference = new EditorSession(session.Document);
            reference.StartTry(); // The untouched Try page uses the same normal appearance and the unpartitioned renderer.
            using var actual = SKSurface.Create(new SKImageInfo(970, 680));
            using var expected = SKSurface.Create(new SKImageInfo(970, 680));
            actual.Canvas.Scale(.65f);
            expected.Canvas.Scale(.65f);
            CanvasRenderer.DrawScreen(actual.Canvas, session, session.Screen("p1"), session.Size);
            CanvasRenderer.DrawScreen(expected.Canvas, reference, reference.Screen("p1"), reference.Size);
            using var a = actual.Snapshot();
            using var b = expected.Snapshot();
            using var aPixels = SKBitmap.FromImage(a);
            using var bPixels = SKBitmap.FromImage(b);
            return aPixels.Bytes.SequenceEqual(bPixels.Bytes);
        }
        Check(MatchesUnpartitioned(), "dense paint: recorded blocks match the unpartitioned renderer");
        session.SelectAll();
        session.Nudge(5, 3);
        Check(MatchesUnpartitioned(), "dense paint: whole group move matches freshly recorded vectors");
        session.Undo();
        session.Undo();
        camera = new Camera(.8, -30.5, 13.25);
        Check(Matches(), "dense paint: undo, pan and zoom match a fresh draw");
        session.ShowScreen("p2");
        Check(Matches(), "dense paint: switching pages never reuses the wrong image");
    }

    // What is kept of the selection and of the looks (05-019) says the same as a session that kept nothing
    static void CheckKeptSelection()
    {
        var random = new Random(519);
        var session = new EditorSession(LargeProject(2, 60));
        var layers = session.Screen("p1").Layers.Select(layer => layer.Key).ToArray();
        var status = new StatusModel(session);
        bool Agrees()
        {
            var fresh = new EditorSession(session.Document);
            fresh.SelectMany(session.Selected);
            var rects = fresh.SelectedLayers.Select(layer => layer.Rect).ToArray();
            var look = fresh.SelectedLayers;
            var alike = fresh.Selection is null ? [] : fresh.OwnerOf(fresh.Selection)!.Layers
                .Where(layer => fresh.IsSelected(layer.Key) || layer.Free && look.Any(one => Document.LookAlike(one.Data, layer.Data))).Select(layer => layer.Key);
            return session.SelectedLayers.Select(layer => (layer.Key, layer.Rect, layer.Name, layer.Locked, layer.Hidden, layer.Group))
                    .SequenceEqual(look.Select(layer => (layer.Key, layer.Rect, layer.Name, layer.Locked, layer.Hidden, layer.Group))) &&
                session.SelectedLayers.Zip(look).All(two => JsonNode.DeepEquals(two.First.Data, two.Second.Data)) &&
                session.SelectionBounds == LayerGeometry.Bounds(rects) && session.SelectionLocked == look.Any(layer => layer.Locked) &&
                new[] { LayerAxis.Horizontal, LayerAxis.Vertical }.All(axis => session.SelectionGap(axis) == LayerGeometry.Gap(rects, axis) &&
                    new[] { 1, -1 }.All(by => session.CanStepGaps(axis, by) ==
                        (rects.Length > 1 && !session.SelectionLocked && !LayerGeometry.StepGaps(rects, axis, by).SequenceEqual(rects)))) &&
                session.Similar.SequenceEqual(alike) && session.Smart is null == fresh.Smart is null &&
                status.Read().Problems.SequenceEqual(new StatusModel(fresh).Read().Problems);
        }
        string failed = "";
        for (int i = 0; i < 300 && failed == ""; i++)
        {
            int what = random.Next(9);
            string one = layers[random.Next(layers.Length)];
            try
            {
                switch (what)
                {
                    case 0: session.SelectMany([.. layers.Where(_ => random.Next(6) == 0)]); break;
                    case 1: session.Select(one); break;
                    case 2 or 3: session.Nudge(random.Next(-3, 4), random.Next(-3, 4)); break;
                    case 4: session.Undo(); break;
                    case 5: session.Redo(); break;
                    case 6: session.Lock([one], !session.Layer(one)!.Locked); break;
                    case 7: session.SpaceSelection(LayerAxis.Horizontal, random.Next(0, 20)); break;
                    default: if (session.Layer(one)!.Kind == "label") session.EditProperty(one, "textColor", random.Next(2) == 0 ? "#AABBCC" : "#aabbcc"); break;
                }
            }
            catch (InvalidOperationException) { }  // a locked layer, or nothing selected
            if (!Agrees()) failed = $"step {i}, action {what}";
        }
        Check(failed == "", "kept selection: 300 random edits agree with a new session " + failed);

        // Each edit of a layer gives it a new look. The earlier ones must not be held by the layers that look like it
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference[] Renamed(EditorSession session, string key)
        {
            var looks = new WeakReference[20];
            for (int i = 0; i < looks.Length; i++)
            {
                session.EditProperty(key, "name", $"Name {i}");
                _ = session.Similar.Count;
                looks[i] = new(session.Layer(key)!.Look);
            }
            return looks;
        }
        session.Select(layers[0]);
        var earlier = Renamed(session, layers[0]);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Check(session.Similar.Count > 1 && earlier.Count(look => look.IsAlive) <= 2, $"kept looks: those of earlier versions are let go ({earlier.Count(look => look.IsAlive)} of {earlier.Length})");

        // The hash may only leave out what LookAlike calls different
        var looks = session.Screen("p1").Layers.Take(4).Select(layer => layer.Data).ToList();
        foreach (var layer in looks.ToList())
        {
            var other = JsonNode.Parse(layer.ToJsonString().Replace("#F", "#f").Replace("#E", "#e"))!.AsObject();
            other["name"] = "Another";
            var turned = new JsonObject();
            foreach (var (key, value) in other.Reverse()) turned[key] = value?.DeepClone();
            turned["textAlign"] ??= null;
            if (turned["font"]?["size"]?.GetValue<double>() is { } size) turned["font"]!["size"] = JsonNode.Parse(size.ToString("F1", System.Globalization.CultureInfo.InvariantCulture));
            looks.Add(turned);
        }
        bool hashes = true;
        foreach (var a in looks) foreach (var b in looks) hashes &= !Document.LookAlike(a, b) || Document.LookHash(a) == Document.LookHash(b);
        Check(hashes && Document.LookAlike(looks[0], looks[4]), "kept looks: layers that look alike have one hash, whatever the letters, the order and the form of a number");
    }

    // The colours and the glyphs kept for a layer draw the pixels a new session draws
    static void CheckKeptInk()
    {
        var session = new EditorSession(LargeProject(2, 60));
        byte[] Pixels(EditorSession of)
        {
            using var surface = SKSurface.Create(new SKImageInfo(900, 600));
            surface.Canvas.Scale(.7f);
            surface.Canvas.Translate(.4f, .3f);
            CanvasRenderer.DrawScreen(surface.Canvas, of, of.Screen("p1"), of.Size);
            using var image = surface.Snapshot();
            using var bitmap = SKBitmap.FromImage(image);
            return bitmap.Bytes;
        }
        bool Fresh()
        {
            var fresh = new EditorSession(session.Document);
            fresh.SelectMany(session.Selected);
            fresh.ShowState(session.ShownState);
            return Pixels(session).SequenceEqual(Pixels(fresh));
        }
        string label = session.Screen("p1").Layers.First(layer => layer.Kind == "label").Key, button = session.Screen("p1").Layers.First(layer => layer.Kind == "button").Key;
        var before = Pixels(session);
        session.SelectAll();
        session.Nudge(7, 5);
        Check(Fresh() && !Pixels(session).SequenceEqual(before), "kept ink: a moved page is drawn as by a new session");
        session.EditProperty(label, "text", "Other words");
        bool words = Fresh();
        session.EditProperty(label, "font.size", "23");
        words &= Fresh();
        session.EditProperty(label, "textColor", "#FF0000");
        Check(words && Fresh(), "kept ink: another text, size and colour are seen at once");
        session.Select(button);
        session.ShowState("pressed");
        bool pressed = Fresh();
        session.Nudge(3, 0);
        Check(pressed && Fresh(), "kept ink: a button's shown state is drawn, after a move too");
        session.ShowState("normal");
        while (session.Undo()) { }
        Check(Pixels(session).SequenceEqual(before), "kept ink: undo brings the first picture back");

        var view = session.Layer(label)!;
        Check(ReferenceEquals((view with { X = 1 }).Look, view.Look) && !ReferenceEquals((view with { Data = view.Data }).Look, view.Look), "kept ink: a view given other data starts anew");

        // As SKCanvas.DrawText places a text, to the pixel
        bool same = true;
        var font = JsonNode.Parse("{\"family\":\"Arial\",\"size\":17,\"bold\":true}")!;
        using var plain = new SKFont(SKTypeface.FromFamilyName("Arial", SKFontStyle.Bold), 17) { Edging = SKFontEdging.Antialias, Subpixel = true };
        foreach (var (align, side) in new[] { ("left", SKTextAlign.Left), ("center", SKTextAlign.Center), ("right", SKTextAlign.Right) })
        {
            using SKBitmap one = new(300, 90), two = new(300, 90);
            using SKCanvas kept = new(one), direct = new(two);
            var rect = SKRect.Create(11, 9, 201, 41);
            foreach (var canvas in new[] { kept, direct }) { canvas.Clear(SKColors.White); canvas.Scale(1.27f); }
            LayerPainters.TextInk.Of("Zone 12: Привет", SKColors.Navy, "middle-" + align, font)!.Draw(kept, rect);
            using var paint = new SKPaint { Color = SKColors.Navy, IsAntialias = true };
            float x = side switch { SKTextAlign.Center => rect.MidX, SKTextAlign.Right => rect.Right - 4, _ => rect.Left + 4 };
            direct.DrawText("Zone 12: Привет", x, rect.MidY - (plain.Metrics.Ascent + plain.Metrics.Descent) / 2, side, plain, paint);
            kept.Flush();
            direct.Flush();
            same &= one.Bytes.SequenceEqual(two.Bytes) && one.Bytes.Any(value => value != 255);
        }
        Check(same, "kept ink: glyphs laid out once stand where DrawText puts them");
    }

    static void CheckDenseSelection()
    {
        var document = LargeProject(3, 1000);
        var clock = new ManualClock();
        var session = new EditorSession(document, clock);
        var keys = Enumerable.Range(1, 50).Select(i => $"p1-l{i}").ToArray();
        session.SelectMany(keys);
        var original = keys.ToDictionary(key => key, session.RectOf);
        var untouched = session.Screens.SelectMany(screen => screen.Layers)
            .Where(layer => !session.IsSelected(layer.Key)).ToDictionary(layer => layer.Key, layer => layer.Rect);
        var similar = session.Similar.ToArray();
        for (int i = 0; i < 30; i++)
        {
            session.Nudge(1, 0);
            clock.Milliseconds += 30;
        }
        Check(keys.SequenceEqual(session.Selected) && keys.All(key => session.RectOf(key) == original[key] with { X = original[key].X + 30 }) &&
            untouched.All(pair => session.RectOf(pair.Key) == pair.Value) && session.ActiveScreen == "p1", "dense: move only the selection and preserve its order");
        var expected = document.WithRects(original.ToDictionary(pair => pair.Key, pair => pair.Value with { X = pair.Value.X + 30 }));
        Check(session.Document.Serialize() == expected.Serialize(), "dense: repeated translation equals the independent rectangle operation");
        var fresh = new EditorSession(session.Document);
        fresh.SelectMany(keys);
        Check(session.Similar.SequenceEqual(similar) && session.Similar.SequenceEqual(fresh.Similar), "dense: translation preserves similar layers");
        session.Hide(["p1-l51"], true);
        fresh = new EditorSession(session.Document);
        fresh.SelectMany(keys);
        Check(session.Similar.SequenceEqual(fresh.Similar), "dense: a change of visibility refreshes similar layers");
        Check(session.Undo(), "dense: undo visibility before testing geometry");
        Check(session.Undo() && keys.SequenceEqual(session.Selected) && keys.All(key => session.RectOf(key) == original[key]), "dense: undo preserves selection and restores coordinates");
        Check(session.Redo() && keys.SequenceEqual(session.Selected) && keys.All(key => session.RectOf(key).X == original[key].X + 30), "dense: redo restores coordinates and selection");
        session.SelectAll();
        Check(session.Similar.SequenceEqual(keys.Concat(Enumerable.Range(51, 950).Select(i => $"p1-l{i}"))), "dense: similar returns all selected layers in stacking order");
        session.Nudge(1, 0);
        Check(session.Selected.Count == 1000 && session.Selection == session.Selected[^1], "dense: all layers remain selected after a move");
        session.EditProperty("p1-l1", "name", "Renamed between translations");
        session.Nudge(1, 0);
        Check(session.Layer("p1-l1")!.Name == "Renamed between translations", "dense: a property edit between translations keeps the changed value");
        var text = session.Document.Serialize();
        var detached = session.Layer("p1-l1")!.Data;
        detached["name"] = "A caller's own copy";
        Check(session.Document.Serialize() == text && ReferenceEquals(detached, session.Layer("p1-l1")!.Data),
            "dense: public view data is a stable detached copy and cannot change the document");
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
        using (var file = ProjectFile.Create(path, Document.Read(data.ToJsonString())))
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
            Check(Document.Read(text).Serialize() == Document.Read(data.ToJsonString()).Serialize(), "project text: they are read back the same");
        }
        File.Delete(path);
    }

    // Versions of the document share what an edit left alone, so an edit must never reach an earlier one
    static void CheckSharedVersions()
    {
        var audio = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        var page = audio.Behavior!.StartPage;
        (string Name, Func<Document, Document> Do)[] edits =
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
            ("a link", d => d.AddLink("open-audio-2", ControlEvent.Press, LinkAction.Navigate, page).Document),
            ("a deleted link's button", d => d.DeleteLayer("open-audio")),
            ("the Offline Page", d => d.WithSpecialScreen(true)),
            ("the start page", d => d.WithStartPage("audio")),
            ("a name", d => d.WithName("Other")),
            ("the panel's view", d => d.ForPanel()),
        ];
        var history = new EditHistory(audio);
        var versions = new List<(string Name, Document Document, string Text)> { ("the file", audio, audio.Serialize()) };
        var wrong = new List<string>();
        foreach (var (name, act) in edits)
        {
            var made = history.Apply(act);
            if (ReferenceEquals(made, versions[^1].Document)) wrong.Add($"{name}: no edit");
            versions.Add((name, made, made.Serialize()));
            // What was not checked again must hold for the whole
            var read = Document.Read(made.Serialize());
            if (!read.Behavior!.Links.SequenceEqual(made.Behavior!.Links) || !read.Behavior.Issues.SequenceEqual(made.Behavior.Issues) ||
                read.Behavior.StartPage != made.Behavior.StartPage || read.Size != made.Size || Run(read) != Run(made)) wrong.Add($"{name}: links");
        }
        wrong.AddRange(versions.Where(version => version.Document.Serialize() != version.Text).Select(version => $"{version.Name}: changed later"));
        for (int i = versions.Count - 2; i >= 0; i--) if (!history.Undo() || !ReferenceEquals(history.Current, versions[i].Document)) wrong.Add($"undo to {versions[i].Name}");
        for (int i = 1; i < versions.Count; i++) if (!history.Redo() || !ReferenceEquals(history.Current, versions[i].Document)) wrong.Add($"redo to {versions[i].Name}");
        Check(wrong.Count == 0, $"versions: no edit reaches an earlier version, undo and redo go to the very same one {string.Join(", ", wrong)}");

        // What every link does from every page
        static string Run(Document document) => string.Join(' ', from page in document.Snapshot()["pages"]!.AsArray()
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
        Reject(() => Document.Read(broken.ToJsonString()), "a file whose layer is not a layer");

        static string Hash(Document document) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(document.Serialize())));
    }

    static void CheckKeptViews()
    {
        var session = new EditorSession(LargeProject(pages: 4, perPage: 12));
        // The session against a new one of the same document: every view and, where the editor draws, every pixel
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
            ("the Offline Page", () => session.ToggleSpecialScreen()),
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
        string path = Path.Combine(dir, "Room.jilo");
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
        var read = Document.Read(start.Serialize());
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
        string gone = Path.Combine(Directory.CreateDirectory(dir).FullName, "Gone.jilo");
        var lost = ProjectFile.Create(gone, start);
        bool told = false;
        // The draft has no place: a folder has its name
        Directory.CreateDirectory(Path.Combine(dir, Path.GetFileName(Directory.GetFiles(dir, "*.owner").Single()).Replace(".owner", ".draft")));
        try { lost.KeepDraftLater(one).GetAwaiter().GetResult(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { told = true; }
        lost.Dispose();
        Check(told, "draft: a failure reaches the one who waits for it");
    }

    static bool SameText(this Document document, Document other) => document.Serialize() == other.Serialize();
}
