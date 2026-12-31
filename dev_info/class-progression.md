# Profession training and class switching

[Issue #101](https://github.com/lucas-albers-lz4/NorseWorld-Ragnarok/issues/101) tracks a possible fork feature. The current game supports new characters and learning abilities. No in-play profession picker was found. Do not re-run character creation on a live save.

## Owner decision and remaining questions

Master the starting profession before switching. After that, return freely to mastered professions or resume one unfinished apprenticeship without losing progress. Returning to a mastered profession keeps that apprenticeship open. Finish it before starting another. Earned abilities remain usable across professions.

The mastery threshold and how training progresses are undecided. This is a design decision only. Gameplay implementation remains on hold.

## What the sources establish

- The supplied strategy guide, printed pp. 46–48, describes switching to learn skills, returning to Sage and eventually training as a Viking. Starting as a Sage supplies a stylus that a later trainee would need to find. It mentions extra Viking attacks at profession level 5 and a Sage writing milestone at 31.
- The [Ragnarok FAQ v2.0](https://groups.google.com/g/rec.games.roguelike.announce/c/EmraRgSM2jg), under Changing Classes, describes a choice at mastery (class level 10), repeat opportunities every ten levels after declining, and returning to a former profession. The [DOS manual transcription](ragnarok_dos_manual.txt) near line 239 associates mastery with a scroll of knowledge. Check edition and actual behavior before combining those rules.
- The archived Pascal declarations in [origin.zip](origin.zip), under decompiled_headers, show a six-element classlev array in variable.pas, separate class selection and change procedures in start.pas and loading.pas, and six professions in types.pas. These are declarations. They do not specify the XP algorithm.
- The [remake design document](nwr-DesignDoc.odt), section 3.1.5 on professions, describes initial gear and skills, training in more than one specialty and combining their actions. It leaves the training schedule open.
- C# [SelectHero](../project/Game/NWGameSpace.cs) initializes the player, resets turns and starts the introduction. [Experience](../project/Creatures/NWCreature.cs) raises level and maximum HP by one level and 7–11 HP respectively and restores health. [The interface](../project/GUI/NWMainWindow.cs) announces the level. Inspecting the equivalent Java v0.11 bytecode with javap showed the same behavior. The C# Knowledge scroll selects a teachable skill or ability in [e_Knowledge](../project/Effects/EffectsFactory.cs). Training a skill does not require reinitializing the hero.

The Viking starts at level 0. The other five professions start at level 10. All start with zero XP. In [CLASS-03](guide-cases.md), awarding each threshold through 11,274 XP gives only the Viking ten HP increases of 7–11 each. At 16,964 XP all six advance to level 11. Level 31 exceeds the current signed XP range. Using overall level directly would give the first opportunity at character creation and make the documented Sage milestone unreachable.

## Proposed fork behavior for experiments

Keep the original profession and current monster form separate from active training. Store progress for each profession and advance one at a time. Offer a choice at a training milestone, with an option to continue. Preserve learned powers, recipes, equipment, existing quest state and earned progress when returning. Award the starting kit once. Decide the actual milestones and XP costs after measuring how many ordinary encounters reach each one.

Before implementing exact DOS behavior, record the game version and branch a disposable save just before mastery. Compare accepting and declining, using a Knowledge scroll before and after the threshold, switching back, and saving while a choice is pending. Record profession levels, total XP, next threshold, health, MP, attacks, recipes, writing, spells and gear at each step. A return to Sage after Alchemist and Conjurer training distinguishes retained skills from retained class progress. Preserve old C# saves with an explicit migration test. A polymorphed body must not determine a hero's profession.

## Balance and discovery

The goal is to reward experimentation, including a lucky discovery that changes a run. Protect combinations that create unusual power through ordinary actions. Examples include extra fingers plus stacked regeneration, and using writing to recharge a wishing wand. A specialist can gain earlier access to advanced techniques while a mixed character can use a broader set of tools. Test that tradeoff before introducing limits.

- **Hard checks** cover progression awarded once, no second starting kit or free healing from switching, preserved ownership, no duplicate equipped effects, and identical progress after reload. Check rejection, cancellation, repeated clicks and returning to a learned profession. A genuinely earned second source can stack.
- **Compare runs** from the same world and equal total XP for a single specialty, one switch and a multi-profession route. Include a new character who never discovers the combination. Record turns to first useful ability, survival, resources spent, wishes gained and used, healing per turn and reachable quest rewards. Compare a fixed kit first, then naturally found items across seeds. Record tricks that require rare drops or risky encounters separately from repeatable, cost-free loops.
- **Review rather than cap** a build that trivializes one encounter. Investigate when the same easy opening makes every other path unnecessary, or when declining a switch makes a quest impossible. Keep gameplay measurements independent of pass criteria until a design decision is made. Defer judgments about discovery, fun and clarity to the later human playthrough.

The [guide register](guide-cases.md) tracks CLASS, SKILL and BUILD cases. BUILD-01 supplies strength 20, the initial rings, a one-charge wand and a seeded Weird Fume. The hero wishes for a second regeneration ring. One player turn heals 3, 5 and 7 HP with zero, one and two rings respectively in this setup. The test checks increasing benefits, persistence and reversibility. The measured numbers are observations, leaving room to tune the formula later.
