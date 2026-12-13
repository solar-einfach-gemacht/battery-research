using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.IO.Ports;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PylontechInspector
{
    public partial class Form1 : Form
    {
        private const string ToolVersion = "1.2";
        private const string DatenblattVersion = "1";
        private const string NoPort = "Kein Port gefunden";
        private const string ContactEmail = "pylontech-research@web.de";
        private const string SelectPlaceholder = "(bitte wählen)";
        private const int UiPreviewChars = 4000;

        // Schnell-Check wie bisher
        private static readonly string[] QuickCommands = { "stat", "log" };

        // Vollstaendiges Auslesen:
        // - Basisbefehle + komplette Event- und History-Tabellen (datalist ... item)
        // - zusaetzlich werden im Voll-Modus alle einzelnen Event-Details (data event 0..N-1)
        //   inkl. Einzelzellspannungen anhand von "Data Items" aus "stat" abgefragt.
        private static readonly string[] FullCommands =
            { "help", "info", "stat", "log", "soh", "bat", "pwr", "datalist event item", "datalist history item" };

        private readonly ComboBox portBox;
        private readonly NumericUpDown akkuNrBox;
        private readonly Button quickButton;
        private readonly Button fullButton;
        private readonly Button cancelButton;
        private readonly Button folderButton;
        private readonly Label statusLabel;
        private readonly TabControl tabs;
        private readonly TabPage sheetTab;
        private readonly TabPage consoleTab;
        private readonly TextBox outputBox;

        // Datenblatt-Felder
        private readonly ComboBox modellBox;
        private readonly TextBox baujahrBox;
        private readonly ComboBox kaufzustandBox;
        private readonly TextBox stackAnzahlBox;
        private readonly ComboBox stackPositionBox;
        private readonly ComboBox nutzungBox;
        private readonly ComboBox zustandBox;
        private readonly ComboBox aufgeblaehtBox;
        private readonly TextBox aufgeblaehtSeitBox;
        private readonly CheckBox[] auffaelligkeitChecks;
        private readonly TextBox beschreibungBox;
        private readonly TextBox wechselrichterBox;
        private readonly ComboBox bmsBox;
        private readonly TextBox bmsSeitBox;
        private readonly ComboBox bmsVerbindungBox;
        private readonly TextBox absorptionBox;
        private readonly TextBox floatBox;
        private readonly TextBox maxStromBox;
        private readonly TextBox tempSommerBox;
        private readonly TextBox tempWinterBox;
        private readonly ComboBox standortBox;
        private readonly TextBox anmerkungenBox;
        private readonly ComboBox einwilligungBox;

        private CancellationTokenSource? _cts;
        private string? _lastFolder;

        public Form1()
        {
            Text = $"Pylontech Inspector v{ToolVersion} - Rohdaten Scanner";
            Size = new Size(1060, 780);
            MinimumSize = new Size(940, 660);
            BackColor = Color.FromArgb(240, 240, 240);
            StartPosition = FormStartPosition.CenterScreen;

            var uiFont = new Font("Segoe UI", 9.5f);
            var boldFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);

            // --- Obere Aktionsleiste ---
            var topPanel = new Panel { Dock = DockStyle.Top, Height = 96, Padding = new Padding(10) };

            portBox = new ComboBox { Width = 150, Location = new Point(10, 12), Font = uiFont, DropDownStyle = ComboBoxStyle.DropDownList };
            portBox.DropDown += (s, e) => LoadPorts();
            LoadPorts();

            var akkuLabel = new Label { Text = "Akku-Nr.:", Location = new Point(175, 16), AutoSize = true, Font = uiFont };
            akkuNrBox = new NumericUpDown { Minimum = 1, Maximum = 16, Value = 1, Width = 55, Location = new Point(245, 12), Font = uiFont };

            var infoButton = MakeButton("ℹ️ Feld-Legende", new Point(320, 10), 150, Color.DarkGray, boldFont);
            infoButton.Click += (s, e) => new InfoForm().ShowDialog();

            quickButton = MakeButton("Schnell-Check", new Point(10, 52), 160, Color.SteelBlue, boldFont);
            quickButton.Click += async (s, e) => await RunAsync(QuickCommands, "schnell");

            fullButton = MakeButton("Vollständig auslesen", new Point(180, 52), 200, Color.DarkGreen, boldFont);
            fullButton.Click += async (s, e) => await RunAsync(FullCommands, "voll");

            cancelButton = MakeButton("Abbrechen", new Point(390, 52), 120, Color.Firebrick, boldFont);
            cancelButton.Enabled = false;
            cancelButton.Click += (s, e) => _cts?.Cancel();

            folderButton = MakeButton("Ordner öffnen", new Point(520, 52), 140, Color.DimGray, boldFont);
            folderButton.Enabled = false;
            folderButton.Click += (s, e) => OpenFolder();

            topPanel.Controls.AddRange(new Control[]
                { portBox, akkuLabel, akkuNrBox, infoButton, quickButton, fullButton, cancelButton, folderButton });

            // --- Statusleiste ---
            statusLabel = new Label
            {
                Dock = DockStyle.Bottom, Height = 26,
                Text = "Bereit. Bitte Datenblatt ausfüllen (* = Pflicht für Voll-Auslesung) und oben starten.",
                Font = uiFont, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0)
            };

            // --- Tabs: Datenblatt & Info | Auslese-Konsole ---
            tabs = new TabControl { Dock = DockStyle.Fill, Font = boldFont };
            sheetTab = new TabPage("📋 Datenblatt & Projekt-Info") { BackColor = Color.White, Padding = new Padding(8) };
            consoleTab = new TabPage("💻 Auslese-Konsole") { BackColor = Color.Black };

            // --- Tab 1: Links Datenblatt, Rechts Infobox ---
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterDistance = 650,
                FixedPanel = FixedPanel.Panel2
            };

            // Linke Seite: Datenblatt
            var sheetGroup = new GroupBox
            {
                Text = $"Datenblatt (Version {DatenblattVersion} – wird automatisch in 00_datenblatt.txt, gesamt.txt & ZIP gespeichert)",
                Dock = DockStyle.Fill,
                Font = boldFont,
                Padding = new Padding(10)
            };

            var sheetHint = new Label
            {
                Text = "Felder mit * sind für das Forschungsprojekt erforderlich. Alle übrigen Angaben sind optional – " +
                       "was du nicht sicher weißt, lass einfach leer (keine Schätzwerte raten).",
                Dock = DockStyle.Top,
                Height = 36,
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.DimGray
            };

            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                AutoScroll = true,
                Padding = new Padding(0, 4, 14, 10)
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));

            // 1. Modell
            modellBox = new ComboBox { Dock = DockStyle.Fill, Font = uiFont, DropDownStyle = ComboBoxStyle.DropDown };
            modellBox.Items.AddRange(new object[]
                { "", "US2000B", "US2000C", "US3000B", "US3000C", "US5000", "UP2500", "UP5000", "Force L1", "Force L2" });

            // 2. Baujahr / Inbetriebnahme
            baujahrBox = new TextBox { Dock = DockStyle.Fill, Font = uiFont, PlaceholderText = "MM/JJJJ (z. B. 03/2023)" };

            // 3. Neu / gebraucht
            kaufzustandBox = MakeDropDown(uiFont, SelectPlaceholder, "neu", "gebraucht", "unbekannt");

            // 4. Stack Anzahl & Position
            stackAnzahlBox = new TextBox { Width = 70, Font = uiFont, PlaceholderText = "z. B. 4" };
            stackPositionBox = MakeDropDown(uiFont, SelectPlaceholder, "einzeln", "unten", "mitte", "oben");
            stackPositionBox.Width = 135;
            var stackPanel = MakeInlinePanel(stackAnzahlBox, new Label { Text = "Position:", AutoSize = true, Font = uiFont, Margin = new Padding(8, 5, 4, 0) }, stackPositionBox);

            // 5. Nutzung
            nutzungBox = MakeDropDown(uiFont, SelectPlaceholder, "Eigenverbrauch", "Inselbetrieb", "Mobil", "Backup", "sonstiges");

            // 6. Zustand (Pflicht)
            zustandBox = MakeDropDown(uiFont, SelectPlaceholder, "unauffällig", "auffällig", "defekt");

            // 7. Aufgebläht (Pflicht) + seit wann + Sicherheitshinweis
            aufgeblaehtBox = MakeDropDown(uiFont, SelectPlaceholder, "nein", "leicht", "deutlich", "stark");
            aufgeblaehtBox.Width = 125;
            aufgeblaehtBox.SelectedIndexChanged += (s, e) =>
            {
                string val = aufgeblaehtBox.Text;
                if (val == "deutlich" || val == "stark")
                {
                    MessageBox.Show(
                        "WICHTIGER SICHERHEITSHINWEIS:\n\n" +
                        "Bei deutlich oder stark aufgeblähten Akkus besteht ein Sicherheitsrisiko.\n" +
                        "• Akku nicht weiter laden und nicht belasten.\n" +
                        "• Sicher vom Netz / Wechselrichter trennen.\n" +
                        "• Bei Hitzeentwicklung, Geruch oder starker Verformung Abstand halten.\n" +
                        "• Händler oder Hersteller kontaktieren.",
                        "Sicherheitshinweis – Aufgeblähter Akku",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            };
            aufgeblaehtSeitBox = new TextBox { Width = 95, Font = uiFont, PlaceholderText = "MM/JJJJ" };
            var swellPanel = MakeInlinePanel(aufgeblaehtBox, new Label { Text = "seit ca.:", AutoSize = true, Font = uiFont, Margin = new Padding(8, 5, 4, 0) }, aufgeblaehtSeitBox);

            // 8. Auffälligkeit (Mehrfachauswahl)
            string[] auffLabels = { "Kapazitätsverlust", "Abschaltungen", "Alarme", "Kommunikation", "Spannung", "sonstiges" };
            auffaelligkeitChecks = new CheckBox[auffLabels.Length];
            var auffPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 2, 0, 4)
            };
            for (int i = 0; i < auffLabels.Length; i++)
            {
                var cb = new CheckBox { Text = auffLabels[i], AutoSize = true, Font = uiFont, Margin = new Padding(0, 2, 10, 2) };
                auffaelligkeitChecks[i] = cb;
                auffPanel.Controls.Add(cb);
            }

            // 9. Beschreibung (frei)
            beschreibungBox = new TextBox
            {
                Dock = DockStyle.Fill, Font = uiFont, Multiline = true, Height = 44,
                ScrollBars = ScrollBars.Vertical,
                PlaceholderText = "Optional: genauere Beschreibung der Auffälligkeiten"
            };

            // 10. Wechselrichter
            wechselrichterBox = new TextBox { Dock = DockStyle.Fill, Font = uiFont, PlaceholderText = "Hersteller + Modell (z. B. Victron MultiPlus-II 5000)" };

            // 11. BMS-Steuerung + seit + Verbindung
            bmsBox = MakeDropDown(uiFont, SelectPlaceholder, "ja", "nein", "früher ohne BMS");
            bmsBox.Width = 135;
            bmsSeitBox = new TextBox { Width = 85, Font = uiFont, PlaceholderText = "MM/JJJJ" };
            var bmsPanel = MakeInlinePanel(bmsBox, new Label { Text = "seit:", AutoSize = true, Font = uiFont, Margin = new Padding(8, 5, 4, 0) }, bmsSeitBox);

            bmsVerbindungBox = MakeDropDown(uiFont, SelectPlaceholder, "CAN", "RS485", "keine");

            // 12. Ladespannungen & Strom
            absorptionBox = new TextBox { Dock = DockStyle.Fill, Font = uiFont, PlaceholderText = "z. B. 52.4 (in V, ganzer Stack)" };
            floatBox = new TextBox { Dock = DockStyle.Fill, Font = uiFont, PlaceholderText = "z. B. 51.0 (in V, falls genutzt)" };
            maxStromBox = new TextBox { Dock = DockStyle.Fill, Font = uiFont, PlaceholderText = "z. B. 35 (in A)" };

            // 13. Umgebungstemperatur Sommer / Winter
            tempSommerBox = new TextBox { Width = 75, Font = uiFont, PlaceholderText = "z. B. 22" };
            tempWinterBox = new TextBox { Width = 75, Font = uiFont, PlaceholderText = "z. B. 14" };
            var tempPanel = MakeInlinePanel(
                new Label { Text = "Sommer:", AutoSize = true, Font = uiFont, Margin = new Padding(0, 5, 4, 0) }, tempSommerBox,
                new Label { Text = "°C   Winter:", AutoSize = true, Font = uiFont, Margin = new Padding(4, 5, 4, 0) }, tempWinterBox,
                new Label { Text = "°C", AutoSize = true, Font = uiFont, Margin = new Padding(4, 5, 0, 0) });

            // 14. Standort
            standortBox = new ComboBox { Dock = DockStyle.Fill, Font = uiFont, DropDownStyle = ComboBoxStyle.DropDown };
            standortBox.Items.AddRange(new object[] { "", "Keller", "Technikraum", "Garage", "Wohnraum", "Nebengebäude", "Wohnmobil / Boot" });

            // 15. Anmerkungen
            anmerkungenBox = new TextBox
            {
                Dock = DockStyle.Fill, Font = uiFont, Multiline = true, Height = 44,
                ScrollBars = ScrollBars.Vertical,
                PlaceholderText = "Optional: Vorgeschichte, Firmware-Updates, Besonderheiten"
            };

            // 16. Einwilligung (Pflicht)
            einwilligungBox = MakeDropDown(uiFont, SelectPlaceholder, "ja", "nein");

            AddSheetRow(table, "Modell (oder andere eintippen):", modellBox, uiFont);
            AddSheetRow(table, "Baujahr / Inbetriebnahme (MM/JJJJ):", baujahrBox, uiFont);
            AddSheetRow(table, "Neu oder gebraucht gekauft:", kaufzustandBox, uiFont);
            AddSheetRow(table, "Anzahl Akkus im Verbund / Position:", stackPanel, uiFont);
            AddSheetRow(table, "Nutzung:", nutzungBox, uiFont);
            AddSheetRow(table, "Zustand *:", zustandBox, boldFont);
            AddSheetRow(table, "Aufgebläht *:", swellPanel, boldFont);
            AddSheetRow(table, "Auffälligkeit (Mehrfachauswahl):", auffPanel, uiFont);
            AddSheetRow(table, "Beschreibung (frei):", beschreibungBox, uiFont);
            AddSheetRow(table, "Wechselrichter / Ladesystem:", wechselrichterBox, uiFont);
            AddSheetRow(table, "BMS-Steuerung aktiv:", bmsPanel, uiFont);
            AddSheetRow(table, "BMS-Verbindung:", bmsVerbindungBox, uiFont);
            AddSheetRow(table, "Ladeschlussspannung (Absorption, Stack, V):", absorptionBox, uiFont);
            AddSheetRow(table, "Float-Spannung (V):", floatBox, uiFont);
            AddSheetRow(table, "Max. Ladestrom (A):", maxStromBox, uiFont);
            AddSheetRow(table, "Umgebungstemperatur (°C):", tempPanel, uiFont);
            AddSheetRow(table, "Standort:", standortBox, uiFont);
            AddSheetRow(table, "Anmerkungen:", anmerkungenBox, uiFont);
            AddSheetRow(table, "Anonymisierte Verwendung erlaubt *:", einwilligungBox, boldFont);

            sheetGroup.Controls.Add(table);
            sheetGroup.Controls.Add(sheetHint);
            split.Panel1.Controls.Add(sheetGroup);

            // Rechte Seite: Infobox + E-Mail
            var infoGroup = new GroupBox
            {
                Text = "Projekt-Info, Datenschutz & Einsendung",
                Dock = DockStyle.Fill,
                Font = boldFont,
                Padding = new Padding(10),
                BackColor = Color.FromArgb(248, 251, 250)
            };

            var infoText = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(248, 251, 250),
                Font = new Font("Segoe UI", 9.1f),
                ScrollBars = ScrollBars.Vertical,
                TabStop = false,
                Text =
                    "Worum geht es?\r\n" +
                    "Unabhängige, ergebnisoffene Datensammlung zur Alterung, zu Fehlerbildern und zum Aufblähen von Pylontech-Akkus.\r\n\r\n" +
                    "Beide Gruppen sind wichtig!\r\n" +
                    "• Unauffällige, problemlose Akkus (auch ältere!)\r\n" +
                    "• Auffällige, aufgeblähte oder defekte Akkus\r\n\r\n" +
                    "So geht's:\r\n" +
                    "1. Links das Datenblatt ausfüllen (* = Pflicht).\r\n" +
                    "2. Oben COM-Port wählen & \"Vollständig auslesen\" klicken (dauert meist < 1 Min.).\r\n" +
                    "3. Das Tool liest NUR lesend – es ändert nichts am Akku.\r\n" +
                    "4. Über \"Ordner öffnen\" findest du die fertige ZIP-Datei unter Dokumente\\PylontechInspector.\r\n" +
                    "5. ZIP-Datei an die E-Mail-Adresse unten senden.\r\n\r\n" +
                    "Datenschutz & Einwilligung:\r\n" +
                    "• Der Barcode im Log identifiziert einen Akku eindeutig. Vollständige Logs bleiben ausschließlich beim Projektleiter und werden nicht an Dritte weitergegeben.\r\n" +
                    "• In Diagrammen, Berichten und Videos erscheinen Daten nur anonymisiert (Seriennummer gekürzt oder gehasht).\r\n" +
                    "• Teilnahme freiwillig; auf Wunsch werden deine Daten jederzeit wieder gelöscht.\r\n" +
                    "• Bitte nur Daten eigener Akkus (oder mit Zustimmung des Eigentümers) einsenden."
            };

            var mailPanel = new Panel { Dock = DockStyle.Bottom, Height = 82, Padding = new Padding(0, 8, 0, 0) };
            var mailLabel = new Label
            {
                Text = "ZIP-Datei bitte senden an:",
                Dock = DockStyle.Top,
                Height = 20,
                Font = boldFont,
                ForeColor = Color.DarkGreen
            };
            var mailBox = new TextBox
            {
                Text = ContactEmail,
                ReadOnly = true,
                Dock = DockStyle.Top,
                Font = new Font("Consolas", 10, FontStyle.Bold),
                BackColor = Color.White,
                TextAlign = HorizontalAlignment.Center
            };
            var copyMailButton = new Button
            {
                Text = "E-Mail-Adresse kopieren",
                Dock = DockStyle.Bottom,
                Height = 28,
                Font = boldFont,
                BackColor = Color.Teal,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            copyMailButton.Click += (s, e) =>
            {
                try
                {
                    Clipboard.SetText(ContactEmail);
                    statusLabel.Text = $"E-Mail-Adresse \"{ContactEmail}\" in die Zwischenablage kopiert.";
                }
                catch { }
            };

            mailPanel.Controls.Add(copyMailButton);
            mailPanel.Controls.Add(mailBox);
            mailPanel.Controls.Add(mailLabel);

            infoGroup.Controls.Add(infoText);
            infoGroup.Controls.Add(mailPanel);
            split.Panel2.Controls.Add(infoGroup);

            sheetTab.Controls.Add(split);

            // --- Tab 2: Konsole ---
            outputBox = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Both,
                WordWrap = false,
                MaxLength = 0,
                Font = new Font("Consolas", 10),
                BackColor = Color.Black,
                ForeColor = Color.Lime,
                ReadOnly = true
            };
            consoleTab.Controls.Add(outputBox);

            tabs.TabPages.Add(sheetTab);
            tabs.TabPages.Add(consoleTab);

            Controls.Add(tabs);
            Controls.Add(statusLabel);
            Controls.Add(topPanel);
        }

        private static ComboBox MakeDropDown(Font font, params string[] items)
        {
            var box = new ComboBox { Dock = DockStyle.Fill, Font = font, DropDownStyle = ComboBoxStyle.DropDownList };
            box.Items.AddRange(items);
            box.SelectedIndex = 0;
            return box;
        }

        private static FlowLayoutPanel MakeInlinePanel(params Control[] controls)
        {
            var p = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = false,
                Margin = new Padding(0, 2, 0, 4)
            };
            foreach (Control c in controls) p.Controls.Add(c);
            return p;
        }

        private static void AddSheetRow(TableLayoutPanel table, string labelText, Control input, Font font)
        {
            int row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var lbl = new Label
            {
                Text = labelText,
                AutoSize = true,
                Font = font,
                Anchor = AnchorStyles.Left | AnchorStyles.Top,
                Margin = new Padding(0, 6, 8, 6)
            };
            input.Margin = new Padding(0, 2, 4, 5);

            table.Controls.Add(lbl, 0, row);
            table.Controls.Add(input, 1, row);
        }

        private static Button MakeButton(string text, Point location, int width, Color back, Font font) => new Button
        {
            Text = text, Location = location, Width = width, Height = 32, Font = font,
            BackColor = back, ForeColor = Color.White, FlatStyle = FlatStyle.Flat
        };

        private void LoadPorts()
        {
            string? current = portBox.SelectedItem as string;
            portBox.Items.Clear();
            string[] ports = SerialPort.GetPortNames();
            if (ports.Length == 0) { portBox.Items.Add(NoPort); portBox.SelectedIndex = 0; return; }
            portBox.Items.AddRange(ports);
            int idx = current != null ? Array.IndexOf(ports, current) : -1;
            portBox.SelectedIndex = idx >= 0 ? idx : 0;
        }

        private DatenblattSnapshot ReadDatenblattFromUi()
        {
            static string CleanCombo(ComboBox box)
            {
                string txt = box.Text.Trim();
                return txt == SelectPlaceholder ? "" : txt;
            }

            var auffList = new List<string>();
            foreach (CheckBox cb in auffaelligkeitChecks)
                if (cb.Checked) auffList.Add(cb.Text);

            return new DatenblattSnapshot(
                Modell: modellBox.Text.Trim(),
                Baujahr: baujahrBox.Text.Trim(),
                Kaufzustand: CleanCombo(kaufzustandBox),
                StackAnzahl: stackAnzahlBox.Text.Trim(),
                StackPosition: CleanCombo(stackPositionBox),
                Nutzung: CleanCombo(nutzungBox),
                Zustand: CleanCombo(zustandBox),
                Aufgeblaeht: CleanCombo(aufgeblaehtBox),
                AufgeblaehtSeit: aufgeblaehtSeitBox.Text.Trim(),
                Auffaelligkeiten: string.Join(", ", auffList),
                Beschreibung: beschreibungBox.Text.Trim(),
                Wechselrichter: wechselrichterBox.Text.Trim(),
                BmsAktiv: CleanCombo(bmsBox),
                BmsSeit: bmsSeitBox.Text.Trim(),
                BmsVerbindung: CleanCombo(bmsVerbindungBox),
                AbsorptionV: absorptionBox.Text.Trim(),
                FloatV: floatBox.Text.Trim(),
                MaxLadestromA: maxStromBox.Text.Trim(),
                TempSommerC: tempSommerBox.Text.Trim(),
                TempWinterC: tempWinterBox.Text.Trim(),
                Standort: standortBox.Text.Trim(),
                Anmerkungen: anmerkungenBox.Text.Trim(),
                Einwilligung: CleanCombo(einwilligungBox)
            );
        }

        private async Task RunAsync(string[] commands, string mode)
        {
            string port = portBox.Text;
            if (string.IsNullOrEmpty(port) || port == NoPort) return;

            DatenblattSnapshot sheet = ReadDatenblattFromUi();
            if (mode == "voll")
            {
                var missing = new List<string>();
                if (string.IsNullOrEmpty(sheet.Zustand)) missing.Add("• Zustand");
                if (string.IsNullOrEmpty(sheet.Aufgeblaeht)) missing.Add("• Aufgebläht");
                if (string.IsNullOrEmpty(sheet.Einwilligung)) missing.Add("• Anonymisierte Verwendung erlaubt");

                if (missing.Count > 0)
                {
                    MessageBox.Show(
                        "Bitte fülle vor dem vollständigen Auslesen mindestens die Pflichtfelder (*) im Datenblatt aus:\n\n" +
                        string.Join("\n", missing),
                        "Pflichtfelder fehlen",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    tabs.SelectedTab = sheetTab;
                    return;
                }
            }

            tabs.SelectedTab = consoleTab;
            SetBusy(true);
            outputBox.Clear();
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            int akkuNr = (int)akkuNrBox.Value;

            var log = new Progress<string>(text => outputBox.AppendText(text));
            var status = new Progress<string>(text => statusLabel.Text = text);

            try
            {
                string folder = await Task.Run(() => ReadAll(port, commands, mode, akkuNr, sheet, log, status, token), token);
                _lastFolder = folder;
                folderButton.Enabled = true;
                outputBox.AppendText(
                    $"\r\n--- AUSLESEN BEENDET ---\r\n" +
                    $"Gespeichert in:      {folder}\r\n" +
                    $"ZIP zum Verschicken: {folder}.zip\r\n" +
                    $"Einsendung an:       {ContactEmail}\r\n");
                statusLabel.Text = $"Fertig. ZIP-Datei erstellt – bitte senden an {ContactEmail}";
            }
            catch (OperationCanceledException)
            {
                outputBox.AppendText("\r\n--- ABGEBROCHEN ---\r\n");
                statusLabel.Text = "Abgebrochen. Bereits gelesene Befehle wurden gespeichert.";
            }
            catch (Exception ex)
            {
                outputBox.AppendText("\r\nFEHLER: " + ex.Message + "\r\n");
                statusLabel.Text = "Fehler.";
            }
            finally
            {
                _cts.Dispose();
                _cts = null;
                SetBusy(false);
            }
        }

        private static string ReadAll(string port, string[] commands, string mode, int akkuNr,
                                      DatenblattSnapshot sheet,
                                      IProgress<string> log, IProgress<string> status, CancellationToken token)
        {
            string baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PylontechInspector");
            string folder = Path.Combine(baseDir, $"{DateTime.Now:yyyyMMdd_HHmmss}_Akku{akkuNr}_{mode}");
            Directory.CreateDirectory(folder);

            string sheetText = sheet.FormatText();
            File.WriteAllText(Path.Combine(folder, "00_datenblatt.txt"), sheetText);

            var combined = new StringBuilder();
            combined.AppendLine($"Pylontech Inspector v{ToolVersion} - Modus: {mode}");
            combined.AppendLine($"Zeitpunkt: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            combined.AppendLine($"Port: {port}, Akku-Nr.: {akkuNr}");
            combined.AppendLine($"Einsendung an: {ContactEmail}");
            combined.AppendLine().AppendLine("===== datenblatt =====").AppendLine(sheetText);

            string? serial = null;
            string? statOutput = null;
            int dataEventCount = 0;

            using (var client = new PylontechClient(port))
            {
                log.Report($"Verbinde mit {port}...\r\n");
                client.Connect();

                for (int i = 0; i < commands.Length; i++)
                {
                    token.ThrowIfCancellationRequested();
                    string cmd = commands[i];
                    string step = $"Befehl {i + 1}/{commands.Length}: {cmd}";
                    bool big = cmd.StartsWith("data") || cmd == "log";

                    status.Report(step + " ...");
                    log.Report($"\r\n--- Sende Befehl: {cmd} ---\r\n");

                    string result = client.SendCommand(cmd,
                        idleTimeout: TimeSpan.FromSeconds(big ? 8 : 3),
                        maxDuration: TimeSpan.FromMinutes(big ? 30 : 2),
                        token: token,
                        onProgress: chars => status.Report($"{step} – {chars / 1024} KB empfangen"));

                    File.WriteAllText(Path.Combine(folder, $"{i + 1:00}_{SafeName(cmd)}.txt"), result);
                    combined.AppendLine().AppendLine($"===== {cmd} =====").AppendLine(result);

                    if (cmd == "info") serial ??= ExtractSerial(result);
                    if (cmd == "stat")
                    {
                        statOutput = result;
                        dataEventCount = ExtractInt(result, @"Data Items\s*:\s*(\d+)");
                    }

                    log.Report(Preview(result) + "\r\n");
                }

                // Im Voll-Modus alle einzelnen Event-Details (inkl. Einzelzellen) auslesen
                if (mode == "voll")
                {
                    int fileIdx = commands.Length + 1;
                    ReadIndexedSeries(client, "data event", "Event-Details", dataEventCount,
                        folder, $"{fileIdx:00}_data_event_alle.txt", combined, log, status, token);
                }
            }

            // Kurze Plausibilitaetspruefung zwischen Datenblatt und stat-Log
            if (statOutput != null)
            {
                int batOv = ExtractInt(statOutput, @"Bat OV Times\s*:\s*(\d+)");
                int batHv = ExtractInt(statOutput, @"Bat HV Times\s*:\s*(\d+)");
                int pwrOv = ExtractInt(statOutput, @"Pwr OV Times\s*:\s*(\d+)");
                int pwrHv = ExtractInt(statOutput, @"Pwr HV Times\s*:\s*(\d+)");
                int totalHvOv = batOv + batHv + pwrOv + pwrHv;

                if (sheet.Zustand == "unauffällig" && totalHvOv > 0)
                {
                    log.Report($"\r\n[Hinweis] Im Datenblatt steht 'unauffällig', im Log sind jedoch {totalHvOv} HV/OV-Ereignisse verzeichnet (kann auch aus früherem Betrieb stammen).\r\n");
                }
            }

            File.WriteAllText(Path.Combine(folder, "gesamt.txt"), combined.ToString());

            if (serial != null)
            {
                string renamed = folder + "_" + SafeName(serial);
                if (!Directory.Exists(renamed))
                {
                    Directory.Move(folder, renamed);
                    folder = renamed;
                }
            }

            string zip = folder + ".zip";
            if (File.Exists(zip)) File.Delete(zip);
            ZipFile.CreateFromDirectory(folder, zip);
            return folder;
        }

        private static void ReadIndexedSeries(PylontechClient client, string baseCmd, string label, int count,
                                              string folder, string fileName, StringBuilder combined,
                                              IProgress<string> log, IProgress<string> status, CancellationToken token)
        {
            var sb = new StringBuilder();

            if (count > 0)
            {
                log.Report($"\r\n--- Lese alle {count} {label} einzeln ({baseCmd} 0..{count - 1}) ---\r\n");
                for (int idx = 0; idx < count; idx++)
                {
                    token.ThrowIfCancellationRequested();
                    string cmd = $"{baseCmd} {idx}";
                    status.Report($"{label} {idx + 1}/{count} ({cmd}) – {sb.Length / 1024} KB");

                    string res = client.SendCommand(cmd,
                        idleTimeout: TimeSpan.FromSeconds(3),
                        maxDuration: TimeSpan.FromSeconds(30),
                        token: token);

                    sb.AppendLine($"--- {cmd} ---").AppendLine(res);
                }
            }
            else
            {
                status.Report($"Lese {baseCmd} ...");
                string res = client.SendCommand(baseCmd,
                    idleTimeout: TimeSpan.FromSeconds(5),
                    maxDuration: TimeSpan.FromMinutes(2),
                    token: token);
                sb.AppendLine(res);
            }

            string text = sb.ToString();
            File.WriteAllText(Path.Combine(folder, fileName), text);
            combined.AppendLine().AppendLine($"===== {baseCmd} (alle) =====").AppendLine(text);
            log.Report(Preview(text) + "\r\n");
        }

        private static string Preview(string text)
        {
            if (text.Length <= UiPreviewChars) return text;
            return text.Substring(0, UiPreviewChars) +
                   $"\r\n[... gekürzt: {text.Length / 1024} KB insgesamt, vollständig in der Datei gespeichert ...]";
        }

        private static string? ExtractSerial(string info)
        {
            Match m = Regex.Match(info, @"Barcode\s*:\s*(\S+)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }

        private static int ExtractInt(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            return m.Success && int.TryParse(m.Groups[1].Value, out int val) ? val : 0;
        }

        private static string SafeName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Replace(' ', '_');
        }

        private void SetBusy(bool busy)
        {
            quickButton.Enabled = !busy;
            fullButton.Enabled = !busy;
            portBox.Enabled = !busy;
            akkuNrBox.Enabled = !busy;
            cancelButton.Enabled = busy;
        }

        private void OpenFolder()
        {
            if (_lastFolder == null || !Directory.Exists(_lastFolder)) return;
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_lastFolder}\"") { UseShellExecute = true });
        }

        private sealed record DatenblattSnapshot(
            string Modell,
            string Baujahr,
            string Kaufzustand,
            string StackAnzahl,
            string StackPosition,
            string Nutzung,
            string Zustand,
            string Aufgeblaeht,
            string AufgeblaehtSeit,
            string Auffaelligkeiten,
            string Beschreibung,
            string Wechselrichter,
            string BmsAktiv,
            string BmsSeit,
            string BmsVerbindung,
            string AbsorptionV,
            string FloatV,
            string MaxLadestromA,
            string TempSommerC,
            string TempWinterC,
            string Standort,
            string Anmerkungen,
            string Einwilligung)
        {
            public string FormatText()
            {
                static string Val(string s) => string.IsNullOrWhiteSpace(s)
                    ? "-"
                    : s.Replace("\r\n", " / ").Replace("\n", " / ");

                var sb = new StringBuilder();
                sb.AppendLine($"Datenblatt-Version: {DatenblattVersion}");
                sb.AppendLine($"Tool-Version: {ToolVersion}");
                sb.AppendLine($"Modell: {Val(Modell)}");
                sb.AppendLine($"Baujahr_Inbetriebnahme: {Val(Baujahr)}");
                sb.AppendLine($"Kaufzustand: {Val(Kaufzustand)}");
                sb.AppendLine($"Stack_Anzahl: {Val(StackAnzahl)}");
                sb.AppendLine($"Stack_Position: {Val(StackPosition)}");
                sb.AppendLine($"Nutzung: {Val(Nutzung)}");
                sb.AppendLine($"Zustand: {Val(Zustand)}");
                sb.AppendLine($"Aufgeblaeht: {Val(Aufgeblaeht)}");
                sb.AppendLine($"Aufgeblaeht_Seit: {Val(AufgeblaehtSeit)}");
                sb.AppendLine($"Auffaelligkeit: {Val(Auffaelligkeiten)}");
                sb.AppendLine($"Beschreibung: {Val(Beschreibung)}");
                sb.AppendLine($"Wechselrichter: {Val(Wechselrichter)}");
                sb.AppendLine($"BMS_Steuerung: {Val(BmsAktiv)}");
                sb.AppendLine($"BMS_Seit: {Val(BmsSeit)}");
                sb.AppendLine($"BMS_Verbindung: {Val(BmsVerbindung)}");
                sb.AppendLine($"Ladeschlussspannung_Absorption_V: {Val(AbsorptionV)}");
                sb.AppendLine($"Float_Spannung_V: {Val(FloatV)}");
                sb.AppendLine($"Max_Ladestrom_A: {Val(MaxLadestromA)}");
                sb.AppendLine($"Umgebungstemperatur_Sommer_C: {Val(TempSommerC)}");
                sb.AppendLine($"Umgebungstemperatur_Winter_C: {Val(TempWinterC)}");
                sb.AppendLine($"Standort: {Val(Standort)}");
                sb.AppendLine($"Anmerkungen: {Val(Anmerkungen)}");
                sb.AppendLine($"Anonymisierte_Verwendung_Erlaubt: {Val(Einwilligung)}");
                return sb.ToString();
            }
        }
    }
}
