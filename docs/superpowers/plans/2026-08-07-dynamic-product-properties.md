# Dynamic Product Properties Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Read arbitrary sales-property groups from the product page's main purchase area, render one independent selector per group, allow disabled options to be scheduled, and restore the exact property path when it becomes purchasable.

**Architecture:** Extend the persisted task with an ordered property-selection path while retaining legacy `SkuId`/`SkuText`. The embedded script will uniquely identify the non-floating main purchase region, return structured groups, and select options sequentially with a DOM re-read after each click. WPF renders dynamic group view models; the coordinator distinguishes waiting targets from mismatches and proceeds only after the full path and price are verified.

**Tech Stack:** .NET 10, WPF, Microsoft WebView2, System.Text.Json, xUnit, Node.js 24, jsdom 26.

## Global Constraints

- Support Windows 10/11 x64 and retain the self-contained single-file Release output.
- Read properties only from one unique visible main purchase region; never fall back to floating, fixed, sticky, modal, hidden, or cloned SKU panels.
- Support any number of groups; do not hard-code “颜色分类” or “套餐”.
- Disabled and “敬请期待” options remain selectable as scheduled targets.
- Never substitute a different option when the target is unavailable.
- Do not click “立即购买” until every saved property is uniquely selected, available, and within the saved maximum amount.
- Preserve verification-only behavior after the submit button is clicked.
- Old task JSON without `PropertySelections` must remain loadable through the legacy single-SKU path.
- Fixtures must not contain cookies, authorization data, full addresses, account identifiers, or complete production HTML.

---

## File Map

**Create:**
- `src/ScheduledOrderHelper.App/Browser/ProductPropertyModels.cs` — group, option, selection, and identity types.
- `src/ScheduledOrderHelper.App/Browser/ProductSelectionGuard.cs` — pure target-path evaluation.
- `src/ScheduledOrderHelper.App/ViewModels/ProductPropertyGroupViewModel.cs` — one dynamic WPF selector.
- `tests/ScheduledOrderHelper.Tests/Browser/ProductSelectionGuardTests.cs`.
- `tests/ScheduledOrderHelper.Tests/Fixtures/product-properties-main-region.html`.
- `tests/ScheduledOrderHelper.Tests/Browser/run-product-properties-dom.cjs`.

**Modify:**
- `BrowserModels.cs`, `OrderTask.cs`, `JsonTaskRepository.cs` for models and persistence.
- `Browser/Scripts/product-page.js` for main-region extraction and sequential selection.
- `MainWindowViewModel.cs` and `MainWindow.xaml` for dynamic selectors.
- `OrderTaskCoordinator.cs` for waiting/ready behavior.
- `CheckoutGuard.cs`, `OrderMatcher.cs`, `checkout-page.js`, and `orders-page.js` for complete property evidence.
- Existing browser, storage, ViewModel, and coordinator tests plus `README.md`.

---

### Task 1: Add Ordered Property Models and Compatible Persistence

**Files:**
- Create: `src/ScheduledOrderHelper.App/Browser/ProductPropertyModels.cs`
- Modify: `src/ScheduledOrderHelper.App/Browser/BrowserModels.cs`
- Modify: `src/ScheduledOrderHelper.App/Domain/OrderTask.cs`
- Modify: `src/ScheduledOrderHelper.App/Storage/JsonTaskRepository.cs`
- Test: `tests/ScheduledOrderHelper.Tests/Storage/JsonTaskRepositoryTests.cs`

**Interfaces:**
- Produces: `ProductPropertyOption`, `ProductPropertyGroup`, `ProductPropertySelection`, `ProductPropertyIdentity`.
- Produces: `OrderTask.PropertySelections : IReadOnlyList<ProductPropertySelection>`.
- Consumes: existing schema-1 task JSON and legacy `OrderTask.Create`.

- [ ] **Step 1: Write failing persistence tests**

Add a test with this ordered path:

