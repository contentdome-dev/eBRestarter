'use strict';

const assert = require('node:assert/strict');
const { describe, it } = require('node:test');
const { loadPopup, readExtensionFile, startBackground, TEST_CONFIG } = require('./support/extension-sandbox');
const { settle } = require('./support/settle');

const TARGET_URL = TEST_CONFIG.ZIEL_URL;
const TWO_TABS = ['https://first.example/', 'https://second.example/'];
const HEARTBEAT = { master_heartbeat: { periodInMinutes: 1 } };
const ACTIVE_ICON = { 16: 'Icons/eBRestarter_Redirect_On_small.png', 32: 'Icons/eBRestarter_Redirect_On_small.png' };
const INACTIVE_ICON = { 16: 'Icons/eBRestarter_Redirect_Off_small.png', 32: 'Icons/eBRestarter_Redirect_Off_small.png' };
// Chrome refuses to close tabs while the user drags one.
const TABS_LOCKED = 'Tabs cannot be edited right now (user may be dragging a tab).';
// The periodic alarm that opens the target URL again after a load error, until a page loads.
const RETRY = 'retry_after_error';

/** Copies a value that the script created into this realm, so that deepEqual can compare it. */
function plain(value) {
    return structuredClone(value);
}

/** The alarm info of a retry that is due every few minutes. */
function retryEvery(minutes) {
    return { delayInMinutes: minutes, periodInMinutes: minutes };
}

