using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using FontFamily = System.Windows.Media.FontFamily;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace FloatingClockOverlay;

// A single line of text with adjustable letter spacing (WPF's TextBlock has none).
// With zero spacing the string is drawn whole so scripts that join letters shape correctly.
public class SpacedText : FrameworkElement
{
    private string _text = "";
    private FontFamily _family = new("Segoe UI");
    private FontWeight _weight = FontWeights.Normal;
    private double _size = 42;
    private double _spacing;
    private Brush _brush = System.Windows.Media.Brushes.White;

    public string Text { get => _text; set { if (_text != value) { _text = value; InvalidateMeasure(); InvalidateVisual(); } } }
    public Brush Foreground { get => _brush; set { _brush = value; InvalidateVisual(); } }

    public void SetFont(FontFamily family, FontWeight weight, double size, double spacing)
    {
        _family = family; _weight = weight; _size = size; _spacing = spacing;
        InvalidateMeasure();
        InvalidateVisual();
    }

    private List<FormattedText> Pieces()
    {
        var typeface = new Typeface(_family, FontStyles.Normal, _weight, FontStretches.Normal);
        double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        FormattedText Make(string s) => new(s, CultureInfo.CurrentCulture, System.Windows.FlowDirection.LeftToRight, typeface, _size, _brush, dip);

        if (Math.Abs(_spacing) < 0.01) return new() { Make(_text) };
        var list = new List<FormattedText>();
        var e = StringInfo.GetTextElementEnumerator(_text);
        while (e.MoveNext()) list.Add(Make(e.GetTextElement()));
        return list;
    }

    private (double width, double height) Extent(List<FormattedText> pieces)
    {
        double w = pieces.Sum(p => p.WidthIncludingTrailingWhitespace) + _spacing * Math.Max(0, pieces.Count - 1);
        double h = pieces.Count == 0 ? _size : pieces.Max(p => p.Height);
        return (Math.Max(0, w), h);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var (w, h) = Extent(Pieces());
        return new Size(w, h);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var pieces = Pieces();
        var (w, _) = Extent(pieces);
        double x = Math.Max(0, (ActualWidth - w) / 2);
        foreach (var p in pieces)
        {
            dc.DrawText(p, new Point(x, 0));
            x += p.WidthIncludingTrailingWhitespace + _spacing;
        }
    }
}
