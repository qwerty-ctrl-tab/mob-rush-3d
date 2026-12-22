using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace MobRush
{
    /// <summary>
    /// Owns the player crowd: pooling, formation follow, forward/lane movement,
    /// and ALL gate/pad triggering.
    ///
    /// Gates and pads NEVER test per-unit collisions. Every frame the manager
    /// checks whether the crowd centroid crossed the gate's Z plane
    /// (prevZ &lt; gateZ &lt;= newZ) and resolves the pair centrally — that is what
    /// makes it impossible for mob "wings" to clip the sibling gate.
    ///
    /// Phase 1 slot layout is a simple grid; Phase 2 replaces SlotLocal() with
    /// the golden-angle spiral + dynamic width cap without touching callers.
    /// </summary>
    public class MobCrowdManager : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform crowdRoot;
        [SerializeField] private MobUnit unitPrefab;
        [SerializeField] private GameFlow flow;

        [Header("Team Skin (Phase 2)")]
        [SerializeField] private MobSkinConfig activeSkin;

        [Header("Crowd")]
        [SerializeField] private int initialCount = 10;
        [SerializeField] private float forwardSpeed = 12f;
        [SerializeField] private float unitSpacing = 0.38f;
        [SerializeField] private float maxCrowdHalfWidth = 1.8f;
        [SerializeField] private float followDamping = 10f;

        [Header("Road / Lane")]
        [SerializeField] private float roadHalfWidth = 3.5f;
        [SerializeField] private float lateralSensitivity = 0.035f;

        private ObjectPool<MobUnit> _pool;
        private readonly List<MobUnit> _active = new List<MobUnit>();
        private readonly List<GatePairController> _gates = new List<GatePairController>();
        private readonly List<GroundPadController> _pads = new List<GroundPadController>();

        private float _targetX;
        private float _effectiveHalfWidth;
        private float _prevRootX;
        private float _latVelSmooth;
        private float _speedScale = 1f;
        private float _frontLocalZ;
        private float _cheerUntil;
        private Vector2 _lastPointerPos;
        private bool _pointerTracked;
        private Material _teamMat;
        private Material _accentMat;

        public event Action<int> CountChanged;

        public int Count => _active.Count;
        public Vector3 Centroid => crowdRoot.position;
        /// <summary>World Z of the foremost active unit (castle/enemy triggers use this, not the root).</summary>
        public float FrontZ => crowdRoot.position.z + _frontLocalZ;
        public float EffectiveHalfWidth => _effectiveHalfWidth;
        public GameFlow Flow => flow;
        public bool Running { get; private set; }

        private void Awake()
        {
            _pool = new ObjectPool<MobUnit>(CreateUnit, OnGetUnit, OnReleaseUnit, OnDestroyUnit,
                false, 250, 400);

            // Pre-warm: instantiate the full pool up front so the first gate
            // multiplier never hitch-spikes on Instantiate.
            var tmp = new List<MobUnit>(250);
            for (int i = 0; i < 250; i++) tmp.Add(_pool.Get());
            foreach (MobUnit u in tmp) _pool.Release(u);

            _targetX = crowdRoot.position.x;
            _prevRootX = crowdRoot.position.x;
            BuildSkinMaterials();
            SetCount(initialCount);
        }

        private void OnDestroy()
        {
            _pool?.Dispose();
        }

        // ------------------------------------------------------------------ pool

        private MobUnit CreateUnit()
        {
            return Instantiate(unitPrefab, crowdRoot.parent);
        }

        private void OnGetUnit(MobUnit u)
        {
            u.OnSpawned();
            if (_teamMat != null && _accentMat != null) u.ApplySkin(_teamMat, _accentMat);
        }
        private void OnReleaseUnit(MobUnit u) => u.OnDespawned();
        private void OnDestroyUnit(MobUnit u) => Destroy(u.gameObject);

        public void RegisterGate(GatePairController gate)
        {
            if (!_gates.Contains(gate)) _gates.Add(gate);
        }

        public void UnregisterGate(GatePairController gate) => _gates.Remove(gate);

        public void RegisterPad(GroundPadController pad)
        {
            if (!_pads.Contains(pad)) _pads.Add(pad);
        }

        public void UnregisterPad(GroundPadController pad) => _pads.Remove(pad);

        public void SetRunning(bool running) => Running = running;

        // ------------------------------------------------------------------ skin (Phase 2)

        private void BuildSkinMaterials()
        {
            if (activeSkin == null) return;
            _teamMat = activeSkin.teamMaterial != null ? activeSkin.teamMaterial : MakeInstancedMat(activeSkin.teamColor);
            _accentMat = activeSkin.accentMaterial != null ? activeSkin.accentMaterial : MakeInstancedMat(activeSkin.accentColor);
        }

        private static Material MakeInstancedMat(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material mat = new Material(shader) { color = color };
            mat.enableInstancing = true; // one shared material -> GPU instancing batches the crowd
            return mat;
        }

        /// <summary>Swaps the whole crowd to a new unified skin (shop / selection).</summary>
        public void SetSkin(MobSkinConfig config)
        {
            activeSkin = config;
            BuildSkinMaterials();
            if (_teamMat == null || _accentMat == null) return;
            foreach (MobUnit u in _active) u.ApplySkin(_teamMat, _accentMat);
        }

        // ------------------------------------------------------------------ count

        /// <summary>Central count setter: pools units in/out, punch-scales new
        /// spawns, fires CountChanged, and routes defeat (count 0 while running).</summary>
        public void SetCount(int newCount)
        {
            newCount = Mathf.Clamp(newCount, 0, 400);

            while (_active.Count < newCount)
            {
                MobUnit u = _pool.Get();
                _active.Add(u);
                SnapToSlot(_active.Count - 1, u);
                u.PlaySpawnPunch();
            }
            while (_active.Count > newCount)
            {
                MobUnit u = _active[_active.Count - 1];
                _active.RemoveAt(_active.Count - 1);
                _pool.Release(u);
            }

            RecalcEffectiveHalfWidth();
            CountChanged?.Invoke(_active.Count);

            if (_active.Count == 0 && flow != null && flow.State == GameState.Running && !flow.FinaleActive)
                flow.NotifyDefeat();
        }

        public void AddCount(int delta) => SetCount(_active.Count + delta);

        [ContextMenu("Debug: Set 150 units")]
        public void DebugSet150() => SetCount(150);

        [ContextMenu("Debug: Set 5 units")]
        public void DebugSet5() => SetCount(5);

        /// <summary>Phase 3: temporary forward-speed multiplier (enemy clashes slow the crowd).</summary>
        public void SetSpeedScale(float scale) => _speedScale = Mathf.Max(0f, scale);

        /// <summary>Phase 3: surviving units hop/cheer for a few seconds (castle climax).</summary>
        public void CheerFor(float duration) => _cheerUntil = Time.time + duration;

        /// <summary>Phase 3: removes and returns the foremost unit (castle launches / clash deaths).
        /// The unit is NOT despawned yet — animate it, then call ReturnUnitToPool.</summary>
        public MobUnit TakeFrontUnit()
        {
            if (_active.Count == 0) return null;
            int best = 0;
            float bestZ = float.MinValue;
            for (int i = 0; i < _active.Count; i++)
            {
                float z = _active[i].transform.position.z;
                if (z > bestZ) { bestZ = z; best = i; }
            }
            MobUnit u = _active[best];
            _active.RemoveAt(best);
            RecalcEffectiveHalfWidth();
            CountChanged?.Invoke(_active.Count);
            return u;
        }

        public void ReturnUnitToPool(MobUnit unit)
        {
            if (unit != null) _pool.Release(unit);
        }

        private void RecalcEffectiveHalfWidth()
        {
            float half = 0f;
            float front = float.MinValue;
            for (int i = 0; i < _active.Count; i++)
            {
                Vector3 s = SlotLocal(i);
                half = Mathf.Max(half, Mathf.Abs(s.x));
                front = Mathf.Max(front, s.z);
            }
            _effectiveHalfWidth = half;
            _frontLocalZ = _active.Count > 0 ? front : 0f;
        }

        // ------------------------------------------------------------------ slots

        private Vector3 SlotLocal(int index)
        {
            // Golden-angle spiral (Phase 2): organic, even packing. Slot i never
            // moves when the count changes, so gates never reshuffle the crowd.
            const float GoldenAngle = 2.3999632f;
            float r = unitSpacing * Mathf.Sqrt(index);
            float a = index * GoldenAngle;
            float x = Mathf.Cos(a) * r;
            float z = Mathf.Sin(a) * r;

            // Dynamic width cap (critical for lane control): overflow beyond
            // maxCrowdHalfWidth is pushed backward (-Z) into a teardrop tail
            // instead of spilling across both lanes.
            float excess = Mathf.Max(0f, Mathf.Abs(x) - maxCrowdHalfWidth);
            x = Mathf.Clamp(x, -maxCrowdHalfWidth, maxCrowdHalfWidth);
            z -= excess * 0.85f;

            // Slight depth stretch, and shift the disc back so its front sits
            // just ahead of / at the leader root, tail streaming behind.
            float shift = 0.65f * unitSpacing * Mathf.Sqrt(Mathf.Max(1, _active.Count));
            z = z * 1.15f - shift;
            return new Vector3(x, 0f, z);
        }

        private float ClampRoadX(float x)
        {
            float lim = roadHalfWidth - 0.35f;
            return Mathf.Clamp(x, -lim, lim);
        }

        private Vector3 SlotWorld(int index, MobUnit unit = null)
        {
            Vector3 s = SlotLocal(index);
            float x = s.x;
            float z = s.z;
            if (unit != null)
            {
                // Per-unit static noise + time-based jostle: a living crowd, not a slab.
                x += unit.NoiseOffset.x + Mathf.Sin(Time.time * 2.7f + unit.JostlePhase) * 0.035f;
                z += unit.NoiseOffset.z + Mathf.Cos(Time.time * 2.3f + unit.JostlePhase * 1.7f) * 0.03f;
            }
            // Hard clamp: no unit ever leaves the road (plus the 0.35m margin).
            return new Vector3(ClampRoadX(crowdRoot.position.x + x), 0f, crowdRoot.position.z + z);
        }

        private void SnapToSlot(int index, MobUnit unit)
        {
            unit.transform.position = SlotWorld(index);
        }

        // ------------------------------------------------------------------ update

        private void Update()
        {
            ReadLateralInput();

            Vector3 pos = crowdRoot.position;
            float prevZ = pos.z;

            float laneK = 1f - Mathf.Exp(-12f * Time.deltaTime);
            pos.x = Mathf.Lerp(pos.x, ClampTargetX(), laneK);
            if (Running) pos.z += forwardSpeed * _speedScale * Time.deltaTime;
            crowdRoot.position = pos;

            // Smoothed lateral velocity -> bank/turn into the movement (yaw ±18°, roll ±12°).
            float dtSafe = Mathf.Max(Time.deltaTime, 0.0001f);
            float latVel = (pos.x - _prevRootX) / dtSafe;
            _prevRootX = pos.x;
            _latVelSmooth = Mathf.Lerp(_latVelSmooth, latVel, 1f - Mathf.Exp(-8f * Time.deltaTime));
            float yawDeg = Mathf.Clamp(_latVelSmooth * 2.2f, -18f, 18f);
            float rollDeg = Mathf.Clamp(-_latVelSmooth * 1.5f, -12f, 12f);
            Quaternion bankRot = Quaternion.Euler(0f, yawDeg, rollDeg);

            // Frame-rate-independent exponential damping toward the slot
            // (equivalent stability to SmoothDamp, no per-unit velocity state).
            float damp = 1f - Mathf.Exp(-followDamping * Time.deltaTime);
            for (int i = 0; i < _active.Count; i++)
            {
                MobUnit u = _active[i];
                Vector3 target = SlotWorld(i, u);
                if (Time.time < _cheerUntil)
                    target.y += Mathf.Abs(Mathf.Sin(Time.time * 9f + u.JostlePhase * 3f)) * 0.4f;
                u.transform.position = Vector3.Lerp(u.transform.position, target, damp);
                u.transform.rotation = Quaternion.Slerp(u.transform.rotation, bankRot, damp);
            }

            if (Running) ResolveGatesAndPads(prevZ, pos.z);
        }

        private void ReadLateralInput()
        {
            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Moved || t.phase == TouchPhase.Stationary)
                    _targetX += t.deltaPosition.x * lateralSensitivity;
            }
            else if (Input.GetMouseButton(0))
            {
                Vector2 cur = Input.mousePosition;
                if (_pointerTracked)
                    _targetX += (cur.x - _lastPointerPos.x) * lateralSensitivity;
                _lastPointerPos = cur;
                _pointerTracked = true;
            }
            if (Input.touchCount == 0 && !Input.GetMouseButton(0))
                _pointerTracked = false;
        }

        private float ClampTargetX()
        {
            float lim = Mathf.Max(0f, roadHalfWidth - _effectiveHalfWidth - 0.35f);
            return Mathf.Clamp(_targetX, -lim, lim);
        }

        private void ResolveGatesAndPads(float prevZ, float newZ)
        {
            Vector3 centroid = Centroid;

            for (int i = 0; i < _gates.Count; i++)
            {
                GatePairController gate = _gates[i];
                if (gate == null || gate.IsResolved) continue;
                float gateZ = gate.transform.position.z;
                if (prevZ < gateZ && newZ >= gateZ)
                    gate.Resolve(centroid, this);
            }

            for (int i = 0; i < _pads.Count; i++)
            {
                GroundPadController pad = _pads[i];
                if (pad != null) pad.TryTrigger(centroid, this);
            }
        }
    }
}
