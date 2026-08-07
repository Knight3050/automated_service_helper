# Automatic Order Fields Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Do not use subagents for this repository because the user explicitly selected inline execution.

**Goal:** Automatically calculate the immutable order ceiling from selected product properties and quantity, provide a second-precision native date/time picker, and prefill the logged-in account's default Taobao address.

**Architecture:** Keep persisted `OrderTask` fields unchanged. Add small domain units for money and local-time validation, extend the product-page browser contract for read-only combination pricing, and add a read-only default-address browser contract. `MainWindow` coordinates browser navigation and discards stale asynchronous price results; `MainWindowViewModel` owns only deterministic form state and validation.

**Tech Stack:** .NET 10, WPF, Windows Forms `DateTimePicker` hosted by `WindowsFormsHost`, WebView2, embedded JavaScript, xUnit, Node.js/jsdom.

## Global Constraints

- Develop directly on local `master`; do not create a worktree, remote branch, PR, or use subagents.
- The published artifact remains one click-to-run Windows x64 EXE with no extension or separate plugin installation.
- Date/time display and input format is exactly `yyyy-MM-dd HH:mm:ss` in the current Windows time zone.
- Maximum order amount is read-only and never automatically increases after the task is saved.
- Disabled product options remain selectable; if their exact price is unavailable, use the product's initially displayed unit price.
- An enabled combination without one uniquely confirmed price blocks saving instead of guessing.
- Address retrieval is read-only and may not add, edit, delete, or change the default address.
- Address retrieval failure leaves an editable manual fallback; an empty address blocks saving.
- Existing one-submit, ten-minute deadline, pending-payment verification, silent notification, tray, login, captcha, and risk-control behavior remains unchanged.

---

### Task 1: Deterministic automatic amount state

**Files:**
- Create: `src/ScheduledOrderHelper.App/Domain/OrderAmountCalculation.cs`
- Modify: `src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs`
- Modify: `src/ScheduledOrderHelper.App/ViewModels/ProductPropertyGroupViewModel.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Domain/OrderAmountCalculatorTests.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/ViewModels/MainWindowViewModelTests.cs`

**Interfaces:**
- Produces: `OrderAmountCalculation.TryCreate(decimal unitPrice, int quantity, out decimal amount)`.
- Produces: `ProductPriceSource` with `ExactCombination` and `DisplayedPriceFallback`.
- Produces: `ProductPriceResolutionRequest(long Version, string ProductId, IReadOnlyList<ProductPropertySelection> PropertySelections, bool HasDisabledOption)`.
- Produces: `MainWindowViewModel.BeginPriceResolution()` and `TryApplyResolvedPrice(long version, decimal unitPrice, ProductPriceSource source)` for stale-result rejection.
- Produces: `MainWindowViewModel.PriceResolutionRequested` carrying an immutable selection snapshot.

- [ ] **Step 1: Write failing calculator tests**

```csharp
[Theory]
[InlineData("299.50", 2, "599.00")]
[InlineData("0.01", 3, "0.03")]
public void TryCreate_ValidDecimalPriceAndQuantity_ReturnsExactProduct(
    string unitPrice, int quantity, string expected)
{
    Assert.True(OrderAmountCalculation.TryCreate(
        decimal.Parse(unitPrice, CultureInfo.InvariantCulture),
        quantity,
        out var amount));
    Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), amount);
}

[Theory]
[InlineData("0", 1)]
[InlineData("-1", 1)]
[InlineData("1", 0)]
public void TryCreate_InvalidInput_ReturnsFalse(string unitPrice, int quantity)
{
    Assert.False(OrderAmountCalculation.TryCreate(
        decimal.Parse(unitPrice, CultureInfo.InvariantCulture),
        quantity,
        out _));
}
```

- [ ] **Step 2: Run the calculator tests and verify RED**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~OrderAmountCalculatorTests"`

Expected: compile failure because `OrderAmountCalculation` does not exist.

- [ ] **Step 3: Implement the minimal decimal calculator**

```csharp
public static class OrderAmountCalculation
{
    public static bool TryCreate(decimal unitPrice, int quantity, out decimal amount)
    {
        amount = 0;
        if (unitPrice <= 0 || quantity <= 0) return false;
        try
        {
            amount = checked(unitPrice * quantity);
            return amount > 0;
        }
        catch (OverflowException)
        {
            return false;
        }
    }
}
```

