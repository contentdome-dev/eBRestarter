'use strict';

const assert = require('node:assert/strict');
const { describe, it } = require('node:test');
const { loadPopup, TEST_CONFIG } = require('./support/extension-sandbox');
const { FakeElement } = require('./support/fake-document');
const { settle } = require('./support/settle');
const { describeSettingsForm } = require('./support/settings-form-behavior');

const GERMAN_LABELS = {
    title: 'Tab Restarter',
    langLabel: 'Sprache:',
    langAuto: 'Auto (Config)',
    statusLabel: 'Tab Restarter Status:',
    checkboxLabel: 'Manuelle Werte nutzen<br><small>(Ignoriert die eBRestarter Tab Restarter config.json)</small>',
    urlLabel: 'Ziel-URL:',
    timeLabel: 'Wartezeit (Minuten):',
    saveBtn: 'Einstellungen Speichern',
};

const ENGLISH_LABELS = {
    title: 'Tab Restarter',
    langLabel: 'Language:',
    langAuto: 'Auto (Config)',
    statusLabel: 'Tab Restarter Status:',
    checkboxLabel: 'Use manual settings<br><small>(Ignores eBRestarter Tab Restarter config.json)</small>',
    urlLabel: 'Target URL:',
    timeLabel: 'Wait time (minutes):',
    saveBtn: 'Save Settings',
};

const GERMAN_CONFIG = { ...TEST_CONFIG, LANGUAGE: 'DE' };
const GERMAN_INVALID_WAIT_TIME = 'Wartezeit: 1 bis 35791 ganze Minuten';
const ENGLISH_INVALID_WAIT_TIME = 'Wait time: 1 to 35791 whole minutes';
const GERMAN_INVALID_URL = 'Ziel-URL: gültige http(s)-Adresse';
const ENGLISH_INVALID_URL = 'Target URL: valid http(s) address';
const STORED_SETTINGS = Object.freeze({ useCustom: true, customUrl: 'https://custom.example/', customTimeMin: 7 });

async function openPopup(options) {
    const popup = loadPopup(options);
    await popup.open();
    return popup;
}

/** The texts of the translated elements, except the on/off button, whose text shows the state. */
function labelsOf(document) {
    return Object.fromEntries(document.querySelectorAll('[data-i18n]')
        .filter((element) => element.id !== 'onOffBtn')
        .map((element) => [element.dataset.i18n, element.innerHTML]));
}

function selectLanguage(document, language) {
    const select = document.getElementById('languageSelect');
    select.value = language;
    select.emit('change');
}

function onOffButtonOf(document) {
    const button = document.getElementById('onOffBtn');
    return { text: button.textContent, className: button.className };
}

