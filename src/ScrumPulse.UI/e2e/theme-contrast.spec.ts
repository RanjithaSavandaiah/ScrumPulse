import { Page, expect, test } from './test';
import { createSquad, openTab } from './helpers';

/** Names every visible text and icon that is hard to see, with its contrast. WCAG AA asks for 4.5, and 3 for icons and large text. */
function findUnreadable(): string[] {
  type Colour = [number, number, number, number];
  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = 1;
  const pixel = canvas.getContext('2d', { willReadFrequently: true })!;

  const parse = (css: string): Colour => {
    pixel.clearRect(0, 0, 1, 1);
    pixel.fillStyle = css;
    pixel.fillRect(0, 0, 1, 1);
    const [red, green, blue, alpha] = pixel.getImageData(0, 0, 1, 1).data;
    return [red, green, blue, alpha / 255];
  };
  const blend = (top: Colour, below: Colour): Colour =>
    [0, 1, 2].map(index => top[index] * top[3] + below[index] * (1 - top[3])).concat(1) as Colour;
  const luminance = (colour: Colour) => [0.2126, 0.7152, 0.0722].reduce((sum, weight, index) => {
    const part = colour[index] / 255;
    return sum + weight * (part <= 0.03928 ? part / 12.92 : ((part + 0.055) / 1.055) ** 2.4);
  }, 0);

  const page = parse(getComputedStyle(document.documentElement).getPropertyValue('--bg-primary').trim());
  const behind = (element: Element): Colour => {
    const layers: Colour[] = [];
    for (let current: Element | null = element; current; current = current.parentElement) {
      const { backgroundImage, backgroundColor } = getComputedStyle(current);
      const stops = [...backgroundImage.matchAll(/(?:rgba?|color)\([^)]*\)/g)].map(([css]) => parse(css));
      if (stops.length > 0) layers.push(stops.sort((left, right) => right[3] - left[3])[0]);
      layers.push(parse(backgroundColor));
      if (layers.some(layer => layer[3] === 1)) break;
    }
    return layers.reverse().reduce((below, layer) => blend(layer, below), page);
  };

  const found = new Set<string>();
  for (const element of document.querySelectorAll('body *')) {
    const style = getComputedStyle(element);
    const isIcon = element.tagName === 'svg' && element.closest('app-icon') !== null;
    const text = [...element.childNodes].filter(node => node.nodeType === Node.TEXT_NODE).map(node => node.textContent!.trim()).join(' ').trim();
    const isHidden = !element.checkVisibility({ visibilityProperty: true }) || element.closest('.visually-hidden, option, [disabled]') !== null;
    if (isHidden || (!text && !isIcon) || style.backgroundClip === 'text') continue;

    const background = behind(isIcon ? element.parentElement! : element);
    const colour = parse(isIcon ? style.stroke : style.color);
    for (let current: Element | null = element; current; current = current.parentElement) colour[3] *= Number(getComputedStyle(current).opacity);

    const [light, dark] = [luminance(blend(colour, background)), luminance(background)].sort((left, right) => right - left);
    const contrast = (light + 0.05) / (dark + 0.05);
    const isLarge = parseFloat(style.fontSize) >= 24 || (parseFloat(style.fontSize) >= 18.6 && Number(style.fontWeight) >= 700);
    if (contrast < (isIcon || isLarge ? 3 : 4.5)) {
      found.add(`${contrast.toFixed(1)} ${isIcon ? 'icon in ' + element.closest('app-icon')!.parentElement!.className : element.className} ${text.slice(0, 40)}`);
    }
  }
  return [...found];
}

async function expectReadable(page: Page, where: string): Promise<void> {
  // Colours fade in when a tab or dialog opens.
  await expect.poll(() => page.evaluate(findUnreadable), { message: where, timeout: 5000 }).toEqual([]);
}

