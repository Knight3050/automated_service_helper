using System.Text.RegularExpressions;

namespace ScheduledOrderHelper.App.Security;

public static class SensitiveDataRedactor
{
    private static readonly Regex SensitiveHeader = new(
        @"(?im)\b(Cookie|Authorization)\s*:\s*[^\r\n]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex MobilePhone = new(
        @"(?<!\d)(1[3-9]\d)\d{4}(\d{4})(?!\d)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex ChineseAddress = new(
        @"(北京市|上海市|天津市|重庆市|[\p{IsCJKUnifiedIdeographs}]{2,3}省)[\p{IsCJKUnifiedIdeographs}A-Za-z0-9-]{4,}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Redact(string input)
    {
        var redacted = SensitiveHeader.Replace(input, "$1: [REDACTED]");
        redacted = MobilePhone.Replace(redacted, "$1****$2");
        return ChineseAddress.Replace(redacted, "$1***");
    }
}
