using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Yantra.UI;

// พอเควสนับถึง count ที่สั่ง DissolveVFXPlayer.PlayDissolve (เช่น ผนึกต้นไม้แล้วรากสลาย)
// กล้องจะไปดูรากชุดนั้นจนสลายเสร็จ แล้วค่อยกลับ
//
// Fade Black: จอดำ → ตัดไปมุมราก → จอสว่างเต็ม → รากเริ่มสลาย (เสียงดังตอนนี้) → ดูจนจบ → จอดำ → กลับมาที่ผู้เล่น → จอสว่าง
// Glide:      กล้องเลื่อนไปหาราก → รากเริ่มสลาย → ดูจนจบ → เลื่อนกลับ
// รากจะรอสลายจนกล้องไปถึงก่อน (สั่ง ResetDissolve ไว้ แล้วสั่ง PlayDissolve ใหม่ตอนเห็นราก) ผู้เล่นจะได้เห็นตั้งแต่ต้น
//
// มุมกล้อง: count ไหนใส่ Manual Shots ไว้ = ใช้มุมนั้น / ไม่ใส่ = หาเอง
// (ถอยจากกลางรากมาทางฝั่งที่กล้องอยู่ ยกสูงขึ้น ระยะพอให้เห็นครบ และไม่ทะลุกำแพง)
// ถ้ากล้องกำลังถูก ExamineCameraFocus ถืออยู่ (กำลัง interact ต้นไม้) Examine จะรอ shot นี้จบแล้วพากล้องกลับเอง
public class QuestDissolveRevealShot : MonoBehaviour
{
    public enum TransitionMode { FadeBlack, Glide }
    public enum VoiceTiming { AtRoots, AfterReturn, Immediately }

    [Header("Quest")]
    [SerializeField] QuestState questState;
    [Tooltip("ว่าง = ใช้ตัวที่อยู่ object เดียวกับ Quest State")]
    [SerializeField] QuestObjectiveEventsLite questEvents;

    [Header("Transition")]
    [Tooltip("Fade Black = จอดำแล้วตัดมุม / Glide = กล้องเลื่อนไปเรื่อยๆ")]
    [SerializeField] TransitionMode transition = TransitionMode.FadeBlack;
    [Tooltip("Fade Black: จอค่อยๆ ดำกี่วินาที")]
    [SerializeField, Min(0f)] float fadeOut = 0.35f;
    [Tooltip("Fade Black: ค้างจอดำกี่วินาที")]
    [SerializeField, Min(0f)] float blackHold = 0.2f;
    [Tooltip("Fade Black: จอค่อยๆ สว่างกี่วินาที")]
    [SerializeField, Min(0f)] float fadeIn = 0.4f;

    [Header("Voice")]
    [Tooltip("บทพูด (Subtitle.Play) ที่ count นั้นสั่งไว้ จะพูดตอนไหน\n" +
             "At Roots = จอสว่างที่มุมรากแล้ว (พร้อมรากเริ่มสลาย)\n" +
             "After Return = กลับมาที่ผู้เล่น จอสว่างแล้ว\n" +
             "Immediately = พูดทันทีตอนผนึกเสร็จ (แบบเดิม)")]
    [SerializeField] VoiceTiming voiceTiming = VoiceTiming.AtRoots;

    [Header("Timing")]
    [Tooltip("Glide: กล้องเลื่อนไปหารากกี่วินาที")]
    [SerializeField, Min(0f)] float moveDuration = 0.5f;
    [Tooltip("รากสลายเสร็จแล้ว ค้างดูต่ออีกกี่วินาที")]
    [SerializeField, Min(0f)] float holdAfter = 0.4f;
    [Tooltip("Glide: ใช้ตอนไม่มี Examine ถือกล้องอยู่เท่านั้น — เลื่อนกลับกี่วินาที")]
    [SerializeField, Min(0f)] float returnDuration = 0.6f;

