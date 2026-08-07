# 淘宝/天猫一次性定时下单助手实施计划

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 交付一个 Windows x64 单文件 EXE，让用户在内嵌 WebView2 中登录淘宝、创建一次性任务、在十分钟窗口内安全重试，并仅在“待付款”列表核验到本次新订单后报告成功。

**Architecture:** 使用 .NET 10 WPF 构建桌面与托盘外壳，领域层维护任务状态机和防重复规则，WebView2 适配层只操作用户可见页面 DOM。所有状态持久化到当前用户的 LocalAppData，任务协调器通过可替换接口连接时钟、浏览器、存储与通知，以便在不访问淘宝的情况下完成自动化测试。

**Tech Stack:** .NET 10、WPF、C#、Microsoft.Web.WebView2、System.Text.Json、xUnit、Microsoft.Extensions.Logging、Windows Forms `NotifyIcon`

## Global Constraints

- 仅支持 Windows 10/11 x64，发布为自包含单文件 EXE；WebView2 Runtime 在启动时单独检测。
- 不安装 Chrome/Edge 扩展，不接管日常浏览器配置；淘宝会话使用独立 WebView2 用户数据目录。
- 不保存密码、支付信息、Cookie 或完整页面 HTML；日志必须去除手机号、地址、Cookie 和授权信息。
- 只允许一个活动任务，且任务只执行一次；最长执行窗口固定为从计划时间起十分钟。
- 不自动付款，不使用非公开接口，不绕过验证码、登录、限购或风控。
- 成功只以“待付款”列表中相对基线新增且唯一匹配的订单为准。
- 每次提交前必须核验商品 ID、SKU、数量、最高可接受订单金额和收货地址摘要；任一字段不符即停止。
- 所有提醒静音，不闪烁任务栏；成功提示固定为“下单成功，请自行付款。”
- 不设置 Windows 登录后自动启动；关闭按钮只提供“彻底退出”和“隐藏到系统托盘”。
- 每次点击提交后必须先核验订单；结果不确定时禁止再次提交。

---

## 文件结构

```text
ScheduledOrderHelper.sln
Directory.Build.props
src/ScheduledOrderHelper.App/
  ScheduledOrderHelper.App.csproj
  App.xaml
  App.xaml.cs
  MainWindow.xaml
  MainWindow.xaml.cs
  CompositionRoot.cs
  Domain/
    OrderTask.cs
    OrderTaskStatus.cs
    TaskErrors.cs
    OrderSnapshot.cs
  Scheduling/
    IClock.cs
    RetryPolicy.cs
    TaskStateMachine.cs
    OrderTaskCoordinator.cs
  Storage/
    AppPaths.cs
    JsonTaskRepository.cs
    RedactingLogFormatter.cs
  Browser/
    IBrowserSession.cs
    WebView2BrowserSession.cs
    BrowserModels.cs
    PageScriptRunner.cs
    Scripts/common.js
    Scripts/product-page.js
    Scripts/checkout-page.js
    Scripts/orders-page.js
  Security/
    TaobaoUrlPolicy.cs
    SensitiveDataRedactor.cs
  ViewModels/
    MainWindowViewModel.cs
    AsyncCommand.cs
  Views/
    TaskEditorView.xaml
    TaskEditorView.xaml.cs
    SuccessWindow.xaml
    SuccessWindow.xaml.cs
    UserActionWindow.xaml
    UserActionWindow.xaml.cs
    CloseChoiceDialog.xaml
    CloseChoiceDialog.xaml.cs
  Services/
    TrayIconService.cs
    DesktopNotificationService.cs
    PowerModeMonitor.cs
tests/ScheduledOrderHelper.Tests/
  ScheduledOrderHelper.Tests.csproj
  Domain/OrderTaskTests.cs
  Scheduling/RetryPolicyTests.cs
  Scheduling/TaskStateMachineTests.cs
  Scheduling/OrderTaskCoordinatorTests.cs
  Storage/JsonTaskRepositoryTests.cs
  Security/TaobaoUrlPolicyTests.cs
  Security/SensitiveDataRedactorTests.cs
  Browser/BrowserContractTests.cs
  Browser/OrderMatcherTests.cs
  Fakes/FakeBrowserSession.cs
  Fakes/FakeClock.cs
  Fakes/FakeNotificationService.cs
  Fixtures/product.html
  Fixtures/checkout.html
  Fixtures/orders-before.html
  Fixtures/orders-after.html
tools/fixture-host/fixture-host.ps1
README.md
```

### Task 1: 建立解决方案、领域模型和首个状态测试

**Files:**
- Create: `ScheduledOrderHelper.sln`
- Create: `Directory.Build.props`
- Create: `src/ScheduledOrderHelper.App/ScheduledOrderHelper.App.csproj`
- Create: `src/ScheduledOrderHelper.App/Domain/OrderTaskStatus.cs`
- Create: `src/ScheduledOrderHelper.App/Domain/OrderTask.cs`
- Create: `src/ScheduledOrderHelper.App/Domain/OrderSnapshot.cs`
- Create: `src/ScheduledOrderHelper.App/Domain/TaskErrors.cs`
- Create: `tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj`
- Create: `tests/ScheduledOrderHelper.Tests/Domain/OrderTaskTests.cs`

**Interfaces:**
- Produces: `OrderTask`, `OrderTaskStatus`, `OrderSnapshot`, `TaskErrorCode` for every later task.

- [ ] **Step 1: 创建解决方案和项目骨架**

Run:

