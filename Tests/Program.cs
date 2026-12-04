using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WellnessFlag;

static class Tests
{
    private static int assertions;
    static void Check(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new Exception(message);
    }

    [STAThread]
    static void Main(string[] args)
    {
        var now = new DateTimeOffset(2026, 12, 4, 0, 0, 0, TimeSpan.Zero);
        var schedule = new ReminderSchedule(new Preferences(), now);
        Check(schedule.TakeDue(now.AddMinutes(59)) == ReminderKind.None, "No early reminders");
        Check(schedule.TakeDue(now.AddMinutes(60)) == ReminderKind.Water, "Water at exactly 60 minutes");
        Check(schedule.TakeDue(now.AddMinutes(60)) == ReminderKind.None, "Do not repeat a due reminder");
        Check(schedule.TakeDue(now.AddMinutes(90)) == ReminderKind.Walk, "Walk at exactly 90 minutes");
        Check(schedule.TakeDue(now.AddMinutes(120)) == ReminderKind.Water, "Repeat water interval");
        Check(schedule.TakeDue(now.AddMinutes(180)) == (ReminderKind.Water | ReminderKind.Walk), "Combine simultaneous reminders");
        Check(schedule.TakeDue(now.AddDays(1)) == (ReminderKind.Water | ReminderKind.Walk), "Combine missed reminders after sleep");
        Check(schedule.TakeDue(now.AddDays(1)) == ReminderKind.None, "No reminder backlog");
        schedule.Reset(now.AddDays(1));
        Check(schedule.NextWater == now.AddDays(1).AddMinutes(60), "Resume starts fresh countdown");
        var custom = new Preferences { Character = "Boy", WaterMinutes = 1, WalkMinutes = 2, DisplaySeconds = 60 };
        var restored = JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(custom))!;
        restored.Validate();
        Check(restored.Character == "Boy" && restored.DisplaySeconds == 60, "Persist preferences");
        schedule = new ReminderSchedule(restored, now);
        Check(schedule.TakeDue(now.AddMinutes(1)) == ReminderKind.Water, "Custom interval");
        foreach (var invalid in new[]
        {
            new Preferences { WaterMinutes = 0 }, new Preferences { WalkMinutes = 1441 },
            new Preferences { DisplaySeconds = 29 }, new Preferences { DisplaySeconds = 61 },
            new Preferences { Character = "Unknown" }, new Preferences { FlagName = new string('x', 41) }
        })
        {
            bool rejected = false;
            try { invalid.Validate(); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "Reject invalid preferences");
        }
        if (Array.IndexOf(args, "--ui") >= 0) CheckWindows(args);
        Console.WriteLine("PASS: " + assertions + " focused checks.");
    }

    static void CheckWindows(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        bool saved = false, previewed = false;
        var settings = new SettingsWindow(new Preferences(), value =>
        {
            value.Validate();
            saved = value.WaterMinutes == 60 && value.WalkMinutes == 90;
        }, kind => previewed = kind == (ReminderKind.Water | ReminderKind.Walk));
        settings.Show();
        settings.UpdateLayout();
        Find<Button>(settings, button => Equals(button.Content, "Save & preview"))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(saved && previewed, "Settings save and combined preview callbacks");
        settings.Close();

        foreach (string character in new[] { "Girl", "Boy" })
        {
            var window = new ReminderWindow(new Preferences { Character = character }, ReminderKind.Water | ReminderKind.Walk);
            Check(window.Left == SystemParameters.WorkArea.Left && window.Width == SystemParameters.WorkArea.Width,
                character + " overlay is positioned in the centred band before Show()");
            window.Show();
            window.UpdateLayout();
            Check(window.IsVisible && window.Topmost && !window.ShowActivated, character + " overlay is non-activating and topmost");
            Check(window.Left >= SystemParameters.WorkArea.Left && window.Top >= SystemParameters.WorkArea.Top &&
                  window.Left + window.ActualWidth <= SystemParameters.WorkArea.Right &&
                  window.Top + window.ActualHeight <= SystemParameters.WorkArea.Bottom, character + " overlay fits work area");
            if (SystemParameters.ClientAreaAnimation)
            {
                int w = Math.Min(500, (int)window.ActualWidth), h = (int)window.ActualHeight;
                var initial = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                initial.Render((Visual)window.Content);
                byte[] pixels = new byte[w * h * 4];
                initial.CopyPixels(pixels, w * 4, 0);
                bool anyVisible = false;
                for (int i = 3; i < pixels.Length; i += 4)
                    if (pixels[i] > 0) { anyVisible = true; break; }
                Check(!anyVisible, character + " overlay has no left-edge flash before entering");
            }
            var button = Find<Button>(window, _ => true);
            Check(button.ActualHeight > 0 && button.IsVisible, "Dismiss button is rendered");
            int snapshot = Array.IndexOf(args, "--snapshot");
            if (snapshot >= 0)
            {
                var image = new RenderTargetBitmap((int)window.ActualWidth, (int)window.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                image.Render(window);
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var output = File.Create(Path.Combine(args[snapshot + 1], character + ".png"));
                encoder.Save(output);
            }
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!window.IsVisible, "Dismiss closes the overlay");
        }

        var timed = new ReminderWindow(new Preferences(), ReminderKind.Water);
        var frame = new DispatcherFrame();
        var elapsed = Stopwatch.StartNew();
        bool autoClosed = false;
        timed.Closed += (_, _) => { autoClosed = true; frame.Continue = false; };
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(35) };
        timeout.Tick += (_, _) => frame.Continue = false;
        timed.Show();
        timeout.Start();
        Dispatcher.PushFrame(frame);
        timeout.Stop();
        if (!autoClosed) timed.Close();
        // The run-off animation ends on a render frame, so allow a little frame-timing slack around 30 seconds.
        Check(autoClosed && elapsed.Elapsed.TotalSeconds >= 29.5 && elapsed.Elapsed.TotalSeconds < 32,
            "Overlay actually auto-hides after 30 seconds (took " + elapsed.Elapsed.TotalSeconds.ToString("F2") + "s)");
        app.Shutdown();
    }

    static T Find<T>(DependencyObject parent, Func<T, bool> predicate) where T : DependencyObject
    {
        return Descendants(parent).OfType<T>().First(predicate);
    }

    static System.Collections.Generic.IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            yield return child;
            foreach (var nested in Descendants(child)) yield return nested;
        }
    }
}