    [Header("Framing")]
    [Tooltip("มุมก้มลงมองราก (องศา)")]
    [SerializeField, Range(0f, 80f)] float elevation = 25f;
    [Tooltip("ขยายกรอบรอบรากกี่เท่า — มาก = ถอยไกล เห็นรอบๆ ด้วย")]
    [SerializeField, Min(1f)] float framePadding = 1.2f;
    [SerializeField, Min(0.5f)] float minDistance = 4f;
    [SerializeField, Min(1f)] float maxDistance = 22f;
    [Tooltip("ชั้นที่กล้องห้ามทะลุ")]
    [SerializeField] LayerMask obstacleMask = ~0;
    [Tooltip("ชนกำแพงแล้วถอยออกมาจากผิวกี่เมตร")]
    [SerializeField, Min(0f)] float wallOffset = 0.4f;

    [System.Serializable]
    public class ManualShot
    {
        [Min(1)] public int count = 1;

        [Tooltip("ใช้ตำแหน่ง + ทิศของ object นี้เป็นมุมกล้อง\n" +
                 "จัดมุมใน Scene View → เลือก object นี้ → Ctrl+Shift+F (GameObject > Align With View)")]
        public Transform cameraPoint;

        [Tooltip("ติ๊ก = ใช้แค่ตำแหน่ง แล้วหันหน้าไปกลางรากเอง")]
        public bool lookAtRoots;
    }

    [Header("มุมกล้องเอง (count ไหนไม่ใส่ = หามุมเอง)")]
    [SerializeField] List<ManualShot> manualShots = new List<ManualShot>();

    [SerializeField] bool logShots = true;

    const int BlackSortingOrder = 32000;   // เท่ากับจอดำของ Taxi — ซ่อนเองตอนเปิดเมนู

