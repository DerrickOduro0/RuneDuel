# Rune Duel for Unity

The Unity version of Rune Duel. It uses the same game server as the website, so players share accounts, ranks and duels.

## Open it

1. Open **Unity Hub**, choose **Add > Add project from disk**, and pick this `unity/RuneDuel` folder.
2. Use Unity **6000.4.1f1** (Hub offers to install it if missing).
3. Open `Assets/Scenes/SampleScene` and press **Play**. The Console shows whether the game server answered.

## What is here

- `Assets/Scripts/Server/RuneDuelServer.cs`: log in, profile and game content calls to the server. Change `BaseUrl` to `http://localhost:5187` to use a server on this computer.
- `Assets/Scripts/Server/ServerCheck.cs`: checks the server when you press Play.

## Building for Android

Add the **Android Build Support** module to 6000.4.1f1 in Unity Hub (Installs > ⚙ > Add modules), then switch the platform in **File > Build Profiles**.
