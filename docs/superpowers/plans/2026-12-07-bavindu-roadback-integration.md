# Bavindu’s RoadBack integration plan

## Before each development session

Use the existing Four-Wheel-Fun checkout. `raheem` points to Raheem’s fork, and `origin` points to the team repository. Close Unity before updating assets. Save local work and check `git status --short` before rebasing.

```sh
git switch feat/bavindu-roadback-integration
git fetch raheem
git log --oneline HEAD..raheem/feature/raheem-story
git diff --stat HEAD...raheem/feature/raheem-story
git rebase raheem/feature/raheem-story
```

Review incoming changes before rebasing. If a conflict involves the RoadBack scene or another teammate’s prefab, coordinate with its owner before resolving it. Use `git rebase --abort` to return to the previous state if needed. Publish your working branch to `origin` when ready to share.

## Planned changes

Raheem’s branch already contains the earlier radio, trace, cipher and finale work. The [prototype plan](2026-12-02-bavindu-radio-trace.md) records its separate test scenes and prior checks. Use the [game design document](../../../GDD.md), sections 7 and 15, for behavior and ownership.

- [ ] Compare RoadBack’s current field kit, interactions and progression with the existing radio, trace, cipher and finale components. Record which pieces are already connected and where integration is needed.
- [ ] Connect signal detection, tuning feedback, trace warnings and alert events to the RoadBack progression using the existing components. Check that switching the radio off before a warning gives the player a meaningful choice.
- [ ] Connect the cipher to the relevant pickups and tower state. Check that clues are readable and a wrong guess gives the expected feedback and permits another attempt.
- [ ] Connect the rescue transmission to the tower’s power and cipher state. Verify pause, resume, checkpoint recovery and the completion response.
- [ ] Test the complete route in Unity. Record what passed in Edit Mode, Play Mode and an actual WebGL build. Address puzzle clarity and radio tuning before taking on optional zone puzzles.

Develop in the feature folders and their test scenes. Coordinate RoadBack scene changes with Raheem. After each session, record the fork commit, what changed and what was verified here.
