using System;
using System.Globalization;
using System.Windows.Data;

namespace ScreenShotsSorter;

/// <summary>
/// Keeps the scrollbar thumb from shrinking below ~22% of the track, however long the list gets.
/// It only changes how long the thumb is drawn; scrolling still covers the whole list.
/// </summary>
public sealed class MinThumbViewport : IMultiValueConverter
{
    const double MinRatio = 0.22;

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 3 || values[0] is not double viewport || values[1] is not double max || values[2] is not double min)
            return values.Length > 0 && values[0] is double v ? v : 0.0;

        double range = Math.Max(0, max - min);
        return Math.Max(viewport, MinRatio * range / (1 - MinRatio));
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
