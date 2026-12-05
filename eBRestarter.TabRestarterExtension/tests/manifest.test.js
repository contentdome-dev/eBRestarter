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
            ...popupScripts,
        ];

        assert.deepEqual(namedFiles.filter((file) => !extensionFileExists(file)), []);
    });

    it('contains no script that the browser does not load', () => {
        const loadedScripts = [manifest.background.service_worker, ...popupScripts];

        const unusedScripts = listExtensionFiles().filter((file) => file.endsWith('.js') && !loadedScripts.includes(file));

        assert.deepEqual(unusedScripts, []);
    });

    // The config file contains the surfbar URL with the eBesucher user name. The extension reads its own files
    // without this entry, so no web page needs to read them.
    it('does not let web pages read files of the extension', () => {
        assert.equal(manifest.web_accessible_resources, undefined);
    });
});
