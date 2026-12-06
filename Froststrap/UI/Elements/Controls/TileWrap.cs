using Avalonia;
using Avalonia.Controls;

namespace Froststrap.UI.Elements.Controls;

/// <summary>
/// Wraps children into rows that use the full width, so a short row does not leave an empty band.
/// </summary>
public class TileWrap : Panel
{
    public static readonly StyledProperty<double> MinItemWidthProperty =
        AvaloniaProperty.Register<TileWrap, double>(nameof(MinItemWidth), 160);

    public static readonly StyledProperty<double> GapProperty =
        AvaloniaProperty.Register<TileWrap, double>(nameof(Gap), 8);

    static TileWrap()
    {
        AffectsMeasure<TileWrap>(MinItemWidthProperty, GapProperty);
    }

    public double MinItemWidth
    {
        get => GetValue(MinItemWidthProperty);
        set => SetValue(MinItemWidthProperty, value);
    }

    public double Gap
    {
        get => GetValue(GapProperty);
        set => SetValue(GapProperty, value);
    }

    protected override Size MeasureOverride(Size available)
    {
        var width = double.IsInfinity(available.Width) || available.Width < 1 ? Math.Max(1, MinItemWidth) : available.Width;
        var columns = ColumnCount(width);
        var height = Layout(ItemWidth(width, columns), columns, arrange: false);
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var columns = ColumnCount(finalSize.Width);
        Layout(ItemWidth(finalSize.Width, columns), columns, arrange: true);
        return finalSize;
    }

    private int ColumnCount(double width)
    {
        var min = Math.Max(1, MinItemWidth);
        var gap = Math.Max(0, Gap);
        if (width <= min)
            return 1;
        return Math.Max(1, (int)Math.Floor((width + gap) / (min + gap)));
    }

    private double ItemWidth(double width, int columns)
    {
        var gap = Math.Max(0, Gap);
        return Math.Max(1, (width - gap * Math.Max(0, columns - 1)) / columns);
    }

    private double Layout(double itemWidth, int columns, bool arrange)
    {
        var gap = Math.Max(0, Gap);
        double y = 0;
        var index = 0;
        while (index < Children.Count)
        {
            var count = Math.Min(columns, Children.Count - index);
            double rowHeight = 0;
            for (var i = 0; i < count; i++)
            {
                var child = Children[index + i];
                child.Measure(new Size(itemWidth, double.PositiveInfinity));
                rowHeight = Math.Max(rowHeight, child.DesiredSize.Height);
            }

            if (arrange)
            {
                for (var i = 0; i < count; i++)
                    Children[index + i].Arrange(new Rect(i * (itemWidth + gap), y, itemWidth, rowHeight));
            }

            y += rowHeight;
            index += count;
            if (index < Children.Count)
                y += gap;
        }

        return y;
    }
}
