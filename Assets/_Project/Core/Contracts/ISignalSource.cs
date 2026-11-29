using UnityEngine;

namespace FWF.Core
{
    /// <summary>Something the radio can detect: parts, the tower, decoys.</summary>
    public interface ISignalSource
    {
        Vector3 Position { get; }

        /// <summary>False means the radio ignores it, for example a part already collected.</summary>
        bool IsAvailable { get; }
    }
}
