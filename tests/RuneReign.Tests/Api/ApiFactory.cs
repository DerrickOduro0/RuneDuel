using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RuneReign.Api;
using Xunit;

namespace RuneReign.Tests.Api;

// The real API, started in memory against a throwaway SQLite file. One server is shared by every API test,
// and the tests run one at a time, because the game keeps some state in static fields (live settings, locks).
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"runereign-test-{Guid.NewGuid():N}.db");
    private int _clients;
    // Records the notifications the game would send, instead of posting them to real push services.
    public FakePushSender PushSender { get; } = new();
    // Records the emails the game would send.
    public FakeMailer Mailer { get; } = new();
    // Pretends to be Google for "Sign in with Google".
    public FakeGoogle Google { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Sqlite", $"Data Source={_dbPath}");
        builder.UseSetting("ConnectionStrings:Postgres", "");
        builder.UseSetting("DATABASE_URL", "");
        // The push tests subscribe with made-up push.test addresses.
        builder.UseSetting("WebPush:ExtraPushHosts", "push.test");
        builder.ConfigureTestServices(services => { services.AddSingleton<IPushSender>(PushSender); services.AddSingleton<IMailer>(Mailer); services.AddSingleton<IGoogleTokenValidator>(Google); });
    }

    // A client with its own address, so sign-up and login rate limits do not spill between tests.
    public HttpClient Anonymous()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.0.{Interlocked.Increment(ref _clients) / 250}.{_clients % 250 + 1}");
        return client;
    }

    // Signs up a new player with a class and returns them signed in.
    public async Task<TestPlayer> NewPlayer(string className = "Frostwarden")
    {
        var client = Anonymous();
        var name = "t" + Guid.NewGuid().ToString("N")[..12];
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new { username = name, email = $"{name}@test.local", password = TestPlayer.Password });
        await Ok(response);
        var token = (await Json(response)).GetProperty("token").GetString()!;
        var player = new TestPlayer(this, client, name, token);
        await Ok(await player.Put("/api/v1/me/class", new { className }));
        return player;
    }

    // A live connection to the game hub, made the way a browser makes it: a WebSocket with the login in ?access_token=.
    // Not started yet, so the test can register handlers first.
    public HubConnection Live(string token)
    {
        var url = new Uri(Server.BaseAddress, $"/hubs/game?access_token={Uri.EscapeDataString(token)}");
        return new HubConnectionBuilder()
            .WithUrl(url, options =>
            {
                options.Transports = HttpTransportType.WebSockets;
                options.SkipNegotiation = true;
                options.WebSocketFactory = async (context, cancel) => await Server.CreateWebSocketClient().ConnectAsync(context.Uri, cancel);
            })
            .Build();
    }

    // Direct database access for setting up a scene the API cannot reach quickly (an old turn, an admin).
    public async Task Db(Func<RuneDbContext, Task> work)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RuneDbContext>();
        await work(db);
        await db.SaveChangesAsync();
    }

    // Changes one game setting and reloads the live settings, as the admin page does.
    public async Task Setting(string key, string value)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<RuneDbContext>();
        (await db.GameSettings.FindAsync(key))!.Value = value;
        await db.SaveChangesAsync();
        LiveConfig.Reload(db, LiveConfig.Rules);
    }

    public static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    public static async Task<JsonElement> Ok(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode} {response.RequestMessage?.Method} {response.RequestMessage?.RequestUri}: {body}");
        return body.Length == 0 ? default : JsonDocument.Parse(body).RootElement.Clone();
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-shm", _dbPath + "-wal" })
            try { File.Delete(file); } catch (IOException) { }
    }
}

public sealed class TestPlayer(ApiFactory api, HttpClient client, string username, string token)
{
    public const string Password = "password123";
    public string Username { get; } = username;
    public string Token { get; set; } = token;
    public HttpClient Client { get; } = client;
    // When true, requests say the game tab is on screen (the X-App-Visible header the front end sends).
    public bool Visible { get; set; }
    public ApiFactory Api { get; } = api;

    private HttpRequestMessage Request(HttpMethod method, string path, object? body, string? token)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token ?? Token);
        if (body is not null) request.Content = JsonContent.Create(body);
        if (Visible) request.Headers.Add("X-App-Visible", "1");
        return request;
    }

    public Task<HttpResponseMessage> Get(string path, string? token = null) => Client.SendAsync(Request(HttpMethod.Get, path, null, token));
    public Task<HttpResponseMessage> Post(string path, object? body = null, string? token = null) => Client.SendAsync(Request(HttpMethod.Post, path, body ?? new { }, token));
    public Task<HttpResponseMessage> Put(string path, object body, string? token = null) => Client.SendAsync(Request(HttpMethod.Put, path, body, token));

    public Task<HttpResponseMessage> Delete(string path) => Client.SendAsync(Request(HttpMethod.Delete, path, null, null));

    // Sends one file as a form upload, the way the admin page does.
    public Task<HttpResponseMessage> Upload(string path, byte[] bytes, string fileName)
    {
        var request = Request(HttpMethod.Post, path, null, null);
        var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(bytes), "file", fileName);
        request.Content = form;
        return Client.SendAsync(request);
    }

    public async Task<JsonElement> GetOk(string path) => await ApiFactory.Ok(await Get(path));
    public async Task<JsonElement> PostOk(string path, object? body = null) => await ApiFactory.Ok(await Post(path, body));
    public async Task<HttpStatusCode> Status(string path, string? token = null) => (await Get(path, token)).StatusCode;

    public async Task<Guid> Id()
    {
        var id = Guid.Empty;
        await Api.Db(async db => id = (await db.Players.SingleAsync(x => x.Username == Username)).Id);
        return id;
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "api";
}
