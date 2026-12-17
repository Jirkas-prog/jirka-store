// node variants.cjs <Store.Android/Ui or checkout root>
// The document and gestures are real. Native preferences are simulated from the observed
// WebView navigation, then restored into a newly loaded document. No Android device is used.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const { createHash } = require('node:crypto');
const { chromium } = require('playwright');

assert(process.argv[2], 'Usage: node variants.cjs <UI folder or checkout root>');
const dir = path.resolve(process.argv[2]);
const ui = ['', 'Ui', 'Store.Android/Ui', 'src/Store.Android/Ui']
  .map(s => path.join(dir, s)).find(p => fs.existsSync(path.join(p, 'store.js')));
assert(ui, 'No Android WebView templates found');
const read = f => fs.readFileSync(path.join(ui, f), 'utf8');
const image = f => fs.readFileSync(f, 'base64');
const mark = path.resolve(ui, '../../Store.Windows/DockAssets/icons/jirka-store-android.png');
const html = read('index.html')
  .replace('/*STORE_CSS*/', () => read('store.css'))
  .replace('/*STORE_JS*/', () => read('store.js'))
  .replace(/%%WALL(\d)%%/g, (_, i) => image(path.join(ui, 'tone-' + i + '.jpg')))
  .replaceAll('%%MARK%%', fs.existsSync(mark) ? image(mark) :
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=');
assert(!/\/\*STORE_(CSS|JS)\*\/|%%(MARK|WALL\d)%%/.test(html), 'Incomplete WebView document');
const origin = 'https://store.invalid/';
const variants = ['flow', 'cards', 'cube', 'wave'];
const buttons = '#modal button[data-motion-style]';
const apps = Array.from({ length: 36 }, (_, i) => ({
  id: 'example-' + i, name: String.fromCharCode(65 + i % 26) + ' • ' + (i + 1),
  description: 'Sample Android app', kind: 'apk', version: '1.0.0', installed: '',
  update: false, self: false, repository: true, icon: '', shot: ''
}));

async function test(browser) {
  const page = await browser.newPage({
    viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true,
    deviceScaleFactor: 1, offline: true, reducedMotion: 'no-preference', serviceWorkers: 'block'
  });
  const errors = [], actions = [];
  let phase = 'initialization', lang = 'cs', saved;
  try {
    page.setDefaultTimeout(5000);
    page.on('pageerror', e => errors.push(e.message));
    await page.route('**/*', route => {
      const r = route.request();
      if (r.url() === origin && r.isNavigationRequest())
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: html });
      errors.push('Unexpected request outside the embedded document');
      return route.abort();
    });
    const cdp = await page.context().newCDPSession(page);
    await cdp.send('Page.enable');
    cdp.on('Page.frameRequestedNavigation', ({ url }) => {
      if (url.startsWith('jirkastore:')) actions.push(url);
    });
    await page.clock.install({ time: new Date('2026-01-01T10:00:00Z') });
    await page.clock.pauseAt(new Date('2026-01-01T10:00:01Z'));
    const step = ms => page.clock.runFor(ms);
    // WAAPI sheets use the compositor clock, independent of Playwright's JS clock.
    const finishSheets = () => page.evaluate(() => Promise.all(document.getAnimations()
      .filter(a => a.effect.getTiming().iterations !== Infinity)
      .map(a => a.finished.then(() => undefined, () => undefined))));
    const send = async (extra = {}) => {
      await page.evaluate(m => window.storeState(m), {
        lang, skin: 'dock', wall: 0, version: '1.0.5', apps, favorites: ['example-2'],
        source: origin + 'catalog.json', reduceMotion: false, motionStyle: saved, ...extra
      });
      await step(64);
    };
    const load = async () => {
      await page.goto(origin);
      await send();
      await page.evaluate(() => document.fonts.ready.then(() => undefined));
    };
    const back = async () => {
      assert.equal(await page.evaluate(() => window.storeBack()), true, 'Back unexpectedly exited the Store');
      await step(700);
      await finishSheets();
    };
    const settled = async index => {
      await step(700);
      const state = await page.evaluate(() => {
        const grid = document.querySelector('.viewport .grid');
        return {
          page: document.querySelector('.pages [aria-current="page"]')?.dataset.cmd,
          count: document.querySelectorAll('.viewport .grid').length,
          dragging: !!document.querySelector('#store[data-drag]'),
          hiddenOrMoving: !!(grid?.hasAttribute('aria-hidden') || grid?.style.transform),
          modal: !!document.querySelector('#modal > *') || document.querySelector('#view').inert
        };
      });
      assert.deepEqual(state, { page: 'page:' + index, count: 1, dragging: false, hiddenOrMoving: false, modal: false });
    };
    async function settings(expected) {
      if (!(await page.locator(buttons).count())) {
        await page.locator('[data-cmd="settings"]').first().evaluate(b => b.click());
        await step(400);
      }
      await finishSheets();
      assert.equal(await page.locator('html').getAttribute('lang'), lang);
      assert.equal(await page.locator('#modal [role="dialog"]').getAttribute('aria-label'),
        lang === 'cs' ? 'Nastavení' : 'Settings');
      const list = await page.locator(buttons).evaluateAll(nodes => nodes.map(n => ({
        style: n.dataset.motionStyle, pressed: n.getAttribute('aria-pressed'),
        label: (n.getAttribute('aria-label') || n.innerText).trim(), visible: !!n.getClientRects().length
      })));
      assert.deepEqual(list.map(n => n.style).sort(), [...variants].sort(), 'Motion options must be unique');
      for (const n of list) {
        assert(n.visible && n.label, 'Missing label for ' + n.style);
        assert.equal(n.pressed, String(n.style === expected), 'Wrong pressed state for ' + n.style);
      }
      return Object.fromEntries(list.map(n => [n.style, n.label]));
    }
    const touch = (type, x, y) => cdp.send('Input.dispatchTouchEvent', {
      type, touchPoints: x == null ? [] : [{ x, y, id: 1, radiusX: 2, radiusY: 2, force: 0.6 }]
    });
    async function hold() {
      const rect = await page.locator('.viewport').boundingBox();
      assert(rect && rect.width > 150 && rect.height > 100, 'Missing Dock viewport');
      const x = Math.round(rect.x + rect.width * .79), y = Math.round(rect.y + rect.height * .45);
      await touch('touchStart', x, y);
      for (let i = 1; i <= 7; i++) {
        await step(16);
        await touch('touchMove', x - Math.round(rect.width * .48 * i / 7), y + 2);
      }
      await step(32);
      assert.equal(await page.locator('#store').getAttribute('data-drag'), 'page', 'Actual drag was not recognized');
      return rect;
    }
    async function midpoint() {
      const clip = await hold();
      assert.equal(await page.locator('.viewport .grid').count(), 2, 'Expected both pages during movement');
      // Compare just the viewport at the same touch displacement. Geometry also has
      // to change, so a change in text or a page indicator alone cannot pass.
      const geometry = await page.evaluate(() => [...document.querySelectorAll('.viewport .grid, .viewport .tile, .viewport .icon')].map(n => {
        const s = getComputedStyle(n), r = n.getBoundingClientRect();
        return [s.transform, s.transformOrigin, s.opacity, s.filter, s.clipPath, s.translate, s.scale, s.rotate,
          ...[r.x, r.y, r.width, r.height].map(v => Math.round(v * 10))];
      }));
      const image = await page.screenshot({ clip, scale: 'css', animations: 'allow', caret: 'hide' });
      await touch('touchEnd');
      await settled(1);
      await back();
      await settled(0);
      return { geometry: JSON.stringify(geometry), hash: createHash('sha256').update(image).digest('hex') };
    }

    await load();
    await settled(0);
    const frames = new Map(), labels = {};
    for (const style of ['cards', 'cube', 'wave', 'flow']) {
      phase = 'select ' + style;
      await settings(saved || 'flow');
      const choice = page.locator(buttons + '[data-motion-style="' + style + '"]');
      const point = await choice.evaluate(b => {
        b.scrollIntoView({ block: 'center', behavior: 'instant' });
        const r = b.getBoundingClientRect();
        return [r.left + r.width / 2, r.top + r.height / 2];
      });
      await step(50);
      await page.touchscreen.tap(...point);
      await step(80);
      assert.deepEqual(actions, ['jirkastore://ui/motionStyle?value=' + style], 'Unexpected native command');
      saved = new URL(actions.shift()).searchParams.get('value');
      await send();
      labels[lang] = await settings(style);
      await back();
      await settled(0);
      phase = 'fresh document / ' + style;
      lang = lang === 'cs' ? 'en' : 'cs';
      await load();
      labels[lang] = await settings(style);
      await back();
      await settled(0);
      // Capture each variant with the same language, app order and viewport.
      lang = 'cs';
      await send();
      await settled(0);
      phase = 'swipe / ' + style;
      const frame = await midpoint();
      for (const [other, previous] of frames) {
        assert.notEqual(frame.hash, previous.hash, style + ' looks identical to ' + other);
        assert(frame.geometry !== previous.geometry, style + ' has the same motion as ' + other);
      }
      frames.set(style, frame);
      await hold();
      await touch('touchCancel');
      await settled(0);
      assert.deepEqual(actions, [], 'Swipe must not issue an app or preference command');
      console.log('PASS', style, frame.hash.slice(0, 12));
    }
    assert.notDeepEqual(labels.cs, labels.en, 'The same labels were shown in both languages');
    for (const mode of ['native', 'system']) {
      phase = 'reduced motion / ' + mode;
      await page.emulateMedia({ reducedMotion: mode === 'system' ? 'reduce' : 'no-preference' });
      for (const style of variants) {
        await send({ motionStyle: style, reduceMotion: mode === 'native' });
        assert(await page.locator('#store[data-static]').count(), 'Reduced motion ignored');
        await hold();
        assert.equal(await page.locator('.viewport .grid:visible').count(), 1, 'Reduced motion overlaid pages');
        assert.equal(await page.evaluate(() => document.getAnimations().length), 0);
        await touch('touchEnd');
        await settled(1);
        await back();
        await settled(0);
      }
    }
    assert.deepEqual(actions, []);
    assert.deepEqual(errors, []);
    console.log('PASS: 4 distinct frames, native command and simulated preference restore, CS/EN, Back, cancel, both motion restrictions.');
  } catch (e) {
    throw new Error(phase + ': ' + e.message);
  } finally { await page.close(); }
}

(async () => {
  const browser = await chromium.launch({
    channel: process.env.STORE_CHROMIUM_CHANNEL || undefined, headless: true,
    args: ['--disable-background-networking', '--disable-sync']
  });
  try { await test(browser); } finally { await browser.close(); }
})().catch(err => { console.error(err.message); process.exitCode = 1; });
