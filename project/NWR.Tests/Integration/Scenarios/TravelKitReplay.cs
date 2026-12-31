using System;
using NWR.Game;
using ZRLib.Core;

namespace NWR.Tests.Integration.Scenarios
{
    // The turn-103 save already has the pick in stock. Use identical steps
    // after loading it, since a shop can refresh on each outdoor turn.
    internal static class TravelKitReplay
    {
        internal static void Shop(Action<int> move, Action<string, int> buy)
        {
            void Refresh()
            {
                using var refresh = new SeededEngine(1329);
                move(Directions.DtNone);
            }

            using (new SeededEngine(1)) {
                buy("PickAxe", 480);
                move(Directions.DtNorthEast);
                Refresh();
            }
            using (new SeededEngine(238)) {
                move(Directions.DtNone);
                move(Directions.DtEast);
                for (int i = 0; i < 4; i++) move(Directions.DtSouthEast);
                buy("Scroll_Recall", 600);
                buy("Scroll_Blessing", 600);
                move(Directions.DtSouthWest);
                Refresh();
                using (new SeededEngine(35)) {
                    move(Directions.DtNone);
                    move(Directions.DtNorthEast);
                    buy("Scroll_Traveling", 258);
                }
            }
        }

        internal static string Result(Player hero) =>
            $"{hero.Turn} {hero.PosX} {hero.PosY} {hero.HPCur} {hero.Money} {hero.Satiety}";
    }
}
