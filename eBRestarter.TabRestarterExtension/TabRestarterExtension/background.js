chrome.runtime.onInstalled.addListener(() => {
    storeDefaultSwitch();
    chrome.alarms.create("master_heartbeat", { periodInMinutes: 1 });
    checkAndCleanTabs();
});

// onInstalled kommt auch bei Updates der Erweiterung und des Browsers: Nur einschalten, wenn noch
// nichts gespeichert ist, sonst wäre ein "AUS" des Nutzers nach jedem Update wieder "AN"
async function storeDefaultSwitch() {
    const result = await chrome.storage.local.get(['isActive']);
    if (result.isActive === undefined) {
        chrome.storage.local.set({ isActive: true });
    }
}

chrome.runtime.onStartup.addListener(() => {
    chrome.alarms.create("master_heartbeat", { periodInMinutes: 1 });
    checkAndCleanTabs();
});

function updateIcon(isActive) {
    const path = isActive
        ? { "16": "Icons/eBRestarter_Redirect_On_small.png", "32": "Icons/eBRestarter_Redirect_On_small.png" }
        : { "16": "Icons/eBRestarter_Redirect_Off_small.png", "32": "Icons/eBRestarter_Redirect_Off_small.png" };
    chrome.action.setIcon({ path: path });
}

// Nach einem Neustart des Browsers und wenn er die Erweiterung neu lädt, zeigt er wieder das Symbol aus
// dem Manifest (AN). Deshalb setzt jeder Start dieses Skripts das Symbol passend zum gespeicherten Schalter.
async function showStoredSwitch() {
    const result = await chrome.storage.local.get(['isActive']);
    updateIcon(result.isActive !== false);
}

showStoredSwitch();

chrome.storage.onChanged.addListener((changes, namespace) => {
    if (namespace === 'local' && changes.isActive !== undefined) {
        updateIcon(changes.isActive.newValue);
        if (changes.isActive.newValue) {
            chrome.alarms.create("master_heartbeat", { periodInMinutes: 1 });
            checkAndCleanTabs();
        } else {
            chrome.alarms.clearAll(); // Wenn aus, alle Wecker löschen
        }
    }
});

// Längste Wartezeit: 2^31 - 1 Millisekunden (rund 24,8 Tage), dieselbe Grenze wie im Popup und in der App
const MAX_WAIT_MINUTES = 35791;

// Dieselbe Regel wie im Popup: nur ganze Minuten von 1 bis MAX_WAIT_MINUTES, sonst null
function parseWaitTime(value) {
    const minutes = Number(value);
    return Number.isInteger(minutes) && minutes >= 1 && minutes <= MAX_WAIT_MINUTES ? minutes : null;
}

async function getActiveSettings() {
    const uiData = await chrome.storage.local.get(['useCustom', 'customUrl', 'customTimeMin']);
    // Eigene Werte nur mit gültiger Wartezeit nutzen. Ältere Popups speicherten auch leere, 0, negative und
    // zu große Werte; das Popup zeigt eine solche Wartezeit als ungültig an.
    const customMinutes = parseWaitTime(uiData.customTimeMin);
    if (uiData.useCustom && uiData.customUrl && customMinutes !== null) {
        return {
            ZIEL_URL: uiData.customUrl,
            WARTEZEIT_MS: customMinutes * 60000
        };
    }
    try {
        const response = await fetch(chrome.runtime.getURL('tab_restarter_config.json'));
        const config = await response.json();
        if (!config.ZIEL_URL.startsWith('http://') && !config.ZIEL_URL.startsWith('https://')) {
            config.ZIEL_URL = 'https://' + config.ZIEL_URL;
        }
        return config;
    } catch (error) { return null; }
}

// =========================================================================
// KUGELSICHERER KIOSK-MODUS & TAB-KILLER
// =========================================================================
// Schloss der laufenden Umleitung (null = frei). Jede Umleitung bekommt ein eigenes Schloss-Objekt,
// damit nur sie selbst es wieder öffnen kann.
let enforcementLock = null;

async function forceSingleTabRedirect(newUrl) {
    if (enforcementLock) return;
    const lock = {};
    enforcementLock = lock;

    // Failsafe: Schloss auf jeden Fall nach 5 Sekunden öffnen, falls Chrome einfriert
    lock.failsafe = setTimeout(() => releaseLock(lock), 5000);

    console.log(`Erzwinge Redirect auf: ${newUrl}. Schließe alle alten Tabs.`);

    // Die Tab-Aufrufe ohne Callback liefern ein Promise: Ein Fehler kommt als Ausnahme an statt als
    // runtime.lastError, den niemand liest.
    try {
        // 1. Zuerst ALLE aktuell offenen Tabs aufschreiben
        const oldTabs = await chrome.tabs.query({});
        const oldTabIds = oldTabs.map(tab => tab.id);

        // 2. Den neuen Tab öffnen
        const newTab = await chrome.tabs.create({ url: newUrl });

        // Timer für den frisch geschlüpften Tab direkt scharfschalten
        resetTabTimer(newTab.id);

        // 3. Wenn es alte Tabs gab, diese gnadenlos löschen
        if (oldTabIds.length > 0) {
            await closeTabs(oldTabIds);

            // 4. Doppelter Check nach 1 Sekunde! (Falls alte Tabs hängen geblieben sind)
            setTimeout(async () => {
                try {
                    const checkTabs = await chrome.tabs.query({});
                    const strayTabs = checkTabs.filter(t => t.id !== newTab.id).map(t => t.id);
                    if (strayTabs.length > 0) {
                        console.log("Stray Tabs gefunden! Trete nochmal nach...");
                        closeTabs(strayTabs);
                    }
                } catch (e) {
                    console.error(e);
                } finally {
                    releaseLock(lock); // Reguläres Entsperren
                }
            }, 1000);
        } else {
            releaseLock(lock);
        }
    } catch (e) {
        console.error(e);
        releaseLock(lock);
    }
}

