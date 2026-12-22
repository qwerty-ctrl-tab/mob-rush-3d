using DG.Tweening;
using UnityEngine;

namespace MobRush
{
    /// <summary>
    /// One pooled crowd unit. Intentionally has NO Rigidbody and NO Collider:
    /// all movement/collision for the crowd is done centrally by
    /// <see cref="MobCrowdManager"/> (centroid Z-plane tests), which is what
    /// keeps a 200-unit crowd at 60 FPS on mobile.
    /// </summary>
    public class MobUnit : MonoBehaviour
    {
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            _baseScale = transform.localScale;
        }

        public void OnSpawned()
        {
            gameObject.SetActive(true);
            transform.localScale = _baseScale;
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
    }
}
