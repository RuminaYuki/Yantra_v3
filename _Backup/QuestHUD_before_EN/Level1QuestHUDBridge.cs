using System;
using System.Collections;
using System.Collections.Generic;
using SDFcl.GamePlay.Interactable;
using UnityEngine;

namespace SDFcl.GamePlay.QuestSystem
{
    /// <summary>
    /// ตัวเชื่อมระบบเควสทั้ง 3 แบบใน Level1Scene (QuestManager, QuestStateLite, EnemyGroupTracker + Ending)
    /// เข้าสู่ QuestHUDService ช่องเดียว โดยไม่ต้องแก้ wiring เดิมในฉาก
    /// </summary>
    public sealed class Level1QuestHUDBridge : MonoBehaviour
    {
        private sealed class BranchInfo
        {
            public string Key;
            public string DisplayName;
            public Transform Root;
            public SealSpellInteractAddition TreeSeal;
            public BaseInteractor HeartLever;
            public Transform HeartAnchor;
            public global::QuestState OutQuest;
            public TriggerZone EnterTrigger;
            public TriggerZone OutTrigger;
            public Action<GameObject> OnEnterHandler;
            public Action<GameObject> OnExitHandler;
            public UnityEngine.Events.UnityAction<int> OnOutQuestHandler;
            public readonly List<Transform> LandmarkAnchors = new List<Transform>();

            public bool IsTreeSealed =>
                TreeSeal != null && TreeSeal.HasSealState && TreeSeal.IsSealed != TreeSeal.StartSealed;

            public bool IsHeartDestroyed =>
                HeartLever != null && !HeartLever.IsInteractEnabled;

            public int DoneCount => (IsTreeSealed ? 1 : 0) + (IsHeartDestroyed ? 1 : 0);
            public bool IsFullyCleared => (OutQuest != null && OutQuest.CurrentCount >= 2) || DoneCount >= 2;
        }

        private const int TotalTrees = 4;
        private const int TotalPretaHearts = 3;
        private const float PollInterval = 0.35f;

        private Transform _player;
        private QuestManager _questManager;
        private QuestSO _hunterQuest;
        private Transform _hunterAnchor;

        private EnemyGroupTracker _firstGhostTracker;
        private Transform _firstGhostTriggerAnchor;
        private GhostEncounterCutscene _ghostEncounter;
        private bool _firstGhostEncountered;

        private EnemyGroupTracker _forestExitTracker;
        private Transform _enterVillageAnchor;

        private global::QuestState _openSealQuest;
        private global::QuestState _treesQuest;
        private global::QuestState _pretaQuest;

        private SealSpellInteractAddition _centerTreeSeal;
        private Transform _centerAnchor;
        private Transform _nawinHouseAnchor;
        private Transform _centerNoteAnchor;

        private readonly List<BranchInfo> _branches = new List<BranchInfo>();
        private BranchInfo _activeBranch;

        private EnemyGroupTracker _activeEncounter;
        private EnemyGroupTracker _taneeTracker;
        private Transform _taneeAnchor;
        private EndingCutsceneController _endingController;

        private bool _initialized;
        private float _nextPollTime;
        private string _lastStateId;
        private bool _wasNearHunter;
        private bool _reachedCenterVillage;
        private bool _pendingRefresh;
        private bool _pendingAllowHero;

        private void OnEnable()
        {
            QuestManager.QuestStateChanged += HandleGraphStateChanged;
            QuestManager.ObjectiveProgressed += HandleGraphObjectiveProgressed;
            QuestManager.QuestCompleted += HandleGraphCompleted;
            QuestManager.Restored += HandleGraphRestored;

            EnemyGroupTracker.AnyEncounterStarted += HandleEncounterStarted;
            EnemyGroupTracker.AnyEncounterProgressChanged += HandleEncounterProgress;
            EnemyGroupTracker.AnyEncounterCleared += HandleEncounterCleared;
        }

        private void OnDisable()
        {
            QuestManager.QuestStateChanged -= HandleGraphStateChanged;
            QuestManager.ObjectiveProgressed -= HandleGraphObjectiveProgressed;
            QuestManager.QuestCompleted -= HandleGraphCompleted;
            QuestManager.Restored -= HandleGraphRestored;

            EnemyGroupTracker.AnyEncounterStarted -= HandleEncounterStarted;
            EnemyGroupTracker.AnyEncounterProgressChanged -= HandleEncounterProgress;
            EnemyGroupTracker.AnyEncounterCleared -= HandleEncounterCleared;

            UnsubscribeSceneListeners();
            QuestHUDService.Clear();
        }

        private IEnumerator Start()
        {
            // รอ 2 เฟรมให้ QuestManager.Start() และ LevelProgressSaveable.ReplayEndStates() โหลดเซฟเสร็จก่อน
            yield return null;
            yield return null;

            DiscoverSceneObjects();
            SubscribeSceneListeners();
            DetectInitialSpatialContext();

            _initialized = true;

            // ถ้าเพิ่งเริ่มฉากใหม่ (ยังไม่มีความคืบหน้า) ให้เล่น Hero Intro เฉพาะเมื่อถึงช่วงเล่นจริง
            bool isMidProgress = GetSealedTreeCount() > 0 || GetDestroyedHeartCount() > 0 ||
                                 (_openSealQuest != null && _openSealQuest.CurrentCount > 0);
            RefreshState(allowHeroIntro: !isMidProgress);
        }

        private void Update()
        {
            if (!_initialized) return;

            if (_pendingRefresh)
            {
                bool allowHero = _pendingAllowHero;
                _pendingRefresh = false;
                _pendingAllowHero = false;
                RefreshState(allowHero);
            }

            if (Time.unscaledTime < _nextPollTime) return;
            _nextPollTime = Time.unscaledTime + PollInterval;

            ResolvePlayer();
            if (_player == null) return;

            bool contextChanged = UpdateSpatialContext();

            // เช็กห้องบอสหรือห้องมอนที่อาจเคลียร์/อัปเดต
            if (_activeEncounter != null && !_activeEncounter.IsActiveEncounter)
            {
                _activeEncounter = null;
                contextChanged = true;
            }

            if (contextChanged)
                RefreshState(allowHeroIntro: true);
        }

        // =====================================================================
        // Scene Discovery (ไม่พึ่งพา drag-drop ใน Inspector)
        // =====================================================================