// Stoppt den Failsafe und öffnet das Schloss. Wird ein alter Lauf erst nach seinem Failsafe fertig,
// gehört das Schloss womöglich schon einer neueren Umleitung und bleibt zu.
function releaseLock(lock) {
    clearTimeout(lock.failsafe);
    if (enforcementLock === lock) {
        enforcementLock = null;
    }
}

// Schließt Tabs und ignoriert Fehler, z. B. wenn ein Tab schon zu ist. runtime.lastError gibt es nur
// im Callback; bleibt er dort ungelesen, meldet Chrome "Unchecked runtime.lastError".
function closeTabs(tabIds) {
    return new Promise(resolve => chrome.tabs.remove(tabIds, () => {
        if (chrome.runtime.lastError) {
            console.debug("Ignoriere Fehler beim Schließen von Tabs:", chrome.runtime.lastError.message);
        }
        resolve();
    }));
}

// Sucht nach unerlaubten Zweit-Tabs (z.B. beim Start oder durch Popups)
async function checkAndCleanTabs() {
    if (enforcementLock) return;
    const result = await chrome.storage.local.get(['isActive']);
    if (result.isActive === false) return;

    let tabs;
    try {
        tabs = await chrome.tabs.query({});
    } catch (e) {
        console.error(e);
        return;
    }

    if (tabs.length > 1) {
        const config = await getActiveSettings();
        if (config) {
            console.log("Sanity-Check: Mehr als 1 Tab offen! Bereinige...");
            forceSingleTabRedirect(config.ZIEL_URL);
        }
    } else if (tabs.length === 1) {
        // Wenn alles sauber ist (1 Tab), sicherstellen dass sein Wecker läuft!
        startTabTimerIfNotRunning(tabs[0].id);
    }
}

chrome.tabs.onCreated.addListener((tab) => {
    checkAndCleanTabs();
});

// =========================================================================
// UNZERSTÖRBARER SYSTEM-WECKER (Chrome Alarms)
// =========================================================================

async function resetTabTimer(tabId) {
    const config = await getActiveSettings();
    if (!config) return;
    // Chrome Alarms brauchen mindestens 1 Minute als Wert.
    const minutes = Math.max(1, config.WARTEZEIT_MS / 60000);
    chrome.alarms.create(`timeout_${tabId}`, { delayInMinutes: minutes });
    console.log(`Wecker für Tab ${tabId} auf ${minutes} Minuten gesetzt.`);
}

async function startTabTimerIfNotRunning(tabId) {
    const alarm = await chrome.alarms.get(`timeout_${tabId}`);
    if (!alarm) {
        resetTabTimer(tabId);
    }
}

chrome.tabs.onUpdated.addListener((tabId, changeInfo, tab) => {
    // Wenn die Seite die URL wechselt (erfolgreiche Weiterleitung etc.),
    // setzen wir den Wecker frisch auf volle z.B. 5 Minuten zurück!
    if (changeInfo.url) {
        resetTabTimer(tabId);
    }
});

chrome.tabs.onRemoved.addListener((tabId) => {
    chrome.alarms.clear(`timeout_${tabId}`);
});

// Wenn der Systemwecker klingelt (Zeit abgelaufen)
chrome.alarms.onAlarm.addListener(async (alarm) => {
    const result = await chrome.storage.local.get(['isActive']);
    if (result.isActive === false) return;

    // 1. Der minütliche Herzschlag-Check
    if (alarm.name === "master_heartbeat") {
        checkAndCleanTabs();
        return;
    }

    // 2. Das Zeitlimit des Tabs ist abgelaufen (Loop oder Stillstand)
    if (alarm.name.startsWith('timeout_')) {
        console.log(`Zeit abgelaufen (${alarm.name})! Tab wird zwangserneuert.`);
        const config = await getActiveSettings();
        if (config) {
            forceSingleTabRedirect(config.ZIEL_URL);
        }
    }
});

// Abgebrochene Navigationen sind keine Ladefehler: Der Nutzer stoppt, ein Download startet, eine neue
// Navigation ersetzt die alte oder Firefox wechselt von http auf https. Chrome meldet net::ERR_ABORTED,
// Firefox NS_BINDING_ABORTED (0x804B0002) als Zahl.
const ABORTED_NAVIGATION_ERRORS = ["net::ERR_ABORTED", "Error code 2152398850"];

// Echte Fehler sofort abfangen (DNS-Ausfall etc.)
chrome.webNavigation.onErrorOccurred.addListener(async (details) => {
    if (details.frameId === 0 && !ABORTED_NAVIGATION_ERRORS.includes(details.error)) {
        const result = await chrome.storage.local.get(['isActive']);
        if (result.isActive !== false) {
            const config = await getActiveSettings();
            if (config) {
                console.log("Navigation Error erkannt! Bereinige sofort.");
                forceSingleTabRedirect(config.ZIEL_URL);
            }
        }
    }
});