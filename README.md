# Sandwright

A first-person dune-clearing game for iPhone. Scoop sand, sell it by the kilogram, buy tools, and dig up 14 buried finds on one fenced lot.

The playable scene is `Assets/Sandwright/Scenes/Lot.unity` (Unity 6000.6.11f1, URP). `Boot` locks landscape and opens the lot.

Simulation checks, with no Unity install:

```bash
dotnet run --project tests/Sandwright.Sim.Tests/Sandwright.Sim.Tests.csproj -c Release
```

The iPhone package is built on GitHub, on a macOS runner. The workflow compiles `ios/Sandwright.iOS` (the same simulation, SceneKit view) and uploads `Sandwright.ipa`. No Unity license is required for that artifact. The Unity project under `Assets/Sandwright` is the URP scene for the editor.
