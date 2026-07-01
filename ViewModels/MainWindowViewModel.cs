using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StartupManagerApp.Models;
using StartupManagerApp.Services;

namespace StartupManagerApp.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly StartupManagerService _service = new();

    [ObservableProperty]
    private ObservableCollection<StartupEntry> entries = new();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectedCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveSelectedCommand))]
    private StartupEntry? selectedEntry;

    [ObservableProperty]
    private string editName = string.Empty;

    [ObservableProperty]
    private string editCommand = string.Empty;

    [ObservableProperty]
    private string newName = string.Empty;

    [ObservableProperty]
    private string newCommand = string.Empty;

    [ObservableProperty]
    private bool addToStartupFolder;

    [ObservableProperty]
    private string statusMessage = "准备就绪";

    [ObservableProperty]
    private BootPerformanceSummary bootSummary = new();

    public IEnumerable<IGrouping<string, StartupEntry>> EntriesBySource => Entries.GroupBy(e => e.SourceLabel).OrderBy(g => g.Key);

    public int TotalCount => Entries.Count;

    public int AvailableCount => Entries.Count(e => e.Health == StartupEntryHealth.Available);

    public int MissingCount => Entries.Count(e => e.Health == StartupEntryHealth.MissingTarget || e.Health == StartupEntryHealth.InvalidCommand);

    public MainWindowViewModel()
    {
        Refresh();
    }

    partial void OnSelectedEntryChanged(StartupEntry? value)
    {
        EditName = value?.Name ?? string.Empty;
        EditCommand = value?.Command ?? string.Empty;
    }

    [RelayCommand]
    private void Refresh()
    {
        try
        {
            Entries = new ObservableCollection<StartupEntry>(_service.GetEntries());
            BootSummary = _service.GetBootPerformanceSummary();
            StatusMessage = $"已加载 {Entries.Count} 个自启动项";
            OnPropertyChanged(nameof(EntriesBySource));
            OnPropertyChanged(nameof(TotalCount));
            OnPropertyChanged(nameof(AvailableCount));
            OnPropertyChanged(nameof(MissingCount));
        }
        catch (Exception ex)
        {
            StatusMessage = "刷新失败：" + ex.Message;
        }
    }

    [RelayCommand]
    private void AddEntry()
    {
        try
        {
            if (AddToStartupFolder)
            {
                _service.AddStartupFolderEntry(NewName, NewCommand);
            }
            else
            {
                _service.AddRegistryEntry(NewName, NewCommand);
            }

            NewName = string.Empty;
            NewCommand = string.Empty;
            StatusMessage = "已新增自启动项";
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = "新增失败：" + ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedEntry))]
    private void SaveSelected()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        try
        {
            _service.UpdateEntry(SelectedEntry, EditName, EditCommand);
            StatusMessage = "已保存修改";
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = "保存失败：" + ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedEntry))]
    private void DeleteSelected()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        try
        {
            _service.DeleteEntry(SelectedEntry);
            SelectedEntry = null;
            StatusMessage = "已删除自启动项";
            Refresh();
        }
        catch (Exception ex)
        {
            StatusMessage = "删除失败：" + ex.Message;
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedEntry))]
    private void CheckSelected()
    {
        if (SelectedEntry is null)
        {
            return;
        }

        _service.CheckAvailability(SelectedEntry);
        StatusMessage = $"{SelectedEntry.Name} 检查完成：{SelectedEntry.HealthLabel}";
        OnPropertyChanged(nameof(Entries));
    }

    private bool HasSelectedEntry() => SelectedEntry is not null;
}
