import java.lang.reflect.Field;
import java.lang.reflect.Method;
import java.util.ArrayList;
import java.util.Collections;

import nwr.core.types.AbilityID;
import nwr.core.types.AlignmentEx;
import nwr.core.types.AttackKind;
import nwr.core.types.CreatureState;
import nwr.core.types.DamageKind;
import nwr.core.types.PlaceID;
import nwr.core.types.ItemKind;
import nwr.core.types.ItemState;
import nwr.core.types.QuestItemState;
import nwr.core.types.SkillID;
import nwr.core.types.VolatileState;
import nwr.creatures.BodypartType;
import nwr.creatures.HumanBody;
import nwr.creatures.NWCreature;
import nwr.database.ItemFlags;
import nwr.database.NWDatabase;
import nwr.engine.ResourceManager;
import nwr.item.Item;
import nwr.main.GlobalVars;
import nwr.main.NWMainWindow;
import nwr.main.TargetObj;
import nwr.player.Player;
import nwr.effects.Effect;
import nwr.effects.EffectAction;
import nwr.effects.EffectID;
import nwr.effects.EffectExt;
import nwr.effects.EffectsFactory;
import nwr.effects.EffectsData;
import nwr.effects.EffectParams;
import nwr.effects.EffectProcRec;
import nwr.effects.IEffectProc;
import nwr.effects.InvokeMode;
import nwr.game.NWGameSpace;
import nwr.universe.Building;
import nwr.universe.Door;
import nwr.universe.DungeonRoom;
import nwr.universe.NWField;
import jzrlib.core.Directions;
import jzrlib.core.EntityList;
import jzrlib.core.FileVersion;
import jzrlib.core.Point;
import jzrlib.core.body.Bodypart;
import jzrlib.map.Movements;
import jzrlib.utils.RefObject;

/**
 * Headless Java reference for C# differential testing (#18).
 * Compile/run via: ./dev_info/ab-java-constants.sh none Sleep Speedup,Sleep
 */
public class DumpJavaConstants {
    public static void main(String[] args) throws ReflectiveOperationException {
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
        loadDatabase();
        tradePrices();
        for (int swimming : new int[] { 0, 1 }) {
            System.out.println("well:swimming:" + swimming + "=" + wellTrace(swimming));
        }
        for (String scenario : new String[] { "none", "Phase" }) {
            System.out.println("melee:" + scenario + "=" + new MeleeProbe().trace(scenario));
        }
        GlobalVars.iid_LongBow = GlobalVars.nwrBase.findEntryBySign("LongBow").GUID;
        GlobalVars.iid_CrossBow = GlobalVars.nwrBase.findEntryBySign("CrossBow").GUID;
        GlobalVars.iid_Arrow = GlobalVars.nwrBase.findEntryBySign("Arrow").GUID;
        GlobalVars.iid_Bolt = GlobalVars.nwrBase.findEntryBySign("Bolt").GUID;
        for (String role : new String[] { "Alchemist", "Woodsman" }) {
            for (String bow : new String[] { "LongBow", "CrossBow" }) {
                System.out.println("shoot:" + role + ":" + bow + "=" + new ShootingProbe().trace(role, bow));
            }
        }
        for (String scenario : new String[] { "mixed", "mixed-ray", "double-heat" }) {
            System.out.println("resist:" + scenario + "=" + resistanceTrace(scenario));
        }
        GlobalVars.iid_GlassOcarina = GlobalVars.nwrBase.findEntryBySign("GlassOcarina").GUID;
        for (String sign : new String[] { "Ocarina", "GlassOcarina", "Skidbladnir", "Scroll_Traveling" }) {
            System.out.println("target:" + sign + "=" + target(sign, 0) + "," + target(sign, 1));
        }
        GlobalVars.Layer_Midgard = GlobalVars.nwrBase.findEntryBySign("Layer_Midgard").GUID;
        GlobalVars.Layer_Svartalfheim3 = GlobalVars.nwrBase.findEntryBySign("Layer_Caves3").GUID;
        GlobalVars.Layer_Crossroads = GlobalVars.nwrBase.findEntryBySign("Layer_Crossroads").GUID;
        GlobalVars.dbLayers = new nwr.core.IntList();
        GlobalVars.dbLayers.add(GlobalVars.nwrBase.findEntryBySign("Layer_Asgard").GUID);
        travel("normal", "Scroll_Traveling", "Layer_Caves2", ItemState.is_Normal, false);
        travel("cursed", "Scroll_Traveling", "Layer_Caves2", ItemState.is_Cursed, false);
        travel("blessed", "Scroll_Traveling", "Layer_Caves2", ItemState.is_Blessed, false);
        travel("confused", "Scroll_Traveling", "Layer_Caves2", ItemState.is_Normal, true);
        travel("blessed-confused", "Scroll_Traveling", "Layer_Caves2", ItemState.is_Blessed, true);
        travel("to-bazaar", "Scroll_Transport", "Layer_GodsFortress", ItemState.is_Normal, false);
        travel("to-village", "Scroll_Transport", "Layer_Caves3", ItemState.is_Normal, false);
        GlobalVars.nwrWin = new NWMainWindow();
        System.out.println("recharge:empty=" + recharge("none", 0));
        System.out.println("recharge:charged=" + recharge("none", 2));
        System.out.println("recharge:confused=" + recharge("Confusion", 2));
        aspenth("mace", "Mace", null, null);
        aspenth("blessed-mace", "Mace", "Scroll_Blessing", EffectID.eid_Blessing);
        aspenth("enchanted-mace", "Mace", "Scroll_Enchantment", EffectID.eid_Enchantment);
        aspenth("runesword", "Runesword", null, null);
        aspenth("demonbane", "DemonBane", null, null);
        NWGameSpace game = new NWGameSpace(null);
        System.out.println("transformation:potion-dispatch=" + transformationPotionDispatch(game));
        System.out.println("second-life=" + secondLife(game));
        for (int skill : new int[] { 0, 1 }) {
            System.out.println("alchemy:repeat:" + skill + "=" + alchemy(game, skill));
        }
        System.out.println("food-resistance:dragons=" + dragonMeals(game));
        System.out.println("food-resistance:rings=" + dragonRingMeals(game));
        System.out.println("lycanthropy:immunity-ring=" + immunityRing(game));
        System.out.println("lycanthropy:poison-resistance=" + poisonResistance(game));
        for (ItemState state : new ItemState[] { ItemState.is_Normal, ItemState.is_Blessed }) {
            System.out.println("lycanthropy:curing:" + state + "=" + curing(game, state));
            System.out.println("anatomy:curing:" + state + "=" + anatomyCuring(game, state));
        }
        // The Java distribution enables guaranteed player hits by default.
        boolean previousDivinity = GlobalVars.Debug_Divinity;
        try {
            GlobalVars.Debug_Divinity = false;
            anatomyGrowth(game);
        } finally {
            GlobalVars.Debug_Divinity = previousDivinity;
        }
        System.out.println("confusion:expiry=" + confusionExpiry(game));
        System.out.println("invulnerability:repeat-expire=" + invulnerability(game));
        System.out.println("invulnerability:hill-giant-crush=" + hillGiantCrush(game));
        System.out.println("second-life:hill-giant-crush=" + hillGiantSecondLife(game));
        System.out.println("fortress-path:adjacent-space=" + adjacentSpace(game));
        System.out.println("phasing:trap-and-rock=" + phasing(game));
        System.out.println("trap-generation:confused=" + confusedTrapGeneration(game));
        for (ItemState state : new ItemState[] { ItemState.is_Normal, ItemState.is_Blessed, ItemState.is_Cursed }) {
            System.out.println("cartography:" + state + "=" + cartography(game, state));
        }
        System.out.println("quickening:pair=" + quickeningPair(game));
        System.out.println("speed:drink-and-quickening=" + drinkSpeed(game));
        throwBoundary(game, "FlintKnife", 24, 4, 8, 8);
        throwBoundary(game, "CrudeSpear", 22, 8, 11, 10);
        NWCreature reader = game.getPlayer();
        rechargeUse(reader, "blessed-arrow", "Arrow", 2, false, ItemState.is_Blessed);
        rechargeUse(reader, "cursed-arrow", "Arrow", 2, false, ItemState.is_Cursed);
        rechargeUse(reader, "blessed-confused-arrow", "Arrow", 2, true, ItemState.is_Blessed);
        rechargeUse(reader, "repeated-wishing", "Wand_Wishing", 14, false,
                ItemState.is_Normal, ItemState.is_Blessed, ItemState.is_Cursed);
        haste(game, "ally", AlignmentEx.am_Lawful_Good, 0);
        haste(game, "hostile", AlignmentEx.am_Lawful_Evil, 0);
        haste(game, "resistant-hostile", AlignmentEx.am_Lawful_Evil, 100);
        System.out.println("displacement:gymir=" + displacement(game));
        System.out.println("temple:sacrifice-all=" + temple(new NWGameSpace(null), "SSS", true));
        System.out.println("temple:release-all=" + temple(new NWGameSpace(null), "RRR", false));
        System.out.println("temple:release-last=" + temple(new NWGameSpace(null), "SSR", false));
        System.out.println("temple:release-first-then-kill=" + temple(new NWGameSpace(null), "RSSK", false));
        System.out.println("temple:release-last-then-kill=" + temple(new NWGameSpace(null), "SSRK", false));
        System.out.println("temple:kill-then-sacrifice=" + temple(new NWGameSpace(null), "RKSS", false));
        System.out.println("temple:kill-then-release=" + temple(new NWGameSpace(null), "RKSR", false));
        NWGameSpace wishGame = new NWGameSpace(null);
        if (!new nwr.core.Locale().setLang("English"))
            throw new IllegalStateException("Cannot load the Java English item names");
        System.out.println("wish:wand-lifecycle=" + wish(wishGame, true,
                "amulet of Sertrud Eye", "Mjollnir", "unknown wishing test item"));
        System.out.println("wish:multiword-quantity=" + wish(wishGame, false, "3 green lump"));
        System.out.println("wish:invalid-multiword-quantity=" + wish(wishGame, false, "3 green unknown"));
        System.out.println("wish:paper-funnel=" + wish(wishGame, false, "paper funnel"));
        System.out.println("wish:switch-bodies=" + wish(wishGame, false, "scroll of switch bodies"));
        System.out.println("wish:bags-and-potions=" + wish(wishGame, false,
                "Red bag", "Red bag", "potion of music", "potion of second life"));

        // Java v0.11 enables developer inventory by default.
        GlobalVars.Debug_DevMode = false;
        for (String role : new String[] { "Conjurer", "Sage" }) {
            System.out.println("starter-wands:" + role + "=" + starterWands(wishGame, role));
        }
        for (String scenario : new String[] { "erased", "cleared", "surviving" }) {
            System.out.println("grynr-last-pit:" + scenario + "=" + grynrLastPit(game, scenario));
        }
        System.out.println("ruxicon:contact=" + ruxiconContact(new NWGameSpace(null), "Mace")
                + ">" + ruxiconContact(new NWGameSpace(null), "SilverSword")
                + ">" + ruxiconContact(new NWGameSpace(null), null));
        System.out.println("shop:interior=" + interiorStep(new NWGameSpace(null)));
        System.out.println("ragnarok:gjall-time-stop=" + gjallTimeStop(new NWGameSpace(null)));
        GlobalVars.Layer_Svartalfheim2 = GlobalVars.nwrBase.findEntryBySign("Layer_Caves2").GUID;
        GlobalVars.iid_LazlulRope = GlobalVars.nwrBase.findEntryBySign("LazlulRope").GUID;
        for (String aid : new String[] { "bare", "levitation", "rope", "packed", "unpacked" }) {
            System.out.println("cave-hole-up:" + aid + "=" + caveHoleUp(new NWGameSpace(null), aid));
        }
        for (String setup : new String[] { "alone", "rat", "pair", "confused", "rat-last", "rat-first" }) {
            System.out.println("switch-bodies:" + setup + "=" + switchBodies(new NWGameSpace(null), setup));
        }
        for (String sign : new String[] { "Ring_Ashes", "Ring_Famine", "Ring_Draining" }) {
            System.out.println("ring-waits:" + sign + "=" + ringWaits(new NWGameSpace(null), sign));
        }
        for (boolean cave : new boolean[] { true, false }) {
            System.out.println("disruption:" + cave + "=" + disruption(new NWGameSpace(null), cave));
        }
    }

