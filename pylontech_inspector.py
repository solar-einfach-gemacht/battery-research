#!/usr/bin/env python3
"""
Pylontech Inspector (Linux / macOS / Windows) - Rohdaten Scanner
Liest Pylontech-Konsolenlogs rein lesend aus und erstellt eine fertige ZIP-Datei
im identischen Format wie die Windows-Version (C#).

Voraussetzung:
    pip install pyserial

Start:
    python3 pylontech_inspector.py
"""

import os
import re
import sys
import time
import zipfile
from datetime import datetime
from pathlib import Path

try:
    import serial
    import serial.tools.list_ports
except ImportError:
    print("Fehler: Das Paket 'pyserial' ist nicht installiert.")
    print("Bitte installieren mit:")
    print("    pip install pyserial")
    print("oder unter Debian/Ubuntu:")
    print("    sudo apt install python3-serial")
    sys.exit(1)

TOOL_VERSION = "1.2-py"
DATENBLATT_VERSION = "1"
CONTACT_EMAIL = "pylontech-research@web.de"

QUICK_COMMANDS = ["stat", "log"]
FULL_COMMANDS = [
    "help",
    "info",
    "stat",
    "log",
    "soh",
    "bat",
    "pwr",
    "datalist event item",
    "datalist history item",
]

PAGING_MARKERS = ("press [enter]", "be continued")
ENTER = b"\r"


def safe_name(name: str) -> str:
    return re.sub(r"[^A-Za-z0-9._-]+", "_", name).strip("_")


def extract_serial(info_text: str) -> str | None:
    m = re.search(r"Barcode\s*:\s*(\S+)", info_text, re.IGNORECASE)
    return m.group(1) if m else None


def extract_int(text: str, pattern: str) -> int:
    m = re.search(pattern, text, re.IGNORECASE)
    return int(m.group(1)) if m else 0


def ends_with_prompt(text: str) -> bool:
    end = text[-30:].rstrip()
    return end.endswith(">") and ("pylon" in end.lower())


def send_command(
    ser: serial.Serial,
    command: str,
    idle_timeout: float = 3.0,
    max_duration: float = 120.0,
    show_progress: bool = False,
) -> str:
    ser.reset_input_buffer()
    ser.write((command + "\r").encode("ascii"))
    ser.flush()

    chunks: list[str] = []
    total_len = 0
    tail_buf = ""
    start = time.monotonic()
    last_data = start
    prompt_seen = False

    while True:
        waiting = ser.in_waiting
        if waiting > 0:
            raw = ser.read(waiting)
            text = raw.decode("ascii", errors="replace")
            chunks.append(text)
            total_len += len(text)
            last_data = time.monotonic()

            if show_progress:
                print(f"\r  -> {command}: {total_len // 1024} KB empfangen ...", end="", flush=True)

            tail_buf = (tail_buf + text)[-256:]
            lower_tail = tail_buf.lower()
            if any(marker in lower_tail for marker in PAGING_MARKERS):
                tail_buf = ""
                time.sleep(0.05)
                ser.write(ENTER)
                ser.flush()

            prompt_seen = ends_with_prompt(tail_buf)
        else:
            quiet = time.monotonic() - last_data
            if prompt_seen and quiet > 0.05:
                break
            if quiet > idle_timeout:
                break
            time.sleep(0.015)

        if time.monotonic() - start > max_duration:
            chunks.append("\r\n[ABBRUCH: Zeitlimit fuer diesen Befehl erreicht]\r\n")
            break

    if show_progress:
        print(f"\r  -> {command}: {total_len // 1024} KB empfangen (fertig)   ")

    result = "".join(chunks)
    return result if result else "Keine Antwort vom Akku erhalten."


def ask_choice(prompt: str, options: list[str], required: bool = False) -> str:
    print(f"\n{prompt}")
    for i, opt in enumerate(options, 1):
        print(f"  {i}) {opt}")
    hint = "Nummer wählen" if required else "Nummer wählen oder Enter zum Überspringen"
    while True:
        ans = input(f"  [{hint}]: ").strip()
        if not ans:
            if required:
                print("  Bitte eine Option auswählen (Pflichtfeld).")
                continue
            return "-"
        if ans.isdigit() and 1 <= int(ans) <= len(options):
            return options[int(ans) - 1]
        for opt in options:
            if ans.lower() == opt.lower():
                return opt
        print("  Ungültige Eingabe, bitte erneut versuchen.")


