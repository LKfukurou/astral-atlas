using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using StarAtlas.Helpers;
using StarAtlas.Models;
using StarAtlas.Services;
using StarAtlas.ViewModels;
using StarAtlas.Views.Dialogs;

namespace StarAtlas.Views;

public partial class LoreView : UserControl
{
    private MainViewModel? _vm;
    private bool _suppressUpdates;
    private string _activeCategoryFilter = "全部";

    public LoreView()
    {
        InitializeComponent();
        BuildColorSwatches();
        DataContextChanged += (_, _) => BindViewModel();
    }

    private void BuildColorSwatches()
    {
        ColorSwatchesPanel.Children.Clear();
        foreach (var hex in MainViewModel.StarPalette.Take(7))
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var btn = new Button
            {
                Width = 20,
                Height = 20,
                Margin = new Thickness(0, 0, 5, 0),
                Cursor = Cursors.Hand,
                ToolTip = hex
            };
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            bd.SetValue(Border.BackgroundProperty, new SolidColorBrush(color));
            bd.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            tpl.VisualTree = bd;
            btn.Template = tpl;
            btn.Click += (_, _) =>
            {
                if (_vm?.SelectedLore is null) return;
                _vm.SelectedLore.AccentColor = hex;
                RefreshFilteredList();
                _vm.MarkDirty();
            };
            ColorSwatchesPanel.Children.Add(btn);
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
        if (e.PropertyName == nameof(MainViewModel.SelectedLore))
        {
            SyncSelection();
            LoadSelectedLore();
        }
    }

    public void RefreshAll()
    {
        RebuildCategoryChips();
        RefreshFilteredList();
        LoadSelectedLore();
    }

    private List<string> GetAllCategories(bool includeAll)
    {
        var set = new List<string>();
        if (includeAll) set.Add("全部");
        foreach (var def in MainViewModel.DefaultLoreCategories.Skip(1))
            set.Add(def);
        if (_vm?.CurrentWorld is not null)
        {
            foreach (var c in _vm.CurrentWorld.LoreEntries.Select(l => l.Category?.Trim()).Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                if (!set.Contains(c!)) set.Add(c!);
            }
        }
        return set;
    }

    private void RebuildCategoryChips()
    {
        CategoryFilterPanel.Children.Clear();
        var cats = GetAllCategories(includeAll: true);
        if (!cats.Contains(_activeCategoryFilter))
            _activeCategoryFilter = "全部";

        foreach (var cat in cats)
        {
            var isSelected = cat == _activeCategoryFilter;
            var btn = new Button
            {
                Content = Loc.Tr(cat),
                Style = (Style)FindResource(isSelected ? "GoldPrimaryButtonStyle" : "GhostButtonStyle"),
                Padding = new Thickness(9, 4, 9, 4),
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 6, 6)
            };
            btn.Click += (_, _) =>
            {
                _activeCategoryFilter = cat;
                RebuildCategoryChips();
                RefreshFilteredList();
            };
            CategoryFilterPanel.Children.Add(btn);
        }