for (const theme of ['light', 'dark'] as const) {
  test(`Every text and icon can be read in the ${theme} theme`, async ({ page }) => {
    test.setTimeout(120_000);
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.addInitScript(name => localStorage.setItem('scrumpulse.theme', name), theme);

    const { api, members, sprint } = await createSquad(page);
    const [anna, bob] = members;
    const add = (title: string, more = {}) => api('post', '/api/workitems', { title, description: '**Acceptance Criteria (DoR):**\nIt works.', type: 'UserStory', priority: 'Critical', storyPoints: 5, assigneeId: anna.id, sprintId: sprint.id, ...more });
    const story = await add('Pay by invoice');
    const bug = await add('Wrong total', { type: 'Bug', priority: 'Low' });
    await api('post', `/api/workitems/${bug.id}/advance`, { targetStatus: 'InProgress', customTimestampUtc: new Date(Date.now() - 6 * 86_400_000).toISOString() });
    await api('post', '/api/blockers', { title: 'No access', description: 'Asked twice', category: 'EnvironmentAccess', slaHoursLimit: 8, blockedHours: 3, workItemId: story.id, raisedById: anna.id, sprintId: sprint.id });
    await api('post', '/api/kudos', { senderId: bob.id, receiverId: anna.id, badge: 'TeamPlayer', message: 'Thanks for the help' });
    await openTab(page, 'Overview');

    for (const tab of await page.locator('.tab-btn').all()) {
      await tab.click();
      await expect(page.locator('main')).not.toContainText('Loading...');
      await expectReadable(page, `${theme}: ${(await tab.textContent())!.trim()}`);
    }

    for (const [tab, button] of [['Work Items', 'Add work item'], ['Blockers', 'Log Blocker'], ['Leave & Capacity', 'Book leave']]) {
      await page.locator('.tab-btn', { hasText: tab }).click();
      await page.locator('main').getByRole('button', { name: button }).first().click();
      await expectReadable(page, `${theme}: ${button}`);
      await page.reload();
      await expect(page.locator('#squadSelect')).not.toHaveValue('');
    }

    await page.route('**/api/standup-scribe/status', route => route.fulfill({ json: { transcriptionAvailable: true, draftingAvailable: true } }));
    await page.route('**/api/standup-scribe/draft', route => route.fulfill({ json: {
      drafts: [{ teamMemberId: anna.id, yesterdaySummary: 'Login page', todayPlan: 'Tests', blockersText: 'VPN', confidence: 0.2 }],
      unmatchedSpeakers: ['Visitor'],
      wasModelGenerated: true
    } }));
    await openTab(page, 'Daily Standup');
    await page.locator('.btn-voice-scribe').click();
    await expectReadable(page, `${theme}: before recording`);
    await page.getByRole('button', { name: 'Paste a transcript instead' }).click();
    await page.locator('#transcript').fill('Anna, go ahead. Yesterday I finished the login page.');
    await page.getByRole('button', { name: 'Suggest updates' }).click();
    await expect(page.getByRole('group', { name: 'Update 1' })).toBeVisible();
    await expectReadable(page, `${theme}: updates to check`);
    await page.reload();

    const file = { name: 'x.csv', mimeType: 'text/csv', buffer: Buffer.from('ID,Title,Author,Assigned To,Sprint,Tags\n1,A,Eve,Eve,Elsewhere,b\n') };
    await page.locator('.tab-btn', { hasText: 'Pull Requests' }).click();
    await page.getByTestId('import-pr-csv-btn').click();
    await page.getByTestId('pr-csv-file-input').setInputFiles(file);
    await expect(page.getByTestId('unknown-people')).toBeVisible();
    await expect(page.locator('.import-modal-card').getByTitle('Close')).toBeInViewport();
    await expectReadable(page, `${theme}: pull request import`);

    await page.goto('/app/board-connection');
    await page.getByTestId('import-file').setInputFiles(file);
    await expect(page.getByTestId('unknown-people')).toBeVisible();
    await expectReadable(page, `${theme}: masked import`);
    await page.getByTestId('mask-toggle').uncheck();
    await expectReadable(page, `${theme}: import without masking`);
  });

  test(`The demo and its tour can be read in the ${theme} theme`, async ({ page }) => {
    test.setTimeout(120_000);
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.addInitScript(name => localStorage.setItem('scrumpulse.theme', name), theme);
    await page.goto('/demo');
    await page.waitForURL('**/app');
    await page.getByRole('button', { name: 'What to look at' }).click();
    const list = page.getByRole('dialog', { name: 'What to look at' });
    await expectReadable(page, `${theme}: what to look at`);
    await list.locator('.demo-choice').first().click();

    const step = page.getByTestId('demo-step');
    const count = Number((await step.locator('h2').textContent())!.match(/of (\d+)/)![1]);
    for (let position = 1; position <= count; position++) {
      await expect(step).toContainText(`${position} of ${count}`);
      await expect(page.locator('main')).not.toContainText('Loading...');
      await expectReadable(page, `${theme}: ${await step.locator('h2').textContent()}`);
      if (position < count) await step.getByRole('button', { name: 'Next' }).click();
    }
  });

  test(`The public pages can be read in the ${theme} theme`, async ({ page }) => {
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await page.addInitScript(name => localStorage.setItem('scrumpulse.theme', name), theme);
    await page.goto('/');
    const paths = await page.locator('a[href^="/"]').evaluateAll(links => [...new Set(links.map(link => link.getAttribute('href')!.split('#')[0]))]);

    for (const path of paths.filter(path => !/^\/(app|demo)/.test(path))) {
      await page.goto(path);
      await expect(page.locator('html')).toHaveAttribute('data-theme', theme);
      await expect(page.locator('h1').first()).toBeVisible();
      await expectReadable(page, `${theme}: ${path}`);
    }
  });
}
