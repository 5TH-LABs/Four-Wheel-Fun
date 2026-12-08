using UnityEngine;

namespace FWF.RoadBack
{
    public sealed class RoadBackOpeningImpact : MonoBehaviour
    {
        [SerializeField] Transform car;
        [SerializeField] Transform collisionHull;
        [SerializeField] GameObject[] impactProps;
        Vector3 restingPosition;
        Quaternion restingRotation;
        Vector3 hullPosition;
        Quaternion hullRotation;
        float elapsed;
        bool struck;

        public void Configure(Transform vehicle, Transform hull, GameObject[] props)
        {
            car = vehicle;
            collisionHull = hull;
            impactProps = props;
        }

        void Start()
        {
            restingPosition = car.position;
            restingRotation = car.rotation;
            hullPosition = collisionHull.position;
            hullRotation = collisionHull.rotation;
            foreach (var prop in impactProps) prop.SetActive(false);
            Pose(0);
        }

        void Update()
        {
            if (RoadBackState.Instance && (RoadBackState.Instance.IsPaused || RoadBackState.Instance.IsInStartFlow)) return;
            elapsed += Time.deltaTime;
            Pose(elapsed);
            if (!struck && elapsed >= .92f)
            {
                struck = true;
                foreach (var prop in impactProps) prop.SetActive(true);
                var sound = RoadBackAudio.Instance;
                if (sound)
                {
                    sound.PlayAtPoint(sound.GateSlamClip, restingPosition, .95f, 32, .78f);
                    sound.PlayAtPoint(sound.TinTagRattleClip, restingPosition, .75f, 23, .71f);
                }
                if (RoadBackState.Instance) RoadBackState.Instance.AddCaption("[Up on the cliff road: tyres skid, metal buckles. A hazard light starts clicking.]");
            }
            if (elapsed >= 1.88f) enabled = false;
        }

        void Pose(float time)
        {
            float remaining = Mathf.Clamp01(1-time/.92f);
            float bounce = Mathf.Max(0,time-.92f);
            float kick = time>=1.88f ? 0 : Mathf.Sin(bounce*17)*Mathf.Exp(-bounce*5.4f);
            var offset = new Vector3(4.4f*remaining,kick*.075f,-1.02f*remaining);
            var rotation = Quaternion.Euler(kick*1.8f,remaining*-17,kick*4);
            car.SetPositionAndRotation(restingPosition+offset,rotation*restingRotation);
            collisionHull.SetPositionAndRotation(hullPosition+offset,rotation*hullRotation);
        }
    }
}
