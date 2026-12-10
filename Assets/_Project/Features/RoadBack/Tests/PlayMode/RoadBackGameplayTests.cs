using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

namespace FWF.RoadBack.Tests.PlayMode
{
    /// <summary>
    /// End-to-end PlayMode verification of the Road Back scene, all core mechanics,
    /// Pack D yard & field kit flows, anti-soft-lock safeguards, and checkpoint recovery.
    /// </summary>
    public class RoadBackGameplayTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/RoadBack_Graybox.unity";

        private IEnumerator LoadGrayboxScene(bool skipStartFlow = true)
        {
#if UNITY_EDITOR
            RoadBackState.SkipStartFlowOnNextLoad = skipStartFlow;
            RoadBackState.RescueLoopCompleted = false; // every test here starts in loop 1
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            for (int i = 0; i < 6; i++) yield return null;
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator WindGate_StopsThePlayerClosedAndClearsTheOpeningWhenWedged()
        {
            yield return LoadGrayboxScene();
            var gate = Object.FindAnyObjectByType<WindGateController>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var motor = player.GetComponent<CharacterController>();
            var phaseDeadline = Time.time + 10f;
            yield return new WaitUntil(() => gate.Phase == WindGatePhase.ClosedHold || Time.time >= phaseDeadline);
            Assert.AreEqual(WindGatePhase.ClosedHold, gate.Phase);

            var west = new Vector3(112.5f, 5.08f, 61.1f);
            var east = new Vector3(115.5f, 5.08f, 61.1f);
            player.TeleportTo(west, 90f);
            Physics.SyncTransforms();
            motor.Move(east - west);
            Assert.Less(player.transform.position.x, 114f, "The closed gate must block from the ravine.");
            player.TeleportTo(east, 270f);
            Physics.SyncTransforms();
            motor.Move(west - east);
            Assert.Greater(player.transform.position.x, 114f, "The closed gate must block from the station.");

            gate.LockOpenWithWedge();
            yield return new WaitForSeconds(.65f);
            player.TeleportTo(west, 90f);
            Physics.SyncTransforms();
            motor.Move(east - west);
            Assert.Greater(player.transform.position.x, 115.25f, "The wedged leaf must clear the route.");
        }

        [UnityTest]
        public IEnumerator CliffRoad_CanBeWalkedWithoutHiddenStepsAtTheBends()
        {
            yield return LoadGrayboxScene();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var motor = player.GetComponent<CharacterController>();
            var road = GameObject.Find("RescueSwitchbackDescent Collision").GetComponent<MeshCollider>();
            var surface = GameObject.Find("RescueSwitchbackDescent Surface").GetComponent<MeshFilter>();
            Assert.AreSame(surface.sharedMesh, road.sharedMesh);
            var vertices = surface.sharedMesh.vertices;
            try
            {
                player.enabled = false;
                foreach (float lane in new[] { .22f, .5f, .78f })
                {
                    Vector3 PointAt(int i) => surface.transform.TransformPoint(
                        Vector3.Lerp(vertices[i * 4 + 1], vertices[i * 4 + 2], lane));
                    player.TeleportTo(PointAt(0) + Vector3.up * .07f, 90f);
                    Physics.SyncTransforms();
                    for (int index = 1; index < vertices.Length / 4; index++)
                    {
                        Vector3 point = PointAt(index);
                        Vector3 movement = point - player.transform.position;
                        movement.y = Mathf.Min(movement.y - .07f, -.02f);
                        motor.Move(movement);
                        var error = point - player.transform.position;
                        error.y = 0f;
                        Assert.Less(error.magnitude, .21f, $"The player caught on the road at {point}.");
                        Assert.That(player.transform.position.y - point.y, Is.InRange(-.15f, .25f),
                            $"The player is above or below the rendered road at {point}.");
                    }
                }
            }
            finally
            {
                player.enabled = true;
            }
        }

        [UnityTest]
        public IEnumerator JournalMatchesOnlyAfterBothNotesAreFound()
        {
            yield return LoadGrayboxScene();
            var state = RoadBackState.Instance;
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            state.LatchRadioRoom();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            state.RecordClue("camp_warning", "Camp", "The hooked arrow");
            hud.SendMessage("OpenJournal");
            Assert.IsNull(hud.Root.Q<Button>("match-warning"));
            state.RecordClue("station_handwriting_reveal", "Station", "Torn entry");
            hud.SendMessage("OpenJournal");
            var button = hud.Root.Q<Button>("match-warning");
            Assert.IsNotNull(button);
            Assert.IsFalse(button.enabledSelf, "Confirm match must stay locked until torn edges are aligned.");
            var shiftUp = hud.Root.Q<Button>("align-up");
            var rotRight = hud.Root.Q<Button>("align-rot-right");
            for (int i = 0; i < 3; i++)
            {
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = shiftUp; shiftUp.SendEvent(s); }
                using (var s = NavigationSubmitEvent.GetPooled()) { s.target = rotRight; rotRight.SendEvent(s); }
            }
            Assert.IsTrue(button.enabledSelf, "Aligned torn edges should enable confirmation.");
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
            yield return null;
            Assert.IsTrue(state.DiscoveredClues.Any(c => c.Id == "warning_matched"));
        }

