# Strategy guide experiments

See the [coverage register](guide-coverage.md) for test groups and chapter review. Use this register to choose work, run related tests and see what is still unverified. Printed page numbers come from the [local guide](strategy-guide-tests.md), two pages behind the PDF viewer. The introduction on p. 1 sets context. The register samples the playable material on pp. 2–64. A page reference identifies an idea, never a claim that the whole page passes.

```sh
python3 dev_info/guide_cases.py --check
python3 dev_info/guide_cases.py --next --topic polymorph
python3 dev_info/guide_cases.py --run --topic alchemy --topic remedies
python3 dev_info/guide_cases.py --report /path/to/validation/headless.log
```

Select topics together to take their union. A run uses the [isolated harness](test-harness.txt) once for all selected fixture classes. Other tests in those classes run too. Only exact linked methods count toward the report. Use the same topic filters on a partial log. A missing or failed method fails the report. Full runs already capture the evidence. The PDF is unnecessary to run tests.

## How to add a case

1. Give one falsifiable interaction a permanent ID. List all relevant topics on that row. Start with the highest-risk **Next** interaction in the current area. Prioritize lost items, irreversible state and progression blockers. **Compare** marks a DOS claim or unclear design choice requiring evidence before a behavior change.
2. Apply the [oracle policy](test-oracle-policy.txt). Choose a state that crosses a boundary, a control on the other side and the cheapest reproducible action. Check the effect and what it cost, including turns, charges, ownership and bystanders. Reload around a transition when persistence matters. For random behavior save the seed, setup, outcome and engine log.
3. Start with a supplied kit or controlled fight. Replace the status with one registered `Fixture.Method` once the test passes. Split further claims into separate IDs. Keep the staged inputs explicit. Compare Java for shared operations when possible. Track earned routes and SDL independently in the [matrix](gameplay-test-matrix.md). A setup that spawns an item proves nothing about obtaining it.
4. For broader coverage, enumerate the item, effect and creature catalogs, join rows by database sign and track missing entries. For each family vary source, blessing, target, immunity and inventory location in pairs before expanding rare combinations. A database entry or a menu opening alone is insufficient evidence of gameplay.

## Professions, learned skills and powers

[Class switching research](class-progression.md) separates total XP, profession training and the starting kit. CLASS-01 stages XP two points below the next level in each new world. SKILL-01 through SKILL-03 and SKILL-06 through SKILL-07 supply potions. SKILL-04 stages travel and controls two Knowledge rolls using scrolls collected in Gods Fortress. Their acquisition paths remain separate.

| ID | Pages | Topics | Experiment and observable result | Evidence |
| --- | --- | --- | --- | --- |
| CLASS-01 | 46,48-49 | classes skills | Alchemist, Sage and Conjurer wear armor and cross level 10 to 11 by drinking experience. Each keeps their specialty and armor after reload. | GuideProgressionTests.AlchemistSageAndConjurer_LevelUpAndRetainStartingSpecialties |
| CLASS-02 | 46 | classes skills | At mastery decline once, accept later, return to Sage. Track class levels, skills, gear, XP and the same quest journal through saves. | Compare #101 |
| CLASS-03 | 46-49 | classes combat | Compare Viking, Woodsman and Blacksmith gains at identical XP against the first three. Check attacks, bow skill and ironworking separately. | Next |
| CLASS-04 | 48-49 | classes | Last reachable XP threshold gives one level without wrapping. | NumericRoundtripTests.ExperienceAtLastReachableLevel_StillAwardsOneLevel |
| SKILL-01 | 34,47 | skills powers | Compare inspecting a guard before and after learning Diagnosis. Verify actual target HP on a fresh load. | GuideProgressionTests.DiagnosisPotion_SkillReportsTargetHealthAfterReload |
| SKILL-02 | 34,47,61 | skills powers locations | Water blocks movement. Learn Terraforming, reload, choose grass via the menu tile ID and step onto it. | GuideProgressionTests.GeologyPotion_TerraformingMakesWaterWalkableAfterReload |
| SKILL-03 | 34,42,47,61 | powers magic locations | Learn music, reload and choose a visited village on the glass ocarina. | GuideProgressionTests.MusicPotion_AllowsChoosingAVisitedLandAfterReload |
| SKILL-04 | 27-31,47 | skills classes | Read two fortress Knowledge scrolls with controlled rolls. Swimming rises from 0 to 1 to 2. Reload, stop time, dive into Mimer’s Well without a ship and surface. | GuideProgressionTests.KnowledgeTwice_VikingLearnsSwimmingAndEntersWellAfterReload |
| SKILL-05 | 47-48 | skills powers polymorph | Drink Diagnosis, borrow Hill Giant Crush, then restore. Check skill access, turns and MP before and after. | TransformationTests.LearnedDiagnosisAndBorrowedCrush_OnlyLearnedSkillSurvivesRestoration |
| SKILL-06 | 34,47 | skills powers | Drink a supplied Animation potion and reload. Check one turn spent, a vial, and the Viking’s Animation skill rising from zero to one. | GuideProgressionTests.AnimationPotion_GrantsItsConfiguredSkillAndLeavesAVialAfterReload |
| SKILL-07 | 34,47 | skills powers | Learn Animation, cancel, target the vial and try a corpse with no free landing. Reload and open one tile. Each attempt costs one turn at zero MP and only success consumes the corpse. | RevivalTests.LearnedAnimation_BlockedCorpseCanBeRetriedAfterReload |
| SPELL-01 | 30,33,47 | spells skills | Insufficient MP preserves a recall mark. A scroll uses it after reload. | RecallTests.SetRecall_InsufficientManaPreservesLastMarker_ScrollUsesItAfterReload |
| SPELL-02 | 33,47 | spells powers | Compare Illusory Self at five and six MP after raising and restoring capacity. | RecallTests.RaiseThenRestoreMagic_EnablesIllusorySelfAtSixMP |
| SPELL-03 | 33,47 | spells classes | Wait 100 turns from zero MP, then drink Restore Magic. Record current regeneration behavior. | RecallTests.SetRecall_OneHundredWaitsLeaveManaEmpty_RestoreMagicRefillsIt |
| SPELL-04 | 33,47-48 | spells | Try all six commands one MP short and at exact cost. Cancel Entomb and Draw Life and reload. Compare current and maximum HP after Draw Life and a melee hit with bare hands, gloves or a mace. | SpellCommandTests.SixSpells_RejectShortManaAndSpendExactCostEvenOnCancellation |
| SPELL-05 | 33,47-48 | spells powers combat | Spend 11 MP on Reflect and receive two Fire wand rays. Compare granted ray reflection. Track hero, shooter, rat behind the hero and both charges. | RayTests.ReflectSpell_LeavesBothFireRaysOnHeroWhileRayReflectRedirectsDamage |
| SPELL-06 | 33,47,57 | spells equipment locations | Collect the Temple amulet. Check Guardians two, four and six tiles away with the amulet loose, worn, removed and after spending 12 MP on Infravision. Reload with the same field of view. | SpellCommandTests.Infravision_TempleAmuletAndSpellLeaveGuardianSightUnchanged |
| SPELL-07 | 33,47 | spells combat | Take the same eight-point melee hit before and after spending 11 MP on Reflect. Check the attacker's HP against the caster's. | SpellCommandTests.Reflect_MeleeStillHitsCasterAndLeavesAttackerUnharmed |
| SPELL-08 | 33,47 | spells terrain | Aim Entomb at open floor, a rat and rock. Check both terrain layers and the occupant after answering. Compare cancelling the target and reloading at zero MP. | SpellCommandTests.Entomb_OpenOccupiedAndBlockedTilesRemainUnchanged |

