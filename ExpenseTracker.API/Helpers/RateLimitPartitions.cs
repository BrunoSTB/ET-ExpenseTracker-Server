using System.Security.Claims;

namespace ExpenseTracker.API.Helpers
{
    public static class RateLimitPartitions
    {
        public const string UnknownClient = "unknown";

        public static string ByClientIp(HttpContext context)
        {
            return "ip:" + (context.Connection.RemoteIpAddress?.ToString() ?? UnknownClient);
        }

        public static string ByUserOrClientIp(HttpContext context)
        {
            var userId = context.User.Identity?.IsAuthenticated == true
                ? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                : null;

            return userId != null ? "user:" + userId : ByClientIp(context);
        }
    }
}
