using System;
using System.Collections.Generic;
using UnityEngine;

namespace SDFcl.GamePlay.QuestSystem
{
    public enum QuestHUDTheme
    {
        MainGold,
        SideSky,
        CombatRed,
        SuccessEmerald
    }

    public enum QuestHUDIconType
    {
        YantraSeal,
        ClueEye,
        CombatDanger,
        CheckDone
    }

    public enum QuestHUDFadeMode
    {
        AutoFade,      // จางหายไปเลย (0%) หลังครบเวลา — จอโล่งสุดเหมาะกับ Horror
        GhostDim,      // หรี่จางค้างมุมจอ (เช่น 28%) — เหลือบดูได้ตลอดแต่ไม่กวนตา
        AlwaysVisible  // ค้างชัด 100% ตลอด
    }

    public enum QuestWaypointMode
    {
        PulseOnDemand, // โผล่ 5 วิตอนรับเควสใหม่ และตอนกดปุ่มเพ่งสัมผัส [V] แล้วจางหายเอง (แนะนำ)
        DimAlways,     // ลอยจางๆ ตลอดเวลา และสว่างขึ้นตอนกด [V]
        Off            // ปิดจุดมาร์คทั้งหมด
    }

    [Serializable]
    public struct QuestWaypointTarget
    {
        public Transform TrackTransform;
        public Vector3 FallbackWorldPosition;
        public Vector3 WorldOffset;
        public string Label;
        public QuestHUDTheme Theme;
        public bool IsSecondary;

        public bool HasTarget => TrackTransform != null || FallbackWorldPosition != Vector3.zero;

        public Vector3 WorldPosition =>
            (TrackTransform != null ? TrackTransform.position : FallbackWorldPosition) + WorldOffset;

        public static QuestWaypointTarget FromTransform(
            Transform target,
            string label,
            QuestHUDTheme theme = QuestHUDTheme.MainGold,
            bool isSecondary = false,
            float heightOffset = 1.6f)
        {
            return new QuestWaypointTarget
            {
                TrackTransform = target,
                FallbackWorldPosition = target != null ? target.position : Vector3.zero,
                WorldOffset = Vector3.up * heightOffset,
                Label = label,
                Theme = theme,
                IsSecondary = isSecondary
            };
        }

        public static QuestWaypointTarget FromPosition(
            Vector3 worldPos,
            string label,
            QuestHUDTheme theme = QuestHUDTheme.MainGold,
            bool isSecondary = false,
            float heightOffset = 1.2f)
        {
            return new QuestWaypointTarget
            {
                TrackTransform = null,
                FallbackWorldPosition = worldPos,
                WorldOffset = Vector3.up * heightOffset,
                Label = label,
                Theme = theme,
                IsSecondary = isSecondary
            };
        }
    }

    [Serializable]
    public struct QuestPeekLine
    {
        public string Label;
        public string Counter;
        public bool Completed;
        public QuestHUDTheme Theme;

        public QuestPeekLine(string label, string counter = "", bool completed = false, QuestHUDTheme theme = QuestHUDTheme.SideSky)
        {
            Label = label;
            Counter = counter;
            Completed = completed;
            Theme = theme;
        }
    }

    public sealed class QuestHUDState
    {
        /// <summary>Key ประจำขั้นเควส — เมื่อเปลี่ยน Id ใหม่ HUD จะเล่นอนิเมชันขึ้นใหญ่แล้วหดเข้าข้างจอ</summary>
        public string Id;
        public QuestHUDTheme Theme = QuestHUDTheme.MainGold;
        public QuestHUDIconType Icon = QuestHUDIconType.YantraSeal;

        public string HeroTag = "ภารกิจใหม่";
        public string DockTag = "ภารกิจหลัก";
        public string HeroTitle = "";
        public string HeroSubtitle = "";
        public string DockTitle = "";
        public string SubRowText = "";

        public int CurrentCount;
        public int TargetCount;

        /// <summary>true = ไม่ Auto-Fade หายระหว่างติดห้องบาเรียหรือสู้บอส</summary>
        public bool KeepVisible;

        /// <summary>false สำหรับจังหวะโหลดเซฟ เพื่อไม่ให้เล่นป้ายใหญ่ทับตอนเพิ่งเข้าฉาก</summary>
        public bool AllowHeroIntro = true;

        /// <summary>true = ใช้จังหวะ Hero Intro สั้นกระชับ (เช่น ตอนติดห้องบาเรีย)</summary>
        public bool FastHeroIntro;

        public QuestWaypointTarget PrimaryWaypoint;
        public QuestWaypointTarget SecondaryWaypoint;

        public List<QuestPeekLine> PeekLines;
    }

    /// <summary>
    /// ตัวกลางส่งข้อมูลเควสจากทุกระบบ (QuestManager, QuestStateLite, EnemyGroupTracker) ไปยัง QuestHUDController
    /// </summary>
    public static class QuestHUDService
    {
        public static QuestHUDState CurrentState { get; private set; }

        public static event Action<QuestHUDState, bool> StateUpdated;
        public static event Action<string> FeedbackPushed;
        public static event Action SensePulseRequested;
        public static event Action Cleared;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            CurrentState = null;
            StateUpdated = null;
            FeedbackPushed = null;
            SensePulseRequested = null;
            Cleared = null;
        }

        public static void PushState(QuestHUDState state, bool triggerHeroIntro)
        {
            CurrentState = state;
            StateUpdated?.Invoke(state, triggerHeroIntro);
        }

        public static void PushFeedback(string message)
        {
            if (string.IsNullOrEmpty(message)) return;
            FeedbackPushed?.Invoke(message);
        }

        public static void RequestSensePulse()
        {
            SensePulseRequested?.Invoke();
        }

        public static void Clear()
        {
            CurrentState = null;
            Cleared?.Invoke();
        }
    }
}