## Alchemy, food and remedies

Recipe inputs come from `Craft.dbRecipes`. The guide motivates the outcome. Supplying ingredients or a skill potion bypasses gathering and training. Check competing claims about restoration separately. The withering test measures remake HP recovery and poison resistance, while the guide describes strength.

| ID | Pages | Topics | Experiment and observable result | Evidence |
| --- | --- | --- | --- | --- |
| MIX-01 | 33,42,46 | alchemy food | Mix drinking water and green mushroom without a corpse. Preserve a red mushroom, recycled vial and Endurance across reload. | GuideAlchemyTests.EnduranceWithoutCorpse_ConsumesOnlySelectedIngredientsAndSurvivesReload |
| MIX-02 | 31,33,42 | alchemy remedies | Reject a missing vial or ingredient without loss. Mix Curing and Restore Magic into Rejuvenation and retain both emptied containers. | GuideAlchemyTests.RejuvenationRequiresTwoIngredientsAndAnEmptyVial |
| MIX-03 | 34,46 | alchemy powers | Use a dwarf corpse and vary the holy water blessing. Check Mystery, then Second Life, consumed inputs and the effect after drinking. | GuideAlchemyTests.SecondLife_RequiresBlessingAndConsumesCorpseAndPotionContents |
| MIX-04 | 34,46 | alchemy remedies | Brew and drink Second Life, reload, then deliver two fatal hits at 1 HP. The first spends protection and preserves HP and possessions. The second kills the hero and drops the pack. | GuideAlchemyTests.SecondLife_SurvivesReloadAndPreventsExactlyOneFatalHit |
| MIX-05 | 31-34,42,46 | alchemy | Brew the other 13 named formulas, check the product, emptied vials and consumption of selected food and bodies. | GuideAlchemyTests.RemainingRecipes_ConsumeSelectedFoodAndLeaveRegisteredVials |
| MIX-06 | 34,42,46 | alchemy classes skills | Brew Second Life twice across reload with zero, one or two Knowledge lessons. Keep a surplus mushroom and retry after a wrong corpse. Each dose cancels one fatal hit. | GuideAlchemyTests.SecondLife_BrewsTwiceAcrossReloadWithZeroOneOrTwoAlchemyLessons |
| MIX-07 | 34,47,53 | alchemy locations | Use a Flask and the vial from Curing beside the village well and Mimer’s Well. Only the vial fills. Reject open water, reload the well water and drink it. | GuideAlchemyTests.VillageAndMimerWells_FillAVialButNotAFlask |
| MIX-08 | 34,42,46 | alchemy remedies | Repeat an explosive wrong-corpse mix at 1 HP. Second Life protects the first attempt. The next drops both Mystery potions and the unused ingredients. | GuideAlchemyTests.WrongCorpse_TwoExplosionsSpendSecondLifeThenDropBothMixtures |
| MIX-09 | 34,47,53 | alchemy skills locations travel | Reach Alfheim by cursed Traveling. Fill one vial at Music, Diagnosis and Geology pools. Repeat Geology after reload and play a glass ocarina to return to the village. | GuideAlchemyTests.Alfheim_RecycleOneVialToLearnThreePowersAndReturnHome |
| FOOD-01 | 24-26,30 | food scrolls | Eat the slain brown bat and reload. The kobold’s Traveling scroll reaches Asgard while confused. Curing first costs a turn and keeps the Viking in the forest. Check satiety, corpse count and the empty vial. | QuestAcquisitionTests.EatBrownBat_CuringBeforeTravelingKeepsTheVikingInTheForest |
| FOOD-02 | 24-26,46-47 | food powers | Eat two supplied FireDragon corpses, the second while wearing Ashes. Each adds 85 satiety before the turn cost and one heat resistance. Remove the ring after reload. Two points remain through ten waits, Flame and a second reload. | GuideInteractionTests.FireDragonMeals_StackWithAshesAndOutlastRingRemoval |
| FOOD-03 | 4-5,24-25,46,63 | food combat remedies | Eat basilisk and cockatrice remains after Hel dragon meat, Second Life or neither. Check consumption, resistance, the gaze, clay and reload. | GuideInteractionTests.PetrifyingMeals_CompareResistanceSecondLifeAndGazeAfterReload |
| FOOD-04 | 25-26,39-40,63 | food equipment travel | Eat a Knilb or Nymph, then wear and remove Relocation. Compare a ring alone. Track spontaneous moves, costs and remaining effects after reload. | Next |
| CURE-01 | 32,62-63 | remedies | Normal curing removes fever and withering while leaving contamination and lycanthropy. | RemedyTests.NormalCuring_RemovesFeverAndWithering_ButLeavesContaminationAndLycanthropy |
| CURE-02 | 32,62-63 | remedies polymorph | Blessed curing removes lycanthropy, contamination and vertigo but leaves stoning. | RemedyTests.BlessedCuring_RemovesContaminationLycanthropyAndVertigo_ButLeavesStoning |
| CURE-03 | 32,62 | remedies | Compare the last fever tick with and without curing. | RemedyTests.Fever_LastTickIsFatalUnlessCured |
| CURE-04 | 32,62-63 | remedies | Only a blessed cure prevents death on the final contamination turn in this fixture. | RemedyTests.Contamination_LastTickRequiresBlessedCure |
| CURE-05 | 12,31-32,63 | remedies alchemy | Try Rejuvenation before curing withering, then cure, reload and compare blessed and cursed Rejuvenation. | GuideInteractionTests.Withering_BlocksRejuvenationUntilCured |
| CURE-06 | 24,63 | remedies food | Clay restores turn eligibility during petrification. A green lump fails. | RemedyTests.ClayLump_StopsPetrificationAndRestoresTurn_GreenLumpDoesNot |
| CURE-07 | 62-63 | remedies anatomy | Regeneration restores HP as paralysis expires. Normal Curing restores sight despite EyesMissing. After reload only the blessed dose clears both missing-part effects and lets the hero walk. | RemedyTests.RegenerationAndCuring_SeparateSightFromWalkingAfterReload |
| CURE-08 | 62-63 | remedies polymorph | Drink Curing before transformation or walk back for the dropped potion after control returns. Check the vial, XP, equipment and quests through reload. Only a blessed dose prevents relapse on the next selected roll. | ProwlingEffectsTests.CuringBeforeAndAfterTransformation_OnlyBlessedPreventsRelapseAfterReload |
| CURE-09 | 5,63 | remedies polymorph | After a cockatrice gaze, compare actual SDL access to clay and a polymorph item with the direct actions in FOOD-03 and CURE-06. Check costs, control and persistence after reload. | Compare |

