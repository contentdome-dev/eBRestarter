'use strict';

const { settle } = require('./settle');

const EXTENSION_ORIGIN = 'chrome-extension://tab-restarter/';

/** A chrome.* event. The extension adds listeners; the events never fire on their own, the tests dispatch them. */
class FakeEvent {
    #listeners = [];

    addListener(listener) {
        this.#listeners.push(listener);
    }

    /** Calls every listener and resolves once the work they started has settled. */
    async dispatch(...args) {
        for (const listener of this.#listeners) {
            listener(...args);
        }
        await settle();
    }
}

/** chrome.storage keeps JSON, so a stored NaN comes back as null, as in the browser. */
function toStoredValue(value) {
    return value === undefined ? undefined : JSON.parse(JSON.stringify(value));
}

/**
 * In-memory browser for one extension script: the chrome.* APIs it uses with tabs, alarms and storage,
 * plus helpers for the tests to arrange the state and to inspect the result. Like Chrome, an API answers
 * asynchronously, through the callback if one is passed and through a promise otherwise, and
 * runtime.lastError is only set while a callback runs.
 * @param {{ clock: { now: number }, storage?: object, tabs?: string[], alarms?: object }} options
 */
function createFakeBrowser({ clock, storage = {}, tabs: tabUrls = [], alarms: initialAlarms = {} }) {
    const values = new Map(Object.entries(storage).map(([key, value]) => [key, toStoredValue(value)]));
    const tabs = [];
    const alarms = new Map();
    const calls = [];
    let nextTabId = 1;
    let lastError;
    let icon;
    let stalledTabQueries = 0;
    let tabCreationError;

    function record(api, args) {
        calls.push({ api, args: args.filter((arg) => typeof arg !== 'function').map((arg) => structuredClone(arg)) });
    }

    function respond(callback, operation) {
        const outcome = new Promise((resolve) => resolve(operation()));
        if (typeof callback !== 'function') {
            return outcome;
        }
        outcome.then(
            (result) => callback(result),
            (error) => {
                lastError = { message: error.message };
                try {
                    callback();
                } finally {
                    lastError = undefined;
                }
            });
        return undefined;
    }

    function readValues(keys) {
        const names = keys === null || keys === undefined ? [...values.keys()] : [keys].flat();
        return Object.fromEntries(names.filter((name) => values.has(name)).map((name) => [name, toStoredValue(values.get(name))]));
    }

    function writeValues(items) {
        for (const [key, value] of Object.entries(items)) {
            values.set(key, toStoredValue(value));
        }
    }

    function openTab(url) {
        const tab = { id: nextTabId++, url };
        tabs.push(tab);
        return { ...tab };
    }

    function createTab(url) {
        if (tabCreationError !== undefined) {
            const message = tabCreationError;
            tabCreationError = undefined;
            throw new Error(message);
        }
        return openTab(url);
    }

    // Chrome closes the tabs in the given order and stops at the first id it does not know.
    function closeTabs(tabIds) {
        for (const tabId of [tabIds].flat()) {
            const index = tabs.findIndex((tab) => tab.id === tabId);
            if (index === -1) {
                throw new Error(`No tab with id: ${tabId}.`);
            }
            tabs.splice(index, 1);
        }
    }

    function createAlarm(name, alarmInfo) {
        const info = structuredClone(alarmInfo);
        const minutes = info.delayInMinutes ?? info.periodInMinutes ?? 0;
        alarms.set(name, { info, scheduledTime: clock.now + minutes * 60_000 });
    }

    function describeAlarm(name) {
        const alarm = alarms.get(name);
        return alarm === undefined ? undefined : { name, scheduledTime: alarm.scheduledTime, periodInMinutes: alarm.info.periodInMinutes };
    }

    function clearAllAlarms() {
        const hadAlarms = alarms.size > 0;
        alarms.clear();
        return hadAlarms;
    }

    tabUrls.forEach(openTab);
    Object.entries(initialAlarms).forEach(([name, alarmInfo]) => createAlarm(name, alarmInfo));

    const chrome = {
        runtime: {
            onInstalled: new FakeEvent(),
            onStartup: new FakeEvent(),
            getURL: (path) => EXTENSION_ORIGIN + path,
            get lastError() {
                return lastError;
            },
        },
        storage: {
            local: {
                get(keys, callback) {
                    record('storage.local.get', [keys]);
                    return respond(callback, () => readValues(keys));
                },
                set(items, callback) {
                    record('storage.local.set', [items]);
                    return respond(callback, () => writeValues(items));
                },
            },
            onChanged: new FakeEvent(),
        },
        alarms: {
            create(name, alarmInfo, callback) {
                record('alarms.create', [name, alarmInfo]);
                return respond(callback, () => createAlarm(name, alarmInfo));
            },
            get(name, callback) {
                record('alarms.get', [name]);
                return respond(callback, () => describeAlarm(name));
            },
            clear(name, callback) {
                record('alarms.clear', [name]);
                return respond(callback, () => alarms.delete(name));
            },
            clearAll(callback) {
                record('alarms.clearAll', []);
                return respond(callback, clearAllAlarms);
            },
            onAlarm: new FakeEvent(),
        },
        action: {
            setIcon(details, callback) {
                record('action.setIcon', [details]);
                return respond(callback, () => {
                    icon = structuredClone(details.path);
                });
            },
        },
        tabs: {
            query(queryInfo, callback) {
                record('tabs.query', [queryInfo]);
                if (stalledTabQueries > 0) {
                    stalledTabQueries -= 1;
                    return typeof callback === 'function' ? undefined : new Promise(() => {});
                }
                return respond(callback, () => tabs.map((tab) => ({ ...tab })));
            },
            create(createProperties, callback) {
                record('tabs.create', [createProperties]);
                return respond(callback, () => createTab(createProperties.url));
            },
            remove(tabIds, callback) {
                record('tabs.remove', [tabIds]);
                return respond(callback, () => closeTabs(tabIds));
            },
            onCreated: new FakeEvent(),
            onUpdated: new FakeEvent(),
            onRemoved: new FakeEvent(),
        },
        webNavigation: {
            onErrorOccurred: new FakeEvent(),
        },
    };

    return {
        chrome,

        /** Opens a tab without an event, like a tab that a web page opened in the meantime. */
        openTab,

        /** The next tabs.query never answers, as if the browser hangs. */
        stallNextTabQuery() {
            stalledTabQueries += 1;
        },

        /** The next tabs.create fails and reports the message through runtime.lastError. */
        failNextTabCreation(message) {
            tabCreationError = message;
        },

        /** Fires an alarm as Chrome does: a one-time alarm is gone before onAlarm is dispatched. */
        async fireAlarm(name) {
            const alarm = describeAlarm(name);
            if (alarm === undefined) {
                throw new Error(`There is no alarm named "${name}".`);
            }
            if (alarm.periodInMinutes === undefined) {
                alarms.delete(name);
            }
            await chrome.alarms.onAlarm.dispatch(alarm);
        },

        currentTabs: () => tabs.map((tab) => ({ ...tab })),
        storedValues: () => readValues(null),
        scheduledAlarms: () => Object.fromEntries([...alarms].map(([name, alarm]) => [name, structuredClone(alarm.info)])),
        currentIcon: () => structuredClone(icon),
        callsTo: (api) => calls.filter((call) => call.api === api).map((call) => call.args),
    };
}

module.exports = { createFakeBrowser, EXTENSION_ORIGIN };
