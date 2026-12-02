# Bavindu’s first radio prototype

**Player goal.** Find one missing radio component by following a handheld receiver. The closer the player gets, the clearer the signal becomes and the faster the machines can trace them. The GAMORA amended topic asks the player to find missing components and restore communications. The trace mechanic is the team's design for making that search risky. See [GDD §§5–7](../../../GDD.md#7-game-systems).

**First deliverable.** A reusable radio prefab and a small scene at `Assets/_Project/Features/Radio/Radio_TestScene.unity`, on `feat/bavindu-radio-trace-cipher-finale`. A tester should be able to find the target with the sound muted and demonstrate what happens when the receiver stays on too long.

**Try it in Unity.** Open `Radio_TestScene` and press Play. Use WASD and the mouse to explore, Q or right-click to toggle the receiver, and E to take the part when in reach. Press R to reset. The orange square marks the position a hunter would investigate. The test scene uses a fixed supply of radio power for repeated trials.

## Build order

1. **Set up a walkable test scene.** Add a floor, one instance of the existing Player prefab, one GameState, and one detectable part. Give the player the organizer's `OC_HandRadio` model. Use a simple landmark to help the tester retrace their steps, and enough room to cross the 80 m reception boundary. Keep the feature assembly dependent on Core. Use prefab instances and scene references to connect to the player camera and target.
2. **Make the radio useful before adding danger.** Implement a source exposing the existing `ISignalSource.Position` and `IsAvailable`. Toggle the receiver with Q, right mouse, or gamepad LT, once per press. A needle or bar should rise on approach and halve when facing away. Use a simple linear falloff from full strength at the target to zero at 80 m as the first tuning assumption. An unavailable or out-of-range source gives zero signal. Keep settings in a tuning asset.
3. **Make the risk visible.** Show signal strength and trace separately so the tester can understand both. With the receiver on, add `3 + 9 × signalStrength` trace points per second. With it off, wait one second, then drain 10 points per second, clamped at zero. Publish changes through `GameState.Instance.Events.TraceChanged`. Use a test-scene readout initially. Give the demo enough charge for repeated trials and integrate real inventory consumption with Raheema later.
4. **Complete one trace encounter.** Show a broken warning at 25 and a partial warning at 50 on upward crossings. At a hidden threshold between 70 and 95, show “Target located.” Switching off during the two-second warning still allows the player to move but cannot cancel the trigger. At expiry, emit one `TraceTriggered` with the investigation position within the GDD's 10 m tolerance, reset trace to 40, increase alert by one up to level 3, and choose the next threshold. Use a scene-only listener to mark the investigation point. Thumidu can later connect the hunter to that event, and Raheema can replace the temporary warning display.
5. **Verify and hand over.** Add EditMode tests for range, direction, availability, charge/drain rates, and a fixed threshold for repeatable tests. Add a PlayMode test for turning off during a pending warning, checking the single event, position tolerance, reset and alert. Restart the scene and confirm there are no duplicate listeners or carried-over warnings. Run the repo's EditMode and PlayMode suites and record the manual Unity and browser checks separately. Hand the radio prefab to Tharindu for the main island after the test scene passes.

## First playtest

- [x] In Unity 6000.6.10f1, start the test scene, toggle the radio with Q, observe the signal and trace meters, recover the part with E, and reset with R.
- [ ] Check right-click and gamepad LT in the Editor. Check facing away and crossing the reception boundary in a manual run.
- [ ] At full signal, start from zero trace and leave the receiver on. Expect the first clear warning in about 6–8 seconds. Switch off during that warning and move. Confirm the delayed event still fires once and the trace meter resets.
- [ ] Repeat with shorter sweeps. Switch off before the warning and watch the meter wait one second before dropping. Confirm the player can find the part using visual feedback alone.
- [ ] In a WebGL build, check keyboard focus, right-click, and audio after the first user interaction. Record any platform or controller checks still outstanding.

**Automated verification.** EditMode passed 33 tests and PlayMode passed 25. The radio tests cover signal range and direction, unavailable sources, charge and drain timing, a pending trace after switching off, the investigation marker and alert, and clean state after a scene reload. Unity MCP reported zero errors or warnings during the visual check. The Editor reported the existing Input Manager deprecation warning before entering Play Mode.

**Tuning point to resolve in playtesting.** At zero signal the specified rate is 3 points per second, which reaches 70–95 from zero in about 23–32 seconds. The GDD also gives a 15–20 second estimate for a weak signal. Use the formula for automated tests, record the actual signal strength when timing a run, and review the feel before changing the GDD.

**After this prototype.** Connect the receiver to the first relay part, collected-part availability and battery inventory. Then integrate hunter responses, build the three-dial cipher, and finally connect tower repair and power to the rescue transmission. Each step should be playable before the next is added.
