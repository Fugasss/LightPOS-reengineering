using System;
using System.Diagnostics;
using System.Windows.Forms;

namespace NickAc.LightPOS.Frontend.Utils
{
    /// <summary>
    /// A small ease-in-ease-out animation driven by a WinForms timer, so every step runs on the
    /// UI thread. It replaces dot-net-transitions, which supports .NET Framework only.
    /// </summary>
    internal sealed class EaseAnimation : IDisposable
    {
        private const int FrameIntervalMs = 15;
        private readonly int _durationMs;
        private readonly Action<double> _step;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly Timer _timer = new Timer { Interval = FrameIntervalMs };

        private EaseAnimation(int durationMs, Action<double> step)
        {
            _durationMs = Math.Max(1, durationMs);
            _step = step;
            _timer.Tick += (s, e) => Tick();
        }

        /// <summary>
        /// Calls <paramref name="step"/> with a progress from 0 to 1 on every frame until the
        /// duration has passed. Dispose the result to stop early.
        /// </summary>
        public static EaseAnimation Start(int durationMs, Action<double> step)
        {
            var animation = new EaseAnimation(durationMs, step);
            animation._timer.Start();
            return animation;
        }

        public static int Interpolate(int from, int to, double progress) =>
            (int) Math.Round(from + (to - from) * progress);

        public void Dispose()
        {
            _timer.Stop();
            _timer.Dispose();
        }

        private void Tick()
        {
            var linear = Math.Min(1d, _clock.ElapsedMilliseconds / (double) _durationMs);
            _step(Ease(linear));
            if (linear >= 1d) Dispose();
        }

        private static double Ease(double t) =>
            t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;
    }
}
