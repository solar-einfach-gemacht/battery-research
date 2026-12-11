using System;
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
        private const string NoPort = "Kein Port gefunden";
        private const int UiPreviewChars = 4000;

        // Schnell-Check wie bisher
        private static readonly string[] QuickCommands = { "stat", "log" };

        // Vollstaendiges Auslesen:
        // - Basisbefehle + datalist (mit Parameter "item")
        // - zusaetzlich werden im Voll-Modus alle einzelnen Event- und History-Datensaetze
        //   anhand von "Data Items" und "HisData Items" aus "stat" einzeln abgefragt.
        private static readonly string[] FullCommands =
            { "help", "info", "stat", "log", "soh", "bat", "pwr", "datalist event item", "datalist history item" };

        private readonly ComboBox portBox;
        private readonly NumericUpDown akkuNrBox;
        private readonly Button quickButton;
        private readonly Button fullButton;
        private readonly Button cancelButton;
        private readonly Button folderButton;
        private readonly Label statusLabel;
        private readonly TextBox outputBox;

        private CancellationTokenSource? _cts;
        private string? _lastFolder;

        public Form1()
        {
            Text = "Pylontech Inspector - Rohdaten Scanner";
            Size = new Size(900, 650);
            BackColor = Color.FromArgb(240, 240, 240);
            StartPosition = FormStartPosition.CenterScreen;

            var uiFont = new Font("Segoe UI", 10);
            var boldFont = new Font("Segoe UI", 10, FontStyle.Bold);

            var topPanel = new Panel { Dock = DockStyle.Top, Height = 100, Padding = new Padding(10) };

            portBox = new ComboBox { Width = 150, Location = new Point(10, 12), Font = uiFont, DropDownStyle = ComboBoxStyle.DropDownList };
            portBox.DropDown += (s, e) => LoadPorts();
            LoadPorts();

            var akkuLabel = new Label { Text = "Akku-Nr.:", Location = new Point(175, 16), AutoSize = true, Font = uiFont };
            akkuNrBox = new NumericUpDown { Minimum = 1, Maximum = 16, Value = 1, Width = 55, Location = new Point(245, 12), Font = uiFont };

            var infoButton = MakeButton("ℹ️ Info / Legende", new Point(320, 10), 160, Color.DarkGray, boldFont);
            infoButton.Click += (s, e) => new InfoForm().ShowDialog();

            quickButton = MakeButton("Schnell-Check", new Point(10, 55), 160, Color.SteelBlue, boldFont);
            quickButton.Click += async (s, e) => await RunAsync(QuickCommands, "schnell");

            fullButton = MakeButton("Vollständig auslesen", new Point(180, 55), 200, Color.DarkGreen, boldFont);
            fullButton.Click += async (s, e) => await RunAsync(FullCommands, "voll");

            cancelButton = MakeButton("Abbrechen", new Point(390, 55), 120, Color.Firebrick, boldFont);
            cancelButton.Enabled = false;
            cancelButton.Click += (s, e) => _cts?.Cancel();

            folderButton = MakeButton("Ordner öffnen", new Point(520, 55), 140, Color.DimGray, boldFont);
            folderButton.Enabled = false;
            folderButton.Click += (s, e) => OpenFolder();

            topPanel.Controls.AddRange(new Control[]
                { portBox, akkuLabel, akkuNrBox, infoButton, quickButton, fullButton, cancelButton, folderButton });

            statusLabel = new Label
            {
                Dock = DockStyle.Bottom, Height = 26, Text = "Bereit.", Font = uiFont,
                TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(8, 0, 0, 0)
            };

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

            Controls.Add(outputBox);
            Controls.Add(statusLabel);
            Controls.Add(topPanel);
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

        private async Task RunAsync(string[] commands, string mode)
        {
            string port = portBox.Text;
            if (string.IsNullOrEmpty(port) || port == NoPort) return;

            SetBusy(true);
            outputBox.Clear();
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            int akkuNr = (int)akkuNrBox.Value;

            var log = new Progress<string>(text => outputBox.AppendText(text));
            var status = new Progress<string>(text => statusLabel.Text = text);

            try
            {
                string folder = await Task.Run(() => ReadAll(port, commands, mode, akkuNr, log, status, token), token);
                _lastFolder = folder;
                folderButton.Enabled = true;
                outputBox.AppendText($"\r\n--- AUSLESEN BEENDET ---\r\nGespeichert in: {folder}\r\nZIP zum Verschicken: {folder}.zip\r\n");
                statusLabel.Text = "Fertig.";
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
                                      IProgress<string> log, IProgress<string> status, CancellationToken token)
        {
            string baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PylontechInspector");
            string folder = Path.Combine(baseDir, $"{DateTime.Now:yyyyMMdd_HHmmss}_Akku{akkuNr}_{mode}");
            Directory.CreateDirectory(folder);

            var combined = new StringBuilder();
            combined.AppendLine($"Pylontech Inspector - Modus: {mode}");
            combined.AppendLine($"Zeitpunkt: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            combined.AppendLine($"Port: {port}, Akku-Nr.: {akkuNr}");
            string? serial = null;
            int dataEventCount = 0;
            int dataHistoryCount = 0;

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
                        dataEventCount = ExtractInt(result, @"Data Items\s*:\s*(\d+)");
                        dataHistoryCount = ExtractInt(result, @"HisData Items\s*:\s*(\d+)");
                    }

                    log.Report(Preview(result) + "\r\n");
                }

                // Im Voll-Modus alle einzelnen Event- und History-Datensaetze (inkl. Einzelzellen) auslesen
                if (mode == "voll")
                {
                    int fileIdx = commands.Length + 1;

                    ReadIndexedSeries(client, "data event", "Event-Details", dataEventCount,
                        folder, $"{fileIdx:00}_data_event_alle.txt", combined, log, status, token);
                    fileIdx++;

                    ReadIndexedSeries(client, "data history", "History-Details", dataHistoryCount,
                        folder, $"{fileIdx:00}_data_history_alle.txt", combined, log, status, token);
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
    }
}
