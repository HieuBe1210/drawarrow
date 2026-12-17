using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DrawArrow.Editor
{
    public static class AnalyticsValidation
    {
        sealed class EndedInterval
        {
            public int generation;
            public double duration;
        }

        sealed class Fixture
        {
            public readonly AnalyticsSession session = new AnalyticsSession();
            public readonly List<EndedInterval> ended = new List<EndedInterval>();

            public Fixture()
            {
                session.Ended += (generation, duration) => ended.Add(new EndedInterval
                {
                    generation = generation,
                    duration = duration
                });
            }
        }

        static void Check(bool value, string reason, ref int checks)
        {
            if (!value) throw new Exception("Analytics: " + reason);
            checks++;
        }

        static bool Seconds(double actual, double expected) => Math.Abs(actual - expected) < .000001;

        [UnityEditor.MenuItem("Draw Arrow/Validate Analytics")]
        public static void Run()
        {
            int checks = 0;
            var unopened = new Fixture();
            unopened.session.Tick(10, false);
            unopened.session.End(20);
            Check(!unopened.session.Active && unopened.session.Generation == 0 && unopened.ended.Count == 0,
                "An unopened app does not produce a session end.", ref checks);

            var repeatedOpen = new Fixture();
            repeatedOpen.session.Begin(100);
            repeatedOpen.session.Begin(111);
            repeatedOpen.session.End(120);
            Check(repeatedOpen.ended.Count == 1 && repeatedOpen.ended[0].generation == 1 &&
                Seconds(repeatedOpen.ended[0].duration, 20),
                "Repeated begin callbacks preserve the original start and generation.", ref checks);

            var idle = new Fixture();
            idle.session.Begin(0);
            idle.session.Tick(29.999, false);
            Check(idle.session.Active && idle.ended.Count == 0, "Activity remains open before 30 idle seconds.", ref checks);
            idle.session.Tick(30, false);
            Check(idle.session.Active && idle.ended.Count == 0, "Exactly 30 seconds does not satisfy more than 30 seconds.", ref checks);
            idle.session.Tick(30.001, false);
            Check(!idle.session.Active && idle.ended.Count == 1 && Seconds(idle.ended[0].duration, 30),
                "Inactivity ends the interval at the 30-second boundary.", ref checks);
            idle.session.Tick(300, false);
            idle.session.End(301);
            idle.session.End(302);
            Check(idle.ended.Count == 1, "Idle followed by background and quit cannot emit duplicate ends.", ref checks);
            idle.session.Tick(400, true);
            Check(idle.session.Active && idle.session.Generation == 2,
                "New input after idle starts a new interval.", ref checks);
            idle.session.End(405);
            Check(idle.ended.Count == 2 && idle.ended[1].generation == 2 && Seconds(idle.ended[1].duration, 5),
                "Idle time is excluded from the next interval duration.", ref checks);

            var active = new Fixture();
            active.session.Begin(0);
            active.session.Tick(29, true);
            active.session.Tick(59, false);
            Check(active.session.Active && active.ended.Count == 0,
                "Interaction extends the idle deadline without resetting total duration.", ref checks);
            active.session.Tick(59.1, false);
            Check(active.ended.Count == 1 && Seconds(active.ended[0].duration, 59),
                "The end includes elapsed activity and the final idle allowance.", ref checks);

            var stalled = new Fixture();
            stalled.session.Begin(10);
            stalled.session.Tick(55, true);
            Check(stalled.ended.Count == 1 && stalled.ended[0].generation == 1 && Seconds(stalled.ended[0].duration, 30),
                "Input after a stalled frame first closes the expired interval.", ref checks);
            Check(stalled.session.Active && stalled.session.Generation == 2,
                "The same delayed input starts a distinct interval.", ref checks);
            stalled.session.End(60);
            Check(stalled.ended.Count == 2 && stalled.ended[1].generation == 2 && Seconds(stalled.ended[1].duration, 5),
                "Delayed input is timed from its new interval rather than the old start.", ref checks);

            var background = new Fixture();
            background.session.Begin(0);
            background.session.Tick(10, true);
            background.session.End(15);
            background.session.End(900);
            Check(background.ended.Count == 1 && Seconds(background.ended[0].duration, 15),
                "Background followed by quit emits one end at background time.", ref checks);
            background.session.Begin(1000);
            background.session.Tick(1005, true);
            background.session.End(1006);
            Check(background.ended.Count == 2 && background.ended[1].generation == 2 && Seconds(background.ended[1].duration, 6),
                "Resume excludes all time spent in the background.", ref checks);

            var delayedPause = new Fixture();
            delayedPause.session.Begin(5);
            delayedPause.session.Tick(12, true);
            delayedPause.session.End(1000);
            Check(delayedPause.ended.Count == 1 && Seconds(delayedPause.ended[0].duration, 37),
                "A delayed pause callback cannot inflate duration beyond the idle deadline.", ref checks);

            var backwards = new Fixture();
            backwards.session.Begin(100);
            backwards.session.End(99);
            Check(backwards.ended.Count == 1 && Seconds(backwards.ended[0].duration, 0),
                "An earlier end timestamp cannot produce a negative duration.", ref checks);

            var reentrant = new Fixture();
            bool inactiveAtCallback = false;
            reentrant.session.Ended += (generation, duration) =>
            {
                inactiveAtCallback = !reentrant.session.Active;
                reentrant.session.End(11);
            };
            reentrant.session.Begin(0);
            reentrant.session.End(10);
            Check(inactiveAtCallback && reentrant.ended.Count == 1,
                "End callbacks see a closed interval and cannot recursively emit it again.", ref checks);

            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/analytics.json", "{\"passed\":true,\"checks\":" + checks + "}");
            Debug.Log("ANALYTICS_VALIDATION_PASSED checks=" + checks);
        }
    }
}