- [ ] **Step 4: Write failing view-model tests for automatic, read-only amount behavior**

Add tests proving:

```csharp
[Fact]
public void ApplyProductAndQuantity_UsesDisplayedPriceTimesQuantity()
{
    var vm = CreateValidViewModel();
    vm.ApplyProduct(Product(price: 299m));
    vm.Quantity = 2;
    Assert.Equal(598m, vm.MaximumAmount);
    Assert.Equal(ProductPriceSource.DisplayedPriceFallback, vm.PriceSource);
}

[Fact]
public void TryApplyResolvedPrice_StaleSelectionVersion_DoesNotOverwriteCurrentAmount()
{
    var vm = CreateValidViewModel();
    var oldVersion = vm.BeginPriceResolution();
    var currentVersion = vm.BeginPriceResolution();
    Assert.False(vm.TryApplyResolvedPrice(oldVersion, 199m, ProductPriceSource.ExactCombination));
    Assert.True(vm.TryApplyResolvedPrice(currentVersion, 299m, ProductPriceSource.ExactCombination));
    Assert.Equal(299m, vm.MaximumAmount);
}
```

Update existing tests so they no longer assign `MaximumAmount` manually. Use second-precision scheduled values in all changed fixtures.

- [ ] **Step 5: Run view-model tests and verify RED**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~MainWindowViewModelTests"`

Expected: compile failures for the new price-state API and existing manual amount behavior.

- [ ] **Step 6: Implement view-model price state**

Add baseline price, current unit price, source text, resolution version, and immutable selection request. `MaximumAmountText` becomes getter-only. Quantity changes call one deterministic recalculation method. Property selection changes increment the version and either:

- apply baseline fallback immediately when any selected option is disabled; or
- raise `PriceResolutionRequested` after all groups have selections.

`CanSave` requires a valid computed amount. `BuildTask()` persists that value unchanged.

- [ ] **Step 7: Run calculator and view-model tests and verify GREEN**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~OrderAmountCalculatorTests|FullyQualifiedName~MainWindowViewModelTests"`

Expected: all selected tests pass.

- [ ] **Step 8: Commit Task 1**

```powershell
git add src/ScheduledOrderHelper.App/Domain/OrderAmountCalculation.cs src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs src/ScheduledOrderHelper.App/ViewModels/ProductPropertyGroupViewModel.cs tests/ScheduledOrderHelper.Tests/Domain/OrderAmountCalculatorTests.cs tests/ScheduledOrderHelper.Tests/ViewModels/MainWindowViewModelTests.cs
git commit -m "feat: calculate order ceiling automatically"
```

### Task 2: Safe product-combination price browser contract

**Files:**
- Modify: `src/ScheduledOrderHelper.App/Browser/BrowserModels.cs`
- Modify: `src/ScheduledOrderHelper.App/Browser/IBrowserSession.cs`
- Modify: `src/ScheduledOrderHelper.App/Browser/WebView2BrowserSession.cs`
- Modify: `src/ScheduledOrderHelper.App/Browser/Scripts/product-page.js`
- Modify: `tests/ScheduledOrderHelper.Tests/Browser/run-product-properties-dom.cjs`
- Create: `tests/ScheduledOrderHelper.Tests/Browser/ProductPricingScriptTests.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Fakes/FakeBrowserSession.cs`

**Interfaces:**
- Produces: `ProductPriceRequest(string ProductId, IReadOnlyList<ProductPropertySelection> PropertySelections)`.
- Produces: `ProductPriceResult(decimal UnitPrice, IReadOnlyList<ProductPropertySelection> SelectedProperties)`.
- Produces: `IBrowserSession.ResolveProductPriceAsync(ProductPriceRequest request, CancellationToken cancellationToken)`.

- [ ] **Step 1: Write failing DOM tests for exact combination pricing**

Extend the jsdom harness so selecting `Vlog套装` then `随心换2年版` updates one price element to `¥399.00`. Assert:

```csharp
Assert.True(result.Ok, result.Error?.Message);
Assert.Equal(399m, result.Data!.UnitPrice);
Assert.Equal(requestedPath, result.Data.SelectedProperties);
Assert.Equal(["vlog", "care-2"], harness.ClickOrder);
Assert.Equal(0, harness.PurchaseClicks);
Assert.Equal(0, harness.FloatingClicks);
```

