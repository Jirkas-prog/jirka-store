using System.Reflection;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using H = Avalonia.Layout.HorizontalAlignment;
using V = Avalonia.Layout.VerticalAlignment;
using static Jirka.Store.StoreText;

namespace Jirka.Store.Desktop;

internal sealed partial class StoreWindow
{
    static readonly IBrush White = Brushes.White, Clear = Brushes.Transparent, Ink = Paint("#202137"),
        Subtle = Paint("#656A86"), Violet = Paint("#6648D9"), Pale = Paint("#EFEBFF"), Line = Paint("#E2E4F0"),
        Fog = Paint("#F8F8FC"), Glass = Paint("#28FFFFFF"), Faint = Paint("#F2F1FF");
    static IBrush Paint(string hex) => Brush.Parse(hex);
    static ContentControl Surface() => new() { HorizontalContentAlignment = H.Stretch, VerticalContentAlignment = V.Stretch };
    static TextBlock Text(string text, double size = 14, IBrush? color = null, FontWeight? weight = null, bool wrap = false) =>
        new() { Text = text, FontSize = size, FontWeight = weight ?? FontWeight.Normal, Foreground = color ?? Ink,
            VerticalAlignment = V.Center, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis };
    static StackPanel Stack(double gap, params Control[] children)
    {
        var panel = new StackPanel { Spacing = gap };
        panel.Children.AddRange(children);
        return panel;
    }
    static StackPanel Row(double gap, params Control[] children)
    {
        var panel = Stack(gap, children);
        panel.Orientation = Orientation.Horizontal; panel.VerticalAlignment = V.Center;
        return panel;
    }
    static Grid GridOf(string columns, string rows) => new() { ColumnDefinitions = new(columns), RowDefinitions = new(rows) };
    static T At<T>(Grid parent, T item, int col = 0, int row = 0) where T : Control
    {
        Grid.SetColumn(item, col); Grid.SetRow(item, row);
        parent.Children.Add(item);
        return item;
    }
    static Border Box(Control? child, IBrush? bg = null, double radius = 0, Thickness padding = default, IBrush? border = null) =>
        new() { Background = bg, Child = child, CornerRadius = new(radius), Padding = padding,
            BorderBrush = border, BorderThickness = border == null ? default : new(1) };
    static Border LineAt() => new() { Background = Line, Height = 1 };
    static ScrollViewer Scroll(Control control) => new()
    {
        Content = control,
        HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto
    };

    static Button Click(Control content, string label, Action action, IBrush? bg = null, IBrush? hover = null,
        double radius = 10, Thickness padding = default, IBrush? stroke = null)
    {
        var face = Box(content, bg ?? Clear, radius, padding, stroke);
        var button = new Button
        {
            Template = new FuncControlTemplate<Button>((_, _) => face),
            HorizontalAlignment = H.Stretch, VerticalAlignment = V.Stretch,
            HorizontalContentAlignment = H.Stretch, VerticalContentAlignment = V.Stretch,
            Cursor = new Cursor(StandardCursorType.Hand), Padding = default,
            MinHeight = 0, MinWidth = 0, Background = Clear
        };
        AutomationProperties.SetName(button, label);
        void PaintFace() => face.Background = button.IsPointerOver || button.IsKeyboardFocusWithin ? hover ?? Pale : bg ?? Clear;
        button.PointerEntered += (_, _) => PaintFace();
        button.PointerExited += (_, _) => PaintFace();
        button.GotFocus += (_, _) => PaintFace();
        button.LostFocus += (_, _) => PaintFace();
        button.Click += (_, _) => action();
        return button;
    }

    static Button ActionButton(string caption, string glyph, Action action, bool primary = false)
    {
        var color = primary ? White : Ink;
        var strip = Row(9, Symbol(glyph, 17, color), Text(caption, 13, color, FontWeight.SemiBold));
        strip.HorizontalAlignment = H.Center;
        var button = Click(strip, caption, action, primary ? Violet : White,
            primary ? Paint("#4F36BD") : Pale, 10, new Thickness(12, 10), primary ? null : Line);
        button.MinHeight = 42;
        return button;
    }

