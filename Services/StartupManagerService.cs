using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Avalonia.Media.Imaging;
using Microsoft.Win32;
using StartupManagerApp.Models;

namespace StartupManagerApp.Services;

public sealed class StartupManagerService
{
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunOncePath = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";

    public IReadOnlyList<StartupEntry> GetEntries()
    {
        var entries = new List<StartupEntry>();
        AddRegistryEntries(entries, Registry.CurrentUser, RunPath, StartupEntrySource.CurrentUserRun, "当前用户注册表 Run", true);
        AddRegistryEntries(entries, Registry.LocalMachine, RunPath, StartupEntrySource.LocalMachineRun, "本机注册表 Run", false);
        AddRegistryEntries(entries, Registry.CurrentUser, RunOncePath, StartupEntrySource.CurrentUserRunOnce, "当前用户注册表 RunOnce", true);
        AddRegistryEntries(entries, Registry.LocalMachine, RunOncePath, StartupEntrySource.LocalMachineRunOnce, "本机注册表 RunOnce", false);
        AddFolderEntries(entries, Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartupEntrySource.UserStartupFolder, "当前用户启动文件夹", true);
        AddFolderEntries(entries, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), StartupEntrySource.CommonStartupFolder, "公共启动文件夹", false);

        foreach (var entry in entries)
        {
            CheckAvailability(entry);
        }

