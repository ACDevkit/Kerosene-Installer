const {chromium} = require('playwright'), path = require('path'), {pathToFileURL} = require('url'),
      assert = require('assert');
process.chdir(path.resolve(__dirname, '../dist'));
(async () => {
  let b = await chromium.launch(
      {channel: 'msedge', headless: true, args: ['--no-first-run', '--disable-background-networking']});
  try {
    const errors = [], requests = [];
    const p = await b.newPage({viewport: {width: 1400, height: 900}, offline: true, reducedMotion: 'reduce'});
    p.on('pageerror', e => errors.push(e));
    p.on('request', r => {
      if (/^https?:/.test(r.url())) requests.push(r.url())
    });
    p.setDefaultTimeout(30000);  // a build machine can be slow; the page's own clock is faked
    await p.goto(pathToFileURL(path.resolve('Kerosene-Installer.html')).href);
    await p.clock.install();
    const wait = ms => p.clock.runFor(ms), loc = a => p.locator('[data-a="' + a + '"]:visible').last(),
          click = async (...aa) => {
            for (let a of aa) await loc(a).click()
          }, see = async s => {
            assert((await p.locator('body').innerText()).toLowerCase().includes(s.toLowerCase()), s + ' missing')
          };
    async function snap(name) {
      let dims = await p.evaluate(
          () =>
              [document.body.scrollWidth - innerWidth,
               document.querySelector('#content').scrollHeight -
                   document.querySelector('#content').clientHeight]);
      console.log(name, ...dims);
      assert(dims[0] <= 0);
      await p.screenshot({path: name + '.png', fullPage: true})
    }
    const go = async () => {
      await p.check('#terms');
      await click('locate');
      await wait(930);
      const choices = await p.locator('[data-index]').all();
      if (choices.length > 1) assert(await loc('options').isDisabled());
      for (const box of choices) await box.check()
    }, scenario = async s => click('scenarios', 'scene:' + s), complete = async () => {
      await wait(5200);
      await see('View report')
    };
    const preferences = async (updates, workshop) => {
      if (await p.locator('[data-a="wsswitches"]:visible').count()) await click('wsswitches');
      const values = await p.locator('#updates, #autoAddons').evaluateAll(
          boxes => boxes.map(box => box.indeterminate ? null : box.checked));
      assert.deepStrictEqual(values, [updates, workshop])
    };
    const step = async label => assert((await p.locator('#steps').textContent()).includes(label));
    assert.equal(await p.locator('[data-a="begin"]').count(), 1);
    assert.equal(await p.locator('#steps .bars').count(), 0);
    // Help says which version this is and where to ask.
    await click('help');
    await see('Kerosene Installer ' + require('fs').readFileSync(path.join(__dirname, '../src/Window.cs'), 'utf8').match(/SetupVersion = "([^"]+)"/)[1]);
    for (const url of ['https://discord.gg/sDN7XhsYy7', 'https://fluxer.gg/FzUNNmdM'])
      assert.equal(await p.locator('dialog a[href="' + url + '"]').count(), 1);
    await p.locator('#dialog').screenshot({path: 'preview-help.png'});
    await click('dismiss');
    // A newer installer only shows an icon beside Help, and updating it takes one yes.
    assert(!await p.locator('#update').isVisible());
    await scenario('installer');
    await click('selfupdate');
    await see('Update and restart');
    await p.screenshot({path: 'preview-installer-update.png'});
    await click('dismiss', 'selfupdate', 'selfupdated');
    await see('Kerosene Installer is now');
    await click('dismiss');
    assert(!await p.locator('#update').isVisible());
    await scenario('fresh');
    // The first page: every emulator is a row that opens its own page, and Back lands on that row again.
    await click('guide', 'dismiss');
    await see('Your emulators');
    await see('No Kerosene yet');
    assert.equal(await p.locator('.emurow').count(), 2);
    assert.equal(await p.locator('[data-a="task:addons"]').count(), 0);
    await click('emu:0');
    await see('Not installed');
    await click('back');
    assert.equal(await p.evaluate(() => document.activeElement.dataset.a), 'emu:0');
    await click('begin', 'back');
    await see('Your emulators');
    await click('addfolder');
    await see('VIctory');
    await click('back');
    assert.equal(await p.locator('.emurow').count(), 3);
    await click('reset');
    await scenario('addons');
    await step('Step 1 of 4');
    await click('options');
    assert(await loc('review').isDisabled());
    await click('nearby', 'drop:0', 'folders', 'plugin:2');
    await click('wsopen:theme', 'wsstaff');
    assert.equal(await p.locator('.card').count(), 1);
    await click('wsstaff', 'wstab:addon', 'wsitem:stunt-cam', 'wsadd:stunt-cam');
    await see('Camera Kit');
    await p.fill('#wsq', 'traffic');
    await see('Traffic Lights Plus');
    assert.equal(await p.locator('.card').count(), 1);
    await p.fill('#wsq', '');
    await snap('workshop');
    await click('wsdone');
    await see('Stunt Cam');
    await snap('addons-only');
    await click('review');
    assert(await loc('confirm').isDisabled());
    await p.check('#trust');
    await click('files:0');
    await see('Keep Kerosene v0.13.1-alpha');
    await click('dismiss', 'confirm');
    await complete();
    await step('Step 4 of 4');
    await click('log');
    await see('Core and settings unchanged.');
    await click('dismiss', 'reset');
    await click('begin');
    await go();
    await click('options', 'nearby', 'wsswitches');
    await p.uncheck('#updates');
    await p.check('#autoAddons');
    await snap('bundle');
    await click('review');
    await see('Update checks off');
    await see('Automatic Workshop addon updates on');
    await p.check('#trust');
    await click('confirm');
    await complete();
    await click('log');
    await see('Photo Tools');
    await click('dismiss', 'reset');
    console.log('addon-only + bundled install ok');
    await snap('welcome');
    await click('begin');
    await snap('terms');
    assert(await loc('locate').isDisabled());
    await click('tab:1', 'tab:2', 'tab:0');
    await go();
    await snap('targets');
    await click('options', 'review');
    await snap('review');
    await click('files:0', 'dismiss', 'confirm');
    await wait(1350);
    await snap('installing');
    await click('details');
    await complete();
    await snap('finished');
    await click('log', 'dismiss', 'controls', 'dismiss', 'finish', 'home');
    await see('Kerosene is on all 2 of your emulators.');
    await click('updates', 'dismiss');
    await click('emu:0', 'emu-repair:0');
    await see('Licence');
    await click('back', 'back');
    await p.evaluate(() => act('task:repair'));
    await go();
    await click('options');
    await preferences(true, false);
    await p.uncheck('#updates');
    await p.check('#autoAddons');
    await click('back', 'options');
    await preferences(false, true);
    await click('review');
    await see('Update checks off');
    await see('Automatic Workshop addon updates on');
    await click('back', 'back');
    await p.uncheck('[data-index="1"]');
    await click('options');
    await preferences(false, true);
    console.log('install + finish ok');
    await scenario('maintenance');
    await snap('manage');
    // Rows that need something come first, each with its own action.
    assert.equal(await p.locator('.emu.needs').count(), 3);
    await see('Update available');
    await click('emu:0');
    await snap('emulator');
    await see('Update to');
    await click('back', 'updates', 'updateall');
    await p.check('#terms');
    await click('options');
    await step('Step 3 of 5');
    await click('review');
    await see('D:\\Games\\LARP');
    await click('confirm');
    await see('Updating Kerosene');
    await complete();
    await see('Updated');
    await click('home', 'emu-repair:1');
    await p.check('#terms');
    await click('options', 'review', 'confirm');
    await see('Repairing Kerosene');
    await complete();
    await see('Repaired');
    await click('home', 'emu-add:2');
    await p.check('#terms');
    await click('options', 'review', 'confirm');
    await complete();
    await see('F6');
    await click('home');
    await p.evaluate(() => act('task:remove'));
    await step('Step 1 of 3');
    assert(await loc('options').isDisabled());
    for (const box of await p.locator('[data-index]').all()) await box.check();
    await click('options', 'confirm');
    await see('D:\\Games\\Darner');
    await click('run');
    await complete();
    await see('Kerosene removed');
    await click('log');
    await see('Shared ViceHook retained');
    await click('dismiss', 'home');
    console.log('maintenance all ok');
    await scenario('none');
    await click('begin');
    await go();
    await see('No emulators found');
    assert(await loc('options').isDisabled());
    await click('browse');
    await p.fill('#path', 'unusable');
    await click('pick');
    await see('full example');
    await p.selectOption('#em', 'Nerr');
    await click('pick', 'options', 'review', 'confirm');
    await complete();
    await see('F5');
    await scenario('open');
    await click('begin');
    await go();
    await p.uncheck('[data-index="1"]');
    await click('options', 'review', 'resolve:0', 'skip:0');
    await see('Select at least one emulator');
    assert(await loc('options').isDisabled());
    for (const s of ['open', 'locked', 'conflict']) {
      await scenario(s);
      await click('begin');
      await go();
      await click('options', 'review');
      assert(await loc('confirm').isDisabled());
      await click(s === 'open' ? 'resolve:0' : 'resolve:1');
      if (s === 'conflict') await snap('conflict');
      await click(s === 'open' ? 'fix:0' : 'fix:1', 'confirm');
      await complete();
      console.log(s, 'pass')
    }
    await scenario('failure');
    await click('begin');
    await go();
    await click('options', 'review', 'confirm');
    await wait(4800);
    await see('Changes rolled back');
    await click('retry');
    await complete();
    await scenario('mixed');
    // Mixed: each row offers its own step (Update, Install); one run over both is the same task without the picks.
    assert.equal(await p.locator('[data-a="emu-update:0"]').count() + await p.locator('[data-a="emu-add:1"]').count(), 2);
    // ViceHook on its own: an older one is offered an update, and then it's current.
    await click('emu:0', 'emu-hook:0');
    await see('The latest release is 0.33.0');
    await click('hookupdate:0');
    await see('now has ViceHook 0.33.0');
    await click('dismiss', 'emu-hook:0');
    await see('ViceHook is up to date');
    await click('dismiss', 'back');
    await p.evaluate(() => act('begin'));
    await go();
    await click('options');
    await preferences(null, null);
    await click('review');
    await see('Update checks on');
    await see('Update checks off');
    await see('Apply changes');
    await click('confirm', 'cancel', 'leave', 'back', 'back');
    await see('0.13.1-alpha');
    console.log('rollback ok');
    await scenario('mixed');
    await p.evaluate(() => act('begin'));
    await go();
    await click('options', 'review', 'confirm');
    await complete();
    await click('log');
    const report = await p.locator('#dialog .line').allTextContents();
    assert(report[0].includes('Update checks off. Automatic Workshop addon updates on'));
    assert(report[1].includes('Update checks on. Automatic Workshop addon updates off'));
    await click('dismiss', 'home');
    await p.evaluate(() => act('task:repair'));
    await go();
    await click('options');
    await preferences(null, null);
    await p.click('#updates');
    await preferences(true, null);
    await click('back');
    await p.uncheck('[data-index="1"]');
    await click('options');
    await preferences(true, true);
    await click('back');
    await p.uncheck('[data-index="0"]');
    await p.check('[data-index="1"]');
    await click('options');
    await preferences(true, false);
    console.log('mixed update choices preserved per location');
    await p.setViewportSize({width: 390, height: 844});
    await click('reset');
    await snap('mobile');
    await click('scenarios');
    await snap('options');
    await click('scene:mixed');
    await p.evaluate(() => act('begin'));
    await go();
    await snap('phone-locations');
    await click('options', 'review', 'confirm');
    await complete();
    await snap('phone-done');
    await p.setViewportSize({width: 1280, height: 720});
    await click('reset');
    await snap('compact');
    await p.setViewportSize({width: 800, height: 680});
    await snap('tablet');
    console.log('Page errors', errors, 'external requests', requests);
    assert.equal(errors.length + requests.length, 0);
  } finally {
    await b.close()
  }
})().catch(e => {
  console.error(e);
  process.exitCode = 1
})
