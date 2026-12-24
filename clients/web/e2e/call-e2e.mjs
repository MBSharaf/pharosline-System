// The live call with Fairouz on a phone. By default a stand-in plays Google's side, so the test needs no key.
// Real call: E2E_LIVE_TICKETS=<file with one ticket JSON per line> E2E_MIC_WAV=<recorded questions> (see docs/09-production.md)
import fs from 'node:fs';
import { chromium } from 'playwright-core';

const BASE_URL = process.env.BASE_URL || 'http://127.0.0.1:4177';
const LIVE = process.env.E2E_LIVE_TICKETS;
const chrome = [process.env.CHROME_PATH, 'C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', '/usr/bin/google-chrome'].find((p) => p && fs.existsSync(p));

const check = (ok, what) => {
  if (!ok) throw new Error(what);
  console.log('  ok:', what);
};
const until = async (what, probe, ms = 8000) => {
  const end = Date.now() + ms;
  while (Date.now() < end) {
    const value = await probe();
    if (value) return value;
    await new Promise((r) => setTimeout(r, 60));
  }
  throw new Error(`Timed out: ${what}`);
};
const tone = (seconds) => {
  const pcm = new Int16Array(24000 * seconds).map((_, i) => Math.sin(i / 12) * 3000);
  return Buffer.from(pcm.buffer).toString('base64');
};

const browser = await chromium.launch({
  executablePath: chrome,
  headless: true,
  args: [
    '--no-sandbox',
    '--autoplay-policy=no-user-gesture-required',
    '--use-fake-ui-for-media-stream',
    '--use-fake-device-for-media-stream',
    ...(process.env.E2E_MIC_WAV ? [`--use-file-for-fake-audio-capture=${process.env.E2E_MIC_WAV}%noloop`] : []),
  ],
});

