using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace MobRush
{
    /// <summary>ObjectPool-backed spawner for world-space floating TMP popups.</summary>
    public class FloatingPopupSpawner : MonoBehaviour
    {
        [SerializeField] private FloatingPopup prefab;
        [SerializeField] private int prewarmAmount = 12;
        [SerializeField] private int maxPoolSize = 32;

        private ObjectPool<FloatingPopup> _pool;

        private void Awake()
        {
            _pool = new ObjectPool<FloatingPopup>(CreatePopup, OnGetPopup, OnReleasePopup, OnDestroyPopup,
                false, prewarmAmount, maxPoolSize);

            var tmp = new List<FloatingPopup>(prewarmAmount);
            for (int i = 0; i < prewarmAmount; i++) tmp.Add(_pool.Get());
            foreach (FloatingPopup p in tmp) _pool.Release(p);
        }

        private FloatingPopup CreatePopup()
        {
            FloatingPopup p = Instantiate(prefab, transform);
            p.Init(ReturnToPool);
            return p;
        }

        private void OnGetPopup(FloatingPopup p) => p.gameObject.SetActive(true);

        private void OnReleasePopup(FloatingPopup p)
        {
            p.Kill();
            p.gameObject.SetActive(false);
        }

        private void OnDestroyPopup(FloatingPopup p) => Destroy(p.gameObject);

        private void ReturnToPool(FloatingPopup p)
        {
            if (p != null && p.gameObject.activeInHierarchy) _pool.Release(p);
        }

        public void Spawn(string text, Vector3 worldPos, Color color)
        {
            if (_pool == null || prefab == null) return;
            _pool.Get().Play(text, worldPos, color);
        }
    }
}
