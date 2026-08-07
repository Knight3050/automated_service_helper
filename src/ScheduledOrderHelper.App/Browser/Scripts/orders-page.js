(() => {
  const input = window.__scheduledOrderInput || {};
  delete window.__scheduledOrderInput;
  const normalizeText = value => (value || "").replace(/\s+/g, " ").trim();
  const parseMoney = value => {
    const match = normalizeText(value).replace(/[,，]/g, "").match(/[¥￥]?\s*(\d+(?:\.\d{1,2})?)/);
    return match ? Number(match[1]) : null;
  };
  const parseQuantity = value => {
    const match = normalizeText(value).match(/\d+/);
    return match ? Number.parseInt(match[0], 10) : null;
  };
  const parseCreatedAt = value => {
    const match = normalizeText(value).match(/(20\d{2})[-/.年](\d{1,2})[-/.月](\d{1,2})日?\s+(\d{1,2}):(\d{2})/);
    if (!match) return null;
    const [, year, month, day, hour, minute] = match;
    const parsed = new Date(`${year}-${month.padStart(2, "0")}-${day.padStart(2, "0")}T${hour.padStart(2, "0")}:${minute}:00+08:00`);
    return Number.isNaN(parsed.valueOf()) ? null : parsed.toISOString();
  };
  const isVisible = element => {
    if (!element || element.hidden || element.getAttribute("aria-hidden") === "true") return false;
    const style = window.getComputedStyle(element);
    return style.display !== "none" && style.visibility !== "hidden" && style.opacity !== "0";
  };
  const firstText = (root, selector) => {
    const matches = [...root.querySelectorAll(selector)].filter(isVisible);
    const values = [...new Set(matches.map(element => normalizeText(element.value || element.textContent)).filter(Boolean))];
    return values.length === 1 ? values[0] : "";
  };
  const joinedText = (root, selector) => [...root.querySelectorAll(selector)]
    .filter(isVisible)
    .map(element => normalizeText(element.value || element.textContent))
    .filter(Boolean)
    .join(" / ");

  const collectDocument = () => [...document.querySelectorAll("[data-order-card], [class*='OrderItem'], [class*='order-item']")]
    .filter(isVisible)
    .map(card => {
      const productLinks = [...card.querySelectorAll("a[href*='item.htm'][href*='id='], [data-product-link]")].filter(isVisible);
      let productId = "";
      if (productLinks.length === 1) {
        try { productId = new URL(productLinks[0].href, window.location.href).searchParams.get("id") || ""; } catch { productId = ""; }
      }
      const cardText = normalizeText(card.textContent);
      const orderIdMatch = cardText.match(/订单号\s*[:：]?\s*(\d+)/);
      return {
        statusText: firstText(card, "[data-order-status], [class*='Status'], [class*='status']") || cardText,
        orderId: card.dataset.orderId || orderIdMatch?.[1] || "",
        productId,
        skuId: card.querySelector("[data-sku-id]")?.dataset.skuId || null,
        skuText: joinedText(card, "[data-property-text], [data-sku], [class*='Sku'], [class*='sku']") || null,
        quantityText: firstText(card, "[data-quantity], [class*='Quantity'], [class*='quantity']"),
        amountText: firstText(card, "[data-order-amount], [class*='Amount'], [class*='amount']"),
        createdAtText: card.dataset.createdAt || firstText(card, "[data-created-at], time")
      };
    });

  try {
    const rawOrders = input.fixture?.orders || collectDocument();
    const pending = rawOrders.filter(order => /待付款/.test(normalizeText(order.statusText)));
    const orders = pending.map(order => ({
      orderId: String(order.orderId || ""),
      productId: String(order.productId || ""),
      skuId: order.skuId ? String(order.skuId) : null,
      skuText: order.skuText ? normalizeText(order.skuText) : null,
      quantity: parseQuantity(order.quantityText),
      amount: parseMoney(order.amountText),
      createdAt: parseCreatedAt(order.createdAtText)
    }));

    if (orders.some(order => !order.orderId || !/^\d+$/.test(order.productId))) {
      return {
        ok: false,
        data: null,
        error: { kind: "ambiguous", message: "待付款订单卡片缺少订单号或商品 ID。" }
      };
    }

    return { ok: true, data: orders, error: null };
  } catch (error) {
    return {
      ok: false,
      data: null,
      error: { kind: "ambiguous", message: `待付款订单解析失败：${error.message}` }
    };
  }
})();
