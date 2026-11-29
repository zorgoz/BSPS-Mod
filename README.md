# PlayStream

PlayStream is a standalone BSIPA plugin for Beat Saber 1.46.0. It adds **Play in order** and **Play Shuffled** beneath the active Solo song list. It reads the list after Beat Saber has applied its current source, sort, filters, and any third-party playlist changes, so native Favorites, All Songs, packs, and BSPP-provided playlists use the same controls.

Both controls are enabled as soon as the native displayed list contains songs; a song does not need to be selected first. The mod keeps the selected characteristic, gameplay type, and difficulty when present. Otherwise it reads Solo's native last-selected characteristic and difficulty from `PlayerData`, then selects the first compatible song through the standard detail panel. Songs without that exact combination are silently omitted. A shuffled list is randomized once when the button is pressed.

Results remain open until the native **Continue** action is pressed. PlayStream advances after that action and leaves Beat Saber's completion callback path untouched, allowing score-recording hooks such as BSPP's to run normally. It uses the native Solo Play action for every song, including the normal prompt and transition flow. Leaving Solo, starting another song flow, changing the displayed source, or taking a non-clear/non-failed exit cancels the stream.

While a PlayStream is active, its results screen adds **Stop** to the right of Continue. Restart, Continue, and Stop use one-quarter, one-half, and one-quarter of the status banner's full row width. Continue shows `Continue: n/total`, where `n` is the next song position (starting at 2 after the first song) and clamps to `total/total` on the final results screen. Stop cancels the queue first and then invokes the original Continue button, so the native results dismissal remains unchanged. The extra button is removed and the original native transforms, caption, and localization state are restored when results closes.

## Requirements

- A complete 64-bit Beat Saber 1.46.0 installation.
- BSIPA 4.3.7 or another compatible 4.x release.
- Windows PowerShell 5.1 or later for the supplied scripts.
- The .NET SDK only when building or deploying from source.

`PlayStream` does not require BSML, SiraUtil, BSManager, or any game-data dependency. Its manifest declares only BSIPA.

## Prepare BSIPA

Keep Beat Saber closed and run:

```powershell
.\Initialize-Modding.ps1 -GameDir 'C:\Games\Beat Saber 1.46.0'
```

The script accepts an existing compatible BSIPA 4.x installation. If BSIPA is absent or older than 4.3.7, it downloads the pinned official 4.3.7 x64/.NET Framework package, verifies its SHA-256 hash, extracts it, and runs `IPA.exe -n`. Incompatible or partial installations stop without being overwritten.

## Build and deploy

With BSIPA already prepared, run:

```powershell
.\Deploy-PlayStream.ps1 -GameDir 'C:\Games\Beat Saber 1.46.0'
```

The deployment script builds Release from the selected instance's managed references and copies only `PlayStream.dll` into `Plugins`. It refuses to deploy while Beat Saber is running and verifies the copied file's SHA-256.

For a build without deployment:

```powershell
dotnet build .\PlayStream.csproj -c Release -p:BeatSaberDir='C:\Games\Beat Saber 1.46.0'
```

The build output is `bin\Release\net472\PlayStream.dll`.

Run the focused no-initial-selection readiness regression with:

```powershell
dotnet run --project .\Tests\PlayStream.RegressionTests.csproj -c Release
```

## Runtime seams

- `LevelCollectionTableView._beatmapLevels` is observed after each native `SetData` call. This is the displayed post-filter/post-sort order, rather than a reconstructed pack or playlist.
- The controls reuse the native Solo Play button as their visual template and sit below the native list.
- Each queued song is selected through `LevelCollectionNavigationController.SelectLevel`; PlayStream waits until the native detail view's exact key matches and its existing Play button is interactable, then invokes that button. The wait is based on current button/key state rather than a one-shot content event, because Beat Saber's detail view emits `Inactive` during gameplay and may not re-emit ownership readiness after returning.
- Results use a postfix observation of the private native Continue handler. The handler still executes first. PlayStream observes the `Task` returned by the original `DismissViewController` call and does not select the next song until that task completes, which occurs after Beat Saber's flow `TransitionDidFinish`. It does not replace or consume the completion event.
- Standard level completion is observed only to arm Continue or cancel on exits. No completion callback is wrapped or replaced.

UI positioning and interaction require an in-game VR smoke test on a real Beat Saber 1.46.0 client; compilation alone cannot verify controller-button hit testing or menu dimensions.

## Disclaimer and development

This is an unofficial community mod, not affiliated with or endorsed by Beat Saber or its developers. It was developed iteratively with GitHub Copilot assistance, using C# and the .NET SDK, inspection of Beat Saber 1.46.0 managed assemblies with ILSpy, focused checks, logs, and player feedback. It uses BSIPA and Harmony; those projects and Beat Saber remain subject to their own licenses.

The mod is provided as-is, without warranty. Back up your game and profile data before installing or updating it.

The source in this repository is licensed under the [MIT License](LICENSE).
