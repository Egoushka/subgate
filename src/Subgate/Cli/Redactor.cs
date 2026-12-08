using System.Text.RegularExpressions;

namespace Subgate.Cli;

/// <summary>
/// Removes what must not leave the machine from a line of diagnostics: the home directory, tokens, credentials in URLs,
/// private and tailnet addresses and host names that are not public.
/// </summary>
public static partial class Redactor
{
    public const string Mask = "<redacted>";

    /// <param name="home">The user's home directory; every occurrence becomes <c>~</c>. Null or empty to skip.</param>
    public static string Apply(string text, string? home)
    {
        if (home is { Length: > 1 })
        {
            text = text.Replace(home.TrimEnd('/', '\\'), "~", StringComparison.Ordinal);
        }

        text = UrlCredentials().Replace(text, "${scheme}" + Mask + "@");
        text = SchemeCredential().Replace(text, "${prefix}" + Mask);
        text = NamedSecret().Replace(text, "${prefix}" + Mask);
        text = KnownTokenPrefix().Replace(text, Mask);
        text = PrivateAddress().Replace(text, Mask);
        text = PrivateHostName().Replace(text, Mask);
        text = LongSecretShape().Replace(text, Mask);
        return text;
    }

    [GeneratedRegex(@"(?<scheme>[A-Za-z][A-Za-z0-9+.\-]*://)[^\s/@]+@")]
    private static partial Regex UrlCredentials();

    [GeneratedRegex(@"(?<prefix>\b(?:bearer|basic)\s+)\S+", RegexOptions.IgnoreCase)]
    private static partial Regex SchemeCredential();

    [GeneratedRegex(@"(?<prefix>\b(?:token|authorization|password|secret)\s*[:=]\s*)(?!(?:bearer|basic)\b|<redacted>)\S+", RegexOptions.IgnoreCase)]
    private static partial Regex NamedSecret();

    [GeneratedRegex(@"\b(?:gh[pousr]_|github_pat_|sk-|xox[abprs]-|AKIA)[A-Za-z0-9_\-]{8,}")]
    private static partial Regex KnownTokenPrefix();

    // the carrier-grade NAT range (RFC 6598), 10/8, 172.16/12, 192.168/16 and link-local 169.254/16.
    [GeneratedRegex(@"\b(?:10\.\d{1,3}\.\d{1,3}\.\d{1,3}|192\.168\.\d{1,3}\.\d{1,3}|169\.254\.\d{1,3}\.\d{1,3}|172\.(?:1[6-9]|2\d|3[01])\.\d{1,3}\.\d{1,3}|100\.(?:6[4-9]|[7-9]\d|1[01]\d|12[0-7])\.\d{1,3}\.\d{1,3})\b")]
    private static partial Regex PrivateAddress();

    // *.lab, *.ts.net and the other suffixes that only resolve on a private network.
    [GeneratedRegex(@"\b[A-Za-z0-9\-]+(?:\.[A-Za-z0-9\-]+)*\.(?:lab|ts\.net|local|lan|internal|home\.arpa)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PrivateHostName();

    // A run of 32 or more token characters (hex, base64, base64url) is a secret until proven otherwise; a path segment is not.
    [GeneratedRegex(@"(?<![/\w.\-])[A-Za-z0-9+_\-=]{32,}")]
    private static partial Regex LongSecretShape();
}
