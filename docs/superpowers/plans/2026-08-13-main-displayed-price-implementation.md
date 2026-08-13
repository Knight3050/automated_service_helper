# Main Displayed Price Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Read the selected product's main displayed price from a split-symbol DOM container such as `￥` + `3799` + `起`, while preserving ambiguity and checkout amount protections.

**Architecture:** Add one DOM price-candidate collector in `product-page.js` that identifies the smallest visible currency-bearing container above the first property group, excludes reference prices, and deduplicates ancestor wrappers. Return the parsed amount plus a starting-price flag through the existing browser model so the view model can show a non-exact-price hint without changing the saved ceiling or checkout guard.

**Tech Stack:** JavaScript executed in WebView2, jsdom fixture harness, C# 14/.NET 10, WPF, xUnit.

## Global Constraints

- Work directly on `master`, as explicitly authorized by the user.
- Do not use subagents.
- Do not use screen coordinates, screenshots, or OCR for price recognition.
- Price recognition may click only the user-selected available product-property options.
- Never click buy, cart, checkout, or submit controls while resolving price.
- Multiple different same-rank main prices remain ambiguous; never choose the lowest or highest value.
- The confirmation-page actual amount ceiling remains the final submission guard.

---

### Task 1: Parse the main split-node displayed price

**Files:**
- Modify: `tests/ScheduledOrderHelper.Tests/Browser/run-product-properties-dom.cjs`
- Modify: `tests/ScheduledOrderHelper.Tests/Browser/ProductPricingScriptTests.cs`
- Modify: `src/ScheduledOrderHelper.App/Browser/Scripts/product-page.js`

**Interfaces:**
- Consumes: the confirmed main purchase region and its ordered property groups.
- Produces: an internal `collectMainDisplayedPrices(region, groups)` result containing deduplicated `{ element, value, isStartingPrice }` candidates.

- [ ] **Step 1: Write failing split-node and position tests**

Add harness modes that create this real DOM shape above the first property group:

```html
<div class="highlightPrice--asfw5V1e" style="color:#FFFFFF">
  <span class="symbol--ZqZXkLDL">￥</span>
  <span class="text--jyiUrkMu">3799</span>
  <span class="desc--kVa4z4pl">起</span>
</div>
```

Add xUnit cases asserting: the split-node price resolves to literal `3799m`; a nested ancestor carrying the same combined text is counted once; a different currency price below the first property group is ignored; two different same-rank currency containers above the property group remain ambiguous. Every case asserts zero purchase and floating-SKU clicks.

- [ ] **Step 2: Run the focused tests and verify RED**

Run:

```powershell
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj --filter FullyQualifiedName~ProductPricingScriptTests
```

Expected: new split-node/position cases fail because the current global class scan treats child/ancestor candidates and below-property prices as competing values.

- [ ] **Step 3: Implement the minimal DOM collector**

In `product-page.js`, add helpers with these contracts:

```javascript
const isBeforeNode = (candidate, boundary) =>
  Boolean(candidate.compareDocumentPosition(boundary) & window.Node.DOCUMENT_POSITION_FOLLOWING);

const collectMainDisplayedPrices = (region, groups) => {
  // visible candidates; combined text includes ￥/¥ plus a positive amount
  // exclude reference-price ancestry
  // prefer candidates before groups[0].element
  // retain the smallest complete currency+amount container
  // deduplicate wrappers with the same amount
  // return [{ element, value, isStartingPrice }]
};
```

Use the collector in both `collectDocument()` and the `resolvePrice` branch. Preserve ambiguous failure when distinct surviving values remain.

- [ ] **Step 4: Run focused tests and verify GREEN**

Run the command from Step 2. Expected: all `ProductPricingScriptTests` pass with zero unsafe clicks.

- [ ] **Step 5: Commit the parser behavior**

```powershell
git add tests\ScheduledOrderHelper.Tests\Browser\run-product-properties-dom.cjs tests\ScheduledOrderHelper.Tests\Browser\ProductPricingScriptTests.cs src\ScheduledOrderHelper.App\Browser\Scripts\product-page.js
git commit -m "fix: read main displayed product price"
```

### Task 2: Preserve the starting-price indication

**Files:**
- Modify: `src/ScheduledOrderHelper.App/Browser/ProductPricingModels.cs`
- Modify: `src/ScheduledOrderHelper.App/Browser/Scripts/product-page.js`
- Modify: `src/ScheduledOrderHelper.App/Services/ProductPriceCoordinator.cs`
- Modify: `src/ScheduledOrderHelper.App/ViewModels/MainWindowViewModel.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Browser/ProductPricingScriptTests.cs`
- Modify: `tests/ScheduledOrderHelper.Tests/Services/ProductPriceCoordinatorTests.cs`

**Interfaces:**
- Produces: `ProductPriceResult(decimal UnitPrice, IReadOnlyList<ProductPropertySelection> SelectedProperties, bool IsStartingPrice = false)`.
- Consumes: `MainWindowViewModel.TryApplyResolvedPrice(long version, decimal unitPrice, ProductPriceSource source, bool isStartingPrice = false)`.

- [ ] **Step 1: Write failing propagation tests**

Assert the split-node browser result exposes `IsStartingPrice == true`. Add a coordinator test returning `new ProductPriceResult(3799m, selections, true)` and assert `MaximumAmount == 3799m` plus a hint that explicitly contains `起`.

- [ ] **Step 2: Run focused tests and verify RED**

Run:

```powershell
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj --filter "FullyQualifiedName~ProductPricingScriptTests|FullyQualifiedName~ProductPriceCoordinatorTests"
```

Expected: compilation or assertion failure because the starting-price flag is not yet part of the result/view-model contract.

- [ ] **Step 3: Implement minimal flag propagation**

Add the optional `IsStartingPrice` record parameter, return `isStartingPrice` from JavaScript, pass it through `ProductPriceCoordinator`, and store it in the view model. For an exact resolved starting price, expose the hint `按所选属性组合展示价（起）计算，确认订单金额不得超过此上限`; otherwise retain existing hint behavior. Reset the flag when a new resolution starts or displayed-price fallback is applied.

- [ ] **Step 4: Run focused tests and verify GREEN**

Run the command from Step 2. Expected: all selected tests pass.

- [ ] **Step 5: Run full verification**

Run:

```powershell
dotnet build ScheduledOrderHelper.sln -c Release --no-restore
dotnet test tests\ScheduledOrderHelper.Tests\ScheduledOrderHelper.Tests.csproj -c Release --no-build --logger "console;verbosity=minimal"
git diff --check
```

Expected: build exit code 0, all tests pass, and `git diff --check` reports no whitespace errors.

- [ ] **Step 6: Commit flag propagation**

```powershell
git add src\ScheduledOrderHelper.App\Browser\ProductPricingModels.cs src\ScheduledOrderHelper.App\Browser\Scripts\product-page.js src\ScheduledOrderHelper.App\Services\ProductPriceCoordinator.cs src\ScheduledOrderHelper.App\ViewModels\MainWindowViewModel.cs tests\ScheduledOrderHelper.Tests\Browser\ProductPricingScriptTests.cs tests\ScheduledOrderHelper.Tests\Services\ProductPriceCoordinatorTests.cs
git commit -m "feat: mark starting displayed prices"
```
