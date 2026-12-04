(() => {
  const input = window.__scheduledOrderInput;
  delete window.__scheduledOrderInput;

  const normalizeText = value => (value || "").replace(/\s+/g, " ").trim();
  const normalizePropertyLabel = value => normalizeText(value)
    .replace(/切换大图模式/g, "")
    .trim();
  const parseMoney = value => {
    const match = normalizeText(value).replace(/[,，]/g, "").match(/[¥￥]?\s*(\d+(?:\.\d{1,2})?)/);
    return match ? Number(match[1]) : null;
  };
  const parseSaleTime = value => {
    const match = normalizeText(value).match(/(20\d{2})[-/.年](\d{1,2})[-/.月](\d{1,2})日?\s+(\d{1,2}):(\d{2})/);
    if (!match) return null;
    const [, year, month, day, hour, minute] = match;
    const iso = `${year}-${month.padStart(2, "0")}-${day.padStart(2, "0")}T${hour.padStart(2, "0")}:${minute}:00+08:00`;
    const parsed = new Date(iso);
    return Number.isNaN(parsed.valueOf()) ? null : parsed.toISOString();
  };
  const isVisible = element => {
    if (!element || element.hidden || element.getAttribute("aria-hidden") === "true") return false;
    const style = window.getComputedStyle(element);
    return style.display !== "none" && style.visibility !== "hidden" && style.opacity !== "0";
  };
  const uniqueElements = selector => [...new Set([...document.querySelectorAll(selector)])].filter(isVisible);
  const isFloatingRegion = element => {
    for (let current = element; current && current !== document.documentElement; current = current.parentElement) {
      const style = window.getComputedStyle(current);
      const marker = normalizeText(`${current.className || ""} ${current.getAttribute("role") || ""}`);
      if (style.position === "fixed" ||
          current.hasAttribute("data-floating-sku") ||
          /dialog|modal|drawer/i.test(marker)) {
        return true;
      }
    }
    return false;
  };
  const buyButtonSelector = "button, [role='button'], [data-buy-now], a, div, span";
  const quantityInputSelector = "[data-quantity], input[type='number'], input[name*='quantity'], input[name*='amount'], input[class*='countValue--']";
  const quantityControlSelector = `${quantityInputSelector}, [class*='quantityLine--'], [class*='quantityWrap--'], [class*='quantityInput--']`;
  const groupSelector = "[data-property-group], [data-prop-group], [class*='SkuItem--'], [class*='skuItem--'], [class*='PropertyItem'], [class*='propertyItem']";
  const optionSelector = "[data-property-option], [data-sku-id], [data-value], [role='radio'], [role='option'], [class*='valueItem--'], button";
  const purchaseActionPattern = /^(立即购买|马上抢|立即抢购|立即抢)(?:\s|$)/;
  const isDisabledPurchaseAction = (element, root) => {
    for (let current = element; current && current !== root.parentElement; current = current.parentElement) {
      if (current.disabled === true ||
          current.getAttribute("aria-disabled") === "true" ||
          /disabled|sold.?out/i.test(String(current.className || ""))) {
        return true;
      }
      if (current === root) break;
    }
    return false;
  };
  const findBuyButtons = root => {
    const candidates = [...root.querySelectorAll(buyButtonSelector)]
      .filter(isVisible)
      .filter(element => !isFloatingRegion(element))
      .filter(element => !isDisabledPurchaseAction(element, root))
      .filter(element => element.closest(groupSelector) === null || element.hasAttribute("data-buy-now"))
      .filter(element =>
        purchaseActionPattern.test(normalizeText(element.textContent)) ||
        element.hasAttribute("data-buy-now"));
    return candidates.filter(candidate =>
      !candidates.some(other => other !== candidate && candidate.contains(other)));
  };
  const getPropertyGroupElements = root => [...root.querySelectorAll(groupSelector)]
    .filter(isVisible)
    .filter(element => !isFloatingRegion(element))
    .filter(element => !/skuItemClip/i.test(String(element.className || "")))
    .filter(element => element.querySelector(optionSelector) !== null);
  const findQuantitySignals = root => {
    const controls = [...root.querySelectorAll(quantityControlSelector)].filter(isVisible);
    const labels = [...root.querySelectorAll("div, span, label")]
      .filter(isVisible)
      .filter(element => normalizeText(element.textContent) === "数量");
    return [...new Set([...controls, ...labels])].filter(element => !isFloatingRegion(element));
  };
  const lowestCommonAncestor = elements => {
    if (elements.length === 0) return null;
    let candidate = elements[0];
    while (candidate && candidate !== document.documentElement) {
      if (elements.every(element => element === candidate || candidate.contains(element))) return candidate;
      candidate = candidate.parentElement;
    }
    return null;
  };
  const isReadablePurchaseRegion = region =>
    isVisible(region) &&
    !isFloatingRegion(region) &&
    region !== document.body &&
    getPropertyGroupElements(document).length > 0 &&
    findQuantitySignals(region).length > 0;
  const hasPropertyControls = root =>
    root.querySelector(groupSelector) !== null ||
    root.querySelector("[data-property-option], [data-sku-id], [role='radio'], [role='option']") !== null;
  const isPurchaseRegion = region =>
    isVisible(region) &&
    !isFloatingRegion(region) &&
    region.querySelector(quantityControlSelector) !== null &&
    findBuyButtons(region).length === 1 &&
    hasPropertyControls(document);
  const describeElement = element => {
    if (!element) return "none";
    const classNames = String(element.className || "").split(/\s+/).filter(Boolean).slice(0, 2).join(".");
    return `${element.tagName.toLowerCase()}${classNames ? `.${classNames}` : ""}${element.getAttribute("role") ? `[role=${element.getAttribute("role")}]` : ""}`;
  };
  const isReferencePrice = (element, boundary) => {
    for (let current = element; current && current !== boundary.parentElement; current = current.parentElement) {
      const marker = normalizeText(`${current.className || ""} ${current.getAttribute("data-price-type") || ""}`);
      const style = window.getComputedStyle(current);
      if (/original|originPrice|oldPrice|marketPrice|referencePrice|comparePrice|line.?through|deletePrice/i.test(marker) ||
          /line-through/i.test(`${style.textDecoration || ""} ${style.textDecorationLine || ""}`)) {
        return true;
      }
      if (current === boundary) break;
    }
    return false;
  };
  const isBeforeNode = (candidate, boundary) =>
    Boolean(candidate.compareDocumentPosition(boundary) & window.Node.DOCUMENT_POSITION_FOLLOWING);
  const collectMainDisplayedPrices = region => {
    const selector = "[data-price], [class*='Price'], [class*='price']";
    const candidates = [...region.querySelectorAll(selector)]
      .filter(isVisible)
      .filter(element => !isReferencePrice(element, region))
      .map(element => ({
        element,
        text: normalizeText(element.textContent),
        value: parseMoney(element.textContent),
        isStartingPrice: /起/.test(normalizeText(element.textContent))
      }))
      .filter(candidate => /[¥￥]/.test(candidate.text))
      .filter(candidate => candidate.value !== null && candidate.value > 0);
    const firstPropertyGroup = getPropertyGroupElements(region)[0] || null;
    const candidatesAboveProperties = firstPropertyGroup
      ? candidates.filter(candidate => isBeforeNode(candidate.element, firstPropertyGroup))
      : [];
    const positionedCandidates = candidatesAboveProperties.length > 0 ? candidatesAboveProperties : candidates;
    return positionedCandidates.filter(candidate =>
      !positionedCandidates.some(other =>
        other !== candidate &&
        candidate.value === other.value &&
        candidate.element.contains(other.element)));
  };
  const findMainDisplayedPriceRegion = propertyRegion => {
    for (let current = propertyRegion;
         current && current !== document.body && current !== document.documentElement;
         current = current.parentElement) {
      const firstPropertyGroup = getPropertyGroupElements(current)[0] || null;
      if (!firstPropertyGroup) continue;
      const hasMainPriceAboveProperties = collectMainDisplayedPrices(current)
        .some(candidate => isBeforeNode(candidate.element, firstPropertyGroup));
      if (hasMainPriceAboveProperties) return current;
    }
    return null;
  };
  const mainPurchaseDiagnostics = () => {
    const semanticBuyElements = [...document.querySelectorAll("button, [role='button'], a, div, span")]
      .filter(isVisible)
      .filter(element => /^(立即购买|马上抢|立即抢购)$/.test(normalizeText(element.textContent)))
      .slice(0, 4)
      .map(describeElement);
    const quantityLabels = [...document.querySelectorAll("div, span, label")]
      .filter(isVisible)
      .filter(element => normalizeText(element.textContent) === "数量")
      .slice(0, 3)
      .map(element => describeElement(element.parentElement));
    const groups = getPropertyGroupElements(document).slice(0, 4).map(describeElement);
    return `购买元素=${semanticBuyElements.join(",") || "0"};属性组=${groups.join(",") || "0"};数量控件=${uniqueElements(quantityControlSelector).length};数量标签父级=${quantityLabels.join(",") || "0"};iframe=${document.querySelectorAll("iframe").length}`;
  };
  const classifyEmptyPurchasePage = () => {
    const url = new URL(window.location.href);
    const pageText = normalizeText(document.body?.innerText || document.body?.textContent);
    if (url.hostname === "login.taobao.com" ||
        url.hostname.endsWith(".login.taobao.com") ||
        url.hostname === "passport.taobao.com" ||
        url.hostname.endsWith(".passport.taobao.com") ||
        url.pathname.toLowerCase().includes("/havanaone/login/")) {
      return { kind: "loginRequired", message: "淘宝登录已失效，请重新登录。" };
    }
    if (/访问过于频繁|安全验证|风险验证|滑块验证|验证码|账号存在风险/.test(pageText) ||
        /punish|captcha|risk|secverify/i.test(`${url.hostname}${url.pathname}`)) {
      return { kind: "riskControl", message: "淘宝页面要求完成安全或风控验证。" };
    }
    return {
      kind: "navigation",
      message: `商品页购买区域尚未加载完成（页面=${url.hostname}${url.pathname}；${mainPurchaseDiagnostics()}）。`
    };
  };
  const findMainPurchaseRegion = (requireBuyButton = false) => {
    if (!requireBuyButton) {
      const readableExplicit = uniqueElements("[data-main-purchase], [data-purchase-panel], [class*='PurchasePanel'], [class*='purchasePanel']")
        .filter(isReadablePurchaseRegion);
      const pageGroups = getPropertyGroupElements(document);
      const readableDerived = findQuantitySignals(document)
        .map(signal => lowestCommonAncestor([...pageGroups, signal]))
        .filter(isReadablePurchaseRegion);
      const readable = [...new Set([...readableExplicit, ...readableDerived])];
      if (readable.length === 1) return { ok: true, region: readable[0], message: "" };
      if (readable.length > 1) {
        const mostSpecific = readable.filter(candidate =>
          !readable.some(other => other !== candidate && candidate.contains(other)));
        if (mostSpecific.length === 1) return { ok: true, region: mostSpecific[0], message: "" };
        return { ok: false, region: null, message: "检测到多个商品主购买区域。" };
      }

      const identitySelector = "[data-title], h1, [class*='Title'], [class*='title'], [data-price], [class*='Price'], [class*='price']";
      const quantityAnchors = findQuantitySignals(document)
        .map(signal => {
          for (let current = signal; current && current !== document.body; current = current.parentElement) {
            if (isReadablePurchaseRegion(current) && current.querySelector(identitySelector) !== null) {
              return current;
            }
          }
          return null;
        })
        .filter(Boolean);
      const uniqueQuantityAnchors = [...new Set(quantityAnchors)];
      if (uniqueQuantityAnchors.length === 1) {
        return { ok: true, region: uniqueQuantityAnchors[0], message: "" };
      }
    }
    const explicit = uniqueElements("[data-main-purchase], [data-purchase-panel], [class*='PurchasePanel'], [class*='purchasePanel']")
      .filter(isPurchaseRegion);
    if (explicit.length === 1) return { ok: true, region: explicit[0], message: "" };
    if (explicit.length > 1) return { ok: false, region: null, message: "检测到多个商品主购买区域。" };

    const derived = [];
    for (const button of findBuyButtons(document)) {
      let current = button.parentElement;
      while (current && current !== document.documentElement) {
        if (isPurchaseRegion(current)) {
          derived.push(current);
          break;
        }
        current = current.parentElement;
      }
    }
    const unique = [...new Set(derived)];
    return unique.length === 1
      ? { ok: true, region: unique[0], message: "" }
      : { ok: false, region: null, message: unique.length === 0 ? `无法确认商品主购买区域（${mainPurchaseDiagnostics()}）。` : "检测到多个商品主购买区域。" };
  };
  const parsePropertyOption = element => {
    const text = normalizeText(element.getAttribute("aria-label") || element.textContent);
    const classText = normalizeText(element.className);
    return {
      id: element.dataset.propertyOption || element.dataset.skuId || element.dataset.value || element.getAttribute("value") || text,
      text,
      disabled: element.disabled === true ||
        element.getAttribute("aria-disabled") === "true" ||
        /disabled|sold.?out|售罄|无货|敬请期待/i.test(`${classText} ${text}`),
      selected: element.getAttribute("aria-checked") === "true" ||
        element.getAttribute("aria-selected") === "true" ||
        /selected|active/i.test(classText),
      element
    };
  };
  const collectPropertyGroups = region => {
    const scopedGroupElements = getPropertyGroupElements(region);
    const groupElements = scopedGroupElements.length > 0
      ? scopedGroupElements
      : getPropertyGroupElements(document);
    const groups = groupElements.map((group, index) => {
      const optionElements = [...group.querySelectorAll(optionSelector)]
        .filter(isVisible)
        .filter(element => !element.hasAttribute("data-buy-now"));
      const options = optionElements.map(parsePropertyOption).filter(option => option.id && option.text);
      const titleElements = [...group.querySelectorAll("[data-property-name], [data-name], dt, label, [class*='ItemLabel--'], [class*='Label'], [class*='label']")]
        .filter(isVisible);
      const titleValues = [...new Set(titleElements.map(element => normalizeText(element.textContent)).filter(Boolean))];
      const name = normalizePropertyLabel(group.dataset.propertyName || group.getAttribute("aria-label") || titleValues[0]);
      const key = normalizePropertyLabel(String(group.dataset.propertyGroup || group.dataset.propGroup || group.dataset.propertyId || name || `group-${index + 1}`));
      return { key, name, options };
    }).filter(group => group.name && group.options.length > 0);

    if (groups.length === 0) {
      const legacyOptions = [...region.querySelectorAll("[data-sku-id], [role='radio'], [role='option']")]
        .filter(isVisible)
        .map(parsePropertyOption)
        .filter(option => option.id && option.text);
      if (legacyOptions.length > 0) groups.push({ key: "sku", name: "规格", options: legacyOptions });
    }

    const duplicateKeys = new Set(groups.map(group => group.key)).size !== groups.length;
    const duplicateNames = new Set(groups.map(group => normalizeText(group.name))).size !== groups.length;
    const invalidGroup = groups.some(group =>
      new Set(group.options.map(option => `${option.id}\u0000${option.text}`)).size !== group.options.length);
    return duplicateKeys || duplicateNames || invalidGroup || groups.length === 0
      ? { ok: false, groups: [], message: "商品属性组缺失、重复或无法唯一确认。" }
      : { ok: true, groups, message: "" };
  };

  const collectDocument = () => {
    const main = findMainPurchaseRegion();
    if (!main.ok) return { contractError: main.message };
    const propertyResult = collectPropertyGroups(main.region);
    if (!propertyResult.ok) return { contractError: propertyResult.message };
    const titleElements = [...main.region.querySelectorAll("[data-title], h1, [class*='Title'], [class*='title']")].filter(isVisible);
    const titleValues = [...new Set(titleElements.map(element => normalizeText(element.textContent)).filter(Boolean))];
    const priceCandidates = collectMainDisplayedPrices(main.region);
    const priceValues = [...new Set(priceCandidates.map(candidate => candidate.value))];
    const timeElements = [...main.region.querySelectorAll("[data-sale-time], [class*='Time'], [class*='time']")].filter(isVisible);
    const timeValues = [...new Set(timeElements.map(element => normalizeText(element.textContent)).filter(value => /20\d{2}.*\d{1,2}:\d{2}/.test(value)))];
    const skuOptions = propertyResult.groups.flatMap(group => group.options);
    const pageText = normalizeText(document.body?.innerText);
    const explicitProductId = document.body?.dataset.productId || null;

    const buyButtons = findBuyButtons(main.region);
    const quantityInputs = [...main.region.querySelectorAll(quantityInputSelector)].filter(isVisible);
    return {
      url: window.location.href,
      productId: explicitProductId,
      title: titleValues[0] || "",
      priceText: priceValues.length === 1 ? String(priceValues[0]) : "",
      saleTimeText: timeValues.length === 1 ? timeValues[0] : "",
      soldOutText: /已售罄|暂时缺货|商品已下架/.test(pageText) ? pageText : "",
      skuOptions,
      propertyGroups: propertyResult.groups,
      buyButtonCount: buyButtons.length,
      buyButton: buyButtons.length === 1 ? buyButtons[0] : null,
      quantityInput: quantityInputs.length === 1 ? quantityInputs[0] : null,
      ambiguous: titleValues.length > 1 || priceValues.length > 1 || timeValues.length > 1
    };
  };

  try {
    const source = input?.fixture || collectDocument();
    if (source.contractError) {
      const hasPurchaseSignals = getPropertyGroupElements(document).length > 0 ||
        findQuantitySignals(document).length > 0 ||
        findBuyButtons(document).length > 0 ||
        document.querySelectorAll("iframe").length > 0;
      if (!hasPurchaseSignals) {
        const failure = classifyEmptyPurchasePage();
        return { ok: false, data: null, error: failure };
      }
      return { ok: false, data: null, error: { kind: "ambiguous", message: source.contractError } };
    }
    const url = new URL(source.url || window.location.href);
    const productId = String(source.productId || url.searchParams.get("id") || "");
    if (!/^\d+$/.test(productId)) {
      return {
        ok: false,
        data: null,
        error: { kind: "ambiguous", message: "无法从当前商品页确认商品 ID。" }
      };
    }

    const skuOptions = (source.skuOptions || []).map(option => ({
      id: String(option.id || ""),
      text: normalizeText(option.text),
      disabled: option.disabled === true,
      selected: option.selected === true,
      element: option.element || null
    })).filter(option => option.id && option.text);
    const duplicateSku = new Set(skuOptions.map(option => `${option.id}\u0000${option.text}`)).size !== skuOptions.length;
    const propertyGroups = (source.propertyGroups || []).map(group => ({
      key: String(group.key || ""),
      name: normalizeText(group.name),
      options: (group.options || []).map(option => ({
        id: String(option.id || ""),
        text: normalizeText(option.text),
        disabled: option.disabled === true,
        selected: option.selected === true
      })).filter(option => option.id && option.text)
    })).filter(group => group.key && group.name && group.options.length > 0);
    const saleTimeText = normalizeText(source.saleTimeText);
    const soldOut = /已售罄|暂时缺货|商品已下架/.test(normalizeText(source.soldOutText)) ||
      (skuOptions.length > 0 && skuOptions.every(option => option.disabled));

    if (input?.action === "resolvePrice") {
      const request = input.request || {};
      const requestedProperties = Array.isArray(request.propertySelections) ? request.propertySelections : [];
      const normalizedPath = requestedProperties.map(selection => ({
        groupKey: String(selection.groupKey || ""),
        groupName: normalizeText(selection.groupName),
        optionId: String(selection.optionId || ""),
        optionText: normalizeText(selection.optionText)
      }));
      const failPrice = message => ({
        ok: false,
        data: null,
        error: { kind: "ambiguous", message }
      });
      const readPricingPath = () => {
        const main = findMainPurchaseRegion(false);
        if (!main.ok) return { ok: false, region: null, groups: [], message: main.message };
        const grouped = collectPropertyGroups(main.region);
        if (!grouped.ok) return { ok: false, region: null, groups: [], message: grouped.message };
        return { ok: true, region: main.region, groups: grouped.groups, message: "" };
      };

      if (String(request.productId || "") !== productId ||
          normalizedPath.length === 0 ||
          normalizedPath.some(selection =>
            !selection.groupKey || !selection.groupName || !selection.optionId || !selection.optionText)) {
        return failPrice("无法唯一确认商品和属性路径。");
      }

      const selectedProperties = [];
      for (let index = 0; index < normalizedPath.length; index++) {
        const requested = normalizedPath[index];
        const snapshot = readPricingPath();
        if (!snapshot.ok || snapshot.groups.length !== normalizedPath.length) {
          return failPrice(snapshot.message || "商品属性组数量与价格请求不一致。");
        }
        const group = snapshot.groups[index];
        if (normalizePropertyLabel(group.name) !== normalizePropertyLabel(requested.groupName)) {
          return failPrice("商品属性组顺序或标识与价格请求不一致。");
        }
        const matches = group.options.filter(option =>
          option.id === requested.optionId && normalizeText(option.text) === requested.optionText);
        if (matches.length !== 1 || matches[0].disabled) {
          return failPrice("价格请求包含不可用或无法唯一定位的商品属性。");
        }
        if (!matches[0].selected) matches[0].element.click();

        const verified = readPricingPath();
        if (!verified.ok || verified.groups.length !== normalizedPath.length) {
          return failPrice(verified.message || "选择属性后无法重新确认价格区域。");
        }
        const verifiedGroup = verified.groups[index];
        const verifiedTargets = verifiedGroup.options.filter(option =>
          option.id === requested.optionId &&
          normalizeText(option.text) === requested.optionText &&
          option.selected);
        if (normalizePropertyLabel(verifiedGroup.name) !== normalizePropertyLabel(requested.groupName) ||
            verifiedTargets.length !== 1) {
          return failPrice("选择属性后页面没有唯一选中价格请求选项。");
        }
        selectedProperties.push(requested);
      }

      const finalSnapshot = readPricingPath();
      if (!finalSnapshot.ok) return failPrice(finalSnapshot.message);
      const priceRegion = findMainDisplayedPriceRegion(finalSnapshot.region);
      const priceCandidates = priceRegion ? collectMainDisplayedPrices(priceRegion) : [];
      const priceValues = [...new Set(priceCandidates.map(candidate => candidate.value))];
      if (priceValues.length !== 1) {
        const diagnostic = priceCandidates
          .slice(0, 12)
          .map(candidate => `${describeElement(candidate.element)}:${candidate.value}`)
          .join(",");
        return failPrice(`无法唯一确认所选属性组合的单价（价格候选=${diagnostic || "0"}）。`);
      }

      return {
        ok: true,
        data: {
          unitPrice: priceValues[0],
          selectedProperties,
          isStartingPrice: priceCandidates.some(candidate => candidate.isStartingPrice)
        },
        error: null
      };
    }

    if (input?.action === "beginPurchase") {
      const task = input.task || {};
      const requestedProperties = Array.isArray(task.propertySelections) ? task.propertySelections : [];
      if (requestedProperties.length > 0) {
        const readPath = () => {
          const main = findMainPurchaseRegion(false);
          if (!main.ok) return { ok: false, message: main.message };
          const grouped = collectPropertyGroups(main.region);
          if (!grouped.ok) return { ok: false, message: grouped.message };
          return { ok: true, region: main.region, groups: grouped.groups, message: "" };
        };
        const failPath = message => ({
          ok: false,
          data: null,
          error: { kind: "ambiguous", message }
        });
        const normalizedPath = requestedProperties.map(selection => ({
          groupKey: String(selection.groupKey || ""),
          groupName: normalizeText(selection.groupName),
          optionId: String(selection.optionId || ""),
          optionText: normalizeText(selection.optionText)
        }));
        const quantity = Number(task.quantity);
        if (String(task.productId || "") !== productId ||
            normalizedPath.some(selection => !selection.groupKey || !selection.groupName || !selection.optionId || !selection.optionText) ||
            !Number.isInteger(quantity) || quantity < 1 || soldOut ||
            window.__scheduledOrderPurchaseConsumed === true) {
          return failPath("无法唯一确认商品、属性路径和数量。");
        }

        const selectionSignature = JSON.stringify({ productId, normalizedPath });
        if (window.__scheduledOrderSelectionMemory?.signature !== selectionSignature) {
          window.__scheduledOrderSelectionMemory = { signature: selectionSignature, clickedKeys: [] };
        }
        const selectionMemory = window.__scheduledOrderSelectionMemory;

        const selectedProperties = [];
        for (let index = 0; index < normalizedPath.length; index++) {
          const requested = normalizedPath[index];
          const snapshot = readPath();
          if (!snapshot.ok || snapshot.groups.length !== normalizedPath.length) {
            return failPath(snapshot.message || "商品属性组数量与已确认任务不一致。");
          }
          const group = snapshot.groups[index];
          if (normalizePropertyLabel(group.name) !== normalizePropertyLabel(requested.groupName)) {
            return failPath("商品属性组顺序或标识与已确认任务不一致。");
          }
          const matches = group.options.filter(option =>
            option.id === requested.optionId && normalizeText(option.text) === requested.optionText);
          if (matches.length !== 1) return failPath("无法唯一定位已确认的商品属性选项。");
          const target = matches[0];
          if (target.disabled) {
            return {
              ok: true,
              data: {
                clicked: false,
                selectedSkuId: String(task.skuId || ""),
                quantity,
                selectedProperties,
                waitReason: "optionUnavailable"
              },
              error: null
            };
          }
          const selectionKey = `${index}\u0000${requested.groupKey}\u0000${requested.optionId}\u0000${requested.optionText}`;
          if (!target.selected && selectionMemory.clickedKeys.includes(selectionKey)) {
            selectedProperties.push(requested);
            continue;
          }
          if (!target.selected) target.element.click();

          const verified = readPath();
          if (!verified.ok || verified.groups.length !== normalizedPath.length) {
            return {
              ok: true,
              data: {
                clicked: false,
                selectedSkuId: String(task.skuId || ""),
                quantity,
                selectedProperties,
                waitReason: "selectionUpdating"
              },
              error: null
            };
          }
          const verifiedGroup = verified.groups[index];
          const verifiedTargets = verifiedGroup.options.filter(option =>
            option.id === requested.optionId && normalizeText(option.text) === requested.optionText && option.selected);
          if (normalizePropertyLabel(verifiedGroup.name) !== normalizePropertyLabel(requested.groupName) ||
              verifiedTargets.length > 1) {
            return failPath("点击属性后页面没有唯一选中已确认选项。");
          }
          if (verifiedTargets.length === 0) {
            if (!selectionMemory.clickedKeys.includes(selectionKey)) {
              selectionMemory.clickedKeys.push(selectionKey);
            }
            return {
              ok: true,
              data: {
                clicked: false,
                selectedSkuId: String(task.skuId || ""),
                quantity,
                selectedProperties,
                waitReason: "selectionUpdating"
              },
              error: null
            };
          }
          selectedProperties.push(requested);
        }

        const finalSource = collectDocument();
        if (finalSource.contractError || Number(finalSource.buyButtonCount) > 1) {
          return failPath(finalSource.contractError || "无法唯一确认主购买区域的立即购买按钮。");
        }
        if (Number(finalSource.buyButtonCount) === 0) {
          return {
            ok: true,
            data: {
              clicked: false,
              selectedSkuId: String(task.skuId || ""),
              quantity,
              selectedProperties,
              waitReason: "buyButtonUnavailable"
            },
            error: null
          };
        }
        if (finalSource.quantityInput) {
          finalSource.quantityInput.value = String(quantity);
          finalSource.quantityInput.dispatchEvent(new Event("input", { bubbles: true }));
          finalSource.quantityInput.dispatchEvent(new Event("change", { bubbles: true }));
        } else if (quantity !== 1) {
          return failPath("无法确认商品数量输入框。");
        }

        window.__scheduledOrderPurchaseConsumed = true;
        finalSource.buyButton.click();
        return {
          ok: true,
          data: {
            clicked: true,
            selectedSkuId: String(task.skuId || ""),
            quantity,
            selectedProperties
          },
          error: null
        };
      }

      const candidates = skuOptions.filter(option =>
        option.id === String(task.skuId || "") && option.text === normalizeText(task.skuText));
      const quantity = Number(task.quantity);
      if (String(task.productId || "") !== productId ||
          candidates.length !== 1 ||
          candidates[0].disabled ||
          !Number.isInteger(quantity) ||
          quantity < 1 ||
          soldOut ||
          Number(source.buyButtonCount) > 1 ||
          window.__scheduledOrderPurchaseConsumed === true) {
        return {
          ok: false,
          data: null,
          error: { kind: "ambiguous", message: "无法唯一确认商品、SKU、数量和立即购买按钮。" }
        };
      }

      const chosen = candidates[0];
      if (Number(source.buyButtonCount) === 0) {
        return {
          ok: true,
          data: { clicked: false, selectedSkuId: chosen.id, quantity, waitReason: "buyButtonUnavailable" },
          error: null
        };
      }
      if (!chosen.selected && chosen.element) chosen.element.click();
      if (source.quantityInput) {
        source.quantityInput.value = String(quantity);
        source.quantityInput.dispatchEvent(new Event("input", { bubbles: true }));
        source.quantityInput.dispatchEvent(new Event("change", { bubbles: true }));
      } else if (quantity !== 1) {
        return {
          ok: false,
          data: null,
          error: { kind: "ambiguous", message: "无法确认商品数量输入框。" }
        };
      }

      window.__scheduledOrderPurchaseConsumed = true;
      if (source.buyButton) source.buyButton.click();
      return {
        ok: true,
        data: { clicked: true, selectedSkuId: chosen.id, quantity },
        error: null
      };
    }

    return {
      ok: true,
      data: {
        productId,
        title: normalizeText(source.title),
        price: parseMoney(source.priceText),
        soldOut,
        skuOptions: skuOptions.map(({ element, ...option }) => option),
        propertyGroups,
        selectedSkuId: skuOptions.find(option => option.selected)?.id || null,
        saleTimeText: saleTimeText || null,
        parsedSaleTime: saleTimeText ? parseSaleTime(saleTimeText) : null,
        ambiguous: source.ambiguous === true || duplicateSku
      },
      error: null
    };
  } catch (error) {
    return {
      ok: false,
      data: null,
      error: { kind: "ambiguous", message: `商品页解析失败：${error.message}` }
    };
  }
})();
