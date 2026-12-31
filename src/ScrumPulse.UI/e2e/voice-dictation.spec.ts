import { expect, test, Page } from './test';
import { unlockScrumMaster } from './helpers';

test.describe('Voice dictation', () => {
  const captureBar = '.voice-bar';
  const consentDialog = '.consent-box';

  async function openDashboard(page: Page): Promise<void> {
    await page.goto('/app');
    await page.waitForLoadState('networkidle');
  }

  async function openDictationField(page: Page): Promise<void> {
    await page.goto('/app', { waitUntil: 'domcontentloaded' });
    await unlockScrumMaster(page);
    await page.locator('.tab-btn', { hasText: 'Blocker' }).click();
    await page.locator('.blockers-section .section-header button', { hasText: 'Log Blocker' }).click();
    await expect(page.locator('[voiceInput]').first()).toBeVisible();
  }

  test('the control is hidden on marketing and theory pages', async ({ page }) => {
    await page.goto('/');
    await page.waitForLoadState('networkidle');
    await expect(page.locator(captureBar)).toHaveCount(0);

    await page.goto('/blog');
    await page.waitForLoadState('networkidle');
    await expect(page.locator(captureBar)).toHaveCount(0);
  });

  test('the control is reachable from the page', async ({ page }) => {
    await openDashboard(page);

    await expect(page.locator(captureBar)).toBeVisible();
  });

  test('the browser exposes the live recogniser the fast path needs', async ({ page }) => {
    await openDashboard(page);

    const hasRecogniser = await page.evaluate(
      () => 'SpeechRecognition' in window || 'webkitSpeechRecognition' in window
    );

    expect(hasRecogniser).toBe(true);
  });

  test('dictation is offered only once a field is chosen', async ({ page }) => {
    await openDashboard(page);

    const dictateButton = page.locator(`${captureBar} button`, { hasText: 'Dictate' });

    await expect(dictateButton).toBeDisabled();
  });

  test('focusing a field names it as the destination', async ({ page }) => {
    await openDictationField(page);

    const dictationField = page.locator('[voiceInput]').first();

    await dictationField.focus();

    await expect(page.locator(captureBar)).toContainText('Ready');
    await expect(page.locator(`${captureBar} button`, { hasText: 'Dictate' })).toBeEnabled();
  });

  test('capturing a call asks before anything is recorded', async ({ page }) => {
    await openDashboard(page);

    await page.locator(`${captureBar} button`, { hasText: 'Capture call' }).click();

    await expect(page.locator(consentDialog)).toBeVisible();
    await expect(page.locator(consentDialog)).toContainText('Tell your squad');
  });

  test('the consent dialog names the share option that actually carries audio', async ({ page }) => {
    await openDashboard(page);
    await page.locator(`${captureBar} button`, { hasText: 'Capture call' }).click();

    await expect(page.locator(consentDialog)).toContainText('Entire Screen');
    await expect(page.locator(consentDialog)).toContainText('system audio');
  });

  test('declining consent records nothing', async ({ page }) => {
    await openDashboard(page);
    await page.locator(`${captureBar} button`, { hasText: 'Capture call' }).click();

    await page.locator(consentDialog).getByRole('button', { name: 'Cancel' }).click();

    await expect(page.locator(consentDialog)).toBeHidden();
    await expect(page.locator(`${captureBar}.is-live`)).toHaveCount(0);
  });

  test('dismissing the dialog by its backdrop also declines', async ({ page }) => {
    await openDashboard(page);
    await page.locator(`${captureBar} button`, { hasText: 'Capture call' }).click();

    await page.locator('.consent-backdrop').click({ position: { x: 5, y: 5 } });

    await expect(page.locator(consentDialog)).toBeHidden();
  });

  test('the dialog is announced as a dialog', async ({ page }) => {
    await openDashboard(page);

    await page.locator(`${captureBar} button`, { hasText: 'Capture call' }).click();

    await expect(page.getByRole('dialog')).toBeVisible();
  });

  test('a live recording is visibly marked', async ({ page, context }) => {
    await context.grantPermissions(['microphone']);
    await openDictationField(page);

    const dictationField = page.locator('[voiceInput]').first();

    await dictationField.focus();
    await page.locator(`${captureBar} button`, { hasText: 'Dictate' }).click();

    await expect(page.locator(`${captureBar}.is-live`)).toBeVisible();
    await expect(page.locator('.live-dot')).toBeVisible();
    await expect(page.locator(`${captureBar} button`, { hasText: 'Stop' })).toBeVisible();
  });

  test('stopping returns the control to its resting state', async ({ page, context }) => {
    await context.grantPermissions(['microphone']);
    await openDictationField(page);

    await page.locator('[voiceInput]').first().focus();
    await page.locator(`${captureBar} button`, { hasText: 'Dictate' }).click();
    await page.locator(`${captureBar} button`, { hasText: 'Stop' }).click();

    await expect(page.locator(`${captureBar}.is-live`)).toHaveCount(0);
    await expect(page.locator(`${captureBar} button`, { hasText: 'Dictate' })).toBeVisible();
  });

  test('a refused microphone is explained rather than failing silently', async ({ page }) => {
    // Headless Chromium never refuses, so the recogniser is replaced.
    await page.addInitScript(() => {
      class RefusingRecognition {
        continuous = false;
        interimResults = false;
        lang = '';
        onresult: unknown = null;
        onend: (() => void) | null = null;
        onerror: ((event: { error: string }) => void) | null = null;
        start(): void {
          setTimeout(() => {
            this.onerror?.({ error: 'not-allowed' });
            this.onend?.();
          }, 50);
        }
        stop(): void { this.onend?.(); }
        abort(): void { this.onend?.(); }
      }
      const browserWindow = window as unknown as Record<string, unknown>;
      browserWindow['SpeechRecognition'] = RefusingRecognition;
      browserWindow['webkitSpeechRecognition'] = RefusingRecognition;
    });
    await openDictationField(page);

    await page.locator('[voiceInput]').first().focus();
    await page.locator(`${captureBar} button`, { hasText: 'Dictate' }).click();

    await expect(page.locator('.voice-error')).toContainText('Microphone');
    await expect(page.locator(`${captureBar}.is-live`)).toHaveCount(0);
  });

  test('the control follows the user across pages', async ({ page }) => {
    await openDashboard(page);
    await expect(page.locator(captureBar)).toBeVisible();

    await page.goto('/app/board-connection');
    await page.waitForLoadState('networkidle');

    await expect(page.locator(captureBar)).toBeVisible();
  });

  test('the control does not cover the page on a phone', async ({ page }) => {
    // Pinned to the bottom on a narrow screen, it sits exactly where form buttons do.
    await page.setViewportSize({ width: 390, height: 844 });
    await openDashboard(page);

    const bar = page.locator(captureBar);
    await expect(bar).toBeVisible();

    const bounds = await bar.boundingBox();
    expect(bounds).not.toBeNull();
    expect(bounds!.height).toBeLessThan(140);
  });
});
