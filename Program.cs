using System;
using System.IO;
using System.Security;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace WellnessFlag;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        using var mutex = new Mutex(true, @"Local\WellnessFlag.Desktop", out bool firstInstance);
        if (!firstInstance)
        {
            MessageBox.Show("Wellness Flag is already running. Right-click its flower icon in the system tray to open Settings.",
                "Wellness Flag");
            return;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var controller = new TrayController(app);
        app.Exit += (_, _) => controller.Dispose();
        controller.Start(Array.IndexOf(args, "--background") >= 0);
        app.Run();
        GC.KeepAlive(mutex);
    }
}

public sealed class TrayController : IDisposable
{
    private readonly Application app;
    private readonly Forms.NotifyIcon tray;
    private readonly Forms.ToolStripMenuItem pauseItem;
    private readonly DispatcherTimer timer;
    private Preferences preferences;
    private ReminderSchedule schedule;
    private SettingsWindow? settings;
    private ReminderWindow? reminder;
    private bool paused;
    private readonly System.Drawing.Icon trayIcon;
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WellnessFlag", "settings.json");

    public TrayController(Application app)
    {
        this.app = app;
        preferences = Load();
        SyncStartup(preferences.StartAtSignIn);
        schedule = new ReminderSchedule(preferences, DateTimeOffset.UtcNow);
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Settings", null, (_, _) => OpenSettings());
        menu.Items.Add("Preview water reminder", null, (_, _) => ShowReminder(ReminderKind.Water));
        menu.Items.Add("Preview walk reminder", null, (_, _) => ShowReminder(ReminderKind.Walk));
        pauseItem = new Forms.ToolStripMenuItem("Pause reminders", null, (_, _) => TogglePause());
        menu.Items.Add(pauseItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => app.Shutdown());
        trayIcon = CreateTrayIcon();
        tray = new Forms.NotifyIcon
        {
            Icon = trayIcon, Text = "Wellness Flag - water & stretch", ContextMenuStrip = menu, Visible = true
        };
        tray.DoubleClick += (_, _) => OpenSettings();
        timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) =>
        {
            if (paused) return;
            var due = schedule.TakeDue(DateTimeOffset.UtcNow);
            if (due != ReminderKind.None) ShowReminder(due);
        };
    }

    public void Start(bool background)
    {
        timer.Start();
        if (!background) OpenSettings();
    }

    private static System.Drawing.Icon CreateTrayIcon()
    {
        using var bitmap = new System.Drawing.Bitmap(32, 32);
        using var graphics = System.Drawing.Graphics.FromImage(bitmap);
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        graphics.Clear(System.Drawing.Color.Transparent);
        using var petal = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(86, 157, 132));
        for (int i = 0; i < 6; i++)
        {
            double angle = i * Math.PI / 3;
            graphics.FillEllipse(petal, 10 + (float)Math.Cos(angle) * 8, 10 + (float)Math.Sin(angle) * 8, 12, 12);
        }
        graphics.FillEllipse(System.Drawing.Brushes.Gold, 11, 11, 10, 10);
        var handle = bitmap.GetHicon();
        try { return (System.Drawing.Icon)System.Drawing.Icon.FromHandle(handle).Clone(); }
        finally { DestroyIcon(handle); }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr handle);

    private static Preferences Load()
    {
        if (!File.Exists(SettingsPath)) return new Preferences();
        try
        {
            var result = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(SettingsPath))
                ?? throw new JsonException("The settings file is empty.");
            result.Validate();
            return result;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                   ex is JsonException || ex is ArgumentException || ex is SecurityException)
        {
            MessageBox.Show("Saved settings could not be loaded. Defaults will be used until you save again.\n\n" + ex.Message,
                "Wellness Flag - settings error", MessageBoxButton.OK, MessageBoxImage.Warning);
            return new Preferences();
        }
    }

    private void Save(Preferences value)
    {
        value.Validate();
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        string temporary = SettingsPath + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
        try
        {
            ApplyStartup(value.StartAtSignIn);
            File.Move(temporary, SettingsPath, true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
        bool reset = value.WaterMinutes != preferences.WaterMinutes || value.WalkMinutes != preferences.WalkMinutes;
        preferences = value;
        if (reset) schedule = new ReminderSchedule(preferences, DateTimeOffset.UtcNow);
    }

    private static void ApplyStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (enabled)
            key.SetValue("WellnessFlag", "\"" + Environment.ProcessPath + "\" --background");
        else
            key.DeleteValue("WellnessFlag", false);
    }

    // Keeps the sign-in entry in sync with preferences (and the current exe path) on every launch.
    private static void SyncStartup(bool enabled)
    {
        try { ApplyStartup(enabled); }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException) { }
    }

    private void OpenSettings()
    {
        if (settings != null) { settings.Activate(); return; }
        settings = new SettingsWindow(preferences, Save, kind => ShowReminder(kind));
        settings.Closed += (_, _) => settings = null;
        settings.Show();
    }

    private void TogglePause()
    {
        paused = !paused;
        pauseItem.Text = paused ? "Resume reminders" : "Pause reminders";
        tray.Text = paused ? "Wellness Flag - paused" : "Wellness Flag - water & stretch";
        if (paused) reminder?.Close();
        else schedule.Reset(DateTimeOffset.UtcNow);
    }

    private void ShowReminder(ReminderKind kind)
    {
        if (reminder != null) kind |= reminder.Kind;
        reminder?.Close();
        var window = new ReminderWindow(preferences, kind);
        reminder = window;
        window.Closed += (_, _) => { if (ReferenceEquals(reminder, window)) reminder = null; };
        window.Show();
    }

    public void Dispose()
    {
        timer.Stop();
        reminder?.Close();
        settings?.Close();
        tray.Visible = false;
        tray.ContextMenuStrip?.Dispose();
        tray.Dispose();
        trayIcon.Dispose();
    }
}
