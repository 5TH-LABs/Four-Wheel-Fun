using UnityEngine;
using UnityEngine.Events;

namespace FWF.Core
{
    /// <summary>
    /// Fires when the player walks in or out (GDD 13.1): warnings, spawns, tutorials. Put it on an object
    /// with a trigger collider. Everything that is not tagged Player is ignored.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TriggerZone : MonoBehaviour
    {
        [SerializeField] private UnityEvent entered = new UnityEvent();
        [SerializeField] private UnityEvent exited = new UnityEvent();

        public UnityEvent Entered => entered;
        public UnityEvent Exited => exited;

        void Reset() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            if (IsPlayer(other)) entered.Invoke();
        }

        void OnTriggerExit(Collider other)
        {
            if (IsPlayer(other)) exited.Invoke();
        }

        static bool IsPlayer(Collider other)
        {
            var body = other.attachedRigidbody;
            return body != null && body.CompareTag("Player");
        }
    }
}
