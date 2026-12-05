// Längste Wartezeit: 2^31 - 1 Millisekunden (rund 24,8 Tage), so viel fasst auch WARTEZEIT_MS der App
const MAX_WAIT_MINUTES = 35791;

// --- DICTIONARY ---
const dict = {
    "DE": {
        title: "Tab Restarter",
        langLabel: "Sprache:",
        langAuto: "Auto (Config)",
        statusLabel: "Tab Restarter Status:",
        btnOn: "AN",
        btnOff: "AUS",
        loading: "LADE...",
        checkboxLabel: "Manuelle Werte nutzen<br><small>(Ignoriert die eBRestarter Tab Restarter config.json)</small>",
        urlLabel: "Ziel-URL:",
        timeLabel: "Wartezeit (Minuten):",
        saveBtn: "Einstellungen Speichern",
        savedMsg: "Gespeichert!",
        invalidUrlMsg: "Ziel-URL: gültige http(s)-Adresse",
        invalidTimeMsg: `Wartezeit: 1 bis ${MAX_WAIT_MINUTES} ganze Minuten`
    },
    "EN": {
        title: "Tab Restarter",
        langLabel: "Language:",
        langAuto: "Auto (Config)",
        statusLabel: "Tab Restarter Status:",
        btnOn: "ON",
        btnOff: "OFF",
        loading: "LOADING...",
        checkboxLabel: "Use manual settings<br><small>(Ignores eBRestarter Tab Restarter config.json)</small>",
        urlLabel: "Target URL:",
        timeLabel: "Wait time (minutes):",
        saveBtn: "Save Settings",
        savedMsg: "Saved!",
        invalidUrlMsg: "Target URL: valid http(s) address",
        invalidTimeMsg: `Wait time: 1 to ${MAX_WAIT_MINUTES} whole minutes`
    }
};

let configLang = "DE";  // Die Sprache, die in der config.json steht
let currentLang = configLang; // Aktuelle Anzeigesprache

// Nur Sprachen mit Übersetzung zählen; hasOwn, damit geerbte Namen wie "constructor" nicht als Sprache gelten
function isKnownLanguage(lang) {
    return Object.hasOwn(dict, lang);
}

// Funktion zum Anwenden der Sprache auf das HTML
function applyLanguage() {
    const elements = document.querySelectorAll('[data-i18n]');
    elements.forEach(el => {
        const key = el.dataset.i18n;
        if (dict[currentLang][key]) {
            el.innerHTML = dict[currentLang][key];
        }
    });
}

document.addEventListener('DOMContentLoaded', async () => {
    // 1. ZUERST DIE SPRACHE AUS DER CONFIG LADEN (als Fallback für AUTO)
    try {
        const response = await fetch(chrome.runtime.getURL('tab_restarter_config.json'));
        const config = await response.json();
        if (isKnownLanguage(config.LANGUAGE)) {
            configLang = config.LANGUAGE;
        }
    } catch (error) {
        console.log("Konnte config.json für die Sprache nicht laden.");
    }

    // 2. GESPEICHERTE EINSTELLUNGEN LADEN
    const data = await chrome.storage.local.get(['selectedLang', 'isActive', 'useCustom', 'customUrl', 'customTimeMin']);

    // Sprache einstellen (Wenn nichts oder eine unbekannte Sprache gespeichert ist, nimm "AUTO")
    const userLangChoice = isKnownLanguage(data.selectedLang) ? data.selectedLang : "AUTO";
    document.getElementById('languageSelect').value = userLangChoice;

    if (userLangChoice === "AUTO") {
        currentLang = configLang; // Nimm die C# Sprache
    } else {
        currentLang = userLangChoice; // Nimm die vom User erzwungene Sprache
    }

    // Sprache aufs Menü anwenden
    applyLanguage();

    // 3. SCHALTER UND FORMULAR INITIALISIEREN
    let isActive = data.isActive !== false;
    updateToggleButton(isActive);

    document.getElementById('onOffBtn').addEventListener('click', () => {
        isActive = !isActive;
        chrome.storage.local.set({ isActive: isActive });
        updateToggleButton(isActive);
    });

    document.getElementById('useCustom').checked = data.useCustom || false;
    document.getElementById('zielUrl').value = data.customUrl || "";
    showStoredWaitTime(data.useCustom, data.customTimeMin);
    // Wie bei der Wartezeit: Mit einer ungültigen Ziel-URL nutzt der Hintergrund stillschweigend die Config-Datei.
    // Ältere Versionen speicherten auch eine leere URL.
    if (data.useCustom && parseTargetUrl(data.customUrl) === null) {
        showStatus(dict[currentLang].invalidUrlMsg, true);
    }
    toggleFields();

    // Speichern erst jetzt: Vorher zeigt das Formular noch nicht die gespeicherten Werte, und ein Klick überschriebe
    // sie mit dem leeren Formular.
    document.getElementById('saveBtn').addEventListener('click', saveSettings);
});

