using System.ComponentModel;
using System.Windows;
using ScheduledOrderHelper.App.Browser;
using ScheduledOrderHelper.App.Domain;
using ScheduledOrderHelper.App.Scheduling;
using ScheduledOrderHelper.App.Security;
using ScheduledOrderHelper.App.Services;
using ScheduledOrderHelper.App.Storage;
using ScheduledOrderHelper.App.ViewModels;
using ScheduledOrderHelper.App.Views;

namespace ScheduledOrderHelper.App;

public partial class MainWindow : Window
{
    private static readonly Uri TaobaoHomeUri = new("https://www.taobao.com/");
    private readonly ITaskRepository _repository;
    private readonly IClock _clock;
    private readonly MainWindowViewModel _viewModel;
    private readonly WebView2BrowserSession _browser;
    private readonly ProductPriceCoordinator _priceCoordinator;
    private readonly ProductSetupWorkflow _productSetupWorkflow;
    private readonly OrderTaskCoordinator _coordinator;
    private readonly TrayIconService _trayIcon;
    private readonly PowerModeMonitor _powerModeMonitor;
    private readonly MahApps.Metro.Controls.DateTimePicker _scheduledAtPicker;
    private OrderTask? _activeTask;
    private CancellationTokenSource? _taskCancellation;
    private CancellationTokenSource? _addressLoginSkipCancellation;
    private bool _allowExit;

    public MainWindow()
    {
        InitializeComponent();
        var paths = AppPaths.CreateDefault();
        _clock = new SystemClock();
        _repository = new JsonTaskRepository(paths.TaskStoreFile);
        _viewModel = new MainWindowViewModel(_clock);
        _scheduledAtPicker = ScheduledDateTimePickerFactory.Create();
        _scheduledAtPicker.SelectedDateTime = _viewModel.ScheduledLocalTime;
        _scheduledAtPicker.SelectedDateTimeChanged += ScheduledAtPicker_SelectedDateTimeChanged;
        ScheduledAtHost.Content = _scheduledAtPicker;
        _browser = new WebView2BrowserSession(BrowserView, paths.WebView2DataDirectory);
        _priceCoordinator = new ProductPriceCoordinator(_browser, _viewModel);
        _productSetupWorkflow = new ProductSetupWorkflow(_browser);
        _viewModel.PriceResolutionRequested += ViewModel_PriceResolutionRequested;
        var notifications = new DesktopNotificationService(new WpfAlertPresenter(this));
        var diagnostics = new FileDiagnosticLogger(paths.LogDirectory);
        _coordinator = new OrderTaskCoordinator(
            _repository,
            _browser,
            _clock,
            new RetryPolicy(Random.Shared),
            notifications,
            diagnostics);
        _trayIcon = new TrayIconService(ShowFromTray, ShowTaskStatus, RequestExit);
        _powerModeMonitor = new PowerModeMonitor(OnSystemResume);
        DataContext = _viewModel;
        Loaded += MainWindow_Loaded;
        Closing += MainWindow_Closing;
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
            await RecoverActiveTaskAsync();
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
        if (ActiveTaskPolicy.BlocksNewSetup(_activeTask))
        {
            _viewModel.StatusText = "已有活动任务，不能重新读取商品或第一条地址。";
            return;
        }

        if (!TaobaoUrlPolicy.TryNormalize(_viewModel.ProductUrl, out var link, out var error))
        {
            _viewModel.StatusText = error;
            return;
        }

        try
        {
            _priceCoordinator.Cancel();
            _viewModel.StatusText = "正在读取商品和地址列表第一条数据…";
            _addressLoginSkipCancellation?.Cancel();
            _addressLoginSkipCancellation?.Dispose();
            var addressSkip = new CancellationTokenSource();
            _addressLoginSkipCancellation = addressSkip;
            var progress = new Progress<ProductSetupProgress>(value =>
            {
                _viewModel.IsWaitingForAddressLogin = value.WaitingForAddressLogin;
                if (!string.IsNullOrWhiteSpace(value.Message))
                {
                    _viewModel.StatusText = value.Message;
                }
            });
            var result = await _productSetupWorkflow.RunAsync(
                link!.Uri,
                progress,
                addressSkip.Token,
                CancellationToken.None);
            if (!result.Ok)
            {
                _viewModel.StatusText = result.Error!.Message;
                return;
            }

            _viewModel.ApplyProduct(result.Data!.Product);
            if (!string.IsNullOrWhiteSpace(result.Data.DefaultAddress))
            {
                _viewModel.AddressSummary = result.Data.DefaultAddress;
            }
            SetScheduledAtPickerValue(_viewModel.ScheduledLocalTime);
            if (!string.IsNullOrWhiteSpace(result.Data.AddressWarning))
            {
                _viewModel.StatusText = result.Data.AddressWarning;
            }
        }
        catch (Exception exception)
        {
            _viewModel.StatusText = $"读取商品失败：{exception.Message}";
        }
        finally
        {
            _viewModel.IsWaitingForAddressLogin = false;
            _addressLoginSkipCancellation?.Dispose();
            _addressLoginSkipCancellation = null;
        }
    }

