using System.Collections.Generic;
using System.IO;
using System.Text;
using SDFcl.GamePlay.Interactable;
using UnityEditor;
using UnityEngine;

// ใส่เสียงกด E (InteractSoundAddition) ให้ prefab ของที่ interact ได้
// เมนู Tools > Yantra > Setup (ใช้ครั้งเดียว) > Setup Interact Sounds (เสียงกด E)
//
//   Note.prefab        : เปิดโน้ต = หยิบกระดาษ / ปิดโน้ต = วางกระดาษ
//   Bullet.prefab      : หยิบกระสุน
//   Red Gun.prefab     : หยิบปืน (Blue / Green Gun Variant ได้ตามไปเอง)
//   Heal / Homming / Push material : เก็บ mat (ตัว Variant ที่ศัตรูดรอปได้ตามไปเอง)
//   LogicScene.prefab  : ทุกจุดที่มี UnlockSpellAddition (ปลดยันต์ใหม่) = หยิบยันต์
//
// ถามยืนยันก่อนแก้ / กดซ้ำได้ไม่เบิ้ล (มีอยู่แล้วจะตั้งเสียงให้ใหม่) / เซฟ prefab ให้เอง
// ใช้เสร็จแล้วลบไฟล์นี้ทิ้งได้
public static class InteractSoundSetup
{
    private const string IdFolder = "Assets/ScriptableObject/Sound/ID/Interact/";

    private sealed class Target
    {
        public string Path;
        public string Label;
        public string Open;
        public string Close;
        public bool UnlockSpellOnly;
    }

    private static readonly Target[] Targets =
    {
        new Target { Path = "Assets/Prefab/GamePlay/Interact/Note.prefab", Label = "เปิด/ปิดโน้ต", Open = "ID_InteractNoteOpen", Close = "ID_InteractNoteClose" },
        new Target { Path = "Assets/Prefab/GamePlay/Inventory/Items/Bullet.prefab", Label = "หยิบกระสุน", Open = "ID_InteractBulletPick" },
        new Target { Path = "Assets/Prefab/GamePlay/Item Unlock system/Red Gun.prefab", Label = "หยิบปืน (+ Blue/Green Variant)", Open = "ID_InteractGunPick" },
        new Target { Path = "Assets/Prefab/GamePlay/Inventory/Items/Heal material.prefab", Label = "เก็บ mat Heal (+ Variant)", Open = "ID_InteractMatPick" },
        new Target { Path = "Assets/Prefab/GamePlay/Inventory/Items/Homming material.prefab", Label = "เก็บ mat Homing (+ Variant)", Open = "ID_InteractMatPick" },
        new Target { Path = "Assets/Prefab/GamePlay/Inventory/Items/Push material.prefab", Label = "เก็บ mat Push (+ Variant)", Open = "ID_InteractMatPick" },
        new Target { Path = "Assets/Prefab/GamePlay/LogicScene.prefab", Label = "จุดปลดยันต์ใหม่ (UnlockSpellAddition)", Open = "ID_InteractYantraPick", UnlockSpellOnly = true },
    };

    [MenuItem("Tools/Yantra/Setup (ใช้ครั้งเดียว)/Setup Interact Sounds (เสียงกด E)")]
    private static void Run()
    {
        var plan = new StringBuilder();
        foreach (Target t in Targets)
            plan.AppendLine($"• {Path.GetFileName(t.Path)} — {t.Label}");

        bool go = EditorUtility.DisplayDialog("Setup Interact Sounds",
            "จะใส่ InteractSoundAddition ลงไฟล์พวกนี้ (ของเพื่อน):\n\n" + plan +
            "\nก่อนกด: เซฟฉาก + ออกจาก Prefab Mode ให้หมดก่อน\nทำต่อไหม?",
            "ทำเลย", "ยกเลิก");
        if (!go)
            return;

        var report = new StringBuilder();
        var failed = new StringBuilder();

        foreach (Target t in Targets)
        {
            SoundID open = LoadId(t.Open, failed);
            SoundID close = string.IsNullOrEmpty(t.Close) ? null : LoadId(t.Close, failed);
            if (open == null)
                continue;

            if (AssetDatabase.LoadAssetAtPath<GameObject>(t.Path) == null)
            {
                failed.AppendLine($"✗ หา {t.Path} ไม่เจอ");
                continue;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(t.Path);
            try
            {
                List<GameObject> hosts = FindHosts(root, t.UnlockSpellOnly);
                if (hosts.Count == 0)
                {
                    failed.AppendLine($"✗ {Path.GetFileName(t.Path)} — ไม่เจอ {(t.UnlockSpellOnly ? "UnlockSpellAddition" : "Interactor")} เลย");
                    continue;
                }

                int added = 0;
                foreach (GameObject host in hosts)
                {
                    InteractSoundAddition sound = host.GetComponent<InteractSoundAddition>();
                    if (sound == null)
                    {
                        sound = host.AddComponent<InteractSoundAddition>();
                        added++;
                    }

                    var so = new SerializedObject(sound);
                    so.FindProperty("_interactSound").objectReferenceValue = open;
                    so.FindProperty("_endSound").objectReferenceValue = close;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, t.Path, out bool ok);
                if (ok)
                    report.AppendLine($"✓ {Path.GetFileName(t.Path)} — {hosts.Count} จุด (ใส่ใหม่ {added}) : {HostNames(hosts)}");
                else
                    failed.AppendLine($"✗ {Path.GetFileName(t.Path)} — เซฟไม่ผ่าน");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        string message = report.ToString();
        if (failed.Length > 0)
            message += "\nยังไม่ได้:\n" + failed;
        message += "\nลองกด E กับโน้ต / กระสุน / ปืน / จุดปลดยันต์ในเกมดู";

        Debug.Log("[InteractSoundSetup]\n" + message);
        EditorUtility.DisplayDialog("Setup Interact Sounds", message, "ตกลง");
    }

    private static SoundID LoadId(string name, StringBuilder failed)
    {
        string path = IdFolder + name + ".asset";
        SoundID id = AssetDatabase.LoadAssetAtPath<SoundID>(path);
        if (id == null)
            failed.AppendLine($"✗ หา {path} ไม่เจอ");
        return id;
    }

    private static List<GameObject> FindHosts(GameObject root, bool unlockSpellOnly)
    {
        var hosts = new List<GameObject>();
        if (unlockSpellOnly)
        {
            foreach (UnlockSpellAddition unlock in root.GetComponentsInChildren<UnlockSpellAddition>(true))
                if (!hosts.Contains(unlock.gameObject) && unlock.GetComponent<BaseInteractor>() != null)
                    hosts.Add(unlock.gameObject);
        }
        else
        {
            foreach (BaseInteractor interactor in root.GetComponentsInChildren<BaseInteractor>(true))
                if (!hosts.Contains(interactor.gameObject))
                    hosts.Add(interactor.gameObject);
        }
        return hosts;
    }

    private static string HostNames(List<GameObject> hosts)
    {
        var names = new List<string>();
        foreach (GameObject host in hosts)
            names.Add(host.name);
        return string.Join(", ", names);
    }
}