        [UnityTest]
        public IEnumerator CircuitPlateTeachesRoutingAndSurvivesAGeneratorRetry()
        {
            yield return LoadGrayboxScene();
            var state = RoadBackState.Instance;

            // The plate is the world support for the two facts the yard puzzle needs.
            var plate = GameObject.Find("StationCircuitPlate");
            Assert.IsNotNull(plate, "Station Three needs its circuit plate.");
            plate.GetComponent<RoadBackNoteInteractable>().Interact(null);
            var clue = state.DiscoveredClues.First(c => c.Id == "station_circuit_plate");
            StringAssert.Contains("FAULTED", clue.Body, "The plate must name the faulted yard ring.");
            StringAssert.Contains("DISPATCH", clue.Body, "The plate must name the Dispatch feed.");

            // Installing both parts must reach the objective log, not just the HUD line.
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            CollectionAssert.Contains(state.ObjectiveHistory,
                "Check the circuit plate and route power to Dispatch.");

            var gen = Object.FindAnyObjectByType<GeneratorPanelController>();

            // The two circuit labels must face the yard side (+Z) with their readable TextMesh normal (-transform.forward).
            var labels = gen.GetComponentsInChildren<TextMesh>()
                .Where(t => t.name == "YARD FAULT" || t.name == "DISPATCH FEED").ToArray();
            Assert.AreEqual(2, labels.Length, "Expected a label per circuit control.");
            foreach (var label in labels)
                Assert.Greater(Vector3.Dot(-label.transform.forward, Vector3.forward), 0.9f,
                    $"{label.name} readable face (-forward) must face +Z toward the pump yard, not mirrored.");

            // Either order sets the circuit: breaker first here, selector first in the full run, plus 12A load balance.
            gen.ToggleCircuit(GeneratorInteractKind.YardBreaker);
            gen.ToggleCircuit(GeneratorInteractKind.RouteSelector);
            Assert.AreEqual(BreakerToggleResult.ShortedTrip, gen.ToggleLoadBreaker(3), "Shorted 5A breaker must trip.");
            Assert.AreEqual(BreakerToggleResult.Ok, gen.ToggleLoadBreaker(4));
            Assert.AreEqual(BreakerToggleResult.Ok, gen.ToggleLoadBreaker(1));
            Assert.AreEqual(BreakerToggleResult.Ready, gen.ToggleLoadBreaker(0));
            Assert.AreEqual("Dispatch ready", gen.CircuitStatus);
            gen.TryPullLever();
            Assert.IsTrue(state.GeneratorRunning, "Correct routing must start the generator.");

            // A capture retry keeps the solved routing and re-arms the lever.
            state.ResetGeneratorForRetry();
            gen.RearmAfterCapture();
            Assert.IsFalse(state.GeneratorRunning);
            Assert.IsTrue(gen.YardOpen, "A retry must keep the solved routing.");
            Assert.IsTrue(gen.DispatchSelected, "A retry must keep the Dispatch feed selected.");
            CollectionAssert.Contains(state.ObjectiveHistory,
                "Pull the generator lever and reach the radio room.");
            gen.TryPullLever();
            Assert.IsTrue(state.GeneratorRunning, "The player must be able to go straight back in.");
        }

        [UnityTest]
        public IEnumerator MimicCarrierCostsOneHitAndLeavesDispatchAvailable()
        {
            yield return LoadGrayboxScene();
            var state = RoadBackState.Instance;
            var radio = Object.FindAnyObjectByType<RadioDeskInteractable>();
            // Loop two: the mimic band still hurts. In loop one every band calls you to the shore.
            RoadBackState.LoopCount = 1;
            RoadBackState.RescueLoopCompleted = true;
            RoadBackLastSignalTests.BringTheJeepRadioToTheDesk(state);
            int health = state.Health;
            radio.SetFrequency(RadioStations.MimicRescueFrequency);
            radio.Tick(0f, 0f);
            radio.Tick(1f, 0f);
            radio.Transmit();
            Assert.AreEqual(health - 1, state.Health);
            Assert.IsFalse(state.SosAcknowledged);
        }

        [UnityTest]
        public IEnumerator FenceBellCanBeCancelledAndRingsOnceInEitherRainPhase()
        {
            yield return LoadGrayboxScene();
            var state = RoadBackState.Instance;
            var bell = Object.FindAnyObjectByType<DelayedShedBell>();
            var rain = Object.FindAnyObjectByType<RainCycleController>();
            var listener = StalkerController.FindMain(); // the one Butcher hears the bell
            int pulses = 0;
            NoisePulse heard = default;
            state.NoiseEmitted += pulse =>
            {
                if (pulse.SourceLabel != "service fence bell") return;
                pulses++;
                heard = pulse;
            };
            bell.Interact(null);
            state.NotifyCheckpointRestored();
            Assert.IsFalse(bell.Armed);
            foreach (var phase in new[] { RainPhase.Drizzle, RainPhase.Heavy })
            {
                int before = pulses;
                rain.SetPhaseForTest(phase);
                bell.Interact(null);
                bell.Interact(null);
                yield return new WaitForSeconds(3.5f);
                Assert.AreEqual(before, pulses);
                yield return new WaitForSeconds(0.7f);
                Assert.AreEqual(before + 1, pulses);
                Assert.IsFalse(bell.Armed);
                var agent = listener.GetComponent<UnityEngine.AI.NavMeshAgent>();
                var path = new UnityEngine.AI.NavMeshPath();
                Assert.IsTrue(agent.CalculatePath(heard.Position, path));
                Assert.AreEqual(UnityEngine.AI.NavMeshPathStatus.PathComplete, path.status);
            }
        }

        [UnityTest]
        public IEnumerator WreckRadio_LoopsIn3DAndLowersEffectsWithoutChangingRain()
        {
            yield return LoadGrayboxScene();

            var wreck = Object.FindAnyObjectByType<WreckAmbience>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var audio = RoadBackAudio.Instance;
            var rain = Object.FindAnyObjectByType<RainCycleController>();
            var cab = wreck.CabRadioSource;
            var drizzle = Object.FindObjectsByType<AudioSource>()
                .Single(source => source.clip == audio.RainDrizzleLoop);

            Assert.IsNotNull(cab.clip, "The wreck should load the imported song.");
            Assert.AreEqual("WreckRadio", cab.clip.name);
            Assert.IsTrue(cab.loop);
            Assert.IsFalse(cab.mute);
            Assert.AreEqual(1f, cab.spatialBlend);
            Assert.AreEqual(AudioRolloffMode.Linear, cab.rolloffMode);

            rain.SetPhaseForTest(RainPhase.Drizzle);
            player.TeleportTo(cab.transform.position + Vector3.forward * 3f, 0f);
            yield return null;
            float nearbyGain = audio.WreckEffectsGain;
            float nearbyRain = drizzle.volume;
            Assert.Less(nearbyGain, 0.25f, "Game SFX should duck very low right next to the car.");
            Assert.Less(audio.WreckMusicGain, 0.15f, "Game background music should duck very low near the car.");
            Assert.Greater(nearbyRain, 0f);

            player.TeleportTo(cab.transform.position + Vector3.forward * 10f, 0f);
            yield return null;
            Assert.That(audio.WreckEffectsGain, Is.GreaterThan(nearbyGain).And.LessThan(1f));

            player.TeleportTo(cab.transform.position + Vector3.forward * 28f, 0f);
            yield return null;
            Assert.AreEqual(1f, audio.WreckEffectsGain);
            Assert.AreEqual(1f, audio.WreckMusicGain);
            Assert.AreEqual(nearbyRain, drizzle.volume, 0.01f);
        }

