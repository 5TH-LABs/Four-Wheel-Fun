using FWF.Core;
using UnityEngine;

namespace FWF.Radio
{
    public sealed class SignalSource : MonoBehaviour, ISignalSource
    {
        public Vector3 Position => transform.position;
        public bool IsAvailable => isActiveAndEnabled;
    }
}