```csharp
var selections = new[]
{
    new ProductPropertySelection("color", "颜色分类", "vlog", "Vlog套装"),
    new ProductPropertySelection("plan", "套餐", "care-2", "随心换2年版")
};
var task = CreateTask(propertySelections: selections);
await repository.SaveAsync(task, CancellationToken.None);
var loaded = await repository.LoadAsync(task.Id, CancellationToken.None);
Assert.Equal(selections, loaded!.PropertySelections);
Assert.Equal("Vlog套装 / 随心换2年版", loaded.SkuText);
```

Add a second test that loads existing JSON with no `propertySelections`, expecting an empty path and unchanged legacy `SkuId`/`SkuText`.

- [ ] **Step 2: Run the test and verify failure**

Run `dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj --filter FullyQualifiedName~JsonTaskRepositoryTests --no-restore`.

Expected: compilation failure because the property types and overload do not exist.

- [ ] **Step 3: Implement immutable models**

```csharp
public sealed record ProductPropertyOption(string Id, string Text, bool Disabled, bool Selected);
public sealed record ProductPropertyGroup(string Key, string Name, IReadOnlyList<ProductPropertyOption> Options);
public sealed record ProductPropertySelection(string GroupKey, string GroupName, string OptionId, string OptionText);

public static class ProductPropertyIdentity
{
    public static string Create(IEnumerable<ProductPropertySelection> selections) =>
        string.Join("|", selections.Select(x => $"{Uri.EscapeDataString(x.GroupKey)}={Uri.EscapeDataString(x.OptionId)}"));

    public static string Display(IEnumerable<ProductPropertySelection> selections) =>
        string.Join(" / ", selections.Select(x => x.OptionText.Trim()));
}
```

Add `PropertyGroups` to `ProductPageState`. Add an `OrderTask.Create` overload taking selections and deriving `SkuId`/`SkuText`; preserve the existing overload.

- [ ] **Step 4: Persist an optional path**

Append `ProductPropertySelectionDocument[]? PropertySelections` to `OrderTaskDocument`. Missing JSON becomes an empty array in `ToDomain()`; keep schema version 1 so old files load without rewriting.

- [ ] **Step 5: Run focused tests**

Expected: repository and domain tests pass.

- [ ] **Step 6: Commit**

Run `git add src tests` then `git commit -m "feat: persist ordered product properties"`.

---

### Task 2: Extract Groups Only from the Main Purchase Region

**Files:**
- Create: `tests/ScheduledOrderHelper.Tests/Fixtures/product-properties-main-region.html`
- Create: `tests/ScheduledOrderHelper.Tests/Browser/run-product-properties-dom.cjs`
- Modify: `src/ScheduledOrderHelper.App/Browser/Scripts/product-page.js`
- Test: `tests/ScheduledOrderHelper.Tests/Browser/ProductPageScriptTests.cs`

**Interfaces:**
- Consumes: Task 1 JSON contracts.
- Produces: populated `ProductPageState.PropertyGroups` or an `ambiguous` script error.

- [ ] **Step 1: Add the sanitized DOM fixture**

Use this core structure plus title, price, quantity, and buy button:

```html
<section data-main-purchase>
  <div data-property-group="color">
    <span data-property-name>颜色分类</span>
    <button data-property-option="standard">标准套装</button>
    <button data-property-option="vlog">Vlog套装</button>
    <button data-property-option="pearl" disabled>标准套装 珠光白（敬请期待）</button>
  </div>
  <div data-property-group="plan">
    <span data-property-name>套餐</span>
    <button data-property-option="official">官方标配</button>
    <button data-property-option="care-1">随心换1年版</button>
    <button data-property-option="care-2">随心换2年版</button>
  </div>
  <input data-quantity value="1">
  <button data-buy-now>立即购买</button>
</section>
<aside style="position:fixed"><button data-property-option="wrong">右下角规格</button></aside>
```

- [ ] **Step 2: Write failing jsdom tests**

Assert two ordered groups, three options per group, the pearl option retained as disabled, and no floating-panel option. Add cases with two main candidates and duplicate group keys; both must return `PageFailureKind.Ambiguous`.