```powershell
dotnet new sln -n ScheduledOrderHelper
dotnet new wpf -n ScheduledOrderHelper.App -o src/ScheduledOrderHelper.App -f net10.0
dotnet new xunit -n ScheduledOrderHelper.Tests -o tests/ScheduledOrderHelper.Tests -f net10.0
dotnet sln add src/ScheduledOrderHelper.App/ScheduledOrderHelper.App.csproj tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj
dotnet add tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj reference src/ScheduledOrderHelper.App/ScheduledOrderHelper.App.csproj
dotnet add src/ScheduledOrderHelper.App/ScheduledOrderHelper.App.csproj package Microsoft.Web.WebView2
```

Set `Directory.Build.props` to enable nullable references, implicit usings, deterministic builds and warnings as errors. Set the app target to `net10.0-windows10.0.19041.0`, `UseWPF=true`, `UseWindowsForms=true`, `RuntimeIdentifier=win-x64`, and embed the three JavaScript files as resources.
Set the test project target to `net10.0-windows10.0.19041.0` as well so it can reference the WPF project without a target-framework mismatch.

- [ ] **Step 2: 写出失败的领域测试**

```csharp
[Fact]
public void CreateScheduledTask_ComputesFixedTenMinuteDeadline()
{
    var scheduledAt = new DateTimeOffset(2026, 8, 8, 10, 0, 0, TimeSpan.FromHours(8));
    var task = OrderTask.Create("https://detail.tmall.com/item.htm?id=1046554919824",
        "1046554919824", "sku-1", "红色", 1, 299m, "上海市***路", scheduledAt);

    Assert.Equal(OrderTaskStatus.Scheduled, task.Status);
    Assert.Equal(scheduledAt.AddMinutes(10), task.Deadline);
}

[Fact]
public void MarkSucceeded_IsTerminal()
{
    var task = TestTask.CreateScheduled();
    task.MarkSucceeded("order-123", task.ScheduledAt.AddSeconds(3));

    Assert.Throws<InvalidOperationException>(() => task.BeginPreflight());
}
```

- [ ] **Step 3: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter OrderTaskTests`

Expected: compilation fails because `OrderTask` and `OrderTaskStatus` do not exist.

- [ ] **Step 4: 实现最小领域模型**

```csharp
public enum OrderTaskStatus
{
    Draft, Scheduled, Preflight, WaitingForSale, Submitting, Verifying,
    Succeeded, SoldOut, NeedsUserAction, TimedOut, Cancelled
}

public sealed class OrderTask
{
    public Guid Id { get; init; }
    public required string ProductUrl { get; init; }
    public required string ProductId { get; init; }
    public required string SkuId { get; init; }
    public required string SkuText { get; init; }
    public int Quantity { get; init; }
    public decimal MaximumAmount { get; init; }
    public required string AddressSummary { get; init; }
    public DateTimeOffset ScheduledAt { get; init; }
    public DateTimeOffset Deadline { get; init; }
    public OrderTaskStatus Status { get; private set; }
    public string? VerifiedOrderId { get; private set; }
    public DateTimeOffset? VerifiedAt { get; private set; }
    public int AttemptCount { get; private set; }
}
```

Implement named transition methods that reject calls from terminal states and set `Deadline = ScheduledAt.AddMinutes(10)` in `Create`.

- [ ] **Step 5: 运行领域测试**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter OrderTaskTests`

Expected: all `OrderTaskTests` pass.

- [ ] **Step 6: 提交**

```powershell
git add ScheduledOrderHelper.sln Directory.Build.props src tests
git commit -m "build: scaffold Windows order helper"
```

### Task 2: 校验淘宝/天猫链接并解析商品 ID

**Files:**
- Create: `src/ScheduledOrderHelper.App/Security/TaobaoUrlPolicy.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Security/TaobaoUrlPolicyTests.cs`

**Interfaces:**
- Produces: `TaobaoUrlPolicy.TryNormalize(string input, out NormalizedProductLink? link, out string error)` and `NormalizedProductLink(Uri Uri, string ProductId)`.

- [ ] **Step 1: 写出链接策略失败测试**

```csharp
[Theory]
[InlineData("https://detail.tmall.com/item.htm?id=1046554919824", "1046554919824")]
[InlineData("https://item.taobao.com/item.htm?id=123456", "123456")]
public void TryNormalize_AllowsKnownHttpsHosts(string input, string expectedId)
{
    Assert.True(TaobaoUrlPolicy.TryNormalize(input, out var result, out _));
    Assert.Equal(expectedId, result!.ProductId);
    Assert.Equal("https", result.Uri.Scheme);
}

[Theory]
[InlineData("http://detail.tmall.com/item.htm?id=1")]
[InlineData("https://evil.example/?id=1")]
[InlineData("https://detail.tmall.com/item.htm")]
[InlineData("javascript:alert(1)")]
public void TryNormalize_RejectsUnsafeOrIncompleteLinks(string input)
{
    Assert.False(TaobaoUrlPolicy.TryNormalize(input, out _, out _));
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter TaobaoUrlPolicyTests`

Expected: compilation fails because `TaobaoUrlPolicy` does not exist.

- [ ] **Step 3: 实现严格域名白名单和规范化**

