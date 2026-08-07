const fs = require("node:fs");
const { JSDOM } = require("jsdom");

const productScript = fs.readFileSync(process.argv[2], "utf8");
const ordersScript = fs.readFileSync(process.argv[3], "utf8");

const productDom = new JSDOM(`<!doctype html>
  <body data-product-id="1046554919824">
    <h1 data-title>测试商品</h1>
    <span data-price>¥299.00</span>
    <button data-sku-id="sku-red" aria-checked="true">红色</button>
    <input type="number" name="quantity" value="1">
    <button data-buy-now>立即购买</button>
  </body>`, {
  url: "https://detail.tmall.com/item.htm?id=1046554919824",
  runScripts: "outside-only"
});
let purchaseClicks = 0;
productDom.window.document.querySelector("[data-buy-now]").addEventListener("click", () => purchaseClicks++);
productDom.window.__scheduledOrderInput = {
  action: "beginPurchase",
  task: { productId: "1046554919824", skuId: "sku-red", skuText: "红色", quantity: 1 }
};
const purchase = productDom.window.eval(productScript);

const ordersDom = new JSDOM(`<!doctype html><body>
  <article data-order-card data-order-id="90001" data-created-at="2026-08-08 10:00">
    <span data-order-status>待付款</span>
    <a data-product-link href="https://detail.tmall.com/item.htm?id=1046554919824">测试商品</a>
    <span data-sku-id="sku-red" data-sku>红色</span>
    <span data-quantity>1</span>
    <span data-order-amount>¥299.00</span>
  </article>
</body>`, {
  url: "https://buyertrade.taobao.com/trade/itemlist/list_bought_items.htm",
  runScripts: "outside-only"
});
ordersDom.window.__scheduledOrderInput = {};
const orders = ordersDom.window.eval(ordersScript);

process.stdout.write(JSON.stringify({ purchase, purchaseClicks, orders }));
