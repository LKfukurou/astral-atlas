using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using StarAtlas.Helpers;
using StarAtlas.Models;
using StarAtlas.Services;
using StarAtlas.ViewModels;
using StarAtlas.Views.Dialogs;

namespace StarAtlas.Views;

public partial class CharactersView : UserControl
{
    private MainViewModel? _vm;
    private bool _suppressUpdates;
    private string _selectedFactionFilter = "全部势力";
    private string _activeSubTab = "Profile";
    private bool _isDocPreviewMode;
    private CharacterDocSection? _selectedDocSection;

    public CharactersView()
    {
        InitializeComponent();
        BuildColorPaletteSwatches();
        DataContextChanged += (_, _) => BindViewModel();
    }

    private void BuildColorPaletteSwatches()
    {
        ColorPalettePanel.Children.Clear();
        foreach (var hex in MainViewModel.StarPalette)
        {
            var btn = new Button
            {
                Width = 22, Height = 22, Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand, Tag = hex, ToolTip = hex
            };
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var tpl = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
            borderFactory.SetValue(Border.BackgroundProperty, new SolidColorBrush(color));
            borderFactory.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)));
            borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(1.2));
            tpl.VisualTree = borderFactory;
            btn.Template = tpl;
            btn.Click += (_, _) =>
            {
                if (_vm?.SelectedCharacter is null) return;
                _vm.SelectedCharacter.ThemeColor = hex;
                _suppressUpdates = true;
                ColorHexBox.Text = hex;
                _suppressUpdates = false;
                ApplyAccentVisuals(hex);
                _vm.MarkDirty();
            };
            ColorPalettePanel.Children.Add(btn);
        }
    }

    private void BindViewModel()
    {
        if (_vm is not null)
        {
            _vm.WorldChanged -= RefreshAll;
            _vm.PropertyChanged -= Vm_PropertyChanged;
        }

        _vm = DataContext as MainViewModel;
        if (_vm is not null)
        {
            _vm.WorldChanged += RefreshAll;
            _vm.PropertyChanged += Vm_PropertyChanged;
            RefreshAll();
        }
    }

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedCharacter))
        {
            SyncSelectionToList();
            LoadSelectedCharacter();
        }
    }

    public void RefreshAll()
    {
        RefreshFactionFilterOptions();
        RefreshFilteredList();
        LoadSelectedCharacter();
    }

    private void RefreshFactionFilterOptions()
    {
        if (_vm?.CurrentWorld is null) return;
        _suppressUpdates = true;
        var factions = new List<string> { "全部势力" };
        factions.AddRange(_vm.CurrentWorld.Characters
            .Select(c => c.Faction?.Trim())
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct()
            .OrderBy(f => f)!);
        FactionFilterBox.ItemsSource = factions;
        if (!factions.Contains(_selectedFactionFilter))
            _selectedFactionFilter = "全部势力";
        FactionFilterBox.SelectedItem = _selectedFactionFilter;
        _suppressUpdates = false;
    }

    private void RefreshFilteredList()
    {
        if (_vm?.CurrentWorld is null) return;
        var query = SearchBox.Text?.Trim() ?? string.Empty;
        IEnumerable<CharacterProfile> items = _vm.CurrentWorld.Characters;

        if (_selectedFactionFilter != "全部势力")
            items = items.Where(c => string.Equals(c.Faction?.Trim(), _selectedFactionFilter, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(query))
        {
            items = items.Where(c =>
                (c.Name?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (c.Title?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (c.Faction?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (c.Race?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false) ||
                c.Tags.Any(t => t.Contains(query, StringComparison.OrdinalIgnoreCase)));
        }

        _suppressUpdates = true;
        CharacterListBox.ItemsSource = items.ToList();
        SyncSelectionToList();
        _suppressUpdates = false;
    }

    private void SyncSelectionToList()
    {
        if (_vm is null) return;
        _suppressUpdates = true;
        CharacterListBox.SelectedItem = _vm.SelectedCharacter;
        _suppressUpdates = false;
    }

    private void SwitchSubTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tab)
            SetActiveSubTab(tab);
    }

    private void SetActiveSubTab(string tab)
    {
        _activeSubTab = tab;
        TabProfileBtn.Style = (Style)FindResource(tab == "Profile" ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        TabFreeDocBtn.Style = (Style)FindResource(tab == "FreeDoc" ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        TabLoadoutBtn.Style = (Style)FindResource(tab == "Loadout" ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");

        TabProfileScroll.Visibility = tab == "Profile" ? Visibility.Visible : Visibility.Collapsed;
        TabFreeDocPanel.Visibility = tab == "FreeDoc" ? Visibility.Visible : Visibility.Collapsed;
        TabLoadoutScroll.Visibility = tab == "Loadout" ? Visibility.Visible : Visibility.Collapsed;

        if (tab == "FreeDoc" && _vm?.SelectedCharacter is not null)
            LoadFreeDocTab(_vm.SelectedCharacter);
        else if (tab == "Loadout" && _vm?.SelectedCharacter is not null)
            LoadLoadoutTab(_vm.SelectedCharacter);
    }

    private void LoadSelectedCharacter()
    {
        var ch = _vm?.SelectedCharacter;
        if (ch is null || _vm?.CurrentWorld is null)
        {
            EmptyStatePanel.Visibility = Visibility.Visible;
            EditorHost.Visibility = Visibility.Collapsed;
            return;
        }

        EmptyStatePanel.Visibility = Visibility.Collapsed;
        EditorHost.Visibility = Visibility.Visible;

        _suppressUpdates = true;
        NameBox.Text = ch.Name;
        TitleBox.Text = ch.Title;
        AliasBox.Text = ch.Alias;
        QuoteBox.Text = ch.Quote;
        ColorHexBox.Text = ch.ThemeColor;
        GenderBox.Text = ch.Gender;
        AgeBox.Text = ch.Age;
        BirthdayBox.Text = ch.Birthday;
        AppearanceBox.Text = ch.Appearance;
        PersonalityBox.Text = ch.Personality;
        AbilitiesBox.Text = ch.Abilities;
        BackgroundBox.Text = ch.Background;
        NotesBox.Text = ch.Notes;

        // Linked Race & Faction ComboBoxes populated from LoreEntries!
        var raceEntries = _vm.CurrentWorld.LoreEntries.Where(l => l.Category == "种族生灵").Select(l => l.Title).ToList();
        var factionEntries = _vm.CurrentWorld.LoreEntries.Where(l => l.Category == "势力组织").Select(l => l.Title).ToList();
        RaceComboBox.ItemsSource = raceEntries;
        RaceComboBox.Text = ch.Race;
        FactionComboBox.ItemsSource = factionEntries;
        FactionComboBox.Text = ch.Faction;

        // Linked Map Home & Residence Pickers
        var mapLocs = MapLinkService.GetAllSelectablePointLocations(_vm.CurrentWorld);
        var locOpts = new List<SelectOption> { new("", "（未绑定舆图地点）") };
        foreach (var ml in mapLocs)
            locOpts.Add(new SelectOption($"{ml.MapId}|{ml.ElementId}", ml.PickerDisplay));

        string homeKey = !string.IsNullOrWhiteSpace(ch.HomeMapId) && !string.IsNullOrWhiteSpace(ch.HomeLocationId)
            ? $"{ch.HomeMapId}|{ch.HomeLocationId}" : "";
        string resKey = !string.IsNullOrWhiteSpace(ch.ResidenceMapId) && !string.IsNullOrWhiteSpace(ch.ResidenceLocationId)
            ? $"{ch.ResidenceMapId}|{ch.ResidenceLocationId}" : "";

        HomeLocationCombo.ItemsSource = locOpts;
        HomeLocationCombo.SelectedValue = locOpts.Any(o => o.Key == homeKey) ? homeKey : "";
        ResidenceLocationCombo.ItemsSource = locOpts;
        ResidenceLocationCombo.SelectedValue = locOpts.Any(o => o.Key == resKey) ? resKey : "";
        _suppressUpdates = false;

        UpdateRaceFactionLinkButtons(ch);
        UpdateMapLocateButtons(ch);
        ApplyAccentVisuals(ch.ThemeColor);
        RefreshPortrait(ch);
        RebuildTags(ch);
        RebuildCustomFields(ch);
        RebuildRelatedLinks(ch);

        _selectedDocSection = ch.FreeDocSections.FirstOrDefault();
        if (_activeSubTab == "FreeDoc") LoadFreeDocTab(ch);
        if (_activeSubTab == "Loadout") LoadLoadoutTab(ch);
    }

    private void UpdateRaceFactionLinkButtons(CharacterProfile ch)
    {
        if (_vm?.CurrentWorld is null) return;
        bool hasRaceCard = !string.IsNullOrWhiteSpace(ch.RaceLoreId) &&
                           _vm.CurrentWorld.LoreEntries.Any(l => l.Id == ch.RaceLoreId);
        RaceLinkBtn.Content = hasRaceCard ? "种族卡 →" : "＋ 建种族卡";

        bool hasFactionCard = !string.IsNullOrWhiteSpace(ch.FactionLoreId) &&
                              _vm.CurrentWorld.LoreEntries.Any(l => l.Id == ch.FactionLoreId);
        FactionLinkBtn.Content = hasFactionCard ? "阵营卡 →" : "＋ 建阵营卡";
    }

    private void RaceCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedCharacter is null) return;
        if (RaceComboBox.SelectedItem is string val)
            SyncRaceFromText(val);
    }

    private void RaceCombo_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedCharacter is null) return;
        SyncRaceFromText(RaceComboBox.Text.Trim());
    }

    private void SyncRaceFromText(string text)
    {
        if (_vm?.SelectedCharacter is null || _vm.CurrentWorld is null) return;
        var ch = _vm.SelectedCharacter;
        ch.Race = text;
        var match = _vm.CurrentWorld.LoreEntries.FirstOrDefault(l =>
            l.Category == "种族生灵" && string.Equals(l.Title, text, StringComparison.OrdinalIgnoreCase));
        ch.RaceLoreId = match?.Id ?? string.Empty;
        ch.RefreshDisplay();
        UpdateRaceFactionLinkButtons(ch);
        _vm.MarkDirty();
    }

    private void FactionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedCharacter is null) return;
        if (FactionComboBox.SelectedItem is string val)
            SyncFactionFromText(val);
    }

    private void FactionCombo_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedCharacter is null) return;
        SyncFactionFromText(FactionComboBox.Text.Trim());
    }

    private void SyncFactionFromText(string text)
    {
        if (_vm?.SelectedCharacter is null || _vm.CurrentWorld is null) return;
        var ch = _vm.SelectedCharacter;
        var old = ch.Faction;
        ch.Faction = text;
        var match = _vm.CurrentWorld.LoreEntries.FirstOrDefault(l =>
            l.Category == "势力组织" && string.Equals(l.Title, text, StringComparison.OrdinalIgnoreCase));
        ch.FactionLoreId = match?.Id ?? string.Empty;
        ch.RefreshDisplay();
        UpdateRaceFactionLinkButtons(ch);
        if (old != text) RefreshFactionFilterOptions();
        _vm.MarkDirty();
    }

    private void RaceLinkBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null || _vm.CurrentWorld is null) return;
        var ch = _vm.SelectedCharacter;
        if (!string.IsNullOrWhiteSpace(ch.RaceLoreId) && _vm.CurrentWorld.LoreEntries.Any(l => l.Id == ch.RaceLoreId))
        {
            _vm.NavigateToLore(ch.RaceLoreId);
            return;
        }
        var title = string.IsNullOrWhiteSpace(RaceComboBox.Text) ? "新种族" : RaceComboBox.Text.Trim();
        var created = _vm.CreateLore("种族生灵", title, navigate: true);
        ch.Race = created.Title;
        ch.RaceLoreId = created.Id;
    }

    private void FactionLinkBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null || _vm.CurrentWorld is null) return;
        var ch = _vm.SelectedCharacter;
        if (!string.IsNullOrWhiteSpace(ch.FactionLoreId) && _vm.CurrentWorld.LoreEntries.Any(l => l.Id == ch.FactionLoreId))
        {
            _vm.NavigateToLore(ch.FactionLoreId);
            return;
        }
        var title = string.IsNullOrWhiteSpace(FactionComboBox.Text) ? "新势力阵营" : FactionComboBox.Text.Trim();
        var created = _vm.CreateLore("势力组织", title, navigate: true);
        ch.Faction = created.Title;
        ch.FactionLoreId = created.Id;
    }

    private void UpdateMapLocateButtons(CharacterProfile ch)
    {
        if (_vm?.CurrentWorld is null) return;
        HomeLocateBtn.IsEnabled = MapLinkService.FindLocation(_vm.CurrentWorld, ch.HomeMapId, ch.HomeLocationId) is not null;
        ResidenceLocateBtn.IsEnabled = MapLinkService.FindLocation(_vm.CurrentWorld, ch.ResidenceMapId, ch.ResidenceLocationId) is not null;
    }

    private void HomeLocation_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedCharacter is null || _vm.CurrentWorld is null) return;
        var ch = _vm.SelectedCharacter;
        string key = HomeLocationCombo.SelectedValue as string ?? string.Empty;
        if (string.IsNullOrWhiteSpace(key))
        {
            ch.HomeMapId = ""; ch.HomeLocationId = ""; ch.HomeLocationName = "";
        }
        else
        {
            var parts = key.Split('|', 2);
            var loc = parts.Length == 2 ? MapLinkService.FindLocation(_vm.CurrentWorld, parts[0], parts[1]) : null;
            ch.HomeMapId = loc?.MapId ?? "";
            ch.HomeLocationId = loc?.ElementId ?? "";
            ch.HomeLocationName = loc?.PickerDisplay ?? "";
        }
        UpdateMapLocateButtons(ch);
        _vm.MarkDirty($"✦ 已更新「{ch.Name}」的故乡坐标");
    }

    private void ResidenceLocation_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedCharacter is null || _vm.CurrentWorld is null) return;
        var ch = _vm.SelectedCharacter;
        string key = ResidenceLocationCombo.SelectedValue as string ?? string.Empty;
        if (string.IsNullOrWhiteSpace(key))
        {
            ch.ResidenceMapId = ""; ch.ResidenceLocationId = ""; ch.ResidenceLocationName = "";
        }
        else
        {
            var parts = key.Split('|', 2);
            var loc = parts.Length == 2 ? MapLinkService.FindLocation(_vm.CurrentWorld, parts[0], parts[1]) : null;
            ch.ResidenceMapId = loc?.MapId ?? "";
            ch.ResidenceLocationId = loc?.ElementId ?? "";
            ch.ResidenceLocationName = loc?.PickerDisplay ?? "";
        }
        UpdateMapLocateButtons(ch);
        _vm.MarkDirty($"✦ 已更新「{ch.Name}」的常驻地坐标");
    }

    private void HomeLocateBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null || _vm.CurrentWorld is null) return;
        var loc = MapLinkService.FindLocation(_vm.CurrentWorld, _vm.SelectedCharacter.HomeMapId, _vm.SelectedCharacter.HomeLocationId);
        if (loc is not null) _vm.NavigateToMapLocation(loc.MapId, loc.X, loc.Y, loc.ElementId);
    }

    private void ResidenceLocateBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null || _vm.CurrentWorld is null) return;
        var loc = MapLinkService.FindLocation(_vm.CurrentWorld, _vm.SelectedCharacter.ResidenceMapId, _vm.SelectedCharacter.ResidenceLocationId);
        if (loc is not null) _vm.NavigateToMapLocation(loc.MapId, loc.X, loc.Y, loc.ElementId);
    }

    // ==================== PORTRAIT WITH CROPPER ====================
    private void UploadAvatar_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null) return;
        var dlg = new OpenFileDialog
        {
            Title = Loc.Tr("选择角色立绘或头像"),
            Filter = Loc.Tr("图片文件 (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp")
        };
        if (dlg.ShowDialog() == true)
            CropAndSetAvatar(dlg.FileName);
    }

    private void PortraitFrame_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = TryGetDroppedImageFile(e, out _) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void PortraitFrame_Drop(object sender, DragEventArgs e)
    {
        if (TryGetDroppedImageFile(e, out var path) && !string.IsNullOrWhiteSpace(path))
        {
            e.Handled = true;
            CropAndSetAvatar(path);
        }
    }

    private static bool TryGetDroppedImageFile(DragEventArgs e, out string? path)
    {
        path = null;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return false;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return false;
        string[] exts = [".png", ".jpg", ".jpeg", ".webp", ".bmp"];
        path = files.FirstOrDefault(f =>
            System.IO.File.Exists(f) &&
            exts.Any(ext => f.EndsWith(ext, StringComparison.OrdinalIgnoreCase)));
        return path is not null;
    }

    private void CropAndSetAvatar(string imageFilePath)
    {
        if (_vm?.SelectedCharacter is null) return;
        var crop = new ImageCropDialog(imageFilePath, defaultRatioTag: "3:4")
        {
            Owner = Window.GetWindow(this)
        };
        if (crop.ShowDialog() == true && crop.CroppedResult is not null)
        {
            var imported = _vm.Storage.SaveCroppedImage(_vm.CurrentWorld.Id, crop.CroppedResult);
            _vm.SelectedCharacter.AvatarFile = imported;
            RefreshPortrait(_vm.SelectedCharacter);
            RefreshFilteredList();
            _vm.MarkDirty(Loc.Tr("✦ 已裁剪并更新角色立绘"));
        }
    }

    private void ClearAvatar_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null) return;
        _vm.SelectedCharacter.AvatarFile = string.Empty;
        RefreshPortrait(_vm.SelectedCharacter);
        RefreshFilteredList();
        _vm.MarkDirty();
    }

    // ==================== TAB 2: FREE DOCUMENT PAGE ====================
    private void LoadFreeDocTab(CharacterProfile ch)
    {
        _suppressUpdates = true;
        DocSectionListBox.ItemsSource = ch.FreeDocSections.ToList();
        if (_selectedDocSection is null || !ch.FreeDocSections.Contains(_selectedDocSection))
            _selectedDocSection = ch.FreeDocSections.FirstOrDefault();
        DocSectionListBox.SelectedItem = _selectedDocSection;
        _suppressUpdates = false;

        RefreshFreeDocViewMode(ch);
    }

    private void RefreshFreeDocViewMode(CharacterProfile ch)
    {
        ToggleDocPreviewBtn.Content = _isDocPreviewMode ? "✎ 返回编辑模式" : "📖 切换典籍阅读预览";
        ToggleDocPreviewBtn.Style = (Style)FindResource(_isDocPreviewMode ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");

        if (ch.FreeDocSections.Count == 0)
        {
            FreeDocEmptyPanel.Visibility = Visibility.Visible;
            FreeDocEditorPane.Visibility = Visibility.Collapsed;
            FreeDocPreviewPane.Visibility = Visibility.Collapsed;
            return;
        }

        FreeDocEmptyPanel.Visibility = Visibility.Collapsed;
        if (_isDocPreviewMode)
        {
            FreeDocEditorPane.Visibility = Visibility.Collapsed;
            FreeDocPreviewPane.Visibility = Visibility.Visible;
            RenderGrimoirePreview(ch);
            return;
        }

        FreeDocPreviewPane.Visibility = Visibility.Collapsed;
        FreeDocEditorPane.Visibility = Visibility.Visible;

        if (_selectedDocSection is null) _selectedDocSection = ch.FreeDocSections[0];
        _suppressUpdates = true;
        DocSectionTitleBox.Text = _selectedDocSection.Title;
        DocSectionBodyBox.Text = _selectedDocSection.Body;
        _suppressUpdates = false;

        var bmp = ImagePathResolver.LoadBitmap(_selectedDocSection.ImageFile, 820);
        if (bmp is not null)
        {
            DocSectionImage.Source = bmp;
            DocImagePreviewBorder.Visibility = Visibility.Visible;
            ClearDocImageBtn.Visibility = Visibility.Visible;
        }
        else
        {
            DocSectionImage.Source = null;
            DocImagePreviewBorder.Visibility = Visibility.Collapsed;
            ClearDocImageBtn.Visibility = Visibility.Collapsed;
        }
    }

    private void RenderGrimoirePreview(CharacterProfile ch)
    {
        FreeDocPreviewContent.Children.Clear();
        FreeDocPreviewContent.Children.Add(new TextBlock
        {
            Text = $"✦  {ch.Name} · 自由设定典籍",
            FontFamily = (FontFamily)FindResource("FontDisplay"),
            FontSize = 24,
            Foreground = (Brush)FindResource("GoldBrightBrush"),
            Margin = new Thickness(0, 0, 0, 18)
        });

        foreach (var sec in ch.FreeDocSections)
        {
            var secHeader = new Border
            {
                BorderBrush = (Brush)FindResource("BorderGoldSoftBrush"),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 0, 0, 6),
                Margin = new Thickness(0, 12, 0, 10)
            };
            secHeader.Child = new TextBlock
            {
                Text = $"❖ {sec.Title}",
                FontFamily = (FontFamily)FindResource("FontDisplay"),
                FontSize = 18,
                Foreground = (Brush)FindResource("GoldPrimaryBrush")
            };
            FreeDocPreviewContent.Children.Add(secHeader);

            var bmp = ImagePathResolver.LoadBitmap(sec.ImageFile, 900);
            if (bmp is not null)
            {
                var imgBox = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    BorderBrush = (Brush)FindResource("BorderSubtleBrush"),
                    BorderThickness = new Thickness(1),
                    ClipToBounds = true,
                    Margin = new Thickness(0, 0, 0, 12)
                };
                imgBox.Child = new Image { Source = bmp, Stretch = Stretch.Uniform, MaxHeight = 320 };
                FreeDocPreviewContent.Children.Add(imgBox);
            }

            var lines = (sec.Body ?? "").Replace("\r\n", "\n").Split('\n');
            foreach (var raw in lines)
            {
                var line = raw.TrimEnd();
                if (string.IsNullOrWhiteSpace(line))
                {
                    FreeDocPreviewContent.Children.Add(new Border { Height = 6 });
                    continue;
                }
                if (line.Trim() == "---")
                {
                    FreeDocPreviewContent.Children.Add(new Border
                    {
                        Height = 1,
                        Background = (Brush)FindResource("BorderGoldSoftBrush"),
                        Margin = new Thickness(0, 10, 0, 10)
                    });
                }
                else if (line.StartsWith("## "))
                {
                    FreeDocPreviewContent.Children.Add(new TextBlock
                    {
                        Text = line[3..],
                        FontFamily = (FontFamily)FindResource("FontDisplay"),
                        FontSize = 16,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = (Brush)FindResource("GoldBrightBrush"),
                        Margin = new Thickness(0, 10, 0, 4),
                        TextWrapping = TextWrapping.Wrap
                    });
                }
                else if (line.StartsWith("# "))
                {
                    FreeDocPreviewContent.Children.Add(new TextBlock
                    {
                        Text = line[2..],
                        FontFamily = (FontFamily)FindResource("FontDisplay"),
                        FontSize = 19,
                        FontWeight = FontWeights.Bold,
                        Foreground = (Brush)FindResource("GoldBrightBrush"),
                        Margin = new Thickness(0, 12, 0, 6),
                        TextWrapping = TextWrapping.Wrap
                    });
                }
                else if (line.StartsWith("> "))
                {
                    var q = new Border
                    {
                        Background = new SolidColorBrush(Color.FromArgb(26, 217, 182, 107)),
                        BorderBrush = (Brush)FindResource("GoldPrimaryBrush"),
                        BorderThickness = new Thickness(3, 0, 0, 0),
                        Padding = new Thickness(12, 7, 12, 7),
                        Margin = new Thickness(0, 4, 0, 6)
                    };
                    q.Child = BuildFormattedParagraph(line[2..], italic: true);
                    FreeDocPreviewContent.Children.Add(q);
                }
                else if (line.StartsWith("- "))
                {
                    var tb = BuildFormattedParagraph("•  " + line[2..], italic: false);
                    tb.Margin = new Thickness(10, 2, 0, 4);
                    FreeDocPreviewContent.Children.Add(tb);
                }
                else
                {
                    var tb = BuildFormattedParagraph(line, italic: false);
                    tb.Margin = new Thickness(0, 2, 0, 5);
                    FreeDocPreviewContent.Children.Add(tb);
                }
            }
        }
    }

    private TextBlock BuildFormattedParagraph(string text, bool italic)
    {
        var tb = new TextBlock
        {
            FontSize = 13.8,
            LineHeight = 24,
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)FindResource("TextPrimaryBrush"),
            FontStyle = italic ? FontStyles.Italic : FontStyles.Normal
        };
        var parts = text.Split("**");
        for (int i = 0; i < parts.Length; i++)
        {
            if (string.IsNullOrEmpty(parts[i])) continue;
            var run = new Run(parts[i]);
            if (i % 2 == 1)
            {
                run.FontWeight = FontWeights.Bold;
                run.Foreground = (Brush)FindResource("GoldBrightBrush");
            }
            tb.Inlines.Add(run);
        }
        return tb;
    }

    private void DocSectionListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedCharacter is null) return;
        if (DocSectionListBox.SelectedItem is CharacterDocSection sec)
        {
            _selectedDocSection = sec;
            _isDocPreviewMode = false;
            RefreshFreeDocViewMode(_vm.SelectedCharacter);
        }
    }

    private void AddDocSection_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null) return;
        var ch = _vm.SelectedCharacter;
        var sec = new CharacterDocSection { Title = $"设定章节 {ch.FreeDocSections.Count + 1}" };
        ch.FreeDocSections.Add(sec);
        _selectedDocSection = sec;
        _isDocPreviewMode = false;
        LoadFreeDocTab(ch);
        _vm.MarkDirty("✦ 已添加自由设定章节");
        DocSectionTitleBox.Focus();
        DocSectionTitleBox.SelectAll();
    }

    private void DeleteDocSection_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null || _selectedDocSection is null) return;
        var ch = _vm.SelectedCharacter;
        ch.FreeDocSections.Remove(_selectedDocSection);
        _selectedDocSection = ch.FreeDocSections.FirstOrDefault();
        LoadFreeDocTab(ch);
        _vm.MarkDirty("✦ 已删除设定章节");
    }

    private void MoveDocSectionUp_Click(object sender, RoutedEventArgs e) => ReorderDocSection(-1);
    private void MoveDocSectionDown_Click(object sender, RoutedEventArgs e) => ReorderDocSection(1);

    private void ReorderDocSection(int delta)
    {
        if (_vm?.SelectedCharacter is null || _selectedDocSection is null) return;
        var list = _vm.SelectedCharacter.FreeDocSections;
        int idx = list.IndexOf(_selectedDocSection);
        int target = idx + delta;
        if (idx < 0 || target < 0 || target >= list.Count) return;
        list.Move(idx, target);
        LoadFreeDocTab(_vm.SelectedCharacter);
        _vm.MarkDirty();
    }

    private void ToggleDocPreview_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null) return;
        _isDocPreviewMode = !_isDocPreviewMode;
        RefreshFreeDocViewMode(_vm.SelectedCharacter);
    }

    private void DocSectionField_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _selectedDocSection is null) return;
        _selectedDocSection.Title = DocSectionTitleBox.Text;
        _selectedDocSection.Body = DocSectionBodyBox.Text;
        _vm?.MarkDirty();
    }

    private void DocFmt_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string token) return;
        int caret = DocSectionBodyBox.CaretIndex;
        string sel = DocSectionBodyBox.SelectedText;
        string insert = token switch
        {
            "**" => string.IsNullOrEmpty(sel) ? "**重点内容**" : $"**{sel}**",
            "---" => "\n---\n",
            _ => (caret > 0 && DocSectionBodyBox.Text[caret - 1] != '\n' ? "\n" : "") + token + sel
        };
        DocSectionBodyBox.SelectedText = insert;
        DocSectionBodyBox.CaretIndex = caret + insert.Length;
        DocSectionBodyBox.Focus();
    }

    private void UploadDocImage_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null || _selectedDocSection is null) return;
        var dlg = new OpenFileDialog
        {
            Title = "插入章节配图 / 服设参考图",
            Filter = "图片文件 (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp"
        };
        if (dlg.ShowDialog() == true)
        {
            var crop = new ImageCropDialog(dlg.FileName, defaultRatioTag: "16:9") { Owner = Window.GetWindow(this) };
            if (crop.ShowDialog() == true && crop.CroppedResult is not null)
            {
                _selectedDocSection.ImageFile = _vm.Storage.SaveCroppedImage(_vm.CurrentWorld.Id, crop.CroppedResult);
                RefreshFreeDocViewMode(_vm.SelectedCharacter);
                _vm.MarkDirty("✦ 已插入裁剪配图");
            }
        }
    }

    private void ClearDocImage_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null || _selectedDocSection is null) return;
        _selectedDocSection.ImageFile = string.Empty;
        RefreshFreeDocViewMode(_vm.SelectedCharacter);
        _vm.MarkDirty();
    }

    // ==================== TAB 3: SKILL & ITEM CARDS ====================
    private void LoadLoadoutTab(CharacterProfile ch)
    {
        if (_vm?.CurrentWorld is null) return;
        SkillPickerCombo.ItemsSource = _vm.CurrentWorld.LoreEntries.Where(l => l.Category == "技能秘术").ToList();
        ItemPickerCombo.ItemsSource = _vm.CurrentWorld.LoreEntries.Where(l => l.Category == "器物道具").ToList();

        RebuildMountedCardList(MountedSkillsPanel, ch.LinkedSkills, "尚未挂载技能卡，可从上方选择已有技能卡，或点击「新建专属技能卡」。");
        RebuildMountedCardList(MountedItemsPanel, ch.LinkedItems, "尚未挂载道具/装备卡，可从上方选择已有道具卡，或点击「新建专属道具卡」。");
    }

    private void RebuildMountedCardList(StackPanel host, System.Collections.ObjectModel.ObservableCollection<CharacterCardLink> links, string emptyHint)
    {
        host.Children.Clear();
        if (_vm?.CurrentWorld is null) return;
        var loreMap = _vm.CurrentWorld.LoreEntries.ToDictionary(l => l.Id, l => l);

        int rendered = 0;
        foreach (var link in links.ToList())
        {
            if (!loreMap.TryGetValue(link.LoreId, out var card)) continue;
            rendered++;
            Color accent;
            try { accent = (Color)ColorConverter.ConvertFromString(card.AccentColor); }
            catch { accent = Color.FromRgb(217, 182, 107); }

            var border = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(16, 24, 46)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(135, accent.R, accent.G, accent.B)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Optional thumbnail or icon emblem
            var thumb = new Border
            {
                Width = 54, Height = 54, CornerRadius = new CornerRadius(9),
                Background = new SolidColorBrush(Color.FromArgb(35, accent.R, accent.G, accent.B)),
                BorderBrush = new SolidColorBrush(accent), BorderThickness = new Thickness(1.2),
                ClipToBounds = true, Margin = new Thickness(0, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Top
            };
            var bmp = ImagePathResolver.LoadBitmap(card.ImageFile, 140);
            thumb.Child = bmp is not null
                ? new Image { Source = bmp, Stretch = Stretch.UniformToFill }
                : new TextBlock
                {
                    Text = card.Category == "技能秘术" ? "⚔" : "❖",
                    FontSize = 22, Foreground = new SolidColorBrush(accent),
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                };
            Grid.SetColumn(thumb, 0);
            grid.Children.Add(thumb);

            var info = new StackPanel();
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            head.Children.Add(new TextBlock
            {
                Text = card.Title, FontSize = 15, FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(accent), Margin = new Thickness(0, 0, 10, 0)
            });
            foreach (var attr in card.Attributes.Where(a => !string.IsNullOrWhiteSpace(a.Value)).Take(2))
            {
                var chip = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(24, 35, 64)),
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(7, 2, 7, 2),
                    Margin = new Thickness(0, 0, 6, 0)
                };
                chip.Child = new TextBlock { Text = $"{attr.Label}：{attr.Value}", FontSize = 11, Foreground = (Brush)FindResource("TextSecondaryBrush") };
                head.Children.Add(chip);
            }
            info.Children.Add(head);

            if (!string.IsNullOrWhiteSpace(card.Summary))
            {
                info.Children.Add(new TextBlock
                {
                    Text = card.Summary, FontSize = 12.5, Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8)
                });
            }

            var noteRow = new DockPanel();
            noteRow.Children.Add(new TextBlock
            {
                Text = "角色专属备注：", FontSize = 11.5, Foreground = (Brush)FindResource("TextMutedBrush"),
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0)
            });
            var noteBox = new TextBox
            {
                Style = (Style)FindResource("AtlasTextBoxStyle"),
                Text = link.CustomNote, Padding = new Thickness(8, 4, 8, 4), FontSize = 12,
                Tag = "如：熟练度精通 / 左手佩剑 / 封印中..."
            };
            noteBox.TextChanged += (_, _) => { link.CustomNote = noteBox.Text; _vm.MarkDirty(); };
            noteRow.Children.Add(noteBox);
            info.Children.Add(noteRow);

            Grid.SetColumn(info, 1);
            grid.Children.Add(info);

            var actions = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var jumpBtn = new Button { Content = "查看卡片 →", Style = (Style)FindResource("GhostButtonStyle"), Padding = new Thickness(10, 4, 10, 4), FontSize = 11.5, Margin = new Thickness(0, 0, 0, 6) };
            jumpBtn.Click += (_, _) => _vm.NavigateToLore(card.Id);
            var unlinkBtn = new Button { Content = "卸下", Style = (Style)FindResource("DangerGhostButtonStyle"), Padding = new Thickness(10, 4, 10, 4), FontSize = 11.5 };
            unlinkBtn.Click += (_, _) =>
            {
                links.Remove(link);
                LoadLoadoutTab(_vm.SelectedCharacter!);
                _vm.MarkDirty();
            };
            actions.Children.Add(jumpBtn);
            actions.Children.Add(unlinkBtn);
            Grid.SetColumn(actions, 2);
            grid.Children.Add(actions);

            border.Child = grid;
            host.Children.Add(border);
        }

        if (rendered == 0)
        {
            host.Children.Add(new TextBlock
            {
                Text = emptyHint, FontSize = 12, Foreground = (Brush)FindResource("TextMutedBrush"),
                Margin = new Thickness(0, 4, 0, 2)
            });
        }
    }

    private void AttachSkill_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null) return;
        if (SkillPickerCombo.SelectedItem is LoreEntry sk && !_vm.SelectedCharacter.LinkedSkills.Any(x => x.LoreId == sk.Id))
        {
            _vm.SelectedCharacter.LinkedSkills.Add(new CharacterCardLink { LoreId = sk.Id });
            LoadLoadoutTab(_vm.SelectedCharacter);
            _vm.MarkDirty($"✦ 已挂载技能卡「{sk.Title}」");
        }
    }

    private void AttachItem_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null) return;
        if (ItemPickerCombo.SelectedItem is LoreEntry it && !_vm.SelectedCharacter.LinkedItems.Any(x => x.LoreId == it.Id))
        {
            _vm.SelectedCharacter.LinkedItems.Add(new CharacterCardLink { LoreId = it.Id });
            LoadLoadoutTab(_vm.SelectedCharacter);
            _vm.MarkDirty($"✦ 已挂载道具卡「{it.Title}」");
        }
    }

    private void CreateNewSkillCard_Click(object sender, RoutedEventArgs e) => CreateAndMountCard("技能秘术", isSkill: true);
    private void CreateNewItemCard_Click(object sender, RoutedEventArgs e) => CreateAndMountCard("器物道具", isSkill: false);

    private void CreateAndMountCard(string category, bool isSkill)
    {
        if (_vm?.SelectedCharacter is null) return;
        var dlg = new InputDialog(
            isSkill ? "⚔ 新建专属技能卡" : "❖ 新建专属道具卡",
            "该卡片会自动录入「世界观设定集」并挂载到当前角色身上。",
            isSkill ? "技能名称" : "道具 / 武器名称",
            "",
            "一句话效果摘要（选填）",
            "")
        {
            Owner = Window.GetWindow(this)
        };
        if (dlg.ShowDialog() == true)
        {
            var entry = _vm.CreateLore(category, dlg.PrimaryValue, navigate: false);
            entry.Summary = dlg.SecondaryValue;
            if (isSkill)
                _vm.SelectedCharacter.LinkedSkills.Add(new CharacterCardLink { LoreId = entry.Id });
            else
                _vm.SelectedCharacter.LinkedItems.Add(new CharacterCardLink { LoreId = entry.Id });
            LoadLoadoutTab(_vm.SelectedCharacter);
            _vm.MarkDirty($"✦ 已新建并挂载「{entry.Title}」");
        }
    }

    // ==================== EXISTING PROFILE HELPERS ====================
    private void ApplyAccentVisuals(string? hex)
    {
        Color color;
        try { color = (Color)ColorConverter.ConvertFromString(hex ?? "#D9B66B"); }
        catch { color = Color.FromRgb(217, 182, 107); }

        PortraitFrame.BorderBrush = new SolidColorBrush(color);
        HeaderCard.BorderBrush = new SolidColorBrush(Color.FromArgb(145, color.R, color.G, color.B));
        PortraitInitial.Foreground = new SolidColorBrush(color);
    }

    private void RefreshPortrait(CharacterProfile ch)
    {
        PortraitInitial.Text = string.IsNullOrWhiteSpace(ch.Name) ? "✦" : ch.Name[..1];
        var bmp = ImagePathResolver.LoadBitmap(ch.AvatarFile, 480);
        if (bmp is not null)
        {
            PortraitImage.Source = bmp;
            PortraitImage.Visibility = Visibility.Visible;
            PortraitPlaceholder.Visibility = Visibility.Collapsed;
        }
        else
        {
            PortraitImage.Source = null;
            PortraitImage.Visibility = Visibility.Collapsed;
            PortraitPlaceholder.Visibility = Visibility.Visible;
        }
    }

    private void RebuildTags(CharacterProfile ch)
    {
        TagsWrapPanel.Children.Clear();
        Color accent;
        try { accent = (Color)ColorConverter.ConvertFromString(ch.ThemeColor); }
        catch { accent = Color.FromRgb(217, 182, 107); }

        foreach (var tag in ch.Tags.ToList())
        {
            var pill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(38, accent.R, accent.G, accent.B)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(120, accent.R, accent.G, accent.B)),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(12),
                Padding = new Thickness(10, 4, 6, 4), Margin = new Thickness(0, 0, 8, 6)
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = $"#{tag}", FontSize = 12, Foreground = new SolidColorBrush(accent), VerticalAlignment = VerticalAlignment.Center });
            var removeBtn = new Button
            {
                Content = "×", Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = new SolidColorBrush(Color.FromRgb(163, 177, 214)),
                Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(3, 0, 3, 0), Cursor = Cursors.Hand, FontSize = 13
            };
            removeBtn.Click += (_, _) => { ch.Tags.Remove(tag); RebuildTags(ch); _vm?.MarkDirty(); };
            sp.Children.Add(removeBtn);
            pill.Child = sp;
            TagsWrapPanel.Children.Add(pill);
        }
    }

    private void RebuildCustomFields(CharacterProfile ch)
    {
        CustomFieldsContainer.Children.Clear();
        NoCustomFieldsHint.Visibility = ch.CustomFields.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var field in ch.CustomFields.ToList())
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var keyBox = new TextBox { Style = (Style)FindResource("AtlasTextBoxStyle"), Text = field.Label, Tag = "属性名（如：身高、武器）" };
            keyBox.TextChanged += (_, _) => { field.Label = keyBox.Text; _vm?.MarkDirty(); };
            var valBox = new TextBox { Style = (Style)FindResource("AtlasTextBoxStyle"), Text = field.Value, Tag = "设定内容..." };
            valBox.TextChanged += (_, _) => { field.Value = valBox.Text; _vm?.MarkDirty(); };
            var delBtn = new Button { Content = "删除", Style = (Style)FindResource("DangerGhostButtonStyle"), Padding = new Thickness(10, 5, 10, 5), FontSize = 11.5 };
            delBtn.Click += (_, _) => { ch.CustomFields.Remove(field); RebuildCustomFields(ch); _vm?.MarkDirty(); };

            Grid.SetColumn(keyBox, 0); Grid.SetColumn(valBox, 2); Grid.SetColumn(delBtn, 4);
            row.Children.Add(keyBox); row.Children.Add(valBox); row.Children.Add(delBtn);
            CustomFieldsContainer.Children.Add(row);
        }
    }

    private void RebuildRelatedLinks(CharacterProfile ch)
    {
        RelatedRelationsPanel.Children.Clear();
        RelatedEventsPanel.Children.Clear();
        if (_vm?.CurrentWorld is null) return;

        var charMap = _vm.CurrentWorld.Characters.ToDictionary(c => c.Id, c => c);
        var rels = _vm.CurrentWorld.Relationships.Where(r => r.SourceCharacterId == ch.Id || r.TargetCharacterId == ch.Id).ToList();

        if (rels.Count == 0)
        {
            RelatedRelationsPanel.Children.Add(new TextBlock { Text = "尚未建立关系连线，可在「关系图谱」中连线编辑。", FontSize = 12, Foreground = (Brush)FindResource("TextMutedBrush") });
        }
        else
        {
            foreach (var r in rels)
            {
                var otherId = r.SourceCharacterId == ch.Id ? r.TargetCharacterId : r.SourceCharacterId;
                if (!charMap.TryGetValue(otherId, out var other)) continue;
                var dir = r.IsBidirectional ? "↔" : (r.SourceCharacterId == ch.Id ? "→" : "←");

                var item = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(15, 23, 45)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(35, 49, 86)),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand
                };
                item.MouseLeftButtonUp += (_, _) => _vm.NavigateToCharacter(other.Id);

                var sp = new DockPanel();
                var badge = new Border
                {
                    Background = (Brush)new HexToBrushConverter { Opacity = 0.2 }.Convert(r.Color, typeof(Brush), null!, System.Globalization.CultureInfo.InvariantCulture),
                    CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 2, 8, 2)
                };
                badge.Child = new TextBlock
                {
                    Text = r.Label, FontSize = 11.5,
                    Foreground = (Brush)new HexToBrushConverter().Convert(r.Color, typeof(Brush), null!, System.Globalization.CultureInfo.InvariantCulture)
                };
                DockPanel.SetDock(badge, Dock.Right);
                sp.Children.Add(badge);
                sp.Children.Add(new TextBlock { Text = $"{dir}  {other.Name}", FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
                item.Child = sp;
                RelatedRelationsPanel.Children.Add(item);
            }
        }

        var activeCal = _vm.CurrentWorld.Calendars.FirstOrDefault(c => c.Id == _vm.CurrentWorld.ActiveCalendarId)
                        ?? _vm.CurrentWorld.Calendars.FirstOrDefault();
        var events = _vm.CurrentWorld.TimelineEvents.Where(ev => ev.LinkedCharacterIds.Contains(ch.Id)).OrderBy(ev => ev.BaseYear).ThenBy(ev => ev.Order).ToList();

        if (events.Count == 0)
        {
            RelatedEventsPanel.Children.Add(new TextBlock { Text = "尚未在时间线事件中关联该角色。", FontSize = 12, Foreground = (Brush)FindResource("TextMutedBrush") });
        }
        else
        {
            foreach (var ev in events)
            {
                var item = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(15, 23, 45)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(35, 49, 86)),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand
                };
                item.MouseLeftButtonUp += (_, _) => _vm.NavigateToEvent(ev.Id);
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = ev.FormatDateForCalendar(activeCal), FontSize = 11, Foreground = (Brush)FindResource("GoldPrimaryBrush") });
                sp.Children.Add(new TextBlock { Text = ev.Title, FontSize = 13, FontWeight = FontWeights.SemiBold });
                item.Child = sp;
                RelatedEventsPanel.Children.Add(item);
            }
        }
    }

    private void Field_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedCharacter is null) return;
        var ch = _vm.SelectedCharacter;
        ch.Name = NameBox.Text;
        ch.Title = TitleBox.Text;
        ch.Alias = AliasBox.Text;
        ch.Quote = QuoteBox.Text;
        ch.Gender = GenderBox.Text;
        ch.Age = AgeBox.Text;
        ch.Birthday = BirthdayBox.Text;
        ch.Appearance = AppearanceBox.Text;
        ch.Personality = PersonalityBox.Text;
        ch.Abilities = AbilitiesBox.Text;
        ch.Background = BackgroundBox.Text;
        ch.Notes = NotesBox.Text;
        ch.RefreshDisplay();

        if (string.IsNullOrWhiteSpace(ch.AvatarFile))
            PortraitInitial.Text = string.IsNullOrWhiteSpace(ch.Name) ? "✦" : ch.Name[..1];

        _vm.MarkDirty();
    }

    private void ColorHexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedCharacter is null) return;
        var hex = ColorHexBox.Text.Trim();
        try
        {
            _ = (Color)ColorConverter.ConvertFromString(hex);
            _vm.SelectedCharacter.ThemeColor = hex;
            ApplyAccentVisuals(hex);
            _vm.MarkDirty();
        }
        catch { }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshFilteredList();

    private void FactionFilterBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates) return;
        _selectedFactionFilter = FactionFilterBox.SelectedItem as string ?? "全部势力";
        RefreshFilteredList();
    }

    private void CharacterListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm is null) return;
        if (CharacterListBox.SelectedItem is CharacterProfile ch)
            _vm.SelectedCharacter = ch;
    }

    private void AddCharacter_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        _vm.CreateCharacter();
        SetActiveSubTab("Profile");
        RefreshAll();
        NameBox.Focus();
        NameBox.SelectAll();
    }

    private void DeleteCharacter_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null) return;
        var ch = _vm.SelectedCharacter;
        if (_vm.ConfirmBeforeDelete)
        {
            var res = MessageBox.Show(
                Loc.F("确定要删除角色「{0}」吗？其在关系图谱中的连线也会一并移除。", ch.Name),
                Loc.Tr("确认删除角色"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (res != MessageBoxResult.Yes) return;
        }
        _vm.DeleteCharacter(ch);
        RefreshAll();
    }

    private void ExportCardPng_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null) return;
        var ch = _vm.SelectedCharacter;
        var logical = CardExportService.MeasureCharacterCardLogicalSize(_vm.CurrentWorld, ch);

        var optDlg = new ExportOptionsDialog(Loc.F("⤓ 极清导出角色卡 · {0}", ch.Name), logical.Width, logical.Height)
        {
            Owner = Window.GetWindow(this)
        };
        if (optDlg.ShowDialog() != true) return;

        bool isSvg = optDlg.SelectedFormat == UltraHdExportFormat.Svg;
        var dlg = new SaveFileDialog
        {
            Title = isSvg ? Loc.Tr("导出真矢量角色设定卡 (SVG)") : Loc.F("导出 {0}x 超清角色设定卡 (PNG)", (int)optDlg.SelectedPngScale),
            Filter = isSvg ? Loc.Tr("真矢量 SVG 图像 (*.svg)|*.svg") : Loc.Tr("超清无损 PNG 图片 (*.png)|*.png"),
            FileName = isSvg ? $"{ch.Name}_OC_Vector.svg" : $"{ch.Name}_OC_{(int)optDlg.SelectedPngScale}x.png"
        };
        if (dlg.ShowDialog() == true)
        {
            var oldCursor = Cursor;
            try
            {
                Cursor = Cursors.Wait;
                if (isSvg)
                    CardExportService.ExportCharacterCardSvg(_vm.CurrentWorld, ch, dlg.FileName);
                else
                    CardExportService.ExportCharacterCardPng(_vm.CurrentWorld, ch, dlg.FileName, optDlg.SelectedPngScale);

                _vm.StatusMessage = Loc.F("✦ 已极清导出角色卡：{0}", System.IO.Path.GetFileName(dlg.FileName));
                ExportFeedbackHelper.ShowExportSuccess(
                    Window.GetWindow(this),
                    dlg.FileName,
                    Loc.F("角色设定卡已极清导出至：\n{0}", dlg.FileName),
                    "星图 · 极清导出成功");
            }
            catch (Exception ex)
            {
                MessageBox.Show(Loc.F("导出失败：{0}", ex.Message), Loc.Tr("导出错误"), MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                Cursor = oldCursor;
            }
        }
    }

    private void AddTag_Click(object sender, RoutedEventArgs e) => CommitNewTag();
    private void NewTagBox_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { CommitNewTag(); e.Handled = true; } }

    private void CommitNewTag()
    {
        if (_vm?.SelectedCharacter is null) return;
        var text = NewTagBox.Text.Trim().TrimStart('#');
        if (string.IsNullOrWhiteSpace(text)) return;
        if (!_vm.SelectedCharacter.Tags.Contains(text))
        {
            _vm.SelectedCharacter.Tags.Add(text);
            RebuildTags(_vm.SelectedCharacter);
            _vm.MarkDirty();
        }
        NewTagBox.Clear();
    }

    private void AddCustomField_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedCharacter is null) return;
        _vm.SelectedCharacter.CustomFields.Add(new CustomFieldItem { Label = "新属性", Value = "" });
        RebuildCustomFields(_vm.SelectedCharacter);
        _vm.MarkDirty();
    }

    private void ApplyFantasyTemplate_Click(object sender, RoutedEventArgs e)
        => ApplyTemplate("奇幻属性模板", ["身高", "元素 / 命途", "阶位 / 实力", "偏爱之物", "禁忌 / 弱点"]);

    private void ApplyModernTemplate_Click(object sender, RoutedEventArgs e)
        => ApplyTemplate("现代属性模板", ["身高", "职业 / 专业", "MBTI", "代表花 / 气味", "口头禅", "隐藏秘密"]);

    private void ApplyTemplate(string templateName, string[] labels)
    {
        if (_vm?.SelectedCharacter is null) return;
        var ch = _vm.SelectedCharacter;
        var newLabelSet = new HashSet<string>(labels);

        var filledWillDrop = ch.CustomFields
            .Where(f => !newLabelSet.Contains(f.Label) && !string.IsNullOrWhiteSpace(f.Value))
            .ToList();

        var optName = Loc.Tr(templateName);
        if (filledWillDrop.Count > 0)
        {
            var confirm = MessageBox.Show(
                Loc.F("切换为「{0}」将替换当前属性组，其中 {1} 项已填写的非同名属性将被清空（同名属性的值会自动保留）。\n\n确定切换吗？", optName, filledWillDrop.Count),
                Loc.Tr("切换属性模板"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes)
                return;
        }

        // Preserve filled values for matching attribute names
        var preserved = ch.CustomFields
            .Where(f => !string.IsNullOrWhiteSpace(f.Value))
            .GroupBy(f => f.Label)
            .ToDictionary(g => g.Key, g => g.First().Value);

        ch.CustomFields.Clear();
        foreach (var label in labels)
        {
            ch.CustomFields.Add(new CustomFieldItem
            {
                Label = label,
                Value = preserved.GetValueOrDefault(label, string.Empty)
            });
        }

        RebuildCustomFields(ch);
        _vm.MarkDirty($"✦ 已切换为「{templateName}」");
    }

    private void JumpToGraph_Click(object sender, RoutedEventArgs e) { if (_vm is not null) _vm.ActiveSection = AppSection.Graph; }
    private void JumpToTimeline_Click(object sender, RoutedEventArgs e) { if (_vm is not null) _vm.ActiveSection = AppSection.Timeline; }
}