## Anatomy, forms and combat

The Weird Fume is adjacent and the engine seed selects the growth outcome. This tests what the attack does, independent of encounter frequency. Creature chapters should expand by attack and countermeasure first, then by species and statistics.

| ID | Pages | Topics | Experiment and observable result | Evidence |
| --- | --- | --- | --- | --- |
| BODY-01 | 39-41,48 | anatomy magic | A hero with ten occupied fingers cannot wear an eleventh ring before or after reload. | EquipmentSlotTests.FullHands_RejectEleventhRingBeforeAndAfterReload |
| BODY-02 | 12,40,48 | anatomy magic powers | Gain a finger from Weird Fume and use the new ring slot after reload. Remove and re-equip the immunity source. | GuideAnatomyTests.WeirdFumeFingerGrowth_AllowsEleventhRingAfterReload |
| BODY-03 | 12,48 | anatomy skills | Gain a third eye and confirm it still appears in diagnosis after reload. | GuideAnatomyTests.WeirdFumeEyeGrowth_RemainsInDiagnosisAfterReload |
| BODY-04 | 12,48 | anatomy combat | Grow 17 fingers and six eyes. Compare melee and bow scores with two, five and six eyes, then apply EyesMissing and reload. Check again with all six eye parts destroyed. | GuideAnatomyTests.WeirdFumeGrowth_CrossesFingerAndEyeThresholdsAndSurvivesReload |
| FORM-01 | 36,48 | polymorph wands | Zap the first of two trees. Verify one Faleryn, one spent charge and an untouched second tree. | GuideInteractionTests.Polymorph_TreeBecomesOneFalerynAndStopsTheRay |
| FORM-02 | 36,48 | polymorph wands | Fire beyond a field edge. Require no creature creation on another map. | RayTests.Polymorph_AtFieldEdgeCannotCreateCreatureOnWrongMap |
| FORM-03 | 28-29,34-36,48 | polymorph anatomy wands | Try a self-directed Polymorph ray and a Transformation potion from one save. Check gear, form, HP, party and learned powers through restoration. | TransformationTests.PotionAndSelfRay_FromOneSave_OnlyPotionChangesForm |
| FORM-04 | 48,62 | polymorph classes anatomy | Grow a finger on a Gnome, equip cursed Ashes and trigger lycanthropy. Save as a werewolf and after reversion. Check body weight (50 → 75 → 50), pack weight, ring ownership and reuse of the restored finger. | LycanthropyEffectsTests.SavedWerewolf_RestoresGnomeAndFreeFingerAfterCursedRingDrops |
| FORM-05 | 36,48 | polymorph wands | Polymorph a staged guard into a Gnome. Both rings and the wand stay in the pack after reload. The curse remains and the two worn resistances end. | RayTests.Polymorph_ItemUserKeepsPackWithoutWornBonusesAfterReload |
| FORM-06 | 36,48 | polymorph wands | Force a Rat instead. Check the same items on the guard’s tile after reload, including the curse and three restoration charges. | RayTests.Polymorph_RatDropsPackWithoutWornBonusesAfterReload |
| FORM-07 | 62-63 | polymorph quests | Save Thokk as a werewolf in another field. Verify her return after expiry and the occupant of her original tile. | ProwlingEffectsTests.SavedWerewolf_ExpiresLikeUninterruptedThokkInAnotherField |
| FORM-08 | 48,62 | polymorph anatomy | Stage lycanthropy with a cursed mace and Ashes ring. Check bare stats, ground ownership, pickup, reload and the curse after re-equipping. Viking and werewolf have the same listed weight. | LycanthropyEffectsTests.Lycanthropy_DropsCursedGearWithoutRestoringItsBonusesAfterReload |
| FORM-09 | 34-36,48 | polymorph wands | Aim a supplied Polymorph wand at the caster’s tile. Check the charge before the target answer, one turn, XP, tile occupancy and reload. The caster stays human. | RayTests.Polymorph_AimingAtPlayerTileSpendsOneChargeAndCanReload |
| FORM-10 | 34,38,48 | polymorph anatomy wands equipment | Drop food before drinking. Compare a Hill Giant’s gear with the Ice Dragon’s drops. Restore one tile away for one charge. Reload, return and recover the original bag and cursed gear. | TransformationTests.WieldedRestoration_RepeatedChangesKeepDropsOnOriginalTileUntilPickup |
| FORM-11 | 34,38 | polymorph wands | As an Ice Dragon, try the dropped Curing potion and a second Transformation dose. Check the wielded wand and the cost of changing form again. | TransformationTests.RestrictedForm_DrinksDroppedSecondDose_ProtectsOnlyWieldedWand |
| FORM-12 | 27,48 | polymorph scrolls equipment | Read Switch Bodies with the rat and giant in either order. Confusion selects the rat. Check XP, both tiles, party, cursed ring and two packed doses through reload. | SwitchBodiesTests.StrongAndWeak_EitherOrder_ConfusionSelectsRatInsteadOfGiant |
| FORM-13 | 27,48 | polymorph scrolls | Read alone and as the strongest. Spend a scroll and a turn each. Under Confusion read from a bag with one rat present. Check the emptied bag and new body. | SwitchBodiesTests.AloneOrStrongest_SpendsScrollWithoutSwitchingUnlessConfusedWithRat |
| FORM-14 | 27,48 | polymorph scrolls equipment | Recruit the strongest candidate. Read the scroll. Check the guard’s equipment, old mace and one party member immediately and after reload. | SwitchBodiesTests.SelectedEscort_LeavesPartyWhenItsBodyBecomesThePlayer |
| FORM-15 | 27,34,38 | polymorph scrolls potions wands | Try switching while a Hill Giant. Check the scroll, vial and save. Reload and use one Restoration charge. See #119. | SwitchBodiesTests.PotionThenSwitch_KeepsTheScrollAndRestorableForm |
| FORM-16 | 27,34 | polymorph scrolls potions | Switch to a rat carrying Transformation. Try the dose immediately or after reload. Keep the dose and reload the rat without a vial. See #119. | SwitchBodiesTests.SwitchThenPotion_KeepsTheDoseAndSwitchedBody |
| FORM-17 | 27 | polymorph scrolls | Reload to put the rat before the Viking in field order. A confused read must still select the rat and spend one scroll. | SwitchBodiesTests.ConfusedRead_AfterReloadStillSelectsOnlyWeakerTarget |
| FORM-18 | 27,37,50 | scrolls wishes | Request Switch Bodies with Wishing and try rewriting Identification into it. Compare rewriting the original away. Check charges, paper, skill, learning and reload. | Compare |
| FOE-01 | 2-5,13-17,63 | combat remedies | Compare the cockatrice special with petrification resistance active. | CreatureSpecialsTests.CockatriceGaze_RespectsPetrifyResist |
| FOE-02 | 2-5,13-17,63 | combat remedies | Repeat the gaze without resistance and check stoning. | CreatureSpecialsTests.CockatriceGaze_AppliesStoning |
| FOE-03 | 6-12,13-17 | combat powers | Compare adjacent breath, a blocked ray and a resistant target across dragon types. Record hit tiles separately from damage. | RayTests.DragonBreath_StopsAtTreesAndPassesThroughResistantCreatures |
| FOE-04 | 12,62 | combat polymorph | A werewolf's successful bite special can apply lycanthropy. | CreatureSpecialsTests.WerewolfBite_AppliesLycanthropyOnHitSpecial |
| FOE-05 | 13-17,19-23 | combat skills | At fixed melee damage, changing defender armor skill changes actual damage. Preserve the adopted remake rule. | CombatAttackInfoTests.MeleeDamage_DecreasesWithEnemyArmorSkill |
| FOE-06 | 18-22 | combat magic | Fire one arrow from an enchanted blessed stack and check the fired and remaining arrows. | EquipmentSlotTests.ShootingFromEnchantedStack_PreservesArrowBonusAndBlessing |
| FOE-07 | 19-22 | combat | Throw a knife or spear at range and one tile beyond. Check damage, turn, equipped stack and landing through reload. | PursuitTests.PlayerThrowsOneWeaponAtTheRangeLimitAndSpendsOneTurn |
| FOE-08 | 6-12,13-17 | combat powers | Have the Wyvern AI target an adjacent rat and a rat at the same coordinates in another field. Only the local attack should hit. | RayTests.WyvernBrain_BreathHitsAdjacentCreatureAndRejectsForeignCoordinates |
| FOE-09 | 7,34,46 | combat remedies powers | Reload at 1 HP with both potions active. Direct Crush leaves Second Life intact until Invulnerability expires. The next two hits spend it and kill the Viking. | GuideInteractionTests.HillGiantCrush_PreservesSecondLifeUntilInvulnerabilityExpiresAfterReload |
| FOE-10 | 7,34,46 | combat remedies powers | Wait beside a Hill Giant after reload. Crush spends Second Life only without Invulnerability. Protection ticks down normally. From two tiles away the giant advances. | GuideInteractionTests.HillGiantAI_CrushesAdjacentVikingAndApproachesFromTwoTiles |

