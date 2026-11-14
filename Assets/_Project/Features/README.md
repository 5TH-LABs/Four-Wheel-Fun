# Features

One folder per feature/mechanic, owned by one member (see ownership matrix in `GDD.md`).

```
Features/<Feature>/
  FWF.<Feature>.asmdef     # references FWF.Core
  Scripts/  Prefabs/  Art/  Audio/
  <Feature>_TestScene.unity   # your sandbox; don't touch others'
```
Integrate into the main scene **by prefab**, never by editing someone else's scene.
Add EditMode/PlayMode tests for your feature under `Assets/_Project/Tests/`.
