using Editor.Core.Editing;
using Editor.Core.Model;
using System.Text.Json.Nodes;

namespace Editor.Core.Agent;

// The project changed after the agent read it: the agent reads it again and repeats the edit.
public sealed class AgentConflictException(string project, string expected, string current)
    : InvalidOperationException($"'{project}' changed since revision {expected[..Math.Min(12, expected.Length)]}…; " +
        $"it is now at revision {current}. Read the project again and repeat the edit.")
{
    public string Current { get; } = current;
}

// Project files an agent works on without a window (04-004). Each open project is one ProjectFile and its EditHistory,
// like an editor window: a save names the revision it was made from, so the agent and an open editor never overwrite
// each other. Every edit is saved at once, and one batch is one undo step. Paths stay inside the root folder.
public sealed class AgentWorkspace(string root) : IDisposable
{
    private sealed record Open(ProjectFile File, EditHistory History);
    private readonly Dictionary<string, Open> open = new(StringComparer.OrdinalIgnoreCase);

    public string Root { get; } = System.IO.Path.GetFullPath(root);

    public JsonObject Create(string project, string preset, string name)
    {
        string path = Resolve(project);
        if (!ProjectFile.IsNewProject(path)) throw new InvalidOperationException($"A new project is a {ProjectFile.Extension} file, for example room{ProjectFile.Extension}.");
        if (System.IO.File.Exists(path)) throw new InvalidOperationException($"'{project}' already exists.");
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        var file = ProjectFile.Create(path, Document.Create(preset, name));
        Forget(path);
        open[path] = new Open(file, new EditHistory(file.Saved));
        return Answer(project, open[path], new JsonObject { ["created"] = true });
    }

    public JsonObject Overview(string project)
    {
        var p = Sync(project, out bool reloaded);
        var answer = EditorCommands.Overview(p.History.Current);
        answer["project"] = project;
        answer["revision"] = p.File.Revision;
        if (reloaded) answer["reloaded"] = true;
        return answer;
    }

    public JsonObject Layer(string project, string key)
    {
        var p = Sync(project, out _);
        var answer = EditorCommands.Layer(p.History.Current, key);
        answer["revision"] = p.File.Revision;
        return answer;
    }

    // All operations or none, checked against the revision the agent read. A dry run returns what would change.
    public JsonObject Edit(string project, string revision, JsonArray operations, bool dryRun)
    {
        var p = Sync(project, out _);
        if (!string.Equals(revision, p.File.Revision, StringComparison.OrdinalIgnoreCase))
            throw new AgentConflictException(project, revision, p.File.Revision);
        var before = p.History.Current;
        var (after, results) = EditorCommands.ApplyAll(before, operations);
        var changes = EditorCommands.Describe(before, after);
        if (dryRun)
            return new JsonObject
            {
                ["project"] = project, ["dryRun"] = true, ["revision"] = p.File.Revision, ["results"] = results,
                ["changes"] = changes, ["issues"] = EditorCommands.Check(after)
            };
        p.History.Apply(_ => after);
        Save(project, p, () => p.History.Undo());
        return Answer(project, p, new JsonObject { ["results"] = results, ["changes"] = changes });
    }

    public JsonObject Undo(string project) => Step(project, undo: true);

    public JsonObject Redo(string project) => Step(project, undo: false);

    public void Dispose()
    {
        foreach (var p in open.Values) p.File.Dispose();
        open.Clear();
    }

    private JsonObject Step(string project, bool undo)
    {
        var p = Sync(project, out bool reloaded);
        var before = p.History.Current;
        if (!(undo ? p.History.Undo() : p.History.Redo()))
            throw new InvalidOperationException(reloaded
                ? "The project was changed outside this agent, so its undo history starts again."
                : $"Nothing to {(undo ? "undo" : "redo")}.");
        Save(project, p, () => { if (undo) p.History.Redo(); else p.History.Undo(); });
        return Answer(project, p, new JsonObject { ["changes"] = EditorCommands.Describe(before, p.History.Current) });
    }

    private void Save(string project, Open p, Action revert)
    {
        try
        {
            p.File.Save(p.History.Current);
        }
        catch (Exception ex) when (ex is ProjectConflictException or IOException)
        {
            // The agent's version is in its own request; no draft is left for the editor to offer as recovered.
            p.File.DiscardDraft();
            revert();
            if (ex is ProjectConflictException conflict) throw new AgentConflictException(project, p.File.Revision, conflict.Revision);
            throw;
        }
    }

    private JsonObject Answer(string project, Open p, JsonObject answer)
    {
        answer["project"] = project;
        answer["revision"] = p.File.Revision;
        answer["canUndo"] = p.History.CanUndo;
        answer["canRedo"] = p.History.CanRedo;
        answer["issues"] = EditorCommands.Check(p.History.Current);
        return answer;
    }

    // A project saved by the editor or another program since: read again, its history starts anew.
    private Open Sync(string project, out bool reloaded)
    {
        string path = Resolve(project);
        reloaded = false;
        if (open.TryGetValue(path, out var p))
        {
            if (System.IO.File.Exists(path) && p.File.DiskRevision() == p.File.Revision) return p;
            reloaded = true;
        }
        if (!System.IO.File.Exists(path)) throw new InvalidOperationException($"No project '{project}'.");
        Forget(path);
        var file = ProjectFile.Open(path);
        return open[path] = new Open(file, new EditHistory(file.Saved));
    }

    private void Forget(string path)
    {
        if (open.Remove(path, out var old)) old.File.Dispose();
    }

    // Only project files inside the root: an agent cannot reach other folders with .. or an absolute path.
    public string Resolve(string project)
    {
        if (string.IsNullOrWhiteSpace(project)) throw new InvalidOperationException("A project path is needed.");
        string path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Root, project));
        string prefix = Root.EndsWith(System.IO.Path.DirectorySeparatorChar) ? Root : Root + System.IO.Path.DirectorySeparatorChar;
        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"'{project}' is outside the project folder.");
        if (!ProjectFile.IsProject(path))
            throw new InvalidOperationException($"'{project}' is not a project. A project is a {ProjectFile.Extension} file, for example room{ProjectFile.Extension}.");
        return path;
    }
}