    // Keep the same room geometry in Midgard to isolate the layer check.
    private static String disruption(NWGameSpace game, boolean cave) {
        int layer = cave ? GlobalVars.Layer_Svartalfheim1 : GlobalVars.Layer_Midgard;
        NWField field = game.getField(layer, 1, 2);
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        DungeonRoom room = new DungeonRoom(game, field);
        room.setArea(6, 6, 10, 10);
        room.addDoor(8, 10, Directions.dtSouth, Door.STATE_OPENED);
        field.getFeatures().add(room);
        Player hero = game.getPlayer();
        hero.init(GlobalVars.nwrBase.findEntryBySign("Viking").GUID, true, false);
        hero.setGlobalPos(layer, 1, 2, true);
        hero.setPos(8, 10);
        hero.useItem(give(hero, "DisruptionHorn", 0), null);
        Effect roof = field.getEffects().findEffectByID(EffectID.eid_CrushRoof);
        int ticks = roof == null ? 0 : roof.Duration;
        for (int i = 1; i < Math.min(ticks, 8); i++) field.getEffects().execute();
        boolean clear = field.getTile(8, 9).getForeBase() == PlaceID.pid_Undefined;
        field.getEffects().execute();
        return (ticks >= 3 && ticks <= 7 ? "3-7" : Integer.toString(ticks)) + "/" + clear
                + "/" + (field.getTile(8, 9).getForeBase() == PlaceID.pid_Rubble)
                + "/" + (field.getTile(8, 10).getForeBase() == PlaceID.pid_Undefined)
                + "/" + field.getEffects().getCount() + "/" + carriedCount(hero, "DisruptionHorn");
    }

    private static String ringWaits(NWGameSpace game, String sign) {
        boolean previousDivinity = GlobalVars.Debug_Divinity;
        try {
            GlobalVars.Debug_Divinity = false;
            Player hero = game.getPlayer();
            hero.init(GlobalVars.nwrBase.findEntryBySign("Viking").GUID, true, false);
            NWField field = game.getField(GlobalVars.Layer_Midgard, 3, 1);
            field.fillBackground(PlaceID.pid_Floor);
            field.fillForeground(PlaceID.pid_Undefined);
            hero.setGlobalPos(GlobalVars.Layer_Midgard, 3, 1, true);
            hero.setPos(8, 8);
            // Keep passive recovery from masking current-HP damage.
            hero.Strength = 8;
            hero.HPCur = hero.HPMax = 60;
            hero.setSatiety((short)1000);
            hero.applyDamage(5, DamageKind.dkPhysical, null, "ring comparison control");
            Item ring = give(hero, sign, 0);
            java.util.StringJoiner trace = new java.util.StringJoiner(">");
            trace.add(hero.Turn + "/" + hero.getSatiety() + "/" + hero.HPCur + "/" + hero.HPMax
                    + "/" + ring.getInUse());
            hero.wearItem(ring);
            trace.add(hero.Turn + "/" + hero.getSatiety() + "/" + hero.HPCur + "/" + hero.HPMax
                    + "/" + ring.getInUse());
            for (int turn = 0; turn < 7; turn++) {
                if (turn == 5) hero.removeItem(ring);
                int hp = hero.HPCur;
                int maxHp = hero.HPMax;
                int satiety = hero.getSatiety();
                waitOneTurn(game);
                trace.add(hero.Turn + "/" + (satiety - hero.getSatiety()) + "/"
                        + ringWaitDamage(hp - hero.HPCur) + "/" + (maxHp - hero.HPMax) + "/" + ring.getInUse());
            }
            return trace.toString();
        } finally {
            GlobalVars.Debug_Divinity = previousDivinity;
        }
    }

    private static String ringWaitDamage(int damage) {
        return damage >= 1 && damage <= 3 ? "1-3" : Integer.toString(damage);
    }

    private static String interiorStep(NWGameSpace game) {
        int layer = GlobalVars.Layer_Midgard;
        NWField field = game.getField(layer, 2, 2);
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        Player hero = game.getPlayer();
        hero.init(GlobalVars.nwrBase.findEntryBySign("Viking").GUID, true, false);
        hero.setGlobalPos(layer, 2, 2, true);
        hero.setPos(23, 12);
        NWCreature seller = game.addCreatureEx(layer, 2, 2, 22, 12, GlobalVars.cid_Merchant);
        seller.setIsTrader(true);
        Building shop = new Building(game, field);
        shop.setArea(20, 10, 24, 14);
        shop.Holder = seller;
        field.getFeatures().add(shop);
        Door east = shop.addDoor(24, 12, 4, Door.STATE_OPENED);
        Door west = shop.addDoor(20, 11, 3, Door.STATE_OPENED);
        field.getTile(24, 12).Foreground = PlaceID.pid_DoorE;
        field.getTile(20, 11).Foreground = PlaceID.pid_DoorW;
        hero.addDebt(seller.getName(), 300);
        java.util.StringJoiner trace = new java.util.StringJoiner(">");
        for (int x : new int[] { 21, 22 }) {
            shop.switchDoors(Door.STATE_CLOSED);
            ((nwr.creatures.brain.TraderBrain)seller.getBrain()).stepTo(x, 12);
            trace.add(seller.getPosX() + "/" + hero.getDebt(seller.getName()) + "/" + east.State + "/" + west.State
                    + "/" + hero.canMove(field, 24, 12) + "/" + hero.canMove(field, 20, 11));
            if (x == 21) hero.subDebt(seller.getName(), 300);
        }
        return trace.toString();
    }

    private static String ruxiconContact(NWGameSpace game, String weapon) {
        Player hero = bareViking(game);
        hero.setBody(new HumanBody(hero));
        hero.HPCur = hero.HPMax = 100;
        Item[] gear = { give(hero, "LeatherArmor", 2), give(hero, "Shield_1", 3),
                give(hero, "Mace", 4), give(hero, "SilverSword", 5) };
        for (Item item : gear) {
            String sign = item.getEntry().Sign;
            if (weapon != null && (sign.equals("LeatherArmor") || sign.equals("Shield_1") || sign.equals(weapon)))
                hero.wearItem(item);
        }
        int armor = hero.ArmorClass;
        String gearBefore = contactGear(hero, gear);
        NWField field = hero.getCurrentField();
        field.getTile(3, 2).Background = PlaceID.pid_Floor;
        NWCreature ruxicon = new NWCreature(game, null);
        ruxicon.setCLSID(GlobalVars.nwrBase.findEntryBySign("Ruxicon").GUID);
        ruxicon.setGlobalPos(GlobalVars.Layer_Midgard, 0, 0, true);
        ruxicon.setPos(3, 2);
        ruxicon.setState(CreatureState.csAlive);
        ruxicon.ToHit = 200;
        ruxicon.DBMin = ruxicon.DBMax = 8;
        hero.checkTile(true);
        ruxicon.checkTile(true);
        boolean previousDivinity = GlobalVars.Debug_Divinity;
        try {
            GlobalVars.Debug_Divinity = false;
            boolean hit = ruxicon.attackTo(AttackKind.akMelee, hero, null, null);
            return hit + "/" + (100 - hero.HPCur) + "/" + (hero.ArmorClass == armor)
                    + "/" + gearBefore + "/" + gearBefore.equals(contactGear(hero, gear));
        } finally {
            GlobalVars.Debug_Divinity = previousDivinity;
            ruxicon.checkTile(false);
            ruxicon.leaveField();
            hero.checkTile(false);
            hero.leaveField();
        }
    }

    private static String contactGear(Player hero, Item[] gear) {
        java.util.StringJoiner trace = new java.util.StringJoiner(",");
        for (Item item : gear) {
            trace.add(carriedCount(hero, item.getEntry().Sign) + ":" + item.getInUse()
                    + ":" + item.Bonus + ":" + item.State);
        }
        return trace.toString();
    }

    private static String switchBodies(NWGameSpace game, String setup) {
        int layer = GlobalVars.Layer_Svartalfheim3;
        NWField field = game.getField(layer, 1, 2);
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        Player hero = bareViking(game);
        hero.setBody(new HumanBody(hero));
        int count = setup.equals("alone") ? 1 : setup.startsWith("rat") ? 2 : 3;
        String[] signs = { "Viking", "Rat", "HillGiant" };
        for (int i = 0; i < count; i++) {
            NWCreature actor = i == 0 ? hero : new NWCreature(game, null);
            actor.setCLSID(GlobalVars.nwrBase.findEntryBySign(signs[i]).GUID);
            actor.setGlobalPos(layer, 1, 2, true);
            actor.setPos(10 + i, 10);
            actor.setState(CreatureState.csAlive);
            actor.checkTile(true);
            actor.Attacks = 1;
            actor.DBMin = actor.DBMax = actor.HPCur = actor.HPMax = i == 0 ? 10 : i == 1 ? 2 : 30;
        }
        if (setup.equals("rat-first")) field.getCreatures().exchange(0, 1);
        if (setup.equals("confused") || setup.startsWith("rat-")) addEffects(hero, "Confusion");
        Item scroll = give(hero, "Scroll_BodiesSwitch", 0);
        hero.useItem(scroll, null);
        return hero.getPosX() + "/" + hero.HPCur + "/" + field.getCreatures().getCount()
                + "/" + (field.findCreature(10, 10) == hero) + "/" + (field.findCreature(hero.getPosX(), 10) == hero)
                + "/" + carriedCount(hero, "Scroll_BodiesSwitch") + "/" + field.getItems().getCount();
    }

    private static String caveHoleUp(NWGameSpace game, String aid) {
        int lowerLayer = GlobalVars.Layer_Svartalfheim3;
        int upperLayer = GlobalVars.Layer_Svartalfheim2;
        NWField lower = game.getField(lowerLayer, 1, 2);
        NWField upper = game.getField(upperLayer, 1, 2);
        for (NWField field : new NWField[] { lower, upper }) {
            field.fillBackground(PlaceID.pid_Floor);
            field.fillForeground(PlaceID.pid_Undefined);
        }
        lower.addGate(PlaceID.pid_HoleUp, 8, 7, upperLayer, new Point(1, 2), new Point(11, 9));
        Player hero = bareViking(game);
        hero.leaveField();
        hero.setGlobalPos(lowerLayer, 1, 2, true);
        hero.setPos(8, 7);
        hero.checkTile(true);
        if (aid.equals("levitation")) hero.setAbility(AbilityID.Ab_Levitation, 1);
        if (aid.equals("rope")) give(hero, "LazlulRope", 0);
        Item bag = null;
        if (aid.equals("packed") || aid.equals("unpacked")) {
            bag = give(hero, "RedBag", 0);
            Item rope = give(hero, "LazlulRope", 0);
            hero.getItems().extract(rope);
            rope.Owner = bag;
            bag.getContents().add(rope);
            if (aid.equals("unpacked")) {
                bag.getContents().extract(rope);
                rope.Owner = hero;
                hero.addItem(rope);
            }
        }
        hero.moveToUp();
        String field = hero.getCurrentField() == lower ? "lower" : hero.getCurrentField() == upper ? "upper" : "other";
        return field + "/" + hero.getPosX() + "/" + hero.getPosY()
                + "/" + hero.hasMovement(Movements.mkFly) + "/" + carriedCount(hero, "LazlulRope")
                + "/" + (lower.findCreature(8, 7) == hero) + "/" + (upper.findCreature(11, 9) == hero)
                + (bag == null ? "" : "/" + bag.getContents().getCount());
    }