Add separate tests for duplicate prices, a mismatched selected path, and disabled input. Each must return `PageFailureKind.Ambiguous` and must not click a purchase button.

- [ ] **Step 2: Run pricing DOM tests and verify RED**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~ProductPricingScriptTests"`

Expected: compile or assertion failure because the pricing action and models do not exist.

- [ ] **Step 3: Add the browser models and interface method**

```csharp
public sealed record ProductPriceRequest(
    string ProductId,
    IReadOnlyList<ProductPropertySelection> PropertySelections);

public sealed record ProductPriceResult(
    decimal UnitPrice,
    IReadOnlyList<ProductPropertySelection> SelectedProperties);
```

Add the method to the real and fake browser sessions.

- [ ] **Step 4: Implement `resolvePrice` in `product-page.js`**

Reuse `findMainPurchaseRegion(false)`, `collectPropertyGroups`, ordered path matching, and post-click selection verification so pricing also works before the buy button appears. Do not set `window.__scheduledOrderPurchaseConsumed` and do not query or click a buy button. After all selections are confirmed, require exactly one positive parsed price in the main purchase panel and return it with the verified path.

- [ ] **Step 5: Wire `ResolveProductPriceAsync` through WebView2**

```csharp
public Task<PageResult<ProductPriceResult>> ResolveProductPriceAsync(
    ProductPriceRequest request,
    CancellationToken cancellationToken) => ExecuteEmbeddedAsync<ProductPriceResult>(
        "product-page.js",
        new { action = "resolvePrice", request },
        cancellationToken);
```

- [ ] **Step 6: Run pricing and existing purchase tests and verify GREEN**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~ProductPricingScriptTests|FullyQualifiedName~ProductPurchaseScriptTests|FullyQualifiedName~ProductPageScriptTests"`

Expected: all selected tests pass; purchase click counters remain zero in pricing tests.

- [ ] **Step 7: Commit Task 2**

```powershell
git add src/ScheduledOrderHelper.App/Browser tests/ScheduledOrderHelper.Tests/Browser tests/ScheduledOrderHelper.Tests/Fakes/FakeBrowserSession.cs
git commit -m "feat: resolve selected product prices"
```

### Task 3: Coordinate asynchronous price refresh and make amount read-only

**Files:**
- Create: `src/ScheduledOrderHelper.App/Services/ProductPriceCoordinator.cs`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml.cs`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml`
- Create: `tests/ScheduledOrderHelper.Tests/Services/ProductPriceCoordinatorTests.cs`

**Interfaces:**
- Consumes: `IBrowserSession.ResolveProductPriceAsync` and view-model version tokens from Tasks 1–2.
- Produces: `ProductPriceCoordinator.ResolveAsync(ProductPriceResolutionRequest request, CancellationToken cancellationToken)`.

- [ ] **Step 1: Write failing coordinator tests**

Use a controllable fake browser to prove:

```csharp
[Fact]
public async Task NewerSelectionCancelsAndSupersedesOlderPriceResult()
{
    var first = coordinator.ResolveAsync(firstRequest, CancellationToken.None);
    var second = coordinator.ResolveAsync(secondRequest, CancellationToken.None);
    fake.Complete(secondRequest, 399m);
    fake.Complete(firstRequest, 299m);
    Assert.Equal(399m, viewModel.MaximumAmount);
}
```

Also assert browser ambiguity clears the exact amount and disables save, while a disabled selection never calls the browser and uses baseline fallback.

- [ ] **Step 2: Run coordinator tests and verify RED**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~ProductPriceCoordinatorTests"`

Expected: compile failure because the coordinator does not exist.

- [ ] **Step 3: Implement minimal serialized coordination**

The coordinator owns one cancellation source. Every request cancels and disposes the previous source, calls the browser once, then applies the result only when the request version still matches. Cancellation and stale completion are silent; a current ambiguous result sets a concise price error.

- [ ] **Step 4: Wire `MainWindow` and XAML**

Subscribe once to `PriceResolutionRequested`. Disable the amount `TextBox`, bind its text one-way, and add a small source label bound to `MaximumAmountHint`:

```xml
<TextBox IsReadOnly="True"
         Text="{Binding MaximumAmountText, Mode=OneWay}" />
<TextBlock Text="{Binding MaximumAmountHint}" />
```

Cancel pending price work when a new product is read, an active task starts, or the window exits.

