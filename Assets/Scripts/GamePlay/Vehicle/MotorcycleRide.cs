using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;
using Yantra.UI;

// มอไซค์ลับ (ปลดใน Debug ด้วยรหัส 6776) — ยืนข้าง ๆ กด E ขึ้นขี่ / ขี่อยู่กด E ลง
// W เร่ง  S เบรก/ถอย  A D เลี้ยว  Shift บิดเร่ง (เนินชันต้องใช้)  Space ยกล้อ  H บีบแตร
// ชนผีตอนวิ่งเร็วพอ = โดนดาเมจ (ฐาน 2 แรงขึ้นตามความเร็ว + ยกล้อ) ผีทั่วไปกระเด็น / บอสโดนดาเมจอย่างเดียว
// ขี่อยู่: ซ่อนมือ ปิดต่อย / ยิง / เวท / กระเป๋า — ลงรถแล้วคืนให้หมด
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(CharacterController))]
public class MotorcycleRide : MonoBehaviour
{
    public static MotorcycleRide Current { get; private set; }

    [Header("ชิ้นส่วน")]
    [Tooltip("จุดหมุนของตัวรถ — อยู่ตรงล้อหลังแตะพื้น (ยกล้อจะหมุนรอบจุดนี้)")]
    [SerializeField] private Transform _visual;
    [Tooltip("ตำแหน่งตาคนขี่ — กล้องจะอยู่ตรงนี้")]
    [SerializeField] private Transform _riderEye;
    [Tooltip("ระยะล้อหน้า-ล้อหลัง (เมตร)")]
    [SerializeField, Min(0.2f)] private float _wheelBase = 1.44f;

    [Header("ขึ้นรถ")]
    [SerializeField, Min(0.5f)] private float _mountDistance = 2.2f;

    [Header("ความเร็ว (เมตร/วินาที)")]
    [SerializeField, Min(0.1f)] private float _maxSpeed = 15f;
    [SerializeField, Min(0.1f)] private float _boostMaxSpeed = 24f;
    [SerializeField, Min(0.1f)] private float _reverseMaxSpeed = 3.5f;
    [SerializeField, Min(0f)] private float _acceleration = 6f;
    [SerializeField, Min(0f)] private float _boostAcceleration = 13f;
    [SerializeField, Min(0f)] private float _brake = 14f;
    [SerializeField, Min(0f)] private float _coastDrag = 2f;
    [Tooltip("แรงถ่วงตอนขึ้นเนิน (เท่าของแรงโน้มถ่วง) — มากขึ้น = เนินชันต้องกด Shift ถึงจะขึ้น")]
    [SerializeField, Min(0f)] private float _slopeResistance = 1.2f;
    [SerializeField, Min(0f)] private float _gravity = 20f;

    [Header("เลี้ยว")]
    [Tooltip("องศาต่อวินาที ตอนเลี้ยวสุด")]
    [SerializeField, Min(0f)] private float _turnRate = 100f;
    [Tooltip("วิ่งเร็วสุดแล้วเลี้ยวได้เหลือกี่เท่า")]
    [SerializeField, Range(0.1f, 1f)] private float _highSpeedTurn = 0.5f;
    [SerializeField, Range(0f, 45f)] private float _maxLean = 18f;

    [Header("ยกล้อ")]
    [SerializeField, Range(0f, 70f)] private float _wheelieAngle = 32f;
    [SerializeField, Min(1f)] private float _wheelieRaiseSpeed = 110f;
    [SerializeField, Min(1f)] private float _wheelieFallGravity = 420f;

