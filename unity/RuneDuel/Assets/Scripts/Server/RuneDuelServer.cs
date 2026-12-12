using System;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace RuneDuel.Server
{
    // Talks to the same game server the website uses, so accounts, ranks and duels are shared.
    // Every call goes to {BaseUrl}/api/v1/...; the website forwards those to the server on Render.
    public static class RuneDuelServer
    {
        // The live game. For a server on this computer use "http://localhost:5187".
        public static string BaseUrl = "https://rune-duel-two.vercel.app";

        // Set after a successful log in; sent with every call that needs a signed-in player.
        public static string Token { get; private set; }
        public static bool SignedIn => !string.IsNullOrEmpty(Token);

        [Serializable] class LoginBody { public string identifier; public string password; }
        [Serializable] class LoginReply { public string token; public bool needsClass; }
        [Serializable] class ErrorReply { public string code; public string message; }

        public sealed class Result
        {
            public bool Ok;
            public long Status;
            public string Json;   // the raw reply, for JsonUtility.FromJson<T>
            public string Error;  // a message to show the player when Ok is false
        }

        // True when the server answers. The free server sleeps when idle, so the first call can take ~30 seconds.
        public static async Awaitable<bool> IsAwake()
        {
            var result = await Send("GET", "/api/v1/health", null, 60);
            return result.Ok;
        }

        // Logs in with a username or email and password, and keeps the token for later calls.
        public static async Awaitable<Result> LogIn(string usernameOrEmail, string password)
        {
            var body = JsonUtility.ToJson(new LoginBody { identifier = usernameOrEmail, password = password });
            var result = await Send("POST", "/api/v1/auth/login", body);
            if (result.Ok) Token = JsonUtility.FromJson<LoginReply>(result.Json).token;
            return result;
        }

        public static void LogOut() => Token = null;

        // The signed-in player's profile (name, class, league, coins...).
        public static Awaitable<Result> Me() => Send("GET", "/api/v1/me");

        // The game's rules and content: classes, runes, spells, forms and leagues.
        public static Awaitable<Result> Content() => Send("GET", "/api/v1/content");

        public static async Awaitable<Result> Send(string method, string path, string json = null, int timeoutSeconds = 30)
        {
            using var request = new UnityWebRequest(BaseUrl.TrimEnd('/') + path, method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = timeoutSeconds
            };
            if (json != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            if (SignedIn) request.SetRequestHeader("Authorization", "Bearer " + Token);

            await request.SendWebRequest();

            var reply = request.downloadHandler.text;
            var result = new Result { Status = request.responseCode, Json = reply };
            if (request.result == UnityWebRequest.Result.Success)
            {
                result.Ok = true;
                return result;
            }
            if (request.result == UnityWebRequest.Result.ConnectionError)
                result.Error = "Could not reach the game server. Check your connection.";
            else
            {
                ErrorReply error = null;
                try { error = JsonUtility.FromJson<ErrorReply>(reply); } catch (ArgumentException) { }
                result.Error = string.IsNullOrEmpty(error?.message) ? $"The server said no ({request.responseCode})." : error.message;
            }
            return result;
        }
    }
}