```csharp
private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
{
    "detail.tmall.com", "item.taobao.com"
};

public static bool TryNormalize(string input, out NormalizedProductLink? link, out string error)
{
    link = null;
    if (!Uri.TryCreate(input.Trim().TrimEnd('，', ','), UriKind.Absolute, out var uri) ||
        uri.Scheme != Uri.UriSchemeHttps || !AllowedHosts.Contains(uri.Host))
    {
        error = "只支持淘宝或天猫 HTTPS 商品链接。";
        return false;
    }
    var id = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(part => part.Split('=', 2))
        .Where(parts => parts.Length == 2)
        .Where(parts => Uri.UnescapeDataString(parts[0]).Equals("id", StringComparison.OrdinalIgnoreCase))
        .Select(parts => Uri.UnescapeDataString(parts[1]))
        .FirstOrDefault();
    if (string.IsNullOrWhiteSpace(id) || id.Any(c => !char.IsDigit(c)))
    {
        error = "链接中缺少有效商品 ID。";
        return false;
    }
    link = new NormalizedProductLink(new UriBuilder(uri) { Fragment = string.Empty }.Uri, id);
    error = string.Empty;
    return true;
}
```

- [ ] **Step 4: 运行安全测试及全量测试**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj`

Expected: all tests pass.

- [ ] **Step 5: 提交**

```powershell
git add src/ScheduledOrderHelper.App/Security tests/ScheduledOrderHelper.Tests/Security
git commit -m "feat: validate Taobao product links"
```

### Task 3: 实现脱敏日志与原子任务存储

**Files:**
- Create: `src/ScheduledOrderHelper.App/Storage/AppPaths.cs`
- Create: `src/ScheduledOrderHelper.App/Storage/JsonTaskRepository.cs`
- Create: `src/ScheduledOrderHelper.App/Security/SensitiveDataRedactor.cs`
- Create: `src/ScheduledOrderHelper.App/Storage/RedactingLogFormatter.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Storage/JsonTaskRepositoryTests.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Security/SensitiveDataRedactorTests.cs`

**Interfaces:**
- Produces: `ITaskRepository.LoadAsync`, `SaveAsync`, `GetActiveAsync`; `SensitiveDataRedactor.Redact(string)`; `AppPaths`.
- Consumes: `OrderTask` from Task 1.

- [ ] **Step 1: 写出存储与脱敏失败测试**

```csharp
[Fact]
public async Task SaveAsync_ReplacesFileAndRoundTripsTask()
{
    using var temp = TempDirectory.Create();
    var repository = new JsonTaskRepository(Path.Combine(temp.Path, "tasks.json"));
    var original = TestTask.CreateScheduled();
    await repository.SaveAsync(original, CancellationToken.None);

    var loaded = await repository.LoadAsync(original.Id, CancellationToken.None);
    Assert.Equal(original.ProductId, loaded!.ProductId);
    Assert.Empty(Directory.GetFiles(temp.Path, "*.tmp"));
}

[Fact]
public void Redact_RemovesSensitiveValues()
{
    var input = "Cookie: cna=secret; Authorization: Bearer abc 手机 13812345678 上海市浦东新区世纪大道100号";
    var output = SensitiveDataRedactor.Redact(input);
    Assert.DoesNotContain("secret", output);
    Assert.DoesNotContain("abc", output);
    Assert.DoesNotContain("13812345678", output);
    Assert.DoesNotContain("世纪大道100号", output);
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter "JsonTaskRepositoryTests|SensitiveDataRedactorTests"`

Expected: compilation fails because repository and redactor do not exist.

- [ ] **Step 3: 实现 LocalAppData 路径、原子替换与脱敏**

Use `JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }`. Write to `tasks.json.tmp`, flush, then call `File.Move(temp, target, true)`. Serialize a versioned envelope:

```csharp
internal sealed record TaskStore(int SchemaVersion, IReadOnlyList<OrderTask> Tasks);
```

Redact headers with case-insensitive regular expressions, phone numbers as `138****5678`, and address detail after province/city as `***`. Never pass DOM HTML into the logger API.

- [ ] **Step 4: 运行测试并确认持久化目录规则**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter "JsonTaskRepositoryTests|SensitiveDataRedactorTests"`

Expected: all selected tests pass and temporary files are removed.

- [ ] **Step 5: 提交**

```powershell
git add src/ScheduledOrderHelper.App/Storage src/ScheduledOrderHelper.App/Security tests/ScheduledOrderHelper.Tests/Storage tests/ScheduledOrderHelper.Tests/Security
git commit -m "feat: persist tasks with redacted diagnostics"
```

### Task 4: 实现时钟、重试策略与状态机

**Files:**
- Create: `src/ScheduledOrderHelper.App/Scheduling/IClock.cs`
- Create: `src/ScheduledOrderHelper.App/Scheduling/RetryPolicy.cs`
- Create: `src/ScheduledOrderHelper.App/Scheduling/TaskStateMachine.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Fakes/FakeClock.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Scheduling/RetryPolicyTests.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Scheduling/TaskStateMachineTests.cs`

**Interfaces:**
- Produces: `IClock.UtcNow`, `IClock.DelayAsync`; `RetryPolicy.AvailabilityDelay`; `RetryPolicy.ErrorDelay`; `TaskStateMachine.Apply`.

- [ ] **Step 1: 写出确定性的重试测试**

```csharp
[Theory]
[InlineData(0, 1000)]
[InlineData(1, 2000)]
[InlineData(2, 3000)]
[InlineData(8, 3000)]
public void ErrorDelay_CapsAtThreeSeconds(int errors, int expectedMilliseconds)
{
    var policy = new RetryPolicy(new Random(7));
    Assert.Equal(expectedMilliseconds, policy.ErrorDelay(errors).TotalMilliseconds);
}

[Fact]
public void Apply_CannotSubmitWhileVerifying()
{
    var state = TaskStateMachine.Apply(OrderTaskStatus.Verifying, TaskEvent.SubmitRequested);
    Assert.Equal(OrderTaskStatus.Verifying, state);
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter "RetryPolicyTests|TaskStateMachineTests"`

