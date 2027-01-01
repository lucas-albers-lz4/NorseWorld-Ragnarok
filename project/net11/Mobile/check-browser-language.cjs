// Standalone, opt-in check against a local release build with its service worker.
const { chromium } = require('playwright-core');
const assert = require('node:assert/strict');

async function saves(page) {
    return page.evaluate(async () => {
        const hash = async slot => {
            const bytes = await village.load(slot);
            return bytes && Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256', bytes)));
        };
        return [await hash('current'), await hash('manual'), await village.load('revision')];
    });
}

// Short screens may scroll the panel body, but no fixed action may cover it.
async function checkLayout(page, label) {
    const clipped = await page.evaluate(() => {
        const problems = [];
        if (document.documentElement.scrollWidth > innerWidth) problems.push('horizontal page scroll');
        const dialog = document.querySelector('article');
        const controls = dialog ? 'article button, article, .panel-content' : 'nav button, .keys button';
        for (const element of document.querySelectorAll(controls)) {
            if (element.scrollWidth > element.clientWidth) problems.push(element.innerText.slice(0, 50));
        }
        const body = dialog?.querySelector('.panel-content');
        if (body) {
            if (dialog.classList.contains('heroes') && body.scrollHeight > body.clientHeight)
                problems.push('hero picker requires scrolling');
            for (const button of dialog.querySelectorAll('.panel-actions button')) {
                const rect = button.getBoundingClientRect();
                if (rect.top < body.getBoundingClientRect().bottom || rect.bottom > innerHeight ||
                    document.elementFromPoint(rect.x + rect.width/2, rect.y + rect.height/2) !== button)
                    problems.push(button.innerText);
            }
        }
        return problems;
    });
    assert.deepEqual(clipped, [], label + ' at ' + page.viewportSize().width);
}

async function checkPhones(page, tap, ru) {
    const close = ru ? 'Закрыть' : 'Close';
    const ground = ru ? 'На земле' : 'On the ground';
    for (const [width, height] of [[320,568],[360,640],[568,320],[640,360]]) {
        await page.setViewportSize({width, height});
        await checkLayout(page, 'toolbar');
        await tap(ru ? 'Вещи' : 'Inventory');
        await checkLayout(page, 'inventory');
        await tap(ground + ' · 0');
        assert.equal(await page.locator('#heading').innerText(), ground);
        await checkLayout(page, 'ground');
        await tap(close, ru ? 'Герой' : 'Character');
        await checkLayout(page, 'character');
        await tap(close, ru ? 'Меню' : 'Menu');
        await checkLayout(page, 'menu');
        await tap(ru ? 'Продолжить' : 'Resume');
    }
}

async function missingScript(browser, url) {
    // Simulate an interrupted download before the app has cached its files.
    const context = await browser.newContext({serviceWorkers:'block'});
    try {
        const page = await context.newPage();
        await page.addInitScript(() => localStorage.setItem('nwr-midgard-language', 'ru'));
        await page.route('**/village.js', route => route.abort());
        await page.goto(url);
        assert.equal(await page.locator('html').getAttribute('lang'), 'ru');
        assert.match(await page.getByRole('alert').innerText(), /Не удалось запустить Мидгард/);
        console.log('OK interrupted browser startup gives a Russian retry message');
    } finally { await context.close(); }
}

async function recoverOffline(page, tap, text) {
    const stale = await page.context().newPage();
    await stale.goto(page.url());
    await stale.getByText('Ход 0', {exact:true}).waitFor();
    await page.evaluate(() => village.store(new Uint8Array([1])));
    const broken = await saves(page);
    await stale.getByRole('button', {name:'Ждать', exact:true}).tap();
    await stale.getByRole('alert').filter({hasText:'в другой вкладке'}).waitFor();
    await stale.close();
    assert.deepEqual(await saves(page), broken);

    await page.setViewportSize({width:320,height:568});
    await page.reload();
    const recover = 'Восстановить из ручного сохранения';
    await text(recover);
    await text('Экспорт отчёта');
    assert.match(await page.getByRole('alert').innerText(), /Сеанс прерван/);
    assert.ok(await page.getByRole('button', {name:recover}).evaluate(b => b.scrollHeight <= b.clientHeight));
    await page.screenshot({path:'russian-recovery.png'});
    await tap(recover);
    await text('Заменить автосохранение?');
    await tap('Отмена');
    assert.deepEqual(await saves(page), broken);
    await tap(recover, 'Заменить автосохранение');
    await text('Ручное сохранение восстановлено');
    assert.deepEqual(await saves(page), [broken[1], broken[1], broken[2] + 1]);
    await page.reload();
    await text('Ход 0');
    await tap('Герой');
    assert.match(await page.locator('#heading').innerText(), /^Erik · викинг$/i);
    console.log('OK Russian stale save warning, free recovery cancellation and offline manual restore');
}

