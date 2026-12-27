using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace SEGAio.Services;

internal static class ThemeBrushes
{
    public static Brush Get(string key)
    {
        if (Application.Current.Resources.TryGetValue(key, out var value))
        {
            return value switch
            {
                Brush brush => brush,
                Windows.UI.Color color => new SolidColorBrush(color),
                _ => new SolidColorBrush(Colors.Gray),
            };
        }
        return new SolidColorBrush(Colors.Gray);
    }
}
