using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace FWF.RoadBack
{
    /// <summary>
    /// Enforces low clearance under the fallen tree roots or inside the 6m drainage tube.
    /// In tube mode, drops crawl speed to 1.2 m/s, plays an atmospheric roof scrape, and briefly dims the exit light.
    /// </summary>
    public class FallenTreeClearanceZone : MonoBehaviour
    {
        [SerializeField] private bool isDrainageTube;
        [SerializeField] private Light tubeExitLight;

        private bool atmosphericCuePlayed;
        private bool enteredFromYard;

        private void Start()
        {
            // Carve crouch-only tunnels/gaps out of the NavMesh so the 1.9m Butcher can never walk halfway inside,
            // while the player's CharacterController crawls through freely.
            var box = GetComponent<BoxCollider>();
            if (box != null)
            {
                var obs = GetComponent<NavMeshObstacle>();
                if (obs == null) obs = gameObject.AddComponent<NavMeshObstacle>();
                obs.shape = NavMeshObstacleShape.Box;
                obs.center = box.center;
                Vector3 pad = isDrainageTube ? new Vector3(2.2f, 1.4f, 0.6f) : new Vector3(0.8f, 1.4f, 0.8f);
                obs.size = box.size + pad;
                obs.carving = true;
                obs.carveOnlyStationary = false;
            }
        }

        public void Configure(bool tubeMode, Light exitLight = null)
        {
            isDrainageTube = tubeMode;
            tubeExitLight = exitLight;
        }

        private void OnTriggerEnter(Collider other)
        {
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player == null) return;

            player.SetLowClearanceState(true, isDrainageTube);
            if(isDrainageTube) enteredFromYard = player.transform.position.x < transform.position.x - 1f;

            if (isDrainageTube && !atmosphericCuePlayed)
            {
                atmosphericCuePlayed = true;
                StartCoroutine(PlayTubeScrapeRoutine());
            }
        }

        private void OnTriggerExit(Collider other)
        {
            var player = other.GetComponentInParent<RoadBackPlayerController>();
            if (player == null) return;

            player.SetLowClearanceState(false, false);
            if(isDrainageTube && enteredFromYard && player.transform.position.x > transform.position.x + 2f && player.TryGetComponent<RoadBackFieldKit>(out var kit)) kit.CompleteCrawl();
        }

        private IEnumerator PlayTubeScrapeRoutine()
        {
            yield return new WaitForSeconds(0.9f);
            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.BootScrapeClip, transform.position + Vector3.up * 1.4f, 0.7f, 16f, 0.8f);
            }
            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.AddCaption("[Scrape overhead on the concrete tube]");
            }

            if (tubeExitLight != null)
            {
                float original = tubeExitLight.intensity;
                tubeExitLight.intensity = original * 0.25f;
                yield return new WaitForSeconds(0.85f);
                tubeExitLight.intensity = original;
            }
        }
    }
}
