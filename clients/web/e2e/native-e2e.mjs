// What makes the phone app feel like an app: safe areas, bottom sheets, skeletons, optimistic actions, vibration.
import fs from 'node:fs';
import { chromium } from 'playwright-core';

const BASE_URL = process.env.BASE_URL || 'http://127.0.0.1:4177';
const chrome = [process.env.CHROME_PATH, 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', '/usr/bin/google-chrome'].find((p) => p && fs.existsSync(p));
const CAMERA = 47;
const HOME_LINE = 34;
const HEIGHT = 844;
const SLOW_MS = 1200;

const check = (ok, what) => {
  if (!ok) throw new Error(what);
  console.log('  ok:', what);
};

const browser = await chromium.launch({ executablePath: chrome, headless: true, args: ['--no-sandbox'] });
try {
  const context = await browser.newContext({ viewport: { width: 390, height: HEIGHT }, locale: 'ar-EG', isMobile: true, hasTouch: true });
  await context.addInitScript(() => {
    window.__buzz = [];
    navigator.vibrate = (pattern) => window.__buzz.push(pattern) > 0;
  });
  const page = await context.newPage();
  const cdp = await context.newCDPSession(page);
  const problems = [];
  page.on('pageerror', (e) => problems.push(String(e)));
  const shot = (name) => (process.env.E2E_SHOTS ? page.screenshot({ path: `${process.env.E2E_SHOTS}/native-${name}.png` }) : undefined);
  const buzz = () => page.evaluate(() => window.__buzz.splice(0));
  const touch = (type, x, y) => cdp.send('Input.dispatchTouchEvent', { type, touchPoints: type === 'touchEnd' ? [] : [{ x, y }] });
  const swipe = async (x, from, to, stepMs = 12) => {
    await touch('touchStart', x, from);
    for (let i = 1; i <= 8; i++) {
      await touch('touchMove', x, from + ((to - from) * i) / 8);
      await page.waitForTimeout(stepMs);
    }
    await touch('touchEnd');
  };

  await cdp.send('Emulation.setSafeAreaInsetsOverride', { insets: { top: CAMERA, bottom: HOME_LINE } });
  await page.goto(BASE_URL, { waitUntil: 'networkidle' });
  if (await page.locator('input[type="password"]').count()) {
    await page.locator('input[type="email"]').fill('owner@pharosline.com');
    await page.locator('input[type="password"]').fill('StrongPass!2026#');
    await page.locator('form button[type="submit"]').click();
  }
  await page.waitForSelector('main#main-content');

  // 1. Safe area
  const dock = page.locator('nav[aria-label="التنقل السريع"]');
  const menu = page.locator('button[aria-label="Open Navigation"]');
  await page.waitForTimeout(900);
  check((await menu.boundingBox()).y >= CAMERA, 'the header buttons stay below the camera');
  const bar = await dock.boundingBox();
  check(bar.y + bar.height <= HEIGHT - HOME_LINE, 'the bottom bar stays above the home line');
  check((await page.locator('.pharos-scene').boundingBox()).y <= 0, 'the picture runs under the camera');
  await shot('home');

  // 2. Skeleton: slow data shows its shape first
  const slow = async (route) => {
    await new Promise((r) => setTimeout(r, SLOW_MS));
    await route.fallback();
  };
  await page.route('**/api/w/yallabroker', slow);
  await dock.getByRole('button', { name: 'المشاريع' }).tap();
  const projects = page.getByRole('dialog', { name: 'افتح مشروع' });
  await projects.waitFor();
  await page.waitForTimeout(700);
  check(Math.abs((await projects.boundingBox()).y + (await projects.boundingBox()).height - HEIGHT) < 2, 'the sheet rests on the bottom edge');
  await buzz();
  await projects.getByRole('button', { name: /يلا بروكر/ }).tap();
  await page.locator('.skeleton').first().waitFor();
  await page.waitForTimeout(500);
  await shot('skeleton');
  await page.locator('main').getByRole('button', { name: /إضافة عميل/ }).waitFor();
  await page.waitForFunction(() => !document.querySelector('.skeleton'), null, { timeout: 5000 });
  check(true, 'the skeleton gives way to the data');

  // 3. Bottom sheet: thrown away with a finger, but not once something is typed
  const add = page.getByRole('dialog', { name: 'إضافة عميل محتمل' });
  const openAdd = async () => {
    await page.locator('main').getByRole('button', { name: /إضافة عميل/ }).tap();
    await add.waitFor();
    await page.waitForTimeout(700);
  };
  await openAdd();
  await shot('sheet');
  let top = (await add.boundingBox()).y;
  check(top >= CAMERA, 'a tall sheet stops below the camera');
  await swipe(195, top + 12, top + 60, 45);
  await page.waitForTimeout(900);
  check(Math.abs((await add.boundingBox()).y - top) < 2, 'a short slow pull springs back');
  await swipe(195, top + 12, 700);
  await add.waitFor({ state: 'detached', timeout: 3000 });
  check(true, 'a swipe down closes the sheet');
  await openAdd();
  await add.locator('input').first().fill('شركة الاختبار');
  top = (await add.boundingBox()).y;
  await swipe(195, top + 12, 700);
  await page.waitForTimeout(900);
  check((await add.isVisible()) && Math.abs((await add.boundingBox()).y - top) < 2, 'a sheet with typed text springs back');
  await add.getByRole('button').first().tap();
  await add.waitFor({ state: 'detached' });

  // 4. Optimistic: the deal moves before the server answers, and returns when it refuses
  await page.evaluate(async () => {
    const post = (url, body) => fetch(url, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-PHAROS-CSRF': '1' }, body: JSON.stringify(body) }).then((r) => r.json());
    const lead = await post('/api/w/yallabroker/leads', { businessName: `شركة ${Date.now()}`, industry: 'تطوير عقاري', city: 'القاهرة', preferredChannel: 'Email', permissionBasis: 'None' });
    await post('/api/w/yallabroker/deals', { leadId: lead.id, serviceOfferId: null, title: 'صفقة الاختبار', value: 1000, currencyCode: 'EGP', nextAction: 'مكالمة', nextActionAt: new Date(Date.now() + 86400000).toISOString() });
  });
  let answer = 'refuse';
  await page.route('**/deals/*/stage', async (route) => {
    await new Promise((r) => setTimeout(r, SLOW_MS));
    if (answer === 'refuse') await route.fulfill({ status: 409, json: { code: 'NO', message: 'السيرفر رفض' } });
    else await route.fallback();
  });
  await page.locator('header nav[aria-label="أقسام المشروع على الموبايل"] button', { hasText: 'الصفقات' }).tap();
  const column = (index) => page.locator('main .overflow-x-auto > div').nth(index);
  const inColumn = (index) => column(index).getByText('صفقة الاختبار').count();
  await column(0).getByText('صفقة الاختبار').waitFor();
  await buzz();
  await column(0).getByRole('button', { name: 'المرحلة التالية' }).tap();
  await page.waitForTimeout(250);
  check((await inColumn(1)) === 1, 'the deal moves before the server answers');
  await page.getByText('السيرفر رفض').waitFor();
  check((await inColumn(0)) === 1 && (await inColumn(1)) === 0, 'a refused move puts the deal back');
  check((await buzz()).some((p) => p[0] === 40), 'a refusal has its own vibration');
  answer = 'accept';
  await column(0).getByRole('button', { name: 'المرحلة التالية' }).tap();
  await page.waitForResponse((r) => r.url().includes('/stage') && r.ok());
  await page.waitForTimeout(500);
  check((await inColumn(1)) === 1, 'an accepted move stays');
  check((await buzz()).some((p) => p[0] === 12), 'a saved action vibrates');

  // A decision leaves the list at once and comes back when it was not saved
  const waiting = { leadId: 'x1', workspaceId: 'w', workspaceSlug: 'yallabroker', workspaceNameAr: 'يلا بروكر', workspaceAccentHex: '#5546C9', businessName: 'عميل مستني قرار', industry: 'عقارات', city: 'القاهرة', score: 40, websiteUrl: null, primaryPhone: null, primaryEmail: null, recommendedOfferName: null, rationale: null, weaknesses: [], scoreBreakdown: [], links: [], updatedAt: new Date().toISOString() };
  await page.route('**/api/pending-decisions*', (route) => route.fulfill({ json: [waiting] }));
  await page.route('**/leads/x1/decision', async (route) => {
    await new Promise((r) => setTimeout(r, SLOW_MS));
    await route.fulfill({ status: 500, json: { code: 'X', message: 'مشكلة في السيرفر' } });
  });
  await dock.getByRole('button', { name: 'القرارات' }).tap();
  const card = page.locator('main').getByText('عميل مستني قرار', { exact: true });
  await card.waitFor();
  await page.locator('main').getByRole('button', { name: /رفض/ }).last().tap();
  await page.waitForTimeout(250);
  check((await card.count()) === 0, 'a decided card leaves at once');
  await page.getByRole('alert').waitFor();
  check((await card.count()) === 1, 'an unsaved decision brings the card back and says so');

  check(problems.length === 0, `no errors on the page ${problems.join(' | ')}`);
  console.log('NATIVE_E2E passed');
} catch (err) {
  console.error('NATIVE_E2E_FAILED:', err.message);
  process.exitCode = 1;
} finally {
  await browser.close();
}
