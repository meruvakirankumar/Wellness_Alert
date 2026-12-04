using System;

namespace WellnessFlag;

public sealed class Preferences
{
    public string Character { get; set; } = "Girl";
    public int WaterMinutes { get; set; } = 60;
    public int WalkMinutes { get; set; } = 90;
    public int DisplaySeconds { get; set; } = 30;
    public bool StartAtSignIn { get; set; } = true;
    private string flagName = "";
    public string FlagName { get => flagName; set => flagName = value?.Trim() ?? ""; }

    public void Validate()
    {
        if (FlagName.Length > 40)
            throw new ArgumentException("The name on the flag must be 40 characters or fewer.");
        if (Character != "Boy" && Character != "Girl")
            throw new ArgumentException("Choose Boy or Girl.");
        if (WaterMinutes < 1 || WaterMinutes > 1440 || WalkMinutes < 1 || WalkMinutes > 1440)
            throw new ArgumentException("Reminder intervals must be between 1 and 1440 minutes.");
        if (DisplaySeconds < 30 || DisplaySeconds > 60)
            throw new ArgumentException("Display duration must be between 30 and 60 seconds.");
    }
}

[Flags]
public enum ReminderKind { None = 0, Water = 1, Walk = 2 }

public sealed class ReminderSchedule
{
    private readonly TimeSpan waterInterval;
    private readonly TimeSpan walkInterval;
    public DateTimeOffset NextWater { get; private set; }
    public DateTimeOffset NextWalk { get; private set; }

    public ReminderSchedule(Preferences preferences, DateTimeOffset now)
    {
        preferences.Validate();
        waterInterval = TimeSpan.FromMinutes(preferences.WaterMinutes);
        walkInterval = TimeSpan.FromMinutes(preferences.WalkMinutes);
        Reset(now);
    }

    public void Reset(DateTimeOffset now)
    {
        NextWater = now + waterInterval;
        NextWalk = now + walkInterval;
    }

    public ReminderKind TakeDue(DateTimeOffset now)
    {
        ReminderKind result = ReminderKind.None;
        if (now >= NextWater)
        {
            result |= ReminderKind.Water;
            NextWater = now + waterInterval;
        }
        if (now >= NextWalk)
        {
            result |= ReminderKind.Walk;
            NextWalk = now + walkInterval;
        }
        return result;
    }
}
