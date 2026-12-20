using Extron.Studio.Core;

internal static partial class Program
{
    static void Main()
    {
        var dir = Directory.CreateTempSubdirectory("StudioCoreTests-");
        try { CheckCore(StudioDocument.Read(StudioDocument.Read(ReadHome()).Serialize()), dir.FullName); }
        finally { dir.Delete(true); }
    }
}
