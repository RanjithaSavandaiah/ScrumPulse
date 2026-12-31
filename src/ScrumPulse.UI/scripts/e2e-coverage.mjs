// Lists the clicks, inputs and submits of the app that no e2e test triggers.
//   mark <app>          adds a call to each handler that reports its name
//   check <app> <file>  compares the reported names with the handlers in the app
import { readFileSync, readdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const HANDLER = /function (\w+_listener)\(([^)]*)\) \{/g;
const [command, app, recording] = process.argv.slice(2);
const scripts = readdirSync(app).filter(name => name.endsWith('.js')).map(name => join(app, name));

if (command === 'mark') {
  for (const script of scripts) {
    writeFileSync(script, readFileSync(script, 'utf8').replace(HANDLER, '$& globalThis.handlerRan?.("$1");'));
  }
} else {
  const handlers = new Set(scripts.flatMap(script => [...readFileSync(script, 'utf8').matchAll(HANDLER)].map(([, name]) => name)));
  const triggered = new Set(readFileSync(recording, 'utf8').split('\n'));
  const missed = [...handlers].filter(name => !triggered.has(name)).sort();

  console.log(`${handlers.size - missed.length} of ${handlers.size} handlers were triggered by an end-to-end test.`);
  if (handlers.size === 0 || missed.length > 0) {
    console.log(missed.join('\n'));
    process.exitCode = 1;
  }
}
