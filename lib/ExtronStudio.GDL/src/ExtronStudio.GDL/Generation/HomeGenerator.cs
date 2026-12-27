using System.Globalization;
using ExtronStudio.Gdl.Container;
using ExtronStudio.Gdl.Nrbf;

namespace ExtronStudio.Gdl.Generation;

/// <summary>
/// Creates a project on TLP Pro 1025M from a <see cref="ProjectSpec"/>, without donors, templates or Extron
/// assemblies. Port of tools/gdl_lab/synthetic.py: for the Home layout (shape, label, button, slider) it writes the
/// same ProjectGCP bytes, so the GUI Designer results of E-005…E-012 apply.
/// Scope: profile tlp-pro-1025m, one or more pages (06-011) of shapes, labels, buttons and sliders in any number and
/// order (05-001). The list order is the z order, back to front, as GUI Designer numbers it (E-008). A
/// <see cref="HomeSpec"/> is a project of one page.
/// </summary>
public sealed class HomeGenerator
{
    /// <summary>KnownColor values used by GUI Designer (System.Drawing.KnownColor).</summary>
    public const int Transparent = 27, Black = 35, White = 164;

    /// <summary>
    /// Project id (<c>PBProject.idField</c>) of the prototype file checked in GUI Designer (E-003, E-012).
    /// Pass it explicitly to reproduce that file. New projects get their own id, as GUI Designer gives one on
    /// Save As: it names the build folder (<c>Temp\Project&lt;id&gt;</c>) after it, and a second open project with
    /// the same id silently gets another id in memory (E-015). Any string opens; empty or null breaks drawing (E-016).
    /// </summary>
    public static readonly Guid PrototypeProjectId = new("60d08119-984b-4bf7-b137-ef7b1497f261");

    /// <summary>Creation and revision date kept from the prototype: 2025-12-16 00:00, DateTimeKind.Unspecified (E-012).</summary>
    public const long CreationTicks = 639014400000000000;

    readonly GraphBuilder g;
    readonly Guid projectId;
    readonly GdlFont? font;
    readonly GdlDefaults defaults;

    HomeGenerator(Guid projectId, GdlSchema? schema, GdlFont? font, GdlDefaults defaults)
    {
        this.defaults = defaults;
        if (projectId == Guid.Empty) throw new ArgumentException("project id must not be empty", nameof(projectId));
        this.projectId = projectId;
        this.font = font;
        g = new GraphBuilder(schema);
    }

    /// <summary>The NRBF graph of the project.</summary>
    /// <param name="spec">The pages and their layout.</param>
    /// <param name="projectId">Value of <c>idField</c>; null creates a new random id, so every call gives a distinct project.</param>
    /// <param name="schema">Type schema; the embedded GUI Designer 1.28.0.7 schema when null.</param>
    /// <param name="font">
    /// The project font, embedded and used by every control, button state and <c>projectFont</c> (phase 4, gate).
    /// When null the project only names Arial, as the prototype did (E-012), and GUI Designer adds its own Arial
    /// resource on Save; Studio passes a free font instead.
    /// </param>
    /// <param name="defaults">Values of members the layout does not set; <see cref="GdlDefaults.Prototype"/> keeps the prototype bytes.</param>
    public static NrbfDocument CreateDocument(ProjectSpec spec, Guid? projectId = null, GdlSchema? schema = null, GdlFont? font = null,
        GdlDefaults defaults = GdlDefaults.Prototype) =>
        new HomeGenerator(projectId ?? Guid.NewGuid(), schema, font, defaults).Project(spec);

    /// <summary>The ProjectGCP payload. Deterministic for a given <paramref name="projectId"/>.</summary>
    public static byte[] CreatePayload(ProjectSpec spec, Guid? projectId = null, GdlSchema? schema = null, GdlFont? font = null,
        GdlDefaults defaults = GdlDefaults.Prototype)
    {
        var payload = NrbfWriter.Write(CreateDocument(spec, projectId, schema, font, defaults));
        NrbfReader.Read(payload); // the result must read back under the same checks as foreign files
        return payload;
    }

