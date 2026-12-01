using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Yantra.UI;

// คัตซีนตานีเข้าเฟส 2: ทรุด หอบ ค้างท่าพุ่งแล้วค่อย ๆ ลอยขึ้น ร่างเปลี่ยน ตาแดง ออร่าเปลี่ยนสี
// จ้องกล้อง กรีดร้องใส่พร้อมวงคลื่นเสียง ผีโผล่จากดิน แล้วถอยกล้องกลับเป็น FPS
// จบแล้วส่งต่อ TaneeWarpBarrage: พุ่งใส่ + QTE → แยกร่าง → วาร์ปรอบตัว → เหนื่อย
// เล่นจาก Action "Play Tanee Phase 2 Cutscene" ใน Phase2Intro_State
[DisallowMultipleComponent]
public class TaneePhase2Cutscene : MonoBehaviour
{
    private enum Stage { None, FadeOut, Cinematic, Barrage, Done }

    private const float FadeOutTime = 0.2f;
    private const float FadeInTime = 0.4f;
    private const float TRest = 0.75f;
    private const float TRise = 2.2f;
    private const float RiseTime = 2.6f;
    private const float TStare = 5f;
    private const float TScream = 5.6f;
    private const float TSummon = 6f;
    private const float TReturn = 7.4f;
    private const float EndTime = 8.8f;
    private const float ScreamTime = 1.6f;
    private const float BarSize = 0.115f;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissiveId = Shader.PropertyToID("_EmissiveColor");
    private static readonly int EmissiveMapId = Shader.PropertyToID("_EmissiveColorMap");
    private static readonly int StaggerHash = Animator.StringToHash("Stagger");
    private static readonly int RestHash = Animator.StringToHash("Rest");

    private static bool s_seenOnce;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => s_seenOnce = false;

    [Header("ตัวตานี (เว้นว่าง = หาเอง)")]
    [SerializeField] private Animator _animator;
    [SerializeField] private Health _health;
    [SerializeField] private PatternSpawner _spawner;
    [Tooltip("ตัวโมเดล (ลูกที่มี SkinnedMeshRenderer) — ยกตัวนี้ขึ้นตอนลอย")]
    [SerializeField] private Transform _model;
    [Tooltip("ใช้ตอนหากระดูกหัวไม่เจอ — ความสูงหัวจากเท้า (เมตร)")]
    [SerializeField] private float _headHeight = 1.6f;
    [Tooltip("UI ของบอสที่ซ่อนระหว่างคัตซีน")]
    [SerializeField] private GameObject[] _hideDuringCutscene;
    [Tooltip("ท่าแยกร่าง/วาร์ป ที่เล่นต่อหลังคัตซีน")]
    [SerializeField] private TaneeWarpBarrage _barrage;
    [Tooltip("รอบแยกร่าง+วาร์ป หลังคัตซีน (ก่อนหน้านั้นมีพุ่งใส่ 1 ครั้งเสมอ)")]
    [SerializeField, Min(0)] private int _introRounds = 1;

    [Header("จัดฉาก")]
    [Tooltip("ระยะตานีจากผู้เล่นตอนเริ่มคัตซีน (ต่ำสุด / สูงสุด)")]
    [SerializeField] private Vector2 _stageDistance = new Vector2(6f, 9f);
    [SerializeField] private LayerMask _groundMask = ~0;
    [Tooltip("ท่าที่ค้างไว้ตอนลอย (ชื่อ State ใน Animator)")]
    [SerializeField] private string _poseState = "DashAttack";
    [Tooltip("ลอยสูงกี่เมตร")]
    [SerializeField] private float _floatHeight = 1.5f;

    [Header("ร่างเฟส 2")]
    [Tooltip("คูณกับสีผิว/ชุด — ยิ่งเข้มยิ่งดุ")]
    [SerializeField] private Color _bodyTint = new Color(0.62f, 0.45f, 0.48f, 1f);
    [Tooltip("สีตา (HDR)")]
    [SerializeField, ColorUsage(false, true)] private Color _eyeColor = new Color(6f, 0.35f, 0.18f, 1f);
    [Tooltip("ออร่าค่อย ๆ เปลี่ยนเป็นสีนี้ตอนลอยขึ้น")]
    [SerializeField] private Color _auraColor = new Color(1f, 0.12f, 0.08f, 1f);
    [SerializeField] private TaniAuraFX _auraPrefab;

    [Header("กรีดร้อง")]
    [Tooltip("วงคลื่นเสียงตอนกรีด (ปล่อย 3 วง)")]
    [SerializeField] private GameObject _screamWavePrefab;
    [Tooltip("เสียงกรีดร้อง — สุ่ม 1 อัน ใส่เสียงก้องให้เอง")]
    [SerializeField] private AudioClip[] _screamClips;
    [SerializeField] private AudioMixerGroup _screamMixer;
    [SerializeField, Range(0f, 1f)] private float _screamVolume = 1f;

    [Header("ซัมม่อน (ผีโผล่จากดินเอง ตานีไม่เล่นท่าซัมม่อน)")]
    [SerializeField] private GameObject _minionPrefab;
    [SerializeField] private SpawnerData _minionPattern;