def ask_multi_choice(prompt: str, options: list[str]) -> str:
    print(f"\n{prompt}")
    for i, opt in enumerate(options, 1):
        print(f"  {i}) {opt}")
    ans = input("  [Nummern mit Komma trennen, z. B. 1,3 – oder Enter für keine]: ").strip()
    if not ans:
        return "-"
    selected: list[str] = []
    for part in ans.split(","):
        p = part.strip()
        if p.isdigit() and 1 <= int(p) <= len(options):
            val = options[int(p) - 1]
            if val not in selected:
                selected.append(val)
    return ", ".join(selected) if selected else "-"


def ask_text(prompt: str, example: str = "") -> str:
    suffix = f" ({example})" if example else ""
    ans = input(f"\n{prompt}{suffix} [Enter = leer]: ").strip()
    return ans.replace("\r", " ").replace("\n", " ") if ans else "-"


def collect_datenblatt() -> dict[str, str]:
    print("\n" + "=" * 65)
    print(f"  DATENBLATT (Version {DATENBLATT_VERSION}) – * = Pflicht für Voll-Auslesung")
    print("  Alles, was du nicht sicher weißt, einfach mit Enter überspringen.")
    print("=" * 65)

    data: dict[str, str] = {
        "Datenblatt-Version": DATENBLATT_VERSION,
        "Tool-Version": TOOL_VERSION,
    }

    data["Modell"] = ask_choice(
        "Modell:",
        ["US2000B", "US2000C", "US2000D", "US3000B", "US3000C", "US3000D", "US5000"],
    )
    data["Baujahr_Inbetriebnahme"] = ask_text("Baujahr / Inbetriebnahme", "MM/JJJJ, z. B. 03/2023")
    data["Kaufzustand"] = ask_choice("Neu oder gebraucht gekauft:", ["neu", "gebraucht", "unbekannt"])
    data["Stack_Anzahl"] = ask_text("Anzahl Akkus im Verbund", "z. B. 4")
    data["Stack_Position"] = ask_choice("Position dieses Akkus im Stack:", ["einzeln", "unten", "mitte", "oben"])
    data["Nutzung"] = ask_choice("Nutzung:", ["Eigenverbrauch", "Inselbetrieb", "Mobil", "Backup", "sonstiges"])

    data["Zustand"] = ask_choice("Zustand *:", ["unauffällig", "auffällig", "defekt"], required=True)
    data["Aufgeblaeht"] = ask_choice("Aufgebläht *:", ["nein", "leicht", "deutlich", "stark"], required=True)

    if data["Aufgeblaeht"] in ("deutlich", "stark"):
        print("\n" + "!" * 65)
        print("  WICHTIGER SICHERHEITSHINWEIS:")
        print("  Bei deutlich oder stark aufgeblähten Akkus besteht ein Sicherheitsrisiko.")
        print("  - Akku nicht weiter laden und nicht belasten.")
        print("  - Sicher vom Netz / Wechselrichter trennen.")
        print("  - Bei Hitze, Geruch oder starker Verformung Abstand halten.")
        print("  - Händler oder Hersteller kontaktieren.")
        print("!" * 65)

    if data["Aufgeblaeht"] != "nein":
        data["Aufgeblaeht_Seit"] = ask_text("Aufgebläht seit ca.", "MM/JJJJ")
    else:
        data["Aufgeblaeht_Seit"] = "-"

    data["Auffaelligkeit"] = ask_multi_choice(
        "Auffälligkeit (Mehrfachauswahl):",
        ["Kapazitätsverlust", "Abschaltungen", "Alarme", "Kommunikation", "Spannung", "sonstiges"],
    )
    data["Beschreibung"] = ask_text("Beschreibung (frei)", "genauere Beschreibung der Auffälligkeiten")
    data["Wechselrichter"] = ask_text("Wechselrichter / Ladesystem", "Hersteller + Modell, z. B. Victron MultiPlus-II 5000")
    data["BMS_Steuerung"] = ask_choice("Steuerung über BMS aktiv:", ["ja", "nein", "früher ohne BMS"])
    data["BMS_Seit"] = ask_text("BMS-Steuerung seit", "MM/JJJJ, falls geändert")
    data["BMS_Verbindung"] = ask_choice("BMS-Verbindung:", ["CAN", "RS485", "keine"])
    data["Ladeschlussspannung_Absorption_V"] = ask_text("Ladeschlussspannung (Absorption, ganzer Stack, in V)", "z. B. 52.4")
    data["Float_Spannung_V"] = ask_text("Float-Spannung (in V)", "z. B. 51.0")
    data["Max_Ladestrom_A"] = ask_text("Max. Ladestrom (in A)", "z. B. 35")
    data["Umgebungstemperatur_Sommer_C"] = ask_text("Umgebungstemperatur Sommer (in °C)", "z. B. 22")
    data["Umgebungstemperatur_Winter_C"] = ask_text("Umgebungstemperatur Winter (in °C)", "z. B. 14")
    data["Standort"] = ask_text("Standort", "z. B. Keller, Technikraum, Garage, Wohnraum")
    data["Anmerkungen"] = ask_text("Anmerkungen", "Vorgeschichte, Firmware-Updates, Besonderheiten")

    print("\nDatenschutz-Hinweis:")
    print("  Der Barcode im Log identifiziert einen Akku eindeutig. Vollständige Logs")
    print("  bleiben ausschließlich beim Projektleiter (keine Weitergabe an Dritte).")
    print("  In Diagrammen/Videos erscheinen Daten nur anonymisiert. Löschung jederzeit möglich.")
    data["Anonymisierte_Verwendung_Erlaubt"] = ask_choice(
        "Darf der Datensatz anonymisiert in Auswertungen/Diagrammen verwendet werden? *:",
        ["ja", "nein"],
        required=True,
    )
    return data


