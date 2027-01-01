using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using XboxGamingBarHelper.IPC;
using Xunit;

namespace GoTweaks.Tests
{
    public class OutgoingQueueTests
    {
        [Fact]
        public void KeepsTheOrder()
        {
            var sent = new List<string>();
            var done = new ManualResetEventSlim();
            var queue = new OutgoingQueue(m => { sent.Add(m); if (m == "99") done.Set(); }, ex => { }, 10000);
            for (int i = 0; i < 100; i++) Assert.True(queue.Add(i.ToString()));
            Assert.True(done.Wait(5000));
            Assert.Equal(Enumerable.Range(0, 100).Select(i => i.ToString()), sent);
        }

        [Fact]
        public void AClientThatDoesNotReadNeverBlocksTheSender()
        {
            var reading = new ManualResetEventSlim(); // never set: the widget is suspended
            var failures = new List<Exception>();
            var queue = new OutgoingQueue(m => reading.Wait(), failures.Add, 50);
            var clock = Stopwatch.StartNew();
            int accepted = 0;
            while (queue.Add("0123456789") && accepted < 1000) accepted++;
            Assert.InRange(accepted, 5, 6); // the limit, plus one message being written
            Assert.True(clock.ElapsedMilliseconds < 2000);
            Assert.Single(failures);
            Assert.False(queue.Add("x"));
            Assert.Single(failures); // reported once
        }

        private static string Set(int function, string value) =>
            $"{{\"RequestId\":0,\"Command\":1,\"Function\":{function},\"Content\":\"{value}\"}}";

        /// <summary>The first message blocks like a suspended widget, then the rest is delivered.</summary>
        private static List<string> DeliveredAfterSleep(Action<OutgoingQueue, Action<long>> whileAsleep)
        {
            var awake = new ManualResetEventSlim();
            var started = new ManualResetEventSlim();
            var sent = new List<string>();
            long time = 0;
            var queue = new OutgoingQueue(m => { started.Set(); awake.Wait(); lock (sent) sent.Add(m); },
                ex => { }, 100000, 77, () => Interlocked.Read(ref time));
            queue.Add("first");
            Assert.True(started.Wait(5000));
            whileAsleep(queue, ms => Interlocked.Add(ref time, ms));
            Assert.False(queue.WaitUntilSent(50));
            awake.Set();
            Assert.True(queue.WaitUntilSent(5000));
            return sent.Skip(1).ToList();
        }

        [Fact]
        public void ASleepingClientWakesUpToTheNewestValues()
        {
            var sent = DeliveredAfterSleep((queue, wait) =>
            {
                for (int i = 0; i < 1000; i++) { queue.Add(Set(3, "tdp" + i)); wait(3000); }
                queue.Add(Set(4, "game"));
            });
            Assert.Equal(new[] { Set(3, "tdp999"), Set(4, "game") }, sent);
        }

        [Fact]
        public void QuickChangesAndRepliesAreAllDelivered()
        {
            string reply = "{\"RequestId\":5,\"Command\":3,\"Function\":3,\"Content\":\"a\"}";
            var sent = DeliveredAfterSleep((queue, wait) =>
            {
                queue.Add(Set(5, "True"));
                queue.Add(Set(5, "False"));
                queue.Add(reply); wait(3000);
                queue.Add(reply);
            });
            Assert.Equal(new[] { Set(5, "True"), Set(5, "False"), reply, reply }, sent);
        }

        [Fact]
        public void AnOldButtonActionIsNotReplayed()
        {
            var sent = DeliveredAfterSleep((queue, wait) =>
            {
                queue.Add(Set(77, "old")); wait(60000);
                queue.Add(Set(77, "new"));
            });
            Assert.Equal(new[] { Set(77, "new") }, sent);
        }

        [Fact]
        public void MessagesWithoutAFunctionAreToldApartByName()
        {
            string Event(string name, int n) => $"{{\"RequestId\":0,\"Command\":0,\"Function\":0,\"{name}\":{n}}}";
            var sent = DeliveredAfterSleep((queue, wait) =>
            {
                queue.Add(Event("Metrics", 1)); queue.Add(Event("Update", 1)); wait(3000);
                queue.Add(Event("Metrics", 2));
            });
            Assert.Equal(new[] { Event("Update", 1), Event("Metrics", 2) }, sent);
        }

        [Fact]
        public void AFailedWriteIsReportedOnce()
        {
            var failed = new CountdownEvent(1);
            var queue = new OutgoingQueue(m => throw new IOException("gone"), ex => failed.Signal(), 1000);
            queue.Add("a");
            Assert.True(failed.Wait(5000));
            Assert.False(queue.Add("b"));
        }

        [Fact]
        public void CloseIsNotAFailure()
        {
            int failures = 0;
            var queue = new OutgoingQueue(m => { }, ex => failures++, 1000);
            queue.Close();
            Assert.False(queue.Add("a"));
            Assert.Equal(0, failures);
        }
    }
}
