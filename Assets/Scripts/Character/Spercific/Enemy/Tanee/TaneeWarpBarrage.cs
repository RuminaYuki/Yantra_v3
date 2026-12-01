using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// ท่าแยกร่าง + ร่อนวนรอบตัวของตานี (เฟส 2) — จังหวะกึ่งคัตซีน ลื่น ๆ
// แยกร่างค่อย ๆ ร่อนออกไปสองข้างแล้วพุ่งใส่ทีละตัว → ตานีร่อนวนรอบผู้เล่นทิ้งเงาเรืองแสง หัวเราะ → มาหยุดหน้ากล้องแล้วพุ่งใส่
// ทุกครั้งที่พุ่งต้องกด QTE กัน (BlockQTE) — กล้องหันหาเองเฉพาะตอนเข้า QTE
// ครบรอบแล้วตานีเหนื่อย ลงพื้นหอบ ต่อยแรงขึ้น / ระหว่างท่าผีตัวอื่นโดนหยุดไว้
// เรียกจาก Action "Play Tanee Warp Barrage" (สุ่มออกในเฟส 2) และจากคัตซีนเข้าเฟส 2
[DisallowMultipleComponent]
public class TaneeWarpBarrage : MonoBehaviour
{
    private const int MaxSnaps = 24;
    private const string RimSuffix = "_TaneeRim";
    private const int RimMinVertices = 300;

    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimIntensityId = Shader.PropertyToID("_RimIntensity");
    private static readonly int RimPowerId = Shader.PropertyToID("_RimPower");
    private static readonly int PulseAmountId = Shader.PropertyToID("_PulseAmount");

    [Header("ตัวตานี (เว้นว่าง = หาเอง)")]
    [SerializeField] private Animator _animator;
    [SerializeField] private Health _health;
    [SerializeField] private Transform _model;
    [Tooltip("QTE กัน — ต้องปิด Stop After Blocked ไม่งั้นขึ้นครั้งเดียว")]
    [SerializeField] private BlockQTE _qte;
    [SerializeField] private LayerMask _groundMask = ~0;

    [Header("ท่า (ชื่อ State ใน Animator)")]
    [SerializeField] private string _poseState = "DashAttack";
    [SerializeField] private string _staggerState = "Stagger";
    [SerializeField] private string _restState = "Rest";
    [SerializeField] private string _idleState = "Idle";
    [Tooltip("ลอยสูงจากพื้นระหว่างท่า (เมตร)")]
    [SerializeField, Min(0f)] private float _hover = 0.4f;

    [Header("แยกร่าง")]
    [SerializeField, Min(0)] private int _clonesPerRound = 2;
    [SerializeField, Min(0f)] private float _cloneDamage = 1f;
    [Tooltip("ร่างแยกไปลอยรอห่างผู้เล่นกี่เมตรก่อนพุ่ง")]
    [SerializeField, Min(2f)] private float _launchDistance = 6.5f;
    [Tooltip("เวลาร่างแยกร่อนออกไปที่จุดรอ (วินาที)")]
    [SerializeField, Min(0.1f)] private float _cloneGlideTime = 0.6f;

    [Header("พุ่งใส่หน้า")]
    [SerializeField, Min(0f)] private float _dashDamage = 1.5f;
    [Tooltip("หยุดห่างผู้เล่นกี่เมตร")]
    [SerializeField, Min(0.5f)] private float _stopDistance = 1.6f;

    [Header("ร่อนวนรอบตัว")]
    [SerializeField, Min(1)] private int _warpHops = 5;
    [SerializeField, Min(2f)] private float _warpRadius = 5.5f;
    [Tooltip("เวลาร่อนไปจุดถัดไป (วินาที) — มาก = ช้าลื่น")]
    [SerializeField, Min(0.1f)] private float _hopTime = 0.5f;
    [Tooltip("หยุดจ้องที่แต่ละจุด (วินาที)")]
    [SerializeField, Min(0f)] private float _hopPause = 0.2f;

    [Header("เหนื่อย")]
    [SerializeField, Min(0f)] private float _tiredTime = 4f;
    [Tooltip("ช่วงเหนื่อย หมัดแรงขึ้นกี่เท่า")]
    [SerializeField, Min(1f)] private float _tiredMeleeMultiplier = 2f;

    [Header("เรืองแสง / เงาตามตัว")]
    [Tooltip("Material จาก GhostRim.shadergraph — ใช้ทำขอบเรืองแสงกับเงาตามตัว")]
    [SerializeField] private Material _rimMaterial;
    [SerializeField] private Color _rimColor = new Color(1f, 0.15f, 0.08f, 1f);
    [SerializeField, Min(0f)] private float _rimIntensity = 450f;
    [SerializeField, Min(0.05f)] private float _afterimageLife = 0.45f;
    [Tooltip("ทิ้งเงาทุกกี่วินาทีตอนเคลื่อนที่")]
    [SerializeField, Min(0.01f)] private float _afterimageInterval = 0.05f;
    [SerializeField] private TaniAuraFX _auraPrefab;
    [Tooltip("แสงแตกตอนพุ่งออก / ร่างแยกหาย")]
    [SerializeField] private GameObject _burstPrefab;
    [SerializeField] private Color _fxColor = new Color(1f, 0.12f, 0.08f, 1f);

    [Header("ท่าพุ่งปกติ (Action \"Tanee Dash Trail\")")]
    [Tooltip("เร็วกว่านี้ (เมตร/วินาที) ถึงจะทิ้งเงา + แสงแตกตอนออกตัว")]
    [SerializeField, Min(0.5f)] private float _trailMinSpeed = 3f;

    [Header("เสียง")]
    [SerializeField] private SoundID _laughSound;
    [SerializeField] private SoundID _dashSound;
    [SerializeField] private SoundID _hurtSound;

