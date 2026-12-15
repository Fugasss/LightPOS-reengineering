using System.Collections.Generic;
using System.Linq;
using NickAc.LightPOS.Frontend.Utils;
using Xunit;

namespace LightPOS.Legacy.Tests
{
    public class EaseAnimationTests
    {
        [Fact]
        public void Start_RunsOnTheUiThreadFromZeroToOne()
        {
            var steps = new List<double>();
            var stepThreads = new HashSet<int>();
            var uiThread = -1;

            Sta.Run(() =>
            {
                uiThread = System.Threading.Thread.CurrentThread.ManagedThreadId;
                EaseAnimation.Start(60, progress =>
                {
                    steps.Add(progress);
                    stepThreads.Add(System.Threading.Thread.CurrentThread.ManagedThreadId);
                });
                Assert.True(Sta.PumpUntil(() => steps.Count > 0 && steps.Last() >= 1d, 5000));
            });

            Assert.Equal(1d, steps.Last());
            Assert.Equal(steps.OrderBy(s => s), steps);
            Assert.Equal(new[] { uiThread }, stepThreads);
        }

        [Theory]
        [InlineData(0, 100, 0d, 0)]
        [InlineData(0, 100, 0.5d, 50)]
        [InlineData(10, 30, 1d, 30)]
        [InlineData(30, 10, 0.25d, 25)]
        public void Interpolate_MovesFromStartToEnd(int from, int to, double progress, int expected)
        {
            Assert.Equal(expected, EaseAnimation.Interpolate(from, to, progress));
        }
    }
}
