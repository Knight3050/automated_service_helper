# Selectable Properties, Address Login, and DateTimePicker Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Only offer currently selectable product properties, safely fall back to the initial displayed price, resume default-address reading after a user-completed Taobao login continuation, and replace the hosted WinForms picker with one MahApps date-and-time popup.

**Architecture:** Keep product presentation, price coordination, address waiting, and date/time presentation as separate units. Browser scripts remain read-only except for selecting requested product properties during price resolution; checkout remains the final amount and address safety boundary.

**Tech Stack:** .NET 10 WPF, WebView2, JavaScript DOM contracts, xUnit, jsdom, MahApps.Metro 2.4.11, ControlzEx, Windows x64 single-file publishing.

## Global Constraints

- Work directly on local `master`; do not create a worktree, branch, remote, or pull request.
- Do not use subagents; execute this plan inline.
- Do not add, modify, or delete shopping-cart contents.
- Do not click login, address mutation, buy, checkout, or submit controls while reading product data, prices, or addresses.
- Never raise the saved amount ceiling during execution; stop when checkout exceeds it.
- Wait for address login at most 180 attempts with a one-second production interval; allow the user to skip.
- Keep `yyyy-MM-dd HH:mm:ss` exactly.
- Pin stable `MahApps.Metro` 2.4.11, retain its MIT notice, and include it in the self-contained EXE.

---

### Task 1: Present only selectable product properties

**Files:**
- Modify: `src/ScheduledOrderHelper.App/ViewModels/ProductPropertyGroupViewModel.cs`
- Modify: `src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml`
- Modify: `tests/ScheduledOrderHelper.Tests/ViewModels/MainWindowViewModelTests.cs`

**Interfaces:**
- Consumes: `ProductPropertyOption.Disabled` and `SkuOption.Disabled`.
- Produces: `ProductPropertyGroupViewModel.HasOptions`, enabled-only option collections, and an unsaveable empty required group.

- [ ] **Step 1: Write failing enabled-only tests**

Replace the old disabled-selection test. Apply products with mixed enabled/disabled options, all-disabled required options, and mixed legacy SKUs. Assert literal outcomes:

```csharp
Assert.Equal(["standard"], viewModel.PropertyGroups[0].Options.Select(x => x.Id));
Assert.DoesNotContain(viewModel.PropertyGroups[0].Options, x => x.Disabled);
Assert.False(allDisabled.PropertyGroups[0].HasOptions);
Assert.False(allDisabled.CanSave);
Assert.Equal(["sku-red"], legacy.SkuOptions.Select(x => x.Id));
```

- [ ] **Step 2: Run tests and verify RED**

```powershell
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~MainWindowViewModelTests" --logger "console;verbosity=minimal"
```

Expected: disabled options remain visible and `HasOptions` is missing.

- [ ] **Step 3: Implement enabled-only desktop collections**

Populate dynamic `Options` from `group.Options.Where(x => !x.Disabled)`, retain an initial selection only if it remains present, and add `public bool HasOptions => Options.Count > 0;`. In `ApplyProduct`, expose only enabled legacy SKUs and select from the filtered collection. Remove the disabled-selection fallback branch from new-draft selection handling; keep persisted-task execution compatibility.

- [ ] **Step 4: Render the empty-group state**

Show the dynamic `ComboBox` only when `HasOptions` is true. Otherwise show a muted `TextBlock` containing `当前无可选项`; keep the group name visible.

- [ ] **Step 5: Run the Step 2 command and verify GREEN**

Expected: all selected tests pass.

- [ ] **Step 6: Commit**

```powershell
git add src\ScheduledOrderHelper.App\ViewModels\ProductPropertyGroupViewModel.cs src\ScheduledOrderHelper.App\ViewModels\MainWindowViewModel.cs src\ScheduledOrderHelper.App\MainWindow.xaml tests\ScheduledOrderHelper.Tests\ViewModels\MainWindowViewModelTests.cs
git commit -m "fix: hide unavailable product properties"
```

---

### Task 2: Fall back to the initial displayed price

