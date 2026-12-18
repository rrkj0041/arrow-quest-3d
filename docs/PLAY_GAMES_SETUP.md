# Cloud save with Google Play Games (Slinqo 3D 2.1)

The game already has the cloud-save code (`Assets/Scripts/Core/CloudSaveService.cs`). It stays
switched off ("Google Play Games: coming soon" in Settings) until these steps are done, because it
needs a Play Games Services project and the Google plugin.

## 1. Play Console (owner does this, about 20 minutes)
1. Play Console > Slinqo > **Grow users > Play Games Services > Setup and management > Configuration**.
2. Choose **No, my game doesn't use Google APIs** > create a new Play Games Services project.
3. **Credentials > Add credential > Android**: package `com.slinqo.game`. Create the OAuth client in
   Google Cloud when asked, using the **App signing key SHA-1** from
   *Test and release > Setup > App signing* (Play App Signing key, not the upload key).
   Add a second Android credential with the **upload key SHA-1** too, so test builds can sign in.
4. **Saved games: ON** (Configuration > Properties).
5. **Testers**: add your Gmail and the closed-test testers' emails.
6. **Publish** the Play Games Services configuration (Review and publish). Testers can use it before that.
7. Copy the **resources XML** (Configuration > Credentials > "Get resources").

## 2. Unity (on the laptop)
1. Download the latest `GooglePlayGamesPlugin-*.unitypackage` from
   https://github.com/playgameservices/play-games-plugin-for-unity/releases and import it.
2. **Window > Google Play Games > Setup > Android setup**: paste the resources XML, Setup.
3. **Player Settings > Other Settings > Scripting Define Symbols (Android)**: add `SLINQO_PLAY_GAMES`.
4. Build. In Settings, **CLOUD SAVE** signs in and uploads; every finished level uploads again.

## How conflicts are handled
On sign-in the cloud copy is downloaded. If it has more progress (higher level unlocked, then more
stars, then more arrows, then newer) it replaces the phone's progress; otherwise the phone's copy is
uploaded. The two are never mixed, so coins cannot be duplicated (`CloudSaveMerge.cs`).
