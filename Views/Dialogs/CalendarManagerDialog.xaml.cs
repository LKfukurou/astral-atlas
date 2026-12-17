using System.Windows;
using System.Windows.Controls;
using StarAtlas.Helpers;
using StarAtlas.Models;
using StarAtlas.Services;
using StarAtlas.ViewModels;

namespace StarAtlas.Views.Dialogs;

public partial class CalendarManagerDialog : Window
{
    private readonly MainViewModel _vm;
    private bool _suppress;

    public CalendarManagerDialog(MainViewModel vm)
    {
        InitializeComponent();
        UiLocalizer.AttachWindow(this);
        _vm = vm;
        RefreshList();
    }

    private void RefreshList(WorldCalendar? select = null)
    {
        _suppress = true;
        CalendarListBox.ItemsSource = _vm.CurrentWorld.Calendars.ToList();
        CalendarListBox.SelectedItem = select ?? _vm.CurrentWorld.Calendars.FirstOrDefault();
        _suppress = false;
        LoadSelected();
    }

    private void LoadSelected()
    {
        var cal = CalendarListBox.SelectedItem as WorldCalendar;
        EditorPanel.IsEnabled = cal is not null;
        if (cal is null) return;

        _suppress = true;
        CalNameBox.Text = cal.Name;
        CalFactionBox.Text = cal.FactionName;
        CalPrefixBox.Text = cal.Prefix;
        CalNegPrefixBox.Text = cal.NegativePrefix;
        CalSuffixBox.Text = cal.Suffix;
        CalOffsetBox.Text = cal.YearOffset.ToString();
        CalDescBox.Text = cal.Description;
        _suppress = false;
        UpdatePreview(cal);
    }

    private void UpdatePreview(WorldCalendar cal)
    {
        PreviewText.Text = $"基准 0 → {cal.FormatYear(0)}  |  304 → {cal.FormatYear(304)}";
    }

    private void CalendarListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppress) LoadSelected();
    }

    private void Field_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppress || CalendarListBox.SelectedItem is not WorldCalendar cal) return;
        cal.Name = CalNameBox.Text;
        cal.FactionName = CalFactionBox.Text;
        cal.Prefix = CalPrefixBox.Text;
        cal.NegativePrefix = CalNegPrefixBox.Text;
        cal.Suffix = CalSuffixBox.Text;
        if (int.TryParse(CalOffsetBox.Text.Trim(), out var off))
            cal.YearOffset = off;
        cal.Description = CalDescBox.Text;
        UpdatePreview(cal);
        _vm.MarkDirty();
    }

    private void AddCalendar_Click(object sender, RoutedEventArgs e)
    {
        var idx = _vm.CurrentWorld.Calendars.Count + 1;
        var cal = new WorldCalendar
        {
            Name = $"新历法 {idx}",
            Prefix = "新历 ",
            NegativePrefix = "新历前 ",
            Suffix = " 年",
            YearOffset = 0,
            Color = MainViewModel.StarPalette[idx % MainViewModel.StarPalette.Length]
        };
        _vm.CurrentWorld.Calendars.Add(cal);
        RefreshList(cal);
        _vm.MarkDirty("✦ 已新增历法体系");
    }

    private void DeleteCalendar_Click(object sender, RoutedEventArgs e)
    {
        if (CalendarListBox.SelectedItem is not WorldCalendar cal) return;
        if (_vm.CurrentWorld.Calendars.Count <= 1)
        {
            MessageBox.Show("至少需要保留一套历法体系。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        _vm.CurrentWorld.Calendars.Remove(cal);
        if (_vm.CurrentWorld.ActiveCalendarId == cal.Id)
            _vm.CurrentWorld.ActiveCalendarId = _vm.CurrentWorld.Calendars[0].Id;
        RefreshList();
        _vm.MarkDirty("✦ 已删除历法");
    }

    private void Close_Click(object sender, RoutedEventArgs e) => DialogResult = true;
}
