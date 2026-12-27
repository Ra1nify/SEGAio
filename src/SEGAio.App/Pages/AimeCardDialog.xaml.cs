using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;

namespace SEGAio.Pages;

/// <summary>
/// </summary>
public sealed partial class AimeCardDialog : ContentDialog
{
    public AimeCardDialog()
    {
        InitializeComponent();
        UpdateReady();
    }

    /// <summary>
    /// </summary>
    public static async Task<(string FelicaGen, string AimeGen)?> ShowAsync(
        Microsoft.UI.Xaml.XamlRoot xamlRoot, string currentFelicaGen, string currentAimeGen)
    {
        var dialog = new AimeCardDialog { XamlRoot = xamlRoot };
        dialog.FelicaToggle.IsOn = currentFelicaGen == "1";
        dialog.AimeToggle.IsOn = currentAimeGen != "0";

        var result = await dialog.ShowAsync();
        return result == ContentDialogResult.Primary
            ? (dialog.FelicaToggle.IsOn ? "1" : "0", dialog.AimeToggle.IsOn ? "1" : "0")
            : null;
    }

    private static bool IsValidCardNumber(string text)
    {
        if (text.Length != 20) return false;
        foreach (var ch in text)
        {
            if (ch < '0' || ch > '9') return false;
        }
        return true;
    }

    private void OnFieldTextChanged(object sender, TextChangedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        UpdateReady();
    }

    private void UpdateReady()
    {
        IsPrimaryButtonEnabled =
            NameBox.Text.Length > 0 &&
            IsValidCardNumber(CardBox.Text) &&
            PathBox.Text.Length > 0;
    }

    private async void OnPickFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, App.WindowHandle);
            picker.SuggestedStartLocation = PickerLocationId.ComputerFolder;
            picker.FileTypeFilter.Add("*");
            var folder = await picker.PickSingleFolderAsync();
            if (folder is not null) PathBox.Text = folder.Path;
        }
        catch
        {
        }
    }

    private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        try
        {
            var fp = Path.Combine(PathBox.Text, NameBox.Text + ".txt");
            var dir = Path.GetDirectoryName(fp);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(fp, CardBox.Text);
        }
        catch (Exception ex)
        {
            args.Cancel = true;
            ErrorText.Text = ex.Message;
            ErrorText.Visibility = Visibility.Visible;
        }
    }
}
