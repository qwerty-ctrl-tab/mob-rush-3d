using DG.Tweening;
using TMPro;
using UnityEngine;

namespace MobRush
{
    /// <summary>
    /// A flat ground pad (+5 / -5 / x2 ...). Triggered centrally by
    /// <see cref="MobCrowdManager"/> when the crowd overlaps the pad's Z-band
    /// and the centroid is within (crowdHalfWidth + padHalfWidth*0.85) on X —
    /// so mob wings brushing the edge still count once, and it can never
    /// re-fire. Text is laid flat and upright for the chase camera.
    /// </summary>
    public class GroundPadController : MonoBehaviour
    {
        [Header("Operation")]
        [SerializeField] private GateOperation operation = GateOperation.Add;
        [SerializeField] private int value = 5;

        [Header("Trigger Area")]
        [SerializeField] private float padHalfWidth = 1.6f;
        [SerializeField] private float zHalfDepth = 1.5f;

        [Header("References")]
        [SerializeField] private MobCrowdManager crowd;
        [SerializeField] private FloatingPopupSpawner popupSpawner;
        [SerializeField] private TextMeshPro padText;
        [SerializeField] private Renderer padRenderer;
        [SerializeField] private Color baseColor = new Color(0.13f, 0.78f, 0.37f, 1f);

        private Material _mat;

        public bool IsResolved { get; private set; }

        private void Awake()
        {
            if (padText != null)
            {
                padText.text = GateMath.Format(operation, value);
                // Flat on the track, upright toward the chase camera (never sideways/inverted).
                padText.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            if (padRenderer != null)
            {
                _mat = new Material(padRenderer.material); // unique instance so the flash is local
                padRenderer.material = _mat;
                _mat.color = baseColor;
            }
        }

        private void OnEnable()
        {
            if (crowd != null) crowd.RegisterPad(this);
        }

        private void OnDisable()
        {
            if (crowd != null) crowd.UnregisterPad(this);
        }

        /// <summary>Called every frame by MobCrowdManager. Returns true on the trigger frame.</summary>
        public bool TryTrigger(Vector3 centroid, MobCrowdManager crowdMgr)
        {
            if (IsResolved) return false;

            bool inZBand = Mathf.Abs(centroid.z - transform.position.z) <= zHalfDepth;
            float reach = crowdMgr.EffectiveHalfWidth + padHalfWidth * 0.85f;
            bool inXRange = Mathf.Abs(centroid.x - transform.position.x) <= reach;

            if (inZBand && inXRange)
            {
                Resolve(crowdMgr);
                return true;
            }
            return false;
        }

        private void Resolve(MobCrowdManager crowdMgr)
        {
            IsResolved = true;

            int before = crowdMgr.Count;
            int after = GateMath.Apply(before, operation, value);
            crowdMgr.SetCount(after);

            // Flash bright white, then settle back to the pad colour.
            if (_mat != null)
            {
                float k = 0f;
                DOTween.To(() => k, v =>
                {
                    k = v;
                    _mat.color = Color.Lerp(baseColor, Color.white, k);
                }, 1f, 0.08f).OnComplete(() =>
                    DOTween.To(() => k, v =>
                    {
                        k = v;
                        _mat.color = Color.Lerp(baseColor, Color.white, k);
                    }, 0f, 0.3f));
            }

            if (popupSpawner != null)
            {
                Color col = after > before ? new Color(0.3f, 1f, 0.45f)
                    : after < before ? new Color(1f, 0.4f, 0.4f)
                    : Color.white;
                popupSpawner.Spawn(GateMath.Format(operation, value),
                    transform.position + Vector3.up * 1.2f, col);
            }
        }
    }
}
