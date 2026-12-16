namespace ExtronStudio.Gdl.Diagnostics;

/// <summary>The input is not a well-formed GDL file, or exceeds the configured limits.</summary>
public sealed class GdlFormatException : Exception
{
    public GdlFormatException(string message, long? offset = null)
        : base(offset is null ? message : $"{message} (offset {offset})") => Offset = offset;

    public GdlFormatException(string message, Exception inner) : base(message, inner) { }

    /// <summary>Byte offset in the container or payload where the problem was found, if known.</summary>
    public long? Offset { get; }
}

/// <summary>Resource limits applied while reading untrusted files.</summary>
public sealed record GdlLimits
{
    public static GdlLimits Default { get; } = new();

    public long MaxFileBytes { get; init; } = 256L << 20;
    public long MaxEntryBytes { get; init; } = 256L << 20;
    public int MaxEntries { get; init; } = 16;
    public int MaxRecords { get; init; } = 2_000_000;
    public int MaxDepth { get; init; } = 200;
    public int MaxMembers { get; init; } = 2048;
    public int MaxArrayLength { get; init; } = 64 << 20;
    public int MaxStringBytes { get; init; } = 64 << 20;
}
