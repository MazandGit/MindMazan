using System;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Timers;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    /// <summary>
    /// Configurable serial line adapter. It only parses a protocol profile supplied by the owner;
    /// no scale-vendor protocol is assumed. The adapter retries after a connection fault.
    /// </summary>
    public sealed class SerialPortWeighbridgeAdapter : IWeighbridgeAdapter
    {
        private readonly SerialPort _port;
        private readonly WeighbridgeProtocolProfile _profile;
        private readonly Timer _retryTimer;
        private readonly object _sync = new object();
        private readonly StringBuilder _buffer = new StringBuilder();
        private bool _requested;
        private bool _disposed;
        private decimal? _lastWeight;
        private int _stableCount;

        public event EventHandler<WeighbridgeReadingEventArgs> ReadingReceived;
        public event EventHandler<WeighbridgeFaultEventArgs> Faulted;
        public WeighbridgeDeviceState State { get; private set; }
        public DateTime? LastReadingAt { get; private set; }

        public SerialPortWeighbridgeAdapter(string portName, int baudRate, Parity parity,
            int dataBits, StopBits stopBits, WeighbridgeProtocolProfile profile)
        {
            if (string.IsNullOrWhiteSpace(portName)) throw new ArgumentException("Serial port name is required.");
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            _profile = profile;
            _port = new SerialPort(portName, baudRate, parity, dataBits, stopBits);
            try { _port.Encoding = Encoding.GetEncoding(string.IsNullOrWhiteSpace(profile.EncodingName) ? "ASCII" : profile.EncodingName); }
            catch (ArgumentException) { _port.Encoding = Encoding.ASCII; }
            _port.ReadTimeout = 1000;
            _port.DataReceived += OnDataReceived;
            _retryTimer = new Timer(5000);
            _retryTimer.AutoReset = true;
            _retryTimer.Elapsed += OnRetry;
            State = WeighbridgeDeviceState.Stopped;
        }

        public void Start()
        {
            ThrowIfDisposed();
            _requested = true;
            TryOpen();
        }

        public void Stop()
        {
            _requested = false;
            _retryTimer.Stop();
            lock (_sync)
            {
                try { if (_port.IsOpen) _port.Close(); }
                catch (Exception ex) { RaiseFault(ex.Message); }
                State = WeighbridgeDeviceState.Stopped;
                _buffer.Length = 0;
                _lastWeight = null;
                _stableCount = 0;
            }
        }

        private void TryOpen()
        {
            if (!_requested || _disposed) return;
            lock (_sync)
            {
                try
                {
                    if (!_port.IsOpen) _port.Open();
                    State = WeighbridgeDeviceState.Listening;
                    _lastWeight = null;
                    _stableCount = 0;
                    _retryTimer.Stop();
                }
                catch (Exception ex)
                {
                    State = WeighbridgeDeviceState.Fault;
                    RaiseFault(ex.Message);
                    _retryTimer.Start();
                }
            }
        }

        private void OnRetry(object sender, ElapsedEventArgs e) { TryOpen(); }

        private void OnDataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                string incoming = _port.ReadExisting();
                if (string.IsNullOrEmpty(incoming)) return;
                lock (_sync)
                {
                    _buffer.Append(incoming);
                    string text = _buffer.ToString();
                    int cut;
                    while ((cut = FindLineBreak(text)) >= 0)
                    {
                        string line = text.Substring(0, cut).Trim();
                        int consumed = cut + 1;
                        if (text[cut] == '\r' && consumed < text.Length && text[consumed] == '\n') consumed++;
                        text = text.Substring(consumed);
                        ProcessLine(line);
                    }
                    _buffer.Length = 0;
                    _buffer.Append(text);
                }
            }
            catch (Exception ex)
            {
                State = WeighbridgeDeviceState.Fault;
                try { if (_port.IsOpen) _port.Close(); } catch { }
                RaiseFault(ex.Message);
                _retryTimer.Start();
            }
        }

        private static int FindLineBreak(string value)
        {
            int lf = value.IndexOf('\n');
            int cr = value.IndexOf('\r');
            if (lf < 0) return cr;
            if (cr < 0) return lf;
            return Math.Min(lf, cr);
        }

        private void ProcessLine(string line)
        {
            decimal weight;
            bool stable;
            if (!_profile.TryParse(line, out weight, out stable)) return;
            DateTime now = DateTime.Now;
            LastReadingAt = now;
            if (string.IsNullOrWhiteSpace(_profile.StableToken))
            {
                decimal tolerance = Math.Max(0m, _profile.StableToleranceKg);
                if (_lastWeight.HasValue && Math.Abs(weight - _lastWeight.Value) <= tolerance) _stableCount++;
                else _stableCount = 1;
                _lastWeight = weight;
                stable = _stableCount >= Math.Max(2, _profile.StableSamples);
            }
            else
            {
                _lastWeight = weight;
                _stableCount = 0;
            }
            State = stable ? WeighbridgeDeviceState.Stable : WeighbridgeDeviceState.Unstable;
            var handler = ReadingReceived;
            if (handler != null) handler(this, new WeighbridgeReadingEventArgs(weight, stable, now, line));
        }

        private void RaiseFault(string message)
        {
            var handler = Faulted;
            if (handler != null) handler(this, new WeighbridgeFaultEventArgs(message));
        }

        private void ThrowIfDisposed()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(SerialPortWeighbridgeAdapter));
        }

        public void Dispose()
        {
            if (_disposed) return;
            Stop();
            _disposed = true;
            _retryTimer.Dispose();
            _port.DataReceived -= OnDataReceived;
            _port.Dispose();
        }
    }
}