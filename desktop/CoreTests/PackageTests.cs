using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using Editor.Core.Agent;
using Editor.Core.Editing;
using Editor.Core.Model;

// 05-116: a project packed as a ZIP with project.json opens as its plain JSON does. This editor does not write packages yet.
internal static partial class Program
{
    static byte[] Pack(params (string Name, byte[] Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, content) in entries) { using var to = zip.CreateEntry(name).Open(); to.Write(content); }
        return stream.ToArray();
    }

    static void CheckPackages(string root)
    {
        string dir = Directory.CreateDirectory(Path.Combine(root, "packages")).FullName;
        string At(string name) => Path.Combine(dir, name);
        string[] Beside() => [.. Directory.GetFiles(dir).Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)];
        byte[] json = Encoding.UTF8.GetBytes(ComponentInstanceFixture), bytes = Pack(("project.json", json));
        string plain = At("Plain.sgdl"), packed = At("Room.sgdl");
        File.WriteAllBytes(plain, json);
        File.WriteAllBytes(packed, bytes);
        string expected = ProjectFile.Peek(plain).Serialize();

        using (var file = ProjectFile.Open(packed))
        {
            Check(file.Packed && file.Saved.Serialize() == expected && ProjectFile.Peek(packed).Serialize() == expected && !file.IsModified(file.Saved),
                "package: Open and Peek give the same document as the plain project");
            Check(ProjectFile.Open(plain).Use(one => !one.Packed) && new EditorSession(file.Saved).RectOf("open-audio").X == 112.25, "package: a plain project is not one; fractional geometry stays");

            // Nothing writes JSON over it, and the edit is not lost
            var edited = file.Saved.WithStyleFill("primary", "#008855");
            file.Save(file.Saved);
            string? said = null;
            try { file.Save(edited); }
            catch (IOException ex) { said = ex.Message; }
            Check(said?.Contains("Room.sgdl") == true && file.IsModified(edited) && File.ReadAllBytes(packed).SequenceEqual(bytes) && Beside().Count(name => name.EndsWith(".draft")) == 1,
                $"package: a save over it is refused, the edit stays in a draft ({said})");
            Reject(() => file.SaveLater(edited).GetAwaiter().GetResult(), "package: the save in the background is refused too");
            string copy = At("Copy.sgdl");
            using (var saved = file.SaveCopy(edited, copy))
                Check(!saved.Packed && saved.Saved.Serialize() == edited.Serialize() && JsonNode.Parse(File.ReadAllText(copy))!["schema"]!.GetValue<string>() == "jilo/5" &&
                    ProjectFile.Peek(copy).Serialize() == edited.Serialize(), "package: a copy with the edit is a plain jilo/5 project");
            ProjectFile.Copy(packed, At("Bytes.sgdl"));
            Check(File.ReadAllBytes(At("Bytes.sgdl")).SequenceEqual(bytes) && ProjectFile.Peek(At("Bytes.sgdl")).Serialize() == expected, "package: a copy without edits is the same package");
        }
        Check(File.ReadAllBytes(packed).SequenceEqual(bytes) && Beside() is ["Bytes.sgdl", "Copy.sgdl", "Plain.sgdl", "Room.sgdl"], "package: opening leaves the file and its folder as they were");

        // A crash: the draft of a package is offered as any other
        string left = At(".Room.sgdl.abc.draft");
        using (var file = ProjectFile.Open(packed))
        {
            file.KeepDraft(file.Saved.WithName("Hall"));
            File.Copy(Directory.GetFiles(dir, ".Room.sgdl.*.draft").Single(), left);
            file.DiscardDraft();
        }
        using (var file = ProjectFile.Open(packed))
        {
            Check(file.Recovered.Single() is { Stale: false, Document.Name: "Hall" }, "package: a draft left by a crash is offered");
            file.DiscardRecovered();
        }

        // Replaced from outside while a window holds the plain project: a conflict with what the package holds
        string turned = At("Turned.sgdl");
        File.WriteAllBytes(turned, json);
        using (var file = ProjectFile.Open(turned))
        {
            File.WriteAllBytes(turned, bytes);
            ProjectConflictException? conflict = null;
            try { file.Save(file.Saved.WithName("Mine")); }
            catch (ProjectConflictException ex) { conflict = ex; }
            Check(conflict?.Disk.Serialize() == expected && File.ReadAllBytes(turned).SequenceEqual(bytes), "package: one that took the place of the open project is not written over");
            file.DiscardDraft();
        }

        // An agent reads it and tries an edit; writing is refused and leaves nothing behind
        using (var agent = new AgentWorkspace(dir))
        {
            string revision = agent.Overview("Room.sgdl")["revision"]!.GetValue<string>();
            JsonArray Move() => [new JsonObject { ["op"] = "moveLayer", ["layer"] = "open-audio", ["dx"] = 1, ["dy"] = 0 }];
            Check(agent.Edit("Room.sgdl", revision, Move(), dryRun: true)["changes"]!.AsArray().Count == 1, "package: an agent reads it and sees what an edit would do");
            Reject(() => agent.Edit("Room.sgdl", revision, Move(), dryRun: false), "package: an agent's edit is refused");
            Check(agent.Overview("Room.sgdl")["revision"]!.GetValue<string>() == revision && agent.Edit("Room.sgdl", revision, Move(), dryRun: true)["changes"]!.AsArray().Count == 1 &&
                !Beside().Any(name => name.EndsWith(".draft")), "package: after the refusal the agent's project is as it was");
        }

        // What cannot be opened whole is refused with the reason and left alone, by Peek as by Open
        void Refused(string what, byte[] content, string reason, string name = "Bad.sgdl")
        {
            string path = At(name);
            File.WriteAllBytes(path, content);
            foreach (Action read in new Action[] { () => ProjectFile.Open(path).Dispose(), () => ProjectFile.Peek(path) })
            {
                string? said = null;
                try { read(); }
                catch (InvalidDataException ex) { said = ex.Message; }
                Check(said?.Contains(reason) == true, $"package: {what} is refused ({said})");
            }
            Check(File.ReadAllBytes(path).SequenceEqual(content), $"package: {what} is left as it was");
            File.Delete(path);
        }
        byte[] With(Action<JsonNode> change)
        {
            var project = JsonNode.Parse(ComponentInstanceFixture)!;
            change(project);
            return Pack(("project.json", Encoding.UTF8.GetBytes(project.ToJsonString())));
        }
        Refused("a cut file", bytes[..(bytes.Length / 2)], "damaged");
        Refused("a ZIP without a project", Pack(("readme.txt", json)), "unexpected entry");
        Refused("an empty ZIP", Pack(), "project.json is missing");
        Refused("a path out of the package", Pack(("project.json", json), ("../project.json", json)), "unexpected entry");
        Refused("a packed picture", Pack(("project.json", json), ("assets/home.png", json)), "pictures");
        Refused("a picture that is named but not there", With(p => p["library"]!["assets"] = JsonNode.Parse("""[{"key":"logo"}]""")), "pictures");
        Refused("text that is not JSON", Pack(("project.json", "{"u8.ToArray())), "not correct JSON");
        Refused("jilo/4", Pack(("project.json", Encoding.UTF8.GetBytes(Document.Create("wide", "Room").Serialize()))), "jilo/4");
        Refused("the draft format sgdl/0.1", Pack(("project.json", """{"format":"sgdl/0.1"}"""u8.ToArray())), "sgdl/0.1");
        Refused("a broken reference", With(p => p["document"]!["pages"]![0]!["layers"]![0]!["component"] = "missing"), "");
        // The container of .jilo is not chosen yet
        Refused("a packed .jilo", bytes, "newer version", "Bad.jilo");
    }
}
