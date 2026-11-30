using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// รายการฟังก์ชันทั้งหมดในหน้า Debug — เพิ่มของใหม่ = เพิ่มบรรทัดใน Build()
// Flag / เวท / จุดวาร์ป ตั้งใน Inspector ได้ (ย้ายมาจากปุ่มของหน้าเก่าแล้ว)
public class DebugMenuEntries : MonoBehaviour
{
    public const string Player = "Player";
    public const string Combat = "Combat";
    public const string Unlocks = "Unlocks";
    public const string Teleport = "Teleport";
    public const string Enemy = "Enemy";
    public const string Game = "Game";
    public const string Secret = "Secret";

    public static readonly string[] Categories = { Player, Combat, Unlocks, Teleport, Enemy, Game, Secret };

    [Serializable]
    public class FlagItem
    {
        public string label;
        public string section;
        public FlagSO[] flags;
    }

    [Serializable]
    public class SpellItem
    {
        public string label;
        [Tooltip("ต้องตรงกับ spellId ใน Yant.asset: SelfHeal / Homing Missile / Push")]
        public string spellId;
    }

    [Serializable]
    public class TeleportItem
    {
        public string label;
        public string section;
        [Tooltip("กลุ่มที่เท่าไหร่ใน Teleport Groups ของ PlayerDebugManager (0 = กลุ่มแรก)")]
        public int group;
        [Tooltip("จุดที่เท่าไหร่ในกลุ่ม (เริ่ม 0)")]
        public int point;
        [Tooltip("บรรยากาศ (แสง + หมอก) หลังวาร์ป — ว่าง = ไม่เปลี่ยน")]
        public AtmosphereProfileSO atmosphere;
    }

    [Header("ระบบเดิม (ว่าง = หาบนตัวเอง)")]
    [SerializeField] private PlayerDebugManager _player;
    [SerializeField] private DebugKillRoomEnemies _killRoom;
    [SerializeField] private DebugSkipPret _skipPret;
    [SerializeField] private DebugLoadSave _loadSave;
    [SerializeField] private DebugSecretUnlock _secret;

    [Header("รายการ")]
    [SerializeField] private List<FlagItem> _flags = new List<FlagItem>();
    [SerializeField] private List<SpellItem> _spells = new List<SpellItem>();
    [SerializeField] private List<TeleportItem> _teleports = new List<TeleportItem>();

    private readonly List<StateFlags> _flagOwners = new List<StateFlags>();
    private float _nextOwnerScan;

    private void Awake()
    {
        if (_player == null) _player = GetComponent<PlayerDebugManager>();
        if (_killRoom == null) _killRoom = GetComponent<DebugKillRoomEnemies>();
        if (_skipPret == null) _skipPret = GetComponent<DebugSkipPret>();
        if (_loadSave == null) _loadSave = GetComponent<DebugLoadSave>();
        if (_secret == null) _secret = GetComponent<DebugSecretUnlock>();
    }

    public List<DebugEntry> Build()
    {
        Awake();
        var list = new List<DebugEntry>();
        PlayerDebugManager p = _player;

        if (p != null)
        {
            list.Add(MakeToggle("player.god", "God Mode", "Health never drops. You still get hit and knocked back.", Player, null,
                () => p.IsOn(PlayerDebugManager.Cheat.GodMode), v => p.Set(PlayerDebugManager.Cheat.GodMode, v), Key.F3, true));

            DebugEntry speed = MakeToggle("player.speed", "Speed Run", "Walk, run and dash faster.", Player, null,
                () => p.IsOn(PlayerDebugManager.Cheat.FastRun), v => p.Set(PlayerDebugManager.Cheat.FastRun, v), Key.F10, true);
            speed.Sliders = new[]
            {
                new DebugSlider { Id = "player.speed.mult", Label = "Speed multiplier", Min = 1f, Max = 6f,
                    Get = () => p.FastRunMultiplier, Set = v => p.FastRunMultiplier = v }
            };
            list.Add(speed);

            DebugEntry kill = MakeAction("player.kill", "Kill Player", "Kill the player right away (test death and Game Over).", Player, null, p.KillPlayer);
            kill.Danger = true;
            list.Add(kill);

            DebugEntry punch = MakeToggle("combat.punch", "One Punch", "Punches deal multiplied damage.", Combat, null,
                () => p.IsOn(PlayerDebugManager.Cheat.StrongAttack), v => p.Set(PlayerDebugManager.Cheat.StrongAttack, v), Key.F8, true);
            punch.Sliders = new[]
            {
                new DebugSlider { Id = "combat.punch.mult", Label = "Damage multiplier", Min = 1f, Max = 1000f, Logarithmic = true,
                    Get = () => p.StrongAttackMultiplier, Set = v => p.StrongAttackMultiplier = v }
            };
            list.Add(punch);

            list.Add(MakeToggle("combat.ammo", "Infinite Ammo", "Guns fire without bullets and use no items.", Combat, null,
                () => p.IsOn(PlayerDebugManager.Cheat.InfiniteAmmo), v => p.Set(PlayerDebugManager.Cheat.InfiniteAmmo, v), Key.F4, true));
            list.Add(MakeToggle("combat.spellmat", "Infinite Spell Material", "Spells cast without materials and use no items.", Combat, null,
                () => p.IsOn(PlayerDebugManager.Cheat.InfiniteSpellMaterial), v => p.Set(PlayerDebugManager.Cheat.InfiniteSpellMaterial, v), Key.F6, true));
            list.Add(MakeToggle("combat.guard", "Infinite Guard", "Guard points stay full.", Combat, null,
                () => p.IsOn(PlayerDebugManager.Cheat.InfiniteGuard), v => p.Set(PlayerDebugManager.Cheat.InfiniteGuard, v), Key.F7, true));
        }

        foreach (FlagItem flag in _flags)
        {
            if (flag == null || flag.flags == null || flag.flags.Length == 0) continue;
            FlagSO[] flags = flag.flags;
            list.Add(MakeToggle("flag." + FlagNames(flags, "+"), flag.label, "Flag: " + FlagNames(flags, ", "), Unlocks, flag.section,
                () => FlagsOn(flags), v => SetFlags(flags, v)));
        }

        if (p != null)
        {
            foreach (SpellItem spell in _spells)
            {
                if (spell == null || string.IsNullOrEmpty(spell.spellId)) continue;
                string id = spell.spellId;
                list.Add(MakeToggle("spell." + id, spell.label, $"Unlock or lock the spell \"{id}\". Saving keeps it.", Unlocks, "Spells",
                    () => p.IsSpellUnlocked(id), v => p.SetSpellUnlocked(id, v)));
            }

            foreach (TeleportItem tp in _teleports)
            {
                if (tp == null) continue;
                TeleportItem item = tp;
                string desc = item.atmosphere != null ? "Warp here and switch the light and fog to this area." : "Warp the player here.";
                list.Add(MakeAction($"tp.{item.group}.{item.point}", item.label, desc, Teleport, item.section, () => DoTeleport(item)));
            }
        }

        if (_killRoom != null)
            list.Add(MakeAction("enemy.killroom", "Kill Room Enemies", "Kill every ghost in the room you are standing in.", Enemy, null, _killRoom.KillAll));
        if (_skipPret != null)
            list.Add(MakeAction("enemy.skippret", "Skip Nearest Pret", "End the nearest Pret fight the same way the game does.", Enemy, null, _skipPret.SkipNearest));

        if (_loadSave != null)
        {
            list.Add(MakeAction("game.save", "Save Here", "Save at the nearest spawn point.", Game, null, _loadSave.SaveAtNearest, Key.F5, true));
            list.Add(MakeAction("game.load", "Load Last Save", "Reload the last save of this slot.", Game, null, _loadSave.LoadLastSave, Key.F9, true));
        }

        if (_secret != null)
        {
            DebugEntry moto = MakeAction("secret.moto", "Spawn Motorcycle", "Spawn the secret motorcycle next to you. E to ride.", Secret, null, _secret.Spawn);
            moto.Visible = () => DebugSecretUnlock.Unlocked;
            list.Add(moto);
        }

        return list;
    }