    private static String gjallTimeStop(NWGameSpace game) {
        Player hero = game.getPlayer();
        hero.init(GlobalVars.nwrBase.findEntryBySign("Viking").GUID, true, false);
        hero.HPCur = hero.HPMax = 10000;
        int midgard = GlobalVars.Layer_Midgard;
        int asgard = GlobalVars.Layer_Asgard;
        NWField meadow = game.getField(midgard, 3, 1);
        NWField vigrid = game.getField(asgard, 1, 0);
        NWField valhalla = game.getField(asgard, 0, 0);
        for (NWField field : new NWField[] { meadow, vigrid, valhalla }) {
            field.fillBackground(PlaceID.pid_Floor);
            field.fillForeground(PlaceID.pid_Undefined);
        }
        hero.setGlobalPos(midgard, 3, 1, true);
        hero.setPos(7, 8);
        NWCreature orc = game.addCreatureEx(midgard, 3, 1, 65, 14,
                GlobalVars.nwrBase.findEntryBySign("Orc").GUID);
        Item horn = give(hero, "Gjall", 0);
        hero.addEffect(EffectID.eid_TimeStop, ItemState.is_Normal, EffectAction.ea_Persistent, 3, "");

        String before = game.IsRagnarok + "/" + carriedCount(hero, "Gjall") + "/" + hero.Turn;
        hero.useItem(horn, null);
        NWCreature loki = game.findCreature(GlobalVars.cid_Loki);
        if (orc == null || loki == null || loki.getCurrentField() != vigrid)
            throw new IllegalStateException("Expected the staged Orc in Midgard and Gjall's Loki in Vigrid");
        String activation = game.IsRagnarok + "/" + carriedCount(hero, "Gjall") + "/" + hero.Turn;
        int orcTurn = orc.Turn;
        int lokiTurn = loki.Turn;
        waitOneTurn(game);
        String remote = hero.Turn + "/" + timeStopTicks(hero) + "/" + (orc.Turn > orcTurn) + "/" + (loki.Turn > lokiTurn);

        hero.leaveField();
        hero.setGlobalPos(asgard, 1, 0, true);
        hero.setPos(7, 8);
        lokiTurn = loki.Turn;
        waitOneTurn(game);
        String local = hero.Turn + "/" + timeStopTicks(hero) + "/" + (loki.Turn > lokiTurn);
        waitOneTurn(game);
        String expiry = hero.Turn + "/" + timeStopTicks(hero) + "/" + (loki.Turn > lokiTurn);
        hero.leaveField();
        hero.setGlobalPos(asgard, 0, 0, true);
        Point landing = hero.getNearestPlace(36, 10, 5, true);
        hero.setPos(landing.X, landing.Y);
        lokiTurn = loki.Turn;
        waitOneTurn(game);
        String adjacent = hero.Turn + "/" + timeStopTicks(hero) + "/" + (loki.Turn > lokiTurn)
                + "/" + (loki.getState() == CreatureState.csAlive && hero.getCurrentField() == valhalla
                    && hero.getState() == CreatureState.csAlive);
        return before + ">" + activation + ">" + remote + ">" + local + ">" + expiry + ">" + adjacent;
    }

    private static int timeStopTicks(Player hero) {
        Effect effect = hero.getEffects().findEffectByID(EffectID.eid_TimeStop);
        return effect == null ? 0 : effect.Duration;
    }

    private static void waitOneTurn(NWGameSpace game) {
        game.doPlayerAction(nwr.core.types.CreatureAction.caWait, 0);
        game.processGameStep();
    }

    private static String alchemy(NWGameSpace game, int skill) {
        Player hero = bareViking(game);
        try {
            hero.setSkill(SkillID.Sk_Alchemy, skill);
            Item vial = give(hero, "Vial", 0);
            Item cure = give(hero, "Potion_Curing", 0);
            cure.State = ItemState.is_Blessed;
            Item restore = give(hero, "Potion_RestoreMagic", 0);
            restore.State = ItemState.is_Cursed;
            Item spare = give(hero, "RedMushroom", 0);
            Item first = mixAlchemy(hero, spare, cure, restore);
            String trace = hero.getSkill(SkillID.Sk_Alchemy) + "/" + (first == vial ? 1 : 0) + "/"
                    + alchemyInventory(hero, vial, cure, restore, spare);

            Item water = give(hero, "Potion_DrinkingWater", 0);
            water.State = ItemState.is_Blessed;
            Item mushroom = give(hero, "GreenMushroom", 0);
            // Java v0.11's earlier corpse recipes dereference the selected corpse.
            Item corpse = giveCorpse(game, hero, "Rat");
            Item second = mixAlchemy(hero, corpse, water, mushroom, spare);
            return trace + ">" + hero.getSkill(SkillID.Sk_Alchemy) + "/" + (second == cure ? 1 : 0) + "/"
                    + alchemyInventory(hero, vial, cure, restore, water, mushroom, corpse, spare);
        } finally {
            hero.dispose();
        }
    }

    private static Item mixAlchemy(Player hero, Item... selected) {
        EntityList ingredients = new EntityList(null, false);
        try {
            for (Item item : selected) ingredients.add(item);
            return hero.getCraft().alchemy(ingredients);
        } finally {
            ingredients.dispose();
        }
    }

    private static String alchemyInventory(Player hero, Item... items) {
        java.util.StringJoiner trace = new java.util.StringJoiner(",");
        for (Item item : items) {
            trace.add(hero.getItems().indexOf(item) < 0 ? "-"
                    : item.getEntry().Sign + (item.State == ItemState.is_Normal && item.Count == 1 ? "" : "!"));
        }
        return hero.getItems().getCount() + "/" + trace;
    }

    private static String starterWands(NWGameSpace game, String role) {
        Player hero = new Player(game, null);
        hero.initEx(GlobalVars.nwrBase.findEntryBySign(role).GUID, true, false);
        java.util.StringJoiner trace = new java.util.StringJoiner(",");
        for (int i = 0; i < hero.getItems().getCount(); i++) {
            Item wand = hero.getItems().getItem(i);
            if (wand.getEntry().ItmKind == ItemKind.ik_Wand && !wand.getEntry().isMeta())
                trace.add(wand.getEntry().Sign + ":" + wand.Bonus);
        }
        return trace.toString();
    }

    private static String temple(NWGameSpace game, String choices, boolean deliver) throws ReflectiveOperationException {
        int layer = GlobalVars.Layer_Svartalfheim3;
        NWField field = game.getField(layer, 1, 2);
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        NWCreature hero = game.getPlayer();
        hero.setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
        hero.setGlobalPos(layer, 1, 2, true);
        hero.setPos(10, 10);
        hero.setState(CreatureState.csAlive);
        int[] ids = { GlobalVars.cid_Agnar, GlobalVars.cid_Haddingr, GlobalVars.cid_Ketill };
        NWCreature[] captives = {
            game.addCreatureEx(layer, 1, 2, 9, 10, ids[0]),
            game.addCreatureEx(layer, 1, 2, 10, 9, ids[1]),
            game.addCreatureEx(layer, 1, 2, 11, 10, ids[2])
        };

        java.util.StringJoiner trace = new java.util.StringJoiner(">");
        trace.add("start/" + templeSpears(field, hero));
        int nextCaptive = 0;
        for (char action : choices.toCharArray()) {
            String outcome;
            if (action == 'K') {
                NWCreature vidur = game.findCreature(GlobalVars.cid_Vidur);
                if (vidur == null || vidur.getState() != CreatureState.csAlive)
                    throw new IllegalStateException("Expected living Vidur before applying death");
                int x = vidur.getPosX(), y = vidur.getPosY();
                vidur.death("Vidur probe", null);
                Item spear = (Item) field.getItems().findByCLSID(GlobalVars.iid_Gungnir);
                outcome = vidur.getState() == CreatureState.csDead && spear != null
                        && spear.getPosX() == x && spear.getPosY() == y ? "dropped" : "invalid-death";
            } else {
                int id = ids[nextCaptive];
                NWCreature captive = captives[nextCaptive++];
                if (captive == null || captive.getState() != CreatureState.csAlive || captive.getCLSID() != id
                        || field.findCreature(captive.getPosX(), captive.getPosY()) != captive)
                    throw new IllegalStateException("Expected an original living Temple captive");
                if (action == 'S') {
                    outcome = captive.sacrificeVictim() && captive.getState() == CreatureState.csDead
                            && game.getVolatileState(id) == VolatileState.vesDestroyed ? "sacrificed" : "invalid-sacrifice";
                } else {
                    outcome = captive.freeVictim() && captive.getState() == CreatureState.csAlive
                            && captive.getCLSID() == GlobalVars.cid_Norseman && captive.isMercenary()
                            && game.findCreature(id) == null ? "recruited" : "invalid-release";
                }
            }
            trace.add(outcome + "/" + templeSpears(field, hero));
        }
        if (deliver) System.out.println("temple:odin-hand-in=" + templeHandIn(game, field, hero));
        return trace.toString();
    }

    private static String templeHandIn(NWGameSpace game, NWField field, NWCreature hero)
            throws ReflectiveOperationException {
        int id = GlobalVars.iid_Gungnir, odinId = GlobalVars.cid_Odin;
        NWCreature odin = game.addCreatureEx(GlobalVars.Layer_Svartalfheim3, 1, 2, 10, 11, odinId);
        if (odin == null || field.findCreature(10, 11) != odin)
            throw new IllegalStateException("Expected Odin beside the hero");
        Item spear = (Item) field.getItems().findByCLSID(id);
        if (spear == null || spear.getPosX() != hero.getPosX() || spear.getPosY() != hero.getPosY())
            throw new IllegalStateException("Expected sacrificial Gungnir at the hero's feet");

        QuestItemState before = game.checkQuestItem(id, odinId);
        hero.pickupItem(spear);
        QuestItemState pickedUp = game.checkQuestItem(id, odinId);
        boolean heroReceived = hero.getItems().findByCLSID(id) == spear && field.getItems().findByCLSID(id) == null;
        Method defaultAction = NWCreature.class.getDeclaredMethod("doDefaultAction");
        defaultAction.setAccessible(true);
        Item bag = give(hero, "RedBag", 0);
        // InventoryWindow requires a live screen. Stage its putToBag and
        // getFromBag list operations, then exercise the real quest checks.
        spear.setInUse(false);
        hero.getItems().extract(spear);
        bag.getContents().add(spear);
        defaultAction.invoke(odin);
        QuestItemState packed = game.checkQuestItem(id, odinId);
        boolean retained = bag.getContents().findByCLSID(id) == spear
                && hero.getItems().findByCLSID(id) == null && odin.getItems().findByCLSID(id) == null;
        bag.getContents().extract(spear);
        hero.getItems().add(spear);
        QuestItemState unpacked = game.checkQuestItem(id, odinId);
        boolean exposed = hero.getItems().findByCLSID(id) == spear && bag.getContents().findByCLSID(id) == null;
        defaultAction.invoke(odin);
        QuestItemState delivered = game.checkQuestItem(id, odinId);
        boolean odinReceived = odin.getItems().findByCLSID(id) == spear && hero.getItems().findByCLSID(id) == null;
        defaultAction.invoke(odin);
        QuestItemState repeated = game.checkQuestItem(id, odinId);
        int spears = 0;
        for (int i = 0; i < odin.getItems().getCount(); i++) {
            Item item = odin.getItems().getItem(i);
            if (item.getCLSID() == id) spears += item.Count;
        }
        boolean stable = spears == 1 && odin.getItems().findByCLSID(id) == spear
                && hero.getItems().findByCLSID(id) == null && field.getItems().findByCLSID(id) == null;
        return questState(before) + ">" + questState(pickedUp) + "/" + heroReceived
                + ">" + questState(packed) + "/" + retained + ">" + questState(unpacked) + "/" + exposed
                + ">" + questState(delivered) + "/" + odinReceived + ">" + questState(repeated) + "/" + stable;
    }

    private static String questState(QuestItemState state) {
        if (state == QuestItemState.qisComplete) return "Completed";
        return state.name().substring(3);
    }

    private static String templeSpears(NWField field, NWCreature hero) {
        int living = 0, carried = 0, ground = 0, atHero = 0;
        for (int i = 0; i < field.getCreatures().getCount(); i++) {
            NWCreature creature = field.getCreatures().getItem(i);
            if (creature.getCLSID() == GlobalVars.cid_Vidur && creature.getState() == CreatureState.csAlive) {
                living++;
                Item spear = (Item) creature.getItems().findByCLSID(GlobalVars.iid_Gungnir);
                if (spear != null) carried += spear.Count;
            }
        }
        for (int i = 0; i < field.getItems().getCount(); i++) {
            Item item = field.getItems().getItem(i);
            if (item.getCLSID() == GlobalVars.iid_Gungnir) {
                ground += item.Count;
                if (item.getPosX() == hero.getPosX() && item.getPosY() == hero.getPosY()) atHero += item.Count;
            }
        }
        return living + "/" + carried + "/" + ground + "/" + atHero;
    }