    [Header("ผีตัวอื่นระหว่างท่า")]
    [Tooltip("ความเร็วอนิเมชันผีตัวอื่นตอนโดนหยุด (0.1 = ช้ามาก)")]
    [SerializeField, Range(0f, 1f)] private float _othersAnimSpeed = 0.1f;
    [Tooltip("ผีที่เพิ่งเสกออกมา ปล่อยให้เล่นท่าโผล่จนจบ State นี้ก่อนค่อยหยุด")]
    [SerializeField] private string _spawnStateName = "Spawn_State";

    private class Held
    {
        public StateMachineController Smc;
        public bool WasEnabled;
        public BaseLocomotion Loco;
        public Animator Anim;
        public float Speed;
    }

    private class Pending
    {
        public StateMachineController Smc;
        public float Since;
    }

    private class Snap
    {
        public GameObject Root;
        public Mesh Mesh;
        public MeshRenderer Renderer;
        public float Born;
    }

    private class Clone
    {
        public GameObject Root;
        public readonly List<SkinnedMeshRenderer> Skins = new List<SkinnedMeshRenderer>();
        public TaniAuraFX Aura;
    }

    private BaseLocomotion _locomotion;
    private CharacterController _cc;
    private Transform _head;
    private PlayerLocomotion _playerLoco;
    private PlayerCameraController _camera;
    private Transform _playerRoot;
    private Health _playerHealth;
    private CharacterController _playerCC;

    private Coroutine _routine;
    private readonly List<Held> _held = new List<Held>();
    private readonly HashSet<StateMachineController> _heldSet = new HashSet<StateMachineController>();
    private readonly List<Pending> _pending = new List<Pending>();
    private bool _holding;

    private Vector3 _modelBasePos;
    private Quaternion _modelBaseRot;
    private bool _ownsModel;
    private float _curHover;
    private readonly List<Behaviour> _disabledIk = new List<Behaviour>();
    private bool _ignoreSet;
    private bool _prevIgnore;
    private bool _meleeSet;
    private float _prevMelee = 1f;
    private bool _selfLocked;
    private bool _bodyTaken;
    private bool _ccWasEnabled;
    private LocomotionMoveMode _prevMoveMode;
    private bool _qteRunning;
    private float _baseHitTime = -1f;
    private BlockQTE.Result _lastResult;

    private readonly List<SkinnedMeshRenderer> _skins = new List<SkinnedMeshRenderer>();
    private readonly List<SkinnedMeshRenderer> _selfRims = new List<SkinnedMeshRenderer>();
    private readonly List<Mesh> _bakeMeshes = new List<Mesh>();
    private readonly List<CombineInstance> _combine = new List<CombineInstance>();
    private readonly List<Snap> _snaps = new List<Snap>();
    private readonly List<Clone> _clones = new List<Clone>();
    private Material _afterMat;
    private Material _overlayMat;
    private MaterialPropertyBlock _block;
    private TaniAuraFX _aura;
    private bool _auraHold;
    private bool _trailing;
    private bool _trailFast;
    private float _trailSpeed;
    private float _trailNext;
    private Vector3 _trailLastPos;

    public bool IsPlaying => _routine != null;
    public bool IsFinished { get; private set; }

    public static TaneeWarpBarrage FindFor(GameObject owner)
    {
        if (owner == null)
            return null;
        TaneeWarpBarrage found = owner.GetComponentInChildren<TaneeWarpBarrage>(true);
        return found != null ? found : owner.GetComponentInParent<TaneeWarpBarrage>(true);
    }

    private void Awake()
    {
        if (_animator == null) _animator = GetComponentInChildren<Animator>();
        if (_health == null) _health = GetComponent<Health>();
        if (_model == null) _model = FindModel();
        if (_qte == null) _qte = GetComponentInChildren<BlockQTE>(true);
        _locomotion = GetComponent<BaseLocomotion>();
        _cc = GetComponent<CharacterController>();
        if (_model != null)
        {
            _modelBasePos = _model.localPosition;
            _modelBaseRot = _model.localRotation;
        }
        _block = new MaterialPropertyBlock();
    }

    public void Play(int rounds, bool openingDash, float startHover = -1f)
    {
        if (IsPlaying)
            return;
        EndTrail();
        IsFinished = false;
        if (_model == null || _animator == null || !FindPlayer())
        {
            Debug.LogWarning("[TaneeWarp] หาโมเดลตานีหรือผู้เล่นไม่เจอ — ข้ามท่า", this);
            ReleaseOthers();
            IsFinished = true;
            return;
        }
        _routine = StartCoroutine(Run(Mathf.Max(0, rounds), openingDash, startHover));
    }

    public void Abort()
    {
        if (!IsPlaying)
            return;
        StopAllCoroutines();
        if (_qte != null && _qte.IsRunning)
            _qte.Cancel();
        Finish();
    }

    private void OnDisable()
    {
        EndTrail();
        Abort();
        ReleaseOthers();
        foreach (Snap s in _snaps)
            if (s.Root != null)
                s.Root.SetActive(false);
    }

    private void OnDestroy()
    {
        foreach (Snap s in _snaps)
        {
            if (s.Mesh != null)
                Destroy(s.Mesh);
            if (s.Root != null)
                Destroy(s.Root);
        }
        _snaps.Clear();
        foreach (Mesh m in _bakeMeshes)
            if (m != null)
                Destroy(m);
        _bakeMeshes.Clear();
        if (_afterMat != null)
            Destroy(_afterMat);
        if (_overlayMat != null)
            Destroy(_overlayMat);
    }

    private void Update()
    {
        if (_auraHold && _aura != null)
            _aura.Hold();
        foreach (Clone c in _clones)
            if (c.Aura != null)
                c.Aura.Hold();

        if (IsPlaying && _playerHealth != null && _playerHealth.IsDead)
            Abort();

        UpdatePending();
    }

    private void LateUpdate()
    {
        if (_ownsModel && _model != null)
        {
            _model.localPosition = _modelBasePos + Vector3.up * _curHover;
            _model.localRotation = _modelBaseRot;
        }

        UpdateTrail();

        foreach (Snap s in _snaps)
        {
            if (!s.Root.activeSelf)
                continue;
            float k = 1f - (Time.time - s.Born) / _afterimageLife;
            if (k <= 0f)
                s.Root.SetActive(false);
            else
                FadeSnap(s, k);
        }
    }