def format_datenblatt(data: dict[str, str]) -> str:
    return "\n".join(f"{k}: {v}" for k, v in data.items()) + "\n"


def choose_port() -> str:
    ports = list(serial.tools.list_ports.comports())
    print("\nVerfügbare serielle Ports:")
    if ports:
        for i, p in enumerate(ports, 1):
            print(f"  {i}) {p.device}  ({p.description})")
    else:
        print("  (Keine Ports automatisch gefunden)")

    while True:
        ans = input("Port-Nummer wählen oder Pfad direkt eingeben (z. B. /dev/ttyUSB0): ").strip()
        if ans.isdigit() and 1 <= int(ans) <= len(ports):
            return ports[int(ans) - 1].device
        if ans:
            return ans


def main() -> None:
    print("=" * 65)
    print(f"  Pylontech Inspector v{TOOL_VERSION} (Linux / macOS / Windows)")
    print(f"  Projekt-Einsendung: {CONTACT_EMAIL}")
    print("  Rein lesender Betrieb – es werden keine Einstellungen geändert.")
    print("=" * 65)

    port = choose_port()
    akku_in = input("Akku-Nr. im Stack [Standard: 1]: ").strip()
    akku_nr = int(akku_in) if akku_in.isdigit() and 1 <= int(akku_in) <= 16 else 1

    mode_choice = ask_choice("Auslese-Modus wählen:", ["Vollständig auslesen (empfohlen)", "Schnell-Check (stat + log)"], required=True)
    mode = "voll" if mode_choice.startswith("Voll") else "schnell"
    commands = FULL_COMMANDS if mode == "voll" else QUICK_COMMANDS

    if mode == "voll":
        sheet = collect_datenblatt()
    else:
        sheet = {
            "Datenblatt-Version": DATENBLATT_VERSION,
            "Tool-Version": TOOL_VERSION,
        }

    base_dir = Path.home() / "PylontechInspector"
    timestamp = datetime.now().strftime("%Y%m%d_%H%M%S")
    folder = base_dir / f"{timestamp}_Akku{akku_nr}_{mode}"
    folder.mkdir(parents=True, exist_ok=True)

    sheet_text = format_datenblatt(sheet)
    (folder / "00_datenblatt.txt").write_text(sheet_text, encoding="utf-8")

    combined_parts = [
        f"Pylontech Inspector v{TOOL_VERSION} - Modus: {mode}",
        f"Zeitpunkt: {datetime.now().strftime('%Y-%m-%d %H:%M:%S')}",
        f"Port: {port}, Akku-Nr.: {akku_nr}",
        f"Einsendung an: {CONTACT_EMAIL}",
        "",
        "===== datenblatt =====",
        sheet_text,
    ]

    serial_nr: str | None = None
    stat_output: str | None = None
    data_event_count = 0

    print(f"\nVerbinde mit {port} (115200 Baud, 8N1) ... (Abbrechen jederzeit mit Strg+C)")
    try:
        with serial.Serial(port, baudrate=115200, bytesize=8, parity="N", stopbits=1, timeout=1.5) as ser:
            for idx, cmd in enumerate(commands, 1):
                big = cmd.startswith("data") or cmd == "log"
                print(f"[{idx}/{len(commands)}] Sende Befehl: {cmd}")
                result = send_command(
                    ser,
                    cmd,
                    idle_timeout=8.0 if big else 3.0,
                    max_duration=1800.0 if big else 120.0,
                    show_progress=big,
                )
                (folder / f"{idx:02d}_{safe_name(cmd)}.txt").write_text(result, encoding="utf-8")
                combined_parts.extend(["", f"===== {cmd} =====", result])

                if cmd == "info":
                    serial_nr = serial_nr or extract_serial(result)
                elif cmd == "stat":
                    stat_output = result
                    data_event_count = extract_int(result, r"Data Items\s*:\s*(\d+)")

            if mode == "voll":
                file_idx = len(commands) + 1
                event_chunks: list[str] = []
                if data_event_count > 0:
                    print(f"Lese alle {data_event_count} Event-Details einzeln (data event 0..{data_event_count - 1}) ...")
                    for ev_i in range(data_event_count):
                        cmd = f"data event {ev_i}"
                        print(f"\r  -> Event-Details {ev_i + 1}/{data_event_count} ...", end="", flush=True)
                        res = send_command(ser, cmd, idle_timeout=3.0, max_duration=30.0)
                        event_chunks.append(f"--- {cmd} ---\n{res}\n")
                    print(f"\r  -> Event-Details {data_event_count}/{data_event_count} (fertig)   ")
                else:
                    res = send_command(ser, "data event", idle_timeout=5.0, max_duration=120.0)
                    event_chunks.append(res)

                events_text = "".join(event_chunks)
                (folder / f"{file_idx:02d}_data_event_alle.txt").write_text(events_text, encoding="utf-8")
                combined_parts.extend(["", "===== data event (alle) =====", events_text])

    except KeyboardInterrupt:
        print("\n\n--- ABGEBROCHEN (Strg+C) ---")
        print("Bereits ausgelesene Dateien wurden gespeichert.")
    except serial.SerialException as exc:
        print(f"\nFEHLER beim Öffnen/Lesen von {port}: {exc}")
        print("Tipp unter Linux: Ist dein Benutzer in der Gruppe 'dialout' (sudo usermod -aG dialout $USER)?")
        sys.exit(1)

    if stat_output:
        total_hv_ov = (
            extract_int(stat_output, r"Bat OV Times\s*:\s*(\d+)")
            + extract_int(stat_output, r"Bat HV Times\s*:\s*(\d+)")
            + extract_int(stat_output, r"Pwr OV Times\s*:\s*(\d+)")
            + extract_int(stat_output, r"Pwr HV Times\s*:\s*(\d+)")
        )
        if sheet.get("Zustand") == "unauffällig" and total_hv_ov > 0:
            print(
                f"\n[Hinweis] Im Datenblatt steht 'unauffällig', im Log sind jedoch "
                f"{total_hv_ov} HV/OV-Ereignisse verzeichnet (kann auch aus früherem Betrieb stammen)."
            )

    (folder / "gesamt.txt").write_text("\n".join(combined_parts), encoding="utf-8")

    if serial_nr:
        renamed = folder.parent / f"{folder.name}_{safe_name(serial_nr)}"
        if not renamed.exists():
            folder.rename(renamed)
            folder = renamed

    zip_path = folder.with_suffix(".zip")
    with zipfile.ZipFile(zip_path, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        for file_path in sorted(folder.rglob("*")):
            if file_path.is_file():
                zf.write(file_path, arcname=file_path.relative_to(folder))

    print("\n" + "=" * 65)
    print("  AUSLESEN BEENDET")
    print(f"  Ordner:              {folder}")
    print(f"  ZIP zum Verschicken: {zip_path}")
    print(f"  Bitte senden an:     {CONTACT_EMAIL}")
    print("=" * 65)


if __name__ == "__main__":
    main()
