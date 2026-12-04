(() => {
  delete window.__scheduledOrderInput;

  const normalizeText = value => (value || "").replace(/\s+/g, " ").trim();
  const isAllowedHost = host => host === "taobao.com" || host.endsWith(".taobao.com");
  const isLoginContinuation = url =>
    url.hostname === "login.taobao.com" ||
    url.hostname.endsWith(".login.taobao.com") ||
    url.hostname === "passport.taobao.com" ||
    url.hostname.endsWith(".passport.taobao.com") ||
    url.pathname.toLowerCase().includes("/havanaone/login/");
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
  const tableColumnText = (row, columnIndex, excludedSelector = "") => {
    const cells = [...row.querySelectorAll(`[data-next-table-col="${columnIndex}"]`)].filter(isVisible);
    if (cells.length !== 1) return "";
    const copy = cells[0].cloneNode(true);
    if (excludedSelector) copy.querySelectorAll(excludedSelector).forEach(element => element.remove());
    return normalizeText(copy.textContent);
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
  const diagnostics = () => {
    const markers = [...document.querySelectorAll("[class]")]
      .filter(isVisible)
      .filter(element => /address|receiver|deliver/i.test(String(element.className || "")))
      .map(element => `${element.tagName.toLowerCase()}.${String(element.className || "").split(/\s+/).filter(Boolean).slice(0, 2).join(".")}`)
      .filter((value, index, values) => values.indexOf(value) === index)
      .slice(0, 12);
    const iframeOrigins = [...document.querySelectorAll("iframe")]
      .map(frame => {
        try {
          const frameUrl = new URL(frame.src, window.location.href);
          return `${frameUrl.hostname}${frameUrl.pathname}`;
        } catch {
          return "invalid";
        }
      })
      .slice(0, 4);
    return `页面=${window.location.hostname}${window.location.pathname};结构=${markers.join(",") || "0"};iframe=${iframeOrigins.join(",") || "0"}`;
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
    if (isLoginContinuation(url)) {
      return {
        ok: false,
        data: null,
        error: { kind: "loginRequired", message: "请在右侧完成地址页登录。" }
      };
    }

    const cards = [...new Set([...document.querySelectorAll(
      "[data-address-card], [data-address-item], [class*='AddressItem'], [class*='addressItem'], [class*='address-item'], tbody tr.next-table-row, tbody tr[data-next-table-row]")])]
      .filter(isVisible);
    if (cards.length === 0) {
      return {
        ok: false,
        data: null,
        error: { kind: "ambiguous", message: `未找到可见的收货地址数据（${diagnostics()}）。` }
      };
    }

    const parseSummary = card => {
      const explicitSummary = normalizeText(card.getAttribute("data-address-summary"));
      if (explicitSummary) return explicitSummary;

      const fields = card.matches("tr")
        ? [
            tableColumnText(card, 0),
            tableColumnText(card, 1),
            tableColumnText(card, 2),
            tableColumnText(card, 3, ".address-tag-label")
          ]
        : [
            firstUniqueText(card, "[data-recipient], [class*='Recipient'], [class*='recipient'], [class*='Consignee'], [class*='consignee']"),
            firstUniqueText(card, "[data-phone], [class*='Phone'], [class*='phone'], [class*='Mobile'], [class*='mobile']"),
            firstUniqueText(card, "[data-region], [class*='Region'], [class*='region'], [class*='Area'], [class*='area']"),
            firstUniqueText(card, "[data-address-detail], [class*='AddressDetail'], [class*='addressDetail'], [class*='detail']")
          ];
      return fields.every(Boolean) ? fields.join(" / ") : "";
    };
    const addresses = [...new Set(cards.map(parseSummary).filter(Boolean))];
    if (addresses.length === 0) {
      return {
        ok: false,
        data: null,
        error: { kind: "ambiguous", message: `未找到完整的收货地址数据（${diagnostics()}）。` }
      };
    }

    return {
      ok: true,
      data: { summary: addresses[0], addresses },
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
