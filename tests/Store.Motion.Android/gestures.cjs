// Load the exact WebView templates with test data. No Android device, store feed or APK is used.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { chromium } = require('playwright');

const src = path.resolve(__dirname, '../../src');
const ui = path.join(src, 'Store.Android/Ui');
const read = file => fs.readFileSync(path.join(ui, file), 'utf8');
const image = file => fs.readFileSync(file, 'base64');
const mark = image(path.join(src, 'Store.Windows/DockAssets/icons/jirka-store-android.png'));
const html = read('index.html')
  .replace('/*STORE_CSS*/', () => read('store.css'))
  .replace('/*STORE_JS*/', () => read('store.js'))
  .replace(/%%WALL(\d)%%/g, (_, i) => image(path.join(ui, 'tone-' + i + '.jpg')))
  .replaceAll('%%MARK%%', mark);

const portrait = { width: 390, height: 844 };
const landscape = { width: 844, height: 390 };
const origin = 'https://store.invalid/';
const apps = Array.from({ length: 30 }, (_, i) => ({
  id: 'example-' + i, name: 'Example ' + i, description: 'Sample Android app', kind: 'apk',
  version: '1.0.0', installed: '', update: false, self: false, repository: true, icon: '', shot: ''
}));
const initial = {
  lang: 'en', skin: 'dock', reduceMotion: false, wall: 0, version: '1.0.3',
  apps, favorites: [], source: origin + 'catalog.json'
};

async function runCase(browser, label, test) {
  const page = await browser.newPage({
    viewport: portrait, deviceScaleFactor: 1.75, isMobile: true, hasTouch: true,
    reducedMotion: 'no-preference', serviceWorkers: 'block', offline: true
  });
  const errors = [];
  try {
    page.setDefaultTimeout(4000);
    page.on('pageerror', e => errors.push(e.message));
    await page.route('**/*', route => {
      if (route.request().url() === origin && route.request().isNavigationRequest()) {
        return route.fulfill({ contentType: 'text/html; charset=utf-8', body: html });
      }
      errors.push('Unexpected request outside the embedded document');
      return route.abort();
    });
    const cdp = await page.context().newCDPSession(page);
    await cdp.send('Page.enable');
    cdp.on('Page.frameRequestedNavigation', e => {
      if (e.url.startsWith('jirkastore:')) errors.push('Unexpected native action ' + e.url.split('?')[0]);
    });

    // Control the JS animation clock so a slow machine cannot finish a transition
    // between pointer-down and the assertion. The browser still dispatches real touch events.
    await page.clock.install({ time: new Date('2026-01-01T10:00:00Z') });
    await page.clock.pauseAt(new Date('2026-01-01T10:00:01Z'));
    await page.goto(origin);
    const step = ms => page.clock.runFor(ms);
    const send = overrides => page.evaluate(model => window.storeState(model), { ...initial, ...overrides });
    const back = () => page.evaluate(() => window.storeBack());
    const cmd = name => page.evaluate(n => document.querySelector('[data-cmd="' + n + '"]').click(), name);
    const touch = (type, points) => cdp.send('Input.dispatchTouchEvent', {
      type, touchPoints: points.map(([x, y], i) => ({ x, y, id: i + 1, radiusX: 2, radiusY: 2, force: 0.6 }))
    });
    const down = p => touch('touchStart', [p]);
    const up = () => touch('touchEnd', []);
    const cancel = () => touch('touchCancel', []);
    async function drag([x, y], dx, dy, release = true) {
      await down([x, y]);
      for (let i = 1; i <= 6; i++) {
        await step(16);
        await touch('touchMove', [[x + dx * i / 6, y + dy * i / 6]]);
      }
      if (release) await up();
    }
    const position = (selector, x = .5, y = .5) => page.evaluate(([selector, x, y]) => {
      const box = document.querySelector(selector).getBoundingClientRect();
      return [Math.round(box.left + x * box.width), Math.round(box.top + y * box.height)];
    }, [selector, x, y]);
    const idle = async index => {
      await step(500);
      const state = await page.evaluate(() => ({
        current: document.querySelector('.pages [aria-current="page"]')?.dataset.cmd,
        grids: document.querySelectorAll('.viewport .grid').length,
        moving: !!document.querySelector('#store[data-drag], .viewport .grid[aria-hidden]') || !!document.querySelector('.grid')?.style.transform,
        modal: !!document.querySelector('#modal > *') || document.querySelector('#view').inert
      }));
      assert.deepEqual(state, { current: 'page:' + index, grids: 1, moving: false, modal: false });
    };
    const animation = async (ms = 48) => {
      await cmd('page:next');
      await step(ms);
      assert.equal(await page.locator('.viewport .grid').count(), 2, 'Expected a transition in progress');
    };
    const renderDone = () => page.evaluate(async () => {
      await Promise.all(document.getAnimations().filter(a => a.effect.getTiming().iterations !== Infinity)
        .map(a => a.finished.catch(() => {})));
    });
    await send({});
    await step(50);
    await renderDone();
    await test({ page, send, step, down, up, drag, cancel, position, cmd, back, idle, animation, renderDone });
    assert.deepEqual(errors, []);
    console.log('PASS', label);
  } catch (e) {
    throw new Error(label + ': ' + e.message);
  } finally {
    await page.close();
  }
}

