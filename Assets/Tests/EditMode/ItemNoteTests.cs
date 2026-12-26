using System.Linq;
using Afterfall.Domain.Items;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What is said about an item has to fit the note at the foot of a window, which does not grow.</summary>
    public class ItemNoteTests
    {
        // The notes hold a little more than the longest description of today; the scene windows_ui lays that one out in every window.
        [Test]
        public void NoDescription_IsLongerThanTheNoteHolds()
        {
            ItemDefinition longest = TestSupport.Content.Items.All.OrderByDescending(i => i.Description.Length).First();
            Assert.LessOrEqual(longest.Description.Length, 385, longest.Id);
        }
    }
}
