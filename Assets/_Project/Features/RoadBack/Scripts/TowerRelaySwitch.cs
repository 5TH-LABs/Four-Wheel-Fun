using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>One coupled knife-switch relay of the Loop 2 tower matrix puzzle.</summary>
    public class TowerRelaySwitch : RoadBackInteractable
    {
        private TowerRelayPuzzle puzzle;
        private int index;
        private Transform leverVisual;
        private Quaternion leverBaseRot = Quaternion.identity;
        private bool thrownUp;
        private float currentLeverDeg = 46f;

        public void Configure(TowerRelayPuzzle owner, int switchIndex, Transform lever = null)
        {
            puzzle = owner;
            index = switchIndex;
            leverVisual = lever;
            if (leverVisual != null) leverBaseRot = leverVisual.localRotation;
            int[] linked = TowerRelayPuzzle.SwitchFlips[switchIndex];
            string circuit = $"{linked[0] + 1}-{linked[1] + 1}-{linked[2] + 1}";
            SetPrompt($"Throw knife-switch {switchIndex + 1} (coupled lamps {circuit})");
            currentLeverDeg = thrownUp ? -46f : 46f;
            ApplyLeverRotation();
        }

        public override bool CanInteract => base.CanInteract && puzzle != null && !puzzle.Solved;

        public override void Interact(RoadBackPlayerController player)
        {
            if (!CanInteract) return;
            thrownUp = !thrownUp;
            puzzle.Flip(index);
            Vector3 sparkPos = leverVisual != null ? leverVisual.position : transform.position;
            RoadBackPropVisuals.SpawnSparks(sparkPos, new Color(1.0f, 0.72f, 0.28f), 16, 2.2f, 0.012f);
        }

        private void Update()
        {
            if (leverVisual == null) return;
            float target = thrownUp ? -46f : 46f;
            if (Mathf.Abs(currentLeverDeg - target) > 0.1f)
            {
                currentLeverDeg = Mathf.MoveTowards(currentLeverDeg, target, Time.deltaTime * 420f);
                ApplyLeverRotation();
            }
        }

        private void ApplyLeverRotation()
        {
            if (leverVisual != null)
            {
                leverVisual.localRotation = Quaternion.Euler(currentLeverDeg, 0f, 0f) * leverBaseRot;
            }
            else
            {
                transform.localRotation = Quaternion.Euler(0f, 0f, thrownUp ? 180f : 0f);
            }
        }
    }
}
