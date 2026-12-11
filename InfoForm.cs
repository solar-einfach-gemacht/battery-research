using System.Drawing;
using System.Windows.Forms;

namespace PylontechInspector
{
    // --- INFO-FENSTER MIT PRÄZISIERTER TABELLE ---
    public class InfoForm : Form
    {
        public InfoForm()
        {
            this.Text = "Legende: Pylontech Daten-Felder";
            this.Size = new Size(850, 550);
            this.StartPosition = FormStartPosition.CenterParent;

            DataGridView grid = new DataGridView();
            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.RowHeadersVisible = false;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            grid.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.Font = new Font("Segoe UI", 10);
            grid.BackgroundColor = Color.White;
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(240, 240, 240);

            grid.Columns.Add("Feld", "Feld");
            grid.Columns.Add("Bedeutung", "Bedeutung");
            grid.Columns[0].FillWeight = 30;
            grid.Columns[0].DefaultCellStyle.Font = new Font("Segoe UI", 10, FontStyle.Bold);
            grid.Columns[1].FillWeight = 70;

            // Präzisierte Daten (Fokus auf Zellspannung vs. Gesamtspannung)
            grid.Rows.Add("Device address", "Adresse des Batteriemoduls im Verbund (1–16).");
            grid.Rows.Add("Data Items", "Anzahl der aktuellen Datensätze (interner Zähler).");
            grid.Rows.Add("HisData Items", "Anzahl der gespeicherten Historieneinträge.");
            grid.Rows.Add("Charge Cnt.", "Geladene Kapazität (interner Zähler).");
            grid.Rows.Add("Discharge Cnt.", "Entladene Kapazität (interner Zähler).");
            grid.Rows.Add("Charge Times", "Anzahl der Ladevorgänge.");
            grid.Rows.Add("Status Cnt.", "Anzahl gespeicherter Statusdatensätze.");
            grid.Rows.Add("Idle Times", "Anzahl der Leerlaufphasen.");
            grid.Rows.Add("COC Times", "Charge Over Current – Anzahl Überstrom beim Laden.");
            grid.Rows.Add("COC2 Times", "Zweite Stufe Charge Over Current.");
            grid.Rows.Add("DOC Times", "Discharge Over Current – Anzahl Überstrom beim Entladen.");
            grid.Rows.Add("DOC2 Times", "Zweite Stufe Discharge Over Current.");
            grid.Rows.Add("COCA Times", "Charge Over Current Alarm.");
            grid.Rows.Add("DOCA Times", "Discharge Over Current Alarm.");
            grid.Rows.Add("SC Times", "Short Circuit – Kurzschlussereignisse.");
            
            // --- BAT (Zellen) ---
            grid.Rows.Add("Bat OV Times", "Battery Over Voltage – ZELL-Spannung zu hoch (mind. 1 Einzelzelle).");
            grid.Rows.Add("Bat HV Times", "Battery High Voltage – hohe ZELL-Spannung (Warnstufe).");
            grid.Rows.Add("Bat LV Times", "Battery Low Voltage – niedrige ZELL-Spannung (Warnstufe).");
            grid.Rows.Add("Bat UV Times", "Battery Under Voltage – ZELL-Unterspannung (mind. 1 Einzelzelle).");
            grid.Rows.Add("Bat SLP Times", "Battery Sleep – Schlafmodus-Ereignisse.");
            
            // --- PWR (Gesamt) ---
            grid.Rows.Add("Pwr OV Times", "Power Over Voltage – GESAMT-Spannung des Akkus (Pole/Bus) zu hoch.");
            grid.Rows.Add("Pwr HV Times", "Power High Voltage – hohe GESAMT-Spannung (Warnstufe).");
            grid.Rows.Add("Pwr LV Times", "Power Low Voltage – niedrige GESAMT-Spannung (Warnstufe).");
            grid.Rows.Add("Pwr UV Times", "Power Under Voltage – GESAMT-Unterspannung des Akkus.");
            grid.Rows.Add("Pwr SLP Times", "Power Sleep – Schlafmodus.");
            
            grid.Rows.Add("COT Times", "Charge Over Temperature – Laden bei zu hoher Temperatur.");
            grid.Rows.Add("CUT Times", "Charge Under Temperature – Laden bei zu niedriger Temperatur.");
            grid.Rows.Add("DOT Times", "Discharge Over Temperature – Entladen bei zu hoher Temperatur.");
            grid.Rows.Add("DUT Times", "Discharge Under Temperature – Entladen bei zu niedriger Temperatur.");
            grid.Rows.Add("CHT Times", "Charge High Temperature – hohe Ladetemperatur (Warnstufe).");
            grid.Rows.Add("CLT Times", "Charge Low Temperature – niedrige Ladetemperatur (Warnstufe).");
            grid.Rows.Add("DHT Times", "Discharge High Temperature – hohe Entladetemperatur.");
            grid.Rows.Add("DLT Times", "Discharge Low Temperature – niedrige Entladetemperatur.");
            grid.Rows.Add("Shut Times", "Anzahl Abschaltungen (Notaus durch BMS).");
            grid.Rows.Add("Reset Times", "Anzahl Neustarts/Resets des BMS.");
            grid.Rows.Add("RV Times", "Bedeutung derzeit nicht sicher dokumentiert.");
            grid.Rows.Add("Input OV Times", "Eingangs-Überspannung.");
            grid.Rows.Add("SOH Times", "SOH-bezogene Ereignisse.");
            grid.Rows.Add("BMICERR Times", "Fehler des Batterie-Monitor-ICs (Hardware-Fehler intern).");
            grid.Rows.Add("CYCLE Times", "Anzahl der vollständigen Ladezyklen.");
            grid.Rows.Add("SOH", "State of Health (vom BMS berechneter Gesundheitszustand in %).");
            grid.Rows.Add("Pwr Percent", "Aktueller Ladezustand (SOC) in Prozent.");
            grid.Rows.Add("Pwr Coulomb", "Coulomb Counter (integrierte Ladungsmenge).");
            grid.Rows.Add("Dsg Cap", "Entladene Kapazität.");
            grid.Rows.Add("HT@0.5C Cnt", "Zähler für Betrieb über hoher Temperatur bei starker Last (≥0,5C).");
            grid.Rows.Add("LT@0.5C Cnt", "Zähler für Betrieb unter niedriger Temperatur bei starker Last (≥0,5C).");
            grid.Rows.Add("HT Cnt", "Zähler hohe Temperatur.");
            grid.Rows.Add("LT Cnt", "Zähler niedrige Temperatur.");
            grid.Rows.Add("LV Cnt", "Zähler Niederspannung.");
            grid.Rows.Add("LifeWarn Times", "Anzahl der Lebensdauer-Warnungen.");
            grid.Rows.Add("LifeAlarm Times", "Anzahl der Lebensdauer-Alarme.");

            this.Controls.Add(grid);
        }
    }
}