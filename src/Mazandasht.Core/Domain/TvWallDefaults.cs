using System.Collections.Generic;

namespace Mazandasht.Core.Domain
{
    public sealed class TvWallDefaults
    {
        public string Identity { get; private set; }
        public int DisplayCount { get; private set; }
        public string Layout { get; private set; }
        public int RotationSeconds { get; private set; }
        public string PrivacyMode { get; private set; }
        public IList<string> PageKeys { get; private set; }
        public IList<string> ProviderKeys { get; private set; }

        private TvWallDefaults() { }

        public static TvWallDefaults CreateApproved()
        {
            return new TvWallDefaults {
                Identity = "executive",
                DisplayCount = 2,
                Layout = "both",
                RotationSeconds = 10,
                PrivacyMode = "profiles",
                PageKeys = new List<string> {
                    "ops", "sorting", "partner", "finance", "inventory",
                    "cheques", "workforce", "rice", "market"
                },
                ProviderKeys = new List<string> {
                    "nerkhara", "frankfurter", "tabloo", "custom", "gdelt", "rss", "weather"
                }
            };
        }
    }
}
