using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace MobRush
{
    /// <summary>
    /// One pooled crowd unit. Intentionally has NO Rigidbody and NO Collider:
    /// all movement/collision for the crowd is done centrally by
    /// <see cref="MobCrowdManager"/> (centroid Z-plane tests), which is what
    /// keeps a 200-unit crowd at 60 FPS on mobile.
    ///
    /// Phase 2 additions: per-unit noise offset + jostle phase (living crowd),
    /// and skin application by material-slot name (TeamColor / Accent), so every
    /// unit shares ONE palette from <see cref="MobSkinConfig"/> — no per-unit
    /// colour randomisation anywhere.
    /// </summary>
    public class MobUnit : MonoBehaviour
    {
        private struct MatSlot
        {
            public Renderer renderer;
            public int index;
            public string originalName;
        }

        private Vector3 _baseScale = Vector3.one;
        private List<MatSlot> _slots;

        /// <summary>Static per-unit offset inside the slot (jostle variety), set on spawn.</summary>
        public Vector3 NoiseOffset { get; private set; }

        /// <summary>Phase for the time-based jostle wobble, set on spawn.</summary>
        public float JostlePhase { get; private set; }

        private void Awake()
        {
            _baseScale = transform.localScale;
        }

        public void OnSpawned()
        {
            gameObject.SetActive(true);
            transform.localScale = _baseScale;
            NoiseOffset = new Vector3(Random.Range(-0.08f, 0.08f), 0f, Random.Range(-0.08f, 0.08f));
            JostlePhase = Random.Range(0f, Mathf.PI * 2f);
        }

        public void OnDespawned()
        {
            transform.DOKill();
            transform.localScale = _baseScale;
            gameObject.SetActive(false);
        }

        /// <summary>Explosive spawn punch: 0.2 -&gt; 1.15 -&gt; 1.0 over ~0.18s (called on any count increase).</summary>
        public void PlaySpawnPunch()
        {
            transform.DOKill();
            transform.localScale = _baseScale * 0.2f;
            transform.DOScale(_baseScale * 1.15f, 0.12f)
                .OnComplete(() => transform.DOScale(_baseScale, 0.06f));
        }

        /// <summary>
        /// Applies the unified team skin: slots whose original material name
        /// contains "Accent" get the accent material, everything else gets the
        /// team material. Materials are shared across the whole pool (required
        /// for GPU instancing to batch).
        /// </summary>
        public void ApplySkin(Material teamMat, Material accentMat)
        {
            if (_slots == null) CaptureSlots();
            foreach (MatSlot slot in _slots)
            {
                bool isAccent = slot.originalName != null && slot.originalName.Contains("Accent");
                Material mats = isAccent ? accentMat : teamMat;
                if (mats == null) continue;
                Material[] shared = slot.renderer.sharedMaterials;
                if (slot.index < 0 || slot.index >= shared.Length) continue;
                shared[slot.index] = mats;
                slot.renderer.sharedMaterials = shared;
            }
        }

        private void CaptureSlots()
        {
            _slots = new List<MatSlot>();
            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    _slots.Add(new MatSlot
                    {
                        renderer = r,
                        index = i,
                        originalName = mats[i] != null ? mats[i].name : string.Empty
                    });
                }
            }
        }
    }
}
