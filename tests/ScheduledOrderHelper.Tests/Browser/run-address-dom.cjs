const fs = require("node:fs");
const { JSDOM } = require("jsdom");

const script = fs.readFileSync(process.argv[2], "utf8");
const html = fs.readFileSync(process.argv[3], "utf8");
const dom = new JSDOM(html, {
  url: process.argv[4] || "https://member1.taobao.com/member/fresh/deliver_address.htm",
  runScripts: "outside-only"
});
let clicks = 0;
dom.window.document.querySelectorAll("button, a, [role='button']")
  .forEach(element => element.addEventListener("click", () => clicks++));
dom.window.__scheduledOrderInput = {};
const result = dom.window.eval(script);
process.stdout.write(JSON.stringify({ result, clicks }));
