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
 * runtime.lastError is only set while a callback runs. A callback that does not read runtime.lastError
 * leaves an unchecked error, which Chrome logs as "Unchecked runtime.lastError".
 * @param {{ clock: { now: number }, extensionFileExists: (path: string) => boolean, storage?: object, tabs?: string[], alarms?: object }} options
 */
function createFakeBrowser({ clock, extensionFileExists, storage = {}, tabs: tabUrls = [], alarms: initialAlarms = {} }) {
    const values = new Map(Object.entries(storage).map(([key, value]) => [key, toStoredValue(value)]));
    const tabs = [];
    const alarms = new Map();
    const calls = [];
    const nextFailures = new Map();
    const stalledCalls = { 'tabs.query': [], 'tabs.create': [], 'tabs.remove': [] };
    const uncheckedLastErrors = [];
    let nextTabId = 1;
    let lastError;
    let lastErrorWasRead = false;
    let icon;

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
                lastErrorWasRead = false;
                try {
                    callback();
                } finally {
                    if (!lastErrorWasRead) {
                        uncheckedLastErrors.push(error.message);
                    }
                    lastError = undefined;
                }
            });
        return undefined;
    }

    /** Fails the call if a test asked for it with failNextTabQuery(), failNextTabCreation() or failNextTabRemoval(). */
    function failIfRequested(api) {
        const message = nextFailures.get(api);
        if (message !== undefined) {
            nextFailures.delete(api);
            throw new Error(message);
        }
    }

    /**
     * Lets the next call of the API hang until the test answers it.
     * @returns {() => void} Lets the call answer late; it then works on the tabs that are open by then.
     */
    function stallNextCall(api) {
        let answer;
        stalledCalls[api].push(new Promise((resolve) => {
            answer = resolve;
        }));
        return answer;
    }

    /** Runs the operation at once, or once the test answers the stalled call. */
    function afterStall(stall, operation) {
        return stall === undefined ? operation() : stall.then(operation);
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

    function listTabs() {
        return tabs.map((tab) => ({ ...tab }));
    }

    function findTab(tabId) {
        const tab = tabs.find((candidate) => candidate.id === tabId);
        if (tab === undefined) {
            throw new Error(`No tab with id: ${tabId}.`);
        }
        return { ...tab };
    }

    function openTab(url) {
        const tab = { id: nextTabId++, url };
        tabs.push(tab);
        return { ...tab };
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

    // Chrome loads the icon files when they are set and fails for a file that the extension does not contain.
    function setIconFiles(path) {
        const files = typeof path === 'string' ? [path] : Object.values(path);
        const missingFile = files.find((file) => !extensionFileExists(file));
        if (missingFile !== undefined) {
            throw new Error(`Failed to set icon '${missingFile}': Failed to fetch`);
        }
        icon = structuredClone(path);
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
                lastErrorWasRead = true;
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
                return respond(callback, () => setIconFiles(details.path));
            },
        },
        tabs: {
            get(tabId, callback) {
                record('tabs.get', [tabId]);
                return respond(callback, () => findTab(tabId));
            },
            query(queryInfo, callback) {
                record('tabs.query', [queryInfo]);
                const stall = stalledCalls['tabs.query'].shift();
                return respond(callback, () => {
                    failIfRequested('tabs.query');
                    return afterStall(stall, listTabs);
                });
            },
            create(createProperties, callback) {
                record('tabs.create', [createProperties]);
                const stall = stalledCalls['tabs.create'].shift();
                return respond(callback, () => {
                    failIfRequested('tabs.create');
                    return afterStall(stall, () => openTab(createProperties.url));
                });
            },
            remove(tabIds, callback) {
                record('tabs.remove', [tabIds]);
                const stall = stalledCalls['tabs.remove'].shift();
                return respond(callback, () => {
                    failIfRequested('tabs.remove');
                    return afterStall(stall, () => closeTabs(tabIds));
                });
            },
            onCreated: new FakeEvent(),
            onUpdated: new FakeEvent(),
            onRemoved: new FakeEvent(),
        },
        webNavigation: {
            onErrorOccurred: new FakeEvent(),
            onCompleted: new FakeEvent(),
        },
    };

    return {
        chrome,

        /** Opens a tab without an event, like a tab that a web page opened in the meantime. */
        openTab,

        /** Closes a tab without an event; a test that needs onRemoved dispatches it itself. */
        closeTab(tabId) {
            closeTabs([tabId]);
        },

        /**
         * The next tabs.query does not answer, as if the browser hangs.
         * @returns {() => void} Lets the query answer late, with the tabs that are open by then.
         */
        stallNextTabQuery: () => stallNextCall('tabs.query'),

        /**
         * The next tabs.create does not answer, as if the browser hangs.
         * @returns {() => void} Lets the browser open the tab late and answer.
         */
        stallNextTabCreation: () => stallNextCall('tabs.create'),

        /**
         * The next tabs.remove does not answer, as if the browser hangs.
         * @returns {() => void} Lets the browser close the tabs late and answer.
         */
        stallNextTabRemoval: () => stallNextCall('tabs.remove'),

        /** The next tabs.query fails: a callback gets the message through runtime.lastError, a promise rejects. */
        failNextTabQuery(message) {
            nextFailures.set('tabs.query', message);
        },

        /** The next tabs.create fails: a callback gets the message through runtime.lastError, a promise rejects. */
        failNextTabCreation(message) {
            nextFailures.set('tabs.create', message);
        },

        /** The next tabs.remove fails and closes no tab, e.g. while the user drags a tab. */
        failNextTabRemoval(message) {
            nextFailures.set('tabs.remove', message);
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

        currentTabs: listTabs,
        storedValues: () => readValues(null),
        scheduledAlarms: () => Object.fromEntries([...alarms].map(([name, alarm]) => [name, structuredClone(alarm.info)])),
        currentIcon: () => structuredClone(icon),
        callsTo: (api) => calls.filter((call) => call.api === api).map((call) => call.args),

        /** The errors that a callback did not read from runtime.lastError; Chrome logs each of them. */
        uncheckedLastErrors: () => [...uncheckedLastErrors],
    };
}

module.exports = { createFakeBrowser, EXTENSION_ORIGIN };
