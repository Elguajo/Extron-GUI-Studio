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
        var payload = HomeGenerator.CreatePayload(Home());
        Assert.Equal(37273, payload.Length);
        Assert.Equal(HomeFinalPayloadSha, Convert.ToHexString(SHA256.HashData(payload)));
    }

    [Fact]
    public void GenerationIsDeterministic() =>
        Assert.Equal(HomeGenerator.CreateFile(Home()), HomeGenerator.CreateFile(Home()));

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

    [Fact]
    public void OnlyTheHomeLayoutIsAccepted()
    {
        var home = Home();
        Assert.Throws<NotSupportedException>(() => HomeGenerator.CreatePayload(home with { Profile = "tlp-pro-300m" }));
        Assert.Throws<NotSupportedException>(() => HomeGenerator.CreatePayload(home with { Layers = home.Layers.Reverse().ToList() }));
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