**Files:**
- Modify: `src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Services/ProductPriceCoordinatorTests.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/ViewModels/MainWindowViewModelTests.cs`

**Interfaces:**
- Consumes: `_baselineUnitPrice` and browser price failures.
- Produces: nonblocking displayed-price fallback with hint `组合价格无法确认，按商品展示价计算`; no-baseline failures remain blocking.

- [ ] **Step 1: Write failing fallback tests**

For an ambiguous enabled combination with baseline 199, assert amount 199, `DisplayedPriceFallback`, empty `MaximumAmountError`, and the fallback hint. After quantity becomes 2, assert 398. Add a no-baseline case that still exposes an error.

- [ ] **Step 2: Run tests and verify RED**

```powershell
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~ProductPriceCoordinatorTests|FullyQualifiedName~MainWindowViewModelTests" --logger "console;verbosity=minimal"
```

Expected: ambiguous resolution clears the amount instead of using 199.

- [ ] **Step 3: Implement fallback state**

Add `_combinationPriceFallback`. Reset it on product load, resolution start, and exact success. When `TryApplyPriceFailure` has a positive baseline, assign it to `_currentUnitPrice`, set `DisplayedPriceFallback`, clear the blocking error, set the fallback flag and status, raise dependent properties, and recalculate. Without a baseline, retain the current error branch.

```csharp
public string MaximumAmountHint => _combinationPriceFallback
    ? "组合价格无法确认，按商品展示价计算"
    : PriceSource == ProductPriceSource.ExactCombination
        ? "按所选属性组合价格计算"
        : "按当前展示价计算";
```

- [ ] **Step 4: Run the Step 2 command and verify GREEN**

- [ ] **Step 5: Commit**

```powershell
git add src\ScheduledOrderHelper.App\ViewModels\MainWindowViewModel.cs tests\ScheduledOrderHelper.Tests\Services\ProductPriceCoordinatorTests.cs tests\ScheduledOrderHelper.Tests\ViewModels\MainWindowViewModelTests.cs
git commit -m "fix: fall back to displayed product price"
```

---

### Task 3: Recognize address-login continuation pages

**Files:**
- Modify: `src/ScheduledOrderHelper.App/Browser/Scripts/address-page.js`
- Modify: `tests/ScheduledOrderHelper.Tests/Browser/run-address-dom.cjs`
- Modify: `tests/ScheduledOrderHelper.Tests/Browser/AddressPageScriptTests.cs`

**Interfaces:**
- Produces: `LoginRequired` for `login.taobao.com`, `passport.taobao.com`, and allowed Taobao URLs containing `/havanaone/login/`.

- [ ] **Step 1: Add a failing exact-URL test**

Run the address script at `https://passport.taobao.com/havanaone/login/continue.htm`. Assert `LoginRequired` and a message asking the user to complete address-page login.

- [ ] **Step 2: Run and verify RED**

```powershell
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~AddressPageScriptTests" --logger "console;verbosity=minimal"
```

Expected: the current parser returns `Ambiguous`.

- [ ] **Step 3: Implement detection before card parsing**

```javascript
const isLoginContinuation = url =>
  url.hostname === "login.taobao.com" || url.hostname.endsWith(".login.taobao.com") ||
  url.hostname === "passport.taobao.com" || url.hostname.endsWith(".passport.taobao.com") ||
  url.pathname.toLowerCase().includes("/havanaone/login/");
```

Return `loginRequired` and `请在右侧完成地址页登录。`; do not click DOM elements.

- [ ] **Step 4: Run Step 2 and verify GREEN**

- [ ] **Step 5: Commit**

```powershell
git add src\ScheduledOrderHelper.App\Browser\Scripts\address-page.js tests\ScheduledOrderHelper.Tests\Browser\run-address-dom.cjs tests\ScheduledOrderHelper.Tests\Browser\AddressPageScriptTests.cs
git commit -m "fix: recognize taobao address login continuation"
```

---

### Task 4: Wait for user-driven address login and allow skipping