- [ ] **Step 3: Run and verify failure**

Run the `ProductPageScriptTests` filter. Expected: old flat scanner includes or cannot distinguish the wrong panel.

- [ ] **Step 4: Implement main-region discovery**

Add:

```javascript
const findMainPurchaseRegion = () => ({ ok, region, message });
const collectPropertyGroups = region => ({ ok, groups, message });
```

Reject fixed/sticky ancestors, dialogs, drawers, hidden regions, and candidates without both quantity controls and exactly one buy button. Candidate count must be exactly one; never fall back to a whole-page scan.

- [ ] **Step 5: Implement group extraction**

Read a unique visible title and all visible options for each group. Prefer stable `data-*`, value, and ARIA attributes; use scoped class/text checks only as a fallback. Preserve disabled options and reject duplicate IDs or titles.

- [ ] **Step 6: Run all browser script tests**

Expected: new grouped tests and existing legacy fixture tests pass.

- [ ] **Step 7: Commit**

Run `git add src tests` then `git commit -m "feat: read main product property groups"`.

---

### Task 3: Render Independent Dynamic Selectors

**Files:**
- Create: `src/ScheduledOrderHelper.App/ViewModels/ProductPropertyGroupViewModel.cs`
- Modify: `src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs`
- Modify: `src/ScheduledOrderHelper.App/MainWindow.xaml`
- Test: `tests/ScheduledOrderHelper.Tests/ViewModels/MainWindowViewModelTests.cs`

**Interfaces:**
- Consumes: `ProductPageState.PropertyGroups`.
- Produces: `PropertyGroups : ObservableCollection<ProductPropertyGroupViewModel>` and ordered `SelectedPropertyPath`.

- [ ] **Step 1: Write failing ViewModel tests**

Assert two groups render and select independently; a disabled option can be selected and saved; missing any group selection makes `CanSave` false; reading a new product clears stale selections.

- [ ] **Step 2: Run and verify failure**

Run the `MainWindowViewModelTests` filter. Expected: dynamic types and properties are missing.

- [ ] **Step 3: Implement group view models**

```csharp
public sealed class ProductPropertyGroupViewModel : INotifyPropertyChanged
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public ObservableCollection<ProductPropertyOptionViewModel> Options { get; } = [];
    public ProductPropertyOptionViewModel? SelectedOption { get; set; }
}

public sealed record ProductPropertyOptionViewModel(string Id, string Text, bool Disabled)
{
    public string DisplayText => Disabled ? $"{Text}（当前不可购买）" : Text;
}
```

Notify the parent whenever `SelectedOption` changes. Disabled changes only the label, never ComboBox `IsEnabled`.

- [ ] **Step 4: Replace the single selector in XAML**

Bind an `ItemsControl` to `PropertyGroups`. Each item shows `Name` plus a ComboBox bound to its own `SelectedOption`, `Options`, and `DisplayText`. Retain the old single selector only for legacy products with no groups.

- [ ] **Step 5: Build tasks from ordered selections**

`BuildTask()` calls the new `OrderTask.Create` overload. `ApplyProduct()` clears prior groups and preselects only one uniquely selected page option per group.

- [ ] **Step 6: Run tests and build WPF**

Run focused tests and `dotnet build ScheduledOrderHelper.sln --no-restore`. Expected: all pass, zero warnings/errors.

- [ ] **Step 7: Commit**

Run `git add src tests` then `git commit -m "feat: render dynamic property selectors"`.

---

### Task 4: Restore the Saved Path Sequentially

**Files:**
- Modify: `src/ScheduledOrderHelper.App/Browser/Scripts/product-page.js`
- Modify: `src/ScheduledOrderHelper.App/Browser/BrowserModels.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Browser/ProductPurchaseScriptTests.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Browser/run-product-properties-dom.cjs`

**Interfaces:**
- Consumes: serialized `OrderTask.PropertySelections`.
- Produces: `PurchaseStartResult.SelectedProperties`.
- Preserves: `window.__scheduledOrderPurchaseConsumed` one-use token.

