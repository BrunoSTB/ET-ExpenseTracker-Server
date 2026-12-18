using System.ComponentModel.DataAnnotations;

namespace ExpenseTracker.API.Options
{
    public class RateLimitOptions
    {
        public const string AuthPolicyName = "auth";
        public const string Section = "RateLimit";
        public const int MaxWindowSeconds = 60 * 60 * 24;

        [Range(1, int.MaxValue, ErrorMessage = "RateLimit__AuthPermitLimit must be a positive integer.")]
        public int AuthPermitLimit { get; set; } = 10;

        [Range(1, MaxWindowSeconds, ErrorMessage = "RateLimit__AuthWindowSeconds must be an integer between 1 and 86400.")]
        public int AuthWindowSeconds { get; set; } = 60;

        [Range(1, int.MaxValue, ErrorMessage = "RateLimit__GlobalPermitLimit must be a positive integer.")]
        public int GlobalPermitLimit { get; set; } = 120;

        [Range(1, MaxWindowSeconds, ErrorMessage = "RateLimit__GlobalWindowSeconds must be an integer between 1 and 86400.")]
        public int GlobalWindowSeconds { get; set; } = 60;

        public TimeSpan AuthWindow => TimeSpan.FromSeconds(AuthWindowSeconds);

        public TimeSpan GlobalWindow => TimeSpan.FromSeconds(GlobalWindowSeconds);

        public void Load(IConfiguration configuration)
        {
            var section = configuration.GetSection(Section);
            AuthPermitLimit = ReadInt(section, nameof(AuthPermitLimit), AuthPermitLimit);
            AuthWindowSeconds = ReadInt(section, nameof(AuthWindowSeconds), AuthWindowSeconds);
            GlobalPermitLimit = ReadInt(section, nameof(GlobalPermitLimit), GlobalPermitLimit);
            GlobalWindowSeconds = ReadInt(section, nameof(GlobalWindowSeconds), GlobalWindowSeconds);
        }

        private static int ReadInt(IConfiguration section, string key, int defaultValue)
        {
            var value = section[key];
            if (value == null)
            {
                return defaultValue;
            }

            return int.TryParse(value, out var parsed) ? parsed : 0;
        }
    }
}
