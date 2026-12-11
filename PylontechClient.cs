using System;
using System.IO.Ports;
using System.Text;
using System.Threading;

namespace PylontechInspector
{
    public class PylontechClient : IDisposable
    {
        private readonly SerialPort _port;

        // Pylontech-Konsolen erwarten fuer Befehle und "Press [Enter] to be continued"
        // ein einzelnes Carriage Return ("\r"). Bei "\n" bricht das Weiterblaettern ab.
        private const string Enter = "\r";

        // Texte, mit denen die Konsole lange Ausgaben seitenweise anhaelt.
        private static readonly string[] PagingMarkers = { "Press [Enter]", "be continued" };

        public PylontechClient(string portName)
        {
            _port = new SerialPort(portName, 115200, Parity.None, 8, StopBits.One)
            {
                ReadTimeout = 1500,
                WriteTimeout = 1500,
                Encoding = Encoding.ASCII
            };
        }

        public void Connect()
        {
            if (!_port.IsOpen) _port.Open();
        }

        public void Disconnect()
        {
            if (_port.IsOpen) _port.Close();
        }

        public void Dispose()
        {
            Disconnect();
            _port.Dispose();
        }

        /// <summary>
        /// Sendet einen Befehl und liest, bis der Prompt "pylon>" kommt oder
        /// fuer idleTimeout keine Daten mehr eintreffen. Seitenumbrueche werden
        /// automatisch mit Enter ("\r") bestaetigt.
        /// </summary>
        public string SendCommand(string command, TimeSpan idleTimeout, TimeSpan maxDuration,
                                  CancellationToken token, Action<int>? onProgress = null)
        {
            if (!_port.IsOpen) throw new InvalidOperationException("Port nicht offen.");

            _port.DiscardInBuffer();
            _port.Write(command + Enter);

            var sb = new StringBuilder();
            DateTime start = DateTime.UtcNow;
            DateTime lastData = start;
            int scanPos = 0;
            bool promptSeen = false;

            while (true)
            {
                token.ThrowIfCancellationRequested();

                if (_port.BytesToRead > 0)
                {
                    sb.Append(_port.ReadExisting());
                    lastData = DateTime.UtcNow;
                    onProgress?.Invoke(sb.Length);

                    if (ContainsPaging(sb, scanPos))
                    {
                        scanPos = sb.Length;
                        Thread.Sleep(50);
                        _port.Write(Enter);
                    }
                    else
                    {
                        // Nur das Ende neu durchsuchen, damit grosse Ausgaben nicht bremsen
                        scanPos = Math.Max(scanPos, sb.Length - 64);
                    }

                    promptSeen = EndsWithPrompt(sb);
                }
                else
                {
                    double quietMs = (DateTime.UtcNow - lastData).TotalMilliseconds;
                    if (promptSeen && quietMs > 400) break;
                    if (quietMs > idleTimeout.TotalMilliseconds) break;
                    Thread.Sleep(30);
                }

                if (DateTime.UtcNow - start > maxDuration)
                {
                    sb.Append("\r\n[ABBRUCH: Zeitlimit fuer diesen Befehl erreicht]\r\n");
                    break;
                }
            }

            if (sb.Length == 0) return "Keine Antwort vom Akku erhalten.";
            return sb.ToString();
        }

        private static bool ContainsPaging(StringBuilder sb, int from)
        {
            if (from >= sb.Length) return false;
            string tail = sb.ToString(from, sb.Length - from);
            foreach (string marker in PagingMarkers)
                if (tail.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static bool EndsWithPrompt(StringBuilder sb)
        {
            int len = Math.Min(30, sb.Length);
            string end = sb.ToString(sb.Length - len, len).TrimEnd();
            return end.EndsWith(">") && end.IndexOf("pylon", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