async function run() {
    const browser = await chromium.launch({ executablePath: process.env.CHROME || '/usr/bin/google-chrome' });
    try {
        const context = await browser.newContext({viewport:{width:390, height:844}, isMobile:true, hasTouch:true});
        const page = await context.newPage();
        const tap = async (...names) => {
            for (const name of names) await page.getByRole('button', {name, exact:true}).tap({timeout:10000});
        };
        const text = value => page.getByText(value, {exact:true}).waitFor({timeout:15000});
        const language = () => page.locator('html').getAttribute('lang');
        const url = process.argv[2] || 'http://127.0.0.1:48761/';
        await missingScript(browser, url);
        await page.goto(url);
        await text('Quick start · Viking');
        assert.equal(await language(), 'en');
        await page.waitForFunction(() => !!navigator.serviceWorker.controller);
        await context.setOffline(true);
        const empty = await saves(page);
        await page.setViewportSize({width:320,height:568});
        await checkLayout(page, 'English hero picker');
        await page.setViewportSize({width:568,height:320});
        await checkLayout(page, 'English hero picker');
        await tap('Русский');
        await text('Быстрый старт · Викинг');
        await checkLayout(page, 'Russian hero picker');
        assert.equal(await language(), 'ru');
        assert.deepEqual(await saves(page), empty);
        await page.reload();
        await text('Быстрый старт · Викинг');
        assert.equal(await language(), 'ru');
        await page.setViewportSize({width:320,height:568});
        await checkLayout(page, 'Russian hero picker');
        await text('Выберите героя');
        await text('Викинг');
        const gear = await page.getByRole('button', {name:'Викинг', exact:true}).getAttribute('aria-describedby');
        assert.equal(await page.locator('#' + gear).innerText(), 'Палица и кожаный панцирь');
        await page.screenshot({path:'russian-heroes.png'});
        await tap('Быстрый старт · Викинг');
        await text('Ход 0');
        assert.deepEqual(await page.locator('nav button').allTextContents(), ['Вещи','Действия','Магия','Герой','Меню']);
        assert.match(await page.locator('#field').getAttribute('aria-label'), /Карта мира/);
        assert.deepEqual(await page.locator('.keys button').evaluateAll(buttons => buttons.map(b => b.ariaLabel)),
            ['Северо-запад','Север','Северо-восток','Запад','Ждать','Восток','Юго-запад','Юг','Юго-восток']);
        await checkPhones(page, tap, true);
        await tap('Меню','English');
        await text('Turn 0');
        assert.equal(await language(), 'en');
        assert.deepEqual(await saves(page), empty);
        await checkPhones(page, tap, false);
        await tap('Menu','Save game');
        await text('Manual save · Turn 0');
        await tap('Wait');
        await text('Turn 1 saved on this device');
        const first = await saves(page);
        assert.ok(first[0] && first[1]);
        assert.notDeepEqual(first[0], first[1]);
        await page.setViewportSize({width:390,height:844});
        await tap('Actions','Recent messages');
        const history = await page.locator('.details').innerText();
        assert.ok(history.length > 0);
        const map = () => page.locator('#field').evaluate(canvas => canvas.toDataURL());
        const frame = await map();
        await tap('Close','Menu','Русский');
        await text('Ход 1');
        await tap('Вещи');
        await text('Снаряжено · палица');
        await tap('Закрыть','Действия','Последние сообщения');
        assert.equal(await page.locator('.details').innerText(), history);
        await tap('Закрыть');
        assert.ok(await map() === frame, 'Language switch changed visible terrain or occupants');
        assert.deepEqual(await saves(page), first);
        await page.reload();
        await text('Ход 1');
        assert.equal(await language(), 'ru');
        assert.equal(await page.locator('#position').innerText(), '33, 11');
        assert.match(await page.locator('.stats b').innerText(), /ОЗ 30\/30\s+ОМ 0\/0/);
        await page.screenshot({path:'russian-play.png'});
        await tap('Герой');
        assert.match(await page.locator('#heading').innerText(), /· викинг$/i);
        assert.match(await page.locator('.details').innerText(), /Сила/);
        await tap('Закрыть');
        console.log('OK offline startup, unsaved quick start and two distinct unchanged slots after switching languages');

        const stale = await context.newPage();
        await stale.goto(page.url());
        await stale.getByText('Ход 1', {exact:true}).waitFor();
        await stale.getByRole('button', {name:'Меню', exact:true}).tap();
        await tap('Ждать');
        await text('Ход 2 сохранён на этом устройстве');
        const second = await saves(page);
        assert.notDeepEqual(second[0], first[0]);
        assert.deepEqual(second[1], first[1]);
        await stale.getByRole('button', {name:'English', exact:true}).tap();
        await stale.getByRole('alert').filter({hasText:'в другой вкладке'}).waitFor();
        await stale.close();
        await page.reload();
        await text('Ход 2');
        assert.equal(await language(), 'ru');
        assert.deepEqual(await saves(page), second);
        await tap('Меню','English');
        await text('Turn 2');
        await page.reload();
        await text('Turn 2');
        assert.equal(await language(), 'en');
        assert.deepEqual(await saves(page), second);
        console.log('OK stale language switch refused, Russian moves persist and English restart preserves both slots');
        await page.setViewportSize({width:844, height:390});
        await tap('Menu','Русский','Меню','Новая игра','Викинг');
        await page.getByLabel('Имя героя').fill('Варвара');
        assert.deepEqual(await saves(page), second);
        await tap('Начать новую игру');
        await page.getByText('Новая игра · Варвара', {exact:true}).waitFor({timeout:90000});
        await page.reload();
        await text('Ход 0');
        await tap('Герой');
        assert.match(await page.locator('#heading').innerText(), /^Варвара · викинг$/i);
        assert.deepEqual((await saves(page))[1], second[1]);
        await page.screenshot({path:'russian-character.png'});
        console.log('OK offline Russian character creation, Cyrillic name restored and manual save retained');
        await tap('Закрыть');
        await recoverOffline(page, tap, text);
    } finally { await browser.close(); }
}

run().catch(error => { console.error(error); process.exitCode = 1; });
