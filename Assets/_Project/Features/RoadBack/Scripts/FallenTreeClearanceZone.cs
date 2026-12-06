using System.Collections;
using UnityEngine;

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
