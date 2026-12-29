import nwr.core.types.ItemState;
import nwr.creatures.NWCreature;
import nwr.database.NWDatabase;
import nwr.engine.ResourceManager;
import nwr.item.Item;
import nwr.main.GlobalVars;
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
        System.out.println("speed:timed=" + speedTrace(false, true));
        System.out.println("speed:equipped=" + speedTrace(true, false));
        System.out.println("speed:both=" + speedTrace(true, true));
        for (String scenario : new String[] { "none", "Regeneration", "Regeneration,Withered" }) {
            System.out.println("recovery:" + scenario + "=" + new RecoveryProbe().trace(scenario));
        }
        for (String scenario : args) {
            System.out.println("has-turn:" + scenario + "=" + hasTurn(scenario));
        }
        tradePrices();
    }

    private static void tradePrices() {
        jzrlib.utils.Logger.init(System.getProperty("nwr.dbLog"));
        ResourceManager.load();
        GlobalVars.nwrBase = new NWDatabase();
        GlobalVars.nwrBase.LoadXML("RDatabase.xml");
        GlobalVars.cid_Merchant = GlobalVars.nwrBase.findEntryBySign("Merchant").GUID;
        NWCreature trader = new NWCreature(null, null);
        trader.setCLSID(GlobalVars.cid_Merchant);
        trader.setIsTrader(true);
        quote(trader, "LeatherArmor", 1, 0);
        quote(trader, "Arrow", 7, 0);
        quote(trader, "Wand_Wishing", 1, 0);
        quote(trader, "Wand_Wishing", 1, 2);
    }

    private static void quote(NWCreature trader, String sign, int count, int bonus) {
        NWCreature customer = new NWCreature(null, null);
        Item item = new Item(null, null);
        item.setCLSID(GlobalVars.nwrBase.findEntryBySign(sign).GUID);
        item.Count = (short)count;
        item.Bonus = bonus;
        java.util.StringJoiner trace = new java.util.StringJoiner(",");
        for (ItemState state : new ItemState[] { ItemState.is_Normal, ItemState.is_Blessed, ItemState.is_Cursed }) {
            item.State = state;
            for (boolean known : new boolean[] { false, true }) {
                item.setIdentified(known);
                trace.add(item.getPrice() + "/" + item.getTradePrice(customer, trader) + "/"
                        + item.getTradePrice(trader, customer));
            }
        }
        System.out.println("price:" + sign + ":" + count + ":" + bonus + "=" + trace);
    }

    // Fix the magnitudes so neither engine needs a shared random generator.
    private static String speedTrace(boolean equipped, boolean timed) {
        NWCreature c = new NWCreature(null, null);
        int base = c.getSpeed();
        Object source = new Object();
        EffectID id = EffectID.eid_Speedup;
        if (equipped)
            c.getEffects().Add(new Effect(null, c, id, source, EffectAction.ea_Persistent, 0, 6));
        if (timed)
            c.getEffects().Add(new Effect(null, c, id, null, EffectAction.ea_Persistent, 4, 8));
        String trace = Integer.toString(c.getSpeed() - base);
        // The last tick invokes a world callback. Stop one tick before it.
        for (int i = 0; i < 3; i++) {
            c.getEffects().execute();
            trace += "," + (c.getSpeed() - base);
        }
        if (equipped) c.doneEffect(id, source);
        return trace + "," + (c.getSpeed() - base) + "," + c.getEffects().getCount();
    }

    private static boolean hasTurn(String scenario) {
        NWCreature creature = new NWCreature(null, null);
        addEffects(creature, scenario);
        return creature.hasTurn();
    }

    private static void addEffects(NWCreature creature, String scenario) {
        if (!scenario.equals("none")) {
            for (String name : scenario.split(",")) {
                EffectID id = EffectID.valueOf("eid_" + name);
                creature.getEffects().Add(new Effect(null, creature, id, null, EffectAction.ea_Persistent, 1, 1));
            }
        }
    }

    // Exercise the protected recovery operation without ticking the world.
    private static final class RecoveryProbe extends NWCreature {
        RecoveryProbe() {
            super(null, null);
        }

        String trace(String scenario) {
            Strength = 12;
            HPMax = 10;
            HPCur = 7;
            MPMax = 5;
            MPCur = 0;
            addEffects(this, scenario);
            String result = HPCur + "/" + MPCur;
            for (int i = 0; i < 4; i++) {
                recovery();
                result += "," + HPCur + "/" + MPCur;
            }
            return result;
        }
    }
}
