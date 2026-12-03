using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Mazandasht.Desktop.Services
{
    public sealed class MarketQuote
    {
        public string Provider { get; set; }
        public string Symbol { get; set; }
        public string Name { get; set; }
        public decimal Price { get; set; }
        public string Unit { get; set; }
        public string UpdatedAt { get; set; }
        public string FetchedAtUtc { get; set; }
        public bool Stale { get; set; }
        public bool FreshnessKnown { get; set; }
        public string SourceUrl { get; set; }
    }

    /// <summary>
    /// Optional, read-only market feeds. Failures never interrupt offline operations.
    /// Values are kept in their source units; no implicit Rial/Toman conversion is performed.
    /// </summary>
    public static class MarketDataService
    {
        private const string CacheKey = "MARKET_QUOTES_CACHE_V1";
        private const int MaxResponseChars = 2 * 1024 * 1024;
        private static readonly object Sync = new object();
        private static List<MarketQuote> _cache;
        private static readonly Dictionary<string, DateTime> LastAttemptUtc = new Dictionary<string, DateTime>();

        public static List<MarketQuote> GetCachedQuotes()
        {
            EnsureCacheLoaded();
            lock (Sync) return _cache.Select(Clone).ToList();
        }

        public static async Task RefreshAsync(DashboardProfileSettings settings)
        {
            if (settings == null) settings = DashboardProfileSettings.Defaults();
            EnsureCacheLoaded();

            var tasks = new List<Task>();
            if (settings.EnableNerkhAra) tasks.Add(RefreshNerkhAraAsync());
            if (settings.EnableTabloo) tasks.Add(RefreshTablooAsync());
            if (settings.EnableFrankfurter) tasks.Add(RefreshFrankfurterAsync());
            if (settings.EnableCustom && !string.IsNullOrWhiteSpace(settings.CustomEndpoint))
                tasks.Add(RefreshCustomAsync(settings));

            await Task.WhenAll(tasks).ConfigureAwait(false);
        }

        private static async Task RefreshNerkhAraAsync()
        {
            if (!ShouldAttempt("NerkhAra", TimeSpan.FromMinutes(10))) return;
            try
            {
                string json = await Task.Run(() => DownloadJson("https://nerkhara.com/api/v1/latest.json")).ConfigureAwait(false);
                var root = Parse(json);
                var items = GetArray(root, "items");
                var wanted = new HashSet<string>(new[] { "usd", "eur", "gold-18k", "coin-emami", "usdt" }, StringComparer.OrdinalIgnoreCase);
                var quotes = new List<MarketQuote>();
                foreach (var value in items)
                {
                    var item = AsDictionary(value);
                    if (item == null) continue;
                    string id = GetString(item, "id");
                    if (!wanted.Contains(id)) continue;
                    var name = AsDictionary(GetValue(item, "name"));
                    var page = AsDictionary(GetValue(item, "page"));
                    decimal price;
                    if (!TryDecimal(GetValue(item, "price"), out price)) continue;
                    quotes.Add(new MarketQuote
                    {
                        Provider = "NerkhAra",
                        Symbol = id,
                        Name = GetString(name, "fa") ?? id,
                        Price = price,
                        Unit = GetString(item, "unit") ?? "",
                        UpdatedAt = GetString(item, "updated_utc") ?? "",
                        Stale = GetBoolean(item, "stale"),
                        FreshnessKnown = true,
                        SourceUrl = GetString(page, "fa") ?? GetString(page, "en") ?? "https://nerkhara.com/en/api/"
                    });
                }
                ReplaceProvider("NerkhAra", quotes);
            }
            catch { MarkProviderFailure("NerkhAra"); }
        }

        private static async Task RefreshTablooAsync()
        {
            if (!ShouldAttempt("Tabloo", TimeSpan.FromMinutes(30))) return;
            try
            {
                string json = await Task.Run(() => DownloadJson("https://raw.githubusercontent.com/hidevs/tabloo/main/data/popular.json")).ConfigureAwait(false);
                var root = Parse(json);
                var rows = GetArray(root, "data");
                var wanted = new HashSet<string>(new[] { "USD_IRR_FREE", "EUR_IRR_FREE", "GOLD_18K_IRR", "COIN_EMAMI_IRR", "USDT_IRR" }, StringComparer.OrdinalIgnoreCase);
                var quotes = new List<MarketQuote>();
                foreach (var value in rows)
                {
                    var item = AsDictionary(value);
                    if (item == null) continue;
                    string symbol = GetString(item, "symbol");
                    if (!wanted.Contains(symbol)) continue;
                    decimal price;
                    if (!TryDecimal(GetValue(item, "price"), out price)) continue;
                    quotes.Add(new MarketQuote
                    {
                        Provider = "Tabloo",
                        Symbol = symbol,
                        Name = GetString(item, "name_fa") ?? symbol,
                        Price = price,
                        Unit = GetString(item, "currency") ?? "",
                        UpdatedAt = GetString(item, "timestamp_tehran") ?? GetString(item, "checked_at") ?? "",
                        Stale = GetBoolean(item, "stale"),
                        FreshnessKnown = true,
                        SourceUrl = "https://github.com/hidevs/tabloo"
                    });
                }
                ReplaceProvider("Tabloo", quotes);
            }
            catch { MarkProviderFailure("Tabloo"); }
        }

        private static async Task RefreshFrankfurterAsync()
        {
            if (!ShouldAttempt("Frankfurter", TimeSpan.FromHours(20))) return;
            try
            {
                string url = "https://api.frankfurter.dev/v2/rates?base=EUR&quotes=USD,GBP,IRR";
                string json = await Task.Run(() => DownloadJson(url)).ConfigureAwait(false);
                var rows = ParseArray(json);
                var quotes = new List<MarketQuote>();
                foreach (var value in rows)
                {
                    var item = AsDictionary(value);
                    if (item == null) continue;
                    string quote = GetString(item, "quote");
                    if (string.IsNullOrWhiteSpace(quote)) continue;
                    decimal rate;
                    if (!TryDecimal(GetValue(item, "rate"), out rate)) continue;
                    quotes.Add(new MarketQuote
                    {
                        Provider = "Frankfurter",
                        Symbol = "EUR/" + quote,
                        Name = "یورو به " + quote,
                        Price = rate,
                        Unit = quote,
                        UpdatedAt = GetString(item, "date") ?? "",
                        Stale = false,
                        SourceUrl = "https://frankfurter.dev/"
                    });
                }
                ReplaceProvider("Frankfurter", quotes);
            }
            catch { MarkProviderFailure("Frankfurter"); }
        }

        private static async Task RefreshCustomAsync(DashboardProfileSettings settings)
        {
            if (!ShouldAttempt("Custom", TimeSpan.FromMinutes(5))) return;
            try
            {
                string json = await Task.Run(() => DownloadCustomJson(settings.CustomEndpoint)).ConfigureAwait(false);
                var root = Parse(json);
                object priceValue = GetPath(root, settings.CustomPricePath);
                decimal price;
                if (!TryDecimal(priceValue, out price)) throw new InvalidDataException("Custom price path did not resolve to a number.");
                var quote = new MarketQuote
                {
                    Provider = "Custom",
                    Symbol = settings.CustomSymbol,
                    Name = settings.CustomName,
                    Price = price,
                    Unit = settings.CustomUnit,
                    UpdatedAt = Convert.ToString(GetPath(root, settings.CustomTimestampPath), CultureInfo.InvariantCulture) ?? "",
                    Stale = false,
                    SourceUrl = settings.CustomEndpoint
                };
                ReplaceProvider("Custom", new List<MarketQuote> { quote });
            }
            catch { MarkProviderFailure("Custom"); }
        }

        private static bool ShouldAttempt(string provider, TimeSpan interval)
        {
            lock (Sync)
            {
                DateTime last;
                if (LastAttemptUtc.TryGetValue(provider, out last) && DateTime.UtcNow - last < interval)
                    return false;
                LastAttemptUtc[provider] = DateTime.UtcNow;
                return true;
            }
        }

        private static void ReplaceProvider(string provider, List<MarketQuote> quotes)
        {
            if (quotes == null || quotes.Count == 0) { MarkProviderFailure(provider); return; }
            lock (Sync)
            {
                foreach (var quote in quotes) quote.FetchedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
                _cache.RemoveAll(q => string.Equals(q.Provider, provider, StringComparison.OrdinalIgnoreCase));
                _cache.AddRange(quotes);
                SaveCacheUnsafe();
            }
        }

        private static void MarkProviderFailure(string provider)
        {
            lock (Sync)
            {
                foreach (var quote in _cache.Where(q => string.Equals(q.Provider, provider, StringComparison.OrdinalIgnoreCase)))
                    quote.Stale = true;
                SaveCacheUnsafe();
            }
        }

        private static void EnsureCacheLoaded()
        {
            lock (Sync)
            {
                if (_cache != null) return;
                _cache = new List<MarketQuote>();
                try
                {
                    using (var c = Database.Open())
                    using (var cmd = new SQLiteCommand("SELECT SettingValue FROM AppSettings WHERE SettingKey=@k", c))
                    {
                        cmd.Parameters.AddWithValue("@k", CacheKey);
                        var value = cmd.ExecuteScalar();
                        if (value != null && value != DBNull.Value)
                        {
                            var parsed = new JavaScriptSerializer { MaxJsonLength = MaxResponseChars }
                                .Deserialize<List<MarketQuote>>(Convert.ToString(value, CultureInfo.InvariantCulture));
                            if (parsed != null) _cache = parsed;
                        }
                    }
                }
                catch { _cache = new List<MarketQuote>(); }
            }
        }

        private static void SaveCacheUnsafe()
        {
            try
            {
                string json = new JavaScriptSerializer { MaxJsonLength = MaxResponseChars }.Serialize(_cache);
                using (var c = Database.Open())
                using (var cmd = new SQLiteCommand("INSERT OR REPLACE INTO AppSettings(SettingKey,SettingValue) VALUES(@k,@v)", c))
                {
                    cmd.Parameters.AddWithValue("@k", CacheKey);
                    cmd.Parameters.AddWithValue("@v", json);
                    cmd.ExecuteNonQuery();
                }
            }
            catch { /* A failed cache write must not break the application. */ }
        }

        private static string DownloadCustomJson(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)
                || uri.Scheme != Uri.UriSchemeHttps
                || !string.IsNullOrEmpty(uri.UserInfo)
                || string.IsNullOrWhiteSpace(uri.Host))
                throw new InvalidDataException("Custom provider requires an absolute HTTPS URL without embedded credentials.");

            if (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Local and loopback endpoints are not allowed.");

            IPAddress literal;
            if (IPAddress.TryParse(uri.Host, out literal))
            {
                if (IsPrivateOrReserved(literal)) throw new InvalidDataException("Private or reserved IP endpoints are not allowed.");
            }
            else
            {
                IPAddress[] addresses = Dns.GetHostAddresses(uri.DnsSafeHost);
                if (addresses.Length == 0 || addresses.Any(IsPrivateOrReserved))
                    throw new InvalidDataException("Custom provider host resolves to a private or reserved address.");
            }
            return DownloadJson(uri.AbsoluteUri);
        }

        private static bool IsPrivateOrReserved(IPAddress address)
        {
            if (address == null || IPAddress.IsLoopback(address)) return true;
            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast) return true;
                if (address.IsIPv4MappedToIPv6) return IsPrivateOrReserved(address.MapToIPv4());
                return false;
            }
            if (address.AddressFamily != AddressFamily.InterNetwork) return true;
            byte[] b = address.GetAddressBytes();
            return b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] >= 224
                || (b[0] == 169 && b[1] == 254)
                || (b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                || (b[0] == 192 && b[1] == 168)
                || (b[0] == 100 && b[1] >= 64 && b[1] <= 127);
        }

        private static string DownloadJson(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Method = "GET";
            request.Accept = "application/json";
            request.UserAgent = "MAZANDASHT-Desktop/0.2";
            request.AllowAutoRedirect = false;
            request.Timeout = 10000;
            request.ReadWriteTimeout = 10000;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            request.Proxy = WebRequest.DefaultWebProxy;
            using (var response = (HttpWebResponse)request.GetResponse())
            {
                if (response.StatusCode != HttpStatusCode.OK)
                    throw new WebException("Provider returned HTTP " + (int)response.StatusCode);
                using (var stream = response.GetResponseStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    var builder = new StringBuilder();
                    var buffer = new char[8192];
                    int read;
                    while ((read = reader.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        if (builder.Length + read > MaxResponseChars)
                            throw new InvalidDataException("Provider response exceeds the 2 MB limit.");
                        builder.Append(buffer, 0, read);
                    }
                    return builder.ToString();
                }
            }
        }

        private static IDictionary<string, object> Parse(string json)
        {
            var parsed = new JavaScriptSerializer { MaxJsonLength = MaxResponseChars }.DeserializeObject(json);
            var dictionary = AsDictionary(parsed);
            if (dictionary == null) throw new InvalidDataException("JSON root must be an object.");
            return dictionary;
        }

        private static IEnumerable ParseArray(string json)
        {
            var parsed = new JavaScriptSerializer { MaxJsonLength = MaxResponseChars }.DeserializeObject(json) as IEnumerable;
            if (parsed == null) throw new InvalidDataException("JSON root must be an array.");
            return parsed;
        }

        private static IEnumerable GetArray(IDictionary<string, object> root, string key)
        {
            var value = GetValue(root, key) as IEnumerable;
            if (value == null) throw new InvalidDataException("Missing JSON array: " + key);
            return value;
        }

        private static IDictionary<string, object> AsDictionary(object value)
        {
            return value as IDictionary<string, object>;
        }

        private static object GetValue(IDictionary<string, object> dictionary, string key)
        {
            object value;
            return dictionary != null && dictionary.TryGetValue(key, out value) ? value : null;
        }

        private static string GetString(IDictionary<string, object> dictionary, string key)
        {
            var value = GetValue(dictionary, key);
            return value == null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static bool GetBoolean(IDictionary<string, object> dictionary, string key)
        {
            var value = GetValue(dictionary, key);
            return value != null && Convert.ToString(value, CultureInfo.InvariantCulture).Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryDecimal(object value, out decimal result)
        {
            if (value is decimal) { result = (decimal)value; return true; }
            if (value is double) { result = Convert.ToDecimal((double)value, CultureInfo.InvariantCulture); return true; }
            if (value is int || value is long) { result = Convert.ToDecimal(value, CultureInfo.InvariantCulture); return true; }
            return decimal.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Number, CultureInfo.InvariantCulture, out result);
        }

        private static object GetPath(object root, string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return root;
            object current = root;
            foreach (string part in path.Split('.'))
            {
                var dictionary = current as IDictionary<string, object>;
                if (dictionary != null)
                {
                    object next;
                    if (!dictionary.TryGetValue(part, out next)) return null;
                    current = next;
                    continue;
                }
                int index;
                var list = current as IList;
                if (list != null && int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out index)
                    && index >= 0 && index < list.Count)
                {
                    current = list[index];
                    continue;
                }
                return null;
            }
            return current;
        }

        private static MarketQuote Clone(MarketQuote quote)
        {
            return new MarketQuote
            {
                Provider = quote.Provider, Symbol = quote.Symbol, Name = quote.Name, Price = quote.Price,
                Unit = quote.Unit, UpdatedAt = quote.UpdatedAt, FetchedAtUtc = quote.FetchedAtUtc, Stale = quote.Stale, FreshnessKnown = quote.FreshnessKnown, SourceUrl = quote.SourceUrl
            };
        }
    }
}
