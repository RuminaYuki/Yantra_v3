using System;
using System.Collections;
using System.Collections.Generic;
using SDFcl.GamePlay.Interactable;
using TMPro;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using Yantra.UI;

// ฉากจบ Level1 แบบ FPS (ปลายเปิด) — คุมทุกช่วงจากสคริปต์ตัวเดียว ปรับจังหวะใน Inspector ได้หมด
//
//   Phase 1  เดินใกล้หัวใจ: เพลง/เสียงป่าค่อย ๆ เบา + หัวใจเต้นถี่ขึ้น + ขอบจอมืด (ยังเดินได้)
//   Phase 2  เข้า Trigger ฉากจบ: ล็อกผู้เล่น / ปิด UI ทั้งหมด (เหลือเฉพาะ SubtitleUI) / ห้าม Pause
//            → เพลงบอสตานี เฟส 1 เริ่มเบา ๆ แล้วค่อย ๆ ดังขึ้น → รินพูดตอนเริ่มผ่าน SubtitleSystem (ซับอังกฤษ)
//              พร้อมบังคับผู้เล่นเดินเข้าหาหัวใจ + กล้องค่อย ๆ หันไปมองหัวใจ
//            → ตัดเสียงโลกเงียบสนิทแป๊บนึง (หลอกว่าจะจบ)
//   Phase 3  เสียงข้างหลัง → หยุดนิ่ง → เงาโผล่ → กล้องกระชากหันหลัง → โดนฟาดระหว่างหัน
//   Phase 4  ตัดดำทันที 1 เฟรม: เสียงฟาด + หูอื้อ (เบา ๆ) + ร่างล้ม (เสียงอู้อี้)
//   Phase 5  ฝีเท้าบอสเดินมา → เงียบ → บอสพูดผ่าน SubtitleSystem (ซับอังกฤษบนจอดำ) → ลากตัวไป → เงียบ → ข้อความปิดฉาก
//   ต่อท้าย  วิดีโอเครดิต (เพลงบอสตานี เฟส 2 เข้าตรงนี้ — กดครั้งแรก = เร่ง / กดอีกครั้ง = ข้าม) → วิดีโอมุก → fade ไปหน้า Main Menu
//
// ใช้ระบบเดิมของเกม:
//   PlayerCameraController.IsCutsceneMode + ปิด UI เกมเพลย์ทั้งหมด (HUDScreen / FPS / ScreenBlood / SpellPrompt / Interact)
//   SubtitleSystem + SubtitleUI (ยกลำดับชั้นขึ้นมาเหนือจอดำ) = แสดงซับภาษาอังกฤษและเล่นเสียงพากย์ผ่านช่อง Voice
//   PlayerLocomotion.LockLocomotion + ปิดทุก InputAction ที่เปิดอยู่ = ล็อกทุกปุ่ม (ยิง / ยันต์ / กระเป๋า / E)
//   AudioMixer (BGMVolume / SFXVolume) = เพลง + เสียงป่า + เสียงโลกเงียบลง / เสียงฉากจบออกช่อง Voice ไม่โดนหรี่
//   CameraShaker = กระชากตอนโดนฟาด / SceneLoader.LoadMainMenu = กลับเมนู
// ช่องไหนว่าง (เสียง / เงาคนร้าย / วิดีโอ) ก็รันจนจบได้ ใช้เวลาจาก Inspector แทน
[DisallowMultipleComponent]
public class EndingCutsceneController : MonoBehaviour
{
    public enum StartMode
    {
        Interact,       // กด E ที่ Interactor หน้าหัวใจ
        AutoTrigger,    // เดินเข้าใกล้หัวใจถึงระยะที่ตั้ง แล้วเริ่มเอง
        EventOnly       // ให้ระบบอื่นเรียก BeginEnding() เอง (UnityEvent / Sequence)
    }

    public enum MusicStart
    {
        EndingTrigger,  // เริ่มตั้งแต่เข้า trigger ฉากจบ (BeginEnding)
        TensionZone,    // เริ่มตั้งแต่เดินเข้าโซนใกล้หัวใจ (Phase 1)
        EndTitle,       // เริ่มพร้อมข้อความปิดฉาก
        Credits         // เริ่มพร้อมวิดีโอเครดิต
    }

    public enum MusicPhase2Start
    {
        Credits,        // สลับเป็นเฟส 2 ตอนขึ้นวิดีโอเครดิต
        JokeVideo       // สลับเป็นเฟส 2 ตอนขึ้นคลิปมุกท้ายเครดิต
    }

    public enum EndAction
    {
        MainMenu,       // fade แล้วกลับหน้าเมนูหลัก
        LoadScene,      // โหลด scene ตามชื่อในช่อง Scene Name
        Stay            // ค้างไว้ — คืนการควบคุมให้ผู้เล่น (ไว้เทส)
    }

    [Serializable]
    public class Line
    {
        [TextArea(1, 3)] public string Text;

        [Tooltip("เสียงพูดบรรทัดนี้ — ว่าง = ไม่เล่นเสียงใหม่ (เช่น คลิปของบรรทัดก่อนยังพูดต่อ)")]
        public AudioClip Voice;

        [Range(0f, 1f)] public float VoiceVolume = 1f;

        [Tooltip("ซับขึ้นค้างกี่วินาที (รวมเวลาค่อย ๆ ขึ้น / หาย)")]
        [Min(0.1f)] public float Duration = 3f;

        [Tooltip("เว้นกี่วินาทีก่อนบรรทัดถัดไป")]
        [Min(0f)] public float GapAfter = 1f;
    }

    // ===================================================================
    // Inspector
    // ===================================================================

    [Header("เริ่มฉากจบ")]
    [SerializeField] private StartMode _startMode = StartMode.Interact;

    [Tooltip("ปุ่มกด E หน้าหัวใจ (ButtonInteract / LeverInteract) — ใช้ตอน Start Mode = Interact")]
    [SerializeField] private BaseInteractor _interactor;

    [Tooltip("Start Mode = Auto Trigger: เดินเข้าใกล้หัวใจไม่เกินกี่เมตรแล้วเริ่มเอง")]
    [SerializeField, Min(0f)] private float _autoTriggerDistance = 2.5f;

    [Header("References")]
    [Tooltip("หัวใจ — กล้องจะหันมาเล็งจุดนี้ / ว่าง = ใช้ตำแหน่งของ GameObject นี้")]
    [SerializeField] private Transform _heartTarget;

    [Tooltip("เงาคนร้าย / มือฟาด (ปิด Active ไว้ก่อน) ระบบจะย้ายไปไว้ข้างหลังผู้เล่นแล้วเปิดให้เอง — ว่างได้")]
    [SerializeField] private GameObject _attackerSilhouette;

    [Tooltip("Audio Mixer หลัก — ใช้หรี่เพลง / เสียงป่า / เสียงโลก")]
    [SerializeField] private AudioMixer _mixer;

    [Tooltip("ช่องเสียงของฉากจบ — ต้องไม่ใช่ BGM / SFX (โดนหรี่) แนะนำ Voice")]
    [SerializeField] private AudioMixerGroup _outputGroup;

    [SerializeField] private string _bgmParam = "BGMVolume";
    [SerializeField] private string _sfxParam = "SFXVolume";

    [Tooltip("ใช้เทียบระดับเพลงฉากจบ (ออกช่อง Voice) ให้ดังเท่าช่อง BGM ตามสไลเดอร์เพลงของผู้เล่น")]
    [SerializeField] private string _voiceParam = "VoiceVolume";

    [Tooltip("ฟอนต์ซับ / ข้อความ (ต้องมีภาษาไทย)")]
    [SerializeField] private TMP_FontAsset _font;

    [Tooltip("UI เพิ่มเติมที่อยากปิดระหว่างฉากจบ (นอกเหนือจาก HUD / FPS / ScreenBlood / SpellPrompt ที่ปิดให้อัตโนมัติ)")]
    [SerializeField] private GameObject[] _extraUiToHide;

    [Header("บทพูด (ใช้ SubtitleSystem ของเกม — ซับภาษาอังกฤษ)")]
    [Tooltip("บทพูดรินตอนเข้า trigger ฉากจบ (Sub_Ending_01_RinIntro)")]
    [SerializeField] private SubtitleDataSO _introSubtitle;

    [Tooltip("รออีกกี่วินาทีหลังเข้าฉากจบค่อยเริ่มพูด")]
    [SerializeField, Min(0f)] private float _introDialogueDelay = 0.25f;

    [Tooltip("เว้นกี่วินาทีหลังรินพูดจบ ก่อนตัดเงียบหลอก")]
    [SerializeField, Min(0f)] private float _pauseAfterIntroDialogue = 0.25f;

    [Tooltip("บทพูดบอสช่วงจอดำ (Sub_Ending_02_Boss) — ว่าง = ใช้ลิสต์ Lines สำรองด้านล่าง")]
    [SerializeField] private SubtitleDataSO _bossSubtitle;

    [Tooltip("เผื่อเวลาให้ SubtitleUI เฟดบรรทัดสุดท้ายหายหมด")]
    [SerializeField, Min(0f)] private float _subtitleFadeOutPad = 0.3f;

    [Tooltip("บทพูดรินสำรอง (ใช้เฉพาะเมื่อไม่ได้ใส่ Intro Subtitle หรือฉากนี้ไม่มี SubtitleSystem)")]
    [SerializeField] private List<Line> _introFallbackLines = new List<Line>
    {
        new Line { Text = "Haah... I'm so tired I could drop dead...", Duration = 4.8f, GapAfter = 0.15f },
        new Line { Text = "This is the last one, huh...", Duration = 2.4f, GapAfter = 0.15f },
        new Line { Text = "Screw it, let's end this already! This whole damn mess!", Duration = 3.4f, GapAfter = 0.15f },
    };

    [Header("Phase 1 — เดินใกล้หัวใจ (ยังเดินได้)")]
    [Tooltip("เริ่มรู้สึกเมื่อเข้าใกล้หัวใจไม่เกินกี่เมตร")]
    [SerializeField, Min(0.1f)] private float _tensionRadius = 15f;

    [Tooltip("เพลง + เสียงป่า ลดลงสุดกี่ dB ตอนยืนติดหัวใจ")]
    [SerializeField, Range(-60f, 0f)] private float _tensionMusicDb = -30f;

    [SerializeField] private AudioClip[] _heartbeatClips;
    [SerializeField, Min(0.1f)] private float _heartbeatSlowInterval = 1.2f;
    [SerializeField, Min(0.1f)] private float _heartbeatFastInterval = 0.5f;
    [SerializeField, Range(0f, 1f)] private float _heartbeatMinVolume = 0.15f;
    [SerializeField, Range(0f, 1f)] private float _heartbeatMaxVolume = 0.8f;

    [Tooltip("ขอบจอมืดตอนยืนติดหัวใจ (0 = ไม่มี)")]
    [SerializeField, Range(0f, 1f)] private float _tensionVignette = 0.3f;

    [Tooltip("ความไวตามระยะ — สูง = ตามไว / ต่ำ = นุ่ม")]
    [SerializeField, Min(0.1f)] private float _tensionResponse = 3f;

    [Header("Phase 2 — ล็อกผู้เล่น / เดินเข้าหาหัวใจ")]
    [Tooltip("กล้องค่อย ๆ หันไปมองหัวใจในกี่วินาที")]
    [SerializeField, Min(0.1f)] private float _approachDuration = 3f;
    [SerializeField] private AnimationCurve _approachCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    [Tooltip("ติ๊ก = เข้า trigger แล้วบังคับผู้เล่นเดินเข้าหาหัวใจเอง / ไม่ติ๊ก = แค่ขยับกล้องเข้าไปนิดเดียว")]
    [SerializeField] private bool _walkToHeart = true;

    [Tooltip("ความเร็วเดิน (เมตร/วินาที) — ช้า ๆ ให้ดูเหนื่อย")]
    [SerializeField, Min(0.1f)] private float _walkSpeed = 1.2f;

