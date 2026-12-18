using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using RenameEverything.Core;

namespace RenameEverything.UI;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly HashSet<string> _stopList;
    private readonly ObservableCollection<FileItem> _files = new();
    private readonly ICollectionView _filesView;
    private readonly Stack<List<DiskRenamePair>> _diskUndoHistory = new();
    private readonly DispatcherTimer _recalcTimer;
    private readonly Dictionary<string, Button> _flagButtons = new();

    private ExplorerTreeController _explorerController = null!;
    private CancellationTokenSource? _folderLoadCts;
    private string? _currentExplorerFolder;
    private bool _isInitializing = true;

    private static readonly (string Code, string Name)[] Languages =
    {
        ("pt-BR", "Português (Brasil)"),
        ("en", "English"),
        ("es", "Español"),
        ("it", "Italiano"),
        ("fr", "Français"),
        ("zh", "中文")
    };

    public MainWindow(AppSettings settings, string[] initialArgs)
    {
        _settings = settings;
        _stopList = RenameEngine.LoadStopList();

        InitializeComponent();

        if (_settings.WindowWidth >= MinWidth && _settings.WindowHeight >= MinHeight)
        {
            Width = _settings.WindowWidth;
            Height = _settings.WindowHeight;
        }

        _recalcTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
        _recalcTimer.Tick += (_, _) =>
        {
            _recalcTimer.Stop();
            RecalculateLivePreview();
        };

        _filesView = CollectionViewSource.GetDefaultView(_files);
        _filesView.Filter = FilterFileItem;
        LvPreview.ItemsSource = _filesView;

        BuildLanguageFlags();
        RebuildSortCombo();

        _explorerController = new ExplorerTreeController(TreeExplorer, (folder, append) => _ = LoadFolderAsync(folder, append));
        _explorerController.PopulateRoots();

        ChkClearAfterApply.IsChecked = _settings.ClearListAfterApply;
        ApplyThemeVisuals();
        ApplyPreviewLayoutVisuals();
        ApplyExplorerVisibilityVisuals();

        SourceInitialized += (_, _) => NativeTitleBar.ApplyTheme(this, _settings.DarkMode);

        Loc.Instance.PropertyChanged += (_, _) =>
        {
            RebuildSortCombo();
            _explorerController.PopulateRoots();
            ApplyPreviewLayoutVisuals();
            foreach (var f in _files) f.NotifyStatusTextChanged();
            UpdateActionButtonsAndCounters();
        };

        _isInitializing = false;

        if (initialArgs.Length > 0)
            AddPaths(initialArgs, replaceList: false);
        else
            UpdateActionButtonsAndCounters();
    }

    // ==================== HEADER: FLAGS, THEME, LAYOUT, EXPLORER ====================

    private void BuildLanguageFlags()
    {
        FlagsPanel.Children.Clear();
        _flagButtons.Clear();

        foreach (var (code, name) in Languages)
        {
            var btn = new Button
            {
                Style = (Style)FindResource("FlagButton"),
                Content = FlagIcons.Create(code),
                ToolTip = name,
                Tag = code
            };
            btn.Click += (_, _) =>
            {
                _settings.Language = code;
                Loc.Instance.CurrentLanguage = code;
                HighlightActiveFlag();
                _settings.Save();
            };
            _flagButtons[code] = btn;
            FlagsPanel.Children.Add(btn);
        }
        HighlightActiveFlag();
    }

    private void HighlightActiveFlag()
    {
        foreach (var (code, btn) in _flagButtons)
        {
            if (code == Loc.Instance.CurrentLanguage)
            {
                btn.SetResourceReference(BorderBrushProperty, "AccentBrush");
                btn.SetResourceReference(BackgroundProperty, "SelectedBrush");
            }
            else
            {
                btn.BorderBrush = System.Windows.Media.Brushes.Transparent;
                btn.Background = System.Windows.Media.Brushes.Transparent;
            }
        }
    }

    private void BtnThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.DarkMode = !_settings.DarkMode;
        App.ApplyThemeDictionary(_settings.DarkMode);
        NativeTitleBar.ApplyTheme(this, _settings.DarkMode);
        ApplyThemeVisuals();
        HighlightActiveFlag();
        _settings.Save();
    }

    private void ApplyThemeVisuals() => TxtThemeIcon.Text = _settings.DarkMode ? "☀" : "🌙";

    private void BtnLayoutToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.PreviewAtBottom = !_settings.PreviewAtBottom;
        ApplyPreviewLayoutVisuals();
        _settings.Save();
    }

    private void ApplyPreviewLayoutVisuals()
    {
        var loc = Loc.Instance;
        if (!_settings.PreviewAtBottom)
        {
            // Default: Preview in CENTER (col 0), Rules/Actions on RIGHT (col 2)
            ColPreview.Width = new GridLength(1, GridUnitType.Star);
            ColPreview.MinWidth = 320;
            ColMidSplitter.Width = new GridLength(6);
            ColRules.Width = new GridLength(Math.Max(330, _settings.RulesPanelWidth));
            ColRules.MinWidth = 330;

            RowTop.Height = new GridLength(1, GridUnitType.Star);
            RowMidSplitter.Height = new GridLength(0);
            RowBottom.Height = new GridLength(0);

            Grid.SetColumn(PreviewPane, 0); Grid.SetRow(PreviewPane, 0); Grid.SetColumnSpan(PreviewPane, 1);
            Grid.SetColumn(MidSplitter, 1); Grid.SetRow(MidSplitter, 0); Grid.SetColumnSpan(MidSplitter, 1);
            MidSplitter.ResizeDirection = GridResizeDirection.Columns;
            Grid.SetColumn(RulesPane, 2); Grid.SetRow(RulesPane, 0); Grid.SetColumnSpan(RulesPane, 1);

            TxtLayoutIcon.Text = "⬓";
            TxtLayoutLabel.Text = loc["LayoutBottom"];
        }
        else
        {
            // Stacked: Rules on TOP (row 0), Preview on BOTTOM (row 2)
            ColPreview.Width = new GridLength(1, GridUnitType.Star);
            ColPreview.MinWidth = 320;
            ColMidSplitter.Width = new GridLength(0);
            ColRules.Width = new GridLength(0);
            ColRules.MinWidth = 0;

            RowTop.Height = new GridLength(1, GridUnitType.Star);
            RowMidSplitter.Height = new GridLength(6);
            RowBottom.Height = new GridLength(Math.Max(180, _settings.PreviewBottomHeight));

            Grid.SetColumn(RulesPane, 0); Grid.SetRow(RulesPane, 0); Grid.SetColumnSpan(RulesPane, 3);
            Grid.SetColumn(MidSplitter, 0); Grid.SetRow(MidSplitter, 1); Grid.SetColumnSpan(MidSplitter, 3);
            MidSplitter.ResizeDirection = GridResizeDirection.Rows;
            Grid.SetColumn(PreviewPane, 0); Grid.SetRow(PreviewPane, 2); Grid.SetColumnSpan(PreviewPane, 3);

            TxtLayoutIcon.Text = "◫";
            TxtLayoutLabel.Text = loc["LayoutRight"];
        }
    }

    private void BtnExplorerToggle_Click(object sender, RoutedEventArgs e)
    {
        _settings.ShowExplorer = !_settings.ShowExplorer;
        ApplyExplorerVisibilityVisuals();
        _settings.Save();
    }

    private void ApplyExplorerVisibilityVisuals()
    {
        if (_settings.ShowExplorer)
        {
            ExplorerPane.Visibility = Visibility.Visible;
            ExplorerSplitter.Visibility = Visibility.Visible;
            ColExplorerSplitter.Width = new GridLength(6);
            ColExplorer.MinWidth = 185;
            ColExplorer.Width = new GridLength(Math.Max(185, _settings.ExplorerPanelWidth));
        }
        else
        {
            if (ColExplorer.ActualWidth >= 185) _settings.ExplorerPanelWidth = ColExplorer.ActualWidth;
            ExplorerPane.Visibility = Visibility.Collapsed;
            ExplorerSplitter.Visibility = Visibility.Collapsed;
            ColExplorerSplitter.Width = new GridLength(0);
            ColExplorer.MinWidth = 0;
            ColExplorer.Width = new GridLength(0);
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (WindowState == WindowState.Normal)
        {
            _settings.WindowWidth = Width;
            _settings.WindowHeight = Height;
        }
        if (!_settings.PreviewAtBottom && ColRules.ActualWidth >= 330)
            _settings.RulesPanelWidth = ColRules.ActualWidth;
        if (_settings.PreviewAtBottom && RowBottom.ActualHeight >= 150)
            _settings.PreviewBottomHeight = RowBottom.ActualHeight;
        if (_settings.ShowExplorer && ColExplorer.ActualWidth >= 185)
            _settings.ExplorerPanelWidth = ColExplorer.ActualWidth;
        _settings.Save();
    }

    // ==================== EXPLORER TREE & LOADING FILES ====================

    private async Task LoadFolderAsync(string folderPath, bool append)
    {
        _folderLoadCts?.Cancel();
        _folderLoadCts = new CancellationTokenSource();
        var ct = _folderLoadCts.Token;

        _currentExplorerFolder = folderPath;
        _settings.LastFolder = folderPath;
        TxtExplorerPath.Text = folderPath;

        string extFilter = TxtExplorerExt.Text;
        bool sub = ChkExplorerSub.IsChecked == true;
        bool hidden = ChkExplorerHidden.IsChecked == true;

        try
        {
            var found = await Task.Run(
                () => ExplorerTreeController.EnumerateFilesInFolder(folderPath, extFilter, sub, hidden, ct), ct);

            if (ct.IsCancellationRequested) return;

            AddPaths(found, replaceList: !append);

            if (ExplorerTreeController.IsSystemCriticalFolder(folderPath))
                SetStatus(Loc.Instance["StatusSystemFolderWarn"], isWarning: true);
            else
                SetStatus($"{folderPath}  ({found.Count})");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { SetStatus(ex.Message, isWarning: true); }
    }

    private void TxtExplorerPath_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            string p = TxtExplorerPath.Text.Trim().Trim('"');
            if (Directory.Exists(p))
                _ = LoadFolderAsync(p, append: false);
        }
    }

    private void ExplorerFilter_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing || string.IsNullOrEmpty(_currentExplorerFolder)) return;
        _ = LoadFolderAsync(_currentExplorerFolder, append: false);
    }

    private void BtnRefreshExplorer_Click(object sender, RoutedEventArgs e)
    {
        _explorerController.PopulateRoots();
        if (!string.IsNullOrEmpty(_currentExplorerFolder) && Directory.Exists(_currentExplorerFolder))
            _ = LoadFolderAsync(_currentExplorerFolder, append: false);
    }

    private void BtnAddFiles_Click(object sender, RoutedEventArgs e)
    {
        var ofd = new OpenFileDialog
        {
            Multiselect = true,
            Filter = "All Files (*.*)|*.*"
        };
        if (!string.IsNullOrEmpty(_settings.LastFolder) && Directory.Exists(_settings.LastFolder))
            ofd.InitialDirectory = _settings.LastFolder;

        if (ofd.ShowDialog(this) == true && ofd.FileNames.Length > 0)
        {
            _settings.LastFolder = Path.GetDirectoryName(ofd.FileNames[0]) ?? string.Empty;
            AddPaths(ofd.FileNames, replaceList: false);
        }
    }

    private void AddPaths(IEnumerable<string> paths, bool replaceList)
    {
        if (replaceList) _files.Clear();

        var existing = new HashSet<string>(_files.Select(f => f.FullPath), StringComparer.OrdinalIgnoreCase);
        foreach (string raw in paths)
        {
            if (File.Exists(raw))
            {
                string full = Path.GetFullPath(raw);
                if (existing.Add(full)) _files.Add(new FileItem(full));
            }
            else if (Directory.Exists(raw))
            {
                foreach (string file in Directory.EnumerateFiles(raw))
                {
                    string full = Path.GetFullPath(file);
                    if (existing.Add(full)) _files.Add(new FileItem(full));
                }
            }
        }

        RecalculateLivePreview();
    }

    // ==================== DRAG & DROP & SHORTCUTS ====================

    private void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] dropped && dropped.Length > 0)
        {
            if (dropped.Length == 1 && Directory.Exists(dropped[0]))
                _ = LoadFolderAsync(dropped[0], append: false);
            else
                AddPaths(dropped, replaceList: false);
        }
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.O) { e.Handled = true; BtnAddFiles_Click(sender, e); }
            else if (e.Key == Key.Enter) { e.Handled = true; BtnApply_Click(sender, e); }
            else if (e.Key == Key.Z && Keyboard.FocusedElement is not TextBox) { e.Handled = true; BtnUndo_Click(sender, e); }
            else if (e.Key == Key.F) { e.Handled = true; TxtSearch.Focus(); TxtSearch.SelectAll(); }
        }
    }

    // ==================== SMART AUTO-ACTIVATION + REACTIVE LIVE PREVIEW ====================

    private void RulesTabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || !ReferenceEquals(e.Source, RulesTabs)) return;
        RecalculateLivePreview();
    }

    private void RuleImmediate_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        RecalculateLivePreview();
    }

    private void RuleText_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _recalcTimer.Stop();
        _recalcTimer.Start();
    }

    // Smart auto-selection handlers so changing ANY box immediately updates the preview!
    private void NumInsPos_ValueChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _isInitializing = true;
        RbInsPrefix.IsChecked = false;
        RbInsSuffix.IsChecked = false;
        RbInsPos.IsChecked = true;
        _isInitializing = false;
        RecalculateLivePreview();
    }

    private void TxtInsText_Changed(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (!string.IsNullOrEmpty(TxtInsText.Text) && RbInsText.IsChecked != true)
        {
            _isInitializing = true;
            RbInsText.IsChecked = true;
            _isInitializing = false;
        }
        RuleText_Changed(sender, e);
    }

    private void DelSubRadio_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _isInitializing = true;
        ChkDelSubEnabled.IsChecked = true;
        _isInitializing = false;
        RecalculateLivePreview();
    }

    private void NumDelIniPos_ValueChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _isInitializing = true;
        ChkDelSubEnabled.IsChecked = true;
        RbDelIniChar.IsChecked = false;
        RbDelIniNum.IsChecked = true;
        _isInitializing = false;
        RecalculateLivePreview();
    }

    private void TxtDelIniChar_Changed(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (!string.IsNullOrEmpty(TxtDelIniChar.Text))
        {
            _isInitializing = true;
            ChkDelSubEnabled.IsChecked = true;
            RbDelIniNum.IsChecked = false;
            RbDelIniChar.IsChecked = true;
            _isInitializing = false;
        }
        RecalculateLivePreview();
    }

    private void NumDelEndPos_ValueChanged(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _isInitializing = true;
        ChkDelSubEnabled.IsChecked = true;
        RbDelEndTotal.IsChecked = false;
        RbDelEndChar.IsChecked = false;
        RbDelEndNum.IsChecked = true;
        _isInitializing = false;
        RecalculateLivePreview();
    }

    private void TxtDelEndChar_Changed(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (!string.IsNullOrEmpty(TxtDelEndChar.Text))
        {
            _isInitializing = true;
            ChkDelSubEnabled.IsChecked = true;
            RbDelEndTotal.IsChecked = false;
            RbDelEndNum.IsChecked = false;
            RbDelEndChar.IsChecked = true;
            _isInitializing = false;
        }
        RecalculateLivePreview();
    }

    private void IdxOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        if (ChkIdxEnabled.IsChecked != true)
        {
            _isInitializing = true;
            ChkIdxEnabled.IsChecked = true;
            _isInitializing = false;
        }
        RecalculateLivePreview();
    }

    private void IdxText_Changed(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (ChkIdxEnabled.IsChecked != true)
        {
            _isInitializing = true;
            ChkIdxEnabled.IsChecked = true;
            _isInitializing = false;
        }
        RuleText_Changed(sender, e);
    }

    private void TxtMp3Miss_Changed(object sender, TextChangedEventArgs e)
    {
        if (_isInitializing) return;
        if (RbMp3ReplaceMiss.IsChecked != true)
        {
            _isInitializing = true;
            RbMp3ReplaceMiss.IsChecked = true;
            _isInitializing = false;
        }
        RuleText_Changed(sender, e);
    }

    private void RecalculateLivePreview()
    {
        if (_files.Count == 0)
        {
            UpdateActionButtonsAndCounters();
            return;
        }

        // Compute cleanly on lightweight clones first, then assign ONCE to each real FileItem (zero flicker!)
        var working = new List<FileItem>(_files.Count);
        foreach (var f in _files)
        {
            var copy = new FileItem(f.FullPath) { IsSelected = f.IsSelected };
            working.Add(copy);
        }

        string? regexErr = null;
        int tabIdx = RulesTabs.SelectedIndex;

        try
        {
            switch (tabIdx)
            {
                case 0: // Substituir
                    if (!string.IsNullOrEmpty(TxtSubFind.Text))
                        RenameEngine.ReplaceText(working, TxtSubFind.Text, TxtSubReplace.Text,
                            ChkSubCase.IsChecked == true, RbSubFirst.IsChecked == true);

                    var caseMode =
                        RbCaseLower.IsChecked == true ? CaseTransformMode.AllLower :
                        RbCaseUpper.IsChecked == true ? CaseTransformMode.AllUpper :
                        RbCaseSentence.IsChecked == true ? CaseTransformMode.SentenceCase :
                        RbCaseTitle.IsChecked == true ? CaseTransformMode.TitleCase :
                        RbCaseTitleStop.IsChecked == true ? CaseTransformMode.TitleCaseExceptPrepositions :
                        CaseTransformMode.None;
                    RenameEngine.ChangeCase(working, caseMode, _stopList);

                    if (!string.IsNullOrWhiteSpace(TxtExtNew.Text))
                        RenameEngine.ChangeExtension(working, TxtExtNew.Text);
                    if (!string.IsNullOrEmpty(TxtExtFind.Text))
                        RenameEngine.ReplaceInExtension(working, TxtExtFind.Text, TxtExtPor.Text);

                    if (!string.IsNullOrEmpty(TxtCharPor.Text))
                    {
                        int cPos = NumCharPos.Value;
                        if (!string.IsNullOrEmpty(TxtCharFind.Text))
                            RenameEngine.FindAndReplaceCharAt(working, cPos, TxtCharFind.Text, TxtCharPor.Text);
                        else
                            RenameEngine.ReplaceCharAt(working, cPos, TxtCharPor.Text);
                    }
                    break;

                case 1: // Inserir
                    var insPos = RbInsPos.IsChecked == true ? InsertPositionMode.SpecificPosition :
                                 RbInsSuffix.IsChecked == true ? InsertPositionMode.Suffix :
                                 InsertPositionMode.Prefix;
                    var insWhat = RbInsDateLong.IsChecked == true ? InsertContentMode.CurrentDateLong :
                                  RbInsDateShort.IsChecked == true ? InsertContentMode.CurrentDateShort :
                                  RbInsDateTime.IsChecked == true ? InsertContentMode.CurrentDateTime :
                                  RbInsFileDate.IsChecked == true ? InsertContentMode.FileDate :
                                  InsertContentMode.CustomText;
                    RenameEngine.InsertText(working, insPos, NumInsPos.Value, insWhat, TxtInsText.Text);
                    break;

                case 2: // Eliminar
                    var delSpec = RbDelAllSpaces.IsChecked == true ? DeleteSpecialMode.AllSpaces :
                                  RbDelDupSpaces.IsChecked == true ? DeleteSpecialMode.DuplicateSpaces :
                                  RbDelAccents.IsChecked == true ? DeleteSpecialMode.Accents :
                                  RbDelDigits.IsChecked == true ? DeleteSpecialMode.Digits :
                                  RbDelTrim.IsChecked == true ? DeleteSpecialMode.TrimEdges :
                                  DeleteSpecialMode.None;
                    RenameEngine.DeleteSpecial(working, delSpec);

                    if (ChkDelSubEnabled.IsChecked == true)
                    {
                        var iniMode = RbDelIniChar.IsChecked == true ? DeleteStartMode.PositionOfChar : DeleteStartMode.SpecificPosition;
                        var endMode = RbDelEndNum.IsChecked == true ? DeleteEndMode.SpecificPosition :
                                      RbDelEndChar.IsChecked == true ? DeleteEndMode.PositionOfChar :
                                      DeleteEndMode.UntilEnd;
                        RenameEngine.DeleteSubsequence(working, iniMode, NumDelIniPos.Value, TxtDelIniChar.Text,
                            endMode, NumDelEndPos.Value, TxtDelEndChar.Text);
                    }
                    break;

                case 3: // Indexar
                    if (ChkIdxEnabled.IsChecked == true)
                    {
                        int digits = RbIdx1.IsChecked == true ? 1 :
                                     RbIdx2.IsChecked == true ? 2 :
                                     RbIdx3.IsChecked == true ? 3 :
                                     RbIdx4.IsChecked == true ? 4 :
                                     RbIdx5.IsChecked == true ? 5 : 2;
                        RenameEngine.ApplyIndexedPattern(working, digits, NumIdxStart.Value, NumIdxStep.Value,
                            TxtIdxPrefix.Text, TxtIdxSuffix.Text);
                    }
                    break;

                case 4: // MP3
                    var mp3Mode = RbMp3Full.IsChecked == true ? TagApplyMode.ReplaceFullName :
                                  RbMp3Start.IsChecked == true ? TagApplyMode.InsertAtStart :
                                  TagApplyMode.InsertAtEnd;
                    RenameEngine.ApplyMp3Pattern(working, TxtMp3Pattern.Text, RbMp3All.IsChecked == true,
                        RbMp3ReplaceMiss.IsChecked == true, TxtMp3Miss.Text, mp3Mode);
                    break;

                case 5: // EXIF
                    var exifMode = RbExifFull.IsChecked == true ? TagApplyMode.ReplaceFullName :
                                   RbExifStart.IsChecked == true ? TagApplyMode.InsertAtStart :
                                   TagApplyMode.InsertAtEnd;
                    RenameEngine.ApplyExifPattern(working, TxtExifPattern.Text, RbExifAll.IsChecked == true,
                        false, string.Empty, exifMode);
                    break;

                case 6: // Regex
                    if (!string.IsNullOrEmpty(TxtRegexExpr.Text))
                    {
                        RenameEngine.ApplyRegex(working, TxtRegexExpr.Text, TxtRegexSub.Text,
                            ChkRegexFirst.IsChecked == true, ChkRegexShortest.IsChecked == true,
                            ChkRegexKeep.IsChecked == true, ChkRegexCase.IsChecked == true);
                    }
                    break;
            }
        }
        catch (Exception ex)
        {
            regexErr = ex.Message;
        }

        // Apply final computed values ONCE per item (plus any manual overrides)
        for (int i = 0; i < _files.Count; i++)
        {
            var real = _files[i];
            real.NewName = real.ManualNameOverride ?? working[i].NewName;
            real.NewExtension = real.ManualExtensionOverride ?? working[i].NewExtension;
        }

        RenameEngine.RefreshConflicts(_files);

        // Only refresh filter view if a filter is active (avoids breaking bound row visuals)
        if (RbFilterChanged.IsChecked == true || RbFilterConflicts.IsChecked == true || !string.IsNullOrWhiteSpace(TxtSearch.Text))
            _filesView.Refresh();

        UpdateActionButtonsAndCounters();

        if (regexErr != null)
            SetStatus($"{Loc.Instance["StatusRegexIncomplete"]} ({regexErr})", isWarning: true);
    }

    private void UpdateActionButtonsAndCounters()
    {
        var loc = Loc.Instance;
        int total = _files.Count;
        int changed = _files.Count(f => f.WillChange);
        int conflicts = _files.Count(f => f.HasConflict);

        TxtPreviewCounts.Text = loc.Format("StatusSummary", total, changed, conflicts);
        TxtApplyBtn.Text = changed > 0 ? $"{loc["BtnApply"]} ({changed})" : loc["BtnApply"];
        BtnApply.IsEnabled = changed > 0;

        int undoLevels = _diskUndoHistory.Count;
        TxtUndoBtn.Text = undoLevels > 0 ? $"{loc["BtnUndo"]} ({undoLevels})" : loc["BtnUndo"];
        BtnUndo.IsEnabled = undoLevels > 0;
    }

    private void BtnResetTab_Click(object sender, RoutedEventArgs e)
    {
        _isInitializing = true;
        switch (RulesTabs.SelectedIndex)
        {
            case 0:
                TxtSubFind.Text = string.Empty;
                TxtSubReplace.Text = string.Empty;
                ChkSubCase.IsChecked = false;
                RbSubAll.IsChecked = true;
                RbCaseNone.IsChecked = true;
                TxtExtNew.Text = string.Empty;
                TxtExtFind.Text = string.Empty;
                TxtExtPor.Text = string.Empty;
                NumCharPos.Value = 1;
                TxtCharFind.Text = string.Empty;
                TxtCharPor.Text = string.Empty;
                break;
            case 1:
                RbInsPrefix.IsChecked = true;
                NumInsPos.Value = 1;
                RbInsText.IsChecked = true;
                TxtInsText.Text = string.Empty;
                break;
            case 2:
                RbDelNone.IsChecked = true;
                ChkDelSubEnabled.IsChecked = false;
                NumDelIniPos.Value = 1;
                TxtDelIniChar.Text = string.Empty;
                NumDelEndPos.Value = 1;
                TxtDelEndChar.Text = string.Empty;
                RbDelIniNum.IsChecked = true;
                RbDelEndTotal.IsChecked = true;
                break;
            case 3:
                ChkIdxEnabled.IsChecked = false;
                TxtIdxPrefix.Text = string.Empty;
                TxtIdxSuffix.Text = " - <atual>";
                NumIdxStart.Value = 1;
                NumIdxStep.Value = 1;
                break;
            case 4:
                TxtMp3Pattern.Text = "<Artista> - <Titulo>";
                break;
            case 5:
                TxtExifPattern.Text = "<ExifDataISO>_<atual>";
                break;
            case 6:
                TxtRegexExpr.Text = string.Empty;
                TxtRegexSub.Text = string.Empty;
                break;
        }
        foreach (var f in _files) f.ClearManualOverrides();
        _isInitializing = false;
        RecalculateLivePreview();
    }

    // ==================== APPLY & UNDO ====================

    private void BtnApply_Click(object sender, RoutedEventArgs e)
    {
        int toRename = _files.Count(f => f.WillChange);
        if (toRename == 0)
        {
            SetStatus(Loc.Instance["StatusNoChanges"]);
            return;
        }

        ProgressBarMain.Visibility = Visibility.Visible;
        ProgressBarMain.Value = 0;

        var progress = new Progress<(int Done, int Total)>(p =>
        {
            if (p.Total > 0) ProgressBarMain.Value = p.Done * 100.0 / p.Total;
        });

        var result = RenameEngine.ExecuteBatchRename(_files, progress);

        ProgressBarMain.Visibility = Visibility.Collapsed;

        if (result.AppliedPairs.Count > 0)
            _diskUndoHistory.Push(result.AppliedPairs);

        if (_settings.ClearListAfterApply && result.Errors.Count == 0)
            _files.Clear();

        RecalculateLivePreview();

        if (result.Errors.Count > 0)
        {
            SetStatus($"{result.Succeeded}/{result.TotalChanged} OK • {result.Errors.Count} erro(s).", isWarning: true);
            AuxiliaryDialogs.ShowErrorsDialog(this, result, _settings.DarkMode);
        }
        else
        {
            SetStatus(Loc.Instance.Format("StatusAppliedOk", result.Succeeded), isSuccess: true);
        }
    }

    private void BtnUndo_Click(object sender, RoutedEventArgs e)
    {
        if (_diskUndoHistory.Count == 0) return;

        var lastBatch = _diskUndoHistory.Pop();
        var result = RenameEngine.UndoDiskRename(lastBatch, _files);

        RecalculateLivePreview();

        if (result.Errors.Count > 0)
            AuxiliaryDialogs.ShowErrorsDialog(this, result, _settings.DarkMode);
        else
            SetStatus(Loc.Instance.Format("StatusUndoneOk", result.Succeeded), isSuccess: true);
    }

    private void ChkClearAfterApply_Changed(object sender, RoutedEventArgs e)
    {
        if (_isInitializing) return;
        _settings.ClearListAfterApply = ChkClearAfterApply.IsChecked == true;
        _settings.Save();
    }

    // ==================== LIST FILTERING, SORTING, REORDERING, MANUAL EDIT ====================

    private bool FilterFileItem(object obj)
    {
        if (obj is not FileItem item) return false;
        if (RbFilterChanged.IsChecked == true && !item.WillChange) return false;
        if (RbFilterConflicts.IsChecked == true && !item.HasConflict) return false;

        string q = TxtSearch.Text.Trim();
        if (!string.IsNullOrEmpty(q))
        {
            return item.OriginalFileName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                   item.NewFileName.Contains(q, StringComparison.OrdinalIgnoreCase);
        }
        return true;
    }

    private void TxtSearch_TextChanged(object sender, TextChangedEventArgs e) => _filesView.Refresh();
    private void FilterMode_Changed(object sender, RoutedEventArgs e) { if (!_isInitializing) _filesView.Refresh(); }

    private void ChkToggleAll_Click(object sender, RoutedEventArgs e)
    {
        bool check = ChkToggleAll.IsChecked == true;
        foreach (var f in _files) f.IsSelected = check;
        RecalculateLivePreview();
    }

    private void ItemCheckBox_Click(object sender, RoutedEventArgs e) => RecalculateLivePreview();

    private void RebuildSortCombo()
    {
        var loc = Loc.Instance;
        int prev = CmbSort.SelectedIndex;
        CmbSort.ItemsSource = new[]
        {
            loc["SortName"],
            loc["SortExt"],
            loc["SortDate"],
            loc["SortSize"],
            loc["SortShuffle"]
        };
        CmbSort.SelectedIndex = prev >= 0 ? prev : 0;
    }

    private void CmbSort_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing || _files.Count <= 1 || CmbSort.SelectedIndex < 0) return;

        var list = _files.ToList();
        switch (CmbSort.SelectedIndex)
        {
            case 0: list.Sort((a, b) => string.Compare(a.OriginalName, b.OriginalName, StringComparison.CurrentCultureIgnoreCase)); break;
            case 1: list.Sort((a, b) => string.Compare(a.OriginalExtension, b.OriginalExtension, StringComparison.CurrentCultureIgnoreCase)); break;
            case 2: list.Sort((a, b) => a.LastWriteTime.CompareTo(b.LastWriteTime)); break;
            case 3: list.Sort((a, b) => a.SizeBytes.CompareTo(b.SizeBytes)); break;
            case 4:
                for (int i = list.Count - 1; i > 0; i--)
                {
                    int j = Random.Shared.Next(i + 1);
                    (list[i], list[j]) = (list[j], list[i]);
                }
                break;
        }

        _files.Clear();
        foreach (var f in list) _files.Add(f);
        RecalculateLivePreview();
    }

    private void BtnMoveUp_Click(object sender, RoutedEventArgs e) => MoveSelectedItems(-1);
    private void BtnMoveDown_Click(object sender, RoutedEventArgs e) => MoveSelectedItems(1);

    private void MoveSelectedItems(int delta)
    {
        var sel = LvPreview.SelectedItems.Cast<FileItem>().ToList();
        if (sel.Count == 0) return;
        var indices = sel.Select(s => _files.IndexOf(s)).Where(i => i >= 0).OrderBy(i => i).ToList();
        if (indices.Count == 0) return;
        if (delta < 0 && indices[0] == 0) return;
        if (delta > 0 && indices[^1] == _files.Count - 1) return;

        if (delta < 0)
            foreach (int i in indices) _files.Move(i, i - 1);
        else
            for (int k = indices.Count - 1; k >= 0; k--) _files.Move(indices[k], indices[k] + 1);

        RecalculateLivePreview();
    }

    private void BtnRemoveSelected_Click(object sender, RoutedEventArgs e)
    {
        var sel = LvPreview.SelectedItems.Cast<FileItem>().ToList();
        if (sel.Count == 0) return;
        foreach (var item in sel) _files.Remove(item);
        RecalculateLivePreview();
    }

    private void BtnClearList_Click(object sender, RoutedEventArgs e)
    {
        _files.Clear();
        RecalculateLivePreview();
    }

    private void LvPreview_MouseDoubleClick(object sender, MouseButtonEventArgs e) => EditSelectedFileManually();

    private void LvPreview_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Delete) { BtnRemoveSelected_Click(sender, e); e.Handled = true; }
        else if (e.Key == Key.F2) { EditSelectedFileManually(); e.Handled = true; }
    }

    private void EditSelectedFileManually()
    {
        if (LvPreview.SelectedItem is not FileItem item) return;
        string? edited = AuxiliaryDialogs.ShowManualEditDialog(this, item.NewFileName, _settings.DarkMode);
        if (string.IsNullOrWhiteSpace(edited)) return;

        int dot = edited.LastIndexOf('.');
        if (dot > 0 && dot < edited.Length - 1)
        {
            item.ManualNameOverride = edited[..dot];
            item.ManualExtensionOverride = edited[(dot + 1)..];
        }
        else
        {
            item.ManualNameOverride = edited;
            item.ManualExtensionOverride = string.Empty;
        }
        RecalculateLivePreview();
    }

    // ==================== TAG INSERTION, REGEX TEMPLATES, DIALOGS ====================

    private void BtnInsertMp3Tag_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag) InsertIntoTextBox(TxtMp3Pattern, tag);
    }

    private void BtnInsertExifTag_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag) InsertIntoTextBox(TxtExifPattern, tag);
    }

    private static void InsertIntoTextBox(TextBox tb, string text)
    {
        int idx = tb.CaretIndex;
        tb.Text = tb.Text.Insert(idx, text);
        tb.CaretIndex = idx + text.Length;
        tb.Focus();
    }

    private string GetTemplatesDir() => Path.Combine(AppContext.BaseDirectory, "Templates");

    private void BtnLoadTemplate_Click(object sender, RoutedEventArgs e)
    {
        var tpl = AuxiliaryDialogs.ShowTemplatesDialog(this, GetTemplatesDir(), _settings.DarkMode);
        if (tpl != null) ApplyRegexTemplate(tpl);
    }

    private void BtnOpenRegex_Click(object sender, RoutedEventArgs e)
    {
        var ofd = new OpenFileDialog
        {
            Filter = "Regex Templates (*.rgx)|*.rgx|All (*.*)|*.*",
            InitialDirectory = Directory.Exists(GetTemplatesDir()) ? GetTemplatesDir() : AppContext.BaseDirectory
        };
        if (ofd.ShowDialog(this) == true)
        {
            try { ApplyRegexTemplate(RegexTemplate.LoadFromFile(ofd.FileName)); }
            catch (Exception ex) { SetStatus(ex.Message, isWarning: true); }
        }
    }

    private void BtnSaveRegex_Click(object sender, RoutedEventArgs e)
    {
        var sfd = new SaveFileDialog
        {
            Filter = "Regex Templates (*.rgx)|*.rgx",
            InitialDirectory = Directory.Exists(GetTemplatesDir()) ? GetTemplatesDir() : AppContext.BaseDirectory
        };
        if (sfd.ShowDialog(this) == true)
        {
            var tpl = new RegexTemplate
            {
                Expressao = TxtRegexExpr.Text,
                SubstituirPor = TxtRegexSub.Text,
                LocalizarApenasPrimeira = ChkRegexFirst.IsChecked == true,
                LocalizarMenorOcorrencia = ChkRegexShortest.IsChecked == true,
                ManterRestoInalterado = ChkRegexKeep.IsChecked == true,
                CaseSensitive = ChkRegexCase.IsChecked == true,
                Descricao = Path.GetFileNameWithoutExtension(sfd.FileName)
            };
            tpl.SaveToFile(sfd.FileName);
            SetStatus($"Saved: {Path.GetFileName(sfd.FileName)}", isSuccess: true);
        }
    }

    private void ApplyRegexTemplate(RegexTemplate tpl)
    {
        _isInitializing = true;
        TxtRegexExpr.Text = tpl.Expressao;
        TxtRegexSub.Text = tpl.SubstituirPor;
        ChkRegexFirst.IsChecked = tpl.LocalizarApenasPrimeira;
        ChkRegexShortest.IsChecked = tpl.LocalizarMenorOcorrencia;
        ChkRegexKeep.IsChecked = tpl.ManterRestoInalterado;
        ChkRegexCase.IsChecked = tpl.CaseSensitive;
        _isInitializing = false;
        RecalculateLivePreview();
    }

    private void BtnListing_Click(object sender, RoutedEventArgs e)
    {
        if (_files.Count == 0) return;
        AuxiliaryDialogs.ShowListingDialog(this, _files, _settings.DarkMode);
    }

    private void BtnAbout_Click(object sender, RoutedEventArgs e)
        => AuxiliaryDialogs.ShowAboutDialog(this, _settings.DarkMode);

    private void SetStatus(string text, bool isSuccess = false, bool isWarning = false)
    {
        TxtStatus.Text = text;
        if (isSuccess) TxtStatus.SetResourceReference(TextBlock.ForegroundProperty, "DiffAddedFgBrush");
        else if (isWarning) TxtStatus.SetResourceReference(TextBlock.ForegroundProperty, "WarningFgBrush");
        else TxtStatus.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
    }
}
