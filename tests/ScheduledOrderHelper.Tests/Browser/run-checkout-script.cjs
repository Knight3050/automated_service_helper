const fs = require("node:fs");
const vm = require("node:vm");

const script = fs.readFileSync(process.argv[2], "utf8");
const fixture = JSON.parse(fs.readFileSync(process.argv[3], "utf8"));
const context = { window: { __scheduledOrderInput: { action: "prepare", fixture } } };
const prepared = vm.runInNewContext(script, context, { filename: process.argv[2] });
context.window.__scheduledOrderInput = { action: "submit", fixture };
const submitted = vm.runInNewContext(script, context, { filename: process.argv[2] });
context.window.__scheduledOrderInput = { action: "submit", fixture };
const duplicate = vm.runInNewContext(script, context, { filename: process.argv[2] });

process.stdout.write(JSON.stringify([prepared, submitted, duplicate]));