const cases = {
  async paging({ page, drag, position, idle, cancel, back, animation, cmd, step, up }) {
    const start = await position('.viewport', .78, .45);
    await drag(start, -155, 4, false);
    assert.equal(await page.locator('#store').getAttribute('data-drag'), 'page');
    await cancel();
    await idle(0);
    await drag(start, -180, 5);
    await idle(1);
    await drag(await position('.viewport', .15, .4), 170, 2);
    await idle(0);
    await animation();
    await cmd('page:prev');
    await idle(0);
    await animation();
    assert.equal(await back(), true, 'Back during animation must not exit the Store');
    await idle(0);
    await drag(start, -152, 3, false);
    assert.equal(await back(), true, 'Back during a drag must not exit the Store');
    await cancel();
    await idle(0);
    await animation();
    await drag(await position('.viewport', .1, .4), 220, 0);
    await idle(0);
    await drag(start, -25, 0, false);
    await step(180);
    await up();
    await idle(0);
  },

  async interruption({ page, animation, step, down, up, back, idle, send }) {
    const gridPosition = () => page.locator('.grid').first().evaluate(n => n.style.transform);
    for (const [ms, reason] of [[48, 'tap'], [160, 'hold'], [64, 'back'], [80, 'reduce']]) {
      await animation(ms);
      const point = await page.evaluate(() => {
        const panel = document.querySelector('.viewport').getBoundingClientRect();
        return [...document.querySelectorAll('.viewport .icon')].map(e => {
          const b = e.getBoundingClientRect();
          return [b.x + b.width / 2, b.y + b.height / 2];
        }).find(([x,y]) => x > panel.left + 12 && x < panel.right - 12 && y > panel.top && y < panel.bottom);
      });
      assert.ok(point, 'Expected a visible app icon');
      await down(point);
      const frozen = await gridPosition();
      await step(reason === 'hold' ? 450 : 32);
      assert.equal(await gridPosition(), frozen, 'The page must stay under the finger');
      if (reason === 'back') assert.equal(await back(), true);
      if (reason === 'reduce') await send({ reduceMotion: true });
      await up();
      await idle(reason === 'back' ? 0 : 1);
      if (reason !== 'back') assert.equal(await back(), true);
      await idle(0);
    }
  },

  async reducedMotion({ page, send, drag, position, up, idle, back, step }) {
    await send({ reduceMotion: true });
    await drag(await position('.viewport', .78, .45), -148, 0, false);
    assert.equal(await page.locator('.viewport .grid:visible').count(), 1, 'Never overlay two static grids');
    assert.equal(await page.evaluate(() => document.getAnimations().length), 0);
    await up();
    await idle(1);
    await back();
    await send({ reduceMotion: false });
    await page.emulateMedia({ reducedMotion: 'reduce' });
    await step(48);
    await page.waitForSelector('#store[data-static]', { state: 'attached' });
    assert.equal(await page.evaluate(() => document.getAnimations().length), 0);
  },

  async orientation({ page, drag, position, cancel, idle, animation, send, step }) {
    const rotate = async (size, columns) => {
      await page.setViewportSize(size);
      await page.waitForFunction(count => Number(document.querySelector('.viewport').style.getPropertyValue('--cols')) === count, columns);
      await step(60);
    };
    await drag(await position('.viewport', .78, .5), -138, 0, false);
    await rotate(landscape, 6);
    await cancel();
    await idle(0);
    await rotate(portrait, 3);
    await animation();
    await send({ lang: 'cs' });
    await rotate(landscape, 6);
    await idle(0);
    assert.equal(await page.locator('html').getAttribute('lang'), 'cs');
  },

  async deferredMedia({ page, animation, send, idle, back }) {
    const incoming = [{ ...apps[0], id: 'new-example' }, ...apps.slice(1)];
    const media = () => page.evaluate(icon => window.storeMedia('new-example', icon, ''), 'data:image/png;base64,' + mark);
    const icon = page.locator('[data-img="new-example"] img');
    await animation();
    await send({ apps: incoming });
    await media();
    await idle(1);
    await back();
    await idle(0);
    assert.equal(await icon.count(), 1, 'Keep media received before the queued state is drawn');
    await animation();
    await send({ apps: incoming });
    await media();
    await send({ apps: incoming, source: origin + 'other.json' });
    await idle(1);
    await back();
    await idle(0);
    assert.equal(await icon.count(), 0, 'Never reuse queued media from another catalog');
  },

  async listScroll({ page, send, renderDone, drag, step, back }) {
    await send({ skin: 'desk' });
    await renderDone();
    await drag([132, 610], -8, -325);
    await step(80);
    await page.waitForFunction(() => document.querySelector('#scroll').scrollTop > 90);
    assert.equal(await page.locator('.tabs .on').getAttribute('data-cmd'), 'group:0');
    assert.equal(await page.locator('#modal > *').count(), 0);
    assert.equal(await back(), false);
  },

  async categories({ page, send, renderDone, drag, cancel, back }) {
    await send({ skin: 'desk' });
    await renderDone();
    const active = () => page.locator('.tabs .on').getAttribute('data-cmd');
    await drag([270, 405], -175, 4, false);
    await cancel();
    assert.equal(await active(), 'group:0');
    await drag([270, 405], -175, 4);
    assert.equal(await active(), 'group:1');
    assert.equal(await back(), true);
    assert.equal(await active(), 'group:0');
    assert.equal(await page.locator('#modal > *').count(), 0);
  },

  async details({ page, cmd, drag, cancel, renderDone, position, idle, back }) {
    await page.evaluate(([icon, shot]) => window.storeMedia('example-0', icon, shot),
      ['data:image/png;base64,' + mark, 'data:image/jpeg;base64,' + image(path.join(ui, 'tone-0.jpg'))]);
    await cmd('info:example-0');
    await renderDone();
    await cmd('zoom');
    assert.equal(await page.locator('.zoom img').count(), 1);
    assert.equal(await back(), true);
    await renderDone();
    await drag(await position('#modal .sheetHead'), 0, 100, false);
    await cancel();
    await renderDone();
    assert.equal(await page.locator('#modal .detail').count(), 1);
    await drag(await position('#modal .sheetHead'), 0, 160);
    await renderDone();
    await idle(0);
  },

  async sheetScroll({ page, cmd, renderDone, drag, step, back }) {
    await page.setViewportSize({ width: 360, height: 580 });
    await step(50);
    await cmd('settings');
    await renderDone();
    await drag([162, 460], 0, -184);
    await step(75);
    await page.waitForFunction(() => document.querySelector('#modal .sheet')?.scrollTop > 0);
    assert.equal(await page.locator('#view').evaluate(v => v.inert), true);
    assert.equal(await back(), true);
  }
};

(async () => {
  const browser = await chromium.launch({
    channel: process.env.STORE_CHROMIUM_CHANNEL || undefined, headless: true,
    args: ['--disable-background-networking', '--disable-sync']
  });
  try {
    for (const [name, test] of Object.entries(cases)) await runCase(browser, name, test);
  } finally {
    await browser.close();
  }
})().catch(error => {
  console.error(error.message);
  process.exitCode = 1;
});