    static readonly FieldInfo EventsField =
        typeof(QuestObjectiveEventsLite).GetField("events", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly FieldInfo DelayField =
        typeof(DissolveVFXPlayer).GetField("_delay", BindingFlags.NonPublic | BindingFlags.Instance);
    static readonly FieldInfo DurationField =
        typeof(DissolveVFXPlayer).GetField("_duration", BindingFlags.NonPublic | BindingFlags.Instance);

    readonly List<DissolveVFXPlayer> _targets = new List<DissolveVFXPlayer>();
    readonly List<Subtitle> _subtitles = new List<Subtitle>();
    readonly RaycastHit[] _hits = new RaycastHit[32];
    Subtitle _pendingSubtitle;   // บทพูดที่ถูกหยุดไว้ รอพูดหลัง Fade

    // Seal ที่ Repost เข้าเควสนี้ + สถานะล่าสุด ไว้หาว่าตัวไหนเพิ่งผนึกในเฟรมนี้
    readonly Dictionary<SealSpellInteractAddition, bool> _sealStates = new Dictionary<SealSpellInteractAddition, bool>();

    PlayerCameraController _cam;
    ILocomotionLock _locomotionLock;
    Coroutine _routine;
    bool _ownsCutscene;
    bool _pendingReplay;     // รากถูกพักไว้ ยังไม่ได้สั่งสลายใหม่
    bool _cameraMoved;
    Vector3 _startPos;
    Quaternion _startRot;

    CanvasGroup _black;
    float _blackAlpha;

    private void Awake()
    {
        if (questEvents == null && questState != null)
            questEvents = questState.GetComponent<QuestObjectiveEventsLite>();
    }

    private void Start()
    {
        _sealStates.Clear();
        foreach (var s in FindObjectsByType<SealSpellInteractAddition>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (RepostIndex(s.OnSealed) >= 0 || RepostIndex(s.OnUnsealed) >= 0)
                _sealStates[s] = s.IsSealed;
    }

    private void OnEnable()
    {
        if (questState != null) questState.OnObjectiveUpdate.AddListener(HandleCount);
    }

    private void OnDisable()
    {
        if (questState != null) questState.OnObjectiveUpdate.RemoveListener(HandleCount);
        StopShot();
    }

    private void OnDestroy()
    {
        if (_black != null) Destroy(_black.gameObject);
    }

    // กด + ใน Inspector แล้ว Unity ใส่ count = 0 ให้ (ไม่สนค่าเริ่มต้นในคลาส) — count ในเกมเริ่มที่ 1
    private void OnValidate()
    {
        foreach (var m in manualShots)
            if (m != null && m.count < 1) m.count = 1;
    }

    // QuestState ยิง listener ใน Inspector ก่อน (QuestObjectiveEventsLite สั่งรากสลายแล้ว) แล้วค่อยมาถึงตัวนี้
    // ทั้งหมดอยู่ในเฟรมเดียวกับ OnSealed ก่อนที่ Examine จะจบ interact
    private void HandleCount(int count)
    {
        // เรียกทุกครั้ง สถานะ Seal จะได้ไม่ค้าง
        Subtitle sealLine = FindSealLineAfterRepost();

        if (_routine != null) return;

        CollectTargets(count);
        if (_targets.Count == 0) return;

        _cam = ResolveCamera();
        if (_cam == null)
        {
            Debug.LogWarning($"{nameof(QuestDissolveRevealShot)}: PlayerCameraController not found.", this);
            return;
        }

        Bounds bounds = GetBounds();
        Vector3 endPos;
        Quaternion endRot;

        ManualShot manual = FindManual(count);
        if (manual != null)
        {
            endPos = manual.cameraPoint.position;
            endRot = manual.lookAtRoots
                ? Quaternion.LookRotation(bounds.center - endPos)
                : manual.cameraPoint.rotation;
        }
        else
        {
            endPos = PickCameraPosition(bounds, _cam.transform.position);
            endRot = Quaternion.LookRotation(bounds.center - endPos);
        }

        float watch = GetDissolveTime() + holdAfter;

        if (logShots)
            Debug.Log($"[RevealShot] count {count}: {(manual != null ? $"มุมเอง ({manual.cameraPoint.name})" : "หามุมเอง")} " +
                      $"{transition} ดูราก {_targets.Count} ชิ้น {watch:0.0} วิ " +
                      $"({string.Join(", ", _targets.ConvertAll(t => t.name))})", this);

        // รากเพิ่งถูกสั่งสลาย (ยังอยู่ในช่วง Delay) — พักไว้ก่อน รอกล้องไปถึงแล้วค่อยสั่งใหม่
        foreach (var d in _targets) d.ResetDissolve();
        _pendingReplay = true;

        // บทพูดเพิ่งเริ่มในเฟรมนี้ (เสียงหน่วง 0.25 วิ ยังไม่ทันได้ยิน) — หยุดไว้ แล้วพูดใหม่ตามจังหวะที่ตั้ง
        // บทพูดในเฟรมเดียวกัน ตัวหลังสุดชนะเสมอ (PlaySubtitle ตัดตัวก่อนทิ้ง) — เก็บไว้พูดตัวเดียวเหมือนเดิม
        // ลำดับ: บทของ count (ตอน Repost) → บทที่ Seal สั่งต่อจาก Repost (ถ้ามี จะทับบทของ count)
        _pendingSubtitle = null;
        if (voiceTiming != VoiceTiming.Immediately && SubtitleSystem.Instance != null)
        {
            Subtitle line = sealLine != null ? sealLine
                          : _subtitles.Count > 0 ? _subtitles[_subtitles.Count - 1] : null;
            if (line != null)
            {
                SubtitleSystem.Instance.StopSubtitle();
                _pendingSubtitle = line;

                // บทของ Seal จะเริ่มหลังจากนี้ (ยังอยู่ใน OnSealed) — ไปหยุดมันในเฟรมถัดไป ก่อนเสียงจะออก
                if (sealLine != null) StartCoroutine(StopSealLineNextFrame());
            }
        }

        _routine = StartCoroutine(ShotRoutine(endPos, endRot, watch));
    }

    private IEnumerator StopSealLineNextFrame()
    {
        yield return null;
        if (_pendingSubtitle != null && SubtitleSystem.Instance != null)
            SubtitleSystem.Instance.StopSubtitle();
    }

    private int RepostIndex(UnityEngine.Events.UnityEventBase evt)
    {
        if (evt == null || questState == null) return -1;
        for (int i = 0; i < evt.GetPersistentEventCount(); i++)
            if (evt.GetPersistentTarget(i) == questState && evt.GetPersistentMethodName(i) == nameof(QuestState.Repost))
                return i;
        return -1;
    }

    // หา Seal ที่เพิ่งผนึก/ปลดผนึกในเฟรมนี้ แล้วดูว่าสั่ง Subtitle.Play ต่อจาก Repost ไหม (ตัวสุดท้าย)
    private Subtitle FindSealLineAfterRepost()
    {
        Subtitle result = null;
        var seals = new List<SealSpellInteractAddition>(_sealStates.Keys);
        foreach (var s in seals)
        {
            if (s == null) continue;
            bool now = s.IsSealed;
            if (now == _sealStates[s]) continue;
            _sealStates[s] = now;

            var evt = now ? s.OnSealed : s.OnUnsealed;
            int r = RepostIndex(evt);
            if (r < 0) continue;

            for (int i = r + 1; i < evt.GetPersistentEventCount(); i++)
                if (evt.GetPersistentMethodName(i) == nameof(Subtitle.Play) && evt.GetPersistentTarget(i) is Subtitle sub && sub != null)
                    result = sub;
        }
        return result;
    }

    private IEnumerator ShotRoutine(Vector3 endPos, Quaternion endRot, float watch)
    {
        CameraShotLock.Acquire(this);

        Transform cam = _cam.transform;
        _startPos = cam.position;
        _startRot = cam.rotation;
        _cameraMoved = true;

        // ไม่มีใครถือกล้องอยู่ (เช่น สั่งจาก Debug) = ตัวนี้ล็อกเอง และพากล้องกลับเอง
        _ownsCutscene = !_cam.IsCutsceneMode;
        if (_ownsCutscene)
        {
            _cam.IsCutsceneMode = true;
            _locomotionLock = cam.root.GetComponentInChildren<ILocomotionLock>();
            _locomotionLock?.LockLocomotion(this);
        }

        // ---- ไปหาราก ----
        float watched = 0f;
        if (transition == TransitionMode.FadeBlack)
        {
            yield return FadeTo(1f, fadeOut);
            cam.SetPositionAndRotation(endPos, endRot);
            yield return Wait(blackHold);
            yield return FadeTo(0f, fadeIn);
            // จอสว่างเต็มก่อน แล้วค่อยให้รากเริ่มสลาย เสียงสลาย (On Dissolve Started) จะดังหลัง Fade จบ
            ReplayDissolves();
        }
        else
        {
            yield return Move(cam, _startPos, _startRot, endPos, endRot, moveDuration);
            ReplayDissolves();
        }

        if (voiceTiming == VoiceTiming.AtRoots) ReplaySubtitles();

        // ---- ดูรากสลาย ----
        while (watched < watch)
        {
            watched += Tick();
            yield return null;
        }

        // ---- กลับ ----
        if (transition == TransitionMode.FadeBlack)
        {
            yield return FadeTo(1f, fadeOut);
            cam.SetPositionAndRotation(_startPos, _startRot);
            _cameraMoved = false;

            // ปล่อยกล้องตอนจอยังดำ Examine จะพากล้องกลับหาผู้เล่นใต้จอดำ รอให้เสร็จก่อนค่อยสว่าง
            CameraShotLock.Release(this);
            if (_ownsCutscene)
            {
                ReleaseCutscene();
            }
            else
            {
                float t = 0f;
                while (_cam.IsCutsceneMode && t < 2f)
                {
                    SetBlack(1f);
                    t += Time.unscaledDeltaTime;
                    yield return null;
                }
            }

            yield return Wait(blackHold);
            yield return FadeTo(0f, fadeIn);
        }
        else if (_ownsCutscene)
        {
            yield return Move(cam, endPos, endRot, _startPos, _startRot, returnDuration);
            _cameraMoved = false;
        }
        else
        {
            // Examine เลื่อนกลับเองจากมุมราก
            _cameraMoved = false;
        }

        _routine = null;
        EndShot();
    }

    private void ReplaySubtitles()
    {
        if (_pendingSubtitle == null) return;
        Subtitle line = _pendingSubtitle;
        _pendingSubtitle = null;
        if (SubtitleSystem.Instance != null) line.Play();
    }

    private void ReplayDissolves()
    {
        if (!_pendingReplay) return;
        _pendingReplay = false;
        foreach (var d in _targets)
            if (d != null) d.PlayDissolve();
    }

    private void StopShot()
    {
        if (_routine == null) return;
        StopCoroutine(_routine);
        _routine = null;

        // โดนหยุดกลางทาง: คืนกล้อง และสั่งรากสลายต่อ ไม่งั้นทางจะยังโดนรากขวางอยู่
        if (_cameraMoved && _cam != null)
            _cam.transform.SetPositionAndRotation(_startPos, _startRot);
        ReplayDissolves();
        EndShot();
    }

    // After Return พูดตรงนี้ (กลับมาที่ผู้เล่น จอสว่างแล้ว) / โดนหยุดกลางทางก็พูดให้ ไม่ให้บทหาย
    private void EndShot()
    {
        ReleaseCutscene();
        _cameraMoved = false;
        SetBlack(0f);
        CameraShotLock.Release(this);
        ReplaySubtitles();
    }

    private void ReleaseCutscene()
    {
        if (_ownsCutscene && _cam != null) _cam.IsCutsceneMode = false;
        _locomotionLock?.UnlockLocomotion(this);
        _locomotionLock = null;
        _ownsCutscene = false;
    }

    // ---------- เวลา / จอดำ ----------

    // เปิดเมนู (Pause) = หยุดนับเวลา และซ่อนจอดำไว้ไม่ให้บังเมนู
    private static bool IsMenuOpen()
    {
        UIManager ui = UIManager.Instance;
        return ui != null && ui.HasAnyOpen;
    }

    private static float Tick() => IsMenuOpen() ? 0f : Time.unscaledDeltaTime;

    private IEnumerator Wait(float seconds)
    {
        float t = 0f;
        while (t < seconds)
        {
            SetBlack(_blackAlpha);
            t += Tick();
            yield return null;
        }
    }

    private IEnumerator FadeTo(float target, float duration)
    {
        float from = _blackAlpha;
        float d = Mathf.Max(0.01f, duration);
        float t = 0f;
        while (t < d)
        {
            t += Tick();
            SetBlack(Mathf.Lerp(from, target, Mathf.Clamp01(t / d)));
            yield return null;
        }
        SetBlack(target);
    }

    private void SetBlack(float alpha)
    {
        _blackAlpha = alpha;
        if (_black == null)
        {
            if (alpha <= 0f) return;
            _black = CreateBlackScreen();
        }

        _black.alpha = IsMenuOpen() ? 0f : alpha;
        _black.gameObject.SetActive(alpha > 0f);
    }

    private CanvasGroup CreateBlackScreen()
    {
        var root = new GameObject("RevealShot_Black", typeof(RectTransform));
        SceneManager.MoveGameObjectToScene(root, gameObject.scene);

        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = BlackSortingOrder;

        var group = root.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;

        var child = new GameObject("Black", typeof(RectTransform), typeof(Image));
        child.transform.SetParent(root.transform, false);

        var rect = (RectTransform)child.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        var image = child.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;

        return group;
    }

    private IEnumerator Move(Transform cam, Vector3 fromPos, Quaternion fromRot,
                             Vector3 toPos, Quaternion toRot, float duration)
    {
        float d = Mathf.Max(0.01f, duration);
        float time = 0f;
        while (time < d)
        {
            time += Tick();
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(time / d));
            cam.SetPositionAndRotation(Vector3.Lerp(fromPos, toPos, k), Quaternion.Slerp(fromRot, toRot, k));
            yield return null;
        }
        cam.SetPositionAndRotation(toPos, toRot);
    }

    // ---------- มุมกล้องเอง ----------

    private ManualShot FindManual(int count)
    {
        foreach (var m in manualShots)
            if (m != null && m.count == count && m.cameraPoint != null) return m;
        return null;
    }

    // เลือก QuestRevealShot แล้วเห็นกรอบกล้องของแต่ละมุมที่ตั้งไว้ใน Scene View
    private void OnDrawGizmosSelected()
    {
        float fov = Camera.main != null ? Camera.main.fieldOfView : 60f;
        Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
        foreach (var m in manualShots)
        {
            if (m == null || m.cameraPoint == null) continue;
            Gizmos.matrix = m.cameraPoint.localToWorldMatrix;
            Gizmos.DrawFrustum(Vector3.zero, fov, 4f, 0.2f, 16f / 9f);
        }
        Gizmos.matrix = Matrix4x4.identity;
    }

    // ---------- หาราก ----------

    private void CollectTargets(int count)
    {
        _targets.Clear();
        _subtitles.Clear();
        if (questEvents == null || EventsField == null) return;
        if (!(EventsField.GetValue(questEvents) is List<QuestObjectiveEventsLite.CountEvent> events)) return;

        foreach (var e in events)
        {
            if (e == null || e.count != count || e.onReached == null) continue;

            for (int i = 0; i < e.onReached.GetPersistentEventCount(); i++)
            {
                string method = e.onReached.GetPersistentMethodName(i);
                Object target = e.onReached.GetPersistentTarget(i);

                if (method == nameof(DissolveVFXPlayer.PlayDissolve) && target is DissolveVFXPlayer d && d != null && !_targets.Contains(d))
                    _targets.Add(d);
                else if (method == nameof(Subtitle.Play) && target is Subtitle s && s != null && !_subtitles.Contains(s))
                    _subtitles.Add(s);
            }
        }
    }

    // นับจากตอนสั่ง PlayDissolve ใหม่: Delay + Duration ของรากตัวที่นานสุด
    private float GetDissolveTime()
    {
        float max = 0f;
        foreach (var d in _targets)
        {
            float delay = DelayField != null ? (float)DelayField.GetValue(d) : 0.2f;
            float duration = DurationField != null ? (float)DurationField.GetValue(d) : 1.5f;
            max = Mathf.Max(max, delay + duration);
        }
        return max;
    }

    // กรอบที่ครอบรากทั้งชุด นับเฉพาะ mesh ไม่เอา particle
    private Bounds GetBounds()
    {
        bool has = false;
        var b = new Bounds();
        foreach (var d in _targets)
        {
            foreach (var r in d.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
        }

        if (!has)
        {
            b = new Bounds(_targets[0].transform.position, Vector3.one);
            foreach (var d in _targets) b.Encapsulate(d.transform.position);
        }
        return b;
    }

    // ---------- หาจุดวางกล้องเอง ----------

    private Vector3 PickCameraPosition(Bounds bounds, Vector3 cameraNow)
    {
        Vector3 flat = cameraNow - bounds.center;
        flat.y = 0f;
        if (flat.sqrMagnitude < 0.01f) flat = Vector3.back;
        flat.Normalize();

        float rad = elevation * Mathf.Deg2Rad;
        Vector3 dir = (flat * Mathf.Cos(rad) + Vector3.up * Mathf.Sin(rad)).normalized;

        float fov = Camera.main != null ? Camera.main.fieldOfView : 60f;
        float radius = bounds.extents.magnitude * framePadding;
        float distance = Mathf.Clamp(radius / Mathf.Sin(fov * 0.5f * Mathf.Deg2Rad), minDistance, maxDistance);

        // ยิงจากกลางรากออกไป เจอกำแพง/บ้าน/ต้นไม้ก่อนถึง = หยุดหน้ามัน (ไม่นับตัวราก ตัวผู้เล่น และ trigger)
        int n = Physics.RaycastNonAlloc(bounds.center, dir, _hits, distance, obstacleMask, QueryTriggerInteraction.Ignore);
        float nearest = distance;
        for (int i = 0; i < n; i++)
        {
            Collider c = _hits[i].collider;
            if (IsIgnored(c)) continue;
            nearest = Mathf.Min(nearest, _hits[i].distance - wallOffset);
        }

        return bounds.center + dir * Mathf.Max(1f, nearest);
    }

    private bool IsIgnored(Collider c)
    {
        if (c == null) return true;
        Transform t = c.transform;
        if (_cam != null && t.root == _cam.transform.root) return true;
        if (c.CompareTag("Player")) return true;
        foreach (var d in _targets)
            if (t.IsChildOf(d.transform)) return true;
        return false;
    }

    private PlayerCameraController ResolveCamera()
    {
        if (_cam != null) return _cam;
        if (Camera.main != null && Camera.main.TryGetComponent(out PlayerCameraController onMain)) return onMain;
        return FindFirstObjectByType<PlayerCameraController>();
    }
}
