import { appendFileSync } from 'node:fs';
import { BrowserContext, expect, test as base } from '@playwright/test';

export * from '@playwright/test';

/** Where to write the handlers that ran, for scripts/e2e-coverage.mjs. */
const RECORDING = process.env['E2E_RECORDING'];
const ran = new Set<string>();
const recorded = new WeakSet<BrowserContext>();

async function record(context: BrowserContext): Promise<void> {
  if (!RECORDING || recorded.has(context)) return;
  recorded.add(context);
  await context.exposeBinding('handlerRan', (_, name: string) => {
    if (ran.has(name)) return;
    ran.add(name);
    appendFileSync(RECORDING, `${name}\n`);
  });
}

/** What the browser says when the content security policy or trusted types refuse something. */
const REFUSED = /Content Security Policy|Trusted(HTML|Script|ScriptURL|Type)/i;

export const test = base.extend<{ mayBeRefused: boolean }, { recordOwnContexts: void }>({
  /** For tests that try something the policy has to refuse. */
  mayBeRefused: [false, { option: true }],

  // Contexts a test opens itself, for a second person or a second squad.
  recordOwnContexts: [
    async ({ browser }, use) => {
      const newContext = browser.newContext.bind(browser);
      browser.newContext = async options => {
        const context = await newContext(options);
        await record(context);
        return context;
      };
      await use();
    },
    { scope: 'worker', auto: true }
  ],
  context: async ({ context, mayBeRefused }, use) => {
    const refused: string[] = [];
    // The scripts of the ads bring messages of their own.
    context.on('console', message => REFUSED.test(message.text()) && !/google/i.test(message.text()) && refused.push(message.text()));
    context.on('weberror', failure => REFUSED.test(failure.error().message) && refused.push(failure.error().message));

    await record(context);
    await use(context);
    if (!mayBeRefused) expect(refused, 'The page did something its content security policy refuses').toEqual([]);
  }
});