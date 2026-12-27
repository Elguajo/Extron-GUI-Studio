using System.ComponentModel;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Editor;
using Editor.Core.Model;
using Editor.Core.Agent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using ModelContextProtocol.Server;

// The editor over MCP (04-004, docs/research/agents): an agent reads and edits the edition's projects inside
// one folder, with the same core commands as the editor. stdio only: no network port is opened.
// Usage: Editor.Mcp.exe [--root <project folder>]; the folder defaults to the current one.
string root = Directory.GetCurrentDirectory();
for (int i = 0; i < args.Length; i++)
    if (args[i] == "--root" && i + 1 < args.Length) root = args[++i];
if (!Directory.Exists(root))
{
    Console.Error.WriteLine($"Project folder '{root}' does not exist.");
    return 2;
}

var product = Product.Of(typeof(EditorTools).Assembly);
ProjectSetup.Current = product.Setup;
ProjectFile.EarlierFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Editor.Mcp", "Before jilo-4");

var builder = Host.CreateApplicationBuilder(args);
// stdout carries the protocol, so every log line goes to stderr.
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
builder.Services.AddSingleton(new AgentWorkspace(root));
builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new() { Name = product.DataFolder.Replace(' ', '-').ToLowerInvariant(), Title = product.Name, Version = "0.1.0" };
        options.ServerInstructions = EditorTools.Instructions(product);
    })
    .WithStdioServerTransport()
    .WithTools([typeof(EditorTools)]);
await builder.Build().RunAsync();
return 0;

[McpServerToolType]
public static class EditorTools
{
    private static readonly Lock Gate = new();

    public static string Instructions(Product product)
    {
        var text = new StringBuilder($"""
            {product.Name} projects. Work in this order:
            1. editor_overview: read the project, its revision, screens, layers (keys, rects) and links.
            2. editor_edit with dryRun=true: check what a batch of operations would change.
            3. editor_edit with dryRun=false and the same revision: the batch is saved as one undo step.
            4. On a conflict, read editor_overview again: the editor or someone else saved the project.
            A new project ends in {product.Extension}, for example room{product.Extension}. Earlier .studio.json files open too.
            Keys address everything. "integrations" holds what a device maker's format needs: leave it as it is.
            Operations (fields as in editor_commands):
            """);
        foreach (var op in EditorCommands.Operations) text.Append($"\n- {op.Name}: {op.Summary}");
        text.Append("\nIn a batch, \"$N\" in a field or a list means what operation N returned: its key or keys.");
        return text.ToString();
    }

    [McpServerTool(Name = "editor_commands", Title = "Edit operations", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the operations editor_edit accepts, each with a JSON Schema of its fields, and the canvas presets.")]
    public static string Commands() => Run(() => new JsonObject
    {
        ["operations"] = new JsonArray(EditorCommands.Operations.Select(op => (JsonNode?)new JsonObject
        {
            ["op"] = op.Name, ["summary"] = op.Summary, ["destructive"] = op.Effect == CommandEffect.Delete,
            ["fields"] = op.Parameters.DeepClone()
        }).ToArray()),
        ["profiles"] = new JsonArray(Document.Presets.Select(p => (JsonNode?)new JsonObject
        {
            ["profile"] = p.Key, ["width"] = p.Value.Width, ["height"] = p.Value.Height
        }).ToArray())
    });

    [McpServerTool(Name = "editor_overview", Title = "Read a project", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads a project: revision, canvas size, screens with their layers (key, kind, name, rect [x, y, width, height]), links and issues.")]
    public static string Overview(AgentWorkspace workspace,
        [Description("Project path inside the project folder.")] string project) =>
        Run(() => workspace.Overview(project));

    [McpServerTool(Name = "editor_layer", Title = "Read one layer", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads all fields of one layer: states, colours, text.")]
    public static string Layer(AgentWorkspace workspace,
        [Description("Project path inside the project folder.")] string project,
        [Description("The layer's key.")] string key) =>
        Run(() => workspace.Layer(project, key));

    [McpServerTool(Name = "editor_create", Title = "Create a project", Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates a new empty project: one start page, Offline Page off. Never overwrites a file.")]
    public static string Create(AgentWorkspace workspace,
        [Description("New project path inside the project folder, with the ending the server's instructions name.")] string project,
        [Description("Canvas preset from editor_commands.")] string profile,
        [Description("Project name.")] string name) =>
        Run(() => workspace.Create(project, profile, name));

    [McpServerTool(Name = "editor_edit", Title = "Edit a project", Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Applies a batch of operations in order, all or none, as one undo step, and saves. revision must be the one " +
        "editor_overview returned; dryRun=true only reports the changes. Deleting a layer or a link is destructive.")]
    public static string Edit(AgentWorkspace workspace,
        [Description("Project path inside the project folder.")] string project,
        [Description("The revision read last.")] string revision,
        [Description("Operations, e.g. [{\"op\":\"placeLayer\",\"layer\":\"mute\",\"x\":100,\"y\":200}]. See editor_commands.")] JsonElement operations,
        [Description("true: report what would change and save nothing.")] bool dryRun = false) =>
        Run(() => workspace.Edit(project, revision,
            JsonNode.Parse(operations.GetRawText()) as JsonArray ?? throw new InvalidOperationException("operations must be an array."), dryRun));

    [McpServerTool(Name = "editor_undo", Title = "Undo the last batch", Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("Undoes this server's last batch on the project and saves. History starts again when the project is changed outside.")]
    public static string Undo(AgentWorkspace workspace, [Description("Project path inside the project folder.")] string project) =>
        Run(() => workspace.Undo(project));

    [McpServerTool(Name = "editor_redo", Title = "Redo a batch", Destructive = true, Idempotent = false, OpenWorld = false)]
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