    private void SkipAddressRead_Click(object sender, RoutedEventArgs e)
    {
        _addressLoginSkipCancellation?.Cancel();
        _viewModel.StatusText = "已跳过第一条地址读取，正在返回商品页。";
    }

    private async void SaveTask_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveTaskPolicy.BlocksNewSetup(_activeTask))
        {
            return;
        }

        try
        {
            _priceCoordinator.Cancel();
            var task = _viewModel.BuildTask();
            _viewModel.HasActiveTask = true;
            if (!await _repository.TryCreateAsync(task, CancellationToken.None))
            {
                _activeTask = await _repository.GetActiveAsync(CancellationToken.None);
                _viewModel.StatusText = "已有活动任务，不能创建第二个任务。";
                return;
            }

            _activeTask = task;
            _viewModel.StatusText = $"任务已保存，将在 {task.ScheduledAt:yyyy-MM-dd HH:mm:ss zzz} 开始。";
            StartTask(task);
        }
        catch (Exception exception)
        {
            _viewModel.HasActiveTask = _activeTask is not null;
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
            var result = await _repository.TryCancelAsync(_activeTask.Id, CancellationToken.None);
            _activeTask = result.Task;
            if (result.Outcome == CancelTaskOutcome.RequiresVerification)
            {
                _viewModel.HasActiveTask = true;
                _viewModel.StatusText = "订单可能已经提交，不能取消；程序将继续核验待付款订单，避免重复下单。";
                return;
            }

            if (result.Outcome == CancelTaskOutcome.AlreadyTerminal)
            {
                _viewModel.HasActiveTask = false;
                _viewModel.StatusText = $"任务已结束：{result.Task.Status}。";
                _activeTask = null;
                return;
            }

            _taskCancellation?.Cancel();
            _viewModel.HasActiveTask = false;
            _viewModel.StatusText = "当前任务已取消。";
            _activeTask = null;
        }
        catch (Exception exception)
        {
            _viewModel.StatusText = $"取消任务失败：{exception.Message}";
        }
    }

    private void StartTask(OrderTask task)
    {
        _taskCancellation?.Cancel();
        _taskCancellation?.Dispose();
        _taskCancellation = new CancellationTokenSource();
        _ = RunTaskAsync(task, _taskCancellation.Token);
    }

    private async Task RecoverActiveTaskAsync()
    {
        if (_activeTask is null || _taskCancellation is { IsCancellationRequested: false })
        {
            return;
        }

        switch (RecoveryPolicy.Decide(_activeTask, _clock.UtcNow))
        {
            case RecoveryDecision.ResumeScheduled:
                _viewModel.StatusText = "已恢复尚未到时的任务。";
                StartTask(_activeTask);
                break;
            case RecoveryDecision.VerifyBeforeResume:
                _viewModel.StatusText = "检测到未完成的提交状态，正在先核验待付款订单。";
                StartTask(_activeTask);
                break;
            case RecoveryDecision.AskToRunNow:
                var choice = System.Windows.MessageBox.Show(
                    "任务的计划时间已经错过。是否立即执行？程序不会自动补单。",
                    "错过计划时间",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);
                if (choice == MessageBoxResult.Yes)
                {
                    StartTask(_activeTask);
                }
                else
                {
                    _viewModel.StatusText = "任务尚未执行。你可以取消任务，或重新启动程序后选择立即执行。";
                }
                break;
            case RecoveryDecision.IgnoreTerminal:
                _viewModel.HasActiveTask = false;
                _activeTask = null;
                break;
        }

        await Task.CompletedTask;
    }

    private async Task RunTaskAsync(OrderTask task, CancellationToken cancellationToken)
    {
        try
        {
            var result = await _coordinator.RunAsync(task.Id, cancellationToken);
            await Dispatcher.InvokeAsync(() =>
            {
                _activeTask = result.IsTerminal ? null : result;
                _viewModel.HasActiveTask = ActiveTaskPolicy.BlocksNewSetup(_activeTask);
                _viewModel.StatusText = $"任务状态：{result.Status}，尝试次数：{result.AttemptCount}。";
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            await Dispatcher.InvokeAsync(() => _viewModel.StatusText = $"任务运行异常：{exception.Message}");
        }
    }

    private void MainWindow_Closing(object? sender, CancelEventArgs e)
    {
        if (_allowExit)
        {
            return;
        }

        e.Cancel = true;
        var dialog = new CloseChoiceDialog { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        if (dialog.Choice == CloseChoice.HideToTray)
        {
            Hide();
            return;
        }

        RequestExit();
    }

    private void ShowFromTray()
    {
        Dispatcher.Invoke(() =>
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
        });
    }

    private void OnSystemResume()
    {
        _ = Dispatcher.InvokeAsync(async () =>
        {
            _viewModel.StatusText = "电脑已从睡眠恢复，正在检查任务状态。";
            await RecoverActiveTaskAsync();
        });
    }

    private void ShowTaskStatus()
    {
        ShowFromTray();
        _viewModel.StatusText = _activeTask is null
            ? "当前没有活动任务。"
            : $"任务状态：{_activeTask.Status}，计划时间：{_activeTask.ScheduledAt:yyyy-MM-dd HH:mm:ss zzz}。";
    }

    private void RequestExit()
    {
        Dispatcher.Invoke(() =>
        {
            if (_activeTask is { IsTerminal: false })
            {
                var result = System.Windows.MessageBox.Show(
                    "存在尚未结束的任务。彻底退出后任务不会执行，确定退出吗？",
                    "确认彻底退出",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (result != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            _allowExit = true;
            _taskCancellation?.Cancel();
            _addressLoginSkipCancellation?.Cancel();
            _viewModel.PriceResolutionRequested -= ViewModel_PriceResolutionRequested;
            _priceCoordinator.Dispose();
            _scheduledAtPicker.SelectedDateTimeChanged -= ScheduledAtPicker_SelectedDateTimeChanged;
            _powerModeMonitor.Dispose();
            _trayIcon.Dispose();
            System.Windows.Application.Current.Shutdown();
        });
    }

    private async void ViewModel_PriceResolutionRequested(
        object? sender,
        ProductPriceResolutionRequest request)
    {
        if (ActiveTaskPolicy.BlocksNewSetup(_activeTask))
        {
            return;
        }

        await _priceCoordinator.ResolveAsync(request, CancellationToken.None);
    }

    private void ScheduledAtPicker_SelectedDateTimeChanged(
        object? sender,
        RoutedPropertyChangedEventArgs<DateTime?> e)
    {
        if (_scheduledAtPicker.SelectedDateTime is { } selected)
        {
            _viewModel.ScheduledLocalTime = selected;
        }
    }

    private void SetScheduledAtPickerValue(DateTime value)
    {
        _scheduledAtPicker.SelectedDateTime = value;
    }
}
