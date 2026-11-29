using UnityEngine;

namespace FWF.Core
{
    /// <summary>
    /// The single game-state object (GDD 13.1). Put exactly one in the game scene, and one in your test scene.
    /// It is not kept across scene loads, so restarting the scene starts with a clean event hub.
    /// </summary>
    [DefaultExecutionOrder(-1000)] // Awake runs first, so Instance is ready in other scripts' OnEnable.
    public class GameState : MonoBehaviour
    {
        public static GameState Instance { get; private set; }

        public GameEvents Events { get; } = new GameEvents();

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}