    /// <summary>A complete .gdl file (one KP entry ProjectGCP, as GUI Designer writes an unbuilt project).</summary>
    public static byte[] CreateFile(ProjectSpec spec, Guid? projectId = null, GdlSchema? schema = null, GdlFont? font = null,
        GdlDefaults defaults = GdlDefaults.Prototype) =>
        KpArchive.CreateProject(CreatePayload(spec, projectId, schema, font, defaults)).ToBytes();

    NrbfReference Color(object? color)
    {
        int known = color is int k ? k : 0;
        long value = 0;
        if (known == 0 && color is string { Length: > 0 } hex)
        {
            if (hex.Length != 7 || hex[0] != '#' || !int.TryParse(hex.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
                throw new FormatException($"color must be #RRGGBB: {hex}");
            value = 0xFF000000L | (uint)rgb;
        }
        return g.Obj("PBColor",
            ("valueField", g.Inline("Color", ("value", value), ("knownColor", known), ("state", known != 0 ? 1 : 2))),
            ("paletteIndexField", -1), ("projectIDField", ""));
    }

    NrbfReference Resource(string kind, string name = "") => g.Obj("PBResourceReference" + kind,
        ("PBResourceReference+resourceTypeField", kind switch { "Font" => 7, "Border" => 6, "Image" => 2, _ => throw new ArgumentException(kind) }),
        ("PBResourceReference+resourceNameField", name), ("PBObject+typeField", 21));

    NrbfReference Font(double size)
    {
        var style = g.Obj("PBFontStyle");
        string family = font?.Family ?? "Arial";
        var reference = Resource("Font", GdlResources.FontResourceName(family)); // E-011: named as GUI Designer writes it
        return g.Obj("PBFont", ("PBObject+typeField", 22), ("nameField", family), ("pointSizeField", size),
            ("styleField", style), ("fontResourceReferenceField", reference));
    }

    NrbfReference KeyColor() => g.Obj("PBKeyColor", ("colorField", Color(Transparent))); // E-011

    /// <summary>
    /// Text and fill members shared by states and controls, created in the prototype's order. For the page of
    /// <see cref="GdlDefaults.Designer"/> (<c>designerPage</c>): transparent border colour, no button key colour.
    /// </summary>
    List<(string Member, object? Value)> Style(string text, object? fg, object? bg, double size, int alignment, string border = "",
        object? fill = null, bool designerPage = false)
    {
        var font = Font(size);
        var textColor = Color(fg);
        var background = Color(bg);
        var borderRef = Resource("Border", border);
        var borderColor = Color(designerPage ? Transparent : null);
        var borderFill = Color(fill ?? "");
        var backgroundKey = KeyColor();
        NrbfReference? buttonKey = designerPage ? null : KeyColor();
        return
        [
            ("textField", text), ("fontField", font), ("textAlignmentField", alignment), ("textColorField", textColor),
            ("backgroundFillColorField", background), ("borderField", borderRef), ("borderColorField", borderColor),
            ("borderFillColorField", borderFill), ("backgroundImageAlignmentField", 3), ("buttonImageAlignmentField", 3),
            ("backgroundImageLayoutField", 3), ("backgroundImageKeyColorField", backgroundKey), ("buttonImageKeyColorField", buttonKey),
        ];
    }

    sealed record ControlInput(string Kind, string Key, string Name, int ObjectId, int? ControlId, int[] Rect, int? Z,
        string? Text = null, string? TextColor = null, string? Background = null, string? FillColor = null,
        double? FontSize = null, IReadOnlyDictionary<string, StateSpec>? States = null, double? Min = null, double? Max = null,
        NativeSpec? Native = null);

    NrbfReference Control(ControlInput x, List<NrbfRecord> resources, List<NrbfRecord>? children = null)
    {
        var (className, type, defaultZ) = x.Kind switch
        {
            "shape" => ("PBShape", 13, 0),
            "label" => ("PBLabel", 11, 8),
            "button" => ("PBButton", 7, 10),
            "slider" => ("PBSlider", 27, 9),
            "page" => ("PBPage", 4, -1),
            _ => throw new ArgumentException($"unsupported control kind {x.Kind}"),
        };
        if (x.Rect.Length != 4) throw new ArgumentException($"{x.Name}: rect must have 4 numbers");
        var v = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["PBObject+typeField"] = type,
            ["PBControlBase+nameField"] = x.Name,
            ["PBControlBase+idField"] = x.ObjectId,
            ["PBControlBase+commentsField"] = "exui-key=" + x.Key,
            ["PBControlBase+mCreationFlags"] = children is not null ? 2097154 : 2,
            ["PBControl+<TLPImageID>k__BackingField"] = -1,
            ["PBControl+dynamicTextField"] = true,
            ["PBControl+zOrderField"] = x.Z ?? defaultZ, // E-008: index in the page list, as GUI Designer writes
        };
        // GUI Designer keeps the geometry in four inherited copies and writes all of them (E-009).
        foreach (var prefix in new[] { "", "PBControl+", "PBControlBase+", "PBDrawObject+" })
        {
            v[prefix + "leftField"] = x.Rect[0];
            v[prefix + "topField"] = x.Rect[1];
            v[prefix + "widthField"] = x.Rect[2];
            v[prefix + "heightField"] = x.Rect[3];
            if (prefix != "PBDrawObject+") v[prefix + "userIdField"] = x.ControlId ?? 0;
        }
        var states = new List<NrbfRecord>();
        double size = x.FontSize ?? 14.25;
        var native = x.Native ?? new NativeSpec();
        if (x.Kind == "button")
        {
            var keys = new[] { "normal", "feedback", "pressed" };
            for (int i = 0; i < keys.Length; i++)
            {
                if (x.States is null || !x.States.TryGetValue(keys[i], out var s))
                    throw new ArgumentException($"{x.Name}: state {keys[i]} is missing");
                var stateValues = new List<(string, object?)>
                {
                    ("PBObject+typeField", 19), ("<TLPImageID>k__BackingField", -1), ("<TLPPressFeedbackStateID>k__BackingField", -1),
                    ("nameField", s.Name), ("idField", i), ("indexField", i),
                };
                stateValues.AddRange(Style(s.Text, s.TextColor, Transparent, size, 3, fill: s.Fill));
                states.Add(g.Obj("PBState", [.. stateValues]));
            }
            v["<TLPPressFeedbackStateID>k__BackingField"] = 2;
        }
        else
        {
            string border = "";
            if (x.Kind is "shape" or "slider")
            {
                border = "exui-border-" + x.Key;
                var data = g.Obj("PBBorderInfo", ("typeField", 1),
                    ("cornerRadiusField", native.Radius ?? throw new ArgumentException($"{x.Name}: native.radius is missing")),
                    ("lightAngleField", 362), ("lightBrightnessField", 1.75));
                resources.Add(g.Obj("PBBorderResource", ("PBResource+nameField", border), ("PBResource+languageField", "en-US"),
                    ("PBResource+dataField", data), ("PBResource+typeField", 6), ("PBResource+sizeField", 474)));
            }
            object? fg = x.TextColor ?? (object)(x.Kind == "slider" ? White : Black);
            object? bg = (object?)x.Background ?? x.Kind switch { "label" => Transparent, "page" => White, _ => (object)"" }; // a new page is white (E-029)
            object? fill = native.TrackColor ?? x.FillColor ?? (object)Transparent;
            var style = Style(x.Text ?? "", fg, bg, size, x.Kind == "label" ? 4 : 3, border, fill,
                designerPage: x.Kind == "page" && defaults == GdlDefaults.Designer);
            if (x.Kind == "label")
            {
                int at = style.FindIndex(p => p.Member == "borderColorField");
                style[at] = ("borderColorField", Color(Transparent));
            }
            if (x.Kind == "shape") v["PBControl+dynamicTextField"] = false;
            foreach (var (member, value) in style) v["PBControl+" + member] = value;
        }
        if (x.Kind == "slider")
        {
            v["minValueField"] = x.Min ?? 0;
            v["maxValueField"] = x.Max ?? throw new ArgumentException($"{x.Name}: max is missing");
            v["sliderTrackWidth"] = native.TrackWidth ?? 0;
            v["sliderFillColorField"] = Color(x.FillColor ?? throw new ArgumentException($"{x.Name}: fillColor is missing"));
            v["sliderThumbWidth"] = native.ThumbWidth ?? 0;
            v["sliderThumbColorField"] = Color(native.ThumbColor ?? throw new ArgumentException($"{x.Name}: native.thumbColor is missing"));
            v["sliderThumbHeight"] = native.ThumbHeight ?? 0;
            v["sliderThumbImageField"] = Resource("Image", "Slider Thumb"); // E-007: thumb is drawn only with this name
            v["<SliderThumbRectFactor>k__BackingField"] = 1.0;
            foreach (var field in new[] { "TLPMinValueImageID", "TLPMaxValueImageID", "SliderIndicatorImageID" })
                v["<" + field + ">k__BackingField"] = -1;
        }
        if (children is not null)
        {
            v["controlsField"] = g.Items("PBControl", children);
            v["PBControl+isSizeLockedField"] = true;
            if (defaults == GdlDefaults.Designer) DesignerPage(v);
        }
        v["PBControlBase+statesField"] = g.Obj("PBStates", ("mItems", g.Items("PBState", states)));
        return g.Obj(className, v);
    }

    /// <summary>
    /// The page members a new page of GUI Designer 1.28.0.7 has where the prototype differs (E-029, checked in E-030).
    /// Layout values (name, ids, background, font) stay as the spec gives them.
    /// </summary>
    void DesignerPage(Dictionary<string, object?> v)
    {
        v["PBControlBase+mCreationFlags"] = 1666; // prototype 2097154, as in the exporter samples
        v["PBControlBase+mTemplateApplicationIDsField"] = g.UInt64s(); // prototype null
        v["PBControl+backgroundImageField"] = Resource("Image"); // prototype null
        v["PBControl+buttonImageLayoutField"] = 3; // prototype 0
        // Set in Style: borderColorField transparent (prototype Color(0)), buttonImageKeyColorField null
        // (prototype a transparent PBKeyColor).
    }

    /// <summary>Control kinds the generator writes; any number and order on a page (05-001).</summary>
    public static readonly IReadOnlyList<string> Kinds = ["shape", "label", "button", "slider"];

    /// <summary>
    /// The scope checks: profile, at least one control, a known start page, known kinds, and keys and ids that stay
    /// unique in the file. GUI Designer itself numbers the controls of each page from 0; unique ones are valid too.
    /// The key names the border resource of a shape or slider (unique per type, RESOURCE_SYSTEM) and the comment
    /// GUI Designer keeps; Object IDs include the pages', Control IDs only those given.
    /// </summary>
    static void Scope(ProjectSpec doc)
    {
        if (doc.Profile != "tlp-pro-1025m")
            throw new NotSupportedException($"only tlp-pro-1025m is supported, not {doc.Profile}");
        var layers = doc.Pages.SelectMany(p => p.Layers).ToList();
        if (layers.Count == 0) throw new NotSupportedException("the project needs at least one control");
        if (doc.Pages.All(p => p.Page.Key != doc.StartPage)) throw new ArgumentException($"start page {doc.StartPage} is not a page");
        if (layers.FirstOrDefault(l => !Kinds.Contains(l.Kind)) is { } other)
            throw new NotSupportedException($"{other.Name}: unsupported control kind {other.Kind}; supported: {string.Join(", ", Kinds)}");
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var objects = new HashSet<int>();
        var controls = new HashSet<int>();
        foreach (var p in doc.Pages.Select(p => p.Page))
        {
            if (!keys.Add(p.Key)) throw new ArgumentException($"{p.Name}: key {p.Key} is used twice");
            if (!objects.Add(p.ObjectId)) throw new ArgumentException($"{p.Name}: Object ID {p.ObjectId} is used twice");
        }
        foreach (var l in layers)
        {
            if (!keys.Add(l.Key)) throw new ArgumentException($"{l.Name}: key {l.Key} is used twice");
            if (!objects.Add(l.ObjectId)) throw new ArgumentException($"{l.Name}: Object ID {l.ObjectId} is used twice");
            if (l.ControlId is int id && id != 0 && !controls.Add(id)) throw new ArgumentException($"{l.Name}: Control ID {id} is used twice");
        }
    }

    NrbfReference Page(ScreenSpec screen, List<NrbfRecord> resources)
    {
        var children = new List<NrbfRecord>();
        for (int i = 0; i < screen.Layers.Count; i++)
        {
            var l = screen.Layers[i];
            children.Add(Control(new ControlInput(l.Kind, l.Key, l.Name, l.ObjectId, l.ControlId, l.Rect, i, l.Text, l.TextColor,
                l.Background, l.FillColor, l.Font?.Size, l.States, l.Min, l.Max, l.Native), resources));
        }
        var page = screen.Page;
        return Control(new ControlInput("page", page.Key, page.Name, page.ObjectId, page.ObjectId, [0, 0, 1280, 800], null,
            Background: page.Background), resources, children);
    }

    NrbfDocument Project(ProjectSpec doc)
    {
        Scope(doc);
        var resources = new List<NrbfRecord>();
        var screens = doc.Pages.Select(screen => (NrbfRecord)Page(screen, resources)).ToList();
        var resolution = g.Obj("Resolution", ("resolutionX", 1280), ("resolutionY", 800), ("dpi", 149));
        var platform = g.Obj("PBTLP1025MPlatform",
            ("PBTouchPanelPlatformPro+supportedResolutions", g.Items("Resolution", [resolution])),
            ("PBPlatformPro+typeField", 30), ("PBPlatformPro+horizontalResolutionField", 1280),
            ("PBPlatformPro+verticalResolutionField", 800), ("PBPlatformPro+partNumberField", "60-1566-02"));
        const ulong none = ulong.MaxValue;
        var defaultLevel = g.Obj("PBObjectReference", ("projectIDField", ""), ("pageIDField", none), ("objectIDField", none),
            ("popupPageIDField", none), ("objectTypeField", 9));
        if (font is not null) resources.Add(GdlResources.FontResource(g, font));
        var resourceSet = g.Obj("PBResourceSet", ("languageField", "en-US"), ("resourcesField", g.Items("PBResource", resources)));
        var palette = g.Obj("PBPalette", ("itemsField", g.Items("PBPaletteEntry")), ("versionField", "0.0.0"));
        var projectFont = Font(12);
        var contacts = g.Items("PBContact");
        var popupGroups = g.Items("PBControlGroup");
        var screenSize = g.Inline("Size", ("width", 1280), ("height", 800));
        var pages = g.Items("PBPage", screens);
        var popups = g.Items("PBPopupPage");
        g.Obj(GraphBuilder.ProjectKey,
            ("PBObject+typeField", 26), ("nameField", doc.Name), ("versionInfoField", "0.0.1"),
            ("creationDateField", CreationTicks), ("revisionDateField", CreationTicks),
            ("applicationBuildVersionInfoField", "1.28.0.7"), ("languageField", "en-US"),
            ("defaultPageField", doc.Pages.First(p => p.Page.Key == doc.StartPage).Page.ObjectId),
            ("idField", projectId.ToString("D")), ("isVersionFormattedField", true), ("applicationCategoryField", "All-inclusive"),
            ("buildStatusField", 1), ("defaultLevelField", defaultLevel), ("resourceSetField", resourceSet),
            ("paletteField", palette), ("projectFont", projectFont), ("contactsField", contacts),
            ("popupPageGroupsField", popupGroups), ("platformField", platform), ("platformTypeField", 30),
            ("screenSizeField", screenSize), ("pagesField", pages), ("popupPagesField", popups));
        return g.Build();
    }
}