**Files:**
- Create: `src/ScheduledOrderHelper.App/Services/AddressLoginWaitPolicy.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Services/AddressLoginWaitPolicyTests.cs`
- Modify: `src/ScheduledOrderHelper.App/Services/ProductSetupWorkflow.cs`
- Modify: `src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Fakes/FakeBrowserSession.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Services/ProductSetupWorkflowTests.cs`

**Interfaces:**
- Produces: `AddressLoginWaitPolicy.ExecuteAsync`, `ProductSetupProgress`, `IsWaitingForAddressLogin`, and `跳过地址读取`.

- [ ] **Step 1: Write failing policy tests**

Use this wished-for API:

```csharp
var result = await AddressLoginWaitPolicy.ExecuteAsync(
    read: _ => Task.FromResult(results.Dequeue()), maxAttempts: 3,
    delay: (_, _) => Task.CompletedTask, onLoginRequired: () => prompts++,
    skipToken: CancellationToken.None, operationToken: CancellationToken.None);
```

Test login-then-success, immediate non-login failure, three-attempt timeout, skip as a returned manual-fallback failure, and operation cancellation propagation.

- [ ] **Step 2: Run policy tests and verify RED**

```powershell
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~AddressLoginWaitPolicyTests" --logger "console;verbosity=minimal"
```

Expected: `AddressLoginWaitPolicy` does not exist.

- [ ] **Step 3: Implement the isolated policy**

Read at most `maxAttempts`; prompt once on first `LoginRequired`; delay between attempts; return non-login results immediately. Treat skip cancellation as a normal manual-fallback result and propagate operation cancellation. The policy never navigates or clicks.

- [ ] **Step 4: Run Step 2 and verify GREEN**

- [ ] **Step 5: Write failing workflow tests**

Give `FakeBrowserSession` a queue of address results. Test login-then-success, timeout, and skip. Assert the browser always returns to the product URL and purchase/submit counts stay zero.

- [ ] **Step 6: Integrate progress, waiting, and skip**

Add `ProductSetupProgress(bool WaitingForAddressLogin, string Message)`. Extend `RunAsync` with progress, address-skip token, and operation token. Use 180 attempts with one-second production delays. Report `请在右侧完成地址页登录（最多等待 3 分钟）。` and clear waiting state before returning.

Add `IsWaitingForAddressLogin` to the view model. Add a visible-only-while-waiting `跳过地址读取` button. MainWindow creates a fresh address-skip CTS for each read; the button cancels only it, so the workflow can still navigate back with the operation token.

- [ ] **Step 7: Run workflow and view-model tests**

```powershell
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~AddressLoginWaitPolicyTests|FullyQualifiedName~ProductSetupWorkflowTests|FullyQualifiedName~MainWindowViewModelTests" --logger "console;verbosity=minimal"
```

Expected: all selected tests pass without real delays.

- [ ] **Step 8: Commit**

```powershell
git add src\ScheduledOrderHelper.App\Services src\ScheduledOrderHelper.App\ViewModels\MainWindowViewModel.cs src\ScheduledOrderHelper.App\MainWindow.xaml src\ScheduledOrderHelper.App\MainWindow.xaml.cs tests\ScheduledOrderHelper.Tests\Services tests\ScheduledOrderHelper.Tests\Fakes\FakeBrowserSession.cs tests\ScheduledOrderHelper.Tests\ViewModels\MainWindowViewModelTests.cs
git commit -m "feat: wait for address page login"
```

---

### Task 5: Use one MahApps date-and-time popup