- [ ] **Step 5: Run coordinator, view-model, and browser tests and verify GREEN**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~ProductPriceCoordinatorTests|FullyQualifiedName~MainWindowViewModelTests|FullyQualifiedName~ProductPricingScriptTests"`

Expected: all selected tests pass.

- [ ] **Step 6: Commit Task 3**

```powershell
git add src/ScheduledOrderHelper.App/MainWindow.xaml src/ScheduledOrderHelper.App/MainWindow.xaml.cs src/ScheduledOrderHelper.App/Services/ProductPriceCoordinator.cs tests/ScheduledOrderHelper.Tests/Services/ProductPriceCoordinatorTests.cs
git commit -m "feat: refresh order ceiling from selections"
```

### Task 4: Native second-precision DateTimePicker

**Files:**
- Create: `src/ScheduledOrderHelper.App/ViewModels/ScheduledTimeValue.cs`
- Modify: `src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/ViewModels/MainWindowViewModelTests.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Views/MainWindowDateTimePickerTests.cs`

**Interfaces:**
- Produces: `MainWindowViewModel.ScheduledLocalTime : DateTime`.
- Produces: `ScheduledTimeValue.TryConvert(DateTime localTime, TimeZoneInfo zone, out DateTimeOffset value)`.

- [ ] **Step 1: Write failing second-precision and time-zone tests**

```csharp
[Fact]
public void BuildTask_PreservesSelectedSeconds()
{
    var vm = CreateValidViewModel();
    vm.ScheduledLocalTime = new DateTime(2026, 8, 8, 10, 0, 37);
    Assert.Equal(37, vm.BuildTask().ScheduledAt.Second);
    Assert.Equal("2026-08-08 10:00:37", vm.ScheduledAtDisplay);
}
```

Retain tests for past time, invalid DST time, and ambiguous DST time using explicit test zones.

- [ ] **Step 2: Write a failing XAML/control contract test**

Load or inspect `MainWindow.xaml` and assert it contains a `WindowsFormsHost`, a `DateTimePicker`, `Format="Custom"`, and `CustomFormat="yyyy-MM-dd HH:mm:ss"`, and no editable `ScheduledAtText` text box.

- [ ] **Step 3: Run time and UI tests and verify RED**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~MainWindowViewModelTests|FullyQualifiedName~MainWindowDateTimePickerTests"`

Expected: failures because the new local-time API and control are absent.

- [ ] **Step 4: Implement the time conversion value object**

```csharp
public static bool TryConvert(DateTime localTime, TimeZoneInfo zone, out DateTimeOffset value)
{
    localTime = DateTime.SpecifyKind(localTime, DateTimeKind.Unspecified);
    if (zone.IsInvalidTime(localTime) || zone.IsAmbiguousTime(localTime))
    {
        value = default;
        return false;
    }
    value = new DateTimeOffset(localTime, zone.GetUtcOffset(localTime));
    return true;
}
```

- [ ] **Step 5: Embed and wire the native DateTimePicker**

Add the Windows Forms and integration XML namespaces, host one `DateTimePicker`, and set:

```xml
<wf:DateTimePicker x:Name="ScheduledAtPicker"
                   Format="Custom"
                   CustomFormat="yyyy-MM-dd HH:mm:ss" />
```

In `MainWindow`, initialize it from `ScheduledLocalTime`, send `ValueChanged` into the view model, and update its value when `ApplyProduct` supplies a sale time. Avoid a feedback loop with a private boolean guard.

- [ ] **Step 6: Update all user-visible schedule messages to seconds**

Change save and tray status formats from `yyyy-MM-dd HH:mm zzz` to `yyyy-MM-dd HH:mm:ss zzz`.

- [ ] **Step 7: Run time, UI, persistence, and recovery tests and verify GREEN**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~MainWindowViewModelTests|FullyQualifiedName~MainWindowDateTimePickerTests|FullyQualifiedName~JsonTaskRepositoryTests|FullyQualifiedName~RecoveryPolicyTests"`

Expected: all selected tests pass.

- [ ] **Step 8: Commit Task 4**

```powershell
git add src/ScheduledOrderHelper.App/MainWindow.xaml src/ScheduledOrderHelper.App/MainWindow.xaml.cs src/ScheduledOrderHelper.App/ViewModels tests/ScheduledOrderHelper.Tests/ViewModels tests/ScheduledOrderHelper.Tests/Views
git commit -m "feat: select execution time to the second"
```

