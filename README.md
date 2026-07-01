# 自启动管理器 StartupManagerApp

一个基于 Avalonia 的 Windows 本地桌面应用，用于查看、检查和管理电脑开机自动启动程序。

## 截图

当前界面采用浅色卡片式布局，点击卡片即可选中启动项并在右侧编辑。

## 功能

- 查看自启动项：当前用户/本机注册表 `Run`、`RunOnce`，当前用户/公共启动文件夹。
- 新增自启动项：默认写入当前用户注册表 `Run`，也可写入当前用户启动文件夹。
- 修改和删除自启动项：支持注册表项和启动文件夹文件。
- 可用性检查：解析启动命令中的可执行文件路径，标记可用或目标不存在。
- 异常高亮：目标不存在、命令无效、检查失败等状态会以红色显示。
- 启动耗时统计：读取 Windows `Diagnostics-Performance` 日志中最近一次 EventID 100 的开机耗时。
- 卡片式展示：点击卡片即可选中并编辑，能解析到程序图标时会显示图标。

## 技术栈

- .NET 9
- Avalonia 11
- CommunityToolkit.Mvvm
- Windows Registry / Startup Folder / Diagnostics-Performance Event Log

## 开发环境

- Windows 10/11
- .NET SDK 9 或更高版本

## 克隆和运行

```powershell
git clone https://github.com/YR-yangrui/StartupManagerApp.git
cd StartupManagerApp
dotnet run --project StartupManagerApp.csproj
```

## 打包

发布为 Windows x64 自包含单文件 exe：

```powershell
dotnet publish StartupManagerApp.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

打包后文件位于：

```text
publish/StartupManagerApp.exe
```

## 分享 exe

`publish/StartupManagerApp.exe` 是 Windows x64 自包含单文件版本，通常可以直接复制给别人运行，不需要额外安装 .NET 运行时。

## 权限说明

- 当前用户注册表和当前用户启动文件夹通常不需要管理员权限。
- `HKEY_LOCAL_MACHINE` 与公共启动文件夹可能需要管理员权限，普通权限下修改或删除可能失败。
- 开机耗时统计依赖 Windows 启动诊断事件日志；如果系统未记录或权限不足，界面会显示读取失败原因。

## 当前实现边界

- 启动文件夹新增项使用 `.cmd` 启动器，避免依赖 Windows Shell COM 创建快捷方式。
- 修改启动文件夹中的非 `.cmd` 文件时只重命名，不改写文件内容，避免破坏原始快捷方式或程序文件。

## 许可证

MIT