    [Header("ชนผี")]
    [SerializeField] private LayerMask _ghostLayers = 1 << 7;
    [Tooltip("ต้องวิ่งเร็วกว่านี้ถึงชนแล้วโดน")]
    [SerializeField, Min(0f), FormerlySerializedAs("_killSpeed")] private float _hitSpeed = 4f;
    [Tooltip("ดาเมจฐานตอนชนที่ความเร็วต่ำสุด")]
    [SerializeField, Min(0f)] private float _hitDamage = 2f;
    [Tooltip("วิ่งเร็วสุด (บิดเร่ง) ดาเมจคูณเท่านี้")]
    [SerializeField, Min(1f)] private float _topSpeedDamage = 2.5f;
    [Tooltip("ยกล้อสุด ดาเมจคูณเพิ่มอีกเท่านี้")]
    [SerializeField, Min(1f)] private float _wheelieDamage = 1.5f;
    [Tooltip("แรงกระเด็นของผีทั่วไป (ความเร็วต่ำ - สูงสุด) — บอส / ผีที่ไม่มี knockback โดนดาเมจอย่างเดียว")]
    [SerializeField] private Vector2 _knockbackPower = new Vector2(8f, 18f);
    [Tooltip("กระเด็นขึ้นฟ้าแค่ไหน (0 = ไถไปกับพื้น)")]
    [SerializeField, Range(0f, 1.5f)] private float _knockbackLift = 0.6f;
    [Tooltip("ชนตัวเดิมซ้ำได้อีกทีหลังกี่วินาที")]
    [SerializeField, Min(0.1f)] private float _hitCooldown = 0.6f;
    [Tooltip("ชนบอสแล้วรถเด้งถอยหลัง (ความเร็วคูณติดลบเท่านี้)")]
    [SerializeField, Range(0f, 1f)] private float _bossBounce = 0.3f;
    [Tooltip("ชนแล้วความเร็วเหลือกี่เท่า")]
    [SerializeField, Range(0f, 1f)] private float _hitSlowdown = 0.85f;
    [SerializeField, Min(0f)] private float _hitShake = 0.35f;
    [SerializeField] private SoundID _hitSound;

    [Header("พื้น")]
    [SerializeField] private LayerMask _groundLayers = ~((1 << 2) | (1 << 5) | (1 << 6) | (1 << 7) | (1 << 10) | (1 << 12));

    [Header("เสียง")]
    [SerializeField] private SoundID _engineSound;
    [SerializeField] private SoundID _hornSound;
    [SerializeField, Min(0.1f)] private float _idlePitch = 0.8f;
    [SerializeField, Min(0.1f)] private float _topPitch = 2.3f;

    [Header("ปุ่ม")]
    [SerializeField] private Key _mountKey = Key.E;
    [SerializeField] private Key _boostKey = Key.LeftShift;
    [SerializeField] private Key _wheelieKey = Key.Space;
    [SerializeField] private Key _hornKey = Key.H;

    [Header("ปิดตอนขี่ (ชื่อปุ่มใน InputSystem_Actions)")]
    [SerializeField] private string[] _blockedActions =
    {
        "Attack", "Aim", "Spell", "Effect", "Block", "EquipGun", "Shot",
        "Reload", "Jump", "DrawYant", "Inventory", "Rotate", "Sprint", "Interact",
    };

    [Header("ป้ายบอกปุ่ม")]
    [SerializeField] private TMP_FontAsset _font;
    [SerializeField] private string _mountText = "[E] Ride";
    [SerializeField] private string _ridingText = "W Gas    S Brake    A/D Steer    Shift Boost    Space Wheelie    H Horn    E Get off";
    [SerializeField, Min(0f)] private float _hintTime = 6f;

    private CharacterController _cc;
    private bool _riding;
    private float _speed;
    private float _verticalSpeed;
    private float _groundPitch;
    private float _visualY;
    private bool _hasVisualY;
    private float _wheelie;
    private float _wheelieVelocity;
    private float _lean;
    private float _enginePitch = 1f;
    private float _mountTime;
    private float _dismountTime = -10f;
    private float _lastYaw;
    private float _nextRefresh;
    private float _nextPlayerSearch;

    private PlayerLocomotion _player;
    private CharacterController _playerController;
    private bool _playerControllerWasEnabled;
    private PairedAnimationPlayer _pairedPlayer;
    private PairedAnimationActor _pairedActor;
    private PlayerCameraController _camera;
    private Health _playerHealth;
    private PlayerInventory _inventory;
    private Vector3 _eyeOffset;
    private DebugPanel _debugPanel;