    [Header("เสียง")]
    [SerializeField] private SoundID _hurtSound;
    [SerializeField] private SoundID _summonSound;
    [SerializeField] private SoundID _phase2Music;

    [Header("ข้าม (รอบที่ 2 เป็นต้นไป)")]
    [SerializeField, Min(0.1f)] private float _skipHoldTime = 1f;
    [SerializeField] private TMP_FontAsset _font;

    private struct LookSlot
    {
        public Material Mat;
        public bool HasBase;
        public Color Base;
        public bool Eye;
        public Color Emissive;
    }

    private BaseLocomotion _locomotion;
    private CharacterController _cc;
    private Transform _head;

    private PlayerLocomotion _playerLoco;
    private PlayerCameraController _camera;
    private Transform _camTf;

    private Stage _stage;
    private float _stageTimer;
    private float _t;
    private float _prevT;
    private GameObject _musicOwner;
    private bool _canSkip;
    private bool _skipArmed;
    private float _skipHold;
    private bool _musicPushed;
    private bool _summoned;
    private float _shakeTimer;

    private bool _playerLocked;
    private bool _prevCutscene;
    private readonly List<InputAction> _disabledActions = new List<InputAction>();
    private readonly List<InputAction> _scratch = new List<InputAction>();
    private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
    private readonly List<Canvas> _hiddenCanvases = new List<Canvas>();
    private readonly List<GameObject> _hiddenObjects = new List<GameObject>();
    private readonly List<Behaviour> _disabledIk = new List<Behaviour>();
    private bool _ignoreSet;
    private bool _prevIgnore;
    private bool _selfLocked;
    private LocomotionMoveMode _prevMoveMode;
    private float _startFov = 60f;
    private bool _fovSet;

    private Vector3 _modelBasePos;
    private Quaternion _modelBaseRot;
    private bool _modelMoved;
    private float _curY;

    private readonly List<LookSlot> _slots = new List<LookSlot>();
    private readonly List<Material> _instances = new List<Material>();
    private bool _lookPrepared;
    private float _lookK;
    private float _eyeK;
    private float _eyeFlare;

    private TaniAuraFX _aura;
    private bool _auraHold;
    private readonly List<ParticleSystem> _auraSystems = new List<ParticleSystem>();
    private readonly List<ParticleSystem.MinMaxGradient> _auraColors = new List<ParticleSystem.MinMaxGradient>();
    private AudioSource _screamSource;

    private Vector3 _eyeOffset;
    private Vector3 _T;
    private Vector3 _F;
    private Vector3 _R;
    private int _shot = -1;
    private float _shotStart;
    private Vector3 _fromPos;
    private Quaternion _fromRot;
    private float _fromFov;
    private Vector3 _lookPoint;
    private Vector3 _lookVel;
    private float _fov;
    private float _fovVel;

    private GameObject _overlay;
    private RectTransform _topBar;
    private RectTransform _bottomBar;
    private RectTransform _skipFill;
    private Image _fade;
    private CanvasGroup _skipGroup;
    private float _bar;
    private float _fadeAlpha;

    public bool IsPlaying => _stage != Stage.None && _stage != Stage.Done;
    public bool IsFinished => _stage == Stage.Done;

    public static TaneePhase2Cutscene FindFor(GameObject owner)
    {
        if (owner == null)
            return null;
        TaneePhase2Cutscene found = owner.GetComponentInChildren<TaneePhase2Cutscene>(true);
        return found != null ? found : owner.GetComponentInParent<TaneePhase2Cutscene>(true);
    }

    private void Awake()
    {
        if (_animator == null) _animator = GetComponentInChildren<Animator>();
        if (_health == null) _health = GetComponent<Health>();
        if (_spawner == null) _spawner = GetComponent<PatternSpawner>();
        if (_barrage == null) _barrage = GetComponent<TaneeWarpBarrage>();
        if (_model == null) _model = FindModel();
        _locomotion = GetComponent<BaseLocomotion>();
        _cc = GetComponent<CharacterController>();
        _head = FindHead();
    }

    [ContextMenu("Test Play")]
    private void TestPlay()
    {
        if (Application.isPlaying)
            Play(gameObject);
    }

    public void Play(GameObject musicOwner)
    {
        if (IsPlaying)
            return;

        ResetRun();
        _musicOwner = musicOwner != null ? musicOwner : gameObject;

        if (_model == null || !FindPlayer())
        {
            Debug.LogWarning("[TaneePhase2] หาโมเดลตานีหรือผู้เล่นไม่เจอ — ข้ามคัตซีน", this);
            _stage = Stage.Done;
            return;
        }

        _canSkip = s_seenOnce;
        _eyeOffset = _camTf.position - _playerLoco.transform.position;

        // ผีตัวอื่นหยุดไว้ก่อน (ผู้เล่นไม่โดนตีระหว่างคัตซีน) — ท่าวาร์ปปล่อยคืนตอนตานีเหนื่อย
        if (_barrage != null)
            _barrage.HoldOthers();

        SetSelfInvulnerable(true);
        LockSelf(true);
        LockPlayer();
        BuildOverlay();
        _stage = Stage.FadeOut;
    }

