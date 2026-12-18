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

        const string TokenKey = "runeduel.token";

        // Set after logging in or signing up, and kept on this device so the player stays signed in.
        public static string Token { get; private set; } = PlayerPrefs.GetString(TokenKey, "");
        public static bool SignedIn => !string.IsNullOrEmpty(Token);

        [Serializable] class LoginBody { public string identifier; public string password; }
        [Serializable] class RegisterBody { public string username; public string email; public string password; }
        [Serializable] class ForgotBody { public string identifier; }
        [Serializable] class MessageReply { public string message; }
        [Serializable] class TokenReply { public string token; public bool needsClass; }
        // Errors come back as {"error": {"code": "...", "message": "..."}}.
        [Serializable] class ErrorReply { public string code; public string message; }
        [Serializable] class ErrorEnvelope { public ErrorReply error; }

        // The parts of /api/v1/me the game shows so far.
        [Serializable]
        public class Profile
        {
            public string username;
            public string className;
            public int league;
            public string leagueName;
            public int points;
            public int coins;
            public int gems;
        }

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
            return KeepToken(await Send("POST", "/api/v1/auth/login", body));
        }

        // Creates an account (3-20 letters, numbers or underscores; password of 8 or more) and signs in.
        public static async Awaitable<Result> SignUp(string username, string email, string password)
        {
            var body = JsonUtility.ToJson(new RegisterBody { username = username, email = email, password = password });
            return KeepToken(await Send("POST", "/api/v1/auth/register", body));
        }

        // Emails a one-hour reset link (it opens the website). The reply is the same whether or not the account exists.
        public static async Awaitable<Result> ForgotPassword(string usernameOrEmail)
        {
            var result = await Send("POST", "/api/v1/auth/forgot", JsonUtility.ToJson(new ForgotBody { identifier = usernameOrEmail }));
            if (result.Ok) result.Error = JsonUtility.FromJson<MessageReply>(result.Json).message;
            return result;
        }

        static Result KeepToken(Result result)
        {
            if (result.Ok) SetToken(JsonUtility.FromJson<TokenReply>(result.Json).token);
            return result;
        }

        static void SetToken(string token)
        {
            Token = token ?? "";
            PlayerPrefs.SetString(TokenKey, Token);
            PlayerPrefs.Save();
        }

        public static void LogOut() => SetToken("");

        // The signed-in player's profile (name, class, league, coins...). A stale token signs the player out.
        public static async Awaitable<(Profile profile, string error)> Me()
        {
            var result = await Send("GET", "/api/v1/me");
            if (result.Ok) return (JsonUtility.FromJson<Profile>(result.Json), null);
            if (result.Status == 401) LogOut();
            return (null, result.Error);
        }

        // The game's rules and content: classes, runes, spells, forms and leagues.
        public static Awaitable<Result> Content() => Send("GET", "/api/v1/content");

        [Serializable] public class RuneInfo { public string name; public string symbol; public string meaning; }
        [Serializable] public class ClassInfo { public string name; public string playstyle; public string coreRule; public RuneInfo[] runes; }
        [Serializable] public class GameContent { public ClassInfo[] classes; }
        [Serializable] class ChooseClassBody { public string className; }

        // The four classes with their rules and runes, as the server describes them.
        public static async Awaitable<(GameContent content, string error)> LoadContent()
        {
            var result = await Content();
            return result.Ok ? (JsonUtility.FromJson<GameContent>(result.Json), null) : (null, result.Error);
        }

        // Picks the player's class. It is permanent for the season.
        public static Awaitable<Result> ChooseClass(string className) =>
            Send("PUT", "/api/v1/me/class", JsonUtility.ToJson(new ChooseClassBody { className = className }));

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
                try { error = JsonUtility.FromJson<ErrorEnvelope>(reply)?.error; } catch (ArgumentException) { }
                result.Error = string.IsNullOrEmpty(error?.message) ? $"The server said no ({request.responseCode})." : error.message;
            }
            return result;
        }
    }
}
