using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace StartupManagerApp.Models;

public enum StartupEntrySource
{
    CurrentUserRun,
    LocalMachineRun,
    CurrentUserRunOnce,
    LocalMachineRunOnce,
    UserStartupFolder,
    CommonStartupFolder
}

public enum StartupEntryHealth
{
    Unknown,
    Available,
    MissingTarget,
    InvalidCommand,
    PermissionRequired,
    CheckFailed
}

public sealed class StartupEntry
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Command { get; set; } = string.Empty;

    public StartupEntrySource Source { get; init; }

    public string SourceLabel { get; init; } = string.Empty;

    public string StoragePath { get; init; } = string.Empty;

    public string? ResolvedPath { get; set; }

    public bool TargetExists { get; set; }

    public bool CanEdit { get; init; }

    public StartupEntryHealth Health { get; set; } = StartupEntryHealth.Unknown;

    public string HealthLabel => Health switch
    {
        StartupEntryHealth.Available => "可用",
        StartupEntryHealth.MissingTarget => "目标不存在",
        StartupEntryHealth.InvalidCommand => "命令无效",
        StartupEntryHealth.PermissionRequired => "需要管理员权限",
        StartupEntryHealth.CheckFailed => "检查失败",
        _ => "未检查"
    };

    public IBrush HealthBrush => Health switch
    {
        StartupEntryHealth.MissingTarget or StartupEntryHealth.InvalidCommand or StartupEntryHealth.CheckFailed => Brushes.Firebrick,
        StartupEntryHealth.Available => Brushes.SeaGreen,
        StartupEntryHealth.PermissionRequired => Brushes.DarkOrange,
        _ => Brushes.SlateGray
    };

    public Bitmap? IconImage { get; set; }

    public long LastCheckMilliseconds { get; set; }
}
