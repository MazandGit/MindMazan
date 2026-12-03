using System;
using System.Data.SQLite;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.Text.RegularExpressions;
using Mazandasht.Core.Domain;

namespace Mazandasht.Desktop.Services
{
    public sealed class WeighbridgeSettings
    {
        public bool Enabled { get; set; }
        public string PortName { get; set; }
        public int BaudRate { get; set; }
        public int DataBits { get; set; }
        public string ParityName { get; set; }
        public string StopBitsName { get; set; }
        public string EncodingName { get; set; }
        public string RegexPattern { get; set; }
        public string WeightGroupName { get; set; }
        public string StableToken { get; set; }
        public string DecimalSeparator { get; set; }
        public decimal UnitMultiplierToKg { get; set; }
        public int StableSamples { get; set; }
        public decimal StableToleranceKg { get; set; }
        public string DeviceCode { get; set; }
        public string ProtocolName { get; set; }

        public WeighbridgeProtocolProfile CreateProfile()
        {
            return new WeighbridgeProtocolProfile {
                RegexPattern = RegexPattern,
                WeightGroupName = WeightGroupName,
                StableToken = StableToken,
                DecimalSeparator = DecimalSeparator,
                UnitMultiplierToKg = UnitMultiplierToKg,
                EncodingName = EncodingName,
                StableSamples = StableSamples,
                StableToleranceKg = StableToleranceKg
            };
        }
    }

    public static class WeighbridgeSettingsService
    {
        public static WeighbridgeSettings Load()
        {
            using (var c = Database.Open())
            {
                return new WeighbridgeSettings {
                    Enabled = GetBool(c, "Weighbridge.Enabled", false),
                    PortName = Get(c, "Weighbridge.PortName", "COM1"),
                    BaudRate = GetInt(c, "Weighbridge.BaudRate", 2400),
                    DataBits = GetInt(c, "Weighbridge.DataBits", 8),
                    ParityName = Get(c, "Weighbridge.Parity", "None"),
                    StopBitsName = Get(c, "Weighbridge.StopBits", "One"),
                    EncodingName = Get(c, "Weighbridge.Encoding", "ASCII"),
                    RegexPattern = Get(c, "Weighbridge.Regex", @"(?<weight>[+-]?[0-9۰-۹٠-٩]+(?:[.,][0-9۰-۹٠-٩]+)?)"),
                    WeightGroupName = Get(c, "Weighbridge.WeightGroup", "weight"),
                    StableToken = Get(c, "Weighbridge.StableToken", ""),
                    DecimalSeparator = Get(c, "Weighbridge.DecimalSeparator", "."),
                    UnitMultiplierToKg = GetDecimal(c, "Weighbridge.UnitMultiplierToKg", 1m),
                    StableSamples = GetInt(c, "Weighbridge.StableSamples", 3),
                    StableToleranceKg = GetDecimal(c, "Weighbridge.StableToleranceKg", 0.1m),
                    DeviceCode = Get(c, "Weighbridge.DeviceCode", "KTE-TETA10A"),
                    ProtocolName = Get(c, "Weighbridge.ProtocolName", "Yaohua")
                };
            }
        }

