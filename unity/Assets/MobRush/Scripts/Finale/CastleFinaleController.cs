using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace MobRush
{
    /// <summary>
    /// The 2.5-second castle smash (Phase 3.1). Replaces the old one-unit-every-
    /// 0.5s bonk-a-thon: a hard time budget (default 2.2s) drives the launch
    /// rate, so arriving with 20 or 250 units both finish in ~2–3 seconds.
    /// HP &gt; 60 switches to synchronized bursts of 5.
    ///
    /// Wiring: assign Crowd, Flow, a GatePoint (empty at the door centre),
    /// the intact door Renderer, impact + gold ParticleSystems, 10–15 debris
    /// chunks parked inactive AT the gate, and set Trigger Z ≈ gate world Z − 7
    /// (the crowd centre stops there; front units leap the rest). GameFlow's
    /// Castle Threshold Z should be the same trigger value.
    /// </summary>
    public class CastleFinaleController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MobCrowdManager crowd;
        [SerializeField] private GameFlow flow;
        [SerializeField] private Transform gatePoint;
        [SerializeField] private Renderer gateRenderer;
        [SerializeField] private ParticleSystem impactBurst;
        [SerializeField] private ParticleSystem goldBurst;
        [SerializeField] private Transform cameraRig;
        [SerializeField] private Vector3 finaleCameraOffset = new Vector3(0f, -1.2f, -1.5f);

        [Header("Castle")]
        [SerializeField] private int castleHP = 27;
        [SerializeField] private float triggerZ = 290f;
        [SerializeField] private float timeBudget = 2.2f;
        [SerializeField] private float arcHeight = 2.2f;

        [Header("Debris (10–15 chunks parked inactive at the gate)")]
        [SerializeField] private List<Transform> debrisChunks = new List<Transform>();

        [Header("SFX")]
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip impactClip;
        [SerializeField] private AudioClip smashClip;
        [SerializeField] private AudioClip chimeClip;

        private int _hp;
        private int _maxHp;
        private int _needed;
        private int _launched;
        private int _inFlight;
        private float _rate;
        private float _launchAcc;
        private bool _burstMode;
        private bool _started;
        private bool _finished;

        private Material _gateMat;
        private Color _gateOrigColor;

        private readonly List<Vector3> _debrisVel = new List<Vector3>();
        private float _debrisTimer;

        public int HP => _hp;

        private void Awake()
        {
            _hp = castleHP;
            _maxHp = castleHP;
            if (gateRenderer != null)
            {
                _gateMat = gateRenderer.material; // unique instance for the white flash
                _gateOrigColor = _gateMat.color;
            }
            foreach (Transform chunk in debrisChunks)
                if (chunk != null) chunk.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_finished)
            {
                UpdateDebris();
                return;
            }

            if (!_started)
            {
                if (crowd != null && crowd.Centroid.z >= triggerZ) BeginFinale();
                return;
            }

            if (_hp > 0)
            {
                _launchAcc += _rate * Time.deltaTime;
                int n = PendingLaunches();
                for (int i = 0; i < n; i++)
                {
                    if (_launched >= _needed) break;
                    LaunchOne();
                    if (_finished) break;
                }
            }
        }

        private int PendingLaunches()
        {
            if (_burstMode)
            {
                if (_launchAcc >= 5f) { _launchAcc -= 5f; return 5; }
                return 0;
            }
            int n = Mathf.FloorToInt(_launchAcc);
            _launchAcc -= n;
            return n;
        }

        private void BeginFinale()
        {
            _started = true;
            _needed = _hp;
            _burstMode = _hp > 60;
            _rate = Mathf.Clamp(_hp / Mathf.Max(0.1f, timeBudget), 10f, 45f);

            if (flow != null) flow.BeginFinale();
            if (crowd != null) crowd.SetRunning(false);

            if (cameraRig != null)
            {
                Vector3 target = cameraRig.position + finaleCameraOffset;
                cameraRig.DOMove(target, 0.6f).SetEase(Ease.OutQuad);
            }
        }

        private void LaunchOne()
        {
            MobUnit u = crowd != null ? crowd.TakeFrontUnit() : null;
            if (u == null)
            {
                if (_inFlight == 0 && _hp > 0 && !_finished)
                {
                    _finished = true;
                    if (flow != null) flow.NotifyDefeat();
                }
                return;
            }

            _launched++;
            _inFlight++;

            Vector3 from = u.transform.position;
            Vector3 to = gatePoint != null ? gatePoint.position : transform.position;
            float dist = Vector3.Distance(from, to);
            float dur = Mathf.Clamp(dist / 22f, 0.22f, 0.6f);
            Quaternion fromRot = u.transform.rotation;
            Quaternion toRot = Quaternion.LookRotation(to - from, Vector3.up);

            float t = 0f;
            DOTween.To(() => t, v =>
            {
                t = v;
                Vector3 p = Vector3.Lerp(from, to, v);
                p.y += Mathf.Sin(v * Mathf.PI) * arcHeight;
                u.transform.position = p;
                u.transform.rotation = Quaternion.Slerp(fromRot, toRot, v);
            }, 1f, dur)
            .SetEase(Ease.InQuad)
            .OnComplete(() => OnUnitImpact(u, to));
        }

        private void OnUnitImpact(MobUnit unit, Vector3 at)
        {
            _inFlight--;
            if (crowd != null) crowd.ReturnUnitToPool(unit);
            if (_finished) return;

            _hp--;
            ImpactJuice(at);

            if (_hp <= 0)
            {
                Climax();
            }
            else if (crowd != null && crowd.Count == 0 && _inFlight == 0)
            {
                _finished = true;
                if (flow != null) flow.NotifyDefeat();
            }
        }

        private void ImpactJuice(Vector3 at)
        {
            // White flash (fast in, short settle back).
            if (_gateMat != null)
            {
                _gateMat.color = Color.white;
                float k = 1f;
                DOTween.To(() => k, v =>
                {
                    k = v;
                    _gateMat.color = Color.Lerp(_gateOrigColor, Color.white, k);
                }, 0f, 0.22f);
            }

            // Door punch + sparks + tiny shake.
            if (gateRenderer != null)
                gateRenderer.transform.DOPunchScale(new Vector3(0.08f, -0.06f, 0.08f), 0.18f, 1, 0.5f);

            if (impactBurst != null)
            {
                impactBurst.transform.position = at;
                impactBurst.Play();
            }

            if (Camera.main != null)
                Camera.main.transform.DOShakePosition(0.18f, 0.08f);

            // Pitch climbs 0.9 -> 1.5 as the gate nears destruction.
            if (sfxSource != null && impactClip != null)
            {
                float f = _maxHp > 0 ? 1f - Mathf.Clamp01((float)_hp / _maxHp) : 1f;
                sfxSource.pitch = Mathf.Lerp(0.9f, 1.5f, f);
                sfxSource.PlayOneShot(impactClip);
            }
        }

        private void Climax()
        {
            _finished = true;

            if (gateRenderer != null) gateRenderer.gameObject.SetActive(false);
            LaunchDebris();

            if (goldBurst != null) goldBurst.Play();
            if (crowd != null) crowd.CheerFor(1.4f);

            if (sfxSource != null)
            {
                sfxSource.pitch = 0.85f;
                if (smashClip != null) sfxSource.PlayOneShot(smashClip);
                if (chimeClip != null) sfxSource.PlayDelayed(0.18f, chimeClip);
            }

            // 0.8s of celebration, then the victory screen (GameFlow forces 100%).
            DOTween.Sequence()
                .AppendInterval(0.8f)
                .OnComplete(() => { if (flow != null) flow.NotifyCastleDestroyed(); });
        }

        private void LaunchDebris()
        {
            _debrisVel.Clear();
            _debrisTimer = 2f;
            foreach (Transform chunk in debrisChunks)
            {
                if (chunk == null) continue;
                chunk.gameObject.SetActive(true);
                _debrisVel.Add(new Vector3(
                    Random.Range(-3.5f, 3.5f),
                    Random.Range(2.5f, 6f),
                    Random.Range(-5f, -1.5f))); // outward, toward the player side (-Z)
            }
        }

        private void UpdateDebris()
        {
            if (_debrisTimer <= 0f) return;
            _debrisTimer -= Time.deltaTime;
            for (int i = 0; i < debrisChunks.Count; i++)
            {
                Transform chunk = debrisChunks[i];
                if (chunk == null || i >= _debrisVel.Count) continue;
                Vector3 v = _debrisVel[i];
                v.y -= 12f * Time.deltaTime;
                _debrisVel[i] = v;
                chunk.position += v * Time.deltaTime;
                chunk.Rotate(Vector3.right, (i + 1) * 140f * Time.deltaTime);
                if (chunk.position.y < 0.15f) chunk.position = new Vector3(chunk.position.x, 0.15f, chunk.position.z);
            }
            if (_debrisTimer <= 0f)
            {
                foreach (Transform chunk in debrisChunks)
                    if (chunk != null) chunk.gameObject.SetActive(false);
            }
        }
    }
}
