using System;
using System.IO;
using System.Threading;

namespace Modularis.MCP.Shared
{
    /// <summary>
    /// Modularis Desktop ile eklenti arasındaki küçük kontrol kanalı (dosya tabanlı).
    /// Eklenti %LOCALAPPDATA%\Modularis\MCP\control\{product}-{pid}.state dosyasına durumunu yazar;
    /// Desktop {product}-{pid}.cmd dosyasına "connect" veya "disconnect" yazar. Gizli bilgi içermez.
    /// </summary>
    internal sealed class DesktopControlChannel : IDisposable
    {
        private readonly string _product;
        private readonly Action _connect;
        private readonly Action _disconnect;
        private readonly Func<bool> _isConnected;
        private readonly int _pid = System.Diagnostics.Process.GetCurrentProcess().Id;
        private Timer _timer;
        private int _busy;
        private string _lastState;
        private readonly SynchronizationContext _context = SynchronizationContext.Current;

        public DesktopControlChannel(string product, Action connect, Action disconnect, Func<bool> isConnected)
        {
            _product = product;
            _connect = connect;
            _disconnect = disconnect;
            _isConnected = isConnected;
        }

        public static string Directory_ => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Modularis", "MCP", "control");

        /// <summary>Varsayılan açık; Desktop "autoconnect.off" dosyası ile kapatabilir.</summary>
        public static bool AutoConnectEnabled
        {
            get
            {
                try { return !File.Exists(Path.Combine(Directory_, "autoconnect.off")); }
                catch { return true; }
            }
        }

        public void Start()
        {
            try { System.IO.Directory.CreateDirectory(Directory_); } catch { }
            _timer = new Timer(_ => Tick(), null, 500, 1000);
        }

        private string Prefix => Path.Combine(Directory_, _product + "-" + _pid);

        private void Tick()
        {
            if (Interlocked.Exchange(ref _busy, 1) == 1) return;
            try
            {
                var cmdPath = Prefix + ".cmd";
                if (File.Exists(cmdPath))
                {
                    string cmd;
                    try { cmd = File.ReadAllText(cmdPath).Trim().ToLowerInvariant(); File.Delete(cmdPath); }
                    catch { cmd = string.Empty; }
                    if (cmd == "connect") Run(() => { if (!_isConnected()) _connect(); });
                    else if (cmd == "disconnect") Run(() => { if (_isConnected()) _disconnect(); });
                }
                WriteState();
            }
            catch { }
            finally { Interlocked.Exchange(ref _busy, 0); }
        }

        private void Run(Action action)
        {
            Action safe = () => { try { action(); } catch { } };
            if (_context != null) _context.Post(_ => safe(), null); else safe();
        }

        private void WriteState()
        {
            var state = _isConnected() ? "connected" : "disconnected";
            var path = Prefix + ".state";
            if (state == _lastState && File.Exists(path)) return;
            File.WriteAllText(path, state);
            _lastState = state;
        }

        public void Dispose()
        {
            try { _timer?.Dispose(); } catch { }
            _timer = null;
            try { File.Delete(Prefix + ".state"); File.Delete(Prefix + ".cmd"); } catch { }
        }
    }
}
