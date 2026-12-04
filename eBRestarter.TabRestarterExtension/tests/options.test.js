'use strict';

const { describe } = require('node:test');
const { loadOptionsPage } = require('./support/extension-sandbox');
const { describeSettingsForm } = require('./support/settings-form-behavior');

describe('options page', () => {
    describeSettingsForm(loadOptionsPage, { savedMessage: 'Gespeichert!' });
});
