const fs = require("node:fs");
const vm = require("node:vm");

const script = fs.readFileSync(process.argv[2], "utf8");
const fixture = JSON.parse(fs.readFileSync(process.argv[3], "utf8"));
const context = {
  URL,
  window: {
    location: new URL(fixture.url),
    __scheduledOrderInput: { fixture }
  }
};

const result = vm.runInNewContext(script, context, { filename: process.argv[2] });
process.stdout.write(JSON.stringify(result));
