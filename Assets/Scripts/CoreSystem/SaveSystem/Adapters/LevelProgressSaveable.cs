using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using SDFcl.GamePlay.Interactable;
using SDFcl.GamePlay.QuestSystem;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

// Saves the level progress that runs on UnityEvents in the scene and had no saver of its own:
//   - QuestState (Lite) counts         e.g. seal the trees -> roots dissolve, levers -> Pret, OutTriggerZone
//   - SealSpellInteractAddition state  trees already sealed
//   - DissolveVFXPlayer state          roots already gone / roots that already faded in
//   - TriggerZone "Trigger Once" zones subtitles, barriers, fog that already happened
//   - one-time levers                  interactors whose InteractorEvent locks them (SetCanInteract false),
//                                      e.g. the Pret heart levers (heart goes straight to its dead pose)
//   - notes already read               NoteVoice (Play Once) stays silent; an InteractorEvent that another
//                                      InteractorEvent on the same object switched off (read-once voice) stays off
//   - Play One Time sequences          already played = do not play again; their SetActiveStep results and the
//                                      state calls of their EventSteps are put back (camera, video, voice skipped)
//   - SubtitleTrigger (Play Once)      voice lines already played stay off
//
// Voice already heard (notes, SubtitleTrigger, read-once note events) is also remembered for the rest of
// the run, so dying before the next save does not replay it either (like the tutorials). It is voice only,
// nothing in the game depends on it. Everything else goes back to the save as before. Main menu = forget.
//
// After loading it puts back the END STATE only:
//   - counts, seals and zones are set silently (no event is fired);
//   - the results of those events are replayed, but only the "state" calls:
//       SetActive, enabled, isTrigger, SetCanInteract, SetHideInteract,
//       ParticleSystem.Play / Stop, ShootableDoor.OnShot.
//     One-shot calls (Subtitle, Sequence, video, camera shot, Repost, PlayDissolve, tutorials...) are
//     skipped, so no cutscene, voice line or camera shot plays again;
//   - QuestEventRelay of quests that are already Completed: same end-state replay of On Completed.
// During normal play (no loading) this script does nothing at all.
//
// Created automatically in every gameplay scene, nothing has to be placed.
// Objects are found by their path in the hierarchy: renaming or moving an object after a save
// loses that object's saved state (it starts as placed in the scene, like a changed SaveId).
// Objects that belong to a character (have a Health) are skipped: enemies use MonsterSaveable.
// Put on something that changes for good when a one-time lever under it is used (e.g. the Pret heart's
// beat and aura). After loading a save where that lever was already used, LevelProgressSaveable calls it
// on every component in the lever's parents. Must be silent: no sound, no animation, no event.
public interface IRestoreAfterLeverUsed
{
    void RestoreAfterLeverUsed(GameObject lever);
}

public class LevelProgressSaveable : SaveableBehaviour<LevelProgressSaveable.SaveData>
{
    [Serializable]
    public class IntEntry
    {
        public string key;
        public int value;
    }

    [Serializable]
    public class BoolEntry
    {
        public string key;
        public bool value;
    }

    [Serializable]
    public class SaveData
    {
        public List<IntEntry> questCounts = new List<IntEntry>();
        public List<BoolEntry> seals = new List<BoolEntry>();
        public List<BoolEntry> dissolved = new List<BoolEntry>();
        public List<string> firedZones = new List<string>();
        public List<string> usedLevers = new List<string>();
        public List<string> readNotes = new List<string>();
        public List<string> offEvents = new List<string>();
        public List<string> playedSequences = new List<string>();
        public List<string> playedSubtitles = new List<string>();
    }

    private const string KeyPrefix = "levelProgress.";