describe('popup', () => {
    describe('language', () => {
        it('uses the language of the config file when no language was chosen', async () => {
            const { document } = await openPopup({ config: TEST_CONFIG });

            assert.deepEqual(labelsOf(document), ENGLISH_LABELS);
            assert.equal(document.getElementById('languageSelect').value, 'AUTO');
        });

        it('uses German when the config file cannot be read', async () => {
            const { document } = await openPopup({ config: null });

            assert.deepEqual(labelsOf(document), GERMAN_LABELS);
            assert.equal(document.getElementById('languageSelect').value, 'AUTO');
        });

        it('uses German when the config file names a language without translations', async () => {
            const { document } = await openPopup({ config: { ...TEST_CONFIG, LANGUAGE: 'FR' } });

            assert.deepEqual(labelsOf(document), GERMAN_LABELS);
        });

        it('uses the language chosen in the popup instead of the config file', async () => {
            const { document } = await openPopup({ config: GERMAN_CONFIG, storage: { selectedLang: 'EN' } });

            assert.deepEqual(labelsOf(document), ENGLISH_LABELS);
            assert.equal(document.getElementById('languageSelect').value, 'EN');
        });

        // "constructor" is a name that every object inherits, so it must not count as a translated language.
        for (const storedLanguage of ['FR', 'constructor']) {
            it(`uses the language of the config file and fills the form when the stored language "${storedLanguage}" has no translations`, async () => {
                const { document } = await openPopup({ config: TEST_CONFIG, storage: { selectedLang: storedLanguage } });

                assert.deepEqual(labelsOf(document), ENGLISH_LABELS);
                assert.equal(document.getElementById('languageSelect').value, 'AUTO');
                assert.deepEqual(onOffButtonOf(document), { text: 'ON', className: 'btn-on' });
                assert.equal(document.getElementById('wartezeitMin').value, '3');
            });
        }

        it('stores a newly chosen language and translates the popup at once', async () => {
            const { browser, document } = await openPopup({ config: TEST_CONFIG });

            selectLanguage(document, 'DE');
            await settle();

            assert.equal(browser.storedValues().selectedLang, 'DE');
            assert.deepEqual(labelsOf(document), GERMAN_LABELS);
        });

        it('returns to the language of the config file when AUTO is chosen', async () => {
            const { browser, document } = await openPopup({ config: TEST_CONFIG, storage: { selectedLang: 'DE' } });

            selectLanguage(document, 'AUTO');
            await settle();

            assert.equal(browser.storedValues().selectedLang, 'AUTO');
            assert.deepEqual(labelsOf(document), ENGLISH_LABELS);
        });

        it('leaves elements without a translation as they are', async () => {
            const popup = loadPopup();
            const element = new FakeElement('span', { 'data-i18n': 'missingKey' });
            element.innerHTML = 'Unchanged';
            popup.document.append(element);

            await popup.open();

            assert.equal(element.innerHTML, 'Unchanged');
        });
    });

    describe('on/off button', () => {
        it('shows ON while the switch was never stored', async () => {
            const { document } = await openPopup();

            assert.deepEqual(onOffButtonOf(document), { text: 'ON', className: 'btn-on' });
        });

        it('shows OFF while the redirect is switched off', async () => {
            const { document } = await openPopup({ storage: { isActive: false } });

            assert.deepEqual(onOffButtonOf(document), { text: 'OFF', className: 'btn-off' });
        });

        it('shows AN and AUS in German', async () => {
            const { document } = await openPopup({ config: GERMAN_CONFIG });

            assert.deepEqual(onOffButtonOf(document), { text: 'AN', className: 'btn-on' });
            document.getElementById('onOffBtn').click();
            assert.deepEqual(onOffButtonOf(document), { text: 'AUS', className: 'btn-off' });
        });

        it('switches the redirect off and on again', async () => {
            const { browser, document } = await openPopup({ storage: { isActive: true } });
            const button = document.getElementById('onOffBtn');

            button.click();
            await settle();
            assert.equal(browser.storedValues().isActive, false);
            assert.deepEqual(onOffButtonOf(document), { text: 'OFF', className: 'btn-off' });

            button.click();
            await settle();
            assert.equal(browser.storedValues().isActive, true);
            assert.deepEqual(onOffButtonOf(document), { text: 'ON', className: 'btn-on' });
        });

        it('shows a loading text after a language change until the state is read again', async () => {
            const { document } = await openPopup({ storage: { isActive: false } });

            selectLanguage(document, 'DE');
            assert.equal(onOffButtonOf(document).text, 'LADE...');
            await settle();
            assert.deepEqual(onOffButtonOf(document), { text: 'AUS', className: 'btn-off' });

            selectLanguage(document, 'EN');
            assert.equal(onOffButtonOf(document).text, 'LOADING...');
            await settle();
            assert.deepEqual(onOffButtonOf(document), { text: 'OFF', className: 'btn-off' });
        });

        it('shows ON after a language change while the switch was never stored', async () => {
            const { document } = await openPopup();

            selectLanguage(document, 'DE');
            await settle();

            assert.deepEqual(onOffButtonOf(document), { text: 'AN', className: 'btn-on' });
        });
    });

    describe('saving', () => {
        it('confirms in German when the popup is German', async () => {
            const { document } = await openPopup({ config: GERMAN_CONFIG });

            document.getElementById('saveBtn').click();
            await settle();

            assert.equal(document.getElementById('status').textContent, 'Gespeichert!');
        });

        it('explains an invalid wait time in German when the popup is German', async () => {
            const { document } = await openPopup({ config: GERMAN_CONFIG, storage: STORED_SETTINGS });

            document.getElementById('wartezeitMin').value = '0';
            document.getElementById('saveBtn').click();
            await settle();

            assert.equal(document.getElementById('status').textContent, GERMAN_INVALID_WAIT_TIME);
        });

        it('explains an invalid stored wait time in German when the popup is German', async () => {
            const { document } = await openPopup({ config: GERMAN_CONFIG, storage: { ...STORED_SETTINGS, customTimeMin: 0 } });

            assert.equal(document.getElementById('status').textContent, GERMAN_INVALID_WAIT_TIME);
        });

        it('explains an invalid URL in German when the popup is German', async () => {
            const { document } = await openPopup({ config: GERMAN_CONFIG, storage: STORED_SETTINGS });

            document.getElementById('zielUrl').value = '';
            document.getElementById('saveBtn').click();
            await settle();

            assert.equal(document.getElementById('status').textContent, GERMAN_INVALID_URL);
        });

        it('explains an invalid stored URL in German when the popup is German', async () => {
            const { document } = await openPopup({ config: GERMAN_CONFIG, storage: { ...STORED_SETTINGS, customUrl: '' } });

            assert.equal(document.getElementById('status').textContent, GERMAN_INVALID_URL);
        });

        // Until then the form is empty with the custom settings switched off, and saving it would overwrite them.
        it('stores nothing when saving before the popup has read its settings', async () => {
            const { browser, document } = loadPopup({ config: TEST_CONFIG, storage: STORED_SETTINGS });

            document.getElementById('saveBtn').click();
            await settle();

            assert.deepEqual(browser.storedValues(), STORED_SETTINGS);
            assert.equal(document.getElementById('status').textContent, '');
        });
    });

    describeSettingsForm(loadPopup, { savedMessage: 'Saved!', invalidWaitTimeMessage: ENGLISH_INVALID_WAIT_TIME, invalidUrlMessage: ENGLISH_INVALID_URL });
});
