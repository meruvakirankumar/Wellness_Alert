using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace WellnessFlag;

public sealed class ReminderWindow : Window
{
    private const double DesignWidth = 460, DesignHeight = 300, RunSpeed = 114, ExitSeconds = 5;
    private readonly DispatcherTimer hideTimer;
    private readonly Canvas root = new Canvas();
    private readonly Canvas runner = new Canvas { Width = DesignWidth, Height = DesignHeight };
    private readonly ScaleTransform scale = new ScaleTransform(1, 1);
    private readonly TranslateTransform travel = new TranslateTransform();
    private readonly RunnerCharacter character;
    private const double FlagWidth = 363, FlagHeight = 172;
    private const double TrackTop = 290, TrackHeight = 5.2, FlagScale = 0.7;
    private readonly Canvas track = new Canvas { IsHitTestVisible = false };
    private readonly RectangleGeometry trackClip = new RectangleGeometry();
    private readonly System.Diagnostics.Stopwatch leaveClock = new System.Diagnostics.Stopwatch();
    private double factor = 1, startX, restX, maxTrackRight, minTrackLeft, trailAtLeave, lastTravelX, smoothedSpeed;
    private const int StripCount = 48;
    private static readonly Brush FoldShadow = Frozen(Brushes.Black), FoldLight = Frozen(Brushes.White);
    private readonly TranslateTransform[] stripMoves = new TranslateTransform[StripCount];
    private readonly Rectangle[] shades = new Rectangle[StripCount];
    private double waveAmplitude, waveTarget = 3, waveSpeed = 4.4, waveSpeedTarget = 4.4, wavePhase;
    private TimeSpan lastFrame;
    private readonly bool animate = SystemParameters.ClientAreaAnimation;
    private bool running, leaving;
    public ReminderKind Kind { get; }