    // Path of every tracked component, taken when the scene loads (before anything can move).
    private readonly Dictionary<global::QuestState, string> quests = new Dictionary<global::QuestState, string>();
    private readonly Dictionary<SealSpellInteractAddition, string> seals = new Dictionary<SealSpellInteractAddition, string>();
    private readonly Dictionary<DissolveVFXPlayer, string> dissolves = new Dictionary<DissolveVFXPlayer, string>();
    private readonly Dictionary<TriggerZone, string> zones = new Dictionary<TriggerZone, string>();
    private readonly Dictionary<BaseInteractor, string> levers = new Dictionary<BaseInteractor, string>();
    // Can Interact as placed in the scene: "used" = it was on and its own event switched it off.
    private readonly Dictionary<BaseInteractor, bool> leverStartEnabled = new Dictionary<BaseInteractor, bool>();
    private readonly Dictionary<NoteVoice, string> notes = new Dictionary<NoteVoice, string>();
    // InteractorEvents that another InteractorEvent on the same object switches off (read once).
    private readonly Dictionary<InteractorEvent, string> onceEvents = new Dictionary<InteractorEvent, string>();
    private readonly Dictionary<InteractorEvent, bool> onceEventStartEnabled = new Dictionary<InteractorEvent, bool>();
    private readonly Dictionary<Sequence, string> sequences = new Dictionary<Sequence, string>();
    private readonly List<Sequence> restoredSequences = new List<Sequence>();
    private readonly Dictionary<SubtitleTrigger, string> subtitleTriggers = new Dictionary<SubtitleTrigger, string>();

    // Voice heard this run, per scene (kept across reloads and deaths, cleared at the main menu).
    private static readonly Dictionary<string, HashSet<string>> heardThisRun = new Dictionary<string, HashSet<string>>();
    private const float RememberInterval = 0.5f;
    private float nextRemember;

    // Filled by Restore, used one frame later to replay end states.
    private readonly List<global::QuestState> restoredQuests = new List<global::QuestState>();
    private readonly List<TriggerZone> restoredZones = new List<TriggerZone>();
    private readonly List<BaseInteractor> restoredLevers = new List<BaseInteractor>();
    private readonly List<SealSpellInteractAddition> restoredSeals = new List<SealSpellInteractAddition>();

    private bool begun;

    protected override string DefaultKey => KeyPrefix + gameObject.scene.name;

