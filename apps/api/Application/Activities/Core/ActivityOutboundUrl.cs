namespace Application.Activities.Core;

public static class ActivityOutboundUrl
{
    public static bool IsAllowed(string? url, string host)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && string.Equals(uri.Host, host, StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrEmpty(uri.UserInfo);
    }
}