    // ===== ท่าพุ่งปกติ: ขอบเรือง + ออร่าแดงทั้ง State / เงาตามตัวกับแสงแตกเฉพาะตอนพุ่งเร็ว =====

    public void BeginTrail()
    {
        if (IsPlaying || _trailing || _model == null)
            return;
        FindPlayer();
        PrepareMaterials();
        PrepareSkins();
        CreateSelfRims();
        SpawnSelfAura();
        _trailing = true;
        _trailFast = false;
        _trailSpeed = 0f;
        _trailNext = 0f;
        _trailLastPos = transform.position;
    }

    public void EndTrail()
    {
        if (!_trailing)
            return;
        _trailing = false;
        if (!IsPlaying)
        {
            DestroySelfRims();
            StopSelfAura();
        }
    }

    private void UpdateTrail()
    {
        if (!_trailing || Time.deltaTime <= 0f)
            return;
        Vector3 delta = transform.position - _trailLastPos;
        delta.y = 0f;
        _trailLastPos = transform.position;
        // วาร์ป (ขยับไกลในเฟรมเดียว) ไม่นับว่าพุ่ง
        if (delta.magnitude > 3f)
        {
            _trailSpeed = 0f;
            _trailFast = false;
            return;
        }
        _trailSpeed = Mathf.Lerp(_trailSpeed, delta.magnitude / Time.deltaTime, 0.5f);
        bool fast = _trailSpeed > _trailMinSpeed;
        if (fast && !_trailFast)
        {
            Burst(Chest());
            Shake(0.1f);
        }
        _trailFast = fast;
        if (fast && Time.time >= _trailNext)
        {
            Afterimage(_skins);
            _trailNext = Time.time + _afterimageInterval;
        }
    }

    // ===== ลำดับท่า =====

    private IEnumerator Run(int rounds, bool openingDash, float startHover)
    {
        HoldOthers();
        SetInvulnerable(true);
        LockSelf(true);
        TakeBody(true);
        PrepareMaterials();
        PrepareSkins();
        CreateSelfRims();
        SetFootIk(false);
        _ownsModel = true;
        _curHover = startHover >= 0f ? startHover : 0f;
        SpawnSelfAura();
        CrossFade(_poseState, 0.25f);
        Face(FlatDir(transform.position, PlayerPos, transform.forward));
        yield return null;

        if (openingDash)
            yield return StartCoroutine(DashSelf());
        else
            yield return StartCoroutine(Windup());

        for (int r = 0; r < rounds; r++)
        {
            if (_clonesPerRound > 0)
                yield return StartCoroutine(Clones());
            yield return StartCoroutine(Warp());
            yield return StartCoroutine(DashSelf());
        }

        ReleaseOthers();
        yield return StartCoroutine(Tired());
        Finish();
    }

    private void Finish()
    {
        _qteRunning = false;
        _ownsModel = false;
        ResetModel();
        SetFootIk(true);
        RestoreMelee();
        SetInvulnerable(false);
        TakeBody(false);
        LockSelf(false);
        StopSelfAura();
        DestroySelfRims();
        ReleaseOthers();
        for (int i = _clones.Count - 1; i >= 0; i--)
            KillClone(_clones[i]);
        _routine = null;
        IsFinished = true;
    }

    private IEnumerator Windup()
    {
        PlaySfx(_laughSound, Head());
        float start = _curHover;
        float t = 0f;
        while (t < 0.9f)
        {
            t += Time.deltaTime;
            _curHover = Mathf.Lerp(start, _hover, Smooth01(t / 0.9f));
            Face(FlatDir(transform.position, PlayerPos, transform.forward));
            yield return null;
        }
    }

    // ===== พุ่งใส่ + QTE =====

    private IEnumerator DashSelf()
    {
        float startHover = _curHover;
        Vector3 start = transform.position;
        float hitTime = BeginQte(transform);
        Launch(Chest());
        CrossFade(_poseState, 0.15f);

        float t = 0f;
        float next = 0f;
        Vector3 dir = transform.forward;
        while (t < hitTime)
        {
            t += Time.deltaTime;
            dir = FlatDir(transform.position, PlayerPos, dir);
            Face(dir);
            float u = DashCurve(t / hitTime);
            SetGroundPos(transform, Vector3.Lerp(start, PlayerPos - dir * _stopDistance, u));
            _curHover = Mathf.Lerp(startHover, _hover, u);
            if (t >= next)
            {
                Afterimage(_skins);
                next = t + _afterimageInterval;
            }
            yield return null;
        }

        Resolve(_dashDamage, dir);
        if (_lastResult == BlockQTE.Result.Blocked)
        {
            PlaySfx(_hurtSound, Head());
            CrossFade(_staggerState, 0.05f);
            Burst(Chest());
            yield return StartCoroutine(Slide(transform, -dir * 2.2f, 0.4f, null));
            yield return new WaitForSeconds(0.3f);
            CrossFade(_poseState, 0.3f);
        }
        else
        {
            yield return StartCoroutine(Slide(transform, -dir * 1.4f, 0.45f, _skins));
        }
        yield return new WaitForSeconds(0.3f);
    }

    private IEnumerator Clones()
    {
        PlaySfx(_laughSound, Head());
        Burst(Chest());
        Shake(0.15f);
        Vector3 player = PlayerPos;
        Vector3 back = FlatDir(player, transform.position, -transform.forward);

        for (int i = 0; i < _clonesPerRound; i++)
        {
            float sign = i % 2 == 0 ? 1f : -1f;
            float side = sign * (65f + 35f * (i / 2));
            Vector3 dir = Quaternion.Euler(0f, side, 0f) * back;
            Vector3 launch = player + dir * ClearDistance(player, dir, _launchDistance);
            Clone c = MakeClone(transform.position, transform.rotation);
            if (c == null)
                continue;
            _clones.Add(c);
            StartCoroutine(Glide(c.Root.transform, launch, _cloneGlideTime, sign, c.Skins));
        }

        yield return new WaitForSeconds(_cloneGlideTime + 0.45f);

        while (_clones.Count > 0)
        {
            yield return StartCoroutine(DashClone(_clones[0]));
            yield return new WaitForSeconds(0.35f);
        }
    }

