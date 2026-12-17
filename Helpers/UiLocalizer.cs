using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using StarAtlas.Services;

namespace StarAtlas.Helpers;

/// <summary>
/// Non-invasive WPF Visual/Logical Tree localizer.
/// Captures original zh-CN UI strings once in attached properties and updates them live
/// when Loc.CurrentLanguage changes. Never modifies data-bound properties or TextBox.Text user input.
/// </summary>
public static class UiLocalizer
{
    public static readonly DependencyProperty SkipProperty =
        DependencyProperty.RegisterAttached("Skip", typeof(bool), typeof(UiLocalizer), new PropertyMetadata(false));

    public static void SetSkip(DependencyObject obj, bool value) => obj.SetValue(SkipProperty, value);
    public static bool GetSkip(DependencyObject obj) => (bool)obj.GetValue(SkipProperty);

    /// <summary>
    /// Updates a TextBlock's canonical zh-CN key and immediately sets its translated text.
    /// </summary>
    public static void SetLocalizedText(TextBlock tb, string zhText)
    {
        tb.SetValue(OrigTextProperty, zhText);
        tb.Text = Loc.Tr(zhText);
    }

    /// <summary>
    /// Updates a ContentControl's canonical zh-CN key and immediately sets its translated string content.
    /// </summary>
    public static void SetLocalizedContent(ContentControl cc, string zhText)
    {
        cc.SetValue(OrigContentProperty, zhText);
        cc.Content = Loc.Tr(zhText);
    }

    private static readonly DependencyProperty OrigTextProperty =
        DependencyProperty.RegisterAttached("OrigText", typeof(string), typeof(UiLocalizer), new PropertyMetadata(null));

    private static readonly DependencyProperty OrigContentProperty =
        DependencyProperty.RegisterAttached("OrigContent", typeof(string), typeof(UiLocalizer), new PropertyMetadata(null));

    private static readonly DependencyProperty OrigToolTipProperty =
        DependencyProperty.RegisterAttached("OrigToolTip", typeof(string), typeof(UiLocalizer), new PropertyMetadata(null));

    private static readonly DependencyProperty OrigTagProperty =
        DependencyProperty.RegisterAttached("OrigTag", typeof(string), typeof(UiLocalizer), new PropertyMetadata(null));

    private static readonly DependencyProperty OrigTitleProperty =
        DependencyProperty.RegisterAttached("OrigTitle", typeof(string), typeof(UiLocalizer), new PropertyMetadata(null));

    private static readonly DependencyProperty OrigHeaderProperty =
        DependencyProperty.RegisterAttached("OrigHeader", typeof(string), typeof(UiLocalizer), new PropertyMetadata(null));

    /// <summary>
    /// Attaches automatic localization on Loaded and subscribes to live language changes (auto-unsubscribed on Closed).
    /// Ideal for modal dialog windows.
    /// </summary>
    public static void AttachWindow(Window window, Action? onLanguageChanged = null)
    {
        void Handler()
        {
            Apply(window);
            onLanguageChanged?.Invoke();
        }

        window.Loaded += (_, _) => Apply(window);
        Loc.LanguageChanged += Handler;
        window.Closed += (_, _) => Loc.LanguageChanged -= Handler;
    }

    public static void Apply(DependencyObject? root)
    {
        if (root is null) return;
        var visited = new HashSet<DependencyObject>(ReferenceEqualityComparer.Instance);
        Walk(root, visited);
    }

    private static void Walk(DependencyObject obj, HashSet<DependencyObject> visited)
    {
        if (!visited.Add(obj)) return;
        if (GetSkip(obj)) return;

        LocalizeSingle(obj);

        // Walk logical children (catches Collapsed panels, Menus, HeaderedContentControls, etc.)
        foreach (var child in LogicalTreeHelper.GetChildren(obj))
        {
            if (child is DependencyObject dep)
                Walk(dep, visited);
        }

        // Walk visual children (catches template-generated elements)
        if (obj is Visual or System.Windows.Media.Media3D.Visual3D)
        {
            int count = VisualTreeHelper.GetChildrenCount(obj);
            for (int i = 0; i < count; i++)
            {
                var child = VisualTreeHelper.GetChild(obj, i);
                if (child is not null)
                    Walk(child, visited);
            }
        }
    }

