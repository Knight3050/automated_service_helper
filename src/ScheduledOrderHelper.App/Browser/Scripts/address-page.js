(() => {
  delete window.__scheduledOrderInput;

  const normalizeText = value => (value || "").replace(/\s+/g, " ").trim();
  const isAllowedHost = host => host === "taobao.com" || host.endsWith(".taobao.com");
  const isVisible = element => {
    if (!element || element.hidden || element.getAttribute("aria-hidden") === "true") return false;
    for (let current = element; current && current !== document.documentElement; current = current.parentElement) {
      if (current.hidden || current.getAttribute("aria-hidden") === "true") return false;
      const style = window.getComputedStyle(current);
      if (style.display === "none" || style.visibility === "hidden" || style.opacity === "0") return false;
    }
    return true;
  };
  const firstUniqueText = (root, selector) => {
    const values = [...new Set([...root.querySelectorAll(selector)]
      .filter(isVisible)
      .map(element => normalizeText(element.value || element.textContent))
      .filter(Boolean))];
    return values.length === 1 ? values[0] : "";
  };
  const isDefaultCard = card => {
    if (card.getAttribute("data-default-address") === "true" ||
        card.getAttribute("data-default") === "true" ||
        card.getAttribute("aria-label") === "默认地址") {
      return true;
    }
    return [...card.querySelectorAll("[data-default-address], [data-default], [class*='Default'], [class*='default'], span, label")]
      .filter(isVisible)
      .some(element =>
        element.getAttribute("data-default-address") === "true" ||
        element.getAttribute("data-default") === "true" ||
        normalizeText(element.textContent) === "默认地址");
  };

  try {
    const url = new URL(window.location.href);
    if (url.protocol !== "https:" || !isAllowedHost(url.hostname)) {
      return {
        ok: false,
        data: null,
        error: { kind: "unsupported", message: "当前页面不是受支持的淘宝收货地址页面。" }
      };
    }

    const cards = [...new Set([...document.querySelectorAll(
      "[data-address-card], [data-address-item], [class*='AddressItem'], [class*='addressItem'], [class*='address-item'], tr")])]
      .filter(isVisible);
    const defaults = cards.filter(isDefaultCard);
    if (defaults.length !== 1) {
      return {
        ok: false,
        data: null,
        error: { kind: "ambiguous", message: "无法唯一确认登录账号的默认收货地址。" }
      };
    }

    const card = defaults[0];
    const explicitSummary = normalizeText(card.getAttribute("data-address-summary"));
    const fields = [
      firstUniqueText(card, "[data-recipient], [class*='Recipient'], [class*='recipient'], [class*='Consignee'], [class*='consignee']"),
      firstUniqueText(card, "[data-phone], [class*='Phone'], [class*='phone'], [class*='Mobile'], [class*='mobile']"),
      firstUniqueText(card, "[data-region], [class*='Region'], [class*='region'], [class*='Area'], [class*='area']"),
      firstUniqueText(card, "[data-address-detail], [class*='AddressDetail'], [class*='addressDetail'], [class*='detail']")
    ].filter(Boolean);
    const summary = explicitSummary || fields.join(" / ");
    if (!summary || (!explicitSummary && fields.length < 3)) {
      return {
        ok: false,
        data: null,
        error: { kind: "ambiguous", message: "默认收货地址摘要缺失或无法唯一确认。" }
      };
    }

    return {
      ok: true,
      data: { summary },
      error: null
    };
  } catch (error) {
    return {
      ok: false,
      data: null,
      error: { kind: "ambiguous", message: "默认收货地址页面解析失败。" }
    };
  }
})();
