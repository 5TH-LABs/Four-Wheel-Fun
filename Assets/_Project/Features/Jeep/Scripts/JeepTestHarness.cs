using System.Collections;
using FWF.RoadBack;
using UnityEngine;

namespace FWF.Jeep
{
    /// <summary>Jeep_TestScene only: walks the story up to the lit beacon and asks for the drive.</summary>
    public class JeepTestHarness : MonoBehaviour
    {
        private IEnumerator Start()
        {
            yield return null; // let JeepRailDrive subscribe
            var state = RoadBackState.Instance;
            state.BeginPlayFromTitle();
            state.CollectFuse();
            state.CollectCable();
            state.InstallFuse();
            state.InstallCable();
            state.StartGenerator();
            state.LatchRadioRoom();
            state.AcknowledgeSos();
            state.ActivateBeacon();
            state.RequestJeepDrive();
        }
    }
}
