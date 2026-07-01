namespace StartupManagerApp.Models;

public sealed class BootPerformanceSummary
{
    public string Title { get; init; } = "暂无启动性能数据";

    public string Details { get; init; } = "Windows 启动性能日志不可用或暂未读取。";

    public int? BootDurationMilliseconds { get; init; }

    public int? MainPathBootTimeMilliseconds { get; init; }

    public DateTimeOffset? TimeCreated { get; init; }

}
