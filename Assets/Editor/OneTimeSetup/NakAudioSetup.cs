using System.Text;
using UnityEditor;
using UnityEngine;
using Yuki.Learning.StateMachine.ScriptableObjects;

// ใส่เสียงมือนาค — เมนู Tools > Yantra > Setup (ใช้ครั้งเดียว) > Setup Nak Audio (ใส่เสียงนาค)
//
// PNak TypeA(PretMinnion).prefab (TypeB เป็น Variant ได้ตามไปเอง)
//   EnemyController ← GhostAudio (ให้ action ใน table เล่นเสียงได้)
//   GrabQTE         ← GrabQTESound: จับ / กด E / หลุด / แพ้ / สำลักวนตอนโดนจับ
// PNakTypeA_TransitionTable (TypeB ใช้ State ชุดเดียวกัน)
//   Trigger_State   ← Nak_Emerge (ครั้งเดียว) + Nak_Flick_Loop (วนตอนมือโผล่รอ)
//   NotActive_State ← Nak_Retract (ครั้งเดียว ข้ามตอนเริ่มเกม — ตอนเกิดมืออยู่ใต้ดินอยู่แล้ว)
// PNakTypeB_TransitionTable_Variant
//   Navigator_State      ← Nak_Drag_Loop (วนตอนลากผู้เล่น)
//   BackSpawnPoint_State ← Nak_Burrow_Loop (วนตอนมุดกลับจุดเกิด)
//
// ถามยืนยันก่อนแก้ / กดซ้ำได้ไม่เบิ้ล / ใช้เสร็จแล้วลบไฟล์นี้ทิ้งได้
public static class NakAudioSetup
{
    private const string PrefabPath = "Assets/Prefab/Character/Enemy/Boss/Pret/PNak TypeA(PretMinnion).prefab";
    private const string TableA = "Assets/ScriptableObject/StateMachine/Specific/Character/Enemy/Boss/Pret/PNakTypeA_TransitionTable.asset";
    private const string TableB = "Assets/ScriptableObject/StateMachine/Specific/Character/Enemy/Boss/Pret/PNakTypeB_TransitionTable_Variant.asset";
    private const string IdFolder = "Assets/ScriptableObject/Sound/ID/Ghost/Nak/";

    private struct TableEntry
    {
        public string Table, State, Action, Sound;
        public PlayGhostAudioActionSO.Mode Mode;
        public float Delay, Fade;
        public bool SkipFirst;

        public TableEntry(string table, string state, string action, PlayGhostAudioActionSO.Mode mode, string sound,
                          float delay = 0f, float fade = 0.3f, bool skipFirst = false)
        {
            Table = table; State = state; Action = action; Mode = mode; Sound = sound;
            Delay = delay; Fade = fade; SkipFirst = skipFirst;
        }
    }

    private static readonly TableEntry[] TableEntries =
    {
        new TableEntry(TableA, "Trigger_State",   "Nak_Emerge_Audio",  PlayGhostAudioActionSO.Mode.Once,        "Nak_Emerge"),
        new TableEntry(TableA, "Trigger_State",   "Nak_Flick_Audio",   PlayGhostAudioActionSO.Mode.LoopInState, "Nak_Flick_Loop", 0f, 0.5f),
        new TableEntry(TableA, "NotActive_State", "Nak_Retract_Audio", PlayGhostAudioActionSO.Mode.Once,        "Nak_Retract", 0f, 0.3f, true),
        new TableEntry(TableB, "Navigator_State",      "Nak_Drag_Audio",   PlayGhostAudioActionSO.Mode.LoopInState, "Nak_Drag_Loop", 0f, 0.3f),
        new TableEntry(TableB, "BackSpawnPoint_State", "Nak_Burrow_Audio", PlayGhostAudioActionSO.Mode.LoopInState, "Nak_Burrow_Loop", 0f, 0.5f),
    };

    [MenuItem("Tools/Yantra/Setup (ใช้ครั้งเดียว)/Setup Nak Audio (ใส่เสียงนาค)")]
    private static void Run()
    {
        bool go = EditorUtility.DisplayDialog("Setup Nak Audio",
            "จะแก้ไฟล์พวกนี้ (ของเพื่อน):\n\n" +
            "• PNak TypeA(PretMinnion).prefab — ใส่ GhostAudio + GrabQTESound\n" +
            "• PNakTypeA_TransitionTable — Trigger / NotActive\n" +
            "• PNakTypeB_TransitionTable_Variant — Navigator / BackSpawnPoint\n\n" +
            "ก่อนกด: เซฟฉาก + ออกจาก Prefab Mode + ปิดหน้าต่าง table ให้หมดก่อน\nทำต่อไหม?",
            "ทำเลย", "ยกเลิก");
        if (!go)
            return;

        var report = new StringBuilder();
        SetupPrefab(report);
        report.AppendLine();
        SetupTables(report);

        AssetDatabase.SaveAssets();
        report.AppendLine("\nเทส: เข้าโซนเปรต → เดินใกล้หลุม (มือโผล่) → โดนจับ กด E รัว → หลุด / แพ้ → มือมุดกลับ");
        Debug.Log("[NakAudioSetup]\n" + report);
        EditorUtility.DisplayDialog("Setup Nak Audio", report.ToString(), "ตกลง");
    }

