#if !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Notifications;
using UnityEngine;

namespace DrawArrow
{
    internal sealed class ReminderNotifications : MonoBehaviour
    {
        const string StateKey = "arrow_tidy_reminders_v1";
        const string PermissionAskedKey = "arrow_tidy_reminders_permission_asked";
        const int PlanningDays = 31; // At most 62 pending requests on iOS.
        const int FirstNotificationId = 90000;

        [Serializable]
        sealed class VisitDay
        {
            public long day;
            public int[] hours = new int[24];
        }

        [Serializable]
        sealed class ReminderState
        {
            public List<VisitDay> visits = new List<VisitDay>();
            public List<long> pending = new List<long>();
            public int nextMessage;
        }

        [Serializable]
        sealed class Message
        {
            public string title;
            public string body;
        }

        [Serializable]
        sealed class Catalog
        {
            public Message[] messages;
        }

        ReminderState state;
        Message[] messages;
        DateTime lastPlanDay;
        bool ready;
        bool paused;

#if !ARROW_VIDEO_BUILD
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var host = new GameObject("Tidy Arrow Reminders");
            DontDestroyOnLoad(host);
            host.AddComponent<ReminderNotifications>();
        }
#endif

        IEnumerator Start()
        {
            state = JsonUtility.FromJson<ReminderState>(PlayerPrefs.GetString(StateKey)) ?? new ReminderState();
            RecordVisit(DateTime.Now);

            var asset = Resources.Load<TextAsset>("ReminderMessages");
            messages = asset == null ? null : JsonUtility.FromJson<Catalog>(asset.text)?.messages;
            if (messages == null || messages.Length != 90)
            {
                Debug.LogError("Tidy Arrow needs all 90 reminder messages.");
                yield break;
            }

            var args = NotificationCenterArgs.Default;
            args.AndroidChannelId = "arrow_tidy_reminders";
            args.AndroidChannelName = "Tidy Arrow";
            args.AndroidChannelDescription = "Lời nhắc chơi Tidy Arrow";
            NotificationCenter.Initialize(args);

            if (!PlayerPrefs.HasKey(PermissionAskedKey))
            {
                PlayerPrefs.SetInt(PermissionAskedKey, 1);
                PlayerPrefs.Save();
                yield return NotificationCenter.RequestPermission();
            }

            ready = true;
            RefreshPlan(DateTime.Now);
            var poll = new WaitForSecondsRealtime(1);
            while (true)
            {
                yield return poll;
                var now = DateTime.Now;
                if (!paused && now.Date != lastPlanDay)
                    RefreshPlan(now);
            }
        }

        void OnApplicationPause(bool isPaused)
        {
            if (isPaused == paused)
                return;

            paused = isPaused;
            if (paused || state == null)
                return;

            var now = DateTime.Now;
            RecordVisit(now);
            if (ready)
                RefreshPlan(now);
        }

        void RecordVisit(DateTime now)
        {
            long today = now.Date.Ticks;
            state.visits.RemoveAll(visit => visit.day < now.Date.AddDays(-1).Ticks);
            var entry = state.visits.Find(visit => visit.day == today);
            if (entry == null)
            {
                entry = new VisitDay { day = today };
                state.visits.Add(entry);
            }
            entry.hours[now.Hour]++;
            Save();
        }

        void RefreshPlan(DateTime now)
        {
            lastPlanDay = now.Date;
            int elapsed = state.pending.FindIndex(ticks => ticks > now.Ticks);
            if (elapsed < 0)
                elapsed = state.pending.Count;
            state.nextMessage = (state.nextMessage + elapsed) % messages.Length;
            state.pending.RemoveRange(0, elapsed);

            var plan = new List<long>(PlanningDays * 2);
            if (CanPostNotifications())
            {
                for (int offset = 0; offset < PlanningDays; offset++)
                {
                    var day = now.Date.AddDays(offset);
                    var yesterday = state.visits.Find(visit => visit.day == day.AddDays(-1).Ticks);
                    var hours = ReminderHours.Choose(yesterday?.hours);
                    AddFutureTime(day.AddHours(hours.First), now, plan);
                    AddFutureTime(day.AddHours(hours.Second), now, plan);
                }
            }

            // A slot's position also determines its message in the rotation.
            for (int i = 0; i < state.pending.Count; i++)
            {
                if (i >= plan.Count || state.pending[i] != plan[i])
                    NotificationCenter.CancelScheduledNotification(NotificationId(state.pending[i]));
            }

            for (int i = 0; i < plan.Count; i++)
            {
                if (i < state.pending.Count && state.pending[i] == plan[i])
                    continue;

                var message = messages[(state.nextMessage + i) % messages.Length];
                var notification = new Notification
                {
                    Identifier = NotificationId(plan[i]),
                    Title = message.title,
                    Text = message.body,
                    ShowInForeground = true
                };
                NotificationCenter.ScheduleNotification(notification,
                    new NotificationDateTimeSchedule(new DateTime(plan[i], DateTimeKind.Local)));
            }

            state.pending = plan;
            Save();
        }

        static bool CanPostNotifications()
        {
#if UNITY_ANDROID
            return Unity.Notifications.Android.AndroidNotificationCenter.UserPermissionToPost
                == Unity.Notifications.Android.PermissionStatus.Allowed;
#else
            var authorization = Unity.Notifications.iOS.iOSNotificationCenter.GetNotificationSettings().AuthorizationStatus;
            return authorization == Unity.Notifications.iOS.AuthorizationStatus.Authorized
                || authorization == Unity.Notifications.iOS.AuthorizationStatus.Provisional;
#endif
        }

#if DEVELOPMENT_BUILD
        const int TestId = FirstNotificationId - 1;

        internal void ResetTestData()
        {
            if (ready)
            {
                NotificationCenter.CancelScheduledNotification(TestId);
                foreach (long ticks in state.pending)
                    NotificationCenter.CancelScheduledNotification(NotificationId(ticks));
            }
            state = new ReminderState();
            var now = DateTime.Now;
            RecordVisit(now);
            if (ready) RefreshPlan(now);
        }

        internal string ScheduleTest()
        {
            if (!ready)
                return "Hãy cấp quyền thông báo rồi thử lại.";
            if (!CanPostNotifications())
                return "Hãy bật thông báo Tidy Arrow trong Cài đặt của máy.";

            NotificationCenter.CancelScheduledNotification(TestId);
            NotificationCenter.ScheduleNotification(new Notification
            {
                Identifier = TestId,
                Title = "🏹 Tidy Arrow",
                Text = "Đây là thông báo thử từ Test tools.",
                ShowInForeground = true
            }, new NotificationIntervalSchedule(TimeSpan.FromSeconds(3)));
            return "Đã đặt lịch gửi thông báo thử sau 3 giây.";
        }
#endif

        static void AddFutureTime(DateTime time, DateTime now, List<long> plan)
        {
            if (time > now)
                plan.Add(time.Ticks);
        }

        static int NotificationId(long ticks) => FirstNotificationId + (int)(ticks / TimeSpan.TicksPerHour);

        void Save()
        {
            PlayerPrefs.SetString(StateKey, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
        }
    }
}
#endif
