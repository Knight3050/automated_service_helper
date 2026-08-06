(() => {
  const input = window.__scheduledOrderInput || {};
  delete window.__scheduledOrderInput;
  const normalizeText = value => (value || "").replace(/\s+/g, " ").trim();
  const parseMoney = value => {
    const match = normalizeText(value).replace(/[,，]/g, "").match(/[¥￥]?\s*(\d+(?:\.\d{1,2})?)/);
    return match ? Number(match[1]) : null;
  };
  const isVisible = element => {
    if (!element || element.hidden || element.getAttribute("aria-hidden") === "true") return false;
    const style = window.getComputedStyle(element);
    return style.display !== "none" && style.visibility !== "hidden" && style.opacity !== "0";
  };
  const visibleElements = selector => [...new Set([...document.querySelectorAll(selector)])].filter(isVisible);
  const textOfOne = selector => {
    const values = [...new Set(visibleElements(selector).map(element => normalizeText(element.value || element.textContent)).filter(Boolean))];
    return { value: values.length === 1 ? values[0] : "", ambiguous: values.length > 1 };
  };
  const findSubmitButtons = () => visibleElements("button, [role='button'], [data-submit-order]")
    .filter(element => normalizeText(element.textContent) === "提交订单" || element.hasAttribute("data-submit-order"));

  const collectDocument = () => {
    const product = document.body?.dataset.productId || new URL(window.location.href).searchParams.get("id") || "";
    const sku = textOfOne("[data-sku], [class*='Sku'], [class*='sku']");
    const quantity = textOfOne("[data-quantity], input[name*='quantity'], input[name*='amount']");
    const amount = textOfOne("[data-order-amount], [class*='Pay'], [class*='pay']");
    const address = textOfOne("[data-address-summary], [class*='Address'], [class*='address']");
    const submitButtons = findSubmitButtons();
    return {
      productId: product,
      skuText: sku.value,
      quantity: Number.parseInt(quantity.value, 10),
      amountText: amount.value,
      addressSummary: address.value,
      submitButtonCount: submitButtons.length,
      canSubmit: submitButtons.length === 1 &&
        submitButtons[0].disabled !== true &&
        submitButtons[0].getAttribute("aria-disabled") !== "true",
      ambiguous: sku.ambiguous || quantity.ambiguous || amount.ambiguous || address.ambiguous || submitButtons.length !== 1,
      submitButton: submitButtons.length === 1 ? submitButtons[0] : null
    };
  };

  try {
    const source = input.fixture || collectDocument();
    if (input.action === "prepare") {
      const quantity = Number(source.quantity);
      const amount = parseMoney(source.amountText);
      const productId = String(source.productId || "");
      const skuText = normalizeText(source.skuText);
      const addressSummary = normalizeText(source.addressSummary);
      const incomplete = !/^\d+$/.test(productId) || !skuText || !Number.isInteger(quantity) || quantity < 1 || amount === null || !addressSummary;
      return {
        ok: true,
        data: {
          productId,
          skuText,
          quantity,
          amount,
          addressSummary,
          canSubmit: source.canSubmit === true && !incomplete,
          ambiguous: source.ambiguous === true || incomplete || Number(source.submitButtonCount) !== 1
        },
        error: null
      };
    }

    if (input.action === "submit") {
      if (window.__scheduledOrderSubmitConsumed === true) {
        return {
          ok: false,
          data: null,
          error: { kind: "ambiguous", message: "本轮提交令牌已经使用，禁止重复点击。" }
        };
      }
      if (Number(source.submitButtonCount) !== 1 || source.canSubmit !== true) {
        return {
          ok: false,
          data: null,
          error: { kind: "ambiguous", message: "无法唯一确认可用的提交订单按钮。" }
        };
      }

      window.__scheduledOrderSubmitConsumed = true;
      if (source.submitButton) source.submitButton.click();
      return {
        ok: true,
        data: {
          explicitlyAccepted: true,
          explicitFailure: false,
          failureKind: "none",
          message: "提交动作已发出，等待待付款订单核验。"
        },
        error: null
      };
    }

    return {
      ok: false,
      data: null,
      error: { kind: "unsupported", message: "不支持的确认订单页动作。" }
    };
  } catch (error) {
    return {
      ok: false,
      data: null,
      error: { kind: "ambiguous", message: `确认订单页解析失败：${error.message}` }
    };
  }
})();
