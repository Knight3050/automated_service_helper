(() => {
  const input = window.__scheduledOrderInput;
  delete window.__scheduledOrderInput;

  const normalizeText = value => (value || "").replace(/\s+/g, " ").trim();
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

  const collectDocument = () => {
    const titleElements = uniqueElements("[data-title], h1, [class*='Title'], [class*='title']");
    const titleValues = [...new Set(titleElements.map(element => normalizeText(element.textContent)).filter(Boolean))];
    const priceElements = uniqueElements("[data-price], [class*='Price'], [class*='price']");
    const priceValues = [...new Set(priceElements.map(element => parseMoney(element.textContent)).filter(value => value !== null))];
    const timeElements = uniqueElements("[data-sale-time], [class*='Time'], [class*='time']");
    const timeValues = [...new Set(timeElements.map(element => normalizeText(element.textContent)).filter(value => /20\d{2}.*\d{1,2}:\d{2}/.test(value)))];
    const skuElements = uniqueElements("[data-sku-id], [role='radio'], [role='option'], [class*='Sku'] button, [class*='sku'] button");
    const skuOptions = skuElements.map(element => {
      const text = normalizeText(element.getAttribute("aria-label") || element.textContent);
      const classText = normalizeText(element.className);
      return {
        id: element.dataset.skuId || element.dataset.value || element.getAttribute("value") || text,
        text,
        disabled: element.disabled === true ||
          element.getAttribute("aria-disabled") === "true" ||
          /disabled|sold.?out|售罄|无货/i.test(`${classText} ${text}`),
        selected: element.getAttribute("aria-checked") === "true" ||
          element.getAttribute("aria-selected") === "true" ||
          /selected|active/i.test(classText),
        element
      };
    }).filter(option => option.id && option.text);
    const pageText = normalizeText(document.body?.innerText);
    const explicitProductId = document.body?.dataset.productId || null;

    const buyButtons = uniqueElements("button, [role='button'], [data-buy-now]")
      .filter(element => /^(立即购买|马上抢|立即抢购)$/.test(normalizeText(element.textContent)) || element.hasAttribute("data-buy-now"));
    const quantityInputs = uniqueElements("input[type='number'], input[name*='quantity'], input[name*='amount']");
    return {
      url: window.location.href,
      productId: explicitProductId,
      title: titleValues[0] || "",
      priceText: priceValues.length === 1 ? String(priceValues[0]) : "",
      saleTimeText: timeValues.length === 1 ? timeValues[0] : "",
      soldOutText: /已售罄|暂时缺货|商品已下架/.test(pageText) ? pageText : "",
      skuOptions,
      buyButtonCount: buyButtons.length,
      buyButton: buyButtons.length === 1 ? buyButtons[0] : null,
      quantityInput: quantityInputs.length === 1 ? quantityInputs[0] : null,
      ambiguous: titleValues.length > 1 || priceValues.length > 1 || timeValues.length > 1
    };
  };

  try {
    const source = input?.fixture || collectDocument();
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
    const saleTimeText = normalizeText(source.saleTimeText);
    const soldOut = /已售罄|暂时缺货|商品已下架/.test(normalizeText(source.soldOutText)) ||
      (skuOptions.length > 0 && skuOptions.every(option => option.disabled));

    if (input?.action === "beginPurchase") {
      const task = input.task || {};
      const candidates = skuOptions.filter(option =>
        option.id === String(task.skuId || "") && option.text === normalizeText(task.skuText));
      const quantity = Number(task.quantity);
      if (String(task.productId || "") !== productId ||
          candidates.length !== 1 ||
          candidates[0].disabled ||
          !Number.isInteger(quantity) ||
          quantity < 1 ||
          soldOut ||
          Number(source.buyButtonCount) !== 1 ||
          window.__scheduledOrderPurchaseConsumed === true) {
        return {
          ok: false,
          data: null,
          error: { kind: "ambiguous", message: "无法唯一确认商品、SKU、数量和立即购买按钮。" }
        };
      }

      const chosen = candidates[0];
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
