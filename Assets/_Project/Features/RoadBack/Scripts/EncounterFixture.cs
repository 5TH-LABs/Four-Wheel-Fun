using UnityEngine;

namespace FWF.RoadBack
{
    internal static class EncounterFixture
    {
        internal static GameObject Part(Transform parent, string name, PrimitiveType shape,
            Vector3 position, Vector3 scale, Material material, bool interactive = false)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            part.transform.SetParent(parent, true);
            part.transform.position = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            var collider = part.GetComponent<Collider>();
            collider.enabled = interactive;
            collider.isTrigger = interactive;
            return part;
        }
    }
}
