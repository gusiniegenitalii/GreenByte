// Сквозные проверки в настоящем браузере (puppeteer-core). Нужны: запущенный API и клиент.
//   BASE_URL=http://127.0.0.1:4173 CHROME_PATH=/usr/bin/google-chrome node e2e/e2e.mjs
import puppeteer from 'puppeteer-core';
import { mkdirSync } from 'node:fs';

const BASE = process.env.BASE_URL ?? 'http://127.0.0.1:4173';
const SHOTS = process.env.SHOTS ?? './e2e-shots';
const executablePath = process.env.CHROME_PATH ?? '/usr/bin/google-chrome';
mkdirSync(SHOTS, { recursive: true });

const results = [];
const pageErrors = [];
let browser;

const sleep = ms => new Promise(r => setTimeout(r, ms));

async function step(name, fn) {
  const started = Date.now();
  try {
    await fn();
    results.push({ name, ok: true, ms: Date.now() - started });
    console.log(`PASS  ${name} (${Date.now() - started} ms)`);
  } catch (e) {
    results.push({ name, ok: false, error: e.message });
    console.log(`FAIL  ${name}\n      ${e.message.split('\n')[0]}`);
  }
}

function assert(cond, message) { if (!cond) throw new Error(message); }

async function newPage(opts = {}) {
  const page = await browser.newPage();
  await page.setViewport({ width: 1280, height: 800, ...opts });
  page.on('pageerror', e => pageErrors.push(`pageerror: ${e.message}`));
  page.on('console', m => {
    if (m.type() !== 'error') return;
    const t = m.text();
    // сетевые ошибки в офлайн-сценариях ожидаемы
    if (/Failed to load resource|net::ERR|ERR_INTERNET_DISCONNECTED/.test(t)) return;
    pageErrors.push(`console: ${t}`);
  });
  return page;
}

const shot = (page, name) => page.screenshot({ path: `${SHOTS}/${name}.png` });
const text = (page, sel) => page.$eval(sel, e => e.textContent ?? '');
const editorText = page => page.evaluate(() =>
  [...document.querySelectorAll('.monaco-editor .view-line')].map(l => l.textContent).join('\n').replace(/\u00a0/g, ' '));

async function waitForApp(page) {
  await page.waitForSelector('.monaco-editor .view-line', { timeout: 60000 });
  await page.waitForFunction(() => document.querySelector('[data-testid=mission-select]')?.options.length > 3, { timeout: 30000 });
  await page.waitForFunction(() => document.querySelector('[data-testid=run]') && !document.querySelector('[data-testid=run]').disabled, { timeout: 30000 });
}

async function openMission(page, id) {
  await page.select('[data-testid=mission-select]', id);
  await page.waitForFunction(() => document.querySelector('[data-testid=console]')?.textContent.includes('загружена'), { timeout: 15000 });
  await sleep(500);
}

async function clickEditorEnd(page) {
  await page.click('.monaco-editor .view-lines');
  await page.keyboard.down('Control'); await page.keyboard.press('End'); await page.keyboard.up('Control');
}

const suggestionLabels = page => page.evaluate(() =>
  [...document.querySelectorAll('.suggest-widget.visible .monaco-list-row .label-name')].map(e => e.textContent));

