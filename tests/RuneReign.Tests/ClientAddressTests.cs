using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using RuneReign.Api;
using Xunit;

namespace RuneReign.Tests;

public sealed class ClientAddressTests
{
    private const string Secret = "s3cret-value";
    private static readonly ClientAddressOptions Locked = new(Secret, ClientAddressOptions.DefaultClientIpHeaders);
    private static readonly ClientAddressOptions NotSetUp = new(null, ClientAddressOptions.DefaultClientIpHeaders);

    private static HttpContext Request(string? forwardedFor = null, string? proxy = null, string? cf = null, string remote = "203.0.113.9")
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = IPAddress.Parse(remote);
        if (forwardedFor is not null) http.Request.Headers["X-Forwarded-For"] = forwardedFor;
        if (proxy is not null) http.Request.Headers[ClientAddressOptions.ProxyHeader] = proxy;
        if (cf is not null) http.Request.Headers["CF-Connecting-IP"] = cf;
        return http;
    }

    [Fact]
    public void DirectCallerCannotPickTheirAddressWithXForwardedFor()
    {
        // Someone calling Render directly, sending a made-up address; Cloudflare reports who they really are.
        var http = Request(forwardedFor: "1.2.3.4, 198.51.100.7", cf: "198.51.100.7");
        Assert.Equal("198.51.100.7", ClientAddresses.Of(http, Locked));
    }

    [Fact]
    public void EachSpoofedValueStillCountsAsTheSameCaller()
    {
        var first = ClientAddresses.Of(Request(forwardedFor: "1.1.1.1", cf: "198.51.100.7"), Locked);
        var second = ClientAddresses.Of(Request(forwardedFor: "2.2.2.2", cf: "198.51.100.7"), Locked);
        Assert.Equal(first, second);
    }

    [Fact]
    public void CallsThroughTheProxyUseTheAddressVercelSet()
    {
        // Through Vercel: the first entry is the player, Cloudflare only sees Vercel's own address.
        var http = Request(forwardedFor: "192.0.2.44, 76.76.21.1", proxy: Secret, cf: "76.76.21.1");
        Assert.Equal("192.0.2.44", ClientAddresses.Of(http, Locked));
        Assert.True(ClientAddresses.CameThroughProxy(http, Secret));
    }

    [Theory]
    [InlineData("wrong")]
    [InlineData("s3cret-valu")]
    [InlineData("s3cret-value-and-more")]
    [InlineData("")]
    public void AWrongSecretIsTreatedAsADirectCall(string sent)
    {
        var http = Request(forwardedFor: "1.2.3.4", proxy: sent, cf: "198.51.100.7");
        Assert.False(ClientAddresses.CameThroughProxy(http, Secret));
        Assert.Equal("198.51.100.7", ClientAddresses.Of(http, Locked));
    }

    [Fact]
    public void WithNoCloudflareHeaderTheConnectionAddressIsUsed()
    {
        var http = Request(forwardedFor: "1.2.3.4", remote: "198.51.100.20");
        Assert.Equal("198.51.100.20", ClientAddresses.Of(http, Locked));
    }

    [Fact]
    public void BeforeTheSecretIsSetTheOldBehaviourStays()
    {
        // So turning this on in two places cannot lock everyone out halfway through.
        Assert.Equal("1.2.3.4", ClientAddresses.Of(Request(forwardedFor: "1.2.3.4, 10.0.0.1", cf: "10.0.0.1"), NotSetUp));
        Assert.Equal("203.0.113.9", ClientAddresses.Of(Request(), NotSetUp));
    }

    [Fact]
    public void OptionsComeFromConfiguration()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Network:ProxySecret"] = "  abc  ",
            ["Network:ClientIpHeaders"] = "Fly-Client-IP, CF-Connecting-IP"
        }).Build();
        var options = ClientAddressOptions.From(config);
        Assert.Equal("abc", options.ProxySecret);
        Assert.Equal(["Fly-Client-IP", "CF-Connecting-IP"], options.ClientIpHeaders);

        var empty = ClientAddressOptions.From(new ConfigurationBuilder().Build());
        Assert.Null(empty.ProxySecret);
        Assert.Equal(ClientAddressOptions.DefaultClientIpHeaders, empty.ClientIpHeaders);
    }
}
