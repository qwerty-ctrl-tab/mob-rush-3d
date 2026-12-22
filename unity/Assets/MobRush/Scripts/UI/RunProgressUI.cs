using UnityEngine;
using UnityEngine.UI;

namespace MobRush
{
    /// <summary>Clamped 0..1 progress bar. Values are only ever set by GameFlow,
    /// including the forced 1.0 on castle destruction (fixes the stuck-at-99% bug).</summary>
    public class RunProgressUI : MonoBehaviour
    {
        [SerializeField] private Image fillImage;
        [SerializeField] private RectTransform marker;
        [SerializeField] private RectTransform trackRect;

        public void SetProgress(float progress)
        {
            float p = Mathf.Clamp01(progress);
            if (fillImage != null) fillImage.fillAmount = p;
            if (marker != null && trackRect != null)
            {
                float w = trackRect.rect.width;
                Vector2 a = marker.anchoredPosition;
                a.x = Mathf.Lerp(-w * 0.5f, w * 0.5f, p);
                marker.anchoredPosition = a;
            }
        }
    }
}