### Task 5: Read the unique default Taobao address

**Files:**
- Create: `src/ScheduledOrderHelper.App/Browser/Scripts/address-page.js`
- Modify: `src/ScheduledOrderHelper.App/Browser/BrowserModels.cs`
- Modify: `src/ScheduledOrderHelper.App/Browser/IBrowserSession.cs`
- Modify: `src/ScheduledOrderHelper.App/Browser/WebView2BrowserSession.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Fixtures/address-default.html`
- Create: `tests/ScheduledOrderHelper.Tests/Fixtures/address-none.html`
- Create: `tests/ScheduledOrderHelper.Tests/Fixtures/address-duplicate-default.html`
- Create: `tests/ScheduledOrderHelper.Tests/Browser/run-address-dom.cjs`
- Create: `tests/ScheduledOrderHelper.Tests/Browser/AddressPageScriptTests.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Fakes/FakeBrowserSession.cs`

**Interfaces:**
- Produces: `DefaultAddressState(string Summary)`.
- Produces: `IBrowserSession.ReadDefaultAddressAsync(CancellationToken cancellationToken)`.
- Uses official address URI `https://member1.taobao.com/member/fresh/deliver_address.htm` and accepts only HTTPS Taobao/Tmall navigation through the existing top-level policy.

- [ ] **Step 1: Write failing address DOM tests**

The valid fixture contains multiple address cards but exactly one visible default marker. Assert that the script returns only its normalized, masked summary. Additional tests assert:

- no default marker returns `Ambiguous`;
- two visible default markers return `Ambiguous`;
- hidden/template cards are ignored;
- no button receives a click;
- error output contains no full address text.

- [ ] **Step 2: Run address tests and verify RED**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~AddressPageScriptTests"`

Expected: compile or assertion failure because the script and state model do not exist.

- [ ] **Step 3: Implement the read-only script contract**

The script must:

1. confirm the current HTTPS host is `taobao.com` or a subdomain;
2. locate visible address cards;
3. identify a default marker using data attributes, accessible labels, or exact visible “默认地址” semantics;
4. require exactly one card;
5. assemble one normalized summary from recipient, masked phone, region, and detailed-address fields;
6. return only `DefaultAddressState`, never DOM nodes or raw page HTML.

- [ ] **Step 4: Add the browser model and method**

```csharp
public sealed record DefaultAddressState(string Summary);

public Task<PageResult<DefaultAddressState>> ReadDefaultAddressAsync(
    CancellationToken cancellationToken) =>
    ExecuteEmbeddedAsync<DefaultAddressState>("address-page.js", null, cancellationToken);
```

- [ ] **Step 5: Run address and contract tests and verify GREEN**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~AddressPageScriptTests|FullyQualifiedName~BrowserContractTests"`

Expected: all selected tests pass.

- [ ] **Step 6: Commit Task 5**

```powershell
git add src/ScheduledOrderHelper.App/Browser tests/ScheduledOrderHelper.Tests/Browser tests/ScheduledOrderHelper.Tests/Fixtures tests/ScheduledOrderHelper.Tests/Fakes/FakeBrowserSession.cs
git commit -m "feat: read the account default address"
```

### Task 6: Product-read workflow with address fallback and return navigation

**Files:**
- Create: `src/ScheduledOrderHelper.App/Services/ProductSetupWorkflow.cs`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml.cs`
- Modify: `src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Services/ProductSetupWorkflowTests.cs`

**Interfaces:**
- Consumes: product URI, default-address URI, `IBrowserSession.ReadProductAsync`, and `ReadDefaultAddressAsync`.
- Produces: `ProductSetupResult(ProductPageState Product, string? DefaultAddress, string? AddressWarning)`.

- [ ] **Step 1: Write failing workflow tests**

Use `FakeBrowserSession` navigation history and queued results to prove:

```csharp
[Fact]
public async Task RunAsync_ReadsProductThenDefaultAddressAndReturnsToProduct()
{
    var result = await workflow.RunAsync(productUri, CancellationToken.None);
    Assert.Equal(
    [productUri, DefaultAddressUri, productUri],
    fake.NavigationHistory);
    Assert.Equal("张** / 138****0000 / 上海市***路", result.DefaultAddress);
}
```

Add tests proving address failure still returns a successful product plus a manual-entry warning, and return-navigation failure is reported without losing the already-read product state.

- [ ] **Step 2: Run workflow tests and verify RED**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~ProductSetupWorkflowTests"`

