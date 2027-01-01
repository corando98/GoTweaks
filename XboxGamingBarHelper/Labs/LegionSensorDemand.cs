using System;
using System.Threading;

namespace XboxGamingBarHelper.Labs
{
    // Changes and sample publication share the cache lock. A report in flight
    // can only publish to the session it started parsing for.
    internal sealed class LegionSensorDemand
    {
        internal sealed class Session
        {
            internal GyroAxis LeftX, LeftY, LeftZ, RightX, RightY, RightZ;
        }

        private bool firstReportReady;
        private int subscribers;
        private volatile int forwarders;
        internal volatile Session Current;
        internal bool Forwarding => forwarders != 0;

        internal IDisposable Subscribe(bool forwarder)
        {
            lock (this)
            {
                if (subscribers++ == 0) Current = new Session();
                if (forwarder)
                {
                    firstReportReady = false;
                    forwarders++;
                }
                return new Subscription(this, forwarder);
            }
        }

        // Called under the sample lock, after publishing all fields of the same report.
        internal void ReportPublished(bool hasGamepad, bool hasMotion, bool hasTouch)
        {
            if (firstReportReady || !hasGamepad || !hasMotion || !hasTouch) return;
            firstReportReady = true;
            Monitor.PulseAll(this);
        }

        internal bool WaitForFirstReport(int timeoutMs = 50)
        {
            lock (this)
            {
                if (!firstReportReady) Monitor.Wait(this, timeoutMs);
                return firstReportReady;
            }
        }

        private sealed class Subscription : IDisposable
        {
            private readonly LegionSensorDemand owner;
            private readonly bool forwarder;
            private bool disposed;

            internal Subscription(LegionSensorDemand owner, bool forwarder)
            {
                this.owner = owner;
                this.forwarder = forwarder;
            }

            public void Dispose()
            {
                lock (owner)
                {
                    if (disposed) return;
                    disposed = true;
                    if (forwarder) owner.forwarders--;
                    if (--owner.subscribers == 0) owner.Current = null;
                }
            }
        }
    }

    internal struct GyroAxis
    {
        internal static short ReadImu(byte[] buffer, int offset, bool bigEndian)
        {
            int a = buffer[offset], b = buffer[offset + 1];
            return unchecked((short)(bigEndian ? (a << 8) | b : a | (b << 8)));
        }

        // Torn-read filter state. The Legion firmware occasionally publishes a non-atomic gyro
        // register read in the HID report (low/high byte updated independently inside the
        // controller MCU before the report is assembled). Accel stays clean across these
        // frames so it is specifically the gyro path. The artifact manifests as an isolated
        // single-frame jump landing at exactly +/-255 or +/-256 raw LSB (the partial-update
        // bit patterns 0x00FF / 0xFF00 / 0xFF01 / 0x0100), surrounded by quiet noise-floor
        // samples. The 2026-05-30 capture audit confirmed this on Diego's Legion Go 2: every
        // spike was an isolated frame, accel was always intact, and the values were always
        // one of the four torn-read int16 patterns. We can't fix the firmware so we filter
        // here. Filter rules:
        //   * Substitute curr with mean(prev1, prev2) only when both neighbours are within
        //     STABLE_LSB (~1.8 deg/s) of each other AND curr differs from each by more than
        //     JUMP_LSB (~6 deg/s). Real motion would push prev1 vs prev2 apart and disarm.
        //   * Bail out after 3 consecutive substitutions on the same axis: that is the
        //     signature of an actual fast motion onset, not a torn read. Letting the raw
        //     value through resyncs the history within 2-3 frames.
        // Net cost on real motion: at most ~24 ms (3 frames at 125 Hz) of onset delay if the
        // user yanks the controller from a dead stop into > 6 deg/s in a single sample, which
        // is well below the noise floor of human-perceptible aim latency.
        private const int TORN_READ_JUMP_LSB = 100;
        private const int TORN_READ_STABLE_LSB = 30;
        private const int TORN_READ_MAX_CONSEC = 3;
        private short prev1, prev2;
        private byte consec, history;

        internal short Filter(short curr)
        {
            short result = curr;
            if (history == 2 && consec < TORN_READ_MAX_CONSEC
                && Math.Abs(curr - prev1) > TORN_READ_JUMP_LSB
                && Math.Abs(curr - prev2) > TORN_READ_JUMP_LSB
                && Math.Abs(prev1 - prev2) < TORN_READ_STABLE_LSB)
            {
                result = (short)((prev1 + prev2) / 2);
                consec++;
            }
            else
            {
                consec = 0;
            }
            if (history < 2) history++;
            prev2 = prev1;
            prev1 = result;
            return result;
        }
    }
}