try {
  const page = await (await browser.newContext({ viewport: { width: 390, height: 844 }, locale: 'ar-EG' })).newPage();
  const problems = [];
  page.on('pageerror', (e) => problems.push(String(e)));
  await page.route(/^https:\/\/fonts\./, (route) => route.fulfill({ status: 200, contentType: 'text/css', body: '' }));

  const starts = [];
  await page.route('**/api/fawzy/call/start', async (route) => {
    starts.push(route.request().postDataJSON());
    // A ticket opens a call only within a minute, so it is made while the app starts and picked up here
    const ticket = LIVE && (await until('ticket', () => fs.existsSync(LIVE) && fs.readFileSync(LIVE, 'utf8').trim().split('\n')[starts.length - 1], 60000));
    await route.fulfill({ json: ticket ? JSON.parse(ticket) : { url: 'wss://generativelanguage.googleapis.com/stand-in', model: 'stand-in', expiresAt: '' } });
  });

  let google = null;
  const heard = [];
  if (!LIVE) {
    await page.routeWebSocket(/generativelanguage/, (ws) => {
      google = ws;
      ws.onMessage((raw) => heard.push(JSON.parse(raw)));
    });
  }
  const tell = (message) => google.send(JSON.stringify(message));

  await page.goto(BASE_URL, { waitUntil: 'networkidle' });
  if (await page.locator('input[type="password"]').count()) {
    await page.locator('input[type="email"]').fill('owner@pharosline.com');
    await page.locator('input[type="password"]').fill('StrongPass!2026#');
    await page.locator('form button[type="submit"]').click();
  }
  await page.waitForSelector('main#main-content');

  if (LIVE) {
    const t0 = Date.now();
    const log = (...a) => console.log(((Date.now() - t0) / 1000).toFixed(1).padStart(5), ...a);
    let said = '';
    let asked = '';
    let audioAt = 0;
    page.on('websocket', (ws) => {
      if (!ws.url().includes('generativelanguage')) return;
      ws.on('close', () => log('socket closed'));
      ws.on('framesent', ({ payload }) => String(payload).includes('toolResponse') && log('  tool answer', String(payload).slice(0, 260)));
      ws.on('framereceived', ({ payload }) => {
        const m = JSON.parse(payload.toString());
        if (m.setupComplete) log('connected');
        if (m.toolCall) log('  tool call', JSON.stringify(m.toolCall.functionCalls.map((f) => [f.name, f.args])));
        const c = m.serverContent;
        if (!c) return;
        if (c.modelTurn && !audioAt) log('  voice starts', (audioAt = 1) && '');
        if (c.inputTranscription) asked += c.inputTranscription.text ?? '';
        if (c.outputTranscription) said += c.outputTranscription.text ?? '';
        if (c.interrupted) log('  INTERRUPTED after:', said);
        if (c.turnComplete || c.interrupted) {
          log('owner:', asked, '| fairouz:', said);
          asked = said = '';
          audioAt = 0;
        }
      });
    });
    await page.getByRole('button', { name: 'كلّم فيروز' }).first().click();
    for (const s of [6, 14, 30]) {
      await until('time', () => Date.now() - t0 > s * 1000, 60000);
      await page.screenshot({ path: `${process.env.E2E_SHOTS ?? '.'}/call-${s}.png` });
    }
    await until('time', () => Date.now() - t0 > Number(process.env.E2E_CALL_SECONDS ?? 50) * 1000, 120000);
    await page.screenshot({ path: `${process.env.E2E_SHOTS ?? '.'}/call-end.png` });
  } else {
    await page.locator('button', { hasText: 'كلّم فيروز' }).first().click();
    const stage = page.getByRole('dialog', { name: 'فيروز' });
    await stage.waitFor();
    await until('setup sent', () => heard.find((m) => m.setup));
    tell({ setupComplete: {} });
    tell({ sessionResumptionUpdate: { newHandle: 'handle-1', resumable: true } });
    await stage.getByText('في مكالمة معاك').waitFor();
    check(await until('greeting asked', () => heard.find((m) => m.realtimeInput?.text)), 'the call connects and she is asked to greet');

    heard.length = 0;
    await page.waitForTimeout(1000);
    const chunks = heard.filter((m) => m.realtimeInput?.audio);
    check(chunks.length >= 15 && chunks.length <= 40, `the microphone streams about 25 chunks a second (${chunks.length})`);
    check(chunks[0].realtimeInput.audio.mimeType === 'audio/pcm;rate=16000' && Buffer.from(chunks[0].realtimeInput.audio.data, 'base64').length === 1280, 'as 16 kHz, 40 ms pieces');

    tell({ serverContent: { inputTranscription: { text: 'عندنا كام عميل؟' } } });
    tell({ toolCall: { functionCalls: [{ id: 'a', name: 'get_numbers', args: {} }] } });
    const numbers = await until('numbers answered', () => heard.find((m) => m.toolResponse));
    const result = numbers.toolResponse.functionResponses[0].response.result;
    check(typeof result.new_leads_today === 'number' && result.projects.length === 4, 'she gets the real numbers of the four projects');

    tell({ serverContent: { turnComplete: true } });
    tell({ serverContent: { modelTurn: { parts: [{ inlineData: { data: tone(6) } }] }, outputTranscription: { text: 'عندنا عملاء جداد يا ريس' } } });
    await stage.getByText('عندنا عملاء جداد يا ريس').waitFor();
    check(await until('speaking', () => stage.locator('.fawzy-talk').count()), 'her words show and her mouth moves');
    tell({ serverContent: { interrupted: true } });
    await until('stopped', async () => (await stage.locator('.fawzy-talk').count()) === 0, 700);
    check(true, 'she stops at once when interrupted');

    heard.length = 0;
    tell({ serverContent: { outputTranscription: { text: 'نزّلتلك الكارت يا ريس' } } });
    tell({ serverContent: { turnComplete: true } });
    await until('reminder', () => heard.find((m) => m.realtimeInput?.text?.includes('request_action')));
    check(true, 'a card she only talked about is caught and she is told to make it');

    heard.length = 0;
    tell({ toolCall: { functionCalls: [{ id: 'b', name: 'request_action', args: { action: 'run_leads', project: 'denttag' } }] } });
    const card = await until('card answered', () => heard.find((m) => m.toolResponse));
    check(card.toolResponse.functionResponses[0].response.result.created === true, 'an order becomes an approval card');
    await page.getByRole('button', { name: 'تأكيد التنفيذ' }).waitFor();
    await page.waitForTimeout(700); // the chat has scrolled to its end
    const confirm = await page.getByRole('button', { name: 'تأكيد التنفيذ' }).boundingBox();
    check(confirm.y > 0 && confirm.y + confirm.height < 700, 'and the card is in view, not scrolled away');
    if (process.env.E2E_SHOTS) await page.screenshot({ path: `${process.env.E2E_SHOTS}/call-card.png` });
    check((await page.getByText('عندنا كام عميل؟').count()) > 0, 'the transcript is in the chat');

    heard.length = 0;
    google.close();
    await until('second start', () => starts.length === 2);
    check(starts[0].resumeHandle === null && starts[1].resumeHandle === 'handle-1', 'a dropped line reconnects and continues the same call');
    await until('setup sent again', () => heard.find((m) => m.setup));
    tell({ setupComplete: {} });
    await until('microphone back', () => heard.find((m) => m.realtimeInput?.audio));
    check(!heard.some((m) => m.realtimeInput?.text), 'without greeting again');

    tell({ toolCall: { functionCalls: [{ id: 'c', name: 'open_screen', args: { screen: 'inbox' } }] } });
    const hangUp = page.getByRole('button', { name: 'اقفل المكالمة', exact: true });
    await until('the drawer closed', async () => (await hangUp.count()) === 1 && (await page.getByRole('button', { name: 'تأكيد التنفيذ' }).count()) === 0);
    check((await page.locator('main').innerText()).includes('الرسائل'), 'she opens a screen, steps aside, and stays on the line');

    await hangUp.click();
    await until('call ended', async () => (await hangUp.count()) === 0);
    heard.length = 0;
    await page.waitForTimeout(500);
    check(heard.length === 0, 'after hanging up nothing more is sent');

    await page.locator('button[aria-label="Open Navigation"]').click();
    await page.locator('aside button', { hasText: 'مراقبة وامتحان فيروز' }).click();
    const row = page.locator('main details', { hasText: 'عندنا كام عميل؟' }).first();
    await row.locator('summary').click();
    const text = await row.innerText();
    check(text.includes('مكالمة') && text.includes('قرت أرقام النهاردة') && text.includes('عندنا عملاء جداد يا ريس'), 'the monitor shows the question, where she looked and her answer');
    if (process.env.E2E_SHOTS) await page.screenshot({ path: `${process.env.E2E_SHOTS}/monitor-call.png`, fullPage: true });
  }
  if (problems.length) throw new Error(`Page errors: ${problems.join(' | ')}`);
  console.log('CALL_E2E passed');
} catch (err) {
  console.error('CALL_E2E_FAILED:', err.message);
  process.exitCode = 1;
} finally {
  await browser.close();
}