    [Tooltip("เดินไปหยุดห่างหัวใจกี่เมตร")]
    [SerializeField, Min(0.3f)] private float _walkStopDistance = 1.5f;

    [Tooltip("เดินนานสุดกี่วินาที กันติดของแล้วเดินไม่ถึง")]
    [SerializeField, Min(0.5f)] private float _walkMaxTime = 6f;

    [Tooltip("ไม่ได้เดิน: ขยับกล้องเข้าหาหัวใจกี่เมตร")]
    [SerializeField, Min(0f)] private float _approachDistance = 0.6f;

    [Tooltip("ห้ามเข้าใกล้หัวใจกว่านี้ (เมตร) กันกล้องทะลุ")]
    [SerializeField, Min(0f)] private float _minDistanceToHeart = 1.2f;

    [Tooltip("ลด FOV กี่องศา")]
    [SerializeField, Range(0f, 30f)] private float _fovDrop = 9f;

    [Tooltip("ขอบจอมืดระหว่างฉากจบ")]
    [SerializeField, Range(0f, 1f)] private float _cutsceneVignette = 0.45f;

    [Tooltip("ตัดเสียงทุกอย่างเงียบสนิทกี่วินาที ก่อนเสียงข้างหลัง")]
    [SerializeField, Min(0f)] private float _vacuumSilence = 0.35f;

    [Header("Phase 3 — เสียงข้างหลัง / หันไปเจอ")]
    [SerializeField] private AudioClip _behindSoundClip;
    [SerializeField, Range(0f, 1f)] private float _behindSoundVolume = 1f;

    [Tooltip("เสียงดังห่างข้างหลังกี่เมตร")]
    [SerializeField, Min(0.1f)] private float _behindSoundDistance = 2f;

    [SerializeField, Min(0f)] private float _pauseAfterBehindSound = 0.35f;

    [Tooltip("เงาคนร้ายยืนห่างข้างหลังกี่เมตร")]
    [SerializeField, Min(0.1f)] private float _attackerDistance = 1.1f;

    [Tooltip("กล้องสูงจากเท้าเงาคนร้ายกี่เมตร (ตำแหน่งเงา = ระดับกล้อง - ค่านี้)")]
    [SerializeField] private float _eyeHeight = 1.6f;

    [SerializeField, Min(0.05f)] private float _turnDuration = 0.35f;

    [Tooltip("หันหลังแบบเร่งแล้วชะลอ — ต้นกราฟชัน = กระชาก")]
    [SerializeField] private AnimationCurve _turnCurve = new AnimationCurve(
        new Keyframe(0f, 0f, 0f, 3.2f), new Keyframe(1f, 1f, 0f, 0f));

    [Tooltip("ติ๊ก = หันขวา / ไม่ติ๊ก = หันซ้าย")]
    [SerializeField] private bool _turnRight = true;

    [Tooltip("มุมก้มเงยตอนหันไปเจอ (ลบ = เงยขึ้น)")]
    [SerializeField, Range(-40f, 40f)] private float _turnPitch = -6f;

    [Tooltip("โดนฟาดตอนหันไปได้กี่ส่วน — 1 = หันสุดแล้วค่อยโดน / น้อย = โดนกลางทางหัน")]
    [SerializeField, Range(0.3f, 1f)] private float _hitAtTurn = 0.75f;

    [Header("Phase 3 — โดนฟาด (กล้องกระชาก)")]
    [SerializeField, Min(0f)] private float _punchRadius = 0.15f;
    [SerializeField, Min(0.01f)] private float _punchDuration = 0.1f;
    [SerializeField] private float _punchTilt = 14f;
    [SerializeField, Range(0f, 1f)] private float _punchTrauma = 0.8f;

    [Header("Phase 4 — ตัดดำ / หมดสติ")]
    [SerializeField] private AudioClip _headHitClip;
    [SerializeField, Range(0f, 1f)] private float _headHitVolume = 1f;

    [Tooltip("เสียงหูอื้อ — ตั้งเบา ๆ ไว้ ฟังนานแล้วปวดหัว")]
    [SerializeField] private AudioClip _tinnitusClip;
    [SerializeField, Range(0f, 1f)] private float _tinnitusVolume = 0.1f;

    [Tooltip("ข้ามช่วงเงียบหัวไฟล์ (วินาที) — ไฟล์ตอนนี้เงียบ 1.7 วิแรก")]
    [SerializeField, Min(0f)] private float _tinnitusStartOffset = 1.7f;

    [Tooltip("หูอื้อค่อย ๆ หายในกี่วินาที")]
    [SerializeField, Min(0.1f)] private float _tinnitusFadeOut = 4f;

    [SerializeField] private AudioClip _bodyFallClip;
    [SerializeField, Range(0f, 1f)] private float _bodyFallVolume = 0.9f;
    [SerializeField, Min(0f)] private float _bodyFallDelay = 0.35f;

    [Tooltip("ข้ามช่วงเงียบหัวไฟล์ (วินาที)")]
    [SerializeField, Min(0f)] private float _bodyFallStartOffset = 0.25f;

    [Tooltip("เสียงอู้อี้เหมือนใกล้หมดสติ (Low Pass) — ใช้กับเสียงล้ม / ฝีเท้า / ลากตัว ยิ่งต่ำยิ่งอื้อ")]
    [SerializeField, Range(200f, 22000f)] private float _muffleCutoff = 900f;

    [Tooltip("จอดำค้างกี่วินาทีก่อนเสียงฝีเท้าบอส")]
    [SerializeField, Min(0f)] private float _knockedOutHold = 1.2f;

    [Header("Phase 5 — บอสเดินมา")]
    [SerializeField] private AudioClip[] _bossFootsteps;
    [SerializeField, Min(0)] private int _bossStepCount = 3;
    [SerializeField, Min(0.1f)] private float _bossStepInterval = 0.5f;
    [SerializeField, Range(0.5f, 1.5f)] private float _bossStepPitch = 0.85f;
    [SerializeField, Range(0f, 1f)] private float _bossStepVolume = 0.8f;

    [Tooltip("เงียบกี่วินาทีหลังฝีเท้าสุดท้าย ก่อนบอสพูด")]
    [SerializeField, Min(0f)] private float _silenceBeforeDialogue = 0.5f;

    [Header("Phase 5 — ซับ / เสียงบอส (สำรองเมื่อไม่ได้ใช้ SubtitleSystem)")]
    [SerializeField] private List<Line> _lines = new List<Line>
    {
        new Line { Text = "At last... we finally meet...", Duration = 4.6f, GapAfter = 0.2f },
        new Line { Text = "...Rin.", Duration = 2f, GapAfter = 0.6f },
        new Line { Text = "...Take her.", Duration = 2.2f, GapAfter = 0.2f },
    };

    [SerializeField, Range(20f, 90f)] private float _subtitleSize = 46f;
    [SerializeField] private Color _subtitleColor = new Color(0.92f, 0.9f, 0.86f, 1f);

    [Header("Phase 5 — ลากตัวไป / ปิดฉาก")]
    [SerializeField] private AudioClip _dragAwayClip;
    [SerializeField, Range(0f, 1f)] private float _dragAwayVolume = 0.6f;

    [Tooltip("เสียงลากดังไปกี่วินาทีก่อนเริ่มค่อย ๆ เงียบ")]
    [SerializeField, Min(0f)] private float _dragBeforeFade = 1.5f;

    [Tooltip("เสียงทั้งหมดค่อย ๆ เงียบในกี่วินาที")]
    [SerializeField, Min(0.1f)] private float _finalFadeOut = 2.5f;

    [SerializeField, Min(0f)] private float _blackHoldBeforeTitle = 1.5f;

    [SerializeField] private bool _showEndTitle = true;
    [SerializeField] private string _endTitle = "END OF ACT I";
    [SerializeField, Range(20f, 140f)] private float _endTitleSize = 72f;
    [SerializeField, Min(0.1f)] private float _endTitleFade = 1.2f;
    [SerializeField, Min(0f)] private float _endTitleHold = 2.5f;

    [Header("วิดีโอเครดิต (ว่างได้)")]
    [SerializeField] private VideoClip _creditsVideo;
    [SerializeField, Range(0f, 1f)] private float _creditsVolume = 1f;

    [Tooltip("กดครั้งแรก = เร่งเป็นกี่เท่า / กดอีกครั้ง = ข้ามเลย")]
    [SerializeField, Range(1.5f, 16f)] private float _skipSpeed = 6f;

    [SerializeField] private string _creditsPrompt = "Press Space to Speed Up";
    [SerializeField] private string _creditsFastPrompt = "Press Space again to Skip";

    [Header("วิดีโอมุกท้ายเครดิต (ว่างได้)")]
    [SerializeField] private VideoClip _jokeVideo;
    [SerializeField, Range(0f, 1f)] private float _jokeVolume = 1f;
    [SerializeField] private bool _jokeSkippable = true;
    [SerializeField] private string _jokePrompt = "Press Space to Skip";

    [Tooltip("วิดีโอค่อย ๆ ขึ้น / หายในกี่วินาที")]
    [SerializeField, Min(0f)] private float _videoFade = 1f;

    [Header("เพลงปิดท้าย (เพลงผีตานี)")]
    [Tooltip("เฟส 1 — วนลูปตั้งแต่เข้า trigger ฉากจบจนกว่าจะขึ้นเครดิต / ว่าง = ไม่มีเพลง")]
    [SerializeField] private AudioClip _musicPhase1;

    [Tooltip("เฟส 2 — สลับเข้าตอนขึ้นเครดิต (หรือคลิปมุกตามตัวเลือกด้านล่าง) / ว่าง = เฟส 1 วนต่อจนจบ")]
    [SerializeField] private AudioClip _musicPhase2;

    [SerializeField] private MusicStart _musicStart = MusicStart.EndingTrigger;
    [SerializeField] private MusicPhase2Start _musicPhase2Start = MusicPhase2Start.Credits;
    [Tooltip("ความดังเต็มของเฟส 1 (ตารางเสียง Lib_BGM ตั้งเพลงนี้ไว้ 0.45)")]
    [SerializeField, Range(0f, 1f)] private float _phase1Volume = 0.45f;

    [Tooltip("ความดังของเฟส 2 (ตารางเสียง Lib_BGM ตั้งเพลงนี้ไว้ 0.3)")]
    [SerializeField, Range(0f, 1f)] private float _phase2Volume = 0.3f;

    [Tooltip("หรี่เพลงเฟส 1 ลงเหลือเท่าไหร่ตอนมีเสียงพูด (ริน / บอส) — 1 = ไม่หรี่")]
    [SerializeField, Range(0f, 1f)] private float _musicDialogueDuck = 0.55f;

    [Tooltip("เวลาค่อย ๆ หรี่ / ดันเพลงกลับตอนพูด")]
    [SerializeField, Min(0.05f)] private float _musicDuckFade = 0.35f;

    [Tooltip("เฟส 1 ค่อย ๆ ขึ้นจากเงียบถึงระดับเริ่มในกี่วินาที")]
    [SerializeField, Min(0f)] private float _musicFadeIn = 1.5f;

    [Tooltip("เฟส 1 เริ่มเบาแค่ไหน แล้วค่อย ๆ ดังขึ้นจนถึง Phase 1 Volume")]
    [SerializeField, Range(0f, 1f)] private float _phase1StartVolume = 0.08f;

    [Tooltip("เฟส 1 ใช้เวลากี่วินาทีกว่าจะดังเต็ม Phase 1 Volume (นับหลัง Fade In)")]
    [SerializeField, Min(0f)] private float _phase1RampTime = 30f;

    [Tooltip("เฟส 1 → เฟส 2 สลับกันในกี่วินาที (0 = ตัดฉับ)")]
    [SerializeField, Min(0f)] private float _musicCrossfade = 0.5f;

    [Tooltip("ให้เฟส 2 วนลูปตลอดเครดิต / คลิปมุก")]
    [SerializeField] private bool _phase2Loop = true;

    [Tooltip("ให้เฟส 2 เข้าช้ากว่าจุดสลับกี่วินาที — ไว้จูนให้เข้าจังหวะคลิป")]
    [SerializeField, Min(0f)] private float _phase2Delay = 0f;