## Magic items, artifacts, wands and wishes

Separate the seven lost artifacts from the six quest objectives. The equipment tests supply the gear. The wish tests use the remake's English names, actual callbacks and measured charges. Test each artifact's independent power before combining it with timed or duplicate sources.

| ID | Pages | Topics | Experiment and observable result | Evidence |
| --- | --- | --- | --- | --- |
| LOST-01 | 18,23,60-61 | artifacts magic | Wear Might, War Vest, Crystal Gloves, Norse Boots and Knowledge Helm together. Reload and remove them, checking slots and bonuses exactly once. | GuideInteractionTests.LostEquipment_RestoresSlotsAndBonusesExactlyOnce |
| LOST-02 | 18,60-61 | artifacts magic locations | With Ethereality check rock passage across reload, then remove it and check rock again. | GuideInteractionTests.Ethereality_PassesRockUntilRemovedAfterReload |
| LOST-03 | 37,60-61 | artifacts wishes wands | Wish for each lost item and a legal ring. Check seven substitutes, legal award and remaining charges after reload. | GuideWishTests.LostArtifacts_WishesGiveOnlySubstitutesAcrossReload |
| LOST-04 | 60-61 | artifacts locations | Inventory generated Crypt, Wasteland, Slaeter's Sea and Chaos across seeds. Reconcile counts, uniqueness and accessibility with the four-per-game claim. | Compare |
| LOST-05 | 23,54-56,60-61 | artifacts magic combat | Compare Blazing Cape and Ashes against Flame and melee. Remove in both orders and check attacker and wearer after reload. | EquipmentSlotTests.BlazingCapeAndAshes_FlameAndMeleeAfterBothRemovalOrders |
| LOST-06 | 23,40,56 | artifacts magic locations | Take a turn on Bifrost with neither item, each alone and both. Check survival and the death message again after reload. | EquipmentSlotTests.BlazingCapeAndAshes_BifrostBeforeAndAfterReload |
| ITEM-01 | 23-24,30 | magic scrolls combat | Enchant a packed versus equipped shield and remove it after reload. Armor should return to baseline. | EquipmentSlotTests.EnchantEquippedShield_ReloadAndRemoveRestoresOriginalArmor |
| ITEM-02 | 39-41 | magic anatomy | A cursed ring refuses removal without freeing a finger. | EquipmentSlotTests.CursedRing_RemovalRefusedWithoutReleasingFinger |
| ITEM-03 | 42-45,52 | magic | Use a potion inside a red bag, then unpack and drink after reload. Each disappears once. | WorldStateTests.RedBag_UseInsideAndUnpackAfterReloadConsumeEachPotionOnce |
| ITEM-04 | 18,33 | magic powers | Preserve the rolled Quickening bonus independently of a timed speed effect. | WorldStateTests.WornQuickening_PreservesItsRollSeparatelyFromTimedSpeed |
| ITEM-05 | 42-45,51-52 | magic skills | Enchant a packed or wielded net, then a packed anvil. Check identification, smithy eligibility, weight, equipment and ownership after reload. | GuideInteractionTests.Enchantment_IdentifiesPackedAndWieldedNetsButTransformsSmithyAnvil |
| ITEM-06 | 8,43 | equipment combat | Face a Nymph for four adjacent turns, reloading halfway through. Compare male and female targets with loose, worn or bagged Ashes. Check HP, positions, armor, ownership and heat resistance. No theft or escape (#120). | EquipmentSlotTests.Nymph_AdjacentAttacksLeaveArmorAndLooseWornOrPackedAshesIntact |
| WISH-01 | 36-38,50 | wishes wands | Request a counted multiword stack. Reject trailing unknown text, missing names, zero, overflow and a multi-ring request. | GuideWishTests.WishQuantity_UsesTheEntireStackableItemName |
| WISH-02 | 37,57-59 | wishes wands quests | Check quest substitutions after reload and try using an empty wand. | QuestAcquisitionTests.WishForQuestItems_SubstitutesPersist_EmptyWandCannotWish |
| WISH-03 | 37-38,49-50 | wishes wands | Compare 12 green lumps at Luck 11 and 13. Try the singular, plural, blessed and cursed names, a ring bonus and printed wand charges. Check rejection costs and reload. | GuideWishTests.WishModifiers_CompareEnglishNamesAndQuantitiesAcrossLuckBoundary |
| WISH-04 | 37,42,50 | wishes alchemy magic | Request two red bags, Music and Second Life. Pack the second bag and both potions into the first. Reload and repeat the three packed requests for one turn and one charge each. | GuideWishTests.WishedBagsAndAlchemyPotions_AllowDuplicatesAfterPackingAndReload |
| WAND-01 | 34-36 | wands combat | A fire ray hits an adjacent rat and continues without burning the caster. | RayTests.FireWand_HitsAdjacentRatAndContinuesWithoutBurningCaster |
| WAND-02 | 34-36 | wands combat | Repeat with a tree between the caster and rat. The first tree burns and the rat is spared. | RayTests.FireWand_BurnsFirstTreeAndStopsBeforeRat |
| WAND-03 | 30,33,47 | wands scrolls remedies | Read Recharging while confused. Loose wands and tools drain, a bagged wand survives. | RechargingTests.ConfusedReading_DrainsLooseWandsAndToolsButSpareInBagSurvives |
| WAND-04 | 30,33,47 | wands scrolls remedies | Cure confusion first and recharge only the requested wand. | RechargingTests.CureBeforeReading_AddsChargesOnlyToSelectedWand |
| WAND-05 | 30,34-36 | wands scrolls | Vary blessed and cursed recharge on a non-wand target. Check cancellation, item count, charge ceiling and side effects. | RechargingTests.NonWandRecharging_BlessedAndCursedReplaceToolChargesAndSpendScrolls |
| WAND-06 | 34-39 | wands powers | Hasten a recruited guard and two hostile controls. One charge and one turn each. Only Hastening resistance blocks Speedup. Check allegiance, reload and expiry. | RayTests.Hastening_SpendsChargeAndPreservesAllegianceThroughReloadAndExpiry |
| WAND-07 | 30,33,47 | wands scrolls remedies | Reload with one tick of Confusion from mead. Read Recharging now, wait one turn first or drink a second dose. Check both wands and the unused cure. | RechargingTests.Mead_OneWaitAtExpirySparesTheWandsWithoutCuring |

## Routes, traps, trade and quest outcomes

For each location compare preparation, safe arrival, the objective and an escape. Keep shortcut and earned runs separate. Record which map transitions, equipment, companions and protections were supplied. See [encounter notes](strategy-guide-tests.md) for the current assists.

| ID | Pages | Topics | Experiment and observable result | Evidence |
| --- | --- | --- | --- | --- |
| SHOP-01 | 50-53 | shops locations | Sell an enchantment scroll and buy three Eyes in the Bazaar. Verify payment and ownership after reload. | BazaarTests.SellEnchantmentAndBuyThreeEyes |
| SHOP-02 | 50-52 | shops | Repay debt with too few coins, then more than the balance. | ShopTests.PayDebt_LimitedByCoins_AndThenByBalance |
| SHOP-03 | 50-52 | shops scrolls skills | Rewrite an Identification scroll as Recall with a stylus. Sell and buy it back in the Bazaar. Check both purses, stock, debt and knowledge across reloads. | ShopTests.RewriteSellAndRepurchaseScroll_PreservesStockCoinsAndKnowledgeAcrossReload |
| SHOP-04 | 50-52 | shops locations magic | Phase through a smithy wall with a 300-coin shield debt. Reload outside, breach the door from the street and compare pursuit in and out of sight. Repay the smith. | ShopTests.UnpaidShield_WalkingAndPhasingPreserveDebtAndAllowRepayment |
| SHOP-05 | 50-52 | shops scrolls skills | Try a paper funnel instead of a scroll and try rewriting after dropping the stylus. Verify both turns and the unchanged targets. | ShopTests.RewriteRequiresAnExistingScrollAndStylus |
| SHOP-06 | 50-52 | shops equipment | Equip the unpaid shield after reloading inside the smithy. Compare a stationary trader with an interior step. Check both doors, debt, walkability and repayment. | ShopTests.UnpaidShield_InteriorStepAndStationarySmithAcrossEquipmentAndPayment |
| SHOP-07 | 39,43,51 | shops wands terrain | Aim Tunneling or a pick at a closed smithy door after buying on credit. Keep the smith still. Compare the door record, walkability, charge, pursuit and repayment after reload with SHOP-04. | ShopTests.UnpaidShield_TunnelingAndPickPreserveBreachAndPursuit |
| LAND-01 | 30,52 | locations scrolls | Press a Crossroads disk, wait and reload before leaving. Check when it resets. | TravelTests.Crossroads_PressedDiskLastsUntilDeparture |
| LAND-02 | 30,53 | locations scrolls | Read Recall in the Bazaar with a valid marker. Verify the fatal exception to normal recall. | RecallTests.Recall_InBazaar_KillsReaderDespiteValidMarker |
| LAND-03 | 53 | locations quests scrolls | Stage travel to the fortress, surface stairs and Asgard. With known terrain, use two looted Trap Generation scrolls in Grynr. Staged Confusion on the second read leaves four pits. Clear reads on seed 14 leave three. Fill those with purchased Eyes, climb out and deliver Mjollnir. | QuestAcquisitionTests.TrapGeneration_ReplaceTwoPitsAndDeliverHammerWithThreePurchasedEyes |
| LAND-04 | 40,54 | locations magic | Equip Insulation in Niflheim. Survive the hazard, then try it after removal. | EquipmentSlotTests.InsulationProtectsInNiflheim_UntilRemoved |
| LAND-05 | 40,56 | locations magic | Compare Bifrost heat with Ashes equipped and removed. | EquipmentSlotTests.AshesProtectsOnBifrost_UntilRemoved |
| LAND-06 | 40,46,56 | magic powers locations | Stack two Ashes rings over innate resistance, reload and remove each one. Recover the original baseline. | EquipmentSlotTests.TwoAshesRings_ReloadAndRemovePreservesUnderlyingHeatResistance |
| LAND-07 | 54-56 | locations | Verify Bifrost collapses only after entering Valhalla. | TravelTests.Bifrost_CollapsesOnlyAfterEnteringValhalla |
| LAND-08 | 54-56 | locations combat remedies | Wear Insulation and step past Vanseril. With one tick of Invulnerability the Viking dies. With two, reload at the edge and compare waiting with crossing out of range. | TravelTests.Niflheim_RetreatPastVanserilOnLastProtectedTurn |
| LAND-09 | 42,60-61 | locations magic powers | Compare an untrained ocarina trip with a guard to a chosen return to the village after reload. | TravelTests.GlassOcarina_UntrainedTripWithGuard_ThenChooseVillageAfterReload |
| LAND-10 | 60-61 | locations artifacts skills | At the Wasteland volcano compare digging, Terraforming and phasing. Check item survival and a return path. | Compare |
| LAND-11 | 60-61 | locations artifacts | Contrast swimming, sailing and terrain changes at Slaeter's Sea. Record access, carrying capacity and escape with loot. | Compare |
| LAND-12 | 60-61 | locations artifacts powers | Compare a visited and unknown Chaos destination with music. Confirm arrival safety and recovery when no square is legal. | Compare |
| LAND-13 | 53,57 | locations quests traps scrolls | Stage four Eye drops and Invisibility. Cover the last pit twice. After reload step on the trap or clear it while confused. Spend the last Eye, reload before pickup and deliver one hammer. | QuestAcquisitionTests.LastGrynrPit_ClearOrEnterTrapThenSpendEyeAndDeliverOneHammer |
| TRAP-01 | 44-45,63-64 | traps locations magic | Try the grappling hook in a pit facing water versus rubble as a non-swimmer. | RayTests.GrapplingHook_LeavesNonSwimmerInPitAtWaterButPullsOntoRubble |
| TRAP-02 | 64 | traps remedies | Attempt to escape a phase trap through rock, then drink phasing and try again. | RemedyTests.PhasingPotion_AllowsEscapeFromPhaseTrapThroughRock |
| TRAP-03 | 63-64 | traps locations | Arrive at an occupied staircase and reload. Check both occupants and their map entries. | TravelTests.OccupiedFortressStairs_KeepBothOccupantsVisibleAfterReload |
| TRAP-04 | 63-64 | traps remedies | Compare escape from rubble, a tree and a grab with free versus occupied hands. Check the first action after release. | Next |
| TRAP-05 | 64 | traps locations | Stage a forest death. Load the ghost list into a fresh world, check the actor and compare the original village slot byte for byte. A separate process supplies the clean control. | GhostsListStreamTests.DetachedForestGhostAppearsInNewWorldFromSavedList |
| TRAP-06 | 64 | traps locations | Reload two same-name ghosts and an ordinary lookalike. Check deaths in both orders, corpses, a changed or missing list and the original slot. | GhostsListStreamTests.ForestGhostsSurviveReloadAndLeaveNoCorpsesInEitherOrder |
| TRAP-07 | 64 | traps locations | Try empty, duplicate and truncated ghost identities. Verify that a failed load followed by automatic saving leaves the original bytes intact. | GhostsListStreamTests.InvalidGhostIdentitiesCannotPartiallyLoadOrOverwriteAList |
| TRAP-08 | 39,43,47,64 | traps locations skills | Remove the forest stairs with a pick. Use Terraforming, reload, descend to the new destination and levitate back with the guard and gear. | StairRecoveryTests.Terraforming_ReplacesDestroyedStairAndLevitationAllowsReturn |
| TRAP-09 | 44,47,64 | traps locations powers | Try ascending without a rope and with one in a red bag. Unpack it, climb and reload. Compare with the original Temple rope in GOD-04. | StairRecoveryTests.NewHole_RequiresLooseRopeForGroundedReturnAfterReload |
| TRAP-10 | 39,43,47,64 | traps locations skills | Remove the ceiling exit from below. Reopen it with Terraforming and verify the return after reload. Compare wand repair in TRAP-16. | StairRecoveryTests.Terraforming_CanReopenTheCeilingFromBelow |
| TRAP-11 | 64 | traps locations | Load overlapping legacy exits of the same type at one tile. Check which field and landing the game selects. | StairRecoveryTests.LegacyOverlappingGates_UseLastSavedDestination |
| TRAP-12 | 39,43,64 | traps locations wands | Zap down after stair destruction. Compare cancellation and a repeat attempt with a successful pair through reload. | StairRecoveryTests.Tunneling_ReplacesDestroyedStairOnceAndSavesBothEnds |
| TRAP-13 | 39,43,64 | locations wands | Open new passages in each direction across the mapped levels including the Temple and Crypt. Check charges and both links. | StairRecoveryTests.Tunneling_MapsBothDirectionsIncludingTempleAndCrypt |
| TRAP-14 | 39,43,64 | locations wands | Try the Bazaar, isolated fields, depth limits and occupied terrain features at either end. Check for unchanged tiles, time and charges. | StairRecoveryTests.Tunneling_BoundariesAndProtectedEndpointsAreFreeToRefuse |
| TRAP-15 | 39,43 | wands | Fire the last charge at a cave wall, then use the empty wand. | StairRecoveryTests.Tunneling_PlanarRayAndEmptyWandKeepNormalCosts |
| TRAP-16 | 39,43,64 | locations wands | Destroy one end and try to reuse it for a different passage. Repair the original link and check its surviving end. | StairRecoveryTests.Tunneling_ReopensOnlyTheMissingEndAndPreservesTheReturn |
| TRAP-17 | 39,43,64 | locations wands | Try a wand from the floor above a dungeon wall and above a sealed level. Verify the old return stair. | StairRecoveryTests.Tunneling_RockNeedsAnOpenLandingAndKeepsTheOriginalReturnStair |
| TRAP-18 | 34,44,47,64 | locations powers polymorph | Fly into the Temple and return as an Ice Dragon without rope or levitation. | StairRecoveryTests.IceDragon_CanFlyBackThroughTempleHoleWithoutRope |
| TRAP-19 | 43,64 | locations equipment | Sail onto a flooded hole with a guard. Compare blocked and clear disembarkation and reload. | StairRecoveryTests.FloodedShaft_RequiresRoomForDisembarkingGuard |
| TRAP-20 | 44,47,64 | locations equipment | Dismiss and confirm a descent warning with packed rope. Compare loose rope and levitation. | StairRecoveryTests.Descent_WarnsBeforeCommittingUnlessAbleToClimb |
| TRAP-21 | 43,64 | locations traps | Block an occupied landing, offer a teleport trap or only one spot, then make room for the guard. Save and load beside the occupant. | StairRecoveryTests.OccupiedHole_RefusesTrapsAndSplitPartyThenLandsBesideOccupant |
| TRAP-22 | 43,64 | traps locations equipment | Start at a destroyed stair. Pause a queued swing, take damage, resume across a reload and cross with the guard. Count turns and hunger. | StairRecoveryTests.Pick_ResumesDestroyedStairAfterEscapeDamageAndReload |
| TRAP-23 | 43,64 | classes equipment | Select each starting kit in the same world. Supply a pick and count the turns for a base roll of 20. | StairRecoveryTests.Pick_AllStartingProfessionsKeepTheFullBaseRoll |
| TRAP-24 | 43,64 | equipment | Compare Strength 19, 20, 29, 30 and 67. Test the ten-turn floor and lower Strength on a partially dug shaft before reload. | StairRecoveryTests.Pick_StrengthThresholdsFloorAndChangedStrengthAfterReload |
| TRAP-25 | 43,64 | locations | Begin in both directions, travel and reload. Finish one job and check that a new excavation requires fresh work. | StairRecoveryTests.Pick_OppositeJobsSurviveTravelAndOnlyOneCanFinish |
| TRAP-26 | 43,64 | combat equipment magic | Remove the tool, trap the hero in a net and introduce a hostile rat. Watch the guard and Time Stop during work. | StairRecoveryTests.Pick_DangerControlAndToolLossStopAutomaticTurns |
| TRAP-27 | 43,64 | terrain | Alter the landing between queuing and completing the last swing. Check the cost, both tiles and fresh work. | StairRecoveryTests.Pick_ChangedTerrainInvalidatesWorkBeforeCompletion |
| TRAP-28 | 43,64 | traps terrain | Compare a lethal room flood on a pick turn and a wait. Check hunger, terrain and death. | StairRecoveryTests.Pick_FloodOnTheNextTurnMatchesOrdinaryWaiting |
| TRAP-29 | 43,64 | quests combat | Trigger a distant defeat while digging. Check that the result stops automatic turns. | StairRecoveryTests.Pick_StopsWhenRemoteBattleOutcomeArrives |
| TRAP-30 | 43,64 | locations | Load a world saved at the same site before work began. Verify a full new job. | StairRecoveryTests.Pick_LoadingAnOlderWorldAtTheSameSiteClearsUnfinishedWork |
| TRAP-31 | 43,64 | locations equipment | Cancel a pick prompt or aim above the surface and below the last cave. Compare turn costs. | StairRecoveryTests.Pick_CancelAndInvalidDirectionsTakeNoTurn |
| TRAP-32 | 43,64 | terrain equipment | Aim down through an active stair with the pick. Compare hitting the tile directly in TRAP-08. | StairRecoveryTests.Pick_DoesNotEraseAnActiveStairWhenAimedDown |
| GOD-01 | 41,57 | quests magic | Trap Thokk, remove the ring before another kill and free Balder with that ring. | QuestAcquisitionTests.CaptureThokk_RemoveRingBeforeAnotherKill_ReloadAndFreeBalder |
| GOD-02 | 43,57 | quests wishes shops | Use three purchased Eyes and two wishes, fill pits and deliver Mjollnir. | QuestAcquisitionTests.ThreePurchasedEyesAndTwoWishedEyes_FillPitsAndDeliverHammer |
| GOD-03 | 57 | quests artifacts | Compare two amulets through 225, 285 and 300 worn turns. Pause one in a bag. Check messages, speed, the equipped Eye, reload and actual pit use for #94. | Next |
| GOD-04 | 57 | quests locations | Sacrifice three captives and deliver one spear across reload. | SacrificeRouteTests.ThreeSacrifices_ProduceOneSpear_AcrossReloadAndDelivery |
| GOD-05 | 57 | quests locations | Release all three instead and recover Gungnir from one Vidur. | VidurRouteTests.ReleaseAllThree_OneVidurDropsGungnir_DeliverToOdin |
| GOD-06 | 30,43,58 | quests scrolls shops | Enchant the purchased anvil, exchange once, reload and deliver Tyr's arm. | EitriRouteTests.EnchantAnvil_ExchangeOnce_ReloadAndDeliverArmToTyr |
| GOD-07 | 58 | quests combat | Defeat Gymir and track Mimming from drop to Freyr. | QuestAcquisitionTests.DefeatGymir_PickUpMimming_ReloadAndDeliverToFreyr |
| GOD-08 | 3,58-59 | quests locations combat | Earn DemonBane, deliver the hammer, sail for Gjall and win after two deliveries. Track assists separately. | ArtifactRouteTests.EarnDemonBane_DeliverMjollnir_SailForGjallAndWinAfterTwoDeliveries |
| GOD-09 | 58-59 | quests locations | Sound Gjall directly and reload. Distinguish a started battle from handing in the horn. | ArtifactRouteTests.PlayerSoundsGjall_RagnarokPersistsWithoutHandIn |
| GOD-10 | 57-59 | quests combat | Complete all six deliveries in one assisted world, reload and check the battle outcome. | CombinedDeliveryTests.SixDeliveries_GjallLast_ReloadAndWinTheBattle |
| GOD-11 | 57-59 | quests combat classes | Repeat a chosen route with different professions. Compare earned solutions, consumables, turns and surviving allies. | Next |
| GOD-12 | 3,58 | quests combat scrolls | Bless or enchant the equipped mace, reload and attack Aspenth. Check the refusal, then defeat him with a Runesword and collect Gjall. | ArtifactRouteTests.Aspenth_RejectsBlessedAndEnchantedMacesAfterReload |
| GOD-13 | 57 | quests locations | Stage the Temple entry and move Agnar into view. Seek Ketill first, return using the earlier sighting and collect Gungnir after all three sacrifices. | SacrificeRouteTests.TempleScout_RemembersAgnarWhileLookingForKetill |
| GOD-14 | 57,59 | quests locations combat | Free Agnar, kill Vidur, take his spear and sacrifice Ketill and Haddingr. Check the one delivery and the journal through reload. | VidurRouteTests.FreeAgnarThenSacrificeTwo_OnlyVidursSpearReachesOdin |
| GOD-15 | 57,59 | quests locations combat | Sacrifice Ketill and Haddingr before freeing Agnar. Fight Vidur and track the only spear through pickup, delivery and another turn after reload. | VidurRouteTests.SacrificeTwoThenFreeAgnar_OnlyVidursSpearReachesOdin |
| GOD-16 | 41,57 | quests magic combat | Keep the ring on through a rat kill after Thokk. Remove it, reload and offer it to Hela. Check the soul, owner, refusal and Balder against GOD-01. | QuestAcquisitionTests.CaptureThokk_KeepRingThroughRatKill_ReloadAndHelaRefuses |
| GOD-17 | 41,57 | quests magic combat | Wear the occupied soul ring while an ally kills a rat. Compare a player kill in the same field and a death outside it. Check the trapped soul and Hela’s response. | Compare |
| GOD-18 | 43,57-59 | quests artifacts | Carry all six gifts in one red bag. Wait beside each recipient, reload, unpack only that gift and wait again. Count deliveries through the final reload and compare GOD-10. | CombinedDeliveryTests.SixPackedGifts_WaitReloadAndUnpackOneAtEachRecipient |
| GOD-19 | 31,43,58 | quests scrolls locations | Enter Nidavellir on foot carrying the anvil. Read Cartography or scout by sight. Record when the Armory stairs become known, the cost of passing Uorik, the exchange with Eitri and the return with one arm after reload. | EitriRouteTests.Armory_CartographyOrSight_PassUorikAndReturnWithOneArm |
| GOD-20 | 11,18,41,58 | quests combat artifacts | Reach the stairs wearing Ethereality and Invisibility. Remove the ring beside Uorik instead of descending. Compare the attacker and survival with GOD-19. | EitriRouteTests.Armory_RemoveInvisibilityOnTheStairs_UorikAttacks |
| GOD-21 | 44,54-59 | quests combat locations | Sound Gjall in the village or let Heimdall take it after two other deliveries. Check damage on the horn turn, survivors and one result through two reloads. | BattleTimingTests.Gjall_FirstDamageAndOutcomeAfterPersonalUseOrThreeDeliveries |
| GOD-22 | 28-29,44,54-59 | quests combat scrolls | Compare waits in the village, on Vigrid and in Valhalla with and without Time Stop. Track fighters, expiry and one outcome through reload. | BattleTimingTests.TimeStop_PausesLocalFightersWhileRemoteCombatContinues |
| GOD-23 | 28-29,44,54-59 | quests combat locations | Walk between Vigrid and Valhalla in both directions during Time Stop and after expiry. Reload, check Loki and both terrain clocks, then leave for Midgard. | BattleTimingTests.CrossingAsgard_TimeStopFollowsHeroAndEachFieldTicksOnce |
| LAND-14 | 31,58 | locations traps scrolls | Read normal, blessed or cursed Cartography at the same entrance. Compare a hidden trap, a known trap, the stairs and an adjacent field before and after leaving and reloading. Track scroll use and turns. | EitriRouteTests.Cartography_StairsAndTrapDiscoveryPersistIndependentlyAcrossFields |
| LAND-15 | 31 | locations scrolls remedies | Read a normal map scroll while confused. Check the current field and a distant tile in the previous field against LAND-14. | EitriRouteTests.ConfusedCartography_NormalScrollStillMapsTheCurrentField |
| LAND-16 | 47,58 | locations skills | Compare Cartography learned from a Breleor or Knowledge with the scroll. Check for a usable skill command, turn cost and changes to stair and trap memory. | Compare |

## Discoverable combinations

Reaching extreme power is a valid result. Keep hard assertions on the actions, costs, ownership and persistence. Use measurements to understand the reward, including whether a player can discover more than one successful route.

| ID | Pages | Topics | Experiment and observable result | Evidence |
| --- | --- | --- | --- | --- |
| BUILD-01 | 12,39-41,48 | anatomy powers magic wishes wands | Spend the last wish on a second regeneration ring, grow an eleventh finger and stack healing. Reload, try the spent wand and remove both rings in turn. | GuideAnatomyTests.WishForRegeneration_ExtraFingerStacksHealingUntilRingsAreRemoved |
| BUILD-02 | 30,36-38,48,50 | anatomy wishes wands | Recharge a spent wand before using it again versus activating it empty first. Check whether the wand survives and whether another ring can be requested. | RechargingTests.SpentWishingWand_RechargeRestoresWishButEmptyActivationDestroysWand |
| BUILD-03 | 27-31,36-38,46-47 | classes skills wishes wands scrolls | Rewrite Identification as Recharging with a Sage’s stylus. Compare a normal read with spending Blessing first. Verify the extra wish after reload, both rings, scroll costs, turns and MP. | ShopTests.SageWriting_BlessingCostsAnotherScrollWithoutAddingAnExtraWish |
| BUILD-04 | 34,46-48 | classes alchemy powers | Compare a Conjurer who knows alchemy with a single specialist. Test which spells and brews remain available after changing training and loading. | Compare #101 |
