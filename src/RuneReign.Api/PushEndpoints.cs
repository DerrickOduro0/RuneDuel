using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// What the browser's PushSubscription.toJSON() gives: the push service address and its two keys.
public sealed record PushKeys(string? P256dh, string? Auth);
public sealed record PushSubscribeRequest(string? Endpoint, PushKeys? Keys);
public sealed record PushUnsubscribeRequest(string? Endpoint);

// Turning notifications on and off for this device. Which kinds arrive is in /api/v1/me/settings.
public static class PushEndpoints
{
    // Old devices beyond this are dropped, newest kept, so a player who reinstalls a lot does not pile up dead rows.
    private const int MaxDevices = 10;

    public static void MapPushEndpoints(this WebApplication app)
    {
        // The public key the browser needs to subscribe, and how many devices this player has turned on.
        app.MapGet("/api/v1/me/push", async (ClaimsPrincipal user, RuneDbContext db, IPushSender sender) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            var devices = await db.PushSubscriptions.CountAsync(x => x.PlayerId == player.Id);
            return Results.Ok(new { configured = sender.Configured, publicKey = sender.PublicKey, devices });
        }).RequireAuthorization();

        app.MapPost("/api/v1/me/push", async (PushSubscribeRequest request, ClaimsPrincipal user, RuneDbContext db) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            var endpoint = request.Endpoint?.Trim() ?? "";
            var p256dh = request.Keys?.P256dh?.Trim() ?? "";
            var auth = request.Keys?.Auth?.Trim() ?? "";
            // Push services are always https. Anything else would make the server post to an address a player chose.
            if (endpoint.Length > 1000 || !Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
                return ApiError("invalid_subscription", "That push subscription has no valid address.", 400);
            if (p256dh.Length is 0 or > 200 || auth.Length is 0 or > 100)
                return ApiError("invalid_subscription", "That push subscription is missing its keys.", 400);

            // One device belongs to whoever signed in on it last.
            var row = await db.PushSubscriptions.FirstOrDefaultAsync(x => x.Endpoint == endpoint);
            if (row is null)
            {
                row = new PushSubscriptionRow { Id = Guid.NewGuid(), PlayerId = player.Id, Endpoint = endpoint, P256dh = p256dh, Auth = auth };
                db.PushSubscriptions.Add(row);
            }
            else { row.PlayerId = player.Id; row.P256dh = p256dh; row.Auth = auth; row.CreatedAtUtc = DateTime.UtcNow; }
            await db.SaveChangesAsync();

            var extra = await db.PushSubscriptions.Where(x => x.PlayerId == player.Id).OrderByDescending(x => x.CreatedAtUtc).Skip(MaxDevices).ToListAsync();
            if (extra.Count > 0) { db.PushSubscriptions.RemoveRange(extra); await db.SaveChangesAsync(); }
            return Results.Ok(new { subscribed = true, devices = await db.PushSubscriptions.CountAsync(x => x.PlayerId == player.Id) });
        }).RequireAuthorization();

        // With an endpoint: this device only (turning it off, or signing out). Without one: every device of this player.
        app.MapDelete("/api/v1/me/push", async ([FromBody] PushUnsubscribeRequest? request, ClaimsPrincipal user, RuneDbContext db) =>
        {
            var player = await CurrentPlayer(user, db);
            if (player is null) return ApiError("not_found", "Player not found.", 404);
            var endpoint = request?.Endpoint?.Trim();
            var mine = db.PushSubscriptions.Where(x => x.PlayerId == player.Id);
            await (string.IsNullOrEmpty(endpoint) ? mine : mine.Where(x => x.Endpoint == endpoint)).ExecuteDeleteAsync();
            return Results.Ok(new { subscribed = false, devices = await db.PushSubscriptions.CountAsync(x => x.PlayerId == player.Id) });
        }).RequireAuthorization();
    }
}
