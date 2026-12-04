'use strict';

const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const { createFakeBrowser, EXTENSION_ORIGIN } = require('./fake-browser');
const { createDocument, createDocumentFromHtml } = require('./fake-document');
const { FakeClock } = require('./fake-clock');
const { settle } = require('./settle');

const EXTENSION_DIRECTORY = path.resolve(__dirname, '..', '..', 'TabRestarterExtension');
const CONFIG_FILE_NAME = 'tab_restarter_config.json';

/** The config file that the tests use unless they pass their own. */
const TEST_CONFIG = Object.freeze({ LANGUAGE: 'EN', ZIEL_URL: 'https://target.example/', WARTEZEIT_MS: 300_000 });

/** options.js has no HTML page in the extension; these are the elements it looks up. */
const OPTIONS_PAGE_ELEMENTS = Object.freeze([
    { tagName: 'input', id: 'useCustom', type: 'checkbox' },
    { tagName: 'div', id: 'settingsArea', style: 'opacity: 0.5; pointer-events: none;' },
    { tagName: 'input', id: 'zielUrl', type: 'text' },
    { tagName: 'input', id: 'wartezeitMin', type: 'number' },
    { tagName: 'button', id: 'saveBtn' },
    { tagName: 'div', id: 'status' },
]);

const silentConsole = Object.freeze({ log() {}, debug() {}, info() {}, warn() {}, error() {} });

function readExtensionFile(fileName) {
    return fs.readFileSync(path.join(EXTENSION_DIRECTORY, fileName), 'utf8');
}

/**
 * fetch for the files of the extension; any other URL fails like a network error.
 * @param {object | string | null} config Content of the config file: an object is served as JSON,
 * a string as it is, and null means that the file is missing.
 */
function createFakeFetch(config) {
    const files = new Map();
    if (config !== null) {
        files.set(EXTENSION_ORIGIN + CONFIG_FILE_NAME, typeof config === 'string' ? config : JSON.stringify(config));
    }
    return async (url) => {
        const body = files.get(String(url));
        if (body === undefined) {
            throw new TypeError('Failed to fetch');
        }
        return { ok: true, status: 200, json: async () => JSON.parse(body), text: async () => body };
    };
}

/**
 * StrykerJS switches mutants through the global __stryker__ namespace, and its command test runner
 * names the active mutant in an environment variable. Both have to reach the V8 context of the script,
 * otherwise a mutated script would always run its original code.
 */
function strykerGlobals() {
    return {
        __stryker__: globalThis.__stryker__,
        process: { env: { __STRYKER_ACTIVE_MUTANT__: process.env.__STRYKER_ACTIVE_MUTANT__ } },
    };
}

/** Runs a script of the extension unchanged in a V8 context of its own, as the browser gives every page its own globals. */
function runExtensionScript(fileName, globals) {
    const context = vm.createContext({ ...globals, ...strykerGlobals() });
    vm.runInContext(readExtensionFile(fileName), context, { filename: path.join(EXTENSION_DIRECTORY, fileName) });
    return context;
}

function createEnvironment({ storage, tabs, alarms, config = TEST_CONFIG } = {}) {
    const clock = new FakeClock();
    const browser = createFakeBrowser({ clock, storage, tabs, alarms });
    const globals = {
        chrome: browser.chrome,
        fetch: createFakeFetch(config),
        setTimeout: clock.setTimeout,
        clearTimeout: clock.clearTimeout,
        console: silentConsole,
    };
    return { clock, browser, globals };
}

async function fireDomContentLoaded(document) {
    document.emit('DOMContentLoaded');
    await settle();
}

/**
 * @typedef {object} EnvironmentOptions
 * @property {object} [storage] Values in chrome.storage.local.
 * @property {string[]} [tabs] URLs of the open tabs; their ids start at 1.
 * @property {Record<string, object>} [alarms] Existing alarms by name, with their alarm info.
 * @property {object | string | null} [config] Content of tab_restarter_config.json, see createFakeFetch.
 */

/**
 * Starts the service worker. Its top-level functions are globals of the returned context,
 * e.g. background.getActiveSettings().
 * @param {EnvironmentOptions} [options]
 */
function startBackground(options) {
    const { clock, browser, globals } = createEnvironment(options);
    const background = runExtensionScript('background.js', globals);
    return { clock, browser, background };
}

/**
 * Loads popup.js into the elements of popup.html. open() fires DOMContentLoaded and waits until the
 * popup has read its settings.
 * @param {EnvironmentOptions} [options]
 */
function loadPopup(options) {
    const { clock, browser, globals } = createEnvironment(options);
    const document = createDocumentFromHtml(readExtensionFile('popup.html'));
    runExtensionScript('popup.js', { ...globals, document });
    return { clock, browser, document, open: () => fireDomContentLoaded(document) };
}

/**
 * Loads options.js into the form elements it expects. open() works as for loadPopup().
 * @param {EnvironmentOptions} [options]
 */
function loadOptionsPage(options) {
    const { clock, browser, globals } = createEnvironment(options);
    const document = createDocument(OPTIONS_PAGE_ELEMENTS);
    runExtensionScript('options.js', { ...globals, document });
    return { clock, browser, document, open: () => fireDomContentLoaded(document) };
}

module.exports = { loadOptionsPage, loadPopup, readExtensionFile, startBackground, TEST_CONFIG };
