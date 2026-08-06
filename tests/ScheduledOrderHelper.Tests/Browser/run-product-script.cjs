const fs = require("node:fs");
const vm = require("node:vm");

const script = fs.readFileSync(process.argv[2], "utf8");
const fixture = JSON.parse(fs.readFileSync(process.argv[3], "utf8"));
const input = process.argv[4] ? JSON.parse(fs.readFileSync(process.argv[4], "utf8")) : {};
input.fixture = fixture;
const context = {
  URL,
  window: {
    location: new URL(fixture.url),
    __scheduledOrderInput: input
  }
};

const result = vm.runInNewContext(script, context, { filename: process.argv[2] });
process.stdout.write(JSON.stringify(result));
