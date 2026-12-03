# iOS checks

Sandwright targets a landscape iPhone. Signed device builds come from GitHub Actions on a macOS runner (`.github/workflows/ios-ipa.yml`). This Windows machine runs the simulation checks and the iPhone-shaped layout checks. A living iPhone pass still needs the IPA installed from that artifact.

## IPA on GitHub

The `Build IPA` job runs on `macos-latest` after the simulation checks. It publishes `ios/Sandwright.iOS` with the .NET iOS workload (`net10.0-ios`, ARM64, bundle id `com.sandwright.dunes`) and `Tools/pack-dotnet-ipa.sh`. The previous run failed in the Unity license gate because `UNITY_LICENSE` / `UNITY_SERIAL` are not set; Unity Editor will not start on the runner without that file, so the artifact is this player instead.

The job signs with an ad-hoc identity (`-`) and does not need Apple secrets. Installing that IPA on a phone still needs a development certificate and a provisioning profile. The artifact is named `Sandwright-ipa`.

## After each step

1. `dotnet run --project tests/Sandwright.Sim.Tests/Sandwright.Sim.Tests.csproj -c Release` is green.
2. Unity Edit Mode test `SimEditModeTests` calls the same checks.
3. Play Mode `LotPlayModeTests` checks the bag readout and that the journal panel sits inside a notch inset (2532×1170, safe area 80/36/72/28).
4. Device Simulator: iPhone landscape. Portrait is turned off. Stick, dig, sprint, notes, and pause stay inside `Screen.safeArea`.

## Step results

| Step | What was checked here | Still for a living iPhone |
| --- | --- | --- |
| Project | Landscape player settings, Boot loads Lot, IL2CPP ARM64 forced in the editor setup | First launch orientation and splash |
| Sand | 10 000 kg on 32 and 128 grids, brush mass, bedrock, map edge, one chunk vs boundary, slump mass, zero GC on dig and on the second mesh fill | Hitch and heat while holding dig |
| Touch | Deadzone, stamina drain and regen, dig button wins over look, safe-area insets | Thumb reach and look at the screen edge |
| Sell | Partial bag, empty sale, full-bag bonus | Deposit prompt on the real safe area |
| Shop | Tool powers x1…x16, nozzle cap, locked and broke purchases, shown kg/s matches the formula | Shop text on a small phone |
| Milestones | 5/25/50/75/100 fire once, $900 total, free Keen Ear, plaque, north gate | Banner does not sit under the notch |
| Skills | 48 nodes, 58 points, five capstones, locked buy, respec only with an empty bag, burst 12s / 75s, deep sand rate | Burst button does not steal the look drag |
| Finds | 14 items, deeper as value rises, no overlap, one sale, silhouette stays for the rest | Tick volume and pickup reach |
| Journal | Notes name the lot, locked North Basin and High Drift, panel inside the notch | Scroll on a real device |
| Replay | Storm refills 10 000 kg, keeps money, level, and tool, XP x1.5 then up to x3, finds do not pay twice | Menu after a full clear |
| Save | Round trip, missing plaque and round migrate, corrupt file uses the backup and does not rewrite it, pause and background call `SaveNow` | Leave to a phone call and come back |
| Look | Warm sun, fog, far dunes, fence, palms, lamps, depot and supply booths, grain particles on the high tier, low tier drops particles and soft shadows | 10 minute dig: stay at or above 30 fps, 60 fps while walking |
| Frame budget | At most 2 sand chunks rebuilt per frame, high grid 128 / low grid 96, SSAO flag only above 3.5 GB, draw estimate for 64 chunks + 24 props + particles is 91 | Memory warning and thermal state |

Draw estimate: 64 + 24 + 1 + 2 = 91, under the 120 cap.

## Device pass when the IPA is installed

- 10 minutes of digging on the high tier, then the low tier from the pause panel
- Background the app and return; bag kilograms match the HUD
- Incoming call interruption, then the same bag
- Notch and home indicator do not cover dig, stick, notes, or pause
- Confirm 60 fps while walking and that digging does not fall through the floor
