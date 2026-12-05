'use strict';

const assert = require('node:assert/strict');
const { describe, it } = require('node:test');
const { settle } = require('./settle');

const ENABLED_FIELDS = { opacity: '1', pointerEvents: 'auto' };
const DISABLED_FIELDS = { opacity: '0.5', pointerEvents: 'none' };
const STORED_SETTINGS = Object.freeze({ useCustom: true, customUrl: 'https://custom.example/', customTimeMin: 7 });

/**
 * Tests of the custom settings form of the popup.
 * @param {(options?: object) => { browser: object, clock: object, document: object, open: () => Promise<void> }} loadPage
 * @param {{ savedMessage: string, invalidWaitTimeMessage: string, invalidUrlMessage: string }} expectations The
 * confirmation that the page shows after saving, and the explanations that it shows instead when the wait time or
 * the URL is not valid.
 */
function describeSettingsForm(loadPage, { savedMessage, invalidWaitTimeMessage, invalidUrlMessage }) {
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

    async function save(fields, { url, minutes }) {
        fields.useCustom.checked = true;
        fields.url.value = url;
        fields.minutes.value = minutes;
        fields.saveButton.click();
        await settle();
    }

    async function saveWithUrl(url) {
        const page = await openPage();
        const fields = fieldsOf(page);
        await save(fields, { url, minutes: '7' });
        return { page, fields };
    }

    async function saveWithMinutes(minutes) {
        const page = await openPage({ storage: STORED_SETTINGS });
        const fields = fieldsOf(page);
        await save(fields, { url: 'https://other.example/', minutes });
        return { page, fields };
    }

    describe('custom settings form', () => {
        it('shows the stored custom settings with enabled fields', async () => {
            const fields = fieldsOf(await openPage({ storage: { useCustom: true, customUrl: 'https://custom.example/', customTimeMin: 7 } }));

            assert.equal(fields.useCustom.checked, true);
            assert.equal(fields.url.value, 'https://custom.example/');
            assert.equal(fields.minutes.value, '7');
            assert.deepEqual(styleOf(fields.settingsArea), ENABLED_FIELDS);
            assert.equal(fields.status.textContent, '');
        });

        it('shows no URL and three minutes with disabled fields when nothing is stored', async () => {
            const fields = fieldsOf(await openPage());

            assert.equal(fields.useCustom.checked, false);
            assert.equal(fields.url.value, '');
            assert.equal(fields.minutes.value, '3');
            assert.deepEqual(styleOf(fields.settingsArea), DISABLED_FIELDS);
            assert.equal(fields.status.textContent, '');
        });

        it('shows three minutes without an explanation when the custom settings are on but no wait time is stored', async () => {
            const fields = fieldsOf(await openPage({ storage: { useCustom: true, customUrl: 'https://custom.example/' } }));

            assert.equal(fields.minutes.value, '3');
            assert.equal(fields.status.textContent, '');
        });

        // Earlier versions stored an empty wait time as null, and 0, negative and too long wait times as they were.
        // The background then ignores the custom settings.
        for (const storedMinutes of [null, 0, -5, 35792]) {
            it(`keeps the invalid stored wait time ${storedMinutes} in the field and explains it while the custom settings are on`, async () => {
                const fields = fieldsOf(await openPage({ storage: { ...STORED_SETTINGS, customTimeMin: storedMinutes } }));

                assert.equal(fields.minutes.value, String(storedMinutes ?? ''));
                assert.equal(fields.status.textContent, invalidWaitTimeMessage);
                assert.equal(fields.status.className, 'error');
            });

            it(`shows three minutes instead of the invalid stored wait time ${storedMinutes} while the custom settings are off`, async () => {
                const fields = fieldsOf(await openPage({ storage: { ...STORED_SETTINGS, useCustom: false, customTimeMin: storedMinutes } }));

                assert.equal(fields.minutes.value, '3');
                assert.equal(fields.status.textContent, '');
            });
        }

        // Earlier versions also stored an empty URL; the background then ignores the custom settings.
        for (const storedUrl of ['', 'ftp://custom.example/']) {
            it(`keeps the invalid stored URL "${storedUrl}" in the field and explains it while the custom settings are on`, async () => {
                const fields = fieldsOf(await openPage({ storage: { ...STORED_SETTINGS, customUrl: storedUrl } }));

                assert.equal(fields.url.value, storedUrl);
                assert.equal(fields.status.textContent, invalidUrlMessage);
                assert.equal(fields.status.className, 'error');
            });

            it(`does not explain the invalid stored URL "${storedUrl}" while the custom settings are off`, async () => {
                const fields = fieldsOf(await openPage({ storage: { ...STORED_SETTINGS, useCustom: false, customUrl: storedUrl } }));

                assert.equal(fields.status.textContent, '');
            });
        }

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

        // The browser writes the URL of a tab in this form; the background compares the URLs.
        it('stores a URL whose scheme is written in capitals as the browser writes it', async () => {
            const { page, fields } = await saveWithUrl('HTTPS://Custom.example/Start');

            assert.equal(page.browser.storedValues().customUrl, 'https://custom.example/Start');
            assert.equal(fields.url.value, 'https://custom.example/Start');
        });

        // Without a valid URL the background would silently use the config file.
        for (const url of ['', '   ', 'ftp://custom.example/', 'https://', 'https://custom example/']) {
            it(`keeps the stored settings and explains the URL when it is "${url}"`, async () => {
                const page = await openPage({ storage: STORED_SETTINGS });
                const fields = fieldsOf(page);

                await save(fields, { url, minutes: '5' });

                assert.deepEqual(page.browser.storedValues(), STORED_SETTINGS);
                assert.equal(fields.status.textContent, invalidUrlMessage);
                assert.equal(fields.status.className, 'error');
                assert.equal(fields.url.value, url);
            });
        }

        it('explains the URL first when the URL and the wait time are not valid', async () => {
            const page = await openPage({ storage: STORED_SETTINGS });
            const fields = fieldsOf(page);

            await save(fields, { url: '', minutes: '0' });

            assert.equal(fields.status.textContent, invalidUrlMessage);
        });

        // An old invalid wait time must not keep the user from switching the custom settings off. The fields are
        // disabled then and their values do not count, so the stored custom values stay as they are.
        it('stores only the switch when the custom settings are switched off, also with an invalid wait time and URL', async () => {
            const storedSettings = { ...STORED_SETTINGS, customTimeMin: 0 };
            const page = await openPage({ storage: storedSettings });
            const fields = fieldsOf(page);

            fields.url.value = '';
            fields.useCustom.checked = false;
            fields.useCustom.emit('change');
            fields.saveButton.click();
            await settle();

            assert.deepEqual(page.browser.storedValues(), { ...storedSettings, useCustom: false });
            assert.equal(fields.status.textContent, savedMessage);
            assert.equal(fields.status.className, '');
        });

        it(`shows "${savedMessage}" for two seconds after saving`, async () => {
            const { page, fields } = await saveWithUrl('https://custom.example/');

            assert.equal(fields.status.textContent, savedMessage);
            assert.equal(fields.status.className, '');
            await page.clock.tick(1999);
            assert.equal(fields.status.textContent, savedMessage);
            await page.clock.tick(1);
            assert.equal(fields.status.textContent, '');
        });

        // 35791 minutes are the longest wait time that fits into 2^31 - 1 milliseconds.
        for (const minutes of ['1', '35791']) {
            it(`stores a wait time of ${minutes} minutes`, async () => {
                const { page, fields } = await saveWithMinutes(minutes);

                assert.equal(page.browser.storedValues().customTimeMin, Number(minutes));
                assert.equal(fields.status.textContent, savedMessage);
            });
        }

        for (const minutes of ['', '0', '-5', '1.5', '35792']) {
            it(`keeps the stored settings and explains the wait time when it is "${minutes}"`, async () => {
                const { page, fields } = await saveWithMinutes(minutes);

                assert.deepEqual(page.browser.storedValues(), STORED_SETTINGS);
                assert.equal(fields.status.textContent, invalidWaitTimeMessage);
                assert.equal(fields.status.className, 'error');
                assert.equal(fields.minutes.value, minutes);
            });
        }

        it('keeps the explanation of an invalid wait time until the next save', async () => {
            const { page, fields } = await saveWithMinutes('0');

            await page.clock.tick(60_000);

            assert.equal(fields.status.textContent, invalidWaitTimeMessage);
        });

        it('does not let the timer of an earlier confirmation hide the explanation', async () => {
            const { page, fields } = await saveWithMinutes('5');
            await page.clock.tick(1000);

            await save(fields, { url: 'https://other.example/', minutes: '0' });
            await page.clock.tick(1000);

            assert.equal(fields.status.textContent, invalidWaitTimeMessage);
        });

        it(`shows "${savedMessage}" as a success after an invalid wait time was corrected`, async () => {
            const { page, fields } = await saveWithMinutes('0');

            await save(fields, { url: 'https://other.example/', minutes: '5' });

            assert.deepEqual(page.browser.storedValues(), { useCustom: true, customUrl: 'https://other.example/', customTimeMin: 5 });
            assert.equal(fields.status.textContent, savedMessage);
            assert.equal(fields.status.className, '');
        });
    });
}

module.exports = { describeSettingsForm };
