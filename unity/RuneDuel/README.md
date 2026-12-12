# Rune Duel for Unity

The Unity version of Rune Duel. It uses the same game server as the website, so players share accounts, ranks and duels.

## Open it

1. Open **Unity Hub**, choose **Add > Add project from disk**, and pick this `unity/RuneDuel` folder.
2. Use Unity **6000.4.1f1** (Hub offers to install it if missing).
3. Open `Assets/Scenes/Login` and press **Play**. Set the Game view to a portrait size (for example 1080x1920): the game is laid out for phones first.

## What is here

- `Assets/Scenes/Login.unity`: the first screen. Log in, create an account, or get a password reset email. Once signed in it shows your name, class, league, coins and gems, and remembers you next time.
- `Assets/UI/Login/LoginScreen.cs`: what the login screen does.
- `Assets/Editor/LoginSceneBuilder.cs`: lays out the login scene. After changing the layout there, use **Rune Duel > Rebuild Login Scene**.
- `Assets/Scripts/Server/RuneDuelServer.cs`: log in, sign up, forgot password, profile and game content calls to the server. Change `BaseUrl` to `http://localhost:5187` to use a server on this computer.

## Building for Android

Add the **Android Build Support** module to 6000.4.1f1 in Unity Hub (Installs > ⚙ > Add modules), then switch the platform in **File > Build Profiles**.