    private void ResetRun()
    {
        _stageTimer = 0f;
        _t = 0f;
        _prevT = 0f;
        _skipArmed = false;
        _skipHold = 0f;
        _musicPushed = false;
        _summoned = false;
        _shot = -1;
        _bar = 0f;
        _fadeAlpha = 0f;
        _curY = 0f;
    }

    private void Update()
    {
        switch (_stage)
        {
            case Stage.FadeOut:
                _stageTimer += Time.unscaledDeltaTime;
                if (_stageTimer >= FadeOutTime)
                    BeginCinematic();
                break;
            case Stage.Cinematic:
                _prevT = _t;
                _t += Time.deltaTime;
                RunEvents();
                if (_stage == Stage.Cinematic)
                    UpdateSkip();
                if (_stage == Stage.Cinematic && _t >= EndTime)
                    EndCinematic(false);
                break;
            case Stage.Barrage:
                if (_barrage == null || !_barrage.IsPlaying)
                    _stage = Stage.Done;
                break;
        }

        if (_auraHold && _aura != null)
            _aura.Hold();
        UpdateOverlay();
    }

    private void LateUpdate()
    {
        if (_stage == Stage.Cinematic)
        {
            _lookK = SmoothRange(TRise + 0.2f, TRise + 2f, _t);
            _eyeK = SmoothRange(TRise + 0.5f, TRise + 1.4f, _t);
            _eyeFlare = _t >= TScream ? Mathf.Exp(-(_t - TScream) * 1.6f) : 0f;
            ApplyAuraColor(SmoothRange(TRise + 0.3f, TRise + 2.2f, _t));
            ApplyModel();
            ApplyCamera();
        }

        if (_lookPrepared)
            ApplyLook();
    }

    private void OnDisable()
    {
        if (_stage != Stage.FadeOut && _stage != Stage.Cinematic)
            return;

        if (_screamSource != null)
            _screamSource.Stop();
        ResetModel();
        SetFootIk(true);
        _auraHold = false;
        ShowArms();
        RestoreUi();
        if (_fovSet)
        {
            SetFov(_startFov);
            _fovSet = false;
        }
        bool hadCamera = _playerLocked;
        ReleasePlayer();
        if (hadCamera && _camera != null)
            _camera.SnapPositionToEye();
        if (_barrage != null)
            _barrage.ReleaseOthers();
        SetSelfInvulnerable(false);
        LockSelf(false);
        if (_overlay != null)
            Destroy(_overlay);
        _overlay = null;
        _stage = Stage.Done;
    }

    private void OnDestroy()
    {
        foreach (Material m in _instances)
            if (m != null)
                Destroy(m);
        _instances.Clear();
        _slots.Clear();
    }

    // ===== คัตซีน =====

    private void BeginCinematic()
    {
        if (_head == null)
            _head = FindHead();
        StageTanee();
        HideArms();
        HideUi();
        _startFov = GetFov();
        _fovSet = true;
        SetFootIk(false);

        _modelBasePos = _model.localPosition;
        _modelBaseRot = _model.localRotation;
        _modelMoved = true;

        PrepareLook();
        SpawnAura();

        _t = -0.001f;
        _prevT = _t;
        _shot = -1;
        _fov = 50f;
        _fovVel = 0f;
        _lookPoint = Chest();
        _lookVel = Vector3.zero;
        _stage = Stage.Cinematic;
    }

    private void RunEvents()
    {
        if (Cross(0f))
        {
            CrossFade(StaggerHash, 0.08f);
            PlaySfx(_hurtSound);
            Shake(0.25f);
        }
        if (Cross(TRest))
            CrossFade(RestHash, 0.3f);
        if (Cross(TRise))
        {
            CrossFade(Animator.StringToHash(_poseState), 0.45f);
            _auraHold = true;
        }
        if (Cross(TScream))
        {
            Scream();
            PushMusic();
            SpawnWave();
            Shake(0.8f);
            _shakeTimer = 0.25f;
        }
        if (Cross(TScream + 0.3f) || Cross(TScream + 0.6f))
        {
            SpawnWave();
            Shake(0.3f);
        }
        if (_t > TScream && _t < TScream + ScreamTime)
        {
            _shakeTimer -= Time.deltaTime;
            if (_shakeTimer <= 0f)
            {
                _shakeTimer = 0.25f;
                Shake(0.18f);
            }
        }
        if (Cross(TSummon))
            Summon();
    }

    private void Summon()
    {
        if (_summoned)
            return;
        _summoned = true;
        PlaySfx(_summonSound);
        if (_spawner == null || _minionPrefab == null)
            return;
        // ผีเล่นท่าโผล่จากดินเอง (Spawn_State ของมัน)
        GameObject[] spawned = _spawner.SpawnPrefab(_minionPrefab, _minionPattern, transform);
        if (_barrage != null)
            _barrage.TrackSpawned(spawned);
        Shake(0.3f);
    }

    private void SpawnWave()
    {
        if (_screamWavePrefab == null)
            return;
        GameObject wave = Instantiate(_screamWavePrefab, Chest() - Vector3.up * 1.2f, Quaternion.identity);
        TaneeWarpBarrage.TintParticles(wave, _auraColor, 1f);
        Destroy(wave, 3f);
    }

