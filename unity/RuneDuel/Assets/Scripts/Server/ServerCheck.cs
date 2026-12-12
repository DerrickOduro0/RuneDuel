using UnityEngine;

namespace RuneDuel.Server
{
    // On pressing Play, checks the game server answers and writes the result to the Console.
    public static class ServerCheck
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static async void Run()
        {
            Debug.Log($"Rune Duel: checking the game server at {RuneDuelServer.BaseUrl} (it can take ~30 s to wake up)...");
            if (!await RuneDuelServer.IsAwake())
            {
                Debug.LogWarning("Rune Duel: the game server did not answer.");
                return;
            }
            var content = await RuneDuelServer.Content();
            Debug.Log(content.Ok
                ? $"Rune Duel: connected. Game content received ({content.Json.Length} characters)."
                : $"Rune Duel: server is up, but content failed: {content.Error}");
        }
    }
}