**Files:**
- Modify: `src/ScheduledOrderHelper.App/ScheduledOrderHelper.App.csproj`
- Modify: `src/ScheduledOrderHelper.App/App.xaml`
- Modify: `src/ScheduledOrderHelper.App/Views/ScheduledDateTimePickerFactory.cs`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Views/ScheduledDateTimePickerFactoryTests.cs`
- Modify: `README.md`

**Interfaces:**
- Produces: a MahApps `DateTimePicker` with date, hour, minute, second and exact `yyyy-MM-dd HH:mm:ss` culture patterns.

- [ ] **Step 1: Add the dependency and restore**

```xml
<PackageReference Include="MahApps.Metro" Version="2.4.11" />
```

Run `dotnet restore ScheduledOrderHelper.sln` and verify compatible MahApps/ControlzEx assets resolve.

- [ ] **Step 2: Rewrite the picker test and verify RED**

Assert the returned MahApps type, `TimePartVisibility.All`, date and clock visibility, short-date pattern `yyyy-MM-dd`, long-time pattern `HH:mm:ss`, `DatePickerFormat.Short`, and `TimePickerFormat.Long`. Run:

```powershell
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~ScheduledDateTimePickerFactoryTests" --logger "console;verbosity=minimal"
```

Expected: the old factory returns a WinForms picker.

- [ ] **Step 3: Implement the WPF factory**

Clone `CultureInfo.GetCultureInfo("zh-CN")`, assign the exact patterns, and return `MahApps.Metro.Controls.DateTimePicker` configured with `PickerVisibility = TimePartVisibility.All`, `IsClockVisible = true`, `SelectedDateFormat = DatePickerFormat.Short`, and `SelectedTimeFormat = TimePickerFormat.Long`.

- [ ] **Step 4: Replace hosting and wire resources**

Merge MahApps `Controls.xaml`, `Fonts.xaml`, and `Themes/Light.Blue.xaml` in `App.xaml`. Replace `WindowsFormsHost` with WPF `ContentControl` while retaining `ScheduledAtInput`. Store the MahApps picker in MainWindow, assign `Content`, synchronize nullable `SelectedDateTime`, and handle `SelectedDateTimeChanged`. Keep `UseWindowsForms` for the tray icon.

- [ ] **Step 5: Run picker and scheduling tests**

```powershell
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~ScheduledDateTimePickerFactoryTests|FullyQualifiedName~ScheduledTimeValueTests|FullyQualifiedName~MainWindowViewModelTests" --logger "console;verbosity=minimal"
```

Expected: date/time configuration, second preservation, and timezone validation pass.

- [ ] **Step 6: Document and commit**

Document the single popup and that the component is bundled.

```powershell
git add src\ScheduledOrderHelper.App\ScheduledOrderHelper.App.csproj src\ScheduledOrderHelper.App\App.xaml src\ScheduledOrderHelper.App\Views\ScheduledDateTimePickerFactory.cs src\ScheduledOrderHelper.App\MainWindow.xaml src\ScheduledOrderHelper.App\MainWindow.xaml.cs tests\ScheduledOrderHelper.Tests\Views\ScheduledDateTimePickerFactoryTests.cs README.md
git commit -m "feat: use unified date time picker"
```

---

### Task 6: Full verification and release

**Files:**
- Produce: `artifacts/win-x64/ScheduledOrderHelper.exe`

- [ ] **Step 1: Run the complete suite**

```powershell
dotnet restore ScheduledOrderHelper.sln
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-restore --logger "console;verbosity=minimal"
git diff --check
```

- [ ] **Step 2: Review click safety**

```powershell
rg -n "PerformClick|\.click\(|InvokeMember|submit|加入购物车|设为默认|删除地址|新增地址|登录" src\ScheduledOrderHelper.App
```

Confirm price resolution clicks only requested enabled properties; address code clicks nothing; purchase/submit clicks remain confined to guarded scheduled-execution actions.

- [ ] **Step 3: Publish and hash**

```powershell
dotnet publish src\ScheduledOrderHelper.App\ScheduledOrderHelper.App.csproj -c Release -r win-x64 --self-contained true --no-restore -o artifacts\win-x64
Get-FileHash artifacts\win-x64\ScheduledOrderHelper.exe -Algorithm SHA256
```

- [ ] **Step 4: Perform read-only acceptance**

With the supplied product URL: confirm unavailable properties are absent; select available properties and change quantity; observe exact price or explicit display-price fallback; change date, hour, minute and second in one popup; verify passport continuation shows the three-minute prompt and skip returns to the product. Do not automate buy, cart, checkout, submit, login, or address mutations.

- [ ] **Step 5: Verify clean master**

```powershell
git status --short
git log -7 --oneline
```

Expected: clean local `master`; do not push because no remote is configured.
