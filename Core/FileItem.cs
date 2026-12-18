using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;

namespace RenameEverything.Core;

public enum FileConflictKind
{
    None,
    InvalidName,
    DuplicateInBatch,
    AlreadyExistsOnDisk
}

public sealed class FileItem : INotifyPropertyChanged
{
    private static readonly char[] InvalidFileNameChars = Path.GetInvalidFileNameChars();

    private bool _isSelected = true;
    private string _newName;
    private string _newExtension;
    private FileConflictKind _conflict = FileConflictKind.None;

    private Id3Tags? _cachedId3;
    private ExifInfo? _cachedExif;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string FullPath { get; private set; }
    public string Directory { get; private set; }
    public string OriginalName { get; private set; }
    public string OriginalExtension { get; private set; }
    public DateTime LastWriteTime { get; private set; }
    public long SizeBytes { get; private set; }

    /// <summary>Se preenchido pelo usuário (edição manual inline na prévia), sobrepõe a regra automática.</summary>
    public string? ManualNameOverride { get; set; }
    public string? ManualExtensionOverride { get; set; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected != value)
            {
                _isSelected = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(WillChange));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string NewName
    {
        get => _newName;
        set
        {
            if (_newName != value)
            {
                _newName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(NewFileName));
                OnPropertyChanged(nameof(HasChanged));
                OnPropertyChanged(nameof(WillChange));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string NewExtension
    {
        get => _newExtension;
        set
        {
            if (_newExtension != value)
            {
                _newExtension = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(NewFileName));
                OnPropertyChanged(nameof(HasChanged));
                OnPropertyChanged(nameof(WillChange));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public FileConflictKind Conflict
    {
        get => _conflict;
        set
        {
            if (_conflict != value)
            {
                _conflict = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasConflict));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string StatusText
    {
        get
        {
            var loc = Loc.Instance;
            return Conflict switch
            {
                FileConflictKind.InvalidName => $"⚠ {loc["ConflictInvalid"]}",
                FileConflictKind.DuplicateInBatch => $"⚠ {loc["ConflictDuplicate"]}",
                FileConflictKind.AlreadyExistsOnDisk => $"⚠ {loc["ConflictDisk"]}",
                _ => WillChange ? $"✓ {loc["StatusWillRename"]}" : loc["StatusUnchanged"]
            };
        }
    }

    public void NotifyStatusTextChanged() => OnPropertyChanged(nameof(StatusText));

    public FileItem(string fullPath)
    {
        FullPath = Path.GetFullPath(fullPath);
        Directory = Path.GetDirectoryName(FullPath) ?? string.Empty;
        OriginalName = Path.GetFileNameWithoutExtension(FullPath);
        string rawExt = Path.GetExtension(FullPath);
        OriginalExtension = rawExt.StartsWith('.') ? rawExt[1..] : rawExt;

        _newName = OriginalName;
        _newExtension = OriginalExtension;
        RefreshFileInfo();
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

    public Id3Tags GetId3Tags()
    {
        _cachedId3 ??= Id3Reader.Read(FullPath);
        return _cachedId3;
    }

    public ExifInfo GetExifInfo()
    {
        _cachedExif ??= ExifReader.Read(FullPath);
        return _cachedExif;
    }

    public string OriginalFileName =>
        string.IsNullOrEmpty(OriginalExtension) ? OriginalName : $"{OriginalName}.{OriginalExtension}";

    public string NewFileName =>
        string.IsNullOrEmpty(NewExtension) ? NewName : $"{NewName}.{NewExtension}";

    public string NewFullPath => Path.Combine(Directory, NewFileName);

    public bool HasChanged =>
        !string.Equals(OriginalFileName, NewFileName, StringComparison.Ordinal);

    public bool WillChange => IsSelected && HasChanged;

    public bool HasConflict => Conflict != FileConflictKind.None;

    public bool HasInvalidName =>
        string.IsNullOrWhiteSpace(NewFileName) ||
        NewFileName.IndexOfAny(InvalidFileNameChars) >= 0 ||
        NewFileName is "." or "..";

    public string SizeFormatted => $"{Math.Max(1, (SizeBytes + 1023) / 1024):N0} KB";

    public string DateFormatted => LastWriteTime.ToString("dd/MM/yyyy HH:mm");

    public void ResetToOriginal()
    {
        NewName = OriginalName;
        NewExtension = OriginalExtension;
    }

    public void ClearManualOverrides()
    {
        ManualNameOverride = null;
        ManualExtensionOverride = null;
    }

    public void CommitNewPath(string newFullPath)
    {
        FullPath = Path.GetFullPath(newFullPath);
        Directory = Path.GetDirectoryName(FullPath) ?? string.Empty;
        OriginalName = Path.GetFileNameWithoutExtension(FullPath);
        string rawExt = Path.GetExtension(FullPath);
        OriginalExtension = rawExt.StartsWith('.') ? rawExt[1..] : rawExt;
        ManualNameOverride = null;
        ManualExtensionOverride = null;
        _cachedId3 = null;
        _cachedExif = null;
        RefreshFileInfo();
        NewName = OriginalName;
        NewExtension = OriginalExtension;
        Conflict = FileConflictKind.None;
        OnPropertyChanged(nameof(OriginalName));
        OnPropertyChanged(nameof(OriginalExtension));
        OnPropertyChanged(nameof(OriginalFileName));
        OnPropertyChanged(nameof(FullPath));
        OnPropertyChanged(nameof(Directory));
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
