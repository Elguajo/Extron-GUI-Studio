using Editor.Core.Model;

internal static partial class Program
{
    static void Main()
    {
        var dir = Directory.CreateTempSubdirectory("EditorCoreTests-");
        try { CheckCore(StudioDocument.Read(StudioDocument.Read(ReadHome()).Serialize()), dir.FullName); }
        finally { dir.Delete(true); }
    }
}
