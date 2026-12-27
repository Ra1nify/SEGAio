using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace SEGAio.Services;

/// <summary>主题资源取笔刷：WinUI 同一语义名可能是 Brush 也可能是 Color，统一兼容。</summary>
internal static class ThemeBrushes
{
    public static Brush Get(string key)
    {
        var value = Application.Current.Resources[key];
        return value switch
        {
            Brush brush => brush,
            Windows.UI.Color color => new SolidColorBrush(color),
            _ => new SolidColorBrush(Colors.Gray),
        };
    }
}