describe('background service worker', () => {
    describe('installation and browser start', () => {
        it('switches the redirect on, starts the heartbeat and the timer of the only tab when installed', async () => {
            const { browser } = startBackground({ tabs: ['https://start.example/'] });

            await browser.chrome.runtime.onInstalled.dispatch({ reason: 'install' });

            assert.deepEqual(browser.storedValues(), { isActive: true });
            assert.deepEqual(browser.scheduledAlarms(), { ...HEARTBEAT, timeout_1: { delayInMinutes: 5 } });
        });

        // onInstalled also reports updates of the extension and of the browser (Chrome: chrome_update, Firefox: browser_update).
        for (const reason of ['update', 'chrome_update', 'browser_update']) {
            it(`keeps the redirect switched off and starts the heartbeat when onInstalled reports "${reason}"`, async () => {
                const { browser } = startBackground({ storage: { isActive: false }, tabs: TWO_TABS });

                await browser.chrome.runtime.onInstalled.dispatch({ reason });

                assert.deepEqual(browser.storedValues(), { isActive: false });
                assert.deepEqual(browser.currentTabs().map((tab) => tab.id), [1, 2]);
                assert.deepEqual(browser.scheduledAlarms(), HEARTBEAT);
            });
        }

        it('starts the heartbeat and cleans up the tabs when the browser starts', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: TWO_TABS });

            await browser.chrome.runtime.onStartup.dispatch();

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
            assert.deepEqual(browser.scheduledAlarms(), { ...HEARTBEAT, timeout_3: { delayInMinutes: 5 } });
        });

        // eBRestarter ends the browser hard, so onRemoved does not run for the old tabs, and Chrome may restore the alarms
        // of the last session. Their tab ids mean nothing in the new session, and a retry belongs to the old tabs too.
        it('removes the alarms of the last session when the browser starts and times the open tab afresh', async () => {
            const { browser } = startBackground({
                storage: { isActive: true },
                tabs: ['https://start.example/'],
                alarms: { timeout_1: { delayInMinutes: 2 }, timeout_7: { delayInMinutes: 5 }, [RETRY]: retryEvery(4) },
            });

            await browser.chrome.runtime.onStartup.dispatch();

            assert.deepEqual(browser.scheduledAlarms(), { ...HEARTBEAT, timeout_1: { delayInMinutes: 5 } });
            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: 'https://start.example/' }]);
        });

        // After a restart, and when the browser loads the extension again, it shows the icon of the manifest (ON).
        const storedSwitches = {
            'the inactive icon while the redirect is switched off': [{ isActive: false }, INACTIVE_ICON],
            'the active icon while the redirect is switched on': [{ isActive: true }, ACTIVE_ICON],
            'the active icon while the switch was never stored': [{}, ACTIVE_ICON],
        };
        for (const [description, [storage, icon]] of Object.entries(storedSwitches)) {
            it(`shows ${description} as soon as the script starts`, async () => {
                const { browser } = startBackground({ storage });

                await settle();

                assert.deepEqual(browser.callsTo('action.setIcon'), [[{ path: icon }]]);
            });
        }
    });

    describe('switching the redirect on and off', () => {
        /** Starts the script with the old switch, then stores the new one, as the popup does before the event. */
        async function startAndStore(oldValue, newValue, options) {
            const environment = startBackground({ ...options, storage: { isActive: oldValue } });
            await settle();
            await environment.browser.chrome.storage.local.set({ isActive: newValue });
            return environment;
        }

        it('shows the active icon, starts the heartbeat and cleans up the tabs when switched on', async () => {
            const { browser } = await startAndStore(false, true, { tabs: TWO_TABS });

            await browser.chrome.storage.onChanged.dispatch({ isActive: { oldValue: false, newValue: true } }, 'local');

            assert.deepEqual(browser.currentIcon(), ACTIVE_ICON);
            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
            assert.deepEqual(browser.scheduledAlarms(), { ...HEARTBEAT, timeout_3: { delayInMinutes: 5 } });
        });

        it('shows the inactive icon and removes all alarms when switched off', async () => {
            const { browser } = await startAndStore(true, false, { alarms: { ...HEARTBEAT, timeout_1: { delayInMinutes: 5 } } });

            await browser.chrome.storage.onChanged.dispatch({ isActive: { oldValue: true, newValue: false } }, 'local');

            assert.deepEqual(browser.currentIcon(), INACTIVE_ICON);
            assert.deepEqual(browser.scheduledAlarms(), {});
        });

        // The only icon is the one that the start of the script sets.
        it('ignores the switch in other storage areas', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, alarms: HEARTBEAT });

            await browser.chrome.storage.onChanged.dispatch({ isActive: { oldValue: true, newValue: false } }, 'sync');

            assert.deepEqual(browser.callsTo('action.setIcon'), [[{ path: ACTIVE_ICON }]]);
            assert.deepEqual(browser.scheduledAlarms(), HEARTBEAT);
        });

        it('ignores changes of other settings', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, alarms: HEARTBEAT });

            await browser.chrome.storage.onChanged.dispatch({ customUrl: { newValue: 'https://custom.example/' } }, 'local');

            assert.deepEqual(browser.callsTo('action.setIcon'), [[{ path: ACTIVE_ICON }]]);
            assert.deepEqual(browser.scheduledAlarms(), HEARTBEAT);
        });
    });

    describe('active settings', () => {
        it('uses the custom URL and wait time when the custom settings are switched on', async () => {
            const { background } = startBackground({ storage: { useCustom: true, customUrl: 'https://custom.example/', customTimeMin: 2 } });

            assert.deepEqual(plain(await background.getActiveSettings()), { ZIEL_URL: 'https://custom.example/', WARTEZEIT_MS: 120_000 });
        });

        it('uses the custom settings with the longest wait time of 35791 minutes', async () => {
            const { background } = startBackground({ storage: { useCustom: true, customUrl: 'https://custom.example/', customTimeMin: 35_791 } });

            assert.deepEqual(plain(await background.getActiveSettings()), { ZIEL_URL: 'https://custom.example/', WARTEZEIT_MS: 2_147_460_000 });
        });

        // Earlier versions of the popup stored an empty wait time as NaN, which the storage keeps as null, and 0,
        // negative and too long wait times as they were.
        const unusableCustomSettings = {
            'that are switched off': { useCustom: false, customUrl: 'https://custom.example/', customTimeMin: 2 },
            'without a URL': { useCustom: true, customUrl: '', customTimeMin: 2 },
            'with a URL of blanks': { useCustom: true, customUrl: '   ', customTimeMin: 2 },
            'with a URL that is not http or https': { useCustom: true, customUrl: 'ftp://custom.example/', customTimeMin: 2 },
            'without a wait time': { useCustom: true, customUrl: 'https://custom.example/' },
            'with an empty wait time': { useCustom: true, customUrl: 'https://custom.example/', customTimeMin: null },
            'with a wait time of 0 minutes': { useCustom: true, customUrl: 'https://custom.example/', customTimeMin: 0 },
            'with a negative wait time': { useCustom: true, customUrl: 'https://custom.example/', customTimeMin: -5 },
            'with a wait time above 35791 minutes': { useCustom: true, customUrl: 'https://custom.example/', customTimeMin: 35_792 },
            'with a wait time that is not a whole number of minutes': { useCustom: true, customUrl: 'https://custom.example/', customTimeMin: 1.5 },
        };
        for (const [description, storage] of Object.entries(unusableCustomSettings)) {
            it(`uses the config file for custom settings ${description}`, async () => {
                const { background } = startBackground({ storage });

                assert.deepEqual(plain(await background.getActiveSettings()), TEST_CONFIG);
            });
        }

        // The browser reports the URL of a tab in this form, so the URLs can be compared.
        it('uses a custom URL in the form that the browser reports', async () => {
            const { background } = startBackground({ storage: { useCustom: true, customUrl: 'HTTPS://Custom.example', customTimeMin: 2 } });

            assert.equal((await background.getActiveSettings()).ZIEL_URL, 'https://custom.example/');
        });

        it('adds https:// to a config URL without scheme', async () => {
            const { background } = startBackground({ config: { ...TEST_CONFIG, ZIEL_URL: 'target.example/' } });

            assert.equal((await background.getActiveSettings()).ZIEL_URL, 'https://target.example/');
        });

        for (const url of ['http://target.example/', 'https://target.example/']) {
            it(`keeps the config URL ${url} as it is`, async () => {
                const { background } = startBackground({ config: { ...TEST_CONFIG, ZIEL_URL: url } });

                assert.equal((await background.getActiveSettings()).ZIEL_URL, url);
            });
        }

        it('keeps the scheme of a config URL that is written in capitals', async () => {
            const { background } = startBackground({ config: { ...TEST_CONFIG, ZIEL_URL: 'HTTPS://TARGET.example/Start' } });

            assert.equal((await background.getActiveSettings()).ZIEL_URL, 'https://target.example/Start');
        });

        const unusableConfigs = {
            'is missing': null,
            'is not valid JSON': '{ "ZIEL_URL": ',
            'has no target URL': { WARTEZEIT_MS: 300_000 },
            'has an empty target URL': { ...TEST_CONFIG, ZIEL_URL: '' },
            'has a target URL that is not http or https': { ...TEST_CONFIG, ZIEL_URL: 'ftp://target.example/' },
        };
        for (const [description, config] of Object.entries(unusableConfigs)) {
            it(`returns null when the config file ${description}`, async () => {
                const { background } = startBackground({ config });

                assert.equal(await background.getActiveSettings(), null);
            });
        }

        // The app writes whole milliseconds from 1 to 35791 minutes. Its number box also accepts parts of a minute.
        for (const milliseconds of [60_000, 150_000, 2_147_460_000]) {
            it(`uses the wait time of ${milliseconds} ms from the config file`, async () => {
                const { background } = startBackground({ config: { ...TEST_CONFIG, WARTEZEIT_MS: milliseconds } });

                assert.equal((await background.getActiveSettings()).WARTEZEIT_MS, milliseconds);
            });
        }

        // An alarm with NaN or 0 minutes fails in Firefox and rings at once in Chrome.
        const invalidConfigWaitTimes = {
            'is missing': undefined,
            'is empty': null,
            'is not a number': 'five minutes',
            'is 0': 0,
            'is shorter than one minute': 59_999,
            'is longer than 35791 minutes': 2_147_460_001,
        };
        for (const [description, milliseconds] of Object.entries(invalidConfigWaitTimes)) {
            it(`uses the default wait time of 3 minutes when the wait time in the config file ${description}`, async () => {
                const { background } = startBackground({ config: { ...TEST_CONFIG, WARTEZEIT_MS: milliseconds } });

                assert.deepEqual(plain(await background.getActiveSettings()), { ...TEST_CONFIG, WARTEZEIT_MS: 180_000 });
            });
        }

        // The popup shows a stored wait time as invalid exactly when the background ignores it.
        it('accepts exactly the wait times that the popup accepts', () => {
            const { background } = startBackground();
            const { script: popup } = loadPopup();

            for (const value of [undefined, null, '', 0, -5, 1, 1.5, 7, '7', 35_791, 35_792, Number.NaN]) {
                assert.equal(background.parseWaitTime(value), popup.parseWaitTime(value), `wait time ${String(value)}`);
            }
        });

        // Without a scheme https:// applies; the scheme may be written in capitals; only http and https are valid.
        const targetUrls = [
            ['https://target.example/start', 'https://target.example/start'],
            ['http://target.example/', 'http://target.example/'],
            ['HTTPS://TARGET.example/Start', 'https://target.example/Start'],
            ['Http://target.example', 'http://target.example/'],
            ['target.example/start', 'https://target.example/start'],
            ['  target.example  ', 'https://target.example/'],
            ['localhost:8080/start', 'https://localhost:8080/start'],
            ['target.example/next?to=https://other.example/', 'https://target.example/next?to=https://other.example/'],
            ['ftp://target.example/', null],
            ['chrome://extensions/', null],
            ['https://', null],
            ['https://target example/', null],
            ['', null],
            ['   ', null],
            [undefined, null],
            [null, null],
            [42, null],
        ];
        for (const [value, expected] of targetUrls) {
            it(`reads the target URL ${JSON.stringify(value)} as ${JSON.stringify(expected)}`, () => {
                const { background } = startBackground();

                assert.equal(background.parseTargetUrl(value), expected);
            });
        }

        // The popup refuses to save exactly the URLs that the background would ignore.
        it('accepts exactly the target URLs that the popup accepts', () => {
            const { background } = startBackground();
            const { script: popup } = loadPopup();

            for (const [value] of targetUrls) {
                assert.equal(background.parseTargetUrl(value), popup.parseTargetUrl(value), `target URL ${JSON.stringify(value)}`);
            }
        });

        it('reads the config file that ships with the extension', async () => {
            const { background } = startBackground({ config: JSON.parse(readExtensionFile('tab_restarter_config.json')) });

            const settings = plain(await background.getActiveSettings());

            assert.match(settings.ZIEL_URL, /^https:\/\//);
            assert.ok(settings.WARTEZEIT_MS >= 60_000);
        });
    });

    describe('kiosk redirect', () => {
        it('opens the URL in a new tab, closes all other tabs and starts the timer of the new tab', async () => {
            const { browser, background } = startBackground({ tabs: TWO_TABS });

            background.forceSingleTabRedirect('https://next.example/');
            await settle();

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: 'https://next.example/' }]);
            assert.deepEqual(browser.scheduledAlarms(), { timeout_3: { delayInMinutes: 5 } });
        });

        it('closes tabs that are still open one second later', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });

            background.forceSingleTabRedirect(TARGET_URL);
            await settle();
            browser.openTab('https://opened-meanwhile.example/');
            await clock.tick(1000);

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
        });

        it('closes nothing more one second later when only the new tab is open', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });

            background.forceSingleTabRedirect(TARGET_URL);
            await clock.tick(1000);

            const closeRequests = browser.callsTo('tabs.remove').map(([tabIds]) => tabIds);
            assert.deepEqual(closeRequests, [[1, 2]]);
            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
        });

        it('ignores a second redirect that starts while the first one runs', async () => {
            const { browser, background } = startBackground({ tabs: TWO_TABS });

            background.forceSingleTabRedirect('https://first-target.example/');
            background.forceSingleTabRedirect('https://second-target.example/');
            await settle();

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: 'https://first-target.example/' }]);
        });

        it('ignores further redirects until the check one second later and accepts them afterwards', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });
            background.forceSingleTabRedirect('https://first-target.example/');

            await clock.tick(999);
            background.forceSingleTabRedirect('https://ignored.example/');
            await settle();
            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: 'https://first-target.example/' }]);

            await clock.tick(1);
            background.forceSingleTabRedirect('https://second-target.example/');
            await settle();
            assert.deepEqual(browser.currentTabs(), [{ id: 4, url: 'https://second-target.example/' }]);
        });

        it('accepts the next redirect at once when no tab was open', async () => {
            const { browser, background } = startBackground({ tabs: [] });

            background.forceSingleTabRedirect('https://first-target.example/');
            await settle();
            background.forceSingleTabRedirect('https://second-target.example/');
            await settle();

            assert.deepEqual(browser.currentTabs(), [{ id: 2, url: 'https://second-target.example/' }]);
        });

        it('accepts the next redirect after five seconds when the browser does not answer', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });
            browser.stallNextTabQuery();
            background.forceSingleTabRedirect('https://first-target.example/');

            await clock.tick(4999);
            background.forceSingleTabRedirect('https://ignored.example/');
            await settle();
            assert.deepEqual(browser.currentTabs().map((tab) => tab.id), [1, 2]);

            await clock.tick(1);
            background.forceSingleTabRedirect('https://second-target.example/');
            await settle();
            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: 'https://second-target.example/' }]);
        });

        it('keeps the open tabs and accepts the next redirect when the new tab cannot be opened', async () => {
            const { browser, background } = startBackground({ tabs: TWO_TABS });
            browser.failNextTabCreation('No current window.');

            background.forceSingleTabRedirect('https://first-target.example/');
            await settle();
            assert.deepEqual(browser.currentTabs().map((tab) => tab.id), [1, 2]);

            background.forceSingleTabRedirect('https://second-target.example/');
            await settle();
            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: 'https://second-target.example/' }]);
            assert.deepEqual(browser.uncheckedLastErrors(), []);
        });

        it('keeps the open tabs and accepts the next redirect when the browser cannot list the tabs', async () => {
            const { browser, background } = startBackground({ tabs: TWO_TABS });
            browser.failNextTabQuery('No current window.');

            background.forceSingleTabRedirect('https://first-target.example/');
            await settle();
            assert.deepEqual(browser.currentTabs().map((tab) => tab.id), [1, 2]);

            background.forceSingleTabRedirect('https://second-target.example/');
            await settle();
            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: 'https://second-target.example/' }]);
            assert.deepEqual(browser.uncheckedLastErrors(), []);
        });

        it('accepts the next redirect at once when the browser cannot list the tabs one second later', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });
            background.forceSingleTabRedirect(TARGET_URL);
            await settle();
            browser.failNextTabQuery('No current window.');

            await clock.tick(1000);
            assert.equal(clock.pendingTimers, 0);

            background.forceSingleTabRedirect('https://next.example/');
            await settle();
            assert.deepEqual(browser.currentTabs(), [{ id: 4, url: 'https://next.example/' }]);
            assert.deepEqual(browser.uncheckedLastErrors(), []);
        });

        const redirectEndings = {
            'when no tab was open': { tabs: [] },
            'after the check one second later': { tabs: TWO_TABS },
            'when the new tab cannot be opened': { tabs: TWO_TABS, arrange: (browser) => browser.failNextTabCreation('No current window.') },
        };
        for (const [description, { tabs, arrange }] of Object.entries(redirectEndings)) {
            it(`stops the five-second failsafe ${description}`, async () => {
                const { browser, clock, background } = startBackground({ tabs });
                arrange?.(browser);

                background.forceSingleTabRedirect(TARGET_URL);
                await clock.tick(1000);

                assert.equal(clock.pendingTimers, 0);
            });
        }

        it('does not let the failsafe of an earlier redirect unlock a running one', async () => {
            const { browser, clock, background } = startBackground({ tabs: [] });
            background.forceSingleTabRedirect('https://first-target.example/');
            await clock.tick(4000);
            browser.stallNextTabQuery();
            background.forceSingleTabRedirect('https://second-target.example/');

            await clock.tick(1000);
            background.forceSingleTabRedirect('https://ignored.example/');
            await settle();

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: 'https://first-target.example/' }]);
        });

        it('stops an earlier redirect that the browser answers after its failsafe and leaves the lock to the running one', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });
            const answerFirstQuery = browser.stallNextTabQuery();
            background.forceSingleTabRedirect('https://first-target.example/');
            await clock.tick(5000);
            browser.stallNextTabQuery();
            background.forceSingleTabRedirect('https://second-target.example/');

            answerFirstQuery();
            await clock.tick(1000);
            background.forceSingleTabRedirect('https://ignored.example/');
            await settle();

            assert.deepEqual(browser.currentTabs().map((tab) => tab.id), [1, 2]);
        });

        // After the failsafe a newer redirect can run. If both went on, each would close the new tab of the other, the
        // window would close with its last tab, and the browser could exit.
        it('does not let an earlier redirect that the browser answers after its failsafe close the tab of the running one', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });
            const answerFirstQuery = browser.stallNextTabQuery();
            background.forceSingleTabRedirect('https://first-target.example/');
            await clock.tick(5000);
            background.forceSingleTabRedirect('https://second-target.example/');
            await settle();

            answerFirstQuery();
            await clock.tick(1000);

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: 'https://second-target.example/' }]);
        });

        it('lets the running redirect close the tab of an earlier one that the browser opens only after its failsafe', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });
            const openFirstTab = browser.stallNextTabCreation();
            background.forceSingleTabRedirect('https://first-target.example/');
            await clock.tick(5000);
            background.forceSingleTabRedirect('https://second-target.example/');
            await settle();

            openFirstTab();
            await clock.tick(1000);

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: 'https://second-target.example/' }]);
            assert.deepEqual(browser.scheduledAlarms(), { timeout_3: { delayInMinutes: 5 } });
        });

        it('plans no check one second later for an earlier redirect whose old tabs the browser closes only after its failsafe', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });
            const closeFirstOldTabs = browser.stallNextTabRemoval();
            background.forceSingleTabRedirect('https://first-target.example/');
            await clock.tick(5000);
            background.forceSingleTabRedirect('https://second-target.example/');
            await settle();

            closeFirstOldTabs();
            await settle();
            // The failsafe of the running redirect and its check one second later
            assert.equal(clock.pendingTimers, 2);

            await clock.tick(1000);
            assert.deepEqual(browser.currentTabs(), [{ id: 4, url: 'https://second-target.example/' }]);
            assert.deepEqual(browser.uncheckedLastErrors(), []);
        });

        it('does not let the check one second later close the tab of a running redirect when the browser answers it after the failsafe', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });
            background.forceSingleTabRedirect('https://first-target.example/');
            await settle();
            const answerCheck = browser.stallNextTabQuery();
            await clock.tick(5000);
            background.forceSingleTabRedirect('https://second-target.example/');
            await settle();

            answerCheck();
            await settle();
            background.forceSingleTabRedirect('https://ignored.example/');
            await clock.tick(1000);

            assert.deepEqual(browser.currentTabs(), [{ id: 4, url: 'https://second-target.example/' }]);
        });

        it('reads the error when the browser cannot close the old tabs and closes them one second later', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });
            browser.failNextTabRemoval(TABS_LOCKED);

            background.forceSingleTabRedirect(TARGET_URL);
            await settle();
            assert.deepEqual(browser.currentTabs().map((tab) => tab.id), [1, 2, 3]);

            await clock.tick(1000);
            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
            assert.deepEqual(browser.uncheckedLastErrors(), []);
        });

        it('reads the error when the browser cannot close the tabs that are still open one second later', async () => {
            const { browser, clock, background } = startBackground({ tabs: TWO_TABS });
            background.forceSingleTabRedirect(TARGET_URL);
            await settle();
            browser.openTab('https://opened-meanwhile.example/');
            browser.failNextTabRemoval(TABS_LOCKED);

            await clock.tick(1000);
            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }, { id: 4, url: 'https://opened-meanwhile.example/' }]);
            assert.deepEqual(browser.uncheckedLastErrors(), []);

            background.forceSingleTabRedirect('https://next.example/');
            await settle();
            assert.deepEqual(browser.currentTabs(), [{ id: 5, url: 'https://next.example/' }]);
        });
    });

    describe('tab check', () => {
        it('redirects to the target URL when more than one tab is open', async () => {
            const { browser, background } = startBackground({ storage: { isActive: true }, tabs: TWO_TABS });

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
        });

        it('cleans up the tabs as long as the switch was never stored', async () => {
            const { browser, background } = startBackground({ tabs: TWO_TABS });

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
        });

        it('starts the timer of the only open tab', async () => {
            const { browser, background } = startBackground({ storage: { isActive: true }, tabs: ['https://start.example/'] });

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.scheduledAlarms(), { timeout_1: { delayInMinutes: 5 } });
            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: 'https://start.example/' }]);
        });

        it('keeps the running timer of the only open tab', async () => {
            const { browser, background } = startBackground({ storage: { isActive: true }, tabs: ['https://start.example/'], alarms: { timeout_1: { delayInMinutes: 2 } } });

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.scheduledAlarms(), { timeout_1: { delayInMinutes: 2 } });
        });

        it('does nothing when no tab is open', async () => {
            const { browser, background } = startBackground({ storage: { isActive: true }, tabs: [] });

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.currentTabs(), []);
            assert.deepEqual(browser.scheduledAlarms(), {});
        });

        it('does nothing while the redirect is switched off', async () => {
            const { browser, background } = startBackground({ storage: { isActive: false }, tabs: TWO_TABS });

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.currentTabs().map((tab) => tab.id), [1, 2]);
        });

        it('keeps the tabs when no settings are available', async () => {
            const { browser, background } = startBackground({ storage: { isActive: true }, tabs: TWO_TABS, config: null });

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.currentTabs().map((tab) => tab.id), [1, 2]);
        });

        it('keeps the tabs when the browser cannot list them', async () => {
            const { browser, background } = startBackground({ storage: { isActive: true }, tabs: TWO_TABS });
            browser.failNextTabQuery('No current window.');

            await background.checkAndCleanTabs();

            assert.deepEqual(browser.currentTabs().map((tab) => tab.id), [1, 2]);
            assert.deepEqual(browser.uncheckedLastErrors(), []);
        });

        it('does nothing while a redirect is running', async () => {
            const { browser, background } = startBackground({ storage: { isActive: true }, tabs: ['https://start.example/'] });
            browser.stallNextTabQuery();
            background.forceSingleTabRedirect(TARGET_URL);

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.scheduledAlarms(), {});
        });

        it('cleans up the tabs when a tab is created', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: TWO_TABS });

            await browser.chrome.tabs.onCreated.dispatch({ id: 2, url: TWO_TABS[1] });

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
        });

        it('keeps the tab with the target URL and closes only the other tabs', async () => {
            const { browser, background } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL, 'https://popup.example/'] });

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: TARGET_URL }]);
            assert.deepEqual(browser.callsTo('tabs.create'), []);
        });

        it('keeps only the first of several tabs with the target URL', async () => {
            const { browser, background } = startBackground({ storage: { isActive: true }, tabs: ['https://popup.example/', TARGET_URL, TARGET_URL] });

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.currentTabs(), [{ id: 2, url: TARGET_URL }]);
        });

        // A page that opens a tab after it has loaded would otherwise be loaded again and again.
        it('keeps the tab with the target URL when its page opens another tab', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL] });
            const openedTab = browser.openTab('https://popup.example/');

            await browser.chrome.tabs.onCreated.dispatch(openedTab);

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: TARGET_URL }]);
        });

        // After a load error the tab with the target URL may only show an error page.
        it('replaces all tabs while a retry after a load error is planned', async () => {
            const { browser, background } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL, 'https://popup.example/'], alarms: { [RETRY]: retryEvery(2) } });

            background.checkAndCleanTabs();
            await settle();

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
        });

        it('does not close the new tab of a redirect that starts while it checks the tabs', async () => {
            const { browser, clock, background } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL, 'https://popup.example/'] });
            const answerCheck = browser.stallNextTabQuery();
            background.checkAndCleanTabs();
            await settle();
            const closeOldTabs = browser.stallNextTabRemoval();
            background.forceSingleTabRedirect(TARGET_URL);
            await settle();

            answerCheck();
            await settle();
            closeOldTabs();
            await clock.tick(1000);

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
        });
    });

    describe('tab timers', () => {
        const urlChange = [1, { url: 'https://next.example/' }, { id: 1, url: 'https://next.example/' }];

        it('restarts the timer of a tab with the current wait time when its URL changes', async () => {
            const { browser } = startBackground({ tabs: ['https://start.example/'], alarms: { timeout_1: { delayInMinutes: 2 } } });

            await browser.chrome.tabs.onUpdated.dispatch(...urlChange);

            assert.deepEqual(browser.scheduledAlarms(), { timeout_1: { delayInMinutes: 5 } });
        });

        it('keeps the timer when a tab changes without a new URL', async () => {
            const { browser } = startBackground({ tabs: ['https://start.example/'], alarms: { timeout_1: { delayInMinutes: 2 } } });

            await browser.chrome.tabs.onUpdated.dispatch(1, { status: 'complete' }, { id: 1, url: 'https://start.example/' });

            assert.deepEqual(browser.scheduledAlarms(), { timeout_1: { delayInMinutes: 2 } });
        });

        it('sets the timer to the wait time of the config file, also with parts of a minute', async () => {
            const { browser } = startBackground({ tabs: ['https://start.example/'], config: { ...TEST_CONFIG, WARTEZEIT_MS: 150_000 } });

            await browser.chrome.tabs.onUpdated.dispatch(...urlChange);

            assert.deepEqual(browser.scheduledAlarms(), { timeout_1: { delayInMinutes: 2.5 } });
        });

        it('sets the timer to the default wait time of 3 minutes when the config file has no valid wait time', async () => {
            const { browser } = startBackground({ tabs: ['https://start.example/'], config: { LANGUAGE: 'EN', ZIEL_URL: TARGET_URL } });

            await browser.chrome.tabs.onUpdated.dispatch(...urlChange);

            assert.deepEqual(browser.scheduledAlarms(), { timeout_1: { delayInMinutes: 3 } });
        });

        it('sets no timer when no settings are available', async () => {
            const { browser } = startBackground({ tabs: ['https://start.example/'], config: null });

            await browser.chrome.tabs.onUpdated.dispatch(...urlChange);

            assert.deepEqual(browser.scheduledAlarms(), {});
        });

        it('sets no timer for a tab that is no longer open', async () => {
            const { browser } = startBackground({ tabs: [] });

            await browser.chrome.tabs.onUpdated.dispatch(...urlChange);

            assert.deepEqual(browser.scheduledAlarms(), {});
        });

        // onRemoved clears the timer before the timer exists, so a timer set afterwards would stay without a tab.
        it('sets no timer for a tab that closes while the settings load', async () => {
            const { browser } = startBackground({ tabs: ['https://start.example/'] });
            const urlChanged = browser.chrome.tabs.onUpdated.dispatch(...urlChange);

            browser.closeTab(1);
            await browser.chrome.tabs.onRemoved.dispatch(1, { windowId: 1, isWindowClosing: false });
            await urlChanged;

            assert.deepEqual(browser.scheduledAlarms(), {});
        });

        it('removes the timer of a closed tab', async () => {
            const { browser } = startBackground({ alarms: { ...HEARTBEAT, timeout_7: { delayInMinutes: 5 }, timeout_8: { delayInMinutes: 5 } } });

            await browser.chrome.tabs.onRemoved.dispatch(7, { windowId: 1, isWindowClosing: false });

            assert.deepEqual(browser.scheduledAlarms(), { ...HEARTBEAT, timeout_8: { delayInMinutes: 5 } });
        });
    });

    describe('alarms', () => {
        it('cleans up the tabs on every heartbeat', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: TWO_TABS, alarms: HEARTBEAT });

            await browser.fireAlarm('master_heartbeat');

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: TARGET_URL }]);
        });

        it('opens the target URL in a single new tab when the timer of a tab runs out', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: ['https://stuck.example/'], alarms: { timeout_1: { delayInMinutes: 5 } } });

            await browser.fireAlarm('timeout_1');

            assert.deepEqual(browser.currentTabs(), [{ id: 2, url: TARGET_URL }]);
            assert.deepEqual(browser.scheduledAlarms(), { timeout_2: { delayInMinutes: 5 } });
        });

        // A timer can outlive its tab, e.g. when eBRestarter ends the browser hard and onRemoved does not run.
        it('keeps the open tab when the timer of a tab that is no longer open runs out', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: ['https://working.example/'], alarms: { timeout_7: { delayInMinutes: 5 } } });

            await browser.fireAlarm('timeout_7');

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: 'https://working.example/' }]);
            assert.deepEqual(browser.scheduledAlarms(), {});
        });

        it('opens the target URL in a single new tab when a retry after a load error is due and waits twice as long for the next one', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL], alarms: { [RETRY]: retryEvery(1) } });

            await browser.fireAlarm(RETRY);

            assert.deepEqual(browser.currentTabs(), [{ id: 2, url: TARGET_URL }]);
            assert.deepEqual(browser.scheduledAlarms(), { [RETRY]: retryEvery(2), timeout_2: { delayInMinutes: 5 } });
        });

        it('doubles the time until the next retry up to five minutes', async () => {
            const { browser, clock } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL], alarms: { [RETRY]: retryEvery(1) } });
            const delays = [];

            for (let retry = 1; retry <= 4; retry++) {
                await browser.fireAlarm(RETRY);
                await clock.tick(1000);
                delays.push(browser.scheduledAlarms()[RETRY]);
            }

            assert.deepEqual(delays, [retryEvery(2), retryEvery(4), retryEvery(5), retryEvery(5)]);
            assert.deepEqual(browser.currentTabs(), [{ id: 5, url: TARGET_URL }]);
        });

        it('keeps the tabs when a retry is due and no settings are available', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL], alarms: { [RETRY]: retryEvery(1) }, config: null });

            await browser.fireAlarm(RETRY);

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: TARGET_URL }]);
        });

        it('ignores a timer that runs out while the redirect is switched off', async () => {
            const { browser } = startBackground({ storage: { isActive: false }, tabs: ['https://stuck.example/'], alarms: { timeout_1: { delayInMinutes: 5 } } });

            await browser.fireAlarm('timeout_1');

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: 'https://stuck.example/' }]);
        });

        it('keeps the tab when its timer runs out and no settings are available', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: ['https://stuck.example/'], alarms: { timeout_1: { delayInMinutes: 5 } }, config: null });

            await browser.fireAlarm('timeout_1');

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: 'https://stuck.example/' }]);
        });

        // The name ends with the id of an open tab, as the name of a tab timer does.
        it('ignores alarms with other names', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: TWO_TABS });

            await browser.chrome.alarms.onAlarm.dispatch({ name: 'refresh_1', scheduledTime: 0 });

            assert.deepEqual(browser.currentTabs().map((tab) => tab.id), [1, 2]);
        });
    });

    describe('navigation errors', () => {
        const pageError = { tabId: 1, frameId: 0, url: 'https://broken.example/', error: 'net::ERR_NAME_NOT_RESOLVED' };

        it('opens the target URL in a single new tab when a page fails to load', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: ['https://broken.example/'] });

            await browser.chrome.webNavigation.onErrorOccurred.dispatch(pageError);

            assert.deepEqual(browser.currentTabs(), [{ id: 2, url: TARGET_URL }]);
        });

        it('opens the target URL when a page fails to load in Firefox', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: ['https://broken.example/'] });

            // Firefox names the error by its number, here NS_ERROR_UNKNOWN_HOST (0x804B001E).
            await browser.chrome.webNavigation.onErrorOccurred.dispatch({ ...pageError, error: 'Error code 2152398878' });

            assert.deepEqual(browser.currentTabs(), [{ id: 2, url: TARGET_URL }]);
        });

        it('opens the target URL when a page fails to load while the switch was never stored', async () => {
            const { browser } = startBackground({ tabs: ['https://broken.example/'] });

            await browser.chrome.webNavigation.onErrorOccurred.dispatch(pageError);

            assert.deepEqual(browser.currentTabs(), [{ id: 2, url: TARGET_URL }]);
        });

        // A navigation is aborted when the user stops it, when it turns into a download or when another navigation
        // replaces it, in Firefox also when it switches from http to https. Chrome reports net::ERR_ABORTED,
        // Firefox reports NS_BINDING_ABORTED (0x804B0002) by its number.
        for (const error of ['net::ERR_ABORTED', 'Error code 2152398850']) {
            it(`ignores an aborted navigation (${error})`, async () => {
                const { browser } = startBackground({ storage: { isActive: true }, tabs: ['https://start.example/'] });

                await browser.chrome.webNavigation.onErrorOccurred.dispatch({ ...pageError, error });

                assert.deepEqual(browser.currentTabs(), [{ id: 1, url: 'https://start.example/' }]);
            });
        }

        it('ignores errors in frames of a page', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: ['https://broken.example/'] });

            await browser.chrome.webNavigation.onErrorOccurred.dispatch({ ...pageError, frameId: 3 });

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: 'https://broken.example/' }]);
        });

        it('ignores errors while the redirect is switched off', async () => {
            const { browser } = startBackground({ storage: { isActive: false }, tabs: ['https://broken.example/'] });

            await browser.chrome.webNavigation.onErrorOccurred.dispatch(pageError);

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: 'https://broken.example/' }]);
        });

        it('keeps the tab when no settings are available', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: ['https://broken.example/'], config: null });

            await browser.chrome.webNavigation.onErrorOccurred.dispatch(pageError);

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: 'https://broken.example/' }]);
        });

        it('plans a retry in one minute also when it opens the target URL at once', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: ['https://broken.example/'] });

            await browser.chrome.webNavigation.onErrorOccurred.dispatch(pageError);

            assert.deepEqual(browser.scheduledAlarms(), { [RETRY]: retryEvery(1), timeout_2: { delayInMinutes: 5 } });
        });

        // Without internet, opening the target URL again at once fails as well, at every error again and again.
        it('plans a retry in one minute instead of opening the target URL at once when the target URL fails to load', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL] });

            await browser.chrome.webNavigation.onErrorOccurred.dispatch({ ...pageError, url: TARGET_URL });

            assert.deepEqual(browser.currentTabs(), [{ id: 1, url: TARGET_URL }]);
            assert.deepEqual(browser.scheduledAlarms(), { [RETRY]: retryEvery(1) });
        });

        for (const url of [TARGET_URL, 'https://broken.example/']) {
            it(`keeps the planned retry when ${url} fails to load`, async () => {
                const { browser } = startBackground({ storage: { isActive: true }, tabs: [url], alarms: { [RETRY]: retryEvery(2) } });

                await browser.chrome.webNavigation.onErrorOccurred.dispatch({ ...pageError, url });

                assert.deepEqual(browser.currentTabs(), [{ id: 1, url }]);
                assert.deepEqual(browser.scheduledAlarms(), { [RETRY]: retryEvery(2) });
            });
        }

        // A redirect holds its lock until its check one second later; an error of its new tab arrives meanwhile.
        for (const url of [TARGET_URL, 'https://redirected.example/']) {
            it(`plans a retry when the new tab of a running redirect fails to load ${url}`, async () => {
                const { browser, clock, background } = startBackground({ storage: { isActive: true }, tabs: ['https://stuck.example/'] });
                background.forceSingleTabRedirect(TARGET_URL);
                await settle();

                await browser.chrome.webNavigation.onErrorOccurred.dispatch({ tabId: 2, frameId: 0, url, error: 'net::ERR_CONNECTION_REFUSED' });
                await clock.tick(1000);

                assert.deepEqual(browser.currentTabs(), [{ id: 2, url: TARGET_URL }]);
                assert.deepEqual(browser.scheduledAlarms(), { [RETRY]: retryEvery(1), timeout_2: { delayInMinutes: 5 } });
            });
        }

        it('ends the retries when a page has loaded', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL], alarms: { [RETRY]: retryEvery(4), timeout_1: { delayInMinutes: 5 } } });

            await browser.chrome.webNavigation.onCompleted.dispatch({ tabId: 1, frameId: 0, url: TARGET_URL });

            assert.deepEqual(browser.scheduledAlarms(), { timeout_1: { delayInMinutes: 5 } });
        });

        const loadsThatProveNothing = {
            'a frame of a page': { tabId: 1, frameId: 3, url: 'https://frame.example/' },
            'an empty new tab': { tabId: 1, frameId: 0, url: 'about:blank' },
        };
        for (const [description, details] of Object.entries(loadsThatProveNothing)) {
            it(`keeps the retries when only ${description} has loaded`, async () => {
                const { browser } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL], alarms: { [RETRY]: retryEvery(4) } });

                await browser.chrome.webNavigation.onCompleted.dispatch(details);

                assert.deepEqual(browser.scheduledAlarms(), { [RETRY]: retryEvery(4) });
            });
        }

        it('starts again with one minute when the target URL fails after a page has loaded', async () => {
            const { browser, clock } = startBackground({ storage: { isActive: true }, tabs: [TARGET_URL] });
            const targetError = { ...pageError, url: TARGET_URL };

            await browser.chrome.webNavigation.onErrorOccurred.dispatch(targetError);
            await browser.fireAlarm(RETRY);
            await clock.tick(1000);
            assert.deepEqual(browser.scheduledAlarms()[RETRY], retryEvery(2));

            await browser.chrome.webNavigation.onCompleted.dispatch({ tabId: 2, frameId: 0, url: TARGET_URL });
            await browser.chrome.webNavigation.onErrorOccurred.dispatch({ ...targetError, tabId: 2 });

            assert.deepEqual(browser.scheduledAlarms()[RETRY], retryEvery(1));
            assert.deepEqual(browser.currentTabs(), [{ id: 2, url: TARGET_URL }]);
        });
    });
});