    // ------------------------------------------------------------------ Bootstrap

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        // Domain Reload is off, so unsubscribe first to avoid adding the handler twice.
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        heardThisRun.Clear();
    }

    // sceneLoaded runs after every Awake / OnEnable of the scene and before any Start,
    // so states are back before other scripts read them in Start (e.g. QuestDissolveRevealShot).
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        if (SaveManager.Instance == null) return;

        SceneLoader loader = SceneLoader.Instance;
        if (loader != null && loader.Catalog != null && loader.Catalog.IsMainMenu(scene.name))
        {
            heardThisRun.Clear(); // New Game / Continue start from the save only
            return;
        }

        var go = new GameObject("[LevelProgress]");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<LevelProgressSaveable>().Begin(scene);
    }

    private void Begin(Scene scene)
    {
        if (begun) return;
        begun = true;

        Collect(scene, quests, "quest");
        Collect(scene, seals, "seal");
        Collect(scene, dissolves, "dissolve");
        Collect(scene, zones, "zone");
        CollectLevers(scene);
        Collect(scene, notes, "note");
        CollectOnceEvents(scene);
        Collect(scene, sequences, "sequence");
        Collect(scene, subtitleTriggers, "subtitleTrigger");

        RestoreFromSave();
        ApplyHeardThisRun();
        StartCoroutine(ReplayEndStates());
    }

    private void Update()
    {
        if (!begun || Time.unscaledTime < nextRemember) return;
        nextRemember = Time.unscaledTime + RememberInterval;
        RememberHeard();
    }

    // ------------------------------------------------------------------ Voice heard this run

    private HashSet<string> HeardSet()
    {
        string scene = gameObject.scene.name;
        if (!heardThisRun.TryGetValue(scene, out HashSet<string> set))
        {
            set = new HashSet<string>();
            heardThisRun[scene] = set;
        }
        return set;
    }

    private void RememberHeard()
    {
        HashSet<string> set = HeardSet();

        foreach (KeyValuePair<NoteVoice, string> p in notes)
            if (p.Key != null && p.Key.PlayOnce && p.Key.HasBeenRead) set.Add(p.Value);

        foreach (KeyValuePair<SubtitleTrigger, string> p in subtitleTriggers)
            if (p.Key != null && p.Key.PlayOnce && p.Key.HasPlayed) set.Add(p.Value);

        foreach (KeyValuePair<InteractorEvent, string> p in onceEvents)
        {
            if (p.Key == null || p.Key.enabled || !IsVoiceOnly(p.Key)) continue;
            if (onceEventStartEnabled.TryGetValue(p.Key, out bool on) && on) set.Add(p.Value);
        }
    }

    private void ApplyHeardThisRun()
    {
        if (!heardThisRun.TryGetValue(gameObject.scene.name, out HashSet<string> set) || set.Count == 0) return;

        foreach (KeyValuePair<NoteVoice, string> p in notes)
            if (p.Key != null && set.Contains(p.Value)) p.Key.MarkRead();

        foreach (KeyValuePair<SubtitleTrigger, string> p in subtitleTriggers)
            if (p.Key != null && set.Contains(p.Value)) p.Key.MarkPlayed();

        foreach (KeyValuePair<InteractorEvent, string> p in onceEvents)
            if (p.Key != null && set.Contains(p.Value)) p.Key.enabled = false;
    }

    // Only voice calls (note subtitle) — safe to keep after dying before a save.
    private static bool IsVoiceOnly(InteractorEvent e)
    {
        foreach (UnityEventBase evt in new[] { e.InteractEvent, e.EndInteractEvent })
        {
            if (evt == null) continue;
            for (int i = 0; i < evt.GetPersistentEventCount(); i++)
            {
                UnityEngine.Object target = evt.GetPersistentTarget(i);
                if (target == null) continue;
                if (!(target is SuptitleAddition) && !(target is Subtitle)) return false;
            }
        }
        return true;
    }

    // Restore is called from Begin, not from Start.
    protected override void Start() { }

    private static void Collect<T>(Scene scene, Dictionary<T, string> into, string kind) where T : Component
    {
        var used = new HashSet<string>();
        foreach (T c in FindObjectsByType<T>(FindObjectsInactive.Include))
        {
            if (c == null || c.gameObject.scene != scene) continue;
            if (IsSpawnedCopy(c.transform)) continue;
            if (c.GetComponentInParent<Health>(true) != null) continue;
            if (c is DissolveVFXPlayer d && (d.IsLooping || d.GetComponentInChildren<Health>(true) != null)) continue;
            if (c is TriggerZone z && !z.TriggerOnce) continue;

            string key = PathOf(c, kind);
            if (!used.Add(key)) continue; // cannot happen with sibling indexes, but never let two share one
            into[c] = key;
        }
    }

    // One-time levers: an InteractorEvent on the same object switches this interactor off after use.
    private void CollectLevers(Scene scene)
    {
        var used = new HashSet<string>();
        foreach (BaseInteractor lever in FindObjectsByType<BaseInteractor>(FindObjectsInactive.Include))
        {
            if (lever == null || lever.gameObject.scene != scene || IsSpawnedCopy(lever.transform)) continue;
            if (lever.GetComponentInParent<Health>(true) != null) continue;

            // These keep their own state.
            if (lever.GetComponent<InteractableSaveable>() != null || lever.GetComponent<SealSpellInteractAddition>() != null) continue;

            // Shrines must never be saved as locked.
            if (lever.GetComponentInParent<SpawnPoint>(true) != null || lever.GetComponentInChildren<SpawnPoint>(true) != null) continue;

            InteractorEvent[] events = lever.GetComponents<InteractorEvent>();
            bool locksItself = false, callsShrine = false;
            foreach (InteractorEvent e in events)
            {
                locksItself |= EndStateReplay.HasBoolCall(e.InteractEvent, lever, nameof(BaseInteractor.SetCanInteract), false) ||
                               EndStateReplay.HasBoolCall(e.EndInteractEvent, lever, nameof(BaseInteractor.SetCanInteract), false);
                callsShrine |= EndStateReplay.HasTarget<SpawnPoint>(e.InteractEvent) ||
                               EndStateReplay.HasTarget<SpawnPoint>(e.EndInteractEvent);
            }
            if (!locksItself || callsShrine) continue;

            string key = PathOf(lever, "lever");
            if (!used.Add(key)) continue;
            levers[lever] = key;
            leverStartEnabled[lever] = lever.IsInteractEnabled;
        }
    }

    // e.g. Note (1): event A plays the voice, event B on the same object does A.enabled = false.
    private void CollectOnceEvents(Scene scene)
    {
        var used = new HashSet<string>();
        foreach (InteractorEvent target in FindObjectsByType<InteractorEvent>(FindObjectsInactive.Include))
        {
            if (target == null || target.gameObject.scene != scene || IsSpawnedCopy(target.transform)) continue;
            if (target.GetComponentInParent<Health>(true) != null) continue;

            bool switchedOffBySibling = false;
            foreach (InteractorEvent e in target.GetComponents<InteractorEvent>())
            {
                switchedOffBySibling |= EndStateReplay.HasBoolCall(e.InteractEvent, target, "set_enabled", false) ||
                                        EndStateReplay.HasBoolCall(e.EndInteractEvent, target, "set_enabled", false);
            }
            if (!switchedOffBySibling) continue;

            string key = PathOf(target, "onceEvent");
            if (!used.Add(key)) continue;
            onceEvents[target] = key;
            onceEventStartEnabled[target] = target.enabled;
        }
    }

    // ------------------------------------------------------------------ Save

    protected override SaveData Capture()
    {
        if (!begun) return null;

        var data = new SaveData();

        foreach (KeyValuePair<global::QuestState, string> p in quests)
        {
            if (p.Key != null && p.Key.CurrentCount > 0)
                data.questCounts.Add(new IntEntry { key = p.Value, value = p.Key.CurrentCount });
        }

        foreach (KeyValuePair<SealSpellInteractAddition, string> p in seals)
        {
            // A seal that never woke up (object never switched on) has no real state yet.
            if (p.Key != null && p.Key.HasSealState && p.Key.IsSealed != p.Key.StartSealed)
                data.seals.Add(new BoolEntry { key = p.Value, value = p.Key.IsSealed });
        }

        foreach (KeyValuePair<DissolveVFXPlayer, string> p in dissolves)
        {
            // Switched off = already reset by its OnDisable (it starts again as placed when switched on).
            if (p.Key != null && p.Key.isActiveAndEnabled)
                data.dissolved.Add(new BoolEntry { key = p.Value, value = p.Key.IsDissolved });
        }

        foreach (KeyValuePair<TriggerZone, string> p in zones)
        {
            if (p.Key != null && p.Key.IsConsumed) data.firedZones.Add(p.Value);
        }

        foreach (KeyValuePair<BaseInteractor, string> p in levers)
        {
            if (p.Key == null) continue;
            bool startedOn = leverStartEnabled.TryGetValue(p.Key, out bool on) && on;
            if (startedOn && !p.Key.IsInteractEnabled) data.usedLevers.Add(p.Value);
        }

        foreach (KeyValuePair<NoteVoice, string> p in notes)
        {
            if (p.Key != null && p.Key.PlayOnce && p.Key.HasBeenRead) data.readNotes.Add(p.Value);
        }

        foreach (KeyValuePair<InteractorEvent, string> p in onceEvents)
        {
            if (p.Key == null) continue;
            bool startedOn = onceEventStartEnabled.TryGetValue(p.Key, out bool on) && on;
            if (startedOn && !p.Key.enabled) data.offEvents.Add(p.Value);
        }

        foreach (KeyValuePair<Sequence, string> p in sequences)
        {
            if (p.Key != null && p.Key.PlayOneTime && p.Key.HasPlayed) data.playedSequences.Add(p.Value);
        }

        foreach (KeyValuePair<SubtitleTrigger, string> p in subtitleTriggers)
        {
            if (p.Key != null && p.Key.PlayOnce && p.Key.HasPlayed) data.playedSubtitles.Add(p.Value);
        }

        return data;
    }

    // ------------------------------------------------------------------ Load

    protected override void Restore(SaveData state, int version)
    {
        int questCount = 0, sealCount = 0, rootCount = 0, zoneCount = 0;

        Dictionary<string, int> counts = ToMap(state.questCounts);
        foreach (KeyValuePair<global::QuestState, string> p in quests)
        {
            if (p.Key == null || !counts.TryGetValue(p.Value, out int count) || count <= 0) continue;
            p.Key.RestoreCount(count);
            restoredQuests.Add(p.Key);
            questCount++;
        }

        Dictionary<string, bool> sealStates = ToMap(state.seals);
        foreach (KeyValuePair<SealSpellInteractAddition, string> p in seals)
        {
            if (p.Key == null || !sealStates.TryGetValue(p.Value, out bool isSealed)) continue;
            p.Key.RestoreSealed(isSealed);
            if (isSealed != p.Key.StartSealed) restoredSeals.Add(p.Key);
            sealCount++;
        }

        Dictionary<string, bool> dissolveStates = ToMap(state.dissolved);
        foreach (KeyValuePair<DissolveVFXPlayer, string> p in dissolves)
        {
            DissolveVFXPlayer d = p.Key;
            if (d == null || !dissolveStates.TryGetValue(p.Value, out bool gone)) continue;

            bool wasGone = d.IsDissolved;
            if (gone)
            {
                d.SetDissolvedImmediately();
                // Same end state as a normal dissolve (e.g. its collider becomes a trigger).
                // Not for "Start Dissolved" ones: they start gone without that event in normal play too.
                if (!wasGone && !d.StartsDissolved) EndStateReplay.Apply(d.DissolveFinishedEvent, d);
            }
            else
            {
                d.SetVisibleImmediately();
            }
            if (gone != wasGone) rootCount++;
        }

        var fired = new HashSet<string>(state.firedZones ?? new List<string>());
        foreach (KeyValuePair<TriggerZone, string> p in zones)
        {
            if (p.Key == null || !fired.Contains(p.Value)) continue;
            p.Key.MarkConsumed();
            restoredZones.Add(p.Key);
            zoneCount++;
        }

        var usedLevers = new HashSet<string>(state.usedLevers ?? new List<string>());
        foreach (KeyValuePair<BaseInteractor, string> p in levers)
        {
            if (p.Key == null || !usedLevers.Contains(p.Value)) continue;
            p.Key.SetCanInteract(false); // locked right away; the rest of its end state comes one frame later
            restoredLevers.Add(p.Key);
        }

        int noteCount = 0;
        var readNotes = new HashSet<string>(state.readNotes ?? new List<string>());
        foreach (KeyValuePair<NoteVoice, string> p in notes)
        {
            if (p.Key == null || !readNotes.Contains(p.Value)) continue;
            p.Key.MarkRead();
            noteCount++;
        }

        var offEvents = new HashSet<string>(state.offEvents ?? new List<string>());
        foreach (KeyValuePair<InteractorEvent, string> p in onceEvents)
        {
            if (p.Key == null || !offEvents.Contains(p.Value)) continue;
            p.Key.enabled = false;
            noteCount++;
        }

        var played = new HashSet<string>(state.playedSequences ?? new List<string>());
        foreach (KeyValuePair<Sequence, string> p in sequences)
        {
            if (p.Key == null || !p.Key.PlayOneTime || !played.Contains(p.Value)) continue;
            p.Key.MarkPlayed();
            restoredSequences.Add(p.Key);
        }

        int subtitleCount = 0;
        var playedSubtitles = new HashSet<string>(state.playedSubtitles ?? new List<string>());
        foreach (KeyValuePair<SubtitleTrigger, string> p in subtitleTriggers)
        {
            if (p.Key == null || !p.Key.PlayOnce || !playedSubtitles.Contains(p.Value)) continue;
            p.Key.MarkPlayed();
            subtitleCount++;
        }

        Debug.Log($"[Save] Level progress restored: {questCount} quest counts, {sealCount} seals, " +
                  $"{rootCount} dissolve objects changed, {zoneCount} fired zones, {restoredLevers.Count} used levers, " +
                  $"{noteCount} read notes, {restoredSequences.Count} played sequences, {subtitleCount} voice triggers.", this);
    }

    // One frame later (after every Start, and after QuestManager has loaded the quests),
    // put back what the restored events had done.
    private IEnumerator ReplayEndStates()
    {
        yield return null;

        float waited = 0f;
        while (QuestManager.Instance != null && !QuestManager.Instance.IsReady && waited < 5f)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        int calls = 0;

        foreach (TriggerZone zone in restoredZones)
        {
            if (zone == null) continue;
            foreach (TriggerZoneEvents events in zone.GetComponents<TriggerZoneEvents>())
                calls += EndStateReplay.Apply(events.EnterEvent, events);
        }

        // Played sequences: lasting results in step order (camera, wait, player lock, video, voice are skipped).
        foreach (Sequence sequence in restoredSequences)
        {
            if (sequence == null || sequence.Steps == null) continue;
            foreach (SequenceStep step in sequence.Steps)
            {
                if (step is SetActiveStep setActive && setActive.Target != null)
                {
                    setActive.Target.SetActive(setActive.TargetActive);
                    calls++;
                }
                else if (step is EventStep eventStep)
                {
                    calls += EndStateReplay.Apply(eventStep.ActionEvent, eventStep);
                }
            }
            calls += EndStateReplay.Apply(sequence.FinishedEvent, sequence);
        }

        foreach (global::QuestState quest in restoredQuests)
        {
            if (quest == null) continue;
            int count = quest.CurrentCount;

            // QuestObjectiveEventsLite hooked to OnObjectiveUpdate: every count reached so far.
            UnityEventBase update = quest.OnObjectiveUpdate;
            for (int i = 0; i < update.GetPersistentEventCount(); i++)
            {
                if (update.GetPersistentTarget(i) is QuestObjectiveEventsLite lite &&
                    update.GetPersistentMethodName(i) == nameof(QuestObjectiveEventsLite.HandleObjectiveUpdate))
                {
                    foreach (UnityEvent reached in lite.EventsUpTo(count))
                        calls += EndStateReplay.Apply(reached, lite);
                }
            }

            if (count >= quest.ObjectiveCount)
                calls += EndStateReplay.Apply(quest.OnComplate, quest);
        }

        QuestManager manager = QuestManager.Instance;
        if (manager != null && manager.IsReady)
        {
            foreach (QuestEventRelay relay in FindObjectsByType<QuestEventRelay>(FindObjectsInactive.Include))
            {
                if (relay == null || relay.gameObject.scene != gameObject.scene || relay.Quest == null) continue;
                if (manager.GetCompletionCount(relay.Quest) <= 0) continue;
                calls += EndStateReplay.Apply(relay.CompletedEvent, relay);
            }
        }

        // Used levers: lock / hide / objects on-off from their own events (Repost, animations and
        // sounds are skipped), and a Pret heart behind the lever goes straight to its dead pose.
        foreach (BaseInteractor lever in restoredLevers)
        {
            if (lever == null) continue;
            foreach (InteractorEvent e in lever.GetComponents<InteractorEvent>())
            {
                calls += EndStateReplay.Apply(e.InteractEvent, e);
                calls += EndStateReplay.Apply(e.EndInteractEvent, e);
            }
            lever.SetCanInteract(false);

            // e.g. Pret heart: beat stops, dead pose, aura off
            foreach (IRestoreAfterLeverUsed part in lever.GetComponentsInParent<IRestoreAfterLeverUsed>(true))
                part.RestoreAfterLeverUsed(lever.gameObject);
        }

        // Sealed trees: their OnSealed / OnUnsealed end state (lock + hide the interact focus, objects on/off).
        foreach (SealSpellInteractAddition seal in restoredSeals)
        {
            if (seal == null) continue;
            calls += EndStateReplay.Apply(seal.IsSealed ? seal.OnSealed : seal.OnUnsealed, seal);
        }

        if (calls > 0) Debug.Log($"[Save] Level progress: put back {calls} end-state calls.", this);
    }

    // ------------------------------------------------------------------ Helpers

    private static Dictionary<string, int> ToMap(List<IntEntry> list)
    {
        var map = new Dictionary<string, int>();
        if (list == null) return map;
        foreach (IntEntry e in list)
            if (e != null && !string.IsNullOrEmpty(e.key)) map[e.key] = e.value;
        return map;
    }

    private static Dictionary<string, bool> ToMap(List<BoolEntry> list)
    {
        var map = new Dictionary<string, bool>();
        if (list == null) return map;
        foreach (BoolEntry e in list)
            if (e != null && !string.IsNullOrEmpty(e.key)) map[e.key] = e.value;
        return map;
    }

    // "kind/Root#0/Child#3/Object#1:0" — name + sibling index for every level, then which
    // component of that type on the object, so objects with the same name never share a key.
    private static string PathOf(Component c, string kind)
    {
        var sb = new StringBuilder();
        for (Transform t = c.transform; t != null; t = t.parent)
            sb.Insert(0, "/" + t.name + "#" + t.GetSiblingIndex());

        Component[] same = c.GetComponents(c.GetType());
        int index = Array.IndexOf(same, c);

        return kind + sb + ":" + index;
    }

    // Instantiated at runtime (pools, spawners): not part of the scene file, no stable path.
    private static bool IsSpawnedCopy(Transform t)
    {
        for (; t != null; t = t.parent)
            if (t.name.EndsWith("(Clone)")) return true;
        return false;
    }

    // ------------------------------------------------------------------ End-state replay

    // Runs only the "state" calls of a UnityEvent; everything else in it is skipped.
    // Unity keeps the call arguments private, so they are read by reflection
    // (same field names since Unity 4.6; if they ever change, nothing is replayed and a warning shows).
    private static class EndStateReplay
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        private static readonly FieldInfo GroupField = typeof(UnityEventBase).GetField("m_PersistentCalls", Private);
        private static readonly FieldInfo CallsField = GroupField?.FieldType.GetField("m_Calls", Private);
        private static readonly Type CallType = typeof(UnityEventBase).Assembly.GetType("UnityEngine.Events.PersistentCall");
        private static readonly FieldInfo ModeField = CallType?.GetField("m_Mode", Private);
        private static readonly FieldInfo ArgsField = CallType?.GetField("m_Arguments", Private);
        private static readonly FieldInfo StateField = CallType?.GetField("m_CallState", Private);
        private static readonly FieldInfo BoolField = ArgsField?.FieldType.GetField("m_BoolArgument", Private);

        private static readonly HashSet<string> BoolMethods = new HashSet<string>
        {
            "SetActive", "set_enabled", "set_isTrigger", "SetCanInteract", "SetHideInteract"
        };

        private static bool warned;

        private static bool Readable =>
            CallsField != null && ModeField != null && ArgsField != null && StateField != null && BoolField != null;

        // Does the event have an active "method(value)" call on exactly this target?
        public static bool HasBoolCall(UnityEventBase evt, UnityEngine.Object target, string method, bool value)
        {
            if (evt == null || !Readable) return false;
            if (!(CallsField.GetValue(GroupField.GetValue(evt)) is IList calls)) return false;

            for (int i = 0; i < calls.Count; i++)
            {
                object call = calls[i];
                if (call == null || (UnityEventCallState)StateField.GetValue(call) == UnityEventCallState.Off) continue;
                if ((PersistentListenerMode)ModeField.GetValue(call) != PersistentListenerMode.Bool) continue;
                if (evt.GetPersistentMethodName(i) != method || evt.GetPersistentTarget(i) != target) continue;
                if ((bool)BoolField.GetValue(ArgsField.GetValue(call)) == value) return true;
            }
            return false;
        }

        // Does any call of the event go to a component of this type?
        public static bool HasTarget<T>(UnityEventBase evt) where T : UnityEngine.Object
        {
            if (evt == null) return false;
            for (int i = 0; i < evt.GetPersistentEventCount(); i++)
                if (evt.GetPersistentTarget(i) is T) return true;
            return false;
        }

        public static int Apply(UnityEventBase evt, UnityEngine.Object context)
        {
            if (evt == null) return 0;

            if (!Readable)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning("[Save] Level progress: cannot read UnityEvent calls in this Unity version. " +
                                     "End states are not put back after loading.");
                }
                return 0;
            }

            if (!(CallsField.GetValue(GroupField.GetValue(evt)) is IList calls)) return 0;

            int applied = 0;
            for (int i = 0; i < calls.Count; i++)
            {
                object call = calls[i];
                if (call == null || (UnityEventCallState)StateField.GetValue(call) == UnityEventCallState.Off) continue;

                UnityEngine.Object target = evt.GetPersistentTarget(i);
                string method = evt.GetPersistentMethodName(i);
                if (target == null || string.IsNullOrEmpty(method)) continue;

                var mode = (PersistentListenerMode)ModeField.GetValue(call);
                try
                {
                    if (mode == PersistentListenerMode.Bool && BoolMethods.Contains(method))
                    {
                        bool value = (bool)BoolField.GetValue(ArgsField.GetValue(call));
                        if (Invoke(target, method, typeof(bool), value)) applied++;
                    }
                    else if (mode == PersistentListenerMode.Void && IsStateCall(target, method))
                    {
                        if (Invoke(target, method, null, null)) applied++;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogException(e, context);
                }
            }
            return applied;
        }

        private static bool IsStateCall(UnityEngine.Object target, string method) =>
            (target is ParticleSystem && (method == "Play" || method == "Stop")) ||
            (target is ShootableDoor && method == nameof(ShootableDoor.OnShot));

        private static bool Invoke(UnityEngine.Object target, string method, Type argType, object arg)
        {
            Type[] types = argType != null ? new[] { argType } : Type.EmptyTypes;
            MethodInfo m = target.GetType().GetMethod(method, BindingFlags.Public | BindingFlags.Instance, null, types, null);
            if (m == null) return false;
            m.Invoke(target, argType != null ? new[] { arg } : null);
            return true;
        }
    }
}
