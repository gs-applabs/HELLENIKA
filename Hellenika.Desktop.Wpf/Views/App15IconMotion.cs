using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Hellenika.Desktop.Wpf.Views;

/// <summary>Local WPF motion adapter, following the GS App Labs motion policy.
/// Only render transforms animate; no layout changes, timers or shared-library patch.</summary>
public static class App15IconMotion
{
    private static bool userReduced;
    public static bool UserReduced {get=>userReduced;set{if(userReduced==value)return;userReduced=value;PreferenceChanged?.Invoke();}}
    private static event Action? PreferenceChanged;

    public static readonly DependencyProperty ModeProperty = DependencyProperty.RegisterAttached(
        "Mode", typeof(string), typeof(App15IconMotion), new PropertyMetadata("", OnModeChanged));
    public static string GetMode(DependencyObject target) => (string)target.GetValue(ModeProperty);
    public static void SetMode(DependencyObject target, string value) => target.SetValue(ModeProperty, value);

    public static FrameworkElement CreateGlyph(string mode,string data,string brushKey)
    {
        var path=new System.Windows.Shapes.Path{Data=Geometry.Parse(data),StrokeThickness=1.8,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
        path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,brushKey);
        var canvas=new Canvas{Width=24,Height=24};canvas.Children.Add(path);
        var view=new Viewbox{Width=16,Height=16,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center,Child=canvas};
        SetMode(view,mode);return view;
    }
    public static void SetButtonCaption(Button button,string caption,string mode,string data,string brushKey)
    {
        var stack=new StackPanel{Orientation=Orientation.Horizontal};
        var glyph=CreateGlyph(mode,data,brushKey);glyph.Margin=new Thickness(0,0,7,0);stack.Children.Add(glyph);
        stack.Children.Add(new TextBlock{Text=caption,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap});
        button.Content=stack;System.Windows.Automation.AutomationProperties.SetName(button,caption);
    }

    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State", typeof(MotionState), typeof(App15IconMotion), new PropertyMetadata(null));

