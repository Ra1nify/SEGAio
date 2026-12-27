using System.ComponentModel;
using System.Diagnostics;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using SEGAio.Controls;
using SEGAio.Models;
using SEGAio.Services;
using SEGAio.ViewModels;
using Windows.Storage.Pickers;
using Windows.System;

namespace SEGAio.Pages;

/// <summary>
/// </summary>
public sealed partial class ConfigPage : Page
{
    private sealed record RowEntry(CatalogField Field, FrameworkElement Row);

    private readonly Dictionary<string, List<RowEntry>> _rowsBySection = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Border> _cardBySection = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Microsoft.UI.Xaml.Shapes.Ellipse> _anchorDots = new(StringComparer.OrdinalIgnoreCase);

    private Button? _rsDownloadButton;
    private ProgressRing? _rsProgressRing;
    private TextBlock? _rsProgressText;
    private TextBlock? _rsVersionText;
    private ComboBox? _rsDeviceCombo;

    public ConfigPage(ConfigViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ViewModel.Projects.CollectionChanged += (_, _) => RefreshProjectList();
        ViewModel.FeedbackRequested += (title, message, success) => ShowFeedback(title, message, success);
        ViewModel.FieldValuesChanged += OnViewModelFieldValuesChanged;

        var saveAccelerator = new KeyboardAccelerator
        {
            Modifiers = VirtualKeyModifiers.Control,
            Key = VirtualKey.S,
        };
        saveAccelerator.Invoked += (sender, args) =>
        {
            _ = sender;
            if (ViewModel.IsDetailOpen && !ViewModel.IsSaving)
            {
                args.Handled = true;
                _ = ViewModel.SaveCurrentAsync();
            }
        };
        KeyboardAccelerators.Add(saveAccelerator);
    }