    public ReminderWindow(Preferences preferences, ReminderKind kind)
    {
        Kind = kind;
        Title = "Wellness Flag reminder";
        WindowStartupLocation = WindowStartupLocation.Manual;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        Content = root;
        root.Children.Add(runner);
        var transforms = new TransformGroup();
        transforms.Children.Add(scale);
        transforms.Children.Add(travel);
        runner.RenderTransform = transforms;

        root.Children.Insert(0, track);
        bool girl = preferences.Character == "Girl";
        // Water is blue, walk is green; a combined reminder blends both. The shirt matches the flag.
        (Color light, Color mid, Color dark, Color deep) = kind == ReminderKind.Water
            ? (Color.FromRgb(0x54, 0xA8, 0xEA), Color.FromRgb(0x2F, 0x7F, 0xC9), Color.FromRgb(0x1E, 0x5C, 0x99), Color.FromRgb(0x14, 0x41, 0x6E))
            : kind == ReminderKind.Walk
                ? (Color.FromRgb(0x51, 0xC4, 0x74), Color.FromRgb(0x2E, 0x91, 0x50), Color.FromRgb(0x1D, 0x69, 0x38), Color.FromRgb(0x13, 0x4A, 0x26))
                : (Color.FromRgb(0x4B, 0xB6, 0xBA), Color.FromRgb(0x2B, 0x8A, 0x8F), Color.FromRgb(0x1B, 0x62, 0x66), Color.FromRgb(0x12, 0x45, 0x48));
        character = new RunnerCharacter(runner, girl, light, mid, dark, deep);
        AddFlag(character.FlagHost, kind, new SolidColorBrush(dark), preferences.FlagName);
        character.AddPole();

        // Position the full-width transparent band and place the runner offscreen BEFORE Show() so frame 0 never flashes.
        ConfigureStage();

        Loaded += (_, _) => Arrive();
        hideTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(preferences.DisplaySeconds - (animate ? ExitSeconds : 0)) };
        hideTimer.Tick += (_, _) => Leave();
        Closed += (_, _) => hideTimer.Stop();
        Loaded += (_, _) => hideTimer.Start();
    }

    // The flag trails behind (left of) the pole while the runner heads to the right.
    private void AddFlag(Canvas host, ReminderKind kind, Brush ink, string name)
    {
        Color blueLeft = Color.FromRgb(0x2F, 0x7F, 0xC9), blueRight = Color.FromRgb(0x4B, 0xA3, 0xE6);
        Color greenLeft = Color.FromRgb(0x2E, 0x91, 0x50), greenRight = Color.FromRgb(0x4D, 0xBA, 0x6C);
        var fill = kind == ReminderKind.Water ? new LinearGradientBrush(blueLeft, blueRight, 0) :
            kind == ReminderKind.Walk ? new LinearGradientBrush(greenLeft, greenRight, 0) :
            new LinearGradientBrush(blueLeft, greenRight, 0);
        var flag = new Border
        {
            Width = FlagWidth, Height = FlagHeight, CornerRadius = new CornerRadius(18, 0, 0, 18),
            Background = fill, BorderBrush = ink, BorderThickness = new Thickness(1.5),
            Padding = new Thickness(20, 14, 18, 12)
        };
        TextOptions.SetTextFormattingMode(flag, TextFormattingMode.Ideal);
        // The real flag stays invisible but clickable; the visible cloth is strips painted from it.
        var source = new Canvas { Opacity = 0, Children = { flag } };
        var cloth = new Canvas
        {
            IsHitTestVisible = false,
            Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Opacity = 0.22, Direction = 280 }
        };
        foreach (var layer in new[] { source, cloth })
        {
            Canvas.SetLeft(layer, 7);
            Canvas.SetTop(layer, 26);
            // Shrinks the flag toward the pole so it stays attached at the top.
            layer.RenderTransform = new ScaleTransform(FlagScale, FlagScale, FlagWidth, 0);
            host.Children.Add(layer);
        }
        double width = FlagWidth / StripCount;
        for (int i = 0; i < StripCount; i++)
        {
            var view = new Rect(i * width, 0, Math.Min(width + 0.8, FlagWidth - i * width), FlagHeight);
            var paint = new VisualBrush(flag) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = view, Stretch = Stretch.Fill };
            stripMoves[i] = new TranslateTransform();
            var strip = new Rectangle { Width = view.Width, Height = FlagHeight, Fill = paint, RenderTransform = stripMoves[i] };
            shades[i] = new Rectangle { Width = view.Width, Height = FlagHeight, OpacityMask = paint, RenderTransform = stripMoves[i], Opacity = 0 };
            Shape(cloth, strip, view.X, 0);
            Shape(cloth, shades[i], view.X, 0);
        }
        var words = new StackPanel();
        // Fabric details: a soft top sheen, a darker sleeve where the pole passes through, and stitching.
        var fabric = new Grid();
        fabric.Children.Add(new Rectangle
        {
            Margin = new Thickness(-20, -14, -18, -12), IsHitTestVisible = false, RadiusX = 16, RadiusY = 16,
            Fill = new LinearGradientBrush(Color.FromArgb(0x30, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90)
        });
        fabric.Children.Add(new Rectangle
        {
            Width = 13, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, -14, -18, -12),
            Fill = new SolidColorBrush(Color.FromArgb(0x38, 0, 0, 0)), IsHitTestVisible = false
        });
        fabric.Children.Add(new Line
        {
            X1 = 0, Y1 = 0, X2 = 0, Y2 = FlagHeight - 6, HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, -11, -4, -12), Stroke = new SolidColorBrush(Color.FromArgb(0x99, 255, 255, 255)),
            StrokeThickness = 1.2, StrokeDashArray = new DoubleCollection { 3, 3 }, IsHitTestVisible = false
        });
        fabric.Children.Add(words);
        flag.Child = fabric;
        string title = kind == ReminderKind.Water ? "Time for water!" :
            kind == ReminderKind.Walk ? "Time to move!" : "A little wellness break";
        string message = kind == ReminderKind.Water ? "Pause for a refreshing glass of water." :
            kind == ReminderKind.Walk ? "Take a short walk and gently stretch." :
            "Drink some water, take a short walk, and gently stretch.";
        var font = new FontFamily("Segoe UI");
        if (name.Length > 0)
            words.Children.Add(new TextBlock
            {
                Text = "Hey " + name + "!", FontFamily = font, FontSize = 15.5, FontWeight = FontWeights.SemiBold,
                Foreground = Brush("#FFE69A"), TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, -4, 0, 0)
            });
        words.Children.Add(new TextBlock { Text = title, FontFamily = font, FontSize = 25, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White });
        words.Children.Add(new TextBlock { Text = message, FontFamily = font, FontSize = 18, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, Margin = new Thickness(0, 5, 0, 9) });
        var dismiss = new Button
        {
            Content = "Got it  |  Dismiss", HorizontalAlignment = HorizontalAlignment.Left, FontFamily = font,
            Padding = new Thickness(10, 3, 10, 4), Background = Brushes.White,
            BorderBrush = Brushes.White, Foreground = ink, FontWeight = FontWeights.SemiBold, Cursor = System.Windows.Input.Cursors.Hand
        };
        dismiss.Click += (_, _) => Close();
        words.Children.Add(dismiss);
    }

    // Configures the centred transparent band and initial offscreen state before the window becomes visible.
    private void ConfigureStage()
    {
        Rect area = SystemParameters.WorkArea;
        factor = Math.Min(1, Math.Min((area.Width - 24) / DesignWidth, (area.Height - 24) / (DesignHeight + 10)));
        scale.ScaleX = scale.ScaleY = factor;
        Width = area.Width;
        Height = 12 + (DesignHeight + 10) * factor;
        Left = area.Left;
        Top = area.Top + (area.Height - Height) / 2;
        root.Width = Width;
        root.Height = Height;
        travel.Y = 12;
        // Centre the visible group (scaled flag through cap brim), not the full design canvas.
        double groupLeft = 7 + FlagWidth * (1 - FlagScale), groupRight = 430;
        restX = Width / 2 - (groupLeft + groupRight) / 2 * factor;
        startX = -(DesignWidth + 10) * factor;
        BuildTrack();
        if (animate)
        {
            character.StartRunning();
            travel.X = startX;
            lastTravelX = startX;
            smoothedSpeed = RunSpeed * factor;
            trackClip.Rect = new Rect(0, 0, 0, Height);
        }
        else
        {
            travel.X = restX;
            UpdateTrack();
        }
    }

    private void Arrive()
    {
        if (!animate) return;
        var runIn = new DoubleAnimation(startX, restX, TimeSpan.FromSeconds(Math.Clamp((restX - startX) / RunSpeed, 4, 16)))
        {
            DecelerationRatio = 0.2
        };
        runIn.Completed += (_, _) => { if (!leaving) SetRunning(false); };
        SetRunning(true);
        travel.BeginAnimation(TranslateTransform.XProperty, runIn);
        CompositionTarget.Rendering += Wave;
        Closed += (_, _) => CompositionTarget.Rendering -= Wave;
    }

    // An athletics-style lane under the runner's feet, revealed by a clip that follows the runner.
    private void BuildTrack()
    {
        double y = 12 + TrackTop * factor, h = TrackHeight * factor;
        Shape(track, new Rectangle
        {
            Width = Width, Height = h, RadiusX = h / 2, RadiusY = h / 2,
            Fill = new LinearGradientBrush(Color.FromRgb(0xD2, 0x62, 0x47), Color.FromRgb(0xA8, 0x42, 0x2F), 90)
        }, 0, y);
        Shape(track, new Rectangle { Width = Width, Height = Math.Max(1, 0.9 * factor), Fill = Brushes.White, Opacity = 0.85 }, 0, y + h / 2 - 0.45 * factor);
        track.Clip = trackClip;
    }

    // The track is laid down directly beneath the runner's advancing front shoe and wiped cleanly behind their back shoe.
    private void UpdateTrack()
    {
        double x = travel.X;
        double footRight = Math.Clamp(x + (character.FrontFootX + 4) * factor, 0, Width);
        maxTrackRight = Math.Max(maxTrackRight, footRight);
        if (leaving)
        {
            double back = x + (character.BackFootX - 6) * factor;
            double progress = Math.Min(1, leaveClock.Elapsed.TotalSeconds / (ExitSeconds * 0.6));
            minTrackLeft = Math.Max(minTrackLeft, Math.Clamp(back - trailAtLeave * (1 - progress), 0, Width));
        }
        trackClip.Rect = new Rect(minTrackLeft, 0, Math.Max(0, maxTrackRight - minTrackLeft), Height);
    }

    private void Leave()
    {
        hideTimer.Stop();
        if (!animate || leaving) { Close(); return; }
        leaving = true;
        trailAtLeave = Math.Max(0, travel.X + (character.BackFootX - 6) * factor);
        leaveClock.Restart();
        SetRunning(true);
        var runOut = new DoubleAnimation(Width + 20, TimeSpan.FromSeconds(ExitSeconds)) { AccelerationRatio = 0.4 };
        runOut.Completed += (_, _) => Close();
        travel.BeginAnimation(TranslateTransform.XProperty, runOut);
    }

    private void SetRunning(bool active)
    {
        running = active;
        waveTarget = active ? 7 : 2.5;
        waveSpeedTarget = active ? 8.5 : 4.4;
    }

    // Drives the travelling flag wave, speed-coupled character biomechanics, and track clip in lockstep.
    private void Wave(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        double dt = lastFrame == TimeSpan.Zero ? 0 : Math.Min(0.05, (now - lastFrame).TotalSeconds);
        lastFrame = now;

        double currentX = travel.X;
        double dx = currentX - lastTravelX;
        lastTravelX = currentX;
        if (dt > 1e-4)
        {
            double instSpeed = Math.Max(0, dx / dt);
            double smooth = 1 - Math.Exp(-dt * 12);
            smoothedSpeed += (instSpeed - smoothedSpeed) * smooth;
        }
        double speedRatio = factor > 0 ? smoothedSpeed / (RunSpeed * factor) : 0;
        character.Update(dt, factor > 0 ? Math.Max(0, dx / factor) : 0, speedRatio, running);
        UpdateTrack();

        double blend = 1 - Math.Exp(-dt * 2.5);
        waveAmplitude += (waveTarget - waveAmplitude) * blend;
        waveSpeed += (waveSpeedTarget - waveSpeed) * blend;
        wavePhase += waveSpeed * dt;
        const double wavelengths = 1.6;
        for (int i = 0; i < StripCount; i++)
        {
            double distance = 1 - (i + 0.5) / StripCount;
            double angle = 2 * Math.PI * wavelengths * distance - wavePhase;
            double reach = waveAmplitude * Math.Pow(distance, 0.85);
            stripMoves[i].Y = reach * Math.Sin(angle);
            double slope = reach * Math.Cos(angle) / 7;
            shades[i].Fill = slope > 0 ? FoldShadow : FoldLight;
            shades[i].Opacity = Math.Min(0.22, Math.Abs(slope) * (slope > 0 ? 0.2 : 0.3));
        }
    }

    private static Brush Frozen(Brush brush)
    {
        var copy = brush.CloneCurrentValue();
        copy.Freeze();
        return copy;
    }

    private static SolidColorBrush Brush(string color) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));

    private static void Shape(Canvas canvas, Shape shape, double x, double y)
    {
        Canvas.SetLeft(shape, x);
        Canvas.SetTop(shape, y);
        canvas.Children.Add(shape);
    }
}
