using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using RenameEverything.Core;

namespace RenameEverything.UI;

public static class AuxiliaryDialogs
{
    private static Window CreateThemedWindow(Window owner, string title, double w, double h, bool darkMode)
    {
        var win = new Window
        {
            Owner = owner,
            Title = title,
            Width = w,
            Height = h,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false
        };
        win.SetResourceReference(Control.BackgroundProperty, "AppBgBrush");
        win.SetResourceReference(Control.ForegroundProperty, "TextPrimaryBrush");
        win.SourceInitialized += (_, _) => NativeTitleBar.ApplyTheme(win, darkMode);
        return win;
    }

    public static void ShowListingDialog(Window owner, IList<FileItem> files, bool darkMode)
    {
        var loc = Loc.Instance;
        var win = CreateThemedWindow(owner, loc["ListingTitle"], 640, 480, darkMode);
        win.ResizeMode = ResizeMode.CanResize;

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var rbFull = new RadioButton { Content = loc["ListingFullPath"], IsChecked = true, Margin = new Thickness(0, 0, 16, 0) };
        var rbNameExt = new RadioButton { Content = loc["ListingNameExt"], Margin = new Thickness(0, 0, 16, 0) };
        var rbNameOnly = new RadioButton { Content = loc["ListingNameOnly"] };

        var modePanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        modePanel.Children.Add(rbFull);
        modePanel.Children.Add(rbNameExt);
        modePanel.Children.Add(rbNameOnly);
        Grid.SetRow(modePanel, 0);

        var txt = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            FontFamily = new System.Windows.Media.FontFamily("Consolas"),
            FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Top,
            Padding = new Thickness(8)
        };
        Grid.SetRow(txt, 1);

        void Rebuild()
        {
            var sb = new StringBuilder();
            foreach (var f in files)
            {
                if (rbFull.IsChecked == true) sb.AppendLine(f.FullPath);
                else if (rbNameExt.IsChecked == true) sb.AppendLine(f.OriginalFileName);
                else sb.AppendLine(f.OriginalName);
            }
            txt.Text = sb.ToString();
        }
        rbFull.Checked += (_, _) => Rebuild();
        rbNameExt.Checked += (_, _) => Rebuild();
        rbNameOnly.Checked += (_, _) => Rebuild();
        Rebuild();

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        var btnCopy = new Button { Content = loc["Copy"], Margin = new Thickness(0, 0, 8, 0), MinWidth = 84 };
        btnCopy.Click += (_, _) => { if (!string.IsNullOrEmpty(txt.Text)) Clipboard.SetText(txt.Text); };

        var btnSave = new Button { Content = loc["Save"], Margin = new Thickness(0, 0, 8, 0), MinWidth = 88 };
        btnSave.Click += (_, _) =>
        {
            var sfd = new SaveFileDialog { Filter = "Text (*.txt)|*.txt|All (*.*)|*.*", FileName = "listagem.txt" };
            if (sfd.ShowDialog(win) == true) File.WriteAllText(sfd.FileName, txt.Text, Encoding.UTF8);
        };

        var btnClose = new Button { Content = loc["Close"], IsDefault = true, IsCancel = true, MinWidth = 84 };
        btnClose.Click += (_, _) => win.Close();

        footer.Children.Add(btnCopy);
        footer.Children.Add(btnSave);
        footer.Children.Add(btnClose);
        Grid.SetRow(footer, 2);

