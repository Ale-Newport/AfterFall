using System.Numerics;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The moving ends of the pump hose and fishing line stay attached even when the slack reaches the ground.</summary>
    public sealed class SlackLineTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void BothEndsStayPutAndTheSlackClearsTheGround(bool hose)
        {
            var line = new SlackLine(24, 6, 0.01f);
            foreach (Vector3 end in new[] { Vector3.Zero, -Vector3.UnitY, new Vector3(2f, -0.5f, 1f) })
            {
                if (hose) line.Bend(-Vector3.UnitY * 2f, end, -Vector3.UnitY * 3f, -1f);
                else line.Hang(end, 2f, -1f);
                Assert.AreEqual(Vector3.Zero, line.Way[0]);
                Assert.AreEqual(end, line.Way[24]);
                for (int i = 1; i < 24; i++) Assert.GreaterOrEqual(line.Way[i].Y, -1f + line.Radius);
                foreach (Vector3 normal in line.Outwards) Assert.AreEqual(1f, normal.Length(), 0.0001f);
            }
        }
    }
}