        private void DiscoverSceneObjects()
        {
            ResolvePlayer();
            _questManager = QuestManager.Instance != null
                ? QuestManager.Instance
                : FindFirstObjectByType<QuestManager>(FindObjectsInactive.Include);

            if (_questManager != null && _questManager.Graph != null)
            {
                foreach (var node in _questManager.Graph.Nodes)
                {
                    if (node is QuestNode qn && qn.quest != null && qn.quest.Track == QuestTrack.Main)
                    {
                        _hunterQuest = qn.quest;
                        break;
                    }
                }
            }

            // หาตำแหน่งบ้านพรานจาก QuestObjectiveReporter
            foreach (var rep in FindObjectsByType<QuestObjectiveReporter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (rep == null || rep.gameObject.scene != gameObject.scene) continue;
                if (_hunterAnchor == null && rep.transform.position != Vector3.zero)
                {
                    _hunterAnchor = rep.transform;
                    break;
                }
            }

            // หา QuestState (Lite) ทั้ง 6 ตัวใน LogicScene
            var allLiteQuests = FindObjectsByType<global::QuestState>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var q in allLiteQuests)
            {
                if (q == null || q.gameObject.scene != gameObject.scene) continue;
                string nm = q.gameObject.name.Trim();
                string path = GetHierarchyPath(q.transform);

                if (nm.IndexOf("Open Seal", StringComparison.OrdinalIgnoreCase) >= 0)
                    _openSealQuest = q;
                else if (nm.IndexOf("Prad", StringComparison.OrdinalIgnoreCase) >= 0 || nm.IndexOf("Pret", StringComparison.OrdinalIgnoreCase) >= 0)
                    _pretaQuest = q;
                else if (path.IndexOf("CenterVillage", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         q.GetComponent<QuestObjectiveEventsLite>() != null)
                    _treesQuest = q;
            }

            // หา Seal ทั้ง 4 ต้น (CenterVillage + 3 แยก)
            var allSeals = FindObjectsByType<SealSpellInteractAddition>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var seal in allSeals)
            {
                if (seal == null || seal.gameObject.scene != gameObject.scene) continue;
                string path = GetHierarchyPath(seal.transform);
                if (path.IndexOf("CenterVillage", StringComparison.OrdinalIgnoreCase) >= 0)
                    _centerTreeSeal = seal;
            }