        root.Children.Add(modePanel);
        root.Children.Add(txt);
        root.Children.Add(footer);
        win.Content = root;
        win.ShowDialog();
    }

    public static RegexTemplate? ShowTemplatesDialog(Window owner, string templatesDir, bool darkMode)
    {
        var loc = Loc.Instance;
        var win = CreateThemedWindow(owner, loc["TemplatesTitle"], 580, 380, darkMode);

        var root = new Grid { Margin = new Thickness(14) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var list = new ListBox
        {
            BorderThickness = new Thickness(1),
            Padding = new Thickness(4)
        };
        list.SetResourceReference(Control.BackgroundProperty, "SurfaceBrush");
        list.SetResourceReference(Control.BorderBrushProperty, "BorderBrushTheme");

        var templates = new List<RegexTemplate>();
        if (Directory.Exists(templatesDir))
        {
            foreach (string path in Directory.GetFiles(templatesDir, "*.rgx").OrderBy(f => f))
            {
                try { templates.Add(RegexTemplate.LoadFromFile(path)); } catch { }
            }
        }

        foreach (var tpl in templates)
        {
            var sp = new StackPanel { Margin = new Thickness(4, 3, 4, 3) };
            sp.Children.Add(new TextBlock { Text = tpl.Name, FontWeight = FontWeights.SemiBold });
            var desc = new TextBlock { Text = tpl.Descricao, FontSize = 11.5 };
            desc.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
            sp.Children.Add(desc);
            list.Items.Add(new ListBoxItem { Content = sp, Tag = tpl });
        }

        RegexTemplate? chosen = null;
        void Accept()
        {
            if (list.SelectedItem is ListBoxItem lbi && lbi.Tag is RegexTemplate t)
            {
                chosen = t;
                win.DialogResult = true;
                win.Close();
            }
        }

        list.MouseDoubleClick += (_, _) => Accept();
        Grid.SetRow(list, 0);

        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        var btnCancel = new Button { Content = loc["Cancel"], IsCancel = true, Margin = new Thickness(0, 0, 8, 0), MinWidth = 84 };
        var btnOk = new Button { Content = loc["Select"], IsDefault = true, MinWidth = 96 };
        btnOk.Click += (_, _) => Accept();
        footer.Children.Add(btnCancel);
        footer.Children.Add(btnOk);
        Grid.SetRow(footer, 1);

        root.Children.Add(list);
        root.Children.Add(footer);
        win.Content = root;
        win.ShowDialog();
        return chosen;
    }

    public static string? ShowManualEditDialog(Window owner, string currentFileName, bool darkMode)
    {
        var loc = Loc.Instance;
        var win = CreateThemedWindow(owner, loc["ManualEditTitle"], 460, 170, darkMode);

        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock { Text = loc["ManualEditPrompt"], Margin = new Thickness(0, 0, 0, 8) });

        var txt = new TextBox { Text = currentFileName, Margin = new Thickness(0, 0, 0, 14) };
        sp.Children.Add(txt);

        string? result = null;
        var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var btnCancel = new Button { Content = loc["Cancel"], IsCancel = true, Margin = new Thickness(0, 0, 8, 0), MinWidth = 80 };
        var btnOk = new Button { Content = "OK", IsDefault = true, MinWidth = 80 };
        btnOk.Click += (_, _) => { result = txt.Text.Trim(); win.DialogResult = true; win.Close(); };
        footer.Children.Add(btnCancel);
        footer.Children.Add(btnOk);
        sp.Children.Add(footer);

        win.Content = sp;
        win.Loaded += (_, _) =>
        {
            txt.Focus();
            int dot = currentFileName.LastIndexOf('.');
            txt.Select(0, dot > 0 ? dot : currentFileName.Length);
        };
        win.ShowDialog();
        return result;
    }

    public static void ShowErrorsDialog(Window owner, BatchRenameResult res, bool darkMode)
    {
        var loc = Loc.Instance;
        var win = CreateThemedWindow(owner, loc["ErrorsDialogTitle"], 520, 320, darkMode);

        var root = new Grid { Margin = new Thickness(16) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var summary = new TextBlock
        {
            Text = $"{res.Succeeded} / {res.TotalChanged} OK — {res.Errors.Count} erro(s):",
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        };
        Grid.SetRow(summary, 0);

        var txt = new TextBox
        {
            IsReadOnly = true,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            TextWrapping = TextWrapping.Wrap,
            VerticalContentAlignment = VerticalAlignment.Top,
            Text = string.Join(Environment.NewLine, res.Errors)
        };
        Grid.SetRow(txt, 1);

        var btnOk = new Button
        {
            Content = "OK",
            IsDefault = true,
            IsCancel = true,
            HorizontalAlignment = HorizontalAlignment.Right,
            MinWidth = 84,
            Margin = new Thickness(0, 10, 0, 0)
        };
        btnOk.Click += (_, _) => win.Close();
        Grid.SetRow(btnOk, 2);

        root.Children.Add(summary);
        root.Children.Add(txt);
        root.Children.Add(btnOk);
        win.Content = root;
        win.ShowDialog();
    }

    public static void ShowAboutDialog(Window owner, bool darkMode)
    {
        var loc = Loc.Instance;
        var win = CreateThemedWindow(owner, loc["About"], 490, 300, darkMode);

        var sp = new StackPanel { Margin = new Thickness(22) };
        var title = new TextBlock { Text = "Rename Everything", FontSize = 20, FontWeight = FontWeights.Bold };
        title.SetResourceReference(TextBlock.ForegroundProperty, "AccentBrush");
        sp.Children.Add(title);

        var ver = new TextBlock { Text = "v4.0.0 — WPF / .NET 8 (Fluent Edition)", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 14) };
        sp.Children.Add(ver);

        var desc = new TextBlock { Text = loc["AboutDesc"], TextWrapping = TextWrapping.Wrap, LineHeight = 19 };
        desc.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondaryBrush");
        sp.Children.Add(desc);

        var btnOk = new Button { Content = "OK", IsDefault = true, IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, MinWidth = 88, Margin = new Thickness(0, 18, 0, 0) };
        btnOk.Click += (_, _) => win.Close();
        sp.Children.Add(btnOk);

        win.Content = sp;
        win.ShowDialog();
    }
}
