'use strict';

const assert = require('node:assert/strict');
const { describe, it } = require('node:test');
const { extensionFileExists, listExtensionFiles, readExtensionFile } = require('./support/extension-sandbox');

const manifest = JSON.parse(readExtensionFile('manifest.json'));

function scriptsOfPage(page) {
    return Array.from(readExtensionFile(page).matchAll(/<script\b[^>]*\bsrc="([^"]+)"/g), ([, source]) => source);
}

const popupScripts = scriptsOfPage(manifest.action.default_popup);

describe('manifest', () => {
    it('names only files that the extension contains, spelled exactly', () => {
        const namedFiles = [
            ...Object.values(manifest.icons),
            ...Object.values(manifest.action.default_icon),
            manifest.action.default_popup,
            manifest.background.service_worker,
            ...manifest.background.scripts,
            ...popupScripts,
        ];

        assert.deepEqual(namedFiles.filter((file) => !extensionFileExists(file)), []);
    });

    // Chrome runs background.service_worker and, from Chrome 121, ignores background.scripts. Firefox supports no
    // service worker for extensions and runs background.scripts; from Firefox 121 it does so although
    // service_worker is present as well.
    it('starts the same background script in Chrome and in Firefox', () => {
        assert.equal(manifest.background.service_worker, 'background.js');
        assert.deepEqual(manifest.background.scripts, [manifest.background.service_worker]);
        assert.ok(Number.parseFloat(manifest.browser_specific_settings.gecko.strict_min_version) >= 121);
    });

    it('contains no script that the browser does not load', () => {
        const loadedScripts = [manifest.background.service_worker, ...manifest.background.scripts, ...popupScripts];

        const unusedScripts = listExtensionFiles().filter((file) => file.endsWith('.js') && !loadedScripts.includes(file));

        assert.deepEqual(unusedScripts, []);
    });

    // The config file contains the surfbar URL with the eBesucher user name. The extension reads its own files
    // without this entry, so no web page needs to read them.
    it('does not let web pages read files of the extension', () => {
        assert.equal(manifest.web_accessible_resources, undefined);
    });
});
