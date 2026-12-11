# Pylontech Battery Research & Pylontech Inspector

Ein unabhängiges, ergebnisoffenes Untersuchungsprojekt zur Alterung, zu Fehlerbildern und zu möglichen Zusammenhängen im Alltag von **Pylontech-Akkus** – inklusive Open-Source-Auslesetool (**Pylontech Inspector**).

---

## Worum geht es?

In Foren und Gruppen gibt es zahlreiche Berichte über Pylontech-Speicher: HV-/OV-Meldungen, Zelldrift, Kapazitätsverlust oder aufgeblähte Gehäuse. Fast immer fehlen dabei jedoch vollständige Konsolen-Logs und vergleichbare Rahmendaten (Modell, Firmware, Alter, Zyklen, Ladebedingungen).

**Ziel dieses Projekts** ist der Aufbau einer systematischen, unabhängigen Datenbasis, um belastbare Muster von bloßen Einzelfällen und Gerüchten zu trennen:

* Wie altern Pylontech-Akkus im normalen Alltag über die Jahre?
* Welche Fehler und Ereignisse treten tatsächlich auf – und wie häufig?
* Gibt es erkennbare Zusammenhänge zwischen Betriebsbedingungen, Ereignissen (z. B. HV/OV) und späteren Defekten?
* Zeigen sich Unterschiede zwischen Modellen oder Firmware-Ständen?

### Grundhaltung
* **Ergebnisoffen:** Es geht weder darum, Pylontech schlechtzureden, noch den Hersteller pauschal zu entlasten.
* **Zusammenhang ≠ Ursache:** Daten zeigen Muster und Häufigkeiten, ersetzen aber keine Laboruntersuchung.
* **Transparenz:** Ergebnisse werden inklusive Stichprobengröße, Datenlücken und Unsicherheiten veröffentlicht.

---

## Welche Akkus werden gesucht? (Beide Gruppen sind wichtig!)

Alle Pylontech-Modelle (z. B. US2000B/C, US3000B/C, US5000 usw.) sind willkommen:

* **Gruppe A – Unauffällige, problemlose Akkus:** Ausdrücklich auch ältere Module, die seit Jahren unauffällig laufen! **Ohne Vergleichsdaten aus Gruppe A ist keine aussagekräftige Auswertung möglich.**
* **Gruppe B – Auffällige oder defekte Akkus:** Z. B. mit HV-/OV-Historie, starker Zelldrift, spürbarem Kapazitätsverlust, Fehlermeldungen oder aufgeblähtem Gehäuse.

---

## So kannst du mitmachen

Du kannst deinen Akku entweder mit dem **Pylontech Inspector** (empfohlen, da alle Daten in einem Klick als ZIP gesammelt werden) oder alternativ mit **BatteryView** auslesen.

### Voraussetzungen
* Windows-PC (64-Bit)
* Passendes **Konsolenkabel** (RS232-zu-USB / RJ11 oder RJ45 auf USB, je nach Modell) am **Console-Port** des Akkus

---

### Weg 1: Auslesen mit dem Pylontech Inspector (empfohlen)

1. **Herunterladen:** Lade dir rechts unter **[Releases](../../releases)** die aktuelle `pylontechInspector.exe` herunter.  
   *(Hinweis: Da die Datei ein privates Open-Source-Projekt ohne kostenpflichtiges Code-Signing-Zertifikat ist, zeigt Windows ggf. eine SmartScreen-Warnung an. Der komplette Quellcode liegt offen hier im Repository und die `.exe` wird automatisch über GitHub Actions gebaut.)*
2. **Anschließen & Port wählen:** Konsolenkabel mit PC und dem Console-Port des Akkus verbinden, `pylontechInspector.exe` starten und oben den passenden **COM-Port** sowie die **Akku-Nr.** auswählen.
3. **Vollständig auslesen:** Klicke auf **„Vollständig auslesen“**.  
   * Das Tool liest nacheinander `help`, `info`, `stat`, `log`, `soh`, `bat`, `pwr`, `datalist event item`, `datalist history item` sowie alle einzelnen Event-Details (`data event 0..N`) inklusive Einzelzellspannungen aus.
   * Das Auslesen läuft im Hintergrund, blättert automatisch durch alle Seiten, dauert in der Regel unter einer Minute und kann jederzeit abgebrochen werden.