    public ConfigViewModel ViewModel { get; }


    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.InitializeAsync();
        }
        catch
        {
        }
        RefreshProjectList();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(ConfigViewModel.IsDetailOpen):
                ListPanel.Visibility = ViewModel.IsDetailOpen ? Visibility.Collapsed : Visibility.Visible;
                DetailPanel.Visibility = ViewModel.IsDetailOpen ? Visibility.Visible : Visibility.Collapsed;
                break;
            case nameof(ConfigViewModel.IsSaving):
                SaveButton.IsEnabled = !ViewModel.IsSaving;
                SaveRing.Visibility = ViewModel.IsSaving ? Visibility.Visible : Visibility.Collapsed;
                break;
            case nameof(ConfigViewModel.DetailTitle):
                DetailTitleText.Text = ViewModel.DetailTitle;
                break;
            case nameof(ConfigViewModel.BottomPathText):
                BottomPathButton.Content = ViewModel.BottomPathText;
                break;
            case nameof(ConfigViewModel.BottomRightText):
                BottomRightText.Text = ViewModel.BottomRightText;
                break;
            case nameof(ConfigViewModel.IsRsDownloading):
                SyncRsDownloadUi();
                break;
            case nameof(ConfigViewModel.RsDownloadProgress):
                if (_rsProgressText is not null)
                    _rsProgressText.Text = $"{ViewModel.RsDownloadProgress}%";
                break;
        }
    }

    private void OnViewModelFieldValuesChanged()
    {
        RefreshVisibility();
        UpdateDirtyUi();
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e) => UpdateAnchorVisibility();

    private void UpdateAnchorVisibility()
    {
        AnchorPanel.Visibility = DetailPanel.Visibility == Visibility.Visible && ActualWidth >= 900
            ? Visibility.Visible
            : Visibility.Collapsed;
    }


    private void ShowFeedback(string title, string message, bool success = true)
    {
        FeedbackBar.Severity = success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        FeedbackBar.Title = title;
        FeedbackBar.Message = message;
        FeedbackBar.IsOpen = true;
    }


    private void RefreshProjectList()
    {
        ProjectListHost.Children.Clear();
        EmptyHost.Visibility = ViewModel.IsEmpty ? Visibility.Visible : Visibility.Collapsed;
        foreach (var project in ViewModel.Projects)
        {
            ProjectListHost.Children.Add(BuildProjectRow(project));
        }
    }

    private FrameworkElement BuildProjectRow(Project project)
    {
        var card = new Border
        {
            Background = ThemeBrushes.Get("CardBackgroundFillColorDefault"),
            BorderBrush = ThemeBrushes.Get("CardStrokeColorDefault"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Margin = new Thickness(0, 0, 0, 8),
        };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var main = new Button
        {
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(16, 10, 16, 10),
        };
        var textStack = new StackPanel { Spacing = 2 };
        textStack.Children.Add(new TextBlock
        {
            Text = project.Name,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });
        textStack.Children.Add(new TextBlock
        {
            Text = $"{project.Type.ToUpperInvariant()} | {project.Path}",
            Foreground = ThemeBrushes.Get("TextFillColorSecondaryBrush"),
            FontSize = 12,
        });
        main.Content = textStack;
        Grid.SetColumn(main, 0);
        main.Click += async (_, _) => await OpenProjectDetailAsync(project);
        grid.Children.Add(main);

        var menuButton = new Button
        {
            Content = "…",
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            Width = 36,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(menuButton, 1);
        menuButton.Click += async (_, _) => await ShowProjectMenuAsync(project, menuButton);
        grid.Children.Add(menuButton);

        card.Child = grid;
        return card;
    }

    private async Task ShowProjectMenuAsync(Project project, Button anchor)
    {
        var labels = await ViewModel.GetProjectMenuLabelsAsync(project);

        var flyout = new MenuFlyout();
        flyout.Items.Add(MenuItem("删除", () => _ = DeleteProjectAsync(project)));
        flyout.Items.Add(MenuItem("重设为默认值", () => _ = ResetProjectAsync(project)));
        flyout.Items.Add(MenuItem(project.IsGlobalRelative ? "切换为绝对路径" : "切换为相对路径",
            () => _ = ViewModel.ToggleRelativeAsync(project)));
        flyout.Items.Add(MenuItem("重跑 Setup（覆盖）", () => _ = RunSetupAsync(project)));
        flyout.Items.Add(MenuItem(labels.SilentLabel, () => _ = ViewModel.ToggleSilentAsync(project)));
        flyout.Items.Add(MenuItem(labels.RevealerLabel, () => _ = ViewModel.ToggleAutoRevealerAsync(project)));
        flyout.ShowAt(anchor);
    }

    private static MenuFlyoutItem MenuItem(string text, Action onClick)
    {
        var item = new MenuFlyoutItem { Text = text };
        item.Click += (_, _) => onClick();
        return item;
    }

    private async Task DeleteProjectAsync(Project project)
    {
        var check = new CheckBox { Content = "BTW Delete binded segatools.ini" };
        var content = new StackPanel { Spacing = 16 };
        content.Children.Add(new TextBlock { Text = $"Sure about deleting \"{project.Name}\" " });
        content.Children.Add(check);
        var dialog = MakeDialog("Confirm Deleting?", content,
            primary: "Confirm Deleting", close: "Cancel");
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        await ViewModel.DeleteProjectAsync(project, check.IsChecked == true);
    }

    private async Task ResetProjectAsync(Project project)
    {
        var dialog = MakeDialog("Reset to Default",
            new TextBlock { Text = "This will OVERWRITE segatools.ini with the default template. Continue?" },
            primary: "Overwrite", close: "Cancel");
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        if (await ViewModel.ResetProjectAsync(project))
            BuildFields();
    }

    private async Task RunSetupAsync(Project project)
    {
        var dialog = MakeDialog("重跑 Setup（覆盖）",
            new TextBlock { Text = "将全量覆盖目标目录中的文件，包括 segatools.ini 与 dll/inject 文件。Continue?" },
            primary: "Overwrite", close: "Cancel");
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        if (await ViewModel.RunSetupAsync(project))
            BuildFields();
    }


    private async Task OpenProjectDetailAsync(Project project)
    {
        SearchBox.Text = "";
        await ViewModel.OpenProjectAsync(project);
        BuildFields();
        SearchBox.ItemsSource = BuildSearchSuggestions("");
        SyncSearchTrailingIcon();
        UpdateAnchorVisibility();
    }

    private async Task OpenTestDetailAsync(string type)
    {
        SearchBox.Text = "";
        await ViewModel.OpenTestAsync(type);
        BuildFields();
        SearchBox.ItemsSource = BuildSearchSuggestions("");
        SyncSearchTrailingIcon();
        UpdateAnchorVisibility();
    }

    private void BuildFields()
    {
        FieldsHost.Children.Clear();
        AnchorHost.Children.Clear();
        _rowsBySection.Clear();
        _cardBySection.Clear();
        _anchorDots.Clear();
        _rsDownloadButton = null;
        _rsProgressRing = null;
        _rsProgressText = null;
        _rsVersionText = null;
        _rsDeviceCombo = null;

        var ctx = ViewModel.RowContext;

        foreach (var section in ViewModel.Sections)
        {
            var entries = new List<RowEntry>();
            var rowsStack = new StackPanel { Spacing = 4 };

            var gridFields = section.Fields
                .Where(e => e.Field.Def.Kind == FieldKind.GridVk)
                .ToList();

            foreach (var entry in section.Fields)
            {
                if (entry.Field.Def.Kind == FieldKind.GridVk) continue;
                var row = FieldRowFactory.CreateRow(entry.Field, entry.State, ctx);
                entries.Add(new RowEntry(entry.Field, row));
                rowsStack.Children.Add(row);
            }

            if (gridFields.Count > 0)
            {
                var grid = FieldRowFactory.CreateGridSection(
                    section.Name,
                    gridFields.Select(e => e.Field).ToList(),
                    key => section.Fields.FirstOrDefault(f => f.Field.Def.Key == key)?.State.Value ?? "",
                    (key, value) =>
                    {
                        var target = section.Fields.FirstOrDefault(f => f.Field.Def.Key == key);
                        target?.State.SetValue(value);
                        RefreshVisibility();
                    },
                    ctx);
                entries.Add(new RowEntry(gridFields[0].Field, grid));
                rowsStack.Children.Add(grid);
            }

            if (section.Name == "aime")
            {
                var createCardButton = new Button
                {
                    Content = "创建卡片",
                    Margin = new Thickness(0, 4, 0, 0),
                };
                createCardButton.Click += async (_, _) =>
                {
                    var felica = section.Fields.FirstOrDefault(f => f.Field.Def.Key == "felicaGen")?.State.Value ?? "";
                    var aime = section.Fields.FirstOrDefault(f => f.Field.Def.Key == "aimeGen")?.State.Value ?? "";
                    var result = await AimeCardDialog.ShowAsync(XamlRoot, felica, aime);
                    if (result is { } r)
                    {
                        section.Fields.FirstOrDefault(f => f.Field.Def.Key == "felicaGen")?.State.SetValue(r.FelicaGen);
                        section.Fields.FirstOrDefault(f => f.Field.Def.Key == "aimeGen")?.State.SetValue(r.AimeGen);
                        RefreshVisibility();
                    }
                };
                rowsStack.Children.Add(createCardButton);
            }

            if (section.Name == "chuniio")
            {
                AppendChuniioPanel(rowsStack);
            }

            _rowsBySection[section.Name] = entries;

            var card = BuildSectionCard(section.Name, rowsStack);
            _cardBySection[section.Name] = card;
            FieldsHost.Children.Add(card);

            var dot = new Microsoft.UI.Xaml.Shapes.Ellipse
            {
                Width = 8, Height = 8, Fill = new SolidColorBrush(Microsoft.UI.Colors.Orange),
                VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed,
            };
            _anchorDots[section.Name] = dot;
            var anchorContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            anchorContent.Children.Add(dot);
            anchorContent.Children.Add(new TextBlock { Text = $"[{section.Name}]", TextTrimming = TextTrimming.CharacterEllipsis });
            var anchorButton = new Button
            {
                Content = anchorContent,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(8, 4, 8, 4),
            };
            var cardCopy = card;
            anchorButton.Click += (_, _) =>
            {
                try { cardCopy.StartBringIntoView(); } catch { }
            };
            AnchorHost.Children.Add(anchorButton);
        }

        RefreshVisibility();
        UpdateDirtyUi();
        SyncChuniioPanel();
    }

    private Border BuildSectionCard(string section, UIElement content)
    {
        var stack = new StackPanel();
        var header = new TextBlock
        {
            Text = $"[{section}]",
            Margin = new Thickness(16, 12, 16, 0),
            FontSize = 16,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        };
        stack.Children.Add(header);
        stack.Children.Add(new Border
        {
            Height = 1,
            Margin = new Thickness(0, 8, 0, 0),
            Background = ThemeBrushes.Get("DividerStrokeColorDefault"),
        });
        var body = new StackPanel { Margin = new Thickness(16, 4, 16, 12), Spacing = 6 };
        body.Children.Add(content);
        stack.Children.Add(body);

        return new Border
        {
            Background = ThemeBrushes.Get("CardBackgroundFillColorDefault"),
            BorderBrush = ThemeBrushes.Get("CardStrokeColorDefault"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Child = stack,
        };
    }

    private void RefreshVisibility()
    {
        foreach (var (section, entries) in _rowsBySection)
        {
            var anyVisible = false;
            foreach (var entry in entries)
            {
                var visible = entry.Row is KeyGridControl
                    ? ViewModel.Sections.FirstOrDefault(s => s.Name == section)?.Fields
                        .Any(f => f.Field.Def.Kind == FieldKind.GridVk &&
                                  ViewModel.IsFieldVisible(section, f.Field)) ?? false
                    : ViewModel.IsFieldVisible(section, entry.Field);
                entry.Row.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
                SetEnabledDeep(entry.Row, ViewModel.IsFieldEnabled(section, entry.Field));
                anyVisible |= visible;
            }
            if (_cardBySection.TryGetValue(section, out var card))
            {
                card.Visibility = ViewModel.SearchKeyword.Length == 0 || anyVisible
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
        }
    }

    private static void SetEnabledDeep(DependencyObject element, bool enabled)
    {
        if (element is Control control) control.IsEnabled = enabled;
        var count = VisualTreeHelper.GetChildrenCount(element);
        for (var i = 0; i < count; i++)
        {
            SetEnabledDeep(VisualTreeHelper.GetChild(element, i), enabled);
        }
    }


    private void OnSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs e)
    {
        ViewModel.SearchKeyword = sender.Text?.Trim() ?? "";
        RefreshVisibility();
        SyncSearchTrailingIcon();
        if (e.Reason == AutoSuggestionBoxTextChangeReason.UserInput)
        {
            sender.ItemsSource = BuildSearchSuggestions(sender.Text);
        }
    }

    private void OnSearchSuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs e)
    {
        var chosen = e.SelectedItem?.ToString() ?? sender.Text?.Trim() ?? "";
        ViewModel.SearchKeyword = chosen;
        RefreshVisibility();
        SyncSearchTrailingIcon(chosen);
    }

    private void OnSearchQuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs e)
    {
        var query = (e.ChosenSuggestion?.ToString() ?? sender.Text)?.Trim() ?? "";
        ViewModel.SearchKeyword = query;
        RefreshVisibility();
        SyncSearchTrailingIcon(query);
    }

    private void OnSearchTrailingClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrEmpty(SearchBox.Text))
        {
            SearchBox.Focus(FocusState.Programmatic);
            return;
        }
        SearchBox.Text = "";
    }

    private void SyncSearchTrailingIcon(string? text = null)
    {
        var hasText = !string.IsNullOrEmpty(text ?? SearchBox.Text);
        SearchTrailingSearchIcon.Visibility = hasText ? Visibility.Collapsed : Visibility.Visible;
        SearchTrailingClearIcon.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
    }

    private List<string> BuildSearchSuggestions(string? input)
    {
        var gameTypeId = ViewModel.GameTypeId;
        var gameType = GameTypes.FindById(gameTypeId);
        var sectionNames = gameType is not null && gameType.Sections.Count > 0
            ? gameType.Sections.Select(s => s.Name).ToList()
            : ViewModel.Sections.Select(s => s.Name).ToList();

        var values = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var section in sectionNames)
        {
            values.Add($"[{section}]");
            foreach (var field in ConfigSectionCatalog.GetFields(section, gameTypeId))
            {
                if (!string.IsNullOrWhiteSpace(field.Def.Label)) values.Add(field.Def.Label);
                if (!string.IsNullOrWhiteSpace(field.Def.Key)) values.Add(field.Def.Key);
            }
        }
        foreach (var key in FieldTooltips.Keys)
        {
            var dot = key.IndexOf('.');
            if (dot <= 0) continue;
            if (sectionNames.Contains(key[..dot], StringComparer.OrdinalIgnoreCase))
                values.Add(key[(dot + 1)..]);
        }

        var keyword = input?.Trim() ?? "";
        return values
            .Where(v => keyword.Length == 0 || v.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            .OrderBy(v => v, StringComparer.OrdinalIgnoreCase)
            .ThenBy(v => v, StringComparer.Ordinal)
            .ToList();
    }

    private void UpdateDirtyUi()
    {
        var dirty = ViewModel.IsDirty;
        DirtyDot.Visibility = dirty ? Visibility.Visible : Visibility.Collapsed;
        DirtyText.Visibility = dirty ? Visibility.Visible : Visibility.Collapsed;
        foreach (var (section, dot) in _anchorDots)
        {
            dot.Visibility = ViewModel.SectionIsDirty(section) ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e) => await ViewModel.SaveCurrentAsync();

    private async Task<bool> ConfirmDiscardIfDirtyAsync()
    {
        if (!ViewModel.IsDirty) return true;
        var dialog = MakeDialog("未保存的修改",
            new TextBlock { Text = "离开前如何处理未保存的修改？" },
            primary: "保存并离开", secondary: "放弃修改", close: "取消");
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Primary)
        {
            await ViewModel.SaveCurrentAsync();
            return !ViewModel.IsDirty;
        }
        return result == ContentDialogResult.Secondary;
    }

    private async void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (await ConfirmDiscardIfDirtyAsync())
        {
            CloseDetail();
        }
    }

    private void CloseDetail()
    {
        ViewModel.CloseDetail();
        RefreshProjectList();
        UpdateAnchorVisibility();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel.IsDirty)
        {
            var dialog = MakeDialog("未保存的修改",
                new TextBlock { Text = "重新加载将放弃未保存的修改，确定继续？" },
                primary: "放弃并重新加载", close: "取消");
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        }
        await ViewModel.LoadFieldsAsync();
        BuildFields();
    }

    private void OnOpenFolderClick(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{ViewModel.DetailPath}\"")
            {
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            ShowFeedback("Unable to open the path", ex.Message, success: false);
        }
    }


    private void AppendChuniioPanel(StackPanel host)
    {
        var panel = new StackPanel { Spacing = 8, Margin = new Thickness(0, 12, 0, 0) };
        panel.Children.Add(new TextBlock
        {
            Text = "chuniio-rs",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });

        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        _rsDownloadButton = new Button { Content = "下载最新" };
        _rsDownloadButton.Click += async (_, _) => await DownloadChuniioRsAsync();
        row.Children.Add(_rsDownloadButton);
        _rsProgressRing = new ProgressRing
        {
            Width = 14, Height = 14, IsActive = true, Visibility = Visibility.Collapsed,
        };
        row.Children.Add(_rsProgressRing);
        _rsProgressText = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed,
        };
        row.Children.Add(_rsProgressText);
        _rsVersionText = new TextBlock { Text = "未下载", VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(_rsVersionText);
        panel.Children.Add(row);

        _rsDeviceCombo = new ComboBox
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            PlaceholderText = "选择设备",
        };
        _rsDeviceCombo.SelectionChanged += (_, _) =>
        {
            if (_rsDeviceCombo.SelectedItem is ComboBoxItem ci && ci.Tag is string label)
                ViewModel.ApplyChuniioDevice(label);
        };
        panel.Children.Add(_rsDeviceCombo);
        host.Children.Add(panel);
    }

    private void SyncChuniioPanel()
    {
        if (_rsDeviceCombo is not null)
        {
            _rsDeviceCombo.Items.Clear();
            foreach (var label in ViewModel.RsDeviceLabels)
            {
                _rsDeviceCombo.Items.Add(new ComboBoxItem { Content = label, Tag = label });
            }
        }
        if (_rsVersionText is not null)
        {
            _rsVersionText.Text = ViewModel.RsVersionText;
        }
    }

    private void SyncRsDownloadUi()
    {
        if (_rsDownloadButton is not null) _rsDownloadButton.IsEnabled = !ViewModel.IsRsDownloading;
        if (_rsProgressRing is not null)
            _rsProgressRing.Visibility = ViewModel.IsRsDownloading ? Visibility.Visible : Visibility.Collapsed;
        if (_rsProgressText is not null)
        {
            _rsProgressText.Visibility = ViewModel.IsRsDownloading ? Visibility.Visible : Visibility.Collapsed;
            _rsProgressText.Text = $"{ViewModel.RsDownloadProgress}%";
        }
    }

    private async Task DownloadChuniioRsAsync()
    {
        await ViewModel.DownloadChuniioRsAsync();
        SyncChuniioPanel();
    }


    private async void OnTestClick(object sender, RoutedEventArgs e)
    {
        var choices = ViewModel.VarietyChoices;
        if (choices.Count == 0)
        {
            ShowFeedback("Failed", "没有可用的游戏种类", success: false);
            return;
        }
        var combo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var (id, label, _) in choices)
        {
            combo.Items.Add(new ComboBoxItem { Content = label, Tag = id });
        }
        combo.SelectedIndex = 0;
        var exportText = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeBrushes.Get("AccentTextFillColorPrimaryBrush"),
            TextWrapping = TextWrapping.Wrap,
        };
        void UpdateExport()
        {
            var id = (combo.SelectedItem as ComboBoxItem)?.Tag as string ?? choices[0].Id;
            exportText.Text = ViewModel.TestExportPath(id);
        }
        combo.SelectionChanged += (_, _) => UpdateExport();
        UpdateExport();

        var content = new StackPanel { Spacing = 8, Width = 400 };
        content.Children.Add(new TextBlock { Text = "VARIETY", FontSize = 12 });
        content.Children.Add(combo);
        content.Children.Add(new TextBlock { Text = "进入后将直接编辑测试配置，保存时导出到：", FontSize = 12 });
        content.Children.Add(exportText);

        var dialog = MakeDialog("Open Test Config", content, primary: "Open", close: "Cancel");
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            var id = (combo.SelectedItem as ComboBoxItem)?.Tag as string;
            if (id is not null)
            {
                try { await OpenTestDetailAsync(id); }
                catch (Exception ex) { ShowFeedback("Failed to open test config", ex.Message, success: false); }
            }
        }
    }


    private ContentDialog MakeDialog(string title, UIElement content,
        string primary = "", string? secondary = null, string close = "")
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = content,
            XamlRoot = XamlRoot,
        };
        if (primary.Length > 0)
        {
            dialog.PrimaryButtonText = primary;
            dialog.DefaultButton = ContentDialogButton.Primary;
        }
        if (secondary is not null) dialog.SecondaryButtonText = secondary;
        if (close.Length > 0) dialog.CloseButtonText = close;
        return dialog;
    }

    private async Task<string?> PickFolderAsync()
    {
        try
        {
            var picker = new FolderPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, App.WindowHandle);
            picker.SuggestedStartLocation = PickerLocationId.ComputerFolder;
            picker.FileTypeFilter.Add("*");
            var folder = await picker.PickSingleFolderAsync();
            return folder?.Path;
        }
        catch
        {
            return null;
        }
    }

    private (StackPanel Panel, TextBox PathBox, ComboBox VarietyCombo, TextBox NameBox,
        CheckBox SetupCheck, TextBlock WarningText) BuildPathFields(
        IReadOnlyList<VarietyChoice> choices, bool withName)
    {
        var panel = new StackPanel { Spacing = 12, Width = 420 };
        var warning = new TextBlock
        {
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.Orange),
            FontSize = 12, Visibility = Visibility.Collapsed,
        };

        panel.Children.Add(new TextBlock { Text = "PATH", FontSize = 12 });
        var pathRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var pathBox = new TextBox { PlaceholderText = "选择游戏目录", Width = 340 };
        var pickButton = new Button { Content = "选择…" };
        pickButton.Click += async (_, _) =>
        {
            var picked = await PickFolderAsync();
            if (picked is not null) pathBox.Text = picked;
        };
        pathRow.Children.Add(pathBox);
        pathRow.Children.Add(pickButton);
        panel.Children.Add(pathRow);
        panel.Children.Add(warning);

        panel.Children.Add(new TextBlock { Text = "VARIETY", FontSize = 12 });
        var varietyCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var (id, label, _) in choices)
        {
            varietyCombo.Items.Add(new ComboBoxItem { Content = label, Tag = id });
        }
        if (varietyCombo.Items.Count > 0) varietyCombo.SelectedIndex = 0;
        panel.Children.Add(varietyCombo);

        TextBox nameBox = null!;
        if (withName)
        {
            panel.Children.Add(new TextBlock { Text = "NAME", FontSize = 12 });
            nameBox = new TextBox { PlaceholderText = "e.g. init" };
            panel.Children.Add(nameBox);
        }

        var setupCheck = new CheckBox
        {
            Content = "Setup 模式（全量覆盖，含 segatools.ini；取消则只补缺失文件）",
            IsChecked = true,
        };
        panel.Children.Add(setupCheck);
        return (panel, pathBox, varietyCombo, nameBox, setupCheck, warning);
    }

    private void SelectVariety(ComboBox combo, string id)
    {
        for (var i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ComboBoxItem item && string.Equals(item.Tag as string, id, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }
    }

    private string SelectedVarietyId(ComboBox combo, string fallback) =>
        (combo.SelectedItem as ComboBoxItem)?.Tag as string ?? fallback;

    private async void OnCreateClick(object sender, RoutedEventArgs e)
    {
        var segatoolsValid = await ViewModel.HasSegatoolsAsync();
        var choices = ViewModel.VarietyChoices;
        var fields = BuildPathFields(choices, withName: true);
        var (panel, pathBox, varietyCombo, nameBox, setupCheck, warningText) = fields;

        var invalidPanel = new StackPanel { Spacing = 8, Visibility = segatoolsValid ? Visibility.Collapsed : Visibility.Visible };
        invalidPanel.Children.Add(new TextBlock
        {
            Text = "segatools.zip 已损坏",
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.Orange),
            FontSize = 12,
        });
        var downloadButton = new Button { Content = "下载 segatools" };
        invalidPanel.Children.Add(downloadButton);
        panel.Children.Add(invalidPanel);

        var dialog = MakeDialog("Create Config", new ScrollViewer { Content = panel },
            primary: "创建", close: "取消");
        dialog.IsPrimaryButtonEnabled = false;

        void RefreshCanCreate()
        {
            dialog.IsPrimaryButtonEnabled =
                segatoolsValid && !string.IsNullOrWhiteSpace(nameBox.Text) && !string.IsNullOrWhiteSpace(pathBox.Text);
        }
        void ApplyDetection()
        {
            var path = pathBox.Text?.Trim() ?? "";
            if (path.Length == 0)
            {
                warningText.Visibility = Visibility.Collapsed;
                return;
            }
            var types = ViewModel.DetectTypes(path);
            if (types.Count == 1)
            {
                SelectVariety(varietyCombo, types[0]);
                warningText.Visibility = Visibility.Collapsed;
            }
            else
            {
                warningText.Text = types.Count > 1 ? "可能存在数据冗余" : "无法读取游戏类型";
                warningText.Visibility = Visibility.Visible;
            }
        }
        pathBox.TextChanged += (_, _) => { ApplyDetection(); RefreshCanCreate(); };
        nameBox.TextChanged += (_, _) => RefreshCanCreate();
        downloadButton.Click += async (_, _) =>
        {
            downloadButton.IsEnabled = false;
            try
            {
                var progress = new Progress<int>(pct => downloadButton.Content = $"下载 segatools {pct}%");
                await ViewModel.DownloadSegatoolsAsync(progress);
                segatoolsValid = true;
                invalidPanel.Visibility = Visibility.Collapsed;
                RefreshCanCreate();
            }
            catch (Exception ex)
            {
                warningText.Text = $"下载失败：{ex.Message}";
                warningText.Visibility = Visibility.Visible;
            }
            finally
            {
                downloadButton.IsEnabled = true;
                downloadButton.Content = segatoolsValid ? "下载 segatools" : "下载 segatools";
            }
        };

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            var nameText = nameBox.Text.Trim();
            var targetPath = pathBox.Text.Trim();
            var type = SelectedVarietyId(varietyCombo, choices[0].Id);
            var setup = setupCheck.IsChecked == true;
            try
            {
                await ViewModel.ExtractVarietyAsync(type, targetPath, setup: setup);
                await ViewModel.EnsureSegatoolsIniAsync(targetPath, type);
            }
            catch (Exception ex)
            {
                warningText.Text = $"Create failed: {ex.Message}";
                warningText.Visibility = Visibility.Visible;
                return;
            }
            try
            {
                await ViewModel.AddProjectAsync(nameText, targetPath, type);
            }
            catch (Exception ex)
            {
                warningText.Text = $"Create failed: {ex.Message}";
                warningText.Visibility = Visibility.Visible;
                return;
            }
            dialog.Hide();
            ShowFeedback("Import successful", "segatools has been installed.");
        };

        await dialog.ShowAsync();
    }

    private async void OnLoadSegatoolsClick(object sender, RoutedEventArgs e)
    {
        var segatoolsValid = await ViewModel.HasSegatoolsAsync();
        var choices = ViewModel.VarietyChoices;
        var fields = BuildPathFields(choices, withName: false);
        var (panel, pathBox, varietyCombo, _, setupCheck, _) = fields;

        var addProjectCheck = new CheckBox
        {
            Content = "同时添加为项目",
            IsChecked = true,
        };
        panel.Children.Add(addProjectCheck);
        if (!segatoolsValid)
        {
            panel.Children.Add(new TextBlock
            {
                Text = "segatools.zip 已损坏",
                Foreground = new SolidColorBrush(Microsoft.UI.Colors.Orange),
                FontSize = 12,
            });
        }

        var dialog = MakeDialog("Import segatools", new ScrollViewer { Content = panel },
            primary: "Import", close: "Cancel");
        dialog.IsPrimaryButtonEnabled = false;
        void RefreshCanImport() =>
            dialog.IsPrimaryButtonEnabled = segatoolsValid && !string.IsNullOrWhiteSpace(pathBox.Text);
        pathBox.TextChanged += (_, _) => RefreshCanImport();

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            var type = SelectedVarietyId(varietyCombo, choices[0].Id);
            var targetPath = pathBox.Text.Trim();
            var setup = setupCheck.IsChecked == true;
            var addProject = addProjectCheck.IsChecked == true;
            try
            {
                await ViewModel.ExtractVarietyAsync(type, targetPath, setup: setup);
            }
            catch (Exception ex)
            {
                ShowFeedback("Import failed", ex.Message, success: false);
                return;
            }
            dialog.Hide();
            ShowFeedback("Import successful", "segatools has been installed.");
            if (addProject)
            {
                ShowAddProjectDialog(type, targetPath);
            }
        };

        await dialog.ShowAsync();
    }

    private async void ShowAddProjectDialog(string initialVariety, string initialPath)
    {
        var choices = ViewModel.VarietyChoices;
        var panel = new StackPanel { Spacing = 12, Width = 420 };
        panel.Children.Add(new TextBlock { Text = "VARIETY", FontSize = 12 });
        var varietyCombo = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (var (id, label, _) in choices)
        {
            varietyCombo.Items.Add(new ComboBoxItem { Content = label, Tag = id });
        }
        SelectVariety(varietyCombo, initialVariety);
        panel.Children.Add(varietyCombo);
        panel.Children.Add(new TextBlock { Text = "NAME", FontSize = 12 });
        var nameBox = new TextBox { PlaceholderText = "e.g init" };
        panel.Children.Add(nameBox);
        panel.Children.Add(new TextBlock { Text = "PATH", FontSize = 12 });
        var pathBox = new TextBox { PlaceholderText = "where segatools.ini exists", Text = initialPath };
        panel.Children.Add(pathBox);
        var warning = new TextBlock
        {
            Foreground = new SolidColorBrush(Microsoft.UI.Colors.Orange),
            FontSize = 12, Visibility = Visibility.Collapsed,
        };
        panel.Children.Add(warning);

        var dialog = MakeDialog("Create New Config", new ScrollViewer { Content = panel },
            primary: "Create & Save", close: "Cancel");
        dialog.IsPrimaryButtonEnabled = false;
        void Refresh() =>
            dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(nameBox.Text) &&
                                              !string.IsNullOrWhiteSpace(pathBox.Text);
        nameBox.TextChanged += (_, _) => Refresh();
        pathBox.TextChanged += (_, _) => Refresh();

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            args.Cancel = true;
            var type = SelectedVarietyId(varietyCombo, initialVariety);
            var targetPath = pathBox.Text.Trim();
            try
            {
                await ViewModel.EnsureSegatoolsIniAsync(targetPath, type);
            }
            catch (Exception ex)
            {
                warning.Text = ex.Message;
                warning.Visibility = Visibility.Visible;
                return;
            }
            await ViewModel.AddProjectAsync(nameBox.Text.Trim(), targetPath, type);
            dialog.Hide();
        };

        await dialog.ShowAsync();
    }
}
