using UnityEngine;
using UnityEngine.Events;

namespace FWF.Core
{
    /// <summary>
    /// Opens once, when its condition is first met, and stays open. Wire doors and lights to Opened.
    /// For several requirements, watch an AllConditions.
    /// </summary>
    public class ConditionGate : MonoBehaviour
    {
        [SerializeField] private Condition condition;
        [SerializeField] private UnityEvent opened = new UnityEvent();

        Condition listeningTo;

        public bool IsOpen { get; private set; }
        public UnityEvent Opened => opened;

        /// <summary>Replaces the watched condition; for objects built from code.</summary>
        public void Watch(Condition newCondition)
        {
            condition = newCondition;
            Listen(isActiveAndEnabled ? condition : null);
            Check();
        }

        void OnEnable()
        {
            Listen(condition);
            Check();
        }

        void Start() => Check();

        void OnDisable() => Listen(null);

        void Listen(Condition target)
        {
            if (listeningTo != null) listeningTo.Changed -= Check;
            listeningTo = target;
            if (listeningTo != null) listeningTo.Changed += Check;
        }

        void Check()
        {
            if (IsOpen || condition == null || !condition.IsMet) return;
            IsOpen = true;
            opened.Invoke();
        }
    }
}