    [Tooltip("เริ่มเฟส 2 ที่วินาทีเท่าไหร่ของเพลง (0 = ต้นเพลง) — ไว้เลือกท่อนที่อยากให้เข้า")]
    [SerializeField, Min(0f)] private float _phase2StartTime = 0f;

    [Tooltip("ตอนไปหน้าเมนู เพลงค่อย ๆ เงียบในกี่วินาที")]
    [SerializeField, Min(0.1f)] private float _musicFadeOut = 2f;

    [Header("จบแล้วไปไหน")]
    [SerializeField] private EndAction _endAction = EndAction.MainMenu;

    [Tooltip("ใช้ตอน End Action = Load Scene")]
    [SerializeField] private string _sceneName = "";

    [Tooltip("จอดำค้างกี่วินาทีก่อนโหลด Main Menu")]
    [SerializeField, Min(0f)] private float _holdBeforeLoad = 1f;

    [Header("Events")]
    public UnityEvent onTensionStart;
    public UnityEvent onStartDestroyHeart;
    public UnityEvent onAttackerAppear;
    public UnityEvent onScreenBlack;
    public UnityEvent onEndingComplete;

    [Header("Debug")]
    [SerializeField] private bool _log = true;

    // ฉากที่เซฟค่าจูนรุ่นเก่าไว้ — ปรับเป็นค่าใหม่ให้ครั้งเดียว (ค่าที่แก้เองใน Inspector ไม่โดนทับ)
    [SerializeField, HideInInspector] private int _tuningVersion;

    // ===================================================================
    // Runtime
    // ===================================================================

    private const int OverlaySortingOrder = short.MaxValue - 2;
    private const int SubtitleSortingOrder = short.MaxValue - 1;
    private const int CurrentTuningVersion = 1;

    private bool _running;
    private bool _played;
    private bool _tensionStarted;
    private bool _heartbeatOn = true;
    private bool _mixerTakenOver;      // ช่วงฉากจบคุม mixer เอง ไม่ใช้ค่าตามระยะ
    private float _tension;
    private float _nextBeatTime;
    private int _beatIndex;
    private float _nextFindTime;
    private bool _skipPressedLatch;
    private bool _musicStarted;
    private bool _musicPhase2Started;
    private bool _musicDucked;
    private bool _musicEnding;
    private AudioSource _music1Source;
    private AudioSource _music2Source;
    private readonly Dictionary<AudioSource, Coroutine> _musicFades = new Dictionary<AudioSource, Coroutine>();
    private float _musicMixGain = 1f;

    private PlayerLocomotion _locomotion;
    private PlayerCameraController _camera;
    private CenterRayInteract _interact;
    private Transform _cameraTransform;
    private bool _forcedWalking;
    private bool _wasCutsceneMode;
    private float _startFov;
    private bool _locked;

    private readonly List<GameObject> _hiddenUiObjects = new List<GameObject>();
    private SubtitleUI _subtitleUi;
    private Canvas _subtitleUiCanvas;
    private bool _subtitleCanvasAdded;
    private bool _subtitlePrevOverride;
    private int _subtitlePrevOrder;
    private bool _subtitleElevated;

    private float _vignetteValue;

    private readonly Dictionary<string, float> _mixerOriginal = new Dictionary<string, float>();
    private readonly List<InputAction> _disabledActions = new List<InputAction>();
    private readonly List<InputAction> _enabledScratch = new List<InputAction>();
    private readonly List<AudioSource> _sources = new List<AudioSource>();

    private AudioSource _heartSource;
    private AudioSource _behindSource;
    private AudioSource _hitSource;
    private AudioSource _tinnitusSource;
    private AudioSource _fallSource;
    private AudioSource _stepsSource;
    private AudioSource _voiceSource;
    private AudioSource _dragSource;
    private AudioSource _videoAudio;

    private Canvas _canvas;
    private Image _black;
    private RawImage _videoImage;
    private AspectRatioFitter _videoFitter;
    private TextMeshProUGUI _subtitleText;
    private TextMeshProUGUI _titleText;
    private TextMeshProUGUI _promptText;
    private VideoPlayer _videoPlayer;
    private RenderTexture _videoTexture;

    private Volume _volume;
    private VolumeProfile _profile;
    private Vignette _vignette;

    // คืนค่า mixer และ UI หลังโหลด scene ใหม่ (ตอนนั้น object นี้หายไปแล้ว — UIRoot เป็น DontDestroyOnLoad)
    private static readonly Dictionary<string, float> s_pendingMixer = new Dictionary<string, float>();
    private static AudioMixer s_pendingMixerAsset;
    private static readonly List<GameObject> s_pendingUiObjects = new List<GameObject>();
    private static Canvas s_pendingSubtitleCanvas;
    private static bool s_pendingSubtitleCanvasAdded;
    private static bool s_pendingSubtitlePrevOverride;
    private static int s_pendingSubtitlePrevOrder;

    private Vector3 HeartPosition => _heartTarget != null ? _heartTarget.position : transform.position;
    public Vector3 HeartWorldPosition => HeartPosition;

    public bool IsRunning => _running;