        public static void Save(WeighbridgeSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (string.IsNullOrWhiteSpace(settings.PortName)) throw new ArgumentException("نام پورت COM الزامی است.");
            if (settings.BaudRate < 300 || settings.BaudRate > 230400) throw new ArgumentOutOfRangeException(nameof(settings.BaudRate));
            if (settings.DataBits < 5 || settings.DataBits > 8) throw new ArgumentOutOfRangeException(nameof(settings.DataBits));
            if (settings.UnitMultiplierToKg <= 0m) throw new ArgumentOutOfRangeException(nameof(settings.UnitMultiplierToKg));
            if (settings.StableSamples < 2 || settings.StableSamples > 20) throw new ArgumentOutOfRangeException(nameof(settings.StableSamples));
            if (settings.StableToleranceKg < 0m || settings.StableToleranceKg > 10m) throw new ArgumentOutOfRangeException(nameof(settings.StableToleranceKg));
            if (string.IsNullOrWhiteSpace(settings.RegexPattern)) throw new ArgumentException("الگوی Parser الزامی است.");
            if (string.IsNullOrWhiteSpace(settings.WeightGroupName)) settings.WeightGroupName = "weight";
            if (string.IsNullOrWhiteSpace(settings.DeviceCode)) settings.DeviceCode = "SCALE-01";

            Parity parity;
            StopBits stopBits;
            if (!Enum.TryParse(settings.ParityName, true, out parity)) throw new ArgumentException("Parity نامعتبر است.");
            if (!Enum.TryParse(settings.StopBitsName, true, out stopBits)) throw new ArgumentException("StopBits نامعتبر است.");
            var regex = new Regex(settings.RegexPattern, RegexOptions.CultureInvariant);
            if (!regex.GetGroupNames().Contains(settings.WeightGroupName))
                throw new ArgumentException("گروه Regex با نام انتخاب‌شده وجود ندارد.");

            using (var c = Database.Open())
            using (var tx = c.BeginTransaction())
            {
                Put(c, tx, "Weighbridge.Enabled", settings.Enabled ? "true" : "false");
                Put(c, tx, "Weighbridge.PortName", settings.PortName.Trim());
                Put(c, tx, "Weighbridge.BaudRate", settings.BaudRate.ToString(CultureInfo.InvariantCulture));
                Put(c, tx, "Weighbridge.DataBits", settings.DataBits.ToString(CultureInfo.InvariantCulture));
                Put(c, tx, "Weighbridge.Parity", parity.ToString());
                Put(c, tx, "Weighbridge.StopBits", stopBits.ToString());
                Put(c, tx, "Weighbridge.Encoding", settings.EncodingName ?? "ASCII");
                Put(c, tx, "Weighbridge.Regex", settings.RegexPattern);
                Put(c, tx, "Weighbridge.WeightGroup", settings.WeightGroupName);
                Put(c, tx, "Weighbridge.StableToken", settings.StableToken ?? "");
                Put(c, tx, "Weighbridge.DecimalSeparator", settings.DecimalSeparator ?? ".");
                Put(c, tx, "Weighbridge.UnitMultiplierToKg", settings.UnitMultiplierToKg.ToString(CultureInfo.InvariantCulture));
                Put(c, tx, "Weighbridge.StableSamples", settings.StableSamples.ToString(CultureInfo.InvariantCulture));
                Put(c, tx, "Weighbridge.StableToleranceKg", settings.StableToleranceKg.ToString(CultureInfo.InvariantCulture));
                Put(c, tx, "Weighbridge.DeviceCode", settings.DeviceCode.Trim());
                Put(c, tx, "Weighbridge.ProtocolName", (settings.ProtocolName ?? "Yaohua").Trim());
                tx.Commit();
            }
        }

        private static string Get(SQLiteConnection c, string key, string fallback)
        {
            using (var cmd = new SQLiteCommand("SELECT SettingValue FROM AppSettings WHERE SettingKey=@k", c))
            {
                cmd.Parameters.AddWithValue("@k", key);
                var value = cmd.ExecuteScalar();
                return value == null || value == DBNull.Value ? fallback : Convert.ToString(value, CultureInfo.InvariantCulture);
            }
        }

        private static int GetInt(SQLiteConnection c, string key, int fallback)
        {
            int value;
            return int.TryParse(Get(c, key, fallback.ToString(CultureInfo.InvariantCulture)),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        private static decimal GetDecimal(SQLiteConnection c, string key, decimal fallback)
        {
            decimal value;
            return decimal.TryParse(Get(c, key, fallback.ToString(CultureInfo.InvariantCulture)),
                NumberStyles.Number, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        private static bool GetBool(SQLiteConnection c, string key, bool fallback)
        {
            bool value;
            return bool.TryParse(Get(c, key, fallback.ToString()), out value) ? value : fallback;
        }

        private static void Put(SQLiteConnection c, SQLiteTransaction tx, string key, string value)
        {
            using (var cmd = new SQLiteCommand("INSERT OR REPLACE INTO AppSettings(SettingKey,SettingValue) VALUES(@k,@v)", c, tx))
            {
                cmd.Parameters.AddWithValue("@k", key);
                cmd.Parameters.AddWithValue("@v", value ?? "");
                cmd.ExecuteNonQuery();
            }
        }
    }
}