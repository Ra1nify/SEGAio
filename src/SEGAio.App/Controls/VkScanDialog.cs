using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace SEGAio.Controls;

/// <summary>
/// </summary>
public static class VkScanDialog
{
    private static bool _isShowing;

    private static readonly Dictionary<int, string> SpecialNames = new()
    {
        [0x08] = "Backspace",
        [0x09] = "Tab",
        [0x0D] = "Enter",
        [0x14] = "Caps Lock",
        [0x1B] = "Esc",
        [0x20] = "Space",
        [0x21] = "Page Up",
        [0x22] = "Page Down",
        [0x23] = "End",
        [0x24] = "Home",
        [0x25] = "Left",
        [0x26] = "Up",
        [0x27] = "Right",
        [0x28] = "Down",
        [0x2C] = "Print Screen",
        [0x5B] = "L-Win",
        [0x5C] = "R-Win",
        [0x5D] = "Menu Key",
        [0x70] = "F1",
        [0x71] = "F2",
        [0x72] = "F3",
        [0x73] = "F4",
        [0x74] = "F5",
        [0x75] = "F6",
        [0x76] = "F7",
        [0x77] = "F8",
        [0x78] = "F9",
        [0x79] = "F10",
        [0x7A] = "F11",
        [0x7B] = "F12",
        [0xA0] = "L-Shift",
        [0xA1] = "R-Shift",
        [0xA2] = "L-Ctrl",
        [0xA3] = "R-Ctrl",
        [0xA4] = "L-Alt",
        [0xA5] = "R-Alt",
        [0xAD] = "Mute",
        [0xAE] = "Vol Down",
        [0xAF] = "Vol Up",
        [0xB0] = "Next Track",
        [0xB1] = "Prev Track",
        [0xB2] = "Stop",
        [0xB3] = "Play/Pause",
        [0xBA] = "; :",
        [0xBB] = "= +",
        [0xBC] = ", <",
        [0xBD] = "- _",
        [0xBE] = ". >",
        [0xBF] = "/ ?",
        [0xC0] = "` ~",
        [0xDB] = "[ {",
        [0xDC] = "\\ |",
        [0xDD] = "] }",
        [0xDE] = "' \"",
    };

    public static async Task<string?> ShowAsync(XamlRoot xamlRoot)
    {
        ArgumentNullException.ThrowIfNull(xamlRoot);
        if (_isShowing) return null;
        _isShowing = true;

        string? result = null;
        var isHandled = false;

        var hint = new TextBlock
        {
            Text = "请按下任意键进行绑定（Esc 取消）",
            TextWrapping = TextWrapping.Wrap,
        };
        var preview = new TextBlock
        {
            Text = "尚未捕获按键",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
        };
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(hint);
        content.Children.Add(preview);

        var dialog = new ContentDialog
        {
            Title = "按下任意键",
            Content = content,
            XamlRoot = xamlRoot,
            CloseButtonText = "取消",
            DefaultButton = ContentDialogButton.Close,
        };

        UIElement? host = xamlRoot.Content as UIElement;
        KeyEventHandler handler = null!;
        handler = (_, args) =>
        {
            if (isHandled) return;
            if (args.Key == VirtualKey.Escape)
            {
                isHandled = true;
                result = null;
                args.Handled = true;
                dialog.Hide();
                return;
            }
            if (args.Key == VirtualKey.None) return;

            isHandled = true;
            args.Handled = true;
            var vk = (int)args.Key;
            result = FormatVk(vk);
            preview.Text = DisplayName(vk) is { } name ? $"{result} ({name})" : result;
            dialog.Hide();
        };

        try
        {
            dialog.PreviewKeyDown += handler;
            dialog.KeyDown += handler;
            host?.AddHandler(UIElement.KeyDownEvent, handler, handledEventsToo: true);
            await dialog.ShowAsync();
            return result;
        }
        catch
        {
            return null;
        }
        finally
        {
            dialog.PreviewKeyDown -= handler;
            dialog.KeyDown -= handler;
            host?.RemoveHandler(UIElement.KeyDownEvent, handler);
            _isShowing = false;
        }
    }

    private static string FormatVk(int vk) => $"0x{vk:X2}";

    private static string? DisplayName(int vk)
    {
        if (SpecialNames.TryGetValue(vk, out var name)) return name;
        if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A)) return ((char)vk).ToString();
        return null;
    }
}