    private IEnumerator DashClone(Clone c)
    {
        Transform tf = c.Root.transform;
        Vector3 start = tf.position;
        float hitTime = BeginQte(tf);
        Launch(tf.position + Vector3.up * (1.2f + _hover));

        float t = 0f;
        float next = 0f;
        Vector3 dir = tf.forward;
        while (t < hitTime)
        {
            t += Time.deltaTime;
            dir = FlatDir(tf.position, PlayerPos, dir);
            tf.rotation = Quaternion.LookRotation(dir);
            SetGroundPos(tf, Vector3.Lerp(start, PlayerPos - dir * _stopDistance, DashCurve(t / hitTime)));
            if (t >= next)
            {
                Afterimage(c.Skins);
                next = t + _afterimageInterval;
            }
            yield return null;
        }

        Resolve(_cloneDamage, dir);
        Burst(tf.position + Vector3.up * (1.2f + _hover));
        KillClone(c);
    }

    // พุ่งออกแรงช่วงแรก แล้วค่อย ๆ ช้าลงจนถึงตัว (ช่วงท้ายเวลาโดนสโลว์พอดี)
    private static float DashCurve(float x)
    {
        x = Mathf.Clamp01(x);
        float inv = 1f - x;
        return 1f - inv * inv * inv;
    }

    private float BeginQte(Transform attacker)
    {
        // จำ Hit Time ครั้งแรกไว้ใช้ตลอด — BlockQTE วัดเวลาใหม่ทุกรอบ ค่าจะค่อย ๆ เพี้ยนถ้าอ่านซ้ำ
        if (_baseHitTime < 0f && _qte != null)
            _baseHitTime = _qte.HitTime;
        _qteRunning = _qte != null && _qte.isActiveAndEnabled && _qte.Begin(null, attacker);
        return _qteRunning ? Mathf.Max(0.35f, _baseHitTime) : 0.6f;
    }

    private void Resolve(float damage, Vector3 dir)
    {
        // OnHit ยิงก่อนตัดเลือด — BlockQTE ดูตรงนั้นว่าผู้เล่นกันอยู่ไหม
        if (_playerHealth != null)
            _playerHealth.TakeDamage(damage);

        BlockQTE.Result result = _qteRunning && _qte != null ? _qte.LastResult : BlockQTE.Result.None;
        if (result == BlockQTE.Result.None)
            result = _playerHealth != null && _playerHealth.IgnoreDamage ? BlockQTE.Result.Blocked : BlockQTE.Result.Failed;
        if (_qte != null && _qte.IsRunning)
            _qte.Cancel();
        _qteRunning = false;
        _lastResult = result;

        if (result == BlockQTE.Result.Failed)
        {
            Shake(0.45f);
            if (_playerCC != null)
                PlayerShove.Get(_playerCC).Impulse(dir * 7f, 20f);
        }
        else
        {
            Shake(0.25f);
        }
    }

    // ===== ร่อนวนรอบตัว =====

    private IEnumerator Warp()
    {
        PlaySfx(_laughSound, Head());

        Vector3 offset = transform.position - PlayerPos;
        offset.y = 0f;
        float angle = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
        float radius = offset.magnitude;

        for (int i = 0; i < _warpHops; i++)
        {
            float step = Random.Range(100f, 150f) * (Random.value < 0.5f ? -1f : 1f);
            float r2 = ClearDistance(PlayerPos, AngleDir(angle + step), _warpRadius + Random.Range(-0.8f, 0.8f));
            yield return StartCoroutine(Orbit(angle, angle + step, radius, r2, _hopTime));
            angle += step;
            radius = r2;
            if (i == _warpHops / 2)
                PlaySfx(_laughSound, Head());
            yield return StartCoroutine(Linger(_hopPause));
        }

        // ร่อนมาหยุดตรงหน้ากล้องผู้เล่น แล้วตั้งท่าก่อนพุ่ง
        Vector3 look = _camera != null ? _camera.transform.forward : -transform.forward;
        float front = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
        float end = angle + Mathf.DeltaAngle(angle, front);
        float rEnd = ClearDistance(PlayerPos, AngleDir(end), _warpRadius);
        yield return StartCoroutine(Orbit(angle, end, radius, rEnd, _hopTime * 1.2f));
        Burst(Chest());
        yield return StartCoroutine(Linger(0.35f));
    }