        [UnityTest]
        public IEnumerator WreckBonnet_HidesHudWhileRadioPlaysAndExitRestoresStandingView()
        {
            yield return LoadGrayboxScene();
            yield return new WaitForSeconds(2f);

            var wreck = Object.FindAnyObjectByType<WreckAmbience>();
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var gameplayHud = hud.Root.Q("hud");
            var exit = hud.Root.Q<Button>("bonnet-exit");
            var targets = wreck.GetComponentsInChildren<WreckInteraction>();
            var seat = targets.Single(target => !target.IsRadio);
            var radio = targets.Single(target => target.IsRadio);
            player.TeleportTo(seat.transform.position + seat.Facing * 1.1f - Vector3.up, 0f);
            radio.Interact(player);
            yield return new WaitForSeconds(0.25f);
            Assert.IsFalse(wreck.CabRadioOn);
            Assert.AreEqual(0f, wreck.CabRadioSource.volume, 0.001f);
            Assert.AreEqual(1f, RoadBackAudio.Instance.WreckEffectsGain, 0.001f);

            Vector3 approach = player.transform.position;
            Quaternion standingRotation = player.PlayerCamera.transform.rotation;
            Assert.AreEqual(DisplayStyle.None, exit.resolvedStyle.display);
            seat.Interact(player);
            Assert.IsTrue(player.IsOnWreckBonnet);
            yield return new WaitForSeconds(0.35f);
            Assert.IsTrue(wreck.CabRadioOn);
            Assert.Greater(wreck.CabRadioSource.volume, 0f);
            Assert.AreEqual(DisplayStyle.None, gameplayHud.resolvedStyle.display);
            Assert.AreEqual(DisplayStyle.Flex, exit.resolvedStyle.display);
            Assert.IsTrue(RoadBackState.Instance.IsInModalPanel);
            Assert.That(Vector3.Distance(player.PlayerCamera.transform.position, seat.EyePosition), Is.LessThan(0.02f));
            Assert.That(Vector3.Distance(player.transform.position, approach), Is.LessThan(0.02f));

            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = exit;
                exit.SendEvent(submit);
            }
            yield return null;
            Assert.IsFalse(player.IsOnWreckBonnet);
            Assert.IsFalse(RoadBackState.Instance.IsInModalPanel);
            Assert.AreEqual(DisplayStyle.Flex, gameplayHud.resolvedStyle.display);
            Assert.AreEqual(DisplayStyle.None, exit.resolvedStyle.display);
            Assert.That(Quaternion.Angle(player.PlayerCamera.transform.rotation, standingRotation), Is.LessThan(0.5f));
            Assert.Greater(player.PlayerCamera.transform.localPosition.y, 1f);
        }

        [UnityTest]
        public IEnumerator GraphicsOptions_ApplyAndRestoreVisualsWithoutChangingRainGameplay()
        {
#if UNITY_EDITOR
            string key = RoadBackGraphicsSettings.PreferenceKey;
            bool hadPreference = PlayerPrefs.HasKey(key);
            int previousPreference = PlayerPrefs.GetInt(key);

            try
            {
                PlayerPrefs.DeleteKey(key);
                yield return LoadGrayboxScene();

                var options = Object.FindAnyObjectByType<RoadBackHUD>().GraphicsOptions;
                var grass = Object.FindAnyObjectByType<RoadBackGrassField>();
                var rainTile = GameObject.Find("Map-wide rainfall").GetComponentInChildren<Renderer>();
                var rainController = Object.FindAnyObjectByType<RainCycleController>();
                var shadows = Object.FindObjectsByType<Light>(FindObjectsInactive.Include)
                    .Where(light => light.shadows != LightShadows.None).ToArray();
                var originalModes = shadows.Select(light => light.shadows).ToArray();
                var originalPipeline = QualitySettings.renderPipeline;
                var terrain = Terrain.activeTerrain;
                var originalDistance = terrain.treeDistance;
                var originalLodBias = QualitySettings.lodBias;

                Assert.IsTrue(grass.enabled);
                Assert.IsFalse(rainTile.forceRenderingOff);
                Assert.IsTrue(shadows.Any(light => light.type == LightType.Directional));

                options.ApplyPerformance();
                Assert.IsTrue(shadows.Where(light => light.type == LightType.Directional)
                    .All(light => light.shadows == LightShadows.None));
                Assert.IsTrue(grass.enabled);
                Assert.IsFalse(rainTile.forceRenderingOff);
                Assert.AreEqual((int)(RoadBackGraphicsSettings.Option.DirectionalShadows |
                    RoadBackGraphicsSettings.Option.FullRenderScale |
                    RoadBackGraphicsSettings.Option.FullVegetationDistance), PlayerPrefs.GetInt(key));
                Assert.Less(terrain.treeDistance, originalDistance);
                Assert.Less(QualitySettings.lodBias, originalLodBias);

                rainController.SetPhaseForTest(RainPhase.Heavy);
                options.SetEnabled(RoadBackGraphicsSettings.Option.Grass, false);
                options.SetEnabled(RoadBackGraphicsSettings.Option.Rain, false);
                options.SetEnabled(RoadBackGraphicsSettings.Option.LocalShadows, false);
                Assert.IsFalse(grass.enabled);
                Assert.IsTrue(rainTile.forceRenderingOff);
                Assert.IsTrue(shadows.All(light => light.shadows == LightShadows.None));
                Assert.AreEqual(0.45f, RoadBackState.Instance.GetCurrentNoiseMultiplier(), 0.01f);
                options.ApplyPerformance();
                Assert.IsFalse(grass.enabled);
                Assert.IsTrue(rainTile.forceRenderingOff);

                options.ApplyDefaults();
                Assert.IsTrue(grass.enabled);
                Assert.IsFalse(rainTile.forceRenderingOff);
                CollectionAssert.AreEqual(originalModes, shadows.Select(light => light.shadows).ToArray());
                Assert.AreSame(originalPipeline, QualitySettings.renderPipeline);
                Assert.AreEqual(originalDistance, terrain.treeDistance);
                Assert.AreEqual(originalLodBias, QualitySettings.lodBias);
                Assert.AreEqual(0, PlayerPrefs.GetInt(key));
            }
            finally
            {
                if (hadPreference) PlayerPrefs.SetInt(key, previousPreference);
                else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator GrayboxScene_FullProgressionAndGates_WorkWithoutErrors()
        {
#if UNITY_EDITOR
            yield return LoadGrayboxScene();

            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var rain = Object.FindAnyObjectByType<RainCycleController>();
            var stalker = StalkerController.FindMain();
            Assert.IsNotNull(state);
            Assert.IsNotNull(player);
            Assert.IsNotNull(rain);
            Assert.IsNotNull(stalker);
            var stalkerAgent = stalker.GetComponent<UnityEngine.AI.NavMeshAgent>();
            Assert.IsNotNull(stalkerAgent);
            Assert.IsTrue(stalkerAgent.enabled && stalkerAgent.isOnNavMesh,
                "Stalker NavMeshAgent must be enabled and bound onto the persisted NavMesh at startup.");

            // 1. Rain multiplier check: Drizzle = 1.0x, Heavy = 0.45x
            rain.SetPhaseForTest(RainPhase.Drizzle);
            Assert.AreEqual(1.0f, state.GetCurrentNoiseMultiplier(), 0.01f);
            rain.SetPhaseForTest(RainPhase.Heavy);
            Assert.AreEqual(0.45f, state.GetCurrentNoiseMultiplier(), 0.01f);

            // 2. Coupe ignition & washout return to actual wrecked coupe position
            var kit = player.GetComponent<RoadBackFieldKit>();
            var actions = Object.FindObjectsByType<RoadBackYardInteraction>(FindObjectsInactive.Exclude);
            actions.Single(a => a.Action == YardAction.Ignition).Interact(player);
            Assert.IsFalse(state.RoadReturned);

            var roadReturn = Object.FindAnyObjectByType<RoadReturnTrigger>();
            Assert.IsNotNull(roadReturn);
            player.TeleportTo(roadReturn.transform.position, 90f);
            roadReturn.TriggerReturn(player);
            yield return null;
            Assert.IsTrue(state.WashoutReached);
            Assert.IsFalse(state.RoadReturned, "The washout must leave the driver on the road.");
            Assert.Less(Vector3.Distance(player.transform.position, roadReturn.transform.position), 1.5f);
            // Walking back to the wrecked coupe (24.4, 2, 26.64) triggers RoadReturned!
            player.TeleportTo(new Vector3(24.4f, 2f, 26.64f), 90f);
            yield return null;
            Assert.IsTrue(state.RoadReturned, "Reaching the wrecked coupe on return must unlock the service path.");

            // 3. Locked gate -> ladder -> top landing -> jump into yard -> Camp checkpoint -> bench handset
            var ladder = actions.Single(a => a.Action == YardAction.Ladder);
            var handset = actions.Single(a => a.Action == YardAction.Handset);
            var exitDoor = actions.Single(a => a.Action == YardAction.Exit);
            Assert.IsFalse(ladder.CanInteract);
            Assert.IsFalse(handset.CanInteract);

            actions.Single(a => a.Action == YardAction.Gate).Interact(player);
            Assert.IsTrue(ladder.CanInteract);
            Assert.AreEqual("Find another way inside", state.CurrentObjective);

            player.TeleportTo(ladder.transform.position + Vector3.back * 0.7f - Vector3.up, 0f);
            ladder.Interact(player);
            Assert.IsTrue(kit.Climbing);
            yield return new WaitForSeconds(3.0f);
            Assert.IsFalse(kit.Climbing);
            Assert.IsFalse(kit.Entered, "Checkpoint must wait for the descent into the yard.");

            // Walk off the cantilevered landing and drop into the yard
            var motor = player.GetComponent<CharacterController>();
            for (float elapsed = 0f; elapsed < 2.2f && !kit.Entered; elapsed += Time.deltaTime)
            {
                motor.Move(Vector3.forward * (2.6f * Time.deltaTime));
                yield return null;
            }
            Assert.IsTrue(kit.Entered, "No grounded landing in the yard at " + player.transform.position);
            Assert.AreEqual(RoadBackCheckpoint.Camp, state.ActiveCheckpoint);

            handset.Interact(player);
            Assert.IsTrue(kit.HasHandset);
            Assert.IsFalse(handset.gameObject.activeSelf);
            Assert.IsTrue(kit.Answer());
            Assert.IsFalse(kit.Answer());
            Assert.AreEqual(1, kit.Answered);

            // 4. Read the crate marks, test knock, survive both bad lids and recover the fuse via the padlock/pry puzzle.
            var crates = Object.FindObjectsByType<CampCrateInteractable>(FindObjectsInactive.Exclude);
            Assert.AreEqual(3, crates.Length, "Expected 3 camp crates.");
            var correctCrate = crates.First(c => c.IsCorrectCrate);
            StringAssert.Contains("blue strap, ring broken at the top", correctCrate.Prompt);
            Assert.IsNotNull(correctCrate.LockLogic, "Each crate must initialize its rotary padlock logic.");
            correctCrate.Knock(player);
            foreach (var wrong in crates.Where(c => !c.IsCorrectCrate))
            {
                int health = state.Health;
                wrong.CompletePuzzle();
                wrong.CompletePuzzle();
                yield return new WaitForSeconds(0.4f);
                Assert.AreEqual(health - 1, state.Health);
                Assert.IsFalse(wrong.CanInteract);
            }
            correctCrate.CompletePuzzle();
            yield return null;

            var pickups = Object.FindObjectsByType<PickupItemInteractable>(FindObjectsInactive.Include);
            var fuse = pickups.First(p => p.PartType == RepairPartType.Fuse);
            var cable = pickups.First(p => p.PartType == RepairPartType.Cable);
            Assert.IsTrue(fuse.gameObject.activeSelf, "Correct crate should reveal Fuse.");

            fuse.Interact(player);
            Assert.IsTrue(state.FuseCollected);
            Assert.IsFalse(state.CollectFuse(), "Duplicate fuse collection must be blocked.");

            // Open the hinged East Service Door cleanly
            Assert.IsTrue(exitDoor.CanInteract);
            exitDoor.Interact(player);
            Assert.IsTrue(exitDoor.IsExitOpened, "East service door should open cleanly once fuse is collected.");

            // 5. Required drainage culvert crawl -> Cable Shed pickup
            Assert.IsFalse(cable.CanInteract, "The cable route must pass through the culvert.");
            player.TeleportTo(new Vector3(58.9f, 3.02f, 69.3f), 90f);
            for (float elapsed = 0f; elapsed < 6f && !kit.ClearedCulvert; elapsed += Time.deltaTime)
            {
                motor.Move(Vector3.right * (1.6f * Time.deltaTime));
                yield return null;
            }
            Assert.IsTrue(kit.ClearedCulvert, "Could not leave the tube at " + player.transform.position);
            cable.Interact(player);
            Assert.IsTrue(state.CableCollected);
            Assert.AreEqual(RoadBackCheckpoint.CableShed, state.ActiveCheckpoint);

            // 6. Tin tag tied off permanently via steady hold
            var tinTag = Object.FindAnyObjectByType<HangingTinTag>();
            tinTag.BeginTie();
            tinTag.TickTie(true, HangingTinTag.TieHoldSeconds + 0.1f);
            Assert.IsTrue(tinTag.IsTiedOff);
            Assert.IsTrue(state.TinTagTied);

            // 7. Wind gate wedge locks gate open during its open window AND hides all child renderers on the loose pickup wedge
            var wedge = Object.FindAnyObjectByType<WindGateWedgeInteractable>();
            var gate = Object.FindAnyObjectByType<WindGateController>();
            float gateDeadline = Time.time + 7f;
            while (gate.Phase != WindGatePhase.OpenHold && Time.time < gateDeadline) yield return null;
            wedge.Interact(player);
            Assert.IsTrue(gate.IsWedged);
            Assert.IsTrue(state.GateWedged);
            Assert.AreEqual(0, wedge.GetComponentsInChildren<Renderer>(true).Count(r => r.enabled),
                "All child renderers on loose GateWedge_Interactable must hide once placed.");

            // 8. Generator panel installs parts, hides installed slot prompts, starts generator & chase
            var gen = Object.FindAnyObjectByType<GeneratorPanelController>();
            gen.TryInstallFuse();
            gen.TryInstallCable();
            Assert.IsTrue(state.FuseInstalled);
            Assert.IsTrue(state.CableInstalled);
            gen.TryPullLever();
            Assert.IsFalse(state.GeneratorRunning);
            gen.ToggleCircuit(GeneratorInteractKind.RouteSelector);
            gen.TryPullLever();
            Assert.IsFalse(state.GeneratorRunning);
            gen.ToggleCircuit(GeneratorInteractKind.YardBreaker);
            gen.TryPullLever();
            Assert.IsFalse(state.GeneratorRunning, "Must balance dispatch load to 12A before starting generator.");
            gen.ToggleLoadBreaker(0);
            gen.ToggleLoadBreaker(1);
            gen.ToggleLoadBreaker(4);
            gen.TryPullLever();
            Assert.IsTrue(state.GeneratorRunning);
            Assert.IsTrue(state.ChaseActive);
            Assert.IsFalse(kit.Answer(), "Calls must wait until the chase ends.");
            Assert.AreEqual(RoadBackCheckpoint.Generator, state.ActiveCheckpoint);

            // 9. Radio room doorway must be unobstructed before latching, reject outside latching, and seal once latched
            var latch = Object.FindAnyObjectByType<RadioRoomDoorLatch>();
            Vector3 doorOutside = new Vector3(143.5f, 8.0f, 76.0f);
            Vector3 doorInside = new Vector3(147.0f, 8.0f, 76.0f);
            var openDoorBlockers = Physics.CapsuleCastAll(
                    doorOutside + Vector3.up * 0.40f,
                    doorOutside + Vector3.up * 1.45f,
                    0.35f,
                    (doorInside - doorOutside).normalized,
                    (doorInside - doorOutside).magnitude,
                    ~0,
                    QueryTriggerInteraction.Ignore)
                .Where(h => h.collider != null && !(h.collider is TerrainCollider)
                    && h.collider.GetComponentInParent<RoadBackPlayerController>() == null)
                .Select(h => h.collider.name)
                .ToArray();
            Assert.AreEqual(0, openDoorBlockers.Length,
                $"Open West Radio Room doorway must be unobstructed, but hit: {string.Join(", ", openDoorBlockers)}");

            player.TeleportTo(new Vector3(143.5f, 8f, 75.2f), 90f);
            latch.Interact(player);
            Assert.IsFalse(state.RadioRoomLatched, "Must NOT allow latching west door from outside the cabin.");

            player.TeleportTo(new Vector3(147.0f, 8f, 77.0f), 90f);
            latch.Interact(player);
            Assert.IsTrue(state.RadioRoomLatched);
            Physics.SyncTransforms();
            var latchedDoorBlockers = Physics.CapsuleCastAll(
                    doorOutside + Vector3.up * 0.40f,
                    doorOutside + Vector3.up * 1.45f,
                    0.35f,
                    (doorInside - doorOutside).normalized,
                    (doorInside - doorOutside).magnitude,
                    ~0,
                    QueryTriggerInteraction.Ignore)
                .Where(h => h.collider != null && !(h.collider is TerrainCollider)
                    && h.collider.GetComponentInParent<RoadBackPlayerController>() == null)
                .Select(h => h.collider.name)
                .ToArray();
            Assert.IsTrue(latchedDoorBlockers.Length > 0, "Latched West Radio Room doorway must block entry.");
            Assert.AreEqual(4, kit.Available);
            Assert.IsTrue(kit.Pending, "Skipped calls must survive the chase.");
            Assert.IsFalse(state.ChaseActive);
            Assert.IsFalse(latch.IsEastUnlocked, "East exit must stay locked before SOS confirmation.");

            // 10. The desk radio is gutted: it needs the Jeep radio, which needs a battery, a drive up and a swap.
            var radio = Object.FindAnyObjectByType<RadioDeskInteractable>();
            radio.SetFrequency(RadioStations.RescueFrequency);
            radio.Tick(0f, 0f);
            radio.Tick(RadioDeskInteractable.LockSeconds + 0.1f, 0f);
            radio.Transmit();
            yield return new WaitForSeconds(3.2f);
            Assert.IsFalse(state.SosAcknowledged, "Nothing is sent without the Jeep radio.");

            Assert.IsTrue(state.TryTakeJeepBattery(), "The station battery is there once the door is latched.");
            Assert.IsTrue(state.TryFitJeepBattery());
            Assert.IsTrue(state.RequestJeepDrive());
            Assert.IsTrue(state.JeepDriving, "The scripted drive up.");
            Time.timeScale = 8f;
            float upDeadline = Time.realtimeSinceStartup + 25f;
            while (state.JeepDriving && Time.realtimeSinceStartup < upDeadline) yield return null;
            Time.timeScale = 1f;
            Assert.AreEqual(JeepPartsStage.Parked, state.JeepParts, "The Jeep parks short of the station.");
            Assert.IsFalse(state.EndingPlayed);
            Assert.IsTrue(state.TryRemoveJeepRadio(kit));
            Assert.IsTrue(state.TryInstallJeepRadio());

            radio.Transmit();
            yield return new WaitForSeconds(3.2f);
            Assert.IsTrue(state.SosAcknowledged, "A voice answers: come to the shore.");
            Assert.IsFalse(RoadBackState.Instance.TowerOpen, "Loop one never sends you up the tower.");

            // 11. Drive down: the brakes fail and the crash ends the loop, once.
            var truck = Object.FindAnyObjectByType<RescueTruckInteractable>();
            Assert.IsTrue(truck.CanInteract || state.CanDriveJeep(JeepLeg.Down));
            truck.Interact(player);
            Assert.IsTrue(state.JeepDriving, "The scripted drive down.");
            Assert.IsFalse(state.EndingPlayed, "The ending waits for the crash.");
            Time.timeScale = 8f;
            float giveUp = Time.realtimeSinceStartup + 30f;
            while (!state.EndingPlayed && Time.realtimeSinceStartup < giveUp) yield return null;
            Time.timeScale = 1f;
            Assert.IsTrue(state.EndingPlayed, "The crash ends the loop.");
            Assert.IsTrue(state.JeepBrakesFailed);
            Assert.IsFalse(state.JeepDriving);
            Assert.IsFalse(state.TriggerEnding(), "Ending must not play twice.");
            int previousLoop = RoadBackState.LoopCount;
            var wake = Object.FindAnyObjectByType<RoadBackHUD>().Root.Q<Button>("ending-again");
            yield return new WaitForSecondsRealtime(7f);
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = wake;
                wake.SendEvent(submit);
            }
            for (int i = 0; i < 120 && RoadBackState.Instance == state; i++) yield return null;
            yield return null;
            Assert.AreEqual(previousLoop + 1, RoadBackState.LoopCount);
            // The real twist reload starts the search for the Jeep battery at the shore.
            Assert.IsTrue(RoadBackState.RescueLoopCompleted);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.AreEqual(RoadBackCheckpoint.Wreck, RoadBackState.Instance.ActiveCheckpoint);
            Assert.IsFalse(Object.FindAnyObjectByType<RoadBackFieldKit>().HasHandset);
            Assert.IsFalse(RoadBackState.Instance.FuseCollected || RoadBackState.Instance.CableCollected);
            StringAssert.Contains("tarp by the wreck", RoadBackState.Instance.CurrentObjective);
            Assert.IsFalse(Object.FindObjectsByType<CampCrateInteractable>().Any(c => c.IsOpened));
            RoadBackState.LoopCount = previousLoop;
            RoadBackState.RescueLoopCompleted = false;

            LogAssert.NoUnexpectedReceived();
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator FieldKit_ToolsRecoverySnapshotsAndMiniMap_WorkCorrectly()
        {
#if UNITY_EDITOR
            yield return LoadGrayboxScene();

            var state = RoadBackState.Instance;
            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            var kit = player.GetComponent<RoadBackFieldKit>();
            var hud = Object.FindAnyObjectByType<RoadBackHUD>();
            var stalker = StalkerController.FindMain();

            // 1. Optional empty ring & voice audio clip slots present and safe when empty
            // The slot used to be left empty; it now carries the shipped ringing tone (D-051),
            // unless someone sets their own clip on the component.
            Assert.IsNotNull(kit.RingClip, "A waiting call should have a tone to ring with.");
            Assert.IsNotNull(kit.CallVoiceClips);
            Assert.AreEqual(4, kit.CallVoiceClips.Length);

            // 2. Torch equip/stow & handset stow restoring previous tool + torch state
            Assert.AreEqual(HeldTool.Torch, kit.ActiveTool);
            Assert.IsTrue(kit.TorchOn);
            kit.ToggleTorch(); // Torch OFF
            Assert.IsFalse(kit.TorchOn);
            kit.StowTorch();
            Assert.AreEqual(HeldTool.None, kit.ActiveTool);
            kit.EquipTorch();
            Assert.AreEqual(HeldTool.Torch, kit.ActiveTool);

            // 3. Ladder outside-drop recovery (C1 anti-soft-lock!)
            state.MarkWashoutReached();
            state.MarkRoadReturned();
            var actions = Object.FindObjectsByType<RoadBackYardInteraction>(FindObjectsInactive.Exclude);
            actions.Single(a => a.Action == YardAction.Gate).Interact(player);
            var ladder = actions.Single(a => a.Action == YardAction.Ladder);
            player.TeleportTo(ladder.transform.position + Vector3.back * 0.7f - Vector3.up, 0f);
            ladder.Interact(player);
            yield return new WaitForSeconds(3.0f);
            Assert.IsTrue(kit.AwaitingDescent);
            // Drop back onto the OUTSIDE ground south of the wall (Z = 52.8, Y = 3.0)
            player.TeleportTo(new Vector3(50.32f, 3.02f, 52.6f), 0f);
            var motor = player.GetComponent<CharacterController>();
            for (int i = 0; i < 10; i++)
            {
                motor.Move(Vector3.down * 0.2f);
                yield return null;
            }
            Assert.IsFalse(kit.AwaitingDescent, "Dropping back outside must clear awaitingDescent (no soft-lock!).");
            Assert.IsFalse(kit.Entered);
            Assert.IsTrue(ladder.CanInteract, "Player must be able to climb the ladder again after dropping outside.");

            // 4. Generator checkpoint respawn leaves Stalker holding at fair distance (C3)
            stalker.ResetToSafeStart(true);
            yield return new WaitForSeconds(0.5f);
            Assert.IsTrue(stalker.IsWaitingForGeneratorRestart, "Stalker must wait off-route after Generator checkpoint respawn.");
            Assert.Greater(Vector3.Distance(stalker.transform.position, new Vector3(131.5f, 8f, 60.5f)), 14f,
                "Stalker must stay at a fair starting distance until generator lever is pulled.");

            // 6. TeleportTo resets bridge/lookout state & refills stamina (M11)
            player.SetOnCreakyBridge(true);
            player.TeleportTo(new Vector3(49f, 3f, 59f), 45f, true);
            Assert.IsFalse(player.OnCreakyBridge);
            Assert.AreEqual(1f, player.StaminaNormalized, 0.01f);

            LogAssert.NoUnexpectedReceived();
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator Opening_StartsAfterTheCrash()
        {
#if UNITY_EDITOR
            yield return LoadGrayboxScene();
            var car = GameObject.Find("Vintage coupe").transform;
            var hull = GameObject.Find("WreckCollider").transform;
            var start = car.position;
            var heading = car.rotation;
            var hullStart = hull.position;
            Assert.IsNotNull(GameObject.Find("RoadClue_DeliverySlip"));
            Assert.IsNotNull(GameObject.Find("Detached bumper rail"));
            for (float end = Time.realtimeSinceStartup + 1.5f; Time.realtimeSinceStartup < end;)
            {
                Assert.Less(Vector3.Distance(start, car.position), 0.001f);
                Assert.Less(Quaternion.Angle(heading, car.rotation), 0.01f);
                Assert.Less(Vector3.Distance(hullStart, hull.position), 0.001f);
                yield return null;
            }
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator PlayerClearance_PreventsStandingUnderFallenTree()
        {
#if UNITY_EDITOR
            yield return LoadGrayboxScene();

            var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
            Assert.IsNotNull(player);

            player.TeleportTo(new Vector3(45.0f, 2.6f, 43.0f), 0f, false);
            player.ApplyCrouchState(true);
            yield return null;

            bool stoodUp = player.TryStandUp();
            Assert.IsFalse(stoodUp, "Player must remain crouched under the 1.25m root gap.");
            Assert.IsTrue(player.IsCrouched);
            Assert.IsTrue(player.ShowLowClearanceHint, "Standing under low clearance must show the Low clearance hint.");

            LogAssert.NoUnexpectedReceived();
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator GraphicsPresetsAndRuntimePools_ScaleCleanlyWithoutSpawningAudioObjects()
        {
#if UNITY_EDITOR
            string prefKey = RoadBackGraphicsSettings.PreferenceKey;
            string presetKey = RoadBackGraphicsSettings.PresetPreferenceKey;
            string volKey = RoadBackGraphicsSettings.VolumePreferenceKey;
            bool hadPref = PlayerPrefs.HasKey(prefKey);
            int prevPref = PlayerPrefs.GetInt(prefKey);
            bool hadPreset = PlayerPrefs.HasKey(presetKey);
            int prevPreset = PlayerPrefs.GetInt(presetKey);
            bool hadVol = PlayerPrefs.HasKey(volKey);
            float prevVol = PlayerPrefs.GetFloat(volKey, 1f);

            try
            {
                PlayerPrefs.DeleteKey(prefKey);
                PlayerPrefs.DeleteKey(presetKey);
                yield return LoadGrayboxScene();

                var options = Object.FindAnyObjectByType<RoadBackHUD>().GraphicsOptions;
                var grass = Object.FindAnyObjectByType<RoadBackGrassField>();
                var audio = RoadBackAudio.Instance;
                Assert.IsNotNull(options);
                Assert.IsNotNull(grass);
                Assert.IsNotNull(audio);

                var roadsideTree = GameObject.Find("VisualDressing/Woodland Art/Canopy")
                    .GetComponentsInChildren<LODGroup>()
                    .First(tree => Vector3.Distance(tree.transform.position, new Vector3(16f, 3f, 25f)) < 10f &&
                        tree.GetLODs().Length >= 4);
                var treeLevels = roadsideTree.GetLODs();
                var nearbyTreeMesh = treeLevels[1].renderers.First(renderer => renderer != null && !renderer.forceRenderingOff);
                var distantTreeMesh = treeLevels[treeLevels.Length - 1].renderers
                    .Except(treeLevels.Take(treeLevels.Length - 1).SelectMany(level => level.renderers))
                    .First(renderer => renderer != null && !renderer.forceRenderingOff);

                // Low (WebGL) preset reduces grass range & density and disables directional + local shadows
                options.ApplyPreset(RoadBackGraphicsSettings.Preset.Low);
                Assert.AreEqual(RoadBackGraphicsSettings.Preset.Low, options.CurrentPreset);
                Assert.Less(grass.MaxDrawDistance, 30f);
                Assert.Less(grass.DensityRatio, 0.5f);
                Assert.IsFalse(options.IsEnabled(RoadBackGraphicsSettings.Option.LocalShadows));
                Assert.IsTrue(distantTreeMesh.forceRenderingOff);
                Assert.IsFalse(nearbyTreeMesh.forceRenderingOff);

                // Medium preset balances grass and restores local shadows
                options.ApplyPreset(RoadBackGraphicsSettings.Preset.Medium);
                Assert.AreEqual(RoadBackGraphicsSettings.Preset.Medium, options.CurrentPreset);
                Assert.Greater(grass.MaxDrawDistance, 30f);
                Assert.IsTrue(options.IsEnabled(RoadBackGraphicsSettings.Option.LocalShadows));
                Assert.IsFalse(distantTreeMesh.forceRenderingOff);

                // High (PC) preset restores full quality
                options.ApplyPreset(RoadBackGraphicsSettings.Preset.High);
                Assert.AreEqual(RoadBackGraphicsSettings.Preset.High, options.CurrentPreset);
                Assert.AreEqual(1f, grass.DensityRatio, 0.001f);

                // Master volume persists and updates AudioListener
                options.SetMasterVolume(0.45f);
                Assert.AreEqual(0.45f, AudioListener.volume, 0.001f);
                options.SetMasterVolume(1f);

                // Pooled 3D one-shot audio must NOT spawn temporary root "OneShotAudio" GameObjects
                int childCountBefore = audio.transform.childCount;
                audio.PlayAtPoint(audio.FootstepRockClip, Vector3.zero, 0.3f);
                audio.PlayAtPoint(audio.BootScrapeClip, Vector3.one, 0.3f);
                Assert.IsNull(GameObject.Find("OneShotAudio"), "PlayAtPoint should reuse pooled AudioSources instead of spawning GameObjects.");
                Assert.AreEqual(childCountBefore, audio.transform.childCount);

                // Horror lights must be present and steady out cleanly under ReduceCameraMotion (GDD §9.1)
                var horrorLights = Object.FindObjectsByType<RoadBackHorrorLightFX>(FindObjectsInactive.Exclude);
                Assert.GreaterOrEqual(horrorLights.Length, 5, "Expected RoadBackHorrorLightFX components wired onto scene horror lights.");
                RoadBackState.Instance.ReduceCameraMotion = true;
                yield return null;
                float steadyIntensity = horrorLights[0].TargetLight.intensity;
                yield return new WaitForSeconds(0.15f);
                Assert.AreEqual(steadyIntensity, horrorLights[0].TargetLight.intensity, 0.001f,
                    "ReduceCameraMotion must freeze pulsing/flickering horror lights to steady glow.");
                RoadBackState.Instance.ReduceCameraMotion = false;

                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (hadPref) PlayerPrefs.SetInt(prefKey, prevPref); else PlayerPrefs.DeleteKey(prefKey);
                if (hadPreset) PlayerPrefs.SetInt(presetKey, prevPreset); else PlayerPrefs.DeleteKey(presetKey);
                if (hadVol) PlayerPrefs.SetFloat(volKey, prevVol); else PlayerPrefs.DeleteKey(volKey);
                AudioListener.volume = prevVol;
                PlayerPrefs.Save();
            }
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator HairpinRoad_ToWashout_HasNoInvisibleWallAndSealsFlank()
        {
#if UNITY_EDITOR
            yield return LoadGrayboxScene();

            // Verify U-turn roadway from curve entry -> apex -> washout has zero blocking invisible walls
            var segments = new (Vector3 a, Vector3 b)[]
            {
                (new Vector3(35.0f, 2.0f, 29.5f), new Vector3(35.0f, 2.0f, 43.0f)),
                (new Vector3(35.0f, 2.0f, 43.0f), new Vector3(32.0f, 2.0f, 46.0f)),
                (new Vector3(32.0f, 2.0f, 46.0f), new Vector3(20.0f, 2.0f, 46.0f))
            };

            foreach (var (a, b) in segments)
            {
                Vector3 dir = b - a;
                var hits = Physics.CapsuleCastAll(
                    a + Vector3.up * 0.45f,
                    a + Vector3.up * 1.55f,
                    0.30f,
                    dir.normalized,
                    dir.magnitude,
                    ~0,
                    QueryTriggerInteraction.Ignore);

                var blockers = hits
                    .Where(h => h.collider != null && !(h.collider is TerrainCollider)
                        && h.collider.GetComponentInParent<RoadBackPlayerController>() == null)
                    .Select(h => h.collider.name)
                    .Distinct()
                    .ToArray();

                Assert.AreEqual(0, blockers.Length,
                    $"U-turn segment {a}->{b} must be unobstructed, but hit: {string.Join(", ", blockers)}");
            }

            // Confirm the fallen tree west flank between U-turn and Forestry Spur remains sealed
            var flankHits = Physics.OverlapSphere(new Vector3(41.3f, 3.0f, 43.0f), 0.5f, ~0, QueryTriggerInteraction.Ignore);
            Assert.IsTrue(flankHits.Any(c => !(c is TerrainCollider)),
                "Fallen tree west flank must remain sealed against bypass.");

            LogAssert.NoUnexpectedReceived();
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator StartFlow_SafetyNoticeTitleFovAndReturnToTitle_WorkCleanly()
        {
#if UNITY_EDITOR
            bool hadSafety = PlayerPrefs.HasKey(RoadBackState.SafetyNoticeAcceptedKey);
            int prevSafety = PlayerPrefs.GetInt(RoadBackState.SafetyNoticeAcceptedKey, 0);
            bool hadReduce = PlayerPrefs.HasKey(RoadBackState.ReduceMotionPreferenceKey);
            int prevReduce = PlayerPrefs.GetInt(RoadBackState.ReduceMotionPreferenceKey, 0);
            bool hadFov = PlayerPrefs.HasKey(RoadBackState.FieldOfViewPreferenceKey);
            float prevFov = PlayerPrefs.GetFloat(RoadBackState.FieldOfViewPreferenceKey, 70f);

            try
            {
                PlayerPrefs.DeleteKey(RoadBackState.SafetyNoticeAcceptedKey);
                PlayerPrefs.DeleteKey(RoadBackState.ReduceMotionPreferenceKey);
                PlayerPrefs.DeleteKey(RoadBackState.FieldOfViewPreferenceKey);
                PlayerPrefs.Save();

                yield return LoadGrayboxScene(skipStartFlow: false);

                var state = RoadBackState.Instance;
                var player = Object.FindAnyObjectByType<RoadBackPlayerController>();
                Assert.IsNotNull(state);
                Assert.IsNotNull(player);

                Assert.IsTrue(state.IsShowingSafetyNotice, "Fresh launch must show the photosensitivity & comfort notice first.");
                Assert.IsTrue(state.IsOnTitleScreen, "Fresh launch must stay on the Title Screen after the safety notice.");
                Assert.IsTrue(state.IsInStartFlow);
                Assert.AreEqual(CursorLockMode.None, UnityEngine.Cursor.lockState);

                state.AcceptSafetyNotice(true);
                Assert.IsFalse(state.IsShowingSafetyNotice);
                Assert.IsTrue(state.IsOnTitleScreen);
                Assert.IsTrue(state.ReduceCameraMotion);
                Assert.AreEqual(1, PlayerPrefs.GetInt(RoadBackState.SafetyNoticeAcceptedKey, 0));
                Assert.AreEqual(1, PlayerPrefs.GetInt(RoadBackState.ReduceMotionPreferenceKey, 0));

                state.FieldOfView = 82f;
                yield return null;
                Assert.AreEqual(82f, PlayerPrefs.GetFloat(RoadBackState.FieldOfViewPreferenceKey, 0f), 0.01f);
                Assert.AreEqual(82f, player.PlayerCamera.fieldOfView, 0.01f);

                state.BeginPlayFromTitle();
                yield return null;
                Assert.IsFalse(state.IsOnTitleScreen);
                Assert.IsFalse(state.IsInStartFlow);

                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (hadSafety) PlayerPrefs.SetInt(RoadBackState.SafetyNoticeAcceptedKey, prevSafety);
                else PlayerPrefs.DeleteKey(RoadBackState.SafetyNoticeAcceptedKey);

                if (hadReduce) PlayerPrefs.SetInt(RoadBackState.ReduceMotionPreferenceKey, prevReduce);
                else PlayerPrefs.DeleteKey(RoadBackState.ReduceMotionPreferenceKey);

                if (hadFov) PlayerPrefs.SetFloat(RoadBackState.FieldOfViewPreferenceKey, prevFov);
                else PlayerPrefs.DeleteKey(RoadBackState.FieldOfViewPreferenceKey);

                PlayerPrefs.Save();
            }
#else
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator StalkerButcher_AnimatorConfiguredAndTransitionsAcrossStates()
        {
#if UNITY_EDITOR
            yield return LoadGrayboxScene(skipStartFlow: true);

            var state = RoadBackState.Instance;
            var stalker = StalkerController.FindMain();
            Assert.IsNotNull(stalker);

            var anim = stalker.CharacterAnimator;
            Assert.IsNotNull(anim, "Stalker must have an Animator for The Butcher.");
            Assert.IsNotNull(anim.runtimeAnimatorController, "Stalker Animator must have AC_StalkerButcher assigned.");
            Assert.IsFalse(anim.applyRootMotion, "NavMeshAgent drives Stalker movement; root motion must be off.");

            // Let patrol accelerate for 0.6 s of game time (frame counts run too fast in batch mode)
            yield return new WaitForSeconds(0.6f);
            Assert.Greater(anim.GetFloat("Speed"), 0.15f, "Patrolling Stalker should drive Animator Speed > 0.15.");

            // Pause freezes Animator cleanly and unpause restores speed = 1
            state.SetPaused(true);
            yield return null;
            Assert.AreEqual(0f, anim.speed, 0.01f, "Animator must freeze while paused.");
            state.SetPaused(false);
            yield return null;
            Assert.AreEqual(1f, anim.speed, 0.01f, "Animator must resume when unpaused.");

            // Verify strictly one active Butcher (no duplicate disappearing DistantStalkerGlimpse) and growl clips loaded
            var activeStalkers = Object.FindObjectsByType<StalkerController>(FindObjectsInactive.Exclude);
            Assert.AreEqual(1, activeStalkers.Length, "There must be strictly one Butcher in the scene.");
            var glimpse = GameObject.Find("DistantStalkerGlimpse");
            Assert.IsNull(glimpse, "Duplicate disappearing DistantStalkerGlimpse decoy must be removed/inactive.");
            Assert.IsNotNull(RoadBackAudio.Instance.ButcherGrowlClip, "Butcher growl clip must be generated.");
            Assert.IsNotNull(RoadBackAudio.Instance.ButcherAlertGrowlClip, "Butcher alert growl clip must be generated.");
            Assert.IsNotNull(RoadBackAudio.Instance.MetalDoorClip, "Metal door opening clip (Mix/MetalDoor.ogg) must be loaded.");

            LogAssert.NoUnexpectedReceived();
#else
            yield break;
#endif
        }
    }
}
