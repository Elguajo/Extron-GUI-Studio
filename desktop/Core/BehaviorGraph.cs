using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Extron.Studio.Core;

public enum ControlEvent { Press, Release }
public enum StudioAction { Navigate, ShowPopup, HidePopup }

// One link per arrow. Matching actions run in document order.
public sealed record VisualLink(string Key, string Source, ControlEvent Event, StudioAction Action, string Target);
public sealed record LinkIssue(string LinkKey, string Field, string MissingOrInvalidKey);

public sealed class BehaviorGraph
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    // The screens of the buttons that have links
    private readonly Dictionary<string, string> buttonOwners = new(StringComparer.Ordinal);
    private readonly HashSet<string> pages = new(StringComparer.Ordinal);
    private readonly HashSet<string> popups = new(StringComparer.Ordinal);
    public string StartPage { get; }
    public IReadOnlyList<VisualLink> Links { get; }
    public IReadOnlyList<LinkIssue> Issues { get; }

    public VisualLink? FindEquivalentLink(string source, ControlEvent trigger, StudioAction action, string target, string? exceptKey = null) =>
        Links.FirstOrDefault(l => l.Key != exceptKey && l.Source == source && l.Event == trigger && l.Action == action && l.Target == target);

    internal static JsonArray Encode(IEnumerable<VisualLink> links) =>
        JsonSerializer.SerializeToNode(links, Options)!.AsArray();

    // layers: of each screen, pages, popups and the Offline Page, when data holds none itself (StudioDocument.Parts)
    internal BehaviorGraph(JsonObject data, IReadOnlyList<IReadOnlyList<JsonObject>>? layers = null)
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);  // of every button
        int number = 0;
        var keys = new HashSet<string>(StringComparer.Ordinal);
        string Register(JsonNode? node)
        {
            string? key = node?["key"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(key) || !keys.Add(key))
                throw new InvalidDataException($"Missing or duplicate object key '{key}'.");
            return key;
        }

        void Own(string owner, JsonArray list)
        {
            foreach (var layer in layers is null ? list : layers[number++].AsEnumerable<JsonNode?>())
            {
                string id = Register(layer);
                if (ControlCatalog.RunsLinks(layer!["kind"]?.GetValue<string>())) owners.Add(id, owner);
            }
        }

        void Index(string collection, HashSet<string> destinations)
        {
            if (data[collection] is not JsonArray screens)
                throw new InvalidDataException($"Expected {collection} array.");
            foreach (var screen in screens)
            {
                if (screen is not JsonObject { Count: 2 } || screen["layers"] is not JsonArray list)
                    throw new InvalidDataException($"Expected page and layers in {collection}.");
                string owner = Register(screen["page"]);
                destinations.Add(owner);
                Own(owner, list);
            }
        }

        Index("pages", pages);
        Index("popups", popups);
        // The Offline Page owns its keys and buttons, but no link can navigate to it or show it.
        if (data["offline"] is JsonObject offline)
        {
            Own(Register(offline["page"]), offline["layers"]!.AsArray());
        }
        StartPage = data["startPage"]?.GetValue<string>() ?? "";
        if (!pages.Contains(StartPage)) throw new InvalidDataException($"Unknown start page '{StartPage}'.");
        if (data["links"] is not JsonArray array) throw new InvalidDataException("Expected links array.");
        // Reject combined enum names rather than silently interpreting them as another action.
        foreach (var item in array)
        {
            if (item is not JsonObject ||
                item["event"]?.GetValue<string>() is not ("press" or "release") ||
                item["action"]?.GetValue<string>() is not ("navigate" or "showPopup" or "hidePopup"))
                throw new InvalidDataException("Unknown link event or action.");
        }
        var links = array.Deserialize<VisualLink[]>(Options)!;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var issues = new List<LinkIssue>();
        foreach (var link in links)
        {
            if (link is null || string.IsNullOrWhiteSpace(link.Key) || !ids.Add(link.Key) ||
                string.IsNullOrWhiteSpace(link.Source) || string.IsNullOrWhiteSpace(link.Target))
                throw new InvalidDataException("Each link needs a unique key, source and target.");
            if (owners.TryGetValue(link.Source, out var owner)) buttonOwners[link.Source] = owner;
            else issues.Add(new(link.Key, "source", link.Source));
            var targets = link.Action == StudioAction.Navigate ? pages : popups;
            if (!targets.Contains(link.Target)) issues.Add(new(link.Key, "target", link.Target));
        }
        Links = Array.AsReadOnly(links);
        Issues = issues.AsReadOnly();
    }

    // page: where the run starts (the page shown in the editor); by default the start page.
    public PreviewSession StartPreview(string? page = null)
    {
        if (Issues.Count > 0) throw new InvalidOperationException($"Repair link '{Issues[0].LinkKey}' before preview.");
        if (page is not null && !pages.Contains(page)) throw new InvalidOperationException($"'{page}' is not a page.");
        return new PreviewSession(this, page ?? StartPage);
    }

    public sealed class PreviewSession
    {
        private readonly BehaviorGraph graph;
        public string Page { get; private set; }
        public string? Popup { get; private set; }

        internal PreviewSession(BehaviorGraph graph, string page)
        {
            this.graph = graph;
            Page = page;
        }

        public bool Dispatch(string source, ControlEvent trigger)
        {
            if (!graph.buttonOwners.TryGetValue(source, out var owner) || owner != (Popup ?? Page))
                return false;
            bool handled = false;
            foreach (var link in graph.Links)
            {
                if (link.Source != source || link.Event != trigger) continue;
                handled = true;
                switch (link.Action)
                {
                    case StudioAction.Navigate:
                        Page = link.Target;
                        Popup = null;
                        break;
                    case StudioAction.ShowPopup:
                        Popup = link.Target;
                        break;
                    case StudioAction.HidePopup:
                        if (Popup == link.Target) Popup = null;
                        break;
                }
            }
            return handled;
        }
    }
}
