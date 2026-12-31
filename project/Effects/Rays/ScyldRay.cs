using BSLib;
using NWR.Creatures;

namespace NWR.Effects.Rays
{
    // Scyld's eye beam shares Death resistance, but rolls ordinary finite damage.
    internal sealed class ScyldRay : MagicRay
    {
        public override void TileProc(int x, int y, ref bool travel)
        {
            Step(x, y);
            if (Field.IsBarrier(x, y)) {
                travel = false;
                return;
            }

            var target = (NWCreature)Field.FindCreature(x, y);
            if (target == null || Defended(target, ref travel)) return;
            var range = EffectsData.dbEffects[(int)EffID].Damage;
            Damage(target, RandomHelper.GetBoundedRnd(range.Min, range.Max), "");
        }
    }
}
