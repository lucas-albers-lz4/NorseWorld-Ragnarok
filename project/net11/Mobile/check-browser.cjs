// Run against the published site in a disposable Chrome profile.
const { chromium } = require('playwright-core');
const assert = require('node:assert/strict');

// Resolve the live bitmap after a resize, including any object-fit margins.
async function mapTile(page, dx, dy, hold=false) {
    await page.waitForFunction(() => {
        const c = document.querySelector('#field');
        if (!c) return false;
        const {width,height} = c.getBoundingClientRect();
        const unit = width > 760 ? 38 : 42;
        const cols = Math.round(width/unit), rows = Math.round(height/(unit*30/32));
        return c.width === 32*Math.min(61,Math.max(7,cols|1)) &&
            c.height === 30*Math.min(39,Math.max(5,rows|1));
    });
    const [x,y] = await page.locator('#field').evaluate((c,[dx,dy]) => {
        const box = c.getBoundingClientRect();
        const scale = Math.min(box.width/c.width,box.height/c.height);
        return [box.left+box.width/2+dx*32*scale, box.top+box.height/2+dy*30*scale];
    },[dx,dy]);
    if (hold) await page.mouse.click(x,y,{delay:520});
    else await page.touchscreen.tap(x,y);
}

function heroMarked() {
    const c = document.querySelector('#field');
    return c?.getContext('2d').getImageData(c.width/2-16,c.height/2-15,1,1).data.join() === '255,209,106,255';
}

async function exportReport(page) {
    const [file] = await Promise.all([
        page.waitForEvent('download', {timeout:10000}),
        page.getByRole('button', {name:'Export report', exact:true}).tap({timeout:7000})
    ]);
    assert.equal(file.suggestedFilename(), 'midgard-report.txt');
    const text = require('node:fs').readFileSync(await file.path(), 'utf8');
    assert.match(text, /^Client: Browser$/m);
    assert.match(text, /^Build: \S+/m);
    return text;
}

function saveDigests(page) {
    return page.evaluate(() => Promise.all(['current','manual'].map(async slot => {
        const bytes = await village.load(slot);
        return bytes && Array.from(new Uint8Array(await crypto.subtle.digest('SHA-256', bytes)));
    })));
}

async function damagedStartup(browser, url) {
    const context = await browser.newContext({hasTouch:true});
    try {
        const page = await context.newPage();
        await page.goto(url, {waitUntil:'domcontentloaded'});
        const tap = name => page.getByRole('button', {name, exact:true}).tap();
        await tap('Quick start · Viking');
        await tap('Menu');
        await tap('Save game');
        await page.getByText('Manual save · Turn 0', {exact:true}).waitFor();
        await page.evaluate(() => village.store(new TextEncoder().encode('damaged-test-checkpoint')));
        const before = await saveDigests(page);
        assert.ok(before[0] && before[1]);
        await page.reload({waitUntil:'domcontentloaded'});
        await page.getByRole('alert').waitFor();
        const text = await exportReport(page);
        assert.match(text, /^Error: \S+/m);
        assert.doesNotMatch(text, /damaged-test-checkpoint/);
        assert.deepEqual(await saveDigests(page), before);
        await tap('Recover manual save');
        await tap('Cancel');
        assert.deepEqual(await saveDigests(page), before);

        const stale = await context.newPage();
        await stale.goto(url);
        await stale.getByRole('button', {name:'Recover manual save'}).tap();
        await tap('Recover manual save');
        await tap('Replace autosave');
        await page.getByText('Recovered manual save', {exact:true}).waitFor();
        assert.deepEqual(await saveDigests(page), [before[1], before[1]]);
        await page.reload();
        await page.getByText('Turn 0', {exact:true}).waitFor();
        await tap('Wait');
        await page.getByText('Turn 1 saved on this device').waitFor();
        const resumed = await saveDigests(page);
        assert.deepEqual(resumed[1], before[1]);
        await stale.getByRole('button', {name:'Replace autosave', exact:true}).tap();
        await stale.getByRole('alert').filter({hasText:'Another tab saved'}).waitFor();
        assert.deepEqual(await saveDigests(page), resumed);
        await stale.close();

        await page.evaluate(async () => {
            await village.store(new Uint8Array([1]));
            await village.store(new Uint8Array([2]), 'manual');
        });
        const damaged = await saveDigests(page);
        await page.reload();
        await tap('Recover manual save');
        await tap('Replace autosave');
        await page.getByText(/Recovery failed/).waitFor();
        assert.deepEqual(await saveDigests(page), damaged);
        console.log('OK startup report, recovery, cancellation, stale and damaged manual saves');
    } finally {
        await context.close();
    }
}

async function staleTab(browser, url) {
    const context = await browser.newContext();
    try {
        const a = await context.newPage(), b = await context.newPage();
        const click = (p, name) => p.getByRole('button', {name, exact:true}).click();
        await a.goto(url);
        await click(a, 'Quick start · Viking');
        for (let n = 1; n <= 3; n++) {
            await click(a, 'Wait');
            await a.getByText('Turn ' + n + ' saved on this device').waitFor();
            if (n === 1) {
                await b.goto(url);
                await b.getByText('Turn 1', {exact:true}).waitFor();
            }
        }
        await click(a, 'Menu');
        await click(a, 'Save game');
        await a.getByText('Manual save · Turn 3').waitFor();
        const before = await saveDigests(a);
        await click(b, 'Wait');
        await b.getByRole('alert').filter({hasText:'Another tab saved'}).waitFor();
        await assert.rejects(b.evaluate(() => village.store(new Uint8Array([0]), 'manual')), /Another tab saved/);
        assert.deepEqual(await saveDigests(a), before);
        await b.reload();
        await b.getByText('Turn 3', {exact:true}).waitFor();
        console.log('OK stale tab cannot overwrite either slot and resumes turn 3');
    } finally { await context.close(); }
}