    private readonly List<Renderer> _hiddenRenderers = new List<Renderer>();
    private readonly List<InputAction> _disabledActions = new List<InputAction>();
    private readonly List<InputAction> _enabledScratch = new List<InputAction>();
    private readonly HashSet<string> _blockedNames = new HashSet<string>();
    private readonly Collider[] _overlap = new Collider[16];
    private readonly Dictionary<Health, float> _nextHitTime = new Dictionary<Health, float>();
    private readonly RaycastHit[] _rayHits = new RaycastHit[8];

    private SFXHandle _engine;
    private SFXHandle _horn;

    private CanvasGroup _promptGroup;
    private TextMeshProUGUI _promptText;

    public bool IsRiding => _riding;

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        foreach (string actionName in _blockedActions)
        {
            if (!string.IsNullOrEmpty(actionName))
                _blockedNames.Add(actionName);
        }
        BuildPrompt();
    }

    private void OnEnable() => Current = this;

    private void OnDisable()
    {
        if (_riding)
            Dismount(true, true);
        if (Current == this)
            Current = null;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        bool blocked = InputBlocked();

        float throttle = 0f, steer = 0f;
        bool boost = false, wheelie = false;

        if (_riding)
        {
            if (_player == null || (_playerHealth != null && _playerHealth.IsDead))
            {
                Dismount(false, false);
            }
            else if (InPairedAnimation(_player))
            {
                // โดนผีจับ / ท่าคู่เริ่ม — ปล่อยตัวให้ท่าคุมเอง ไม่งั้นตัวติดรถ + กด E ดิ้นไม่ได้
                Dismount(false, true);
            }
            else
            {
                if (!blocked)
                    ReadDriveInput(out throttle, out steer, out boost, out wheelie);

                if (!blocked && Time.time > _mountTime + 0.2f && MountPressed())
                {
                    Dismount(true, true);
                }
                else
                {
                    if (!blocked && HornPressed())
                        Honk();
                    if (Time.time >= _nextRefresh)
                    {
                        _nextRefresh = Time.time + 0.25f;
                        HideArms();
                        BlockActions();
                    }
                }
            }
        }

        if (dt > 0f)
        {
            Drive(dt, throttle, steer, boost, wheelie);
            UpdateVisual(dt, steer);
            if (_riding)
            {
                HitGhosts(dt);
                UpdateEngine(dt, throttle, boost);
                PlacePlayer();
            }
        }

        UpdatePrompt(blocked);
    }

    private void LateUpdate()
    {
        if (!_riding)
            return;

        PlacePlayer();

        float yaw = transform.eulerAngles.y;
        float delta = Mathf.DeltaAngle(_lastYaw, yaw);
        _lastYaw = yaw;

        if (_camera == null)
            return;
        if (Mathf.Abs(delta) > 0.0001f && !_camera.IsLookLocked && !_camera.IsForcedLooking)
        {
            Vector2 look = _camera.CameraRotation;
            _camera.SetLookRotation(Quaternion.Euler(look.y, look.x + delta, 0f));
        }
        _camera.SnapPositionToEye();
    }

    // ---------- ขับ ----------

    private void Drive(float dt, float throttle, float steer, bool boost, bool wheelie)
    {
        bool grounded = _cc.isGrounded;
        float top = boost ? _boostMaxSpeed : _maxSpeed;

        if (grounded)
        {
            float accel = 0f;
            if (throttle > 0.05f)
            {
                if (_speed < -0.1f)
                    accel = _brake * throttle;
                else
                    accel = (boost ? _boostAcceleration : _acceleration) * throttle * Mathf.Clamp01(1f - _speed / top);
            }
            else if (throttle < -0.05f)
            {
                if (_speed > 0.1f)
                    accel = _brake * throttle;
                else
                    accel = _acceleration * 0.6f * throttle * Mathf.Clamp01(1f + _speed / _reverseMaxSpeed);
            }
            _speed += accel * dt;

            bool idle = Mathf.Abs(throttle) < 0.05f;
            bool parked = idle && Mathf.Abs(_speed) < 0.6f && Mathf.Abs(_groundPitch) < 28f;
            if (parked)
                _speed = Mathf.MoveTowards(_speed, 0f, _brake * dt);
            else
                _speed -= 9.81f * Mathf.Sin(_groundPitch * Mathf.Deg2Rad) * _slopeResistance * dt;

            if (idle)
                _speed = Mathf.MoveTowards(_speed, 0f, _coastDrag * dt);
            if (_speed > top)
                _speed = Mathf.MoveTowards(_speed, top, 6f * dt);
        }

        float speed01 = Mathf.Clamp01(Mathf.Abs(_speed) / _boostMaxSpeed);
        float steerFactor = Mathf.Clamp01(Mathf.Abs(_speed) / 3.5f) * Mathf.Lerp(1f, _highSpeedTurn, speed01);
        if (!grounded)
            steerFactor *= 0.3f;
        if (_wheelie > 10f)
            steerFactor *= 0.5f;
        float direction = _speed < -0.05f ? -1f : 1f;
        transform.Rotate(0f, steer * _turnRate * steerFactor * direction * dt, 0f, Space.World);

        if (grounded && _verticalSpeed < 0f)
            _verticalSpeed = -2f;
        else
            _verticalSpeed -= _gravity * dt;

        Vector3 forward = transform.forward;
        Vector3 before = transform.position;
        CollisionFlags flags = _cc.Move(forward * (_speed * dt) + Vector3.up * (_verticalSpeed * dt));

        // ลงเนินเร็ว ๆ อย่าให้ลอย — ดูดลงพื้นถ้าพื้นอยู่ใกล้ ๆ
        if (grounded && !_cc.isGrounded && _verticalSpeed <= 0f
            && GroundRay(transform.position + Vector3.up * 0.1f, 0.7f, out RaycastHit snap))
        {
            _cc.Move(Vector3.down * (snap.distance - 0.08f));
        }

        if ((flags & CollisionFlags.Sides) != 0)
        {
            float actual = Vector3.Dot(transform.position - before, forward) / dt;
            if (Mathf.Abs(actual) < Mathf.Abs(_speed))
                _speed = actual;
        }

        if (_riding && wheelie && grounded && (_speed > 0.5f || throttle > 0.3f))
        {
            _wheelie = Mathf.MoveTowards(_wheelie, _wheelieAngle, _wheelieRaiseSpeed * dt);
            _wheelieVelocity = 0f;
        }
        else if (_wheelie > 0f || _wheelieVelocity < 0f)
        {
            _wheelieVelocity += _wheelieFallGravity * dt;
            _wheelie -= _wheelieVelocity * dt;
            if (_wheelie <= 0f)
            {
                _wheelie = 0f;
                if (_wheelieVelocity > 80f)
                {
                    _wheelieVelocity = -_wheelieVelocity * 0.25f;
                    if (_riding && CameraShaker.Instance != null)
                        CameraShaker.Instance.AddTrauma(0.15f);
                }
                else
                {
                    _wheelieVelocity = 0f;
                }
            }
        }
    }

    private void UpdateVisual(float dt, float steer)
    {
        if (_visual == null)
            return;

        Vector3 forward = transform.forward;
        Vector3 half = forward * (_wheelBase * 0.5f);
        Vector3 up = Vector3.up * 1f;
        bool front = GroundRay(transform.position + half + up, 2f, out RaycastHit frontHit);
        bool rear = GroundRay(transform.position - half + up, 2f, out RaycastHit rearHit);

        float targetY = transform.position.y - _cc.skinWidth;
        if (_cc.isGrounded && front && rear)
        {
            float pitch = Mathf.Atan2(frontHit.point.y - rearHit.point.y, _wheelBase) * Mathf.Rad2Deg;
            _groundPitch = Mathf.Lerp(_groundPitch, Mathf.Clamp(pitch, -45f, 45f), 1f - Mathf.Exp(-12f * dt));
            targetY = rearHit.point.y;
        }
        else if (_cc.isGrounded && rear)
        {
            targetY = rearHit.point.y;
        }

        _visualY = _hasVisualY ? Mathf.Lerp(_visualY, targetY, 1f - Mathf.Exp(-25f * dt)) : targetY;
        _hasVisualY = true;

        float speed01 = Mathf.Clamp01(Mathf.Abs(_speed) / 8f);
        _lean = Mathf.Lerp(_lean, -steer * speed01 * _maxLean, 1f - Mathf.Exp(-6f * dt));

        float wobble = _wheelie > 5f ? Mathf.Sin(Time.time * 7f) * 1.5f : 0f;
        Vector3 pivot = transform.position - half;
        pivot.y = _visualY;
        _visual.SetPositionAndRotation(pivot,
            Quaternion.Euler(-(_groundPitch + _wheelie + wobble), transform.eulerAngles.y, _lean));
    }

    // ---------- ชนผี ----------

    private void HitGhosts(float dt)
    {
        float speed = Mathf.Abs(_speed);
        if (speed < _hitSpeed)
            return;

        Vector3 forward = transform.forward * Mathf.Sign(_speed);
        Vector3 center = transform.position + Vector3.up * 0.7f + forward * (_wheelBase * 0.45f);
        Vector3 halfSize = new Vector3(0.55f, 0.75f, _wheelBase * 0.5f + speed * dt);
        int count = Physics.OverlapBoxNonAlloc(center, halfSize, _overlap, transform.rotation, _ghostLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            Health ghost = _overlap[i].GetComponentInParent<Health>();
            if (ghost == null || ghost.IsDead || ghost == _playerHealth)
                continue;
            if (_nextHitTime.TryGetValue(ghost, out float next) && Time.time < next)
                continue;
            _nextHitTime[ghost] = Time.time + _hitCooldown;

            float speed01 = Mathf.InverseLerp(_hitSpeed, _boostMaxSpeed, speed);
            float wheelie01 = _wheelieAngle > 0f ? Mathf.Clamp01(_wheelie / _wheelieAngle) : 0f;
            float damage = _hitDamage * Mathf.Lerp(1f, _topSpeedDamage, speed01) * Mathf.Lerp(1f, _wheelieDamage, wheelie01);
            ghost.TakeDamage(damage);

            // ผีทั่วไปมีตัวรับ knockback / บอสกับนาคไม่มี = โดนดาเมจอย่างเดียว
            IKnockbackReceiver receiver = ghost.GetComponentInParent<IKnockbackReceiver>();
            if (receiver != null)
            {
                Vector3 push = Vector3.ProjectOnPlane(forward, Vector3.up).normalized + Vector3.up * _knockbackLift;
                float power = Mathf.Lerp(_knockbackPower.x, _knockbackPower.y, speed01) * Mathf.Lerp(1f, 1.3f, wheelie01);
                receiver.ApplyKnockback(push, new KnockbackParameters { Power = power });
                foreach (Collider c in ghost.GetComponentsInChildren<Collider>())
                    Physics.IgnoreCollision(_cc, c, true);
                _speed *= _hitSlowdown;
            }
            else
            {
                _speed = -_speed * _bossBounce;
            }

            if (_hitSound != null && SoundManager.Instance != null)
                SoundManager.Instance.PlaySFX(_hitSound, ghost.transform.position);
            if (CameraShaker.Instance != null)
                CameraShaker.Instance.AddTrauma(_hitShake * Mathf.Lerp(0.6f, 1.4f, speed01));
        }
    }

    // ---------- ขึ้น / ลง ----------

    private void Mount(PlayerLocomotion player)
    {
        _player = player;
        Transform root = player.transform.root;
        _playerController = player.GetComponent<CharacterController>();
        _playerHealth = player.GetComponent<Health>();
        _inventory = root.GetComponentInChildren<PlayerInventory>(true);
        _camera = root.GetComponentInChildren<PlayerCameraController>(true);
        if (_camera == null)
            _camera = FindAnyObjectByType<PlayerCameraController>();

        Transform eye = player.transform.Find("CameraPivot");
        Vector3 eyeWorld = eye != null ? eye.position : (_camera != null ? _camera.transform.position : player.transform.position + Vector3.up * 1.6f);
        _eyeOffset = Quaternion.Inverse(player.transform.rotation) * (eyeWorld - player.transform.position);

        _pairedPlayer = root.GetComponentInChildren<PairedAnimationPlayer>(true);
        _pairedActor = player.GetComponent<PairedAnimationActor>();

        // ไม่เปลี่ยน Move Mode — ท่าคู่ (โดนจับ) จำค่าไว้แล้วคืนให้ตอนจบ ถ้าเราเปลี่ยนไว้มันจะคืนผิด เดินไม่ได้
        player.LockLocomotion(this);

        if (_playerController != null)
        {
            _playerControllerWasEnabled = _playerController.enabled;
            _playerController.enabled = false;
        }

        if (_inventory != null)
            _inventory.AddOpenBlocker(this);
        InventoryUI inventoryUI = FindAnyObjectByType<InventoryUI>();
        if (inventoryUI != null && inventoryUI.IsOpen)
            inventoryUI.SetOpen(false);

        _riding = true;
        _mountTime = Time.time;
        _lastYaw = transform.eulerAngles.y;
        HideArms();
        BlockActions();

        if (_camera != null && !_camera.IsLookLocked)
            _camera.SetLookRotation(Quaternion.Euler(_camera.CameraRotation.y, transform.eulerAngles.y, 0f));

        if (_engineSound != null && SoundManager.Instance != null)
            _engine = SoundManager.Instance.PlayLoopSFXForeverAttached(_engineSound, transform);
        _enginePitch = _idlePitch;

        PlacePlayer();
        Debug.Log("[Motorcycle] ขึ้นขี่", this);
    }

    // placeBeside = วางตัวลงข้างรถ / restoreController = เปิดตัวชนผู้เล่นคืน (ตายอยู่ไม่ต้อง)
    private void Dismount(bool placeBeside, bool restoreController)
    {
        _riding = false;
        _dismountTime = Time.time;

        if (_player != null)
        {
            if (placeBeside)
            {
                Quaternion rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                _player.transform.SetPositionAndRotation(FindExitPoint(), rotation);
            }
            if (restoreController && _playerController != null)
            {
                _playerController.enabled = _playerControllerWasEnabled;
                Physics.SyncTransforms();
            }
            _player.UnlockLocomotion(this);
        }

        if (_inventory != null)
            _inventory.RemoveOpenBlocker(this);

        ShowArms();
        RestoreActions();

        _engine.FadeOutAndStop(0.4f);
        _engine = SFXHandle.None;

        _player = null;
        _playerController = null;
        _playerHealth = null;
        _inventory = null;
        _camera = null;
        _pairedPlayer = null;
        _pairedActor = null;
        Debug.Log("[Motorcycle] ลงรถ", this);
    }

    private void PlacePlayer()
    {
        if (_player == null || _riderEye == null)
            return;
        Quaternion rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        _player.transform.SetPositionAndRotation(_riderEye.position - rotation * _eyeOffset, rotation);
    }

    // ลงข้างขวา → ซ้าย → ข้างหลัง → ข้างหน้า เอาที่แรกที่ว่าง
    private Vector3 FindExitPoint()
    {
        float radius = _playerController != null ? _playerController.radius : 0.3f;
        float height = _playerController != null ? _playerController.height : 1.7f;
        Vector3[] offsets =
        {
            new Vector3(1.1f, 0f, -0.2f),
            new Vector3(-1.1f, 0f, -0.2f),
            new Vector3(0f, 0f, -(_wheelBase * 0.5f + 0.9f)),
            new Vector3(0f, 0f, _wheelBase * 0.5f + 0.9f),
        };

        foreach (Vector3 offset in offsets)
        {
            Vector3 point = transform.TransformPoint(offset);
            if (!GroundRay(point + Vector3.up * 1.5f, 3.5f, out RaycastHit ground))
                continue;

            Vector3 feet = ground.point + Vector3.up * 0.05f;
            Vector3 bottom = feet + Vector3.up * (radius + 0.05f);
            Vector3 top = feet + Vector3.up * Mathf.Max(radius + 0.05f, height - radius);
            if (!Physics.CheckCapsule(bottom, top, radius, _groundLayers | _ghostLayers, QueryTriggerInteraction.Ignore))
                return feet;
        }

        return transform.position + Vector3.up * 0.2f;
    }

    // ---------- ปิดมือ / ปุ่ม ----------

    private void HideArms()
    {
        if (_camera == null)
            return;
        foreach (Renderer r in _camera.GetComponentsInChildren<Renderer>(true))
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
        {
            if (r != null)
                r.enabled = true;
        }
        _hiddenRenderers.Clear();
    }

    // ระบบอื่นเปิดปุ่มกลับมาเอง (เช่น ปิดหน้า Pause) — เช็คซ้ำเรื่อย ๆ ระหว่างขี่
    private void BlockActions()
    {
        _enabledScratch.Clear();
        InputSystem.ListEnabledActions(_enabledScratch);
        foreach (InputAction action in _enabledScratch)
        {
            if (action.actionMap == null || action.actionMap.name != "Player" || !_blockedNames.Contains(action.name))
                continue;
            action.Disable();
            if (!_disabledActions.Contains(action))
                _disabledActions.Add(action);
        }
    }

    private void RestoreActions()
    {
        foreach (InputAction action in _disabledActions)
        {
            // ตัว Input ถูกทิ้งไปแล้ว (เปลี่ยนฉาก) — ข้าม
            try { action?.Enable(); }
            catch (System.Exception) { }
        }
        _disabledActions.Clear();
    }

    // ---------- ปุ่ม ----------

    private bool InputBlocked()
    {
        if (Time.timeScale <= 0f)
            return true;
        if (PauseController.Instance != null && PauseController.Instance.IsPaused)
            return true;
        if (UIManager.Instance != null && UIManager.Instance.HasAnyOpen)
            return true;
        if (_debugPanel == null)
            _debugPanel = FindAnyObjectByType<DebugPanel>();
        return _debugPanel != null && _debugPanel.IsOpen;
    }

    private void ReadDriveInput(out float throttle, out float steer, out bool boost, out bool wheelie)
    {
        throttle = 0f;
        steer = 0f;
        boost = false;
        wheelie = false;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steer += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steer -= 1f;
            boost |= kb[_boostKey].isPressed;
            wheelie |= kb[_wheelieKey].isPressed;
        }

        Gamepad pad = Gamepad.current;
        if (pad != null)
        {
            Vector2 stick = pad.leftStick.ReadValue();
            throttle += pad.rightTrigger.ReadValue() - pad.leftTrigger.ReadValue();
            if (Mathf.Abs(stick.y) > 0.3f)
                throttle += stick.y;
            steer += stick.x;
            boost |= pad.leftStickButton.isPressed || pad.buttonEast.isPressed;
            wheelie |= pad.buttonSouth.isPressed;
        }

        throttle = Mathf.Clamp(throttle, -1f, 1f);
        steer = Mathf.Clamp(steer, -1f, 1f);
    }

    private bool MountPressed()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        return (kb != null && kb[_mountKey].wasPressedThisFrame)
            || (pad != null && pad.buttonNorth.wasPressedThisFrame);
    }

    private bool HornPressed()
    {
        Keyboard kb = Keyboard.current;
        Gamepad pad = Gamepad.current;
        return (kb != null && kb[_hornKey].wasPressedThisFrame)
            || (pad != null && pad.buttonWest.wasPressedThisFrame);
    }

    private void Honk()
    {
        if (_hornSound == null || SoundManager.Instance == null)
            return;
        _horn.Stop();
        _horn = SoundManager.Instance.PlaySFXAttachedTracked(_hornSound, transform, out _);
    }

    private void UpdateEngine(float dt, float throttle, bool boost)
    {
        float speed01 = Mathf.Clamp01(Mathf.Abs(_speed) / _boostMaxSpeed);
        float pitch = Mathf.Lerp(_idlePitch, _topPitch, speed01) + Mathf.Max(0f, throttle) * 0.12f + (boost ? 0.1f : 0f);
        if (!_cc.isGrounded)
            pitch += 0.25f * Mathf.Max(0f, throttle);

        float sinceMount = Time.time - _mountTime;
        if (sinceMount < 0.8f)
            pitch += Mathf.Sin(sinceMount / 0.8f * Mathf.PI) * 0.9f;

        _enginePitch = Mathf.Lerp(_enginePitch, pitch, 1f - Mathf.Exp(-8f * dt));
        _engine.SetPitchMultiplier(_enginePitch);
        _engine.SetVolumeMultiplier(Mathf.Lerp(0.55f, 1f, Mathf.Max(0f, throttle) * 0.6f + speed01 * 0.4f));
    }

    // ---------- ป้ายบอกปุ่ม ----------

    private void UpdatePrompt(bool blocked)
    {
        if (_promptGroup == null)
            return;

        string text = null;
        if (_riding)
        {
            if (Time.time < _mountTime + _hintTime)
                text = _ridingText;
        }
        else if (!blocked && Time.time > _dismountTime + 0.4f)
        {
            PlayerLocomotion player = FindPlayer();
            if (CanMount(player))
            {
                text = _mountText;
                if (MountPressed())
                {
                    Mount(player);
                    text = _ridingText;
                }
            }
        }

        if (text != null)
            _promptText.text = text;
        float fade = _riding && Time.time > _mountTime + _hintTime - 1f ? Mathf.Clamp01(_mountTime + _hintTime - Time.time) : 1f;
        _promptGroup.alpha = text != null && !blocked ? fade : 0f;
    }

    private bool CanMount(PlayerLocomotion player)
    {
        if (player == null || player.IsMovementLocked || InPairedAnimation(player))
            return false;

        Health health = player.GetComponent<Health>();
        if (health != null && health.IsDead)
            return false;

        Vector3 toBike = transform.position - player.transform.position;
        toBike.y = 0f;
        if (toBike.magnitude > _mountDistance)
            return false;

        Camera cam = Camera.main;
        if (cam == null)
            return true;
        Vector3 look = (transform.position + Vector3.up * 0.7f) - cam.transform.position;
        return Vector3.Dot(cam.transform.forward, look.normalized) > 0.35f;
    }

    private PlayerLocomotion FindPlayer()
    {
        if (_player != null)
            return _player;
        if (Time.time < _nextPlayerSearch)
            return _cachedPlayer;
        _nextPlayerSearch = Time.time + 1f;
        _cachedPlayer = PlayerLookup.Find<PlayerLocomotion>();
        return _cachedPlayer;
    }

    private PlayerLocomotion _cachedPlayer;

    private void BuildPrompt()
    {
        var canvasObject = new GameObject("Motorcycle Prompt", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        _promptGroup = canvasObject.GetComponent<CanvasGroup>();
        _promptGroup.alpha = 0f;
        _promptGroup.interactable = false;
        _promptGroup.blocksRaycasts = false;

        var textObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        var rect = (RectTransform)textObject.transform;
        rect.SetParent(canvasObject.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 170f);
        rect.sizeDelta = new Vector2(1600f, 60f);
        _promptText = textObject.GetComponent<TextMeshProUGUI>();
        if (_font != null)
            _promptText.font = _font;
        _promptText.fontSize = 30f;
        _promptText.alignment = TextAlignmentOptions.Center;
        _promptText.color = Color.white;
        _promptText.raycastTarget = false;
        _promptText.text = _mountText;
    }

    // ---------- ช่วย ----------

    private bool InPairedAnimation(PlayerLocomotion player)
    {
        PairedAnimationActor actor = player == _player && _pairedActor != null ? _pairedActor : player.GetComponent<PairedAnimationActor>();
        if (actor != null && actor.IsBusy)
            return true;
        return _pairedPlayer != null && player == _player && _pairedPlayer.IsPlaying;
    }

    // ยิงลงหาพื้น ข้ามตัวรถเอง / ตัวผู้เล่น / trigger
    private bool GroundRay(Vector3 origin, float distance, out RaycastHit hit)
    {
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, _rayHits, distance, _groundLayers, QueryTriggerInteraction.Ignore);
        hit = default;
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider c = _rayHits[i].collider;
            if (c == _cc || c.transform.IsChildOf(transform))
                continue;
            if (_player != null && c.transform.IsChildOf(_player.transform.root))
                continue;
            if (_rayHits[i].distance < best)
            {
                best = _rayHits[i].distance;
                hit = _rayHits[i];
            }
        }
        return best < float.MaxValue;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, _mountDistance);
        if (_riderEye != null)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(_riderEye.position, 0.08f);
        }
    }
}
