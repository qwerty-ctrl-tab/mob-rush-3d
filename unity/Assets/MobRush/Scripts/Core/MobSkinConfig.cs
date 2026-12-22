using UnityEngine;

namespace MobRush
{
    /// <summary>
    /// Unified team palette for the whole player crowd (Phase 2.1): one skin =
    /// one readable silhouette. Create via Assets → Create → Mob Rush → Mob Skin Config.
    /// Either assign ready materials (recommended — tick **Enable GPU Instancing**
    /// on them in the Inspector) or leave them empty and the manager builds
    /// shared instanced URP/Lit materials from the colours below.
    /// Material contract: meshes use material slots named *TeamColor* for the
    /// body and *Accent* for visor/belt/crest (the Blender kit does this).
    /// </summary>
    [CreateAssetMenu(menuName = "Mob Rush/Mob Skin Config", fileName = "MobSkinConfig", order = 0)]
    public class MobSkinConfig : ScriptableObject
    {
        public string skinName = "Royal Blue";
        public Color teamColor = new Color(0.145f, 0.388f, 0.922f);   // #2563EB
        public Color accentColor = new Color(0.137f, 0.161f, 0.227f); // #232936

        [Header("Optional material overrides (leave null to auto-build from colours)")]
        public Material teamMaterial;
        public Material accentMaterial;
    }
}
