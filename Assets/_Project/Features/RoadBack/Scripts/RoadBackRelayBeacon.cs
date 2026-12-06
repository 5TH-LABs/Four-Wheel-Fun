using UnityEngine;
namespace FWF.RoadBack
{
    [RequireComponent(typeof(Light))]
    public sealed class RoadBackRelayBeacon : MonoBehaviour
    {
        Light lamp;
        void Awake(){lamp=GetComponent<Light>();lamp.type=LightType.Point;lamp.range=14;lamp.color=new Color(1,.035f,.012f);}
        void Update(){lamp.intensity=.5f+2.5f*(.5f+.5f*Mathf.Sin(Time.time*2.5f));}
    }
}
