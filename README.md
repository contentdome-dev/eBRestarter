# eBRestarter
**Ein inoffizielles Tool, das den Browser für die eBesucher Surfbar regelmäßig neu startet und bereinigt.**

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/uebersicht-dunkel.png">
  <img src="assets/uebersicht-hell.png" alt="eBRestarter: Übersicht mit laufendem Restarter Agent, Punkte-Statistik, IP-Informationen und Netzwerkverkehr">
</picture>

*Alle Screenshots zeigen Beispieldaten.*

## Über eBRestarter
Bei der kontinuierlichen Nutzung der eBesucher Surfbar kann es gelegentlich zu Abstürzen, Aufhängern oder Leistungseinbußen durch einen vollen Browser-Cache kommen.

eBRestarter startet den Browser mit Ihrer Surfbar, beendet ihn nach einer einstellbaren Laufzeit und startet ihn nach einer kurzen Pause neu. Auf Wunsch löscht die App dabei nach Zeitplan Cache und Cookies. Das soll Abstürzen vorbeugen und die Surfbar stabil halten.

## Wichtige Hinweise

* **Inoffiziell:** eBRestarter ist ein unabhängiges Projekt. Die TurboAd GmbH, die eBesucher betreibt, hat die App weder geprüft noch freigegeben.
* **Regeln von eBesucher:** Für die Surfbar gelten die [AGB von eBesucher](https://www.ebesucher.de/agb) in ihrer aktuellen Fassung. Nach der Fassung vom 15. September 2020 darf die Surfbar zum Beispiel nur auf einem Rechner mit angeschlossenem Monitor geöffnet werden, muss die ganze Zeit sichtbar bleiben und darf nicht auf virtuellen Servern genutzt werden. Verboten sind auch Bots und andere technische Mittel, die künstliche Zugriffe erzeugen. Das gilt auch für Programme und Erweiterungen, die verhindern, dass Seiten oder Teile davon angezeigt werden.
* **Risiko für Ihr Konto:** eBesucher hat bisher nicht bestätigt, dass eBRestarter und der [Tab Restarter](#tab-restarter-browser-erweiterung) erlaubt sind. Bei Verstößen gegen die AGB kann eBesucher Punkte abziehen, Ihr Konto sperren und es bei wiederholten Verstößen löschen. Außerdem kann eBesucher Ihr Guthaben einfrieren oder bereits ausgezahltes Guthaben zurückfordern und behält sich Schadensersatzansprüche vor. Fragen Sie deshalb vor der Nutzung bei eBesucher nach.
* **Änderungen an Windows:** Der geplante PC-Neustart, die automatische Anmeldung, geänderte Vorgaben zur kennwortlosen Anmeldung (Windows Hello) und die Richtlinie für den Startup-Boost von Edge wirken sich auf den ganzen PC aus. Lesen Sie vorher die Hinweise unter [Einstellungen](#einstellungen) und [Windows-Funktionen](#windows-funktionen).

## Systemanforderungen

**Software:**
* **Betriebssystem:** Windows 11 (Home/Pro, **nur 64-Bit**)
  * *Getestet auf: Windows 11 (Version 25H2)*
* **Browser:** Brave, Chrome, Edge, Firefox oder Vivaldi mit dem eBesucher-Add-on. Beides können Sie über eBRestarter einrichten.
* **Weitere Software:** Die App enthält .NET. Das Microsoft Visual C++ Redistributable installiert das Setup bei Bedarf mit.

**Hardware:**
* **Prozessor (CPU):** Intel- oder AMD-CPU mit 64-Bit-Architektur
  *(Erfolgreich getestet u. a. auf Intel N150)*
* **Arbeitsspeicher (RAM):** Mindestens 4 GB, so viel verlangt auch Windows 11.
* **Festplattenspeicher:** Mindestens 1 GB freier Speicherplatz. Die App belegt etwa 350 MB. Dazu kommen die Browser-Profile.

> **Hinweis:** Es werden ausschließlich Windows-Betriebssysteme unterstützt.

## Erste Schritte

1. **Voraussetzungen prüfen:** Lesen Sie die [wichtigen Hinweise](#wichtige-hinweise) und prüfen Sie die [Systemanforderungen](#systemanforderungen).
2. **Installieren und starten:** Sobald eine fertige Version veröffentlicht ist, finden Sie den Installer unter [Releases](../../releases). Laden Sie ihn herunter und führen Sie ihn aus. Windows fragt dabei nach Administratorrechten. Starten Sie danach eBRestarter. Der erste Start kann etwas länger dauern.
3. **Konto und Browser einrichten:** Hinterlegen Sie unter „Einstellungen“ Ihren eBesucher-Nutzernamen und wählen Sie einen Browser aus. Fehlt er, laden Sie ihn dort herunter.
4. **Add-on installieren:** Installieren Sie das eBesucher-Add-on über „Add-on installieren“. Es wird im eBRestarter-Profil des Browsers eingerichtet, nicht in Ihrem privaten Profil.
5. **Zeiten festlegen:** Stellen Sie Laufzeit und Pause ein. Wenn Sie möchten, wählen Sie auch ein Intervall für die Bereinigung. Anfangs ist sie ausgeschaltet.
6. **Optional:** Verbinden Sie unter „Optionen“ die eBesucher-API für die Statistik.
7. **Agent starten:** Klicken Sie in der Übersicht auf „Starten“.

---

## Funktionen im Überblick

| Bereich | Funktionen |
|---|---|
| [Restarter Agent](#restarter-agent) | Automatischer Browser-Neustart, eigenes Browser-Profil, Erkennung eines geschlossenen Browsers |
| [Statistik und Netzwerk](#statistik-und-netzwerk) | Punkte für Tag, Monat und Jahr, IP-Informationen, Netzwerkverkehr |
| [Einstellungen](#einstellungen) | eBesucher-Konto, Laufzeit und Pause, Automatisierung |
| [Browser und Add-on](#browser-und-add-on) | Browser auswählen und herunterladen, eBesucher-Add-on einrichten |
| [Bereinigung](#bereinigung) | Cache und Cookies nach Zeitplan oder per Knopfdruck löschen |
| [Windows-Funktionen](#windows-funktionen) | Autostart, geplanter PC-Neustart, automatische Anmeldung |
| [API-Zugang](#api-zugang) | Anbindung an die eBesucher-API |
| [Tab Restarter](#tab-restarter-browser-erweiterung) | Browser-Erweiterung gegen hängende Seiten und zusätzliche Tabs |
| [Infocenter und Updates](#infocenter-und-updates) | Systeminformationen, Download-Seiten, Update-Suche |
| [Darstellung und Sprache](#darstellung-und-sprache) | Helles und dunkles Design, Deutsch und Englisch |

---

## Restarter Agent
Der Restarter Agent wird in der Übersicht gestartet und gestoppt. Dort sehen Sie den Status, die verbleibende Zeit, den genutzten Browser und das Datum der nächsten Bereinigung. Jeder Durchlauf besteht aus vier Schritten:

1. Der Browser startet mit Ihrer Surfbar und läuft für die eingestellte Zeit.
2. eBRestarter beendet den Browser.
3. Ist eine Bereinigung fällig, werden Cache und Cookies gelöscht.
4. Nach einer kurzen Pause startet der Browser neu.

* **Eigenes Browser-Profil:** eBRestarter startet den Browser mit einem eigenen Profil. Ihre privaten Browserfenster, Logins und Cookies bleiben unberührt: Neustart und Bereinigung betreffen nur das eBRestarter-Profil.
* **Geschlossenen Browser erkennen:** Wird der Browser außerhalb von eBRestarter beendet, startet die App ihn auf Wunsch automatisch neu.
* **Nur einmal geöffnet:** Starten Sie eBRestarter ein zweites Mal, zum Beispiel über das Desktop-Symbol, während die App schon läuft, holt das nur das vorhandene Fenster nach vorn.

## Statistik und Netzwerk

![Punkte-Statistik für den Monat mit IP-Informationen und Netzwerkverkehr](assets/statistik.png)

* **Punkte:** Die Übersicht zeigt Ihre Punkte für heute, den aktuellen Monat und das aktuelle Jahr. Das Diagramm stellt sie nach Stunden, Tagen oder Monaten dar und wird stündlich aktualisiert. Dafür ist der [API-Zugang](#api-zugang) nötig.
* **IP-Informationen:** Öffentliche IP-Adresse, Host und Standort sind zunächst verdeckt und werden erst mit „Anzeigen“ sichtbar.
* **Netzwerkverkehr:** Empfangene und gesendete Datenmenge je Netzwerkkarte.

## Einstellungen

![Einstellungen mit Konto, Laufzeit, Automatisierung, Bereinigung und Browserliste](assets/einstellungen.png)

* **eBesucher-Konto:** Hinterlegen Sie Ihren Nutzernamen, damit eBRestarter Ihre Surfbar öffnet.
* **Laufzeit:** Der Browser läuft 1 bis 12 Stunden, die Pause vor dem Neustart dauert 20 bis 60 Sekunden.
* **Automatisierung:** Auf Wunsch startet der Agent beim Öffnen der App und erkennt einen geschlossenen Browser. Mit Microsoft Edge funktioniert die Erkennung nur ohne Startup-Boost. Über „Startup-Boost ausschalten“ deaktivieren Sie ihn entweder selbst in Edge oder automatisch über eine Windows-Richtlinie. Die Richtlinie gilt für alle Benutzer des PCs, also auch für Ihr privates Edge. Um sie zu setzen, muss eBRestarter als Administrator laufen.

## Browser und Add-on
Unterstützt werden Brave, Chrome, Edge, Firefox und Vivaldi.

![Browserliste mit genutztem Browser und laufendem Download](assets/browser-download.png)

* **Browser auswählen:** Die Liste zeigt die installierten Browser mit Version und den aktuell genutzten Browser. Solange Sie keinen Browser wählen, nutzt eBRestarter Edge.
* **Browser herunterladen:** Fehlende Browser laden Sie direkt in der App herunter. Ein laufender Download lässt sich abbrechen.
* **eBesucher-Add-on:** Ohne das Add-on startet die Surfbar nicht automatisch. Über „Add-on installieren“ sehen Sie für jeden Browser, ob das Add-on vorhanden ist, und öffnen die passende Installationsseite. Für Firefox heißt es dort „Surf & Click“. Weil eBRestarter ein eigenes Profil nutzt, installieren Sie das Add-on dort einmalig.

<img src="assets/addon-installation.png" width="420" alt="Dialog mit dem Add-on-Status für jeden Browser">

## Bereinigung
Gelöscht werden Cache und Cookies im eBRestarter-Profil des ausgewählten Browsers. Zusammen mit den Cookies löscht die App dort auch andere Daten, die Websites gespeichert haben. Danach sind Sie in diesem Profil in der Regel von allen Websites abgemeldet.

* **Nach Zeitplan:** täglich oder alle 3, 7 oder 14 Tage, anfangs ausgeschaltet. Die Bereinigung ist am geplanten Tag ab 0 Uhr fällig. Läuft der Agent, beendet er den Browser dafür auch vor Ablauf der Laufzeit. Läuft er nicht oder ist der PC aus, holt der Agent die Bereinigung bei seinem nächsten Start nach, bevor er den Browser startet. Dabei schließt er auch Browserfenster, die mit dem eBRestarter-Profil schon geöffnet sind.
* **Per Knopfdruck:** Mit „Jetzt bereinigen …“ löschen Sie Cookies, Cache oder beides sofort. Läuft der Browser noch, fragt eBRestarter, ob er vorher beendet werden soll. Dateien, die ein anderes Programm gerade benutzt, bleiben stehen; der Dialog zeigt ihre Anzahl.

<img src="assets/bereinigung.png" width="420" alt="Dialog zum Löschen von Cookies und Cache">

## Windows-Funktionen

![Optionen mit Autostart, automatischer Anmeldung, PC-Neustart, Design und Sprache](assets/optionen-allgemein.png)

* **Mit Windows starten:** eBRestarter startet, sobald Sie sich bei Windows anmelden. Haben Sie den Autostart von eBRestarter im Task-Manager ausgeschaltet, zeigt die App den Schalter als aus und weist Sie darauf hin.
* **PC-Neustart:** Auf Wunsch startet der Computer täglich oder alle 3, 7 oder 14 Tage zu einer vollen Stunde neu. Dafür muss eBRestarter zu dieser Zeit laufen. Einen verpassten Neustart plant die App neu. Nimmt Windows den Neustart nicht an, läuft eBRestarter weiter und schreibt das ins Protokoll.
* **Automatische Anmeldung:** Windows meldet Sie nach einem Neustart ohne Kennworteingabe an.

> **Wichtig:**
> * Beim geplanten PC-Neustart werden alle laufenden Programme ohne Rückfrage beendet. Nicht gespeicherte Daten können verloren gehen. Speichern Sie Ihre Arbeit deshalb rechtzeitig.
> * Bei der automatischen Anmeldung ist der PC nach dem Start nicht gesperrt. Das Kennwort wird verschlüsselt gespeichert.
> * Die automatische Anmeldung funktioniert mit einem Kennwort, nicht mit einer PIN. Zum Ein- und Ausschalten starten Sie eBRestarter als Administrator.
> * Prüfen Sie vor dem Speichern, ob im Dialog das richtige Windows-Konto steht. Haben Sie beim Start ein anderes Administratorkonto angegeben, ist dieses Konto eingetragen.
> * Erlaubt Windows nur die kennwortlose Anmeldung (Windows Hello), können Sie diese Vorgabe im Dialog ausschalten. Das gilt für den ganzen PC.
> * Die automatische Anmeldung bleibt aktiv, auch wenn Sie die App deinstallieren. Was Sie vorher tun sollten, steht unter [Deinstallation](#deinstallation).

<img src="assets/auto-anmeldung.png" width="420" alt="Dialog für die automatische Windows-Anmeldung">

## API-Zugang
Mit Ihrem eBesucher-Nutzernamen und Ihrem API-Schlüssel ruft eBRestarter Ihre Punkte für die Statistik ab. Klicken Sie auf „Aktivieren“, sendet die App die Zugangsdaten zur Prüfung an eBesucher. Gültige Zugangsdaten speichert sie, den API-Schlüssel verschlüsselt. Die Verbindung können Sie jederzeit wieder trennen.

![API-Zugang mit bestehender Verbindung](assets/api-zugang.png)

## Tab Restarter (Browser-Erweiterung)
Der Tab Restarter ist eine Begleiterweiterung für Chromium-basierte Browser (z. B. Chrome, Edge, Brave, Vivaldi).

> **Hinweis:** Der Installer enthält den Tab Restarter noch nicht. In der installierten App lässt er sich deshalb derzeit nicht einrichten.

<table>
  <tr>
    <td width="70%"><img src="assets/erweiterung-optionen.png" alt="Anleitung und Konfiguration der Browser-Erweiterung in eBRestarter"></td>
    <td width="30%"><img src="assets/erweiterung-popup.png" alt="Menü des Tab Restarters im Browser"></td>
  </tr>
  <tr>
    <td align="center"><em>Einrichtung in eBRestarter</em></td>
    <td align="center"><em>Menü im Browser</em></td>
  </tr>
</table>

* **Überwachung:** Wechselt die Seite bis zum Ablauf der Wartezeit nicht ihre Adresse, öffnet die Erweiterung Ihre Surfbar neu. Meldet der Browser einen Fehler beim Laden einer anderen Seite (z. B. bei einem Verbindungsfehler), öffnet sie Ihre Surfbar sofort neu. Konnte schon Ihre Surfbar selbst nicht laden, z. B. ohne Internet, versucht die Erweiterung es nach 1 Minute erneut und wartet danach jedes Mal doppelt so lange, höchstens 5 Minuten, bis wieder eine Seite lädt.
* **Kiosk-Modus:** Es bleibt immer nur ein Tab offen. Öffnet sich ein weiterer Tab oder ein Pop-up, schließt die Erweiterung ihn, und Ihre Surfbar läuft weiter. Zeigt kein Tab Ihre Surfbar oder konnte sie zuletzt nicht laden, schließt die Erweiterung alle Tabs und öffnet Ihre Surfbar neu.
* **Konfiguration:** Wartezeit und Menüsprache legen Sie in eBRestarter fest, die Ziel-URL ergibt sich aus Ihrem Nutzernamen. Klicken Sie nach jeder Änderung auf „Konfiguration speichern“, auch wenn Sie Ihren Nutzernamen ändern. Im Menü der Erweiterung schalten Sie den Tab Restarter ein oder aus und können eigene Werte verwenden: eine http- oder https-Adresse und eine Wartezeit von 1 bis 35791 ganzen Minuten. Ihre Wahl bleibt auch nach einem Neustart oder Update des Browsers erhalten.
* **Installation:** Die App führt Sie Schritt für Schritt durch die Installation in Chrome. In der Liste der Erweiterungen heißt der Tab Restarter „Globaler Error & Timer Redirector“.

> **Achtung:** Die Erweiterung schließt alle anderen Tabs in dem Browser-Profil, in dem sie installiert ist. Installieren Sie sie deshalb nur im eBRestarter-Profil, also in dem Browserfenster, das eBRestarter öffnet. Das Schließen von Tabs und Pop-ups kann gegen die Regeln von eBesucher verstoßen, siehe [Wichtige Hinweise](#wichtige-hinweise).

## Infocenter und Updates

![Infocenter mit Version, Update-Suche, Hardware- und Windows-Informationen](assets/infocenter.png)

* **Updates:** Auf Ihren Klick sucht eBRestarter auf GitHub nach einer neuen Version. Wenn Sie zustimmen, lädt die App das Update herunter, prüft die Signatur und startet das Setup. Windows fragt dabei nach Administratorrechten. Schließen Sie eBRestarter, wenn das Setup Sie dazu auffordert. Danach startet das Setup eBRestarter wieder: nach der Installation und auch, wenn Sie das Setup später noch abbrechen. Brechen Sie es schon bei dieser Aufforderung ab oder schlägt es fehl, bleibt eBRestarter geöffnet und meldet, dass das Update nicht installiert wurde.
* **Systeminformationen:** Hardware- und Windows-Angaben lassen sich kopieren, zum Beispiel für eine Supportanfrage.
* **Browser-Downloads:** Links zu den offiziellen Download-Seiten aller unterstützten Browser.
* **Mitwirkende und Lizenzen:** Informationen zur Entwicklung, zur Lizenz und zu den Browserlogos.

## Darstellung und Sprache
eBRestarter gibt es in einem hellen und einem dunklen Design sowie auf Deutsch und Englisch. Beides stellen Sie unter „Optionen“ ein. Eine neue Sprache gilt nach einem Neustart der App.

| Hell | Dunkel |
|---|---|
| ![Übersicht im hellen Design](assets/uebersicht-hell.png) | ![Übersicht im dunklen Design](assets/uebersicht-dunkel.png) |

---

## Datenschutz und Sicherheit

* **Kein Tracking durch den Entwickler:** eBRestarter enthält keine Werbung und sendet keine Nutzungsdaten an den Entwickler.
* **Komponenten von Microsoft:** Für die mitgelieferten Dateien aus .NET und dem Windows App SDK behält sich Microsoft in den Lizenzbedingungen vor, Daten zu erfassen. Stürzt die App ab, kann Windows je nach Einstellung einen Fehlerbericht an Microsoft senden.
* **Daten auf Ihrem PC:** Einstellungen, Protokolle und Browser-Profile liegen in `%LocalAppData%\Skylar\eBRestarter`. Es gibt höchstens 7 Protokolldateien mit je bis zu 10 MB. Die Konfiguration des Tab Restarters mit Ihrem Nutzernamen liegt in `%AppData%\TabRestarterExtension`. Nutzernamen werden unverschlüsselt gespeichert. In den Protokollen steht statt Ihres Windows-Benutzerordners `%USERPROFILE%`.
* **Sicherungskopie:** Eine `.bak`-Datei neben den Einstellungen enthält deren vorherigen Stand. Trennen Sie die API, stehen Ihre API-Zugangsdaten dort noch, bis sich die Einstellungen das nächste Mal ändern (der Schlüssel verschlüsselt).
* **Zugangsdaten:** Der API-Schlüssel wird mit Windows (DPAPI) verschlüsselt und ist an Ihr Windows-Konto gebunden. Programme, die unter diesem Konto laufen, können ihn entschlüsseln. Das Kennwort für die automatische Anmeldung speichert Windows als geschütztes Geheimnis (LSA). Wer auf dem PC Administratorrechte hat, kann sich trotzdem Zugriff auf beides verschaffen.
* **Geprüfte Downloads:** Heruntergeladene Browser und Updates startet eBRestarter nur, wenn ihre digitale Signatur gültig ist. Sonst löscht die App die Datei. Von wem die Signatur stammt, prüft sie nicht. Browser-Installer lädt die App in ihren eigenen Ordner `%LocalAppData%\Skylar\eBRestarter\Downloads`, nicht in Ihren Ordner „Downloads“. Nach der Installation löscht sie den Installer. Lehnen Sie die Installation ab, bleibt er ungeprüft in diesem Ordner. Ein heruntergeladenes Update löscht die App, sobald das Setup beendet ist.

Diese Verbindungen baut eBRestarter selbst oder über Windows auf:

| Ziel | Zweck | Zeitpunkt |
|---|---|---|
| ebesucher.de | Öffentliche IP-Adresse, Host und Standort abrufen, auch ohne API-Zugang | Beim Start der App, stündlich und nach dem Verbinden der API |
| ebesucher.de | Nutzername und API-Schlüssel prüfen | Wenn Sie beim Verbinden der API auf „Aktivieren“ klicken |
| ebesucher.de | Punkte mit Nutzername und API-Schlüssel abrufen | Nur mit API-Zugang: nach dem Verbinden, beim Start der App und stündlich |
| GitHub | Updates suchen und herunterladen | Nur auf Ihren Klick |
| Brave, Google, Microsoft, Mozilla, Vivaldi | Browser herunterladen | Nur auf Ihren Klick |
| Zertifizierungsstellen | Prüfen, ob das Zertifikat einer Signatur gesperrt ist | Bevor die App eine heruntergeladene Datei startet, falls Windows die Auskunft online abruft |
| Firmendomäne (Domänencontroller) | Windows-Anmeldedaten prüfen | Wenn Sie die automatische Anmeldung für ein Domänenkonto speichern |

Die Surfbar, Download-Seiten und Add-on-Seiten öffnen sich im Browser. Bei allen Verbindungen wird auch Ihre IP-Adresse übertragen. Es gelten die Datenschutzhinweise der jeweiligen Anbieter.

## Fehlerbehebung

| Problem | Lösung |
|---|---|
| Die Surfbar startet nicht von selbst. | Prüfen Sie unter „Einstellungen“ über „Add-on installieren“, ob das eBesucher-Add-on im eBRestarter-Profil vorhanden ist. |
| Es werden keine Punkte angezeigt. | Verbinden Sie unter „Optionen“ die eBesucher-API. Neue Werte lädt die App beim Start und danach stündlich. Steht unter den Werten „Abruf der Punkte fehlgeschlagen“, war eBesucher nicht erreichbar. Die App zeigt dann die letzten Werte und versucht es zur angegebenen Zeit erneut. |
| eBRestarter bemerkt nicht, dass Edge geschlossen wurde. | Schalten Sie in Edge den Startup-Boost aus, siehe [Einstellungen](#einstellungen). |
| Die automatische Anmeldung lässt sich nicht ändern. | Starten Sie eBRestarter als Administrator. Geben Sie Ihr Windows-Kennwort ein, nicht die PIN. Bei einem lokalen Konto lassen Sie das Feld „Domäne“ leer. |
| Ein Browser oder ein Update wird nicht installiert. | eBRestarter meldet, dass die Installation abgebrochen wurde oder fehlgeschlagen ist. Möglicherweise hat die Datei keine gültige digitale Signatur, dann löscht eBRestarter sie. Details stehen im Protokoll. |
| eBRestarter meldet „Einstellung nicht gespeichert“. | Ein anderes Programm, etwa ein Virenscanner oder eine Sicherung, hat die Einstellungsdatei kurz gesperrt. Die Änderung gilt trotzdem. eBRestarter schreibt sie mit der nächsten Änderung, die gespeichert werden kann; bis dahin geht sie beim Beenden verloren. |
| Es tritt ein anderer Fehler auf. | Die Protokolle liegen in `%LocalAppData%\Skylar\eBRestarter\logs`. Prüfen Sie sie auf persönliche Daten, bevor Sie sie weitergeben. |

## Deinstallation
Manche Windows-Einstellungen bleiben bestehen, auch wenn Sie die App deinstallieren. Gehen Sie deshalb so vor:

1. **Automatische Anmeldung:** Haben Sie sie in eBRestarter eingeschaltet, starten Sie die App als Administrator und öffnen Sie unter „Optionen“ die automatische Anmeldung. Haben Sie dort die Vorgabe zur kennwortlosen Anmeldung ausgeschaltet, setzen Sie das Häkchen bei „Kennwortlose Anmeldung (Windows Hello) wiederherstellen“. Klicken Sie dann auf „Deaktivieren“.
2. **Autostart:** Schalten Sie unter „Optionen“ den Punkt „Mit Windows starten“ aus, und zwar in jedem Windows-Konto, in dem Sie ihn eingeschaltet haben. Starten Sie eBRestarter dafür nicht mit einem anderen Administratorkonto. Die Deinstallation entfernt den Eintrag nur für das Konto, unter dem sie läuft.
3. **Startup-Boost von Edge:** Haben Sie den Startup-Boost in eBRestarter automatisch ausgeschaltet, hat die App dafür eine Windows-Richtlinie gesetzt. Sie bleibt auch bestehen, wenn Sie ihn dort wieder eingeschaltet haben. Um sie zu entfernen, löschen Sie als Administrator im Registrierungs-Editor unter `HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Edge` nur den Wert `StartupBoostEnabled`.
4. **App deinstallieren:** Klicken Sie in der Übersicht auf „Stoppen“. Damit beendet eBRestarter auch den Browser. Schließen Sie danach die App und deinstallieren Sie sie in den Windows-Einstellungen unter „Apps“ und „Installierte Apps“.
5. **Daten löschen:** Bei der Deinstallation werden Sie gefragt, ob Sie auch Ihre Daten löschen möchten. Sie können das auch später tun: Löschen Sie dann die Ordner `%LocalAppData%\Skylar\eBRestarter` und `%AppData%\TabRestarterExtension`. In beiden Fällen werden auch die eBRestarter-Profile der Browser mit ihren Cookies, Logins und Add-ons gelöscht.

Diese Dateien und Einträge bleiben trotzdem erhalten:

* Installierte Browser
* Das Microsoft Visual C++ Redistributable, weil auch andere Programme es nutzen können
* Der Benutzername der automatischen Anmeldung (`DefaultUserName`) und, falls eingetragen, die Domäne (`DefaultDomainName`). Sie stehen in der Registry unter `HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon`.

## Lizenz
eBRestarter steht unter der [Apache License 2.0](LICENSE). Sie dürfen den Code nutzen, ändern und weitergeben, auch kommerziell. Wenn Sie ihn weitergeben, legen Sie die Lizenz und die Datei [NOTICE](NOTICE) bei, kennzeichnen Sie geänderte Dateien und behalten Sie im Quellcode alle Urheberrechts-, Patent-, Marken- und Herkunftshinweise bei. Maßgeblich ist der Lizenztext.

* **Gewährleistung und Haftung:** Es gelten die Abschnitte 7 und 8 der Lizenz. Gesetzliche Ansprüche, die sich nicht ausschließen lassen, bleiben davon unberührt.
* **Mitgelieferte Komponenten:** Bibliotheken und Browserlogos haben eigene Lizenzen. Eine Übersicht steht in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt), die Texte liegen im Ordner [licenses](licenses).
* **Komponenten von Microsoft:** Diese Komponenten sind keine Open-Source-Software: Dateien aus dem Windows App SDK und dem Windows SDK, die Dateien `coreclr.dll` und `Microsoft.DiaSymReader.Native.amd64.dll` aus der .NET-Laufzeit sowie das Visual C++ Redistributable im Installer. Wer die App mit ihnen nutzt oder weitergibt, muss die Bedingungen von Microsoft akzeptieren. Der Installer zeigt sie vor der Installation an. Sie liegen auch in [dotnet-library](licenses/dotnet-library), [windows-app-sdk](licenses/windows-app-sdk), [windows-sdk](licenses/windows-sdk) und [visual-cpp-redistributable](licenses/visual-cpp-redistributable). Für die Weitergabe des Visual C++ Redistributable gelten zusätzliche Bedingungen, siehe [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
* **Namen und Logos:** eBesucher und die genannten Browser gehören ihren jeweiligen Inhabern. Ihre Namen und Logos dienen nur zur Kennzeichnung, die Apache-Lizenz gibt daran keine Rechte. Auch das Bild mit dem eBesucher-Add-on in der App (`EVisitorAddOnInfo.png`) steht nicht unter der Apache-Lizenz.

## Für Entwickler
Architektur, Build und Tests beschreibt die [technische Dokumentation](README_Technical.md) (auf Englisch).
