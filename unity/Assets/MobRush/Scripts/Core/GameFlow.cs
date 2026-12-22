using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;

namespace MobRush
{
    /// <summary>
    /// Instant-start run flow (Phase 1.3): NO countdown anywhere.
    /// The level loads into <see cref="GameState.WaitingForInput"/> with the
    /// camera already framed on the mob and a sliding "SLIDE TO PLAY" hint;
    /// the very first pointer-down switches to Running.
    /// Also owns run progress (clamped, forced to 1.0 on victory) and defeat.
    /// </summary>
    public class GameFlow : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MobCrowdManager crowd;
        [SerializeField] private RunProgressUI progressUI;
        [SerializeField] private RectTransform slideHint;

        [Header("Progress")]
        [SerializeField] private float levelStartZ = 0f;
        [SerializeField] private float castleThresholdZ = 300f;

        public GameState State { get; private set; } = GameState.WaitingForInput;
        public float Progress { get; private set; }

        private bool _finaleActive;
        /// <summary>True during the castle finale: crowd-count hitting 0 is then
        /// judged by CastleFinaleController (win if the gate falls), not auto-defeat.</summary>
        public bool FinaleActive => _finaleActive;

        public UnityEvent RunStarted = new UnityEvent();
        public UnityEvent Victory = new UnityEvent();
        public UnityEvent Defeat = new UnityEvent();

        private Tween _hintTween;

        private void OnEnable()
        {
            if (crowd != null) crowd.CountChanged += OnCrowdCountChanged;
        }

        private void OnDisable()
        {
            if (crowd != null) crowd.CountChanged -= OnCrowdCountChanged;
        }

        private void Start()
        {
            State = GameState.WaitingForInput;
            UpdateProgress();
            AnimateHint();
        }

        private void Update()
        {
            if (State == GameState.WaitingForInput && PointerPressed())
                StartRunning();

            if (State == GameState.WaitingForInput || State == GameState.Running)
                UpdateProgress();
        }

        private static bool PointerPressed()
        {
            if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began) return true;
            if (Input.GetMouseButtonDown(0)) return true;
            return false;
        }

        private void StartRunning()
        {
            State = GameState.Running;
            if (crowd != null) crowd.SetRunning(true);

            if (slideHint != null)
            {
                _hintTween?.Kill();
                slideHint.DOScale(Vector3.zero, 0.18f)
                    .OnComplete(() => slideHint.gameObject.SetActive(false));
            }

            RunStarted?.Invoke();
        }

        private void AnimateHint()
        {
            if (slideHint == null) return;
            Vector2 start = slideHint.anchoredPosition;
            _hintTween = slideHint.DOAnchorPosX(start.x + 36f, 0.7f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo);
        }

        private void UpdateProgress()
        {
            if (crowd == null || progressUI == null) return;
            float denom = Mathf.Max(0.001f, castleThresholdZ - levelStartZ);
            Progress = Mathf.Clamp01((crowd.Centroid.z - levelStartZ) / denom);
            progressUI.SetProgress(Progress);
        }

        /// <summary>Armed by CastleFinaleController when the smash begins.</summary>
        public void BeginFinale()
        {
            _finaleActive = true;
        }

        /// <summary>Called by the Phase 3 castle controller. Forces progress to exactly 100%.</summary>
        public void NotifyCastleDestroyed()
        {
            if (State == GameState.Finished || State == GameState.Defeated) return;
            State = GameState.Finished;
            Progress = 1f;
            if (progressUI != null) progressUI.SetProgress(1f);
            if (crowd != null) crowd.SetRunning(false);
            Victory?.Invoke();
        }

        public void NotifyDefeat()
        {
            if (State == GameState.Finished || State == GameState.Defeated) return;
            State = GameState.Defeated;
            if (crowd != null) crowd.SetRunning(false);
            Defeat?.Invoke();
        }

        private void OnCrowdCountChanged(int count)
        {
            if (count <= 0 && State == GameState.Running && !_finaleActive) NotifyDefeat();
        }

        [ContextMenu("Debug: Force Victory (test 100% progress)")]
        public void DebugForceVictory()
        {
            NotifyCastleDestroyed();
        }
    }
}
