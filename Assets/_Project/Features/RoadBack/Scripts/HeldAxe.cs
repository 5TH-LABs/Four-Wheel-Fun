using System;
using UnityEngine;

namespace FWF.RoadBack
{
    /// <summary>
    /// The felling axe in the right hand: enforces correct upright, blade-forward orientation
    /// on startup (fixing flipped mesh builds), then drives wind-back, strike, and recovery swings.
    /// </summary>
    public sealed class HeldAxe : MonoBehaviour
    {
        const float WindUp = 0.14f;
        const float Impact = 0.26f;
        const float Duration = 0.6f;

        private Quaternion rest;
        private float time = -1f;
        private float holdCharge;
        private Action onImpact;

        public bool Swinging => time >= 0f;
        public float HoldCharge => holdCharge;

        /// <summary>Draws the 3D felling axe back over the player's shoulder while holding LMB to aim a blow.</summary>
        public void SetHoldCharge(float charge01)
        {
            holdCharge = Mathf.Clamp01(charge01);
            if (!Swinging)
            {
                float backAngle = Mathf.Lerp(0f, -34f, holdCharge);
                float rollAngle = Mathf.Lerp(0f, -8f, holdCharge);
                transform.localRotation = Quaternion.Euler(backAngle, 0f, rollAngle) * rest;
            }
        }

        private void Awake()
        {
            NormalizeAxeModelOrientation();
            rest = transform.localRotation;
        }

        /// <summary>
        /// Ensures the child axe mesh always stands upright (+Y head, -Y grip) with the thin cutting
        /// blade facing strictly forward (+Z, angled slightly inward in the right hand) rather than flipped.
        /// Works whether the imported mesh is CPU-readable or GPU-only (using bounds fallback for Camp_Forestry_Axe).
        /// </summary>
        private void NormalizeAxeModelOrientation()
        {
            // Ensure parent holder is level upright so old scene transforms cannot roll the axe sideways.
            transform.localPosition = new Vector3(0.32f, -0.46f, 0.56f);
            transform.localRotation = Quaternion.identity;

            var mf = GetComponentInChildren<MeshFilter>(true);
            if (mf == null || mf.sharedMesh == null) return;

            var model = mf.transform;
            Vector3 rawScale = model.localScale;
            Vector3 absScale = new Vector3(Mathf.Abs(rawScale.x), Mathf.Abs(rawScale.y), Mathf.Abs(rawScale.z));

            Vector3 up;
            Vector3 blade;
            float length;
            Vector3 centre;

            if (mf.sharedMesh.isReadable &&
                TryComputeHandleAndBlade(mf.sharedMesh.vertices, absScale, out up, out blade, out length, out centre))
            {
                // Computed directly from readable mesh vertices.
            }
            else
            {
                // Non-readable FBX mesh (Camp_Forestry_Axe in 15_Abandoned_Forestry_Camp_Set.fbx has isReadable=0,
                // bakeAxisConversion=1): Unity's LH Z-flip maps Blender +Z (axe head) -> Unity -Z (Vector3.back),
                // Blender -Z (grip) -> Unity +Z (Vector3.forward), and Blender -Y (sharp blade) -> Unity -Y (Vector3.down).
                Bounds b = mf.sharedMesh.bounds;
                Vector3 sz = Vector3.Scale(b.size, absScale);
                centre = Vector3.Scale(b.center, absScale);
                if (sz.z >= sz.y && sz.z >= sz.x)
                {
                    up = Vector3.back;
                    blade = Vector3.down;
                    length = sz.z;
                }
                else if (sz.y >= sz.x && sz.y >= sz.z)
                {
                    up = Vector3.up;
                    blade = Vector3.forward;
                    length = sz.y;
                }
                else
                {
                    up = Vector3.right;
                    blade = Vector3.forward;
                    length = sz.x;
                }
            }

            // Iconic first-person right-hand felling-axe pose matching reference:
            // upright steel head on top, wooden handle leaning gently right (-11 deg roll),
            // blunt poll on the right, and wide curved cutting blade sweeping forward-left (-56 deg yaw).
            float targetScale = length > 0.01f ? 0.64f / length : 1f;
            Quaternion pose = Quaternion.Euler(6f, 0f, -11f) * Quaternion.Euler(0f, -56f, 0f);
            Quaternion meshToForwardUp = Quaternion.Inverse(Quaternion.LookRotation(blade, up));

            model.localRotation = pose * meshToForwardUp;
            model.localScale = absScale * targetScale;
            model.localPosition = pose * (Vector3.up * 0.24f) - model.localRotation * (centre * targetScale);
        }