async function run() {
  browser = await puppeteer.launch({
    executablePath, headless: 'shell',
    args: (process.env.CHROME_ARGS ?? '--no-sandbox').split(' ')
  });

  // =============== ДЕСКТОП ===============
  const page = await newPage();
  const cdp = await page.createCDPSession();
  await page.goto(BASE, { waitUntil: 'networkidle0', timeout: 60000 });

  await step('приложение загружается: редактор, карта, 23 миссии в списке, профиль', async () => {
    await waitForApp(page);
    const options = await page.$eval('[data-testid=mission-select]', s => s.options.length);
    assert(options === 23, `миссий в списке: ${options}`);
    assert((await text(page, '[data-testid=player-level]')).includes('Ур. 1'), 'нет уровня игрока');
    assert((await editorText(page)).includes('Drone.MoveForward'), 'стартовый код не загружен');
    await sleep(1500);
    await shot(page, '01-desktop-start');
  });

  await step('карта Phaser отрисована (холст не пустой)', async () => {
    const canvas = await page.$('[data-testid=game-canvas] canvas');
    assert(canvas, 'нет canvas');
    const png = await canvas.screenshot({ encoding: 'binary' });
    assert(png.length > 6000, `холст похож на пустой: ${png.length} байт`);
  });

  await step('панель ресурсов показывает энергию, семена и кредиты', async () => {
    assert((await text(page, '[data-testid=res-energy]')) === '50/50', 'энергия');
    assert((await text(page, '[data-testid=res-seeds]')).includes('Wheat'), 'семена');
    assert((await text(page, '[data-testid=res-credits]')) === '0', 'кредиты');
  });

  await step('запуск программы: анимация, итог, инвентарь, опыт и уведомления', async () => {
    await page.click('[data-testid=run]');
    await page.waitForFunction(() => document.querySelector('[data-testid=result-strip]')?.textContent.includes('Выполнено'), { timeout: 30000 });
    assert((await text(page, '[data-testid=res-goods]')).includes('Wheat'), 'урожай не попал в инвентарь');
    assert((await text(page, '[data-testid=res-energy]')) !== '50/50', 'энергия не потрачена');
    await page.waitForSelector('[data-testid=toasts] .toast', { timeout: 10000 });
    const toasts = await text(page, '[data-testid=toasts]');
    assert(/опыта/.test(toasts), 'нет уведомления об опыте: ' + toasts);
    await shot(page, '02-desktop-after-run');
  });

  await step('языковой сервер: Drone. → список API с документацией', async () => {
    await clickEditorEnd(page);
    await page.keyboard.press('Enter');
    await page.keyboard.type('Drone.', { delay: 40 });
    await page.waitForFunction(() => document.querySelectorAll('.suggest-widget.visible .monaco-list-row').length > 5, { timeout: 15000 });
    const labels = await suggestionLabels(page);
    // виджет подсказок виртуализирован: в DOM только видимые строки (методы идут первыми)
    for (const n of ['MoveForward', 'Harvest', 'Plant', 'Scan']) assert(labels.includes(n), `нет ${n} в ${labels.join(',')}`);
    assert(!labels.includes('GetType') && !labels.includes('Equals'), 'в подсказках лишние члены object');
    await shot(page, '03-desktop-completion');
  });

  await step('языковой сервер: свойства (Energy) находятся по префиксу', async () => {
    await page.keyboard.type('Ener', { delay: 60 });
    await page.waitForFunction(() => {
      const l = [...document.querySelectorAll('.suggest-widget.visible .monaco-list-row .label-name')].map(e => e.textContent);
      return l[0] === 'Energy' && l.length <= 2;
    }, { timeout: 10000 });
    await page.keyboard.press('Escape');                 // закрыть список, затем стереть «Ener»
    for (let i = 0; i < 4; i++) await page.keyboard.press('Backspace');
    await sleep(500);
  });

  await step('языковой сервер: фильтр по префиксу и вставка метода со скобками, подсказка сигнатуры', async () => {
    await page.keyboard.type('Pl', { delay: 100 });
    await page.waitForFunction(() => {
      const l = [...document.querySelectorAll('.suggest-widget.visible .monaco-list-row .label-name')].map(e => e.textContent);
      return l[0] === 'Plant' && l.length <= 2;
    }, { timeout: 10000 });
    await page.keyboard.press('Enter');
    await page.waitForFunction(() => document.querySelector('.parameter-hints-widget.visible'), { timeout: 10000 });
    const hints = await page.$eval('.parameter-hints-widget', e => e.textContent);
    assert(hints.includes('bool Plant(string crop)'), 'нет подписи метода: ' + hints);
    assert((await editorText(page)).includes('Drone.Plant()'), 'метод вставлен без скобок');
    await shot(page, '04-desktop-signature');
    await page.keyboard.press('Escape');
  });

  await step('hover: сигнатура и русское описание Drone.Harvest', async () => {
    const pos = await page.evaluate(() => {
      const spans = [...document.querySelectorAll('.monaco-editor .view-line span')];
      const s = spans.find(x => x.textContent === 'Harvest');
      const r = s.getBoundingClientRect();
      return { x: r.x + r.width / 2, y: r.y + r.height / 2 };
    });
    await page.mouse.move(pos.x, pos.y);
    await page.waitForSelector('.monaco-hover:not(.hidden) .hover-contents', { timeout: 10000 });
    const hover = await page.$eval('.monaco-hover:not(.hidden)', e => e.textContent);
    assert(hover.includes('bool Harvest()'), 'нет сигнатуры: ' + hover);
    assert(hover.includes('вырвано'), 'нет описания: ' + hover);
    await shot(page, '05-desktop-hover');
  });

  await step('диагностика во время набора: неизвестный метод подчёркивается без запуска', async () => {
    await clickEditorEnd(page);
    await page.keyboard.press('Enter');
    await page.keyboard.type('Drone.Fly();', { delay: 30 });
    await page.keyboard.press('Escape');
    await page.waitForSelector('.monaco-editor .squiggly-error', { timeout: 10000 });
    await shot(page, '06-desktop-diagnostics');
  });

  await step('черновик: сохраняется индикатором и переживает перезагрузку', async () => {
    const status = await text(page, '[data-testid=draft-status]');
    assert(status.includes('Черновик сохранён'), 'индикатор: ' + status);
    await page.reload({ waitUntil: 'networkidle0' });
    await waitForApp(page);
    // выполнена миссия 1 — приложение возобновляет со следующей, поэтому открываем первую явно
    assert((await editorText(page)).includes('Drone.TurnRight'), 'после перезагрузки должна открыться миссия 3');
    await openMission(page, 'level-01');
    const code = await editorText(page);
    assert(code.includes('Drone.Fly();'), 'черновик не восстановлен: ' + code);
    assert((await text(page, '[data-testid=console]')).includes('Восстановлен'), 'нет сообщения о восстановлении');
  });

  await step('ошибка компиляции: подсветка в консоли, клик переводит курсор на строку', async () => {
    await page.click('[data-testid=run]');
    await page.waitForSelector('[data-testid=console-error]', { timeout: 30000 });
    const msg = await text(page, '[data-testid=console-error]');
    assert(/\[\d+:\d+\]/.test(msg), 'нет позиции в сообщении: ' + msg);
    await page.click('[data-testid=console-error]');
    await sleep(300);
    const focused = await page.evaluate(() => !!document.activeElement?.closest('.monaco-editor'));
    assert(focused, 'редактор не получил фокус после клика по ошибке');
    await shot(page, '07-desktop-compile-error');
  });

  await step('сброс к стартовому коду: двойное подтверждение, черновик удалён', async () => {
    await page.click('[data-testid=reset-code]');
    assert((await text(page, '[data-testid=reset-code]')).includes('Точно'), 'нет запроса подтверждения');
    await page.click('[data-testid=reset-code]');
    await sleep(400);
    const code = await editorText(page);
    assert(!code.includes('Drone.Fly') && code.includes('Drone.MoveForward'), 'код не сброшен: ' + code);
    const draft = await page.evaluate(() => localStorage.getItem('greenbyte:draft:level-01'));
    assert(draft === null, 'черновик остался в хранилище');
  });

  await step('панели: достижения (14), технологии (15), библиотека программ', async () => {
    await page.click('button[title=Достижения]');
    await page.waitForSelector('[data-testid=achievements] li', { timeout: 10000 });
    assert((await page.$$eval('[data-testid=achievements] li', l => l.length)) === 14, 'достижений не 14');
    await shot(page, '08-desktop-achievements');
    await page.click('[aria-label=Закрыть]');

    await page.click('button[title=Технологии]');
    await page.waitForSelector('[data-testid=tech] li', { timeout: 10000 });
    assert((await page.$$eval('[data-testid=tech] li', l => l.length)) === 15, 'технологий не 15');
    await page.click('[aria-label=Закрыть]');

    await page.click('button[title="Мои программы"]');
    await page.waitForSelector('[data-testid=programs] input', { timeout: 10000 });
    await page.$eval('[data-testid=programs] input', i => { i.value = ''; });
    await page.type('[data-testid=programs] input', 'Мой первый урожай');
    await page.click('[data-testid=programs] .btn.primary');
    await page.waitForFunction(() => document.querySelector('[data-testid=programs]')?.textContent.includes('Мой первый урожай') && document.querySelectorAll('[data-testid=programs] .card').length === 1, { timeout: 10000 });
    await shot(page, '09-desktop-programs');
    await page.click('[aria-label=Закрыть]');
  });

  await step('офлайн: баннер, Run недоступен, редактор и черновик продолжают работать, возврат сети', async () => {
    await page.setOfflineMode(true);
    await page.evaluate(() => window.dispatchEvent(new Event('offline')));
    await page.waitForSelector('[data-testid=offline-banner]', { timeout: 5000 });
    assert(await page.$eval('[data-testid=run]', b => b.disabled), 'Run доступен офлайн');
    await clickEditorEnd(page);
    await page.keyboard.type('\n// правка без сети', { delay: 10 });
    await sleep(300);
    assert((await text(page, '[data-testid=draft-status]')).includes('Черновик сохранён'), 'черновик не сохранён офлайн');
    await shot(page, '10-desktop-offline');

    await page.setOfflineMode(false);
    await page.evaluate(() => window.dispatchEvent(new Event('online')));
    await page.waitForFunction(() => !document.querySelector('[data-testid=offline-banner]'), { timeout: 5000 });
    assert(!(await page.$eval('[data-testid=run]', b => b.disabled)), 'Run не вернулся');
  });

  // =============== PWA ===============
  await step('PWA: manifest валиден, иконки на месте, Chrome не находит препятствий для установки', async () => {
    const reply = await cdp.send('Page.getAppManifest');
    assert(!reply.errors.length, 'ошибки manifest: ' + JSON.stringify(reply.errors));
    const m = JSON.parse(reply.data);
    assert(m.display === 'standalone' && m.start_url && m.name, 'неполный manifest');
    const sizes = m.icons.map(i => `${i.sizes}${i.purpose ? ':' + i.purpose : ''}`);
    for (const need of ['192x192', '512x512', '512x512:maskable']) assert(sizes.includes(need), `нет иконки ${need}: ${sizes}`);
    for (const icon of m.icons) {
      const res = await page.evaluate(async u => (await fetch(u)).status, new URL(icon.src, BASE).href);
      assert(res === 200, `иконка недоступна: ${icon.src}`);
    }
    await cdp.send('Page.enable');
    const { installabilityErrors } = await cdp.send('Page.getInstallabilityErrors');
    assert(installabilityErrors.length === 0, 'установка невозможна: ' + JSON.stringify(installabilityErrors));
  });

  await step('PWA: Service Worker активен, оболочка приложения в кэше', async () => {
    const info = await page.evaluate(async () => {
      const reg = await navigator.serviceWorker.ready;
      const keys = await caches.keys();
      const precache = keys.find(k => k.includes('precache'));
      const urls = precache ? (await (await caches.open(precache)).keys()).map(r => new URL(r.url).pathname) : [];
      return { state: reg.active?.state, urls };
    });
    assert(info.state === 'activated', 'SW не активен: ' + info.state);
    const has = re => info.urls.some(u => re.test(u));
    // оболочка приложения целиком: страница, скрипт, стили, воркер редактора, шрифт значков, manifest
    for (const [what, re] of [['index.html', /index\.html$/], ['основной JS', /assets\/index-.*\.js$/], ['CSS', /\.css$/],
                              ['воркер редактора', /editor\.worker.*\.js$/], ['шрифт значков', /\.ttf$/], ['manifest', /manifest\.webmanifest$/]])
      assert(has(re), `в предкэше нет: ${what} (есть: ${info.urls.join(', ')})`);
  });

  await step('PWA: приложение открывается без сети (оболочка, миссии, профиль, черновик)', async () => {
    // кэш справочников наполняется запросами, прошедшими через SW, — поэтому сначала обычная перезагрузка
    await page.reload({ waitUntil: 'networkidle0' });
    await waitForApp(page);
    await page.waitForFunction(() => navigator.serviceWorker.controller, { timeout: 10000 });
    await page.reload({ waitUntil: 'networkidle0' });
    await waitForApp(page);
    // черновик текущей (возобновлённой) миссии — он должен открыться и без сети
    await clickEditorEnd(page);
    await page.keyboard.type('\n// черновик для офлайна', { delay: 10 });
    await sleep(400);

    await page.setOfflineMode(true);
    await page.reload({ waitUntil: 'domcontentloaded' });
    await page.waitForSelector('.monaco-editor .view-line', { timeout: 30000 });
    await page.waitForFunction(() => document.querySelector('[data-testid=mission-select]')?.options.length === 23, { timeout: 15000 });
    assert((await text(page, '[data-testid=player-level]')).includes('Ур.'), 'профиль не показан офлайн');
    await page.waitForFunction(() => [...document.querySelectorAll('.monaco-editor .view-line')].some(l => l.textContent.trim().length > 0), { timeout: 15000 });
    const offlineCode = await editorText(page);
    const consoleText = await text(page, '[data-testid=console]');
    assert(offlineCode.includes('черновик для офлайна'),
      `черновик не открылся офлайн. Миссия: ${await page.$eval('[data-testid=mission-select]', s => s.value)}; консоль: ${consoleText.slice(0, 160)}; редактор: ${offlineCode.slice(0, 120)}`);
    assert(await page.$('[data-testid=offline-banner]'), 'нет баннера офлайн');
    await shot(page, '11-desktop-offline-reload');
    await page.setOfflineMode(false);
  });

  await page.close();

  // =============== МОБИЛЬНЫЙ ===============
  const phone = await newPage({ width: 390, height: 844, isMobile: true, hasTouch: true, deviceScaleFactor: 2 });
  await phone.goto(BASE, { waitUntil: 'networkidle0', timeout: 60000 });

  await step('мобильный: одна секция + нижние вкладки, нет горизонтальной прокрутки', async () => {
    await phone.waitForSelector('[data-testid=tabbar]', { timeout: 30000 });
    await phone.waitForFunction(() => document.querySelector('[data-testid=mission-select]')?.options.length > 3, { timeout: 30000 });
    const m = await phone.evaluate(() => ({
      overflow: document.documentElement.scrollWidth - window.innerWidth,
      sidebarVisible: getComputedStyle(document.querySelector('.sidebar')).display !== 'none',
      mapVisible: getComputedStyle(document.querySelector('.map')).display !== 'none',
      editorVisible: getComputedStyle(document.querySelector('.editor')).display !== 'none',
      bodyScroll: document.documentElement.scrollHeight - window.innerHeight
    }));
    assert(m.overflow <= 0, `горизонтальная прокрутка: ${m.overflow}px`);
    assert(m.sidebarVisible && !m.mapVisible && !m.editorVisible, 'на вкладке «Миссия» видна не одна секция');
    assert(m.bodyScroll <= 1, `страница прокручивается целиком: ${m.bodyScroll}px`);
    await shot(phone, '20-mobile-mission');
  });

  await step('мобильный: вкладка «Карта» — холст по ширине экрана, ресурсы и итог видны', async () => {
    await phone.tap('[data-testid=tab-map]');
    await sleep(800);
    const box = await phone.$eval('[data-testid=game-canvas] canvas', c => { const r = c.getBoundingClientRect(); return { w: r.width, h: r.height }; });
    assert(box.w > 300 && box.w <= 391 && box.h > 120, `размер холста: ${box.w}x${box.h}`);
    assert(await phone.$('[data-testid=resources]'), 'нет панели ресурсов');
    assert(await phone.$('[data-testid=result-strip]'), 'нет полосы итога');
    const png = await (await phone.$('[data-testid=game-canvas] canvas')).screenshot({ encoding: 'binary' });
    assert(png.length > 4000, 'холст пустой после переключения вкладки');
    await shot(phone, '21-mobile-map');
  });

  await step('мобильный: Run сам переключает на карту, целевые элементы управления достаточно крупные', async () => {
    await phone.tap('[data-testid=tab-code]');
    await phone.waitForSelector('.monaco-editor .view-line', { timeout: 15000 });
    await shot(phone, '22-mobile-code');
    const h = await phone.$eval('[data-testid=run]', b => b.getBoundingClientRect().height);
    assert(h >= 38, `кнопка Run слишком мала для пальца: ${h}px`);
    const tabH = await phone.$eval('[data-testid=tab-map]', b => b.getBoundingClientRect().height);
    assert(tabH >= 44, `вкладка слишком мала: ${tabH}px`);

    await phone.tap('[data-testid=run]');
    await phone.waitForFunction(() => document.querySelector('[data-testid=tab-map]').classList.contains('active'), { timeout: 15000 });
    await phone.waitForFunction(() => /Выполнено|Не выполнено/.test(document.querySelector('[data-testid=result-strip]')?.textContent ?? ''), { timeout: 30000 });
    await shot(phone, '23-mobile-after-run');
  });

  await step('мобильный: консоль доступна, а ошибка компиляции возвращает в код', async () => {
    await phone.evaluate(() => localStorage.setItem('greenbyte:draft:level-01', 'Drone.MoveForward()\nDrone.Harvest();'));
    await phone.reload({ waitUntil: 'networkidle0' });
    await phone.waitForFunction(() => document.querySelector('[data-testid=run]') && !document.querySelector('[data-testid=run]').disabled, { timeout: 30000 });
    await phone.select('[data-testid=mission-select]', 'level-01');
    await phone.waitForFunction(() => document.querySelector('[data-testid=console]')?.textContent.includes('загружена'), { timeout: 15000 });
    await sleep(400);
    await phone.tap('[data-testid=run]');
    await phone.waitForFunction(() => document.querySelector('[data-testid=tab-code]').classList.contains('active'), { timeout: 20000 });
    await phone.tap('[data-testid=tab-console]');
    await phone.waitForSelector('[data-testid=console-error]', { timeout: 10000 });
    await shot(phone, '24-mobile-console-error');
    await phone.tap('[data-testid=console-error]');
    await phone.waitForFunction(() => document.querySelector('[data-testid=tab-code]').classList.contains('active'), { timeout: 5000 });
  });

  await phone.close();

  await step('в консоли браузера нет ошибок JavaScript', async () => {
    assert(pageErrors.length === 0, pageErrors.slice(0, 5).join(' | '));
  });

  await browser.close();

  const failed = results.filter(r => !r.ok);
  console.log(`\n${results.length - failed.length}/${results.length} шагов прошло`);
  process.exit(failed.length ? 1 : 0);
}

run().catch(async e => { console.error('E2E упал:', e); await browser?.close(); process.exit(2); });
