namespace ScheduledOrderHelper.App.Security;

public sealed record NormalizedProductLink(Uri Uri, string ProductId);

public static class TaobaoUrlPolicy
{
    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "detail.tmall.com",
        "item.taobao.com"
    };

    public static bool TryNormalize(
        string input,
        out NormalizedProductLink? link,
        out string error)
    {
        link = null;
        var candidate = input?.Trim().TrimEnd('，', ',');
        if (string.IsNullOrWhiteSpace(candidate) ||
            !Uri.TryCreate(candidate, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !uri.IsDefaultPort ||
            !AllowedHosts.Contains(uri.Host))
        {
            error = "只支持淘宝或天猫 HTTPS 商品链接。";
            return false;
        }

        var productId = FindQueryValue(uri.Query, "id");
        if (string.IsNullOrWhiteSpace(productId) || productId.Any(character => !char.IsAsciiDigit(character)))
        {
            error = "链接中缺少有效商品 ID。";
            return false;
        }

        link = new NormalizedProductLink(
            new UriBuilder(uri) { Fragment = string.Empty }.Uri,
            productId);
        error = string.Empty;
        return true;
    }

    private static string? FindQueryValue(string query, string key) => query
        .TrimStart('?')
        .Split('&', StringSplitOptions.RemoveEmptyEntries)
        .Select(part => part.Split('=', 2))
        .Where(parts => parts.Length == 2)
        .Where(parts => Uri.UnescapeDataString(parts[0]).Equals(key, StringComparison.OrdinalIgnoreCase))
        .Select(parts => Uri.UnescapeDataString(parts[1]))
        .FirstOrDefault();
}
