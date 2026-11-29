using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Saves which tutorials the player has already seen.
// Put it on the player root (next to PlayerSaveable), NOT on the UI:
// UIRoot survives scene loads and TutorialScreen starts disabled, so Start / Restore would not run.
public class TutorialSaveable : SaveableBehaviour<TutorialSaveable.SaveData>
{
    [Serializable]
    public class SaveData { public List<string> seenTutorials = new List<string>(); }

    protected override string DefaultKey => "tutorials";

    private bool warnedOnUI;

    // Copies left on the TutorialScreen (UIRoot) do nothing. The screen switches itself off in Awake,
    // so such a copy only wakes up when a tutorial opens: it takes the "tutorials" id from the player's
    // copy, then removes it when the screen closes, and tutorials stop being saved after that.
    private bool IsOnTutorialScreen()
    {
        if (GetComponentInParent<TutorialScreen>(true) == null) return false;

        if (!warnedOnUI)
        {
            warnedOnUI = true;
            Debug.LogWarning($"[Save] TutorialSaveable on {name} (tutorial UI) is ignored. " +
                             "The one on the player saves tutorials; this one can be removed.", this);
        }
        return true;
    }

    protected override void OnEnable()
    {
        if (IsOnTutorialScreen()) return;
        base.OnEnable();
    }

    protected override void Start()
    {
        if (IsOnTutorialScreen()) return;
        base.Start();
    }

    protected override SaveData Capture() =>
        new SaveData { seenTutorials = new List<string>(TutorialScreen.SeenKeys) };

    // Merge instead of replace: Retry after death loads an OLDER save, and a tutorial already
    // shown in this run (e.g. Tut_Pret near the Pret) must not show again.
    protected override void Restore(SaveData state, int version)
    {
        var keys = new List<string>(TutorialScreen.SeenKeys);
        if (state.seenTutorials != null) keys.AddRange(state.seenTutorials);
        TutorialScreen.RestoreSeen(keys);
    }

    // Clear the list when the main menu loads; Restore (in Start) fills it again from the save.
    // Without this, a New Game in the same run would keep the old list.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Init()
    {
        // Domain Reload is off, so unsubscribe first to avoid adding the handler twice.
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Additive loads (UI, sub-scenes) are not a new level, keep the list.
        if (mode != LoadSceneMode.Single) return;

        // Only the main menu starts a fresh list (New Game / Continue both go through it).
        // Retry after death reloads the gameplay scene directly: keep what was already shown.
        SceneLoader loader = SceneLoader.Instance;
        if (loader != null && loader.Catalog != null && loader.Catalog.IsMainMenu(scene.name))
            TutorialScreen.ResetSeen();
    }
}