    // ---------- prefab ----------

    private static void SetupPrefab(StringBuilder report)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            report.AppendLine($"✗ หา {PrefabPath} ไม่เจอ");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            StateMachineController controller = root.GetComponentInChildren<StateMachineController>(true);
            GrabQTEInteractAddition qte = root.GetComponentInChildren<GrabQTEInteractAddition>(true);
            if (controller == null || qte == null)
            {
                report.AppendLine("✗ PNak TypeA — ไม่เจอ StateMachineController หรือ GrabQTE");
                return;
            }

            GhostAudio audio = controller.GetComponent<GhostAudio>();
            bool addedAudio = audio == null;
            if (addedAudio)
                audio = controller.gameObject.AddComponent<GhostAudio>();
            Edit(audio, so => so.FindProperty("_autoSteps").boolValue = false);   // มือไม่มีเท้า

            GrabQTESound sound = qte.GetComponent<GrabQTESound>();
            bool addedSound = sound == null;
            if (addedSound)
                sound = qte.gameObject.AddComponent<GrabQTESound>();
            Edit(sound, so =>
            {
                so.FindProperty("_grab").objectReferenceValue = LoadId("Nak_Grab", report);
                so.FindProperty("_holdLoop").objectReferenceValue = LoadId("Nak_Choke_Loop", report);
                so.FindProperty("_mash").objectReferenceValue = LoadId("Nak_Mash", report);
                so.FindProperty("_escape").objectReferenceValue = LoadId("Nak_Escape", report);
                so.FindProperty("_fail").objectReferenceValue = LoadId("Nak_Fail", report);
            });

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool ok);
            report.AppendLine(ok
                ? $"✓ PNak TypeA — GhostAudio{(addedAudio ? " (ใส่ใหม่)" : "")} / GrabQTESound{(addedSound ? " (ใส่ใหม่)" : "")}"
                : "✗ PNak TypeA — เซฟไม่ผ่าน");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // ---------- table ----------

    private static void SetupTables(StringBuilder report)
    {
        foreach (TableEntry e in TableEntries)
        {
            var table = AssetDatabase.LoadAssetAtPath<TransitionTableSO>(e.Table);
            if (table == null)
            {
                report.AppendLine($"✗ หา {System.IO.Path.GetFileName(e.Table)} ไม่เจอ");
                continue;
            }

            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(e.Table);
            StateSO state = FindSub<StateSO>(subAssets, e.State);
            if (state == null)
            {
                report.AppendLine($"✗ {table.name} — ไม่เจอ {e.State}");
                continue;
            }

            SoundID id = LoadId(e.Sound, report);
            if (id == null)
                continue;

            // action ชื่อเดิมมีแล้ว = ใช้ตัวเดิม (กดซ้ำไม่งอก)
            PlayGhostAudioActionSO action = FindSub<PlayGhostAudioActionSO>(subAssets, e.Action);
            if (action == null)
            {
                action = ScriptableObject.CreateInstance<PlayGhostAudioActionSO>();
                action.name = e.Action;
                AssetDatabase.AddObjectToAsset(action, table);
            }

            Edit(action, so =>
            {
                so.FindProperty("_mode").enumValueIndex = (int)e.Mode;
                so.FindProperty("_sound").objectReferenceValue = id;
                so.FindProperty("_delay").floatValue = e.Delay;
                so.FindProperty("_fade").floatValue = e.Fade;
                so.FindProperty("_skipFirstEnter").boolValue = e.SkipFirst;
            });
            EditorUtility.SetDirty(action);

            bool added = AddToState(state, action);
            EditorUtility.SetDirty(table);
            report.AppendLine($"✓ {table.name} / {e.State} ← {e.Sound} ({e.Mode}){(added ? "" : " — มีอยู่แล้ว")}");
        }
    }

    private static bool AddToState(StateSO state, StateActionSO action)
    {
        var so = new SerializedObject(state);
        SerializedProperty list = so.FindProperty("_actions");
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == action)
                return false;

        int index = list.arraySize;
        list.InsertArrayElementAtIndex(index);
        list.GetArrayElementAtIndex(index).objectReferenceValue = action;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(state);
        return true;
    }

    // ---------- ตัวช่วย ----------

    private static SoundID LoadId(string name, StringBuilder report)
    {
        SoundID id = AssetDatabase.LoadAssetAtPath<SoundID>(IdFolder + name + ".asset");
        if (id == null)
            report.AppendLine($"✗ หา {IdFolder}{name}.asset ไม่เจอ");
        return id;
    }

    private static T FindSub<T>(Object[] assets, string exactName) where T : Object
    {
        foreach (Object o in assets)
            if (o is T typed && o.name == exactName)
                return typed;
        return null;
    }

    private static void Edit(Object target, System.Action<SerializedObject> edit)
    {
        var so = new SerializedObject(target);
        edit(so);
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
