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
dom.window.__scheduledOrderInput = {};
const result = dom.window.eval(script);
process.stdout.write(JSON.stringify(result));