    private void UpdateSkip()
    {
        if (!_canSkip || _t < 0.5f || _t >= TReturn)
        {
            _skipHold = 0f;
            return;
        }

        bool held = (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
                    (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed);
        // ค้างปุ่มมาจากเกมเพลย์ (กระโดด) ต้องปล่อยก่อนถึงจะนับ
        if (!held)
            _skipArmed = true;

        if (held && _skipArmed)
            _skipHold += Time.unscaledDeltaTime;
        else
            _skipHold = Mathf.MoveTowards(_skipHold, 0f, Time.unscaledDeltaTime * 3f);

        if (_skipHold >= _skipHoldTime)
        {
            _skipHold = 0f;
            EndCinematic(true);
        }
    }

    private void EndCinematic(bool skipped)
    {
        s_seenOnce = true;

        if (skipped)
        {
            _fadeAlpha = 1f;
            if (_screamSource != null)
                _screamSource.Stop();
            CrossFade(Animator.StringToHash(_poseState), 0.1f);
            _curY = _floatHeight;
        }

        PushMusic();
        Summon();
        _lookK = 1f;
        _eyeK = 1f;
        _eyeFlare = 0f;
        ApplyAuraColor(1f);
        SetFootIk(true);

        _auraHold = false;
        if (_aura != null)
        {
            Destroy(_aura.gameObject, 3f);
            _aura = null;
        }

        ReleaseCamera();
        ShowArms();
        RestoreUi();
        ReleasePlayer();
        SetSelfInvulnerable(false);
        LockSelf(false);

        // ส่งตัวที่ยังลอยอยู่ให้ท่าวาร์ปคุมต่อ
        _model.localRotation = _modelBaseRot;
        _modelMoved = false;
        if (_barrage != null)
        {
            _barrage.Play(_introRounds, true, _curY);
            if (_barrage.IsPlaying)
            {
                _stage = Stage.Barrage;
                return;
            }
        }

        _model.localPosition = _modelBasePos;
        _stage = Stage.Done;
    }

    // ===== ตัวตานี =====

    private void StageTanee()
    {
        Vector3 player = _playerLoco.transform.position;
        Vector3 away = transform.position - player;
        away.y = 0f;
        if (away.sqrMagnitude < 0.04f)
        {
            away = _camTf.forward;
            away.y = 0f;
        }
        if (away.sqrMagnitude < 0.0001f)
            away = Vector3.forward;

        Vector3 dir = away.normalized;
        float dist = Mathf.Clamp(away.magnitude, _stageDistance.x, _stageDistance.y);
        Vector3 chest = player + Vector3.up * 1.2f;
        RaycastHit[] hits = Physics.RaycastAll(chest, dir, dist + 0.6f, _groundMask, QueryTriggerInteraction.Ignore);
        if (Closest(hits, out RaycastHit block))
            dist = Mathf.Max(2.5f, block.distance - 0.8f);

        Vector3 pos = player + dir * dist;
        pos.y = GroundY(pos, pos.y + 3f, player.y);
        Teleport(pos);

        _T = pos;
        _F = -dir;
        _R = Vector3.Cross(Vector3.up, _F);
        Face(_F);
    }

    private void Teleport(Vector3 pos)
    {
        bool ccOn = _cc != null && _cc.enabled;
        if (ccOn) _cc.enabled = false;
        transform.position = pos;
        if (ccOn) _cc.enabled = true;
    }

    private void Face(Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.0001f)
            return;
        transform.rotation = Quaternion.LookRotation(dir);
        if (_locomotion != null)
            _locomotion.SetFacingDirection(dir);
    }

    private void LockSelf(bool on)
    {
        if (_locomotion == null)
            return;
        // External = root motion ของท่าไม่ลากตัวตานีออกจากจุดที่จัดฉากไว้
        if (on && !_selfLocked)
        {
            _locomotion.LockLocomotion(this);
            _locomotion.ClearMovementDirection();
            _prevMoveMode = _locomotion.MoveMode;
            _locomotion.MoveMode = LocomotionMoveMode.External;
            _selfLocked = true;
        }
        else if (!on && _selfLocked)
        {
            _locomotion.MoveMode = _prevMoveMode;
            _locomotion.UnlockLocomotion(this);
            _locomotion.ClearFacingDirection();
            _selfLocked = false;
        }
    }

    private void SetSelfInvulnerable(bool on)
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

    private void ApplyModel()
    {
        float crouch = Smooth01(_t / 0.5f);
        float straighten = SmoothRange(TRise, TRise + 0.6f, _t);
        float rise = SmoothRange(TRise, TRise + RiseTime, _t);

        float y = Mathf.Lerp(-0.12f * crouch, _floatHeight, rise);
        y += 0.035f * Mathf.Sin(_t * Mathf.PI * 3.2f) * crouch * (1f - straighten);
        y += 0.05f * Mathf.Sin((_t - TRise) * Mathf.PI * 1.1f) * rise;
        _curY = y;

        Vector3 offset = Vector3.up * y;
        // ตัวสั่นตอนกรีด
        if (_t > TScream && _t < TScream + ScreamTime)
            offset += Random.insideUnitSphere * (0.03f * (1f - (_t - TScream) / ScreamTime));

        _model.localPosition = _modelBasePos + offset;
        _model.localRotation = Quaternion.AngleAxis(16f * crouch * (1f - straighten), Vector3.right) * _modelBaseRot;
    }