async function checkSleep(page, fixture, tap, state) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    const before = await saveDigests(page);
    // Observe progress in the page so the short delay cannot race a remote tap.
    await page.addInitScript(() => {
        const observer = new MutationObserver(() => {
            if (document.querySelector('#status')?.textContent !== 'Advancing turns…') return;
            window.lockedWhileSleeping = !document.querySelector('main button:enabled');
            observer.disconnect();
        });
        observer.observe(document, {childList:true, subtree:true, characterData:true});
    });
    await page.reload({waitUntil:'domcontentloaded'});
    await state(4, 33);
    assert.ok(await page.evaluate(() => window.lockedWhileSleeping));
    const wait = page.getByRole('button', {name:'Wait', exact:true});
    assert.ok(await wait.isEnabled());
    const awake = await saveDigests(page);
    assert.notDeepEqual(awake[0], before[0]);
    assert.deepEqual(awake[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await state(4, 33);
    assert.deepEqual(await saveDigests(page), awake);
    await tap('Wait');
    await state(5, 33);
    assert.deepEqual((await saveDigests(page))[1], before[1]);
    console.log('OK offline sleep, wake-up on turn 4 and manual wait after reload');
}

async function checkForcedLanding(page, fixture, tap) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    const before = await saveDigests(page);
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Choose a landing to finish this turn', {exact:true}).waitFor({timeout:10000});
    const wait = page.getByRole('button', {name:'Wait', exact:true});
    assert.ok(await wait.isDisabled());
    assert.equal(await page.locator('#turn').innerText(), 'Turn 5');
    assert.equal(await page.locator('#position').innerText(), '11, 9');
    await tap('Actions', 'Row 9');
    assert.deepEqual(await saveDigests(page), before);
    await tap('Land at 12, 9');
    await page.getByText('Turn 8 saved on this device', {exact:true}).waitFor({timeout:10000});
    assert.equal(await page.locator('#position').innerText(), '12, 9');
    assert.ok(await wait.isEnabled());
    const after = await saveDigests(page);
    assert.notDeepEqual(after[0], before[0]);
    assert.deepEqual(after[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn 8', {exact:true}).waitFor();
    assert.equal(await page.locator('#position').innerText(), '12, 9');
    assert.ok(await wait.isEnabled());
    assert.deepEqual(await saveDigests(page), after);
    console.log('OK offline forced landing pauses at turn 5 and saves on turn 8');
}

// Replay the dead autosave twice. Load the live turn-30 manual save once,
// then leave Game over open for the named Conjurer restart below.
async function checkDeath(page, fixture, tap, state, manual) {
    const bytes = require('node:fs').readFileSync(fixture);
    const dead = [...require('node:crypto').createHash('sha256').update(bytes).digest()];
    const heading = page.getByRole('heading', {name:'Game over', exact:true});
    async function resumeDead() {
        await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
        await page.reload({waitUntil:'domcontentloaded'});
        await heading.waitFor();
        await page.getByText('You have died. Open Menu to load a save or start a new game.', {exact:true}).waitFor();
        assert.equal(await page.locator('main button:enabled').count(), 1);
        assert.equal(await page.locator('#field, .stats, #turn').count(), 0);
        await tap('Menu');
        await page.getByRole('dialog', {name:'Game menu'}).waitFor();
        assert.doesNotMatch(await page.locator('body').innerText(), /Turn -|HP |Save game|Resume/);
        await tap('Close');
        await heading.waitFor();
        assert.deepEqual(await saveDigests(page), [dead, manual]);
    }
    await resumeDead();
    await tap('Menu', 'Load game', 'Close', 'Menu', 'New game', 'Conjurer', 'Close');
    assert.deepEqual(await saveDigests(page), [dead, manual]);
    await tap('Menu', 'Load game', 'Load saved game');
    await page.getByText('Loaded manual save', {exact:true}).waitFor();
    await state(30, 32);
    assert.deepEqual((await saveDigests(page))[1], manual);
    await resumeDead();
}

async function checkGjall(page, fixture, tap, state) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await state(0, 33);
    const before = await saveDigests(page);
    const prompt = () => tap('Inventory', 'Gjall', 'Sound Gjall');
    await prompt();
    await page.getByText(/starts the final battle immediately/).waitFor();
    await page.getByRole('button', {name:'Start Ragnarök', exact:true}).waitFor();
    await tap('Close');
    await state(0, 33);
    assert.deepEqual(await saveDigests(page), before);

    await prompt();
    await tap('Start Ragnarök');
    await page.getByText('Turn 1 saved on this device').waitFor({timeout:10000});
    await state(1, 33);
    const saved = await saveDigests(page);
    assert.notDeepEqual(saved[0], before[0]);
    assert.deepEqual(saved[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await state(1, 33);
    await tap('Inventory', 'Gjall');
    await page.getByRole('button', {name:'Drop', exact:true}).waitFor();
    assert.equal(await page.getByRole('button', {name:/Sound Gjall|Start Ragnarök/}).count(), 0);
    await tap('Close');
    assert.deepEqual(await saveDigests(page), saved);
    console.log('OK offline Gjall cancellation, confirmed battle and retained horn after reload');
}

async function checkFaleryn(page, fixture, tap, state) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await state(0, 33);
    const before = await saveDigests(page);
    await tap('Inventory', /faleryn/i, 'Close');
    assert.deepEqual(await saveDigests(page), before);

    await tap('Inventory', /faleryn/i, 'Eat');
    await page.getByText('Turn 1 saved on this device').waitFor({timeout:10000});
    const transformed = await saveDigests(page);
    assert.notDeepEqual(transformed[0], before[0]);
    assert.deepEqual(transformed[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn 1', {exact:true}).waitFor();
    await tap('Character');
    assert.match(await page.locator('#heading').innerText(), /· faleryn$/i);
    await tap('Close', 'Actions', 'Pick up');
    const wand = 'Use wand · wand of restoration (2)';
    await page.getByRole('button', {name:wand, exact:true}).waitFor();
    assert.equal(await page.getByRole('button', {name:/^Pick up ·/}).count(), 0);
    await page.screenshot({path:'faleryn-ground.png'});
    await tap('Close');
    assert.deepEqual(await saveDigests(page), transformed);

    await tap('Actions', 'Pick up', wand);
    await page.getByText('Turn 2 saved on this device').waitFor({timeout:10000});
    await page.reload({waitUntil:'domcontentloaded'});
    await state(2, 33);
    await tap('Character');
    assert.match(await page.locator('#heading').innerText(), /· viking$/i);
    await tap('Close', 'Actions', 'Pick up');
    await page.getByRole('button', {name:'Pick up · wand of restoration (1)', exact:true}).waitFor();
    assert.equal(await page.getByRole('button', {name:/faleryn|^Use wand ·/i}).count(), 0);
    await tap('Close');
    assert.deepEqual((await saveDigests(page))[1], before[1]);
    console.log('OK offline Faleryn meal, ground restoration and Viking reload with one charge left');
}

async function checkDeathWand(page, fixture, tap, state) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await state(0, 33);
    const before = await saveDigests(page);
    const aim = () => tap('Inventory', 'wand of death (1)', 'Aim wand');
    await aim();
    await page.getByText(/Rays may reflect/).waitFor();
    await page.screenshot({path:'death-wand-aim.png'});
    await tap('Cancel');
    await state(0, 33);
    assert.deepEqual(await saveDigests(page), before);

    await aim();
    await mapTile(page,-1,0);
    await page.getByText('Turn 1 saved on this device').waitFor({timeout:10000});
    // A kill can raise the hero's level and maximum HP.
    const stats = await page.locator('.stats').innerText();
    assert.equal(await page.locator('#position').innerText(), '33, 11');
    const saved = await saveDigests(page);
    assert.notDeepEqual(saved[0], before[0]);
    assert.deepEqual(saved[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn 1', {exact:true}).waitFor();
    assert.equal(await page.locator('.stats').innerText(), stats);
    await tap('Inventory', 'wand of death (0)');
    await page.getByRole('button', {name:'Drop', exact:true}).waitFor();
    assert.equal(await page.getByRole('button', {name:'Aim wand', exact:true}).count(), 0);
    await page.screenshot({path:'death-wand-empty.png'});
    await tap('Close');
    assert.deepEqual(await saveDigests(page), saved);
    console.log('OK offline Death wand cancellation, final westward ray and empty wand after reload');
}

async function checkGem(page, fixture, tap, state) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await state(0, 33, 10);
    const before = await saveDigests(page);
    const aim = () => tap('Inventory', 'black gem', 'Aim ray');
    await aim();
    await tap('Cancel');
    await state(0, 33, 10);
    assert.deepEqual(await saveDigests(page), before);

    await aim();
    await mapTile(page,-1,0);
    await page.getByText('Turn 1 saved on this device').waitFor({timeout:10000});
    await state(1, 33);
    const saved = await saveDigests(page);
    assert.notDeepEqual(saved[0], before[0]);
    assert.deepEqual(saved[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await state(1, 33);
    await aim();
    await tap('Cancel');
    assert.deepEqual(await saveDigests(page), saved);
    console.log('OK offline gem cancellation, one westward ray, healing and retained gem after reload');
}

async function checkScroll(page, fixture, tap, state) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await state(0, 33);
    await tap('West');
    await state(1, 32);
    const before = await saveDigests(page);
    const recall = 'scroll of recall';
    async function inspectPack() {
        await tap('Inventory');
        const pack = page.getByRole('dialog', {name:'Inventory'});
        await pack.waitFor({timeout:7000});
        assert.doesNotMatch(await pack.innerText(), /scroll of (knowledge|enchantment)/i);
        return pack;
    }
    await inspectPack();
    await tap(recall, 'Close');
    await state(1, 32);
    assert.deepEqual(await saveDigests(page), before);
    await tap('Inventory', recall, 'Read');
    await page.getByText('Turn 2 saved on this device').waitFor({timeout:10000});
    await state(2, 33);
    const saved = await saveDigests(page);
    assert.deepEqual(saved[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await state(2, 33);
    const pack = await inspectPack();
    assert.doesNotMatch(await pack.innerText(), /scroll of recall/i);
    await tap('scroll of cartography', 'Close');
    assert.deepEqual(await saveDigests(page), saved);
    console.log('OK offline scroll cancellation, Recall travel, masked names and consumption across reload');
}

async function checkDigging(page, fixture, tap) {
    const bytes = require('node:fs').readFileSync(fixture);
    async function atShaft(turn) {
        await page.getByText('Turn ' + turn, {exact:true}).waitFor();
        assert.equal(await page.locator('#position').innerText(), '36, 2');
    }
    async function start() {
        await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
        await page.reload({waitUntil:'domcontentloaded'});
        await atShaft(0);
    }
    await start();
    const before = await saveDigests(page);
    const aimPick = () => tap('Inventory', 'pick axe', 'Swing pickaxe');
    await aimPick();
    await tap('Close');
    await atShaft(0);
    assert.deepEqual(await saveDigests(page), before);
    await aimPick();
    await tap('← West');
    await page.getByText('Turn 1 saved on this device').waitFor({timeout:10000});
    await atShaft(1);
    const felled = await saveDigests(page);
    assert.notDeepEqual(felled[0], before[0]);
    assert.deepEqual(felled[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await atShaft(1);
    await tap('West');
    await page.getByText('Turn 2', {exact:true}).waitFor({timeout:10000});
    assert.equal(await page.locator('#position').innerText(), '35, 2');
    console.log('OK offline pick cancellation, tree felling and movement after reload');

    await start();
    const resume = 'Continue digging down';
    const shortcuts = page.getByRole('button', {name:/^Continue digging /});
    await tap('Actions');
    await page.getByRole('dialog', {name:'Actions'}).waitFor();
    assert.equal(await shortcuts.count(), 0);
    await tap('Close', 'Inventory', 'pick axe', 'Dig down');
    const progress = page.getByText(/^\d+ swings left · Saved$/);
    await progress.waitFor({timeout:10000});
    await atShaft(1);
    const total = 1 + parseInt(await progress.innerText(), 10);
    assert.ok(total >= 10 && total <= 20);
    const paused = await saveDigests(page);
    assert.notDeepEqual(paused[0], before[0]);
    assert.deepEqual(paused[1], before[1]);
    await tap('Actions');
    await page.getByRole('button', {name:resume, exact:true}).waitFor();
    await tap('Close');
    await page.reload({waitUntil:'domcontentloaded'});
    await atShaft(1);
    assert.deepEqual(await saveDigests(page), paused);

    for (let swing = 2; swing <= total; swing++) {
        await tap('Actions', resume);
        const left = total - swing;
        const result = left === 0 ? 'Passage opened below' : left === 1 ? 'One swing left' : left + ' swings left';
        await page.getByText(result + ' · Saved', {exact:true}).waitFor({timeout:10000});
        await atShaft(swing);
    }
    await tap('Actions');
    await page.getByRole('button', {name:'Go down', exact:true}).waitFor();
    assert.equal(await shortcuts.count(), 0);
    await tap('Close', 'Inventory', 'wand of tunneling (2)', 'Close');
    assert.deepEqual((await saveDigests(page))[1], before[1]);
    console.log('OK offline pick resumed from Actions after reload, one turn each for', total, 'swings');

    await start();
    assert.deepEqual(await saveDigests(page), before);
    const wand = 'wand of tunneling (2)';
    await tap('Inventory', wand);
    await page.getByRole('button', {name:'Dig down', exact:true}).waitFor();
    await tap('Close');
    await atShaft(0);
    assert.deepEqual(await saveDigests(page), before);

    await tap('Inventory', wand, 'Dig down');
    await page.getByText('Passage opened below · Saved', {exact:true}).waitFor({timeout:10000});
    await atShaft(1);
    const opened = await saveDigests(page);
    assert.notDeepEqual(opened[0], before[0]);
    assert.deepEqual(opened[1], before[1]);
    await tap('Inventory', 'wand of tunneling (1)', 'Close');
    await tap('Actions', 'Go down');
    const warning = page.getByRole('dialog', {name:'Go down?', exact:true});
    await warning.getByText(/cannot climb back up/i).waitFor();
    await tap('Close');
    await atShaft(1);
    assert.deepEqual(await saveDigests(page), opened);

    await tap('Actions', 'Go down', 'Descend anyway');
    await page.getByText('Turn 2 saved on this device').waitFor({timeout:10000});
    await atShaft(2);
    const descended = await saveDigests(page);
    assert.notDeepEqual(descended[0], opened[0]);
    assert.deepEqual(descended[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await atShaft(2);
    await tap('Actions', 'Go up');
    const blocked = page.getByRole('dialog', {name:'Go up', exact:true});
    await blocked.getByText(/No Lazlul's rope/i).waitFor();
    assert.equal(await blocked.getByRole('button').count(), 1);
    await tap('Close');
    await atShaft(2);
    await tap('Menu', 'Diagnostics');
    assert.match(await exportReport(page), /^Layer: 405$/m);
    assert.deepEqual(await saveDigests(page), descended);
    console.log('OK offline wand digging, canceled descent and no-rope climb refusal after reload');
}

// A generated Conjurer after two Knowledge lessons and both magic potions.
async function checkIllusion(page, fixture, tap) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText(/^Turn [1-9][0-9]+$/).waitFor();
    const turn = Number((await page.locator('#turn').innerText()).split(' ')[1]);
    const before = await saveDigests(page);
    const spell = 'Illusory self · 6 MP';
    await tap('Spells', spell, 'Close');
    assert.equal(await page.locator('#turn').innerText(), 'Turn ' + turn);
    assert.match(await page.locator('.stats b').innerText(), /MP 6\/6/);
    assert.deepEqual(await saveDigests(page), before);
    await tap('Spells', spell, 'Cast');
    await page.getByText('Turn ' + (turn + 1) + ' saved on this device').waitFor({timeout:10000});
    assert.match(await page.locator('.stats b').innerText(), /MP 0\/6/);
    // Look around once so the escort can be seen even behind the hero.
    await tap('Wait');
    await page.getByText('Turn ' + (turn + 2) + ' saved on this device').waitFor({timeout:10000});
    const saved = await saveDigests(page);
    assert.notDeepEqual(saved[0], before[0]);
    assert.deepEqual(saved[1], before[1]);

    // The escort can appear on different tiles. Match the full visible
    // label, including direction and coordinates, across the offline reload.
    async function inspect() {
        await page.getByText('Turn ' + (turn + 2), {exact:true}).waitFor();
        await tap('Actions', 'Inspect terrain');
        const illusion = page.getByRole('button', {name:/illusion Student · \d+, \d+$/});
        assert.equal(await illusion.count(), 1);
        const name = await illusion.innerText();
        await illusion.tap();
        assert.equal(await page.locator('#heading').innerText(), 'Terrain · ' + name.split(' · ')[1]);
        assert.equal((await page.locator('.details').innerText()).split('\n')[0], name);
        await tap('Close');
        return name;
    }
    const name = await inspect();
    await page.reload({waitUntil:'domcontentloaded'});
    assert.equal(await inspect(), name);
    assert.deepEqual(await saveDigests(page), saved);
    console.log('OK offline Illusory Self, free cancel, six MP and restored escort', name);
}

async function checkVampire(page, fixture, tap, state) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await state(0, 33);
    const before = await saveDigests(page);
    const aim = () => tap('Actions', 'Melee attack', '→ vampire · 34, 11');
    await aim();
    await page.getByRole('button', {name:'Attack vampire', exact:true}).waitFor();
    await page.screenshot({path:'vampire-confirm.png'});
    await tap('Close');
    await state(0, 33);
    assert.deepEqual(await saveDigests(page), before);

    await aim();
    await tap('Attack vampire');
    await page.getByText('Turn 1 saved on this device').waitFor({timeout:12000});
    await tap('Actions', 'Recent messages');
    // Assert the hero's attack, independent of the hit and retaliation rolls.
    assert.match(await page.locator('.details').innerText(), /^Erik attacks? vampire\.$/mi);
    await page.screenshot({path:'vampire-attack.png'});
    await tap('Close');
    const saved = await saveDigests(page);
    assert.notDeepEqual(saved[0], before[0]);
    assert.deepEqual(saved[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn 1', {exact:true}).waitFor();
    assert.equal(await page.locator('#position').innerText(), '33, 11');
    assert.deepEqual(await saveDigests(page), saved);
    console.log('OK offline visible Vampire, canceled melee, confirmed attack and saved turn after reload');
}

async function checkThokk(page, tap, encounter, captured) {
    async function resume(turn, file) {
        if (file) {
            const bytes = require('node:fs').readFileSync(file);
            await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
        }
        await page.reload({waitUntil:'domcontentloaded'});
        await page.getByText('Turn ' + turn, {exact:true}).waitFor();
    }
    const saved = turn => page.getByText('Turn ' + turn + ' saved on this device').waitFor({timeout:12000});
    await resume(186, encounter);
    const before = await saveDigests(page);
    const aim = () => tap('Actions', 'Melee attack', '↘ Thokk · 61, 4');
    await aim();
    await tap('Cancel');
    assert.deepEqual(await saveDigests(page), before);
    assert.equal(await page.locator('#turn').innerText(), 'Turn 186');
    await aim();
    await tap('Attack Thokk');
    await saved(187);
    await resume(187);

    // Use the route's actual kill checkpoint. Combat rolls after restarting
    // the browser need not match the seeded harness.
    await resume(194, captured);
    const prompt = page.getByText(/Thokk's soul is in your ring/);
    await prompt.waitFor();
    await tap('Inventory');
    await page.getByRole('button', {name:/^Equipped · .*ring of soul trapping.*Thokk/i}).tap();
    await tap('Remove');
    await saved(195);
    await resume(195);
    assert.equal(await prompt.count(), 0);
    await tap('Inventory');
    await page.getByRole('button', {name:/^ring of soul trapping.*Thokk/i}).tap();
    await page.getByRole('button', {name:'Equip', exact:true}).waitFor();
    await tap('Close');
    assert.deepEqual((await saveDigests(page))[1], before[1]);
    console.log('OK offline deliberate attack, free cancellation and protected ring removal after reload');
}

async function checkOutcome(page, fixture, tap, result, start = 0) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    const message = page.locator('section p[role=status]');
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn ' + start, {exact:true}).waitFor();
    assert.doesNotMatch(await message.innerText(), /^(Victory|Defeat) · /);
    await tap('Wait');
    await page.getByText('Turn ' + (start + 1) + ' saved on this device').waitFor({timeout:12000});
    const recorded = await message.innerText();
    assert.ok(recorded.startsWith(result + ' · Ragnarok'), recorded);
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn ' + (start + 1), {exact:true}).waitFor();
    assert.equal(await message.innerText(), recorded);
    await tap('Character');
    assert.equal((await page.locator('.details').innerText()).split('\n')[0], recorded);
    await page.screenshot({path:(start ? 'earned-ragnarok-' : 'ragnarok-') + result.toLowerCase() + '.png'});
    await tap('Close');
    assert.equal(await page.locator('#turn').innerText(), 'Turn ' + (start + 1));
    console.log('OK offline Ragnarok', result, 'on turn', start + 1, 'in status and Character after reload');
}

async function checkMagicItem(page, fixture, tap, action) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    async function resume(turn) {
        await page.reload({waitUntil:'domcontentloaded'});
        await page.getByText('Turn ' + turn, {exact:true}).waitFor();
    }
    const saved = turn => page.getByText('Turn ' + turn + ' saved on this device').waitFor({timeout:12000});
    if (action === 'enchant') {
        await page.reload({waitUntil:'domcontentloaded'});
        await page.getByText(/^Turn [1-9][0-9]+$/).waitFor();
        const turn = Number((await page.locator('#turn').innerText()).split(' ')[1]);
        const before = await saveDigests(page);
        const scroll = page.getByRole('button', {name:/scroll/i});
        const anvil = page.getByRole('button', {name:'anvil', exact:true});
        const aim = async () => {
            await tap('Inventory');
            const name = await scroll.innerText({timeout:7000});
            assert.doesNotMatch(name, /enchantment/i);
            await tap(name, 'Read');
            await anvil.waitFor({timeout:7000});
        };
        await aim();
        await tap('Close');
        assert.equal(await page.locator('#turn').innerText(), 'Turn ' + turn);
        assert.deepEqual(await saveDigests(page), before);
        await aim();
        await tap('anvil');
        await saved(turn + 1);
        await resume(turn + 1);
        await tap('Inventory');
        await page.getByRole('button', {name:'platinum anvil', exact:true}).waitFor({timeout:7000});
        assert.equal(await anvil.count(), 0);
        assert.equal(await scroll.count(), 0);
        await page.screenshot({path:'platinum-anvil.png'});
        await tap('Close');
        console.log('OK offline Enchantment, free cancellation and Platinum Anvil on turn', turn + 1);
        return;
    }
    await resume(action === 'ocarina' ? 1 : 0);
    const before = await saveDigests(page);
    if (action === 'identify') {
        const source = 'scroll of identification';
        const wand = page.getByRole('button', {name:/wand/i});
        const aim = () => tap('Inventory', source, 'Read');
        await aim();
        const appearance = await wand.innerText({timeout:7000});
        assert.doesNotMatch(appearance, /wishing/i);
        await page.screenshot({path:'identify-target.png'});
        await tap('Close');
        assert.equal(await page.locator('#turn').innerText(), 'Turn 0');
        assert.deepEqual(await saveDigests(page), before);
        await aim();
        await tap(appearance);
        await saved(1);
        await resume(1);
        await tap('Inventory');
        await page.getByRole('button', {name:'wand of wishing (2)', exact:true}).waitFor({timeout:7000});
        assert.equal(await page.getByRole('button', {name:source, exact:true}).count(), 0);
        await tap('wand of wishing (2)', 'Make a wish');
        await page.getByRole('textbox', {name:'Item name'}).fill('ring of invisibility');
        await tap('Wish');
        await saved(2);
        await resume(2);
        await tap('Inventory');
        await page.getByRole('button', {name:/ring of invisibility/i}).waitFor({timeout:7000});
        assert.equal(await wand.innerText(), 'wand of wishing (1)');
        await page.screenshot({path:'identify-wish.png'});
        await tap('Close');
        console.log('OK offline Identification, free cancellation and wish after reload');
    } else if (action === 'recharge') {
        const source = 'scroll of recharging', empty = 'wand of wishing (0)';
        const aim = () => tap('Inventory', source, 'Read');
        const button = name => page.getByRole('button', {name, exact:true});
        await aim();
        await button(empty).waitFor({timeout:7000});
        assert.equal(await button(source).count(), 0);
        await page.screenshot({path:'recharge-targets.png'});
        await tap('Close');
        assert.equal(await page.locator('#turn').innerText(), 'Turn 0');
        assert.deepEqual(await saveDigests(page), before);
        await aim();
        await tap(empty);
        await saved(1);
        await resume(1);
        await tap('Inventory');
        await button('wand of wishing (1)').waitFor({timeout:7000});
        assert.equal(await button(source).count(), 0);
        assert.equal(await button(empty).count(), 0);
        await page.screenshot({path:'recharge-restored.png'});
        await tap('Close');
        console.log('OK offline Recharging cancellation and one charge after reload');
    } else if (action === 'wish') {
        const input = page.getByRole('textbox', {name:'Item name'});
        const enter = () => tap('Inventory', 'wand of wishing (2)', 'Make a wish');
        await enter();
        await input.fill('glass ocarina');
        await tap('Close');
        assert.deepEqual(await saveDigests(page), before);
        await enter();
        assert.equal(await input.inputValue(), '');
        await input.fill('glass ocarina');
        await tap('Wish');
        await saved(1);
        await resume(1);
        await tap('Inventory');
        await page.getByRole('button', {name:/glass ocarina/i}).waitFor({timeout:7000});
        await tap('wand of wishing (1)', 'Make a wish');
        await input.fill('2 glass ocarina');
        await tap('Wish');
        await saved(2);
        await page.getByText('You have wasted your wish.', {exact:true}).waitFor({timeout:7000});
        await resume(2);
        await tap('Inventory');
        assert.equal(await page.getByRole('button', {name:/glass ocarina/i}).count(), 1);
        await tap('Close');
        console.log('OK offline cancellation, successful wish, rejected quantity and reload');
    } else {
        async function inspectMusic(turn, trained) {
            const slots = await saveDigests(page);
            await tap('Character');
            const lines = (await page.locator('.details').innerText()).split('\n');
            assert.ok(lines.includes('Time stop'));
            assert.equal(lines.includes('Musical acuity (1)'), trained);
            await tap('Close');
            assert.equal(await page.locator('#turn').innerText(), 'Turn ' + turn);
            assert.deepEqual(await saveDigests(page), slots);
        }
        await inspectMusic(1, false);
        const play = () => tap('Inventory', 'glass ocarina', 'Play ocarina');
        await play();
        await tap('Close');
        assert.deepEqual(await saveDigests(page), before);
        await play();
        await tap('Play anyway');
        await saved(2);
        await resume(2);
        await inspectMusic(2, true);
        await tap('Menu', 'Diagnostics');
        assert.match(await exportReport(page), /^Layer: 411$/m);
        await play();
        await tap('Village');
        await saved(3);
        await resume(3);
        await tap('Menu', 'Diagnostics');
        assert.match(await exportReport(page), /^Layer: 401$/m);
        console.log('OK offline ocarina, free Character inspection before and after learning Music and return to Village');
    }
    assert.deepEqual((await saveDigests(page))[1], before[1]);
}

async function checkShop(page, fixture, tap) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    const before = await saveDigests(page);
    const armor = 'Buy on credit · 96 gold · leather armor';
    const shop = async (coins, debt) => {
        await page.reload({waitUntil:'domcontentloaded'});
        await tap('Actions', 'Shop');
        assert.equal(await page.locator('#turn').innerText(), 'Turn 0');
        assert.equal(await page.locator('#position').innerText(), '37, 10');
        assert.ok((await page.locator('.details').innerText()).startsWith(coins + ' gold · Debt ' + debt + '\n'));
        assert.equal(await page.getByRole('button', {name:/^Pick up/}).count(), 0);
    };
    const saved = async balance => {
        // Trading doesn't advance time. Wait for the new receipt, not a turn change.
        await page.locator('#status').filter({hasText:balance + ' · Saved'}).waitFor({timeout:10000});
        const slots = await saveDigests(page);
        assert.deepEqual(slots[1], before[1]);
        return slots;
    };

    await shop(2000, 0);
    assert.ok(await page.getByRole('button', {name:/^Buy on credit/}).count() > 1);
    assert.deepEqual(await saveDigests(page), before);
    const stale = await page.context().newPage();
    try {
        await stale.goto(page.url(), {waitUntil:'domcontentloaded'});
        const press = name => stale.getByRole('button', {name, exact:true}).tap();
        await press('Actions');
        await press('Shop');
        await tap(armor);
        const purchased = await saved('2000 gold · Debt 96');
        assert.notDeepEqual(purchased[0], before[0]);
        await press(armor);
        await stale.getByRole('alert').filter({hasText:'Another tab saved'}).waitFor();
        assert.deepEqual(await saveDigests(page), purchased);
    } finally { await stale.close(); }
    await shop(2000, 96);
    assert.equal(await page.getByRole('button', {name:armor}).count(), 0);
    await tap('Close', 'Inventory', 'leather armor', 'Sell for 40 gold');
    await saved('2000 gold · Debt 56');
    await shop(2000, 56);
    await page.getByRole('button', {name:armor, exact:true}).waitFor();
    await tap('Pay 56 gold');
    const paid = await saved('1944 gold · Debt 0');
    await shop(1944, 0);
    assert.equal(await page.getByRole('button', {name:/^Pay /}).count(), 0);
    await tap('Close');
    assert.deepEqual(await saveDigests(page), paid);
    console.log('OK offline turn-zero shop purchase, stale tab, sale credit and payment across reloads');
}

async function checkTravel(page, fixture, tap, start) {
    const disks = start === 'disks', bless = start === 'blessing';
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    const reload = async turn => {
        await page.reload({waitUntil:'domcontentloaded'});
        await page.getByText('Turn ' + turn, {exact:true}).waitFor();
    };
    const saved = turn => page.getByText('Turn ' + turn + ' saved on this device').waitFor({timeout:15000});
    await reload(disks ? 25 : 0);
    const before = await saveDigests(page);
    if (disks) {
        assert.equal(await page.locator('#position').innerText(), '37, 7');
        await tap('Northwest');
        await saved(26);
        await reload(26);
        assert.equal(await page.locator('#position').innerText(), '36, 6');
        await tap('Northwest');
        await saved(27);
        await reload(27);
        await tap('Menu', 'Diagnostics');
        // The red exit can lead to Muspelheim or the Wasteland.
        assert.match(await exportReport(page), /^Layer: 41[12]$/m);
    } else {
        const scroll = 'scroll of traveling (b)';
        if (bless) {
            const source = 'scroll of blessing', target = 'scroll of traveling';
            await tap('Inventory', source, 'Read');
            const picker = page.getByRole('dialog', {name:source, exact:true});
            await picker.getByRole('button', {name:target, exact:true}).waitFor();
            assert.equal(await picker.getByRole('button', {name:source, exact:true}).count(), 0);
            assert.equal(await picker.getByRole('button', {name:'Equipped · mace', exact:true}).count(), 1);
            await tap('Close');
            assert.equal(await page.locator('#turn').innerText(), 'Turn 0');
            assert.deepEqual(await saveDigests(page), before);

            await tap('Inventory', source, 'Read', target);
            await saved(1);
            await reload(1);
            await tap('Inventory');
            const pack = page.getByRole('dialog', {name:'Inventory'});
            await pack.getByRole('button', {name:scroll, exact:true}).waitFor();
            assert.equal(await pack.getByRole('button', {name:source, exact:true}).count(), 0);
            await tap('Close');
        } else {
            await tap('Inventory', scroll, 'Close');
            assert.deepEqual(await saveDigests(page), before);
        }
        const arrival = bless ? 2 : 1;
        await tap('Inventory', scroll, 'Read');
        await saved(arrival);
        await reload(arrival);
        await tap('Inventory');
        const pack = page.getByRole('dialog', {name:'Inventory'});
        await pack.waitFor();
        assert.doesNotMatch(await pack.innerText(), /scroll\s+of traveling/i);
        await tap('Close', 'Menu', 'Diagnostics');
        assert.match(await exportReport(page), /^Layer: 409$/m);
    }
    const after = await saveDigests(page);
    assert.notDeepEqual(after[0], before[0]);
    assert.deepEqual(after[1], before[1]);
    console.log(disks ? 'OK offline disk restart and red exit' :
        bless ? 'OK offline Blessing cancellation, target selection and Traveling to the Crossroads after reload' :
        'OK offline Traveling cancellation and Crossroads arrival');
}

async function checkSailing(page, fixture, tap) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    const reload = () => page.reload({waitUntil:'domcontentloaded'});
    async function at(turn, position) {
        await page.getByText('Turn ' + turn, {exact:true}).waitFor({timeout:15000});
        assert.equal(await page.locator('#position').innerText(), position);
    }
    await reload();
    await at(1, '26, 6');
    const before = await saveDigests(page);
    const launch = () => tap('Inventory', 'Skidbladnir', 'Launch ship');
    await launch();
    await tap('Close');
    assert.deepEqual(await saveDigests(page), before);
    await launch();
    await tap('↘ Southeast');
    await at(2, '27, 7');
    await tap('East');
    await at(3, '28, 7');
    await tap('Actions', 'Pick up', 'Pick up · Knowledge helm');
    await page.getByText('Turn 4 saved on this device').waitFor({timeout:10000});
    await reload();
    await at(4, '28, 7');
    await tap('Inventory');
    await page.getByRole('button', {name:'Knowledge helm', exact:true}).waitFor();
    await tap('Skidbladnir');
    await page.getByText(/Move onto land to disembark/).waitFor();
    await tap('Close', 'West');
    await at(5, '27, 7');
    await tap('Northwest');
    await at(6, '26, 6');
    await launch();
    await tap('Close');
    assert.deepEqual((await saveDigests(page))[1], before[1]);
    console.log('OK offline ship launch, cargo pickup, reload afloat and disembarkation');
}

async function checkStairs(page, fixture, tap) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn 0', {exact:true}).waitFor();
    assert.equal(await page.locator('#position').innerText(), '37, 2');
    const before = await saveDigests(page);
    await tap('Actions', 'Close');
    assert.deepEqual(await saveDigests(page), before);
    // RDatabase layers 405 (Caves) and 401 (Midgard).
    for (const [turn, action, position, layer] of [
        [1, 'Go down', '15, 13', 405],
        [2, 'Go up', '37, 2', 401]
    ]) {
        await tap('Actions');
        const stairs = page.getByRole('button', {name:/^Go (up|down)$/});
        await stairs.waitFor({timeout:7000});
        assert.equal(await stairs.innerText(), action);
        await tap(action);
        await page.getByText('Turn ' + turn + ' saved on this device').waitFor({timeout:10000});
        assert.equal(await page.locator('#position').innerText(), position);
        const saved = await saveDigests(page);
        assert.deepEqual(saved[1], before[1]);
        await page.reload({waitUntil:'domcontentloaded'});
        await page.getByText('Turn ' + turn, {exact:true}).waitFor();
        assert.equal(await page.locator('#position').innerText(), position);
        await tap('Menu', 'Diagnostics');
        assert.match(await exportReport(page), new RegExp('^Layer: ' + layer + '$', 'm'));
        assert.deepEqual(await saveDigests(page), saved);
    }
    console.log('OK offline stairs down to the caves and back to the forest across reloads');
}

async function prepareOrb(page, fixture, tap) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn 0', {exact:true}).waitFor();
    const before = await saveDigests(page);
    async function aim() {
        await tap('Inventory');
        await page.getByRole('button', {name:/orb of imprisoning/i}).tap({timeout:7000});
        await tap('Use orb');
    }
    return {before, aim};
}

async function checkBackfire(page, fixture, tap, state) {
    const {before, aim} = await prepareOrb(page, fixture, tap);
    async function targetGuard() {
        await aim();
        await page.getByRole('button', {name:/34, 11/}).tap({timeout:7000});
        const warning = page.getByRole('dialog', {name:'Risk the Orb?'});
        await warning.getByText(/pull you into Vanaheim and destroy this orb/).waitFor({timeout:7000});
    }
    await targetGuard();
    await tap('Close');
    await state(0, 33);
    assert.deepEqual(await saveDigests(page), before);
    await targetGuard();
    await tap('Use anyway');
    await page.getByText('Turn 1 saved on this device').waitFor({timeout:10000});
    const saved = await saveDigests(page);
    assert.notDeepEqual(saved[0], before[0]);
    assert.deepEqual(saved[1], before[1]);
    async function imprisoned() {
        await page.getByText('Turn 1', {exact:true}).waitFor();
        await tap('Inventory');
        const pack = page.getByRole('dialog', {name:'Inventory'});
        await pack.waitFor();
        assert.doesNotMatch(await pack.innerText(), /orb of imprisoning/i);
        await tap('Close', 'Menu', 'Diagnostics');
        assert.match(await exportReport(page), /^Layer: 410$/m); // Layer_Vanaheim in RDatabase.xml
    }
    await imprisoned();
    await page.reload({waitUntil:'domcontentloaded'});
    await imprisoned();
    assert.deepEqual(await saveDigests(page), saved);
    console.log('OK offline orb backfire cancellation, consumption and Vanaheim reload');
}

async function checkOrb(page, fixture, tap) {
    const {before, aim} = await prepareOrb(page, fixture, tap);
    await aim();
    await tap('Yourself', 'Close');
    assert.deepEqual(await saveDigests(page), before);
    await aim();
    await page.getByRole('button', {name:/34, 11/}).tap({timeout:7000});
    await page.getByText('Turn 1 saved on this device').waitFor({timeout:10000});
    await aim();
    await tap('Yourself', 'Enter Vanaheim');
    await page.getByText('Turn 2 saved on this device').waitFor({timeout:10000});
    const saved = await saveDigests(page);
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn 2', {exact:true}).waitFor();
    assert.deepEqual(await saveDigests(page), saved);
    console.log('OK offline orb cancel, banish, enter Vanaheim and reload');
}

// Replay one forced relocation from the shared Smoke checkpoint. Keep the
// previous autosave until the player has actually committed a destination.
async function chooseLanding(page, fixture, tap) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn 3', {exact:true}).waitFor();
    const before = await saveDigests(page);
    const wait = page.getByRole('button', {name:'Wait', exact:true});
    await tap('Wait');
    await page.getByText('Choose a landing to finish this turn', {exact:true}).waitFor({timeout:7000});
    assert.equal(await page.locator('#turn').innerText(), 'Turn 4');
    assert.equal(await page.locator('#position').innerText(), '10, 10');
    assert.ok(await wait.isDisabled());
    await tap('Actions', 'Row 9');
    await page.getByRole('button', {name:'Land at 11, 9', exact:true}).waitFor();
    await tap('Close');
    await mapTile(page,1,-1);
    await page.getByRole('dialog', {name:'Locus Mastery', exact:true}).waitFor({timeout:7000});
    await page.screenshot({path:'locus-landing.png'});
    assert.deepEqual(await saveDigests(page), before);
    await tap('Land at 11, 9');
    await page.getByText('Turn 4 saved on this device', {exact:true}).waitFor({timeout:10000});
    const after = await saveDigests(page);
    assert.notDeepEqual(after[0], before[0]);
    assert.deepEqual(after[1], before[1]);
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('Turn 4', {exact:true}).waitFor();
    assert.equal(await page.locator('#position').innerText(), '11, 9');
    assert.ok(await wait.isEnabled());
    console.log('OK Locus Mastery rows, map targeting and completed-turn autosave');
}

// Optional controlled forest fixture. A Halcyon occupies the northern
// mountain. The matching empty peak to its west is our terrain reference.
async function inspectTerrain(page, fixture) {
    const bytes = require('node:fs').readFileSync(fixture);
    await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
    await page.reload({waitUntil:'domcontentloaded'});
    await page.getByText('10, 10', {exact:true}).waitFor();
    const field = page.locator('#field');
    await page.waitForFunction(heroMarked);
    const turn = await page.locator('#turn').innerText();
    const slots = await saveDigests(page);
    for (const viewport of [{width:390,height:844}, {width:844,height:390}]) {
        await page.setViewportSize(viewport);
        const orientation = viewport.width < viewport.height ? 'portrait' : 'landscape';
        await page.screenshot({path:'terrain-' + orientation + '.png'});
        await mapTile(page,0,-1,true);
        await page.getByRole('dialog', {name:'Terrain · 10, 9', exact:true}).waitFor({timeout:5000});
        const details = await page.locator('.details').innerText();
        assert.match(details, /halcyon/i);
        assert.match(details, /mountain/i);
        await page.screenshot({path:'terrain-inspect-' + orientation + '.png'});
        await page.getByRole('button',{name:'Close', exact:true}).tap();
        assert.equal(await page.locator('#turn').innerText(), turn);
    }
    assert.deepEqual(await saveDigests(page), slots);

    // Count pixels from the shipped artwork before CSS scaling. A full-size
    // bird leaves just 3 of the 37 snow pixels visible on this mountain.
    const colors = await field.evaluate(canvas => {
        const tile = col => {
            const data = canvas.getContext('2d').getImageData(canvas.width/2-16+col*32, canvas.height/2-45, 32, 30).data;
            let snow = 0, feathers = 0;
            for (let i = 0; i < data.length; i += 4) {
                if (data[i] === 227 && data[i+1] === 255 && data[i+2] === 255) snow++;
                if (data[i] === 160 && data[i+1] === 80 && data[i+2] === 0) feathers++;
            }
            return {snow, feathers};
        };
        return {occupied:tile(0), empty:tile(-1)};
    });
    console.log('Terrain pixels', colors);
    assert.ok(colors.empty.snow > 0 && colors.empty.feathers === 0);
    assert.ok(colors.occupied.snow >= colors.empty.snow / 4, 'Mountain summit obscured');
    assert.ok(colors.occupied.feathers > 0, 'Missing Halcyon sprite');
    console.log('OK occupied mountain visible and inspectable in both orientations');
}

async function run() {
    assert.equal(Boolean(process.env.MIDGARD_MELEE_FIXTURE), Boolean(process.env.MIDGARD_THOKK_FIXTURE),
        'Supply MIDGARD_MELEE_FIXTURE and MIDGARD_THOKK_FIXTURE together');
    const browser = await chromium.launch({ executablePath: process.env.CHROME || '/usr/bin/google-chrome' });
    try {
        const context = await browser.newContext({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });
        const page = await context.newPage();
        page.on('pageerror', console.error);
        page.on('console', m => { if(m.type()==='error') console.error(m.text().slice(0,650)); });
        await page.goto(process.argv[2] || 'http://127.0.0.1:48761/', { waitUntil: 'domcontentloaded' });
        const state = async (turn, x, hp = 30) => {
            await page.waitForSelector('button');
            await page.waitForFunction(n => document.querySelector('#turn')?.innerText === 'Turn ' + n &&
                document.querySelector('#status')?.innerText !== 'Saving…', turn, {timeout:10000});
            // The top left corner of the centered player's tile is gold.
            await page.waitForFunction(heroMarked);
            assert.equal(await page.locator('#turn').innerText(), 'Turn ' + turn);
            assert.equal(await page.locator('#position').innerText(), x + ', 11');
            assert.equal((await page.locator('.stats b').innerText()).replace(/\s+/g, ' '), `HP ${hp}/30 MP 0/0`);
        };
        const tap = async (...names) => {
            for (const name of names) {
                const step = {West:[-1,0], Northwest:[-1,-1], East:[1,0]}[name];
                if (step) await mapTile(page,...step);
                else await page.getByRole('button', {name, exact:true}).tap({timeout:7000});
            }
        };
        await page.waitForFunction(() => [...document.querySelectorAll('.heroes canvas')].filter(c => c.getContext('2d').getImageData(0,0,32,30).data.some(n => n)).length === 6);
        await page.screenshot({path:'welcome.png'});
        await tap('Quick start · Viking');
        const field = page.locator('#field');
        for (const viewport of [{width:390, height:844}, {width:844, height:390}]) {
            await page.setViewportSize(viewport);
            await mapTile(page,1,0,true);
            await page.getByRole('dialog', {name:'Terrain · 34, 11', exact:true}).waitFor({timeout:5000});
            await tap('Close');
            await state(0,33);
        }
        await page.setViewportSize({width:1440,height:900});
        await mapTile(page,1,0,true);
        await tap('Close');
        assert(await field.evaluate(c=>c.width>11*32 && c.height>9*30));
        await page.screenshot({path:'wide-map.png'});
        await page.setViewportSize({width:390,height:844});
        console.log('OK map inspection in portrait and landscape without advancing the turn');
        await tap('Actions','Talk');
        await page.getByRole('button',{name:/34, 11/}).tap({timeout:6000});
        await tap('Greetings');
        await page.getByRole('dialog').getByText(/Greetings, /).waitFor({timeout:5000});
        await page.screenshot({path:'dialogue.png'});
        await tap('Close','Actions','Shoot','Close','Spells','Close');
        await state(0,33);
        console.log('OK dialogue and canceled targeting');
        await page.waitForFunction(() => navigator.serviceWorker.controller != null);
        await page.screenshot({path: 'midgard-portrait.png'});
        for (let turn = 1; turn <= 30; turn++) {
            const name = turn === 2 ? 'West' : 'Wait';
            await tap(name);
            await page.waitForFunction(n => document.querySelector('#status')?.innerText ===
                'Turn ' + n + ' saved on this device', turn, {timeout: 10000});
            await state(turn, turn === 1 ? 33 : 32);
            if (turn === 1) {
                const downloads = [];
                page.on('download', file => downloads.push(file));
                const before = await saveDigests(page);
                await tap('Menu', 'Diagnostics', 'Close');
                await state(1, 33);
                assert.equal(downloads.length, 0);
                await tap('Menu', 'Diagnostics');
                const text = await exportReport(page);
                for (const line of ['Turn: 1', 'Position: 33, 11', 'Recent messages:'])
                    assert.ok(text.includes(line), 'Missing report field ' + line);
                assert.equal(downloads.length, 1);
                await state(1, 33);
                assert.deepEqual(await saveDigests(page), before);
                console.log('OK report cancellation and local download without changing saves');
            }
            if (turn === 2 || turn === 30) {
                await context.setOffline(true);
                await page.setViewportSize({width:844, height:390});
                await page.reload({waitUntil:'domcontentloaded'});
                await state(turn, 32);
                console.log('OK offline reload at turn', turn);
            }
        }
        await page.screenshot({path: 'midgard-landscape.png'});
        await tap('Menu', 'Save game');
        await page.getByText('Manual save · Turn 30', {exact:true}).waitFor();
        await tap('Menu', 'New game', 'Close');
        await state(30, 32);
        await page.setViewportSize({width:390, height:844});
        await tap('Inventory');
        await page.screenshot({path:'inventory.png'});
        await tap('Equipped · mace','Remove','Inventory','mace','Drop');
        await tap('Actions','Pick up','Pick up · mace','Inventory','mace','Equip');
        await state(34, 32);
        await page.reload({waitUntil:'domcontentloaded'});
        await state(34, 32);
        const slots = await saveDigests(page);
        assert.notDeepEqual(slots[0], slots[1]);
        await tap('Menu', 'Export manual save', 'Close', 'Menu', 'Export manual save');
        const [backup] = await Promise.all([page.waitForEvent('download'), tap('Export ZIP')]);
        assert.equal(backup.suggestedFilename(), 'midgard-manual.zip');
        const bytes = require('node:fs').readFileSync(await backup.path());
        assert.deepEqual([...require('node:crypto').createHash('sha256').update(bytes).digest()], slots[1]);
        assert.deepEqual(await saveDigests(page), slots);
        await state(34, 32);
        console.log('OK offline manual export matches turn 30 without changing turn 34');
        await tap('Character','Close','Menu','Load game','Load saved game');
        await page.getByText('Loaded manual save', {exact:true}).waitFor({timeout:10000});
        await state(30, 32);
        if (process.env.MIDGARD_DEATH_FIXTURE)
            await checkDeath(page, process.env.MIDGARD_DEATH_FIXTURE, tap, state, slots[1]);
        await tap('Menu','New game');
        await page.screenshot({path:'heroes.png'});
        await tap('Conjurer');
        await page.getByLabel('Hero name').fill('Astrid');
        const start = Date.now();
        await tap('Start new game');
        await page.getByText('New game · Astrid',{exact:true}).waitFor({timeout:180000});
        console.log('OK world creation in', Date.now()-start, 'ms');
        if (process.env.MIDGARD_DEATH_FIXTURE) {
            assert.deepEqual((await saveDigests(page))[1], slots[1]);
            console.log('OK offline Game over, canceled actions, manual load and confirmed restart');
        }
        await tap('Spells');
        await page.screenshot({path:'spells.png'});
        await page.getByRole('button',{name:'Set recall · 1 MP',exact:true}).tap({timeout:6000});
        await tap('Cast');
        await page.getByText('Turn 1 saved on this device').waitFor({timeout:10000});
        await page.reload({waitUntil:'domcontentloaded'});
        await tap('Character');
        await page.getByText(/Astrid · conjurer/i).waitFor({timeout:5000});
        assert.match(await page.locator('.details').innerText(), /MP 4\/5/);
        await tap('Close','Menu','Load game','Load saved game');
        await state(30,32);
        // An optional, isolated TestWorld checkpoint skips hours of progression.
        if (process.env.MIDGARD_TEST_FIXTURE) {
            const bytes = require('node:fs').readFileSync(process.env.MIDGARD_TEST_FIXTURE);
            await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
            await page.reload({waitUntil:'domcontentloaded'});
            await tap('Actions','Talk');
            await page.getByRole('button',{name:/Oldman/}).tap();
            await tap('A task', 'I will drive them out or defeat them.', 'Other topics', 'Close');
            await tap('Spells', 'Draw life · 11 MP', 'Cancel');
            await tap('Spells', 'Entomb · 13 MP', 'Close');
            assert.match(await page.locator('.stats').innerText(), /MP 30\/30/);
            await tap('Spells', 'Entomb · 13 MP');
            await page.getByRole('dialog').getByRole('button',{name:/Northwest/}).tap();
            await page.getByText('Turn 2 saved on this device').waitFor({timeout:10000});
            assert.match(await page.locator('.stats').innerText(), /MP 17\/30/);
            console.log('OK staged quest, canceled targets and directional spell');
        }
        console.log('OK named Conjurer, spell and offline resume');
        console.log('OK offline inventory, equipment, restart, manual save and restore');
        if (process.env.MIDGARD_ILLUSION_FIXTURE)
            await checkIllusion(page, process.env.MIDGARD_ILLUSION_FIXTURE, tap);
        if (process.env.MIDGARD_VAMPIRE_FIXTURE)
            await checkVampire(page, process.env.MIDGARD_VAMPIRE_FIXTURE, tap, state);
        if (process.env.MIDGARD_MELEE_FIXTURE)
            await checkThokk(page, tap, process.env.MIDGARD_MELEE_FIXTURE, process.env.MIDGARD_THOKK_FIXTURE);
        if (process.env.MIDGARD_ENCHANT_START)
            await checkMagicItem(page, process.env.MIDGARD_ENCHANT_START, tap, 'enchant');
        if (process.env.MIDGARD_IDENTIFY_FIXTURE)
            await checkMagicItem(page, process.env.MIDGARD_IDENTIFY_FIXTURE, tap, 'identify');
        if (process.env.MIDGARD_RECHARGE_FIXTURE)
            await checkMagicItem(page, process.env.MIDGARD_RECHARGE_FIXTURE, tap, 'recharge');
        if (process.env.MIDGARD_VICTORY_FIXTURE)
            await checkOutcome(page, process.env.MIDGARD_VICTORY_FIXTURE, tap, 'Victory');
        if (process.env.MIDGARD_EARNED_VICTORY_FIXTURE)
            await checkOutcome(page, process.env.MIDGARD_EARNED_VICTORY_FIXTURE, tap, 'Victory', 1688);
        if (process.env.MIDGARD_DEFEAT_FIXTURE)
            await checkOutcome(page, process.env.MIDGARD_DEFEAT_FIXTURE, tap, 'Defeat');
        if (process.env.MIDGARD_WISH_FIXTURE)
            await checkMagicItem(page, process.env.MIDGARD_WISH_FIXTURE, tap, 'wish');
        if (process.env.MIDGARD_OCARINA_FIXTURE)
            await checkMagicItem(page, process.env.MIDGARD_OCARINA_FIXTURE, tap, 'ocarina');
        if (process.env.MIDGARD_SHOP_FIXTURE)
            await checkShop(page, process.env.MIDGARD_SHOP_FIXTURE, tap);
        if (process.env.MIDGARD_GJALL_FIXTURE)
            await checkGjall(page, process.env.MIDGARD_GJALL_FIXTURE, tap, state);
        if (process.env.MIDGARD_FALERYN_FIXTURE)
            await checkFaleryn(page, process.env.MIDGARD_FALERYN_FIXTURE, tap, state);
        if (process.env.MIDGARD_HUNGER_FIXTURE) {
            const bytes = require('node:fs').readFileSync(process.env.MIDGARD_HUNGER_FIXTURE);
            await page.evaluate(b => village.store(Uint8Array.from(atob(b), c => c.charCodeAt(0))), bytes.toString('base64'));
            await page.reload();
            const warning = page.locator(".hunger");
            await warning.waitFor();
            assert.match(await warning.innerText(), /Hungry/);
            const before = await saveDigests(page);
            await page.screenshot({path:"hungry.png"});
            await tap('Inventory','Pin wand of fire (3)','wand of fire (3)');
            await page.screenshot({path:"fire-path.png"});
            await mapTile(page,1,2);
            await tap('Cancel');
            assert.deepEqual(await saveDigests(page),before);
            await warning.tap();
            await tap('Eat');
            await warning.waitFor({state:'detached'});
            await tap('Inventory','Aim wand');
            await mapTile(page,0,2);
            await page.getByText('Turn 3 saved on this device').waitFor({timeout:10000});
            console.log('OK persistent hunger, warning opens inventory, eating, free cancel and tap to fire');
        }
        if (process.env.MIDGARD_DEATH_WAND_FIXTURE)
            await checkDeathWand(page, process.env.MIDGARD_DEATH_WAND_FIXTURE, tap, state);
        if (process.env.MIDGARD_GEM_FIXTURE)
            await checkGem(page, process.env.MIDGARD_GEM_FIXTURE, tap, state);
        if (process.env.MIDGARD_SCROLL_FIXTURE)
            await checkScroll(page, process.env.MIDGARD_SCROLL_FIXTURE, tap, state);
        if (process.env.MIDGARD_DIG_FIXTURE)
            await checkDigging(page, process.env.MIDGARD_DIG_FIXTURE, tap);
        if (process.env.MIDGARD_BLESSING_FIXTURE)
            await checkTravel(page, process.env.MIDGARD_BLESSING_FIXTURE, tap, 'blessing');
        if (process.env.MIDGARD_TRAVEL_FIXTURE)
            await checkTravel(page, process.env.MIDGARD_TRAVEL_FIXTURE, tap, 'travel');
        if (process.env.MIDGARD_CROSSROADS_FIXTURE)
            await checkTravel(page, process.env.MIDGARD_CROSSROADS_FIXTURE, tap, 'disks');
        if (process.env.MIDGARD_SAIL_FIXTURE)
            await checkSailing(page, process.env.MIDGARD_SAIL_FIXTURE, tap);
        if (process.env.MIDGARD_STAIRS_FIXTURE)
            await checkStairs(page, process.env.MIDGARD_STAIRS_FIXTURE, tap);
        if (process.env.MIDGARD_TERRAIN_FIXTURE)
            await inspectTerrain(page, process.env.MIDGARD_TERRAIN_FIXTURE);
        if (process.env.MIDGARD_ORB_FIXTURE)
            await checkOrb(page, process.env.MIDGARD_ORB_FIXTURE, tap);
        if (process.env.MIDGARD_BACKFIRE_FIXTURE)
            await checkBackfire(page, process.env.MIDGARD_BACKFIRE_FIXTURE, tap, state);
        if (process.env.MIDGARD_LOCUS_FIXTURE)
            await chooseLanding(page, process.env.MIDGARD_LOCUS_FIXTURE, tap);
        if (process.env.MIDGARD_SLEEP_FIXTURE)
            await checkSleep(page, process.env.MIDGARD_SLEEP_FIXTURE, tap, state);
        if (process.env.MIDGARD_FORCED_LANDING_FIXTURE)
            await checkForcedLanding(page, process.env.MIDGARD_FORCED_LANDING_FIXTURE, tap);
        await damagedStartup(browser, page.url());
        await staleTab(browser, page.url());
    } finally {
        await browser.close();
    }
}
run().catch(e => { console.error(e); process.exitCode = 1; });