Expected: compile failure because `ProductSetupWorkflow` does not exist.

- [ ] **Step 3: Implement the serialized workflow**

The workflow sequence is exact:

1. navigate product;
2. read product;
3. navigate address page;
4. read default address;
5. in `finally`, navigate back to the product and wait for `ReadProductAsync` to confirm stability;
6. return product even when address steps fail, with a sanitized warning.

Do not run this workflow when an active task is executing.

- [ ] **Step 4: Wire `ReadProduct_Click` and manual fallback**

Replace direct product navigation/read with `ProductSetupWorkflow`. Apply product first, then apply a nonempty default address. On warning, leave any existing manually entered address unchanged and set status text to a concise manual-entry instruction.

- [ ] **Step 5: Run workflow, view-model, coordinator, and navigation tests and verify GREEN**

Run: `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~ProductSetupWorkflowTests|FullyQualifiedName~MainWindowViewModelTests|FullyQualifiedName~OrderTaskCoordinatorTests|FullyQualifiedName~BrowserNavigationPolicy"`

Expected: all selected tests pass.

- [ ] **Step 6: Commit Task 6**

```powershell
git add src/ScheduledOrderHelper.App/MainWindow.xaml.cs src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs src/ScheduledOrderHelper.App/Services/ProductSetupWorkflow.cs tests/ScheduledOrderHelper.Tests/Services/ProductSetupWorkflowTests.cs
git commit -m "feat: prefill the default delivery address"
```

### Task 7: Documentation, full verification, real-page read-only acceptance, and release

**Files:**
- Modify: `README.md`
- Modify: `docs/superpowers/specs/2026-08-07-automatic-order-fields-design.md` only if implementation revealed a necessary factual correction
- Produce: `artifacts/win-x64/ScheduledOrderHelper.exe`

**Interfaces:**
- Consumes: all Tasks 1–6.
- Produces: documented and verified click-to-run EXE.

- [ ] **Step 1: Update operator documentation**

Document:

- amount is read-only and equals selected unit price times quantity;
- disabled options use the initially displayed price as a fixed safety ceiling;
- enabled combinations without a unique price cannot be scheduled;
- execution time uses `yyyy-MM-dd HH:mm:ss`;
- default-address retrieval temporarily navigates the visible browser and returns;
- manual address fallback and checkout guards remain active.

- [ ] **Step 2: Run the full automated suite**

Run:

```powershell
dotnet restore ScheduledOrderHelper.sln
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --logger "console;verbosity=minimal"
git diff --check
```

Expected: restore exits 0, every test passes with zero failures, and `git diff --check` prints no errors.

- [ ] **Step 3: Perform static safety checks**

Run:

```powershell
rg -n "PerformClick|\.click\(|InvokeMember|submit|购买|设为默认|删除地址|新增地址" src\ScheduledOrderHelper.App
```

Review every hit. Confirm pricing and address actions cannot click buy, submit, add/edit/delete, or change-default controls.

- [ ] **Step 4: Publish the single EXE**

Run:

```powershell
dotnet publish src\ScheduledOrderHelper.App\ScheduledOrderHelper.App.csproj -c Release -r win-x64 --self-contained true --no-restore -o artifacts\win-x64
Get-FileHash artifacts\win-x64\ScheduledOrderHelper.exe -Algorithm SHA256
```

Expected: `artifacts\win-x64\ScheduledOrderHelper.exe` exists as the single deliverable and a SHA256 hash is recorded.

- [ ] **Step 5: Perform read-only real-page acceptance**

With the logged-in WebView2 profile and the user-provided product URL, verify only:

- product property groups read successfully;
- changing a currently available combination refreshes the displayed unit price and computed ceiling;
- quantity changes recompute the ceiling;
- DateTimePicker displays seconds;
- default address summary is populated or the explicit manual fallback is shown;
- browser returns to the product page.

Do not click buy, checkout, submit, edit address, or change default address during acceptance.

- [ ] **Step 6: Commit documentation and release source state**

```powershell
git add README.md docs/superpowers/specs/2026-08-07-automatic-order-fields-design.md
git commit -m "docs: explain automatic order fields"
git status --short
```

Expected: local `master` is clean. Do not push because this repository has no configured remote.
