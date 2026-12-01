using UnityEngine;
using UnityEngine.SceneManagement;
using Yantra.UI;

namespace SDFcl.GamePlay.QuestSystem
{
    /// <summary>
    /// ติดตั้ง QuestHUDController ใต้ UIRoot/HUDScreen และ Level1QuestHUDBridge ให้ฉากเกมเพลย์อัตโนมัติ
    /// รองรับทั้งการเปิด Reload Scene และปิด Reload Scene (Enter Play Mode Options)
    /// </summary>
    public static class QuestHUDAutoBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        // จำเป็นมากเมื่อปิด "Reload Scene" ใน Enter Play Mode Options เพราะ sceneLoaded จะไม่ยิงตอนกด Play ตรงๆ
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void OnAfterInitialSceneLoad()
        {
            BootstrapScene(SceneManager.GetActiveScene());
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            BootstrapScene(scene);
        }

        private static void BootstrapScene(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;

            SceneLoader loader = SceneLoader.Instance;
            if (loader != null && loader.Catalog != null && loader.Catalog.IsMainMenu(scene.name))
            {
                QuestHUDService.Clear();
                return;
            }

            if (!HasGameplayQuestContent(scene))
            {
                QuestHUDService.Clear();
                return;
            }

            EnsureHUDController();
            EnsureBridge(scene);
        }

        private static bool HasGameplayQuestContent(Scene scene)
        {
            foreach (var q in Object.FindObjectsByType<global::QuestState>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (q != null && q.gameObject.scene == scene) return true;

            foreach (var m in Object.FindObjectsByType<QuestManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (m != null && m.gameObject.scene == scene) return true;

            foreach (var e in Object.FindObjectsByType<EnemyGroupTracker>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (e != null && e.gameObject.scene == scene) return true;

            return false;
        }

        private static void EnsureHUDController()
        {
            if (QuestHUDController.Instance != null) return;

            HUDVisibility hudVisibility = null;
            if (UIManager.Instance != null)
                hudVisibility = UIManager.Instance.GetComponentInChildren<HUDVisibility>(true);
            if (hudVisibility == null)
                hudVisibility = Object.FindFirstObjectByType<HUDVisibility>(FindObjectsInactive.Include);

            if (hudVisibility == null)
            {
                Debug.LogWarning("[QuestHUD] ไม่พบ HUDScreen (HUDVisibility) ในฉากนี้");
                return;
            }

            var existing = hudVisibility.GetComponentInChildren<QuestHUDController>(true);
            if (existing != null)
            {
                if (!existing.gameObject.activeSelf) existing.gameObject.SetActive(true);
                return;
            }

            var go = new GameObject("QuestHUD", typeof(RectTransform));
            go.transform.SetParent(hudVisibility.transform, false);
            go.AddComponent<QuestHUDController>();
            Debug.Log($"[QuestHUD] ติดตั้ง QuestHUD ใต้ {hudVisibility.name} แล้ว");
        }

        private static void EnsureBridge(Scene scene)
        {
            foreach (var existing in Object.FindObjectsByType<Level1QuestHUDBridge>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (existing != null && existing.gameObject.scene == scene) return;

            var go = new GameObject("[Level1QuestHUDBridge]");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<Level1QuestHUDBridge>();
        }
    }
}
