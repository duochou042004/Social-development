using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using IPNetwork = System.Net.IPNetwork;

namespace MessagingApp.Api.Configuration;

// Endpoints are "*" or "verb:/path", where the verb can be "*" (for example "*:/api/auth/login").
public sealed partial class IpRateLimitSettings
{
    public const string SectionName = "IpRateLimiting";

    // Clients without limits: IP addresses or CIDR networks.
    public string[] IpWhitelist { get; set; } = [];
    public string[] EndpointWhitelist { get; set; } = [];
    public Rule[] GeneralRules { get; set; } = [];

    public sealed class Rule
    {
        public string Endpoint { get; set; } = string.Empty;

        // A number and a unit: s, m, h or d.
        public string Period { get; set; } = string.Empty;

        // Text, because the configuration binder drops a rule whose number it cannot convert.
        public string Limit { get; set; } = string.Empty;
    }

    // The parsers throw on a value they do not support: a limit must not be dropped silently.
    internal static string ParseEndpoint(string value)
        => EndpointPattern().IsMatch(value)
            ? NormalizePath(value)
            : throw Invalid(value, "must be \"*\" or \"verb:/path\" without other wildcards");

    internal static TimeSpan ParsePeriod(string value)
    {
        var match = PeriodPattern().Match(value);
        if (!match.Success)
        {
            throw Invalid(value, "must be a number from 1 to 9999 and a unit (s, m, h or d), for example 15m");
        }

        var number = int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture);
        return match.Groups[2].Value switch
        {
            "s" => TimeSpan.FromSeconds(number),
            "m" => TimeSpan.FromMinutes(number),
            "h" => TimeSpan.FromHours(number),
            _ => TimeSpan.FromDays(number),
        };
    }

    internal static long ParseLimit(string value)
        => long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var limit)
            ? limit
            : throw Invalid(value, "must be a whole number that is not negative");

    internal static IPNetwork ParseNetwork(string value)
    {
        if (IPAddress.TryParse(value, out var address))
        {
            address = Unmap(address);
            return new IPNetwork(address, address.GetAddressBytes().Length * 8);
        }

        return IPNetwork.TryParse(value, out var network) && !network.BaseAddress.IsIPv4MappedToIPv6
            ? network
            : throw Invalid(value, "must be an IP address or a CIDR network (IPv4 networks in IPv4 form)");
    }

    internal static string NormalizePath(string path) => path.ToLowerInvariant().TrimEnd('/');

    // A dual-stack listener reports an IPv4 client as ::ffff:a.b.c.d.
    internal static IPAddress Unmap(IPAddress address)
        => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    private static InvalidOperationException Invalid(string value, string rule)
        => new($"Invalid startup configuration: {SectionName} value '{value}' {rule}.");

    [GeneratedRegex(@"^(\*|(\*|[A-Za-z]+):/[^*]*)\z")]
    private static partial Regex EndpointPattern();

    [GeneratedRegex(@"^([1-9][0-9]{0,3})([smhd])\z")]
    private static partial Regex PeriodPattern();
}