        public static bool TryComputeHandleAndBlade(
            Vector3[] rawVertices,
            Vector3 scale,
            out Vector3 up,
            out Vector3 blade,
            out float length,
            out Vector3 centre)
        {
            up = Vector3.up;
            blade = Vector3.forward;
            length = 0.76f;
            centre = Vector3.zero;
            if (rawVertices == null || rawVertices.Length < 8) return false;

            // 1. Find principal handle axis using bounding box extents (longest local axis of the felling axe)
            Vector3 min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            Vector3 max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            for (int i = 0; i < rawVertices.Length; i++)
            {
                Vector3 p = Vector3.Scale(rawVertices[i], scale);
                if (p.x < min.x) min.x = p.x;
                if (p.y < min.y) min.y = p.y;
                if (p.z < min.z) min.z = p.z;
                if (p.x > max.x) max.x = p.x;
                if (p.y > max.y) max.y = p.y;
                if (p.z > max.z) max.z = p.z;
            }

            Vector3 span = max - min;
            centre = (min + max) * 0.5f;
            int longAxis = span.x >= span.y && span.x >= span.z ? 0 : (span.y >= span.z ? 1 : 2);
            length = span[longAxis];
            if (length < 0.05f) return false;

            Vector3 axis = longAxis == 0 ? Vector3.right : (longAxis == 1 ? Vector3.up : Vector3.forward);

            // 2. Determine which end along `axis` holds the axe head (greater perpendicular span in the end 25%)
            float plusSpread = 0f, minusSpread = 0f;
            float endCutoff = length * 0.22f;
            for (int i = 0; i < rawVertices.Length; i++)
            {
                Vector3 rel = Vector3.Scale(rawVertices[i], scale) - centre;
                float along = Vector3.Dot(rel, axis);
                float perp = (rel - axis * along).magnitude;
                if (along > endCutoff && perp > plusSpread) plusSpread = perp;
                else if (along < -endCutoff && perp > minusSpread) minusSpread = perp;
            }
            if (minusSpread > plusSpread) axis = -axis;
            up = axis;

            // 3. Inside the upper head band, find the head's wide axis (blade <-> poll) and pick the THINNER tip as the sharp blade!
            Vector3 candA = longAxis == 0 ? Vector3.up : Vector3.right;
            Vector3 candB = Vector3.Cross(up, candA).normalized;
            float minA = float.MaxValue, maxA = float.MinValue;
            float minB = float.MaxValue, maxB = float.MinValue;
            float headMin = length * 0.24f;

            for (int i = 0; i < rawVertices.Length; i++)
            {
                Vector3 rel = Vector3.Scale(rawVertices[i], scale) - centre;
                if (Vector3.Dot(rel, up) < headMin) continue;
                float a = Vector3.Dot(rel, candA);
                float b = Vector3.Dot(rel, candB);
                if (a < minA) minA = a;
                if (a > maxA) maxA = a;
                if (b < minB) minB = b;
                if (b > maxB) maxB = b;
            }

            Vector3 headAxis = (maxA - minA) >= (maxB - minB) ? candA : candB;
            Vector3 thickAxis = Vector3.Cross(up, headAxis).normalized;
            float headLo = (maxA - minA) >= (maxB - minB) ? minA : minB;
            float headHi = (maxA - minA) >= (maxB - minB) ? maxA : maxB;
            float headSpan = headHi - headLo;
            if (headSpan < 0.02f) return false;

            float posMinT = float.MaxValue, posMaxT = float.MinValue;
            float negMinT = float.MaxValue, negMaxT = float.MinValue;
            float posThresh = headHi - headSpan * 0.24f;
            float negThresh = headLo + headSpan * 0.24f;

            for (int i = 0; i < rawVertices.Length; i++)
            {
                Vector3 rel = Vector3.Scale(rawVertices[i], scale) - centre;
                if (Vector3.Dot(rel, up) < headMin) continue;
                float h = Vector3.Dot(rel, headAxis);
                float t = Vector3.Dot(rel, thickAxis);
                if (h >= posThresh)
                {
                    if (t < posMinT) posMinT = t;
                    if (t > posMaxT) posMaxT = t;
                }
                else if (h <= negThresh)
                {
                    if (t < negMinT) negMinT = t;
                    if (t > negMaxT) negMaxT = t;
                }
            }

            float posThickness = posMaxT >= posMinT ? (posMaxT - posMinT) : float.MaxValue;
            float negThickness = negMaxT >= negMinT ? (negMaxT - negMinT) : float.MaxValue;
            // The sharp cutting edge is significantly thinner than the blunt poll!
            blade = negThickness < posThickness ? -headAxis : headAxis;
            return true;
        }

        public bool Play(Action impact)
        {
            if (Swinging) return false;
            onImpact = impact;
            time = 0f;
            return true;
        }

        private void Update()
        {
            if (!Swinging) return;
            time += Time.deltaTime;
            float startAngle = Mathf.Lerp(0f, -34f, holdCharge);
            float angle = time < WindUp ? Mathf.Lerp(startAngle, -34f, time / WindUp)
                : time < Impact ? Mathf.Lerp(-34f, 68f, (time - WindUp) / (Impact - WindUp))
                : Mathf.Lerp(68f, 0f, (time - Impact) / (Duration - Impact));
            transform.localRotation = Quaternion.Euler(angle, angle * 0.22f, 0f) * rest;

            if (onImpact != null && time >= Impact)
            {
                var hit = onImpact;
                onImpact = null;
                hit();
            }
            if (time >= Duration) Rest();
        }

        private void Rest()
        {
            time = -1f;
            holdCharge = 0f;
            onImpact = null;
            transform.localRotation = rest;
        }

        private void OnDisable()
        {
            if (Swinging) Rest();
        }
    }
}
