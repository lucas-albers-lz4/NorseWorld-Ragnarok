using System.Collections.Generic;
using BSLib;
using NUnit.Framework;
using NWR.Game;
using NWR.Universe;

namespace NWR.Tests.Integration
{
    [TestFixture]
    public class CaveGenerationTests
    {
        [Test]
        public void ConnectsIsolatedBottomRightRoomInsideOffsetArea()
        {
            var game = TestHost.CreateGameSpace(null);
            var map = game.GetLayerByID(GlobalVars.Layer_Midgard);
            var area = ExtRect.Create(5, 3, 14, 12);
            for (int y = 0; y < 10; y++) {
                for (int x = 0; x < 10; x++) {
                    map.GetTile(5 + x, 3 + y).Foreground = 1;
                }
            }
            // The far room has no connection candidate in the old scan bounds.
            foreach (int cell in new[] {11, 12, 21, 22, 78, 87, 88}) {
                map.GetTile(5 + cell % 10, 3 + cell / 10).Foreground = 0;
            }
            new ConnectedCaveBuilder(map, area).ConnectRooms();

            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            queue.Enqueue(11);
            while (queue.Count > 0) {
                int cell = queue.Dequeue();
                if (!seen.Add(cell)) {
                    continue;
                }
                foreach (int d in new[] {1, -1, 10, -10}) {
                    int next = cell + d;
                    int x = next % 10, y = next / 10;
                    if (map.GetTile(5 + x, 3 + y).Foreground == 0) {
                        Assert.IsTrue(x > 0 && x < 9 && y > 0 && y < 9, "path crossed the border");
                        queue.Enqueue(next);
                    }
                }
            }
            Assert.IsTrue(seen.Contains(88), "corner room still disconnected");
        }
    }
}
