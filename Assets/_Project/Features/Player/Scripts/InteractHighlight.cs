using System.Collections.Generic;
using UnityEngine;

namespace FWF.Player
{
    /// <summary>
    /// Brightens whatever the player can use right now (GDD 6: highlight + prompt). It only sets
    /// per-renderer overrides, so shared materials are never changed.
    /// </summary>
    public class InteractHighlight
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color Glow = new Color(1f, 0.85f, 0.4f);
        const float Strength = 0.5f;

        readonly List<Renderer> lit = new List<Renderer>();
        readonly List<Material> materials = new List<Material>();
        MaterialPropertyBlock block; // Unity forbids creating this while the owner is being constructed
        Component current;

        /// <summary>Moves the highlight to this object; null removes it.</summary>
        public void Show(Component target)
        {
            if (ReferenceEquals(target, current)) return;
            Clear();
            current = target;
            if (target == null) return;

            if (block == null) block = new MaterialPropertyBlock();
            target.GetComponentsInChildren(lit);
            foreach (var renderer in lit)
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
                renderer.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++)
                {
                    if (materials[i] == null || !materials[i].HasProperty(BaseColor)) continue;
                    block.Clear();
                    block.SetColor(BaseColor, Color.Lerp(materials[i].GetColor(BaseColor), Glow, Strength));
                    renderer.SetPropertyBlock(block, i);
                }
            }
        }

        void Clear()
        {
            foreach (var renderer in lit)
            {
                if (renderer == null) continue; // destroyed with its object
                renderer.GetSharedMaterials(materials);
                for (int i = 0; i < materials.Count; i++) renderer.SetPropertyBlock(null, i);
            }
            lit.Clear();
        }
    }
}
