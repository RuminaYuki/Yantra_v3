using System;
using System.Collections;
using System.Collections.Generic;
using SDFcl.GamePlay.Interactable;
using UnityEngine;

namespace SDFcl.GamePlay.QuestSystem
{
    // Reads the Level 1 quest systems (QuestManager graph, QuestState lite, EnemyGroupTracker, Ending)
    // and turns them into one HUD state + a transition, without touching the scene wiring.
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

        private const string QuestWoods = "q_woods";
        private const string QuestVillage = "q_village";
        private const string QuestTrees = "q_trees";
        private const string QuestTani = "q_tani";
        private const string QuestCombat = "q_combat";

        private const string StageTaxi = "stage_taxi_to_forest";
        private const string StageFirstGhost = "stage_first_ghost_fight";
        private const string StageForestWalk = "stage_forest_walk";
        private const string StageHunterHouse = "stage_hunter_house";
        private const string StageForestExit = "stage_clear_forest_exit";
        private const string StageReadNote = "stage_read_note";
        private const string StageNawinHouse = "stage_nawin_house";
        private const string StageNawinNote = "stage_nawin_note";
        private const string StageFirstTree = "stage_first_tree";
        private const string StageHub = "stage_seal_trees_hub";
        private const string StageToTani = "stage_to_tanee";
        private const string StageTaniBoss = "combat_tanee_boss";
        private const string StageEnding = "stage_ending_heart";
        private const string BranchPrefix = "stage_branch_";
        private const string CombatPrefix = "combat_area_";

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
        private Transform _nawinNoteAnchor;
        private BaseInteractor _nawinNoteInteractor;
        private Action<GameObject> _nawinNoteHandler;
        private bool _nawinNoteRead;

        private readonly List<BranchInfo> _branches = new List<BranchInfo>();
        private BranchInfo _activeBranch;

        private EnemyGroupTracker _activeEncounter;
        private EnemyGroupTracker _taneeTracker;
        private Transform _taneeAnchor;
        private EndingCutsceneController _endingController;

        private bool _initialized;
        private float _nextPollTime;
        private bool _wasNearHunter;
        private bool _reachedCenterVillage;
        private bool _pendingRefresh;

