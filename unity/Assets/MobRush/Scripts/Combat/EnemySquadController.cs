using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace MobRush
{
    /// <summary>
    /// An enemy squad that clashes with the player crowd (Phase 3.2).
    /// Triggered by crowd FRONT overlap (not the centroid root). During the
    /// clash the crowd slows, matching units are popped in pairs with
    /// blue/red puffs and rising-pitch pops, and the fight resolves in
    /// &lt; 1.5s regardless of squad size. Steering wide around the squad
    /// dodges the fight entirely.
    ///
    /// Assumes this transform is unrotated (squad front = local -Z edge).
    /// Enemy prefab: a MobUnit variant whose materials are the red team palette.
    /// </summary>
    public class EnemySquadController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private MobCrowdManager crowd;
        [SerializeField] private MobUnit enemyPrefab;

        [Header("Squad")]
        [SerializeField] private int enemyCount = 15;
        [SerializeField] private float unitSpacing = 0.55f;
        [SerializeField] private int columns = 5;

        [Header("Clash tuning")]
        [SerializeField] private float triggerDepth = 1.5f;
        [SerializeField] private float tickInterval = 0.12f;
        [SerializeField] private float targetClashDuration = 1.5f;
        [SerializeField] private float pullSpeed = 6f;
        [SerializeField] private float crowdSpeedScaleDuringClash = 0.25f;

        [Header("Feedback")]
        [SerializeField] private ParticleSystem bluePuff;
        [SerializeField] private ParticleSystem redPuff;
        [SerializeField] private AudioSource sfxSource;
        [SerializeField] private AudioClip popClip;

        private ObjectPool<MobUnit> _pool;
        private readonly List<MobUnit> _enemies = new List<MobUnit>();

        private bool _clashing;
        private bool _resolved;
        private float _clashElapsed;
        private float _tickTimer;

        public int EnemyCount => _enemies.Count;
        public bool IsResolved => _resolved;

        private void Awake()
        {
            _pool = new ObjectPool<MobUnit>(CreateEnemy, OnGetEnemy, OnReleaseEnemy, OnDestroyEnemy,
                false, 64, 128);
            SetCount(enemyCount);
        }

        private void OnDestroy()
        {
            _pool?.Dispose();
        }

        private MobUnit CreateEnemy()
        {
            return Instantiate(enemyPrefab, transform);
        }

        private void OnGetEnemy(MobUnit u) => u.OnSpawned();
        private void OnReleaseEnemy(MobUnit u) => u.OnDespawned();
        private void OnDestroyEnemy(MobUnit u) => Destroy(u.gameObject);

        /// <summary>Level setup hook (Phase 4): activates/releases units to reach n.</summary>
        public void SetCount(int n)
        {
            n = Mathf.Clamp(n, 0, 128);
            while (_enemies.Count < n)
            {
                MobUnit u = _pool.Get();
                _enemies.Add(u);
                ArrangeEnemy(_enemies.Count - 1, u);
                u.PlaySpawnPunch();
            }
            while (_enemies.Count > n)
            {
                MobUnit u = _enemies[_enemies.Count - 1];
                _enemies.RemoveAt(_enemies.Count - 1);
                _pool.Release(u);
            }
        }

        private void ArrangeEnemy(int index, MobUnit u)
        {
            int col = index % columns;
            int row = index / columns;
            u.transform.localPosition = new Vector3(
                (col - (columns - 1) / 2f) * unitSpacing, 0f, row * unitSpacing);
            u.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // face the incoming crowd
        }

        private void Update()
        {
            if (_resolved || crowd == null) return;

            if (!_clashing)
            {
                // Idle sway while waiting.
                for (int i = 0; i < _enemies.Count; i++)
                {
                    MobUnit e = _enemies[i];
                    float sway = Mathf.Sin(Time.time * 2f + i * 1.3f) * 6f;
                    e.transform.localRotation = Quaternion.Euler(0f, 180f + sway, 0f);
                }

                float arenaHalf = (columns * unitSpacing) * 0.5f + 1f;
                float xOverlap = Mathf.Abs(crowd.Centroid.x - transform.position.x)
                    < crowd.EffectiveHalfWidth + arenaHalf;
                float frontZSeen = transform.position.z - triggerDepth;

                if (crowd.Running && xOverlap && crowd.FrontZ >= frontZSeen)
                {
                    BeginClash();
                }
                else if (crowd.Centroid.z > transform.position.z + 3f)
                {
                    _resolved = true; // steered around the squad: no fight
                }
                return;
            }

            _clashElapsed += Time.deltaTime;
            PullEnemiesTowardFront();

            _tickTimer += Time.deltaTime;
            if (_tickTimer >= tickInterval)
            {
                _tickTimer = 0f;
                ClashTick();
            }
        }

        private void BeginClash()
        {
            _clashing = true;
            _clashElapsed = 0f;
            _tickTimer = 0f;
            crowd.SetSpeedScale(crowdSpeedScaleDuringClash);
        }

        private void PullEnemiesTowardFront()
        {
            // Squad root is unrotated: local z of the crowd front line.
            float frontLocalZ = crowd.FrontZ - transform.position.z;
            for (int i = 0; i < _enemies.Count; i++)
            {
                Transform t = _enemies[i].transform;
                Vector3 p = t.localPosition;
                float targetZ = Mathf.Max(p.z - pullSpeed * Time.deltaTime, frontLocalZ + 0.35f);
                p.z = targetZ;
                p.x += Mathf.Sin(Time.time * 11f + i * 2.1f) * 0.25f * Time.deltaTime;
                t.localPosition = p;
            }
        }

        private void ClashTick()
        {
            if (crowd.Count <= 0 || _enemies.Count <= 0) return;

            // Pairs per tick sized so the whole clash lands near the time budget (< 1.5s).
            float ticksTotal = Mathf.Max(1f, targetClashDuration / tickInterval);
            int pairs = Mathf.Max(1, Mathf.CeilToInt(Mathf.Min(crowd.Count, _enemies.Count) / ticksTotal));

            for (int i = 0; i < pairs; i++)
            {
                MobUnit pu = crowd.TakeFrontUnit();
                MobUnit eu = TakeFrontEnemy();
                if (pu == null || eu == null)
                {
                    if (pu != null) crowd.ReturnUnitToPool(pu);
                    if (eu != null) ReleaseEnemy(eu);
                    break;
                }

                Vector3 mid = (pu.transform.position + eu.transform.position) * 0.5f;
                PlayPuffs(mid);
                PlayPop();

                crowd.ReturnUnitToPool(pu);
                ReleaseEnemy(eu);
            }

            if (_enemies.Count <= 0)
            {
                EndClash();
            }
            else if (crowd.Count <= 0)
            {
                EndClash();
                if (crowd.Flow != null) crowd.Flow.NotifyDefeat();
            }
        }

        private MobUnit TakeFrontEnemy()
        {
            if (_enemies.Count == 0) return null;
            int best = 0;
            float bestZ = float.MaxValue;
            for (int i = 0; i < _enemies.Count; i++)
            {
                float z = _enemies[i].transform.position.z;
                if (z < bestZ) { bestZ = z; best = i; }
            }
            MobUnit u = _enemies[best];
            _enemies.RemoveAt(best);
            return u;
        }

        private void ReleaseEnemy(MobUnit u)
        {
            if (u != null) _pool.Release(u);
        }

        private void EndClash()
        {
            _clashing = false;
            _resolved = true;
            crowd.SetSpeedScale(1f);
        }

        private void PlayPuffs(Vector3 at)
        {
            if (bluePuff != null) { bluePuff.transform.position = at; bluePuff.Play(); }
            if (redPuff != null)
            {
                redPuff.transform.position = at + new Vector3(0.25f, 0.15f, 0f);
                redPuff.Play();
            }
        }

        private void PlayPop()
        {
            if (sfxSource == null || popClip == null) return;
            float f = Mathf.Clamp01(_clashElapsed / Mathf.Max(0.1f, targetClashDuration));
            sfxSource.pitch = Mathf.Lerp(0.9f, 1.45f, f); // rising pitch through the clash
            sfxSource.PlayOneShot(popClip);
        }
    }
}
