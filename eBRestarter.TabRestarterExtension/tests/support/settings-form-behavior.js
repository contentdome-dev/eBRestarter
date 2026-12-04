'use strict';

const assert = require('node:assert/strict');
const { describe, it } = require('node:test');
const { settle } = require('./settle');

const ENABLED_FIELDS = { opacity: '1', pointerEvents: 'auto' };
const DISABLED_FIELDS = { opacity: '0.5', pointerEvents: 'none' };

/**
 * Tests of the custom settings form, which the popup and the options page share.
 * @param {(options?: object) => { browser: object, clock: object, document: object, open: () => Promise<void> }} loadPage
 * @param {{ savedMessage: string }} expectations The confirmation that the page shows after saving.
 */
function describeSettingsForm(loadPage, { savedMessage }) {
    async function openPage(options) {
        const page = loadPage(options);
        await page.open();
        return page;
    }

    function fieldsOf(page) {
        const element = (id) => page.document.getElementById(id);
        return {
            useCustom: element('useCustom'),
            url: element('zielUrl'),
            minutes: element('wartezeitMin'),
            settingsArea: element('settingsArea'),
            saveButton: element('saveBtn'),
            status: element('status'),
        };
    }

    function styleOf(element) {
        return { ...element.style };
    }

    async function saveWithUrl(url) {
        const page = await openPage();
        const fields = fieldsOf(page);
        fields.useCustom.checked = true;
        fields.url.value = url;
        fields.minutes.value = '7';
        fields.saveButton.click();
        await settle();
        return { page, fields };
    }

    describe('custom settings form', () => {
        it('shows the stored custom settings with enabled fields', async () => {
            const fields = fieldsOf(await openPage({ storage: { useCustom: true, customUrl: 'https://custom.example/', customTimeMin: 7 } }));

            assert.equal(fields.useCustom.checked, true);
            assert.equal(fields.url.value, 'https://custom.example/');
            assert.equal(fields.minutes.value, '7');
            assert.deepEqual(styleOf(fields.settingsArea), ENABLED_FIELDS);
        });

        it('shows no URL and three minutes with disabled fields when nothing is stored', async () => {
            const fields = fieldsOf(await openPage());

            assert.equal(fields.useCustom.checked, false);
            assert.equal(fields.url.value, '');
            assert.equal(fields.minutes.value, '3');
            assert.deepEqual(styleOf(fields.settingsArea), DISABLED_FIELDS);
        });

        it('enables the fields only while the checkbox is checked', async () => {
            const fields = fieldsOf(await openPage());

            fields.useCustom.checked = true;
            fields.useCustom.emit('change');
            assert.deepEqual(styleOf(fields.settingsArea), ENABLED_FIELDS);

            fields.useCustom.checked = false;
            fields.useCustom.emit('change');
            assert.deepEqual(styleOf(fields.settingsArea), DISABLED_FIELDS);
        });

        it('stores the trimmed settings and adds https:// to a URL without scheme', async () => {
            const { page, fields } = await saveWithUrl('  custom.example/start  ');

            assert.deepEqual(page.browser.storedValues(), { useCustom: true, customUrl: 'https://custom.example/start', customTimeMin: 7 });
            assert.equal(fields.url.value, 'https://custom.example/start');
        });

        for (const url of ['http://custom.example/', 'https://custom.example/']) {
            it(`stores the URL ${url} as it is`, async () => {
                const { page, fields } = await saveWithUrl(url);

                assert.equal(page.browser.storedValues().customUrl, url);
                assert.equal(fields.url.value, url);
            });
        }

        it('stores an empty URL without adding a scheme', async () => {
            const { page, fields } = await saveWithUrl('');

            assert.equal(page.browser.storedValues().customUrl, '');
            assert.equal(fields.url.value, '');
        });

        it(`shows "${savedMessage}" for two seconds after saving`, async () => {
            const { page, fields } = await saveWithUrl('https://custom.example/');

            assert.equal(fields.status.textContent, savedMessage);
            await page.clock.tick(1999);
            assert.equal(fields.status.textContent, savedMessage);
            await page.clock.tick(1);
            assert.equal(fields.status.textContent, '');
        });
    });
}

module.exports = { describeSettingsForm };