        private QuestHUDState _lastState;
        private string _stageBeforeCombat;
        private string _questBeforeCombat;
        private bool _encounterJustCleared;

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
            _lastState = null;
            QuestHUDService.Clear();
        }

        private IEnumerator Start()
        {
            // Wait for QuestManager.Start and save replay to finish
            yield return null;
            yield return null;

            DiscoverSceneObjects();
            SubscribeSceneListeners();
            DetectInitialSpatialContext();

            _initialized = true;

            bool isMidProgress = GetSealedTreeCount() > 0 || GetDestroyedHeartCount() > 0 ||
                                 (_openSealQuest != null && _openSealQuest.CurrentCount > 0);
            RefreshState(quiet: isMidProgress);
        }

        private void Update()
        {
            if (!_initialized) return;

            if (_pendingRefresh)
            {
                _pendingRefresh = false;
                RefreshState();
            }

            if (Time.unscaledTime < _nextPollTime) return;
            _nextPollTime = Time.unscaledTime + PollInterval;

            ResolvePlayer();
            if (_player == null) return;

            bool contextChanged = UpdateSpatialContext();

            if (_activeEncounter != null && !_activeEncounter.IsActiveEncounter)
            {
                if (_activeEncounter.IsRoomCompleted) _encounterJustCleared = true;
                _activeEncounter = null;
                contextChanged = true;
            }

            if (contextChanged)
                RefreshState();
        }

        // =====================================================================
        // Scene discovery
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

            foreach (var rep in FindObjectsByType<QuestObjectiveReporter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (rep == null || rep.gameObject.scene != gameObject.scene) continue;
                if (_hunterAnchor == null && rep.transform.position != Vector3.zero)
                {
                    _hunterAnchor = rep.transform;
                    break;
                }
            }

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

            var allSeals = FindObjectsByType<SealSpellInteractAddition>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var seal in allSeals)
            {
                if (seal == null || seal.gameObject.scene != gameObject.scene) continue;
                if (GetHierarchyPath(seal.transform).IndexOf("CenterVillage", StringComparison.OrdinalIgnoreCase) >= 0)
                    _centerTreeSeal = seal;
            }

            // Environment / EnemyLogic also have objects named CenterVillage, pick the one holding the quest logic
            Transform centerRoot = FindLogicRoot("CenterVillage");
            if (_centerTreeSeal != null) _centerAnchor = _centerTreeSeal.transform;
            if (centerRoot != null)
            {
                Transform nawinRoot = null;
                foreach (Transform t in centerRoot.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.Trim();
                    Transform parent = t.parent;
                    string parentName = parent != null ? parent.name : string.Empty;

                    if (n.IndexOf("Nawin", StringComparison.OrdinalIgnoreCase) >= 0 && nawinRoot == null)
                        nawinRoot = t;
                    else if (n == "TriggerEnter" && parentName.IndexOf("Nawin", StringComparison.OrdinalIgnoreCase) >= 0)
                        _nawinHouseAnchor = t;
                    else if (n == "Note" && parentName.IndexOf("CheckPoint", StringComparison.OrdinalIgnoreCase) >= 0)
                        _centerNoteAnchor = t;
                    else if (n == "Note (1)" && parent == centerRoot)
                        _nawinNoteAnchor = t;
                }

                if (_nawinHouseAnchor == null) _nawinHouseAnchor = nawinRoot;
                if (_nawinNoteAnchor != null)
                    _nawinNoteInteractor = _nawinNoteAnchor.GetComponentInChildren<BaseInteractor>(true);
                if (_centerAnchor == null) _centerAnchor = _centerNoteAnchor;
            }

            _branches.Clear();
            TryAddBranch("stepped", "Stepped Mountain", "Stepped mountain", allSeals, allLiteQuests);
            TryAddBranch("watershed", "Watershed Forest", "Watershed forest", allSeals, allLiteQuests);
            TryAddBranch("waterfall", "Waterfall", "WaterFall", allSeals, allLiteQuests);

            _ghostEncounter = FindFirstObjectByType<GhostEncounterCutscene>(FindObjectsInactive.Include);
            if (_ghostEncounter != null)
                _firstGhostTriggerAnchor = _ghostEncounter.transform;

            _enterVillageAnchor = FindTransformByPathContains("Zone1 EnterVillageZone/Mechanic");
            if (_enterVillageAnchor == null)
                _enterVillageAnchor = FindTransformByPathContains("Zone1 EnterVillageZone/Sequence");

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
                    _activeEncounter = tracker;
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
            Transform root = FindLogicRoot(folderName);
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
                _treesQuest.OnObjectiveUpdate.AddListener(HandleTreesUpdate);
            if (_pretaQuest != null)
            {
                _pretaQuest.OnObjectiveUpdate.AddListener(HandlePretaHeartUpdate);
                _pretaQuest.OnComplate.AddListener(HandlePretaHeartComplete);
            }
            if (_ghostEncounter != null)
                _ghostEncounter.OnFinished.AddListener(HandleGhostEncounterFinished);
            if (_nawinNoteInteractor != null)
            {
                _nawinNoteHandler = _ => HandleNawinNoteRead();
                _nawinNoteInteractor.OnEndInteract += _nawinNoteHandler;
            }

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
                    b.OnOutQuestHandler = _ => QueueRefresh();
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
                _treesQuest.OnObjectiveUpdate.RemoveListener(HandleTreesUpdate);
            if (_pretaQuest != null)
            {
                _pretaQuest.OnObjectiveUpdate.RemoveListener(HandlePretaHeartUpdate);
                _pretaQuest.OnComplate.RemoveListener(HandlePretaHeartComplete);
            }
            if (_ghostEncounter != null)
                _ghostEncounter.OnFinished.RemoveListener(HandleGhostEncounterFinished);
            if (_nawinNoteInteractor != null && _nawinNoteHandler != null)
                _nawinNoteInteractor.OnEndInteract -= _nawinNoteHandler;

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

        private void QueueRefresh()
        {
            _pendingRefresh = true;
        }

        // =====================================================================
        // Event handlers
        // =====================================================================

        private void HandleNawinNoteRead()
        {
            if (!_initialized || _nawinNoteRead) return;
            if (_openSealQuest != null && _openSealQuest.CurrentCount < 1) return;
            _nawinNoteRead = true;
            QueueRefresh();
        }

        private void HandleGhostEncounterFinished()
        {
            if (!_initialized) return;
            _firstGhostEncountered = true;
            QueueRefresh();
        }

        private void HandleGraphStateChanged(QuestSO quest, QuestState state)
        {
            if (!_initialized || quest != _hunterQuest) return;
            RefreshState();
        }

        private void HandleGraphObjectiveProgressed(QuestSO quest, int index, int newCount)
        {
            if (!_initialized || quest != _hunterQuest) return;
            QuestHUDService.PushFeedback(HunterPickupFeedback(index));
            RefreshState();
        }

        private void HandleGraphCompleted(QuestSO quest, int count)
        {
            if (!_initialized || quest != _hunterQuest) return;
            QuestHUDService.PushFeedback("The root wall withers away");
            RefreshState();
        }

        private void HandleGraphRestored()
        {
            if (!_initialized) return;
            RefreshState(quiet: true);
        }

        private void HandleOpenSealUpdate(int count)
        {
            if (!_initialized) return;
            _reachedCenterVillage = true;
            QueueRefresh();
        }

        private void HandleOpenSealComplete()
        {
            if (!_initialized) return;
            _reachedCenterVillage = true;
            QueueRefresh();
        }

        private void HandleTreesUpdate(int count)
        {
            if (!_initialized) return;
            int clamped = Mathf.Clamp(count, 0, TotalTrees);
            QuestHUDService.PushFeedback(clamped >= TotalTrees
                ? "All sacred trees sealed"
                : $"Sacred tree sealed, the roots wither ({clamped}/{TotalTrees})");
            QueueRefresh();
        }

        private void HandlePretaHeartUpdate(int count)
        {
            if (!_initialized) return;
            int clamped = Mathf.Clamp(count, 0, TotalPretaHearts);
            if (clamped < TotalPretaHearts)
                QuestHUDService.PushFeedback($"Preta heart destroyed ({clamped}/{TotalPretaHearts})");
            QueueRefresh();
        }

        private void HandlePretaHeartComplete()
        {
            if (!_initialized) return;
            QuestHUDService.PushFeedback("All Preta hearts destroyed");
            QueueRefresh();
        }

        private void HandleEnterBranch(BranchInfo branch)
        {
            if (!_initialized || branch == null || _activeBranch == branch) return;
            _activeBranch = branch;
            _reachedCenterVillage = true;
            RefreshState();
        }

        private void HandleExitBranch(BranchInfo branch)
        {
            if (!_initialized || _activeBranch != branch) return;
            _activeBranch = null;
            RefreshState();
        }

        private void HandleEncounterStarted(EnemyGroupTracker tracker)
        {
            if (!_initialized || tracker == null || tracker.gameObject.scene != gameObject.scene) return;
            _activeEncounter = tracker;
            RefreshState();
        }

        private void HandleEncounterProgress(EnemyGroupTracker tracker, int dead, int required)
        {
            if (!_initialized || tracker != _activeEncounter) return;
            RefreshState();
        }

        private void HandleEncounterCleared(EnemyGroupTracker tracker)
        {
            if (!_initialized || tracker == null || tracker.gameObject.scene != gameObject.scene) return;
            if (_activeEncounter == tracker) _activeEncounter = null;
            _encounterJustCleared = true;
            RefreshState();
        }

        // =====================================================================
        // Spatial context (walking in/out, loading mid-way)
        // =====================================================================

        private void DetectInitialSpatialContext()
        {
            ResolvePlayer();
            if (_player == null) return;

            Vector3 p = _player.position;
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

            if (_firstGhostTracker != null && _firstGhostTracker.IsRoomCompleted &&
                _lastState != null && _lastState.Id == StageFirstGhost)
            {
                _encounterJustCleared = true;
                changed = true;
            }

            if (!_reachedCenterVillage && _centerAnchor != null && Vector3.Distance(p, _centerAnchor.position) <= 55f)
            {
                _reachedCenterVillage = true;
                changed = true;
            }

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
        // Push + transition decision
        // =====================================================================

        private void RefreshState(bool quiet = false)
        {
            QuestHUDState state = BuildCurrentState();
            if (state == null)
            {
                _lastState = null;
                QuestHUDService.Clear();
                return;
            }

            QuestHUDTransitionInfo info = DecideTransition(_lastState, state, quiet);
            _lastState = state;
            _encounterJustCleared = false;
            QuestHUDService.PushState(state, info);
        }

        private QuestHUDTransitionInfo DecideTransition(QuestHUDState prev, QuestHUDState next, bool quiet)
        {
            if (prev == null)
                return QuestHUDTransitionInfo.Of(quiet ? QuestHUDTransition.Resume : QuestHUDTransition.NewQuest);

            if (prev.Id == next.Id)
                return QuestHUDTransitionInfo.Of(QuestHUDTransition.Refresh);

            if (quiet)
                return QuestHUDTransitionInfo.Of(QuestHUDTransition.Resume);

            bool prevArea = IsAreaCombat(prev.Id);
            bool nextArea = IsAreaCombat(next.Id);

            // Locked combat room cuts in
            if (nextArea)
            {
                if (!prevArea)
                {
                    _stageBeforeCombat = prev.Id;
                    _questBeforeCombat = prev.QuestKey;
                }
                return QuestHUDTransitionInfo.Of(QuestHUDTransition.Interrupt);
            }

            if (next.Id == StageFirstGhost || next.Id == StageTaniBoss)
                return QuestHUDTransitionInfo.Of(QuestHUDTransition.Interrupt);

            // Back from a combat room
            if (prevArea)
            {
                var back = QuestHUDTransitionInfo.Of(QuestHUDTransition.Resume);
                if (_encounterJustCleared)
                {
                    back.CompletePrevious = true;
                    back.CompleteLabel = "AREA CLEARED";
                }
                if (!string.IsNullOrEmpty(_stageBeforeCombat) && next.Id != _stageBeforeCombat)
                {
                    bool questChanged = next.QuestKey != _questBeforeCombat;
                    back.Transition = questChanged ? QuestHUDTransition.NewQuest : QuestHUDTransition.NextObjective;
                    if (questChanged && !string.IsNullOrEmpty(_questBeforeCombat))
                    {
                        back.BannerTag = "QUEST COMPLETE";
                        back.BannerTitle = QuestTitle(_questBeforeCombat);
                    }
                }
                _stageBeforeCombat = null;
                _questBeforeCombat = null;
                return back;
            }

            if (prev.Id == StageTaniBoss && next.Id == StageEnding)
            {
                return new QuestHUDTransitionInfo
                {
                    Transition = QuestHUDTransition.NextObjective,
                    CompletePrevious = true,
                    CompleteLabel = "OBJECTIVE COMPLETE",
                    BannerTag = "BOSS DEFEATED",
                    BannerTitle = "Nang Tani",
                    BannerSubtitle = "The final heart lies exposed."
                };
            }

            bool prevBranch = prev.Id.StartsWith(BranchPrefix, StringComparison.Ordinal);
            bool nextBranch = next.Id.StartsWith(BranchPrefix, StringComparison.Ordinal);

            if (nextBranch)
                return QuestHUDTransitionInfo.Of(QuestHUDTransition.AreaEnter);

            if (prevBranch && next.QuestKey == prev.QuestKey)
            {
                BranchInfo left = FindBranchByStageId(prev.Id);
                if (left != null && left.IsFullyCleared)
                {
                    return new QuestHUDTransitionInfo
                    {
                        Transition = QuestHUDTransition.NextObjective,
                        CompletePrevious = true,
                        CompleteLabel = "AREA PURIFIED"
                    };
                }
                return QuestHUDTransitionInfo.Of(QuestHUDTransition.Resume);
            }

            bool forward = StageOrder(next.Id) > StageOrder(prev.Id);
            string label = prev.Id == StageFirstGhost ? "THREAT ELIMINATED" : "OBJECTIVE COMPLETE";

            if (next.QuestKey != prev.QuestKey)
            {
                var info = QuestHUDTransitionInfo.Of(forward ? QuestHUDTransition.NewQuest : QuestHUDTransition.Resume);
                if (forward)
                {
                    info.CompletePrevious = true;
                    info.CompleteLabel = label;
                    info.BannerTag = "QUEST COMPLETE";
                    info.BannerTitle = QuestTitle(prev.QuestKey);
                }
                return info;
            }

            var step = QuestHUDTransitionInfo.Of(forward ? QuestHUDTransition.NextObjective : QuestHUDTransition.Resume);
            step.CompletePrevious = forward;
            step.CompleteLabel = label;
            return step;
        }

        private static bool IsAreaCombat(string id) =>
            !string.IsNullOrEmpty(id) && id.StartsWith(CombatPrefix, StringComparison.Ordinal);

        private static int StageOrder(string id)
        {
            switch (id)
            {
                case StageTaxi: return 0;
                case StageFirstGhost: return 1;
                case StageForestWalk: return 2;
                case StageHunterHouse: return 3;
                case StageForestExit: return 4;
                case StageNawinHouse: return 5;
                case StageNawinNote: return 6;
                case StageReadNote: return 7;
                case StageFirstTree: return 8;
                case StageHub: return 9;
                case StageToTani: return 10;
                case StageTaniBoss: return 11;
                case StageEnding: return 12;
            }
            if (id != null && id.StartsWith(BranchPrefix, StringComparison.Ordinal)) return 9;
            return -1;
        }

        private static string QuestTitle(string questKey)
        {
            switch (questKey)
            {
                case QuestWoods: return "Into the Woods";
                case QuestVillage: return "The Silent Village";
                case QuestTrees: return "Bind the Sacred Trees";
                case QuestTani: return "Nang Tani";
                default: return "Quest";
            }
        }

        private BranchInfo FindBranchByStageId(string id)
        {
            foreach (var b in _branches)
                if (id == BranchPrefix + b.Key) return b;
            return null;
        }

        // =====================================================================
        // State builder (one slot, clear priority)
        // =====================================================================

        private QuestHUDState BuildCurrentState()
        {
            // 1) Locked combat room / Nang Tani arena
            if (_activeEncounter != null && _activeEncounter.IsActiveEncounter)
            {
                if (_activeEncounter == _taneeTracker)
                    return BuildTaniBossState();

                if (_activeEncounter == _firstGhostTracker)
                    return BuildFirstGhostState(_activeEncounter.DeadCount);

                return new QuestHUDState
                {
                    Id = CombatPrefix + GetHierarchyPath(_activeEncounter.transform),
                    QuestKey = QuestCombat,
                    Theme = QuestHUDTheme.CombatRed,
                    Icon = QuestHUDIconType.CombatDanger,
                    HeroTag = "AMBUSH",
                    HeroTitle = "Ghosts Bar the Way",
                    HeroSubtitle = "A ghostly barrier seals the path. Destroy every ghost to break it.",
                    DockTag = "Area Locked",
                    DockTitle = "Destroy the ghosts",
                    CurrentCount = _activeEncounter.DeadCount,
                    TargetCount = _activeEncounter.RequiredTargetCount,
                    KeepVisible = true,
                    FastHeroIntro = true
                };
            }

            // 2) Into the Woods: taxi -> first ghost -> forest -> hunter's house
            bool hunterDone = IsHunterQuestDone();
            if (!hunterDone && _hunterQuest != null && _questManager != null)
            {
                var checklist = BuildHunterChecklist(out int doneItems);
                bool firstGhostDone = _firstGhostTracker == null || _firstGhostTracker.IsRoomCompleted ||
                                      (_player != null && _player.position.z > -38f) || doneItems > 0;

                if (!firstGhostDone)
                {
                    if (_firstGhostEncountered)
                        return BuildFirstGhostState(_firstGhostTracker != null ? _firstGhostTracker.DeadCount : 0);

                    return new QuestHUDState
                    {
                        Id = StageTaxi,
                        QuestKey = QuestWoods,
                        HeroTitle = "Into the Woods",
                        HeroSubtitle = "Follow the trail into the forest.",
                        DockTag = "Into the Woods",
                        DockTitle = "Follow the trail into the forest",
                        PrimaryWaypoint = Wp(_firstGhostTriggerAnchor, "Forest Trail")
                    };
                }

                if (!_wasNearHunter && doneItems == 0)
                {
                    return new QuestHUDState
                    {
                        Id = StageForestWalk,
                        QuestKey = QuestWoods,
                        HeroTitle = "Into the Woods",
                        HeroSubtitle = "Find the hunter's house somewhere in this forest.",
                        DockTag = "Into the Woods",
                        DockTitle = "Reach the hunter's house",
                        PrimaryWaypoint = Wp(_hunterAnchor, "Hunter's House")
                    };
                }

                return new QuestHUDState
                {
                    Id = StageHunterHouse,
                    QuestKey = QuestWoods,
                    HeroTitle = "Into the Woods",
                    HeroSubtitle = "Gather the hunter's gear to break the root wall.",
                    DockTag = "Into the Woods",
                    DockTitle = "Gather the hunter's supplies",
                    CurrentCount = doneItems,
                    TargetCount = _hunterQuest.Objectives.Count,
                    Checklist = checklist,
                    PrimaryWaypoint = Wp(_hunterAnchor, "Hunter's House")
                };
            }

            int sealedTrees = GetSealedTreeCount();
            int openSealCount = _openSealQuest != null ? _openSealQuest.CurrentCount : 0;
            bool centerTreeDone = _centerTreeSeal != null && _centerTreeSeal.HasSealState &&
                                  _centerTreeSeal.IsSealed != _centerTreeSeal.StartSealed;
            bool cluesStarted = openSealCount > 0 || centerTreeDone || sealedTrees > 0;

            // 3) The Silent Village: fight out of the woods
            if (!cluesStarted)
            {
                bool stillInForest = _forestExitTracker != null && !_forestExitTracker.IsRoomCompleted &&
                                     (_player == null || _player.position.z < 135f);
                if (stillInForest)
                {
                    Transform exitWp = _enterVillageAnchor != null ? _enterVillageAnchor : _forestExitTracker.transform;
                    return new QuestHUDState
                    {
                        Id = StageForestExit,
                        QuestKey = QuestVillage,
                        HeroTitle = "The Silent Village",
                        HeroSubtitle = "Fight through the haunted woods and find the village.",
                        DockTag = "The Silent Village",
                        DockTitle = "Fight your way out of the woods",
                        PrimaryWaypoint = Wp(exitWp, "Village Gate")
                    };
                }

                // 4) Nawin's house first (its video counts as clue 1)
                return BuildNawinHouseState();
            }

            if (openSealCount == 0 && !centerTreeDone && sealedTrees == 0)
                return BuildNawinHouseState();

            // 5) After the house: read Nawin's note, it then leads to the note at the save point (clue 2)
            if (openSealCount < 2 && !centerTreeDone && sealedTrees == 0)
            {
                if (!_nawinNoteRead && _nawinNoteAnchor != null)
                {
                    return new QuestHUDState
                    {
                        Id = StageNawinNote,
                        QuestKey = QuestVillage,
                        Icon = QuestHUDIconType.ClueEye,
                        HeroTitle = "The Silent Village",
                        HeroSubtitle = "Nawin left a note behind.",
                        DockTag = "The Silent Village",
                        DockTitle = "Read the note",
                        PrimaryWaypoint = Wp(_nawinNoteAnchor, "Note")
                    };
                }

                return new QuestHUDState
                {
                    Id = StageReadNote,
                    QuestKey = QuestVillage,
                    Icon = QuestHUDIconType.ClueEye,
                    HeroTitle = "The Silent Village",
                    HeroSubtitle = "There is another note in the village.",
                    DockTag = "The Silent Village",
                    DockTitle = "Read the other note",
                    PrimaryWaypoint = Wp(_centerNoteAnchor != null ? _centerNoteAnchor : _centerAnchor, "Note")
                };
            }

            // 6) First sacred tree (village center)
            if (!centerTreeDone && sealedTrees == 0 && _centerTreeSeal != null)
            {
                return new QuestHUDState
                {
                    Id = StageFirstTree,
                    QuestKey = QuestTrees,
                    HeroTitle = "Bind the Sacred Trees",
                    HeroSubtitle = "Cast the seal on the cloth-wrapped tree in the village center.",
                    DockTag = "Bind the Sacred Trees",
                    DockTitle = "Seal the tree in the village center",
                    PrimaryWaypoint = Wp(_centerTreeSeal.transform, "Sacred Tree")
                };
            }

            // 8) Inside one of the three village paths
            if (sealedTrees < TotalTrees && _activeBranch != null && !_activeBranch.IsFullyCleared)
            {
                bool treeDone = _activeBranch.IsTreeSealed;
                bool heartDone = _activeBranch.IsHeartDestroyed;

                var marks = new List<QuestWaypointTarget>(2);
                if (!treeDone && _activeBranch.TreeSeal != null)
                    marks.Add(QuestWaypointTarget.FromTransform(_activeBranch.TreeSeal.transform, "Sacred Tree"));
                if (!heartDone && _activeBranch.HeartAnchor != null)
                    marks.Add(QuestWaypointTarget.FromTransform(_activeBranch.HeartAnchor, "Preta Heart", QuestHUDTheme.SideSky));

                return new QuestHUDState
                {
                    Id = BranchPrefix + _activeBranch.Key,
                    QuestKey = QuestTrees,
                    HeroTag = "AREA",
                    HeroTitle = _activeBranch.DisplayName,
                    HeroSubtitle = "Seal the sacred tree and destroy the Preta heart.",
                    DockTag = _activeBranch.DisplayName,
                    DockTitle = "Cleanse the area",
                    CurrentCount = _activeBranch.DoneCount,
                    TargetCount = 2,
                    Checklist = new List<QuestPeekLine>(2)
                    {
                        new QuestPeekLine("Seal the sacred tree", "", treeDone, QuestHUDTheme.MainGold),
                        new QuestPeekLine("Destroy the Preta heart", "", heartDone, QuestHUDTheme.SideSky)
                    },
                    Waypoints = marks
                };
            }

            // 9) Hub: mark every tree that is still unsealed, hearts show on [V]
            if (sealedTrees < TotalTrees)
            {
                int hearts = GetDestroyedHeartCount();
                var marks = new List<QuestWaypointTarget>(7);
                if (_centerTreeSeal != null && !centerTreeDone)
                    marks.Add(QuestWaypointTarget.FromTransform(_centerTreeSeal.transform, "Village Center"));
                foreach (var b in _branches)
                {
                    if (b.TreeSeal != null && !b.IsTreeSealed)
                        marks.Add(QuestWaypointTarget.FromTransform(b.TreeSeal.transform, b.DisplayName));
                }
                foreach (var b in _branches)
                {
                    if (b.HeartAnchor != null && !b.IsHeartDestroyed)
                        marks.Add(QuestWaypointTarget.FromTransform(b.HeartAnchor, "Preta Heart", QuestHUDTheme.SideSky, isSecondary: true));
                }

                return new QuestHUDState
                {
                    Id = StageHub,
                    QuestKey = QuestTrees,
                    HeroTitle = "Bind the Sacred Trees",
                    HeroSubtitle = "Seal the sacred trees along the village's three paths.",
                    DockTag = "Bind the Sacred Trees",
                    DockTitle = "Seal the sacred trees",
                    CurrentCount = sealedTrees,
                    TargetCount = TotalTrees,
                    Checklist = hearts < TotalPretaHearts
                        ? new List<QuestPeekLine>(1)
                        {
                            new QuestPeekLine("Destroy the Preta hearts", $"{hearts}/{TotalPretaHearts}", false, QuestHUDTheme.SideSky)
                        }
                        : null,
                    Waypoints = marks
                };
            }

            // 10) All trees sealed: go to Nang Tani
            bool taneeDead = _taneeTracker != null && _taneeTracker.IsRoomCompleted;
            if (!taneeDead)
            {
                return new QuestHUDState
                {
                    Id = StageToTani,
                    QuestKey = QuestTani,
                    Theme = QuestHUDTheme.CombatRed,
                    Icon = QuestHUDIconType.CombatDanger,
                    HeroTitle = "Nang Tani",
                    HeroSubtitle = "The roots have withered. Enter the grove and end the curse.",
                    DockTag = "Nang Tani",
                    DockTitle = "Enter Nang Tani's grove",
                    PrimaryWaypoint = _taneeAnchor != null
                        ? QuestWaypointTarget.FromTransform(_taneeAnchor, "Tani's Grove", QuestHUDTheme.CombatRed)
                        : default
                };
            }

            // 11) Boss down: the final heart
            return new QuestHUDState
            {
                Id = StageEnding,
                QuestKey = QuestTani,
                HeroTitle = "Nang Tani",
                HeroSubtitle = "Destroy the last heart and lift the curse.",
                DockTag = "Nang Tani",
                DockTitle = "Destroy the final heart",
                PrimaryWaypoint = _endingController != null
                    ? QuestWaypointTarget.FromPosition(_endingController.HeartWorldPosition, "Final Heart")
                    : default
            };
        }

        private QuestHUDState BuildNawinHouseState()
        {
            return new QuestHUDState
            {
                Id = StageNawinHouse,
                QuestKey = QuestVillage,
                Icon = QuestHUDIconType.ClueEye,
                HeroTitle = "The Silent Village",
                HeroSubtitle = "Search Nawin's house for answers.",
                DockTag = "The Silent Village",
                DockTitle = "Search Nawin's house",
                PrimaryWaypoint = Wp(_nawinHouseAnchor, "Nawin's House")
            };
        }

        private static QuestWaypointTarget Wp(Transform t, string label)
        {
            return t != null ? QuestWaypointTarget.FromTransform(t, label) : default;
        }

        private QuestHUDState BuildFirstGhostState(int dead)
        {
            return new QuestHUDState
            {
                Id = StageFirstGhost,
                QuestKey = QuestWoods,
                Theme = QuestHUDTheme.CombatRed,
                Icon = QuestHUDIconType.CombatDanger,
                HeroTag = "DANGER",
                HeroTitle = "Survive",
                HeroSubtitle = "Block its attack and destroy the Phi Ka.",
                DockTag = "Into the Woods",
                DockTitle = "Destroy the Phi Ka",
                CurrentCount = dead,
                TargetCount = 1,
                KeepVisible = true,
                FastHeroIntro = true
            };
        }

        private QuestHUDState BuildTaniBossState()
        {
            return new QuestHUDState
            {
                Id = StageTaniBoss,
                QuestKey = QuestTani,
                Theme = QuestHUDTheme.CombatRed,
                Icon = QuestHUDIconType.CombatDanger,
                HeroTag = "BOSS",
                HeroTitle = "Nang Tani",
                HeroSubtitle = "Defeat the spirit of the banana grove.",
                DockTag = "Nang Tani",
                DockTitle = "Defeat Nang Tani",
                CurrentCount = _taneeTracker != null ? _taneeTracker.DeadCount : 0,
                TargetCount = 1,
                KeepVisible = true,
                FastHeroIntro = true
            };
        }

        // =====================================================================
        // Helpers
        // =====================================================================

        private bool IsHunterQuestDone()
        {
            if (_questManager == null || _hunterQuest == null) return true;
            return _questManager.GetState(_hunterQuest) == QuestState.Completed || _questManager.HasPassed(_hunterQuest);
        }

        private List<QuestPeekLine> BuildHunterChecklist(out int done)
        {
            done = 0;
            var objs = _hunterQuest.Objectives;
            var list = new List<QuestPeekLine>(objs.Count);
            for (int i = 0; i < objs.Count; i++)
            {
                int required = Mathf.Max(1, objs[i].requiredCount);
                int c = _questManager.GetObjectiveCount(_hunterQuest, i);
                bool ok = c >= required;
                if (ok) done++;

                string counter = required > 1 ? $"{Mathf.Min(c, required)}/{required}" : "";
                list.Add(new QuestPeekLine(HunterItemLabel(objs[i].id, objs[i].description), counter, ok, QuestHUDTheme.MainGold));
            }
            return list;
        }

        private static string HunterItemLabel(string id, string description)
        {
            id = id ?? "";
            if (id.IndexOf("Gun", StringComparison.OrdinalIgnoreCase) >= 0) return "Pick up the gun";
            if (id.IndexOf("Heal", StringComparison.OrdinalIgnoreCase) >= 0) return "Gather the healing ingredients";
            if (id.IndexOf("Bullet", StringComparison.OrdinalIgnoreCase) >= 0) return "Pick up ammo";
            return string.IsNullOrEmpty(description) ? id : description;
        }

        private string HunterPickupFeedback(int index)
        {
            if (_hunterQuest == null || index < 0 || index >= _hunterQuest.Objectives.Count) return "Objective updated";
            string id = _hunterQuest.Objectives[index].id ?? "";
            if (id.IndexOf("Gun", StringComparison.OrdinalIgnoreCase) >= 0) return "Gun acquired";
            if (id.IndexOf("Heal", StringComparison.OrdinalIgnoreCase) >= 0) return "Healing ingredients acquired";
            if (id.IndexOf("Bullet", StringComparison.OrdinalIgnoreCase) >= 0) return "Ammo acquired";
            return "Objective updated";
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
            label = "Sacred Tree";
            Vector3 p = _player != null ? _player.position : Vector3.zero;
            Transform best = null;
            float bestDist = float.MaxValue;

            if (_centerTreeSeal != null && !(_centerTreeSeal.HasSealState && _centerTreeSeal.IsSealed != _centerTreeSeal.StartSealed))
            {
                label = "Sacred Tree (Village Center)";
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
                    label = $"Sacred Tree ({b.DisplayName})";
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

        private Transform FindTransformByName(string exactName)
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (string.Equals(t.name.Trim(), exactName, StringComparison.OrdinalIgnoreCase))
                        return t;
                }
            }
            return null;
        }

        // Picks the object with this name that actually holds quest logic (QuestState / seal / trigger zones)
        private Transform FindLogicRoot(string exactName)
        {
            Transform best = null;
            int bestScore = -1;
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!string.Equals(t.name.Trim(), exactName, StringComparison.OrdinalIgnoreCase)) continue;
                    int score = 0;
                    if (t.GetComponentInChildren<global::QuestState>(true) != null) score += 4;
                    if (t.GetComponentInChildren<SealSpellInteractAddition>(true) != null) score += 2;
                    if (t.GetComponentInChildren<TriggerZone>(true) != null) score += 1;
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = t;
                    }
                }
            }
            return best;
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
