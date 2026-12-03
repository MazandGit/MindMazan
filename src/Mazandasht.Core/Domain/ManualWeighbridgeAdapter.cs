using System;

namespace Mazandasht.Core.Domain
{
    /// <summary>Local manual/test adapter. It never simulates a hardware connection.</summary>
    public sealed class ManualWeighbridgeAdapter : IWeighbridgeAdapter
    {
        public event EventHandler<WeighbridgeReadingEventArgs> ReadingReceived;
        public event EventHandler<WeighbridgeFaultEventArgs> Faulted;
        public WeighbridgeDeviceState State { get; private set; }
        public DateTime? LastReadingAt { get; private set; }

        public void Start() { State = WeighbridgeDeviceState.Listening; }
        public void Stop() { State = WeighbridgeDeviceState.Stopped; }

        public void SubmitManualWeight(decimal weightKg, DateTime capturedAt, string note)
        {
            if (State == WeighbridgeDeviceState.Stopped)
                throw new InvalidOperationException("Start the manual adapter before submitting a reading.");
            if (weightKg < 0m) throw new ArgumentOutOfRangeException(nameof(weightKg));
            LastReadingAt = capturedAt;
            State = WeighbridgeDeviceState.Stable;
            var handler = ReadingReceived;
            if (handler != null) handler(this, new WeighbridgeReadingEventArgs(weightKg, true, capturedAt, note));
        }

        public void ReportFault(string message)
        {
            State = WeighbridgeDeviceState.Fault;
            var handler = Faulted;
            if (handler != null) handler(this, new WeighbridgeFaultEventArgs(message));
        }

        public void Dispose() { Stop(); }
    }
}