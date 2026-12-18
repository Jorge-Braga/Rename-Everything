using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using RenameEverything.Core;

namespace RenameEverything.UI;

public sealed class DiffTextBlock : TextBlock
{
    public static readonly DependencyProperty OriginalTextProperty =
        DependencyProperty.Register(nameof(OriginalText), typeof(string), typeof(DiffTextBlock),
            new PropertyMetadata(string.Empty, OnTextPropsChanged));

    public static readonly DependencyProperty UpdatedTextProperty =
        DependencyProperty.Register(nameof(UpdatedText), typeof(string), typeof(DiffTextBlock),
            new PropertyMetadata(string.Empty, OnTextPropsChanged));

    public static readonly DependencyProperty HasConflictProperty =
        DependencyProperty.Register(nameof(HasConflict), typeof(bool), typeof(DiffTextBlock),
            new PropertyMetadata(false, OnTextPropsChanged));

    public string OriginalText
    {
        get => (string)GetValue(OriginalTextProperty);
        set => SetValue(OriginalTextProperty, value);
    }

    public string UpdatedText
    {
        get => (string)GetValue(UpdatedTextProperty);
        set => SetValue(UpdatedTextProperty, value);
    }

    public bool HasConflict
    {
        get => (bool)GetValue(HasConflictProperty);
        set => SetValue(HasConflictProperty, value);
    }

    public DiffTextBlock()
    {
        Loaded += (_, _) => RebuildInlines();
        DataContextChanged += (_, _) => RebuildInlines();
    }

    private static void OnTextPropsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DiffTextBlock tb) tb.RebuildInlines();
    }

    public void RebuildInlines()
    {
        Inlines.Clear();
        string orig = OriginalText ?? string.Empty;
        string upd = UpdatedText ?? string.Empty;

        if (HasConflict)
        {
            var run = new Run(upd) { FontWeight = FontWeights.SemiBold };
            run.SetResourceReference(TextElement.ForegroundProperty, "DangerFgBrush");
            Inlines.Add(run);
            return;
        }

        var segments = DiffHelper.ComputeNewNameDiff(orig, upd);
        foreach (var seg in segments)
        {
            var run = new Run(seg.Text);
            if (seg.Kind == DiffSegmentKind.Added)
            {
                run.FontWeight = FontWeights.SemiBold;
                run.SetResourceReference(TextElement.BackgroundProperty, "DiffAddedBgBrush");
                run.SetResourceReference(TextElement.ForegroundProperty, "DiffAddedFgBrush");
            }
            Inlines.Add(run);
        }
    }
}
