using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using StarAtlas.Helpers;
using StarAtlas.Services;
using StarAtlas.ViewModels;

namespace StarAtlas.Views;

public partial class QuickSearchOverlay : UserControl
{
    public sealed class QuickSearchResult
    {
        public string TypeBadge { get; init; } = string.Empty;
        public string Title { get; init; } = string.Empty;
        public string Subtitle { get; init; } = string.Empty;
        public Action Navigate { get; init; } = () => { };
    }

    private MainViewModel? _vm;

    public bool IsOpen => Visibility == Visibility.Visible;

    public QuickSearchOverlay()
    {
        InitializeComponent();
    }

    public void Open(MainViewModel vm)
    {
        _vm = vm;
        UiLocalizer.Apply(this);
        Visibility = Visibility.Visible;
        QueryBox.Text = string.Empty;
        RebuildResults(string.Empty);
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
        {
            QueryBox.Focus();
            Keyboard.Focus(QueryBox);
        });
    }

    public void Close()
    {
        Visibility = Visibility.Collapsed;
    }

    private void RebuildResults(string rawQuery)
    {
        if (_vm?.CurrentWorld is null) return;
        var w = _vm.CurrentWorld;
        var q = rawQuery.Trim();
        var results = new List<QuickSearchResult>();

        bool Match(params string?[] fields)
        {
            if (string.IsNullOrEmpty(q)) return true;
            foreach (var f in fields)
            {
                if (!string.IsNullOrEmpty(f) && f.Contains(q, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        // 1. Characters
        foreach (var ch in w.Characters)
        {
            if (Match(ch.Name, ch.Title, ch.Alias, ch.Faction, ch.Race, string.Join(" ", ch.Tags)))
            {
                var capturedId = ch.Id;
                results.Add(new QuickSearchResult
                {
                    TypeBadge = Loc.Tr("❖ 角色"),
                    Title = ch.Name,
                    Subtitle = string.IsNullOrWhiteSpace(ch.SubtitleDisplay) ? Loc.Tr("角色档案") : ch.SubtitleDisplay,
                    Navigate = () => _vm.NavigateToCharacter(capturedId)
                });
            }
        }

        // 2. Lore entries
        foreach (var lore in w.LoreEntries)
        {
            if (Match(lore.Title, lore.Category, Loc.Tr(lore.Category), lore.Summary, string.Join(" ", lore.Tags)))
            {
                var capturedId = lore.Id;
                results.Add(new QuickSearchResult
                {
                    TypeBadge = $"◈ {Loc.Tr(lore.Category)}",
                    Title = lore.Title,
                    Subtitle = string.IsNullOrWhiteSpace(lore.Summary) ? Loc.Tr("世界观设定集") : lore.Summary,
                    Navigate = () => _vm.NavigateToLore(capturedId)
                });
            }
        }

        // 3. Timeline events
        foreach (var ev in w.TimelineEvents)
        {
            if (Match(ev.Title, ev.DateLabel, ev.Summary, ev.MapLocationName))
            {
                var capturedId = ev.Id;
                results.Add(new QuickSearchResult
                {
                    TypeBadge = Loc.Tr("⟡ 事件"),
                    Title = ev.Title,
                    Subtitle = string.IsNullOrWhiteSpace(ev.DateLabel) ? ev.Summary : $"{ev.DateLabel} · {ev.Summary}",
                    Navigate = () => _vm.NavigateToEvent(capturedId)
                });
            }
        }

        // 4. Maps & map locations
        foreach (var map in w.Maps)
        {
            if (Match(map.Name, map.CartoucheTitle))
            {
                var capturedMapId = map.Id;
                results.Add(new QuickSearchResult
                {
                    TypeBadge = Loc.Tr("🗺 舆图"),
                    Title = map.Name,
                    Subtitle = string.IsNullOrWhiteSpace(map.CartoucheTitle) ? Loc.Tr("手绘舆图工坊") : map.CartoucheTitle,
                    Navigate = () => _vm.NavigateToMap(capturedMapId)
                });
            }

            foreach (var loc in MapLinkService.GetLocationsOnMap(w, map, onlyLinked: false))
            {
                if (Match(loc.DisplayName, loc.Note))
                {
                    var mId = map.Id;
                    var lx = loc.X;
                    var ly = loc.Y;
                    var elId = loc.ElementId;
                    results.Add(new QuickSearchResult
                    {
                        TypeBadge = Loc.Tr("📍 地点"),
                        Title = loc.DisplayName,
                        Subtitle = $"{map.Name} · {Loc.Tr(loc.KindTag)}",
                        Navigate = () => _vm.NavigateToMapLocation(mId, lx, ly, elId)
                    });
                }
            }
        }

        var capped = results.Take(40).ToList();
        ResultsList.ItemsSource = capped;
        if (capped.Count > 0)
            ResultsList.SelectedIndex = 0;

        EmptyHintText.Visibility = capped.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ResultCountText.Text = Loc.F("共 {0} 项匹配", results.Count);
    }

    private void ActivateSelected()
    {
        if (ResultsList.SelectedItem is QuickSearchResult item)
        {
            Close();
            item.Navigate();
        }
    }

    private void QueryBox_TextChanged(object sender, TextChangedEventArgs e)
        => RebuildResults(QueryBox.Text);

    private void QueryBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            ActivateSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Down && ResultsList.Items.Count > 0)
        {
            ResultsList.SelectedIndex = Math.Min(ResultsList.Items.Count - 1, ResultsList.SelectedIndex + 1);
            ResultsList.ScrollIntoView(ResultsList.SelectedItem);
            e.Handled = true;
        }
        else if (e.Key == Key.Up && ResultsList.Items.Count > 0)
        {
            ResultsList.SelectedIndex = Math.Max(0, ResultsList.SelectedIndex - 1);
            ResultsList.ScrollIntoView(ResultsList.SelectedItem);
            e.Handled = true;
        }
    }

    private void ResultsList_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ActivateSelected();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
        }
    }

    private void ResultsList_Activate(object sender, MouseButtonEventArgs e) => ActivateSelected();

    private void ResultItem_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is QuickSearchResult item)
        {
            ResultsList.SelectedItem = item;
            ActivateSelected();
        }
    }

    private void Backdrop_MouseDown(object sender, MouseButtonEventArgs e) => Close();

    private void Card_MouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
