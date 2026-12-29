using Microsoft.Maui.Layouts;

namespace Puzzle2048.App.Controls;

/// <summary>
/// Shows its one child whole, without scrolling: as large as the space allows and never larger. It measures the child
/// at the player's own text size, so big system text makes everything a little smaller instead of cutting it off.
/// </summary>
public class FitLayout : Layout
{
    /// <summary>The narrowest and widest the child is laid out before scaling.</summary>
    public double NarrowestWidth { get; set; } = 340;
    public double WidestWidth { get; set; } = 480;

    public double LargestScale { get; set; } = 1.5;

    protected override ILayoutManager CreateLayoutManager() => new Manager(this);

    private sealed class Manager(FitLayout layout) : ILayoutManager
    {
        private const double SmallestScale = 0.4;
        private double _scale = 1;

        public Size Measure(double width, double height)
        {
            if (layout.Children.Count == 0 || double.IsInfinity(width))
                return Size.Zero;

            double low = SmallestScale, high = Math.Max(SmallestScale, Math.Min(layout.LargestScale, width / layout.NarrowestWidth));
            if (double.IsInfinity(height) || Fits(high))
            {
                low = high;
            }
            else
            {
                for (int i = 0; i < 7; i++)
                {
                    double middle = (low + high) / 2;
                    if (Fits(middle))
                        low = middle;
                    else
                        high = middle;
                }
            }

            _scale = low;
            Size child = MeasureAt(low);
            return new Size(width, double.IsInfinity(height) ? child.Height * low : height);

            bool Fits(double scale) => MeasureAt(scale).Height * scale <= height;
            Size MeasureAt(double scale) => layout.Children[0].Measure(ChildWidth(width, scale), double.PositiveInfinity);
        }

        public Size ArrangeChildren(Rect bounds)
        {
            if (layout.Children.Count == 0)
                return bounds.Size;

            IView child = layout.Children[0];
            double width = ChildWidth(bounds.Width, _scale), height = child.DesiredSize.Height;
            child.Arrange(new Rect(
                bounds.X + (bounds.Width - width * _scale) / 2,
                bounds.Y + Math.Max(0, (bounds.Height - height * _scale) / 2),
                width, height));

            // Scaled from its top left corner, so the place it was given stays right
            if (child is VisualElement element)
            {
                element.AnchorX = 0;
                element.AnchorY = 0;
                element.Scale = _scale;
            }
            return bounds.Size;
        }

        // A child made smaller may use more of the width, which leaves room for big text
        private double ChildWidth(double width, double scale) =>
            Math.Min(layout.WidestWidth / Math.Min(1, scale), width / scale);
    }
}
