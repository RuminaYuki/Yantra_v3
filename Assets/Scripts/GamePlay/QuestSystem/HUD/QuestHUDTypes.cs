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
        AutoFade,
        GhostDim,
        AlwaysVisible
    }

    public enum QuestWaypointMode
    {
        PulseOnDemand,
        DimAlways,
        Off
    }

    // How the HUD moves from what it shows now to the new state
    public enum QuestHUDTransition
    {
        Refresh,        // same objective, numbers changed
        Resume,         // quietly slide the objective in (load, back from a side context)
        NextObjective,  // same quest, next objective line
        NewQuest,       // full center banner, then dock
        AreaEnter,      // short center banner for a zone
        Interrupt       // combat lock, cuts in fast
    }

    public struct QuestHUDTransitionInfo
    {
        public QuestHUDTransition Transition;
        public bool CompletePrevious;
        public string CompleteLabel;
        public string BannerTag;
        public string BannerTitle;
        public string BannerSubtitle;

        public bool HasBanner => !string.IsNullOrEmpty(BannerTitle);

        public static QuestHUDTransitionInfo Of(QuestHUDTransition transition)
        {
            return new QuestHUDTransitionInfo { Transition = transition };
        }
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
        public string Id;
        public string QuestKey;
        public QuestHUDTheme Theme = QuestHUDTheme.MainGold;
        public QuestHUDIconType Icon = QuestHUDIconType.YantraSeal;

        public string HeroTag = "NEW QUEST";
        public string HeroTitle;
        public string HeroSubtitle;

        public string DockTag = "MAIN QUEST";
        public string DockTitle;

        public int CurrentCount;
        public int TargetCount;

        public bool KeepVisible;
        public bool AllowHeroIntro = true;
        public bool FastHeroIntro;

        public QuestWaypointTarget PrimaryWaypoint;
        public QuestWaypointTarget SecondaryWaypoint;
        public List<QuestWaypointTarget> Waypoints;

        public List<QuestPeekLine> Checklist;

        public bool HasAnyWaypoint
        {
            get
            {
                if (PrimaryWaypoint.HasTarget || SecondaryWaypoint.HasTarget) return true;
                if (Waypoints == null) return false;
                foreach (var w in Waypoints)
                    if (w.HasTarget) return true;
                return false;
            }
        }
    }

    public static class QuestHUDService
    {
        public static QuestHUDState CurrentState { get; private set; }

        public static event Action<QuestHUDState, QuestHUDTransitionInfo> StateUpdated;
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

        public static void PushState(QuestHUDState state, QuestHUDTransitionInfo info)
        {
            CurrentState = state;
            StateUpdated?.Invoke(state, info);
        }

        public static void PushState(QuestHUDState state, bool triggerHeroIntro)
        {
            PushState(state, QuestHUDTransitionInfo.Of(triggerHeroIntro ? QuestHUDTransition.NewQuest : QuestHUDTransition.Refresh));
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
