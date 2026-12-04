using System;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WellnessFlag;

public sealed class SettingsWindow : Window
{
    private readonly ComboBox character;
    private readonly TextBox name;
    private readonly TextBox water;
    private readonly TextBox walk;
    private readonly TextBox seconds;
    private readonly CheckBox startup;
    private readonly TextBlock status;

    public SettingsWindow(Preferences preferences, Action<Preferences> save, Action<ReminderKind> preview)
    {
        Title = "Wellness Flag";
        Width = 480;
        Height = 740;
        MinWidth = 440;
        MinHeight = 600;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = new SolidColorBrush(Color.FromRgb(245, 248, 246));
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 14;
        var panel = new StackPanel { Margin = new Thickness(30) };
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        panel.Children.Add(new TextBlock { Text = "A little nudge, a healthier day.", FontSize = 24, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(new TextBlock { Text = "Your desktop buddy brings water and movement reminders on a flag.", Margin = new Thickness(0, 10, 0, 20), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DimGray });
        Label(panel, "Your flag bearer");
        character = new ComboBox { ItemsSource = new[] { "Girl", "Boy" }, ToolTip = "Both are trail explorers with a backpack", SelectedItem = preferences.Character, Padding = new Thickness(8) };
        panel.Children.Add(character);
        Label(panel, "Name on the flag (optional)");
        name = new TextBox { Text = preferences.FlagName, Padding = new Thickness(8), MaxLength = 40 };
        System.Windows.Automation.AutomationProperties.SetName(name, "Name on the flag");
        panel.Children.Add(name);
        water = Field(panel, "Drink water every (minutes)", preferences.WaterMinutes);
        walk = Field(panel, "Walk and stretch every (minutes)", preferences.WalkMinutes);
        seconds = Field(panel, "Show each reminder for (30-60 seconds)", preferences.DisplaySeconds);
        startup = new CheckBox { Content = "Start when I sign in to Windows", IsChecked = preferences.StartAtSignIn, Margin = new Thickness(0, 18, 0, 14) };
        panel.Children.Add(startup);
        var buttons = new WrapPanel();
        var saveButton = new Button { Content = "Save settings", Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, 0, 10, 8), IsDefault = true };
        var previewButton = new Button { Content = "Save & preview", Padding = new Thickness(16, 9, 16, 9), Margin = new Thickness(0, 0, 0, 8) };
        buttons.Children.Add(saveButton);
        buttons.Children.Add(previewButton);
        panel.Children.Add(buttons);
        status = new TextBlock { Text = "Running in the system tray. Closing this window keeps reminders on.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 12, 0, 0), Foreground = Brushes.DarkSlateGray };
        panel.Children.Add(status);
        panel.Children.Add(new TextBlock { Text = "Right-click the flower tray icon to preview, pause, or exit. Timers run while this app is open. Changing intervals or resuming restarts the countdowns; missed reminders after sleep are combined.", TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(0, 14, 0, 0), Foreground = Brushes.DimGray });
        saveButton.Click += (_, _) => Save(false);
        previewButton.Click += (_, _) => Save(true);

        void Save(bool showPreview)
        {
            try
            {
                if (!int.TryParse(water.Text, out int waterMinutes) ||
                    !int.TryParse(walk.Text, out int walkMinutes) ||
                    !int.TryParse(seconds.Text, out int displaySeconds))
                    throw new ArgumentException("Enter whole numbers for intervals and duration.");
                var value = new Preferences
                {
                    Character = character.SelectedItem as string ?? "",
                    FlagName = name.Text,
                    WaterMinutes = waterMinutes,
                    WalkMinutes = walkMinutes,
                    DisplaySeconds = displaySeconds,
                    StartAtSignIn = startup.IsChecked == true
                };
                save(value);
                status.Text = "Saved. Reminders are running in the system tray.";
                if (showPreview) preview(ReminderKind.Water | ReminderKind.Walk);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException ||
                                       ex is UnauthorizedAccessException || ex is SecurityException)
            {
                status.Text = "Settings were not saved. " + ex.Message;
                MessageBox.Show(this, status.Text, "Wellness Flag", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }

    private static void Label(Panel panel, string text) =>
        panel.Children.Add(new TextBlock { Text = text, Margin = new Thickness(0, 10, 0, 6), FontWeight = FontWeights.SemiBold });

    private static TextBox Field(Panel panel, string label, int value)
    {
        Label(panel, label);
        var field = new TextBox { Text = value.ToString(), Padding = new Thickness(8), MaxLength = 6 };
        System.Windows.Automation.AutomationProperties.SetName(field, label);
        panel.Children.Add(field);
        return field;
    }
}
