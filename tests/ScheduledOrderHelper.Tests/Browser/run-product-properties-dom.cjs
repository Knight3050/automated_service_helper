const fs = require("node:fs");
const { JSDOM } = require("jsdom");

const script = fs.readFileSync(process.argv[2], "utf8");
const html = fs.readFileSync(process.argv[3], "utf8");
const dom = new JSDOM(html, {
  url: "https://detail.tmall.com/item.htm?id=1046554919824",
  runScripts: "outside-only"
});
if (process.argv[4] === "duplicate-name") {
  const names = dom.window.document.querySelectorAll("[data-property-name]");
  names[1].textContent = names[0].textContent;
}
if (process.argv[4] === "control-text-name") {
  const name = dom.window.document.querySelector("[data-property-name]");
  const control = dom.window.document.createElement("span");
  control.textContent = "切换大图模式";
  name.append(control);
}
if (process.argv[4] === "portal-groups") {
  const panel = dom.window.document.querySelector("section");
  const portal = dom.window.document.createElement("div");
  portal.className = "skuPortal--Fixture";
  panel.after(portal);
  panel.querySelectorAll(":scope > [class*='skuItem--']").forEach(group => portal.append(group));
}
if (process.argv[4] === "pricing-exact" ||
    process.argv[4] === "pricing-ambiguous" ||
    process.argv[4] === "pricing-current-and-original" ||
    process.argv[4] === "pricing-disabled" ||
    process.argv[4] === "pricing-split-starting" ||
    process.argv[4] === "pricing-nested-duplicate" ||
    process.argv[4] === "pricing-below-property" ||
    process.argv[4] === "pricing-two-main" ||
    process.argv[4] === "pricing-sibling-region") {
  const clickOrder = [];
  let purchaseClicks = 0;
  let floatingClicks = 0;
  const vlog = dom.window.document.querySelector("[data-property-option='vlog']");
  const care2 = dom.window.document.querySelector("[data-property-option='care-2']");
  vlog.setAttribute("aria-checked", "false");
  care2.setAttribute("aria-checked", "false");
  vlog.addEventListener("click", () => {
    clickOrder.push("vlog");
    vlog.setAttribute("aria-checked", "true");
  });
  care2.addEventListener("click", () => {
    clickOrder.push("care-2");
    care2.setAttribute("aria-checked", "true");
    dom.window.document.querySelector("[data-price]").textContent = "¥399.00";
  });
  const firstGroup = dom.window.document.querySelector("[data-property-group]");
  const createSplitPrice = value => {
    const price = dom.window.document.createElement("div");
    price.className = "highlightPrice--asfw5V1e";
    price.innerHTML = `<span class="symbol--ZqZXkLDL">&#xFFE5;</span><span class="text--jyiUrkMu">${value}</span><span class="desc--kVa4z4pl">&#x8D77;</span>`;
    return price;
  };
  if (["pricing-split-starting", "pricing-nested-duplicate", "pricing-below-property", "pricing-two-main"].includes(process.argv[4])) {
    dom.window.document.querySelector("[data-price]").style.display = "none";
    const mainPrice = createSplitPrice("3799");
    if (process.argv[4] === "pricing-nested-duplicate") {
      const wrapper = dom.window.document.createElement("div");
      wrapper.className = "priceWrapper--Fixture";
      wrapper.append(mainPrice);
      firstGroup.before(wrapper);
    } else {
      firstGroup.before(mainPrice);
    }
    if (process.argv[4] === "pricing-below-property") {
      const secondary = dom.window.document.createElement("span");
      secondary.dataset.price = "";
      secondary.innerHTML = "&#xFFE5;4999";
      dom.window.document.querySelector("[data-property-group='plan']").after(secondary);
    }
    if (process.argv[4] === "pricing-two-main") firstGroup.before(createSplitPrice("3899"));
  }
  if (process.argv[4] === "pricing-sibling-region") {
    const main = dom.window.document.querySelector("[data-main-purchase]");
    main.removeAttribute("data-main-purchase");
    const oldPrice = main.querySelector("[data-price]");
    oldPrice.style.display = "none";
    const mainPrice = createSplitPrice("3799");
    const controls = dom.window.document.createElement("section");
    controls.className = "skuControls--Fixture";
    [...main.querySelectorAll("[data-property-group], [data-quantity], [data-buy-now]")]
      .forEach(element => controls.append(element));
    main.append(mainPrice, controls);
  }
  if (process.argv[4] === "pricing-ambiguous") {
    const duplicatePrice = dom.window.document.createElement("span");
    duplicatePrice.dataset.price = "";
    duplicatePrice.textContent = "¥499.00";
    firstGroup.before(duplicatePrice);
  }
  if (process.argv[4] === "pricing-current-and-original") {
    const originalPrice = dom.window.document.createElement("span");
    originalPrice.className = "originalPrice--Fixture";
    originalPrice.style.textDecoration = "line-through";
    originalPrice.textContent = "楼499.00";
    dom.window.document.querySelector("[data-main-purchase]").append(originalPrice);
  }
  dom.window.document.querySelector("[data-buy-now]").addEventListener("click", () => purchaseClicks++);
  dom.window.document.querySelector("[data-floating-sku] button").addEventListener("click", () => floatingClicks++);
  const disabled = process.argv[4] === "pricing-disabled";
  dom.window.__scheduledOrderInput = {
    action: "resolvePrice",
    request: {
      productId: "1046554919824",
      propertySelections: [
        {
          groupKey: "color",
          groupName: "颜色分类",
          optionId: disabled ? "pearl" : "vlog",
          optionText: disabled ? "标准套装 珠光白（敬请期待）" : "Vlog套装"
        },
        { groupKey: "plan", groupName: "套餐", optionId: "care-2", optionText: "随心换2年版" }
      ]
    }
  };
  const result = dom.window.eval(script);
  process.stdout.write(JSON.stringify({ result, clickOrder, purchaseClicks, floatingClicks }));
  process.exit(0);
}
if (process.argv[4] === "purchase-sequential") {
  const clickOrder = [];
  let purchaseClicks = 0;
  let floatingClicks = 0;
  const vlog = dom.window.document.querySelector("[data-property-option='vlog']");
  const care2 = dom.window.document.querySelector("[data-property-option='care-2']");
  care2.disabled = true;
  care2.setAttribute("aria-checked", "false");
  vlog.setAttribute("aria-checked", "false");
  vlog.addEventListener("click", () => {
    clickOrder.push("vlog");
    vlog.setAttribute("aria-checked", "true");
    care2.disabled = false;
  });
  care2.addEventListener("click", () => {
    clickOrder.push("care-2");
    care2.setAttribute("aria-checked", "true");
  });
  dom.window.document.querySelector("[data-buy-now]").addEventListener("click", () => purchaseClicks++);
  dom.window.document.querySelector("[data-floating-sku] button").addEventListener("click", () => floatingClicks++);
  dom.window.__scheduledOrderInput = {
    action: "beginPurchase",
    task: {
      productId: "1046554919824",
      quantity: 1,
      propertySelections: [
        { groupKey: "color", groupName: "颜色分类", optionId: "vlog", optionText: "Vlog套装" },
        { groupKey: "plan", groupName: "套餐", optionId: "care-2", optionText: "随心换2年版" }
      ]
    }
  };
  const result = dom.window.eval(script);
  process.stdout.write(JSON.stringify({ result, clickOrder, purchaseClicks, floatingClicks }));
  process.exit(0);
}
if (process.argv[4] === "purchase-delayed-selection") {
  const clickOrder = [];
  let purchaseClicks = 0;
  const vlog = dom.window.document.querySelector("[data-property-option='vlog']");
  const care2 = dom.window.document.querySelector("[data-property-option='care-2']");
  vlog.setAttribute("aria-checked", "false");
  care2.setAttribute("aria-checked", "false");
  vlog.addEventListener("click", () => clickOrder.push("vlog"));
  care2.addEventListener("click", () => clickOrder.push("care-2"));
  dom.window.document.querySelector("[data-buy-now]").addEventListener("click", () => purchaseClicks++);
  dom.window.__scheduledOrderInput = {
    action: "beginPurchase",
    task: {
      productId: "1046554919824",
      quantity: 1,
      propertySelections: [
        { groupKey: "color", groupName: "颜色分类", optionId: "vlog", optionText: "Vlog套装" },
        { groupKey: "plan", groupName: "套餐", optionId: "care-2", optionText: "随心换2年版" }
      ]
    }
  };
  const result = dom.window.eval(script);
  process.stdout.write(JSON.stringify({ result, clickOrder, purchaseClicks }));
  process.exit(0);
}
if (process.argv[4] === "purchase-unmarked-selection") {
  const clickOrder = [];
  let purchaseClicks = 0;
  const vlog = dom.window.document.querySelector("[data-property-option='vlog']");
  const care2 = dom.window.document.querySelector("[data-property-option='care-2']");
  vlog.setAttribute("aria-checked", "false");
  care2.setAttribute("aria-checked", "false");
  vlog.addEventListener("click", () => clickOrder.push("vlog"));
  care2.addEventListener("click", () => clickOrder.push("care-2"));
  dom.window.document.querySelector("[data-buy-now]").addEventListener("click", () => purchaseClicks++);
  const task = {
    productId: "1046554919824",
    quantity: 1,
    propertySelections: [
      { groupKey: "color", groupName: "颜色分类", optionId: "vlog", optionText: "Vlog套装" },
      { groupKey: "plan", groupName: "套餐", optionId: "care-2", optionText: "随心换2年版" }
    ]
  };
  const results = [];
  for (let attempt = 0; attempt < 3; attempt++) {
    dom.window.__scheduledOrderInput = { action: "beginPurchase", task };
    results.push(dom.window.eval(script));
  }
  process.stdout.write(JSON.stringify({ results, clickOrder, purchaseClicks }));
  process.exit(0);
}
if (process.argv[4] === "purchase-nested-campaign-action") {
  let campaignClicks = 0;
  let cartClicks = 0;
  let disabledClicks = 0;
  let floatingClicks = 0;
  const main = dom.window.document.querySelector("[data-main-purchase]");
  main.querySelector("[data-buy-now]").remove();

  const cart = dom.window.document.createElement("div");
  cart.className = "actionItem--CartFixture";
  cart.innerHTML = "<span>加入购物车</span>";
  cart.addEventListener("click", () => cartClicks++);

  const campaign = dom.window.document.createElement("div");
  campaign.className = "actionItem--CampaignFixture";
  campaign.innerHTML = "<span>立即抢购 限时活动</span>";
  campaign.addEventListener("click", () => campaignClicks++);

  const disabled = dom.window.document.createElement("div");
  disabled.className = "actionItem--DisabledFixture disabled--Fixture";
  disabled.setAttribute("aria-disabled", "true");
  disabled.innerHTML = "<span>立即购买</span>";
  disabled.addEventListener("click", () => disabledClicks++);
  main.append(cart, disabled, campaign);

  const floating = dom.window.document.createElement("div");
  floating.className = "actionItem--FloatingFixture";
  floating.innerHTML = "<span>立即抢购</span>";
  floating.addEventListener("click", () => floatingClicks++);
  dom.window.document.querySelector("[data-floating-sku]").append(floating);

  dom.window.__scheduledOrderInput = {
    action: "beginPurchase",
    task: {
      productId: "1046554919824",
      quantity: 1,
      propertySelections: [
        { groupKey: "color", groupName: "颜色分类", optionId: "vlog", optionText: "Vlog套装" },
        { groupKey: "plan", groupName: "套餐", optionId: "care-2", optionText: "随心换2年版" }
      ]
    }
  };
  const result = dom.window.eval(script);
  process.stdout.write(JSON.stringify({ result, campaignClicks, cartClicks, disabledClicks, floatingClicks }));
  process.exit(0);
}
if (process.argv[4] === "purchase-disabled") {
  let optionClicks = 0;
  let purchaseClicks = 0;
  let floatingClicks = 0;
  dom.window.document.querySelectorAll("[data-main-purchase] [data-property-option]")
    .forEach(option => option.addEventListener("click", () => optionClicks++));
  dom.window.document.querySelector("[data-buy-now]").addEventListener("click", () => purchaseClicks++);
  dom.window.document.querySelector("[data-floating-sku] button").addEventListener("click", () => floatingClicks++);
  dom.window.__scheduledOrderInput = {
    action: "beginPurchase",
    task: {
      productId: "1046554919824",
      quantity: 1,
      propertySelections: [
        { groupKey: "color", groupName: "颜色分类", optionId: "pearl", optionText: "标准套装 珠光白（敬请期待）" },
        { groupKey: "plan", groupName: "套餐", optionId: "care-2", optionText: "随心换2年版" }
      ]
    }
  };
  const result = dom.window.eval(script);
  process.stdout.write(JSON.stringify({ result, optionClicks, purchaseClicks, floatingClicks }));
  process.exit(0);
}
if (process.argv[4] === "purchase-no-button") {
  dom.window.__scheduledOrderInput = {
    action: "beginPurchase",
    task: {
      productId: "1046554919824",
      quantity: 1,
      propertySelections: [
        { groupKey: "颜色分类", groupName: "颜色分类", optionId: "standard", optionText: "标准套装" },
        { groupKey: "套餐", groupName: "套餐", optionId: "official", optionText: "官方标配" }
      ]
    }
  };
  const result = dom.window.eval(script);
  process.stdout.write(JSON.stringify({ result }));
  process.exit(0);
}
dom.window.__scheduledOrderInput = {};
const result = dom.window.eval(script);
process.stdout.write(JSON.stringify(result));
