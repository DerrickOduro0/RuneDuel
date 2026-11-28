using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using static RuneReign.Api.Duels;

namespace RuneReign.Api;

// Development-only shortcuts. Off in Production.
public static class TestEndpoints
{
    public static void MapTestEndpoints(this WebApplication app)
    {
        app.MapPost("/api/v1/test/results", async (TestResultRequest request, ClaimsPrincipal user, RuneDbContext db, GameRules r, IWebHostEnvironment env) =>
        {
            if (env.IsProduction()) return ApiError("disabled", "Test endpoints are disabled in production.", 404);
            var player = await CurrentPlayer(user, db);
            if (player is null || request.Win is null) return ApiError("validation_error", "Provide win: true or false.", 400);
            var next = LeagueEngine.RecordResult(new LeagueState(player.League, player.Points, player.SeasonWins), request.Win.Value, r);
            player.League = next.League; player.Points = next.Points; player.SeasonWins = next.SeasonWins; player.SeasonMatches++;
            await db.SaveChangesAsync();
            return Results.Ok(PlayerDto(player, r));
        }).RequireAuthorization();

        app.MapPost("/api/v1/test/wheel", async (RuneDbContext db, GameRules r, IWebHostEnvironment env) =>
        {
            if (env.IsProduction()) return ApiError("disabled", "Test endpoints are disabled in production.", 404);
            await WheelWorker.Turn(db, r, LeagueEngine.SeasonKey(DateTime.UtcNow));
            return Results.Ok(new { status = "completed" });
        }).RequireAuthorization();
    }
}