    // ===================================================================
    // Unity
    // ===================================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SceneManager.sceneLoaded -= RestorePendingMixer;
        SceneManager.sceneLoaded -= RestorePendingUi;
        SceneManager.sceneLoaded -= FreeCursorOnLoad;
        s_pendingMixer.Clear();
        s_pendingMixerAsset = null;
        s_pendingUiObjects.Clear();
        s_pendingSubtitleCanvas = null;
        s_pendingSubtitleCanvasAdded = false;
        s_pendingSubtitlePrevOverride = false;
        s_pendingSubtitlePrevOrder = 0;
    }

    private void Awake()
    {
        // เผื่อยังไม่ได้เซฟฉากหลังอัปเดตค่า — ตอนเล่น / ใน build ก็ได้ค่าใหม่
        ApplyTuningUpdate();
    }

    private void OnEnable()
    {
        if (_interactor != null)
            _interactor.OnInteract += HandleInteract;
    }

    private void OnDisable()
    {
        if (_interactor != null)
            _interactor.OnInteract -= HandleInteract;
    }

    private void OnDestroy()
    {
        // โดนลบกลางคัน (เปลี่ยน scene / หยุด Play) — ห้ามทิ้งผู้เล่นค้างล็อก / UI หาย / เสียงเงียบทั้งเกม
        if (_interact != null)
            _interact.RemoveBlocker(this);
        StopForcedWalk(false);
        RestoreGameplayUI();
        RestoreSubtitleUI();
        UnlockInput();
        RestoreMixer();

        if (_videoTexture != null)
        {
            _videoTexture.Release();
            Destroy(_videoTexture);
        }
        if (_profile != null)
            Destroy(_profile);
    }

    private void Update()
    {
        if (_played && !_running)
            return;

        if (_locked)
            DisableAllActions();   // กันระบบอื่นเปิด input กลับมาเองระหว่างฉากจบ

        FindPlayer();

        float target = 0f;
        float distance = DistanceToPlayer();
        if (_running)
            target = 1f;   // ระหว่างฉากจบ หัวใจเต้นถี่สุดจนถึงช่วงเงียบ
        else if (distance >= 0f)
            target = 1f - Mathf.Clamp01(distance / _tensionRadius);

        _tension = Mathf.Lerp(_tension, target, 1f - Mathf.Exp(-_tensionResponse * Time.unscaledDeltaTime));
        if (_tension < 0.001f && target <= 0f)
            _tension = 0f;

        UpdateTension();

        if (!_running && !_played && _startMode == StartMode.AutoTrigger &&
            distance >= 0f && distance <= _autoTriggerDistance)
        {
            BeginEnding();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 heart = HeartPosition;
        Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(heart, _tensionRadius);
        if (_startMode == StartMode.AutoTrigger)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(heart, _autoTriggerDistance);
        }
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(heart, _minDistanceToHeart);
    }

    // ===================================================================
    // Public
    // ===================================================================

    /// <summary>เริ่มฉากจบ — เรียกจาก UnityEvent ได้ (TriggerZoneEvents / InteractorEvent / Sequence)</summary>
    public void BeginEnding()
    {
        if (_running || _played)
            return;

        _played = true;
        _running = true;
        StartCoroutine(RunEnding());
    }

    [ContextMenu("Test Ending Sequence")]
    private void TestEnding()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Ending] กด Play ก่อน แล้วค่อยกดเมนูนี้", this);
            return;
        }
        if (_running)
            return;
        _played = false;
        BeginEnding();
    }

    [ContextMenu("Test Videos Only (Credits + Joke)")]
    private void TestVideos()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("[Ending] กด Play ก่อน แล้วค่อยกดเมนูนี้", this);
            return;
        }
        if (_running)
            return;
        _played = true;
        _running = true;
        StartCoroutine(RunVideosOnly());
    }

    [ContextMenu("Stop + Reset (Test)")]
    private void StopAndReset()
    {
        if (!Application.isPlaying)
            return;
        StopAllCoroutines();
        if (SubtitleSystem.Instance != null)
            SubtitleSystem.Instance.StopSubtitle();
        if (_videoPlayer != null)
            _videoPlayer.Stop();
        foreach (AudioSource source in _sources)
        {
            if (source == null)
                continue;
            source.Stop();
            source.volume = 1f;
        }
        ReleasePlayer();
        SetAlpha(_black, 0f);
        _running = false;
        _played = false;
        _tensionStarted = false;
        _musicStarted = false;
        _musicPhase2Started = false;
        _musicDucked = false;
        _musicEnding = false;
        _musicFades.Clear();
        _heartbeatOn = true;
        _mixerTakenOver = false;
        _tension = 0f;
    }

    // ===================================================================
    // ลำดับฉากจบ
    // ===================================================================

    private void HandleInteract(GameObject rootPlayer)
    {
        if (_startMode != StartMode.Interact)
            return;
        BeginEnding();
    }

    private IEnumerator RunEnding()
    {
        Log("เริ่มฉากจบ");
#if UNITY_EDITOR
        // กด Play ทั้งที่ช่องในฉากยังว่าง — เติมให้แค่รอบ Play นี้ จะได้มีเพลง/เสียงพูดตอนเทส
        if (NeedsAutoFill())
        {
            AutoFillEndingAssets();
            Debug.LogWarning("[Ending] ช่องเพลงผีตานี / Subtitle ในฉากยังว่าง — เติมให้ชั่วคราวแค่รอบ Play นี้ ออกจาก Play แล้วคลิกขวาที่ EndingCutsceneController → 'Auto-Fill Ending Assets' แล้วกด Ctrl+S", this);
        }
        else if (_musicPhase1 == null || _musicPhase2 == null || _introSubtitle == null || _bossSubtitle == null)
        {
            Debug.LogWarning("[Ending] มีช่องเพลง/บทพูดที่ยังว่างอยู่ — คลิกขวาที่ EndingCutsceneController → 'Auto-Fill Ending Assets' แล้วกด Ctrl+S เพื่อเติมให้อัตโนมัติ", this);
        }
#endif
        FindPlayer(true);
        EnsureOverlay();
        EnsureAudio();
        EnsureVignette();

        if (_interactor != null)
        {
            _interactor.SetCanInteract(false);
            _interactor.SetHideInteract(true);
        }

        // ---------- Phase 2: ล็อก / ปิด UI / เพลงเฟส 1 / รินพูด + เข้าหาหัวใจ ----------
        LockPlayer();
        if (SubtitleSystem.Instance != null)
            SubtitleSystem.Instance.StopSubtitle();

        if (_musicStart == MusicStart.EndingTrigger)
            TakeOverBgmForEndingMusic();

        onStartDestroyHeart?.Invoke();

        // ขยับกล้องเข้าหาหัวใจไปพร้อมกับบทพูดรินตอนเริ่ม — รอจนครบทั้งกล้องและเสียงพูด
        Coroutine approachRoutine = StartCoroutine(Approach());
        if (_introDialogueDelay > 0f)
            yield return Wait(_introDialogueDelay);
        yield return PlaySubtitleBlock(_introSubtitle, _introFallbackLines);
        yield return approachRoutine;
        yield return Wait(_pauseAfterIntroDialogue);

        // เงียบหลอก — ตัดหัวใจเต้น + เสียงโลกทั้งหมด (เพลงเฟส 1 ยังคลอต่อจนถึงเครดิต)
        _heartbeatOn = false;
        _mixerTakenOver = true;
        MuteParam(_bgmParam);
        MuteParam(_sfxParam);
        Log("Phase 2: เงียบหลอก");
        yield return Wait(_vacuumSilence);

        // ---------- Phase 3: เสียงข้างหลัง / หันไปเจอ ----------
        PlayBehindSound();
        yield return Wait(_pauseAfterBehindSound);

        ShowAttacker();
        onAttackerAppear?.Invoke();
        yield return WhipTurnAndHit();

        // ---------- Phase 4: ตัดดำทันที ----------
        SetAlpha(_black, 1f);
        HideAttacker();
        if (SoundManager.Instance != null)
            SoundManager.Instance.StopBGM();
        SetVignette(0f);
        onScreenBlack?.Invoke();
        Log("Phase 4: ตัดดำ");

        StartTinnitus();
        StartCoroutine(PlayLater(_fallSource, _bodyFallClip, _bodyFallVolume, _bodyFallDelay, _bodyFallStartOffset));
        yield return Wait(_knockedOutHold);

        // ---------- Phase 5: บอส ----------
        yield return BossFootsteps();
        yield return Wait(_silenceBeforeDialogue);
        yield return PlaySubtitleBlock(_bossSubtitle, _lines);

        if (_dragAwayClip != null)
            PlayClip(_dragSource, _dragAwayClip, _dragAwayVolume);
        yield return Wait(_dragBeforeFade);
        yield return FadeAllAudio(_finalFadeOut);

        yield return Wait(_blackHoldBeforeTitle);
        if (_showEndTitle && !string.IsNullOrEmpty(_endTitle))
        {
            if (_musicStart == MusicStart.EndTitle)
                TakeOverBgmForEndingMusic();
            yield return ShowTitle();
        }

        // จบช่วงซับแล้ว คืนชั้น SubtitleUI ก่อนขึ้นวิดีโอ
        RestoreSubtitleUI();

        // ---------- เครดิต + มุก ----------
        yield return PlayVideos();

        FinishEnding();
    }

    private IEnumerator RunVideosOnly()
    {
        EnsureOverlay();
        EnsureAudio();
        FindPlayer(true);
        LockPlayer();
        RestoreSubtitleUI();
        SetAlpha(_black, 1f);
        yield return PlayVideos();
        FinishEnding();
    }

    // เฟส 1 วนตั้งแต่เข้าฉากจบ → พอขึ้นเครดิตค่อยสลับเป็นเฟส 2 (หรือสลับตอนคลิปมุกถ้าตั้งค่าไว้)
    private IEnumerator PlayVideos()
    {
        if (_musicPhase2Start == MusicPhase2Start.Credits)
        {
            if (_musicPhase2 == null)
                TakeOverBgmForEndingMusic();

            if (_creditsVideo != null)
            {
                yield return PlayVideo(_creditsVideo, _creditsVolume, true, true, _creditsPrompt, _creditsFastPrompt,
                                       () => StartCoroutine(MusicPhase2()));
                yield return PlayVideo(_jokeVideo, _jokeVolume, false, _jokeSkippable, _jokePrompt, _jokePrompt, null);
            }
            else if (_jokeVideo != null)
            {
                yield return PlayVideo(_jokeVideo, _jokeVolume, false, _jokeSkippable, _jokePrompt, _jokePrompt,
                                       () => StartCoroutine(MusicPhase2()));
            }
            else if (_musicPhase2 != null)
            {
                yield return MusicPhase2();
            }
            yield break;
        }

        // โหมดเดิม: เครดิตใช้เฟส 1 → คลิปมุกค่อยสลับเป็นเฟส 2
        TakeOverBgmForEndingMusic();
        yield return PlayVideo(_creditsVideo, _creditsVolume, true, true, _creditsPrompt, _creditsFastPrompt, null);
        yield return PlayVideo(_jokeVideo, _jokeVolume, false, _jokeSkippable, _jokePrompt, _jokePrompt,
                               () => StartCoroutine(MusicPhase2()));
    }

    private void FinishEnding()
    {
        Log("จบฉากจบ");
        onEndingComplete?.Invoke();

        switch (_endAction)
        {
            case EndAction.MainMenu:
                if (SceneLoader.Instance != null)
                {
                    StartCoroutine(LoadAfterHold(() => SceneLoader.Instance.LoadMainMenu()));
                    return;
                }
                Debug.LogWarning("[Ending] ไม่มี SceneLoader ในฉาก — โหลด Main Menu ไม่ได้ ค้างไว้แทน", this);
                break;

            case EndAction.LoadScene:
                if (!string.IsNullOrEmpty(_sceneName))
                {
                    StartCoroutine(LoadAfterHold(() =>
                    {
                        if (SceneLoader.Instance != null)
                            SceneLoader.Instance.LoadScene(_sceneName);
                        else
                            SceneManager.LoadScene(_sceneName);
                    }));
                    return;
                }
                Debug.LogWarning("[Ending] ยังไม่ได้ใส่ Scene Name — ค้างไว้แทน", this);
                break;
        }

        // Stay: คืนทุกอย่างให้เล่นต่อได้ (ไว้เทส)
        StartCoroutine(ReturnControl());
    }

    private IEnumerator LoadAfterHold(Action load)
    {
        SetAlpha(_black, 1f);
        bool music = StopMusic();
        yield return Wait(music ? Mathf.Max(_holdBeforeLoad, _musicFadeOut) : _holdBeforeLoad);

        // ปุ่มต้องกลับมาใช้ได้ใน scene ถัดไป / เสียงและ UI คืนตอน scene ใหม่โหลดเสร็จ (กันโผล่แวบช่วงโหลด)
        if (_interact != null)
            _interact.RemoveBlocker(this);
        UnlockInput();
        RestoreMixerAfterNextLoad();
        RestoreUiAfterNextLoad();
        FreeCursor();
        SceneManager.sceneLoaded -= FreeCursorOnLoad;
        SceneManager.sceneLoaded += FreeCursorOnLoad;
        _running = false;
        load();
    }

    // เกมเพลย์ล็อกเมาส์ไว้กลางจอ — ปกติปลดมาตั้งแต่ตอนกด Pause แต่ฉากจบไม่ผ่าน Pause เมนูหลักเลยไม่มีเคอร์เซอร์
    // ปลดก่อนโหลด แล้วย้ำอีกทีตอน scene ใหม่โหลดเสร็จ (ด่านถัดไปจะล็อกกลับเองใน Start ของกล้อง)
    private static void FreeCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private static void FreeCursorOnLoad(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= FreeCursorOnLoad;
        FreeCursor();
    }

    private IEnumerator ReturnControl()
    {
        StopMusic();
        ReleasePlayer();
        yield return FadeImage(_black, 1f, 0f, 1f);
        _running = false;
    }

    // ===================================================================
    // Phase 1: ระยะใกล้หัวใจ
    // ===================================================================

    private void UpdateTension()
    {
        if (!_tensionStarted && _tension > 0.05f)
        {
            _tensionStarted = true;
            onTensionStart?.Invoke();
            if (_musicStart == MusicStart.TensionZone)
                TakeOverBgmForEndingMusic();
        }

        if (!_mixerTakenOver)
        {
            if (_tension > 0.001f)
                SetParamOffset(_bgmParam, _tensionMusicDb * _tension);
            else
                RestoreParam(_bgmParam);
        }

        if (!_running)
            SetVignette(_tension * _tensionVignette);

        if (!_heartbeatOn || _tension < 0.02f || _heartbeatClips == null || _heartbeatClips.Length == 0)
            return;

        if (Time.unscaledTime < _nextBeatTime)
            return;

        EnsureAudio();
        AudioClip clip = _heartbeatClips[_beatIndex % _heartbeatClips.Length];
        if (clip != null)
        {
            float volume = Mathf.Lerp(_heartbeatMinVolume, _heartbeatMaxVolume, _tension);
            _heartSource.PlayOneShot(clip, volume);
        }

        // 2 ไฟล์ขึ้นไป = ตุบ-ตับ (เว้นสั้น) แล้วเว้นยาว / ไฟล์เดียว = เว้นเท่ากัน
        float interval = Mathf.Lerp(_heartbeatSlowInterval, _heartbeatFastInterval, _tension);
        bool pair = _heartbeatClips.Length > 1;
        float gap = !pair ? interval : (_beatIndex % 2 == 0 ? interval * 0.35f : interval * 0.65f);
        _beatIndex++;
        _nextBeatTime = Time.unscaledTime + gap;
    }

    // ===================================================================
    // Phase 2–3: กล้อง
    // ===================================================================

    private IEnumerator Approach()
    {
        float vignette0 = _vignetteValue;
        float vignette1 = Mathf.Max(vignette0, _cutsceneVignette);

        if (_cameraTransform == null)
        {
            float w = 0f;
            while (w < _approachDuration)
            {
                w += Time.unscaledDeltaTime;
                SetVignette(Mathf.Lerp(vignette0, vignette1, Evaluate(_approachCurve, w / _approachDuration)));
                yield return null;
            }
            yield break;
        }

        Vector3 p0 = _cameraTransform.position;
        Quaternion r0 = _cameraTransform.rotation;
        float fov0 = GetFov();
        float fov1 = fov0 - _fovDrop;
        Vector3 heart = HeartPosition;

        // เดินเอง = กล้องตามตัวผู้เล่นไป (ตอนคัตซีนกล้องไม่ตามตัวเอง) / ไม่เดิน = ขยับกล้องเข้าไปนิดเดียว
        bool walk = _walkToHeart && _locomotion != null;
        Transform body = walk ? _locomotion.transform : null;
        Vector3 body0 = walk ? body.position : Vector3.zero;
        Vector3 lean = Vector3.zero;
        if (!walk)
        {
            Vector3 toHeart = heart - p0;
            float distance = toHeart.magnitude;
            Vector3 direction = distance > 0.001f ? toHeart / distance : _cameraTransform.forward;
            lean = direction * Mathf.Clamp(distance - _minDistanceToHeart, 0f, _approachDistance);
        }
        else
        {
            StartForcedWalk();
        }

        bool walking = walk;
        float t = 0f;
        while (t < _approachDuration || walking)
        {
            t += Time.unscaledDeltaTime;
            float k = Evaluate(_approachCurve, t / _approachDuration);

            if (walking)
                walking = UpdateForcedWalk(t);

            Vector3 position = walk ? p0 + (body.position - body0) : p0 + lean * k;
            _cameraTransform.position = position;

            Vector3 look = heart - position;
            Quaternion r1 = look.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(look) : r0;
            SetCameraRotation(Quaternion.Slerp(r0, r1, k));
            SetFov(Mathf.Lerp(fov0, fov1, k));
            SetVignette(Mathf.Lerp(vignette0, vignette1, k));
            yield return null;
        }

        StopForcedWalk(true);
    }

    // ปลดล็อกขาชั่วคราวให้ PlayerLocomotion เดินด้วยค่าที่เราป้อนแทนปุ่ม (ปุ่มยังโดนปิดอยู่)
    private void StartForcedWalk()
    {
        if (_locomotion == null)
            return;
        _forcedWalking = true;
        _locomotion.UnlockLocomotion(this);
        Log("Phase 2: บังคับเดินเข้าหาหัวใจ");
    }

    // false = เดินถึงแล้ว หรือเดินนานเกิน
    private bool UpdateForcedWalk(float elapsed)
    {
        if (!_forcedWalking || _locomotion == null)
            return false;

        Vector3 toHeart = HeartPosition - _locomotion.transform.position;
        toHeart.y = 0f;
        if (toHeart.magnitude <= _walkStopDistance || elapsed >= _walkMaxTime)
        {
            StopForcedWalk(true);
            return false;
        }

        // PlayerLocomotion อ่านทิศเทียบกับกล้อง (x = ขวา / z = หน้า) และคูณความเร็ววิ่งปกติ — แปลงให้เดินตรงไปหาหัวใจด้วยความเร็วที่ตั้งไว้
        Transform reference = Camera.main != null ? Camera.main.transform : _cameraTransform;
        Vector3 forward = reference.forward;
        Vector3 right = reference.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 direction = toHeart.normalized;
        float fullSpeed = _locomotion.CurrentSpeed * _locomotion.SpeedMultiplier;
        float amount = fullSpeed > 0.01f ? Mathf.Clamp01(_walkSpeed / fullSpeed) : 1f;
        _locomotion.SetDirection(new Vector3(Vector3.Dot(direction, right), 0f, Vector3.Dot(direction, forward)) * amount);
        return true;
    }

    private void StopForcedWalk(bool relock)
    {
        if (!_forcedWalking)
            return;
        _forcedWalking = false;
        if (_locomotion == null)
            return;

        _locomotion.SetDirection(Vector3.zero);
        if (relock && _locked)
            _locomotion.LockLocomotion(this);
    }

    // หันขวับ → โดนฟาดระหว่างหัน (ตาม Hit At Turn) → ออกจากฟังก์ชันตรงจังหวะตัดดำ
    private IEnumerator WhipTurnAndHit()
    {
        bool hasCamera = _cameraTransform != null;
        float yaw0 = 0f, pitch0 = 0f, yaw1 = 0f;
        if (hasCamera)
        {
            Vector3 euler = _cameraTransform.rotation.eulerAngles;
            yaw0 = euler.y;
            pitch0 = NormalizeAngle(euler.x);
            yaw1 = yaw0 + (_turnRight ? 180f : -180f);
        }

        float hitTime = _turnDuration * _hitAtTurn;
        bool hit = false;
        float t = 0f;
        while (true)
        {
            t += Time.unscaledDeltaTime;
            if (hasCamera)
            {
                float k = Evaluate(_turnCurve, t / _turnDuration);
                float yaw = Mathf.LerpUnclamped(yaw0, yaw1, k);
                float pitch = Mathf.LerpUnclamped(pitch0, _turnPitch, k);
                SetCameraRotation(Quaternion.Euler(pitch, yaw, 0f));
            }

            if (!hit && t >= hitTime)
            {
                hit = true;
                Punch();
                PlayClip(_hitSource, _headHitClip, _headHitVolume);
                Log("Phase 3: โดนฟาด");
            }

            if (hit && t >= hitTime + _punchDuration)
                yield break;

            yield return null;
        }
    }

    private void Punch()
    {
        CameraShaker shaker = CameraShaker.Instance;
        if (shaker == null)
            return;
        shaker.Kick(_punchRadius, _punchDuration, _turnRight ? -_punchTilt : _punchTilt);
        shaker.AddTrauma(_punchTrauma);
    }

    private void SetCameraRotation(Quaternion rotation)
    {
        if (_camera != null)
            _camera.SetLookRotation(rotation);
        else if (_cameraTransform != null)
            _cameraTransform.rotation = rotation;
    }

    private float GetFov()
    {
        if (_camera != null && _camera.vcamGameplay != null)
            return _camera.vcamGameplay.Lens.FieldOfView;
        return Camera.main != null ? Camera.main.fieldOfView : 60f;
    }

    private void SetFov(float fov)
    {
        if (_camera != null && _camera.vcamGameplay != null)
            _camera.vcamGameplay.Lens.FieldOfView = fov;
    }

    // ===================================================================
    // Phase 3: เงาคนร้าย / เสียงข้างหลัง
    // ===================================================================

    private Vector3 FlatForward()
    {
        Vector3 forward = _cameraTransform != null ? _cameraTransform.forward : transform.forward;
        forward.y = 0f;
        return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
    }

    private void PlayBehindSound()
    {
        if (_behindSoundClip == null || _behindSource == null)
            return;

        Vector3 origin = _cameraTransform != null ? _cameraTransform.position : HeartPosition;
        _behindSource.transform.position = origin - FlatForward() * _behindSoundDistance + Vector3.down * 1.2f;
        _behindSource.PlayOneShot(_behindSoundClip, _behindSoundVolume);
        Log("Phase 3: เสียงข้างหลัง");
    }

    private void ShowAttacker()
    {
        if (_attackerSilhouette == null)
            return;

        Vector3 origin = _cameraTransform != null ? _cameraTransform.position : HeartPosition;
        Vector3 back = -FlatForward();
        Vector3 position = origin + back * _attackerDistance;
        position.y = origin.y - _eyeHeight;

        _attackerSilhouette.transform.SetPositionAndRotation(position, Quaternion.LookRotation(-back));
        _attackerSilhouette.SetActive(true);
    }

    private void HideAttacker()
    {
        if (_attackerSilhouette != null)
            _attackerSilhouette.SetActive(false);
    }

    // ===================================================================
    // Phase 4–5: เสียง
    // ===================================================================

    private void StartTinnitus()
    {
        if (_tinnitusClip == null || _tinnitusSource == null)
            return;

        _tinnitusSource.clip = _tinnitusClip;
        _tinnitusSource.volume = _tinnitusVolume;
        _tinnitusSource.Play();
        _tinnitusSource.time = Mathf.Min(_tinnitusStartOffset, Mathf.Max(0f, _tinnitusClip.length - 0.1f));
        StartCoroutine(FadeSource(_tinnitusSource, _tinnitusVolume, 0f, _tinnitusFadeOut, true));
    }

    private IEnumerator PlayLater(AudioSource source, AudioClip clip, float volume, float delay, float startOffset)
    {
        yield return Wait(delay);
        if (source == null || clip == null)
            yield break;

        source.clip = clip;
        source.volume = volume;
        source.Play();
        source.time = Mathf.Min(startOffset, Mathf.Max(0f, clip.length - 0.05f));
    }

    private IEnumerator BossFootsteps()
    {
        if (_bossStepCount <= 0)
            yield break;

        bool hasClips = _bossFootsteps != null && _bossFootsteps.Length > 0;
        for (int i = 0; i < _bossStepCount; i++)
        {
            if (hasClips && _stepsSource != null)
            {
                AudioClip clip = _bossFootsteps[UnityEngine.Random.Range(0, _bossFootsteps.Length)];
                if (clip != null)
                {
                    // ค่อย ๆ ดังขึ้น = เดินเข้ามาใกล้
                    float closeness = (i + 1f) / _bossStepCount;
                    _stepsSource.pitch = _bossStepPitch * UnityEngine.Random.Range(0.96f, 1.04f);
                    _stepsSource.PlayOneShot(clip, Mathf.Lerp(0.35f, 1f, closeness) * _bossStepVolume);
                }
            }
            yield return Wait(_bossStepInterval);
        }
    }

    // เล่นบทพูดผ่าน SubtitleSystem ของเกม (ซับอังกฤษ + เสียงผ่าน SoundManager)
    // ถ้าไม่ได้ใส่ SubtitleDataSO หรือฉากนี้ไม่มี SubtitleSystem จะ fallback ไปใช้ซับในตัวแทน
    private IEnumerator PlaySubtitleBlock(SubtitleDataSO subtitleData, List<Line> fallbackLines)
    {
        bool useSystem = subtitleData != null && subtitleData.Lines != null &&
                         subtitleData.Lines.Length > 0 && SubtitleSystem.Instance != null;

        if (!useSystem && (fallbackLines == null || fallbackLines.Count == 0))
            yield break;

        SetMusicDucked(true);

        if (useSystem)
        {
            ElevateSubtitleUI();
            SubtitleSystem.Instance.PlaySubtitle(subtitleData);
            while (SubtitleSystem.Instance != null && SubtitleSystem.Instance.IsPlaying)
                yield return null;
            yield return Wait(_subtitleFadeOutPad);
        }
        else
        {
            yield return PlayFallbackLines(fallbackLines);
        }

        SetMusicDucked(false);
    }

    private IEnumerator PlayFallbackLines(List<Line> lines)
    {
        if (lines == null)
            yield break;

        foreach (Line line in lines)
        {
            if (line == null)
                continue;

            if (line.Voice != null && _voiceSource != null)
                _voiceSource.PlayOneShot(line.Voice, line.VoiceVolume);

            const float fade = 0.2f;
            _subtitleText.text = line.Text ?? "";
            yield return FadeText(_subtitleText, 0f, 1f, fade);
            yield return Wait(Mathf.Max(0f, line.Duration - fade * 2f));
            yield return FadeText(_subtitleText, 1f, 0f, fade);
            yield return Wait(line.GapAfter);
        }
    }

    private IEnumerator ShowTitle()
    {
        _titleText.text = _endTitle;
        yield return FadeText(_titleText, 0f, 1f, _endTitleFade);
        yield return Wait(_endTitleHold);
        yield return FadeText(_titleText, 1f, 0f, _endTitleFade);
    }

    private IEnumerator FadeAllAudio(float duration)
    {
        var from = new List<float>();
        foreach (AudioSource source in _sources)
            from.Add(source != null ? source.volume : 0f);

        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - Mathf.Clamp01(t / duration);
            for (int i = 0; i < _sources.Count; i++)
                if (IsFadeableSfxSource(_sources[i]))
                    _sources[i].volume = from[i] * k;
            yield return null;
        }

        foreach (AudioSource source in _sources)
        {
            if (!IsFadeableSfxSource(source))
                continue;
            source.Stop();
            source.volume = 1f;
        }
    }

    private bool IsFadeableSfxSource(AudioSource source) =>
        source != null && source != _videoAudio && source != _music1Source && source != _music2Source;

    // ===================================================================
    // วิดีโอ
    // ===================================================================

    private IEnumerator PlayVideo(VideoClip clip, float volume, bool canSpeedUp, bool canSkip,
                                  string prompt, string fastPrompt, Action onStarted)
    {
        if (clip == null)
            yield break;

        EnsureVideo();
        Log($"วิดีโอ {clip.name}");

        int width = Mathf.Max(16, (int)clip.width);
        int height = Mathf.Max(16, (int)clip.height);
        if (_videoTexture == null || _videoTexture.width != width || _videoTexture.height != height)
        {
            if (_videoTexture != null)
            {
                _videoTexture.Release();
                Destroy(_videoTexture);
            }
            _videoTexture = new RenderTexture(width, height, 0);
        }

        _videoPlayer.targetTexture = _videoTexture;
        _videoImage.texture = _videoTexture;
        _videoFitter.aspectRatio = (float)width / height;

        _videoPlayer.clip = clip;
        _videoPlayer.playbackSpeed = 1f;
        _videoAudio.volume = volume;
        _videoAudio.mute = false;
        _videoPlayer.controlledAudioTrackCount = (ushort)Mathf.Min(1, clip.audioTrackCount);
        if (clip.audioTrackCount > 0)
        {
            _videoPlayer.EnableAudioTrack(0, true);
            _videoPlayer.SetTargetAudioSource(0, _videoAudio);
        }

        bool finished = false;
        VideoPlayer.EventHandler onEnd = _ => finished = true;
        _videoPlayer.loopPointReached += onEnd;

        _videoPlayer.Prepare();
        float timeout = Time.unscaledTime + 10f;
        while (!_videoPlayer.isPrepared && Time.unscaledTime < timeout)
            yield return null;

        if (!_videoPlayer.isPrepared)
        {
            Debug.LogWarning($"[Ending] เปิดวิดีโอ {clip.name} ไม่ได้ ข้ามไป", this);
            _videoPlayer.loopPointReached -= onEnd;
            yield break;
        }

        _videoPlayer.Play();
        onStarted?.Invoke();
        _skipPressedLatch = SkipPressed();   // กดค้างมาจากก่อนหน้า ไม่นับ
        SetPrompt(canSpeedUp || canSkip ? prompt : "");
        yield return FadeImage(_videoImage, 0f, 1f, _videoFade);

        bool fast = false;
        while (!finished)
        {
            if (WasSkipPressed())
            {
                if (canSpeedUp && !fast)
                {
                    fast = true;
                    _videoPlayer.playbackSpeed = _skipSpeed;
                    _videoAudio.mute = true;   // เสียงตอนเร่งจะเพี้ยน ปิดไว้
                    SetPrompt(canSkip ? fastPrompt : "");
                }
                else if (canSkip)
                {
                    break;
                }
            }

            // เผื่อ event ไม่มา (บางไฟล์ / บางแพลตฟอร์ม)
            if (_videoPlayer.isPrepared && !_videoPlayer.isPlaying && _videoPlayer.frame > 0 &&
                (ulong)_videoPlayer.frame >= _videoPlayer.frameCount - 1)
                finished = true;

            yield return null;
        }

        _videoPlayer.loopPointReached -= onEnd;
        SetPrompt("");
        yield return FadeImage(_videoImage, 1f, 0f, _videoFade);
        _videoPlayer.Stop();
        _videoPlayer.playbackSpeed = 1f;
    }

    private bool WasSkipPressed()
    {
        bool now = SkipPressed();
        bool pressed = now && !_skipPressedLatch;
        _skipPressedLatch = now;
        return pressed;
    }

    private static bool SkipPressed()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.spaceKey.isPressed || keyboard.enterKey.isPressed ||
                                 keyboard.escapeKey.isPressed || keyboard.eKey.isPressed))
            return true;

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.isPressed)
            return true;

        Gamepad pad = Gamepad.current;
        return pad != null && (pad.buttonSouth.isPressed || pad.startButton.isPressed);
    }

    private void SetPrompt(string text)
    {
        if (_promptText == null)
            return;
        _promptText.text = text ?? "";
        _promptText.alpha = string.IsNullOrEmpty(text) ? 0f : 0.75f;
    }

    // ===================================================================
    // เพลงปิดท้าย (เพลงผีตานี เฟส 1 → เฟส 2)
    // ===================================================================

    // ตัดเพลงด่านเดิมแล้วเปิดเฟส 1 บนช่อง Voice (กัน BGM ด่านเดิมทับ และไม่โดน MuteParam(BGMVolume))
    private void TakeOverBgmForEndingMusic()
    {
        if (_musicPhase1 == null)
            return;

        _mixerTakenOver = true;
        MuteParam(_bgmParam);
        if (SoundManager.Instance != null)
            SoundManager.Instance.StopBGM();
        StartMusicPhase1();
    }

    // ออกช่องเดียวกับเสียงฉากจบ (BGM โดนปิดไว้จนกว่าจะโหลด scene ใหม่ — กันเสียงป่าของด่านโผล่กลับมา)
    private void StartMusicPhase1()
    {
        if (_musicStarted || _musicPhase2Started || _musicEnding || _musicPhase1 == null)
            return;
        _musicStarted = true;

        EnsureMusic();
        CaptureMusicMixGain();
        _music1Source.clip = _musicPhase1;
        _music1Source.loop = true;
        _music1Source.volume = 0f;
        _music1Source.Play();

        // เก็บไว้ในช่องเดียวกับเฟด — พอสลับเฟส 2 / จบเพลง FadeMusic จะหยุดตัวนี้ให้เอง
        if (_musicFades.TryGetValue(_music1Source, out Coroutine running) && running != null)
            StopCoroutine(running);
        _musicFades[_music1Source] = StartCoroutine(DrivePhase1Volume());
        Log($"เพลงเฟส 1: {_musicPhase1.name}");
    }

    // เงียบ → ระดับเริ่ม (Fade In) → ค่อย ๆ ดังขึ้นจนเต็ม (Ramp Time) / มีคนพูด = หรี่ลงตาม Dialogue Duck
    private IEnumerator DrivePhase1Volume()
    {
        float start = Time.unscaledTime;
        float duck = _musicDucked ? _musicDialogueDuck : 1f;

        while (_music1Source != null)
        {
            float t = Time.unscaledTime - start;
            float level;
            if (_musicFadeIn > 0f && t < _musicFadeIn)
                level = Mathf.Lerp(0f, _phase1StartVolume, t / _musicFadeIn);
            else if (_phase1RampTime > 0f)
                level = Mathf.Lerp(_phase1StartVolume, _phase1Volume, (t - _musicFadeIn) / _phase1RampTime);
            else
                level = _phase1Volume;

            float duckTarget = _musicDucked ? _musicDialogueDuck : 1f;
            duck = Mathf.MoveTowards(duck, duckTarget, Time.unscaledDeltaTime / _musicDuckFade);

            _music1Source.volume = MusicLevel(level * duck);
            yield return null;
        }
    }

    private void SetMusicDucked(bool ducked)
    {
        _musicDucked = ducked;
    }

    // เพลงฉากจบออกช่อง Voice (ช่อง BGM โดนปิดไว้) — ชดเชยให้ดังเท่ากับเล่นในช่อง BGM
    // ผู้เล่นลดเพลงในเมนูตั้งค่าไว้เท่าไหร่ เพลงฉากจบก็เบาตามนั้น
    private void CaptureMusicMixGain()
    {
        _musicMixGain = 1f;
        if (_mixer == null || string.IsNullOrEmpty(_voiceParam))
            return;
        if (!TryGetOriginal(_bgmParam, out float bgmDb) || !_mixer.GetFloat(_voiceParam, out float voiceDb))
            return;
        _musicMixGain = bgmDb <= -79f ? 0f : Mathf.Clamp(Mathf.Pow(10f, (bgmDb - voiceDb) / 20f), 0f, 4f);
    }

    private float MusicLevel(float volume) => Mathf.Clamp01(volume * _musicMixGain);

    private IEnumerator MusicPhase2()
    {
        yield return Wait(_phase2Delay);
        if (_musicEnding || _musicPhase2Started || _musicPhase2 == null)
            yield break;
        _musicPhase2Started = true;

        _mixerTakenOver = true;
        MuteParam(_bgmParam);
        if (SoundManager.Instance != null)
            SoundManager.Instance.StopBGM();

        EnsureMusic();
        CaptureMusicMixGain();
        _music2Source.clip = _musicPhase2;
        _music2Source.loop = _phase2Loop;
        _music2Source.volume = _musicCrossfade > 0f ? 0f : MusicLevel(_phase2Volume);
        _music2Source.Play();
        _music2Source.time = Mathf.Min(_phase2StartTime, Mathf.Max(0f, _musicPhase2.length - 0.1f));

        FadeMusic(_music2Source, MusicLevel(_phase2Volume), _musicCrossfade, false);
        FadeMusic(_music1Source, 0f, _musicCrossfade, true);
        Log($"เพลงเฟส 2: {_musicPhase2.name}");
    }

    /// <returns>true = มีเพลงกำลังเล่นอยู่ (ต้องรอให้ค่อย ๆ เงียบ)</returns>
    private bool StopMusic()
    {
        _musicEnding = true;
        bool playing = false;
        foreach (AudioSource source in new[] { _music1Source, _music2Source })
        {
            if (source == null || !source.isPlaying)
                continue;
            playing = true;
            FadeMusic(source, 0f, _musicFadeOut, true);
        }
        return playing;
    }

    private void EnsureMusic()
    {
        if (_music1Source != null)
            return;
        _music1Source = CreateSource("Music Phase 1", false, false);
        _music2Source = CreateSource("Music Phase 2", false, false);
    }

    // เฟดซ้อนกันไม่ได้ — สั่งใหม่ก็หยุดอันเก่าก่อน
    private void FadeMusic(AudioSource source, float to, float duration, bool stopAtEnd)
    {
        if (source == null)
            return;
        if (_musicFades.TryGetValue(source, out Coroutine running) && running != null)
            StopCoroutine(running);
        _musicFades[source] = StartCoroutine(FadeSource(source, source.volume, to, duration, stopAtEnd));
    }

    // ===================================================================
    // ผู้เล่น & UI
    // ===================================================================

    private void FindPlayer(bool force = false)
    {
        if (!force && _locomotion != null && _camera != null && _interact != null)
            return;
        if (!force && Time.unscaledTime < _nextFindTime)
            return;
        _nextFindTime = Time.unscaledTime + 1f;

        if (_locomotion == null)
            _locomotion = PlayerLookup.Find<PlayerLocomotion>();
        if (_locomotion == null)
            _locomotion = FindAnyObjectByType<PlayerLocomotion>();
        if (_camera == null)
            _camera = PlayerLookup.Find<PlayerCameraController>();
        if (_camera == null)
            _camera = FindAnyObjectByType<PlayerCameraController>();
        if (_interact == null)
            _interact = PlayerLookup.Find<CenterRayInteract>();
        if (_interact == null)
            _interact = FindAnyObjectByType<CenterRayInteract>();
        if (_cameraTransform == null)
            _cameraTransform = _camera != null ? _camera.transform : (Camera.main != null ? Camera.main.transform : null);
    }

    private float DistanceToPlayer()
    {
        Transform player = _locomotion != null ? _locomotion.transform : _cameraTransform;
        return player != null ? Vector3.Distance(player.position, HeartPosition) : -1f;
    }

    private void LockPlayer()
    {
        if (_locked)
            return;
        _locked = true;

        if (_locomotion != null)
            _locomotion.LockLocomotion(this);
        if (_interact != null)
            _interact.AddBlocker(this);

        // Cutscene Mode = HUD ซ่อนเอง (HUDVisibility) + กด Pause ไม่ได้ (PauseController) + กล้องหยุดตามเมาส์
        if (_camera != null)
        {
            _wasCutsceneMode = _camera.IsCutsceneMode;
            _camera.IsCutsceneMode = true;
        }
        _startFov = GetFov();

        HideGameplayUI();
        ElevateSubtitleUI();
        LockInput();
    }

    private void ReleasePlayer()
    {
        StopForcedWalk(false);
        if (_locked)
        {
            _locked = false;
            if (_locomotion != null)
                _locomotion.UnlockLocomotion(this);
            if (_interact != null)
                _interact.RemoveBlocker(this);
            if (_camera != null)
            {
                SetFov(_startFov);
                _camera.IsCutsceneMode = _wasCutsceneMode;
            }
        }

        RestoreSubtitleUI();
        RestoreGameplayUI();
        UnlockInput();
        RestoreMixer();
        HideAttacker();
        SetVignette(0f);
        SetPrompt("");
        if (_subtitleText != null) _subtitleText.alpha = 0f;
        if (_titleText != null) _titleText.alpha = 0f;
        if (_videoImage != null) SetAlpha(_videoImage, 0f);

        if (_interactor != null)
        {
            _interactor.SetCanInteract(true);
            _interactor.SetHideInteract(false);
        }
    }

    // ปิด UI เกมเพลย์ทั้งหมด (HUD / FPS / เลือดขอบจอ / ป้ายร่ายเวท / เมนูที่ค้างอยู่) เหลือเฉพาะ SubtitleUI
    private void HideGameplayUI()
    {
        if (UIManager.Instance != null)
            UIManager.Instance.CloseAll(instant: true);

        foreach (ExamineUI examine in FindObjectsByType<ExamineUI>(FindObjectsSortMode.None))
            examine.Close();

        foreach (HUDVisibility hud in FindObjectsByType<HUDVisibility>(FindObjectsSortMode.None))
        {
            if (hud.TryGetComponent(out CanvasGroup cg))
                cg.alpha = 0f;
            HideUiObject(hud.gameObject);
        }

        foreach (FPSCounter fps in FindObjectsByType<FPSCounter>(FindObjectsSortMode.None))
            HideUiObject(fps.gameObject);

        foreach (SpellCastPromptView prompt in FindObjectsByType<SpellCastPromptView>(FindObjectsSortMode.None))
            HideUiObject(prompt.gameObject);

        if (UIManager.Instance != null)
        {
            Transform uiRoot = UIManager.Instance.transform;
            for (int i = 0; i < uiRoot.childCount; i++)
            {
                Transform child = uiRoot.GetChild(i);
                if (child == null || !child.gameObject.activeSelf)
                    continue;
                string childName = child.name.Trim();
                if (string.Equals(childName, "ScreenBlood", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(childName, "Corsir", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(childName, "Crosshair", StringComparison.OrdinalIgnoreCase))
                {
                    HideUiObject(child.gameObject);
                }
            }
        }

        if (_extraUiToHide != null)
        {
            foreach (GameObject go in _extraUiToHide)
                HideUiObject(go);
        }
    }

    private void HideUiObject(GameObject go)
    {
        if (go == null || !go.activeSelf)
            return;
        if (_canvas != null && go == _canvas.gameObject)
            return;
        // ห้ามปิด SubtitleUI หรือตัวแม่ของมัน — ต้องแสดงซับระหว่างฉากจบ
        if (go.GetComponentInChildren<SubtitleUI>(true) != null)
            return;

        go.SetActive(false);
        if (!_hiddenUiObjects.Contains(go))
            _hiddenUiObjects.Add(go);
    }

    private void RestoreGameplayUI()
    {
        foreach (GameObject go in _hiddenUiObjects)
        {
            if (go != null)
                go.SetActive(true);
        }
        _hiddenUiObjects.Clear();
    }

    // ยก SubtitleLayer ของเกมขึ้นมาอยู่เหนือจอดำ (Overlay = 32765 / Subtitle = 32766)
    // เพื่อให้ซับของ SubtitleSystem แสดงได้ชัดทั้งช่วงรินพูดและช่วงบอสพูดบนจอดำ
    private void ElevateSubtitleUI()
    {
        if (_subtitleElevated)
            return;

        if (_subtitleUi == null)
            _subtitleUi = FindAnyObjectByType<SubtitleUI>(FindObjectsInactive.Include);
        if (_subtitleUi == null)
            return;

        _subtitleUiCanvas = _subtitleUi.GetComponent<Canvas>();
        if (_subtitleUiCanvas == null)
        {
            _subtitleUiCanvas = _subtitleUi.gameObject.AddComponent<Canvas>();
            _subtitleCanvasAdded = true;
            _subtitlePrevOverride = false;
            _subtitlePrevOrder = 0;
        }
        else
        {
            _subtitleCanvasAdded = false;
            _subtitlePrevOverride = _subtitleUiCanvas.overrideSorting;
            _subtitlePrevOrder = _subtitleUiCanvas.sortingOrder;
        }

        _subtitleUiCanvas.overrideSorting = true;
        _subtitleUiCanvas.sortingOrder = SubtitleSortingOrder;
        _subtitleElevated = true;
    }

    private void RestoreSubtitleUI()
    {
        if (!_subtitleElevated)
            return;
        _subtitleElevated = false;

        RestoreSubtitleCanvas(_subtitleUiCanvas, _subtitleCanvasAdded, _subtitlePrevOverride, _subtitlePrevOrder);
        _subtitleUiCanvas = null;
        _subtitleCanvasAdded = false;
    }

    private static void RestoreSubtitleCanvas(Canvas canvas, bool added, bool prevOverride, int prevOrder)
    {
        if (canvas == null)
            return;
        if (added)
        {
            Destroy(canvas);
        }
        else
        {
            canvas.overrideSorting = prevOverride;
            canvas.sortingOrder = prevOrder;
        }
    }

    // คืน UI ที่ซ่อนไว้ใน UIRoot (DontDestroyOnLoad) ตอน scene ถัดไปโหลดเสร็จ — กันโผล่แวบก่อนตัดไปเมนู
    private void RestoreUiAfterNextLoad()
    {
        if (_hiddenUiObjects.Count == 0 && !_subtitleElevated)
            return;

        s_pendingUiObjects.Clear();
        s_pendingUiObjects.AddRange(_hiddenUiObjects);
        _hiddenUiObjects.Clear();

        if (_subtitleElevated)
        {
            s_pendingSubtitleCanvas = _subtitleUiCanvas;
            s_pendingSubtitleCanvasAdded = _subtitleCanvasAdded;
            s_pendingSubtitlePrevOverride = _subtitlePrevOverride;
            s_pendingSubtitlePrevOrder = _subtitlePrevOrder;
            _subtitleElevated = false;
            _subtitleUiCanvas = null;
            _subtitleCanvasAdded = false;
        }

        SceneManager.sceneLoaded -= RestorePendingUi;
        SceneManager.sceneLoaded += RestorePendingUi;
    }

    private static void RestorePendingUi(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= RestorePendingUi;
        foreach (GameObject go in s_pendingUiObjects)
        {
            if (go != null)
                go.SetActive(true);
        }
        s_pendingUiObjects.Clear();

        RestoreSubtitleCanvas(s_pendingSubtitleCanvas, s_pendingSubtitleCanvasAdded,
                              s_pendingSubtitlePrevOverride, s_pendingSubtitlePrevOrder);
        s_pendingSubtitleCanvas = null;
        s_pendingSubtitleCanvasAdded = false;
    }

    // ผู้เล่น / ปืน / ยันต์ / Inventory ต่างคน new InputSystem_Actions() ของตัวเอง
    // ปิดแค่ไฟล์ asset ไม่พอ — เลยปิดทุก action ที่เปิดอยู่ทั้งเกม แล้วจำไว้เปิดคืนทีหลัง
    // (ปุ่มข้ามวิดีโออ่านจาก Keyboard / Mouse / Gamepad ตรง ๆ ไม่โดนปิดไปด้วย)
    private void LockInput()
    {
        DisableAllActions();
    }

    private void DisableAllActions()
    {
        _enabledScratch.Clear();
        InputSystem.ListEnabledActions(_enabledScratch);
        foreach (InputAction action in _enabledScratch)
        {
            action.Disable();
            if (!_disabledActions.Contains(action))
                _disabledActions.Add(action);
        }
        _enabledScratch.Clear();
    }

    private void UnlockInput()
    {
        foreach (InputAction action in _disabledActions)
        {
            if (action == null || action.enabled)
                continue;
            try
            {
                action.Enable();
            }
            catch (Exception)
            {
                // เจ้าของ action ถูกลบไปแล้ว (เปลี่ยน scene) — ข้ามได้
            }
        }
        _disabledActions.Clear();
    }

    // ===================================================================
    // Mixer
    // ===================================================================

    private bool TryGetOriginal(string param, out float value)
    {
        value = 0f;
        if (_mixer == null || string.IsNullOrEmpty(param))
            return false;
        if (_mixerOriginal.TryGetValue(param, out value))
            return true;
        if (!_mixer.GetFloat(param, out value))
            return false;
        _mixerOriginal[param] = value;
        return true;
    }

    private void SetParamOffset(string param, float offsetDb)
    {
        if (TryGetOriginal(param, out float original))
            _mixer.SetFloat(param, Mathf.Max(-80f, original + offsetDb));
    }

    private void MuteParam(string param)
    {
        if (TryGetOriginal(param, out _))
            _mixer.SetFloat(param, -80f);
    }

    private void RestoreParam(string param)
    {
        if (_mixer == null || string.IsNullOrEmpty(param) || !_mixerOriginal.TryGetValue(param, out float value))
            return;
        _mixer.SetFloat(param, value);
        _mixerOriginal.Remove(param);
    }

    private void RestoreMixer()
    {
        if (_mixer != null)
            foreach (KeyValuePair<string, float> pair in _mixerOriginal)
                _mixer.SetFloat(pair.Key, pair.Value);
        _mixerOriginal.Clear();
    }

    // คืนค่า mixer ตอน scene ใหม่โหลดเสร็จ — ตอนนั้นเสียงของด่านเก่าหายไปหมดแล้ว
    private void RestoreMixerAfterNextLoad()
    {
        if (_mixer == null || _mixerOriginal.Count == 0)
            return;

        s_pendingMixerAsset = _mixer;
        s_pendingMixer.Clear();
        foreach (KeyValuePair<string, float> pair in _mixerOriginal)
            s_pendingMixer[pair.Key] = pair.Value;
        _mixerOriginal.Clear();

        SceneManager.sceneLoaded -= RestorePendingMixer;
        SceneManager.sceneLoaded += RestorePendingMixer;
    }

    private static void RestorePendingMixer(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= RestorePendingMixer;
        if (s_pendingMixerAsset != null)
            foreach (KeyValuePair<string, float> pair in s_pendingMixer)
                s_pendingMixerAsset.SetFloat(pair.Key, pair.Value);
        s_pendingMixer.Clear();
        s_pendingMixerAsset = null;
    }

    // ===================================================================
    // สร้างของตอนเล่น (เสียง / จอดำ / วิดีโอ / ขอบจอ)
    // ===================================================================

    private void EnsureAudio()
    {
        if (_heartSource != null)
            return;

        _heartSource = CreateSource("Heartbeat", false, false);
        _behindSource = CreateSource("Behind (3D)", true, false);
        _hitSource = CreateSource("Head Hit", false, false);
        _tinnitusSource = CreateSource("Tinnitus", false, false);
        _fallSource = CreateSource("Body Fall", false, true);
        _stepsSource = CreateSource("Boss Steps", false, true);
        _voiceSource = CreateSource("Boss Voice", false, false);
        _dragSource = CreateSource("Drag Away", false, true);
        _dragSource.loop = true;
    }

    private AudioSource CreateSource(string sourceName, bool spatial, bool muffled)
    {
        var go = new GameObject("Ending Audio - " + sourceName);
        go.transform.SetParent(transform, false);

        AudioSource source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.outputAudioMixerGroup = _outputGroup;
        source.spatialBlend = spatial ? 1f : 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 1f;
        source.maxDistance = 20f;
        source.priority = 0;

        if (muffled)
        {
            AudioLowPassFilter filter = go.AddComponent<AudioLowPassFilter>();
            filter.cutoffFrequency = _muffleCutoff;
        }

        _sources.Add(source);
        return source;
    }

    private static void PlayClip(AudioSource source, AudioClip clip, float volume)
    {
        if (source == null || clip == null)
            return;
        source.clip = clip;
        source.volume = volume;
        source.Play();
    }

    private void EnsureOverlay()
    {
        if (_canvas != null)
            return;

        var root = new GameObject("Ending Overlay", typeof(RectTransform));
        root.transform.SetParent(transform, false);
        _canvas = root.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = OverlaySortingOrder;   // ต่ำกว่า SubtitleLayer 1 ชั้น เพื่อให้ซับเกมขึ้นบนจอดำได้
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _black = CreateChild<Image>("Black", root.transform);
        Stretch(_black.rectTransform);
        _black.color = new Color(0f, 0f, 0f, 0f);
        _black.raycastTarget = false;

        _videoImage = CreateChild<RawImage>("Video", root.transform);
        Stretch(_videoImage.rectTransform);
        _videoImage.color = new Color(1f, 1f, 1f, 0f);
        _videoImage.raycastTarget = false;
        _videoFitter = _videoImage.gameObject.AddComponent<AspectRatioFitter>();
        _videoFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        _subtitleText = CreateText("Subtitle", root.transform, _subtitleSize, new Vector2(1500f, 300f), Vector2.zero);
        _subtitleText.color = _subtitleColor;
        _titleText = CreateText("Title", root.transform, _endTitleSize, new Vector2(1600f, 300f), Vector2.zero);
        _promptText = CreateText("Prompt", root.transform, 26f, new Vector2(700f, 60f), Vector2.zero);
        RectTransform prompt = _promptText.rectTransform;
        prompt.anchorMin = prompt.anchorMax = new Vector2(1f, 0f);
        prompt.pivot = new Vector2(1f, 0f);
        prompt.anchoredPosition = new Vector2(-48f, 40f);
        _promptText.alignment = TextAlignmentOptions.BottomRight;
    }

    private void EnsureVideo()
    {
        EnsureOverlay();
        if (_videoPlayer != null)
            return;

        var go = new GameObject("Ending Video");
        go.transform.SetParent(transform, false);
        _videoPlayer = go.AddComponent<VideoPlayer>();
        _videoPlayer.playOnAwake = false;
        _videoPlayer.isLooping = false;
        _videoPlayer.waitForFirstFrame = true;
        _videoPlayer.skipOnDrop = true;
        _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
        _videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        _videoPlayer.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;

        _videoAudio = CreateSource("Video", false, false);
    }

    private void EnsureVignette()
    {
        if (_volume != null)
            return;

        var go = new GameObject("Ending Vignette");
        go.transform.SetParent(transform, false);
        _volume = go.AddComponent<Volume>();
        _volume.isGlobal = true;
        _volume.priority = 1000f;
        _profile = ScriptableObject.CreateInstance<VolumeProfile>();
        _volume.sharedProfile = _profile;

        _vignette = _profile.Add<Vignette>(true);
        _vignette.intensity.Override(0f);
        _vignette.smoothness.Override(0.6f);
        _vignette.color.Override(Color.black);
    }

    private void SetVignette(float intensity)
    {
        _vignetteValue = Mathf.Clamp01(intensity);
        if (_vignetteValue > 0.001f)
            EnsureVignette();
        if (_vignette != null)
            _vignette.intensity.Override(_vignetteValue);
    }

    private T CreateChild<T>(string childName, Transform parent) where T : Component
    {
        var go = new GameObject(childName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.AddComponent<T>();
    }

    private TextMeshProUGUI CreateText(string childName, Transform parent, float size, Vector2 box, Vector2 position)
    {
        TextMeshProUGUI text = CreateChild<TextMeshProUGUI>(childName, parent);
        if (_font != null)
            text.font = _font;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        text.alpha = 0f;

        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = box;
        rect.anchoredPosition = position;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // ===================================================================
    // ตัวช่วย
    // ===================================================================

    // ใช้เวลาจริง — ไม่โดน slow motion / timeScale ของระบบอื่น
    private static IEnumerator Wait(float seconds)
    {
        if (seconds > 0f)
            yield return new WaitForSecondsRealtime(seconds);
    }

    private static float Evaluate(AnimationCurve curve, float t)
    {
        t = Mathf.Clamp01(t);
        return curve != null && curve.length > 0 ? curve.Evaluate(t) : t;
    }

    private static float NormalizeAngle(float angle) => Mathf.Repeat(angle + 180f, 360f) - 180f;

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        if (graphic == null)
            return;
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    private static IEnumerator FadeImage(Graphic graphic, float from, float to, float duration)
    {
        if (graphic == null)
            yield break;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            SetAlpha(graphic, Mathf.Lerp(from, to, Mathf.Clamp01(t / duration)));
            yield return null;
        }
        SetAlpha(graphic, to);
    }

    private static IEnumerator FadeText(TMP_Text text, float from, float to, float duration)
    {
        if (text == null)
            yield break;
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            text.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
            yield return null;
        }
        text.alpha = to;
    }

    private static IEnumerator FadeSource(AudioSource source, float from, float to, float duration, bool stopAtEnd)
    {
        if (source == null)
            yield break;
        float t = 0f;
        while (t < duration && source != null)
        {
            t += Time.unscaledDeltaTime;
            source.volume = Mathf.Lerp(from, to, Mathf.Clamp01(t / duration));
            yield return null;
        }
        if (source == null)
            yield break;
        source.volume = to;
        if (stopAtEnd && to <= 0f)
            source.Stop();
    }

    private void Log(string message)
    {
        if (_log)
            Debug.Log($"[Ending] {message}", this);
    }

    // รุ่น 1: เพลงเบาลงเท่าตารางเสียงของทีม (Lib_BGM) + จอดำก่อนบอสพูดสั้นลง
    // เปลี่ยนเฉพาะช่องที่ยังเป็นค่าเดิม — ช่องที่จูนเองไว้แล้วไม่โดนทับ
    private void ApplyTuningUpdate()
    {
        if (_tuningVersion >= CurrentTuningVersion)
            return;
        _tuningVersion = CurrentTuningVersion;

        _phase1Volume = ReplaceOld(_phase1Volume, 0.7f, 0.45f);
        _phase2Volume = ReplaceOld(_phase2Volume, 0.7f, 0.3f);
        _phase1StartVolume = ReplaceOld(_phase1StartVolume, 0.12f, 0.08f);
        _knockedOutHold = ReplaceOld(_knockedOutHold, 2.5f, 1.2f);
        _bossStepInterval = ReplaceOld(_bossStepInterval, 0.6f, 0.5f);
        _silenceBeforeDialogue = ReplaceOld(_silenceBeforeDialogue, 1.2f, 0.5f);
        if (_bossStepCount == 5)
            _bossStepCount = 3;
    }

    private static float ReplaceOld(float value, float oldValue, float newValue) =>
        Mathf.Approximately(value, oldValue) ? newValue : value;

#if UNITY_EDITOR
    // ใส่ component ครั้งแรก = เติมไฟล์ที่มีในโปรเจกต์ให้เลย (เสียง / ฟอนต์ / mixer / subtitle)
    private void Reset()
    {
        AutoFillEndingAssets();
    }

    // ช่องเพลง 2 ช่อง + Subtitle 2 ช่อง ว่างหมด (ยังไม่เคยเติม) / ค่าจูนยังเป็นรุ่นเก่า
    // = แก้ให้เองตอนเปิดฉาก / คอมไพล์เสร็จ แล้วกด Ctrl+S
    private void OnValidate()
    {
        if (Application.isPlaying)
            return;
        if (!NeedsAutoFill() && _tuningVersion >= CurrentTuningVersion)
            return;
        UnityEditor.EditorApplication.delayCall -= AutoFillIfNeeded;
        UnityEditor.EditorApplication.delayCall += AutoFillIfNeeded;
    }

    private void AutoFillIfNeeded()
    {
        if (this == null || Application.isPlaying)
            return;
        if (UnityEditor.EditorUtility.IsPersistent(this))
            return;

        bool changed = false;
        if (NeedsAutoFill())
        {
            AutoFillEndingAssets();
            changed = true;
        }
        if (_tuningVersion < CurrentTuningVersion)
        {
            UnityEditor.Undo.RecordObject(this, "Ending Tuning Update");
            ApplyTuningUpdate();
            Debug.Log("[Ending] ปรับค่าใหม่ให้แล้ว (เพลงเบาลง / จอดำก่อนบอสพูดสั้นลง) — กด Ctrl+S เพื่อเซฟฉาก", this);
            changed = true;
        }

        if (changed && gameObject.scene.IsValid())
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }

    private bool NeedsAutoFill() =>
        _musicPhase1 == null && _musicPhase2 == null && _introSubtitle == null && _bossSubtitle == null;

    [ContextMenu("Auto-Fill Ending Assets")]
    private void AutoFillEndingAssets()
    {
        UnityEditor.Undo.RecordObject(this, "Auto-Fill Ending Assets");

        if (_mixer == null)
            _mixer = Load<AudioMixer>("Assets/Sound/Audio Mixer/Master/Master.mixer");
        if (_mixer != null && _outputGroup == null)
        {
            foreach (AudioMixerGroup group in _mixer.FindMatchingGroups("Voice"))
                if (group.name == "Voice")
                    _outputGroup = group;
        }
        if (_font == null)
            _font = Load<TMP_FontAsset>("Assets/Fonts/RSU Text_Regular SDF.asset");

        if (_heartbeatClips == null || _heartbeatClips.Length == 0)
        {
            _heartbeatClips = new[]
            {
                Load<AudioClip>("Assets/Sound/Pret/Pret_Heartbeat_01.wav"),
                Load<AudioClip>("Assets/Sound/Pret/Pret_Heartbeat_02.wav"),
            };
        }
        if (_behindSoundClip == null)
            _behindSoundClip = Load<AudioClip>("Assets/Sound/Movement/ไม้ลั่น2.wav");
        if (_headHitClip == null)
            _headHitClip = Load<AudioClip>("Assets/Sound/Ending/Ending_HeadHit.mp3");
        if (_tinnitusClip == null)
            _tinnitusClip = Load<AudioClip>("Assets/Sound/Ending/Ending_Tinnitus.mp3");
        if (_bodyFallClip == null)
            _bodyFallClip = Load<AudioClip>("Assets/Sound/Ending/Ending_BodyFall.mp3");
        if (_bossFootsteps == null || _bossFootsteps.Length == 0)
        {
            _bossFootsteps = new[]
            {
                Load<AudioClip>("Assets/Sound/Movement/เดินดิน.wav"),
                Load<AudioClip>("Assets/Sound/Movement/เดินดิน2.wav"),
                Load<AudioClip>("Assets/Sound/Movement/เดินดิน3.wav"),
            };
        }
        if (_dragAwayClip == null)
            _dragAwayClip = Load<AudioClip>("Assets/Sound/P-Nak/Drag_Loop/SFX_Nak_Drag_Loop_01.wav");

        // เพลงผีตานี เฟส 1 (เริ่มตั้งแต่เข้า trigger ฉากจบ) → เฟส 2 (สลับตอนขึ้นเครดิต)
        _musicPhase1 = Load<AudioClip>("Assets/Sound/BGM/BGM_Tani_Phase1.wav");
        _musicPhase2 = Load<AudioClip>("Assets/Sound/BGM/BGM_Tani_Phase2.wav");
        _musicStart = MusicStart.EndingTrigger;
        _musicPhase2Start = MusicPhase2Start.Credits;

        // วิดีโอเครดิต + มุกท้ายเครดิต
        VideoClip credits = Load<VideoClip>("Assets/Video/Yantra_Credits.mp4");
        if (credits != null)
            _creditsVideo = credits;
        VideoClip joke = Load<VideoClip>("Assets/Video/Yantra_PostCredits_Doomsday.mp4");
        if (joke != null)
            _jokeVideo = joke;

        // บทพูดผ่าน SubtitleSystem ของเกม (ซับภาษาอังกฤษ)
        _introSubtitle = Load<SubtitleDataSO>("Assets/Scripts/Subtitle/Data/03_Ending/Sub_Ending_01_RinIntro.asset");
        _bossSubtitle = Load<SubtitleDataSO>("Assets/Scripts/Subtitle/Data/03_Ending/Sub_Ending_02_Boss.asset");

        _introFallbackLines = new List<Line>
        {
            new Line { Text = "Haah... I'm so tired I could drop dead...",
                       Voice = Load<AudioClip>("Assets/Sound/Player/Rin Vioce/ending_intro_01.mp3"),
                       Duration = 4.8f, GapAfter = 0.15f },
            new Line { Text = "This is the last one, huh...",
                       Voice = Load<AudioClip>("Assets/Sound/Player/Rin Vioce/ending_intro_02.mp3"),
                       Duration = 2.4f, GapAfter = 0.15f },
            new Line { Text = "Screw it, let's end this already! This whole damn mess!",
                       Voice = Load<AudioClip>("Assets/Sound/Player/Rin Vioce/ending_intro_03.mp3"),
                       Duration = 3.4f, GapAfter = 0.15f },
        };

        _lines = new List<Line>
        {
            new Line { Text = "At last... we finally meet...",
                       Voice = Load<AudioClip>("Assets/Sound/Ending/Ending_Boss_Line1.mp3"),
                       Duration = 4.6f, GapAfter = 0.2f },
            new Line { Text = "...Rin.",
                       Voice = Load<AudioClip>("Assets/Sound/Ending/Ending_Boss_Line2.mp3"),
                       Duration = 2.0f, GapAfter = 0.6f },
            new Line { Text = "...Take her.",
                       Voice = Load<AudioClip>("Assets/Sound/Ending/Ending_Boss_Line3.mp3"),
                       Duration = 2.2f, GapAfter = 0.2f },
        };

        UnityEditor.EditorUtility.SetDirty(this);
        Debug.Log("[Ending] เติมเพลงผีตานี เฟส 1/2 และ SubtitleDataSO (ซับอังกฤษ) เรียบร้อยแล้ว — กด Ctrl+S เพื่อเซฟฉาก", this);
    }

    private static T Load<T>(string path) where T : UnityEngine.Object =>
        UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#endif
}
