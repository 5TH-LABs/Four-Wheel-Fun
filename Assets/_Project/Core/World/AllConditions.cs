using UnityEngine;

namespace FWF.Core
{
    /// <summary>Met while every listed condition is met. With an empty list it is never met.</summary>
    public class AllConditions : Condition
    {
        [SerializeField] private Condition[] conditions = new Condition[0];

        bool listening;

        /// <summary>Replaces the list; for objects built from code.</summary>
        public void Watch(params Condition[] list)
        {
            Listen(false);
            conditions = list;
            Listen(isActiveAndEnabled);
            Check();
        }

        void OnEnable()
        {
            Listen(true);
            Check();
        }

        void Start() => Check(); // every Awake has run by now

        void OnDisable() => Listen(false);

        void Listen(bool on)
        {
            if (on == listening) return;
            listening = on;
            foreach (var condition in conditions)
            {
                if (condition == null) continue;
                if (on) condition.Changed += Check;
                else condition.Changed -= Check;
            }
        }

        void Check()
        {
            bool all = conditions.Length > 0;
            foreach (var condition in conditions) all &= condition != null && condition.IsMet;
            SetMet(all);
        }
    }
}