            // หา Landmark ใน CenterVillage (หลีกเลี่ยงตัวแม่ที่อยู่ 0,0,0)
            Transform centerRoot = FindTransformByName("CenterVillage");
            if (centerRoot != null)
            {
                if (_centerTreeSeal != null) _centerAnchor = _centerTreeSeal.transform;

                foreach (Transform t in centerRoot.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.Trim();
                    if (n.IndexOf("TriggerEnter", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        GetHierarchyPath(t).IndexOf("Nawin", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        t.position != Vector3.zero)
                    {
                        _nawinHouseAnchor = t;
                    }
                    else if (n.IndexOf("CheckPoint Zone", StringComparison.OrdinalIgnoreCase) >= 0 && t.position != Vector3.zero)
                    {
                        _centerNoteAnchor = t;
                        if (_centerAnchor == null) _centerAnchor = t;
                    }
                    else if (n == "Note (1)" && _nawinHouseAnchor == null && t.position != Vector3.zero)
                    {
                        _nawinHouseAnchor = t;
                    }
                }

                if (_nawinHouseAnchor == null)
                    _nawinHouseAnchor = _centerNoteAnchor != null ? _centerNoteAnchor : _centerAnchor;
            }

            // สร้างข้อมูล 3 แยกหมู่บ้าน
            _branches.Clear();
            TryAddBranch("stepped", "ภูเขาขั้นบันได", "Stepped mountain", allSeals, allLiteQuests);
            TryAddBranch("watershed", "ป่าต้นน้ำ", "Watershed forest", allSeals, allLiteQuests);
            TryAddBranch("waterfall", "น้ำตก", "WaterFall", allSeals, allLiteQuests);

            // หาผีตัวแรก (FirstZone / QTE) และทางเข้าหมู่บ้าน
            _ghostEncounter = FindFirstObjectByType<GhostEncounterCutscene>(FindObjectsInactive.Include);
            if (_ghostEncounter != null)
                _firstGhostTriggerAnchor = _ghostEncounter.transform;

            _enterVillageAnchor = FindTransformByPathContains("Zone1 EnterVillageZone/Mechanic");
            if (_enterVillageAnchor == null)
                _enterVillageAnchor = FindTransformByPathContains("Zone1 EnterVillageZone/Sequence");

            // หาลานบอสผีตานี, ผีตัวแรก, ห้องมอนท้ายป่า และ EndingCutsceneController
            foreach (var tracker in FindObjectsByType<EnemyGroupTracker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tracker == null || tracker.gameObject.scene != gameObject.scene) continue;
                string path = GetHierarchyPath(tracker.transform);
                if (path.IndexOf("TaneeArena", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _taneeTracker = tracker;
                    _taneeAnchor = tracker.Enemies.Count > 0 && tracker.Enemies[0] != null
                        ? tracker.Enemies[0].transform
                        : tracker.transform;
                }
                else if (path.IndexOf("FirstZone", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _firstGhostTracker = tracker;
                    if (_firstGhostTriggerAnchor == null)
                        _firstGhostTriggerAnchor = tracker.transform;
                }
                else if (path.IndexOf("EnemyMechanicGroup(1)", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _forestExitTracker = tracker;
                }

                if (tracker.IsActiveEncounter)
                {
                    _activeEncounter = tracker;
                }
            }

            if (_taneeAnchor == null)
                _taneeAnchor = FindTransformByName("TaneeArena");

            _endingController = FindFirstObjectByType<EndingCutsceneController>(FindObjectsInactive.Include);
        }

        private void TryAddBranch(
            string key,
            string displayName,
            string folderName,
            SealSpellInteractAddition[] allSeals,
            global::QuestState[] allLiteQuests)
        {
            Transform root = FindTransformByName(folderName);
            if (root == null) return;

            var info = new BranchInfo
            {
                Key = key,
                DisplayName = displayName,
                Root = root
            };

            foreach (var s in allSeals)
            {
                if (s != null && s.transform.IsChildOf(root))
                {
                    info.TreeSeal = s;
                    info.LandmarkAnchors.Add(s.transform);
                    break;
                }
            }

            foreach (var q in allLiteQuests)
            {
                if (q != null && q.transform.IsChildOf(root))
                {
                    info.OutQuest = q;
                    break;
                }
            }

            // หา Pret Heath (หัวใจเปรต) ใต้แยกนี้
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.Trim();
                if (n.IndexOf("Pret Heath", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    info.HeartAnchor = t;
                    info.HeartLever = t.GetComponentInChildren<BaseInteractor>(true);
                    info.LandmarkAnchors.Add(info.HeartLever != null ? info.HeartLever.transform : t);
                }
                else if (n.IndexOf("CheckPoint Zone", StringComparison.OrdinalIgnoreCase) >= 0 && t.position != Vector3.zero)
                {
                    info.LandmarkAnchors.Add(t);
                }
            }

            // หา EnterTriggerZone / OutTriggerZone
            foreach (var tz in root.GetComponentsInChildren<TriggerZone>(true))
            {
                string p = GetHierarchyPath(tz.transform);
                if (p.IndexOf("EnterTriggerZone", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    tz.name.IndexOf("Main", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    info.EnterTrigger = tz;
                }
                else if (p.IndexOf("OutTriggerZone", StringComparison.OrdinalIgnoreCase) >= 0 &&
                         tz.name.IndexOf("Main", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    info.OutTrigger = tz;
                }
            }

            _branches.Add(info);
        }

        private void SubscribeSceneListeners()
        {
            if (_openSealQuest != null)
            {
                _openSealQuest.OnObjectiveUpdate.AddListener(HandleOpenSealUpdate);
                _openSealQuest.OnComplate.AddListener(HandleOpenSealComplete);
            }
            if (_treesQuest != null)
            {
                _treesQuest.OnObjectiveUpdate.AddListener(HandleTreesUpdate);
            }
            if (_pretaQuest != null)
            {
                _pretaQuest.OnObjectiveUpdate.AddListener(HandlePretaHeartUpdate);
                _pretaQuest.OnComplate.AddListener(HandlePretaHeartComplete);
            }
            if (_ghostEncounter != null)
                _ghostEncounter.OnFinished.AddListener(HandleGhostEncounterFinished);

            foreach (var b in _branches)
            {
                BranchInfo captured = b;
                if (b.EnterTrigger != null)
                {
                    b.OnEnterHandler = _ => HandleEnterBranch(captured);
                    b.EnterTrigger.OnZoneEnter += b.OnEnterHandler;
                }
                if (b.OutTrigger != null)
                {
                    b.OnExitHandler = _ => HandleExitBranch(captured);
                    b.OutTrigger.OnZoneEnter += b.OnExitHandler;
                }
                if (b.OutQuest != null)
                {
                    b.OnOutQuestHandler = _ => QueueRefresh(allowHeroIntro: false);
                    b.OutQuest.OnObjectiveUpdate.AddListener(b.OnOutQuestHandler);
                }
            }
        }

        private void UnsubscribeSceneListeners()
        {
            if (_openSealQuest != null)
            {
                _openSealQuest.OnObjectiveUpdate.RemoveListener(HandleOpenSealUpdate);
                _openSealQuest.OnComplate.RemoveListener(HandleOpenSealComplete);
            }
            if (_treesQuest != null)
            {
                _treesQuest.OnObjectiveUpdate.RemoveListener(HandleTreesUpdate);
            }
            if (_pretaQuest != null)
            {
                _pretaQuest.OnObjectiveUpdate.RemoveListener(HandlePretaHeartUpdate);
                _pretaQuest.OnComplate.RemoveListener(HandlePretaHeartComplete);
            }
            if (_ghostEncounter != null)
                _ghostEncounter.OnFinished.RemoveListener(HandleGhostEncounterFinished);

            foreach (var b in _branches)
            {
                if (b.EnterTrigger != null && b.OnEnterHandler != null)
                    b.EnterTrigger.OnZoneEnter -= b.OnEnterHandler;
                if (b.OutTrigger != null && b.OnExitHandler != null)
                    b.OutTrigger.OnZoneEnter -= b.OnExitHandler;
                if (b.OutQuest != null && b.OnOutQuestHandler != null)
                    b.OutQuest.OnObjectiveUpdate.RemoveListener(b.OnOutQuestHandler);
            }
        }

        private void QueueRefresh(bool allowHeroIntro)
        {
            _pendingRefresh = true;
            if (allowHeroIntro) _pendingAllowHero = true;
        }

        // =====================================================================
        // Event Handlers
        // =====================================================================

        private void HandleGhostEncounterFinished()
        {
            if (!_initialized) return;
            _firstGhostEncountered = true;
            QueueRefresh(allowHeroIntro: true);
        }

        private void HandleGraphStateChanged(QuestSO quest, QuestState state)
        {
            if (!_initialized || quest != _hunterQuest) return;
            RefreshState(allowHeroIntro: true);
        }

        private void HandleGraphObjectiveProgressed(QuestSO quest, int index, int newCount)
        {
            if (!_initialized || quest != _hunterQuest) return;
            string itemLabel = index == 0 ? "เก็บอาวุธปืนแล้ว"
                             : index == 1 ? "เก็บวัตถุดิบคาถาฮีลแล้ว"
                             : index == 2 ? "เก็บกระสุนแล้ว"
                             : "อัปเดตเป้าหมายแล้ว";
            QuestHUDService.PushFeedback(itemLabel);
            RefreshState(allowHeroIntro: false);
        }

        private void HandleGraphCompleted(QuestSO quest, int count)
        {
            if (!_initialized || quest != _hunterQuest) return;
            QuestHUDService.PushFeedback("เก็บของครบแล้ว — กำแพงรากไม้สลาย!");
            RefreshState(allowHeroIntro: true);
        }

        private void HandleGraphRestored()
        {
            if (!_initialized) return;
            RefreshState(allowHeroIntro: false);
        }

        private void HandleOpenSealUpdate(int count)
        {
            if (!_initialized) return;
            _reachedCenterVillage = true;
            if (count < 2)
                QuestHUDService.PushFeedback($"พบเบาะแสกลางหมู่บ้าน ({count}/2)");
            QueueRefresh(allowHeroIntro: false);
        }

        private void HandleOpenSealComplete()
        {
            if (!_initialized) return;
            _reachedCenterVillage = true;
            QuestHUDService.PushFeedback("ปลดล็อกผนึกต้นไม้ผ้าสามสีกลางหมู่บ้านแล้ว");
            QueueRefresh(allowHeroIntro: true);
        }

        private void HandleTreesUpdate(int count)
        {
            if (!_initialized) return;
            int clamped = Mathf.Clamp(count, 0, TotalTrees);
            string msg = clamped >= TotalTrees
                ? "ผนึกครบทั้ง 4 ต้นแล้ว — ทางสู่ลานผีตานีเปิดออก!"
                : $"ผนึกต้นไม้สำเร็จ — รากไม้ชุดที่ {clamped} สลายแล้ว ({clamped}/{TotalTrees})";
            QuestHUDService.PushFeedback(msg);
            QueueRefresh(allowHeroIntro: clamped >= TotalTrees || clamped == 1);
        }

        private void HandlePretaHeartUpdate(int count)
        {
            if (!_initialized) return;
            int clamped = Mathf.Clamp(count, 0, TotalPretaHearts);
            if (clamped < TotalPretaHearts)
                QuestHUDService.PushFeedback($"ทำลายหัวใจเปรตแล้ว ({clamped}/{TotalPretaHearts})");
            QueueRefresh(allowHeroIntro: false);
        }

        private void HandlePretaHeartComplete()
        {
            if (!_initialized) return;
            QuestHUDService.PushFeedback("ทำลายหัวใจเปรตครบ 3 ดวง — เปรตทั่วหมู่บ้านสลายไปแล้ว!");
            QueueRefresh(allowHeroIntro: false);
        }

        private void HandleEnterBranch(BranchInfo branch)
        {
            if (!_initialized || branch == null) return;
            if (_activeBranch == branch) return;
            _activeBranch = branch;
            _reachedCenterVillage = true;
            RefreshState(allowHeroIntro: !branch.IsFullyCleared);
        }

        private void HandleExitBranch(BranchInfo branch)
        {
            if (!_initialized) return;
            if (_activeBranch == branch)
            {
                _activeBranch = null;
                RefreshState(allowHeroIntro: false);
            }
        }

        private void HandleEncounterStarted(EnemyGroupTracker tracker)
        {
            if (!_initialized || tracker == null || tracker.gameObject.scene != gameObject.scene) return;
            _activeEncounter = tracker;
            RefreshState(allowHeroIntro: true);
        }

        private void HandleEncounterProgress(EnemyGroupTracker tracker, int dead, int required)
        {
            if (!_initialized || tracker != _activeEncounter) return;
            RefreshState(allowHeroIntro: false);
        }

        private void HandleEncounterCleared(EnemyGroupTracker tracker)
        {
            if (!_initialized || tracker == null || tracker.gameObject.scene != gameObject.scene) return;
            bool wasTanee = tracker == _taneeTracker;
            if (_activeEncounter == tracker) _activeEncounter = null;

            QuestHUDService.PushFeedback(wasTanee
                ? "ปราบนางตานีสำเร็จ — บาเรียเปิดออกแล้ว!"
                : "กำจัดผีครบแล้ว — ทางเปิดออกแล้ว");
            RefreshState(allowHeroIntro: wasTanee);
        }

        // =====================================================================
        // Spatial Context Detection (รองรับการเดินเข้า/ออกและโหลดเซฟกลางทาง)
        // =====================================================================

        private void DetectInitialSpatialContext()
        {
            ResolvePlayer();
            if (_player == null) return;

            Vector3 p = _player.position;
            // ถ้าผู้เล่นเดินเลยจุดผีตัวแรกไปแล้ว (เช่น โหลดเซฟกลางทาง) ถือว่าผ่านช่วงผีตัวแรกแล้ว
            if (p.z > -40f || (_firstGhostTracker != null && _firstGhostTracker.IsRoomCompleted))
                _firstGhostEncountered = true;

            if (_hunterAnchor != null && Vector3.Distance(p, _hunterAnchor.position) <= 45f)
                _wasNearHunter = true;

            if (_centerAnchor != null && Vector3.Distance(p, _centerAnchor.position) <= 70f)
                _reachedCenterVillage = true;

            if (GetSealedTreeCount() > 0 || GetDestroyedHeartCount() > 0 ||
                (_openSealQuest != null && _openSealQuest.CurrentCount > 0))
                _reachedCenterVillage = true;

            _activeBranch = FindClosestOccupiedBranch(p, 52f);
        }

        private bool UpdateSpatialContext()
        {
            bool changed = false;
            Vector3 p = _player.position;

            if (!_wasNearHunter && _hunterAnchor != null && Vector3.Distance(p, _hunterAnchor.position) <= 38f)
            {
                _wasNearHunter = true;
                changed = true;
            }

            // เช็กเมื่อผีตัวแรกตาย (แม้ผู้เล่นสู้จนตายนอกกล่อง BoxCollider)
            if (_firstGhostTracker != null && _firstGhostTracker.IsRoomCompleted && _lastStateId == "stage_first_ghost_fight")
            {
                QuestHUDService.PushFeedback("กำจัดผีกะสำเร็จ");
                changed = true;
            }

            if (!_reachedCenterVillage && _centerAnchor != null && Vector3.Distance(p, _centerAnchor.position) <= 55f)
            {
                _reachedCenterVillage = true;
                changed = true;
            }

            // เช็กเข้า/ออก 3 แยก (เสริมจาก TriggerZone เผื่อโหลดเซฟหรือเดินย้อน)
            if (_activeBranch != null)
            {
                float distCenter = _centerAnchor != null ? Vector3.Distance(p, _centerAnchor.position) : 999f;
                float distBranch = MinDistanceToBranch(_activeBranch, p);
                if (distCenter < 38f && distBranch > 50f)
                {
                    _activeBranch = null;
                    changed = true;
                }
            }
            else if (GetSealedTreeCount() < TotalTrees)
            {
                BranchInfo near = FindClosestOccupiedBranch(p, 42f);
                if (near != null && !near.IsFullyCleared)
                {
                    _activeBranch = near;
                    changed = true;
                }
            }

            return changed;
        }

        private BranchInfo FindClosestOccupiedBranch(Vector3 pos, float maxDist)
        {
            BranchInfo best = null;
            float bestDist = maxDist;
            foreach (var b in _branches)
            {
                float d = MinDistanceToBranch(b, pos);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = b;
                }
            }
            return best;
        }

        private static float MinDistanceToBranch(BranchInfo branch, Vector3 pos)
        {
            float min = float.MaxValue;
            foreach (var a in branch.LandmarkAnchors)
            {
                if (a == null) continue;
                float d = Vector3.Distance(pos, a.position);
                if (d < min) min = d;
            }
            return min;
        }

        // =====================================================================
        // State Builder (1 Single Slot — Priority ชัดเจนไม่รกจอ)
        // =====================================================================

        private void RefreshState(bool allowHeroIntro)
        {
            QuestHUDState state = BuildCurrentState();
            if (state == null)
            {
                QuestHUDService.Clear();
                return;
            }

            bool isNewStage = state.Id != _lastStateId;
            _lastStateId = state.Id;

            bool playHero = isNewStage && allowHeroIntro && state.AllowHeroIntro;
            QuestHUDService.PushState(state, playHero);
        }

        private QuestHUDState BuildCurrentState()
        {
            var peekLines = BuildPeekLines();

            // Priority 1: ติดห้องบาเรียฆ่ามอน / ลานบอสผีตานี (ไม่ขึ้นมาร์คบนหัวมอน!)
            if (_activeEncounter != null && _activeEncounter.IsActiveEncounter)
            {
                bool isTanee = _activeEncounter == _taneeTracker;
                int dead = _activeEncounter.DeadCount;
                int req = _activeEncounter.RequiredTargetCount;

                if (isTanee)
                {
                    return new QuestHUDState
                    {
                        Id = "combat_tanee_boss",
                        Theme = QuestHUDTheme.CombatRed,
                        Icon = QuestHUDIconType.CombatDanger,
                        HeroTag = "ลานบอส",
                        DockTag = "ลานผีตานี",
                        HeroTitle = "ปราบนางตานี",
                        HeroSubtitle = "เอาชนะบอสนางตานีเพื่อเปิดทางสู่หัวใจดวงสุดท้าย",
                        DockTitle = "ปราบนางตานี",
                        CurrentCount = dead,
                        TargetCount = 1,
                        KeepVisible = true,
                        FastHeroIntro = true,
                        PeekLines = peekLines
                    };
                }

                string encounterPath = GetHierarchyPath(_activeEncounter.transform);
                bool isFirstGhost = encounterPath.IndexOf("FirstZone", StringComparison.OrdinalIgnoreCase) >= 0;

                return new QuestHUDState
                {
                    Id = "combat_" + encounterPath,
                    Theme = QuestHUDTheme.CombatRed,
                    Icon = QuestHUDIconType.CombatDanger,
                    HeroTag = isFirstGhost ? "อันตราย!" : "ทางถูกปิดกั้น",
                    DockTag = isFirstGhost ? "เอาชีวิตรอด" : "ทางถูกปิดกั้น",
                    HeroTitle = isFirstGhost ? "กำจัดผีตรงหน้า" : "กำจัดผีในพื้นที่",
                    HeroSubtitle = isFirstGhost
                        ? "ป้องกันตัวและจัดการผีกะที่ขวางทางอยู่"
                        : "บาเรียหมอกล็อคทางไว้แล้ว กำจัดศัตรูทั้งหมดเพื่อเปิดทางต่อ",
                    DockTitle = isFirstGhost ? "กำจัดผีกะตรงหน้า" : "กำจัดผีในพื้นที่เพื่อเปิดทาง",
                    CurrentCount = dead,
                    TargetCount = req,
                    KeepVisible = true,
                    FastHeroIntro = true,
                    PeekLines = peekLines
                };
            }

            // Priority 2: Forest Zone — ลงรถ Taxi → ผีตัวแรก (QTE) → เคลียร์ผีในป่า → บ้านนายพราน (QuestManager Graph)
            bool hunterDone = IsHunterQuestDone();
            if (!hunterDone && _hunterQuest != null && _questManager != null)
            {
                int doneItems = CountHunterDone(out string remainingText);
                bool firstGhostDone = _firstGhostTracker == null || _firstGhostTracker.IsRoomCompleted ||
                                      (_player != null && _player.position.z > -38f) || doneItems > 0;

                if (!firstGhostDone)
                {
                    if (_firstGhostEncountered)
                    {
                        return new QuestHUDState
                        {
                            Id = "stage_first_ghost_fight",
                            Theme = QuestHUDTheme.CombatRed,
                            Icon = QuestHUDIconType.CombatDanger,
                            HeroTag = "เอาชีวิตรอด",
                            DockTag = "เอาชีวิตรอด",
                            HeroTitle = "กำจัดผีกะตรงหน้า",
                            HeroSubtitle = "ใช้การป้องกันและโจมตีเพื่อจัดการผีกะตัวแรก",
                            DockTitle = "กำจัดผีกะตรงหน้า",
                            CurrentCount = _firstGhostTracker != null ? _firstGhostTracker.DeadCount : 0,
                            TargetCount = 1,
                            KeepVisible = true,
                            FastHeroIntro = true,
                            PeekLines = peekLines
                        };
                    }

                    return new QuestHUDState
                    {
                        Id = "stage_taxi_to_forest",
                        Theme = QuestHUDTheme.MainGold,
                        Icon = QuestHUDIconType.YantraSeal,
                        HeroTag = "องก์ที่ 1",
                        DockTag = "ปากทางเข้าป่า",
                        HeroTitle = "สำรวจเส้นทางเข้าป่า",
                        HeroSubtitle = "เดินตามเส้นทางเข้าไปในป่าข้างหน้า",
                        DockTitle = "เดินตามเส้นทางเข้าป่า",
                        PrimaryWaypoint = _firstGhostTriggerAnchor != null
                            ? QuestWaypointTarget.FromTransform(_firstGhostTriggerAnchor, "เส้นทางเข้าป่า", QuestHUDTheme.MainGold)
                            : default,
                        PeekLines = peekLines
                    };
                }

                if (!_wasNearHunter && doneItems == 0)
                {
                    return new QuestHUDState
                    {
                        Id = "stage_forest_walk",
                        Theme = QuestHUDTheme.MainGold,
                        Icon = QuestHUDIconType.YantraSeal,
                        HeroTag = "ภารกิจใหม่",
                        DockTag = "เส้นทางในป่า",
                        HeroTitle = "ไปยังบ้านนายพราน",
                        HeroSubtitle = "ฝ่าป่าไปที่บ้านนายพรานข้างหน้าเพื่อหาอาวุธและยันต์",
                        DockTitle = "มุ่งหน้าสู่บ้านนายพราน",
                        PrimaryWaypoint = _hunterAnchor != null
                            ? QuestWaypointTarget.FromTransform(_hunterAnchor, "บ้านนายพราน", QuestHUDTheme.MainGold)
                            : default,
                        PeekLines = peekLines
                    };
                }

                return new QuestHUDState
                {
                    Id = "stage_hunter_house",
                    Theme = QuestHUDTheme.MainGold,
                    Icon = QuestHUDIconType.YantraSeal,
                    HeroTag = "ภารกิจใหม่",
                    DockTag = "บ้านนายพราน",
                    HeroTitle = "เก็บอุปกรณ์ที่บ้านนายพราน",
                    HeroSubtitle = "เก็บปืน กระสุน และวัตถุดิบยันต์ฮีล เพื่อสลายกำแพงรากไม้",
                    DockTitle = string.IsNullOrEmpty(remainingText)
                        ? "เก็บอุปกรณ์ในบ้านนายพราน"
                        : $"เก็บของบ้านนายพราน ({remainingText})",
                    CurrentCount = doneItems,
                    TargetCount = _hunterQuest.Objectives.Count,
                    PrimaryWaypoint = _hunterAnchor != null
                        ? QuestWaypointTarget.FromTransform(_hunterAnchor, "บ้านนายพราน", QuestHUDTheme.MainGold)
                        : default,
                    PeekLines = peekLines
                };
            }

            int sealedTrees = GetSealedTreeCount();
            int openSealCount = _openSealQuest != null ? _openSealQuest.CurrentCount : 0;
            bool centerTreeDone = _centerTreeSeal != null && _centerTreeSeal.HasSealState &&
                                  _centerTreeSeal.IsSealed != _centerTreeSeal.StartSealed;

            // Priority 3: ออกจากบ้านนายพราน → เคลียร์ทางเข้าหมู่บ้าน (ผ่านสอน SP + กลุ่มผีท้ายป่า) → เข้าหมู่บ้าน
            if (!_reachedCenterVillage && openSealCount == 0 && sealedTrees == 0)
            {
                bool stillInForest = _forestExitTracker != null && !_forestExitTracker.IsRoomCompleted &&
                                     (_player == null || _player.position.z < 135f);
                if (stillInForest)
                {
                    Transform exitWp = _enterVillageAnchor != null ? _enterVillageAnchor : _forestExitTracker.transform;
                    return new QuestHUDState
                    {
                        Id = "stage_clear_forest_exit",
                        Theme = QuestHUDTheme.MainGold,
                        Icon = QuestHUDIconType.YantraSeal,
                        HeroTag = "ภารกิจใหม่",
                        DockTag = "ทางออกป่า",
                        HeroTitle = "เคลียร์ทางเข้าสู่หมู่บ้าน",
                        HeroSubtitle = "ฝ่ากลุ่มผีออกจากป่าและมุ่งหน้าสู่ปากทางหมู่บ้าน",
                        DockTitle = "เคลียร์ทางเข้าสู่หมู่บ้าน",
                        PrimaryWaypoint = exitWp != null
                            ? QuestWaypointTarget.FromTransform(exitWp, "ทางเข้าหมู่บ้าน", QuestHUDTheme.MainGold)
                            : default,
                        PeekLines = peekLines
                    };
                }

                return new QuestHUDState
                {
                    Id = "stage_to_village",
                    Theme = QuestHUDTheme.MainGold,
                    Icon = QuestHUDIconType.YantraSeal,
                    HeroTag = "ภารกิจใหม่",
                    DockTag = "เส้นทางสู่หมู่บ้าน",
                    HeroTitle = "มุ่งหน้าสู่ใจกลางหมู่บ้าน",
                    HeroSubtitle = "ฝ่าทางเข้าหมู่บ้านเข้าไปสืบหาต้นตอของคำสาป",
                    DockTitle = "มุ่งหน้าสู่ใจกลางหมู่บ้าน",
                    PrimaryWaypoint = _centerAnchor != null
                        ? QuestWaypointTarget.FromTransform(_centerAnchor, "กลางหมู่บ้าน", QuestHUDTheme.MainGold)
                        : default,
                    PeekLines = peekLines
                };
            }

            // Priority 4: กลางหมู่บ้าน — อ่านโน้ต + สำรวจบ้านนาวิน (0/2)
            if (openSealCount < 2 && !centerTreeDone && sealedTrees == 0)
            {
                Transform clueTarget = openSealCount == 0 && _centerNoteAnchor != null
                    ? _centerNoteAnchor
                    : (_nawinHouseAnchor != null ? _nawinHouseAnchor : _centerAnchor);
                string clueLabel = clueTarget == _nawinHouseAnchor ? "บ้านนาวิน" : "บันทึกกลางหมู่บ้าน";

                return new QuestHUDState
                {
                    Id = "stage_center_clues",
                    Theme = QuestHUDTheme.MainGold,
                    Icon = QuestHUDIconType.ClueEye,
                    HeroTag = "ภารกิจใหม่",
                    DockTag = "กลางหมู่บ้าน",
                    HeroTitle = "สืบหาเบาะแสของนาวิน",
                    HeroSubtitle = "อ่านบันทึกตรงจุดเซฟ และเข้าไปสำรวจบ้านนาวินกลางหมู่บ้าน",
                    DockTitle = "สำรวจบ้านนาวินและอ่านบันทึก",
                    CurrentCount = openSealCount,
                    TargetCount = 2,
                    PrimaryWaypoint = clueTarget != null
                        ? QuestWaypointTarget.FromTransform(clueTarget, clueLabel, QuestHUDTheme.MainGold)
                        : default,
                    PeekLines = peekLines
                };
            }

            // Priority 5: ปลดผนึกต้นแรกกลางหมู่บ้านแล้ว แต่ยังไม่ได้ผนึก
            if (!centerTreeDone && sealedTrees == 0 && _centerTreeSeal != null)
            {
                return new QuestHUDState
                {
                    Id = "stage_first_tree",
                    Theme = QuestHUDTheme.MainGold,
                    Icon = QuestHUDIconType.YantraSeal,
                    HeroTag = "ภารกิจหลัก",
                    DockTag = "กลางหมู่บ้าน",
                    HeroTitle = "ผนึกต้นไม้ผ้าสามสี",
                    HeroSubtitle = "ร่ายคาถาผนึกต้นไม้ผ้าสามสีกลางหมู่บ้านเพื่อสลายรากไม้ชุดแรก",
                    DockTitle = "ผนึกต้นไม้ผ้าสามสีกลางหมู่บ้าน",
                    CurrentCount = 0,
                    TargetCount = TotalTrees,
                    PrimaryWaypoint = QuestWaypointTarget.FromTransform(_centerTreeSeal.transform, "ต้นไม้ผ้าสามสี", QuestHUDTheme.MainGold),
                    PeekLines = peekLines
                };
            }

            // Priority 6: อยู่ใน 1 ใน 3 แยกหมู่บ้าน (Context-Switch อัตโนมัติ!)
            if (sealedTrees < TotalTrees && _activeBranch != null && !_activeBranch.IsFullyCleared)
            {
                bool treeDone = _activeBranch.IsTreeSealed;
                bool heartDone = _activeBranch.IsHeartDestroyed;

                QuestWaypointTarget primaryWp = default;
                QuestWaypointTarget secondaryWp = default;

                if (!treeDone && _activeBranch.TreeSeal != null)
                    primaryWp = QuestWaypointTarget.FromTransform(_activeBranch.TreeSeal.transform, "ต้นไม้ผ้าสามสี", QuestHUDTheme.MainGold);
                else if (!heartDone && _activeBranch.HeartAnchor != null)
                    primaryWp = QuestWaypointTarget.FromTransform(_activeBranch.HeartAnchor, "หัวใจเปรต", QuestHUDTheme.SideSky);

                if (!treeDone && !heartDone && _activeBranch.HeartAnchor != null)
                    secondaryWp = QuestWaypointTarget.FromTransform(_activeBranch.HeartAnchor, "หัวใจเปรต", QuestHUDTheme.SideSky, isSecondary: true);

                string dockTitle = !treeDone
                    ? "ผนึกต้นไม้ผ้าสามสีในพื้นที่นี้"
                    : "ทำลายหัวใจเปรต หรือกลับกลางหมู่บ้าน";
                string subRow = (!treeDone && !heartDone)
                    ? "ทำลายหัวใจเปรต (สลายเปรตทั่วพื้นที่)"
                    : string.Empty;

                return new QuestHUDState
                {
                    Id = "stage_branch_" + _activeBranch.Key,
                    Theme = treeDone ? QuestHUDTheme.SideSky : QuestHUDTheme.MainGold,
                    Icon = QuestHUDIconType.YantraSeal,
                    HeroTag = "เข้าสู่พื้นที่",
                    DockTag = _activeBranch.DisplayName,
                    HeroTitle = _activeBranch.DisplayName,
                    HeroSubtitle = "ผนึกต้นไม้ผ้าสามสีในพื้นที่นี้ และทำลายหัวใจเปรตเพื่อลดอันตราย",
                    DockTitle = dockTitle,
                    SubRowText = subRow,
                    CurrentCount = _activeBranch.DoneCount,
                    TargetCount = 2,
                    PrimaryWaypoint = primaryWp,
                    SecondaryWaypoint = secondaryWp,
                    PeekLines = peekLines
                };
            }

            // Priority 7: ช่วงหลักของหมู่บ้าน — ผนึกต้นไม้ผ้าสามสีให้ครบ 4 ต้น
            if (sealedTrees < TotalTrees)
            {
                Transform nearestTree = FindNearestUnsealedTree(out string treeZoneLabel);
                Transform nearestHeart = FindNearestUnbrokenHeart();

                return new QuestHUDState
                {
                    Id = "stage_seal_trees_hub",
                    Theme = QuestHUDTheme.MainGold,
                    Icon = QuestHUDIconType.YantraSeal,
                    HeroTag = "ภารกิจหลัก",
                    DockTag = "ภารกิจหลัก",
                    HeroTitle = "ผนึกต้นไม้ผ้าสามสี",
                    HeroSubtitle = "ค้นหาและผนึกต้นไม้ผ้าสามสีตาม 3 แยกของหมู่บ้านให้ครบ 4 ต้น",
                    DockTitle = "ผนึกต้นไม้ผ้าสามสี",
                    CurrentCount = sealedTrees,
                    TargetCount = TotalTrees,
                    PrimaryWaypoint = nearestTree != null
                        ? QuestWaypointTarget.FromTransform(nearestTree, treeZoneLabel, QuestHUDTheme.MainGold)
                        : default,
                    SecondaryWaypoint = nearestHeart != null
                        ? QuestWaypointTarget.FromTransform(nearestHeart, "หัวใจเปรต", QuestHUDTheme.SideSky, isSecondary: true)
                        : default,
                    PeekLines = peekLines
                };
            }

            // Priority 8: ครบ 4 ต้นแล้ว — มุ่งหน้าสู่ลานบอสผีตานี
            bool taneeDead = _taneeTracker != null && _taneeTracker.IsRoomCompleted;
            if (!taneeDead)
            {
                return new QuestHUDState
                {
                    Id = "stage_to_tanee",
                    Theme = QuestHUDTheme.CombatRed,
                    Icon = QuestHUDIconType.CombatDanger,
                    HeroTag = "ทางเปิดแล้ว",
                    DockTag = "ลานผีตานี",
                    HeroTitle = "มุ่งหน้าสู่ลานผีตานี",
                    HeroSubtitle = "รากไม้ทั้งหมดสลายแล้ว บุกเข้าลานผีตานีเพื่อจบคำสาปนี้",
                    DockTitle = "มุ่งหน้าสู่ลานผีตานี",
                    PrimaryWaypoint = _taneeAnchor != null
                        ? QuestWaypointTarget.FromTransform(_taneeAnchor, "ลานผีตานี", QuestHUDTheme.CombatRed)
                        : default,
                    PeekLines = peekLines
                };
            }

            // Priority 9: ปราบนางตานีแล้ว — เดินเข้าหาหัวใจสุดท้าย (EndingCutscene)
            return new QuestHUDState
            {
                Id = "stage_ending_heart",
                Theme = QuestHUDTheme.MainGold,
                Icon = QuestHUDIconType.YantraSeal,
                HeroTag = "เป้าหมายสุดท้าย",
                DockTag = "ลานผีตานี",
                HeroTitle = "เข้าหาหัวใจดวงสุดท้าย",
                HeroSubtitle = "เดินเข้าไปทำลายหัวใจดวงสุดท้ายเพื่อยุติเรื่องทั้งหมด",
                DockTitle = "เดินเข้าหาหัวใจดวงสุดท้าย",
                PrimaryWaypoint = _endingController != null
                    ? QuestWaypointTarget.FromPosition(_endingController.HeartWorldPosition, "หัวใจสุดท้าย", QuestHUDTheme.MainGold)
                    : default,
                PeekLines = peekLines
            };
        }

        private List<QuestPeekLine> BuildPeekLines()
        {
            // โชว์สรุปภาพรวมหมู่บ้านเฉพาะเมื่อเข้าช่วงหมู่บ้านแล้ว (ตอนกด [V])
            if (!IsHunterQuestDone() && !_reachedCenterVillage) return null;

            var list = new List<QuestPeekLine>(4);
            int hearts = GetDestroyedHeartCount();
            list.Add(new QuestPeekLine(
                "ทำลายหัวใจเปรต (สลายเปรตทั้งฉาก)",
                $"{hearts}/{TotalPretaHearts}",
                hearts >= TotalPretaHearts,
                QuestHUDTheme.SideSky));

            foreach (var b in _branches)
            {
                list.Add(new QuestPeekLine(
                    b.DisplayName,
                    b.IsFullyCleared ? "ครบ" : $"{b.DoneCount}/2",
                    b.IsFullyCleared,
                    b.IsFullyCleared ? QuestHUDTheme.SuccessEmerald : QuestHUDTheme.MainGold));
            }
            return list;
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private bool IsHunterQuestDone()
        {
            if (_questManager == null || _hunterQuest == null) return true;
            return _questManager.GetState(_hunterQuest) == QuestState.Completed || _questManager.HasPassed(_hunterQuest);
        }

        private int CountHunterDone(out string remainingText)
        {
            int done = 0;
            var missing = new List<string>(3);
            var objs = _hunterQuest.Objectives;
            for (int i = 0; i < objs.Count; i++)
            {
                int c = _questManager.GetObjectiveCount(_hunterQuest, i);
                if (c >= objs[i].requiredCount)
                {
                    done++;
                }
                else
                {
                    string id = objs[i].id ?? "";
                    if (id.IndexOf("Gun", StringComparison.OrdinalIgnoreCase) >= 0) missing.Add("ปืน");
                    else if (id.IndexOf("Heal", StringComparison.OrdinalIgnoreCase) >= 0) missing.Add("วัตถุดิบฮีล");
                    else if (id.IndexOf("Bullet", StringComparison.OrdinalIgnoreCase) >= 0) missing.Add("กระสุน");
                    else missing.Add(string.IsNullOrEmpty(objs[i].description) ? id : objs[i].description);
                }
            }
            remainingText = string.Join(", ", missing);
            return done;
        }

        private int GetSealedTreeCount()
        {
            int fromQuest = _treesQuest != null ? _treesQuest.CurrentCount : 0;
            int fromSeals = 0;
            if (_centerTreeSeal != null && _centerTreeSeal.HasSealState && _centerTreeSeal.IsSealed != _centerTreeSeal.StartSealed)
                fromSeals++;
            foreach (var b in _branches)
                if (b.IsTreeSealed) fromSeals++;

            return Mathf.Clamp(Mathf.Max(fromQuest, fromSeals), 0, TotalTrees);
        }

        private int GetDestroyedHeartCount()
        {
            int fromQuest = _pretaQuest != null ? _pretaQuest.CurrentCount : 0;
            int fromLevers = 0;
            foreach (var b in _branches)
                if (b.IsHeartDestroyed) fromLevers++;

            return Mathf.Clamp(Mathf.Max(fromQuest, fromLevers), 0, TotalPretaHearts);
        }

        private Transform FindNearestUnsealedTree(out string label)
        {
            label = "ต้นไม้ผ้าสามสี";
            Vector3 p = _player != null ? _player.position : Vector3.zero;
            Transform best = null;
            float bestDist = float.MaxValue;

            if (_centerTreeSeal != null && !(_centerTreeSeal.HasSealState && _centerTreeSeal.IsSealed != _centerTreeSeal.StartSealed))
            {
                label = "ต้นไม้ (กลางหมู่บ้าน)";
                return _centerTreeSeal.transform;
            }

            foreach (var b in _branches)
            {
                if (b.TreeSeal == null || b.IsTreeSealed) continue;
                float d = Vector3.Distance(p, b.TreeSeal.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = b.TreeSeal.transform;
                    label = $"ต้นไม้ ({b.DisplayName})";
                }
            }

            return best;
        }

        private Transform FindNearestUnbrokenHeart()
        {
            if (GetDestroyedHeartCount() >= TotalPretaHearts) return null;
            Vector3 p = _player != null ? _player.position : Vector3.zero;
            Transform best = null;
            float bestDist = float.MaxValue;

            foreach (var b in _branches)
            {
                if (b.HeartAnchor == null || b.IsHeartDestroyed) continue;
                float d = Vector3.Distance(p, b.HeartAnchor.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = b.HeartAnchor;
                }
            }
            return best;
        }

        private void ResolvePlayer()
        {
            if (_player != null) return;
            var loc = PlayerLookup.Find<PlayerLocomotion>("Player");
            if (loc != null) _player = loc.transform;
        }

        private Transform FindTransformByName(string containsOrExact)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (string.Equals(t.name.Trim(), containsOrExact, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return null;
        }

        private Transform FindTransformByPathContains(string pathFragment)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (GetHierarchyPath(t).IndexOf(pathFragment, StringComparison.OrdinalIgnoreCase) >= 0)
                        return t;
                }
            }
            return null;
        }

        private static string GetHierarchyPath(Transform t)
        {
            if (t == null) return string.Empty;
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
    }
}
