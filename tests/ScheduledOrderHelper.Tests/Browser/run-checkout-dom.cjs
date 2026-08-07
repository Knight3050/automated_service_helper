const fs = require("node:fs");
const { JSDOM } = require("jsdom");

const script = fs.readFileSync(process.argv[2], "utf8");
const dom = new JSDOM(`<!doctype html>
  <body data-product-id="1046554919824">
    <span data-sku>红色</span>
    <input data-quantity value="1">
    <span data-order-amount>¥299.00</span>
    <span data-address-summary>上海市***路</span>
    <button data-submit-order>提交订单</button>
  </body>`, {
  url: "https://buy.taobao.com/auction/order/confirm_order.htm?id=1046554919824",
  runScripts: "outside-only"
});

let clicks = 0;
dom.window.document.querySelector("button").addEventListener("click", () => clicks++);
dom.window.__scheduledOrderInput = { action: "prepare" };
const prepared = dom.window.eval(script);
dom.window.__scheduledOrderInput = { action: "submit" };
const submitted = dom.window.eval(script);
const unrelated = dom.window.document.createElement("p");
unrelated.textContent = "其他区域暂时不可用，请稍后重试";
dom.window.document.body.appendChild(unrelated);
dom.window.__scheduledOrderInput = { action: "observe" };
const unrelatedObservation = dom.window.eval(script);
const alert = dom.window.document.createElement("div");
alert.setAttribute("role", "alert");
alert.textContent = "商品库存不足，已售罄";
dom.window.document.body.appendChild(alert);
dom.window.__scheduledOrderInput = { action: "observe" };
const alertObservation = dom.window.eval(script);

process.stdout.write(JSON.stringify({ prepared, submitted, clicks, unrelatedObservation, alertObservation }));
