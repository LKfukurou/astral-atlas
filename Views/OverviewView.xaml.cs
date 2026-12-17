using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using StarAtlas.Services;
using StarAtlas.ViewModels;
using StarAtlas.Views.Dialogs;

namespace StarAtlas.Views;

public partial class OverviewView : UserControl
{
    private MainViewModel? _vm;
    private bool _suppressUpdates;

    public OverviewView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => BindViewModel();
    }

    private void BindViewModel()
    {
        if (_vm is not null)
        {
            _vm.WorldChanged -= RefreshView;
            _vm.DataMutated -= RefreshStats;
        }
        _vm = DataContext as MainViewModel;
        if (_vm is not null)
        {
            _vm.WorldChanged += RefreshView;
            _vm.DataMutated += RefreshStats;
            RefreshView();
        }
    }

    public void RefreshView()
    {
        if (_vm?.CurrentWorld is null) return;
        _suppressUpdates = true;
        var w = _vm.CurrentWorld;
        WorldNameBox.Text = w.Name;
        WorldTaglineBox.Text = w.Tagline;
        WorldGenreBox.Text = w.Genre;
        WorldDescriptionBox.Text = w.Description;
        WorldRulesBox.Text = w.RulesNote;
        _suppressUpdates = false;
        RefreshStats();
    }

    private void RefreshStats()
    {
        if (_vm?.CurrentWorld is null) return;
        var w = _vm.CurrentWorld;
        UpdatedAtText.Text = Loc.F("最近更新：{0}", w.UpdatedAt.ToString("yyyy-MM-dd HH:mm"));
        StatCharacters.Text = w.Characters.Count.ToString();
        StatRelations.Text = w.Relationships.Count.ToString();
        StatLore.Text = w.LoreEntries.Count.ToString();
        StatEvents.Text = w.TimelineEvents.Count.ToString();
        StatMaps.Text = w.Maps.Count.ToString();

        CharacterGallery.ItemsSource = w.Characters.Take(6).ToList();
        var activeCal = w.Calendars.FirstOrDefault(c => c.Id == w.ActiveCalendarId) ?? w.Calendars.FirstOrDefault();
        foreach (var ev in w.TimelineEvents)
            ev.DateLabel = ev.FormatDateForCalendar(activeCal);
        TimelinePreview.ItemsSource = w.TimelineEvents.OrderBy(e => e.BranchId != "main").ThenBy(e => e.BaseYear).ThenBy(e => e.Order).Take(5).ToList();
    }

    private void WorldMeta_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.CurrentWorld is null) return;
        var w = _vm.CurrentWorld;
        w.Name = WorldNameBox.Text;
        w.Tagline = WorldTaglineBox.Text;
        w.Genre = WorldGenreBox.Text;
        w.Description = WorldDescriptionBox.Text;
        w.RulesNote = WorldRulesBox.Text;
        _vm.MarkDirty();
    }

    private void NewWorld_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var dlg = new InputDialog(
            Loc.Tr("✦ 创建新世界观"),
            Loc.Tr("每个世界观都有独立的文件夹与图片资源，随时可在顶部自由切换。"),
            Loc.Tr("世界观名称"),
            Loc.Tr("未命名星域"),
            Loc.Tr("题材 / 一句话副标题（选填）"),
            Loc.Tr("奇幻 / 原创群像"))
        {
            Owner = Window.GetWindow(this)
        };
        if (dlg.ShowDialog() == true)
        {
            _vm.CreateNewWorld(dlg.PrimaryValue, dlg.SecondaryValue, Loc.Tr("于群星之间编织属于你的故事"));
        }
    }

    private void ExportMarkdown_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.CurrentWorld is null) return;
        _vm.SaveCurrentWorld(silent: true);
        var dlg = new SaveFileDialog
        {
            Title = Loc.Tr("导出世界观设定集（Markdown）"),
            Filter = Loc.Tr("Markdown 文档 (*.md)|*.md"),
            FileName = $"{_vm.CurrentWorld.Name}_Codex.md"
        };
        if (dlg.ShowDialog() == true)
        {
            _vm.Storage.ExportWorldToMarkdown(_vm.CurrentWorld, dlg.FileName);
            _vm.StatusMessage = Loc.F("✦ 已导出设定集：{0}", System.IO.Path.GetFileName(dlg.FileName));
            Helpers.ExportFeedbackHelper.ShowExportSuccess(
                Window.GetWindow(this),
                dlg.FileName,
                Loc.F("设定集已成功导出至：\n{0}", dlg.FileName),
                "星图 · 导出成功");
        }
    }

    private void ExportAtlas_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        DataVaultDialog.ExportSingleWorldFlow(Window.GetWindow(this), _vm);
    }

    private void ImportAtlas_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var dlg = new OpenFileDialog
        {
            Title = Loc.Tr("选择要导入的 .atlas 世界档案包"),
            Filter = Loc.Tr(Models.AppVersionInfo.AtlasFileFilter)
        };
        if (dlg.ShowDialog() == true)
            DataVaultDialog.ImportAtlasFileFlow(Window.GetWindow(this), _vm, dlg.FileName);
    }

    private void OpenDataVault_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var dlg = new DataVaultDialog(_vm, "Backups")
        {
            Owner = Window.GetWindow(this)
        };
        dlg.ShowDialog();
    }

    private void DeleteWorld_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.CurrentWorld is null) return;
        if (_vm.Worlds.Count <= 1)
        {
            MessageBox.Show(Loc.Tr("至少需要保留一个世界观项目。你可以先创建一个新世界后再删除当前世界。"), Loc.Tr("提示"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            Loc.F("确定要永久删除世界「{0}」及其所有角色、词条与图片资源吗？此操作无法撤销。", _vm.CurrentWorld.Name),
            Loc.Tr("确认删除世界观"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm == MessageBoxResult.Yes)
            _vm.DeleteCurrentWorld();
    }

    private void GoCharacters_Click(object sender, MouseButtonEventArgs e) { if (_vm is not null) _vm.ActiveSection = AppSection.Characters; }
    private void GoGraph_Click(object sender, MouseButtonEventArgs e) { if (_vm is not null) _vm.ActiveSection = AppSection.Graph; }
    private void GoLore_Click(object sender, MouseButtonEventArgs e) { if (_vm is not null) _vm.ActiveSection = AppSection.Lore; }
    private void GoTimeline_Click(object sender, MouseButtonEventArgs e) { if (_vm is not null) _vm.ActiveSection = AppSection.Timeline; }
    private void GoMaps_Click(object sender, MouseButtonEventArgs e) { if (_vm is not null) _vm.ActiveSection = AppSection.Maps; }

    private void QuickAddCharacter_Click(object sender, RoutedEventArgs e) => _vm?.CreateCharacter();
    private void QuickAddLore_Click(object sender, RoutedEventArgs e) => _vm?.CreateLore();
    private void QuickAddEvent_Click(object sender, RoutedEventArgs e) => _vm?.CreateTimelineEvent();

    private void CharacterCard_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string id)
            _vm?.NavigateToCharacter(id);
    }

    private void EventRow_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string id)
            _vm?.NavigateToEvent(id);
    }
}
