import nwr.creatures.NWCreature;
import nwr.effects.Effect;
import nwr.effects.EffectAction;
import nwr.effects.EffectID;
import nwr.game.NWGameSpace;
import jzrlib.core.FileVersion;

/**
 * Headless Java reference for C# differential testing (#18).
 * Compile/run via: ./dev_info/ab-java-constants.sh none Sleep Speedup,Sleep
 */
public class DumpJavaConstants {
    public static void main(String[] args) {
        FileVersion v = NWGameSpace.RGF_Version;
        System.out.println("Release=" + v.Release);
        System.out.println("Revision=" + v.Revision);
        System.out.println("RGP=" + new String(NWGameSpace.RGP_Sign));
        System.out.println("RGT=" + new String(NWGameSpace.RGT_Sign));
        System.out.println("SAVEFILE_PLAYER=" + NWGameSpace.SAVEFILE_PLAYER);
        System.out.println("SAVEFILE_TERRAINS=" + NWGameSpace.SAVEFILE_TERRAINS);
        System.out.println("SAVEFILE_JOURNAL=" + NWGameSpace.SAVEFILE_JOURNAL);
        for (String scenario : args) {
            System.out.println("has-turn:" + scenario + "=" + hasTurn(scenario));
        }
    }

    private static boolean hasTurn(String scenario) {
        NWCreature creature = new NWCreature(null, null);
        if (!scenario.equals("none")) {
            for (String name : scenario.split(",")) {
                EffectID id = EffectID.valueOf("eid_" + name);
                creature.getEffects().Add(new Effect(null, creature, id, null, EffectAction.ea_Persistent, 1, 1));
            }
        }
        return creature.hasTurn();
    }
}