4. **Ergebnis finden:** Nach Abschluss klickst du auf **„Ordner öffnen“**. Alle Einzeldateien, eine `gesamt.txt` und eine fertige **`.zip`-Datei** liegen unter:  
   `Dokumente\PylontechInspector\`
5. **Prüfen & ggf. anonymisieren:** Schau gerne in die Dateien hinein. Falls du deine Seriennummer (`Barcode` in `02_info.txt` und im Ordner-/ZIP-Namen) nicht mitschicken möchtest, kannst du sie einfach entfernen oder kürzen.

---

### Weg 2: Alternative mit BatteryView

Falls du **BatteryView** bereits nutzt oder deine Logs schon gespeichert hast, sind auch diese Daten herzlich willkommen:
* Exportiere das **Event-Log** und das **History-Log** (sowie nach Möglichkeit die System-/Info-Ansicht mit Modell, Firmware, Zyklen und SOH).
* Packe die Dateien einfach zusammen in ein ZIP-Archiv.

---

## Kurzes Datenblatt (bitte bei der Einsendung mit angeben)

Kopiere einfach diese Vorlage in deine Nachricht und fülle aus, was dir bekannt ist (fehlende Angaben einfach offen lassen):

```text
- Modell (z. B. US2000C, US3000C, US5000):
- Baujahr / Inbetriebnahme (ungefähr):
- Zustand (unauffällig / auffällig / defekt):
- Falls auffällig/defekt – was genau & seit wann ungefähr?:
- Wechselrichter / Ladesystem (z. B. Victron, Growatt, Deye, ...):
- Steuerung über BMS aktiv? (ja / nein / früher ohne BMS):
- Eingestellte Ladespannung (falls bekannt):
- Standort / typische Umgebungstemperatur (z. B. Keller ~18 °C, Garage):
- Besonderheiten / Anmerkungen:
- Darf der Datensatz anonymisiert in Auswertungen/Diagrammen verwendet werden? (ja / nein):
```

---

## Wohin einsenden?

* **Einsendung per E-Mail / Upload:** `[HIER DEINE E-MAIL-ADRESSE ODER UPLOAD-LINK EINFÜGEN]`
* **Projektvorstellung (Video):** `[OPTIONAL: LINK ZUM YOUTUBE-VIDEO EINFÜGEN]`

*(Bitte nur Daten eigener Akkus oder mit ausdrücklicher Zustimmung des Eigentümers einsenden.)*

---

## Datenschutz & Umgang mit Einsendungen

* **Keine persönlichen Daten öffentlich:** Seriennummern, Namen, E-Mail-Adressen oder IP-Adressen werden niemals veröffentlicht.
* **Rohdaten bleiben unter Verschluss:** Eingesendete Original-Logs werden nicht ohne deine ausdrückliche Zustimmung veröffentlicht oder an Dritte weitergegeben.
* **Nur anonymisierte Ergebnisse:** Öffentliche Berichte, Tabellen und Diagramme erscheinen ausschließlich aggregiert und anonymisiert.
* **Freiwillig & zweckgebunden:** Die Teilnahme ist komplett freiwillig; die Daten werden ausschließlich für diese technische Auswertung genutzt.

---

## Für Entwickler: Selbst kompilieren

Das Projekt ist eine **.NET 8 Windows-Forms-Anwendung** (`net8.0-windows`).

```bash
dotnet publish pylontechInspector.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

---

## Lizenz

Dieses Projekt steht unter der [MIT-Lizenz](LICENSE). Die Nutzung des Tools erfolgt auf eigene Verantwortung – der Pylontech Inspector sendet ausschließlich lesende Diagnosebefehle an die Konsole und nimmt keine Änderungen an den Batterieeinstellungen vor.
