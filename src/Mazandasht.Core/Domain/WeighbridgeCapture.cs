using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Mazandasht.Core.Domain
{
    public enum WeighbridgeEntryMode { Direct = 1, Indirect = 2 }
    public enum WeighbridgeReadingKind { Loaded = 1, Empty = 2, Single = 3 }
    public enum WeighbridgeReadingSource { Hardware = 1, Manual = 2, Imported = 3 }
    public enum WeighbridgeDeviceState { Stopped = 0, Listening = 1, Connected = 2, Stable = 3, Unstable = 4, Fault = 5 }

    public sealed class WeighbridgeCapture
    {
        public WeighbridgeEntryMode Mode { get; set; }
        public WeighbridgeReadingKind ReadingKind { get; set; }
        public WeighbridgeReadingSource Source { get; set; }
        public int PartyId { get; set; }
        public decimal WeightKg { get; set; }
        public int BasketCount { get; set; }
        public string Description { get; set; }
        public string PlateNumber { get; set; }
        public int? DriverPartyId { get; set; }
        public int? VehicleId { get; set; }
        public string DeviceCode { get; set; }
        public DateTime CapturedAt { get; set; }
        public bool IsStable { get; set; }

        public void Validate()
        {
            if (PartyId <= 0) throw new ArgumentException("A valid party is required.");
            if (WeightKg < 0m) throw new ArgumentOutOfRangeException(nameof(WeightKg));
            if (BasketCount < 0) throw new ArgumentOutOfRangeException(nameof(BasketCount));
            if (!Enum.IsDefined(typeof(WeighbridgeReadingSource), Source))
                throw new ArgumentOutOfRangeException(nameof(Source));
            if (!IsStable && Source == WeighbridgeReadingSource.Hardware)
                throw new InvalidOperationException("Unstable hardware readings cannot be committed as final captures.");

            if (Mode == WeighbridgeEntryMode.Indirect)
            {
                if (!string.IsNullOrWhiteSpace(PlateNumber) || DriverPartyId.HasValue || VehicleId.HasValue)
                    throw new InvalidOperationException("Indirect capture must not contain direct vehicle/driver fields.");
                if (ReadingKind != WeighbridgeReadingKind.Single)
                    throw new InvalidOperationException("Indirect capture is a single weight entry.");
                return;
            }

            if (Mode != WeighbridgeEntryMode.Direct)
                throw new ArgumentOutOfRangeException(nameof(Mode));
            if (string.IsNullOrWhiteSpace(PlateNumber))
                throw new ArgumentException("Vehicle plate is required for direct capture.");
            if (ReadingKind != WeighbridgeReadingKind.Loaded && ReadingKind != WeighbridgeReadingKind.Empty)
                throw new InvalidOperationException("Direct mode requires a loaded or empty reading.");
        }
    }

    public static class WeighbridgePairMath
    {
        public static decimal CalculateNet(decimal loadedKg, decimal emptyKg)
        {
            if (loadedKg < 0m) throw new ArgumentOutOfRangeException(nameof(loadedKg));
            if (emptyKg < 0m) throw new ArgumentOutOfRangeException(nameof(emptyKg));
            if (loadedKg < emptyKg) throw new ArgumentException("Loaded weight must be greater than or equal to empty weight.");
            return loadedKg - emptyKg;
        }

        public static void ValidatePair(string loadedPlate, string emptyPlate, int loadedPartyId, int emptyPartyId)
        {
            if (string.IsNullOrWhiteSpace(loadedPlate) || string.IsNullOrWhiteSpace(emptyPlate))
                throw new ArgumentException("Both readings must have a vehicle plate.");
            if (!string.Equals(NormalizePlate(loadedPlate), NormalizePlate(emptyPlate), StringComparison.Ordinal))
                throw new InvalidOperationException("The loaded and empty readings belong to different vehicles.");
            if (loadedPartyId > 0 && emptyPartyId > 0 && loadedPartyId != emptyPartyId)
                throw new InvalidOperationException("The party on the paired readings does not match.");
        }

        public static string NormalizePlate(string plate)
        {
            if (plate == null) return string.Empty;
            return Regex.Replace(plate.Trim().ToUpperInvariant(), @"[\s\-]", string.Empty);
        }
    }

    public sealed class WeighbridgeProtocolProfile
    {
        public string RegexPattern { get; set; }
        public string WeightGroupName { get; set; }
        public string StableToken { get; set; }
        public string DecimalSeparator { get; set; }
        public decimal UnitMultiplierToKg { get; set; }
        public string EncodingName { get; set; }
        public int StableSamples { get; set; }
        public decimal StableToleranceKg { get; set; }

        public bool TryParse(string line, out decimal weightKg, out bool stable)
        {
            weightKg = 0m;
            stable = false;
            if (string.IsNullOrWhiteSpace(line) || string.IsNullOrWhiteSpace(RegexPattern)) return false;
            Match match = Regex.Match(line, RegexPattern, RegexOptions.CultureInvariant);
            if (!match.Success) return false;
            string groupName = string.IsNullOrWhiteSpace(WeightGroupName) ? "weight" : WeightGroupName;
            Group group = match.Groups[groupName];
            if (!group.Success) return false;
            string raw = NormalizeDigits(group.Value.Trim());
            if (!string.IsNullOrWhiteSpace(DecimalSeparator) && DecimalSeparator != ".")
                raw = raw.Replace(DecimalSeparator, ".");
            decimal value;
            if (!decimal.TryParse(raw, NumberStyles.Number | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out value)) return false;
            decimal multiplier = UnitMultiplierToKg <= 0m ? 1m : UnitMultiplierToKg;
            weightKg = value * multiplier;
            stable = !string.IsNullOrEmpty(StableToken) &&
                line.IndexOf(StableToken, StringComparison.OrdinalIgnoreCase) >= 0;
            return weightKg >= 0m;
        }

        private static string NormalizeDigits(string value)
        {
            return value.Replace('۰','0').Replace('۱','1').Replace('۲','2').Replace('۳','3')
                .Replace('۴','4').Replace('۵','5').Replace('۶','6').Replace('۷','7')
                .Replace('۸','8').Replace('۹','9').Replace('٠','0').Replace('١','1')
                .Replace('٢','2').Replace('٣','3').Replace('٤','4').Replace('٥','5')
                .Replace('٦','6').Replace('٧','7').Replace('٨','8').Replace('٩','9');
        }
    }

    public sealed class WeighbridgeReadingEventArgs : EventArgs
    {
        public decimal WeightKg { get; private set; }
        public bool IsStable { get; private set; }
        public DateTime CapturedAt { get; private set; }
        public string RawLine { get; private set; }

        public WeighbridgeReadingEventArgs(decimal weightKg, bool isStable, DateTime capturedAt, string rawLine)
        {
            WeightKg = weightKg;
            IsStable = isStable;
            CapturedAt = capturedAt;
            RawLine = rawLine ?? string.Empty;
        }
    }

    public sealed class WeighbridgeFaultEventArgs : EventArgs
    {
        public string Message { get; private set; }
        public WeighbridgeFaultEventArgs(string message) { Message = message ?? string.Empty; }
    }

    public interface IWeighbridgeAdapter : IDisposable
    {
        event EventHandler<WeighbridgeReadingEventArgs> ReadingReceived;
        event EventHandler<WeighbridgeFaultEventArgs> Faulted;
        WeighbridgeDeviceState State { get; }
        DateTime? LastReadingAt { get; }
        void Start();
        void Stop();
    }
}