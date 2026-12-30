using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace BssOverlay;

/// <summary>
/// Tekst som i Bee Swarm Simulator: hvid med mørk kant. Skriften er Overpass (SIL Open Font License), som er tegnet efter samme vejskilte-skrift som spillets.
/// </summary>
public class Outlined : FrameworkElement
{
    /// <summary>Skriften ligger inde i programmet, så den virker på alle pc'er.</summary>
    public static readonly FontFamily Bss = new(new Uri("pack://application:,,,/"), "./fonts/#Overpass, Segoe UI");
    private static readonly Brush Ink = Tile.Frozen(0x26, 0x2B, 0x30);

    private readonly double _size, _edge;
    private readonly Typeface _face;
    private readonly Pen _pen;
    private string _text = "";
    private Geometry? _shape;
    private double _width, _scale = 1;

    public Outlined(string text, double size, FontWeight? weight = null, double edge = 0.2) : this(text, size, weight, edge, Ink) { }

    protected Outlined(string text, double size, FontWeight? weight, double edge, Brush around)
    {
        _text = text; _size = size; _edge = size * edge;
        _face = new Typeface(Bss, FontStyles.Normal, weight ?? FontWeights.Bold, FontStretches.Normal);
        _pen = new Pen(around, _edge) { LineJoin = PenLineJoin.Round }; if (_pen.CanFreeze && around.IsFrozen) _pen.Freeze();
        IsHitTestVisible = false;
    }

    /// <summary>Selve bogstavernes farve.</summary>
    public Brush Paint { get; init; } = Brushes.White;

    public string Text
    {
        get => _text;
        set { if (_text == value) return; _text = value; InvalidateMeasure(); InvalidateVisual(); }
    }

    protected override Size MeasureOverride(Size room)
    {
        var t = new FormattedText(_text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, _face, _size, Brushes.White, 1);
        _shape = t.BuildGeometry(new Point(_edge / 2, 0)); _shape.Freeze();
        _width = t.WidthIncludingTrailingWhitespace + _edge;
        // Er der ikke plads, bliver teksten mindre i stedet for at blive skåret af.
        _scale = room.Width < _width && _width > 0 ? room.Width / _width : 1;
        return new Size(_width * _scale, t.Height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (_shape is null) return;
        dc.PushTransform(new MatrixTransform(_scale, 0, 0, _scale, (RenderSize.Width - _width * _scale) / 2, RenderSize.Height * (1 - _scale) / 2));
        dc.DrawGeometry(null, _pen, _shape);
        dc.DrawGeometry(Paint, null, _shape);
        dc.Pop();
    }
}

/// <summary>Samme skrift i menuen, hvor farven følger temaet: hvid med mørk kant, men mørk med hvid kant i det hvide tema.</summary>
public sealed class MenuText : Outlined
{
    public MenuText(string text, double size, FontWeight? weight = null, double edge = 0.2) : base(text, size, weight, edge, Theme.TextEdge) => Paint = Theme.Text;
}
