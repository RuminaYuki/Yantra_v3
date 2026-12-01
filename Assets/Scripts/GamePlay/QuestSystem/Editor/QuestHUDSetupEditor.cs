#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;

namespace SDFcl.GamePlay.QuestSystem.Editor
{
    /// <summary>
    /// ตัวช่วยเพิ่ม QuestHUD เข้าไปใน UIRoot.prefab ใต้ HUDScreen (ไม่ต้องรันก็เล่นได้เพราะมี QuestHUDAutoBootstrap)
    /// ใช้เมื่ออยากเห็น QuestHUD ใน Prefab เพื่อปรับสี / โหมด Auto-Fade / Waypoint / ปุ่ม [V] / Custom Icons ใน Inspector ถาวร
    /// </summary>
    public static class QuestHUDSetupEditor
    {
        private const string UIRootPrefabPath = "Assets/Prefab/UI/GamePlayUI/UIRoot.prefab";
        private const string BoldFontPath = "Assets/Fonts/RSU Text_Bold SDF.asset";
        private const string RegularFontPath = "Assets/Fonts/RSU Text_Regular SDF.asset";

        [MenuItem("Tools/Yantra/Setup (ใช้ครั้งเดียว)/Add Quest HUD to UIRoot (ปรับแต่งใน Inspector)")]
        private static void AddToUIRoot()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(UIRootPrefabPath);
            if (root == null)
            {
                EditorUtility.DisplayDialog("Quest HUD Setup", $"ไม่พบไฟล์ {UIRootPrefabPath}", "OK");
                return;
            }

            try
            {
                HUDVisibility hud = root.GetComponentInChildren<HUDVisibility>(true);
                if (hud == null)
                {
                    EditorUtility.DisplayDialog("Quest HUD Setup", "ไม่พบ HUDScreen (HUDVisibility) ภายใน UIRoot.prefab", "OK");
                    return;
                }

                QuestHUDController existing = hud.GetComponentInChildren<QuestHUDController>(true);
                GameObject targetGo;
                if (existing != null)
                {
                    targetGo = existing.gameObject;
                }
                else
                {
                    targetGo = new GameObject("QuestHUD", typeof(RectTransform));
                    targetGo.transform.SetParent(hud.transform, false);
                    var rt = (RectTransform)targetGo.transform;
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                    existing = targetGo.AddComponent<QuestHUDController>();
                }

                TMP_FontAsset boldFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BoldFontPath);
                TMP_FontAsset regFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RegularFontPath);

                var so = new SerializedObject(existing);
                if (boldFont != null) so.FindProperty("_titleFont").objectReferenceValue = boldFont;
                if (regFont != null) so.FindProperty("_bodyFont").objectReferenceValue = regFont;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, UIRootPrefabPath);
                Debug.Log("[QuestHUDSetup] เพิ่ม/อัปเดต QuestHUD ใต้ UIRoot/HUDScreen เรียบร้อยแล้ว");
                EditorUtility.DisplayDialog(
                    "Quest HUD Setup",
                    "เพิ่ม QuestHUD ใต้ UIRoot/HUDScreen พร้อมฟอนต์ไทย (RSU Text) เรียบร้อยแล้ว\n\nเปิด UIRoot.prefab → HUDScreen → QuestHUD เพื่อปรับแต่งโหมด Auto-Fade / จุดมาร์ค / ปุ่มกดใน Inspector ได้เลย",
                    "OK");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            AssetDatabase.SaveAssets();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(UIRootPrefabPath);
        }
    }
}
#endif