    private void DoTeleport(TeleportItem item)
    {
        if (_player == null) return;
        _player.TeleportPlayer(item.group, item.point);

        if (item.atmosphere == null) return;
        AtmosphereController atmosphere = FindAnyObjectByType<AtmosphereController>();
        if (atmosphere != null)
            atmosphere.ApplyProfile(item.atmosphere, instant: true);
        else
            Debug.LogWarning("[DebugMenu] ไม่มี AtmosphereController ในฉาก — บรรยากาศไม่เปลี่ยน", this);
    }

    private static DebugEntry MakeToggle(string id, string label, string desc, string category, string section,
        Func<bool> get, Action<bool> set, Key key = Key.None, bool pinned = false)
    {
        return new DebugEntry
        {
            Id = id, Label = label, Description = desc, Category = category, Section = section,
            Kind = DebugEntryKind.Toggle, Get = get, Set = set, DefaultKey = key, DefaultPinned = pinned
        };
    }

    private static DebugEntry MakeAction(string id, string label, string desc, string category, string section,
        Action run, Key key = Key.None, bool pinned = false)
    {
        return new DebugEntry
        {
            Id = id, Label = label, Description = desc, Category = category, Section = section,
            Kind = DebugEntryKind.Action, Run = run, DefaultKey = key, DefaultPinned = pinned
        };
    }

    private static string FlagNames(FlagSO[] flags, string separator)
    {
        var names = new List<string>();
        foreach (FlagSO f in flags)
            if (f != null) names.Add(f.name);
        return string.Join(separator, names);
    }

    // ---------- Flag (แบบเดียวกับ DebugFlagToggle) ----------

    private bool FlagsOn(FlagSO[] flags)
    {
        bool found = false;
        foreach (FlagSO flag in flags)
        {
            if (flag == null) continue;
            foreach (StateFlags owner in Owners())
            {
                if (owner == null || !owner.Contains(flag)) continue;
                found = true;
                if (!owner.Get(flag))
                    return false;
            }
        }
        return found;
    }

    private void SetFlags(FlagSO[] flags, bool on)
    {
        _nextOwnerScan = 0f;
        int count = 0;
        foreach (FlagSO flag in flags)
        {
            if (flag == null) continue;
            foreach (StateFlags owner in Owners())
            {
                if (owner == null || !owner.Contains(flag)) continue;
                owner.Set(flag, on);
                count++;
            }
        }
        if (count == 0)
            Debug.LogWarning($"[DebugMenu] ไม่มี StateFlags ไหนในฉากที่มี {FlagNames(flags, ", ")}", this);
    }

    // หาใหม่ทุก 1 วิ — ผู้เล่นเกิดใหม่ / เปลี่ยนฉาก ตัวเก่าหายไป
    private List<StateFlags> Owners()
    {
        if (Time.unscaledTime >= _nextOwnerScan || _flagOwners.Exists(o => o == null))
        {
            _nextOwnerScan = Time.unscaledTime + 1f;
            _flagOwners.Clear();
            _flagOwners.AddRange(FindObjectsByType<StateFlags>());
        }
        return _flagOwners;
    }
}
