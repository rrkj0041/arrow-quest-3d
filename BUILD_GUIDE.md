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
1. Create a keystore once (Unity: Project Settings > Player > Android > Publishing Settings >
   Keystore Manager), and keep it and its passwords safe and private.
2. Set the signing details as environment variables for the session (never commit them):
```powershell
$env:ARROWQUEST_KEYSTORE = "C:\path\to\arrowquest.keystore"; $env:ARROWQUEST_KEYSTORE_PASS = "<keystore password>"; $env:ARROWQUEST_KEY_ALIAS = "<alias>"; $env:ARROWQUEST_KEY_PASS = "<key password>"
```
3. Menu **Arrow Quest > Build > Android App Bundle (AAB, release)** or `-executeMethod ArrowQuest.EditorTools.BuildScript.BuildAndroidAab`.
   Output: `Builds/Android/ArrowQuest3D.aab`. Increase `Bundle Version Code` in Player Settings for every upload.

Package id: `com.arrowquest.arrowquest3d` (change it in Player Settings before publishing if you want your own).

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