- [ ] **Step 1: Write failing sequential-click tests**

Make the second target become enabled only after `Vlog套装` is clicked. Assert the script re-reads the DOM, clicks `随心换2年版`, confirms both selections, sets quantity, and clicks the main buy button once. Assert the floating panel is untouched. Add a disabled-target case asserting no alternative or buy click.

- [ ] **Step 2: Run and verify failure**

Run `ProductPurchaseScriptTests`. Expected: old action only accepts one flat SKU.

- [ ] **Step 3: Implement sequential selection**

For every saved selection: rediscover the main region, match exactly one group by key+name, match one option by ID+text, return waiting if disabled, click if not selected, then rediscover and verify selection. Only after all groups are verified should the script re-read price, set quantity, consume the token, and click the unique main buy button.

- [ ] **Step 4: Return complete selection evidence**

Extend `PurchaseStartResult` with `IReadOnlyList<ProductPropertySelection> SelectedProperties`; keep `SelectedSkuId` for legacy callers.

- [ ] **Step 5: Run grouped and legacy script tests**

Expected: grouped, disabled, floating-panel, duplicate, and legacy tests all pass.

- [ ] **Step 6: Commit**

Run `git add src tests` then `git commit -m "feat: restore product property paths"`.

---

### Task 5: Wait for Disabled Targets and Reject Mismatches

**Files:**
- Create: `src/ScheduledOrderHelper.App/Browser/ProductSelectionGuard.cs`
- Create: `tests/ScheduledOrderHelper.Tests/Browser/ProductSelectionGuardTests.cs`
- Modify: `src/ScheduledOrderHelper.App/Scheduling/OrderTaskCoordinator.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Scheduling/OrderTaskCoordinatorTests.cs`

**Interfaces:**
- Produces: `ProductSelectionState { Ready, Waiting, SoldOut, Mismatch, Ambiguous }`.
- Produces: `ProductSelectionEvaluation Evaluate(ProductPageState product, OrderTask task, bool requirePrice)`.

- [ ] **Step 1: Write failing guard tests**

Cover: all enabled/under maximum => Ready; one disabled without sold-out evidence => Waiting; explicit sold-out => SoldOut; missing or duplicate group => Mismatch/Ambiguous; enabled path with null/over-limit price => Ambiguous/Mismatch; legacy task => existing flat behavior.

- [ ] **Step 2: Run and verify failure**

Run the `ProductSelectionGuardTests` filter. Expected: guard does not exist.

- [ ] **Step 3: Implement the pure guard**

Compare group order, group key/name, option ID/text, and availability. Never treat another enabled option as a substitute. Price may be absent during preflight for a disabled target but is mandatory when the path is ready.

- [ ] **Step 4: Integrate the coordinator**

```csharp
switch (evaluation.State)
{
    case ProductSelectionState.Waiting:
        await _clock.DelayAsync(_retryPolicy.AvailabilityDelay(), cancellationToken);
        continue;
    case ProductSelectionState.SoldOut:
        return await SoldOutAsync(task, cancellationToken);
    case ProductSelectionState.Mismatch:
    case ProductSelectionState.Ambiguous:
        return await NeedsUserActionAsync(task, evaluation.Message, cancellationToken);
}
```

Preflight accepts a disabled saved target. Call the guard with `requirePrice: true` immediately before purchase.

- [ ] **Step 5: Add coordinator tests**

Return the target disabled twice and enabled third; assert zero purchase calls while disabled and one after readiness. Add a ten-minute-disabled test asserting `TimedOut`, zero purchase calls, and no alternative selection.

- [ ] **Step 6: Run guard and coordinator tests**

Expected: all pass, including existing verification-only network tests.

- [ ] **Step 7: Commit**

Run `git add src tests` then `git commit -m "feat: wait for property availability"`.

---

### Task 6: Verify Complete Property Evidence

