using System.Collections.Generic;

namespace Mazandasht.Core.Domain
{
    public enum ProviderCommercialPolicy
    {
        CommercialAllowedWithAttribution = 1,
        ReferenceDataOnly = 2,
        CommunitySourceReviewRequired = 3,
        TermsMustBeReviewed = 4,
        NonCommercialOnly = 5
    }

    public sealed class ExternalProviderDefinition
    {
        public string Key { get; set; }
        public string Title { get; set; }
        public string BaseUrl { get; set; }
        public int CacheSeconds { get; set; }
        public int MinimumIntervalSeconds { get; set; }
        public bool RequiresApiKey { get; set; }
        public bool EnabledByDefault { get; set; }
        public string Attribution { get; set; }
        public ProviderCommercialPolicy CommercialPolicy { get; set; }
        public string Notes { get; set; }
    }

    /// <summary>Safe provider presets. Providers are disabled until owner settings and terms are reviewed.</summary>
    public static class ExternalProviderCatalog
    {
        public static IList<ExternalProviderDefinition> CreateDefaults()
        {
            return new List<ExternalProviderDefinition> {
                new ExternalProviderDefinition {
                    Key = "nerkhara", Title = "نرخ‌آرا",
                    BaseUrl = "https://nerkhara.com/api/v1/latest.json",
                    CacheSeconds = 600, MinimumIntervalSeconds = 60,
                    RequiresApiKey = false, EnabledByDefault = false,
                    Attribution = "NerkhAra — nerkhara.com",
                    CommercialPolicy = ProviderCommercialPolicy.CommercialAllowedWithAttribution,
                    Notes = "Tehran free-market quotes; IRT is toman. Not an official central-bank rate."
                },
                new ExternalProviderDefinition {
                    Key = "frankfurter", Title = "Frankfurter",
                    BaseUrl = "https://api.frankfurter.dev/v2/rates",
                    CacheSeconds = 86400, MinimumIntervalSeconds = 60,
                    RequiresApiKey = false, EnabledByDefault = false,
                    Attribution = "Frankfurter",
                    CommercialPolicy = ProviderCommercialPolicy.ReferenceDataOnly,
                    Notes = "Daily reference exchange rates; not Iranian free-market quotations."
                },
                new ExternalProviderDefinition {
                    Key = "tabloo", Title = "Tabloo / TGJU mirror",
                    BaseUrl = null, CacheSeconds = 1800, MinimumIntervalSeconds = 300,
                    RequiresApiKey = false, EnabledByDefault = false,
                    Attribution = "Tabloo / original upstream source",
                    CommercialPolicy = ProviderCommercialPolicy.CommunitySourceReviewRequired,
                    Notes = "Endpoint, schema, upstream provenance and license must be pinned before activation."
                },
                new ExternalProviderDefinition {
                    Key = "custom", Title = "Custom JSON",
                    BaseUrl = null, CacheSeconds = 300, MinimumIntervalSeconds = 30,
                    RequiresApiKey = false, EnabledByDefault = false,
                    Attribution = null,
                    CommercialPolicy = ProviderCommercialPolicy.TermsMustBeReviewed,
                    Notes = "Owner supplies endpoint, headers, authentication reference and field mapping."
                },
                new ExternalProviderDefinition {
                    Key = "gdelt", Title = "GDELT DOC",
                    BaseUrl = "https://api.gdeltproject.org/api/v2/doc/doc",
                    CacheSeconds = 900, MinimumIntervalSeconds = 5,
                    RequiresApiKey = false, EnabledByDefault = false,
                    Attribution = "The GDELT Project — gdeltproject.org",
                    CommercialPolicy = ProviderCommercialPolicy.CommercialAllowedWithAttribution,
                    Notes = "News metadata/search; cache and backoff on HTTP 429; article text remains publisher-owned."
                },
                new ExternalProviderDefinition {
                    Key = "rss", Title = "RSS / Atom",
                    BaseUrl = null, CacheSeconds = 900, MinimumIntervalSeconds = 60,
                    RequiresApiKey = false, EnabledByDefault = false,
                    Attribution = "Original publisher",
                    CommercialPolicy = ProviderCommercialPolicy.TermsMustBeReviewed,
                    Notes = "Show headline, publisher, timestamp and link; do not republish full article text."
                },
                new ExternalProviderDefinition {
                    Key = "weather", Title = "Weather provider",
                    BaseUrl = "https://api.open-meteo.com/v1/forecast",
                    CacheSeconds = 1800, MinimumIntervalSeconds = 300,
                    RequiresApiKey = false, EnabledByDefault = false,
                    Attribution = "Provider-specific attribution",
                    CommercialPolicy = ProviderCommercialPolicy.NonCommercialOnly,
                    Notes = "Open-Meteo free public API is non-commercial; select a commercial license or another provider before business use."
                }
            };
        }
    }
}