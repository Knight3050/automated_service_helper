const fs = require("node:fs");
const { JSDOM } = require("jsdom");

const checkoutScript = fs.readFileSync(process.argv[2], "utf8");
const ordersScript = fs.readFileSync(process.argv[3], "utf8");

const checkoutDom = new JSDOM(`<!doctype html><body data-product-id="1046554919824">
  <section data-checkout-item>
    <span data-property-text>Vlog套装</span>
    <span data-property-text>随心换2年版</span>
    <input data-quantity value="1">
    <span data-order-amount>¥299.00</span>
  </section>
  <span data-address-summary>上海市***路</span>
  <aside style="position:fixed"><span data-sku>错误悬浮规格</span></aside>
  <button data-submit-order>提交订单</button>
</body>`, {
  url: "https://buy.taobao.com/auction/order/confirm_order.htm?id=1046554919824",
  runScripts: "outside-only"
});
checkoutDom.window.__scheduledOrderInput = { action: "prepare" };
const checkout = checkoutDom.window.eval(checkoutScript);

const ordersDom = new JSDOM(`<!doctype html><body>
  <article data-order-card data-order-id="new-1" data-created-at="2026-08-08 10:00">
    <span data-order-status>待付款</span>
    <a data-product-link href="https://detail.tmall.com/item.htm?id=1046554919824">测试商品</a>
    <span data-property-text>Vlog套装</span>
    <span data-property-text>随心换2年版</span>
    <span data-quantity>1</span>
    <span data-order-amount>¥299.00</span>
  </article>
  <aside style="position:fixed"><span data-sku>错误悬浮规格</span></aside>
</body>`, {
  url: "https://buyertrade.taobao.com/trade/itemlist/list_bought_items.htm",
  runScripts: "outside-only"
});
ordersDom.window.__scheduledOrderInput = {};
const orders = ordersDom.window.eval(ordersScript);

process.stdout.write(JSON.stringify({ checkout, orders }));
