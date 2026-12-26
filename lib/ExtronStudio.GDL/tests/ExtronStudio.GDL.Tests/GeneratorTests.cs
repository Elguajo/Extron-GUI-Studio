using System.Security.Cryptography;
using ExtronStudio.Gdl.Container;
using ExtronStudio.Gdl.Generation;
using ExtronStudio.Gdl.Nrbf;

namespace ExtronStudio.Gdl.Tests;

public class GeneratorTests
{
    /// <summary>
    /// ProjectGCP of Home-final.gdl from the Python prototype (E-012), which GUI Designer opened, verified with
    /// 0 errors and 0 warnings, saved and reopened. The C# port must write the same bytes (E-014).
    /// </summary>
    const string HomeFinalPayloadSha = "5A5F756CF5F18310F4B378D7A7DDA3DE15217B331D310F5E7CA93A633DB7F984";

    static HomeSpec Home() => HomeSpec.Load(TestData.HomeJson());

    [Fact]
    public void HomePayloadEqualsThePrototypeCheckedInGuiDesigner()
    {
        var payload = HomeGenerator.CreatePayload(Home(), HomeGenerator.PrototypeProjectId);
        Assert.Equal(37273, payload.Length);
        Assert.Equal(HomeFinalPayloadSha, Convert.ToHexString(SHA256.HashData(payload)));
    }

    [Fact]
    public void GenerationIsDeterministicForAGivenProjectId()
    {
        var id = new Guid("0b4c4a8e-1f2d-4c3b-9a5e-6d7f8091a2b3");
        Assert.Equal(HomeGenerator.CreateFile(Home(), id), HomeGenerator.CreateFile(Home(), id));
    }

    static string ProjectId(byte[] file)
    {
        var doc = GdlFile.Load(file).Project;
        return doc.String(doc.Root["idField"])!;
    }