Expected: compilation fails because scheduling types do not exist.

- [ ] **Step 3: 实现调度基础类型**

```csharp
public interface IClock
{
    DateTimeOffset UtcNow { get; }
    Task DelayAsync(TimeSpan delay, CancellationToken cancellationToken);
}

public TimeSpan AvailabilityDelay() => TimeSpan.FromMilliseconds(_random.Next(800, 1501));
public TimeSpan ErrorDelay(int consecutiveErrors) =>
    TimeSpan.FromSeconds(Math.Min(3, Math.Max(1, consecutiveErrors + 1)));
```

Define an exhaustive event table. `Verifying + VerifiedSuccess` may transition to `Succeeded`; `Verifying + ExplicitFailure` may transition to `WaitingForSale`; `Verifying + Unknown` remains `Verifying`; every event received by a terminal state leaves it unchanged.

- [ ] **Step 4: 运行调度测试及全量测试**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj`

Expected: all tests pass.

- [ ] **Step 5: 提交**

```powershell
git add src/ScheduledOrderHelper.App/Scheduling tests/ScheduledOrderHelper.Tests/Scheduling tests/ScheduledOrderHelper.Tests/Fakes
git commit -m "feat: add bounded retry state machine"
```

### Task 5: 建立 WebView2 会话与强类型页面桥

**Files:**
- Create: `src/ScheduledOrderHelper.App/Browser/IBrowserSession.cs`
- Create: `src/ScheduledOrderHelper.App/Browser/BrowserModels.cs`
- Create: `src/ScheduledOrderHelper.App/Browser/WebView2BrowserSession.cs`
- Create: `src/ScheduledOrderHelper.App/Browser/PageScriptRunner.cs`
- Create: `src/ScheduledOrderHelper.App/Browser/Scripts/common.js`
- Create: `tests/ScheduledOrderHelper.Tests/Browser/BrowserContractTests.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Fakes/FakeBrowserSession.cs`

**Interfaces:**
- Produces: `IBrowserSession.NavigateAsync`, `ReadProductAsync`, `PrepareCheckoutAsync`, `SubmitOnceAsync`, `ReadPendingOrdersAsync`, `IsLoggedInAsync`.
- Produces models: `ProductPageState`, `CheckoutState`, `SubmitResult`, `PendingOrder` and `PageFailureKind`.

- [ ] **Step 1: 写出 JSON 桥契约失败测试**

```csharp
[Fact]
public void ProductPageState_DeserializesStableEnvelope()
{
    const string json = "{\"ok\":true,\"data\":{\"productId\":\"1046554919824\",\"title\":\"测试商品\",\"price\":299.00,\"soldOut\":false},\"error\":null}";
    var result = PageScriptRunner.Deserialize<ProductPageState>(json);
    Assert.True(result.Ok);
    Assert.Equal("1046554919824", result.Data!.ProductId);
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter BrowserContractTests`

Expected: compilation fails because browser contracts do not exist.

- [ ] **Step 3: 实现会话接口、JSON envelope 和 WebView2 初始化**

```csharp
public interface IBrowserSession
{
    Task NavigateAsync(Uri uri, CancellationToken token);
    Task<bool> IsLoggedInAsync(CancellationToken token);
    Task<PageResult<ProductPageState>> ReadProductAsync(CancellationToken token);
    Task<PageResult<CheckoutState>> PrepareCheckoutAsync(OrderTask task, CancellationToken token);
    Task<PageResult<SubmitResult>> SubmitOnceAsync(CancellationToken token);
    Task<PageResult<IReadOnlyList<PendingOrder>>> ReadPendingOrdersAsync(CancellationToken token);
}
```

Initialize `CoreWebView2Environment` with `AppPaths.WebView2DataDirectory`, disable devtools in Release, reject downloads and new-window navigation to non-Taobao HTTPS hosts, and marshal every WebView call to the WPF dispatcher. `PageScriptRunner` loads embedded UTF-8 scripts and requires `{ ok, data, error }` envelopes.
Catch the WebView2 missing-runtime exception at startup and expose a typed `WebViewRuntimeMissing` result containing Microsoft's official Evergreen Runtime download URL; the UI must show the link and exit cleanly rather than attempting a silent install.

- [ ] **Step 4: 运行桥契约测试**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter BrowserContractTests`

Expected: all selected tests pass.

- [ ] **Step 5: 提交**

```powershell
git add src/ScheduledOrderHelper.App/Browser tests/ScheduledOrderHelper.Tests/Browser tests/ScheduledOrderHelper.Tests/Fakes
git commit -m "feat: add embedded browser session"
```

### Task 6: 实现商品页读取与安全选择 SKU

**Files:**
- Create: `src/ScheduledOrderHelper.App/Browser/Scripts/product-page.js`
- Create: `tests/ScheduledOrderHelper.Tests/Fixtures/product.html`
- Modify: `tests/ScheduledOrderHelper.Tests/Browser/BrowserContractTests.cs`
- Create: `tools/fixture-host/fixture-host.ps1`

**Interfaces:**
- Consumes: `ProductPageState` and `IBrowserSession.ReadProductAsync` from Task 5.
- Produces page data: product ID, title, visible SKU options, selected SKU, price, sold-out flag and displayed sale-time text.

- [ ] **Step 1: 添加商品页契约用例**

The fixture must contain a product link with `id=1046554919824`, two visible SKU controls, a `¥299.00` price, a visible `2026-08-08 10:00 开售` label and one disabled SKU. Assert that the script returns the product ID, price `299.00`, sale-time text, and does not report the enabled target SKU as sold out.

```csharp
[Fact]
public void ProductFixture_ContainsRequiredContractMarkers()
{
    var html = Fixture.Read("product.html");
    Assert.Contains("1046554919824", html);
    Assert.Contains("2026-08-08 10:00", html);
    Assert.Contains("aria-disabled=\"true\"", html);
}
```

- [ ] **Step 2: 运行测试确认 fixture 尚不存在**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter ProductFixture`

Expected: test fails because `product.html` is missing.

- [ ] **Step 3: 实现商品脚本**

`product-page.js` must:

- derive product ID from `location.href` and visible item links;
- use visible text, `role`, `aria-*`, labels and disabled state rather than screen coordinates;
- parse money only after normalizing commas and the `¥/￥` prefix;
- return all SKU candidates and require exact matching against the user-confirmed SKU text or ID;
- return `ambiguous=true` when more than one element matches;
- treat only explicit disabled/sold-out text as sold out;
- return the displayed time as raw text and a parsed local timestamp only when date, time and timezone interpretation are unambiguous.

- [ ] **Step 4: 用本地 fixture host 手工运行 WebView2 契约检查**

Run: `powershell -ExecutionPolicy Bypass -File tools/fixture-host/fixture-host.ps1`

Expected: local fixture page opens; product script JSON shows the expected product ID, SKU candidates, price and sale time. Record this command in `README.md`; do not commit captured live pages.

- [ ] **Step 5: 运行全量测试并提交**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj`

Expected: all tests pass.

```powershell
git add src/ScheduledOrderHelper.App/Browser/Scripts/product-page.js tests/ScheduledOrderHelper.Tests/Fixtures tests/ScheduledOrderHelper.Tests/Browser tools/fixture-host
git commit -m "feat: read product and SKU state"
```

### Task 7: 实现确认页校验与单次提交

**Files:**
- Create: `src/ScheduledOrderHelper.App/Browser/Scripts/checkout-page.js`
- Create: `tests/ScheduledOrderHelper.Tests/Fixtures/checkout.html`
- Modify: `tests/ScheduledOrderHelper.Tests/Browser/BrowserContractTests.cs`

**Interfaces:**
- Consumes: `OrderTask` safety fields.
- Produces: `CheckoutState(ProductId, SkuText, Quantity, Amount, AddressSummary, CanSubmit, Ambiguous)` and `SubmitResult(ExplicitlyAccepted, ExplicitFailure, FailureKind, Message)`.

- [ ] **Step 1: 写出金额和地址安全门测试**

```csharp
[Theory]
[InlineData(299.00, 299.00, true)]
[InlineData(299.01, 299.00, false)]
public void CheckoutGuard_RejectsAmountAboveLimit(decimal amount, decimal limit, bool expected)
{
    var state = TestCheckout.Create(amount: amount, address: "上海市***路");
    Assert.Equal(expected, CheckoutGuard.CanSubmit(state, TestTask.CreateScheduled(maximum: limit)));
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter CheckoutGuard`

Expected: compilation fails because `CheckoutGuard` does not exist.

- [ ] **Step 3: 实现确认页脚本和原生安全门**

The script must locate exactly one visible button whose normalized text is `提交订单`; before clicking, it returns parsed summary fields. C# compares product ID, exact SKU, quantity, amount `<= MaximumAmount` and the confirmed address summary. Any missing or conflicting field returns `PageFailureKind.Ambiguous` and never clicks.

After the native guard passes, `SubmitOnceAsync` invokes a separate script function that disables its own invocation token before one click. It returns explicit page feedback but does not declare task success.

- [ ] **Step 4: 验证安全门与 fixture**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter "CheckoutGuard|BrowserContractTests"`

Expected: above-limit, changed-address and duplicate-submit-button cases fail closed; exact match passes.

- [ ] **Step 5: 提交**

```powershell
git add src/ScheduledOrderHelper.App/Browser/Scripts/checkout-page.js src/ScheduledOrderHelper.App/Browser tests/ScheduledOrderHelper.Tests
git commit -m "feat: guard checkout and submit once"
```

### Task 8: 实现待付款基线、订单匹配与成功核验

**Files:**
- Create: `src/ScheduledOrderHelper.App/Browser/Scripts/orders-page.js`
- Create: `tests/ScheduledOrderHelper.Tests/Browser/OrderMatcherTests.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Fixtures/orders-before.html`
- Create: `tests/ScheduledOrderHelper.Tests/Fixtures/orders-after.html`
- Modify: `src/ScheduledOrderHelper.App/Domain/OrderSnapshot.cs`

**Interfaces:**
- Produces: `OrderMatcher.Match(OrderSnapshot baseline, IReadOnlyList<PendingOrder> current, OrderTask task)` returning `NoMatch`, `UniqueMatch`, or `Ambiguous`.

- [ ] **Step 1: 写出基线差分测试**

```csharp
[Fact]
public void Match_IgnoresOldOrderAndFindsUniqueNewOrder()
{
    var old = PendingOrder.Create("old-1", "1046554919824", "sku-1", 1, 299m, At(-5));
    var added = PendingOrder.Create("new-1", "1046554919824", "sku-1", 1, 299m, At(1));
    var result = OrderMatcher.Match(new OrderSnapshot([old]), [old, added], TestTask.CreateScheduled());
    Assert.Equal(OrderMatchKind.UniqueMatch, result.Kind);
    Assert.Equal("new-1", result.Order!.OrderId);
}

[Fact]
public void Match_ReturnsAmbiguousForTwoNewCandidates()
{
    var result = OrderMatcher.Match(OrderSnapshot.Empty, [Candidate("a"), Candidate("b")], TestTask.CreateScheduled());
    Assert.Equal(OrderMatchKind.Ambiguous, result.Kind);
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter OrderMatcherTests`

Expected: compilation fails because `OrderMatcher` does not exist.

- [ ] **Step 3: 实现订单页脚本和保守匹配器**

`orders-page.js` reads only cards visibly marked `待付款`; it extracts order ID, item link/product ID, SKU text, quantity, amount and displayed creation time. The matcher first removes baseline order IDs, then requires product ID and task-start time; it additionally enforces SKU, quantity and amount whenever those fields are available. Missing optional fields may leave one candidate; conflicting fields reject it. More than one remaining candidate returns `Ambiguous`.

- [ ] **Step 4: 运行订单匹配与全量测试**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter OrderMatcherTests`

Expected: old orders are ignored, one new exact order succeeds, multiple candidates are ambiguous, and no candidate is not success.

- [ ] **Step 5: 提交**

```powershell
git add src/ScheduledOrderHelper.App/Browser/Scripts/orders-page.js src/ScheduledOrderHelper.App/Domain tests/ScheduledOrderHelper.Tests/Browser tests/ScheduledOrderHelper.Tests/Fixtures
git commit -m "feat: verify new pending payment order"
```

### Task 9: 编排预检、提交、核验和十分钟截止

**Files:**
- Create: `src/ScheduledOrderHelper.App/Scheduling/OrderTaskCoordinator.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Scheduling/OrderTaskCoordinatorTests.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Fakes/FakeBrowserSession.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Fakes/FakeNotificationService.cs`

**Interfaces:**
- Produces: `OrderTaskCoordinator.RunAsync(Guid taskId, CancellationToken)` and `INotificationService`.
- Consumes: `IBrowserSession`, `ITaskRepository`, `IClock`, `RetryPolicy`, `OrderMatcher`.

- [ ] **Step 1: 写出核心编排失败测试**

```csharp
[Fact]
public async Task RunAsync_SubmitsAgainOnlyAfterExplicitFailureAndNoOrder()
{
    var browser = FakeBrowserSession.Sequence(
        submit: [SubmitResult.ExplicitFailure("busy"), SubmitResult.Accepted()],
        orders: [[], [], [Candidate("new-1")]]);
    var coordinator = TestCoordinator.Create(browser);

    await coordinator.RunAsync(TestTask.Id, CancellationToken.None);

    Assert.Equal(2, browser.SubmitCalls);
    Assert.Equal(OrderTaskStatus.Succeeded, coordinator.Task.Status);
}

[Fact]
public async Task RunAsync_DoesNotResubmitWhileVerificationIsUnknown()
{
    var browser = FakeBrowserSession.Sequence(
        submit: [SubmitResult.Accepted()],
        orders: [[], [], [], []]);
    var coordinator = TestCoordinator.Create(browser, advanceToDeadline: true);

    await coordinator.RunAsync(TestTask.Id, CancellationToken.None);

    Assert.Equal(1, browser.SubmitCalls);
    Assert.Equal(OrderTaskStatus.TimedOut, coordinator.Task.Status);
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter OrderTaskCoordinatorTests`

Expected: compilation fails because coordinator does not exist.

- [ ] **Step 3: 实现协调器**

The coordinator algorithm is exact:

1. Load task and reject terminal status.
2. At `ScheduledAt - 2 minutes`, preflight login, product, SKU, price, address and pending-order baseline.
3. Wait until `ScheduledAt`; never extend `Deadline`.
4. Poll availability using `AvailabilityDelay`.
5. Guard checkout, increment attempt, persist, click once, change to `Verifying` and persist.
6. Poll pending orders. Unique match marks success; ambiguity requests user action; explicit submit failure plus no match returns to availability polling; unknown remains verification-only.
7. At or after deadline, perform one final pending-order read, then mark `TimedOut` only if no unique match.
8. Persist every transition before issuing notification.

Use a process-wide `SemaphoreSlim(1, 1)` and a per-task cancellation source. Cancellation marks `Cancelled` only when initiated by the user; application shutdown leaves the persisted nonterminal state for recovery.

- [ ] **Step 4: 运行协调器测试**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter OrderTaskCoordinatorTests`

Expected: success sends one notification, sold-out and user-action stop, deadline is fixed, unknown verification never resubmits, and explicit failure permits a later attempt.

- [ ] **Step 5: 提交**

```powershell
git add src/ScheduledOrderHelper.App/Scheduling tests/ScheduledOrderHelper.Tests/Scheduling tests/ScheduledOrderHelper.Tests/Fakes
git commit -m "feat: orchestrate safe scheduled ordering"
```

### Task 10: 构建任务编辑主界面与 WebView2 登录区

**Files:**
- Modify: `src/ScheduledOrderHelper.App/App.xaml`
- Modify: `src/ScheduledOrderHelper.App/App.xaml.cs`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml.cs`
- Create: `src/ScheduledOrderHelper.App/CompositionRoot.cs`
- Create: `src/ScheduledOrderHelper.App/ViewModels/AsyncCommand.cs`
- Create: `src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs`
- Create: `src/ScheduledOrderHelper.App/Views/TaskEditorView.xaml`
- Create: `src/ScheduledOrderHelper.App/Views/TaskEditorView.xaml.cs`

**Interfaces:**
- Consumes: repository, browser session, coordinator and URL policy.
- Produces user commands: login/open link, read product, save task, cancel task and start eligible missed task.

- [ ] **Step 1: 写出 ViewModel 输入验证测试**

Add `MainWindowViewModelTests.cs` and verify that save remains disabled until link, exact SKU, positive quantity, future execution time, positive maximum amount and nonempty address summary are present. Verify that an already-active task disables creation of a second task.

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter MainWindowViewModelTests`

Expected: compilation fails because the ViewModel does not exist.

- [ ] **Step 3: 实现主界面**

Build a single-window layout with:

- WebView2 login/product panel;
- link field and “读取商品” button;
- exact SKU selector, quantity, local date/time, displayed timezone, maximum amount and address summary;
- task summary with status, deadline and countdown;
- validation messages adjacent to fields;
- “保存一次性任务”和“取消任务” commands.

Do not expose payment controls. A sale time read from the page fills the field but remains editable and must be explicitly confirmed.

- [ ] **Step 4: 运行 ViewModel 测试和编译**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter MainWindowViewModelTests`

Run: `dotnet build ScheduledOrderHelper.sln -c Debug`

Expected: tests pass and the WPF solution builds with zero errors.

- [ ] **Step 5: 提交**

```powershell
git add src/ScheduledOrderHelper.App tests/ScheduledOrderHelper.Tests
git commit -m "feat: add scheduled task desktop UI"
```

### Task 11: 实现托盘、关闭选择和静音提醒

**Files:**
- Create: `src/ScheduledOrderHelper.App/Services/TrayIconService.cs`
- Create: `src/ScheduledOrderHelper.App/Services/DesktopNotificationService.cs`
- Create: `src/ScheduledOrderHelper.App/Views/SuccessWindow.xaml`
- Create: `src/ScheduledOrderHelper.App/Views/SuccessWindow.xaml.cs`
- Create: `src/ScheduledOrderHelper.App/Views/UserActionWindow.xaml`
- Create: `src/ScheduledOrderHelper.App/Views/UserActionWindow.xaml.cs`
- Create: `src/ScheduledOrderHelper.App/Views/CloseChoiceDialog.xaml`
- Create: `src/ScheduledOrderHelper.App/Views/CloseChoiceDialog.xaml.cs`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml.cs`

**Interfaces:**
- Implements: `INotificationService.ShowSuccessAsync`, `ShowUserActionAsync`, `ShowFinalFailureAsync`.
- Produces: tray commands `ShowMainWindow`, `ShowTaskStatus`, `ExitApplication`.

- [ ] **Step 1: 写出通知语义测试**

```csharp
[Fact]
public async Task Success_UsesExactSilentCopyOnce()
{
    var presenter = new RecordingWindowPresenter();
    var service = new DesktopNotificationService(presenter);
    await service.ShowSuccessAsync(TestTask.CreateSucceeded(), CancellationToken.None);
    await service.ShowSuccessAsync(TestTask.CreateSucceeded(), CancellationToken.None);

    Assert.Single(presenter.Windows);
    Assert.Equal("下单成功，请自行付款。", presenter.Windows[0].Message);
    Assert.False(presenter.Windows[0].PlaySound);
    Assert.False(presenter.Windows[0].FlashTaskbar);
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter DesktopNotificationServiceTests`

Expected: compilation fails because notification service does not exist.

- [ ] **Step 3: 实现关闭与提醒行为**

On `MainWindow.Closing`, cancel normal close and show `CloseChoiceDialog` unless application shutdown is already confirmed. “隐藏到系统托盘” calls `Hide()` and keeps the coordinator alive. “彻底退出” shows a second confirmation when task status is nonterminal, then cancels coordinator, disposes `NotifyIcon` and calls `Application.Shutdown()`.

`SuccessWindow` sets `Topmost=true`, calls `Activate()` once, displays only the exact success copy and a `确定` button. It must not call system sound APIs, set `FlashWindow`, navigate to payment, or repeat after dismissal. Tray balloon notification is sent at most once per terminal transition.

- [ ] **Step 4: 运行通知测试和手工生命周期检查**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter DesktopNotificationServiceTests`

Run: `dotnet run --project src/ScheduledOrderHelper.App/ScheduledOrderHelper.App.csproj`

Expected: close dialog has exactly two choices; tray hide keeps countdown moving; full exit stops the process; success window is silent and the taskbar does not flash.

- [ ] **Step 5: 提交**

```powershell
git add src/ScheduledOrderHelper.App/Services src/ScheduledOrderHelper.App/Views src/ScheduledOrderHelper.App/MainWindow.xaml.cs tests/ScheduledOrderHelper.Tests
git commit -m "feat: add tray lifecycle and silent alerts"
```

### Task 12: 处理睡眠、重启恢复和错过执行时间

**Files:**
- Create: `src/ScheduledOrderHelper.App/Services/PowerModeMonitor.cs`
- Modify: `src/ScheduledOrderHelper.App/App.xaml.cs`
- Modify: `src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Scheduling/RecoveryPolicyTests.cs`

**Interfaces:**
- Produces: `RecoveryPolicy.Decide(OrderTask task, DateTimeOffset now)` returning `ResumeScheduled`, `AskToRunNow`, `VerifyBeforeResume`, or `IgnoreTerminal`.

- [ ] **Step 1: 写出恢复策略测试**

```csharp
[Theory]
[InlineData(-60, RecoveryDecision.ResumeScheduled)]
[InlineData(60, RecoveryDecision.AskToRunNow)]
public void Decide_RequiresConsentAfterMissedTime(int secondsFromSchedule, RecoveryDecision expected)
{
    var task = TestTask.CreateScheduled();
    var now = task.ScheduledAt.AddSeconds(secondsFromSchedule);
    Assert.Equal(expected, RecoveryPolicy.Decide(task, now));
}

[Fact]
public void Decide_VerifiesOrderBeforeRecoveringSubmittingState()
{
    var task = TestTask.CreateInState(OrderTaskStatus.Verifying);
    Assert.Equal(RecoveryDecision.VerifyBeforeResume, RecoveryPolicy.Decide(task, task.ScheduledAt));
}
```

- [ ] **Step 2: 运行测试确认失败**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj --filter RecoveryPolicyTests`

Expected: compilation fails because recovery policy does not exist.

- [ ] **Step 3: 实现恢复和电源事件处理**

At startup, load the sole nonterminal task. Future tasks resume their timer. Past scheduled tasks ask the user and never start without consent. `Submitting` or `Verifying` always opens the pending-order page and verifies before any other action. Subscribe to Windows resume events only to refresh UI and re-run the same recovery decision; never alter the stored deadline.

- [ ] **Step 4: 运行恢复测试及全量测试**

Run: `dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj`

Expected: all tests pass; missed-time decisions require consent; uncertain submission states verify first.

- [ ] **Step 5: 提交**

```powershell
git add src/ScheduledOrderHelper.App/Services src/ScheduledOrderHelper.App/App.xaml.cs src/ScheduledOrderHelper.App/ViewModels tests/ScheduledOrderHelper.Tests/Scheduling
git commit -m "feat: recover scheduled tasks safely"
```

### Task 13: 打包、自检和用户文档

**Files:**
- Create: `README.md`
- Modify: `src/ScheduledOrderHelper.App/ScheduledOrderHelper.App.csproj`
- Modify: `docs/superpowers/specs/2026-08-06-taobao-scheduled-order-design.md`

**Interfaces:**
- Produces: `artifacts/win-x64/ScheduledOrderHelper.exe` and operator documentation.

- [ ] **Step 1: 写发布配置并记录运行前提**

Set Release properties:

```xml
<PublishSingleFile>true</PublishSingleFile>
<SelfContained>true</SelfContained>
<RuntimeIdentifier>win-x64</RuntimeIdentifier>
<PublishReadyToRun>false</PublishReadyToRun>
<DebugType>embedded</DebugType>
<EnableCompressionInSingleFile>true</EnableCompressionInSingleFile>
<IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
```

Document Windows 10/11 x64, WebView2 Runtime check, independent login session, no auto-start, exact close behavior, ten-minute deadline, success definition, silent alerts, inability to guarantee inventory, and prohibition on bypassing verification or platform controls. Update the approved design’s implementation note from .NET 8 to .NET 10 because this workspace has SDK 10 and the published EXE is self-contained.

- [ ] **Step 2: 运行完整自动验证**

Run:

```powershell
dotnet restore ScheduledOrderHelper.sln
dotnet build ScheduledOrderHelper.sln -c Release --no-restore
dotnet test tests/ScheduledOrderHelper.Tests/ScheduledOrderHelper.Tests.csproj -c Release --no-build
dotnet publish src/ScheduledOrderHelper.App/ScheduledOrderHelper.App.csproj -c Release -r win-x64 --self-contained true -o artifacts/win-x64
```

Expected: restore, build, tests and publish all exit 0; `artifacts/win-x64/ScheduledOrderHelper.exe` exists.

- [ ] **Step 3: 执行静态安全检查**

Run:

```powershell
rg -n "Cookie|Authorization|password|支付密码|FlashWindow|SystemSounds" src tests README.md
git diff --check
```

Expected: only deliberate redaction test strings or explanatory documentation match; no production secret logging, sound/taskbar-flash calls, placeholders or whitespace errors exist.

- [ ] **Step 4: 执行人工验收清单**

Use local fixtures first, then a low-risk test item with quantity `1` and a strict price ceiling:

1. Login survives app restart.
2. Link parser rejects non-Taobao domains.
3. SKU, time, price and address require explicit confirmation.
4. Hiding to tray keeps scheduling alive; full exit stops the process after warning.
5. A simulated explicit failure permits retry; an unknown result remains verification-only.
6. Old pending orders do not count; one new matching order does.
7. Two candidates produce manual-intervention status.
8. Captcha, login expiry, limit and risk-control pages stop automation.
9. Success shows exactly one silent topmost window with “下单成功，请自行付款。” and no taskbar flash.
10. Ten-minute timeout performs a final order verification and then stops.

- [ ] **Step 5: 提交发布准备**

```powershell
git add README.md src/ScheduledOrderHelper.App/ScheduledOrderHelper.App.csproj docs/superpowers/specs/2026-08-06-taobao-scheduled-order-design.md
git commit -m "docs: add release and operation guide"
```

- [ ] **Step 6: 最终验证工作区**

Run: `git status --short && git log --oneline -15`

Expected: working tree is clean and every task has a focused commit.