    private static void LocalizeSingle(DependencyObject obj)
    {
        // Window Title
        if (obj is Window win && !BindingOperations.IsDataBound(win, Window.TitleProperty))
        {
            var orig = (string?)win.GetValue(OrigTitleProperty);
            if (orig is null && !string.IsNullOrEmpty(win.Title))
            {
                orig = win.Title;
                win.SetValue(OrigTitleProperty, orig);
            }
            if (orig is not null)
                win.Title = Loc.Tr(orig);
        }

        // ToolTip (string tooltips only)
        if (obj is FrameworkElement fe && !BindingOperations.IsDataBound(fe, FrameworkElement.ToolTipProperty))
        {
            var origTip = (string?)fe.GetValue(OrigToolTipProperty);
            if (origTip is null && fe.ToolTip is string tipStr && !string.IsNullOrEmpty(tipStr))
            {
                origTip = tipStr;
                fe.SetValue(OrigToolTipProperty, origTip);
            }
            if (origTip is not null)
                fe.ToolTip = Loc.Tr(origTip);
        }

        // TextBox watermark (Tag only! NEVER touch TextBox.Text)
        if (obj is TextBox tb && !BindingOperations.IsDataBound(tb, FrameworkElement.TagProperty))
        {
            var origTag = (string?)tb.GetValue(OrigTagProperty);
            if (origTag is null && tb.Tag is string tagStr && !string.IsNullOrEmpty(tagStr))
            {
                origTag = tagStr;
                tb.SetValue(OrigTagProperty, origTag);
            }
            if (origTag is not null)
                tb.Tag = Loc.Tr(origTag);
        }

        // TextBlock (only when not data-bound and has no inline complex Runs)
        if (obj is TextBlock textBlock && !BindingOperations.IsDataBound(textBlock, TextBlock.TextProperty))
        {
            bool hasMultipleInlines = textBlock.Inlines.Count > 1 ||
                                      (textBlock.Inlines.Count == 1 && textBlock.Inlines.FirstInline is not Run);
            if (hasMultipleInlines)
            {
                foreach (var inline in textBlock.Inlines)
                {
                    if (inline is Run run && !BindingOperations.IsDataBound(run, Run.TextProperty))
                        LocalizeRun(run);
                }
            }
            else
            {
                var orig = (string?)textBlock.GetValue(OrigTextProperty);
                if (orig is null && !string.IsNullOrEmpty(textBlock.Text))
                {
                    orig = textBlock.Text;
                    textBlock.SetValue(OrigTextProperty, orig);
                }
                if (orig is not null)
                    textBlock.Text = Loc.Tr(orig);
            }
        }

        // ContentControl with string Content (Button, CheckBox, RadioButton, Label, etc.)
        if (obj is ContentControl cc && !BindingOperations.IsDataBound(cc, ContentControl.ContentProperty))
        {
            var orig = (string?)cc.GetValue(OrigContentProperty);
            if (orig is null && cc.Content is string contentStr && !string.IsNullOrEmpty(contentStr))
            {
                orig = contentStr;
                cc.SetValue(OrigContentProperty, orig);
            }
            if (orig is not null)
                cc.Content = Loc.Tr(orig);
        }

        // HeaderedContentControl / GroupBox / Expander / TabItem
        if (obj is HeaderedContentControl hcc && !BindingOperations.IsDataBound(hcc, HeaderedContentControl.HeaderProperty))
        {
            var orig = (string?)hcc.GetValue(OrigHeaderProperty);
            if (orig is null && hcc.Header is string headerStr && !string.IsNullOrEmpty(headerStr))
            {
                orig = headerStr;
                hcc.SetValue(OrigHeaderProperty, orig);
            }
            if (orig is not null)
                hcc.Header = Loc.Tr(orig);
        }
    }

    private static void LocalizeRun(Run run)
    {
        var orig = (string?)run.GetValue(OrigTextProperty);
        if (orig is null && !string.IsNullOrEmpty(run.Text))
        {
            orig = run.Text;
            run.SetValue(OrigTextProperty, orig);
        }
        if (orig is not null)
            run.Text = Loc.Tr(orig);
    }
}
