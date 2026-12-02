using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;

namespace Dighouse;

/// A draggable line between two panes. Drag it to resize the pane on its left.
public sealed class SplitHandle : Grid
{
    readonly Rectangle line = new() { Width = 1, Fill = Theme.Line, HorizontalAlignment = HorizontalAlignment.Center };
    double start, startWidth;
    bool dragging, hover;

    public SplitHandle(Func<double> width, Action<double> set, double least, Func<double> most, string help = "Drag to resize")
    {
        Width = 7;
        Background = Theme.Clear;   // so the pointer lands on the whole grab area, not only the line
        Children.Add(line);
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
        this.Tip(help);
        PointerEntered += (_, _) => { hover = true; Show(); };
        PointerExited += (_, _) => { hover = false; Show(); };
        PointerPressed += (_, e) =>
        {
            dragging = CapturePointer(e.Pointer);
            start = e.GetCurrentPoint(null).Position.X;
            startWidth = width();
            Show();
        };
        PointerMoved += (_, e) =>
        {
            if (dragging) set(Math.Min(Math.Max(startWidth + e.GetCurrentPoint(null).Position.X - start, least), Math.Max(most(), least)));
        };
        PointerReleased += (_, e) => { dragging = false; ReleasePointerCapture(e.Pointer); Show(); };
        PointerCaptureLost += (_, _) => { dragging = false; Show(); };
    }

    void Show()
    {
        var lit = hover || dragging;
        line.Fill = lit ? Theme.Accent : Theme.Line;
        line.Width = lit ? 3 : 1;
    }
}

/// Pictures that explain the app: made with its own tools from open data. They are the Mac app's own files
/// (app/Resources/tour), copied beside the program when it is built.
public static class Tour
{
    public static string Path(string name) => System.IO.Path.Combine(AppContext.BaseDirectory, "tour", name + ".jpg");

    public static BitmapImage? Image(string name) => File.Exists(Path(name)) ? new BitmapImage(new Uri(Path(name))) : null;
}

/// Two pictures of the same place with a handle between them. Drag it to see one give way to the other.
public sealed class RevealSlider : Grid
{
    readonly Image left, right;
    /// The left picture sits in a frame of its own, which is cut at the handle: the picture itself is larger than the slider.
    readonly Grid leftFrame = new();
    readonly Rectangle bar = new() { Width = 2, Fill = Theme.White(), HorizontalAlignment = HorizontalAlignment.Left };
    readonly Border knob, leftTag, rightTag;
    readonly string leftLabel, rightLabel;
    double split = 0.5;
    bool dragging;

    public RevealSlider(ImageSource leftImage, ImageSource rightImage, string leftLabel, string rightLabel)
    {
        (this.leftLabel, this.rightLabel) = (leftLabel, rightLabel);
        right = new Image { Source = rightImage, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        left = new Image { Source = leftImage, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        knob = new Border
        {
            Width = 34, Height = 34, CornerRadius = new CornerRadius(17), Background = Theme.White(), HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center, Child = Glyph.Make("arrow.left.and.right", 13, medium: true, Theme.Black()),
        };
        leftTag = Tag(leftLabel, HorizontalAlignment.Left);
        rightTag = Tag(rightLabel, HorizontalAlignment.Right);
        CornerRadius = new CornerRadius(14);
        BorderBrush = Theme.Line;
        BorderThickness = new Thickness(1);
        leftFrame.Children.Add(left);
        foreach (var child in new UIElement[] { right, leftFrame, leftTag, rightTag, bar, knob }) Children.Add(child);
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
        SizeChanged += (_, _) => Show();
        PointerPressed += (_, e) => { dragging = CapturePointer(e.Pointer); Move(e); };
        PointerMoved += (_, e) => { if (dragging) Move(e); };
        PointerReleased += (_, e) => { dragging = false; ReleasePointerCapture(e.Pointer); };
        PointerCaptureLost += (_, _) => dragging = false;
        // The slider is drawn by hand, so say what it is and let the keyboard move it.
        IsTabStop = true;
        AutomationProperties.SetName(this, $"{leftLabel} and {rightLabel} of the same place");
        KeyDown += (_, e) =>
        {
            if (e.Key is Windows.System.VirtualKey.Left or Windows.System.VirtualKey.Right)
            {
                split = Math.Clamp(split + (e.Key == Windows.System.VirtualKey.Right ? 0.2 : -0.2), 0.02, 0.98);
                Show();
                e.Handled = true;
            }
        };
    }

    static Border Tag(string text, HorizontalAlignment side) => new()
    {
        Child = Ui.Text(text, 11.5, Ui.Semibold, Theme.White()).Middle(), Padding = new Thickness(10, 0, 10, 0), Height = 24, CornerRadius = new CornerRadius(12),
        Background = Theme.Black(0.68), Margin = new Thickness(10), HorizontalAlignment = side, VerticalAlignment = VerticalAlignment.Top,
    };

    void Move(PointerRoutedEventArgs e)
    {
        if (ActualWidth <= 0) return;
        split = Math.Clamp(e.GetCurrentPoint(this).Position.X / ActualWidth, 0.02, 0.98);
        Show();
    }

    void Show()
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, w, h) };
        leftFrame.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, w * split, h) };
        bar.Margin = new Thickness(w * split - 1, 0, 0, 0);
        knob.Margin = new Thickness(w * split - 17, 0, 0, 0);
        leftTag.Opacity = split > 0.16 ? 1 : 0;
        rightTag.Opacity = split < 0.84 ? 1 : 0;
        AutomationProperties.SetHelpText(this, $"{(int)(split * 100)} percent {leftLabel.ToLowerInvariant()}");
    }

    /// The forest and the bare ground at Serpent Mound, from the same open lidar points. With a height, the pictures fill
    /// it and are cut at the sides; without, the whole picture shows.
    public static FrameworkElement? Forest(double? height = null)
    {
        if (Tour.Image("serpent-canopy") is not { } top || Tour.Image("serpent-ground") is not { } ground) return null;
        var slider = new RevealSlider(top, ground, "Treetops", "Bare ground");
        if (height is { } h) slider.Height = h;
        else slider.SizeChanged += (_, e) => { if (Math.Abs(slider.Height - e.NewSize.Width * 586 / 938) > 1) slider.Height = e.NewSize.Width * 586 / 938; };
        return slider;
    }
}
