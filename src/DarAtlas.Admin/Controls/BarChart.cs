using System.Globalization;
using System.Windows;
using System.Windows.Media;
using DarAtlas.Admin.Infrastructure;

namespace DarAtlas.Admin.Controls;

/// <summary>
/// Small bar chart drawn directly with a DrawingContext: no chart library, no animation,
/// the last bar (current period) in terracotta.
/// </summary>
public class BarChart : FrameworkElement
{
    private IReadOnlyList<(string Label, double Value)> _data = Array.Empty<(string, double)>();
    private Func<double, string> _format = v => v.ToString("N0", CultureInfo.CurrentCulture);
    private int _highlight = -1;

    private static readonly Typeface Sans = new("Segoe UI");
    private static readonly Typeface SansBold = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    public BarChart()
    {
        MinHeight = 160;
    }

    public void SetData(IReadOnlyList<(string Label, double Value)> data, Func<double, string>? format = null, int highlightIndex = -1)
    {
        _data = data;
        if (format is not null) _format = format;
        _highlight = highlightIndex < 0 ? data.Count - 1 : highlightIndex;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var w = ActualWidth;
        var h = ActualHeight;
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        if (_data.Count == 0 || w < 40 || h < 60) return;

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        const double labelBand = 22;
        const double valueBand = 18;
        var chartH = h - labelBand - valueBand;
        var max = Math.Max(1, _data.Max(d => d.Value));
        var slot = w / _data.Count;
        var barW = Math.Min(46, slot * 0.56);

        var rulePen = new Pen(Palette.Rule, 1);
        rulePen.Freeze();
        var basePen = new Pen(Palette.Ink, 1);
        basePen.Freeze();

        // light guide lines at 50% and 100%
        foreach (var f in new[] { 0.5, 1.0 })
        {
            var y = Math.Round(valueBand + chartH * (1 - f)) + 0.5;
            dc.DrawLine(rulePen, new Point(0, y), new Point(w, y));
        }

        for (var i = 0; i < _data.Count; i++)
        {
            var (label, value) = _data[i];
            var barH = Math.Max(value > 0 ? 2 : 0, chartH * value / max);
            var x = slot * i + (slot - barW) / 2;
            var y = valueBand + chartH - barH;
            var brush = i == _highlight ? Palette.Accent : Palette.Ink;
            dc.DrawRectangle(brush, null, new Rect(x, y, barW, barH));

            var valueText = new FormattedText(_format(value), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                i == _highlight ? SansBold : Sans, 11, i == _highlight ? Palette.Accent : Palette.Muted, dpi);
            dc.DrawText(valueText, new Point(x + barW / 2 - valueText.Width / 2, y - valueText.Height - 2));

            var labelText = new FormattedText(label, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                Sans, 11, Palette.Muted, dpi);
            dc.DrawText(labelText, new Point(slot * i + slot / 2 - labelText.Width / 2, valueBand + chartH + 5));
        }

        var baseY = Math.Round(valueBand + chartH) + 0.5;
        dc.DrawLine(basePen, new Point(0, baseY), new Point(w, baseY));
    }
}
