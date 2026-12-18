namespace RenomearTudo.Core;

public sealed class FileItem
{
    private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();

    public string FullPath { get; private set; }
    public string Directory { get; private set; }
    public string OriginalName { get; private set; }
    public string OriginalExtension { get; private set; }

    public string NewName { get; set; }
    public string NewExtension { get; set; }

    public DateTime LastWriteTime { get; private set; }
    public long SizeBytes { get; private set; }

    private Id3Tags? _cachedId3;

    public FileItem(string fullPath)
    {
        FullPath = Path.GetFullPath(fullPath);
        Directory = Path.GetDirectoryName(FullPath) ?? string.Empty;
        OriginalName = Path.GetFileNameWithoutExtension(FullPath);
        string rawExt = Path.GetExtension(FullPath);
        OriginalExtension = rawExt.StartsWith('.') ? rawExt[1..] : rawExt;

        NewName = OriginalName;
        NewExtension = OriginalExtension;

        RefreshFileInfo();
    }

    private FileItem(FileItem source)
    {
        FullPath = source.FullPath;
        Directory = source.Directory;
        OriginalName = source.OriginalName;
        OriginalExtension = source.OriginalExtension;
        NewName = source.NewName;
        NewExtension = source.NewExtension;
        LastWriteTime = source.LastWriteTime;
        SizeBytes = source.SizeBytes;
        _cachedId3 = source._cachedId3;
    }

    public FileItem CloneForSimulation() => new(this);

    public Id3Tags GetId3Tags()
    {
        _cachedId3 ??= Id3Reader.Read(FullPath);
        return _cachedId3;
    }

    public void RefreshFileInfo()
    {
        if (File.Exists(FullPath))
        {
            var fi = new FileInfo(FullPath);
            LastWriteTime = fi.LastWriteTime;
            SizeBytes = fi.Length;
        }
    }

    public string OriginalFileName =>
        string.IsNullOrEmpty(OriginalExtension) ? OriginalName : $"{OriginalName}.{OriginalExtension}";

    public string NewFileName =>
        string.IsNullOrEmpty(NewExtension) ? NewName : $"{NewName}.{NewExtension}";

    public string NewFullPath => Path.Combine(Directory, NewFileName);

    public bool HasChanged =>
        !string.Equals(OriginalFileName, NewFileName, StringComparison.Ordinal);

    public bool HasInvalidName =>
        string.IsNullOrWhiteSpace(NewFileName) ||
        NewFileName.IndexOfAny(InvalidFileNameChars) >= 0 ||
        NewFileName is "." or "..";

    public void RestoreOriginal()
    {
        NewName = OriginalName;
        NewExtension = OriginalExtension;
    }

    public void CommitNewPath(string newFullPath)
    {
        FullPath = Path.GetFullPath(newFullPath);
        Directory = Path.GetDirectoryName(FullPath) ?? string.Empty;
        OriginalName = Path.GetFileNameWithoutExtension(FullPath);
        string rawExt = Path.GetExtension(FullPath);
        OriginalExtension = rawExt.StartsWith('.') ? rawExt[1..] : rawExt;
        NewName = OriginalName;
        NewExtension = OriginalExtension;
        _cachedId3 = null;
        RefreshFileInfo();
    }
}

public readonly record struct PreviewSnapshotItem(string NewName, string NewExtension);
