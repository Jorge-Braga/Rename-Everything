using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RenameEverything.UI;

/// <summary>
/// Desenha bandeiras vetoriais nítidas em qualquer escala de DPI (o Windows não renderiza emojis de bandeira coloridos).
/// </summary>
public static class FlagIcons
{
    public static UIElement Create(string langCode, double width = 22, double height = 15)
    {
        var canvas = new Canvas { Width = width, Height = height, ClipToBounds = true };

        void Rect(double x, double y, double w, double h, string hex)
        {
            var r = new Rectangle { Width = w, Height = h, Fill = Brush(hex) };
            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, y);
            canvas.Children.Add(r);
        }

        switch (langCode)
        {
            case "pt-BR":
                Rect(0, 0, width, height, "#009C3B");
                var diamond = new Polygon
                {
                    Fill = Brush("#FFDF00"),
                    Points = new PointCollection
                    {
                        new Point(width * 0.5, height * 0.12),
                        new Point(width * 0.88, height * 0.5),
                        new Point(width * 0.5, height * 0.88),
                        new Point(width * 0.12, height * 0.5)
                    }
                };
                canvas.Children.Add(diamond);
                var globe = new Ellipse { Width = height * 0.48, Height = height * 0.48, Fill = Brush("#002776") };
                Canvas.SetLeft(globe, (width - globe.Width) / 2);
                Canvas.SetTop(globe, (height - globe.Height) / 2);
                canvas.Children.Add(globe);
                Rect(width * 0.34, height * 0.47, width * 0.32, height * 0.09, "#FFFFFF");
                break;

            case "en":
                Rect(0, 0, width, height, "#FFFFFF");
                double stripeH = height / 7.0;
                for (int i = 0; i < 7; i += 2)
                    Rect(0, i * stripeH, width, stripeH, "#B22234");
                Rect(0, 0, width * 0.45, height * 0.55, "#3C3B6E");
                break;

            case "es":
                Rect(0, 0, width, height * 0.25, "#AA151B");
                Rect(0, height * 0.25, width, height * 0.50, "#F1BF00");
                Rect(0, height * 0.75, width, height * 0.25, "#AA151B");
                break;

            case "it":
                Rect(0, 0, width / 3.0, height, "#009246");
                Rect(width / 3.0, 0, width / 3.0, height, "#FFFFFF");
                Rect(2 * width / 3.0, 0, width / 3.0, height, "#CE2B37");
                break;

            case "fr":
                Rect(0, 0, width / 3.0, height, "#002395");
                Rect(width / 3.0, 0, width / 3.0, height, "#FFFFFF");
                Rect(2 * width / 3.0, 0, width / 3.0, height, "#ED2939");
                break;

            case "zh":
                Rect(0, 0, width, height, "#DE2910");
                var bigStar = new Ellipse { Width = height * 0.28, Height = height * 0.28, Fill = Brush("#FFDE00") };
                Canvas.SetLeft(bigStar, width * 0.12);
                Canvas.SetTop(bigStar, height * 0.18);
                canvas.Children.Add(bigStar);
                double[,] pts = { { 0.38, 0.12 }, { 0.45, 0.26 }, { 0.45, 0.43 }, { 0.38, 0.56 } };
                for (int i = 0; i < 4; i++)
                {
                    var s = new Ellipse { Width = 2.2, Height = 2.2, Fill = Brush("#FFDE00") };
                    Canvas.SetLeft(s, width * pts[i, 0]);
                    Canvas.SetTop(s, height * pts[i, 1]);
                    canvas.Children.Add(s);
                }
                break;
        }

        return new Border
        {
            CornerRadius = new CornerRadius(2.5),
            BorderBrush = new SolidColorBrush(Color.FromArgb(70, 128, 128, 128)),
            BorderThickness = new Thickness(0.6),
            ClipToBounds = true,
            Child = canvas
        };
    }

    private static SolidColorBrush Brush(string hex)
        => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
}
