using DG.Tweening;
using TMPro;
using UnityEngine;

namespace MobRush
{
    /// <summary>
    /// A paired +/-/x gate. Resolution is driven centrally by
    /// <see cref="MobCrowdManager"/> on centroid Z-plane crossing — this class
    /// only decides the winning side and plays the feedback. Once resolved the
    /// pair is locked forever, so the sibling gate can never fire.
    ///
    /// Inspector hierarchy (per pair):
    ///   GatePair (this script, rotated Y 180 so panes face the incoming crowd)
    ///     FrameLeft  (Transform) -> GlassLeft (Renderer) + LabelLeft (TextMeshPro)
    ///     FrameRight (Transform) -> GlassRight (Renderer) + LabelRight (TextMeshPro)
    /// </summary>
    public class GatePairController : MonoBehaviour
    {
        [System.Serializable]
        public class Panel
        {
            public GateOperation operation = GateOperation.Add;
            public int value = 10;
            public Transform frame;
            public Renderer glassRenderer;
            public TextMeshPro label;
        }

        [Header("References")]
        [SerializeField] private MobCrowdManager crowd;
        [SerializeField] private FloatingPopupSpawner popupSpawner;

        [Header("Panels")]
        [SerializeField] private Panel left = new Panel();
        [SerializeField] private Panel right = new Panel();

        [Header("Feedback")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip goodClip;
        [SerializeField] private AudioClip badClip;
        [SerializeField] private AudioClip multiplierClip;
        [SerializeField] private Color goodColor = new Color(0.13f, 0.78f, 0.37f, 0.45f);
        [SerializeField] private Color badColor = new Color(0.94f, 0.27f, 0.27f, 0.45f);

        public bool IsResolved { get; private set; }

        private void Awake()
        {
            ApplyPanelVisual(left);
            ApplyPanelVisual(right);
        }

        private void OnEnable()
        {
            if (crowd != null) crowd.RegisterGate(this);
        }

        private void OnDisable()
        {
            if (crowd != null) crowd.UnregisterGate(this);
        }

        private static bool IsGoodKind(GateOperation op, int value)
        {
            switch (op)
            {
                case GateOperation.Add: return value > 0;
                case GateOperation.Subtract: return value <= 0;
                case GateOperation.Multiply: return value > 1;
                case GateOperation.Divide: return value <= 1;
                default: return false;
            }
        }

        private void ApplyPanelVisual(Panel p)
        {
            if (p.label != null) p.label.text = GateMath.Format(p.operation, p.value);
            if (p.glassRenderer != null)
                p.glassRenderer.material.color = IsGoodKind(p.operation, p.value) ? goodColor : badColor;
        }

        /// <summary>Called once by MobCrowdManager when the centroid crosses this pair's Z plane.</summary>
        public void Resolve(Vector3 centroid, MobCrowdManager crowdMgr)
        {
            if (IsResolved) return;
            IsResolved = true; // lock first: the sibling gate can NEVER fire after this line

            float dividerX = transform.position.x;
            float dx = centroid.x - dividerX;

            bool leftGood = IsGoodKind(left.operation, left.value);
            bool rightGood = IsGoodKind(right.operation, right.value);

            bool chosenIsLeft;
            if (Mathf.Abs(dx) <= 0.25f && leftGood != rightGood)
            {
                // Player-friendly forgiveness bias: dead-center straddle awards the beneficial gate.
                chosenIsLeft = leftGood;
            }
            else
            {
                chosenIsLeft = dx < 0f;
            }

            Panel chosen = chosenIsLeft ? left : right;
            Panel other = chosenIsLeft ? right : left;

            int before = crowdMgr.Count;
            int after = GateMath.Apply(before, chosen.operation, chosen.value);
            crowdMgr.SetCount(after); // defeat (0) is routed centrally inside SetCount

            PlayFeedback(chosen, other, before, after);
        }

        private void PlayFeedback(Panel chosen, Panel other, int before, int after)
        {
            // Chosen pane shatters away.
            if (chosen.glassRenderer != null)
            {
                Transform glass = chosen.glassRenderer.transform;
                Vector3 s = glass.localScale;
                glass.DOScale(s * 0.05f, 0.18f).SetEase(Ease.InQuad)
                    .OnComplete(() => chosen.glassRenderer.gameObject.SetActive(false));
            }

            // Sibling pane dims so it never re-triggers visually either.
            if (other.glassRenderer != null) FadeAlpha(other.glassRenderer, 0.12f, 0.25f);

            // Frame punch.
            if (chosen.frame != null)
                chosen.frame.DOPunchScale(Vector3.one * 0.08f, 0.18f, 1, 0.5f);

            // Floating popup.
            if (popupSpawner != null)
            {
                Color col = after > before ? new Color(0.3f, 1f, 0.45f)
                    : after < before ? new Color(1f, 0.4f, 0.4f)
                    : Color.white;
                popupSpawner.Spawn(GateMath.Format(chosen.operation, chosen.value),
                    transform.position + Vector3.up * 2.2f, col);
            }

            PlaySfx(chosen, after - before);

            // Camera FOV pulse on multipliers only.
            if (chosen.operation == GateOperation.Multiply || chosen.operation == GateOperation.Divide)
                PunchCameraFov();
        }

        private static void FadeAlpha(Renderer r, float targetAlpha, float duration)
        {
            Material mat = r.material;
            float a = mat.color.a;
            DOTween.To(() => a, v =>
            {
                a = v;
                Color c = mat.color;
                c.a = v;
                mat.color = c;
            }, targetAlpha, duration);
        }

        private void PlaySfx(Panel chosen, int diff)
        {
            if (sfxSource == null) return;
            AudioClip clip = (chosen.operation == GateOperation.Multiply || chosen.operation == GateOperation.Divide)
                ? multiplierClip
                : diff >= 0 ? goodClip : badClip;
            if (clip == null) return;
            sfxSource.pitch = Random.Range(0.92f, 1.12f); // pitch-varied per hit
            sfxSource.PlayOneShot(clip);
        }

        private static void PunchCameraFov()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            float baseFov = cam.fieldOfView;
            cam.DOComplete();
            DOTween.Sequence()
                .Append(cam.DOFieldOfView(baseFov + 3f, 0.09f))
                .Append(cam.DOFieldOfView(baseFov, 0.12f));
        }
    }
}
