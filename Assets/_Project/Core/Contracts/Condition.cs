using System;
using UnityEngine;

namespace FWF.Core
{
    /// <summary>
    /// A true/false requirement (lever pulled, part collected) that doors and gates can watch.
    /// Subclasses call SetMet; listeners subscribe to Changed and then read IsMet.
    /// </summary>
    public abstract class Condition : MonoBehaviour
    {
        public bool IsMet { get; private set; }

        /// <summary>Raised only when IsMet actually flips.</summary>
        public event Action Changed;

        protected void SetMet(bool met)
        {
            if (met == IsMet) return;
            IsMet = met;
            Changed?.Invoke();
        }
    }
}
