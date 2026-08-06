using System.Windows;
using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Scheduling;
using ScheduledOrderHelper.App.Security;
using ScheduledOrderHelper.App.Storage;
using ScheduledOrderHelper.App.ViewModels;

namespace ScheduledOrderHelper.App;

public partial class MainWindow : Window
{
    private static readonly Uri TaobaoHomeUri = new("https://www.taobao.com/");
    private readonly ITaskRepository _repository;
    private readonly MainWindowViewModel _viewModel;
    private readonly WebView2BrowserSession _browser;
    private OrderTask? _activeTask;

    public MainWindow()
    {
        InitializeComponent();
        var paths = AppPaths.CreateDefault();
        _repository = new JsonTaskRepository(paths.TaskStoreFile);
        _viewModel = new MainWindowViewModel(new SystemClock());
        _browser = new WebView2BrowserSession(BrowserView, paths.WebView2DataDirectory);
        DataContext = _viewModel;
        Loaded += MainWindow_Loaded;
    }

    private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _activeTask = await _repository.GetActiveAsync(CancellationToken.None);
            _viewModel.HasActiveTask = _activeTask is not null;
            if (_activeTask is not null)
            {
                _viewModel.StatusText = $"已有任务：{_activeTask.ProductId}，状态 {_activeTask.Status}。";
            }

            await _browser.InitializeAsync(CancellationToken.None);
            await _browser.NavigateAsync(TaobaoHomeUri, CancellationToken.None);
        }
        catch (WebViewRuntimeMissingException)
        {
            _viewModel.StatusText = $"缺少 WebView2 Runtime，请从微软官方下载：{WebViewRuntimeMissingException.OfficialDownloadUri}";
        }
        catch (Exception exception)
        {
            _viewModel.StatusText = $"初始化失败：{exception.Message}";
        }
    }

    private async void OpenLogin_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _browser.NavigateAsync(TaobaoHomeUri, CancellationToken.None);
            _viewModel.StatusText = "请在右侧淘宝页面完成登录。";
        }
        catch (Exception exception)
        {
            _viewModel.StatusText = $"无法打开淘宝：{exception.Message}";
        }
    }

    private async void ReadProduct_Click(object sender, RoutedEventArgs e)
    {
        if (!TaobaoUrlPolicy.TryNormalize(_viewModel.ProductUrl, out var link, out var error))
        {
            _viewModel.StatusText = error;
            return;
        }

        try
        {
            _viewModel.StatusText = "正在读取商品页面…";
            await _browser.NavigateAsync(link!.Uri, CancellationToken.None);
            var result = await _browser.ReadProductAsync(CancellationToken.None);
            if (!result.Ok)
            {
                _viewModel.StatusText = result.Error!.Message;
                return;
            }

            _viewModel.ApplyProduct(result.Data!);
        }
        catch (Exception exception)
        {
            _viewModel.StatusText = $"读取商品失败：{exception.Message}";
        }
    }

    private async void SaveTask_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var task = _viewModel.BuildTask();
            await _repository.SaveAsync(task, CancellationToken.None);
            _activeTask = task;
            _viewModel.HasActiveTask = true;
            _viewModel.StatusText = $"任务已保存，将在 {task.ScheduledAt:yyyy-MM-dd HH:mm zzz} 开始。";
            OnTaskSaved(task);
        }
        catch (Exception exception)
        {
            _viewModel.StatusText = $"保存任务失败：{exception.Message}";
        }
    }

    private async void CancelTask_Click(object sender, RoutedEventArgs e)
    {
        if (_activeTask is null)
        {
            return;
        }

        try
        {
            _activeTask.Cancel();
            await _repository.SaveAsync(_activeTask, CancellationToken.None);
            _viewModel.HasActiveTask = false;
            _viewModel.StatusText = "当前任务已取消。";
            OnTaskCancelled(_activeTask);
            _activeTask = null;
        }
        catch (Exception exception)
        {
            _viewModel.StatusText = $"取消任务失败：{exception.Message}";
        }
    }

    protected virtual void OnTaskSaved(OrderTask task)
    {
    }

    protected virtual void OnTaskCancelled(OrderTask task)
    {
    }
}
