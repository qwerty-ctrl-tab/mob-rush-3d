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

        [Header("Crowd")]
        [SerializeField] private int initialCount = 10;
        [SerializeField] private float forwardSpeed = 12f;
        [SerializeField] private float unitSpacing = 0.55f;
        [SerializeField] private int columns = 7;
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
        private Vector2 _lastPointerPos;
        private bool _pointerTracked;

        public event Action<int> CountChanged;

        public int Count => _active.Count;
        public Vector3 Centroid => crowdRoot.position;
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

        private void OnGetUnit(MobUnit u) => u.OnSpawned();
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

            if (_active.Count == 0 && flow != null && flow.State == GameState.Running)
                flow.NotifyDefeat();
        }

        public void AddCount(int delta) => SetCount(_active.Count + delta);

        private void RecalcEffectiveHalfWidth()
        {
            float half = 0f;
            for (int i = 0; i < _active.Count; i++)
                half = Mathf.Max(half, Mathf.Abs(SlotLocal(i).x));
            _effectiveHalfWidth = half;
        }

        // ------------------------------------------------------------------ slots

        private Vector3 SlotLocal(int index)
        {
            int col = index % columns;
            int row = index / columns;
            float x = (col - (columns - 1) / 2f) * unitSpacing;
            float z = -row * unitSpacing * 0.9f;
            return new Vector3(x, 0f, z);
        }

        private float ClampRoadX(float x)
        {
            float lim = roadHalfWidth - 0.35f;
            return Mathf.Clamp(x, -lim, lim);
        }

        private Vector3 SlotWorld(int index)
        {
            Vector3 s = SlotLocal(index);
            return new Vector3(ClampRoadX(crowdRoot.position.x + s.x), 0f, crowdRoot.position.z + s.z);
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
            if (Running) pos.z += forwardSpeed * Time.deltaTime;
            crowdRoot.position = pos;

            float damp = 1f - Mathf.Exp(-followDamping * Time.deltaTime);
            for (int i = 0; i < _active.Count; i++)
            {
                MobUnit u = _active[i];
                u.transform.position = Vector3.Lerp(u.transform.position, SlotWorld(i), damp);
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