    private static void haste(NWGameSpace game, String scenario, AlignmentEx alignment, int resistance) {
        NWField field = game.getField(GlobalVars.Layer_Midgard, 0, 2);
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        NWCreature caster = game.getPlayer();
        caster.setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
        AlignmentEx originalAlignment = caster.Alignment;
        caster.Alignment = AlignmentEx.am_Lawful_Good;
        caster.setGlobalPos(GlobalVars.Layer_Midgard, 0, 2, true);
        caster.setPos(10, 10);
        field.getTile(10, 10).CreaturePtr = caster;

        NWCreature target = new NWCreature(game, null);
        target.setCLSID(GlobalVars.nwrBase.findEntryBySign("Guardsman").GUID);
        target.Alignment = alignment;
        target.setAbility(AbilityID.Resist_HasteningRay, resistance);
        target.setGlobalPos(GlobalVars.Layer_Midgard, 0, 2, true);
        target.setPos(11, 10);
        target.setState(CreatureState.csAlive);
        target.checkTile(true);

        Item wand = give(caster, "Wand_Hastening", 1);
        int casterSpeed = caster.getSpeed();
        int targetSpeed = target.getSpeed();
        NWMainWindow window = GlobalVars.nwrWin;
        try {
            java.util.StringJoiner trace = new java.util.StringJoiner(">");
            trace.add(hasteState(caster, casterSpeed, target, targetSpeed, wand));
            caster.useItem(wand, null);
            TargetObj request = window.takeTarget();
            try {
                if (request == null || request.Source != wand || request.EffID != EffectID.eid_Hastening
                        || request.InvMode != InvokeMode.im_Use || request.Ext.isValid()
                        || !request.Ext.isRequire(EffectParams.ep_Creature)) {
                    throw new IllegalStateException("Expected an unanswered Hastening creature request");
                }
                trace.add(hasteState(caster, casterSpeed, target, targetSpeed, wand));
                request.Ext.setParam(EffectParams.ep_Creature, field.findCreature(11, 10));
                caster.useEffect(request.EffID, request.Source, request.InvMode, request.Ext);
            } finally {
                if (request != null) request.dispose();
            }
            if (window.takeTarget() != null) {
                throw new IllegalStateException("Hastening requested a second target");
            }
            trace.add(hasteState(caster, casterSpeed, target, targetSpeed, wand));

            Effect speedup = target.getEffects().findEffectByID(EffectID.eid_Speedup);
            int duration = speedup == null ? 0 : speedup.Duration;
            for (int turn = 1; turn < Math.min(duration, 50); turn++) target.getEffects().execute();
            trace.add(hasteState(caster, casterSpeed, target, targetSpeed, wand));
            target.getEffects().execute();
            trace.add(hasteState(caster, casterSpeed, target, targetSpeed, wand));
            System.out.println("haste:" + scenario + "=" + trace);
        } finally {
            target.checkTile(false);
            target.leaveField();
            caster.checkTile(false);
            caster.leaveField();
            caster.Alignment = originalAlignment;
            caster.getItems().remove(wand);
        }
    }

    private static String hasteState(NWCreature caster, int casterSpeed, NWCreature target, int targetSpeed, Item wand) {
        String charges = caster.findItem("Wand_Hastening") == wand ? Integer.toString(wand.Bonus) : "missing";
        Effect speedup = target.getEffects().findEffectByID(EffectID.eid_Speedup);
        String turns = "none";
        int delta = target.getSpeed() - targetSpeed;
        String boost = Integer.toString(delta);
        if (speedup != null) {
            turns = speedup.Duration >= 30 && speedup.Duration <= 50 ? "30-50" : Integer.toString(speedup.Duration);
            if (delta != speedup.Magnitude) boost = delta + "!=" + speedup.Magnitude;
            else if (delta >= 3 && delta <= 10) boost = "3-10";
        }
        return charges + "/" + caster.getReaction(target).name().substring(1) + "/" + turns
                + "/" + boost + "/" + (caster.getSpeed() - casterSpeed);
    }

    private static String displacement(NWGameSpace game) {
        NWCreature caster = game.getPlayer();
        NWCreature gymir = new NWCreature(game, null);
        NWField field = game.getField(GlobalVars.Layer_Midgard, 5, 5);
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        field.getTile(2, 1).Foreground = PlaceID.pid_Mountain;
        caster.setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
        caster.setGlobalPos(GlobalVars.Layer_Midgard, 5, 5, true);
        caster.setPos(0, 0);
        field.getTile(0, 0).CreaturePtr = caster;
        gymir.setCLSID(GlobalVars.nwrBase.findEntryBySign("Gymir").GUID);
        gymir.setGlobalPos(GlobalVars.Layer_Midgard, 5, 5, true);
        gymir.setPos(2, 1);
        gymir.checkTile(true);
        gymir.setState(CreatureState.csAlive);
        gymir.HPCur = gymir.HPMax = 300;
        gymir.setAbility(AbilityID.Resist_DisplacementRay, 100);
        Item mimming = give(gymir, "Mimming", 0);
        Item wand = give(caster, "Wand_Displacement", 1);

        String before = displacementState(field, caster, gymir, mimming);
        caster.useItem(wand, null);
        NWMainWindow window = GlobalVars.nwrWin;
        TargetObj request = window.takeTarget();
        if (request == null || request.Source != wand || request.EffID != EffectID.eid_Displacement
                || request.InvMode != InvokeMode.im_Use || request.Ext.isValid()
                || !request.Ext.isRequire(EffectParams.ep_Creature))
            throw new IllegalStateException("Expected an unanswered Displacement creature request");
        String pending = displacementState(field, caster, gymir, mimming);
        request.Ext.setParam(EffectParams.ep_Creature, field.findCreature(2, 1));
        caster.useEffect(request.EffID, request.Source, request.InvMode, request.Ext);
        request.dispose();
        if (window.takeTarget() != null)
            throw new IllegalStateException("Displacement requested a second target");
        return before + ">" + pending + ">" + displacementState(field, caster, gymir, mimming);
    }

    private static String displacementState(NWField field, NWCreature caster, NWCreature gymir, Item mimming) {
        int x = gymir.getPosX(), y = gymir.getPosY();
        Item wand = caster.findItem("Wand_Displacement");
        String landing = "invalid";
        if (gymir.getCurrentField() == field && field.findCreature(x, y) == gymir) {
            if (x == 2 && y == 1 && !gymir.canMove(field, x, y)) {
                landing = "mountain";
            } else if (field.findCreature(2, 1) == null && gymir.canMove(field, x, y)
                    && field.getTile(x, y).getBackBase() == PlaceID.pid_Floor) {
                landing = "floor";
            }
        }
        boolean casterStayed = caster.getCurrentField() == field && caster.getPosX() == 0 && caster.getPosY() == 0
                && field.findCreature(0, 0) == caster;
        return (wand == null ? "-" : wand.Bonus) + "/" + landing + "/" + casterStayed
                + "/" + (gymir.findItem("Mimming") == mimming)
                + "/" + gymir.getState().name().substring(2) + "/" + gymir.HPCur
                + "/" + gymir.getAbility(AbilityID.Resist_DisplacementRay)
                + "/" + !gymir.hasAffect(EffectID.eid_Displacement);
    }

    private static String secondLife(NWGameSpace game) {
        NWCreature viking = new NWCreature(game, null);
        viking.LayerID = GlobalVars.Layer_Midgard;
        viking.getCurrentField().getTile(1, 1).Background = PlaceID.pid_Floor;
        viking.setPos(1, 1);
        viking.setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
        viking.setState(CreatureState.csAlive);
        viking.HPCur = viking.HPMax = 10;
        Item potion = give(viking, "Potion_SecondLife", 0);

        java.util.StringJoiner trace = new java.util.StringJoiner(",");
        trace.add(secondLifeState(viking));
        viking.useItem(potion, null);
        trace.add(secondLifeState(viking));
        for (int damage : new int[] { 3, 7, 7 }) {
            viking.applyDamage(damage, DamageKind.dkPhysical, null, "Second Life probe");
            trace.add(secondLifeState(viking));
        }
        return trace.toString();
    }

    private static String secondLifeState(NWCreature creature) {
        CreatureState state = creature.getState();
        return state.name().substring(2) + "/" + (state == CreatureState.csDead ? "-" : creature.HPCur)
                + "/" + (creature.getEffects().findEffectByID(EffectID.eid_Immortal) != null)
                + "/" + (creature.findItem("Potion_SecondLife") != null)
                + "/" + (creature.findItem("Vial") != null);
    }

    private static String dragonMeals(NWGameSpace game) {
        Player eater = dragonEater(game);
        java.util.StringJoiner trace = new java.util.StringJoiner(">");
        trace.add(dragonMealState(eater));
        for (String sign : new String[] { "FireDragon", "FireDragon", "IceDragon", "IceDragon" }) {
            Item corpse = giveCorpse(game, eater, sign);
            trace.add(dragonMealState(eater));
            eater.useItem(corpse, null);
            trace.add(dragonMealState(eater));
        }
        eater.getEffects().execute();
        trace.add(dragonMealState(eater));
        return trace.toString();
    }

    private static String dragonRingMeals(NWGameSpace game) {
        Player eater = dragonEater(game);
        eater.setBody(new HumanBody(eater));
        Item ashes = give(eater, "Ring_Ashes", 0);
        Item insulation = give(eater, "Ring_Insulation", 0);
        java.util.StringJoiner trace = new java.util.StringJoiner(">");
        trace.add(ringMealState(eater, ashes, insulation));
        eater.wearItem(ashes);
        eater.wearItem(insulation);
        trace.add(ringMealState(eater, ashes, insulation));
        eater.useItem(giveCorpse(game, eater, "FireDragon"), null);
        eater.useItem(giveCorpse(game, eater, "IceDragon"), null);
        trace.add(ringMealState(eater, ashes, insulation));
        eater.removeItem(ashes);
        trace.add(ringMealState(eater, ashes, insulation));
        eater.removeItem(insulation);
        trace.add(ringMealState(eater, ashes, insulation));
        return trace.toString();
    }

    private static Player dragonEater(NWGameSpace game) {
        Player eater = bareViking(game);
        eater.setSatiety((short)1000);
        return eater;
    }

    private static Player bareViking(NWGameSpace game) {
        Player eater = new Player(game, null);
        eater.LayerID = GlobalVars.Layer_Midgard;
        eater.getCurrentField().getTile(2, 2).Background = PlaceID.pid_Floor;
        eater.setPos(2, 2);
        eater.setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
        eater.setState(CreatureState.csAlive);
        return eater;
    }

    private static Item giveCorpse(NWGameSpace game, Player carrier, String sign) {
        NWCreature creature = new NWCreature(game, null);
        creature.setCLSID(GlobalVars.nwrBase.findEntryBySign(sign).GUID);
        creature.setState(CreatureState.csDead);
        creature.Turn = -10;
        Item corpse = give(carrier, "DeadBody", 0);
        corpse.getContents().add(creature);
        return corpse;
    }

    private static String dragonMealState(Player eater) {
        return resistance(eater) + "/" + eater.getSatiety() + "/" + carriedCount(eater, "DeadBody")
                + "/" + eater.getEffects().getCount();
    }

    private static String ringMealState(Player eater, Item ashes, Item insulation) {
        return dragonMealState(eater) + "/" + ashes.getInUse() + "/" + insulation.getInUse();
    }

    private static String immunityRing(NWGameSpace game) {
        Player hero = bareViking(game);
        hero.setBody(new HumanBody(hero));
        Item ring = give(hero, "Ring_Immunity", 0);
        java.util.StringJoiner trace = new java.util.StringJoiner(">");
        trace.add(immunityRingState(hero, ring));
        hero.wearItem(ring);
        trace.add(immunityRingState(hero, ring));
        exposeToLycanthropy(hero);
        trace.add(immunityRingState(hero, ring));
        hero.removeItem(ring);
        trace.add(immunityRingState(hero, ring));
        exposeToLycanthropy(hero);
        trace.add(immunityRingState(hero, ring));
        hero.wearItem(ring);
        trace.add(immunityRingState(hero, ring));
        return trace.toString();
    }

    private static String immunityRingState(Player hero, Item ring) {
        return carriedCount(hero, "Ring_Immunity") + "/" + ring.getInUse() + "/" + lycanthropyState(hero);
    }

    private static String poisonResistance(NWGameSpace game) {
        Player hero = bareViking(game);
        hero.setAbility(AbilityID.Resist_Poison, 1);
        String before = lycanthropyState(hero);
        exposeToLycanthropy(hero);
        String protectedState = lycanthropyState(hero);
        hero.setAbility(AbilityID.Resist_Poison, 0);
        exposeToLycanthropy(hero);
        return before + ">" + protectedState + ">" + lycanthropyState(hero);
    }

