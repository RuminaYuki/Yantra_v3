using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// แก้บั๊ก "Blue gun drop Barrier" — เมนู Tools > Yantra > Setup (ใช้ครั้งเดียว) > Fix Gun Re-Drop (ปืนดรอปซ้ำ บาเรียค้าง)
//
// สาเหตุ: โหลดเซฟแล้ว MonsterSaveable สั่ง Kill() ผีที่ตายไปแล้วซ้ำ → LootDropper ดรอปปืนอีกกระบอก
//         ถ้าเก็บปืนสีนั้นไปแล้ว FlagAddition (Lock When Reached) ไม่ให้กดเก็บ แต่ปืนยังมี RoomLootRequirement
//         EnemyGroupTracker เลยรอให้เก็บของในห้องตลอดไป → บาเรียล็อกไม่เปิด
// วิธีแก้: ใส่ FlagActiveSync (ของทีม) ที่ตัวปืน — Flag สีนั้นเป็นจริงอยู่แล้ว = ปิดตัวเองตอนเกิด
//         ยังไม่เคยเก็บ (ตายก่อนเก็บ) ปืนที่ดรอปซ้ำยังเก็บได้ตามปกติ
//
// แก้ Red Gun.prefab ก่อน แล้ว Green / Blue Variant ใช้ Flag ของตัวเอง (อ่านจาก FlagAddition ของปืนกระบอกนั้น)
// กดซ้ำได้ไม่เบิ้ล / ใช้เสร็จแล้วลบไฟล์นี้ทิ้งได้
public static class GunRedropFixSetup
{
    private const string Folder = "Assets/Prefab/GamePlay/Item Unlock system/";

    // ตัวแม่ต้องมาก่อน ตัว Variant จะได้เห็น component ที่ใส่ไว้แล้ว
    private static readonly string[] Paths =
    {
        Folder + "Red Gun.prefab",
        Folder + "Green Gun Variant.prefab",
        Folder + "Blue Gun Variant.prefab",
    };

    [MenuItem("Tools/Yantra/Setup (ใช้ครั้งเดียว)/Fix Gun Re-Drop (ปืนดรอปซ้ำ บาเรียค้าง)")]
    private static void Run()
    {
        bool go = EditorUtility.DisplayDialog("Fix Gun Re-Drop",
            "จะใส่ FlagActiveSync ให้ปืน (ไฟล์ของเพื่อน):\n\n" +
            "• Red Gun.prefab\n• Green Gun Variant.prefab\n• Blue Gun Variant.prefab\n\n" +
            "มีปืนสีนั้นแล้ว ปืนที่ดรอปซ้ำตอนโหลดเซฟจะหายเอง บาเรียเปิดได้\n\n" +
            "ก่อนกด: เซฟฉาก + ออกจาก Prefab Mode ให้หมดก่อน\nทำต่อไหม?",
            "ทำเลย", "ยกเลิก");
        if (!go)
            return;

        var report = new StringBuilder();
        var failed = new StringBuilder();

        for (int i = 0; i < Paths.Length; i++)
        {
            string path = Paths[i];
            string file = Path.GetFileName(path);
            bool isBase = i == 0;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
            {
                failed.AppendLine($"✗ หา {path} ไม่เจอ");
                continue;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                FlagAddition flagAddition = root.GetComponentInChildren<FlagAddition>(true);
                if (flagAddition == null || !ReadFlag(flagAddition, out Object flag, out bool flagValue))
                {
                    failed.AppendLine($"✗ {file} — ไม่เจอ FlagAddition / Flag ว่าง");
                    continue;
                }

                FlagActiveSync sync = root.GetComponent<FlagActiveSync>();
                if (sync == null)
                {
                    // Variant ควรได้ตัวที่ใส่ใน Red Gun มาแล้ว ไม่ใส่ซ้ำ กันมี 2 ตัว
                    if (!isBase)
                    {
                        failed.AppendLine($"✗ {file} — ไม่เห็น FlagActiveSync จาก Red Gun (กดเมนูซ้ำอีกรอบ)");
                        continue;
                    }
                    sync = root.AddComponent<FlagActiveSync>();
                }

                var so = new SerializedObject(sync);
                so.FindProperty("flag").objectReferenceValue = flag;
                so.FindProperty("flagValue").boolValue = flagValue;
                SerializedProperty targets = so.FindProperty("targets");
                targets.arraySize = 1;
                SerializedProperty target = targets.GetArrayElementAtIndex(0);
                target.FindPropertyRelative("obj").objectReferenceValue = root;
                target.FindPropertyRelative("activeWhenReached").boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path, out bool ok);
                if (ok)
                    report.AppendLine($"✓ {file} — Flag: {flag.name} = {flagValue} → ปิดปืนตัวเอง");
                else
                    failed.AppendLine($"✗ {file} — เซฟไม่ผ่าน");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        string message = report.ToString();
        if (failed.Length > 0)
            message += "\nยังไม่ได้:\n" + failed;
        message += "\nเทส: ฆ่ากระสือที่ Stepped mountain → เก็บปืนฟ้า → ตายให้เกิดที่ checkpoint → เดินเข้าห้อง บาเรียต้องเปิด";

        Debug.Log("[GunRedropFixSetup]\n" + message);
        EditorUtility.DisplayDialog("Fix Gun Re-Drop", message, "ตกลง");
    }

    private static bool ReadFlag(FlagAddition flagAddition, out Object flag, out bool value)
    {
        flag = null;
        value = true;

        var so = new SerializedObject(flagAddition);
        SerializedProperty list = so.FindProperty("ListFlag");
        if (list == null || list.arraySize == 0)
            return false;

        SerializedProperty first = list.GetArrayElementAtIndex(0);
        flag = first.FindPropertyRelative("flagSO").objectReferenceValue;
        value = first.FindPropertyRelative("value").boolValue;
        return flag != null;
    }
}
