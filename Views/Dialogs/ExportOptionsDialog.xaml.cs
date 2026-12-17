using System.Windows;
using System.Windows.Controls;
using StarAtlas.Helpers;

namespace StarAtlas.Views.Dialogs;

public enum UltraHdExportFormat
{
    Svg,
    Png4x,
    Png6x,
    Png8x
}

public partial class ExportOptionsDialog : Window
{
    public static string PreferredDefaultFormat { get; set; } = "Svg";

    public UltraHdExportFormat SelectedFormat { get; private set; } = UltraHdExportFormat.Svg;

    public double SelectedPngScale => SelectedFormat switch
    {
        UltraHdExportFormat.Png4x => 4.0,
        UltraHdExportFormat.Png6x => 6.0,
        UltraHdExportFormat.Png8x => 8.0,
        _ => 4.0
    };

    public ExportOptionsDialog(string title, double logicalWidth, double logicalHeight)
    {
        InitializeComponent();
        TitleText.Text = title;

        switch (PreferredDefaultFormat)
        {
            case "Png4x": OptPng4x.IsChecked = true; break;
            case "Png6x": OptPng6x.IsChecked = true; break;
            case "Png8x": OptPng8x.IsChecked = true; break;
            default: OptSvg.IsChecked = true; break;
        }

        UiLocalizer.AttachWindow(this);

        Loaded += (_, _) =>
        {
            SetDimLabel(OptPng4x, "Png4xDim", logicalWidth * 4, logicalHeight * 4);
            SetDimLabel(OptPng6x, "Png6xDim", logicalWidth * 6, logicalHeight * 6);
            SetDimLabel(OptPng8x, "Png8xDim", logicalWidth * 8, logicalHeight * 8);
        };
    }

    private static void SetDimLabel(RadioButton rb, string childName, double w, double h)
    {
        rb.ApplyTemplate();
        if (rb.Template.FindName(childName, rb) is TextBlock tb)
            tb.Text = $"{(int)Math.Round(w)}×{(int)Math.Round(h)} px";
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (OptSvg.IsChecked == true) SelectedFormat = UltraHdExportFormat.Svg;
        else if (OptPng4x.IsChecked == true) SelectedFormat = UltraHdExportFormat.Png4x;
        else if (OptPng6x.IsChecked == true) SelectedFormat = UltraHdExportFormat.Png6x;
        else SelectedFormat = UltraHdExportFormat.Png8x;

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