**Files:**
- Modify: `src/ScheduledOrderHelper.App/Browser/CheckoutGuard.cs`
- Modify: `src/ScheduledOrderHelper.App/Browser/OrderMatcher.cs`
- Modify: `src/ScheduledOrderHelper.App/Browser/Scripts/checkout-page.js`
- Modify: `src/ScheduledOrderHelper.App/Browser/Scripts/orders-page.js`
- Test: `tests/ScheduledOrderHelper.Tests/Browser/CheckoutGuardTests.cs`
- Test: `tests/ScheduledOrderHelper.Tests/Browser/OrderMatcherTests.cs`
- Test: `tests/ScheduledOrderHelper.Tests/Browser/CheckoutPageScriptTests.cs`
- Test: `tests/ScheduledOrderHelper.Tests/Browser/OrdersPageScriptTests.cs`

**Interfaces:**
- Produces: `PropertyEvidenceMatcher.MatchesInOrder(string evidence, IReadOnlyList<ProductPropertySelection> selections)`.

- [ ] **Step 1: Write failing evidence tests**

Assert `Vlog套装 随心换2年版`, slash-separated, and line-separated equivalents match in order. Missing one option, reversed order, or conflicting evidence must fail. Missing order evidence must remain ambiguous.

- [ ] **Step 2: Run and verify failure**

Run filters for `CheckoutGuardTests|OrderMatcherTests|CheckoutPageScriptTests|OrdersPageScriptTests`. Expected: flat exact comparison fails grouped cases.

- [ ] **Step 3: Implement ordered matching**

Normalize whitespace and known separators, then locate every exact normalized `OptionText` at a strictly increasing index. Do not use fuzzy matching. Legacy tasks retain exact normalized `SkuText` comparison.

- [ ] **Step 4: Collect scoped property text**

Join all visible property fragments inside the relevant checkout item or order card. Do not read page body or floating panels. Return null/ambiguous when there are multiple item scopes or incomplete evidence.

- [ ] **Step 5: Run focused and full browser tests**

Expected: grouped evidence passes; incomplete evidence cannot cause success or resubmission.

- [ ] **Step 6: Commit**

Run `git add src tests` then `git commit -m "feat: verify complete property evidence"`.

---

### Task 7: Document, Verify, and Publish

**Files:**
- Modify: `README.md`
- Verify: `docs/superpowers/specs/2026-08-07-dynamic-product-properties-design.md`
- Verify: `src/ScheduledOrderHelper.App/ScheduledOrderHelper.App.csproj`

**Interfaces:**
- Consumes: Tasks 1–6.
- Produces: updated instructions and `artifacts/win-x64/ScheduledOrderHelper.exe`.

- [ ] **Step 1: Update README**

Document independent generated selectors, schedulable disabled options, no automatic substitution, and final price recheck after availability.

- [ ] **Step 2: Run the complete Release suite**

Run `npm install`, Release build, full Release tests, and `git diff --check` as separate commands.

Expected: zero build warnings/errors, all tests pass, no whitespace errors.

- [ ] **Step 3: Scan for sensitive data**

Run `rg -n "Cookie:|Authorization:|Bearer |password|支付密码|完整地址" src tests`.

Expected: only deliberate redaction fixtures or explanatory strings; no real credentials, full HTML, account data, or addresses.

- [ ] **Step 4: Publish**

Run `dotnet publish src\ScheduledOrderHelper.App\ScheduledOrderHelper.App.csproj -c Release -r win-x64 --self-contained true --no-restore -o artifacts\win-x64`.

Expected: the single EXE is produced.

- [ ] **Step 5: Run non-ordering smoke tests**

Verify one responsive EXE, the second-instance guard, and dynamic selectors against only the sanitized local fixture. Select a disabled option but do not click purchase or submit.

- [ ] **Step 6: Hash and commit**

Run `Get-FileHash artifacts\win-x64\ScheduledOrderHelper.exe -Algorithm SHA256`, commit source/docs/tests with message `feat: support dynamic product properties`, and confirm `git status --short` is empty. Do not push because no remote is configured.
