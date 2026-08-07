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
  const joinedText = (root, selector) => {
    if (!root) return { value: "", ambiguous: true };
    const values = [...root.querySelectorAll(selector)]
      .filter(isVisible)
      .map(element => normalizeText(element.value || element.textContent))
      .filter(Boolean);
    return { value: values.join(" / "), ambiguous: values.length === 0 };
  };
  const findSubmitButtons = () => visibleElements("button, [role='button'], [data-submit-order]")
    .filter(element => normalizeText(element.textContent) === "提交订单" || element.hasAttribute("data-submit-order"));

  const collectDocument = () => {
    const product = document.body?.dataset.productId || new URL(window.location.href).searchParams.get("id") || "";
    const itemScopes = visibleElements("[data-checkout-item], [class*='OrderItem'], [class*='order-item'], [class*='ItemInfo']");
    const itemRoot = itemScopes.length === 1 ? itemScopes[0] : itemScopes.length === 0 ? document.body : null;
    const sku = joinedText(itemRoot, "[data-property-text], [data-sku], [class*='Sku'], [class*='sku']");
    const quantity = itemRoot
      ? (() => {
          const values = [...new Set([...itemRoot.querySelectorAll("[data-quantity], input[name*='quantity'], input[name*='amount']")]
            .filter(isVisible).map(element => normalizeText(element.value || element.textContent)).filter(Boolean))];
          return { value: values.length === 1 ? values[0] : "", ambiguous: values.length !== 1 };
        })()
      : { value: "", ambiguous: true };
    const amount = itemRoot
      ? (() => {
          const values = [...new Set([...itemRoot.querySelectorAll("[data-order-amount], [class*='Pay'], [class*='pay']")]
            .filter(isVisible).map(element => normalizeText(element.value || element.textContent)).filter(Boolean))];
          return { value: values.length === 1 ? values[0] : "", ambiguous: values.length !== 1 };
        })()
      : { value: "", ambiguous: true };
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
      ambiguous: itemScopes.length > 1 || sku.ambiguous || quantity.ambiguous || amount.ambiguous || address.ambiguous || submitButtons.length !== 1,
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
          explicitlyAccepted: false,
          explicitFailure: false,
          failureKind: "none",
          message: "提交动作已发出，等待待付款订单核验。"
        },
        error: null
      };
    }

    if (input.action === "observe") {
      const pageText = input.fixture
        ? normalizeText(source.resultText)
        : normalizeText(document.body?.innerText || document.body?.textContent || "");
      const resultValues = input.fixture
        ? [normalizeText(source.resultText)].filter(Boolean)
        : [...new Set(visibleElements("[data-submit-result], [data-order-error], [role='alert'], [aria-live='assertive']")
            .map(element => normalizeText(element.innerText || element.textContent))
            .filter(Boolean))];
      const resultText = resultValues.length === 1 ? resultValues[0] : "";
      if (/验证码|安全验证|滑块/.test(pageText)) {
        return {
          ok: false,
          data: null,
          error: { kind: "captchaRequired", message: "提交后出现安全验证，需要用户处理。" }
        };
      }
      if (/订单|提交/.test(resultText) && /系统繁忙|请稍后重试|提交失败|网络异常/.test(resultText)) {
        return {
          ok: true,
          data: {
            explicitlyAccepted: false,
            explicitFailure: false,
            failureKind: "network",
            message: "平台显示网络或系统异常，无法确认订单是否已经创建。"
          },
          error: null
        };
      }
      if (/订单|提交|库存|商品/.test(resultText) && /库存不足|已售罄|商品已下架/.test(resultText)) {
        return {
          ok: true,
          data: {
            explicitlyAccepted: false,
            explicitFailure: true,
            failureKind: "soldOut",
            message: "平台明确显示商品无库存或已售罄。"
          },
          error: null
        };
      }
      const accepted = /订单提交成功|等待付款|立即付款|支付宝/.test(pageText);
      return {
        ok: true,
        data: {
          explicitlyAccepted: accepted,
          explicitFailure: false,
          failureKind: "none",
          message: accepted ? "已观察到付款或提交成功页面。" : "尚未观察到明确提交结果。"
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
