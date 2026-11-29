using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RuneReign.Domain;
using Xunit;

namespace RuneReign.Tests.Api;

[Collection(ApiCollection.Name)]
public sealed class CodexApiTests(ApiFactory api)
{
    private static IEnumerable<JsonElement> Items(JsonElement parent, string name) => parent.GetProperty(name).EnumerateArray();

    [Fact]
    public async Task ContentCarriesEverythingTheCodexShows()
    {
        var content = await ApiFactory.Ok(await api.Anonymous().GetAsync("/api/v1/content"));
        var codex = content.GetProperty("codex");

        // All 24 runes, each with its symbol, meaning, class and effect.
        var runes = Items(codex, "runes").ToList();
        Assert.Equal(24, runes.Count);
        Assert.All(runes, r =>
        {
            foreach (var field in new[] { "name", "symbol", "meaning", "className", "effect" })
                Assert.False(string.IsNullOrWhiteSpace(r.GetProperty(field).GetString()), $"{r} has no {field}");
        });
        var kenaz = runes.Single(r => r.GetProperty("name").GetString() == "Kenaz");
        Assert.Equal("Flamecaller", kenaz.GetProperty("className").GetString());
        Assert.Equal("4 damage · Burn 2", kenaz.GetProperty("effect").GetString());
        // Each rune lists its eight named spells, one per D8 face.
        var spells = kenaz.GetProperty("spells").EnumerateArray().ToList();
        Assert.Equal(8, spells.Count);
        Assert.Equal("Fireball", spells[0].GetProperty("name").GetString());
        Assert.Equal("Bolt", spells[0].GetProperty("form").GetString());
        // The effects glossary.
        Assert.Contains(Items(codex, "effects"), e => e.GetProperty("key").GetString() == "burn");

        // Each class has its rule, playstyle and a guide.
        var classes = Items(codex, "classes").ToList();
        Assert.Equal(4, classes.Count);
        Assert.All(classes, c =>
        {
            foreach (var field in new[] { "name", "playstyle", "coreRule", "guide" })
                Assert.False(string.IsNullOrWhiteSpace(c.GetProperty(field).GetString()), $"{c} has no {field}");
        });

        // The written sections, with their tokens filled in.
        var sections = Items(codex, "sections").ToDictionary(x => x.GetProperty("key").GetString()!, x => x.GetProperty("text").GetString()!);
        foreach (var key in new[] { "dice", "triangle", "reading", "mana", "health", "talismans", "league", "wheel" })
            Assert.True(sections.ContainsKey(key), $"no {key} section");
        Assert.DoesNotContain(sections.Values, text => text.Contains('{'));
        Assert.Contains($"{CombatEngine.FormPickCost} mana", sections["mana"]);
        Assert.Contains("Apprentice", sections["league"]);

        // The rest of the codex comes from data the content already sent.
        Assert.Equal(8, Items(content, "forms").Count());
        Assert.All(Items(content, "forms"), f => Assert.False(string.IsNullOrWhiteSpace(f.GetProperty("blurb").GetString())));
        Assert.Equal(3, Items(content, "states").Count());
        Assert.NotEmpty(Items(content, "talismans"));
        Assert.Equal(CombatEngine.RerollManaCost, content.GetProperty("rules").GetProperty("rerollManaCost").GetInt32());
    }

    [Fact]
    public async Task CodexTextIsEditedThroughGameSettings()
    {
        var original = "";
        await api.Db(async db => original = (await db.GameSettings.SingleAsync(x => x.Key == "Codex.Wheel")).Value);
        try
        {
            await api.Setting("Codex.Wheel", "The Wheel turns. Champions need {MinimumChampionMatches} matches.");
            var content = await ApiFactory.Ok(await api.Anonymous().GetAsync("/api/v1/content"));
            var wheel = Items(content.GetProperty("codex"), "sections").Single(x => x.GetProperty("key").GetString() == "wheel");
            Assert.Equal("The Wheel turns. Champions need 30 matches.", wheel.GetProperty("text").GetString());
        }
        finally
        {
            await api.Setting("Codex.Wheel", original);
        }
    }

    [Fact]
    public async Task TutorialDuelFollowsItsLessons()
    {
        var player = await api.NewPlayer("Frostwarden");
        var matchId = (await player.PostOk("/api/v1/shade/start", new { difficulty = "tutorial" })).GetProperty("matchId").GetGuid();
        var table = await player.GetOk($"/api/v1/combat/{matchId}");
        // The talisman lesson needs a talisman, so one is lent for the tutorial.
        Assert.Equal(ShadeBot.TutorialTalisman, table.GetProperty("myTalisman").GetProperty("key").GetString());

        for (var turn = 1; turn <= ShadeBot.TutorialLessons; turn++)
        {
            Assert.Equal("active", table.GetProperty("status").GetString());
            Assert.Equal(turn, table.GetProperty("turn").GetInt32());
            var shadeForm = table.GetProperty("opponentDice").GetProperty("formState").GetString()!;
            // Play the same state every round: the script, not the player, decides how the clash goes.
            table = await player.PostOk($"/api/v1/combat/{matchId}/action", new { state = "Break" });
            var shade = table.GetProperty("opponentRoll").GetProperty("State").GetString();
            var expected = ShadeBot.LessonFor(turn) switch
            {
                TutorialLesson.Dice => "Break",
                TutorialLesson.Reading or TutorialLesson.ClassRule => shadeForm,
                _ => "Flow"
            };
            Assert.Equal(expected, shade);
            // Before the last lesson nobody can fall.
            if (turn < ShadeBot.TutorialLessons)
                Assert.True(table.GetProperty("myHp").GetInt32() > 0 && table.GetProperty("opponentHp").GetInt32() > 0);
        }
        // Done with the tutorial: the reward is paid once.
        var done = await player.PostOk("/api/v1/tutorial/complete", new { finished = true });
        Assert.True(done.GetProperty("reward").GetInt32() > 0);
        Assert.Equal(0, (await player.PostOk("/api/v1/tutorial/complete", new { finished = true })).GetProperty("reward").GetInt32());
    }
}
