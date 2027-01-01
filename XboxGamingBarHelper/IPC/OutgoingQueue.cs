using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace XboxGamingBarHelper.IPC
{
    /// <summary>
    /// Sends one client's messages in order on a thread of its own. Windows suspends the widget
    /// seconds after it leaves the screen; it then stops reading, and a direct write blocked
    /// whoever sent: the main loop, the controller monitor and every request, until the widget
    /// came back.
    ///
    /// For a client that is behind, only the newest value of each property is kept, and button
    /// actions expire, so it wakes up to the current state and not to a replay.
    /// </summary>
    internal sealed class OutgoingQueue
    {
        internal const int BehindMs = 2000;

        private static readonly Regex Push = new Regex(
            @"^\{""RequestId"":0,""Command"":(\d+),""Function"":(\d+)(?:,""(\w+)"")?", RegexOptions.Compiled);

        private sealed class Item
        {
            internal string Text;
            internal string Key; // null = always delivered (a reply)
            internal bool Expires;
            internal long Queued;
        }

        private readonly List<Item> items = new List<Item>();
        private readonly Action<string> write;
        private readonly Action<Exception> failed;
        private readonly int maxChars;
        private readonly string actionFunction;
        private readonly Func<long> now;
        private int chars;
        private bool writing;
        private bool closed;

        /// <param name="write">Writes one message; may block.</param>
        /// <param name="failed">Called once, when a write fails or the client is too far behind.</param>
        /// <param name="actionFunction">Id of the function that makes the widget do something.</param>
        internal OutgoingQueue(Action<string> write, Action<Exception> failed, int maxChars,
            int actionFunction = -1, Func<long> now = null)
        {
            this.write = write;
            this.failed = failed;
            this.maxChars = maxChars;
            this.actionFunction = actionFunction.ToString();
            var clock = Stopwatch.StartNew();
            this.now = now ?? (() => clock.ElapsedMilliseconds);
            new Thread(Run) { IsBackground = true, Name = "PipeClientWriter" }.Start();
        }

        /// <summary>Never blocks. False when the queue is closed.</summary>
        internal bool Add(string message)
        {
            var item = new Item { Text = message };
            Match push = Push.Match(message);
            if (push.Success)
            {
                string function = push.Groups[2].Value;
                item.Expires = function == actionFunction;
                // Messages without a function are told apart by the name of their first field.
                item.Key = push.Groups[1].Value + ":" + function + (function == "0" ? ":" + push.Groups[3].Value : "");
            }

            lock (items)
            {
                if (closed) return false;
                item.Queued = now();
                if (item.Key != null && !item.Expires)
                {
                    items.RemoveAll(old =>
                    {
                        bool replaced = old.Key == item.Key && item.Queued - old.Queued >= BehindMs;
                        if (replaced) chars -= old.Text.Length;
                        return replaced;
                    });
                }
                if (chars + message.Length <= maxChars)
                {
                    items.Add(item);
                    chars += message.Length;
                    Monitor.PulseAll(items);
                    return true;
                }
            }
            Fail(new IOException("the client has not read its messages for too long"));
            return false;
        }

        /// <summary>Waits until everything is written, for messages just before an exit.</summary>
        internal bool WaitUntilSent(int timeoutMs)
        {
            var clock = Stopwatch.StartNew();
            lock (items)
            {
                while (!closed && (items.Count > 0 || writing))
                {
                    int left = timeoutMs - (int)clock.ElapsedMilliseconds;
                    if (left <= 0) return false;
                    Monitor.Wait(items, left);
                }
                return !closed;
            }
        }

        internal void Close()
        {
            lock (items)
            {
                closed = true;
                items.Clear();
                Monitor.PulseAll(items);
            }
        }

        private void Run()
        {
            while (true)
            {
                Item item;
                lock (items)
                {
                    writing = false;
                    Monitor.PulseAll(items);
                    while (items.Count == 0 && !closed) Monitor.Wait(items);
                    if (closed) return;
                    item = items[0];
                    items.RemoveAt(0);
                    chars -= item.Text.Length;
                    if (item.Expires && now() - item.Queued >= BehindMs) continue;
                    writing = true;
                }
                try { write(item.Text); }
                catch (Exception ex)
                {
                    Fail(ex);
                    return;
                }
            }
        }

        private void Fail(Exception ex)
        {
            lock (items)
            {
                if (closed) return;
                closed = true;
                items.Clear();
                Monitor.PulseAll(items);
            }
            failed(ex);
        }
    }
}
