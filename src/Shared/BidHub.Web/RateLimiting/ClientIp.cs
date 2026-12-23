using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Http;

namespace BidHub.Web.RateLimiting;

public static class ClientIp
{
    private const string Unknown = "unknown";
    private const int NetworkPrefixBytes = 8;

    public static string GetPartition(HttpContext context) => GetPartition(context.Connection.RemoteIpAddress);

    private static string GetPartition(IPAddress? address) => address switch
    {
        null => Unknown,
        { IsIPv4MappedToIPv6: true } => address.MapToIPv4().ToString(),
        { AddressFamily: AddressFamily.InterNetworkV6 } =>
            new IPAddress([.. address.GetAddressBytes()[..NetworkPrefixBytes], .. new byte[NetworkPrefixBytes]]).ToString(),
        _ => address.ToString(),
    };
}
