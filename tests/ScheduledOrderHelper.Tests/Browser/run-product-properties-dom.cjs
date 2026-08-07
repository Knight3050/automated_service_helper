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
    process.argv[4] === "pricing-disabled") {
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
  if (process.argv[4] === "pricing-ambiguous") {
    const duplicatePrice = dom.window.document.createElement("span");
    duplicatePrice.dataset.price = "";
    duplicatePrice.textContent = "¥499.00";
    dom.window.document.querySelector("[data-main-purchase]").append(duplicatePrice);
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
dom.window.__scheduledOrderInput = {};
const result = dom.window.eval(script);
process.stdout.write(JSON.stringify(result));
