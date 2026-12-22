using System;
using DG.Tweening;
using TMPro;
using UnityEngine;

namespace MobRush
{
    /// <summary>World-space TMP popup (+20 / x2 / -15). Pooled via <see cref="FloatingPopupSpawner"/>.</summary>
    public class FloatingPopup : MonoBehaviour
    {
        [SerializeField] private TextMeshPro label;

        private Tween _tween;
        private Action<FloatingPopup> _onDone;

        public void Init(Action<FloatingPopup> onDone)
        {
            _onDone = onDone;
        }

        public void Play(string text, Vector3 worldPos, Color color)
        {
            transform.position = worldPos;
            gameObject.SetActive(true);
            label.text = text;
            Color c = color;
            c.a = 1f;
            label.color = c;

            _tween?.Kill();
            float a = 1f;
            _tween = DOTween.Sequence();
            _tween.Join(transform.DOMove(worldPos + Vector3.up * 1.4f, 0.85f).SetEase(Ease.OutQuad));
            _tween.Join(DOTween.To(() => a, v =>
            {
                a = v;
                Color cc = color;
                cc.a = v;
                label.color = cc;
            }, 0f, 0.85f));
            _tween.OnComplete(() => _onDone?.Invoke(this));
            _tween.Play();
        }

        public void Kill()
        {
            _tween?.Kill();
            _tween = null;
        }

        private void OnDisable()
        {
            Kill();
        }
    }
}
