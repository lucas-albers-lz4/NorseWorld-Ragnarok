using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using BSLib;
using NWR.Creatures;
using NWR.Creatures.Brain;
using NWR.Database;
using NWR.Effects;
using NWR.Game;
using NWR.Game.Types;
using NWR.Items;
using NWR.Tests.Guide;
using NWR.Tests.Integration;
using NWR.Universe;
using ZRLib.Core;
using ZRLib.Map;

namespace NWR.Tests.Integration.Scenarios
{
    /// <summary>
    /// Differential checks vs Java v0.11 (#18) cover DB/RGF, turn eligibility, speed, recovery, shop prices, movement, phasing, trap generation, melee, shooting, resistance, targeting, travel requests, recharging, wishing, weapon eligibility against Aspenth, Second Life, alchemy, dragon meals, lycanthropy, Invulnerability, Hastening, Displacement and Temple captive decisions.
    /// The remaining gameplay snapshots run only on C#.
    /// </summary>
    public static class DifferentialScenarios
    {
        public static void AbDiff(string repoRoot)
        {
            string javaDir = Path.Combine(repoRoot, "nwr-dist-v0.11.0-win");
            string jar = Path.Combine(javaDir, "Ragnarok.jar");
            if (!File.Exists(jar)) {
                throw new InvalidOperationException(
                    "Java dist missing at " + javaDir + ". Run ./dev_info/fetch-java-dist.sh");
            }

            var checks = new List<DiffCheck>();
            CompareLanguageFiles(repoRoot, javaDir, checks);
            string javaReference;
            using (var game = HarnessBootstrap.Init(repoRoot)) {
                javaReference = CompareJavaReference(repoRoot, game, checks);
                RunCsharpOps(repoRoot, game, checks);
            }
            if (javaReference != null) {
                foreach (string sign in new[] { "Ring_Ashes", "Ring_Famine", "Ring_Draining" }) {
                    using (var game = HarnessBootstrap.Init(repoRoot)) {
                        CompareRingWaits(javaReference, game, checks, sign);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                }
                foreach (bool cave in new[] { true, false }) {
                    using (var game = HarnessBootstrap.Init(repoRoot)) {
                        CompareDisruption(javaReference, game, checks, cave);
                        LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
                    }
                }
            }

            string reportDir = Path.Combine(repoRoot, "dev_info", "fixtures", "ab");
            Directory.CreateDirectory(reportDir);
            string reportPath = Path.Combine(reportDir, "differential-report.json");
            WriteReport(reportPath, checks);

            int failed = 0;
            for (int i = 0; i < checks.Count; i++) {
                if (!checks[i].Ok) {
                    failed++;
                    Console.WriteLine("  FAIL " + checks[i].Name + ": " + checks[i].Detail);
                } else {
                    Console.WriteLine("  OK   " + checks[i].Name + (string.IsNullOrEmpty(checks[i].Detail) ? "" : " — " + checks[i].Detail));
                }
            }
            Console.WriteLine("wrote " + reportPath + " checks=" + checks.Count + " failed=" + failed);
            if (failed > 0) {
                throw new InvalidOperationException("ab-diff: " + failed + " check(s) failed");
            }
        }

        private static void CompareLanguageFiles(string repoRoot, string javaDir, List<DiffCheck> checks)
        {
            // DBs + dialog scripts must match. UI text XML may drift in the C# tree — record as known diff.
            string[] critical = { "en_db.xml", "ru_db.xml", "ru_dlg_oldman.xml", "langs.xml" };
            string[] soft = { "en_texts.xml", "ru_texts.xml" };

            for (int i = 0; i < critical.Length; i++) {
                CompareOneLang(repoRoot, javaDir, critical[i], true, checks);
            }
            for (int i = 0; i < soft.Length; i++) {
                CompareOneLang(repoRoot, javaDir, soft[i], false, checks);
            }
        }

        private static void CompareOneLang(string repoRoot, string javaDir, string name, bool critical, List<DiffCheck> checks)
        {
            string csPath = Path.Combine(repoRoot, "languages", name);
            string javaPath = Path.Combine(javaDir, "languages", name);
            if (!File.Exists(csPath) || !File.Exists(javaPath)) {
                checks.Add(DiffCheck.Fail("lang:" + name, "missing cs or java file"));
                return;
            }
            string csHash = Sha256Hex(File.ReadAllBytes(csPath));
            string javaHash = Sha256Hex(File.ReadAllBytes(javaPath));
            long csLen = new FileInfo(csPath).Length;
            long javaLen = new FileInfo(javaPath).Length;
            if (csHash == javaHash) {
                checks.Add(DiffCheck.Pass("lang:" + name, "sha256 match " + csHash.Substring(0, 12)));
                return;
            }
            string detail = "sha256 cs=" + csHash.Substring(0, 12) + " java=" + javaHash.Substring(0, 12) +
                " bytes " + csLen + "/" + javaLen;
            // #136, #125 and #145 update the soul trapping, draining and orb descriptions.
            // #175 translates Russian layer labels, hero statistics and item descriptions.
            // Pin both files so any other edit fails comparison.
            if ((name == "en_db.xml" &&
                csHash == "230b3b9c727e07e8ed81c5e27e37d03d8fdeaecd8c7f08f54615be02aa4f1311" &&
                javaHash == "22d82990a1ac10aea53cd06dbdebe1dbed3b962acc00d25c63e40dc76b631e91") ||
                (name == "ru_db.xml" &&
                csHash == "359a6f288422ebb694fde13de55b9625414e8162625f12ed37dbe0701981b306" &&
                javaHash == "36f78e0ffa9e9c664991f68186639edf958ac066d20ba31a4cc508671eb5ad16")) {
                checks.Add(DiffCheck.Pass("lang:" + name,
                    "KNOWN_DIFF " + detail + " (soul trapping #136, draining #125 and imprisonment #145)" +
                    (name == "ru_db.xml" ? " (Russian resource translations #175)" : "")));
            } else if (name == "ru_dlg_oldman.xml" &&
                csHash == "b1e6f1cb2747bba7efc81191e3572fa995139e75b3acd24d18210128322929f0" &&
                javaHash == "bdc6c4dc572977107c18d3280af1fd232ab78b7361ebffddc9cddd148056e8c3") {
                checks.Add(DiffCheck.Pass("lang:" + name,
                    "KNOWN_DIFF " + detail + " (Oldman forest clearance dialogue, #141)"));
            } else if (critical) {
                checks.Add(DiffCheck.Fail("lang:" + name, detail));
            } else {
                checks.Add(DiffCheck.Pass("lang:" + name,
                    "KNOWN_DIFF " + detail + " (UI strings; see ab-test-java-vs-cs.txt)"));
            }
        }

        private static string CompareJavaReference(string repoRoot, NWGameSpace game, List<DiffCheck> checks)
        {
            string script = Path.Combine(repoRoot, "dev_info", "ab-java-constants.sh");
            if (!File.Exists(script)) {
                checks.Add(DiffCheck.Fail("java-constants", "missing " + script));
                return null;
            }

            string[] turnCases = { "none", "Speedup", "Paralysis", "Sleep", "Stoning", "CaughtInNet", "Speedup,Sleep" };
            var psi = new ProcessStartInfo {
                FileName = script,
                Arguments = string.Join(" ", turnCases),
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            string stdout;
            string stderr;
            int exit;
            using (Process p = Process.Start(psi)) {
                stdout = p.StandardOutput.ReadToEnd();
                stderr = p.StandardError.ReadToEnd();
                p.WaitForExit(60000);
                exit = p.ExitCode;
            }
            if (exit != 0) {
                checks.Add(DiffCheck.Fail("java-constants", "exit " + exit + " " + stderr.Trim()));
                return null;
            }

            int release = ParseIntKV(stdout, "Release");
            int revision = ParseIntKV(stdout, "Revision");
            string rgp = ParseStrKV(stdout, "RGP");
            string rgt = ParseStrKV(stdout, "RGT");

            FileVersion csVer = NWGameSpace.RGF_Version;
            if (release == csVer.Release && revision == csVer.Revision) {
                checks.Add(DiffCheck.Pass("rgf-version", "Java+C# " + release + "." + revision));
            } else {
                checks.Add(DiffCheck.Fail("rgf-version",
                    "Java " + release + "." + revision + " vs C# " + csVer.Release + "." + csVer.Revision));
            }

            string csRgp = new string(NWGameSpace.RGP_Sign);
            string csRgt = new string(NWGameSpace.RGT_Sign);
            if (rgp == csRgp && rgt == csRgt) {
                checks.Add(DiffCheck.Pass("save-signs", "RGP/RGT match"));
            } else {
                checks.Add(DiffCheck.Fail("save-signs", "Java " + rgp + "/" + rgt + " vs C# " + csRgp + "/" + csRgt));
            }

            foreach (string scenario in turnCases) {
                string key = "has-turn:" + scenario;
                bool java = bool.Parse(ParseStrKV(stdout, key));
                bool cs = HasTurn(scenario);
                checks.Add(java == cs
                    ? DiffCheck.Pass(key, "Java+C# " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
            }

            foreach (string scenario in new[] { "timed", "equipped", "both" }) {
                string key = "speed:" + scenario;
                string java = ParseStrKV(stdout, key);
                string cs = SpeedTrace(scenario != "timed", scenario != "equipped");
                checks.Add(java == cs
                    ? DiffCheck.Pass(key, "Java+C# " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
            }

            foreach (string scenario in new[] { "none", "Regeneration", "Regeneration,Withered" }) {
                string key = "recovery:" + scenario;
                string java = ParseStrKV(stdout, key);
                using (var creature = new RecoveryProbe()) {
                    string cs = creature.Trace(scenario);
                    checks.Add(java == cs
                        ? DiffCheck.Pass(key, "Java+C# HP/MP " + java)
                        : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
                }
            }

            using (var trader = new NWCreature(null, null)) {
                trader.CLSID = GlobalVars.cid_Merchant;
                trader.IsTrader = true;
                CompareQuote(stdout, checks, trader, "LeatherArmor", 1, 0);
                CompareQuote(stdout, checks, trader, "Arrow", 7, 0);
                CompareQuote(stdout, checks, trader, "Wand_Wishing", 1, 0);
                CompareQuote(stdout, checks, trader, "Wand_Wishing", 1, 2);
            }

            foreach (int swimming in new[] { 0, 1 }) {
                string key = "well:swimming:" + swimming;
                string java = ParseStrKV(stdout, key);
                string cs = WellTrace(swimming);
                checks.Add(java == cs
                    ? DiffCheck.Pass(key, "Java+C# floor, water, rock / speed " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
            }

            foreach (string scenario in new[] { "none", "Phase" }) {
                string key = "melee:" + scenario;
                string java = ParseStrKV(stdout, key);
                using (var attacker = new MeleeProbe()) {
                    string cs = attacker.Trace(scenario);
                    checks.Add(java == cs
                        ? DiffCheck.Pass(key, "Java+C# ToHit/damage " + java)
                        : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
                }
            }

            const string ruxiconKey = "ruxicon:contact";
            string javaContact = ParseStrKV(stdout, ruxiconKey);
            string csContact = RuxiconContact(game, "Mace") + ">" + RuxiconContact(game, "SilverSword")
                + ">" + RuxiconContact(game, null);
            const string contactAndArmor = "true/8/true/";
            string wornContact = contactAndArmor + "1:true:2:is_Normal,1:true:3:is_Normal,1:true:4:is_Normal,1:false:5:is_Normal/true";
            string looseContact = contactAndArmor + "1:false:2:is_Normal,1:false:3:is_Normal,1:false:4:is_Normal,1:false:5:is_Normal/true";
            string swordContact = contactAndArmor + "1:true:2:is_Normal,1:true:3:is_Normal,1:false:4:is_Normal,1:true:5:is_Normal/true";
            string expectedContact = wornContact + ">" + swordContact + ">" + looseContact;
            checks.Add(javaContact == csContact && csContact == expectedContact
                ? DiffCheck.Pass(ruxiconKey, "Java+C# hit/HP loss/armor and gear stability " + csContact)
                : DiffCheck.Fail(ruxiconKey, "Java " + javaContact + " vs C# " + csContact + ", expected " + expectedContact));

            foreach (string role in new[] { "Alchemist", "Woodsman" }) {
                foreach (string bow in new[] { "LongBow", "CrossBow" }) {
                    string key = "shoot:" + role + ":" + bow;
                    string java = ParseStrKV(stdout, key);
                    using (var shooter = new ShootingProbe()) {
                        string cs = shooter.Trace(role, bow);
                        checks.Add(java == cs
                            ? DiffCheck.Pass(key, "Java+C# count/range/damage, ammo/ToHit " + java)
                            : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
                    }
                }
            }

            foreach (string scenario in new[] { "mixed", "mixed-ray", "double-heat" }) {
                string key = "resist:" + scenario;
                string java = ParseStrKV(stdout, key);
                string cs = ResistanceTrace(scenario);
                checks.Add(java == cs
                    ? DiffCheck.Pass(key, "Java+C# heat/cold/traps+rays " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
            }

            foreach (string sign in new[] { "Ocarina", "GlassOcarina", "Skidbladnir", "Scroll_Traveling" }) {
                string key = "target:" + sign;
                string java = ParseStrKV(stdout, key);
                string cs = Target(sign, 0) + "," + Target(sign, 1);
                checks.Add(java == cs
                    ? DiffCheck.Pass(key, "Java+C# Musical Acuity 0,1 " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
            }

            // Keep the random-layer branch deterministic without comparing RNGs.
            var layers = GlobalVars.dbLayers;
            try {
                GlobalVars.dbLayers = new IntList { GlobalVars.Layer_Asgard };
                CompareTravel(stdout, checks, "normal", "Scroll_Traveling", "Layer_Caves2", ItemState.is_Normal, false);
                CompareTravel(stdout, checks, "cursed", "Scroll_Traveling", "Layer_Caves2", ItemState.is_Cursed, false);
                CompareTravel(stdout, checks, "blessed", "Scroll_Traveling", "Layer_Caves2", ItemState.is_Blessed, false);
                CompareTravel(stdout, checks, "confused", "Scroll_Traveling", "Layer_Caves2", ItemState.is_Normal, true);
                CompareTravel(stdout, checks, "blessed-confused", "Scroll_Traveling", "Layer_Caves2", ItemState.is_Blessed, true);
                CompareTravel(stdout, checks, "to-bazaar", "Scroll_Transport", "Layer_GodsFortress", ItemState.is_Normal, false);
                CompareTravel(stdout, checks, "to-village", "Scroll_Transport", "Layer_Caves3", ItemState.is_Normal, false);
            } finally {
                GlobalVars.dbLayers = layers;
            }

            foreach (string scenario in new[] { "empty", "charged", "confused" }) {
                string key = "recharge:" + scenario;
                string java = ParseStrKV(stdout, key);
                string cs = Recharge(scenario == "confused" ? "Confusion" : "none", scenario == "empty" ? 0 : 2);
                checks.Add(java == cs
                    ? DiffCheck.Pass(key, "Java+C# wishing/fire/whip/flute/arrow " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
            }
            CompareRechargeUse(stdout, game.Player, checks, "blessed-arrow", "Arrow", 2, false,
                "is_Blessed:1/2/3/6/7>0/2/3/6/7>0/2/3/6/7", ItemState.is_Blessed);
            CompareRechargeUse(stdout, game.Player, checks, "cursed-arrow", "Arrow", 2, false,
                "is_Cursed:1/2/3/6/7>0/2/3/6/7>0/2/3/6/7", ItemState.is_Cursed);
            CompareRechargeUse(stdout, game.Player, checks, "blessed-confused-arrow", "Arrow", 2, true,
                "is_Blessed:1/2/3/6/7>0/2/3/6/7>0/0/0/6/7", ItemState.is_Blessed);
            CompareRechargeUse(stdout, game.Player, checks, "repeated-wishing", "Wand_Wishing", 14, false,
                "is_Normal:1/14/3/6/7>0/14/3/6/7>0/15/3/6/7," +
                "is_Blessed:1/15/3/6/7>0/15/3/6/7>0/16/3/6/7," +
                "is_Cursed:1/16/3/6/7>0/16/3/6/7>0/17/3/6/7",
                ItemState.is_Normal, ItemState.is_Blessed, ItemState.is_Cursed);

            CompareAspenth(stdout, checks, "mace", "Mace", null, EffectID.eid_None,
                "Mace/is_Normal/0/false/false/true");
            CompareAspenth(stdout, checks, "blessed-mace", "Mace", "Scroll_Blessing", EffectID.eid_Blessing,
                "Mace/is_Blessed/0/false/false/true");
            CompareAspenth(stdout, checks, "enchanted-mace", "Mace", "Scroll_Enchantment", EffectID.eid_Enchantment,
                "Mace/is_Normal/positive/false/false/true");
            CompareAspenth(stdout, checks, "runesword", "Runesword", null, EffectID.eid_None,
                "Runesword/is_Normal/0/true/true/true");
            CompareAspenth(stdout, checks, "demonbane", "DemonBane", null, EffectID.eid_None,
                "DemonBane/is_Normal/0/true/true/true");
            CompareTransformationPotionDispatch(stdout, game, checks);
            CompareSecondLife(stdout, game, checks);
            CompareAlchemy(stdout, game, checks, 0);
            CompareAlchemy(stdout, game, checks, 1);
            CompareDragonMeals(stdout, game, checks);
            CompareDragonRingMeals(stdout, game, checks);
            CompareImmunityRing(stdout, game, checks);
            ComparePoisonResistance(stdout, game, checks);
            CompareCuring(stdout, game, checks, ItemState.is_Normal, "ea_RandomTurn");
            CompareCuring(stdout, game, checks, ItemState.is_Blessed, "clear");
            CompareAnatomyCuring(stdout, game, checks, ItemState.is_Normal, "false/true/true/false");
            CompareAnatomyCuring(stdout, game, checks, ItemState.is_Blessed, "false/false/false/true");
            CompareAnatomyGrowth(stdout, game, checks);
            CompareConfusionExpiry(stdout, game, checks);
            CompareInvulnerability(stdout, game, checks);
            CompareHillGiantCrush(stdout, game, checks);
            CompareHillGiantSecondLife(stdout, game, checks);
            CompareAdjacentSpace(stdout, game, checks);
            ComparePhasing(stdout, game, checks);
            CompareConfusedTrapGeneration(stdout, game, checks);
            CompareCartography(stdout, game, checks, ItemState.is_Normal, "61:V--/60:VSD/45:V--/45:---/true");
            CompareCartography(stdout, game, checks, ItemState.is_Blessed, "61:V-D/60:VSD/45:V--/45:---/true");
            CompareCartography(stdout, game, checks, ItemState.is_Cursed, "61:---/60:-SD/45:---/45:---/false");
            CompareGrynrLastPit(stdout, game, checks);
            CompareQuickeningPair(stdout, game, checks);
            CompareDrinkingSpeed(stdout, game, checks);
            CompareThrowBoundary(stdout, game, checks, "FlintKnife", 24, 4, 8, 8);
            CompareThrowBoundary(stdout, game, checks, "CrudeSpear", 22, 8, 11, 10);
            CompareWishing(stdout, game, checks);
            CompareHaste(stdout, game, checks, "ally", Alignment.am_Lawful_Good, Reaction.Ally, 0);
            CompareHaste(stdout, game, checks, "hostile", Alignment.am_Lawful_Evil, Reaction.Hostile, 0);
            CompareHaste(stdout, game, checks, "resistant-hostile", Alignment.am_Lawful_Evil, Reaction.Hostile, 100);
            CompareDisplacement(stdout, game, checks);
            CompareTemple(stdout, game, checks, "sacrifice-all", "SSS",
                "start/0/0/0/0>sacrificed/0/0/0/0>sacrificed/0/0/0/0>sacrificed/0/0/1/1", deliver: true);
            CompareTemple(stdout, game, checks, "release-all", "RRR",
                "start/0/0/0/0>recruited/1/1/0/0>recruited/1/1/0/0>recruited/1/1/0/0");
            CompareTemple(stdout, game, checks, "release-last", "SSR",
                "start/0/0/0/0>sacrificed/0/0/0/0>sacrificed/0/0/0/0>recruited/1/1/0/0");
            CompareTemple(stdout, game, checks, "release-first-then-kill", "RSSK",
                "start/0/0/0/0>recruited/1/1/0/0>sacrificed/1/1/0/0>sacrificed/1/1/0/0>dropped/0/0/1/0");
            CompareTemple(stdout, game, checks, "release-last-then-kill", "SSRK",
                "start/0/0/0/0>sacrificed/0/0/0/0>sacrificed/0/0/0/0>recruited/1/1/0/0>dropped/0/0/1/0");
            CompareTemple(stdout, game, checks, "kill-then-sacrifice", "RKSS",
                "start/0/0/0/0>recruited/1/1/0/0>dropped/0/0/1/0>sacrificed/0/0/1/0>sacrificed/0/0/1/0");
            CompareTemple(stdout, game, checks, "kill-then-release", "RKSR",
                "start/0/0/0/0>recruited/1/1/0/0>dropped/0/0/1/0>sacrificed/0/0/1/0>recruited/0/0/1/0");

            CompareStarterWands(stdout, game, checks, "Conjurer", 2, 3);
            CompareStarterWands(stdout, game, checks, "Sage", 3, 5);

            CompareCaveHoleUp(stdout, game, checks);
            CompareSwitchBodies(stdout, game, checks);

            // Gjall initializes the active player. Use that player for the last check.
            CompareGjallTimeStop(stdout, game, checks);
            CompareInteriorStep(stdout, game, checks);
            return stdout;
        }

        // #116 isolates the trader step from both the credit purchase and the
        // inventory refresh. Stage two closed doors before each interior step.
        private static void CompareInteriorStep(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            int layer = GlobalVars.Layer_Midgard;
            var field = game.GetField(layer, 2, 2);
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            var hero = game.Player;
            hero.LeaveField();
            hero.SetGlobalPos(layer, 2, 2, true);
            hero.SetPos(23, 12);
            var seller = game.AddCreatureEx(layer, 2, 2, 22, 12, GlobalVars.cid_Merchant);
            seller.IsTrader = true;
            var shop = new Building(game, field) { Holder = seller };
            shop.SetArea(20, 10, 24, 14);
            field.Features.Add(shop);
            var east = shop.AddDoor(24, 12, 4, DoorState.Opened);
            var west = shop.AddDoor(20, 11, 3, DoorState.Opened);
            field.GetTile(24, 12).Foreground = PlaceID.pid_DoorE;
            field.GetTile(20, 11).Foreground = PlaceID.pid_DoorW;
            hero.AddDebt(seller.Name, 300);
            var trace = new List<string>();
            foreach (int x in new[] { 21, 22 }) {
                shop.SwitchDoors(DoorState.Closed);
                ((TraderBrain)seller.Brain).StepTo(x, 12);
                trace.Add(seller.PosX + "/" + hero.GetDebt(seller.Name) + "/" + (int)east.State + "/" + (int)west.State
                    + "/" + hero.CanMove(field, 24, 12) + "/" + hero.CanMove(field, 20, 11));
                if (x == 21) hero.SubDebt(seller.Name, 300);
            }
            const string key = "shop:interior";
            const string paid = ">22/0/1/1/true/true";
            string java = ParseStrKV(stdout, key);
            string cs = string.Join(">", trace).ToLowerInvariant();
            checks.Add(java == "21/300/1/1/true/true" + paid && cs == "21/300/0/0/false/false" + paid
                ? DiffCheck.Pass(key, "KNOWN_DIFF #116 Only Java reopens both exits while owed. Java " + java + " vs C# " + cs)
                : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
        }

        private static void CompareAlchemy(string stdout, NWGameSpace game, List<DiffCheck> checks, int skill)
        {
            string key = "alchemy:repeat:" + skill;
            string java = ParseStrKV(stdout, key);
            string cs;
            using (var hero = BareViking(game)) {
                hero.SetSkill(SkillID.Sk_Alchemy, skill);
                Item vial = Give(hero, "Vial", 0);
                Item cure = Give(hero, "Potion_Curing", 0);
                cure.State = ItemState.is_Blessed;
                Item restore = Give(hero, "Potion_RestoreMagic", 0);
                restore.State = ItemState.is_Cursed;
                Item spare = Give(hero, "RedMushroom", 0);
                Item first = MixAlchemy(hero, spare, cure, restore);
                cs = hero.GetSkill(SkillID.Sk_Alchemy) + "/" + (first == vial ? 1 : 0) + "/"
                    + AlchemyInventory(hero, vial, cure, restore, spare);

                Item water = Give(hero, "Potion_DrinkingWater", 0);
                water.State = ItemState.is_Blessed;
                Item mushroom = Give(hero, "GreenMushroom", 0);
                // Java v0.11's earlier corpse recipes dereference the selected corpse.
                Item corpse = GiveCorpse(game, hero, "Rat");
                Item second = MixAlchemy(hero, corpse, water, mushroom, spare);
                cs += ">" + hero.GetSkill(SkillID.Sk_Alchemy) + "/" + (second == cure ? 1 : 0) + "/"
                    + AlchemyInventory(hero, vial, cure, restore, water, mushroom, corpse, spare);
            }

            string expected = skill + "/1/4/Potion_Rejuvenation,Vial,Vial,RedMushroom>"
                + skill + "/1/6/Potion_Rejuvenation,Potion_Endurance,Vial,Vial,-,DeadBody,RedMushroom";
            checks.Add(java == expected && cs == expected
                ? DiffCheck.Pass(key, "Java+C# skill/product identity/inventory " + cs)
                : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
        }

        private static Item MixAlchemy(Player hero, params Item[] selected)
        {
            using (var ingredients = new EntityList<Item>(null)) {
                foreach (Item item in selected) ingredients.Add(item);
                try {
                    return hero.Craft.Alchemy(ingredients);
                } finally {
                    foreach (Item item in selected) ingredients.Extract(item);
                }
            }
        }

        private static string AlchemyInventory(Player hero, params Item[] items)
        {
            var trace = new List<string>();
            foreach (Item item in items) {
                trace.Add(hero.Items.IndexOf(item) < 0 ? "-"
                    : item.Entry.Sign + (item.State == ItemState.is_Normal && item.Count == 1 ? "" : "!"));
            }
            return hero.Items.Count + "/" + string.Join(",", trace);
        }

        private static void CompareStarterWands(string stdout, NWGameSpace game, List<DiffCheck> checks,
                                                string role, int minCount, int maxCount)
        {
            string key = "starter-wands:" + role;
            string java = ParseStrKV(stdout, key);
            string[] javaWands = java.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            bool javaEmpty = Array.TrueForAll(javaWands, wand => wand.EndsWith(":0", StringComparison.Ordinal));

            var csWands = new List<string>();
            bool csCharged = true;
            using (new SeededEngine(97))
            using (var hero = new Player(game, null)) {
                hero.InitEx(GlobalVars.nwrDB.FindEntryBySign(role).GUID, true, false);
                for (int i = 0; i < hero.Items.Count; i++) {
                    Item wand = hero.Items[i];
                    if (wand.Kind != ItemKind.ik_Wand || wand.Entry.Meta) continue;
                    var range = wand.Entry.BonusRange;
                    csCharged &= wand.Bonus > 0 && wand.Bonus >= range.Min && wand.Bonus <= range.Max;
                    csWands.Add(wand.Entry.Sign + ":" + wand.Bonus + "[" + range.Min + "-" + range.Max + "]");
                }
            }

            string detail = "Java " + java + " vs C# " + string.Join(",", csWands);
            bool validCounts = javaWands.Length >= minCount && javaWands.Length <= maxCount
                && csWands.Count >= minCount && csWands.Count <= maxCount;
            checks.Add(validCounts && javaEmpty && csCharged
                ? DiffCheck.Pass(key, "KNOWN_DIFF random starter wand charges, " + detail)
                : DiffCheck.Fail(key, detail + ", expected " + minCount + "-" + maxCount
                    + " wands per kit with zero charges in Java and positive in-range charges in C#"));
        }

        private static void CompareTemple(string stdout, NWGameSpace game, List<DiffCheck> checks,
                                          string scenario, string choices, string expected, bool deliver = false)
        {
            string key = "temple:" + scenario;
            string java = ParseStrKV(stdout, key);
            int layer = GlobalVars.Layer_Svartalfheim3;
            NWField field = game.GetField(layer, 1, 2);
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            Player hero = game.Player;
            hero.CLSID = GlobalVars.nwrDB.FindEntryBySign("Viking").GUID;
            hero.SetGlobalPos(layer, 1, 2, true);
            hero.SetPos(10, 10);
            hero.State = CreatureState.Alive;
            int[] ids = { GlobalVars.cid_Agnar, GlobalVars.cid_Haddingr, GlobalVars.cid_Ketill };
            try {
                NWCreature[] captives = {
                    game.AddCreatureEx(layer, 1, 2, 9, 10, ids[0]),
                    game.AddCreatureEx(layer, 1, 2, 10, 9, ids[1]),
                    game.AddCreatureEx(layer, 1, 2, 11, 10, ids[2])
                };

                var trace = new List<string> { "start/" + TempleSpears(field, hero) };
                int nextCaptive = 0;
                foreach (char action in choices) {
                    string outcome;
                    if (action == 'K') {
                        NWCreature vidur = game.FindCreature(GlobalVars.cid_Vidur);
                        if (vidur == null || vidur.State != CreatureState.Alive) {
                            throw new InvalidOperationException("Expected living Vidur before applying death");
                        }
                        ExtPoint tile = vidur.Location;
                        vidur.Death("Vidur probe", null);
                        var spear = (Item)field.Items.FindByCLSID(GlobalVars.iid_Gungnir);
                        outcome = vidur.State == CreatureState.Dead && spear != null
                            && spear.Location.Equals(tile) ? "dropped" : "invalid-death";
                    } else {
                        int id = ids[nextCaptive];
                        NWCreature captive = captives[nextCaptive++];
                        if (captive == null || captive.State != CreatureState.Alive || captive.CLSID != id
                            || field.FindCreature(captive.PosX, captive.PosY) != captive) {
                            throw new InvalidOperationException("Expected an original living Temple captive");
                        }
                        if (action == 'S') {
                            outcome = captive.SacrificeVictim() && captive.State == CreatureState.Dead
                                && game.GetVolatileState(id) == VolatileState.Destroyed ? "sacrificed" : "invalid-sacrifice";
                        } else {
                            outcome = captive.FreeVictim() && captive.State == CreatureState.Alive
                                && captive.CLSID == GlobalVars.cid_Norseman && captive.Mercenary
                                && game.FindCreature(id) == null ? "recruited" : "invalid-release";
                        }
                    }
                    trace.Add(outcome + "/" + TempleSpears(field, hero));
                }

                string cs = string.Join(">", trace);
                checks.Add(java == cs && cs == expected
                    ? DiffCheck.Pass(key, "Java+C# outcome/living Vidur/carried spears/floor spears/at hero " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
                if (deliver) {
                    CompareTempleHandIn(stdout, game, field, hero, checks);
                }
            } finally {
                hero.CheckTile(false);
                hero.LeaveField();
                hero.ClearMercenaries();
                for (int i = 0; i < field.Creatures.Count; i++) {
                    field.Creatures[i].CheckTile(false);
                }
                field.Clear();
                foreach (int id in ids) {
                    game.SetVolatileState(id, VolatileState.None);
                }
                game.SetVolatileState(GlobalVars.cid_Vidur, VolatileState.None);
                game.SetVolatileState(GlobalVars.cid_Odin, VolatileState.None);
                hero.Items.Clear();
            }
        }

        private static void CompareTempleHandIn(string stdout, NWGameSpace game, NWField field, Player hero,
                                                List<DiffCheck> checks)
        {
            const string key = "temple:odin-hand-in";
            const string expected = "None>Founded/true>None/true>Founded/true>Completed/true>Completed/true";
            int id = GlobalVars.iid_Gungnir, odinId = GlobalVars.cid_Odin;
            NWCreature odin = game.AddCreatureEx(GlobalVars.Layer_Svartalfheim3, 1, 2, 10, 11, odinId);
            if (odin == null || field.FindCreature(10, 11) != odin) {
                throw new InvalidOperationException("Expected Odin beside the hero");
            }
            var spear = (Item)field.Items.FindByCLSID(id);
            if (spear == null || !spear.Location.Equals(hero.Location)) {
                throw new InvalidOperationException("Expected sacrificial Gungnir at the hero's feet");
            }

            QuestItemState before = game.CheckQuestItem(id, odinId);
            hero.PickupItem(spear);
            QuestItemState pickedUp = game.CheckQuestItem(id, odinId);
            bool heroReceived = hero.Items.FindByCLSID(id) == spear && field.Items.FindByCLSID(id) == null;
            MethodInfo defaultAction = typeof(NWCreature).GetMethod("DoDefaultAction", BindingFlags.Instance | BindingFlags.NonPublic);
            Item bag = Give(hero, "RedBag", 0);
            if (!hero.PutInBag(bag, spear))
                throw new InvalidOperationException("Expected Gungnir to fit in the Red Bag");
            defaultAction.Invoke(odin, null);
            QuestItemState packed = game.CheckQuestItem(id, odinId);
            bool retained = bag.Contents.FindByCLSID(id) == spear && spear.Owner == bag
                && hero.Items.FindByCLSID(id) == null && odin.Items.FindByCLSID(id) == null;
            if (!hero.TakeFromBag(bag, spear))
                throw new InvalidOperationException("Expected to unpack Gungnir");
            QuestItemState unpacked = game.CheckQuestItem(id, odinId);
            bool exposed = hero.Items.FindByCLSID(id) == spear && spear.Owner == hero
                && bag.Contents.FindByCLSID(id) == null;
            defaultAction.Invoke(odin, null);
            QuestItemState delivered = game.CheckQuestItem(id, odinId);
            bool odinReceived = odin.Items.FindByCLSID(id) == spear && spear.Owner == odin && hero.Items.FindByCLSID(id) == null;
            defaultAction.Invoke(odin, null);
            QuestItemState repeated = game.CheckQuestItem(id, odinId);
            int spears = 0;
            for (int i = 0; i < odin.Items.Count; i++) {
                Item item = odin.Items[i];
                if (item.CLSID == id) spears += item.Count;
            }
            bool stable = spears == 1 && odin.Items.FindByCLSID(id) == spear && spear.Owner == odin
                && hero.Items.FindByCLSID(id) == null && field.Items.FindByCLSID(id) == null;
            string cs = before + ">" + pickedUp + "/" + heroReceived.ToString().ToLowerInvariant()
                + ">" + packed + "/" + retained.ToString().ToLowerInvariant()
                + ">" + unpacked + "/" + exposed.ToString().ToLowerInvariant()
                + ">" + delivered + "/" + odinReceived.ToString().ToLowerInvariant()
                + ">" + repeated + "/" + stable.ToString().ToLowerInvariant();
            string java = ParseStrKV(stdout, key);
            checks.Add(java == cs && cs == expected
                ? DiffCheck.Pass(key, "Java+C# packed, unpacked, delivered and repeated same spear " + java)
                : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
        }

        private static string TempleSpears(NWField field, Player hero)
        {
            int living = 0, carried = 0, ground = 0, atHero = 0;
            for (int i = 0; i < field.Creatures.Count; i++) {
                NWCreature creature = field.Creatures[i];
                if (creature.CLSID == GlobalVars.cid_Vidur && creature.State == CreatureState.Alive) {
                    living++;
                    var spear = (Item)creature.Items.FindByCLSID(GlobalVars.iid_Gungnir);
                    if (spear != null) carried += spear.Count;
                }
            }
            for (int i = 0; i < field.Items.Count; i++) {
                Item item = field.Items[i];
                if (item.CLSID == GlobalVars.iid_Gungnir) {
                    ground += item.Count;
                    if (item.Location.Equals(hero.Location)) atHero += item.Count;
                }
            }
            return living + "/" + carried + "/" + ground + "/" + atHero;
        }

        private static void CompareHaste(string stdout, NWGameSpace game, List<DiffCheck> checks, string scenario,
                                         Alignment alignment, Reaction reaction, int resistance)
        {
            string key = "haste:" + scenario;
            string inactive = "/" + reaction + "/none/0/0";
            string applied = resistance == 0 ? "/" + reaction + "/30-50/3-10/0" : inactive;
            string prefix = "1" + inactive + ">0" + inactive + ">0" + applied + ">0";
            string javaLastTick = resistance == 0 ? "/" + reaction + "/1/1/0" : inactive;
            string csLastTick = resistance == 0 ? "/" + reaction + "/1/0/0" : inactive;
            string expectedJava = prefix + javaLastTick + ">0" + inactive;
            string expectedCs = prefix + csLastTick + ">0" + inactive;
            string java = ParseStrKV(stdout, key);

            var field = game.GetField(GlobalVars.Layer_Midgard, 0, 2);
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            var caster = game.Player;
            caster.CLSID = GlobalVars.cid_Viking;
            Alignment originalAlignment = caster.Alignment;
            caster.Alignment = Alignment.am_Lawful_Good;
            caster.SetGlobalPos(GlobalVars.Layer_Midgard, 0, 2, true);
            caster.SetPos(10, 10);
            ((NWTile)field.GetTile(10, 10)).CreaturePtr = caster;

            using (var target = new NWCreature(game, null)) {
                target.CLSID = GlobalVars.nwrDB.FindEntryBySign("Guardsman").GUID;
                target.Alignment = alignment;
                target.SetAbility(AbilityID.Resist_HasteningRay, resistance);
                target.SetGlobalPos(GlobalVars.Layer_Midgard, 0, 2, true);
                target.SetPos(11, 10);
                target.State = CreatureState.Alive;
                target.CheckTile(true);

                Item wand = Give(caster, "Wand_Hastening", 1);
                int casterSpeed = caster.Speed;
                int targetSpeed = target.Speed;
                var host = (TestHost)GlobalVars.nwrHost;
                try {
                    var trace = new List<string> { HasteState(caster, casterSpeed, target, targetSpeed, wand) };
                    caster.UseItem(wand, null);
                    var request = host.PendingTarget;
                    if (request == null || request.Source != wand || request.EffID != EffectID.eid_Hastening
                        || request.InvMode != InvokeMode.im_Use || request.Ext.Valid
                        || !request.Ext.IsRequire(EffectParams.ep_Creature)) {
                        checks.Add(DiffCheck.Fail(key, "Expected an unanswered C# Hastening creature request"));
                        return;
                    }
                    trace.Add(HasteState(caster, casterSpeed, target, targetSpeed, wand));
                    host.AnswerCreatureTarget((NWCreature)field.FindCreature(11, 10));
                    if (host.PendingTarget != null) {
                        checks.Add(DiffCheck.Fail(key, "C# Hastening requested a second target"));
                        return;
                    }
                    trace.Add(HasteState(caster, casterSpeed, target, targetSpeed, wand));

                    Effect speedup = target.Effects.FindEffectByID(EffectID.eid_Speedup);
                    int duration = speedup == null ? 0 : speedup.Duration;
                    for (int turn = 1; turn < Math.Min(duration, 50); turn++) target.Effects.Execute();
                    trace.Add(HasteState(caster, casterSpeed, target, targetSpeed, wand));
                    target.Effects.Execute();
                    trace.Add(HasteState(caster, casterSpeed, target, targetSpeed, wand));
                    string cs = string.Join(">", trace);
                    string detail = resistance == 0
                        ? "KNOWN_DIFF final tick speed rounding, Java " + java + " vs C# " + cs
                        : "Java+C# charges/reaction/duration/target and caster speed changes " + java;
                    checks.Add(java == expectedJava && cs == expectedCs
                        ? DiffCheck.Pass(key, detail)
                        : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs
                            + ", expected Java " + expectedJava + " vs C# " + expectedCs));
                } finally {
                    host.CancelTarget();
                    target.CheckTile(false);
                    target.LeaveField();
                    caster.CheckTile(false);
                    caster.LeaveField();
                    caster.Alignment = originalAlignment;
                    caster.Items.Remove(wand);
                }
            }
        }

        private static string HasteState(Player caster, int casterSpeed, NWCreature target, int targetSpeed, Item wand)
        {
            string charges = caster.FindItem("Wand_Hastening") == wand ? wand.Bonus.ToString(CultureInfo.InvariantCulture) : "missing";
            Effect speedup = target.Effects.FindEffectByID(EffectID.eid_Speedup);
            string turns = "none";
            int delta = target.Speed - targetSpeed;
            string boost = delta.ToString(CultureInfo.InvariantCulture);
            if (speedup != null) {
                turns = speedup.Duration >= 30 && speedup.Duration <= 50 ? "30-50" : speedup.Duration.ToString(CultureInfo.InvariantCulture);
                if (delta != speedup.Magnitude) boost = delta + "!=" + speedup.Magnitude;
                else if (delta >= 3 && delta <= 10) boost = "3-10";
            }
            return charges + "/" + caster.GetReaction(target) + "/" + turns + "/" + boost + "/" + (caster.Speed - casterSpeed);
        }

        private static void CompareDisplacement(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "displacement:gymir";
            const string expected = "1/mountain/true/true/Alive/300/100/true>"
                + "0/mountain/true/true/Alive/300/100/true>0/floor/true/true/Alive/300/100/true";
            string java = ParseStrKV(stdout, key);
            var caster = game.Player;
            var host = (TestHost)GlobalVars.nwrHost;
            var field = game.GetField(GlobalVars.Layer_Midgard, 5, 5);
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            field.GetTile(2, 1).Foreground = PlaceID.pid_Mountain;
            caster.CLSID = GlobalVars.nwrDB.FindEntryBySign("Viking").GUID;
            caster.SetGlobalPos(GlobalVars.Layer_Midgard, 5, 5, true);
            caster.SetPos(0, 0);
            ((NWTile)field.GetTile(0, 0)).CreaturePtr = caster;
            using (var gymir = new NWCreature(game, null)) {
                gymir.CLSID = GlobalVars.nwrDB.FindEntryBySign("Gymir").GUID;
                gymir.SetGlobalPos(GlobalVars.Layer_Midgard, 5, 5, true);
                gymir.SetPos(2, 1);
                gymir.CheckTile(true);
                gymir.State = CreatureState.Alive;
                gymir.HPCur = gymir.HPMax = 300;
                gymir.SetAbility(AbilityID.Resist_DisplacementRay, 100);
                Item mimming = Give(gymir, "Mimming", 0);
                Item wand = Give(caster, "Wand_Displacement", 1);
                try {
                    string before = DisplacementState(field, caster, gymir, mimming);
                    caster.UseItem(wand, null);
                    var request = host.PendingTarget;
                    if (request == null || request.Source != wand || request.EffID != EffectID.eid_Displacement
                        || request.InvMode != InvokeMode.im_Use || request.Ext.Valid
                        || !request.Ext.IsRequire(EffectParams.ep_Creature)) {
                        checks.Add(DiffCheck.Fail(key, "Expected an unanswered C# Displacement creature request"));
                        return;
                    }
                    string pending = DisplacementState(field, caster, gymir, mimming);
                    host.AnswerCreatureTarget((NWCreature)field.FindCreature(2, 1));
                    if (host.PendingTarget != null) {
                        checks.Add(DiffCheck.Fail(key, "C# Displacement requested a second target"));
                        return;
                    }
                    string cs = before + ">" + pending + ">" + DisplacementState(field, caster, gymir, mimming);
                    checks.Add(java == cs && cs == expected
                        ? DiffCheck.Pass(key, "Java+C# charges/landing/caster/Mimming/state/HP/resistance/resisted " + java)
                        : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
                } finally {
                    host.CancelTarget();
                    gymir.CheckTile(false);
                    gymir.LeaveField();
                    caster.CheckTile(false);
                    caster.LeaveField();
                    caster.Items.Clear();
                }
            }
        }

        private static string DisplacementState(NWField field, Player caster, NWCreature gymir, Item mimming)
        {
            int x = gymir.PosX, y = gymir.PosY;
            Item wand = caster.FindItem("Wand_Displacement");
            string landing = "invalid";
            if (gymir.CurrentField == field && field.FindCreature(x, y) == gymir) {
                if (x == 2 && y == 1 && !gymir.CanMove(field, x, y)) {
                    landing = "mountain";
                } else if (field.FindCreature(2, 1) == null && gymir.CanMove(field, x, y)
                           && field.GetTile(x, y).BackBase == PlaceID.pid_Floor) {
                    landing = "floor";
                }
            }
            bool casterStayed = caster.CurrentField == field && caster.PosX == 0 && caster.PosY == 0
                && field.FindCreature(0, 0) == caster;
            return (wand == null ? "-" : wand.Bonus.ToString(CultureInfo.InvariantCulture))
                + "/" + landing + "/" + casterStayed.ToString().ToLowerInvariant()
                + "/" + (gymir.FindItem("Mimming") == mimming).ToString().ToLowerInvariant()
                + "/" + gymir.State + "/" + gymir.HPCur
                + "/" + gymir.GetAbility(AbilityID.Resist_DisplacementRay)
                + "/" + (!gymir.HasAffect(EffectID.eid_Displacement)).ToString().ToLowerInvariant();
        }

        private static void CompareSecondLife(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "second-life";
            const string expected = "Alive/10/false/true/false,Alive/10/true/false/true,"
                + "Alive/7/true/false/true,Alive/7/false/false/true,Dead/-/false/false/false";
            string java = ParseStrKV(stdout, key);
            using (var viking = new NWCreature(game, null)) {
                viking.LayerID = GlobalVars.Layer_Midgard;
                viking.CurrentField.GetTile(1, 1).Background = PlaceID.pid_Floor;
                viking.SetPos(1, 1);
                viking.CLSID = GlobalVars.nwrDB.FindEntryBySign("Viking").GUID;
                viking.State = CreatureState.Alive;
                viking.HPCur = viking.HPMax = 10;
                Item potion = Give(viking, "Potion_SecondLife", 0);

                var trace = new List<string> { SecondLifeState(viking) };
                viking.UseItem(potion, null);
                trace.Add(SecondLifeState(viking));
                foreach (int damage in new[] { 3, 7, 7 }) {
                    viking.ApplyDamage(damage, DamageKind.Physical, null, "Second Life probe");
                    trace.Add(SecondLifeState(viking));
                }

                string cs = string.Join(",", trace);
                checks.Add(java == cs && cs == expected
                    ? DiffCheck.Pass(key, "Java+C# state/living HP/protection/potion/vial " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
            }
        }

        private static string SecondLifeState(NWCreature creature)
        {
            string hp = creature.State == CreatureState.Dead ? "-" : creature.HPCur.ToString(CultureInfo.InvariantCulture);
            return creature.State + "/" + hp
                + "/" + (creature.Effects.FindEffectByID(EffectID.eid_Immortal) != null).ToString().ToLowerInvariant()
                + "/" + (creature.FindItem("Potion_SecondLife") != null).ToString().ToLowerInvariant()
                + "/" + (creature.FindItem("Vial") != null).ToString().ToLowerInvariant();
        }

        private static void CompareDragonMeals(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "food-resistance:dragons";
            const string expected = "0/0/FCFC/1000/0/0>0/0/FCFC/1000/1/0>1/0/-C-C/1085/0/0>"
                + "1/0/-C-C/1085/1/0>2/0/-C-C/1170/0/0>2/0/-C-C/1170/1/0>2/1/----/1259/0/0>"
                + "2/1/----/1259/1/0>2/2/----/1348/0/0>2/2/----/1348/0/0";
            string java = ParseStrKV(stdout, key);
            using (var eater = DragonEater(game)) {
                var trace = new List<string> { DragonMealState(eater) };
                foreach (string sign in new[] { "FireDragon", "FireDragon", "IceDragon", "IceDragon" }) {
                    Item corpse = GiveCorpse(game, eater, sign);
                    trace.Add(DragonMealState(eater));
                    eater.UseItem(corpse, null);
                    trace.Add(DragonMealState(eater));
                }
                eater.Effects.Execute();
                trace.Add(DragonMealState(eater));
                string cs = string.Join(">", trace);
                checks.Add(java == cs && cs == expected
                    ? DiffCheck.Pass(key, "Java+C# heat/cold/traps+rays/satiety/corpses/effects " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
            }
        }

        private static void CompareDragonRingMeals(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "food-resistance:rings";
            const string start = "0/0/FCFC/1000/0/0/false/false>";
            const string end = ">1/1/----/1174/0/0/false/false";
            const string expectedJava = start + "0/0/FCFC/1000/0/0/true/true>"
                + "1/1/----/1174/0/0/true/true>1/1/----/1174/0/0/false/true" + end;
            const string expectedCsharp = start + "1/1/----/1000/0/0/true/true>"
                + "2/2/----/1174/0/0/true/true>1/2/----/1174/0/0/false/true" + end;
            string java = ParseStrKV(stdout, key);
            using (var eater = DragonEater(game)) {
                eater.Body = new HumanBody(eater);
                Item ashes = Give(eater, "Ring_Ashes", 0);
                Item insulation = Give(eater, "Ring_Insulation", 0);
                var trace = new List<string> { RingMealState(eater, ashes, insulation) };
                eater.WearItem(ashes);
                eater.WearItem(insulation);
                trace.Add(RingMealState(eater, ashes, insulation));
                eater.UseItem(GiveCorpse(game, eater, "FireDragon"), null);
                eater.UseItem(GiveCorpse(game, eater, "IceDragon"), null);
                trace.Add(RingMealState(eater, ashes, insulation));
                eater.RemoveItem(ashes);
                trace.Add(RingMealState(eater, ashes, insulation));
                eater.RemoveItem(insulation);
                trace.Add(RingMealState(eater, ashes, insulation));
                string cs = string.Join(">", trace);
                string detail = "Java " + java + " vs C# " + cs;
                checks.Add(java == expectedJava && cs == expectedCsharp
                    ? DiffCheck.Pass(key, "KNOWN_DIFF worn ring resistance, " + detail)
                    : DiffCheck.Fail(key, detail + ", expected Java " + expectedJava + " and C# " + expectedCsharp));
            }
        }

        private static Player DragonEater(NWGameSpace game)
        {
            var eater = BareViking(game);
            eater.Satiety = 1000;
            return eater;
        }

        private static void CompareTransformationPotionDispatch(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "transformation:potion-dispatch";
            const string expected = "[eid_Transformation/is_Normal/im_Use/true/true/missing]/0/1";
            string java = ParseStrKV(stdout, key);
            string cs = TransformationPotionDispatch(game);
            LogAssert.RequireNoFailurePatterns(HarnessBootstrap.LogPath);
            checks.Add(java == expected && cs == expected
                ? DiffCheck.Pass(key, java)
                : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
        }

        // Observe the real item dispatch without reinitializing the player's body.
        private static string TransformationPotionDispatch(NWGameSpace game)
        {
            using (var hero = BareViking(game)) {
                const string sign = "Potion_Transformation";
                Item potion = Give(hero, sign, 0);
                int vials = CarriedCount(hero, "Vial");
                var calls = new List<string>();
                var effect = EffectsData.dbEffectProcs[(int)EffectID.eid_Transformation];
                var previous = effect.Proc;
                effect.Proc = (id, target, source, state, mode, ext) => calls.Add(
                    id + "/" + state + "/" + mode + "/" + (target == hero && source == potion).ToString().ToLowerInvariant()
                    + "/" + (ext != null && ext.Valid).ToString().ToLowerInvariant() + "/"
                    + (ext == null ? "no-extension" :
                        ext.GetParam(EffectParams.ep_MonsterID) == null ? "missing" : "present"));
                try {
                    hero.UseItem(potion, null);
                } finally {
                    effect.Proc = previous;
                }
                return "[" + string.Join(", ", calls) + "]/" + CarriedCount(hero, sign)
                    + "/" + (CarriedCount(hero, "Vial") - vials);
            }
        }

        private static Player BareViking(NWGameSpace game)
        {
            var hero = new Player(game, null);
            hero.LayerID = GlobalVars.Layer_Midgard;
            hero.CurrentField.GetTile(2, 2).Background = PlaceID.pid_Floor;
            hero.SetPos(2, 2);
            hero.CLSID = GlobalVars.nwrDB.FindEntryBySign("Viking").GUID;
            hero.State = CreatureState.Alive;
            return hero;
        }

        private static Item GiveCorpse(NWGameSpace game, Player carrier, string sign)
        {
            var creature = new NWCreature(game, null);
            creature.CLSID = GlobalVars.nwrDB.FindEntryBySign(sign).GUID;
            creature.State = CreatureState.Dead;
            creature.Turn = -10;
            Item corpse = Give(carrier, "DeadBody", 0);
            corpse.Contents.Add(creature);
            return corpse;
        }

        private static string DragonMealState(Player eater)
        {
            return Resistance(eater) + "/" + eater.Satiety + "/" + CarriedCount(eater, "DeadBody")
                + "/" + eater.Effects.Count;
        }

        private static string RingMealState(Player eater, Item ashes, Item insulation)
        {
            return DragonMealState(eater) + "/" + ashes.InUse.ToString().ToLowerInvariant()
                + "/" + insulation.InUse.ToString().ToLowerInvariant();
        }

        private static void CompareImmunityRing(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "lycanthropy:immunity-ring";
            const string expectedJava = "1/false/0/true/clear>1/true/0/true/clear>1/true/0/true/ea_RandomTurn>"
                + "1/false/0/true/ea_RandomTurn>1/false/0/true/ea_RandomTurn>1/true/0/true/ea_RandomTurn";
            const string expectedCsharp = "1/false/0/true/clear>1/true/1/false/clear>1/true/1/false/clear>"
                + "1/false/0/true/clear>1/false/0/true/ea_RandomTurn>1/true/1/false/ea_RandomTurn";
            string java = ParseStrKV(stdout, key);
            using (var hero = BareViking(game)) {
                hero.Body = new HumanBody(hero);
                Item ring = Give(hero, "Ring_Immunity", 0);
                var trace = new List<string> { ImmunityRingState(hero, ring) };
                hero.WearItem(ring);
                trace.Add(ImmunityRingState(hero, ring));
                ExposeToLycanthropy(hero);
                trace.Add(ImmunityRingState(hero, ring));
                hero.RemoveItem(ring);
                trace.Add(ImmunityRingState(hero, ring));
                ExposeToLycanthropy(hero);
                trace.Add(ImmunityRingState(hero, ring));
                hero.WearItem(ring);
                trace.Add(ImmunityRingState(hero, ring));
                string cs = string.Join(">", trace);
                string detail = "Java " + java + " vs C# " + cs;
                checks.Add(java == expectedJava && cs == expectedCsharp
                    ? DiffCheck.Pass(key, "KNOWN_DIFF worn Immunity ring resistance, " + detail)
                    : DiffCheck.Fail(key, detail + ", expected Java " + expectedJava + " and C# " + expectedCsharp));
            }
        }

        private static string ImmunityRingState(Player hero, Item ring)
        {
            return CarriedCount(hero, "Ring_Immunity") + "/" + ring.InUse.ToString().ToLowerInvariant()
                + "/" + LycanthropyState(hero);
        }

        private static void ComparePoisonResistance(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "lycanthropy:poison-resistance";
            const string expected = "1/false/clear>1/false/clear>0/true/ea_RandomTurn";
            string java = ParseStrKV(stdout, key);
            using (var hero = BareViking(game)) {
                hero.SetAbility(AbilityID.Resist_Poison, 1);
                string before = LycanthropyState(hero);
                ExposeToLycanthropy(hero);
                string protectedState = LycanthropyState(hero);
                hero.SetAbility(AbilityID.Resist_Poison, 0);
                ExposeToLycanthropy(hero);
                string cs = before + ">" + protectedState + ">" + LycanthropyState(hero);
                checks.Add(java == cs && cs == expected
                    ? DiffCheck.Pass(key, "Java+C# poison resistance/susceptibility/infection " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
            }
        }

        private static void CompareCuring(string stdout, NWGameSpace game, List<DiffCheck> checks, ItemState state, string infectionAfterDrink)
        {
            string key = "lycanthropy:curing:" + state;
            string expected = "9/1/0/0/true/ea_RandomTurn>10/0/1/0/true/" + infectionAfterDrink
                + ">10/0/1/0/true/ea_RandomTurn";
            string java = ParseStrKV(stdout, key);
            using (var hero = BareViking(game)) {
                hero.HPMax = 10;
                hero.HPCur = 9;
                ExposeToLycanthropy(hero);
                Item cure = Give(hero, "Potion_Curing", 0);
                cure.State = state;
                string before = CuringState(hero);
                hero.UseItem(cure, null);
                string after = CuringState(hero);
                ExposeToLycanthropy(hero);
                string cs = before + ">" + after + ">" + CuringState(hero);
                checks.Add(java == cs && cs == expected
                    ? DiffCheck.Pass(key, "Java+C# HP/potions/vials/poison resistance/susceptibility/infection " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
            }
        }

        private static string CuringState(Player hero)
        {
            return CuringInventoryState(hero) + "/" + LycanthropyState(hero);
        }

        private static void CompareAnatomyGrowth(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            using (var hero = BareViking(game))
            using (var fume = new NWCreature(game, null))
            using (var combat = new AnatomyCombatProbe(game))
            using (var ext = new EffectExt()) {
                hero.Body = new HumanBody(hero);
                AnatomyCombatProbe.ConfigureAttacker(hero);
                fume.CLSID = game.FindDataEntry("WeirdFume").GUID;
                ext.SetParam(EffectParams.ep_Creature, hero);

                var trace = new List<string> { combat.Snapshot(hero) };
                GrowAnatomy(fume, ext, 2, 6);
                trace.Add(combat.Snapshot(hero));
                GrowAnatomy(fume, ext, 2, 1);
                trace.Add(combat.Snapshot(hero));
                GrowAnatomy(fume, ext, 3, 3);
                trace.Add(combat.Snapshot(hero));
                GrowAnatomy(fume, ext, 3, 1);
                trace.Add(combat.Snapshot(hero));
                AnatomyCombatProbe.AddMissingEyesEffect(hero);
                trace.Add(combat.Snapshot(hero));
                AnatomyCombatProbe.DestroyEyeParts(hero);
                trace.Add(combat.Snapshot(hero));

                string[] stages = { "start", "sixteen-fingers", "two-eyes", "five-eyes", "six-eyes",
                    "eyes-missing-effect", "destroyed-eyes" };
                string[] parts = { "10/2/false", "16/2/false", "17/2/false", "17/5/false", "17/6/false",
                    "17/6/true", "17/0/true" };
                for (int i = 0; i < stages.Length; i++) {
                    string key = "anatomy:growth:" + stages[i];
                    string java = ParseStrKV(stdout, key);
                    string cs = trace[i];
                    string expected = parts[i] + "/0/57/55";
                    checks.Add(java == expected && cs == expected
                        ? DiffCheck.Pass(key, "Java+C# fingers/normal eyes/EyesMissing/armor/melee/bow " + cs)
                        : DiffCheck.Fail(key, "Java " + java + " C# " + cs + ", expected " + expected));
                }
            }
        }

        private static void GrowAnatomy(NWCreature fume, EffectExt ext, int branch, int count)
        {
            // The direct Weird Fume skill needs one roll for its outcome.
            int seed = 0;
            while (new Random(seed).Next(8) != branch) {
                if (++seed == 100) throw new InvalidOperationException("No Weird Fume roll for branch " + branch);
            }
            for (int i = 0; i < count; i++) {
                using (new SeededEngine(seed)) {
                    fume.UseSkill(SkillID.Sk_WeirdFume_Acid, ext);
                }
            }
        }

        private static void CompareAnatomyCuring(string stdout, NWGameSpace game, List<DiffCheck> checks,
            ItemState state, string anatomyAfterDrink)
        {
            string key = "anatomy:curing:" + state;
            string expected = "9/1/0/true/true/true/false>10/0/1/" + anatomyAfterDrink;
            string java = ParseStrKV(stdout, key);
            using (var hero = BareViking(game)) {
                hero.HPMax = 10;
                hero.HPCur = 9;
                foreach (EffectID id in new[] { EffectID.eid_Blindness, EffectID.eid_EyesMissing, EffectID.eid_LegsMissing }) {
                    hero.AddEffect(id, ItemState.is_Normal, EffectAction.ea_Persistent, 20, "");
                }
                Item cure = Give(hero, "Potion_Curing", 0);
                cure.State = state;
                string before = AnatomyCuringState(hero);
                hero.UseItem(cure, null);
                string cs = before + ">" + AnatomyCuringState(hero);
                checks.Add(java == cs && cs == expected
                    ? DiffCheck.Pass(key, "Java+C# HP/potions/vials/blindness/missing eyes/missing legs/can walk " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
            }
        }

        private static string AnatomyCuringState(Player hero)
        {
            return CuringInventoryState(hero) + "/" + hero.Blindness.ToString().ToLowerInvariant()
                + "/" + (hero.Effects.FindEffectByID(EffectID.eid_EyesMissing) != null).ToString().ToLowerInvariant()
                + "/" + (hero.Effects.FindEffectByID(EffectID.eid_LegsMissing) != null).ToString().ToLowerInvariant()
                + "/" + hero.Movements.Contains(Movements.mkWalk).ToString().ToLowerInvariant();
        }

        private static string CuringInventoryState(Player hero)
        {
            return hero.HPCur + "/" + CarriedCount(hero, "Potion_Curing") + "/" + CarriedCount(hero, "Vial");
        }

        private static void ExposeToLycanthropy(Player hero)
        {
            hero.UseEffect(EffectID.eid_Lycanthropy, null, InvokeMode.im_Use, null);
        }

        private static string LycanthropyState(Player hero)
        {
            Effect infection = hero.Effects.FindEffectByID(EffectID.eid_Lycanthropy);
            return hero.GetAbility(AbilityID.Resist_Poison) + "/" + hero.HasAffect(EffectID.eid_Lycanthropy).ToString().ToLowerInvariant()
                + "/" + (infection == null ? "clear" : infection.Action.ToString());
        }

        private static void CompareInvulnerability(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "invulnerability:repeat-expire";
            const string expected = "start/20/2/0/0>100-150/0/1/1/1>100-150/0/0/2/1>1/0/0/2/1>0/20/0/2/0";
            string java = ParseStrKV(stdout, key);
            using (var target = new NWCreature(game, null))
            using (var attacker = new MeleeProbe()) {
                target.LayerID = GlobalVars.Layer_Midgard;
                target.CurrentField.GetTile(3, 3).Background = PlaceID.pid_Floor;
                target.SetPos(3, 3);
                target.CLSID = GlobalVars.nwrDB.FindEntryBySign("Rat").GUID;
                target.State = CreatureState.Alive;
                attacker.CLSID = GlobalVars.cid_Viking;
                attacker.ToHit = 50;
                attacker.Strength = 12;
                attacker.DBMin = attacker.DBMax = 20;

                Item firstPotion = Give(target, "Potion_Invulnerability", 0);
                Item secondPotion = Give(target, "Potion_Invulnerability", 0);
                var trace = new List<string> { "start/" + ProtectionState(attacker, target) };
                target.UseItem(firstPotion, null);
                int first = InvulnerabilityTurns(target);
                trace.Add(DurationRange(first) + "/" + ProtectionState(attacker, target));
                target.UseItem(secondPotion, null);
                int total = InvulnerabilityTurns(target);
                trace.Add(DurationRange(total - first) + "/" + ProtectionState(attacker, target));
                for (int turn = 1; turn < Math.Min(total, 300); turn++) target.Effects.Execute();
                trace.Add(InvulnerabilityTurns(target) + "/" + ProtectionState(attacker, target));
                target.Effects.Execute();
                trace.Add(InvulnerabilityTurns(target) + "/" + ProtectionState(attacker, target));
                string cs = string.Join(">", trace);
                checks.Add(java == cs && cs == expected
                    ? DiffCheck.Pass(key, "Java+C# duration/melee damage/potions/vials/effects " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
            }
        }

        private static void CompareHillGiantCrush(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "invulnerability:hill-giant-crush";
            const string expectedJava = "20/4-32>0/4-32/100-150/true/true";
            const string expectedCsharp = "20/4-32>0/0/100-150/true/true";
            string java = ParseStrKV(stdout, key);
            using (var target = new NWCreature(game, null))
            using (var giant = new MeleeProbe())
            using (var ext = new EffectExt()) {
                target.LayerID = GlobalVars.Layer_Midgard;
                target.CurrentField.GetTile(3, 3).Background = PlaceID.pid_Floor;
                target.SetPos(3, 3);
                target.CLSID = GlobalVars.cid_Viking;
                target.State = CreatureState.Alive;
                target.HPCur = target.HPMax = 100;
                giant.CLSID = GlobalVars.nwrDB.FindEntryBySign("HillGiant").GUID;
                giant.ToHit = 50;
                giant.Strength = 12;
                giant.DBMin = giant.DBMax = 20;
                const EffectID crush = EffectID.eid_Hillgiant_Crush;
                ext.SetParam(EffectParams.ep_Creature, target);

                int meleeBefore = giant.DamageAgainst(target);
                EffectsFactory.e_MonsterSkill(crush, giant, null, ItemState.is_Normal, InvokeMode.im_ItSelf, ext);
                string unprotected = meleeBefore + "/" + CrushRange(100 - target.HPCur);
                target.HPCur = 100;
                target.UseItem(Give(target, "Potion_Invulnerability", 0), null);
                int duration = InvulnerabilityTurns(target);
                int meleeProtected = giant.DamageAgainst(target);
                EffectsFactory.e_MonsterSkill(crush, giant, null, ItemState.is_Normal, InvokeMode.im_ItSelf, ext);
                string cs = unprotected + ">" + meleeProtected + "/" + CrushRange(100 - target.HPCur)
                    + "/" + DurationRange(duration) + "/" + (InvulnerabilityTurns(target) == duration).ToString().ToLowerInvariant()
                    + "/" + (target.State == CreatureState.Alive).ToString().ToLowerInvariant();
                string details = "melee/Crush before and during protection, duration/unchanged/alive: Java "
                    + java + ", C# " + cs;
                checks.Add(java == expectedJava && cs == expectedCsharp
                    ? DiffCheck.Pass(key, "KNOWN_DIFF " + details)
                    : DiffCheck.Fail(key, details + ", expected Java " + expectedJava + ", C# " + expectedCsharp));
            }
        }

        private static void CompareHillGiantSecondLife(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "second-life:hill-giant-crush";
            const string beforeCrush = "Alive/1/0/false/1/1/0/0>Alive/1/100-150/false/0/1/1/0>Alive/1/same/true/0/0/2/0";
            const string expectedJava = beforeCrush + ">Alive/1/same/false/0/0/2/0>Dead/1/same/false/0/0/0/2";
            const string expectedCsharp = beforeCrush + ">Alive/1/same/true/0/0/2/0>Alive/1/same/true/0/0/2/0";
            string java = ParseStrKV(stdout, key);
            using (var target = new NWCreature(game, null))
            using (var giant = new NWCreature(game, null))
            using (var ext = new EffectExt()) {
                target.SetGlobalPos(GlobalVars.Layer_Midgard, 0, 3, true);
                target.CurrentField.GetTile(3, 3).Background = PlaceID.pid_Floor;
                target.SetPos(3, 3);
                target.CLSID = GlobalVars.cid_Viking;
                target.State = CreatureState.Alive;
                target.HPMax = 10;
                target.HPCur = 1;
                giant.InitEx(GlobalVars.nwrDB.FindEntryBySign("HillGiant").GUID, true, false);
                ext.SetParam(EffectParams.ep_Creature, target);

                Item invulnerability = Give(target, "Potion_Invulnerability", 0);
                Item secondLife = Give(target, "Potion_SecondLife", 0);
                var trace = new List<string> { HillGiantSecondLifeState(target, 0) };
                target.UseItem(invulnerability, null);
                int duration = InvulnerabilityTurns(target);
                trace.Add(HillGiantSecondLifeState(target, 0));
                target.UseItem(secondLife, null);
                trace.Add(HillGiantSecondLifeState(target, duration));
                giant.UseSkill(SkillID.Sk_Hillgiant_Crush, ext);
                trace.Add(HillGiantSecondLifeState(target, duration));
                giant.UseSkill(SkillID.Sk_Hillgiant_Crush, ext);
                trace.Add(HillGiantSecondLifeState(target, duration));
                string cs = string.Join(">", trace);
                string details = "state/HP/Invulnerability/Immortal/potions/carried and dropped vials: Java "
                    + java + ", C# " + cs;
                checks.Add(java == expectedJava && cs == expectedCsharp
                    ? DiffCheck.Pass(key, "KNOWN_DIFF " + details)
                    : DiffCheck.Fail(key, details + ", expected Java " + expectedJava + ", C# " + expectedCsharp));
            }
        }

        private static string HillGiantSecondLifeState(NWCreature target, int originalDuration)
        {
            int duration = InvulnerabilityTurns(target);
            string protection = originalDuration > 0 && duration == originalDuration
                ? "same" : DurationRange(duration);
            bool immortal = target.Effects.FindEffectByID(EffectID.eid_Immortal) != null;
            int droppedVials = 0;
            NWField field = target.CurrentField;
            for (int i = 0; i < field.Items.Count; i++) {
                Item item = field.Items[i];
                if (item.Entry.Sign == "Vial" && item.Location.Equals(target.Location)) {
                    droppedVials += item.Count;
                }
            }
            return target.State + "/" + target.HPCur + "/" + protection
                + "/" + immortal.ToString().ToLowerInvariant() + "/" + CarriedCount(target, "Potion_Invulnerability")
                + "/" + CarriedCount(target, "Potion_SecondLife") + "/" + CarriedCount(target, "Vial")
                + "/" + droppedVials;
        }

        private static string CrushRange(int damage)
        {
            return damage >= 4 && damage <= 32 ? "4-32" : damage.ToString(CultureInfo.InvariantCulture);
        }

        private static void CompareAdjacentSpace(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "fortress-path:adjacent-space";
            const string expectedJava = "false/true/true>true/true/true";
            const string expectedCsharp = "false/true/false>true/true/true";
            string java = ParseStrKV(stdout, key);
            using (var hero = BareViking(game)) {
                var field = hero.CurrentField;
                field.FillBackground(PlaceID.pid_Floor);
                field.FillForeground(PlaceID.pid_Undefined);
                var voidTile = new ExtPoint(3, 2);
                field.GetTile(voidTile.X, voidTile.Y).Background = PlaceID.pid_Space;
                string grounded = AdjacentSpaceState(hero, field, voidTile);
                hero.SetAbility(AbilityID.Ab_Levitation, 1);
                string csharp = grounded + ">" + AdjacentSpaceState(hero, field, voidTile);
                string details = "flight/manual permission/automatic step, grounded then levitating: Java "
                    + java + ", C# " + csharp;
                checks.Add(java == expectedJava && csharp == expectedCsharp
                    ? DiffCheck.Pass(key, "KNOWN_DIFF " + details)
                    : DiffCheck.Fail(key, details + ", expected Java " + expectedJava + ", C# " + expectedCsharp));
            }
        }

        private static string AdjacentSpaceState(Player hero, NWField field, ExtPoint voidTile)
        {
            return hero.HasMovement(ZRLib.Core.Movements.mkFly).ToString().ToLowerInvariant() + "/"
                + hero.CanMove(field, voidTile.X, voidTile.Y).ToString().ToLowerInvariant() + "/"
                + hero.GetStep(voidTile).Equals(voidTile).ToString().ToLowerInvariant();
        }

        private static void ComparePhasing(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "phasing:trap-and-rock";
            const string expected = "7/false/0/false/1/0>8/true/0/false/1/0>8/true/0/false/1/0>"
                + "8/true/11-35/true/0/1>9/true/11-35/true/0/1>10/true/11-35/true/0/1>"
                + "10/true/1/true/0/1>10/true/0/false/0/1";
            const int y = 8;
            string java = ParseStrKV(stdout, key);
            NWField field = game.GetField(GlobalVars.Layer_Midgard, 0, 1);
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            field.AddTrap(8, y, PlaceID.pid_PhaseTrap, false);
            field.GetTile(9, y).Background = PlaceID.pid_Rock;
            using (var viking = new NWCreature(game, null)) {
                viking.CLSID = GlobalVars.cid_Viking;
                viking.SetGlobalPos(GlobalVars.Layer_Midgard, 0, 1, true);
                viking.SetPos(7, y);
                viking.State = CreatureState.Alive;
                viking.CheckTile(true);
                try {
                    Item potion = Give(viking, "Potion_Phasing", 0);
                    var trace = new List<string> { PhasingState(viking, field, y) };
                    viking.MoveTo(8, y);
                    trace.Add(PhasingState(viking, field, y));
                    viking.MoveTo(7, y);
                    trace.Add(PhasingState(viking, field, y));
                    viking.UseItem(potion, null);
                    trace.Add(PhasingState(viking, field, y));
                    viking.MoveTo(9, y);
                    trace.Add(PhasingState(viking, field, y));
                    viking.MoveTo(10, y);
                    trace.Add(PhasingState(viking, field, y));
                    Effect phase = viking.Effects.FindEffectByID(EffectID.eid_Phase);
                    int duration = phase == null ? 0 : phase.Duration;
                    for (int turn = 1; turn < Math.Min(duration, 35); turn++) viking.Effects.Execute();
                    trace.Add(PhasingState(viking, field, y));
                    viking.Effects.Execute();
                    viking.MoveTo(11, y);
                    trace.Add(PhasingState(viking, field, y));
                    string cs = string.Join(">", trace);
                    checks.Add(java == cs && cs == expected
                        ? DiffCheck.Pass(key, "Java+C# occupied x/PhaseTrap/Phase turns/rock passable/potions/vials " + java)
                        : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
                } finally {
                    viking.CheckTile(false);
                    viking.LeaveField();
                }
            }
        }

        private static string PhasingState(NWCreature viking, NWField field, int y)
        {
            int x = viking.PosX;
            bool valid = viking.State == CreatureState.Alive && viking.CurrentField == field
                && viking.PosY == y && x >= 7 && x <= 11;
            for (int col = 7; col <= 11; col++) {
                valid &= field.FindCreature(col, y) == (col == x ? viking : null);
            }
            bool phaseTrap = viking.Effects.FindEffectByID(EffectID.eid_PhaseTrap) != null;
            Effect phase = viking.Effects.FindEffectByID(EffectID.eid_Phase);
            int duration = phase == null ? 0 : phase.Duration;
            string turns = duration >= 11 && duration <= 35 ? "11-35" : duration.ToString(CultureInfo.InvariantCulture);
            return (valid ? x.ToString(CultureInfo.InvariantCulture) : "invalid") + "/"
                + phaseTrap.ToString().ToLowerInvariant() + "/" + turns + "/"
                + viking.CanMove(field, 9, y).ToString().ToLowerInvariant() + "/"
                + CarriedCount(viking, "Potion_Phasing") + "/" + CarriedCount(viking, "Vial");
        }

        private static void CompareConfusionExpiry(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "confusion:expiry";
            const string expectedCs = "2:true>1:true>-:false";
            string java = ParseStrKV(stdout, key);
            string[] stages = java.Split('>');
            string[] final = stages[stages.Length - 1].Split(':');
            int duration;
            bool javaRenewed = stages.Length == 3 && stages[0] == "2:true" && stages[1] == "1:true"
                && final.Length == 2 && final[1] == "true"
                && int.TryParse(final[0], NumberStyles.None, CultureInfo.InvariantCulture, out duration)
                && duration >= 5 && duration <= 15;
            using (var hero = BareViking(game)) {
                hero.AddEffect(EffectID.eid_Confusion, ItemState.is_Normal, EffectAction.ea_Persistent, 2, "");
                string before = ConfusionState(hero);
                hero.Effects.Execute();
                string beforeExpiry = ConfusionState(hero);
                hero.Effects.Execute();
                string cs = before + ">" + beforeExpiry + ">" + ConfusionState(hero);
                checks.Add(javaRenewed && cs == expectedCs
                    ? DiffCheck.Pass(key, "KNOWN_DIFF Java renews Confusion on expiry, C# removes it. Java " + java + " vs C# " + cs)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs
                        + ", expected Java 2:true>1:true>5-15:true and C# " + expectedCs));
            }
        }

        private static string ConfusionState(Player hero)
        {
            Effect effect = hero.Effects.FindEffectByID(EffectID.eid_Confusion);
            string duration = effect == null ? "-" : effect.Duration.ToString(CultureInfo.InvariantCulture);
            return duration + ":" + hero.Confused.ToString().ToLowerInvariant();
        }

        private static void CompareCaveHoleUp(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            int lowerLayer = GlobalVars.Layer_Svartalfheim3;
            int upperLayer = GlobalVars.Layer_Svartalfheim2;
            NWField lower = game.GetField(lowerLayer, 1, 2);
            NWField upper = game.GetField(upperLayer, 1, 2);
            foreach (var field in new[] { lower, upper }) {
                field.FillBackground(PlaceID.pid_Floor);
                field.FillForeground(PlaceID.pid_Undefined);
            }
            lower.AddGate(PlaceID.pid_HoleUp, 8, 7, upperLayer, new ExtPoint(1, 2), new ExtPoint(11, 9));
            var expected = new Dictionary<string, string> {
                ["bare"] = "lower/8/7/false/0/true/false",
                ["levitation"] = "upper/11/9/true/0/false/true",
                ["rope"] = "upper/11/9/false/1/false/true",
                ["packed"] = "lower/8/7/false/0/true/false/1",
                ["unpacked"] = "upper/11/9/false/1/false/true/0",
            };
            foreach (var scenario in expected) {
                string key = "cave-hole-up:" + scenario.Key;
                string java = ParseStrKV(stdout, key);
                using (var hero = BareViking(game)) {
                    hero.LeaveField();
                    hero.SetGlobalPos(lowerLayer, 1, 2, true);
                    hero.SetPos(8, 7);
                    hero.CheckTile(true);
                    if (scenario.Key == "levitation") hero.SetAbility(AbilityID.Ab_Levitation, 1);
                    if (scenario.Key == "rope") Give(hero, "LazlulRope", 0);

                    Item bag = null;
                    if (scenario.Key == "packed" || scenario.Key == "unpacked") {
                        bag = Give(hero, "RedBag", 0);
                        var rope = Give(hero, "LazlulRope", 0);
                        if (!hero.PutInBag(bag, rope) || (scenario.Key == "unpacked" && !hero.TakeFromBag(bag, rope))) {
                            throw new InvalidOperationException("Failed to stage " + key);
                        }
                    }
                    hero.MoveToUp();

                    string field = hero.CurrentField == lower ? "lower" : hero.CurrentField == upper ? "upper" : "other";
                    string csharp = (field + "/" + hero.PosX + "/" + hero.PosY
                        + "/" + hero.HasMovement(ZRLib.Core.Movements.mkFly) + "/" + CarriedCount(hero, "LazlulRope")
                        + "/" + (lower.FindCreature(8, 7) == hero) + "/" + (upper.FindCreature(11, 9) == hero)
                        + (bag == null ? "" : "/" + bag.Contents.Count))
                        .ToLowerInvariant();
                    checks.Add(java == scenario.Value && csharp == scenario.Value
                        ? DiffCheck.Pass(key, "Java+C# field/x/y/flying/rope count/source occupied/exit occupied[/bag count]: " + csharp)
                        : DiffCheck.Fail(key, "Java " + java + " vs C# " + csharp + ", expected " + scenario.Value));
                    hero.CheckTile(false);
                    hero.LeaveField();
                }
            }
        }

        // G07. Match the Java actors and compare the immediate item action,
        // before any world turn or NPC movement. Lower attack rate is stronger.
        private static void CompareSwitchBodies(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            var expected = new Dictionary<string, string> {
                ["alone"] = "10/10/1/true/true/0/",
                ["rat"] = "10/10/2/true/true/0/",
                ["pair"] = "12/30/2/false/true/0/",
                ["confused"] = "11/2/2/false/true/0/",
                ["rat-last"] = "11/2/1/false/true/0/",
                ["rat-first"] = "11/2/1/false/true/0/",
            };
            int layer = GlobalVars.Layer_Svartalfheim3;
            var field = game.GetField(layer, 1, 2);
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            string[] signs = { "Viking", "Rat", "HillGiant" };
            foreach (var scenario in expected) {
                string setup = scenario.Key;
                string key = "switch-bodies:" + setup;
                string java = ParseStrKV(stdout, key);
                using (var hero = BareViking(game)) {
                    hero.Body = new HumanBody(hero);
                    int count = setup == "alone" ? 1 : setup.StartsWith("rat") ? 2 : 3;
                    for (int i = 0; i < count; i++) {
                        NWCreature actor = i == 0 ? (NWCreature)hero : new NWCreature(game, null);
                        actor.CLSID = game.FindDataEntry(signs[i]).GUID;
                        actor.SetGlobalPos(layer, 1, 2, true);
                        actor.SetPos(10 + i, 10);
                        actor.State = CreatureState.Alive;
                        actor.CheckTile(true);
                        actor.Attacks = 1;
                        actor.DBMin = actor.DBMax = actor.HPCur = actor.HPMax_Renamed = i == 0 ? 10 : i == 1 ? 2 : 30;
                    }
                    if (setup == "rat-first") field.Creatures.Exchange(0, 1);
                    if (setup == "confused" || setup.StartsWith("rat-")) AddEffects(hero, "Confusion");
                    var scroll = Give(hero, "Scroll_BodiesSwitch", 0);
                    hero.UseItem(scroll, null);
                    string cs = (hero.PosX + "/" + hero.HPCur + "/" + field.Creatures.Count
                        + "/" + (field.FindCreature(10, 10) == hero) + "/" + (field.FindCreature(hero.PosX, 10) == hero)
                        + "/" + CarriedCount(hero, "Scroll_BodiesSwitch") + "/" + field.Items.Count).ToLowerInvariant();
                    bool switches = count == 3 || setup == "rat-last";
                    string expectedJava = setup == "rat-first" ? "10/10/2/true/true/0/0" :
                        scenario.Value + (switches ? "1" : "0");
                    string difference = setup == "rat-first" ? "KNOWN_DIFF Java misses the rat before the reader. " :
                        switches ? "KNOWN_DIFF Java drops the spent scroll. " : "";
                    checks.Add(java == expectedJava && cs == scenario.Value + "0"
                        ? DiffCheck.Pass(key, difference
                            + "x/hp/actors/at origin/current tile/carried/floor Java " + java + " vs C# " + cs)
                        : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expectedJava + " vs " + scenario.Value + "0"));
                    hero.CheckTile(false);
                    hero.LeaveField();
                    for (int i = 0; i < field.Creatures.Count; i++) field.Creatures[i].CheckTile(false);
                    field.Creatures.Clear();
                }
            }
        }

        private static void CompareGjallTimeStop(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "ragnarok:gjall-time-stop";
            const string common = "false/1/0>true/1/0>1/2/false/true>2/1/false>3/0/true>4/0/";
            const string expectedJava = common + "false/true";
            const string expectedCs = common + "true/true";
            string java = ParseStrKV(stdout, key);
            using (new SeededEngine(69)) {
                Player hero = game.Player;
                hero.Init(GlobalVars.nwrDB.FindEntryBySign("Viking").GUID, true, false);
                hero.HPCur = hero.HPMax = 10000;
                int midgard = GlobalVars.Layer_Midgard;
                int asgard = GlobalVars.Layer_Asgard;
                NWField meadow = game.GetField(midgard, 3, 1);
                NWField vigrid = game.GetField(asgard, 1, 0);
                NWField valhalla = game.GetField(asgard, 0, 0);
                foreach (var field in new[] { meadow, vigrid, valhalla }) {
                    field.FillBackground(PlaceID.pid_Floor);
                    field.FillForeground(PlaceID.pid_Undefined);
                }
                hero.SetGlobalPos(midgard, 3, 1, true);
                hero.SetPos(7, 8);
                NWCreature orc = game.AddCreatureEx(midgard, 3, 1, 65, 14,
                    GlobalVars.nwrDB.FindEntryBySign("Orc").GUID);
                Item horn = Give(hero, "Gjall", 0);
                hero.AddEffect(EffectID.eid_TimeStop, ItemState.is_Normal, EffectAction.ea_Persistent, 3, "");

                string before = game.IsRagnarok + "/" + CarriedCount(hero, "Gjall") + "/" + hero.Turn;
                hero.UseItem(horn, null);
                NWCreature loki = game.FindCreature(GlobalVars.cid_Loki);
                if (orc == null || loki == null || loki.CurrentField != vigrid) {
                    checks.Add(DiffCheck.Fail(key, "Expected the staged Orc in Midgard and Gjall's Loki in Vigrid"));
                    return;
                }
                string activation = game.IsRagnarok + "/" + CarriedCount(hero, "Gjall") + "/" + hero.Turn;
                int orcTurn = orc.Turn;
                int lokiTurn = loki.Turn;
                TestWorld.RunTurns(game, 1);
                string remote = hero.Turn + "/" + TimeStopTicks(hero) + "/" + (orc.Turn > orcTurn) + "/" + (loki.Turn > lokiTurn);

                hero.LeaveField();
                hero.SetGlobalPos(asgard, 1, 0, true);
                hero.SetPos(7, 8);
                lokiTurn = loki.Turn;
                TestWorld.RunTurns(game, 1);
                string local = hero.Turn + "/" + TimeStopTicks(hero) + "/" + (loki.Turn > lokiTurn);
                TestWorld.RunTurns(game, 1);
                string expiry = hero.Turn + "/" + TimeStopTicks(hero) + "/" + (loki.Turn > lokiTurn);

                hero.LeaveField();
                hero.SetGlobalPos(asgard, 0, 0, true);
                ExtPoint landing = hero.GetNearestPlace(36, 10, 5, true);
                hero.SetPos(landing.X, landing.Y);
                lokiTurn = loki.Turn;
                TestWorld.RunTurns(game, 1);
                string adjacent = hero.Turn + "/" + TimeStopTicks(hero) + "/" + (loki.Turn > lokiTurn)
                    + "/" + (loki.State == CreatureState.Alive && hero.CurrentField == valhalla
                        && hero.State == CreatureState.Alive);
                string cs = (before + ">" + activation + ">" + remote + ">" + local + ">" + expiry + ">" + adjacent)
                    .ToLowerInvariant();
                checks.Add(java == expectedJava && cs == expectedCs
                    ? DiffCheck.Pass(key, "KNOWN_DIFF #115 Loki acts from Valhalla only in C#. Java " + java + " vs C# " + cs)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expectedJava + " vs " + expectedCs));
            }
        }

        private static int TimeStopTicks(Player hero)
        {
            Effect effect = hero.Effects.FindEffectByID(EffectID.eid_TimeStop);
            return effect == null ? 0 : effect.Duration;
        }

        private static void CompareCartography(string stdout, NWGameSpace game, List<DiffCheck> checks,
            ItemState state, string expectedAfter)
        {
            const string scrollSign = "Scroll_Cartography";
            const string expectedBefore = "61:---/60:VSD/45:---/45:---/true/false/1/0";
            string key = "cartography:" + state;
            string expected = expectedBefore + ">" + expectedAfter + "/false/0/0";
            string java = ParseStrKV(stdout, key);
            NWField field = game.GetField(GlobalVars.Layer_Midgard, 3, 1);
            NWField remote = game.GetField(GlobalVars.Layer_Midgard, 4, 1);
            using (var hero = BareViking(game)) {
                hero.SetGlobalPos(GlobalVars.Layer_Midgard, 3, 1, true);
                hero.SetPos(7, 8);
                try {
                    field.Visited = true;
                    remote.Visited = false;
                    field.AddTrap(60, 13, PlaceID.pid_ArrowTrap, false);
                    field.GetTile(60, 13).States = 0;
                    field.AddTrap(8, 8, PlaceID.pid_PhaseTrap, true);
                    field.GetTile(8, 8).States = BaseTile.TS_SEEN | BaseTile.TS_VISITED;
                    field.GetTile(65, 13).Foreground = PlaceID.pid_StairsDown;
                    field.GetTile(65, 13).States = 0;
                    remote.GetTile(65, 13).Foreground = PlaceID.pid_StairsDown;
                    remote.GetTile(65, 13).States = 0;
                    Item scroll = Give(hero, scrollSign, 0);
                    scroll.State = state;
                    string before = CartographyState(hero, field, remote, scrollSign);
                    hero.UseItem(scroll, null);
                    string cs = before + ">" + CartographyState(hero, field, remote, scrollSign);
                    checks.Add(java == expected && cs == expected
                        ? DiffCheck.Pass(key, "Java+C# hidden trap, revealed trap, local stairs, remote stairs, field flags, scroll count and turn " + cs)
                        : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
                } finally {
                    hero.LeaveField();
                }
            }
        }

        private static string CartographyState(Player hero, NWField field, NWField remote, string scrollSign)
        {
            return CartographyTile(field, 60, 13) + "/" + CartographyTile(field, 8, 8)
                + "/" + CartographyTile(field, 65, 13) + "/" + CartographyTile(remote, 65, 13)
                + "/" + field.Visited.ToString().ToLowerInvariant() + "/" + remote.Visited.ToString().ToLowerInvariant()
                + "/" + CarriedCount(hero, scrollSign) + "/" + hero.Turn;
        }

        private static string CartographyTile(NWField field, int x, int y)
        {
            var tile = (NWTile)field.GetTile(x, y);
            return tile.Foreground + ":" + (tile.HasState(BaseTile.TS_VISITED) ? "V" : "-")
                + (tile.HasState(BaseTile.TS_SEEN) ? "S" : "-")
                + (field.IsTrap(x, y) && tile.Trap_Discovered ? "D" : "-");
        }

        private static void CompareConfusedTrapGeneration(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "trap-generation:confused";
            const string scrollSign = "Scroll_TrapGeneration";
            const string expected = "60:true/61:true/88:false/45:false/23:false/true/1/0>"
                + "0:false/0:false/88:false/45:false/23:false/true/0/0";
            string java = ParseStrKV(stdout, key);
            NWField field = game.GetField(GlobalVars.Layer_Midgard, 1, 0);
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            field.AddTrap(8, 8, PlaceID.pid_PhaseTrap, true);
            field.AddTrap(75, 17, PlaceID.pid_ArrowTrap, false);
            field.GetTile(9, 8).Foreground = PlaceID.pid_SmallPit;
            field.GetTile(10, 8).Foreground = PlaceID.pid_StairsDown;
            field.GetTile(11, 8).Foreground = PlaceID.pid_WallN;
            using (var hero = BareViking(game)) {
                hero.SetGlobalPos(GlobalVars.Layer_Midgard, 1, 0, true);
                hero.SetPos(7, 8);
                try {
                    AddEffects(hero, "Confusion");
                    Item scroll = Give(hero, scrollSign, 0);
                    string before = TrapGenerationState(hero, scrollSign);
                    hero.UseItem(scroll, null);
                    string cs = before + ">" + TrapGenerationState(hero, scrollSign);
                    checks.Add(java == expected && cs == expected
                        ? DiffCheck.Pass(key, "Java+C# five foregrounds and trap flags/confused/scroll count/turn " + cs)
                        : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
                } finally {
                    hero.LeaveField();
                }
            }
        }

        private static string TrapGenerationState(Player hero, string scrollSign)
        {
            NWField field = hero.CurrentField;
            return TrapGenerationTile(field, 8, 8) + "/" + TrapGenerationTile(field, 75, 17) + "/"
                + TrapGenerationTile(field, 9, 8) + "/" + TrapGenerationTile(field, 10, 8) + "/"
                + TrapGenerationTile(field, 11, 8) + "/" + hero.Confused.ToString().ToLowerInvariant() + "/"
                + CarriedCount(hero, scrollSign) + "/" + hero.Turn;
        }

        private static string TrapGenerationTile(NWField field, int x, int y)
        {
            return field.GetTile(x, y).Foreground + ":" + field.IsTrap(x, y).ToString().ToLowerInvariant();
        }

        private static void CompareGrynrLastPit(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string start = "88:false:false/1/0:1/-/-";
            const string erased = "53:true:true/0/0:1/-/-";
            const string cleared = "0:false:false/0/0:1/-/-";
            CheckGrynrLastPit(stdout, game, checks, "erased",
                start + ">" + erased + ">53:true:true/0/0:0/26,7/-");
            CheckGrynrLastPit(stdout, game, checks, "cleared",
                start + ">" + erased + ">" + cleared + ">0:false:false/0/0:0/26,7/-",
                start + ">" + erased + ">" + start + ">0:false:false/0/0:0/-/26,7");
            CheckGrynrLastPit(stdout, game, checks, "surviving",
                start + ">0:false:false/0/0:0/-/26,7");
        }

        private static void CheckGrynrLastPit(string stdout, NWGameSpace game, List<DiffCheck> checks,
                                             string scenario, string expected, string expectedCs = null)
        {
            const string scrollSign = "Scroll_TrapGeneration", eyeSign = "Amulet_SertrudEye";
            const int pitX = 26, pitY = 7;
            string key = "grynr-last-pit:" + scenario;
            string java = ParseStrKV(stdout, key);
            NWField field = game.GetField(GlobalVars.Layer_GrynrHalls, 0, 0);
            if (field.LandID != GlobalVars.Land_GrynrHalls)
                throw new InvalidOperationException("Expected Grynr Halls");
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            // The erased branch leaves a covered pit. Start each comparison fresh.
            var pit = (NWTile)field.GetTile(pitX, pitY);
            pit.CoveredGrynrPit = false;
            pit.Trap_Discovered = false;
            pit.Foreground = PlaceID.pid_SmallPit;
            using (var hero = BareViking(game)) {
                hero.SetGlobalPos(GlobalVars.Layer_GrynrHalls, 0, 0, true);
                hero.SetPos(27, 8);
                try {
                    Item eye = Give(hero, eyeSign, 0);
                    var trace = new List<string> { GrynrPitState(hero, pitX, pitY, scrollSign, eyeSign) };
                    if (scenario != "surviving") {
                        Item scroll = Give(hero, scrollSign, 0);
                        using (new SeededEngine(14)) {
                            hero.UseItem(scroll, null);
                        }
                        trace.Add(GrynrPitState(hero, pitX, pitY, scrollSign, eyeSign));
                    }
                    if (scenario == "cleared") {
                        AddEffects(hero, "Confusion");
                        hero.UseItem(Give(hero, scrollSign, 0), null);
                        trace.Add(GrynrPitState(hero, pitX, pitY, scrollSign, eyeSign));
                    }
                    hero.SetPos(pitX, pitY);
                    hero.DropItem(eye);
                    trace.Add(GrynrPitState(hero, pitX, pitY, scrollSign, eyeSign));
                    string cs = string.Join(">", trace);
                    string detail = "Java " + java + " vs C# " + cs;
                    checks.Add(java == expected && cs == (expectedCs ?? expected)
                        ? DiffCheck.Pass(key, expectedCs == null
                            ? "Java+C# foreground:trap:discovered/pits/scrolls:eyes/ground eye/hammer " + cs
                            : "KNOWN_DIFF clearing the trap restores the last pit in C#. " + detail)
                        : DiffCheck.Fail(key, detail + ", expected Java " + expected + ", C# " + (expectedCs ?? expected)));
                } finally {
                    hero.LeaveField();
                    field.Items.Clear();
                }
            }
        }

        private static string GrynrPitState(Player hero, int x, int y, string scrollSign, string eyeSign)
        {
            NWField field = hero.CurrentField;
            int pits = 0;
            for (int ty = 0; ty < StaticData.FieldHeight; ty++) {
                for (int tx = 0; tx < StaticData.FieldWidth; tx++) {
                    if (field.GetTile(tx, ty).ForeBase == PlaceID.pid_SmallPit) pits++;
                }
            }
            bool discovered = field.IsTrap(x, y) && ((NWTile)field.GetTile(x, y)).Trap_Discovered;
            return TrapGenerationTile(field, x, y) + ":" + discovered.ToString().ToLowerInvariant()
                + "/" + pits + "/" + CarriedCount(hero, scrollSign)
                + ":" + CarriedCount(hero, eyeSign) + "/" + GrynrItemTile(field, GlobalVars.iid_Amulet_SertrudEye)
                + "/" + GrynrItemTile(field, GlobalVars.iid_Mjollnir);
        }

        private static string GrynrItemTile(NWField field, int id)
        {
            var item = (Item)field.Items.FindByCLSID(id);
            return item == null ? "-" : item.PosX + "," + item.PosY;
        }

        private static void CompareThrowBoundary(string stdout, NWGameSpace game, List<DiffCheck> checks,
                                                 string sign, int range, int minDamage, int maxDamage, int y)
        {
            string key = "throw:range:" + sign;
            string java = ParseStrKV(stdout, key);
            NWField field = game.GetField(GlobalVars.Layer_Midgard, 1, 1);
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            string atLimit = ThrowAtDistance(game, field, sign, range, range, minDamage, maxDamage, y);
            string beyond = ThrowAtDistance(game, field, sign, range, range + 1, minDamage, maxDamage, y + 1);
            string cs = atLimit + ">" + beyond;
            string expected = "1/true/" + minDamage + "-" + maxDamage + "/true/true>1/false/0/true/true";
            checks.Add(java == cs && cs == expected
                ? DiffCheck.Pass(key, "Java+C# at " + range + " and " + (range + 1)
                    + " tiles, remaining stock/attacker/damage/landed at limit/turn unchanged " + java)
                : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
        }

        private static string ThrowAtDistance(NWGameSpace game, NWField field, string sign, int range,
                                              int distance, int minDamage, int maxDamage, int y)
        {
            const int startX = 5;
            using (var viking = new NWCreature(game, null))
            using (var rat = new NWCreature(game, null)) {
                viking.CLSID = GlobalVars.cid_Viking;
                viking.SetGlobalPos(GlobalVars.Layer_Midgard, 1, 1, true);
                viking.SetPos(startX, y);
                viking.State = CreatureState.Alive;
                viking.Strength = 34;
                viking.Luck = 10;
                viking.Level = 1;
                viking.CheckTile(true);

                rat.CLSID = GlobalVars.nwrDB.FindEntryBySign("Rat").GUID;
                rat.SetGlobalPos(GlobalVars.Layer_Midgard, 1, 1, true);
                rat.SetPos(startX + distance, y);
                rat.State = CreatureState.Alive;
                rat.HPCur = rat.HPMax = 30;
                rat.CheckTile(true);
                try {
                    Item weapon = Give(viking, sign, 0);
                    weapon.Count = 2;
                    int floorItems = field.Items.Count;
                    int turn = viking.Turn;
                    // Pin the local hit and breakage rolls without changing subsequent probes' RNG.
                    using (new SeededEngine(61)) {
                        viking.ShootTo(rat, weapon);
                    }

                    int damage = 30 - rat.HPCur;
                    string damageTrace = damage >= minDamage && damage <= maxDamage
                        ? minDamage + "-" + maxDamage : damage.ToString(CultureInfo.InvariantCulture);
                    var landed = (Item)field.FindItem(startX + range, y);
                    int addedItems = field.Items.Count - floorItems;
                    bool landedAtLimit = addedItems == 1 && landed != null
                        && landed.Entry.Sign == sign && landed.Count == 1;
                    return CarriedCount(viking, sign) + "/" + (rat.LastAttacker == viking).ToString().ToLowerInvariant()
                        + "/" + damageTrace + "/" + landedAtLimit.ToString().ToLowerInvariant()
                        + "/" + (viking.Turn == turn).ToString().ToLowerInvariant();
                } finally {
                    rat.CheckTile(false);
                    rat.LeaveField();
                    viking.CheckTile(false);
                    viking.LeaveField();
                }
            }
        }

        // Tick only the field effects. The Tier B cases cover player turn costs.
        private static void CompareDisruption(string stdout, NWGameSpace game, List<DiffCheck> checks, bool cave)
        {
            int layer = cave ? GlobalVars.Layer_Svartalfheim1 : GlobalVars.Layer_Midgard;
            var field = game.GetField(layer, 1, 2);
            field.FillBackground(PlaceID.pid_Floor);
            field.FillForeground(PlaceID.pid_Undefined);
            var room = new DungeonRoom(game, field);
            room.SetArea(6, 6, 10, 10);
            room.AddDoor(8, 10, Directions.DtSouth, DoorState.Opened);
            field.Features.Add(room);
            var hero = game.Player;
            hero.Init(game.FindDataEntry("Viking").GUID, true, false);
            hero.SetGlobalPos(layer, 1, 2, true);
            hero.SetPos(8, 10);
            hero.UseItem(Give(hero, "DisruptionHorn", 0), null);
            var roof = field.Effects.FindEffectByID(EffectID.eid_CrushRoof);
            int ticks = roof == null ? 0 : roof.Duration;
            for (int i = 1; i < Math.Min(ticks, 8); i++) field.Effects.Execute();
            bool clear = field.GetTile(8, 9).ForeBase == PlaceID.pid_Undefined;
            field.Effects.Execute();
            string key = "disruption:" + cave.ToString().ToLowerInvariant();
            string java = ParseStrKV(stdout, key);
            string cs = (ticks >= 3 && ticks <= 7 ? "3-7" : ticks.ToString(CultureInfo.InvariantCulture))
                + "/" + clear.ToString().ToLowerInvariant()
                + "/" + (field.GetTile(8, 9).ForeBase == PlaceID.pid_Rubble).ToString().ToLowerInvariant()
                + "/" + (field.GetTile(8, 10).ForeBase == PlaceID.pid_Undefined).ToString().ToLowerInvariant()
                + "/" + field.Effects.Count + "/" + CarriedCount(hero, "DisruptionHorn");
            string expected = cave ? "3-7/true/true/true/0/1" : "0/true/false/true/0/1";
            checks.Add(java == expected && cs == expected
                ? DiffCheck.Pass(key, "Java+C# ticks/clear before expiry/rubble/open door/effects/horns " + cs)
                : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
        }

        private static void CompareRingWaits(string stdout, NWGameSpace game, List<DiffCheck> checks, string sign)
        {
            string key = "ring-waits:" + sign;
            string java = ParseStrKV(stdout, key);
            bool previousDivinity = GlobalVars.Debug_Divinity;
            string cs;
            try {
                GlobalVars.Debug_Divinity = false;
                var hero = game.Player;
                hero.Init(game.FindDataEntry("Viking").GUID, true, false);
                var field = game.GetField(GlobalVars.Layer_Midgard, 3, 1);
                field.FillBackground(PlaceID.pid_Floor);
                field.FillForeground(PlaceID.pid_Undefined);
                hero.SetGlobalPos(GlobalVars.Layer_Midgard, 3, 1, true);
                hero.SetPos(8, 8);
                // Keep passive recovery from masking current-HP damage.
                hero.Strength = 8;
                hero.HPCur = hero.HPMax = 60;
                hero.Satiety = 1000;
                hero.ApplyDamage(5, DamageKind.Physical, null, "ring comparison control");
                Item ring = Give(hero, sign, 0);
                var trace = new List<string> { RingWaitStart(hero, ring) };
                hero.WearItem(ring);
                trace.Add(RingWaitStart(hero, ring));
                for (int turn = 0; turn < 7; turn++) {
                    if (turn == 5) {
                        hero.RemoveItem(ring);
                        if (sign == "Ring_Draining" && (hero.HPCur != 55 || hero.HPMax_Renamed != 60)) {
                            checks.Add(DiffCheck.Fail(key, "expected 55/60 immediately after removal"));
                            return;
                        }
                    }
                    int hp = hero.HPCur;
                    int maxHp = hero.HPMax_Renamed;
                    int satiety = hero.Satiety;
                    TestWorld.RunTurns(game, 1);
                    int damage = hp - hero.HPCur;
                    trace.Add(hero.Turn + "/" + (satiety - hero.Satiety) + "/"
                        + (damage >= 1 && damage <= 3 ? "1-3" : damage.ToString(CultureInfo.InvariantCulture))
                        + "/" + (maxHp - hero.HPMax_Renamed) + "/" + ring.InUse.ToString().ToLowerInvariant());
                }
                cs = string.Join(">", trace);
            } finally {
                GlobalVars.Debug_Divinity = previousDivinity;
            }
            string expected = "0/1000/55/60/false>0/1000/55/60/true";
            string satietyLoss = sign == "Ring_Famine" ? "11" : "1";
            string damageLoss = sign == "Ring_Draining" ? "1-3" : "0";
            for (int turn = 1; turn <= 5; turn++)
                expected += ">" + turn + "/" + satietyLoss + "/" + damageLoss + "/0/true";
            expected += ">6/1/0/0/false>7/1/0/0/false";
            if (sign == "Ring_Draining") {
                const string reduced = "0/1000/55/60/false>0/1000/55/60/true" +
                    ">1/1/0/1/true>2/1/0/0/true>3/1/0/0/true>4/1/0/0/true>5/1/0/0/true" +
                    ">6/1/0/0/false>7/1/0/0/false";
                checks.Add(java == expected && cs == reduced
                    ? DiffCheck.Pass(key, "KNOWN_DIFF #125 Java drains current HP, C# reduces maximum HP until removal " + cs)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected + " vs " + reduced));
                return;
            }
            checks.Add(java == expected && cs == expected
                ? DiffCheck.Pass(key, "Java+C# turn/satiety/current HP/max HP/worn (per-turn losses after wear) " + cs)
                : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
        }

        private static string RingWaitStart(Player hero, Item ring)
        {
            return hero.Turn + "/" + hero.Satiety + "/" + hero.HPCur + "/" + hero.HPMax_Renamed
                + "/" + ring.InUse.ToString().ToLowerInvariant();
        }

        // #94. Match the actual player turns, not just the effect countdown.
        private static void CompareQuickeningPair(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "quickening:pair";
            const string boost = "/Amulet_Quickening/true/boost";
            const string eye = "/Amulet_SertrudEye/true/base";
            const string common = "299" + boost + ">300";
            string java = ParseStrKV(stdout, key);
            using (var hero = BareViking(game)) {
                hero.Body = new HumanBody(hero);
                hero.Satiety = 1000;
                Item worn = Give(hero, "Amulet_Quickening", 0);
                Item spare = Give(hero, "Amulet_Quickening", 0);
                int baseline = hero.Speed;
                hero.WearItem(worn);
                int roll = hero.Speed - baseline;
                var trace = new List<string>();
                for (int turn = 1; turn <= 301; turn++) {
                    hero.DoTurn();
                    if (turn < 299) continue;
                    int index = hero.Effects.EffectBySource(worn);
                    Effect source = index < 0 ? null : hero.Effects[index];
                    bool pair = worn.InUse && !spare.InUse && worn.Owner == hero && spare.Owner == hero
                        && spare.Entry.Sign == "Amulet_Quickening" && hero.Effects.EffectBySource(spare) < 0;
                    bool boosted = roll >= 3 && roll <= 10 && source != null && source.Magnitude == roll
                        && source.CLSID == (int)EffectID.eid_Speedup && hero.Speed == baseline + roll;
                    trace.Add(hero.Turn + "/" + worn.Entry.Sign + "/" + (pair ? "true" : "false") + "/"
                        + (boosted ? "boost" : source == null && hero.Speed == baseline ? "base" : "invalid"));
                }
                hero.RemoveItem(worn);
                bool removed = !worn.InUse && hero.Speed == baseline && hero.Effects.EffectBySource(worn) < 0;
                string cs = string.Join(">", trace) + ">" + (removed ? "true" : "false");
                checks.Add(java == common + boost + ">301" + boost + ">true" && cs == common + eye + ">301" + eye + ">true"
                    ? DiffCheck.Pass(key, "KNOWN_DIFF #94 Only C# converts on turn 300. Java " + java + " vs C# " + cs)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
            }
        }

        private static void CompareDrinkingSpeed(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            const string key = "speed:drink-and-quickening";
            const string expected = "1/0/0/false/false/0/true>0/1/30-50/false/false/1/true>"
                + "0/1/30-50/true/true/2/true>0/1/1/true/true/2/true>0/1/0/true/true/1/true/true>"
                + "0/1/0/false/false/0/true";
            string java = ParseStrKV(stdout, key);
            using (var hero = BareViking(game)) {
                hero.Body = new HumanBody(hero);
                Item potion = Give(hero, "Potion_Speed", 0);
                Item amulet = Give(hero, "Amulet_Quickening", 0);
                int baseline = hero.Speed;
                var trace = new List<string> { DrinkingSpeedState(hero, amulet, baseline) };
                hero.UseItem(potion, null);
                trace.Add(DrinkingSpeedState(hero, amulet, baseline));
                Effect timed = hero.Effects.FindEffectByID(EffectID.eid_Speedup);
                int duration = timed == null ? 0 : timed.Duration;
                hero.WearItem(amulet);
                trace.Add(DrinkingSpeedState(hero, amulet, baseline));
                int wornBoost = hero.Speed - baseline - (timed == null ? 0 : timed.Magnitude);
                for (int turn = 1; turn < Math.Min(duration, 50); turn++) hero.Effects.Execute();
                trace.Add(DrinkingSpeedState(hero, amulet, baseline));
                hero.Effects.Execute();
                trace.Add(DrinkingSpeedState(hero, amulet, baseline) + "/"
                    + (hero.Speed - baseline == wornBoost).ToString().ToLowerInvariant());
                hero.RemoveItem(amulet);
                trace.Add(DrinkingSpeedState(hero, amulet, baseline));
                string cs = string.Join(">", trace);
                checks.Add(java == cs && cs == expected
                    ? DiffCheck.Pass(key, "Java+C# potion/vial/turns/worn/amulet effect/effect count/speed sum (same worn boost at expiry) " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
            }
        }

        private static string DrinkingSpeedState(Player hero, Item amulet, int baseline)
        {
            Effect timed = hero.Effects.FindEffectByID(EffectID.eid_Speedup);
            if (timed != null && timed.Source != null) timed = null;
            int index = hero.Effects.EffectBySource(amulet);
            Effect worn = index < 0 ? null : hero.Effects[index];
            int duration = timed == null ? 0 : timed.Duration;
            int temporaryBoost = timed == null ? 0 : timed.Magnitude;
            int wornBoost = worn == null ? 0 : worn.Magnitude;
            string turns = duration >= 30 && duration <= 50 && temporaryBoost >= 3 && temporaryBoost <= 10
                ? "30-50" : duration.ToString(CultureInfo.InvariantCulture);
            bool wornSpeedup = worn != null && worn.CLSID == (int)EffectID.eid_Speedup
                && worn.Duration == 0 && wornBoost >= 3 && wornBoost <= 10;
            return CarriedCount(hero, "Potion_Speed") + "/" + CarriedCount(hero, "Vial") + "/" + turns
                + "/" + amulet.InUse.ToString().ToLowerInvariant() + "/" + wornSpeedup.ToString().ToLowerInvariant()
                + "/" + hero.Effects.Count + "/" + (hero.Speed - baseline == temporaryBoost + wornBoost).ToString().ToLowerInvariant();
        }

        private static int InvulnerabilityTurns(NWCreature target)
        {
            Effect effect = target.Effects.FindEffectByID(EffectID.eid_Invulnerable);
            return effect == null ? 0 : effect.Duration;
        }

        private static string DurationRange(int turns)
        {
            return turns >= 100 && turns <= 150 ? "100-150" : turns.ToString(CultureInfo.InvariantCulture);
        }

        private static string ProtectionState(MeleeProbe attacker, NWCreature target)
        {
            return attacker.DamageAgainst(target) + "/" + CarriedCount(target, "Potion_Invulnerability")
                + "/" + CarriedCount(target, "Vial") + "/" + target.Effects.Count;
        }

        private static void CompareWishing(string stdout, NWGameSpace game, List<DiffCheck> checks)
        {
            Player hero = game.Player;
            hero.CLSID = GlobalVars.cid_Viking;
            hero.SetGlobalPos(GlobalVars.Layer_Midgard, 0, 0, true);
            hero.SetPos(2, 2);
            hero.CurrentField.GetTile(2, 2).Background = PlaceID.pid_Floor;
            hero.State = CreatureState.Alive;

            const string eye = "Amulet_SertrudEye:1";
            const string eyeAndSword = eye + ",BlackSword:1";
            const string lifecycle = "3/false/false/->2/true/true/->2/true/false/" + eye
                + ">1/true/true/" + eye + ">1/true/false/" + eyeAndSword
                + ">0/true/true/" + eyeAndSword + ">0/true/false/" + eyeAndSword
                + ">gone/-/false/" + eyeAndSword;
            const string quantity = "1/false/false/->0/true/true/->0/true/false/";
            const string bags = "RedBag:1,RedBag:1";
            const string music = "Potion_Music:1," + bags;
            const string awards = "4/false/false/->3/true/true/->3/true/false/RedBag:1"
                + ">2/true/true/RedBag:1>2/true/false/" + bags
                + ">1/true/true/" + bags + ">1/true/false/" + music
                + ">0/true/true/" + music + ">0/true/false/Potion_Music:1,Potion_SecondLife:1," + bags;
            try {
                CheckWish(stdout, checks, "wand-lifecycle", lifecycle, lifecycle,
                    WishTrace(hero, true, "amulet of Sertrud Eye", "Mjollnir", "unknown wishing test item"));
                CheckWish(stdout, checks, "multiword-quantity", quantity + "GreenLump:3", quantity + "GreenLump:3",
                    WishTrace(hero, false, "3 green lump"));
                CheckWish(stdout, checks, "invalid-multiword-quantity", quantity + "GreenLump:3", quantity + "-",
                    WishTrace(hero, false, "3 green unknown"));
                CheckWish(stdout, checks, "paper-funnel", quantity + "PaperFunnel:1", quantity + "PaperFunnel:1",
                    WishTrace(hero, false, "paper funnel"));
                CheckWish(stdout, checks, "switch-bodies", quantity + "Lodestone:1", quantity + "Lodestone:1",
                    WishTrace(hero, false, "scroll of switch bodies"));
                CheckWish(stdout, checks, "bags-and-potions", awards, awards,
                    WishTrace(hero, false, "Red bag", "Red bag", "potion of music", "potion of second life"));
            } finally {
                hero.LeaveField();
            }
        }

        private static void CheckWish(string stdout, List<DiffCheck> checks, string scenario,
                                      string expectedJava, string expectedCsharp, string cs)
        {
            string key = "wish:" + scenario;
            string java = ParseStrKV(stdout, key);
            string detail = "charges/identified/prompt/awards " + java;
            if (expectedJava != expectedCsharp) {
                detail = "KNOWN_DIFF quantity with an invalid name, Java " + java + " vs C# " + cs;
            }
            checks.Add(java == expectedJava && cs == expectedCsharp
                ? DiffCheck.Pass(key, detail)
                : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs
                    + ", expected Java " + expectedJava + " and C# " + expectedCsharp));
        }

        private static string WishTrace(Player hero, bool exhaust, params string[] answers)
        {
            var host = (TestHost)GlobalVars.nwrHost;
            Item wand = Give(hero, "Wand_Wishing", answers.Length);
            wand.Identified = false;
            try {
                var trace = new List<string> { WishState(hero, host) };
                foreach (string answer in answers) {
                    hero.UseItem(wand, null);
                    trace.Add(WishState(hero, host));
                    host.Answer(answer);
                    trace.Add(WishState(hero, host));
                }
                if (exhaust) {
                    hero.UseItem(wand, null);
                    trace.Add(WishState(hero, host));
                }
                return string.Join(">", trace);
            } finally {
                hero.Items.Clear();
            }
        }

        private static string WishState(Player hero, TestHost host)
        {
            Item wand = hero.FindItem("Wand_Wishing");
            var awards = new List<string>();
            for (int i = 0; i < hero.Items.Count; i++) {
                Item item = hero.Items[i];
                if (item != wand) awards.Add(item.Entry.Sign + ":" + item.Count);
            }
            awards.Sort(StringComparer.Ordinal);
            string charges = wand == null ? "gone/-" : wand.Bonus + "/" + wand.Identified.ToString().ToLowerInvariant();
            return charges + "/" + (host.PendingInput != null).ToString().ToLowerInvariant() + "/"
                + (awards.Count == 0 ? "-" : string.Join(",", awards));
        }

        private static int CarriedCount(NWCreature creature, string sign)
        {
            int count = 0;
            for (int i = 0; i < creature.Items.Count; i++) {
                Item item = creature.Items[i];
                if (item.Entry.Sign == sign) count += item.Count;
            }
            return count;
        }

        // Stop at the first transfer request, before any world or map callbacks.
        private sealed class TransferRequest : Exception
        {
            public TransferRequest(string trace) : base(trace) { }
        }

        private sealed class TravelProbe : NWCreature
        {
            public TravelProbe() : base(null, null) { }

            public override bool IsPlayer { get { return true; } }

            public override void TransferTo(int layer, int fx, int fy, int px, int py, ExtRect area,
                                            bool obligatory, bool controlled)
            {
                throw new TransferRequest(layer + "/" + fx + "/" + fy + "/" + px + "/" + py
                    + "/" + (obligatory ? 1 : 0) + "/" + (controlled ? 1 : 0));
            }
        }

        private static void CompareTravel(string stdout, List<DiffCheck> checks, string scenario, string sign,
                                          string origin, ItemState state, bool confused)
        {
            string key = "travel:" + scenario;
            string java = ParseStrKV(stdout, key);
            using (var reader = new TravelProbe()) {
                reader.LayerID = GlobalVars.nwrDB.FindEntryBySign(origin).GUID;
                if (confused) AddEffects(reader, "Confusion");
                Item scroll = Give(reader, sign, 0);
                scroll.State = state;
                var id = scroll.Entry.Effects[0].EffID;
                try {
                    EffectsData.dbEffectProcs[(int)id].Proc(id, reader, scroll, state, InvokeMode.im_Use, null);
                    checks.Add(DiffCheck.Fail(key, "No C# travel request"));
                } catch (TransferRequest request) {
                    string cs = id + "/" + request.Message;
                    checks.Add(java == cs
                        ? DiffCheck.Pass(key, "Java+C# effect/layer/field/tile/obligatory/controlled " + java)
                        : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
                }
            }
        }

        private static string RuxiconContact(NWGameSpace game, string weapon)
        {
            using (var hero = BareViking(game))
            using (var ruxicon = new NWCreature(game, null)) {
                hero.Body = new HumanBody(hero);
                hero.HPCur = hero.HPMax = 100;
                Item[] gear = { Give(hero, "LeatherArmor", 2), Give(hero, "Shield_1", 3),
                    Give(hero, "Mace", 4), Give(hero, "SilverSword", 5) };
                foreach (Item item in gear) {
                    string sign = item.Entry.Sign;
                    if (weapon != null && (sign == "LeatherArmor" || sign == "Shield_1" || sign == weapon))
                        hero.WearItem(item);
                }
                int armor = hero.ArmorClass;
                string gearBefore = ContactGear(hero, gear);
                var field = hero.CurrentField;
                field.GetTile(3, 2).Background = PlaceID.pid_Floor;
                ruxicon.CLSID = game.FindDataEntry("Ruxicon").GUID;
                ruxicon.SetGlobalPos(GlobalVars.Layer_Midgard, 0, 0, true);
                ruxicon.SetPos(3, 2);
                ruxicon.State = CreatureState.Alive;
                ruxicon.ToHit = 200;
                ruxicon.DBMin = ruxicon.DBMax = 8;
                hero.CheckTile(true);
                ruxicon.CheckTile(true);
                try {
                    // Chance(100) can miss on a roll of 100. Pin only this attack.
                    bool hit;
                    using (new SeededEngine(61)) {
                        hit = ruxicon.AttackTo(AttackKind.Melee, hero, null, null);
                    }
                    return hit.ToString().ToLowerInvariant() + "/" + (100 - hero.HPCur) + "/" + (hero.ArmorClass == armor).ToString().ToLowerInvariant()
                        + "/" + gearBefore + "/" + (gearBefore == ContactGear(hero, gear)).ToString().ToLowerInvariant();
                } finally {
                    ruxicon.CheckTile(false);
                    ruxicon.LeaveField();
                    hero.CheckTile(false);
                    hero.LeaveField();
                }
            }
        }

        private static string ContactGear(Player hero, Item[] gear)
        {
            var trace = new List<string>();
            foreach (Item item in gear) {
                trace.Add(CarriedCount(hero, item.Entry.Sign) + ":" + item.InUse.ToString().ToLowerInvariant()
                    + ":" + item.Bonus + ":" + item.State);
            }
            return string.Join(",", trace);
        }

        private static Item Give(NWCreature c, string sign, int bonus)
        {
            var item = new Item(null, null);
            item.CLSID = GlobalVars.nwrDB.FindEntryBySign(sign).GUID;
            item.State = ItemState.is_Normal;
            item.Identified = true;
            item.Bonus = bonus;
            item.Count = 1;
            c.AddItem(item);
            return item;
        }

        private static string Recharge(string scenario, int charges)
        {
            using (var c = new NWCreature(null, null)) {
                c.CLSID = GlobalVars.nwrDB.FindEntryBySign("Sage").GUID;
                AddEffects(c, scenario);
                Item wand = Give(c, "Wand_Wishing", charges);
                Item fire = Give(c, "Wand_Fire", 3);
                Item whip = Give(c, "BarbedWhip", 4);
                Item flute = Give(c, "WoodenFlute", 5);
                Item arrow = Give(c, "Arrow", 6);
                UseTargetedScroll(c, "Scroll_Recharging", EffectID.eid_Recharging, wand);
                return wand.Bonus + "/" + fire.Bonus + "/" + whip.Bonus + "/" + flute.Bonus + "/" + arrow.Bonus;
            }
        }

        private static void CompareRechargeUse(string stdout, Player reader, List<DiffCheck> checks, string scenario,
                                               string targetSign, int charges, bool confused, string expected,
                                               params ItemState[] states)
        {
            string key = "recharge-use:" + scenario;
            string java = ParseStrKV(stdout, key);
            var host = (TestHost)GlobalVars.nwrHost;
            Give(reader, "Wand_Wishing", charges);
            Give(reader, "Wand_Fire", 3);
            Give(reader, "Arrow", 6).Count = 7;
            if (confused) AddEffects(reader, "Confusion");
            try {
                var trace = new List<string>();
                foreach (ItemState state in states) {
                    Item scroll = Give(reader, "Scroll_Recharging", 0);
                    scroll.State = state;
                    string before = RechargeInventory(reader);
                    reader.UseItem(scroll, null);
                    var request = host.PendingTarget;
                    if (request == null || request.Source != scroll || request.EffID != EffectID.eid_Recharging
                        || request.InvMode != InvokeMode.im_Use || request.Ext.Valid
                        || !request.Ext.IsRequire(EffectParams.ep_Item)) {
                        checks.Add(DiffCheck.Fail(key, "Expected an unanswered C# Recharging item request"));
                        return;
                    }
                    string pending = RechargeInventory(reader);
                    int messages = host.Messages.Count;
                    host.AnswerItemTarget(reader.FindItem(targetSign));
                    if (host.PendingTarget != null || host.Messages.Count != messages + 1) {
                        checks.Add(DiffCheck.Fail(key, "Expected one C# Recharging message after the answer"));
                        return;
                    }
                    trace.Add(state + ":" + before + ">" + pending + ">" + RechargeInventory(reader));
                }
                string cs = string.Join(",", trace);
                checks.Add(java == cs && cs == expected
                    ? DiffCheck.Pass(key, "Java+C# before/pending/answered inventory " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
            } finally {
                if (confused) reader.Effects.Remove(reader.Effects.FindEffectByID(EffectID.eid_Confusion));
                reader.Items.Clear();
            }
        }

        private static string RechargeInventory(NWCreature c)
        {
            var scroll = c.FindItem("Scroll_Recharging");
            var arrow = c.FindItem("Arrow");
            return (scroll == null ? 0 : scroll.Count) + "/" + c.FindItem("Wand_Wishing").Bonus
                + "/" + c.FindItem("Wand_Fire").Bonus + "/" + arrow.Bonus + "/" + arrow.Count;
        }

        private static void UseTargetedScroll(NWCreature c, string sign, EffectID expected, Item item)
        {
            Item scroll = Give(c, sign, 0);
            var id = scroll.Entry.Effects[0].EffID;
            EffectExt ext = null;
            bool ready = Effect.InitParams(id, c, scroll, InvokeMode.im_Use, ref ext);
            using (ext) {
                if (id != expected || ready || !ext.IsRequire(EffectParams.ep_Item))
                    throw new InvalidOperationException("Expected " + sign + " to request an item");
                ext.SetParam(EffectParams.ep_Item, item);
                if (!ext.Valid) throw new InvalidOperationException("Missing " + sign + " parameters");
                EffectsData.dbEffectProcs[(int)id].Proc(id, c, scroll, scroll.State, InvokeMode.im_Use, ext);
            }
        }

        // AttackTo checks this predicate before hit chance and damage.
        private static void CompareAspenth(string stdout, List<DiffCheck> checks, string scenario, string sign,
                                           string scroll, EffectID effect, string expected)
        {
            string key = "aspenth:" + scenario;
            string java = ParseStrKV(stdout, key);
            using (var viking = new NWCreature(null, null))
            using (var aspenth = new NWCreature(null, null))
            using (var rat = new NWCreature(null, null)) {
                viking.CLSID = GlobalVars.nwrDB.FindEntryBySign("Viking").GUID;
                Item weapon = Give(viking, sign, 0);
                if (scroll != null) UseTargetedScroll(viking, scroll, effect, weapon);

                aspenth.CLSID = GlobalVars.nwrDB.FindEntryBySign("Aspenth").GUID;
                rat.CLSID = GlobalVars.nwrDB.FindEntryBySign("Rat").GUID;
                var canBeDefeated = typeof(NWCreature).GetMethod("CanBeDefeated",
                    BindingFlags.Static | BindingFlags.NonPublic);
                bool magic = weapon.Entry.Flags.Contains(ItemFlags.if_MagicWeapon);
                bool aspenthEligible = (bool)canBeDefeated.Invoke(null, new object[] { aspenth, weapon, null });
                bool ratEligible = (bool)canBeDefeated.Invoke(null, new object[] { rat, weapon, null });
                string bonus = weapon.Bonus > 0 ? "positive" : weapon.Bonus.ToString(CultureInfo.InvariantCulture);
                string cs = weapon.Entry.Sign + "/" + weapon.State + "/" + bonus
                    + "/" + magic.ToString().ToLowerInvariant() + "/" + aspenthEligible.ToString().ToLowerInvariant()
                    + "/" + ratEligible.ToString().ToLowerInvariant();
                checks.Add(java == cs && cs == expected
                    ? DiffCheck.Pass(key, "Java+C# sign/state/bonus/magic/Aspenth/Rat " + java)
                    : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs + ", expected " + expected));
            }
        }

        // Follow the database effect through the player's parameter check. Stop before use.
        private static string Target(string sign, int music)
        {
            using (var c = new NWCreature(null, null))
            using (var item = new Item(null, null)) {
                c.SetAbility(AbilityID.Ab_MusicalAcuity, music);
                item.CLSID = GlobalVars.nwrDB.FindEntryBySign(sign).GUID;
                item.State = ItemState.is_Normal;
                var id = item.Entry.Effects[0].EffID;
                EffectExt ext = null;
                bool ready = Effect.InitParams(id, c, item, InvokeMode.im_Use, ref ext);
                using (ext) {
                    string result = ready ? "ready" : "wait";
                    if (ext.IsRequire(EffectParams.ep_Land)) {
                        result += "/land";
                        ext.SetParam(EffectParams.ep_Land, GlobalVars.Land_Valhalla);
                    }
                    if (ext.IsRequire(EffectParams.ep_Direction)) {
                        result += "/direction";
                        ext.SetParam(EffectParams.ep_Direction, Directions.DtWest);
                    }
                    return id + "/" + result + (ext.Valid ? "/ok" : "/missing");
                }
            }
        }

        private static string ResistanceTrace(string scenario)
        {
            using (var c = new NWCreature(null, null)) {
                if (scenario == "mixed-ray") c.SetAbility(AbilityID.Resist_Ray, 1);
                bool duplicate = scenario == "double-heat";
                if (duplicate) c.SetAbility(AbilityID.Resist_Heat, 1);
                var first = AbilityID.Resist_Heat;
                var second = duplicate ? first : AbilityID.Resist_Cold;
                var trace = new List<string> { Resistance(c) };
                ChangeAbility(c, first, InvokeMode.im_UseBegin);
                trace.Add(Resistance(c));
                ChangeAbility(c, second, InvokeMode.im_UseBegin);
                trace.Add(Resistance(c));
                ChangeAbility(c, first, InvokeMode.im_UseEnd);
                trace.Add(Resistance(c));
                ChangeAbility(c, second, InvokeMode.im_UseEnd);
                trace.Add(Resistance(c));
                return string.Join(",", trace);
            }
        }

        // Match the Java handler inputs. Separate C# tests wear the actual rings.
        private static void ChangeAbility(NWCreature c, AbilityID ability, InvokeMode mode)
        {
            using (var ext = new EffectExt()) {
                ext.SetParam(EffectParams.ep_ItemExt, ability);
                EffectsFactory.e_ChangeAbility(EffectID.eid_ChangeAbility, c, null, ItemState.is_Normal, mode, ext);
            }
        }

        private static string Resistance(NWCreature c)
        {
            return c.GetAbility(AbilityID.Resist_Heat) + "/" + c.GetAbility(AbilityID.Resist_Cold)
                + "/" + (c.HasAffect(EffectID.eid_FireTrap) ? "F" : "-")
                + (c.HasAffect(EffectID.eid_FrostTrap) ? "C" : "-")
                + (c.HasAffect(EffectID.eid_Fire) ? "F" : "-")
                + (c.HasAffect(EffectID.eid_Ice) ? "C" : "-");
        }

        // Zero armor isolates strength and phasing from C#'s melee defense rule.
        private sealed class MeleeProbe : NWCreature
        {
            public MeleeProbe() : base(null, null) { }

            public int DamageAgainst(NWCreature target)
            {
                return CalcAttackInfo(AttackKind.Melee, target, null, null).Damage;
            }

            public string Trace(string scenario)
            {
                CLSID = GlobalVars.cid_Viking;
                ToHit = 50;
                DBMin = DBMax = 20;
                AddEffects(this, scenario);
                using (var target = new NWCreature(null, null)) {
                    target.CLSID = GlobalVars.nwrDB.FindEntryBySign("Rat").GUID;
                    target.ArmorClass = 0;
                    var trace = new List<string>();
                    foreach (int strength in new[] { 17, 18, 19, 28, 29 }) {
                        Strength = strength;
                        var info = CalcAttackInfo(AttackKind.Melee, target, null, null);
                        trace.Add(info.ToHit + "/" + info.Damage);
                    }
                    return string.Join(",", trace);
                }
            }
        }

        private sealed class ShootingProbe : NWCreature
        {
            public ShootingProbe() : base(null, null) { }

            private Item Stock(string sign, ushort count)
            {
                var item = new Item(null, null);
                item.CLSID = GlobalVars.nwrDB.FindEntryBySign(sign).GUID;
                item.State = ItemState.is_Normal;
                item.Bonus = 0;
                item.Count = count;
                AddItem(item);
                return item;
            }

            private string Supply(Item bow)
            {
                return GetAmmoCount(bow) + "/" + GetWeaponRange(bow) + "/" + GetWeaponDamage(bow);
            }

            public string Trace(string role, string sign)
            {
                CLSID = GlobalVars.nwrDB.FindEntryBySign(role).GUID;
                bool trained = role == "Woodsman";
                Strength = trained ? 16 : 14;
                Luck = 10;
                Level = 1;
                SetAbility(AbilityID.Ab_LongBow, trained ? 50 : 0);
                SetAbility(AbilityID.Ab_CrossBow, trained ? 30 : 0);
                using (var target = new NWCreature(null, null)) {
                    target.CLSID = GlobalVars.nwrDB.FindEntryBySign("WeirdFume").GUID;
                    target.ArmorClass = 20;
                    Item bow = Stock(sign, 1);
                    Stock("Arrow", 16);
                    string result = Supply(bow);
                    Stock("Bolt", 9);
                    result += "," + Supply(bow);
                    Item ammo = GetWeaponAmmo(bow);
                    using (ammo.GetSeveral(ammo.Count - 1)) {
                        result += "," + Supply(bow);
                    }
                    // Damage rolls are independent. Compare only the hit score of a visible target.
                    result += "," + ammo.Entry.Sign + "/" + CalcAttackInfo(AttackKind.Shoot, target, bow, ammo).ToHit;
                    bow.Bonus = 2;
                    result += "/" + CalcAttackInfo(AttackKind.Shoot, target, bow, ammo).ToHit;
                    ammo.Bonus = 3;
                    result += "/" + CalcAttackInfo(AttackKind.Shoot, target, bow, ammo).ToHit;
                    DeleteItem(ammo);
                    return result + "," + Supply(bow);
                }
            }
        }

        // A bare Viking entry supplies walking but no generated stats or inventory.
        // Compare CanMove on three tiles without taking a turn or ticking effects.
        private static string WellTrace(int swimming)
        {
            using (var field = new NWField(null, null, new ExtPoint()))
            using (var c = new NWCreature(null, null)) {
                field.GetTile(1, 1).Background = PlaceID.pid_Floor;
                field.GetTile(2, 1).Background = PlaceID.pid_Water;
                field.GetTile(3, 1).Background = PlaceID.pid_Rock;
                c.CLSID = GlobalVars.cid_Viking;
                c.SetAbility(AbilityID.Ab_Swimming, swimming);
                var trace = new List<string> { Movement(c, field) };
                AddEffects(c, "Phase");
                trace.Add(Movement(c, field));
                AddEffects(c, "Sail");
                trace.Add(Movement(c, field));
                c.Effects.Remove(c.Effects.FindEffectByID(EffectID.eid_Phase));
                trace.Add(Movement(c, field));
                c.Effects.Remove(c.Effects.FindEffectByID(EffectID.eid_Sail));
                trace.Add(Movement(c, field));
                return string.Join(",", trace);
            }
        }

        private static string Movement(NWCreature c, NWField field)
        {
            return (c.CanMove(field, 1, 1) ? "F" : "-") + (c.CanMove(field, 2, 1) ? "W" : "-")
                + (c.CanMove(field, 3, 1) ? "R" : "-") + "/" + c.Speed;
        }

        // Quote unowned stock in both directions. Replace the rolled bonus
        // after assigning the database entry, just as in the Java probe.
        private static void CompareQuote(string stdout, List<DiffCheck> checks, NWCreature trader,
            string sign, ushort count, int bonus)
        {
            string key = "price:" + sign + ":" + count + ":" + bonus;
            string java = ParseStrKV(stdout, key);
            var trace = new List<string>();
            using (var customer = new NWCreature(null, null))
            using (var item = new Item(null, null)) {
                item.CLSID = GlobalVars.nwrDB.FindEntryBySign(sign).GUID;
                item.Count = count;
                item.Bonus = bonus;
                foreach (var state in new[] { ItemState.is_Normal, ItemState.is_Blessed, ItemState.is_Cursed }) {
                    item.State = state;
                    foreach (bool known in new[] { false, true }) {
                        item.Identified = known;
                        trace.Add(item.Price + "/" + item.GetTradePrice(customer, trader) + "/" +
                            item.GetTradePrice(trader, customer));
                    }
                }
            }
            string cs = string.Join(",", trace);
            checks.Add(java == cs
                ? DiffCheck.Pass(key, "Java+C# list/buy/resell " + java)
                : DiffCheck.Fail(key, "Java " + java + " vs C# " + cs));
        }

        // Match the Java probe's fresh effect list without a world, ticking or RNG.
        private static bool HasTurn(string scenario)
        {
            using (var creature = new NWCreature(null, null)) {
                AddEffects(creature, scenario);
                return creature.HasTurn();
            }
        }

        private static void AddEffects(NWCreature creature, string scenario)
        {
            if (scenario == "none") return;
            foreach (string name in scenario.Split(',')) {
                var id = (EffectID)Enum.Parse(typeof(EffectID), "eid_" + name);
                creature.Effects.Add(new Effect(null, creature, id, null, EffectAction.ea_Persistent, 1, 1));
            }
        }

        // HP is a positive control for the recovery calls while MP is depleted.
        // Match the Java probe without advancing effect durations or world turns.
        private sealed class RecoveryProbe : NWCreature
        {
            public RecoveryProbe() : base(null, null) { }

            public string Trace(string scenario)
            {
                Strength = 12;
                HPMax = 10;
                HPCur = 7;
                MPMax = 5;
                MPCur = 0;
                AddEffects(this, scenario);
                string result = HPCur + "/" + MPCur;
                for (int i = 0; i < 4; i++) {
                    Recovery();
                    result += "," + HPCur + "/" + MPCur;
                }
                return result;
            }
        }

        // Match the Java probe. Stop before the world-dependent expiry callback.
        private static string SpeedTrace(bool equipped, bool timed)
        {
            using (var c = new NWCreature(null, null)) {
                int start = c.Speed;
                object source = new object();
                const EffectID id = EffectID.eid_Speedup;
                if (equipped)
                    c.Effects.Add(new Effect(null, c, id, source, EffectAction.ea_Persistent, 0, 6));
                if (timed)
                    c.Effects.Add(new Effect(null, c, id, null, EffectAction.ea_Persistent, 4, 8));
                var trace = new List<int> { c.Speed - start };
                for (int i = 0; i < 3; i++) {
                    c.Effects.Execute();
                    trace.Add(c.Speed - start);
                }
                if (equipped) c.DoneEffect(id, source);
                trace.Add(c.Speed - start);
                trace.Add(c.Effects.Count);
                return string.Join(",", trace);
            }
        }

        private static void RunCsharpOps(string repoRoot, NWGameSpace game, List<DiffCheck> checks)
        {
            SaveLoadScenarios.CopyFixtureToSlot(repoRoot, "slot8", SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);

            PlayerSnapshot meta = PlayerSnapshot.Capture(game.Player);
            if (string.IsNullOrEmpty(meta.Name) || meta.HPMax <= 0) {
                checks.Add(DiffCheck.Fail("cs:player-metadata", "invalid snapshot name/hp"));
            } else {
                checks.Add(DiffCheck.Pass("cs:player-metadata",
                    "name=" + meta.Name + " hp=" + meta.HPCur + "/" + meta.HPMax +
                    " items=" + meta.ItemCount + " pos=(" + meta.PosX + "," + meta.PosY + ")" +
                    " effects=" + meta.EffectCount));
            }

            int itemsBefore = game.Player.Items.Count;
            Item potion = TestWorld.SpawnItem(game.Player, "Potion_Curing", 1, true);
            if (potion == null || game.Player.Items.Count != itemsBefore + 1) {
                checks.Add(DiffCheck.Fail("cs:item-spawn", "Potion_Curing spawn failed"));
            } else {
                checks.Add(DiffCheck.Pass("cs:item-spawn",
                    "Potion_Curing items " + itemsBefore + "→" + game.Player.Items.Count));
            }

            PlayerSnapshot before = PlayerSnapshot.Capture(game.Player);
            game.SaveGame(SaveLoadScenarios.TestSlot);
            game.LoadGame(SaveLoadScenarios.TestSlot);
            PlayerSnapshot after = PlayerSnapshot.Capture(game.Player);
            try {
                before.AssertMatches(after, "cs:save-load");
                if (after.EffectCount != before.EffectCount) {
                    throw new InvalidOperationException("effect count mismatch");
                }
                checks.Add(DiffCheck.Pass("cs:save-load-roundtrip",
                    "hp=" + after.HPCur + " items=" + after.ItemCount + " effects=" + after.EffectCount));
            } catch (Exception ex) {
                checks.Add(DiffCheck.Fail("cs:save-load-roundtrip", ex.Message));
            }

            LogAssert.RequireLogMarkers(HarnessBootstrap.LogPath, "playerLoad(): ok", "terrainsLoad(): ok");
            checks.Add(DiffCheck.Pass("cs:load-log-markers", "playerLoad/terrainsLoad ok"));
        }

        private static void WriteReport(string path, List<DiffCheck> checks)
        {
            var jb = new JsonBuilder();
            jb.BeginObject();
            jb.Property("generated", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
            jb.Property("issue", 18);
            jb.Key("checks");
            jb.BeginArray();
            for (int i = 0; i < checks.Count; i++) {
                jb.BeginObject();
                jb.Property("name", checks[i].Name);
                jb.Property("ok", checks[i].Ok);
                jb.Property("detail", checks[i].Detail ?? "");
                jb.EndObject();
            }
            jb.EndArray();
            int fail = 0;
            for (int i = 0; i < checks.Count; i++) {
                if (!checks[i].Ok) fail++;
            }
            jb.Property("failed", fail);
            jb.Property("total", checks.Count);
            jb.EndObject();
            File.WriteAllText(path, jb.ToString(), Encoding.UTF8);
        }

        private static string Sha256Hex(byte[] data)
        {
            using (var sha = SHA256.Create()) {
                byte[] hash = sha.ComputeHash(data);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++) {
                    sb.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
                }
                return sb.ToString();
            }
        }

        private static int ParseIntKV(string text, string key)
        {
            string line = FindLine(text, key + "=");
            if (line == null) {
                throw new InvalidOperationException("missing " + key);
            }
            return int.Parse(line.Substring(key.Length + 1).Trim(), CultureInfo.InvariantCulture);
        }

        private static string ParseStrKV(string text, string key)
        {
            string line = FindLine(text, key + "=");
            if (line == null) {
                throw new InvalidOperationException("missing " + key);
            }
            return line.Substring(key.Length + 1).Trim();
        }

        private static string FindLine(string text, string prefix)
        {
            using (var reader = new StringReader(text)) {
                string line;
                while ((line = reader.ReadLine()) != null) {
                    if (line.StartsWith(prefix, StringComparison.Ordinal)) {
                        return line;
                    }
                }
            }
            return null;
        }

        private struct DiffCheck
        {
            public string Name;
            public bool Ok;
            public string Detail;

            public static DiffCheck Pass(string name, string detail)
            {
                return new DiffCheck { Name = name, Ok = true, Detail = detail };
            }

            public static DiffCheck Fail(string name, string detail)
            {
                return new DiffCheck { Name = name, Ok = false, Detail = detail };
            }
        }
    }
}
