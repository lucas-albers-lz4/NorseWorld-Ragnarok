# Midgard touch experiment

First slice of [#128](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/128).
Both clients use the C# engine at `7074f83d839841fa57267913ed8b91b376a6cb39`
with one host override for locating data. The desktop default is unchanged.
Each app unpacks its own copy of the Viking slot 8 fixture and static game
data into a writable sandbox. Nothing reads or replaces desktop saves.

Use the eight directions and Wait. Gold corners mark the player. Dim
terrain is explored but out of sight. Both clients use the same 11×9 map
and classic 32×30 sprites. The shared renderer reads the bundled TGA
files directly and draws terrain, visible items and creatures in order.
A missing creature sprite gets cyan corners. A missing barrier sprite
gets coral corners. Rendering uses static frames. There is no audio,
character creation, spellcasting, targeting, dialogue or shop interface yet.
The temporary headless host
cannot answer prompts. Forced turns and death can stop this experiment.
Clearing app or site data discards both saves.

## Touch controls

- **Inventory** shows equipped gear, pack contents, carrying weight and
  items underfoot. Select an item to equip, remove, drop, eat or drink.
  Remove equipped gear before dropping it.
- **Actions** offers pickup, waiting and recent messages. Choose a specific
  item to pick up. The message history covers the current session.
- **Character** shows health, magic, experience, attributes and load.
- **Menu** offers help, a separate manual save and a confirmed restart.
  New game returns to the starting Viking fixture. Load game appears
  after a manual save. Both restart and load replace the autosave only.
  Save game asks before overwriting a previous manual save.

Browsing costs no turns. Item commands use the engine action loop.
Manual and automatic saves stay on the current device and browser origin.

## Build and test

From the repository root with the .NET 11 SDK on PATH, run the following.

```sh
./dev_info/ensure-sibling-libs.sh
cd project/net11/Mobile
dotnet run --project Smoke --disable-build-servers
```

Both clients use `Shared/Midgard.cs` for data loading, actions, visibility,
and checkpoint creation. The smoke test decodes every bundled sprite and checks the Viking and
guard placement. It also waits, steps west, restores the
checkpoint in a new directory and waits through turn 30. A restored
Viking should have 30 HP at (32, 11). These commands test only a starting
village route. They cannot establish combat or full quest parity.

## Offline browser

From the Mobile directory, publish the release build. Serve the contents
of wwwroot over HTTPS or on localhost. The development service worker
intentionally does not cache assets.

```sh
dotnet publish Browser/Browser.csproj -c Release --disable-build-servers -o Browser/bin/site
python3 -m http.server 48761 --bind 127.0.0.1 -d Browser/bin/site/wwwroot
```

Open http://127.0.0.1:48761/ and allow the service worker to finish installing
before going offline. Use the same profile and origin when resuming. A
phone needs its own secure origin. The desktop localhost address only
works on the computer running the server.

For the automated test use a second terminal in Mobile. Set CHROME to the
browser executable if needed. The script opens an isolated browser profile.

```sh
evidence=$(mktemp -d)
npm install --prefix "$evidence" playwright-core
cp check-browser.cjs "$evidence/"
(cd "$evidence" && node check-browser.cjs)
```

A single IndexedDB transaction replaces the current checkpoint after an
action. The service worker caches a versioned application separately.
The browser build keeps trimming off for this first compatibility check.

## Native Android

Use Homebrew on Linux for the JDK and SDK command tools. Install the SDK
packages with Google's package manager after reviewing the license. Use
the .NET SDK that owns the Android workload. Commands assume x86-64 Linux
and the SDK layout used for this experiment.

```sh
brew install openjdk@21
brew install --cask android-commandlinetools
export JAVA_HOME="$(brew --prefix openjdk@21)/libexec"
export ANDROID_HOME="$HOME/Android/Sdk"
export PATH="$JAVA_HOME/bin:$ANDROID_HOME/platform-tools:$PATH"
sdkmanager --sdk_root="$ANDROID_HOME" 'platforms;android-37.0' 'build-tools;37.0.0' 'platform-tools'
dotnet workload install android --skip-manifest-update
for abi in android-arm64 android-x64; do
    dotnet build Android/Midgard.Android.csproj --disable-build-servers \
        -p:RuntimeIdentifier="$abi" -p:AndroidSdkDirectory="$ANDROID_HOME" \
        -p:JavaSdkDirectory="$JAVA_HOME"
done
```

Use the `*-Signed.apk` under `Android/bin/Debug/net11.0-android/android-arm64/`
for an ARM64 phone. Use `android-x64` for an x86-64 emulator. Assemblies
are embedded for sideload testing. These packages use a local debug
signature, have their own app ID and require Android API 24 or later.

The native client writes the three game files as one zip in app-private
storage, flushes a temporary file, then renames it over the prior checkpoint.
The work currently runs on the UI thread. Measure latency and interruption
recovery on hardware before deciding how to schedule saves.

### Optional Linux emulator

Use the environment from the Android build above. Check that the current
user can read and write /dev/kvm before downloading a system image. If
the kernel reports SVM disabled by BIOS on AMD, enable SVM Mode in UEFI
and reboot. See [Android's acceleration guide](https://developer.android.com/studio/run/emulator-acceleration).

Run the setup once, then use the last command for subsequent launches.

```sh
image='system-images;android-36;google_apis;x86_64'
sdkmanager --sdk_root="$ANDROID_HOME" emulator "$image"
"$ANDROID_HOME/emulator/emulator" -accel-check
# Point Homebrew's avdmanager at the SDK containing the downloaded image.
export AVDMANAGER_OPTS="-Dcom.android.sdkmanager.toolsdir=$ANDROID_HOME/cmdline-tools/latest"
avdmanager create avd --name Midgard36 --device pixel_7 --package "$image"
"$ANDROID_HOME/emulator/emulator" -avd Midgard36 -gpu host
```

After the phone boots, use `adb -e install -r /path/to/Midgard-x64.apk`
from another terminal with platform-tools on PATH and one emulator running.
Open the app, wait once, step west and rotate. Force stop the app in
Android settings, then reopen it and check turn 2 and position (32, 11).

## First results and next checks

On Linux the shared smoke test and Chrome touch simulation passed 30
actions. Chrome resumed offline at turns 2 and 30 in a 390×844 portrait
and 844×390 landscape test. Both Android APKs built and passed signature
and ABI inspection. The x86-64 APK passed the same route on an Android 16
Pixel 7 emulator with KVM and host graphics. After force stops at turns 2
and 30 it reopened in landscape and portrait respectively, with 30 HP at
(32, 11). At turn 30 the message reset to the village entry text on reload.
The test does not establish full state equivalence. The ARM64 build still
needs a physical phone test. No platform has been selected.

Next, use the same physical Android phone for both clients
before comparing startup, storage, touch accuracy and recovery. Add real
prompt handling and test cancellation before extending the route.

## GitHub Pages

[Play the prototype](https://lucas-albers-lz4.github.io/NorseWorld-Ragnarok/).
Open it online first and let the service worker finish caching the game.
Saves stay in this browser profile. Close all game tabs and reopen online
to pick up a deployed update. Pre-release saves may break across builds.

The fork publishes the root of the dedicated `gh-pages` branch. Only
publish a committed revision that is available on the fork. From the
repository root with the pinned SDK on PATH, prepare and test a preview.

```sh
work=$(mktemp -d)
./dev_info/build-pages.sh "$work/NorseWorld-Ragnarok"
python3 -m http.server 48761 --bind 127.0.0.1 -d "$work"
```

Run the browser check described above with
`http://127.0.0.1:48761/NorseWorld-Ragnarok/` as its URL argument.
After it passes, stop the preview and update the deployment branch
from the same shell. The separate clone contains generated files only.

```sh
git clone --single-branch --branch gh-pages "$(git remote get-url origin)" "$work/site"
rsync -a --delete --exclude='.git' "$work/NorseWorld-Ragnarok/" "$work/site/"
git -C "$work/site" add -Af
git -C "$work/site" commit -m "Publish Midgard $(git rev-parse --short HEAD)"
git -C "$work/site" push origin gh-pages
```

The commit ID in SOURCE.txt identifies the build. No tag or version
increment is needed. To roll back a deployment, revert its commit on
`gh-pages` and push that branch.
