using System.Windows;
using StarAtlas.Helpers;
using StarAtlas.Services;

namespace StarAtlas.Views.Dialogs;

public partial class InputDialog : Window
{
    public string PrimaryValue => PrimaryBox.Text.Trim();
    public string SecondaryValue => SecondaryBox.Text.Trim();

    public InputDialog(
        string title,
        string subtitle,
        string primaryLabel,
        string primaryDefault = "",
        string? secondaryLabel = null,
        string secondaryDefault = "")
    {
        InitializeComponent();
        UiLocalizer.AttachWindow(this);
        TitleText.Text = Loc.Tr(title);
        SubtitleText.Text = Loc.Tr(subtitle);
        PrimaryLabel.Text = Loc.Tr(primaryLabel);
        PrimaryBox.Text = Loc.Tr(primaryDefault);

        if (!string.IsNullOrWhiteSpace(secondaryLabel))
        {
            SecondaryPanel.Visibility = Visibility.Visible;
            SecondaryLabel.Text = Loc.Tr(secondaryLabel);
            SecondaryBox.Text = Loc.Tr(secondaryDefault);
        }

        Loaded += (_, _) =>
        {
            PrimaryBox.Focus();
            PrimaryBox.SelectAll();
        };
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(PrimaryBox.Text))
        {
            PrimaryBox.Focus();
            return;
        }
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
