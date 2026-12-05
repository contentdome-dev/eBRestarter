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

// eBRestarter beendet den Browser hart, dann löscht onRemoved die Wecker der alten Tabs nicht mehr, und Chrome
// stellt Wecker beim nächsten Start womöglich wieder her. Ein alter Wecker "timeout_<id>" ersetzte sonst mitten
// in der neuen Sitzung den laufenden Tab. Deshalb zuerst alle Wecker löschen, auch die Wiederholung nach einem
// Ladefehler, und dann neu beginnen.
chrome.runtime.onStartup.addListener(async () => {
    await chrome.alarms.clearAll();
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

// Wartezeit, wenn die Config-Datei keine gültige nennt: dieselbe Vorgabe wie im Popup und in der App
const DEFAULT_WAIT_MINUTES = 3;

// Dieselbe Regel wie im Popup: nur ganze Minuten von 1 bis MAX_WAIT_MINUTES, sonst null
function parseWaitTime(value) {
    const minutes = Number(value);
    return Number.isInteger(minutes) && minutes >= 1 && minutes <= MAX_WAIT_MINUTES ? minutes : null;
}

// WARTEZEIT_MS der Config-Datei: wie die eigene Wartezeit von 1 bis MAX_WAIT_MINUTES Minuten, sonst null. Anders
// als im Popup sind Teile einer Minute erlaubt, weil die App sie speichern kann (2,5 Minuten sind 150000).
function parseWaitTimeMs(value) {
    const milliseconds = Number(value);
    return milliseconds >= 60000 && milliseconds <= MAX_WAIT_MINUTES * 60000 ? milliseconds : null;
}

// Dieselbe Regel wie im Popup: Ohne Schema gilt https://, das Schema darf auch groß geschrieben sein. Nur
// gültige http- und https-Adressen, so geschrieben, wie auch der Browser die URL eines Tabs meldet; sonst null.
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

async function getActiveSettings() {
    const uiData = await chrome.storage.local.get(['useCustom', 'customUrl', 'customTimeMin']);
    // Eigene Werte nur mit gültiger Ziel-URL und Wartezeit nutzen. Ältere Popups speicherten auch leere URLs und
    // leere, 0, negative und zu große Wartezeiten; das Popup zeigt solche Werte als ungültig an.
    const customUrl = parseTargetUrl(uiData.customUrl);
    const customMinutes = parseWaitTime(uiData.customTimeMin);
    if (uiData.useCustom && customUrl !== null && customMinutes !== null) {
        return {
            ZIEL_URL: customUrl,
            WARTEZEIT_MS: customMinutes * 60000
        };
    }
    try {
        const response = await fetch(chrome.runtime.getURL('tab_restarter_config.json'));
        const config = await response.json();
        config.ZIEL_URL = parseTargetUrl(config.ZIEL_URL);
        if (config.ZIEL_URL === null) return null;
        // Eine fehlende oder ungültige Wartezeit ergäbe für den Wecker NaN oder 0 Minuten
        config.WARTEZEIT_MS = parseWaitTimeMs(config.WARTEZEIT_MS) ?? DEFAULT_WAIT_MINUTES * 60000;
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
    // Nach jedem Warten prüft die Umleitung, ob ihr das Schloss noch gehört. Nach dem Failsafe kann schon eine
    // neuere laufen; arbeiteten beide weiter, schlösse jede den neuen Tab der anderen, und der Browser stünde
    // ohne Tab da. Die ältere hört deshalb auf und schließt keinen Tab mehr.
    try {
        // 1. Zuerst ALLE aktuell offenen Tabs aufschreiben
        const oldTabs = await chrome.tabs.query({});
        if (enforcementLock !== lock) return;
        const oldTabIds = oldTabs.map(tab => tab.id);

        // 2. Den neuen Tab öffnen
        const newTab = await chrome.tabs.create({ url: newUrl });
        if (enforcementLock !== lock) return;

        // Timer für den frisch geschlüpften Tab direkt scharfschalten
        resetTabTimer(newTab.id);

        // 3. Wenn es alte Tabs gab, diese gnadenlos löschen
        if (oldTabIds.length > 0) {
            await closeTabs(oldTabIds);
            if (enforcementLock !== lock) return;

            // 4. Doppelter Check nach 1 Sekunde! (Falls alte Tabs hängen geblieben sind)
            setTimeout(async () => {
                try {
                    const checkTabs = await chrome.tabs.query({});
                    if (enforcementLock !== lock) return;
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
        if (!config) return;
        // Zeigt ein Tab schon die Ziel-URL, bleibt er offen, und nur die anderen Tabs schließen. Sonst ersetzte jeder
        // weitere Tab (Pop-up, Strg+T, Link mit target=_blank) den laufenden Tab, und eine Seite, die selbst einen
        // Tab öffnet, würde immer wieder neu geladen. Steht eine Wiederholung nach einem Ladefehler an, zeigt der
        // Tab womöglich nur eine Fehlerseite mit der Ziel-URL; dann wie bisher alles durch einen neuen Tab ersetzen.
        const loadFailed = await chrome.alarms.get(RETRY_ALARM);
        // Eine inzwischen gestartete Umleitung räumt selbst auf. Dieser Check schlösse sonst womöglich ihren neuen Tab.
        if (enforcementLock) return;
        const targetTab = loadFailed ? undefined : tabs.find(tab => tab.url === config.ZIEL_URL);
        if (targetTab) {
            console.log("Sanity-Check: Weitere Tabs neben der Ziel-URL! Schließe sie...");
            closeTabs(tabs.filter(tab => tab !== targetTab).map(tab => tab.id));
        } else {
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

// Wiederholung nach einem Ladefehler: ein periodischer Wecker. Sein Abstand beginnt bei 1 Minute (weniger lassen
// Chrome-Wecker nicht sicher zu) und verdoppelt sich bei jedem Versuch bis MAX_RETRY_MINUTES. So merkt sich der
// Wecker den Abstand selbst, auch wenn der Browser den Service Worker zwischendurch beendet.
const RETRY_ALARM = "retry_after_error";
const MAX_RETRY_MINUTES = 5;

async function resetTabTimer(tabId) {
    const config = await getActiveSettings();
    if (!config) return;
    // Schließt der Tab, während die Einstellungen laden, hat onRemoved seinen Wecker schon gelöscht. Ein Wecker,
    // der erst danach entsteht, bliebe ohne Tab übrig.
    if (!(await isTabOpen(tabId))) return;
    // Die Wartezeit ist geprüft und dauert mindestens 1 Minute, wie Chrome-Wecker es brauchen
    const minutes = config.WARTEZEIT_MS / 60000;
    chrome.alarms.create(`timeout_${tabId}`, { delayInMinutes: minutes });
    console.log(`Wecker für Tab ${tabId} auf ${minutes} Minuten gesetzt.`);
}

// tabs.get scheitert für einen Tab, der nicht mehr offen ist
async function isTabOpen(tabId) {
    try {
        await chrome.tabs.get(tabId);
    } catch (error) {
        return false;
    }
    return true;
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

    // 2. Neuer Versuch nach einem Ladefehler. Bis eine Seite lädt, wartet jeder weitere doppelt so lange.
    if (alarm.name === RETRY_ALARM) {
        const minutes = Math.min(alarm.periodInMinutes * 2, MAX_RETRY_MINUTES);
        chrome.alarms.create(RETRY_ALARM, { delayInMinutes: minutes, periodInMinutes: minutes });
        const config = await getActiveSettings();
        if (config) {
            console.log("Neuer Versuch nach einem Ladefehler.");
            forceSingleTabRedirect(config.ZIEL_URL);
        }
        return;
    }

    // 3. Das Zeitlimit des Tabs ist abgelaufen (Loop oder Stillstand)
    if (alarm.name.startsWith('timeout_')) {
        // Ein Wecker kann seinen Tab überleben, z. B. wenn eBRestarter den Browser hart beendet. Er darf dann nicht
        // den laufenden Tab ersetzen.
        if (!(await isTabOpen(Number(alarm.name.slice('timeout_'.length))))) return;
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

// Echte Fehler abfangen (DNS-Ausfall etc.)
chrome.webNavigation.onErrorOccurred.addListener(async (details) => {
    if (details.frameId !== 0 || ABORTED_NAVIGATION_ERRORS.includes(details.error)) return;
    const result = await chrome.storage.local.get(['isActive']);
    if (result.isActive === false) return;
    const config = await getActiveSettings();
    if (!config) return;

    // Jeder Ladefehler stellt die Wiederholung, die bis zum nächsten Laden einer Seite mit wachsendem Abstand neu
    // öffnet. Sie geht auch nicht verloren, wenn gerade eine Umleitung läuft. Steht sie schon an, bleibt es dabei:
    // Ein sofortiger Versuch scheiterte vermutlich ebenso.
    if (await chrome.alarms.get(RETRY_ALARM)) return;
    chrome.alarms.create(RETRY_ALARM, { delayInMinutes: 1, periodInMinutes: 1 });

    // Konnte schon die Ziel-URL nicht laden (z. B. ohne Internet), hilft sofortiges Neuöffnen nicht; es schlösse und
    // öffnete den Tab bei jedem Fehler aufs Neue. Eine andere Seite ersetzt die Erweiterung dagegen sofort.
    if (details.url !== config.ZIEL_URL) {
        console.log("Navigation Error erkannt! Bereinige sofort.");
        forceSingleTabRedirect(config.ZIEL_URL);
    }
});

// Eine Seite hat fertig geladen: Die Verbindung steht wieder, die Wiederholung nach einem Ladefehler endet. Nur der
// Rahmen eines Tabs zählt und nur eine http(s)-Seite; ein leerer neuer Tab (about:blank) beweist nichts.
chrome.webNavigation.onCompleted.addListener((details) => {
    if (details.frameId === 0 && details.url.startsWith('http')) {
        chrome.alarms.clear(RETRY_ALARM);
    }
});