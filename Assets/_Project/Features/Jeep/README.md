# Jeep integration

The prefabs and the test scene are under `Assets/_Project/Features/Jeep`. The station log, last-signal story entry, and relay gate use the existing Road Back components.

## Driving HUD

1. Add `Prefabs/JeepDrivingHud.prefab` and assign its **Road Back Hud** field to the scene's `RoadBackHUD`.
2. At drive start call `drivingHud.BeginDrive(() => railDrive.SpeedKmh)`. Give the rail drive the HUD reference. Call `drivingHud.ShowBrakeCue()` at the mid-drive cue.
3. Keep the crash on the rail timeline. Call `drivingHud.EndDrive()` before handing control to the crash sequence or on an explicit reset. Ending, death, checkpoint restore, and disabling the prefab also clear the overlay.

The HUD reads the supplied speed and handles Space during the cue. It shows the brake failure after a press or when the cue expires. Road Back's transition input lock stays active while the overlay is mounted. Reduce Motion snaps the needle and pedal to their current readings.

## Loop 2 parts

- Place `Prefabs/JeepSpareBattery.prefab` at the boat ramp. Align the battery with the tarp so its collider can be hit from the approach. The tarp stays visible and the battery only appears in the last-signal loop before pickup.
- Put `Prefabs/JeepWreckParts.prefab` under the **wreck's moving hull**. Align its **Battery bay** and **Cab radio** children and their trigger colliders with the existing Jeep model. Leave each trigger reachable from outside the hull. Assign the **Field Kit** on **Cab radio** to the player's `RoadBackFieldKit` or let it find the kit at startup.
- Keep the scene's `WreckAmbience` and cab audio source. It plays the cab radio between fitting the battery and removing the radio. The parts prefab owns the cab light and the radio's power indicator.
- The reset to `RoadBack_Graybox` keeps the shore spawn. The radio enables the existing handset steps and the station still uses the normal fuse, cable, generator and dispatch route. The transmitter needs all three relay lamps lit.

## Test scene

Open `Scenes/JeepTest.unity`, enter Play mode, and press **F6** for the fake-speed drive. At the cue, press Space or let the cue expire. F6 also clears the overlay. With the drive stopped, use E to try the battery and cab radio. The automated PlayMode tests exercise the station fixture without the full island traversal.