    private static String curing(NWGameSpace game, ItemState state) {
        Player hero = bareViking(game);
        hero.setHPMax(10);
        hero.HPCur = 9;
        exposeToLycanthropy(hero);
        Item cure = give(hero, "Potion_Curing", 0);
        cure.State = state;
        String before = curingState(hero);
        hero.useItem(cure, null);
        String after = curingState(hero);
        exposeToLycanthropy(hero);
        return before + ">" + after + ">" + curingState(hero);
    }

    private static String curingState(Player hero) {
        return curingInventoryState(hero) + "/" + lycanthropyState(hero);
    }

    private static void anatomyGrowth(NWGameSpace game) throws ReflectiveOperationException {
        Player hero = bareViking(game);
        hero.setBody(new HumanBody(hero));
        hero.ToHit = 55;
        hero.Strength = 16;
        hero.Luck = 10;
        hero.Level = 1;
        hero.setAbility(AbilityID.Ab_BluntWeapon, 40);
        hero.setAbility(AbilityID.Ab_LongBow, 40);
        Item mace = give(hero, "Mace", 0);
        Item bow = give(hero, "LongBow", 2);
        Item arrow = give(hero, "Arrow", 3);
        NWCreature target = new NWCreature(game, null);
        target.setCLSID(GlobalVars.nwrBase.findEntryBySign("Rat").GUID);
        target.ArmorClass = 0;
        target.setAbility(AbilityID.Ab_Parry, 20);
        NWCreature fume = new NWCreature(game, null);
        fume.setCLSID(GlobalVars.nwrBase.findEntryBySign("WeirdFume").GUID);
        EffectExt ext = new EffectExt();
        ext.setParam(EffectParams.ep_Creature, hero);

        anatomyGrowthState("start", hero, target, mace, bow, arrow);
        // The first nextInt(8) is 2 at seed 6144 (fingers) and 3 at 12416 (eyes).
        growAnatomy(fume, ext, 6144, 6);
        anatomyGrowthState("sixteen-fingers", hero, target, mace, bow, arrow);
        growAnatomy(fume, ext, 6144, 1);
        anatomyGrowthState("two-eyes", hero, target, mace, bow, arrow);
        growAnatomy(fume, ext, 12416, 3);
        anatomyGrowthState("five-eyes", hero, target, mace, bow, arrow);
        growAnatomy(fume, ext, 12416, 1);
        anatomyGrowthState("six-eyes", hero, target, mace, bow, arrow);
        hero.addEffect(EffectID.eid_EyesMissing, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
        anatomyGrowthState("eyes-missing-effect", hero, target, mace, bow, arrow);
        for (int i = 0; i < hero.getBody().getPartsCount(); i++) {
            Bodypart part = hero.getBody().getPart(i);
            if (part.Type == BodypartType.bp_Eye.getValue())
                part.State = Bodypart.STATE_DESTROYED;
        }
        anatomyGrowthState("destroyed-eyes", hero, target, mace, bow, arrow);
    }

    private static void growAnatomy(NWCreature fume, EffectExt ext, int seed, int count)
            throws ReflectiveOperationException {
        Field randomEngine = jzrlib.utils.AuxUtils.class.getDeclaredField("RandomEngine");
        randomEngine.setAccessible(true);
        Object previous = randomEngine.get(null);
        int messages = GlobalVars.nwrWin.getMessageCount();
        try {
            for (int i = 0; i < count; i++) {
                randomEngine.set(null, new java.util.Random(seed));
                fume.useSkill(SkillID.Sk_WeirdFume_Acid, ext);
            }
        } finally {
            randomEngine.set(null, previous);
        }
        if (GlobalVars.nwrWin.getMessageCount() - messages != 2 * count)
            throw new IllegalStateException("Expected two messages per Weird Fume growth attack");
    }

    private static void anatomyGrowthState(String stage, Player hero, NWCreature target, Item mace, Item bow, Item arrow)
            throws ReflectiveOperationException {
        int fingers = 0, eyes = 0;
        for (int i = 0; i < hero.getBody().getPartsCount(); i++) {
            Bodypart part = hero.getBody().getPart(i);
            if (part.State != Bodypart.STATE_NORMAL) continue;
            if (part.Type == BodypartType.bp_Finger.getValue()) fingers++;
            if (part.Type == BodypartType.bp_Eye.getValue()) eyes++;
        }
        boolean hasEffect = hero.getEffects().findEffectByID(EffectID.eid_EyesMissing) != null;
        Method calc = NWCreature.class.getDeclaredMethod("calcAttackInfo", AttackKind.class, NWCreature.class,
                Item.class, Item.class);
        calc.setAccessible(true);
        Field score = calc.getReturnType().getDeclaredField("ToHit");
        score.setAccessible(true);
        int melee = score.getInt(calc.invoke(hero, AttackKind.akMelee, target, mace, null));
        int shoot = score.getInt(calc.invoke(hero, AttackKind.akShoot, target, bow, arrow));
        System.out.println("anatomy:growth:" + stage + "=" + fingers + "/" + eyes + "/" + hasEffect
                + "/" + target.ArmorClass + "/" + melee + "/" + shoot);
    }

    private static String anatomyCuring(NWGameSpace game, ItemState state) {
        Player hero = bareViking(game);
        hero.setHPMax(10);
        hero.HPCur = 9;
        for (EffectID id : new EffectID[] { EffectID.eid_Blindness, EffectID.eid_EyesMissing, EffectID.eid_LegsMissing }) {
            hero.addEffect(id, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
        }
        Item cure = give(hero, "Potion_Curing", 0);
        cure.State = state;
        String before = anatomyCuringState(hero);
        hero.useItem(cure, null);
        return before + ">" + anatomyCuringState(hero);
    }

    private static String anatomyCuringState(Player hero) {
        return curingInventoryState(hero) + "/" + hero.isBlindness()
                + "/" + (hero.getEffects().findEffectByID(EffectID.eid_EyesMissing) != null)
                + "/" + (hero.getEffects().findEffectByID(EffectID.eid_LegsMissing) != null)
                + "/" + hero.getMovements().contains(Movements.mkWalk);
    }

    private static String curingInventoryState(Player hero) {
        return hero.HPCur + "/" + carriedCount(hero, "Potion_Curing") + "/" + carriedCount(hero, "Vial");
    }

    private static void exposeToLycanthropy(Player hero) {
        hero.useEffect(EffectID.eid_Lycanthropy, null, InvokeMode.im_Use, null);
    }

    private static String lycanthropyState(Player hero) {
        Effect infection = hero.getEffects().findEffectByID(EffectID.eid_Lycanthropy);
        return hero.getAbility(AbilityID.Resist_Poison) + "/" + hero.hasAffect(EffectID.eid_Lycanthropy)
                + "/" + (infection == null ? "clear" : infection.Action);
    }

    private static String invulnerability(NWGameSpace game) {
        NWCreature target = new NWCreature(game, null);
        target.LayerID = GlobalVars.Layer_Midgard;
        target.getCurrentField().getTile(3, 3).Background = PlaceID.pid_Floor;
        target.setPos(3, 3);
        target.setCLSID(GlobalVars.nwrBase.findEntryBySign("Rat").GUID);
        target.setState(CreatureState.csAlive);
        MeleeProbe attacker = new MeleeProbe();
        attacker.setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
        attacker.ToHit = 50;
        attacker.Strength = 12;
        attacker.DBMin = attacker.DBMax = 20;

        Item firstPotion = give(target, "Potion_Invulnerability", 0);
        Item secondPotion = give(target, "Potion_Invulnerability", 0);
        java.util.StringJoiner trace = new java.util.StringJoiner(">");
        trace.add("start/" + protectionState(attacker, target));
        target.useItem(firstPotion, null);
        int first = invulnerabilityTurns(target);
        trace.add(durationRange(first) + "/" + protectionState(attacker, target));
        target.useItem(secondPotion, null);
        int total = invulnerabilityTurns(target);
        trace.add(durationRange(total - first) + "/" + protectionState(attacker, target));
        for (int turn = 1; turn < Math.min(total, 300); turn++) target.getEffects().execute();
        trace.add(invulnerabilityTurns(target) + "/" + protectionState(attacker, target));
        target.getEffects().execute();
        trace.add(invulnerabilityTurns(target) + "/" + protectionState(attacker, target));
        return trace.toString();
    }

    private static String hillGiantCrush(NWGameSpace game) {
        NWCreature target = new NWCreature(game, null);
        target.LayerID = GlobalVars.Layer_Midgard;
        target.getCurrentField().getTile(3, 3).Background = PlaceID.pid_Floor;
        target.setPos(3, 3);
        target.setCLSID(GlobalVars.cid_Viking);
        target.setState(CreatureState.csAlive);
        target.HPCur = target.HPMax = 100;
        MeleeProbe giant = new MeleeProbe();
        giant.setCLSID(GlobalVars.nwrBase.findEntryBySign("HillGiant").GUID);
        giant.ToHit = 50;
        giant.Strength = 12;
        giant.DBMin = giant.DBMax = 20;
        EffectID crush = EffectID.eid_Hillgiant_Crush;
        EffectExt ext = new EffectExt();
        ext.setParam(EffectParams.ep_Creature, target);

        int meleeBefore = giant.damageAgainst(target);
        EffectsFactory.e_MonsterSkill(crush, giant, null, ItemState.is_Normal, InvokeMode.im_ItSelf, ext);
        String unprotected = meleeBefore + "/" + crushRange(100 - target.HPCur);
        target.HPCur = 100;
        target.useItem(give(target, "Potion_Invulnerability", 0), null);
        int duration = invulnerabilityTurns(target);
        int meleeProtected = giant.damageAgainst(target);
        EffectsFactory.e_MonsterSkill(crush, giant, null, ItemState.is_Normal, InvokeMode.im_ItSelf, ext);
        return unprotected + ">" + meleeProtected + "/" + crushRange(100 - target.HPCur)
                + "/" + durationRange(duration) + "/" + (invulnerabilityTurns(target) == duration)
                + "/" + (target.getState() == CreatureState.csAlive);
    }

    private static String hillGiantSecondLife(NWGameSpace game) {
        NWCreature target = new NWCreature(game, null);
        target.setGlobalPos(GlobalVars.Layer_Midgard, 0, 3, true);
        target.getCurrentField().getTile(3, 3).Background = PlaceID.pid_Floor;
        target.setPos(3, 3);
        target.setCLSID(GlobalVars.cid_Viking);
        target.setState(CreatureState.csAlive);
        target.HPMax = 10;
        target.HPCur = 1;
        NWCreature giant = new NWCreature(game, null);
        giant.initEx(GlobalVars.nwrBase.findEntryBySign("HillGiant").GUID, true, false);
        EffectExt ext = new EffectExt();
        ext.setParam(EffectParams.ep_Creature, target);

        Item invulnerability = give(target, "Potion_Invulnerability", 0);
        Item secondLife = give(target, "Potion_SecondLife", 0);
        java.util.StringJoiner trace = new java.util.StringJoiner(">");
        trace.add(hillGiantSecondLifeState(target, 0));
        target.useItem(invulnerability, null);
        int duration = invulnerabilityTurns(target);
        trace.add(hillGiantSecondLifeState(target, 0));
        target.useItem(secondLife, null);
        trace.add(hillGiantSecondLifeState(target, duration));
        giant.useSkill(SkillID.Sk_Hillgiant_Crush, ext);
        trace.add(hillGiantSecondLifeState(target, duration));
        giant.useSkill(SkillID.Sk_Hillgiant_Crush, ext);
        trace.add(hillGiantSecondLifeState(target, duration));
        return trace.toString();
    }

    private static String hillGiantSecondLifeState(NWCreature target, int originalDuration) {
        int duration = invulnerabilityTurns(target);
        String protection = originalDuration > 0 && duration == originalDuration
                ? "same" : durationRange(duration);
        boolean immortal = target.getEffects().findEffectByID(EffectID.eid_Immortal) != null;
        int droppedVials = 0;
        NWField field = target.getCurrentField();
        for (int i = 0; i < field.getItems().getCount(); i++) {
            Item item = field.getItems().getItem(i);
            if (item.getEntry().Sign.equals("Vial") && item.getPosX() == target.getPosX()
                    && item.getPosY() == target.getPosY()) {
                droppedVials += item.Count;
            }
        }
        return target.getState().name().substring(2) + "/" + target.HPCur + "/" + protection
                + "/" + immortal + "/" + carriedCount(target, "Potion_Invulnerability")
                + "/" + carriedCount(target, "Potion_SecondLife") + "/" + carriedCount(target, "Vial")
                + "/" + droppedVials;
    }

    private static String crushRange(int damage) {
        return damage >= 4 && damage <= 32 ? "4-32" : Integer.toString(damage);
    }

    private static String adjacentSpace(NWGameSpace game) {
        Player hero = bareViking(game);
        NWField field = hero.getCurrentField();
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        field.getTile(3, 2).Background = PlaceID.pid_Space;
        Point voidTile = new Point(3, 2);
        String grounded = adjacentSpaceState(hero, field, voidTile);
        hero.setAbility(AbilityID.Ab_Levitation, 1);
        return grounded + ">" + adjacentSpaceState(hero, field, voidTile);
    }

    private static String adjacentSpaceState(Player hero, NWField field, Point voidTile) {
        Point step = hero.getStep(voidTile);
        return hero.hasMovement(Movements.mkFly) + "/" + hero.canMove(field, voidTile.X, voidTile.Y)
                + "/" + (step != null && step.equals(voidTile));
    }

    private static String phasing(NWGameSpace game) {
        int y = 8;
        NWField field = game.getField(GlobalVars.Layer_Midgard, 0, 1);
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        field.addTrap(8, y, PlaceID.pid_PhaseTrap, false);
        field.getTile(9, y).Background = PlaceID.pid_Rock;
        NWCreature viking = new NWCreature(game, null);
        viking.setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
        viking.setGlobalPos(GlobalVars.Layer_Midgard, 0, 1, true);
        viking.setPos(7, y);
        viking.setState(CreatureState.csAlive);
        viking.checkTile(true);
        try {
            Item potion = give(viking, "Potion_Phasing", 0);
            java.util.StringJoiner trace = new java.util.StringJoiner(">");
            trace.add(phasingState(viking, field, y));
            viking.moveTo(8, y);
            trace.add(phasingState(viking, field, y));
            viking.moveTo(7, y);
            trace.add(phasingState(viking, field, y));
            viking.useItem(potion, null);
            trace.add(phasingState(viking, field, y));
            viking.moveTo(9, y);
            trace.add(phasingState(viking, field, y));
            viking.moveTo(10, y);
            trace.add(phasingState(viking, field, y));
            Effect phase = viking.getEffects().findEffectByID(EffectID.eid_Phase);
            int duration = phase == null ? 0 : phase.Duration;
            for (int turn = 1; turn < Math.min(duration, 35); turn++) viking.getEffects().execute();
            trace.add(phasingState(viking, field, y));
            viking.getEffects().execute();
            viking.moveTo(11, y);
            trace.add(phasingState(viking, field, y));
            return trace.toString();
        } finally {
            viking.checkTile(false);
            viking.leaveField();
        }
    }

    private static String phasingState(NWCreature viking, NWField field, int y) {
        int x = viking.getPosX();
        boolean valid = viking.getState() == CreatureState.csAlive && viking.getCurrentField() == field
                && viking.getPosY() == y && x >= 7 && x <= 11;
        for (int col = 7; col <= 11; col++) {
            valid &= field.findCreature(col, y) == (col == x ? viking : null);
        }
        boolean phaseTrap = viking.getEffects().findEffectByID(EffectID.eid_PhaseTrap) != null;
        Effect phase = viking.getEffects().findEffectByID(EffectID.eid_Phase);
        int duration = phase == null ? 0 : phase.Duration;
        String turns = duration >= 11 && duration <= 35 ? "11-35" : Integer.toString(duration);
        return (valid ? Integer.toString(x) : "invalid") + "/" + phaseTrap + "/" + turns + "/"
                + viking.canMove(field, 9, y) + "/" + carriedCount(viking, "Potion_Phasing")
                + "/" + carriedCount(viking, "Vial");
    }

    // Observe the real item dispatch without reinitializing the player's body.
    private static String transformationPotionDispatch(NWGameSpace game) {
        Player hero = bareViking(game);
        Item potion = give(hero, "Potion_Transformation", 0);
        int vials = carriedCount(hero, "Vial");
        ArrayList<String> calls = new ArrayList<>();
        EffectProcRec effect = EffectsData.dbEffectProcs[EffectID.eid_Transformation.getValue()];
        IEffectProc previous = effect.Proc;
        effect.Proc = (id, target, source, state, mode, ext) -> calls.add(
                id + "/" + state + "/" + mode + "/" + (target == hero && source == potion)
                + "/" + (ext != null && ext.isValid()) + "/"
                + (ext == null ? "no-extension" :
                    ext.getParam(EffectParams.ep_MonsterID) == null ? "missing" : "present"));
        try {
            hero.useItem(potion, null);
        } finally {
            effect.Proc = previous;
        }
        return calls + "/" + carriedCount(hero, "Potion_Transformation") + "/" + (carriedCount(hero, "Vial") - vials);
    }

    private static String confusionExpiry(NWGameSpace game) {
        Player hero = bareViking(game);
        hero.addEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 2, "");
        String before = confusionState(hero);
        hero.getEffects().execute();
        String beforeExpiry = confusionState(hero);
        hero.getEffects().execute();
        return before + ">" + beforeExpiry + ">" + confusionState(hero);
    }

    private static String confusionState(Player hero) {
        Effect effect = hero.getEffects().findEffectByID(EffectID.eid_Confusion);
        return (effect == null ? "-" : Integer.toString(effect.Duration)) + ":" + hero.isConfused();
    }

    private static final int TILE_SEEN = 1;
    private static final int TILE_VISITED = 2;

    private static String cartography(NWGameSpace game, ItemState state) {
        String scrollSign = "Scroll_Cartography";
        NWField field = game.getField(GlobalVars.Layer_Midgard, 3, 1);
        NWField remote = game.getField(GlobalVars.Layer_Midgard, 4, 1);
        Player hero = bareViking(game);
        hero.setGlobalPos(GlobalVars.Layer_Midgard, 3, 1, true);
        hero.setPos(7, 8);
        try {
            field.Visited = true;
            remote.Visited = false;
            field.addTrap(60, 13, PlaceID.pid_ArrowTrap, false);
            field.getTile(60, 13).States = 0;
            field.addTrap(8, 8, PlaceID.pid_PhaseTrap, true);
            field.getTile(8, 8).States = TILE_SEEN | TILE_VISITED;
            field.getTile(65, 13).setFore(PlaceID.pid_StairsDown);
            field.getTile(65, 13).States = 0;
            remote.getTile(65, 13).setFore(PlaceID.pid_StairsDown);
            remote.getTile(65, 13).States = 0;
            Item scroll = give(hero, scrollSign, 0);
            scroll.State = state;
            String before = cartographyState(hero, field, remote, scrollSign);
            hero.useItem(scroll, null);
            return before + ">" + cartographyState(hero, field, remote, scrollSign);
        } finally {
            hero.leaveField();
        }
    }

    private static String cartographyState(Player hero, NWField field, NWField remote, String scrollSign) {
        return cartographyTile(field, 60, 13) + "/" + cartographyTile(field, 8, 8)
                + "/" + cartographyTile(field, 65, 13) + "/" + cartographyTile(remote, 65, 13)
                + "/" + field.Visited + "/" + remote.Visited
                + "/" + carriedCount(hero, scrollSign) + "/" + hero.Turn;
    }

    private static String cartographyTile(NWField field, int x, int y) {
        nwr.universe.NWTile tile = field.getTile(x, y);
        return tile.Foreground + ":" + (tile.hasState(TILE_VISITED) ? "V" : "-")
                + (tile.hasState(TILE_SEEN) ? "S" : "-")
                + (field.isTrap(x, y) && tile.Trap_Discovered ? "D" : "-");
    }

    private static String confusedTrapGeneration(NWGameSpace game) {
        String scrollSign = "Scroll_TrapGeneration";
        NWField field = game.getField(GlobalVars.Layer_Midgard, 1, 0);
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        field.addTrap(8, 8, PlaceID.pid_PhaseTrap, true);
        field.addTrap(75, 17, PlaceID.pid_ArrowTrap, false);
        field.getTile(9, 8).setFore(PlaceID.pid_SmallPit);
        field.getTile(10, 8).setFore(PlaceID.pid_StairsDown);
        field.getTile(11, 8).setFore(PlaceID.pid_WallN);
        Player hero = bareViking(game);
        hero.setGlobalPos(GlobalVars.Layer_Midgard, 1, 0, true);
        hero.setPos(7, 8);
        try {
            addEffects(hero, "Confusion");
            Item scroll = give(hero, scrollSign, 0);
            String before = trapGenerationState(hero, scrollSign);
            hero.useItem(scroll, null);
            return before + ">" + trapGenerationState(hero, scrollSign);
        } finally {
            hero.leaveField();
        }
    }

    private static String trapGenerationState(Player hero, String scrollSign) {
        NWField field = hero.getCurrentField();
        return trapGenerationTile(field, 8, 8) + "/" + trapGenerationTile(field, 75, 17) + "/"
                + trapGenerationTile(field, 9, 8) + "/" + trapGenerationTile(field, 10, 8) + "/"
                + trapGenerationTile(field, 11, 8) + "/" + hero.isConfused() + "/"
                + carriedCount(hero, scrollSign) + "/" + hero.Turn;
    }

    private static String trapGenerationTile(NWField field, int x, int y) {
        return field.getTile(x, y).Foreground + ":" + field.isTrap(x, y);
    }

    private static String grynrLastPit(NWGameSpace game, String scenario) throws ReflectiveOperationException {
        final String scrollSign = "Scroll_TrapGeneration", eyeSign = "Amulet_SertrudEye";
        final int pitX = 26, pitY = 7;
        NWField field = game.getField(GlobalVars.Layer_GrynrHalls, 0, 0);
        if (field.LandID != GlobalVars.Land_GrynrHalls)
            throw new IllegalStateException("Expected Grynr Halls");
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        field.getTile(pitX, pitY).setFore(PlaceID.pid_SmallPit);
        Player hero = bareViking(game);
        hero.setGlobalPos(GlobalVars.Layer_GrynrHalls, 0, 0, true);
        hero.setPos(27, 8);
        try {
            Item eye = give(hero, eyeSign, 0);
            java.util.StringJoiner trace = new java.util.StringJoiner(">");
            trace.add(grynrPitState(hero, pitX, pitY, scrollSign, eyeSign));
            if (!scenario.equals("surviving")) {
                Item scroll = give(hero, scrollSign, 0);
                Field randomEngine = jzrlib.utils.AuxUtils.class.getDeclaredField("RandomEngine");
                randomEngine.setAccessible(true);
                Object previous = randomEngine.get(null);
                try {
                    randomEngine.set(null, new java.util.Random(96));
                    hero.useItem(scroll, null);
                } finally {
                    randomEngine.set(null, previous);
                }
                trace.add(grynrPitState(hero, pitX, pitY, scrollSign, eyeSign));
            }
            if (scenario.equals("cleared")) {
                addEffects(hero, "Confusion");
                hero.useItem(give(hero, scrollSign, 0), null);
                trace.add(grynrPitState(hero, pitX, pitY, scrollSign, eyeSign));
            }
            hero.setPos(pitX, pitY);
            hero.dropItem(eye);
            trace.add(grynrPitState(hero, pitX, pitY, scrollSign, eyeSign));
            return trace.toString();
        } finally {
            hero.leaveField();
            field.getItems().clear();
        }
    }

    private static String grynrPitState(Player hero, int x, int y, String scrollSign, String eyeSign) {
        NWField field = hero.getCurrentField();
        int pits = 0;
        for (int ty = 0; ty < nwr.core.StaticData.FieldHeight; ty++) {
            for (int tx = 0; tx < nwr.core.StaticData.FieldWidth; tx++) {
                if (field.getTile(tx, ty).getForeBase() == PlaceID.pid_SmallPit) pits++;
            }
        }
        boolean discovered = field.isTrap(x, y) && field.getTile(x, y).Trap_Discovered;
        return trapGenerationTile(field, x, y) + ":" + discovered + "/" + pits + "/" + carriedCount(hero, scrollSign)
                + ":" + carriedCount(hero, eyeSign) + "/" + grynrItemTile(field, GlobalVars.iid_Amulet_SertrudEye)
                + "/" + grynrItemTile(field, GlobalVars.iid_Mjollnir);
    }

    private static String grynrItemTile(NWField field, int id) {
        Item item = (Item)field.getItems().findByCLSID(id);
        return item == null ? "-" : item.getPosX() + "," + item.getPosY();
    }

    private static void throwBoundary(NWGameSpace game, String sign, int range, int minDamage, int maxDamage, int y)
            throws ReflectiveOperationException {
        NWField field = game.getField(GlobalVars.Layer_Midgard, 1, 1);
        field.fillBackground(PlaceID.pid_Floor);
        field.fillForeground(PlaceID.pid_Undefined);
        String atLimit = throwAtDistance(game, field, sign, range, range, minDamage, maxDamage, y);
        String beyond = throwAtDistance(game, field, sign, range, range + 1, minDamage, maxDamage, y + 1);
        System.out.println("throw:range:" + sign + "=" + atLimit + ">" + beyond);
    }

    private static String throwAtDistance(NWGameSpace game, NWField field, String sign, int range, int distance,
                                          int minDamage, int maxDamage, int y) throws ReflectiveOperationException {
        int startX = 5;
        NWCreature viking = new NWCreature(game, null);
        viking.setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
        viking.setGlobalPos(GlobalVars.Layer_Midgard, 1, 1, true);
        viking.setPos(startX, y);
        viking.setState(CreatureState.csAlive);
        viking.Strength = 34;
        viking.Luck = 10;
        viking.Level = 1;
        viking.checkTile(true);

        NWCreature rat = new NWCreature(game, null);
        rat.setCLSID(GlobalVars.nwrBase.findEntryBySign("Rat").GUID);
        rat.setGlobalPos(GlobalVars.Layer_Midgard, 1, 1, true);
        rat.setPos(startX + distance, y);
        rat.setState(CreatureState.csAlive);
        rat.HPCur = rat.HPMax = 30;
        rat.checkTile(true);
        try {
            Item weapon = give(viking, sign, 0);
            weapon.Count = 2;
            int floorItems = field.getItems().getCount();
            int turn = viking.Turn;
            // Pin the local hit and breakage rolls without changing subsequent probes' RNG.
            Field randomEngine = jzrlib.utils.AuxUtils.class.getDeclaredField("RandomEngine");
            randomEngine.setAccessible(true);
            Object previous = randomEngine.get(null);
            try {
                randomEngine.set(null, new java.util.Random(59));
                viking.shootTo(rat, weapon);
            } finally {
                randomEngine.set(null, previous);
            }

            int damage = 30 - rat.HPCur;
            String damageTrace = damage >= minDamage && damage <= maxDamage
                    ? minDamage + "-" + maxDamage : Integer.toString(damage);
            Item landed = (Item)field.findItem(startX + range, y);
            int addedItems = field.getItems().getCount() - floorItems;
            boolean landedAtLimit = addedItems == 1 && landed != null
                    && landed.getEntry().Sign.equals(sign) && landed.Count == 1;
            return carriedCount(viking, sign) + "/" + (rat.LastAttacker == viking) + "/" + damageTrace
                    + "/" + landedAtLimit + "/" + (viking.Turn == turn);
        } finally {
            rat.checkTile(false);
            rat.leaveField();
            viking.checkTile(false);
            viking.leaveField();
        }
    }

    private static String quickeningPair(NWGameSpace game) {
        Player hero = bareViking(game);
        hero.setBody(new HumanBody(hero));
        hero.setSatiety((short)1000);
        Item worn = give(hero, "Amulet_Quickening", 0);
        Item spare = give(hero, "Amulet_Quickening", 0);
        int baseline = hero.getSpeed();
        hero.wearItem(worn);
        int boost = hero.getSpeed() - baseline;
        java.util.StringJoiner trace = new java.util.StringJoiner(">");
        for (int turn = 1; turn <= 301; turn++) {
            hero.doTurn();
            if (turn < 299) continue;
            int index = hero.getEffects().EffectBySource(worn);
            Effect source = index < 0 ? null : hero.getEffects().getItem(index);
            boolean pair = worn.getInUse() && !spare.getInUse() && worn.Owner == hero && spare.Owner == hero
                    && spare.getEntry().Sign.equals("Amulet_Quickening") && hero.getEffects().EffectBySource(spare) < 0;
            boolean boosted = boost >= 3 && boost <= 10 && source != null && source.Magnitude == boost
                    && source.getCLSID() == EffectID.eid_Speedup.getValue() && hero.getSpeed() == baseline + boost;
            trace.add(hero.Turn + "/" + worn.getEntry().Sign + "/" + pair + "/"
                    + (boosted ? "boost" : source == null && hero.getSpeed() == baseline ? "base" : "invalid"));
        }
        hero.removeItem(worn);
        return trace + ">" + (!worn.getInUse() && hero.getSpeed() == baseline && hero.getEffects().EffectBySource(worn) < 0);
    }

    private static String drinkSpeed(NWGameSpace game) {
        Player hero = bareViking(game);
        hero.setBody(new HumanBody(hero));
        Item potion = give(hero, "Potion_Speed", 0);
        Item amulet = give(hero, "Amulet_Quickening", 0);
        int baseline = hero.getSpeed();
        java.util.StringJoiner trace = new java.util.StringJoiner(">");
        trace.add(drinkSpeedState(hero, amulet, baseline));
        hero.useItem(potion, null);
        trace.add(drinkSpeedState(hero, amulet, baseline));
        Effect timed = hero.getEffects().findEffectByID(EffectID.eid_Speedup);
        int duration = timed == null ? 0 : timed.Duration;
        hero.wearItem(amulet);
        trace.add(drinkSpeedState(hero, amulet, baseline));
        int wornBoost = hero.getSpeed() - baseline - (timed == null ? 0 : timed.Magnitude);
        for (int turn = 1; turn < Math.min(duration, 50); turn++) hero.getEffects().execute();
        trace.add(drinkSpeedState(hero, amulet, baseline));
        hero.getEffects().execute();
        trace.add(drinkSpeedState(hero, amulet, baseline) + "/" + (hero.getSpeed() - baseline == wornBoost));
        hero.removeItem(amulet);
        trace.add(drinkSpeedState(hero, amulet, baseline));
        return trace.toString();
    }

    private static String drinkSpeedState(Player hero, Item amulet, int baseline) {
        Effect timed = hero.getEffects().findEffectByID(EffectID.eid_Speedup);
        if (timed != null && timed.Source != null) timed = null;
        int index = hero.getEffects().EffectBySource(amulet);
        Effect worn = index < 0 ? null : hero.getEffects().getItem(index);
        int duration = timed == null ? 0 : timed.Duration;
        int temporaryBoost = timed == null ? 0 : timed.Magnitude;
        int wornBoost = worn == null ? 0 : worn.Magnitude;
        String turns = duration >= 30 && duration <= 50 && temporaryBoost >= 3 && temporaryBoost <= 10
                ? "30-50" : Integer.toString(duration);
        boolean wornSpeedup = worn != null && worn.getCLSID() == EffectID.eid_Speedup.getValue()
                && worn.Duration == 0 && wornBoost >= 3 && wornBoost <= 10;
        return carriedCount(hero, "Potion_Speed") + "/" + carriedCount(hero, "Vial") + "/" + turns
                + "/" + amulet.getInUse() + "/" + wornSpeedup + "/" + hero.getEffects().getCount()
                + "/" + (hero.getSpeed() - baseline == temporaryBoost + wornBoost);
    }

    private static int invulnerabilityTurns(NWCreature target) {
        Effect effect = target.getEffects().findEffectByID(EffectID.eid_Invulnerable);
        return effect == null ? 0 : effect.Duration;
    }

    private static String durationRange(int turns) {
        return turns >= 100 && turns <= 150 ? "100-150" : Integer.toString(turns);
    }

    private static String protectionState(MeleeProbe attacker, NWCreature target) {
        return attacker.damageAgainst(target) + "/" + carriedCount(target, "Potion_Invulnerability")
                + "/" + carriedCount(target, "Vial") + "/" + target.getEffects().getCount();
    }

    private static String wish(NWGameSpace game, boolean exhaust, String... answers) {
        Player hero = game.getPlayer();
        NWField field = game.getField(GlobalVars.Layer_Midgard, 0, 0);
        field.getTile(2, 2).Background = PlaceID.pid_Floor;
        hero.setGlobalPos(GlobalVars.Layer_Midgard, 0, 0, true);
        hero.setPos(2, 2);
        hero.setCLSID(GlobalVars.cid_Viking);
        hero.setState(CreatureState.csAlive);
        Item wand = give(hero, "Wand_Wishing", answers.length);
        wand.setIdentified(false);
        java.util.StringJoiner trace = new java.util.StringJoiner(">");
        trace.add(wishState(hero));
        for (String answer : answers) {
            hero.useItem(wand, null);
            trace.add(wishState(hero));
            GlobalVars.nwrWin.answer(answer);
            trace.add(wishState(hero));
        }
        if (exhaust) {
            hero.useItem(wand, null);
            trace.add(wishState(hero));
        }
        hero.getItems().clear();
        return trace.toString();
    }

    private static String wishState(Player hero) {
        Item wand = hero.findItem("Wand_Wishing");
        ArrayList<String> awards = new ArrayList<>();
        for (int i = 0; i < hero.getItems().getCount(); i++) {
            Item item = hero.getItems().getItem(i);
            if (item != wand) awards.add(item.getEntry().Sign + ":" + item.Count);
        }
        Collections.sort(awards);
        String charges = wand == null ? "gone/-" : wand.Bonus + "/" + wand.getIdentified();
        return charges + "/" + GlobalVars.nwrWin.hasInput() + "/"
                + (awards.isEmpty() ? "-" : String.join(",", awards));
    }

    private static int carriedCount(NWCreature creature, String sign) {
        int count = 0;
        for (int i = 0; i < creature.getItems().getCount(); i++) {
            Item item = creature.getItems().getItem(i);
            if (item.getEntry().Sign.equals(sign)) count += item.Count;
        }
        return count;
    }

    // Stop at the first transfer request, before any world or map callbacks.
    private static final class TransferRequest extends RuntimeException {
        TransferRequest(String trace) { super(trace); }
    }

    private static final class TravelProbe extends NWCreature {
        TravelProbe() { super(null, null); }

        @Override public boolean isPlayer() { return true; }

        @Override public void transferTo(int layer, int fx, int fy, int px, int py, jzrlib.core.Rect area,
                                         boolean obligatory, boolean controlled) {
            throw new TransferRequest(layer + "/" + fx + "/" + fy + "/" + px + "/" + py
                    + "/" + (obligatory ? 1 : 0) + "/" + (controlled ? 1 : 0));
        }
    }

    private static void travel(String scenario, String sign, String origin, ItemState state, boolean confused) {
        TravelProbe reader = new TravelProbe();
        reader.LayerID = GlobalVars.nwrBase.findEntryBySign(origin).GUID;
        if (confused) addEffects(reader, "Confusion");
        Item scroll = give(reader, sign, 0);
        scroll.State = state;
        EffectID id = scroll.getEntry().Effects[0].EffID;
        try {
            EffectsData.dbEffectProcs[id.getValue()].Proc.invoke(id, reader, scroll, state, InvokeMode.im_Use, null);
        } catch (TransferRequest request) {
            System.out.println("travel:" + scenario + "=" + id + "/" + request.getMessage());
            return;
        }
        throw new IllegalStateException("No travel request for " + scenario);
    }

    private static Item give(NWCreature c, String sign, int bonus) {
        Item item = new Item(null, null);
        item.setCLSID(GlobalVars.nwrBase.findEntryBySign(sign).GUID);
        item.State = ItemState.is_Normal;
        item.setIdentified(true);
        item.Bonus = bonus;
        item.Count = 1;
        c.addItem(item);
        return item;
    }

    private static String recharge(String scenario, int charges) {
        NWCreature c = new NWCreature(null, null);
        c.setCLSID(GlobalVars.nwrBase.findEntryBySign("Sage").GUID);
        addEffects(c, scenario);
        Item wand = give(c, "Wand_Wishing", charges);
        Item fire = give(c, "Wand_Fire", 3);
        Item whip = give(c, "BarbedWhip", 4);
        Item flute = give(c, "WoodenFlute", 5);
        Item arrow = give(c, "Arrow", 6);
        useTargetedScroll(c, "Scroll_Recharging", EffectID.eid_Recharging, wand);
        return wand.Bonus + "/" + fire.Bonus + "/" + whip.Bonus + "/" + flute.Bonus + "/" + arrow.Bonus;
    }

    private static void rechargeUse(NWCreature c, String scenario, String targetSign, int charges,
                                    boolean confused, ItemState... states) {
        NWMainWindow window = GlobalVars.nwrWin;
        give(c, "Wand_Wishing", charges);
        give(c, "Wand_Fire", 3);
        give(c, "Arrow", 6).Count = 7;
        if (confused) addEffects(c, "Confusion");
        try {
            java.util.StringJoiner trace = new java.util.StringJoiner(",");
            for (ItemState state : states) {
                Item scroll = give(c, "Scroll_Recharging", 0);
                scroll.State = state;
                String before = rechargeInventory(c);
                c.useItem(scroll, null);
                TargetObj request = window.takeTarget();
                if (request == null || request.Source != scroll || request.EffID != EffectID.eid_Recharging
                        || request.InvMode != InvokeMode.im_Use || request.Ext.isValid()
                        || !request.Ext.isRequire(EffectParams.ep_Item))
                    throw new IllegalStateException("Expected an unanswered Recharging item request");
                String pending = rechargeInventory(c);
                int messages = window.getMessageCount();
                request.Ext.setParam(EffectParams.ep_Item, c.findItem(targetSign));
                c.useEffect(request.EffID, request.Source, request.InvMode, request.Ext);
                request.dispose();
                if (window.takeTarget() != null || window.getMessageCount() != messages + 1)
                    throw new IllegalStateException("Expected one Recharging message after the answer");
                trace.add(state + ":" + before + ">" + pending + ">" + rechargeInventory(c));
            }
            System.out.println("recharge-use:" + scenario + "=" + trace);
        } finally {
            if (confused) c.getEffects().remove(c.getEffects().findEffectByID(EffectID.eid_Confusion));
            c.getItems().clear();
        }
    }

    private static String rechargeInventory(NWCreature c) {
        Item scroll = c.findItem("Scroll_Recharging");
        Item arrow = c.findItem("Arrow");
        return (scroll == null ? 0 : scroll.Count) + "/" + c.findItem("Wand_Wishing").Bonus
                + "/" + c.findItem("Wand_Fire").Bonus + "/" + arrow.Bonus + "/" + arrow.Count;
    }

    private static void useTargetedScroll(NWCreature c, String sign, EffectID expected, Item item) {
        Item scroll = give(c, sign, 0);
        EffectID id = scroll.getEntry().Effects[0].EffID;
        RefObject<EffectExt> ref = new RefObject<>();
        boolean ready = Effect.initParams(id, c, scroll, InvokeMode.im_Use, ref);
        EffectExt ext = ref.argValue;
        if (id != expected || ready || !ext.isRequire(EffectParams.ep_Item))
            throw new IllegalStateException("Expected " + sign + " to request an item");
        ext.setParam(EffectParams.ep_Item, item);
        if (!ext.isValid()) throw new IllegalStateException("Missing " + sign + " parameters");
        EffectsData.dbEffectProcs[id.getValue()].Proc.invoke(id, c, scroll, scroll.State, InvokeMode.im_Use, ext);
    }

    // attackTo checks this predicate before hit chance and damage.
    private static void aspenth(String scenario, String sign, String scroll, EffectID effect)
            throws ReflectiveOperationException {
        NWCreature viking = new NWCreature(null, null);
        viking.setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
        Item weapon = give(viking, sign, 0);
        if (scroll != null) useTargetedScroll(viking, scroll, effect, weapon);

        NWCreature aspenth = new NWCreature(null, null);
        aspenth.setCLSID(GlobalVars.nwrBase.findEntryBySign("Aspenth").GUID);
        NWCreature rat = new NWCreature(null, null);
        rat.setCLSID(GlobalVars.nwrBase.findEntryBySign("Rat").GUID);
        Method canBeDefeated = NWCreature.class.getDeclaredMethod(
                "canBeDefeated", NWCreature.class, Item.class, Item.class);
        canBeDefeated.setAccessible(true);
        boolean magic = weapon.getEntry().Flags.contains(ItemFlags.if_MagicWeapon);
        String bonus = weapon.Bonus > 0 ? "positive" : Integer.toString(weapon.Bonus);
        System.out.println("aspenth:" + scenario + "=" + weapon.getEntry().Sign + "/" + weapon.State
                + "/" + bonus + "/" + magic
                + "/" + canBeDefeated.invoke(viking, aspenth, weapon, null)
                + "/" + canBeDefeated.invoke(viking, rat, weapon, null));
    }

    // Follow the database effect through the player's parameter check. Stop before use.
    private static String target(String sign, int music) {
        NWCreature c = new NWCreature(null, null);
        c.setAbility(AbilityID.Ab_MusicalAcuity, music);
        Item item = new Item(null, null);
        item.setCLSID(GlobalVars.nwrBase.findEntryBySign(sign).GUID);
        item.State = ItemState.is_Normal;
        EffectID id = item.getEntry().Effects[0].EffID;
        RefObject<EffectExt> ref = new RefObject<>();
        boolean ready = Effect.initParams(id, c, item, InvokeMode.im_Use, ref);
        EffectExt ext = ref.argValue;
        String result = ready ? "ready" : "wait";
        if (ext.isRequire(EffectParams.ep_Land)) {
            result += "/land";
            ext.setParam(EffectParams.ep_Land, GlobalVars.nwrBase.findEntryBySign("Land_Valhalla").GUID);
        }
        if (ext.isRequire(EffectParams.ep_Direction)) {
            result += "/direction";
            ext.setParam(EffectParams.ep_Direction, Directions.dtWest);
        }
        return id + "/" + result + (ext.isValid() ? "/ok" : "/missing");
    }

    private static String resistanceTrace(String scenario) {
        NWCreature c = new NWCreature(null, null);
        if (scenario.equals("mixed-ray")) c.setAbility(AbilityID.Resist_Ray, 1);
        boolean duplicate = scenario.equals("double-heat");
        if (duplicate) c.setAbility(AbilityID.Resist_Heat, 1);
        AbilityID first = AbilityID.Resist_Heat;
        AbilityID second = duplicate ? first : AbilityID.Resist_Cold;
        java.util.StringJoiner trace = new java.util.StringJoiner(",");
        trace.add(resistance(c));
        changeAbility(c, first, InvokeMode.im_UseBegin);
        trace.add(resistance(c));
        changeAbility(c, second, InvokeMode.im_UseBegin);
        trace.add(resistance(c));
        changeAbility(c, first, InvokeMode.im_UseEnd);
        trace.add(resistance(c));
        changeAbility(c, second, InvokeMode.im_UseEnd);
        trace.add(resistance(c));
        return trace.toString();
    }

    // Pass a typed AbilityID directly. Java v0.11 item dispatch supplies an Integer.
    private static void changeAbility(NWCreature c, AbilityID ability, InvokeMode mode) {
        EffectExt ext = new EffectExt();
        ext.setParam(EffectParams.ep_ItemExt, ability);
        EffectsFactory.e_ChangeAbility(EffectID.eid_ChangeAbility, c, null, ItemState.is_Normal, mode, ext);
    }

    private static String resistance(NWCreature c) {
        return c.getAbility(AbilityID.Resist_Heat) + "/" + c.getAbility(AbilityID.Resist_Cold)
                + "/" + (c.hasAffect(EffectID.eid_FireTrap) ? "F" : "-")
                + (c.hasAffect(EffectID.eid_FrostTrap) ? "C" : "-")
                + (c.hasAffect(EffectID.eid_Fire) ? "F" : "-")
                + (c.hasAffect(EffectID.eid_Ice) ? "C" : "-");
    }

    private static final class MeleeProbe extends NWCreature {
        MeleeProbe() {
            super(null, null);
        }

        int damageAgainst(NWCreature target) {
            return calcAttackInfo(AttackKind.akMelee, target, null, null).Damage;
        }

        String trace(String scenario) {
            setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
            ToHit = 50;
            DBMin = DBMax = 20;
            addEffects(this, scenario);
            NWCreature target = new NWCreature(null, null);
            target.setCLSID(GlobalVars.nwrBase.findEntryBySign("Rat").GUID);
            target.ArmorClass = 0;
            java.util.StringJoiner trace = new java.util.StringJoiner(",");
            for (int strength : new int[] { 17, 18, 19, 28, 29 }) {
                Strength = strength;
                AttackInfo info = calcAttackInfo(AttackKind.akMelee, target, null, null);
                trace.add(info.ToHit + "/" + info.Damage);
            }
            return trace.toString();
        }
    }

    private static final class ShootingProbe extends NWCreature {
        ShootingProbe() {
            super(null, null);
        }

        private Item stock(String sign, int count) {
            Item item = new Item(null, null);
            item.setCLSID(GlobalVars.nwrBase.findEntryBySign(sign).GUID);
            item.State = ItemState.is_Normal;
            item.Bonus = 0;
            item.Count = (short)count;
            addItem(item);
            return item;
        }

        private String supply(Item bow) {
            return getAmmoCount(bow) + "/" + getWeaponRange(bow) + "/" + getWeaponDamage(bow);
        }

        String trace(String role, String sign) {
            setCLSID(GlobalVars.nwrBase.findEntryBySign(role).GUID);
            boolean trained = role.equals("Woodsman");
            Strength = trained ? 16 : 14;
            Luck = 10;
            Level = 1;
            setAbility(AbilityID.Ab_LongBow, trained ? 50 : 0);
            setAbility(AbilityID.Ab_CrossBow, trained ? 30 : 0);
            NWCreature target = new NWCreature(null, null);
            target.setCLSID(GlobalVars.nwrBase.findEntryBySign("WeirdFume").GUID);
            target.ArmorClass = 20;
            Item bow = stock(sign, 1);
            stock("Arrow", 16);
            String result = supply(bow);
            stock("Bolt", 9);
            result += "," + supply(bow);
            Item ammo = getWeaponAmmo(bow);
            ammo.getSeveral(ammo.Count - 1);
            result += "," + supply(bow);
            // Damage rolls are independent. Compare only the hit score of a visible target.
            result += "," + ammo.getEntry().Sign + "/" + calcAttackInfo(AttackKind.akShoot, target, bow, ammo).ToHit;
            bow.Bonus = 2;
            result += "/" + calcAttackInfo(AttackKind.akShoot, target, bow, ammo).ToHit;
            ammo.Bonus = 3;
            result += "/" + calcAttackInfo(AttackKind.akShoot, target, bow, ammo).ToHit;
            deleteItem(ammo);
            return result + "," + supply(bow);
        }
    }

    private static void loadDatabase() {
        jzrlib.utils.Logger.init(System.getProperty("nwr.dbLog"));
        ResourceManager.load();
        GlobalVars.nwrBase = new NWDatabase();
        GlobalVars.nwrBase.LoadXML("RDatabase.xml");
    }

    private static String wellTrace(int swimming) {
        NWField field = new NWField(null, null, new Point());
        field.getTile(1, 1).Background = PlaceID.pid_Floor;
        field.getTile(2, 1).Background = PlaceID.pid_Water;
        field.getTile(3, 1).Background = PlaceID.pid_Rock;
        NWCreature c = new NWCreature(null, null);
        c.setCLSID(GlobalVars.nwrBase.findEntryBySign("Viking").GUID);
        c.setAbility(AbilityID.Ab_Swimming, swimming);
        java.util.StringJoiner trace = new java.util.StringJoiner(",");
        trace.add(movement(c, field));
        addEffects(c, "Phase");
        trace.add(movement(c, field));
        addEffects(c, "Sail");
        trace.add(movement(c, field));
        c.getEffects().remove(c.getEffects().findEffectByID(EffectID.eid_Phase));
        trace.add(movement(c, field));
        c.getEffects().remove(c.getEffects().findEffectByID(EffectID.eid_Sail));
        trace.add(movement(c, field));
        return trace.toString();
    }

    private static String movement(NWCreature c, NWField field) {
        return (c.canMove(field, 1, 1) ? "F" : "-") + (c.canMove(field, 2, 1) ? "W" : "-")
                + (c.canMove(field, 3, 1) ? "R" : "-") + "/" + c.getSpeed();
    }

    private static void tradePrices() {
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
