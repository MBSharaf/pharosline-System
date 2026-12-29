import fs from 'node:fs';
import { chromium } from 'playwright-core';

const BASE_URL = process.env.BASE_URL || 'http://127.0.0.1:4177';
const OWNER_EMAIL = process.env.E2E_EMAIL || 'owner@pharosline.com';
const OWNER_PASS = process.env.E2E_PASS || 'StrongPass!2026#';

function findChromeExecutable() {
  const candidates = [
    process.env.CHROME_PATH,
    'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe',
    'C:\\Program Files (x86)\\Google\\Chrome\\Application\\chrome.exe',
    'C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
    'C:\\Program Files\\Microsoft\\Edge\\Application\\msedge.exe',
  ].filter(Boolean);
  for (const p of candidates) {
    if (fs.existsSync(p)) return p;
  }
  throw new Error('No local Chromium/Chrome/Edge binary found for Playwright E2E.');
}

function relativeLuminance([r, g, b]) {
  const toLin = (c) => {
    const s = c / 255;
    return s <= 0.03928 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * toLin(r) + 0.7152 * toLin(g) + 0.0722 * toLin(b);
}

function contrastRatio(rgb1, rgb2) {
  const l1 = relativeLuminance(rgb1);
  const l2 = relativeLuminance(rgb2);
  const lighter = Math.max(l1, l2);
  const darker = Math.min(l1, l2);
  return (lighter + 0.05) / (darker + 0.05);
}

function parseHexColor(hex) {
  const clean = hex.replace('#', '').trim();
  if (clean.length === 3) {
    return clean.split('').map((c) => parseInt(c + c, 16));
  }
  return [
    parseInt(clean.slice(0, 2), 16),
    parseInt(clean.slice(2, 4), 16),
    parseInt(clean.slice(4, 6), 16),
  ];
}

async function runAudit() {
  const executablePath = findChromeExecutable();
  const browser = await chromium.launch({
    executablePath,
    headless: true,
    args: ['--no-sandbox', '--disable-gpu', '--disable-dev-shm-usage'],
  });

  const consoleErrors = [];
  const pageErrors = [];
  const serverErrors = [];
  const report = {
    baseUrl: BASE_URL,
    screensChecked: [],
    viewports: [],
    wcag: {},
    rtlLtrVerified: false,
    darkLightVerified: false,
    virtualOfficeAbsent: false,
    passed: false,
  };

  try {
    const context = await browser.newContext({
      viewport: { width: 1440, height: 900 },
      locale: 'ar-EG',
    });
    const page = await context.newPage();

    // Stub external Google Fonts CDN in offline test environments so real app network/console errors remain strictly enforced
    await page.route(/^https:\/\/fonts\.(googleapis|gstatic)\.com\//, (route) =>
      route.fulfill({ status: 200, contentType: 'text/css', body: '' })
    );

    page.on('console', (msg) => {
      if (msg.type() === 'error') {
        const txt = msg.text();
        // Ignore expected SignalR transient reconnect notice on initial unauth load
        if (!txt.includes('WebSocket') && !txt.includes('hubs/live')) {
          consoleErrors.push(txt);
        }
      }
    });
    page.on('pageerror', (err) => pageErrors.push(String(err)));
    page.on('response', (res) => {
      if (res.status() >= 500) {
        serverErrors.push(`${res.status()} ${res.url()}`);
      }
    });

    // 1. Open app & authenticate (First-time setup or Login)
    await page.goto(BASE_URL, { waitUntil: 'networkidle' });
    await page.waitForSelector('h1', { timeout: 15000 });

    const bodyTextInit = await page.locator('body').innerText();
    if (bodyTextInit.includes('إعداد حساب المالك') || bodyTextInit.includes('تسجيل الدخول')) {
      const inputs = page.locator('form input');
      const count = await inputs.count();
      if (count >= 3) {
        // Initial setup: DisplayName, Email, Password (fill by type/placeholder safely)
        const emailInput = page.locator('input[type="email"]');
        const passInput = page.locator('input[type="password"]');
        await emailInput.fill(OWNER_EMAIL);
        await passInput.fill(OWNER_PASS);
      } else {
        await page.locator('input[type="email"]').fill(OWNER_EMAIL);
        await page.locator('input[type="password"]').fill(OWNER_PASS);
      }
      await page.locator('form button[type="submit"]').click();
      await page.waitForSelector('main#main-content', { timeout: 15000 });
    }

    // Wait for overview hydration
    await page.waitForTimeout(700);
    report.screensChecked.push('Executive Overview');

    // Verify Phase F (Virtual Office) is strictly absent from live UI!
    const fullShellText = await page.locator('body').innerText();
    if (/virtual\s*office|المكتب\s*الافتراضي/i.test(fullShellText)) {
      throw new Error('Phase F violation: Virtual Office reference detected in UI!');
    }
    report.virtualOfficeAbsent = true;

    // 2. Navigate across all global command center screens
    const openHome = () => page.locator('header nav button', { hasText: 'الرئيسية' }).first().click();
    const openAccountMenu = () => page.locator('header button[aria-label="حسابي"]').click();

    for (const label of ['الوكلاء', 'العروض', 'الرسائل', 'القرارات', 'التسويق', 'الرئيسية']) {
      const link = page.locator('header nav button', { hasText: label }).first();
      await link.click();
      await page.waitForTimeout(350);
      if ((await link.getAttribute('aria-current')) !== 'page') throw new Error(`Header link did not open its screen: ${label}`);
      report.screensChecked.push(label);
    }
    await page.locator('header button[aria-label="الإعدادات والخزنة"]').click();
    await page.waitForTimeout(350);
    report.screensChecked.push('الإعدادات والخزنة');
    await openAccountMenu();
    await page.locator('.popover button', { hasText: 'مراقبة وامتحان فيروز' }).click();
    await page.getByRole('button', { name: 'امتحن فيروز' }).click();
    await page.getByText(/^\d+ من 21$/).waitFor({ timeout: 60000 });
    await page.getByRole('button', { name: 'امتحن فيروز' }).waitFor({ timeout: 60000 });
    for (const width of [1440, 390]) {
      await page.setViewportSize({ width, height: 900 });
      await page.waitForTimeout(300);
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
      if (overflow > 0) throw new Error(`Fairouz monitor overflows by ${overflow}px at ${width}`);
      if (process.env.E2E_SHOTS) await page.screenshot({ path: `${process.env.E2E_SHOTS}/monitor-${width}.png` });
    }
    await page.setViewportSize({ width: 1440, height: 900 });
    report.screensChecked.push('مراقبة فيروز');
    await openAccountMenu();
    await page.locator('.popover button', { hasText: 'قائمة المنع (PDPL)' }).click();
    await page.waitForTimeout(350);
    report.screensChecked.push('قائمة المنع (PDPL)');

    // The search jumps to a screen, and Escape closes an open menu
    await page.locator('header input').fill('خزنة');
    await page.locator('header input').press('Enter');
    await page.waitForTimeout(350);
    if (!(await page.locator('main#main-content').innerText()).includes('خزنة')) throw new Error('Header search did not open the vault screen');
    await openAccountMenu();
    await page.keyboard.press('Escape');
    if ((await page.locator('.popover').count()) !== 0) throw new Error('Escape did not close the account menu');

    // 3. Navigate into every isolated workspace + key tabs including Phase 2.10 ICP Self-Learning
    for (const wsLabel of ['وكالة PHAROSLINE', 'يلا بروكر (YallaBroker)', 'سوبر ملعب (SuperMalaab)', 'دنت تاج (DentTag)']) {
      await page.locator('header button[aria-label="المشاريع"]').click();
      await page.locator('.popover button', { hasText: wsLabel }).click();
      await page.waitForTimeout(450);
      report.screensChecked.push(`Workspace:${wsLabel}`);
    }

    // The email campaign: people from the sheet copy, sending locked, one message open, no overflow
    await page.locator('header button[aria-label="المشاريع"]').click();
    await page.locator('.popover button', { hasText: 'يلا بروكر (YallaBroker)' }).click();
    await page.locator('header nav[aria-label="أقسام المشروع"] button', { hasText: 'حملة الإيميلات' }).click();
    await page.getByRole('button', { name: 'اقرا الشيت دلوقتي' }).click();
    await page.getByRole('heading', { name: /شخص في/ }).waitFor({ timeout: 20000 });
    await page.getByText('EG-001', { exact: true }).first().waitFor({ timeout: 20000 });
    if (!(await page.getByRole('button', { name: 'شغّل الإرسال' }).isDisabled())) throw new Error('The campaign can be started before anything is connected');
    const everyone = await page.locator('main details').count();
    await page.getByRole('button', { name: /^السعودية/ }).click();
    const saudis = await page.locator('main details').count();
    if (saudis === 0 || saudis >= everyone) throw new Error('The country filter of the campaign does not work');
    await page.locator('main details summary').first().click();
    await page.getByText('المتابعة بعد 4 أيام').first().waitFor();
    for (const width of [1440, 768, 390]) {
      await page.setViewportSize({ width, height: 900 });
      await page.waitForTimeout(300);
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
      if (overflow > 0) throw new Error(`Email campaign overflows by ${overflow}px at ${width}`);
      // On a phone the project's sections must be in sight without opening anything
      if (width === 390) await page.locator('header nav[aria-label="أقسام المشروع على الموبايل"] button', { hasText: 'حملة الإيميلات' }).waitFor({ state: 'visible' });
      if (process.env.E2E_SHOTS) await page.screenshot({ path: `${process.env.E2E_SHOTS}/campaign-${width}.png`, fullPage: true });
    }
    await page.setViewportSize({ width: 1440, height: 900 });
    report.screensChecked.push('حملة الإيميلات');
    await page.locator('header button[aria-label="المشاريع"]').click();
    await page.locator('.popover button', { hasText: 'دنت تاج (DentTag)' }).click();
    if ((await page.locator('header nav[aria-label="أقسام المشروع"] button', { hasText: 'حملة الإيميلات' }).count()) !== 0) throw new Error('The campaign shows up in another project');

    // Inside DentTag, inspect Content Studio, Smart Marketing, Social & Accounts, Catalog, and ICP & Self-Learning
    const wsTabs = ['استوديو المحتوى', 'التسويق الذكي', 'السوشيال والحسابات', 'الخدمات', 'ICP والمصادر'];
    for (const tabLabel of wsTabs) {
      await page.locator('header nav[aria-label="أقسام المشروع"] button', { hasText: tabLabel }).click();
      await page.waitForTimeout(400);
      report.screensChecked.push(`DentTag:${tabLabel}`);
    }

    // On a computer the same sheet is a dialog in the middle, and Escape closes it
    await page.locator('header nav[aria-label="أقسام المشروع"] button', { hasText: 'Leads' }).click();
    await page.locator('main').getByRole('button', { name: 'إضافة Lead يدوياً' }).click();
    const dialog = page.getByRole('dialog', { name: 'إضافة عميل محتمل' });
    await dialog.waitFor();
    await page.waitForTimeout(600);
    const frame = await dialog.boundingBox();
    if (Math.abs(frame.x + frame.width / 2 - 720) > 2 || Math.abs(frame.y + frame.height / 2 - 450) > 2) throw new Error('The dialog is not in the middle of the screen');
    if (process.env.E2E_SHOTS) await page.screenshot({ path: `${process.env.E2E_SHOTS}/dialog-1440.png` });
    await page.keyboard.press('Escape');
    await dialog.waitFor({ state: 'detached' });
    await page.locator('header nav[aria-label="أقسام المشروع"] button', { hasText: 'ICP والمصادر' }).click();
    await page.waitForTimeout(400);

    // Assert Phase 2.10 ICP Self-Learning Panel rendered properly inside ICP والمصادر tab!
    const icpText = await page.locator('main#main-content').innerText();
    if (!icpText.includes('محرك التعلم الذاتي للـ ICP') || !icpText.includes('20%')) {
      throw new Error('Phase 2.10 ICP Self-Learning Panel missing expected heading or 20% exploration badge!');
    }

    // Return to Executive Overview for WCAG, RTL/LTR, Dark/Light & 4-Viewport checks
    await openHome();
    await page.waitForTimeout(400);

    // 4. Test RTL <-> LTR Toggle
    const dirBefore = await page.evaluate(() => document.documentElement.dir);
    await openAccountMenu();
    await page.locator('.popover button', { hasText: 'English' }).click();
    await page.waitForTimeout(300);
    const dirAfterToggle = await page.evaluate(() => document.documentElement.dir);
    if (dirBefore === dirAfterToggle || dirAfterToggle !== 'ltr') {
      throw new Error(`RTL/LTR toggle failed: before=${dirBefore}, after=${dirAfterToggle}`);
    }
    // Switch back to Arabic RTL
    await page.locator('.popover button', { hasText: 'عربي' }).click();
    await page.waitForTimeout(300);
    const dirRestored = await page.evaluate(() => document.documentElement.dir);
    if (dirRestored !== 'rtl') {
      throw new Error(`RTL restore failed: got ${dirRestored}`);
    }
    report.rtlLtrVerified = true;

    // 5. Test Dark <-> Light Theme Toggle + WCAG 2.2 AA Contrast Check on both themes!
    const readThemeTokens = () =>
      page.evaluate(() => {
        const cs = getComputedStyle(document.documentElement);
        return {
          isDark: document.documentElement.classList.contains('dark'),
          canvas: cs.getPropertyValue('--bg-canvas').trim(),
          primary: cs.getPropertyValue('--text-primary').trim(),
          secondary: cs.getPropertyValue('--text-secondary').trim(),
          muted: cs.getPropertyValue('--text-muted').trim(),
        };
      });

    const darkTokens = await readThemeTokens();
    const darkBgApprox = parseHexColor('#211e1b'); // --panel in dark mode
    const darkContrast = {
      primary: Number(contrastRatio(parseHexColor(darkTokens.primary), darkBgApprox).toFixed(2)),
      secondary: Number(contrastRatio(parseHexColor(darkTokens.secondary), darkBgApprox).toFixed(2)),
      muted: Number(contrastRatio(parseHexColor(darkTokens.muted), darkBgApprox).toFixed(2)),
    };

    await page.locator('.popover button', { hasText: 'فاتح' }).click();
    await page.waitForTimeout(300);
    const lightTokens = await readThemeTokens();
    if (lightTokens.isDark === darkTokens.isDark) {
      throw new Error('Dark/Light theme toggle did not switch .dark class!');
    }
    const lightBgApprox = parseHexColor('#f1eee8'); // --shell in light mode, the darker of its two surfaces
    const lightContrast = {
      primary: Number(contrastRatio(parseHexColor(lightTokens.primary), lightBgApprox).toFixed(2)),
      secondary: Number(contrastRatio(parseHexColor(lightTokens.secondary), lightBgApprox).toFixed(2)),
      muted: Number(contrastRatio(parseHexColor(lightTokens.muted), lightBgApprox).toFixed(2)),
    };

    // Toggle back to Dark theme
    await page.locator('.popover button', { hasText: 'داكن' }).click();
    await page.waitForTimeout(250);
    await page.keyboard.press('Escape');
    report.darkLightVerified = true;

    for (const [mode, c] of [
      ['dark', darkContrast],
      ['light', lightContrast],
    ]) {
      if (c.primary < 4.5 || c.secondary < 4.5 || c.muted < 4.5) {
        throw new Error(`WCAG 2.2 AA contrast failure in ${mode} mode: ${JSON.stringify(c)}`);
      }
    }

    // 6. WCAG 2.2 AA Structural DOM Audit
    const domA11y = await page.evaluate(() => {
      const hasMain = Boolean(document.querySelector('main#main-content'));
      const hasHeader = Boolean(document.querySelector('header'));
      const navs = Array.from(document.querySelectorAll('nav'));
      const labeledNavs = navs.filter((n) => n.hasAttribute('aria-label') || n.hasAttribute('aria-labelledby')).length;
      const hasSkipLink = Boolean(document.querySelector('a.skip-to-main[href="#main-content"]'));

      const imgsWithoutAlt = Array.from(document.querySelectorAll('img')).filter(
        (img) => !img.hasAttribute('alt')
      ).length;

      const unnamedButtons = Array.from(document.querySelectorAll('button'))
        .filter((b) => {
          const rect = b.getBoundingClientRect();
          if (rect.width === 0 || rect.height === 0) return false;
          const label = (b.innerText || b.getAttribute('aria-label') || b.getAttribute('title') || '').trim();
          return label.length === 0;
        })
        .map((b) => b.outerHTML.slice(0, 120));

      const ids = Array.from(document.querySelectorAll('[id]')).map((el) => el.id);
      const duplicateIds = ids.filter((id, idx) => ids.indexOf(id) !== idx);

      return {
        htmlLang: document.documentElement.lang,
        htmlDir: document.documentElement.dir,
        hasMain,
        hasHeader,
        navCount: navs.length,
        labeledNavs,
        hasSkipLink,
        imgsWithoutAlt,
        unnamedButtons,
        duplicateIds,
      };
    });

    report.wcag = { darkContrast, lightContrast, domA11y };
    if (!domA11y.hasMain || !domA11y.hasHeader || !domA11y.hasSkipLink || domA11y.imgsWithoutAlt > 0 || domA11y.unnamedButtons.length > 0 || domA11y.duplicateIds.length > 0) {
      throw new Error(`WCAG DOM audit failed: ${JSON.stringify(domA11y)}`);
    }

    // 7. Responsive 4-Viewport Audit (390 / 768 / 1024 / 1440)
    const viewports = [
      { name: 'Mobile-390', width: 390, height: 844 },
      { name: 'Tablet-768', width: 768, height: 1024 },
      { name: 'Laptop-1024', width: 1024, height: 768 },
      { name: 'Desktop-1440', width: 1440, height: 900 },
    ];

    for (const vp of viewports) {
      await page.setViewportSize({ width: vp.width, height: vp.height });
      await page.waitForTimeout(350);

      const metrics = await page.evaluate(() => ({
        innerWidth: window.innerWidth,
        scrollWidth: document.documentElement.scrollWidth,
        overflowPx: Math.max(0, document.documentElement.scrollWidth - window.innerWidth),
      }));

      if (metrics.overflowPx > 2) {
        throw new Error(`Horizontal overflow at ${vp.name}: ${JSON.stringify(metrics)}`);
      }

      // On 390px mobile, verify hamburger drawer opens and closes cleanly!
      let mobileDrawerTested = false;
      if (vp.width === 390) {
        await page.locator('button[aria-label="Open Navigation"]').click();
        await page.waitForTimeout(250);
        const closeBtn = page.locator('button[aria-label="إغلاق القائمة الجانبية"], button[aria-label="Close Navigation"]').first();
        await closeBtn.waitFor({ state: 'visible', timeout: 3000 });
        await closeBtn.click();
        await page.waitForTimeout(200);
        mobileDrawerTested = true;
      }

      report.viewports.push({ ...vp, ...metrics, mobileDrawerTested });
    }

    // 8. The sales deck a customer opens: every slide fits its frame on a phone and on a computer
    const sharePath = await page.evaluate(async () => {
      const post = (url, body) =>
        fetch(url, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json', 'X-PHAROS-CSRF': '1' }, body: JSON.stringify(body) }).then((r) => r.json());
      const lead = await post('/api/w/yallabroker/leads', { businessName: 'شركة أفق للتطوير العقاري', industry: 'شركات تطوير عقاري', city: 'القاهرة الجديدة', preferredChannel: 'Email', permissionBasis: 'None' });
      const pitch = await post(`/api/w/yallabroker/leads/${lead.id}/pitch`, { language: 'ar' });
      return pitch.versions[0].presentation.publicSharePath;
    });
    for (const [width, height] of [[390, 844], [1440, 900]]) {
      await page.setViewportSize({ width, height });
      await page.goto(BASE_URL + sharePath);
      await page.locator('.sd-slide').first().waitFor();
      await page.evaluate(() => document.fonts.ready);
      for (let i = 0; i < 8; i++) {
        if (i > 0) await page.locator('footer button', { hasText: 'التالي' }).click();
        await page.waitForTimeout(650);
        const clipped = await page.locator('main .sd-slide').evaluate((slide) => {
          const box = slide.getBoundingClientRect();
          const outside = [...slide.querySelectorAll('h2, h3, p, b')].filter((el) => {
            const r = el.getBoundingClientRect();
            return r.width > 0 && (r.bottom > box.bottom + 1 || r.left < box.left - 1 || r.right > box.right + 1);
          });
          return outside.map((el) => el.textContent.slice(0, 40)).concat(document.documentElement.scrollWidth > innerWidth + 2 ? ['page overflow'] : []);
        });
        if (process.env.E2E_SHOTS) await page.screenshot({ path: `${process.env.E2E_SHOTS}/deck-${width}-${i + 1}.png`, fullPage: true });
        if (clipped.length > 0) throw new Error(`Deck slide ${i + 1} is cut off at ${width}px: ${clipped.join(' / ')}`);
      }
    }
    report.screensChecked.push('عرض العميل (/p)');
    await page.goto(BASE_URL);
    await page.waitForTimeout(900);
    if (process.env.E2E_SHOTS) await page.screenshot({ path: `${process.env.E2E_SHOTS}/home-1440.png` });

    // On a phone Fawzy opens over the whole screen, and the chat is one tap further
    await page.setViewportSize({ width: 390, height: 844 });
    await page.waitForTimeout(700);
    if (process.env.E2E_SHOTS) await page.screenshot({ path: `${process.env.E2E_SHOTS}/home-390.png` });
    // The bottom bar: every tab opens its screen, the pill stands on the open tab, and no screen is wider than the phone
    const shot = (name) => (process.env.E2E_SHOTS ? page.screenshot({ path: `${process.env.E2E_SHOTS}/${name}.png` }) : undefined);
    const dock = page.locator('nav[aria-label="التنقل السريع"]');
    const noOverflow = async (name) => {
      const wide = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth);
      if (wide > 0) throw new Error(`${name} is ${wide}px wider than the phone`);
    };
    for (const label of ['العروض', 'الرسائل', 'القرارات', 'الرئيسية']) {
      const tab = dock.getByRole('button', { name: label });
      await tab.click();
      await page.waitForTimeout(900);
      if ((await tab.getAttribute('aria-current')) !== 'page') throw new Error(`Bottom bar did not open: ${label}`);
      const [pill, box] = [await page.locator('.dock-pill').boundingBox(), await tab.boundingBox()];
      if (Math.abs(pill.x - box.x) > 2 || Math.abs(pill.width - box.width) > 2) throw new Error(`The pill is not on its tab: ${label}`);
      await noOverflow(label);
      await shot(`phone-${label}`);
    }
    await page.locator('button[aria-label="Open Navigation"]').click();
    await page.waitForTimeout(700);
    await shot('phone-menu');
    await page.keyboard.press('Escape');
    await page.getByRole('dialog', { name: 'القائمة' }).waitFor({ state: 'detached' });
    await dock.getByRole('button', { name: 'المشاريع' }).click();
    const sheet = page.getByRole('dialog', { name: 'افتح مشروع' });
    await sheet.waitFor();
    await page.waitForTimeout(600);
    await shot('phone-projects');
    await sheet.getByRole('button', { name: /يلا بروكر/ }).click();
    await sheet.waitFor({ state: 'detached' });
    const sections = page.locator('header nav[aria-label="أقسام المشروع على الموبايل"] button');
    for (let i = 0; i < (await sections.count()); i++) {
      await sections.nth(i).click();
      await page.waitForTimeout(900);
      const name = (await sections.nth(i).innerText()).trim();
      await noOverflow(name);
      await shot(`phone-section-${i}`);
    }
    await dock.getByRole('button', { name: 'الرئيسية' }).click();

    // The emergency stop needs a held finger: a tap does nothing
    const stop = page.getByRole('button', { name: /مطوّل/ });
    await stop.click();
    await page.waitForTimeout(500);
    if (!(await stop.innerText()).includes('لوقف')) throw new Error('A tap was enough to stop all sending');
    for (const after of ['لاستئناف', 'لوقف']) {
      await stop.hover();
      await page.mouse.down();
      await page.getByRole('button', { name: new RegExp(after) }).waitFor({ timeout: 6000 });
      await page.mouse.up();
    }
    await page.evaluate(() => window.scrollTo(0, 0));
    if (process.env.E2E_SHOTS) {
      await dock.getByRole('button', { name: 'القرارات' }).click();
      await page.waitForTimeout(130);
      await shot('phone-moving');
      await dock.getByRole('button', { name: 'الرئيسية' }).click();
      await page.evaluate(() => document.documentElement.classList.remove('dark'));
      await page.waitForTimeout(1200);
      await shot('phone-light');
      await page.setViewportSize({ width: 1440, height: 900 });
      await page.waitForTimeout(600);
      await shot('desktop-light');
      await page.setViewportSize({ width: 390, height: 844 });
      await page.evaluate(() => document.documentElement.classList.add('dark'));
    }
    report.screensChecked.push('شريط الموبايل');

    await page.locator('[title^="فيروز —"]').click({ force: true });
    const stage = page.getByRole('dialog', { name: 'فيروز' });
    await stage.waitFor();
    await page.waitForTimeout(900);
    for (const [width, height] of [[390, 844], [360, 640]]) {
      await page.setViewportSize({ width, height });
      await page.waitForTimeout(400);
      if (process.env.E2E_SHOTS) await page.screenshot({ path: `${process.env.E2E_SHOTS}/fawzy-${width}.png` });
      const box = await stage.boundingBox();
      if (Math.round(box.width) !== width || Math.round(box.height) !== height) throw new Error(`Fawzy does not fill a ${width}x${height} phone`);
      const robot = await stage.getByAltText('فيروز').boundingBox();
      if (robot.height < height * 0.45) throw new Error(`Fawzy is too small at ${width}x${height}: ${robot.height}px`);
    }
    await stage.getByRole('button', { name: 'المحادثة' }).click();
    await page.getByText('المحادثة والأوامر').waitFor();
    await stage.waitFor({ state: 'hidden', timeout: 3000 });
    report.screensChecked.push('فيروز ملء الشاشة');
    await page.setViewportSize({ width: 1440, height: 900 });

    if (consoleErrors.length > 0 || pageErrors.length > 0 || serverErrors.length > 0) {
      throw new Error(
        `Runtime errors detected! console=${JSON.stringify(consoleErrors)} page=${JSON.stringify(pageErrors)} http5xx=${JSON.stringify(serverErrors)}`
      );
    }

    report.passed = true;
    console.log(JSON.stringify(report, null, 2));
  } finally {
    await browser.close();
  }
}

runAudit().catch((err) => {
  console.error('E2E_AUDIT_FAILED:', err.message);
  process.exit(1);
});
