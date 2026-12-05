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

/** Copies a value that the script created into this realm, so that deepEqual can compare it. */
function plain(value) {
    return structuredClone(value);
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

        const unusableConfigs = {
            'is missing': null,
            'is not valid JSON': '{ "ZIEL_URL": ',
            'has no target URL': { WARTEZEIT_MS: 300_000 },
        };
        for (const [description, config] of Object.entries(unusableConfigs)) {
            it(`returns null when the config file ${description}`, async () => {
                const { background } = startBackground({ config });

                assert.equal(await background.getActiveSettings(), null);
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

        it('does not let an earlier redirect that finishes after its failsafe unlock a running one', async () => {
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

            assert.deepEqual(browser.currentTabs(), [{ id: 3, url: 'https://first-target.example/' }]);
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
    });

    describe('tab timers', () => {
        it('restarts the timer of a tab with the current wait time when its URL changes', async () => {
            const { browser } = startBackground({ alarms: { timeout_7: { delayInMinutes: 2 } } });

            await browser.chrome.tabs.onUpdated.dispatch(7, { url: 'https://next.example/' }, { id: 7, url: 'https://next.example/' });

            assert.deepEqual(browser.scheduledAlarms(), { timeout_7: { delayInMinutes: 5 } });
        });

        it('keeps the timer when a tab changes without a new URL', async () => {
            const { browser } = startBackground({ alarms: { timeout_7: { delayInMinutes: 2 } } });

            await browser.chrome.tabs.onUpdated.dispatch(7, { status: 'complete' }, { id: 7, url: 'https://start.example/' });

            assert.deepEqual(browser.scheduledAlarms(), { timeout_7: { delayInMinutes: 2 } });
        });

        it('sets the timer to at least one minute', async () => {
            const { browser } = startBackground({ config: { ...TEST_CONFIG, WARTEZEIT_MS: 20_000 } });

            await browser.chrome.tabs.onUpdated.dispatch(7, { url: 'https://next.example/' }, { id: 7, url: 'https://next.example/' });

            assert.deepEqual(browser.scheduledAlarms(), { timeout_7: { delayInMinutes: 1 } });
        });

        it('sets no timer when no settings are available', async () => {
            const { browser } = startBackground({ config: null });

            await browser.chrome.tabs.onUpdated.dispatch(7, { url: 'https://next.example/' }, { id: 7, url: 'https://next.example/' });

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

        it('ignores alarms with other names', async () => {
            const { browser } = startBackground({ storage: { isActive: true }, tabs: TWO_TABS });

            await browser.chrome.alarms.onAlarm.dispatch({ name: 'other', scheduledTime: 0 });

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
    });
});