    private static void OnModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not FrameworkElement element) return;
        if (element.GetValue(StateProperty) is MotionState old) old.Dispose();
        element.ClearValue(StateProperty);
        if (e.NewValue is not string mode || string.IsNullOrWhiteSpace(mode)) return;
        element.SetValue(StateProperty, new MotionState(element, mode));
    }

    private sealed class MotionState : IDisposable
    {
        private readonly FrameworkElement element;
        private readonly string mode;
        private readonly ScaleTransform scale = new(1, 1);
        private readonly RotateTransform rotate = new();
        private readonly TranslateTransform translate = new();
        private readonly Transform priorTransform;
        private readonly Point priorOrigin;
        private ButtonBase? button;
        private MenuItem? menuItem;
        private Window? window;
        private bool connected;
        private readonly Dictionary<(Animatable Target, DependencyProperty Property), AnimationClock> activeClocks = new();
        private bool Idle => mode is "PageIdle" or "GlobeIdle";
        private bool Allowed => connected && element.IsVisible && !UserReduced && SystemParameters.ClientAreaAnimation
            && !SystemParameters.HighContrast && (window == null || (window.IsActive && window.WindowState != WindowState.Minimized))
            && (button == null || button.IsEnabled) && (menuItem==null||menuItem.IsEnabled);

        public MotionState(FrameworkElement element, string mode)
        {
            this.element = element;
            this.mode = mode;
            priorTransform = element.RenderTransform;
            priorOrigin = element.RenderTransformOrigin;
            var transforms = new TransformGroup();
            transforms.Children.Add(scale);
            transforms.Children.Add(rotate);
            transforms.Children.Add(translate);
            element.RenderTransformOrigin = new Point(.5, .5);
            element.RenderTransform = transforms;
            element.Loaded += Loaded;
            element.Unloaded += Unloaded;
            if (element.IsLoaded) Connect();
        }

        private void Loaded(object sender, RoutedEventArgs e) => Connect();
        private void Unloaded(object sender, RoutedEventArgs e) => Disconnect();

        private void Connect()
        {
            if (connected) return;
            connected = true;
            window = Window.GetWindow(element);
            if (window != null)
            {
                window.Activated += WindowChanged;
                window.Deactivated += WindowChanged;
                window.StateChanged += WindowChanged;
            }
            if (!Idle)
            {
                for (DependencyObject? p = VisualTreeHelper.GetParent(element); p != null; p = VisualTreeHelper.GetParent(p))
                    { if (p is ButtonBase owner) { button = owner; break; } if(p is MenuItem item){menuItem=item;break;} }
                if (button != null)
                {
                    button.MouseEnter += Hover;
                    button.GotKeyboardFocus += Focus;
                    button.Click += Click;
                    button.IsEnabledChanged += VisibilityChanged;
                }
                if(menuItem!=null){menuItem.MouseEnter+=Hover;menuItem.GotKeyboardFocus+=Focus;menuItem.Click+=Click;menuItem.IsEnabledChanged+=VisibilityChanged;}
            }
            element.IsVisibleChanged += VisibilityChanged;
            SystemParameters.StaticPropertyChanged += SettingsChanged;
            PreferenceChanged+=Refresh;
            Refresh();
        }

        private void Disconnect()
        {
            if (!connected) return;
            connected = false;
            SystemParameters.StaticPropertyChanged -= SettingsChanged;
            PreferenceChanged-=Refresh;
            element.IsVisibleChanged -= VisibilityChanged;
            if (window != null)
            {
                window.Activated -= WindowChanged;
                window.Deactivated -= WindowChanged;
                window.StateChanged -= WindowChanged;
            }
            if (button != null)
            {
                button.MouseEnter -= Hover;
                button.GotKeyboardFocus -= Focus;
                button.Click -= Click;
                button.IsEnabledChanged -= VisibilityChanged;
            }
            if(menuItem!=null){menuItem.MouseEnter-=Hover;menuItem.GotKeyboardFocus-=Focus;menuItem.Click-=Click;menuItem.IsEnabledChanged-=VisibilityChanged;}
            menuItem=null;button = null; window = null;
            Reset();
        }

        private void SettingsChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (element.Dispatcher.CheckAccess()) Refresh();
            else _ = element.Dispatcher.InvokeAsync(Refresh);
        }

        private void WindowChanged(object? sender, EventArgs e) => Refresh();
        private void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e) => Refresh();
        private void Hover(object sender, MouseEventArgs e) => Play();
        private void Focus(object sender, KeyboardFocusChangedEventArgs e) => Play();
        private void Click(object sender, RoutedEventArgs e) => Play();

        private void Refresh()
        {
            Reset();
            if (!Allowed || !Idle) return;
            if (mode == "GlobeIdle")
                Animate(scale, ScaleTransform.ScaleXProperty, 1, .48, 1, 2200, true);
            else
                Animate(scale, ScaleTransform.ScaleYProperty, 1, .84, 1, 1900, true);
        }

        private void Play()
        {
            if (!Allowed || Idle) return;
            Reset();
            switch (mode)
            {
                case "Refresh": Animate(rotate, RotateTransform.AngleProperty, 0, 180, 360, 480); break;
                case "Search": Animate(translate, TranslateTransform.XProperty, 0, 2, 0, 320); Animate(translate, TranslateTransform.YProperty, 0, -1.5, 0, 320); break;
                case "Previous": Animate(translate, TranslateTransform.XProperty, 0, -2.5, 0, 260); break;
                case "Next": Animate(translate, TranslateTransform.XProperty, 0, 2.5, 0, 260); break;
                case "Bookmark": case "Download": Animate(translate, TranslateTransform.YProperty, 0, 2.5, 0, 320); break;
                case "Book": case "Collection": Animate(scale, ScaleTransform.ScaleXProperty, 1, .78, 1, 360); break;
                case "Clock": case "Theme": case "Settings": Animate(rotate, RotateTransform.AngleProperty, 0, 22, 0, 360); break;
                case "Close": Animate(rotate, RotateTransform.AngleProperty, 0, 12, 0, 240); break;
                case "Heart": Pulse(1.18, 360); break;
                case "Sound": Pulse(1.13, 420); break;
                case "Focus": Pulse(1.16, 300); break;
                default: Pulse(1.09, 280); break;
            }
        }

        private void Pulse(double peak, int ms)
        {
            Animate(scale, ScaleTransform.ScaleXProperty, 1, peak, 1, ms);
            Animate(scale, ScaleTransform.ScaleYProperty, 1, peak, 1, ms);
        }

        private void Animate(Animatable target, DependencyProperty property, double start, double mid, double end, int ms, bool loop = false)
        {
            var a = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromMilliseconds(ms), FillBehavior = FillBehavior.Stop };
            a.KeyFrames.Add(new LinearDoubleKeyFrame(start, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(mid, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms / 2.0)), new CubicEase { EasingMode = EasingMode.EaseInOut }));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(end, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), new CubicEase { EasingMode = EasingMode.EaseInOut }));
            if (loop) a.RepeatBehavior = RepeatBehavior.Forever;
            var key = (target, property);
            var clock = a.CreateClock();
            activeClocks[key] = clock;
            if (!loop)
                clock.Completed += (_, _) =>
                {
                    // Ignore completion from a superseded hover/click or an unloaded element.
                    if (!activeClocks.TryGetValue(key, out var current) || !ReferenceEquals(current, clock)) return;
                    activeClocks.Remove(key);
                    target.ApplyAnimationClock(property, null);
                };
            target.ApplyAnimationClock(property, clock, HandoffBehavior.SnapshotAndReplace);
        }

        private void Reset()
        {
            activeClocks.Clear();
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            rotate.BeginAnimation(RotateTransform.AngleProperty, null);
            translate.BeginAnimation(TranslateTransform.XProperty, null);
            translate.BeginAnimation(TranslateTransform.YProperty, null);
        }

        public void Dispose()
        {
            Disconnect();
            element.Loaded -= Loaded;
            element.Unloaded -= Unloaded;
            element.RenderTransform = priorTransform;
            element.RenderTransformOrigin = priorOrigin;
        }
    }
}
