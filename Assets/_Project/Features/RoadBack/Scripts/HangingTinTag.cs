using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// Optional hanging tin tag at the cable shed entrance (99.5,5,68.6).
    /// Brushing it rings a 10m sound event (multiplied by heavy rain).
    /// Pressing E ties it against the post permanently.
    /// </summary>
    public class HangingTinTag : RoadBackInteractable
    {
        [SerializeField] private Transform swingPivot;
        [SerializeField] private float bumpNoiseRadius = 10f;
        [SerializeField] private float settleCooldown = 3.5f;
        public const float TieHoldSeconds = 1.6f;

        private bool tiedOff;
        private float swingEnergy;
        private float cooldownTimer;
        private float phase;
        private bool tying;
        private float tieElapsed;
        private readonly GameObject[] twineWraps = new GameObject[3];
        private GameObject twineKnot;

        private void Start()
        {
            Mount3DTinTag();
            DelayedShedBell.Install(this);
        }

        private void Mount3DTinTag()
        {
            var prefab = RoadBackPropVisuals.LoadPropPrefab("TinTagTwine");
            if (prefab == null) return;

            Transform host = swingPivot != null ? swingPivot : transform;
            // Keep renderer on this GameObject intact for DelayedShedBell.Install(tag) sharedMaterial lookup,
            // only hide the flat cube mesh on swingPivot's child plate if different, or scale smoothly beside it.
            var prop = Instantiate(prefab, host);
            prop.name = "TinTagTwine3D";
            RoadBackPropVisuals.ApplyPbrMaterials(prop);
            prop.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            prop.transform.localRotation = Quaternion.identity;
            prop.transform.localScale = Vector3.one * 2.2f;

            for (int i = 0; i < 3; i++)
            {
                twineWraps[i] = RoadBackPropVisuals.FindChildDeep(prop.transform, $"Twine_Wrap_{i + 1}")?.gameObject;
                if (twineWraps[i] != null) twineWraps[i].SetActive(false);
            }
            twineKnot = RoadBackPropVisuals.FindChildDeep(prop.transform, "Twine_Knot")?.gameObject;
            if (twineKnot != null) twineKnot.SetActive(false);

            var selfRenderer = GetComponent<Renderer>();
            if (selfRenderer != null) selfRenderer.enabled = false;
        }

        private void RefreshTwineVisuals()
        {
            float p = tiedOff ? 1f : (tying ? TieProgress01 : 0f);
            if (twineWraps[0] != null) twineWraps[0].SetActive(p >= 0.22f);
            if (twineWraps[1] != null) twineWraps[1].SetActive(p >= 0.52f);
            if (twineWraps[2] != null) twineWraps[2].SetActive(p >= 0.80f);
            if (twineKnot != null) twineKnot.SetActive(tiedOff || p >= 0.94f);
        }

        public bool IsTiedOff => tiedOff;
        public bool IsTying => tying;
        public float TieProgress01 => Mathf.Clamp01(tieElapsed / TieHoldSeconds);

        public void Configure(Transform pivot)
        {
            swingPivot = pivot;
            SetPrompt("Hold E steadily to tie tin tag");
        }

        public override string Prompt => tying
            ? $"Tying tin tag silently ({Mathf.RoundToInt(TieProgress01 * 100f)}%)"
            : "Hold E steadily to tie tin tag (don't slip!)";

        public override bool CanInteract => base.CanInteract && !tiedOff;

        public override void Interact(RoadBackPlayerController player)
        {
            if (tiedOff) return;
            if (player == null)
            {
                CompleteTie();
                return;
            }
            BeginTie();
        }

        public void BeginTie()
        {
            if (tiedOff || tying) return;
            tying = true;
            tieElapsed = 0f;
        }

        public void TickTie(bool holding, float deltaTime)
        {
            if (!tying || tiedOff) return;
            if (!holding)
            {
                bool slipped = tieElapsed > 0.12f;
                tying = false;
                tieElapsed = 0f;
                if (slipped)
                {
                    RoadBackState.Instance?.AddCaption("[Your fingers slipped — the tin tag rattles!]", 2.8f);
                    RingTag();
                }
                return;
            }

            tieElapsed += deltaTime;
            if (tieElapsed >= TieHoldSeconds)
            {
                tying = false;
                CompleteTie();
            }
        }

        private void CompleteTie()
        {
            if (tiedOff) return;
            tiedOff = true;
            tying = false;
            swingEnergy = 0f;
            RefreshTwineVisuals();

            if (swingPivot != null)
            {
                swingPivot.localRotation = Quaternion.Euler(0f, 0f, 38f);
            }

            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.MarkTinTagTied();
                RoadBackState.Instance.AddCaption("[Tin tag secured silently]");
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (tiedOff || cooldownTimer > 0f) return;
            if (other.GetComponentInParent<RoadBackPlayerController>() == null) return;

            RingTag();
        }

        public void RingTag()
        {
            if (tiedOff || cooldownTimer > 0f) return;
            cooldownTimer = settleCooldown;
            swingEnergy = 1f;

            if (RoadBackAudio.Instance != null)
            {
                RoadBackAudio.Instance.PlayAtPoint(RoadBackAudio.Instance.TinTagRattleClip, transform.position, 0.78f, 22f);
            }

            if (RoadBackState.Instance != null)
            {
                RoadBackState.Instance.EmitNoise(transform.position, bumpNoiseRadius, "Hanging tin tag");
                RoadBackState.Instance.AddCaption("[Tin tag rattles loudly at the shed door]");
            }
        }

        private void Update()
        {
            if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
            RefreshTwineVisuals();
            if (tiedOff || swingPivot == null) return;

            if (tying)
            {
                // Physically pull the swaying corrugated tin plate flush to the post as twine wraps tighten!
                float targetAngle = Mathf.Lerp(0f, 38f, TieProgress01);
                swingPivot.localRotation = Quaternion.Lerp(swingPivot.localRotation, Quaternion.Euler(0f, 0f, targetAngle), Time.deltaTime * 10f);
                return;
            }

            phase += Time.deltaTime * (swingEnergy > 0.05f ? 8.5f : 2.1f);
            swingEnergy = Mathf.MoveTowards(swingEnergy, 0f, Time.deltaTime * 0.32f);
            float angle = Mathf.Sin(phase) * Mathf.Lerp(5f, 34f, swingEnergy);
            swingPivot.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