        return entries.OrderBy(e => e.SourceLabel).ThenBy(e => e.Name).ToList();
    }

    public void AddRegistryEntry(string name, string command)
    {
        ValidateNameAndCommand(name, command);
        using var key = Registry.CurrentUser.CreateSubKey(RunPath, true) ?? throw new InvalidOperationException("无法打开当前用户自启动注册表。");
        key.SetValue(name.Trim(), command.Trim(), RegistryValueKind.String);
    }

    public void AddStartupFolderEntry(string name, string command)
    {
        ValidateNameAndCommand(name, command);
        var startupFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        Directory.CreateDirectory(startupFolder);

        var safeName = Regex.Replace(name.Trim(), "[\\/:*?\"<>|]", "_");
        var cmdPath = Path.Combine(startupFolder, safeName + ".cmd");

        // 用 .cmd 启动器避免依赖 Windows Shell COM 创建快捷方式，也便于后续直接编辑命令。
        var content = "@echo off" + Environment.NewLine + "start \"\" " + command.Trim() + Environment.NewLine;
        File.WriteAllText(cmdPath, content, Encoding.Default);
    }

    public void UpdateEntry(StartupEntry entry, string newName, string newCommand)
    {
        ValidateNameAndCommand(newName, newCommand);

        switch (entry.Source)
        {
            case StartupEntrySource.CurrentUserRun:
                UpdateRegistryEntry(Registry.CurrentUser, RunPath, entry.Name, newName, newCommand);
                break;
            case StartupEntrySource.CurrentUserRunOnce:
                UpdateRegistryEntry(Registry.CurrentUser, RunOncePath, entry.Name, newName, newCommand);
                break;
            case StartupEntrySource.LocalMachineRun:
                UpdateRegistryEntry(Registry.LocalMachine, RunPath, entry.Name, newName, newCommand);
                break;
            case StartupEntrySource.LocalMachineRunOnce:
                UpdateRegistryEntry(Registry.LocalMachine, RunOncePath, entry.Name, newName, newCommand);
                break;
            case StartupEntrySource.UserStartupFolder:
            case StartupEntrySource.CommonStartupFolder:
                UpdateFolderEntry(entry, newName, newCommand);
                break;
        }
    }

    public void DeleteEntry(StartupEntry entry)
    {
        switch (entry.Source)
        {
            case StartupEntrySource.CurrentUserRun:
                DeleteRegistryEntry(Registry.CurrentUser, RunPath, entry.Name);
                break;
            case StartupEntrySource.CurrentUserRunOnce:
                DeleteRegistryEntry(Registry.CurrentUser, RunOncePath, entry.Name);
                break;
            case StartupEntrySource.LocalMachineRun:
                DeleteRegistryEntry(Registry.LocalMachine, RunPath, entry.Name);
                break;
            case StartupEntrySource.LocalMachineRunOnce:
                DeleteRegistryEntry(Registry.LocalMachine, RunOncePath, entry.Name);
                break;
            case StartupEntrySource.UserStartupFolder:
            case StartupEntrySource.CommonStartupFolder:
                File.Delete(entry.StoragePath);
                break;
        }
    }

    public BootPerformanceSummary GetBootPerformanceSummary()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = "wevtutil.exe",
                Arguments = "qe Microsoft-Windows-Diagnostics-Performance/Operational /q:\"*[System[(EventID=100)]]\" /f:xml /c:1 /rd:true",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });

            if (process is null)
            {
                return new BootPerformanceSummary();
            }

            var xml = process.StandardOutput.ReadToEnd();
            process.WaitForExit(3000);

            if (string.IsNullOrWhiteSpace(xml))
            {
                return new BootPerformanceSummary { Details = "未读取到 Windows 启动诊断事件，可能是日志未启用或权限不足。" };
            }

            var document = XDocument.Parse(xml);
            var bootDuration = GetEventDataInt(document, "BootTime");
            var mainPathBootTime = GetEventDataInt(document, "MainPathBootTime");
            var created = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "TimeCreated")?.Attribute("SystemTime")?.Value;
            DateTimeOffset.TryParse(created, out var createdAt);

            return new BootPerformanceSummary
            {
                Title = bootDuration is > 0 ? $"最近一次开机约 {bootDuration.Value / 1000.0:F1} 秒" : "已读取启动性能事件",
                Details = mainPathBootTime is > 0 ? $"主启动路径耗时约 {mainPathBootTime.Value / 1000.0:F1} 秒。数据来自 Windows Diagnostics-Performance EventID 100。" : "已读取 Windows 启动性能日志，但未找到主启动路径耗时。",
                BootDurationMilliseconds = bootDuration,
                MainPathBootTimeMilliseconds = mainPathBootTime,
                TimeCreated = createdAt == default ? null : createdAt
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or SecurityException or System.ComponentModel.Win32Exception or UnauthorizedAccessException or System.Xml.XmlException)
        {
            return new BootPerformanceSummary
            {
                Details = "读取启动性能日志失败：" + ex.Message
            };
        }
    }

    public void CheckAvailability(StartupEntry entry)
    {
        var watch = Stopwatch.StartNew();
        var path = ResolveExecutablePath(entry.Command);
        entry.ResolvedPath = path;
        entry.TargetExists = !string.IsNullOrWhiteSpace(path) && File.Exists(path);
        entry.Health = string.IsNullOrWhiteSpace(entry.Command)
            ? StartupEntryHealth.InvalidCommand
            : entry.TargetExists || File.Exists(entry.StoragePath)
                ? StartupEntryHealth.Available
                : StartupEntryHealth.MissingTarget;
        entry.IconImage = LoadIconImage(entry.ResolvedPath, entry.StoragePath);
        watch.Stop();
        entry.LastCheckMilliseconds = watch.ElapsedMilliseconds;
    }

    private static void AddRegistryEntries(List<StartupEntry> entries, RegistryKey hive, string subKeyPath, StartupEntrySource source, string label, bool canEdit)
    {
        try
        {
            using var key = hive.OpenSubKey(subKeyPath, false);
            if (key is null)
            {
                return;
            }

            foreach (var valueName in key.GetValueNames())
            {
                entries.Add(new StartupEntry
                {
                    Id = source + ":" + valueName,
                    Name = valueName,
                    Command = key.GetValue(valueName)?.ToString() ?? string.Empty,
                    Source = source,
                    SourceLabel = label,
                    StoragePath = hive.Name + @"\" + subKeyPath,
                    CanEdit = canEdit
                });
            }
        }
        catch (SecurityException)
        {
        }
    }

    private static void AddFolderEntries(List<StartupEntry> entries, string folder, StartupEntrySource source, string label, bool canEdit)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder))
        {
            entries.Add(new StartupEntry
            {
                Id = source + ":" + file,
                Name = Path.GetFileNameWithoutExtension(file),
                Command = file,
                Source = source,
                SourceLabel = label,
                StoragePath = file,
                CanEdit = canEdit || source == StartupEntrySource.UserStartupFolder
            });
        }
    }

    private static void UpdateRegistryEntry(RegistryKey hive, string path, string oldName, string newName, string newCommand)
    {
        using var key = hive.OpenSubKey(path, true) ?? throw new InvalidOperationException("无法打开注册表位置。");
        if (!string.Equals(oldName, newName, StringComparison.OrdinalIgnoreCase))
        {
            key.DeleteValue(oldName, false);
        }

        key.SetValue(newName.Trim(), newCommand.Trim(), RegistryValueKind.String);
    }

    private static void DeleteRegistryEntry(RegistryKey hive, string path, string name)
    {
        using var key = hive.OpenSubKey(path, true) ?? throw new InvalidOperationException("无法打开注册表位置。");
        key.DeleteValue(name, false);
    }

    private static void UpdateFolderEntry(StartupEntry entry, string newName, string newCommand)
    {
        var directory = Path.GetDirectoryName(entry.StoragePath) ?? throw new InvalidOperationException("启动文件夹路径无效。");
        var extension = string.Equals(Path.GetExtension(entry.StoragePath), ".cmd", StringComparison.OrdinalIgnoreCase) ? ".cmd" : Path.GetExtension(entry.StoragePath);
        var newPath = Path.Combine(directory, Regex.Replace(newName.Trim(), "[\\/:*?\"<>|]", "_") + extension);

        if (!string.Equals(entry.StoragePath, newPath, StringComparison.OrdinalIgnoreCase))
        {
            File.Move(entry.StoragePath, newPath, true);
        }

        // 只有本工具创建的 .cmd 启动器能安全改写命令；其他快捷方式/程序文件只重命名，避免破坏原文件。
        if (string.Equals(extension, ".cmd", StringComparison.OrdinalIgnoreCase))
        {
            File.WriteAllText(newPath, "@echo off" + Environment.NewLine + "start \"\" " + newCommand.Trim() + Environment.NewLine, Encoding.Default);
        }
    }

    private static void ValidateNameAndCommand(string name, string command)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("名称不能为空。", nameof(name));
        }

        if (string.IsNullOrWhiteSpace(command))
        {
            throw new ArgumentException("启动命令不能为空。", nameof(command));
        }
    }

    private static string? ResolveExecutablePath(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return null;
        }

        var trimmed = command.Trim();
        if (File.Exists(trimmed))
        {
            return trimmed;
        }

        if (trimmed.StartsWith('"'))
        {
            var endQuote = trimmed.IndexOf('"', 1);
            if (endQuote > 1)
            {
                return trimmed[1..endQuote];
            }
        }

        var firstToken = trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return firstToken is null ? null : Environment.ExpandEnvironmentVariables(firstToken);
    }

    private static int? GetEventDataInt(XDocument document, string name)
    {
        var value = document.Descendants().FirstOrDefault(e => e.Name.LocalName == "Data" && e.Attribute("Name")?.Value == name)?.Value;
        return int.TryParse(value, out var result) ? result : null;
    }

    private static Avalonia.Media.Imaging.Bitmap? LoadIconImage(string? resolvedPath, string fallbackPath)
    {
        var iconPath = !string.IsNullOrWhiteSpace(resolvedPath) && File.Exists(resolvedPath)
            ? resolvedPath
            : File.Exists(fallbackPath)
                ? fallbackPath
                : null;

        if (iconPath is null)
        {
            return null;
        }

        try
        {
            using var icon = Icon.ExtractAssociatedIcon(iconPath);
            if (icon is null)
            {
                return null;
            }

            // Avalonia 不能直接显示 Win32 Icon，这里通过 PNG 内存流桥接系统图标和跨平台图片控件。
            using var bitmap = icon.ToBitmap();
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            stream.Position = 0;
            return new Avalonia.Media.Imaging.Bitmap(stream);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