// Zeigt eine gültige gespeicherte Wartezeit, sonst 3 Minuten. Ältere Versionen speicherten auch leere, 0,
// negative und zu große Werte. Mit einer solchen Wartezeit nutzt der Hintergrund die eigenen Werte nicht;
// sind sie eingeschaltet, bleibt die Wartezeit deshalb stehen und die Meldung erklärt, was gültig ist.
function showStoredWaitTime(useCustom, storedMinutes) {
    const field = document.getElementById('wartezeitMin');
    if (parseWaitTime(storedMinutes) !== null) {
        field.value = storedMinutes;
    } else if (useCustom && storedMinutes !== undefined) {
        field.value = storedMinutes ?? "";
        showStatus(dict[currentLang].invalidTimeMsg, true);
    } else {
        field.value = 3;
    }
}

// EVENT-LISTENER: Wenn der Nutzer im Dropdown die Sprache ändert
document.getElementById('languageSelect').addEventListener('change', (e) => {
    const chosen = e.target.value;
    chrome.storage.local.set({ selectedLang: chosen }); // Wahl speichern

    if (chosen === "AUTO") {
        currentLang = configLang;
    } else {
        currentLang = chosen;
    }

    // Sofort alles neu übersetzen
    applyLanguage();

    // Auch den Text im ON/OFF Schalter aktualisieren
    chrome.storage.local.get(['isActive'], (res) => {
        updateToggleButton(res.isActive !== false);
    });
});

// Update-Funktion für den Button
function updateToggleButton(isActive) {
    const btn = document.getElementById('onOffBtn');
    if (isActive) {
        btn.textContent = dict[currentLang].btnOn;
        btn.className = "btn-on";
    } else {
        btn.textContent = dict[currentLang].btnOff;
        btn.className = "btn-off";
    }
}

// Felder aktivieren/deaktivieren
document.getElementById('useCustom').addEventListener('change', toggleFields);
function toggleFields() {
    const isChecked = document.getElementById('useCustom').checked;
    const area = document.getElementById('settingsArea');
    area.style.opacity = isChecked ? "1" : "0.5";
    area.style.pointerEvents = isChecked ? "auto" : "none";
}

// Wartezeit aus dem Feld oder dem Speicher: nur ganze Minuten von 1 bis MAX_WAIT_MINUTES, sonst null
// (ein leeres Feld ergibt 0). Der Hintergrund nutzt dieselbe Regel.
function parseWaitTime(value) {
    const minutes = Number(value);
    return Number.isInteger(minutes) && minutes >= 1 && minutes <= MAX_WAIT_MINUTES ? minutes : null;
}

// Ziel-URL aus dem Feld oder dem Speicher: Ohne Schema gilt https://, das Schema darf auch groß geschrieben sein.
// Nur gültige http- und https-Adressen, so geschrieben, wie auch der Browser die URL eines Tabs meldet; sonst null.
// Der Hintergrund nutzt dieselbe Regel.
function parseTargetUrl(value) {
    if (typeof value !== 'string') return null;
    const text = value.trim();
    const withScheme = /^[a-z][a-z\d+.-]*:\/\//i.test(text) ? text : 'https://' + text;
    try {
        const url = new URL(withScheme);
        return url.protocol === 'http:' || url.protocol === 'https:' ? url.href : null;
    } catch (error) {
        return null;
    }
}

let statusTimer; // Blendet die Erfolgsmeldung wieder aus

// Erfolg verschwindet nach 2 Sekunden, ein Fehler bleibt bis zum nächsten Speichern stehen.
// Der Timer einer älteren Meldung darf eine neuere nicht löschen.
function showStatus(text, isError) {
    const status = document.getElementById('status');
    clearTimeout(statusTimer);
    status.textContent = text;
    status.className = isError ? "error" : "";
    if (!isError) {
        statusTimer = setTimeout(() => status.textContent = "", 2000);
    }
}

// Speichern
function saveSettings() {
    const useCustom = document.getElementById('useCustom').checked;

    // Ohne manuelle Werte nur den Schalter speichern: Die eigenen Werte bleiben gespeichert, wie sie sind, und eine
    // alte ungültige Wartezeit verhindert das Ausschalten nicht.
    if (!useCustom) {
        storeSettings({ useCustom });
        return;
    }

    // Ungültige Werte nicht speichern: Der Hintergrund würde die eigenen Werte sonst stillschweigend ignorieren
    const urlField = document.getElementById('zielUrl');
    const customUrl = parseTargetUrl(urlField.value);
    if (customUrl === null) {
        showStatus(dict[currentLang].invalidUrlMsg, true);
        return;
    }
    const customTimeMin = parseWaitTime(document.getElementById('wartezeitMin').value);
    if (customTimeMin === null) {
        showStatus(dict[currentLang].invalidTimeMsg, true);
        return;
    }

    urlField.value = customUrl;
    storeSettings({ useCustom, customUrl, customTimeMin });
}

function storeSettings(settings) {
    chrome.storage.local.set(settings, () => {
        showStatus(dict[currentLang].savedMsg, false);
    });
}