    private IEnumerator Orbit(float fromAngle, float toAngle, float fromRadius, float toRadius, float duration)
    {
        float t = 0f;
        float next = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float u = Smoother(t / duration);
            Vector3 player = PlayerPos;
            float a = Mathf.Lerp(fromAngle, toAngle, u);
            Vector3 p = player + AngleDir(a) * Mathf.Lerp(fromRadius, toRadius, u);
            SetGroundPos(transform, p);
            _curHover = _hover + 0.25f * Mathf.Sin(u * Mathf.PI);

            // หันไปทางที่ร่อนก่อน แล้วค่อย ๆ หันกลับมาจ้องผู้เล่นตอนใกล้ถึง
            Vector3 tangent = AngleDir(a + 90f * Mathf.Sign(toAngle - fromAngle));
            Vector3 toPlayer = FlatDir(p, player, transform.forward);
            Vector3 facing = Vector3.Slerp(tangent, toPlayer, Smooth01((u - 0.4f) / 0.6f));
            Face(facing);

            if (t >= next)
            {
                Afterimage(_skins);
                next = t + _afterimageInterval;
            }
            yield return null;
        }
    }

    private IEnumerator Linger(float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            _curHover = _hover + 0.05f * Mathf.Sin(Time.time * 3f);
            Face(FlatDir(transform.position, PlayerPos, transform.forward));
            yield return null;
        }
    }

    private IEnumerator Glide(Transform mover, Vector3 to, float duration, float side, List<SkinnedMeshRenderer> skins)
    {
        Vector3 from = mover.position;
        Vector3 across = Vector3.Cross(Vector3.up, FlatDir(from, to, mover.forward)) * side;
        float t = 0f;
        float next = 0f;
        while (t < duration && mover != null)
        {
            t += Time.deltaTime;
            float u = Smoother(t / duration);
            SetGroundPos(mover, Vector3.Lerp(from, to, u) + across * (1.5f * Mathf.Sin(u * Mathf.PI)));
            Vector3 moving = FlatDir(from, to, mover.forward);
            Vector3 toPlayer = FlatDir(mover.position, PlayerPos, mover.forward);
            mover.rotation = Quaternion.LookRotation(Vector3.Slerp(moving, toPlayer, Smooth01((u - 0.5f) / 0.5f)));
            if (t >= next)
            {
                Afterimage(skins);
                next = t + _afterimageInterval;
            }
            yield return null;
        }
    }

    private IEnumerator Slide(Transform mover, Vector3 offset, float duration, List<SkinnedMeshRenderer> skins)
    {
        Vector3 from = mover.position;
        Vector3 to = from + offset;
        float t = 0f;
        float next = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float u = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / duration), 3f);
            SetGroundPos(mover, Vector3.Lerp(from, to, u));
            if (skins != null && t >= next)
            {
                Afterimage(skins);
                next = t + _afterimageInterval * 2f;
            }
            yield return null;
        }
    }

    // ===== เหนื่อย =====

    private IEnumerator Tired()
    {
        SetInvulnerable(false);
        if (_health != null)
        {
            _prevMelee = _health.MeleeDamageTakenMultiplier;
            _meleeSet = true;
            _health.SetMeleeDamageTakenMultiplier(Mathf.Max(_prevMelee, _tiredMeleeMultiplier));
        }
        StopSelfAura();
        DestroySelfRims();
        CrossFade(_staggerState, 0.1f);
        PlaySfx(_hurtSound, Head());

        float start = _curHover;
        float t = 0f;
        while (t < 0.5f)
        {
            t += Time.deltaTime;
            _curHover = Mathf.Lerp(start, 0f, Smooth01(t / 0.5f));
            yield return null;
        }
        // ลงพื้นแล้ว คืนตัวชน/แรงโน้มถ่วง ให้ต่อยโดน
        TakeBody(false);
        Shake(0.2f);
        CrossFade(_restState, 0.25f);
        yield return new WaitForSeconds(_tiredTime);
        RestoreMelee();
        CrossFade(_idleState, 0.3f);
    }

    // ===== หยุดผีตัวอื่น =====

    public void HoldOthers()
    {
        FindPlayer();
        _holding = true;
        foreach (StateMachineController smc in FindObjectsByType<StateMachineController>(FindObjectsSortMode.None))
            if (IsOtherEnemy(smc) && !IsPending(smc))
                Hold(smc);
    }

    private bool IsPending(StateMachineController smc)
    {
        foreach (Pending p in _pending)
            if (p.Smc == smc)
                return true;
        return false;
    }

    // ผีที่เพิ่งเสก — รอเล่นท่าโผล่จบก่อนค่อยหยุด
    public void TrackSpawned(GameObject[] spawned)
    {
        if (!_holding || spawned == null)
            return;
        foreach (GameObject go in spawned)
        {
            if (go == null)
                continue;
            foreach (StateMachineController smc in go.GetComponentsInChildren<StateMachineController>(true))
                if (IsOtherEnemy(smc) && !_heldSet.Contains(smc))
                    _pending.Add(new Pending { Smc = smc, Since = Time.time });
        }
    }

    public void ReleaseOthers()
    {
        _holding = false;
        _pending.Clear();
        foreach (Held h in _held)
        {
            if (h.Smc != null)
                h.Smc.enabled = h.WasEnabled;
            if (h.Loco != null)
                h.Loco.UnlockLocomotion(this);
            if (h.Anim != null)
                h.Anim.speed = h.Speed;
        }
        _held.Clear();
        _heldSet.Clear();
    }

    private void Hold(StateMachineController smc)
    {
        if (smc == null || !_heldSet.Add(smc))
            return;
        Held h = new Held
        {
            Smc = smc,
            WasEnabled = smc.enabled,
            Loco = smc.GetComponent<BaseLocomotion>(),
            Anim = smc.GetComponentInChildren<Animator>()
        };
        smc.enabled = false;
        if (h.Loco != null)
        {
            h.Loco.LockLocomotion(this);
            h.Loco.ClearMovementDirection();
        }
        if (h.Anim != null)
        {
            h.Speed = h.Anim.speed;
            h.Anim.speed = h.Speed * _othersAnimSpeed;
        }
        _held.Add(h);
    }

    private void UpdatePending()
    {
        if (!_holding)
            return;
        for (int i = _pending.Count - 1; i >= 0; i--)
        {
            Pending p = _pending[i];
            if (p.Smc == null)
            {
                _pending.RemoveAt(i);
                continue;
            }
            string state = p.Smc.GetCurrentStateName(0);
            bool spawning = state == "Not Started" || (!string.IsNullOrEmpty(_spawnStateName) && state.Contains(_spawnStateName));
            if (spawning && Time.time - p.Since < 6f)
                continue;
            Hold(p.Smc);
            _pending.RemoveAt(i);
        }
    }

    private bool IsOtherEnemy(StateMachineController smc)
    {
        if (smc == null || smc.gameObject == gameObject)
            return false;
        if (!smc.TryGetComponent(out Health health) || health.IsDead)
            return false;
        if (_playerRoot != null && smc.transform.IsChildOf(_playerRoot))
            return false;
        return smc.GetComponentInParent<PlayerLocomotion>() == null;
    }

    // ===== เรืองแสง / เงาตามตัว / ร่างแยก =====

    private void PrepareMaterials()
    {
        if (_afterMat != null || _rimMaterial == null)
            return;
        _afterMat = new Material(_rimMaterial) { name = "Tanee Afterimage" };
        SetRim(_afterMat, _rimIntensity, 1.4f, 0f);
        _overlayMat = new Material(_rimMaterial) { name = "Tanee Rim" };
        SetRim(_overlayMat, _rimIntensity * 0.6f, 2.6f, 0.3f);
    }

    private void SetRim(Material m, float intensity, float power, float pulse)
    {
        if (m.HasColor(RimColorId)) m.SetColor(RimColorId, _rimColor);
        if (m.HasFloat(RimIntensityId)) m.SetFloat(RimIntensityId, intensity);
        if (m.HasFloat(RimPowerId)) m.SetFloat(RimPowerId, power);
        if (m.HasFloat(PulseAmountId)) m.SetFloat(PulseAmountId, pulse);
    }

    private void PrepareSkins()
    {
        if (_skins.Count > 0 || _model == null)
            return;
        foreach (SkinnedMeshRenderer smr in _model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (smr.sharedMesh != null && !smr.name.EndsWith(RimSuffix))
                _skins.Add(smr);
    }

    // ขอบเรืองแดงรอบตัวตานีระหว่างท่า (ร่างแยกที่ก๊อปไปก็ได้ขอบนี้ด้วย)
    private void CreateSelfRims()
    {
        DestroySelfRims();
        if (_overlayMat == null)
            return;
        foreach (SkinnedMeshRenderer source in _skins)
        {
            if (source == null || source.sharedMesh.vertexCount < RimMinVertices)
                continue;
            GameObject go = new GameObject(source.name + RimSuffix);
            go.layer = source.gameObject.layer;
            go.transform.SetParent(source.transform, false);
            SkinnedMeshRenderer rim = go.AddComponent<SkinnedMeshRenderer>();
            rim.sharedMesh = source.sharedMesh;
            rim.bones = source.bones;
            rim.rootBone = source.rootBone;
            rim.localBounds = source.localBounds;
            rim.quality = source.quality;
            rim.updateWhenOffscreen = source.updateWhenOffscreen;
            rim.shadowCastingMode = ShadowCastingMode.Off;
            rim.receiveShadows = false;
            Material[] mats = new Material[source.sharedMesh.subMeshCount];
            for (int i = 0; i < mats.Length; i++)
                mats[i] = _overlayMat;
            rim.sharedMaterials = mats;
            _selfRims.Add(rim);
        }
    }

    private void DestroySelfRims()
    {
        foreach (SkinnedMeshRenderer rim in _selfRims)
            if (rim != null)
                Destroy(rim.gameObject);
        _selfRims.Clear();
    }

    private void Afterimage(List<SkinnedMeshRenderer> skins)
    {
        if (_afterMat == null || skins == null || skins.Count == 0)
            return;

        Snap s = GetSnap();
        Transform root = s.Root.transform;
        root.SetPositionAndRotation(skins[0].transform.position, Quaternion.identity);
        Matrix4x4 toLocal = root.worldToLocalMatrix;

        _combine.Clear();
        for (int i = 0; i < skins.Count; i++)
        {
            SkinnedMeshRenderer smr = skins[i];
            if (smr == null || !smr.enabled || !smr.gameObject.activeInHierarchy || smr.sharedMesh == null)
                continue;
            while (_bakeMeshes.Count <= i)
                _bakeMeshes.Add(new Mesh { name = "Tanee Bake" });
            Mesh baked = _bakeMeshes[i];
            // ไม่ใช้ scale ของตัว mesh → วางด้วยตำแหน่ง + การหมุนอย่างเดียวก็ได้ขนาดจริง
            smr.BakeMesh(baked, false);
            Matrix4x4 m = toLocal * Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            for (int sub = 0; sub < baked.subMeshCount; sub++)
                _combine.Add(new CombineInstance { mesh = baked, subMeshIndex = sub, transform = m });
        }
        if (_combine.Count == 0)
            return;

        s.Mesh.Clear();
        s.Mesh.CombineMeshes(_combine.ToArray(), true, true);
        s.Born = Time.time;
        s.Root.SetActive(true);
        FadeSnap(s, 1f);
    }

    private Snap GetSnap()
    {
        Snap oldest = null;
        foreach (Snap s in _snaps)
        {
            if (!s.Root.activeSelf)
                return s;
            if (oldest == null || s.Born < oldest.Born)
                oldest = s;
        }
        if (_snaps.Count >= MaxSnaps && oldest != null)
            return oldest;

        Snap snap = new Snap { Root = new GameObject("Tanee Afterimage") };
        snap.Root.SetActive(false);
        snap.Mesh = new Mesh { name = "Tanee Afterimage", indexFormat = IndexFormat.UInt32 };
        snap.Root.AddComponent<MeshFilter>().sharedMesh = snap.Mesh;
        snap.Renderer = snap.Root.AddComponent<MeshRenderer>();
        snap.Renderer.sharedMaterial = _afterMat;
        snap.Renderer.shadowCastingMode = ShadowCastingMode.Off;
        snap.Renderer.receiveShadows = false;
        snap.Renderer.lightProbeUsage = LightProbeUsage.Off;
        snap.Renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        _snaps.Add(snap);
        return snap;
    }

    private void FadeSnap(Snap s, float k)
    {
        _block.Clear();
        _block.SetFloat(RimIntensityId, _rimIntensity * k * k);
        s.Renderer.SetPropertyBlock(_block);
    }

    private Clone MakeClone(Vector3 pos, Quaternion rot)
    {
        if (_model == null || _animator == null)
            return null;

        // สร้างใต้ตัวแม่ที่ปิดอยู่ — สคริปต์ในโมเดลจะไม่ได้ทำงาน แล้วค่อยถอดทิ้ง
        GameObject root = new GameObject("Tanee Clone");
        root.SetActive(false);
        root.transform.SetPositionAndRotation(pos, rot);
        root.transform.localScale = transform.lossyScale;
        Transform model = Instantiate(_model, root.transform);
        model.name = _model.name;
        model.localPosition = _modelBasePos + Vector3.up * _hover;
        model.localRotation = _modelBaseRot;
        model.localScale = _model.localScale;
        Strip(model.gameObject);

        Clone c = new Clone { Root = root };
        foreach (SkinnedMeshRenderer smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            smr.shadowCastingMode = ShadowCastingMode.Off;
            if (smr.sharedMesh != null && !smr.name.EndsWith(RimSuffix))
                c.Skins.Add(smr);
        }

        // Animator ไว้ที่ตัวแม่ ชื่อลูกตรงกับของจริง = ใช้ Avatar เดียวกันได้
        Animator anim = root.AddComponent<Animator>();
        anim.runtimeAnimatorController = _animator.runtimeAnimatorController;
        anim.avatar = _animator.avatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        root.SetActive(true);
        int pose = Animator.StringToHash(_poseState);
        if (anim.HasState(0, pose))
            anim.Play(pose, 0, Random.value);

        if (_auraPrefab != null)
        {
            c.Aura = Instantiate(_auraPrefab, model);
            c.Aura.transform.localPosition = Vector3.zero;
            c.Aura.transform.localRotation = Quaternion.identity;
            TintParticles(c.Aura.gameObject, _fxColor, 1f);
        }
        return c;
    }

    private void KillClone(Clone c)
    {
        _clones.Remove(c);
        if (c.Root != null)
            Destroy(c.Root);
    }

    private static void Strip(GameObject go)
    {
        MonoBehaviour[] behaviours = go.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = behaviours.Length - 1; i >= 0; i--)
            if (behaviours[i] != null)
                DestroyImmediate(behaviours[i]);
        DestroyAll<Joint>(go);
        DestroyAll<Collider>(go);
        DestroyAll<Rigidbody>(go);
        DestroyAll<ParticleSystem>(go);
        DestroyAll<ParticleSystemRenderer>(go);
        DestroyAll<AudioSource>(go);
        DestroyAll<Light>(go);
        DestroyAll<Animator>(go);
        DestroyAll<Cloth>(go);
        foreach (Behaviour b in go.GetComponentsInChildren<Behaviour>(true))
            b.enabled = false;
    }

    private static void DestroyAll<T>(GameObject go) where T : Component
    {
        T[] items = go.GetComponentsInChildren<T>(true);
        for (int i = items.Length - 1; i >= 0; i--)
            if (items[i] != null)
                DestroyImmediate(items[i]);
    }

    private void SpawnSelfAura()
    {
        StopSelfAura();
        if (_auraPrefab == null || _model == null)
            return;
        _aura = Instantiate(_auraPrefab, _model);
        _aura.name = "Warp Aura";
        _aura.transform.localPosition = Vector3.zero;
        _aura.transform.localRotation = Quaternion.identity;
        TintParticles(_aura.gameObject, _fxColor, 1f);
        _auraHold = true;
    }

    private void StopSelfAura()
    {
        _auraHold = false;
        if (_aura != null)
            Destroy(_aura.gameObject, 3f);
        _aura = null;
    }

    private void Launch(Vector3 pos)
    {
        Burst(pos);
        PlaySfx(_dashSound, pos);
        Shake(0.12f);
    }

    private void Burst(Vector3 pos)
    {
        if (_burstPrefab == null)
            return;
        Vector3 toCam = (_camera != null ? _camera.transform.position : pos + Vector3.back) - pos;
        Quaternion rot = toCam.sqrMagnitude > 0.001f ? Quaternion.LookRotation(toCam) : Quaternion.identity;
        GameObject fx = Instantiate(_burstPrefab, pos, rot);
        TintParticles(fx, _fxColor, 1f);
        Destroy(fx, 2.5f);
    }

    public static void TintParticles(GameObject root, Color tint, float amount)
    {
        if (root == null)
            return;
        foreach (ParticleSystem ps in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;
            main.startColor = Tint(main.startColor, tint, amount);
        }
    }

    public static ParticleSystem.MinMaxGradient Tint(ParticleSystem.MinMaxGradient g, Color tint, float amount)
    {
        switch (g.mode)
        {
            case ParticleSystemGradientMode.Color:
                return new ParticleSystem.MinMaxGradient(Recolor(g.color, tint, amount));
            case ParticleSystemGradientMode.TwoColors:
                return new ParticleSystem.MinMaxGradient(Recolor(g.colorMin, tint, amount), Recolor(g.colorMax, tint, amount));
            default:
                return g;
        }
    }

    private static Color Recolor(Color src, Color tint, float amount)
    {
        Color.RGBToHSV(src, out _, out float s, out float v);
        Color.RGBToHSV(tint, out float h, out float ts, out _);
        Color result = Color.HSVToRGB(h, Mathf.Max(s, ts * 0.9f), v, true);
        result.a = src.a;
        return Color.Lerp(src, result, amount);
    }

    // ===== ตัวตานี =====

    // ระหว่างท่า ตำแหน่งตานีคุมด้วยโค้ดนี้ทั้งหมด: ปิดตัวชน + ปิดการเดิน/root motion ของ BaseLocomotion
    private void TakeBody(bool on)
    {
        if (on)
        {
            if (_bodyTaken)
                return;
            _bodyTaken = true;
            if (_locomotion != null)
            {
                _prevMoveMode = _locomotion.MoveMode;
                _locomotion.MoveMode = LocomotionMoveMode.External;
            }
            if (_cc != null)
            {
                _ccWasEnabled = _cc.enabled;
                _cc.enabled = false;
            }
            return;
        }

        if (!_bodyTaken)
            return;
        _bodyTaken = false;
        if (_locomotion != null)
            _locomotion.MoveMode = _prevMoveMode;
        if (_cc != null)
            _cc.enabled = _ccWasEnabled;
    }

    private void SetGroundPos(Transform mover, Vector3 p)
    {
        if (mover == null)
            return;
        p.y = GroundY(p, mover.position.y);
        mover.position = p;
    }

    private void SetInvulnerable(bool on)
    {
        if (_health == null)
            return;
        if (on)
        {
            if (_ignoreSet)
                return;
            _prevIgnore = _health.IgnoreDamage;
            _health.SetEnableIgnoreDamage(true);
            _ignoreSet = true;
        }
        else if (_ignoreSet)
        {
            _health.SetEnableIgnoreDamage(_prevIgnore);
            _ignoreSet = false;
        }
    }

    private void RestoreMelee()
    {
        if (!_meleeSet)
            return;
        _meleeSet = false;
        if (_health != null)
            _health.SetMeleeDamageTakenMultiplier(_prevMelee);
    }

    private void LockSelf(bool on)
    {
        if (_locomotion == null)
            return;
        if (on && !_selfLocked)
        {
            _locomotion.LockLocomotion(this);
            _locomotion.ClearMovementDirection();
            _selfLocked = true;
        }
        else if (!on && _selfLocked)
        {
            _locomotion.UnlockLocomotion(this);
            _locomotion.ClearFacingDirection();
            _selfLocked = false;
        }
    }

    private void SetFootIk(bool enable)
    {
        if (!enable)
        {
            foreach (FootIk ik in GetComponentsInChildren<FootIk>())
            {
                if (!ik.enabled)
                    continue;
                ik.enabled = false;
                _disabledIk.Add(ik);
            }
            return;
        }
        foreach (Behaviour b in _disabledIk)
            if (b != null)
                b.enabled = true;
        _disabledIk.Clear();
    }

    private void ResetModel()
    {
        if (_model == null)
            return;
        _model.localPosition = _modelBasePos;
        _model.localRotation = _modelBaseRot;
    }

    private void Face(Vector3 dir)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f)
            return;
        transform.rotation = Quaternion.LookRotation(dir);
        if (_locomotion != null)
            _locomotion.SetFacingDirection(dir);
    }

    private void CrossFade(string state, float duration)
    {
        if (_animator == null || string.IsNullOrEmpty(state))
            return;
        int hash = Animator.StringToHash(state);
        if (_animator.HasState(0, hash))
            _animator.CrossFadeInFixedTime(hash, duration, 0, 0f);
    }

    private Transform FindModel()
    {
        Transform best = null;
        int bestCount = 0;
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            int count = child.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length;
            if (count > bestCount)
            {
                best = child;
                bestCount = count;
            }
        }
        return best;
    }

    private Vector3 Head()
    {
        if (_head == null && _animator != null && _animator.isHuman)
            _head = _animator.GetBoneTransform(HumanBodyBones.Head);
        if (_head != null && _head.position.y > _model.position.y + 0.4f)
            return _head.position;
        return _model.position + Vector3.up * 1.6f;
    }

    private Vector3 Chest() => Vector3.Lerp(_model.position, Head(), 0.72f);

    // ===== ผู้เล่น / ฉาก =====

    private Vector3 PlayerPos =>
        _playerLoco != null ? _playerLoco.transform.position : transform.position + transform.forward * 3f;

    private bool FindPlayer()
    {
        if (_playerLoco == null) _playerLoco = FindAnyObjectByType<PlayerLocomotion>();
        if (_camera == null) _camera = FindAnyObjectByType<PlayerCameraController>();
        if (_playerRoot == null)
        {
            GameObject tagged = GameObject.FindGameObjectWithTag("Player");
            if (tagged != null)
                _playerRoot = tagged.transform.root;
            else if (_playerLoco != null)
                _playerRoot = _playerLoco.transform.root;
        }
        if (_playerLoco == null)
            return false;

        if (_playerCC == null)
            _playerCC = _playerLoco.GetComponent<CharacterController>();
        if (_playerHealth == null)
        {
            Transform root = _playerRoot != null ? _playerRoot : _playerLoco.transform;
            BlockSystem block = root.GetComponentInChildren<BlockSystem>(true);
            if (block != null)
                block.TryGetComponent(out _playerHealth);
            if (_playerHealth == null)
                _playerHealth = _playerLoco.GetComponentInParent<Health>();
        }
        return true;
    }

    private float ClearDistance(Vector3 player, Vector3 dir, float distance)
    {
        Vector3 chest = player + Vector3.up * 1.2f;
        RaycastHit[] hits = Physics.RaycastAll(chest, dir, distance + 0.6f, _groundMask, QueryTriggerInteraction.Ignore);
        return Closest(hits, out RaycastHit hit) ? Mathf.Max(2.5f, hit.distance - 0.8f) : distance;
    }

    private float GroundY(Vector3 pos, float fallback)
    {
        Vector3 origin = new Vector3(pos.x, Mathf.Max(pos.y, fallback) + 3f, pos.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 15f, _groundMask, QueryTriggerInteraction.Ignore);
        return Closest(hits, out RaycastHit hit) ? hit.point.y : fallback;
    }

    private bool Closest(RaycastHit[] hits, out RaycastHit best)
    {
        best = default;
        bool found = false;
        foreach (RaycastHit h in hits)
        {
            Transform t = h.collider.transform;
            if (t.IsChildOf(transform) || (_playerLoco != null && t.IsChildOf(_playerLoco.transform)))
                continue;
            if (h.collider.GetComponentInParent<StateMachineController>() != null)
                continue;
            if (!found || h.distance < best.distance)
            {
                best = h;
                found = true;
            }
        }
        return found;
    }

    private static Vector3 AngleDir(float degrees)
    {
        float r = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
    }

    private static Vector3 FlatDir(Vector3 from, Vector3 to, Vector3 fallback)
    {
        Vector3 d = to - from;
        d.y = 0f;
        if (d.sqrMagnitude > 0.0001f)
            return d.normalized;
        fallback.y = 0f;
        return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector3.forward;
    }

    private static void PlaySfx(SoundID id, Vector3 pos)
    {
        if (id != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(id, pos);
    }

    private static void Shake(float amount)
    {
        if (amount > 0f && CameraShaker.Instance != null)
            CameraShaker.Instance.AddTrauma(amount);
    }

    private static float Smooth01(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    private static float Smoother(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * x * (x * (6f * x - 15f) + 10f);
    }
}
