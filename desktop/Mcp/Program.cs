using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
using Extron.Studio.Core.Agent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Server;

// Extron GUI Studio over MCP (04-004, docs/research/agents): an agent reads and edits .sgdl and .studio.json projects inside
// one folder, with the same core commands as the editor. stdio only: no network port is opened.
// Usage: Extron.Studio.Mcp.exe [--root <project folder>]; the folder defaults to the current one.
string root = Directory.GetCurrentDirectory();
for (int i = 0; i < args.Length; i++)
    if (args[i] == "--root" && i + 1 < args.Length) root = args[++i];
if (!Directory.Exists(root))
{
    Console.Error.WriteLine($"Project folder '{root}' does not exist.");
    return 2;
}

var builder = Host.CreateApplicationBuilder(args);
// stdout carries the protocol, so every log line goes to stderr.
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton(new AgentWorkspace(root));
builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new() { Name = "extron-gui-studio", Title = "Extron GUI Studio", Version = "0.1.0" };
        options.ServerInstructions = StudioTools.Instructions;
    })
    .WithStdioServerTransport()
    .WithTools([typeof(StudioTools)]);
await builder.Build().RunAsync();
return 0;

[McpServerToolType]
public static class StudioTools
{
    private static readonly Lock Gate = new();

    public static string Instructions
    {
        get
        {
            var text = new StringBuilder("""
                Extron GUI Studio projects for Extron TouchLink panels. Work in this order:
                1. studio_overview: read the project, its revision, screens, layers (keys, rects, IDs) and links.
                2. studio_edit with dryRun=true: check what a batch of operations would change.
                3. studio_edit with dryRun=false and the same revision: the batch is saved as one undo step.
                4. On a conflict, read studio_overview again: the editor or someone else saved the project.
                Keys address everything; Object and Control IDs are given by Studio, never set them.
                Operations (fields as in studio_commands):
                """);
            foreach (var op in StudioCommands.Operations) text.Append($"\n- {op.Name}: {op.Summary}");
            text.Append("\nIn a batch, \"$N\" in a field or a list means what operation N returned: its key or keys.");
            return text.ToString();
        }
    }

    [McpServerTool(Name = "studio_commands", Title = "Studio edit operations", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the operations studio_edit accepts, each with a JSON Schema of its fields, and the panel profiles.")]
    public static string Commands() => Run(() => new JsonObject
    {
        ["operations"] = new JsonArray(StudioCommands.Operations.Select(op => (JsonNode?)new JsonObject
        {
            ["op"] = op.Name, ["summary"] = op.Summary, ["destructive"] = op.Effect == CommandEffect.Delete,
            ["fields"] = op.Parameters.DeepClone()
        }).ToArray()),
        ["profiles"] = new JsonArray(StudioDocument.Profiles.Select(p => (JsonNode?)new JsonObject
        {
            ["profile"] = p.Key, ["width"] = p.Value.Width, ["height"] = p.Value.Height
        }).ToArray())
    });

    [McpServerTool(Name = "studio_overview", Title = "Read a Studio project", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads a project: revision, panel size, screens with their layers (key, kind, name, rect [x, y, width, height], Object and Control ID), links and issues.")]
    public static string Overview(AgentWorkspace workspace,
        [Description("Project path inside the project folder, e.g. room.sgdl or room.studio.json.")] string project) =>
        Run(() => workspace.Overview(project));

    [McpServerTool(Name = "studio_layer", Title = "Read one layer", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads all fields of one layer: states, colours, text.")]
    public static string Layer(AgentWorkspace workspace,
        [Description("Project path inside the project folder.")] string project,
        [Description("The layer's key.")] string key) =>
        Run(() => workspace.Layer(project, key));

    [McpServerTool(Name = "studio_create", Title = "Create a Studio project", Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates a new empty project: one start page, Offline Page off. Never overwrites a file.")]
    public static string Create(AgentWorkspace workspace,
        [Description("New project path inside the project folder, e.g. rooms/board.sgdl.")] string project,
        [Description("Panel profile from studio_commands, e.g. tlp-pro-1025m.")] string profile,
        [Description("Project name.")] string name) =>
        Run(() => workspace.Create(project, profile, name));

    [McpServerTool(Name = "studio_edit", Title = "Edit a Studio project", Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Applies a batch of operations in order, all or none, as one undo step, and saves. revision must be the one " +
        "studio_overview returned; dryRun=true only reports the changes. Deleting a layer or a link is destructive.")]
    public static string Edit(AgentWorkspace workspace,
        [Description("Project path inside the project folder.")] string project,
        [Description("The revision read last.")] string revision,
        [Description("Operations, e.g. [{\"op\":\"placeLayer\",\"layer\":\"mute\",\"x\":100,\"y\":200}]. See studio_commands.")] JsonElement operations,
        [Description("true: report what would change and save nothing.")] bool dryRun = false) =>
        Run(() => workspace.Edit(project, revision,
            JsonNode.Parse(operations.GetRawText()) as JsonArray ?? throw new InvalidOperationException("operations must be an array."), dryRun));

    [McpServerTool(Name = "studio_undo", Title = "Undo the last batch", Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Undoes this server's last batch on the project and saves. History starts again when the project is changed outside.")]
    public static string Undo(AgentWorkspace workspace, [Description("Project path inside the project folder.")] string project) =>
        Run(() => workspace.Undo(project));

    [McpServerTool(Name = "studio_redo", Title = "Redo a batch", Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Redoes the batch undone last and saves.")]
    public static string Redo(AgentWorkspace workspace, [Description("Project path inside the project folder.")] string project) =>
        Run(() => workspace.Redo(project));

    // One call at a time; a rule the project or a request breaks comes back to the agent as a tool error with its text.
    private static string Run(Func<JsonObject> call)
    {
        lock (Gate)
        {
            try
            {
                return call().ToJsonString();
            }
            catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or IOException or UnauthorizedAccessException)
            {
                throw new McpException(ex.Message);
            }
        }
    }
}