        _suppressUpdates = true;
        CategoryComboBox.ItemsSource = GetAllCategories(includeAll: false);
        _suppressUpdates = false;
    }

    private void RefreshFilteredList()
    {
        if (_vm?.CurrentWorld is null) return;
        var q = SearchBox.Text?.Trim() ?? string.Empty;
        IEnumerable<LoreEntry> items = _vm.CurrentWorld.LoreEntries;

        if (_activeCategoryFilter != "全部")
            items = items.Where(l => string.Equals(l.Category?.Trim(), _activeCategoryFilter, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(q))
        {
            items = items.Where(l =>
                (l.Title?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (l.Summary?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (l.Content?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false) ||
                l.Tags.Any(t => t.Contains(q, StringComparison.OrdinalIgnoreCase)));
        }

        _suppressUpdates = true;
        LoreListBox.ItemsSource = items.ToList();
        SyncSelection();
        _suppressUpdates = false;
    }

    private void SyncSelection()
    {
        if (_vm is null) return;
        _suppressUpdates = true;
        LoreListBox.SelectedItem = _vm.SelectedLore;
        _suppressUpdates = false;
    }

    private void LoadSelectedLore()
    {
        var lore = _vm?.SelectedLore;
        if (lore is null)
        {
            EmptyStatePanel.Visibility = Visibility.Visible;
            EditorScroll.Visibility = Visibility.Collapsed;
            return;
        }

        EmptyStatePanel.Visibility = Visibility.Collapsed;
        EditorScroll.Visibility = Visibility.Visible;

        _suppressUpdates = true;
        TitleBox.Text = lore.Title;
        SummaryBox.Text = lore.Summary;
        ContentBox.Text = lore.Content;
        CategoryComboBox.ItemsSource = GetAllCategories(includeAll: false);
        CategoryComboBox.Text = lore.Category;
        _suppressUpdates = false;

        RefreshImage(lore);
        RebuildTags(lore);
        RebuildAttributes(lore);
        RebuildLinkCombosAndChips(lore);
        RebuildLinkedMapLocations(lore);
    }

    private void RebuildLinkedMapLocations(LoreEntry lore)
    {
        LinkedMapLocationsPanel.Children.Clear();
        if (_vm?.CurrentWorld is null) return;

        var locs = MapLinkService.FindLocationsByLoreId(_vm.CurrentWorld, lore.Id);
        if (locs.Count == 0)
        {
            LinkedMapLocationsPanel.Children.Add(new TextBlock
            {
                Text = "尚未在任何手绘舆图上标注此词条；可在「手绘舆图工坊」中选中城邦、地名、地点锚点或势力疆域并绑定此词条。",
                FontSize = 11.8,
                Foreground = (Brush)FindResource("TextMutedBrush"),
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var loc in locs)
        {
            var captured = loc;
            var btn = new Button
            {
                Content = $"🗺 {loc.MapName} · {loc.DisplayName}（{loc.KindTag}） →",
                Style = (Style)FindResource("GhostButtonStyle"),
                Padding = new Thickness(10, 5, 10, 5),
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 8, 8),
                Cursor = Cursors.Hand,
                ToolTip = "点击切换至舆图工坊并高亮聚焦该地点"
            };
            btn.Click += (_, _) => _vm.NavigateToMapLocation(captured.MapId, captured.X, captured.Y, captured.ElementId);
            LinkedMapLocationsPanel.Children.Add(btn);
        }
    }

    private void OpenMapStudioFromLore_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is not null)
            _vm.ActiveSection = AppSection.Maps;
    }

    private void RefreshImage(LoreEntry lore)
    {
        var bmp = ImagePathResolver.LoadBitmap(lore.ImageFile, 560);
        if (bmp is not null)
        {
            LoreImage.Source = bmp;
            LoreImage.Visibility = Visibility.Visible;
            ImagePlaceholder.Visibility = Visibility.Collapsed;
        }
        else
        {
            LoreImage.Source = null;
            LoreImage.Visibility = Visibility.Collapsed;
            ImagePlaceholder.Visibility = Visibility.Visible;
        }
    }

    private void RebuildTags(LoreEntry lore)
    {
        TagsWrapPanel.Children.Clear();
        foreach (var tag in lore.Tags.ToList())
        {
            var pill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(35, 110, 142, 251)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(120, 110, 142, 251)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(9, 3, 5, 3),
                Margin = new Thickness(0, 0, 6, 6)
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = $"#{tag}", FontSize = 11.5, Foreground = (Brush)FindResource("NebulaBlueBrush"), VerticalAlignment = VerticalAlignment.Center });
            var rm = new Button
            {
                Content = "×",
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(5, 0, 0, 0),
                Padding = new Thickness(2, 0, 2, 0),
                Cursor = Cursors.Hand
            };
            rm.Click += (_, _) =>
            {
                lore.Tags.Remove(tag);
                RebuildTags(lore);
                _vm?.MarkDirty();
            };
            sp.Children.Add(rm);
            pill.Child = sp;
            TagsWrapPanel.Children.Add(pill);
        }
    }

    private void RebuildAttributes(LoreEntry lore)
    {
        AttributesContainer.Children.Clear();
        NoAttributesHint.Visibility = lore.Attributes.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var attr in lore.Attributes.ToList())
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var kBox = new TextBox { Style = (Style)FindResource("AtlasTextBoxStyle"), Text = attr.Label, Tag = "属性名" };
            kBox.TextChanged += (_, _) => { attr.Label = kBox.Text; _vm?.MarkDirty(); };

            var vBox = new TextBox { Style = (Style)FindResource("AtlasTextBoxStyle"), Text = attr.Value, Tag = "属性描述" };
            vBox.TextChanged += (_, _) => { attr.Value = vBox.Text; _vm?.MarkDirty(); };

            var del = new Button { Content = "删除", Style = (Style)FindResource("DangerGhostButtonStyle"), Padding = new Thickness(8, 4, 8, 4), FontSize = 11 };
            del.Click += (_, _) => { lore.Attributes.Remove(attr); RebuildAttributes(lore); _vm?.MarkDirty(); };

            Grid.SetColumn(kBox, 0); Grid.SetColumn(vBox, 2); Grid.SetColumn(del, 4);
            row.Children.Add(kBox); row.Children.Add(vBox); row.Children.Add(del);
            AttributesContainer.Children.Add(row);
        }
    }

    private void RebuildLinkCombosAndChips(LoreEntry lore)
    {
        if (_vm?.CurrentWorld is null) return;
        LinkCharacterCombo.ItemsSource = _vm.CurrentWorld.Characters.ToList();
        LinkLoreCombo.ItemsSource = _vm.CurrentWorld.LoreEntries.Where(l => l.Id != lore.Id).ToList();

        LinkedCharactersPanel.Children.Clear();
        var shownCharIds = new HashSet<string>();
        foreach (var cid in lore.LinkedCharacterIds.ToList())
        {
            var ch = _vm.CurrentWorld.Characters.FirstOrDefault(c => c.Id == cid);
            if (ch is null) continue;
            shownCharIds.Add(ch.Id);
            LinkedCharactersPanel.Children.Add(CreateJumpChip(
                $"✦ {ch.Name}",
                ch.ThemeColor,
                onJump: () => _vm.NavigateToCharacter(ch.Id),
                onRemove: () => { lore.LinkedCharacterIds.Remove(cid); RebuildLinkCombosAndChips(lore); _vm.MarkDirty(); }));
        }

        // Also surface reverse-linked characters (Race / Faction / Mounted Skill / Mounted Item)
        foreach (var ch in _vm.CurrentWorld.Characters)
        {
            if (shownCharIds.Contains(ch.Id)) continue;
            string? roleHint = null;
            if (ch.RaceLoreId == lore.Id) roleHint = "种族";
            else if (ch.FactionLoreId == lore.Id) roleHint = "势力";
            else if (ch.LinkedSkills.Any(s => s.LoreId == lore.Id)) roleHint = "持有技能";
            else if (ch.LinkedItems.Any(i => i.LoreId == lore.Id)) roleHint = "持有道具";

            if (roleHint is not null)
            {
                LinkedCharactersPanel.Children.Add(CreateJumpChip(
                    $"✦ {ch.Name}（{roleHint}）",
                    ch.ThemeColor,
                    onJump: () => _vm.NavigateToCharacter(ch.Id),
                    onRemove: null));
            }
        }

        LinkedLorePanel.Children.Clear();
        foreach (var lid in lore.LinkedLoreIds.ToList())
        {
            var other = _vm.CurrentWorld.LoreEntries.FirstOrDefault(l => l.Id == lid);
            if (other is null) continue;
            LinkedLorePanel.Children.Add(CreateJumpChip(
                $"◈ {other.Title}",
                other.AccentColor,
                onJump: () => _vm.NavigateToLore(other.Id),
                onRemove: () => { lore.LinkedLoreIds.Remove(lid); RebuildLinkCombosAndChips(lore); _vm.MarkDirty(); }));
        }
    }

    private Border CreateJumpChip(string label, string hex, Action onJump, Action? onRemove)
    {
        Color c;
        try { c = (Color)ColorConverter.ConvertFromString(hex); }
        catch { c = Color.FromRgb(217, 182, 107); }

        var pill = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(36, c.R, c.G, c.B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(130, c.R, c.G, c.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = onRemove is null ? new Thickness(10, 4, 10, 4) : new Thickness(10, 4, 6, 4),
            Margin = new Thickness(0, 0, 8, 6)
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        var tb = new TextBlock
        {
            Text = label,
            FontSize = 12,
            Foreground = new SolidColorBrush(c),
            Cursor = Cursors.Hand,
            VerticalAlignment = VerticalAlignment.Center
        };
        tb.MouseLeftButtonUp += (_, _) => onJump();
        sp.Children.Add(tb);
        if (onRemove is not null)
        {
            var rm = new Button
            {
                Content = "×",
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(6, 0, 0, 0),
                Padding = new Thickness(3, 0, 3, 0),
                Cursor = Cursors.Hand
            };
            rm.Click += (_, _) => onRemove();
            sp.Children.Add(rm);
        }
        pill.Child = sp;
        return pill;
    }

    private void Field_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedLore is null) return;
        var lore = _vm.SelectedLore;
        lore.Title = TitleBox.Text;
        lore.Summary = SummaryBox.Text;
        lore.Content = ContentBox.Text;
        lore.UpdatedAt = DateTime.Now;
        _vm.MarkDirty();
    }

    private void CategoryCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedLore is null) return;
        if (CategoryComboBox.SelectedItem is string cat && !string.IsNullOrWhiteSpace(cat))
        {
            _vm.SelectedLore.Category = cat;
            RebuildCategoryChips();
            RefreshFilteredList();
            _vm.MarkDirty();
        }
    }

    private void CategoryCombo_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedLore is null) return;
        var cat = CategoryComboBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(cat) && _vm.SelectedLore.Category != cat)
        {
            _vm.SelectedLore.Category = cat;
            RebuildCategoryChips();
            RefreshFilteredList();
            _vm.MarkDirty();
        }
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshFilteredList();

    private void LoreListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm is null) return;
        if (LoreListBox.SelectedItem is LoreEntry entry)
            _vm.SelectedLore = entry;
    }

    private void AddLore_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        _vm.CreateLore(_activeCategoryFilter);
        RefreshAll();
        TitleBox.Focus();
        TitleBox.SelectAll();
    }

    private void DeleteLore_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedLore is null) return;
        var lore = _vm.SelectedLore;
        if (_vm.ConfirmBeforeDelete)
        {
            var res = MessageBox.Show(
                Loc.F("确定要删除词条「{0}」吗？", lore.Title),
                Loc.Tr("确认删除"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (res != MessageBoxResult.Yes) return;
        }
        _vm.DeleteLore(lore);
        RefreshAll();
    }

    private void UploadImage_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedLore is null) return;
        var dlg = new OpenFileDialog
        {
            Title = Loc.Tr("选择词条配图 / 徽记 / 器物图"),
            Filter = Loc.Tr("图片文件 (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp")
        };
        if (dlg.ShowDialog() == true)
            CropAndSetLoreImage(dlg.FileName);
    }

    private void LoreImage_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = TryGetDroppedImagePath(e, out _) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void LoreImage_Drop(object sender, DragEventArgs e)
    {
        if (TryGetDroppedImagePath(e, out var imgPath) && !string.IsNullOrWhiteSpace(imgPath))
        {
            e.Handled = true;
            CropAndSetLoreImage(imgPath);
        }
    }

    private static bool TryGetDroppedImagePath(DragEventArgs e, out string? path)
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

    private void CropAndSetLoreImage(string imageFilePath)
    {
        if (_vm?.SelectedLore is null) return;
        var crop = new ImageCropDialog(imageFilePath, defaultRatioTag: "4:3")
        {
            Owner = Window.GetWindow(this)
        };
        if (crop.ShowDialog() == true && crop.CroppedResult is not null)
        {
            var file = _vm.Storage.SaveCroppedImage(_vm.CurrentWorld.Id, crop.CroppedResult);
            _vm.SelectedLore.ImageFile = file;
            RefreshImage(_vm.SelectedLore);
            _vm.MarkDirty(Loc.Tr("✦ 已裁剪并保存词条配图"));
        }
    }

    private void ApplyCategoryTemplate_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedLore is null) return;
        MainViewModel.SeedCategoryTemplateAttributes(_vm.SelectedLore);
        RebuildAttributes(_vm.SelectedLore);
        _vm.MarkDirty($"✦ 已套用「{_vm.SelectedLore.Category}」专属属性模板");
    }

    private void ClearImage_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedLore is null) return;
        _vm.SelectedLore.ImageFile = string.Empty;
        RefreshImage(_vm.SelectedLore);
        _vm.MarkDirty();
    }

    private void AddTag_Click(object sender, RoutedEventArgs e) => CommitTag();

    private void NewTagBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { CommitTag(); e.Handled = true; }
    }

    private void CommitTag()
    {
        if (_vm?.SelectedLore is null) return;
        var t = NewTagBox.Text.Trim().TrimStart('#');
        if (!string.IsNullOrWhiteSpace(t) && !_vm.SelectedLore.Tags.Contains(t))
        {
            _vm.SelectedLore.Tags.Add(t);
            RebuildTags(_vm.SelectedLore);
            _vm.MarkDirty();
        }
        NewTagBox.Clear();
    }

    private void AddAttribute_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedLore is null) return;
        _vm.SelectedLore.Attributes.Add(new CustomFieldItem { Label = "属性名", Value = "" });
        RebuildAttributes(_vm.SelectedLore);
        _vm.MarkDirty();
    }

    private void LinkCharacter_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedLore is null) return;
        if (LinkCharacterCombo.SelectedItem is CharacterProfile ch && !_vm.SelectedLore.LinkedCharacterIds.Contains(ch.Id))
        {
            _vm.SelectedLore.LinkedCharacterIds.Add(ch.Id);
            RebuildLinkCombosAndChips(_vm.SelectedLore);
            _vm.MarkDirty();
        }
    }

    private void LinkLore_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedLore is null) return;
        if (LinkLoreCombo.SelectedItem is LoreEntry other && !_vm.SelectedLore.LinkedLoreIds.Contains(other.Id))
        {
            _vm.SelectedLore.LinkedLoreIds.Add(other.Id);
            if (!other.LinkedLoreIds.Contains(_vm.SelectedLore.Id))
                other.LinkedLoreIds.Add(_vm.SelectedLore.Id);
            RebuildLinkCombosAndChips(_vm.SelectedLore);
            _vm.MarkDirty("✦ 已建立双向词条关联");
        }
    }
}