    [Fact]
    public void EveryProjectGetsItsOwnIdUnlessOneIsGiven()
    {
        // A new project gets a new id, as GUI Designer does on Save As (E-015).
        string a = ProjectId(HomeGenerator.CreateFile(Home())), b = ProjectId(HomeGenerator.CreateFile(Home()));
        Assert.NotEqual(a, b);
        foreach (var id in new[] { a, b })
        {
            Assert.True(Guid.TryParseExact(id, "D", out var parsed));
            Assert.Equal(parsed.ToString("D"), id); // lower case with hyphens, as GUI Designer writes it
            Assert.NotEqual(HomeGenerator.PrototypeProjectId, parsed);
        }
        var given = new Guid("0b4c4a8e-1f2d-4c3b-9a5e-6d7f8091a2b3");
        Assert.Equal("0b4c4a8e-1f2d-4c3b-9a5e-6d7f8091a2b3", ProjectId(HomeGenerator.CreateFile(Home(), given)));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(Home(), Guid.Empty));
    }

    [Fact]
    public void ProjectsDifferOnlyInTheIdString()
    {
        // Same length and record layout: only the 36 characters of idField change (no other field depends on it).
        var a = HomeGenerator.CreatePayload(Home(), HomeGenerator.PrototypeProjectId);
        var b = HomeGenerator.CreatePayload(Home(), new Guid("0b4c4a8e-1f2d-4c3b-9a5e-6d7f8091a2b3"));
        Assert.Equal(a.Length, b.Length);
        Assert.InRange(Enumerable.Range(0, a.Length).Count(i => a[i] != b[i]), 1, 36);
    }

    [Fact]
    public void GeneratedFileOpensAsAGuiDesignerProject()
    {
        var gdl = GdlFile.Load(HomeGenerator.CreateFile(Home()));
        var doc = gdl.Project;
        Assert.Single(gdl.Archive.Entries);
        Assert.Equal(KpArchive.GuiDesignerDosDate, gdl.Archive.ProjectEntry.DosDate);
        Assert.Equal("Room Controls Research", doc.String(doc.Root["nameField"]));
        Assert.Same(doc.Root, doc.Records[^1]); // root written last; GUI Designer accepts it (P4, E-005)
        var controls = doc.Classes().Where(c => c.Has("PBControlBase+idField"))
            .ToDictionary(c => doc.String(c["PBControlBase+nameField"])!, c => c);
        Assert.Equal(["Card", "Home", "Mute", "Title", "Volume"], controls.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(8101, Convert.ToInt32(((NrbfPrimitive)controls["Mute"]["PBControlBase+userIdField"]).Value));
        Assert.Equal(8102, Convert.ToInt32(((NrbfPrimitive)controls["Volume"]["PBControlBase+userIdField"]).Value));
        foreach (var prefix in new[] { "", "PBControl+", "PBControlBase+", "PBDrawObject+" })
            Assert.Equal(218, Convert.ToInt32(((NrbfPrimitive)controls["Mute"][prefix + "topField"]).Value));
    }

    [Fact]
    public void CyrillicTextIsKeptExactly()
    {
        var spec = Home() with { Name = "Переговорная Ё-1", Page = Home().Page with { Name = "Главная" } };
        var doc = GdlFile.Load(HomeGenerator.CreateFile(spec)).Project;
        Assert.Equal("Переговорная Ё-1", doc.String(doc.Root["nameField"]));
        Assert.Contains(doc.Objects.Values.OfType<NrbfString>(), s => s.Value == "Главная");
    }

    /// <summary>The page's controls in list order: name, z order, Object ID, Control ID, left.</summary>
    static List<(string Name, int Z, int ObjectId, int ControlId, int Left)> PageControls(NrbfDocument doc)
    {
        var list = doc.Class(Page(doc)["controlsField"])!;
        int size = Convert.ToInt32(Value(doc, list["_size"]));
        return doc.Array(list["_items"])!.Items!.Take(size).Select(i => doc.Class(i)!).Select(c => (
            doc.String(c["PBControlBase+nameField"])!, Convert.ToInt32(Value(doc, c["PBControl+zOrderField"])),
            Convert.ToInt32(Value(doc, c["PBControlBase+idField"])), Convert.ToInt32(Value(doc, c["PBControlBase+userIdField"])),
            Convert.ToInt32(Value(doc, c["leftField"])))).ToList();
    }

    static LayerSpec Copy(LayerSpec layer, int n) => layer with
    {
        Key = $"{layer.Key}-{n}", Name = $"{layer.Name} {n}", ObjectId = 200 + n,
        ControlId = layer.ControlId is null ? null : 8200 + n, Rect = [layer.Rect[0] + 12 * n, layer.Rect[1], layer.Rect[2], layer.Rect[3]],
    };

    /// <summary>05-001: one page holds any number of shapes, labels, buttons and sliders in any order; z follows the list.</summary>
    [Theory]
    [InlineData("3,2,1,0")]          // reversed Home
    [InlineData("2")]                // one button
    [InlineData("1")]                // one label
    [InlineData("0,2,2,3,3,1")]      // two buttons, two sliders
    [InlineData("3,0,2,1,0,2,1")]    // every kind, mixed, repeated
    public void AnyNumberAndOrderOfSupportedControlsIsAccepted(string order)
    {
        var home = Home();
        var seen = new Dictionary<int, int>();
        var layers = order.Split(',').Select(int.Parse).Select(i =>
        {
            seen[i] = seen.GetValueOrDefault(i) + 1;
            return seen[i] == 1 ? home.Layers[i] : Copy(home.Layers[i], seen[i] + 10 * i);
        }).ToList();
        var spec = home with { Layers = layers };
        var payload = HomeGenerator.CreatePayload(spec, HomeGenerator.PrototypeProjectId);
        var doc = NrbfReader.Read(payload);
        Assert.Equal(layers.Select((l, i) => (l.Name, i, l.ObjectId, l.ControlId ?? 0, l.Rect[0])), PageControls(doc));
        Assert.Equal(payload, HomeGenerator.CreatePayload(spec, HomeGenerator.PrototypeProjectId));

        // Each shape and slider has its own border resource, named after its key.
        var borders = doc.Classes().Where(c => c.Metadata.ShortName == "PBBorderResource").Select(c => doc.String(c["PBResource+nameField"])).ToList();
        Assert.Equal(layers.Where(l => l.Kind is "shape" or "slider").Select(l => "exui-border-" + l.Key), borders);

        // The graph rules hold for every layout, not only Home.
        var ids = doc.Walk().OfType<NrbfObject>().Where(o => o is not NrbfLibrary).Select(o => Math.Abs((long)o.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        var shared = doc.Walk().OfType<NrbfReference>().GroupBy(r => r.IdRef).Where(g => g.Count() > 1).Select(g => g.Key);
        Assert.DoesNotContain(shared, id => doc.Objects[id] is NrbfClass);
        // The prototype's one unreachable record is the replaced border colour of a label: one per label.
        Assert.Equal(layers.Count(l => l.Kind == "label"), Unreachable(doc).Count);
    }

    /// <summary>Home, an empty page and one more with a button and a slider; the panel starts with the last (06-011).</summary>
    static ProjectSpec Three()
    {
        var home = Home();
        ScreenSpec Screen(string key, string name, int id, string? background, params LayerSpec[] layers) =>
            new() { Page = new() { Key = key, Name = name, ObjectId = id, Background = background }, Layers = layers };
        return new()
        {
            Profile = home.Profile, Name = home.Name, StartPage = "audio",
            Pages = [new() { Page = home.Page, Layers = home.Layers }, Screen("empty", "Empty", 1, null),
                Screen("audio", "Аудио", 2, "#111827", Copy(home.Layers[2], 1), Copy(home.Layers[3], 2))],
        };
    }

    [Fact]
    public void SeveralPagesKeepTheirOrderIdsAndControls()
    {
        var spec = Three();
        var payload = HomeGenerator.CreatePayload(spec, HomeGenerator.PrototypeProjectId);
        var doc = NrbfReader.Read(payload);
        List<NrbfClass> Items(NrbfValue list) => doc.Array(doc.Class(list)!["_items"])!.Items!
            .Take(Convert.ToInt32(Value(doc, doc.Class(list)!["_size"]))).Select(i => doc.Class(i)!).ToList();
        int Int(NrbfClass c, string member) => Convert.ToInt32(Value(doc, c[member]));
        var pages = Items(doc.Root["pagesField"]);
        Assert.Equal(["Home", "Empty", "Аудио"], pages.Select(p => doc.String(p["PBControlBase+nameField"])));
        // As in Full-Test-Project: a page's Control ID is its Object ID in every copy, zOrder is -1
        Assert.All(pages.Zip([100, 1, 2]), p => Assert.Equal([p.Second, p.Second, p.Second, p.Second, -1],
            new[] { "PBControlBase+idField", "PBControlBase+userIdField", "PBControl+userIdField", "userIdField", "PBControl+zOrderField" }.Select(m => Int(p.First, m))));
        Assert.Equal(["Card Title Mute Volume", "", "Mute 1 Volume 2"],
            pages.Select(p => string.Join(' ', Items(p["controlsField"]).Select(c => doc.String(c["PBControlBase+nameField"])))));
        Assert.All(pages, p => Assert.Equal(Enumerable.Range(0, Items(p["controlsField"]).Count), Items(p["controlsField"]).Select(c => Int(c, "PBControl+zOrderField"))));
        Assert.Equal(2, Int(doc.Root, "defaultPageField"));
        // No background: white, as a new page of GUI Designer (E-029)
        Assert.Equal(HomeGenerator.White, Int(doc.Class(doc.Class(pages[1]["PBControl+backgroundFillColorField"])!["valueField"])!, "knownColor"));

        var ids = doc.Walk().OfType<NrbfObject>().Where(o => o is not NrbfLibrary).Select(o => Math.Abs((long)o.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        var shared = doc.Walk().OfType<NrbfReference>().GroupBy(r => r.IdRef).Where(g => g.Count() > 1).Select(g => g.Key);
        Assert.DoesNotContain(shared, id => doc.Objects[id] is NrbfClass);
        Assert.Single(Unreachable(doc)); // the prototype's one per label
    }

    [Fact]
    public void KeysAndIdsStayUniqueAcrossPages()
    {
        var spec = Three();
        ProjectSpec With(Func<ScreenSpec, ScreenSpec> last) => spec with { Pages = [spec.Pages[0], spec.Pages[1], last(spec.Pages[2])] };
        ProjectSpec Layer(Func<LayerSpec, LayerSpec> edit) => With(s => s with { Layers = [edit(s.Layers[0])] });
        HomeGenerator.CreatePayload(With(s => s));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(spec with { StartPage = "mute" }));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(With(s => s with { Page = s.Page with { ObjectId = 100 } })));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(With(s => s with { Page = s.Page with { Key = "empty" } })));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(Layer(l => l with { Key = "mute" })));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(Layer(l => l with { ObjectId = 1 })));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(Layer(l => l with { ControlId = 8101 })));
        Assert.Throws<NotSupportedException>(() => HomeGenerator.CreatePayload(spec with { Pages = [spec.Pages[1]], StartPage = "empty" }));
    }

    [Fact]
    public void ScopeIsCheckedBeforeWriting()
    {
        var home = Home();
        Assert.Throws<NotSupportedException>(() => HomeGenerator.CreatePayload(home with { Profile = "tlp-pro-300m" }));
        Assert.Throws<NotSupportedException>(() => HomeGenerator.CreatePayload(home with { Layers = [] }));
        Assert.Throws<NotSupportedException>(() => HomeGenerator.CreatePayload(home with { Layers = [home.Layers[0] with { Kind = "image" }] }));
        var mute = home.Layers[2];
        LayerSpec[] Two(LayerSpec second) => [mute, second];
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(home with { Layers = Two(Copy(mute, 1) with { Key = "mute" }) }));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(home with { Layers = Two(Copy(mute, 1) with { Key = "home" }) }));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(home with { Layers = Two(Copy(mute, 1) with { ObjectId = 103 }) }));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(home with { Layers = Two(Copy(mute, 1) with { ObjectId = 100 }) }));
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(home with { Layers = Two(Copy(mute, 1) with { ControlId = 8101 }) }));
        // Controls without a Control ID (0) may repeat, as Card and Title do.
        HomeGenerator.CreatePayload(home with { Layers = [home.Layers[1], Copy(home.Layers[1], 1)] });
    }

    [Fact]
    public void InvalidInputIsRejected()
    {
        var home = Home();
        var badColor = home.Layers.Select(l => l.Kind == "shape" ? l with { FillColor = "red" } : l).ToList();
        Assert.Throws<FormatException>(() => HomeGenerator.CreatePayload(home with { Layers = badColor }));
        var noStates = home.Layers.Select(l => l.Kind == "button" ? l with { States = null } : l).ToList();
        Assert.Throws<ArgumentException>(() => HomeGenerator.CreatePayload(home with { Layers = noStates }));
        Assert.Throws<ArgumentException>(() => new GraphBuilder().Obj("PBColor", ("noSuchField", 1)));
        Assert.Throws<KeyNotFoundException>(() => new GraphBuilder().Obj("PBNoSuchType"));
    }

    /// <summary>
    /// Graph rules from phase 3 (E-018…E-020, REQUIRED_FIELDS «Структура графа»): ids unique in absolute value,
    /// each class defined once and reused through ClassWithId (as GUI Designer writes), no shared mutable objects.
    /// Gaps, order and the root id are free; GUI Designer accepted all of them.
    /// </summary>
    [Fact]
    public void GeneratedGraphFollowsTheGuiDesignerGraphRules()
    {
        var doc = NrbfReader.Read(HomeGenerator.CreatePayload(Home()));
        var ids = doc.Walk().OfType<NrbfObject>().Where(o => o is not NrbfLibrary).Select(o => Math.Abs((long)o.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());

        var classes = doc.Walk().OfType<NrbfClass>().ToList();
        var definitions = classes.Where(c => c.Kind != RecordType.ClassWithId).ToList();
        Assert.Equal(definitions.Count, definitions.Select(c => c.Metadata.Name).Distinct().Count());
        Assert.All(classes.Where(c => c.Kind == RecordType.ClassWithId),
            c => Assert.Same(((NrbfClass)doc.Objects[c.MetadataId]).Metadata, c.Metadata));

        var shared = doc.Walk().OfType<NrbfReference>().GroupBy(r => r.IdRef).Where(g => g.Count() > 1).Select(g => g.Key);
        Assert.DoesNotContain(shared, id => doc.Objects[id] is NrbfClass);
    }

    static NrbfClass Page(NrbfDocument doc) =>
        doc.Classes().Single(c => c.Metadata.ShortName == "PBPage");

    static object Value(NrbfDocument doc, NrbfValue v) => doc.Resolve(v) switch
    {
        NrbfPrimitive p => p.Value,
        NrbfClass c when c.Has("value__") => ((NrbfPrimitive)c["value__"]).Value,
        var other => other,
    };

    /// <summary>
    /// <see cref="GdlDefaults.Designer"/> gives the page the values of a new page in GUI Designer 1.28.0.7 (E-029):
    /// creation flags 1666, an empty template list, an empty image reference, a transparent border colour, image
    /// layout 3 and no button key colour. Layout values stay as the spec gives them.
    /// </summary>
    [Fact]
    public void DesignerDefaultsGiveThePageTheValuesOfANewGuiDesignerPage()
    {
        var doc = NrbfReader.Read(HomeGenerator.CreatePayload(Home(), defaults: GdlDefaults.Designer));
        var page = Page(doc);
        Assert.Equal(1666, Convert.ToInt32(Value(doc, page["PBControlBase+mCreationFlags"])));
        var templates = doc.Class(page["PBControlBase+mTemplateApplicationIDsField"])!;
        Assert.Equal(0, Convert.ToInt32(Value(doc, templates["_size"])));
        Assert.Equal(PrimitiveType.UInt64, doc.Array(templates["_items"])!.ElementType.Primitive);
        var image = doc.Class(page["PBControl+backgroundImageField"])!;
        Assert.Equal("", doc.String(image["PBResourceReference+resourceNameField"]));
        Assert.Equal(2, Convert.ToInt32(Value(doc, image["PBResourceReference+resourceTypeField"])));
        var border = doc.Class(doc.Class(page["PBControl+borderColorField"])!["valueField"])!;
        Assert.Equal(HomeGenerator.Transparent, Convert.ToInt32(Value(doc, border["knownColor"])));
        Assert.Equal(3, Convert.ToInt32(Value(doc, page["PBControl+buttonImageLayoutField"])));
        Assert.IsType<NrbfNull>(doc.Resolve(page["PBControl+buttonImageKeyColorField"]));
        Assert.Equal("Home", doc.String(page["PBControlBase+nameField"]));
        Assert.Equal(100, Convert.ToInt32(Value(doc, page["PBControlBase+userIdField"])));

        // The prototype values stay the default.
        var prototype = NrbfReader.Read(HomeGenerator.CreatePayload(Home()));
        Assert.Equal(2097154, Convert.ToInt32(Value(prototype, Page(prototype)["PBControlBase+mCreationFlags"])));
        Assert.IsType<NrbfNull>(prototype.Resolve(Page(prototype)["PBControlBase+mTemplateApplicationIDsField"]));
    }

    static List<string> Unreachable(NrbfDocument doc)
    {
        var reached = new HashSet<int>();
        var pending = new Stack<NrbfValue>([doc.Root]);
        while (pending.TryPop(out var value))
        {
            var v = doc.Resolve(value);
            if (v is NrbfObject o && o is not NrbfLibrary && !reached.Add(o.Id)) continue;
            if (v is NrbfClass c) foreach (var m in c.Values) pending.Push(m);
            if (v is NrbfArray { Items: { } items }) foreach (var i in items) pending.Push(i);
        }
        return [.. doc.Records.OfType<NrbfObject>().Where(o => o is not NrbfLibrary && !reached.Contains(o.Id)).Select(o => $"{o}")];
    }

    /// <summary>
    /// The prototype leaves one record nothing refers to: the label's first border colour, replaced by a transparent
    /// one (PBColor#81). GUI Designer accepted that file (E-012); the prototype bytes
    /// keep it. The Designer defaults must not add more such records.
    /// </summary>
    [Fact]
    public void DesignerDefaultsLeaveNoNewUnreachableRecords()
    {
        var prototype = Unreachable(NrbfReader.Read(HomeGenerator.CreatePayload(Home())));
        Assert.Equal(["PBColor#81"], prototype);
        Assert.Equal(prototype, Unreachable(NrbfReader.Read(HomeGenerator.CreatePayload(Home(), defaults: GdlDefaults.Designer))));
    }

#if NRBF_ORACLE
    [Fact]
    public void OracleDecodesTheGeneratedProject()
    {
        var payload = HomeGenerator.CreatePayload(Home());
        var root = System.Formats.Nrbf.NrbfDecoder.DecodeClassRecord(new MemoryStream(payload));
        Assert.Equal("Extron.GUICPro.PBProject", root.TypeName.FullName);
        Assert.Equal("Room Controls Research", root.GetString("nameField"));
        Assert.Equal(1280, root.GetClassRecord("screenSizeField")!.GetInt32("width"));
    }
#endif
}
