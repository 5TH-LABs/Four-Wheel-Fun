# Watery eyes

Rain hitting the player's eyes: as an eye sees it rather than a windscreen. Drops land rarely, pop into
small sharp lenses with a splash ring and flung beads, never slide, and a reflex blink clears them. Procedural, no textures. Unity 6000.6 URP, Render Graph.

| File | Does |
|---|---|
| `Shaders/WateryEyeRain.shader` | The full-screen effect |
| `Scripts/WateryEyeRendererFeature.cs` | Render Graph pass; skipped entirely while dry |
| `Scripts/WateryEyeController.cs` | Splashes, look angle, shelter, blink/wipe |
| `Scripts/WateryEyeState.cs` | Data passed from controller to pass (no per-frame garbage) |
| `Editor/WateryEyeInstaller.cs` | Adds the feature to the URP renderers |

## Setup

Already done in this project. In The Road Back there is nothing to assign: `RoadBackScreenEffects` adds the
controller to the player camera and feeds it rain strength, shelter, menus and "Reduce effects".

For a new project or scene:

1. **Renderer feature:** run **Tools > FWF > Watery Eyes > Install renderer feature**, which handles every
   renderer in `Assets/Settings`. By hand: select `PC_Renderer` (and `Mobile_Renderer`, used by WebGL),
   **Add Renderer Feature > Watery Eye Renderer Feature**, and set **Shader** to `WateryEyeRain`.
2. **Material:** none needed. The feature creates it from the shader, which also keeps the shader in builds.
3. **Injection point:** `Before Rendering Post Processing` (default). UI Toolkit and overlay UI stay sharp.
4. **Controller:** add **Watery Eye Controller** to the first-person camera.
5. **Shelter layers:** the controller casts a ray upwards against **Shelter Mask**. The default is every layer
   except *Ignore Raycast*, which works here because the project has no custom layers. To be stricter, add an
   `Environment` layer, put roofs on it and select only that. Roofs need a collider.

## Tuning (on the controller)

| Field | Raise it for |
|---|---|
| Splashes Per Second (0.15) | More frequent drops |
| Radius (0.035–0.08), Lifetime (0.7–1.3 s) | Bigger or longer-lasting drops |
| Look Up / Look Down Multiplier | Stronger difference with the camera angle |
| Distortion Strength | More warping |
| Blur Radius | Softer view through a drop (pixels at 1080p) |
| Chromatic Aberration | Stronger colour fringes |
| Reflex Blink Chance, Reflex Blink Delay | Blinking more often or later after a hit |
| Auto Blink, Blink Interval, Wipe Key | How the screen clears (key: V) |

To change a value in The Road Back, add the controller to the player camera in the scene and edit it there;
the game uses that one instead of adding its own.

**Cost:** full-screen noise and about 15 texture reads on wet pixels. If a slow PC needs the frames, untick
the feature on the renderer asset.
