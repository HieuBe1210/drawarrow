using UnityEngine;

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR && !ARROW_VIDEO_BUILD
using System;
using System.Collections.Generic;
using System.Globalization;
using Firebase.Analytics;
using Firebase.Extensions;
#endif

namespace DrawArrow
{
    [DisallowMultipleComponent]
    sealed class AppAnalytics : MonoBehaviour
    {
        public static void Attach(GameObject host)
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR && !ARROW_VIDEO_BUILD
            if (host.GetComponent<AppAnalytics>() == null) host.AddComponent<AppAnalytics>();
#endif
        }

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR && !ARROW_VIDEO_BUILD
        sealed class Interval
        {
            public int generation;
            public long sessionId;
            public bool resolvingId, ended, sent;
            public double duration, retryAt;
        }

        readonly AnalyticsSession session = new AnalyticsSession();
        readonly Queue<long> loginTimes = new Queue<long>();
        readonly List<Interval> intervals = new List<Interval>();
        Interval current;
        bool paused, quitting;
        Vector3 lastMousePosition;
        static double Now => Time.realtimeSinceStartupAsDouble;

        void Awake()
        {
            session.Ended += EndInterval;
            lastMousePosition = Input.mousePosition;
            OpenApp();
        }

        void OpenApp()
        {
            loginTimes.Enqueue(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            session.Begin(Now);
            EnsureInterval();
            Flush();
        }

        void Update()
        {
            if (paused || quitting) return;
            var mousePosition = Input.mousePosition;
            bool interacted = Input.touchCount > 0 || Input.anyKey ||
                Input.mouseScrollDelta.sqrMagnitude > 0 || mousePosition != lastMousePosition;
            lastMousePosition = mousePosition;
            session.Tick(Now, interacted);
            EnsureInterval();
            Flush();
        }

        void EnsureInterval()
        {
            if (!session.Active || current != null && current.generation == session.Generation) return;
            current = new Interval { generation = session.Generation };
            intervals.Add(current);
        }

        void EndInterval(int generation, double duration)
        {
            if (current == null || current.generation != generation) return;
            current.ended = true;
            current.duration = duration;
            // Query at the boundary while this is still the current native session,
            // never later after a different foreground interval has started.
            if (!quitting && FirebaseConnection.Available && current.sessionId == 0 && !current.resolvingId)
                ResolveSessionId(current);
            SendEnd(current, quitting);
        }

        void Flush()
        {
            if (!FirebaseConnection.Available) return;
            while (loginTimes.Count > 0)
            {
                long timestamp = loginTimes.Peek();
                try
                {
                    FirebaseAnalytics.SetUserProperty("last_login_time", timestamp.ToString(CultureInfo.InvariantCulture));
                    FirebaseAnalytics.LogEvent("last_login_time", "timestamp", timestamp);
                    loginTimes.Dequeue();
                }
                catch (Exception error)
                {
                    Debug.LogWarning("Could not record last login: " + error.Message);
                    break;
                }
            }

            if (current != null && !current.ended && current.sessionId == 0 &&
                !current.resolvingId && Now >= current.retryAt)
                ResolveSessionId(current);

            foreach (var interval in intervals) SendEnd(interval, quitting);
            intervals.RemoveAll(interval => interval.sent);
        }

        void ResolveSessionId(Interval interval)
        {
            interval.resolvingId = true;
            try
            {
                FirebaseAnalytics.GetSessionIdAsync().ContinueWithOnMainThread(task =>
                {
                    interval.resolvingId = false;
                    interval.retryAt = Now + 5;
                    if (task.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && task.Result > 0)
                        interval.sessionId = task.Result;
                    else if (task.IsFaulted)
                        Debug.LogWarning("Could not read Firebase session ID: " + task.Exception.GetBaseException().Message);
                    SendEnd(interval);
                });
            }
            catch (Exception error)
            {
                interval.resolvingId = false;
                interval.retryAt = Now + 5;
                Debug.LogWarning("Could not read Firebase session ID: " + error.Message);
            }
        }

        static void SendEnd(Interval interval, bool flushBeforeQuit = false)
        {
            if (!interval.ended || interval.sent || interval.resolvingId && !flushBeforeQuit || !FirebaseConnection.Available) return;
            try
            {
                // Never invent an ID or associate an old interval with a newly opened GA session.
                if (interval.sessionId > 0)
                    FirebaseAnalytics.LogEvent("session_end",
                        new Parameter("duration", interval.duration),
                        new Parameter("session_id", interval.sessionId));
                else
                {
                    FirebaseAnalytics.LogEvent("session_end", "duration", interval.duration);
                    Debug.LogWarning("Recorded session_end without session_id because Firebase has not supplied one.");
                }
                interval.sent = true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("Could not record session end: " + error.Message);
            }
        }

        void OnApplicationPause(bool isPaused)
        {
            if (quitting || paused == isPaused) return;
            paused = isPaused;
            if (paused)
            {
                session.End(Now);
                Flush();
            }
            else
            {
                lastMousePosition = Input.mousePosition;
                OpenApp();
            }
        }

        void OnApplicationQuit()
        {
            quitting = true;
            session.End(Now);
            Flush();
        }
#endif
    }
}