    private void ResetModel()
    {
        if (_modelMoved && _model != null)
        {
            _model.localPosition = _modelBasePos;
            _model.localRotation = _modelBaseRot;
        }
        _modelMoved = false;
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

    private Transform FindHead()
    {
        if (_animator != null && _animator.isHuman)
        {
            Transform bone = _animator.GetBoneTransform(HumanBodyBones.Head);
            if (bone != null)
                return bone;
        }
        if (_model == null)
            return null;

        Transform found = null;
        foreach (Transform t in _model.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (!n.Contains("head") || n.Contains("end") || n.Contains("top") || t.GetComponent<Renderer>() != null)
                continue;
            if (found == null || t.name.Length < found.name.Length)
                found = t;
        }
        return found;
    }

    private Vector3 Head()
    {
        if (_head != null)
        {
            Vector3 p = _head.position;
            if (p.y > _model.position.y + 0.4f)
                return p;
        }
        return _model.position + Vector3.up * _headHeight;
    }

    private Vector3 Chest() => Vector3.Lerp(_model.position, Head(), 0.72f);

    // ===== ร่างเฟส 2 =====

    private void PrepareLook()
    {
        if (_lookPrepared || _model == null)
            return;
        _lookPrepared = true;

        foreach (Renderer r in _model.GetComponentsInChildren<Renderer>(true))
        {
            if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer))
                continue;

            bool useful = false;
            foreach (Material m in r.sharedMaterials)
                if (m != null && (m.HasColor(BaseColorId) || m.HasColor(EmissiveId)))
                    useful = true;
            if (!useful)
                continue;

            foreach (Material m in r.materials)
            {
                if (m == null)
                    continue;
                _instances.Add(m);
                LookSlot slot = new LookSlot { Mat = m };
                slot.HasBase = m.HasColor(BaseColorId);
                if (slot.HasBase)
                    slot.Base = m.GetColor(BaseColorId);
                slot.Eye = m.HasColor(EmissiveId) && m.HasTexture(EmissiveMapId) && m.GetTexture(EmissiveMapId) != null;
                if (slot.Eye)
                    slot.Emissive = m.GetColor(EmissiveId);
                _slots.Add(slot);
            }
        }
    }

    private void ApplyLook()
    {
        float pulse = 1f + 0.15f * Mathf.Sin(Time.time * 3.2f) + 1.3f * _eyeFlare;
        Color eye = _eyeColor * pulse;
        for (int i = 0; i < _slots.Count; i++)
        {
            LookSlot s = _slots[i];
            if (s.Mat == null)
                continue;
            if (s.HasBase)
                s.Mat.SetColor(BaseColorId, Color.Lerp(s.Base, s.Base * _bodyTint, _lookK));
            if (s.Eye)
                s.Mat.SetColor(EmissiveId, Color.Lerp(s.Emissive, eye, _eyeK));
        }
    }

    private void SpawnAura()
    {
        _auraSystems.Clear();
        _auraColors.Clear();
        if (_auraPrefab == null || _model == null)
            return;
        _aura = Instantiate(_auraPrefab, _model);
        _aura.name = "Phase2 Aura";
        _aura.transform.localPosition = Vector3.zero;
        _aura.transform.localRotation = Quaternion.identity;
        foreach (ParticleSystem ps in _aura.GetComponentsInChildren<ParticleSystem>(true))
        {
            _auraSystems.Add(ps);
            _auraColors.Add(ps.main.startColor);
        }
    }

    // ออร่าค่อย ๆ เปลี่ยนจากสีเดิมเป็นสีแดง
    private void ApplyAuraColor(float k)
    {
        for (int i = 0; i < _auraSystems.Count; i++)
        {
            if (_auraSystems[i] == null)
                continue;
            ParticleSystem.MainModule main = _auraSystems[i].main;
            main.startColor = TaneeWarpBarrage.Tint(_auraColors[i], _auraColor, k);
        }
    }

    // ===== เสียง / เพลง / สั่น =====

    private void Scream()
    {
        if (_screamClips == null || _screamClips.Length == 0)
            return;
        AudioClip clip = _screamClips[Random.Range(0, _screamClips.Length)];
        if (clip == null)
            return;

        if (_screamSource == null)
        {
            GameObject go = new GameObject("Phase2 Scream");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * 1.6f;
            _screamSource = go.AddComponent<AudioSource>();
            _screamSource.playOnAwake = false;
            _screamSource.spatialBlend = 0.35f;
            _screamSource.dopplerLevel = 0f;
            _screamSource.priority = 16;
            _screamSource.outputAudioMixerGroup = _screamMixer;
            AudioEchoFilter echo = go.AddComponent<AudioEchoFilter>();
            echo.delay = 140f;
            echo.decayRatio = 0.35f;
            echo.wetMix = 0.4f;
            echo.dryMix = 1f;
            AudioReverbFilter reverb = go.AddComponent<AudioReverbFilter>();
            reverb.reverbPreset = AudioReverbPreset.Cave;
        }

        _screamSource.clip = clip;
        _screamSource.volume = _screamVolume;
        _screamSource.Play();
    }

    private void PushMusic()
    {
        if (_musicPushed || _phase2Music == null)
            return;
        _musicPushed = true;
        if (BattleMusicController.Active != null)
            BattleMusicController.Active.PushOverride(_musicOwner, _phase2Music);
        else if (SoundManager.Instance != null)
            SoundManager.Instance.PlayBGM(_phase2Music);
    }

    private void PlaySfx(SoundID id)
    {
        if (id != null && SoundManager.Instance != null)
            SoundManager.Instance.PlaySFX(id, Head());
    }

    private static void Shake(float amount)
    {
        if (amount > 0f && CameraShaker.Instance != null)
            CameraShaker.Instance.AddTrauma(amount);
    }

    // ===== ผู้เล่น / กล้อง =====

    private bool FindPlayer()
    {
        if (_playerLoco == null) _playerLoco = FindAnyObjectByType<PlayerLocomotion>();
        if (_camera == null) _camera = FindAnyObjectByType<PlayerCameraController>();
        if (_playerLoco == null || _camera == null)
            return false;
        _camTf = _camera.transform;
        return true;
    }

    private void LockPlayer()
    {
        if (_playerLocked)
            return;
        _playerLocked = true;
        _prevCutscene = _camera.IsCutsceneMode;
        _camera.IsCutsceneMode = true;
        _playerLoco.LockLocomotion(this);

        _scratch.Clear();
        InputSystem.ListEnabledActions(_scratch);
        foreach (InputAction action in _scratch)
        {
            action.Disable();
            if (!_disabledActions.Contains(action))
                _disabledActions.Add(action);
        }
        _scratch.Clear();
    }

    private void ReleasePlayer()
    {
        if (!_playerLocked)
            return;
        _playerLocked = false;
        if (_camera != null)
            _camera.IsCutsceneMode = _prevCutscene;
        if (_playerLoco != null)
            _playerLoco.UnlockLocomotion(this);

        foreach (InputAction action in _disabledActions)
        {
            if (action == null || action.enabled)
                continue;
            try
            {
                action.Enable();
            }
            catch (System.Exception)
            {
                // เจ้าของ action ถูกลบไปแล้ว — ข้าม
            }
        }
        _disabledActions.Clear();
    }

    private void HideArms()
    {
        if (_camTf == null)
            return;
        foreach (Renderer r in _camTf.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.enabled)
                continue;
            r.enabled = false;
            _hiddenRenderers.Add(r);
        }
    }

    private void ShowArms()
    {
        foreach (Renderer r in _hiddenRenderers)
            if (r != null)
                r.enabled = true;
        _hiddenRenderers.Clear();
    }

    private void HideUi()
    {
        if (_hideDuringCutscene != null)
        {
            foreach (GameObject go in _hideDuringCutscene)
            {
                if (go == null)
                    continue;
                foreach (Canvas c in go.GetComponentsInChildren<Canvas>(true))
                {
                    if (!c.enabled)
                        continue;
                    c.enabled = false;
                    _hiddenCanvases.Add(c);
                }
            }
        }

        if (UIManager.Instance == null)
            return;
        Transform root = UIManager.Instance.transform;
        for (int i = 0; i < root.childCount; i++)
        {
            GameObject child = root.GetChild(i).gameObject;
            if (!child.activeSelf)
                continue;
            string n = child.name.Trim();
            if (string.Equals(n, "Corsir", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(n, "Crosshair", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(n, "ScreenBlood", System.StringComparison.OrdinalIgnoreCase))
            {
                child.SetActive(false);
                _hiddenObjects.Add(child);
            }
        }
    }

    private void RestoreUi()
    {
        foreach (Canvas c in _hiddenCanvases)
            if (c != null)
                c.enabled = true;
        _hiddenCanvases.Clear();
        foreach (GameObject go in _hiddenObjects)
            if (go != null)
                go.SetActive(true);
        _hiddenObjects.Clear();
    }

    private float GetFov()
    {
        if (_camera != null && _camera.vcamGameplay != null)
            return _camera.vcamGameplay.Lens.FieldOfView;
        return Camera.main != null ? Camera.main.fieldOfView : 60f;
    }

    private void SetFov(float fov)
    {
        if (_camera != null && _camera.vcamGameplay != null)
            _camera.vcamGameplay.Lens.FieldOfView = fov;
    }

    private Vector3 PlayerEye() =>
        _playerLoco != null ? _playerLoco.transform.position + _eyeOffset : _camTf.position;

    private Quaternion FinalLook(Vector3 eye)
    {
        Vector3 d = Chest() + Vector3.up * 0.15f - eye;
        if (d.sqrMagnitude < 0.01f)
            d = -_F;
        Vector3 e = Quaternion.LookRotation(d).eulerAngles;
        float pitch = NormalizeAngle(e.x);
        if (_camera != null)
            pitch = Mathf.Clamp(pitch, _camera.MinPitch, _camera.MaxPitch);
        return Quaternion.Euler(pitch, e.y, 0f);
    }

    private void ReleaseCamera()
    {
        if (_camera == null)
            return;
        Vector3 eye = PlayerEye();
        _camTf.position = eye;
        _camera.SetLookRotation(FinalLook(eye));
        _camera.SnapPositionToEye();
        if (_fovSet)
        {
            SetFov(_startFov);
            _fovSet = false;
        }
    }

    private void ApplyCamera()
    {
        if (_camTf == null)
            return;

        int shot = _t < TRise ? 0 : _t < TStare ? 1 : _t < TScream ? 2 : _t < TReturn ? 3 : 4;
        if (shot != _shot)
        {
            _shot = shot;
            _shotStart = _t;
            _fromPos = _camTf.position;
            _fromRot = _camTf.rotation;
            _fromFov = _fov;
        }

        Vector3 pos;
        Quaternion rot;
        if (shot == 4)
        {
            // ถอยกลับเข้าตาผู้เล่น
            float u = Smoother((_t - TReturn) / (EndTime - TReturn));
            Vector3 eye = PlayerEye();
            pos = Vector3.Lerp(_fromPos, eye, u);
            rot = Quaternion.Slerp(_fromRot, FinalLook(eye), u);
            _fov = Mathf.Lerp(_fromFov, _startFov, u);
            pos = AboveGround(pos, Mathf.Max(pos.y, eye.y));
        }
        else
        {
            ShotPose(shot, out pos, out Vector3 look, out float fov);
            _lookPoint = Vector3.SmoothDamp(_lookPoint, look, ref _lookVel, 0.1f, Mathf.Infinity, Time.deltaTime);
            pos = SafeCamera(pos, _lookPoint);
            Vector3 d = _lookPoint - pos;
            rot = d.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(d) : _camTf.rotation;

            float blend = shot == 1 ? 0.8f : shot == 2 ? 0.45f : shot == 3 ? 0.6f : 0f;
            if (blend > 0f && _t - _shotStart < blend)
            {
                float x = Mathf.Clamp01((_t - _shotStart) / blend);
                // ช็อตกรีด: กล้องโดนแรงคลื่นผลักถอยออกเร็ว ๆ
                float k = shot == 3 ? 1f - (1f - x) * (1f - x) * (1f - x) : Smoother(x);
                pos = Vector3.Lerp(_fromPos, pos, k);
                rot = Quaternion.Slerp(_fromRot, rot, k);
                pos = AboveGround(pos, Mathf.Max(pos.y, _lookPoint.y));
            }
            _fov = Mathf.SmoothDamp(_fov, fov, ref _fovVel, shot == 3 ? 0.15f : 0.3f, Mathf.Infinity, Time.deltaTime);
        }

        _camTf.SetPositionAndRotation(pos, rot);
        SetFov(_fov);
    }

    private void ShotPose(int shot, out Vector3 pos, out Vector3 look, out float fov)
    {
        Vector3 up = Vector3.up;
        switch (shot)
        {
            case 0:
            {
                float u = Mathf.Clamp01(_t / TRise);
                pos = _T + _F * Mathf.Lerp(2.8f, 2.3f, u) + _R * Mathf.Lerp(1f, 0.8f, u) + up * Mathf.Lerp(1.3f, 1.15f, u);
                look = Chest();
                fov = 50f;
                break;
            }
            case 1:
            {
                float u = Mathf.Clamp01((_t - TRise) / (TStare - TRise));
                pos = _T + _F * Mathf.Lerp(4f, 3.5f, u) + _R * Mathf.Lerp(-1.4f, -1f, u) + up * Mathf.Lerp(1f, 1.4f, u);
                look = Head();
                fov = 50f;
                break;
            }
            case 2:
            {
                float u = Mathf.Clamp01((_t - TStare) / (TScream - TStare));
                Vector3 face = Head() + up * 0.1f;
                Vector3 toEye = PlayerEye() - face;
                Vector3 dir = toEye.sqrMagnitude > 0.01f ? toEye.normalized : _F;
                pos = face + dir * Mathf.Lerp(1.1f, 0.9f, u);
                look = face;
                fov = 36f;
                break;
            }
            default:
            {
                float u = Mathf.Clamp01((_t - TScream) / (TReturn - TScream));
                pos = _T + _F * Mathf.Lerp(6.5f, 7f, u) + _R * 1.2f + up * Mathf.Lerp(2.2f, 2.4f, u);
                look = Head() - up * 0.4f;
                fov = 58f;
                break;
            }
        }
    }

    // กันกล้องทะลุพื้น / กำแพง: ดึงเข้าหาตัวตานีถ้ามีอะไรบัง แล้วยกขึ้นถ้าต่ำกว่าพื้น
    private Vector3 SafeCamera(Vector3 pos, Vector3 look)
    {
        Vector3 d = pos - look;
        float dist = d.magnitude;
        if (dist > 0.05f)
        {
            Vector3 dir = d / dist;
            RaycastHit[] hits = Physics.SphereCastAll(look, 0.25f, dir, dist, _groundMask, QueryTriggerInteraction.Ignore);
            if (Closest(hits, out RaycastHit hit))
                pos = look + dir * Mathf.Max(0.4f, hit.distance - 0.1f);
        }
        return AboveGround(pos, Mathf.Max(pos.y, look.y));
    }

    private Vector3 AboveGround(Vector3 pos, float probeFrom)
    {
        float ground = GroundY(pos, probeFrom + 1f, float.NegativeInfinity);
        if (pos.y < ground + 0.45f)
            pos.y = ground + 0.45f;
        return pos;
    }

    // ===== จอดำ / แถบดำ / ป้ายข้าม =====

    private void BuildOverlay()
    {
        if (_overlay != null)
            Destroy(_overlay);

        _overlay = new GameObject("Tanee Phase2 Overlay", typeof(RectTransform));
        _overlay.transform.SetParent(transform, false);
        Canvas canvas = _overlay.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = _overlay.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _topBar = NewImage("Top Bar", _overlay.transform, Color.black).rectTransform;
        _bottomBar = NewImage("Bottom Bar", _overlay.transform, Color.black).rectTransform;
        _fade = NewImage("Fade", _overlay.transform, new Color(0f, 0f, 0f, 0f));
        SetAnchors(_fade.rectTransform, Vector2.zero, Vector2.one);

        RectTransform skip = NewRect("Skip", _overlay.transform);
        skip.anchorMin = skip.anchorMax = new Vector2(1f, 0f);
        skip.pivot = new Vector2(1f, 0f);
        skip.anchoredPosition = new Vector2(-70f, 42f);
        skip.sizeDelta = new Vector2(420f, 56f);
        _skipGroup = skip.gameObject.AddComponent<CanvasGroup>();
        _skipGroup.alpha = 0f;
        _skipGroup.interactable = false;
        _skipGroup.blocksRaycasts = false;

        RectTransform label = NewRect("Label", skip);
        SetAnchors(label, new Vector2(0f, 0.2f), Vector2.one);
        TextMeshProUGUI text = label.gameObject.AddComponent<TextMeshProUGUI>();
        if (_font != null)
            text.font = _font;
        text.text = "ค้าง <b>SPACE</b> เพื่อข้าม";
        text.fontSize = 28f;
        text.color = new Color(1f, 1f, 1f, 0.9f);
        text.alignment = TextAlignmentOptions.MidlineRight;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;

        Image track = NewImage("Track", skip, new Color(1f, 1f, 1f, 0.2f));
        BottomLine(track.rectTransform, 1f);
        _skipFill = NewImage("Fill", skip, Color.white).rectTransform;
        BottomLine(_skipFill, 0f);

        _bar = 0f;
        UpdateBars();
    }

    private void UpdateOverlay()
    {
        if (_overlay == null)
            return;

        float dt = Time.unscaledDeltaTime;
        bool active = _stage == Stage.FadeOut || (_stage == Stage.Cinematic && _t < TReturn);
        _bar = Mathf.MoveTowards(_bar, active ? BarSize : 0f, dt * BarSize / 0.45f);
        UpdateBars();

        if (_stage == Stage.FadeOut)
            _fadeAlpha = Mathf.Clamp01(_stageTimer / FadeOutTime);
        else if (_stage == Stage.Cinematic && _t < FadeInTime)
            _fadeAlpha = 1f - Mathf.Clamp01(_t / FadeInTime);
        else
            _fadeAlpha = Mathf.MoveTowards(_fadeAlpha, 0f, dt / 0.35f);
        Color c = _fade.color;
        c.a = _fadeAlpha;
        _fade.color = c;

        bool showSkip = _canSkip && _stage == Stage.Cinematic && _t > 0.5f && _t < TReturn;
        _skipGroup.alpha = Mathf.MoveTowards(_skipGroup.alpha, showSkip ? 1f : 0f, dt / 0.25f);
        BottomLine(_skipFill, Mathf.Clamp01(_skipHold / _skipHoldTime));

        if (!active && _stage != Stage.Cinematic && _bar <= 0f && _fadeAlpha <= 0f && _skipGroup.alpha <= 0f)
        {
            Destroy(_overlay);
            _overlay = null;
        }
    }

    private void UpdateBars()
    {
        _topBar.anchorMin = new Vector2(0f, 1f - _bar);
        _topBar.anchorMax = Vector2.one;
        _bottomBar.anchorMin = Vector2.zero;
        _bottomBar.anchorMax = new Vector2(1f, _bar);
        _topBar.offsetMin = _topBar.offsetMax = Vector2.zero;
        _bottomBar.offsetMin = _bottomBar.offsetMax = Vector2.zero;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static Image NewImage(string name, Transform parent, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        Image image = rt.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void SetAnchors(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static void BottomLine(RectTransform rt, float fill)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = new Vector2(fill, 0f);
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(0f, 4f);
    }

    // ===== ช่วยคำนวณ =====

    private bool Cross(float time) => _prevT < time && _t >= time;

    private void CrossFade(int hash, float duration)
    {
        if (_animator != null && _animator.HasState(0, hash))
            _animator.CrossFadeInFixedTime(hash, duration, 0, 0f);
    }

    private float GroundY(Vector3 pos, float fromY, float fallback)
    {
        Vector3 origin = new Vector3(pos.x, fromY, pos.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 30f, _groundMask, QueryTriggerInteraction.Ignore);
        return Closest(hits, out RaycastHit hit) ? hit.point.y : fallback;
    }

    // ข้ามคอลไลเดอร์ของตานี ผู้เล่น และผีตัวอื่น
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

    private static float SmoothRange(float a, float b, float t) => Smooth01((t - a) / (b - a));

    private static float NormalizeAngle(float a)
    {
        a %= 360f;
        if (a > 180f) a -= 360f;
        else if (a < -180f) a += 360f;
        return a;
    }
}
