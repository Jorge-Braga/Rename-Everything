using System.IO;
using System.Windows;
using System.Windows.Controls;
using RenameEverything.Core;

namespace RenameEverything.UI;

/// <summary>
/// Controla a árvore do Explorador de Pastas integrada à direita com carregamento preguiçoso assíncrono.
/// </summary>
public sealed class ExplorerTreeController
{
    private const string DummyTag = "__DUMMY__";

    private readonly TreeView _tree;
    private readonly Action<string, bool> _onFolderSelected;

    public ExplorerTreeController(TreeView tree, Action<string, bool> onFolderSelected)
    {
        _tree = tree;
        _onFolderSelected = onFolderSelected;
        _tree.SelectedItemChanged += OnTreeSelectedItemChanged;
    }

    public void PopulateRoots()
    {
        _tree.Items.Clear();
        var loc = Loc.Instance;

        // 1. Acesso Rápido
        var quickRoot = new TreeViewItem
        {
            Header = $"★  {loc["QuickAccess"]}",
            IsExpanded = true,
            FontWeight = FontWeights.SemiBold
        };

        var knownFolders = new List<(string Label, string Path)>
        {
            ("Desktop", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)),
            ("Downloads", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")),
            ("Documents", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
            ("Pictures", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),
            ("Music", Environment.GetFolderPath(Environment.SpecialFolder.MyMusic))
        };

        foreach (var (label, path) in knownFolders)
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                quickRoot.Items.Add(CreateFolderNode(label, path, addDummy: true));
        }
        _tree.Items.Add(quickRoot);

        // 2. Este Computador (Drives)
        var pcRoot = new TreeViewItem
        {
            Header = $"💻  {loc["ThisPC"]}",
            IsExpanded = true,
            FontWeight = FontWeights.SemiBold
        };

        foreach (var drive in DriveInfo.GetDrives())
        {
            if (!drive.IsReady) continue;
            string label = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                ? drive.Name.TrimEnd('\\')
                : $"{drive.VolumeLabel} ({drive.Name.TrimEnd('\\')})";
            pcRoot.Items.Add(CreateFolderNode(label, drive.RootDirectory.FullName, addDummy: true, icon: "💾"));
        }
        _tree.Items.Add(pcRoot);
    }

    private TreeViewItem CreateFolderNode(string label, string fullPath, bool addDummy, string icon = "📁")
    {
        var item = new TreeViewItem
        {
            Header = $"{icon}  {label}",
            Tag = fullPath,
            FontWeight = FontWeights.Normal
        };

        if (addDummy)
            item.Items.Add(new TreeViewItem { Header = "...", Tag = DummyTag });

        item.Expanded += async (_, e) =>
        {
            if (!ReferenceEquals(e.OriginalSource, item)) return;
            if (item.Items.Count == 1 && item.Items[0] is TreeViewItem dummy && Equals(dummy.Tag, DummyTag))
            {
                await LoadSubfoldersAsync(item, fullPath);
            }
        };

        return item;
    }

    private async Task LoadSubfoldersAsync(TreeViewItem parent, string dirPath)
    {
        var subDirs = await Task.Run(() =>
        {
            var list = new List<(string Name, string FullPath, bool HasChildren)>();
            try
            {
                var opts = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint
                };
                foreach (string sub in Directory.EnumerateDirectories(dirPath, "*", opts).OrderBy(s => s, StringComparer.CurrentCultureIgnoreCase))
                {
                    bool hasSub = false;
                    try { hasSub = Directory.EnumerateDirectories(sub, "*", opts).Any(); } catch { }
                    list.Add((Path.GetFileName(sub), sub, hasSub));
                }
            }
            catch { }
            return list;
        });

        parent.Items.Clear();
        foreach (var (name, path, hasSub) in subDirs)
            parent.Items.Add(CreateFolderNode(name, path, addDummy: hasSub));
    }

    private void OnTreeSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is TreeViewItem tvi && tvi.Tag is string folderPath && folderPath != DummyTag && Directory.Exists(folderPath))
        {
            bool append = System.Windows.Input.Keyboard.Modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control);
            _onFolderSelected(folderPath, append);
        }
    }

    public static bool IsSystemCriticalFolder(string path)
    {
        string norm = Path.GetFullPath(path).TrimEnd('\\');
        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\');
        string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles).TrimEnd('\\');
        string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86).TrimEnd('\\');

        return norm.StartsWith(winDir, StringComparison.OrdinalIgnoreCase) ||
               norm.StartsWith(pf, StringComparison.OrdinalIgnoreCase) ||
               (!string.IsNullOrEmpty(pf86) && norm.StartsWith(pf86, StringComparison.OrdinalIgnoreCase));
    }

    public static List<string> EnumerateFilesInFolder(string folder, string extFilter, bool includeSubfolders, bool includeHidden, CancellationToken ct)
    {
        var results = new List<string>();
        if (!Directory.Exists(folder)) return results;

        var extensions = (string.IsNullOrWhiteSpace(extFilter) ? "*" : extFilter)
            .Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Trim().TrimStart('*').TrimStart('.'))
            .Where(e => !string.IsNullOrEmpty(e))
            .ToArray();

        bool matchAll = extensions.Length == 0 || extensions.Any(e => e == "*");

        var opts = new EnumerationOptions
        {
            RecurseSubdirectories = includeSubfolders,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint
        };
        if (!includeHidden) opts.AttributesToSkip |= FileAttributes.Hidden;

        foreach (string path in Directory.EnumerateFiles(folder, "*", opts))
        {
            ct.ThrowIfCancellationRequested();
            if (matchAll)
            {
                results.Add(path);
            }
            else
            {
                string ext = Path.GetExtension(path).TrimStart('.');
                if (extensions.Any(e => ext.Equals(e, StringComparison.OrdinalIgnoreCase)))
                    results.Add(path);
            }
        }

        return results;
    }
}