    static Button GlyphButton(string label, string glyph, Action action, bool dark = false, IBrush? color = null, double size = 18)
    {
        var button = Click(Symbol(glyph, size, color ?? (dark ? White : Subtle)), label, action, hover: dark ? Glass : Pale,
            radius: 12, padding: new(8));
        ToolTip.SetTip(button, label);
        return button;
    }

    // Lightweight line icons scaled on a 24-point grid, independent of OS symbol fonts.
    static Viewbox Symbol(string key, double size, IBrush ink)
    {
        var path = key switch
        {
            "search" => "M18 10.5A7.5 7.5 0 1 1 3 10.5A7.5 7.5 0 1 1 18 10.5M16 16L21 21",
            "heart" or "liked" => "M12 21L3.5 12C-1 6 6 0 12 6C18 0 25 6 20.5 12Z",
            "bag" => "M4 8H20L22 22H2ZM8 9V6A4 4 0 0 1 16 6V9M9 14L12 17L15 14",
            "layers" => "M2 7L12 2L22 7L12 12ZM2 12L12 17L22 12M2 17L12 22L22 17",
            "settings" => "M10 2H14L15 5L18 6L21 6L23 10L20 12L21 15L22 17L19 20L16 19L14 22H10L8 19L5 20L2 17L3 15L4 12L1 10L3 6L6 6L9 5ZM15.5 12A3.5 3.5 0 1 1 8.5 12A3.5 3.5 0 1 1 15.5 12",
            "tune" => "M3 5H13M17 5H21M3 12H7M11 12H21M3 19H13M17 19H21M15 3V7M9 10V14M15 17V21",
            "folder" => "M2 19V5H9L11 7H20V11M2 19L5 11H23L20 20H2Z",
            "download" => "M12 3V15M7 10L12 15L17 10M3 15V21H21V15",
            "grid" => "M3 3H10V10H3ZM14 3H21V10H14ZM3 14H10V21H3ZM14 14H21V21H14Z",
            "update" => "M4 9A8 8 0 0 1 19 7L21 9M21 4V9H16M20 15A8 8 0 0 1 5 17L3 15M3 20V15H8",
            "link" => "M5 19L19 5M6 5H19V18",
            "close" => "M5 5L19 19M19 5L5 19",
            "next" => "M9 5L16 12L9 19",
            "previous" => "M15 5L8 12L15 19",
            "sort" => "M5 4V20L2 16M5 20L8 16M11 5H22M11 11H19M11 17H16",
            "list" => "M3 5H4M8 5H21M3 12H4M8 12H21M3 19H4M8 19H21",
            "homeassistant" => "M3 20V10L12 2L21 10V20H3ZM12 20V12M8 11L12 15L16 11",
            "android" => "M7 3L9 7M17 3L15 7M2 17A10 10 0 0 1 22 17ZM8 12V13M16 12V13",
            "pc" => "M2 5L10 4V11H2ZM13 3.7L22 2V11H13ZM2 13H10V20L2 19ZM13 13H22V22L13 20.3Z",
            "macos" => "M3 4H21V17H3ZM12 17V21M8 21H16",
            "linux" => "M3 4H21V20H3ZM7 9L10 12L7 15M13 15H17",
            "clock" => "M21 12A9 9 0 1 1 3 12A9 9 0 1 1 21 12M12 6V12L16 15",
            "plus" => "M12 4V20M4 12H20",
            "language" => "M21.5 12A9.5 9.5 0 1 1 2.5 12A9.5 9.5 0 1 1 21.5 12M2.5 12H21.5M12 2.5C6 8 6 16 12 21.5C18 16 18 8 12 2.5",
            "check" => "M4 12L9 17L20 6",
            "expand" => "M4 10V4H10M14 4H20V10M20 14V20H14M10 20H4V14",
            _ => "M5 5H19V19H5ZM9 9H15V15H9ZM9 2V5M15 2V5M9 19V22M15 19V22M2 9H5M2 15H5M19 9H22M19 15H22"
        };
        var shape = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(path), Stroke = ink,
            StrokeThickness = 1.8, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round,
            Fill = key is "liked" or "pc" ? ink : null };
        return new Viewbox { Width = size, Height = size, VerticalAlignment = V.Center, HorizontalAlignment = H.Center,
            Child = new Canvas { Width = 24, Height = 24, Children = { shape } } };
    }

    Bitmap? Picture(string name)
    {
        if (library.MediaPath(name) is { } path)
        {
            if (images.TryGetValue(path, out var cached)) return cached;
            try
            {
                using var file = File.OpenRead(path);
                return images[path] = new Bitmap(file);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or
                InvalidOperationException or NotSupportedException)
            {
                // A missing or unreadable cache entry must not hide the bundled artwork.
            }
        }
        if (images.TryGetValue(name, out var saved)) return saved;
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (stream == null) return null;
        return images[name] = new Bitmap(stream);
    }

    Bitmap? LayoutPreview(string skin) =>
        (English ? Picture($"dock/preview-{skin}-en.jpg") : null) ?? Picture($"dock/preview-{skin}.jpg");

    Bitmap? Screenshot(Entry entry) => Picture("screen/" + entry.App.Id + ".jpg")
        ?? (entry.App.Id is "jirka-store-linux" or "jirka-store-macos" ? LayoutPreview("desk") : null);

    Image StoreMark(double size) => Artwork(Picture("icon/jirka-store-windows.png"), size);

    Image Logo(Entry entry, double size) => Picture("icon/" + entry.App.Id + ".png") is { } icon
        ? Artwork(icon, size) : StoreMark(size);

    static Image Artwork(Bitmap? bitmap, double size)
    {
        var image = new Image { Width = size, Height = size, Source = bitmap, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapInterpolationMode(image, BitmapInterpolationMode.HighQuality);
        return image;
    }

    TextBox SearchField(bool dark)
    {
        var input = new TextBox
        {
            Watermark = dark ? T("Hledat na ploše", "Search the Dock") : T("Hledat v katalogu", "Search the catalog"), Text = query, MaxLength = 100,
            Background = Clear, BorderThickness = default, BorderBrush = Clear, Padding = new(0, 6),
            FontSize = dark ? 15 : 14, Foreground = dark ? White : Ink, CaretBrush = dark ? White : Violet,
            VerticalAlignment = V.Center, VerticalContentAlignment = V.Center
        };
        AutomationProperties.SetName(input, input.Watermark);
        foreach (var key in new[] { "TextControlBackgroundPointerOver", "TextControlBackgroundFocused",
                     "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused" }) input.Resources[key] = Clear;
        input.Resources["TextControlPlaceholderForeground"] = dark ? White : Subtle;
        input.Resources["TextControlForegroundFocused"] = dark ? White : Ink;
        input.Resources["TextControlForegroundPointerOver"] = dark ? White : Ink;
        input.TextChanged += (_, _) =>
        {
            if (input != search || query == (input.Text ?? "")) return;
            query = input.Text ?? ""; page = 0; selection = null;
            if (IsDock) PopulateDock(); else PopulateDesk();
        };
        return search = input;
    }

    static ProgressBar Activity(string name)
    {
        var bar = new ProgressBar { IsIndeterminate = true };
        AutomationProperties.SetName(bar, name);
        return bar;
    }

    void Notify(string message)
    {
        var text = Text(message, 13, White, FontWeight.Medium, true);
        AutomationProperties.SetLiveSetting(text, AutomationLiveSetting.Polite);
        var note = Box(text, Paint("#EB202039"), 14, new(18, 12));
        note.HorizontalAlignment = H.Center; note.VerticalAlignment = V.Bottom;
        note.Margin = new(16, 16, 16, 18); note.MaxWidth = 580;
        toast.Content = note;
        messageTimer.Stop(); messageTimer.Start();
    }
}
