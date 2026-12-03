using System;
using System.IO.Ports;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    /// <summary>Owns the single application-wide weighbridge adapter instance.</summary>
    public static class WeighbridgeRuntime
    {
        private static readonly object Sync = new object();
        private static IWeighbridgeAdapter _adapter;
        private static WeighbridgeReadingEventArgs _latestReading;
        private static string _lastFault;

        public static event EventHandler<WeighbridgeReadingEventArgs> ReadingReceived;
        public static event EventHandler<WeighbridgeFaultEventArgs> Faulted;

        public static WeighbridgeDeviceState State
        {
            get { lock (Sync) return _adapter == null ? WeighbridgeDeviceState.Stopped : _adapter.State; }
        }

        public static string LastFault
        {
            get { lock (Sync) return _lastFault ?? ""; }
        }

        public static string StatusText
        {
            get
            {
                lock (Sync)
                {
                    if (!string.IsNullOrWhiteSpace(_lastFault)) return "خطای اتصال: " + _lastFault;
                    if (_adapter == null) return "دستگاه غیرفعال است؛ ورود دستی فعال است.";
                    if (_adapter.State == WeighbridgeDeviceState.Listening) return "پورت باز است؛ در انتظار داده باسکول.";
                    if (_adapter.State == WeighbridgeDeviceState.Stable) return "قرائت پایدار دریافت شد.";
                    if (_adapter.State == WeighbridgeDeviceState.Unstable) return "وزن در حال نوسان است.";
                    if (_adapter.State == WeighbridgeDeviceState.Fault) return "خطای ارتباط؛ تلاش مجدد فعال است.";
                    return _adapter.State.ToString();
                }
            }
        }

        public static WeighbridgeReadingEventArgs LatestReading
        {
            get { lock (Sync) return _latestReading; }
        }

        public static void Start()
        {
            Stop();
            WeighbridgeSettings settings;
            try { settings = WeighbridgeSettingsService.Load(); }
            catch (Exception ex) { SetFault(ex.Message); return; }
            if (!settings.Enabled) return;

            try
            {
                Parity parity;
                StopBits stopBits;
                if (!Enum.TryParse(settings.ParityName, true, out parity))
                    throw new ArgumentException("Parity پیکربندی‌شده معتبر نیست.");
                if (!Enum.TryParse(settings.StopBitsName, true, out stopBits))
                    throw new ArgumentException("StopBits پیکربندی‌شده معتبر نیست.");

                var adapter = new SerialPortWeighbridgeAdapter(
                    settings.PortName, settings.BaudRate, parity, settings.DataBits, stopBits, settings.CreateProfile());
                adapter.ReadingReceived += OnReadingReceived;
                adapter.Faulted += OnFaulted;
                lock (Sync)
                {
                    _adapter = adapter;
                    _lastFault = null;
                }
                adapter.Start();
            }
            catch (Exception ex) { SetFault(ex.Message); }
        }

        public static void Restart() { Start(); }

        public static bool TryGetFreshStableReading(out WeighbridgeReadingEventArgs reading)
        {
            lock (Sync)
            {
                reading = _latestReading;
                return reading != null && reading.IsStable &&
                    (DateTime.Now - reading.CapturedAt).TotalSeconds >= 0 &&
                    (DateTime.Now - reading.CapturedAt).TotalSeconds <= 3;
            }
        }

        public static void Stop()
        {
            IWeighbridgeAdapter adapter;
            lock (Sync)
            {
                adapter = _adapter;
                _adapter = null;
                _latestReading = null;
                _lastFault = null;
            }
            if (adapter == null) return;
            adapter.ReadingReceived -= OnReadingReceived;
            adapter.Faulted -= OnFaulted;
            adapter.Dispose();
        }

        private static void OnReadingReceived(object sender, WeighbridgeReadingEventArgs e)
        {
            lock (Sync)
            {
                _latestReading = e;
                _lastFault = null;
            }
            var handler = ReadingReceived;
            if (handler != null) handler(null, e);
        }

        private static void OnFaulted(object sender, WeighbridgeFaultEventArgs e)
        {
            SetFault(e.Message);
            var handler = Faulted;
            if (handler != null) handler(null, e);
        }

        private static void SetFault(string message)
        {
            lock (Sync) _lastFault = message ?? "Unknown error";
        }
    }
}