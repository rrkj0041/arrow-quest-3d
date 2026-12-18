# Build Guide

Unity version: **6000.3.30f1** (Unity 6.3 LTS). Other 6000.3.x versions should work.

## 0. One-time setup
1. Open Unity Hub > **Installs** > the 6000.3.30f1 gear icon > **Add modules**:
   - **WebGL Build Support** (needed for the web build)
   - **Android Build Support** with **OpenJDK** and **Android SDK & NDK Tools** (needed for APK/AAB)
2. Unity Hub > **Projects** > **Add** > choose the `ArrowQuest3D` folder, then open it.
3. Wait for the first import. `Arrow Quest > Run Project Setup` runs by itself and creates
   the scene, URP asset, TMP resources and config assets. You can re-run it from the menu any time
   (it never overwrites assets that already exist).

## 1. Play in the editor
Open `Assets/Scenes/Main.unity` and press Play. Use the Game view's aspect menu to try a
portrait phone size (for example 1080x1920).

## 2. WebGL build
Menu: **Arrow Quest > Build > WebGL**. Output: `Builds/WebGL/ArrowQuest3D/`.

Command line (PowerShell):
```powershell
& "E:\Unity\Editors\6000.3.30f1\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\Sam\Downloads\ArrowQuest3D" -executeMethod ArrowQuest.EditorTools.BuildScript.BuildWebGL -logFile Logs\webgl.log
```

Test it locally (a WebGL build cannot be opened by double-clicking `index.html`):
```powershell
cd C:\Users\Sam\Downloads\ArrowQuest3D\Builds\WebGL\ArrowQuest3D; python -m http.server 8080
```
Then open http://localhost:8080. The build uses Gzip compression with decompression fallback,
so it works on simple static hosts (GitHub Pages, itch.io, Netlify).

## 3. Android APK (testing)
Menu: **Arrow Quest > Build > Android APK (test)**. Output: `Builds/Android/ArrowQuest3D.apk`.
```powershell
& "E:\Unity\Editors\6000.3.30f1\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\Sam\Downloads\ArrowQuest3D" -executeMethod ArrowQuest.EditorTools.BuildScript.BuildAndroidApk -logFile Logs\android.log
```
Install on a phone with USB debugging on: `adb install -r Builds\Android\ArrowQuest3D.apk`
(or copy the APK to the phone and open it). Without a keystore the debug key is used, which is fine for testing.

## 4. Android App Bundle (Google Play)
The game is published as **Slinqo** (package `com.slinqo.game`), an update of the existing Slinqo app,
so it must be signed with Slinqo's upload key. That key is not kept on this laptop or in git.
1. Raise `ReleaseVersion` and `ReleaseVersionCode` in `Assets/Scripts/Editor/ProjectSetup.cs` for every upload
   (2.0.0 / 10 was the first 3D release).
2. Build a debug-signed bundle:
```powershell
$env:ARROWQUEST_SIGN_LATER = "1"
& "E:\Unity\Editors\6000.3.30f1\Editor\Unity.exe" -batchmode -quit -projectPath "C:\Users\Sam\Downloads\ArrowQuest3D" -executeMethod ArrowQuest.EditorTools.BuildScript.BuildAndroidAab -logFile Logs\aab.log
```
3. Re-sign it with the upload key where the key is kept:
   `tools/sign-aab.sh ArrowQuest3D.aab Slinqo-X.Y.Z.aab slinqo-release.jks password.txt slinqo`
   (Alternatively set ARROWQUEST_KEYSTORE / _KEYSTORE_PASS / _KEY_ALIAS / _KEY_PASS and build directly.
   Without either, the release AAB build stops, so a debug-signed bundle can't be uploaded by mistake.)

Store screenshots (1080x1920): run the Windows build with
`-popupwindow -screen-fullscreen 0 -screen-width 360 -screen-height 640 -shotSuperSize 3 -screenshotTour <folder>`.

## 5. Tests
Window > General > **Test Runner** > EditMode > Run All, then PlayMode > Run All.

Command line:
```powershell
& "E:\Unity\Editors\6000.3.30f1\Editor\Unity.exe" -batchmode -projectPath "C:\Users\Sam\Downloads\ArrowQuest3D" -runTests -testPlatform EditMode -testResults Logs\editmode-results.xml -logFile Logs\editmode.log
```
```powershell
& "E:\Unity\Editors\6000.3.30f1\Editor\Unity.exe" -batchmode -projectPath "C:\Users\Sam\Downloads\ArrowQuest3D" -runTests -testPlatform PlayMode -testResults Logs\playmode-results.xml -logFile Logs\playmode.log
```

Level check without the test runner: menu **Arrow Quest > Validate All Levels**.

## 6. Ads (not active)
The game ships with `TestAdsProvider` only. To use a real network later: install its SDK,
write a class implementing `IAdsProvider`, add your own IDs to the `AdsConfig` asset (not in code)
and test with the network's test IDs first.
