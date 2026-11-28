using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace RuneReign.Api;

// Login tokens. A token lasts Lifetime, and the game swaps it for a fresh one while the player keeps playing,
// so an active player stays signed in. Each token carries the player's SessionVersion; raising it (new password,
// a ban, or "sign out other devices") ends every token issued before.
public static class Sessions
{
    public const string VersionClaim = "sv";
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private static SymmetricSecurityKey? _key;

    public static void Configure(string key) => _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));

    public static string CreateToken(Player player)
    {
        var key = _key ?? throw new InvalidOperationException("Sessions.Configure was not called.");
        var token = new JwtSecurityToken(
            claims:
            [
                new Claim(ClaimTypes.NameIdentifier, player.Id.ToString()),
                new Claim(ClaimTypes.Name, player.Username),
                new Claim(VersionClaim, player.SessionVersion.ToString())
            ],
            expires: DateTime.UtcNow.Add(Lifetime),
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    // Ends every token the player holds. Save the player afterwards.
    public static void EndAll(Player player) => player.SessionVersion++;

    // Runs on every signed-in request: the token must belong to a player who still exists, is not banned,
    // and has not ended their sessions since it was issued. Tokens from before versions existed count as version 0.
    public static async Task Validate(TokenValidatedContext context)
    {
        if (!Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var playerId))
        {
            context.Fail("This session is not valid.");
            return;
        }
        var version = int.TryParse(context.Principal?.FindFirstValue(VersionClaim), out var parsed) ? parsed : 0;
        var db = context.HttpContext.RequestServices.GetRequiredService<RuneDbContext>();
        var player = await db.Players.AsNoTracking().Where(x => x.Id == playerId)
            .Select(x => new { x.Banned, x.SessionVersion }).FirstOrDefaultAsync(context.HttpContext.RequestAborted);
        if (player is null || player.Banned || player.SessionVersion != version)
            context.Fail("This session has ended. Sign in again.");
    }
}
