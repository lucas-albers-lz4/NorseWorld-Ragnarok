# NorseWorld: Ragnarok

[Play the Midgard browser prototype](https://lucas-albers-lz4.github.io/NorseWorld-Ragnarok/) · [Controls and limitations](project/net11/Mobile/README.md)

Copyright (c) 2002-2008, Alchemist Team

The development of this game was begun at november 2002, 
as remake of Ragnarok game, created in 1992-1995
by Thomas Boyd and Robert Vawter.

In this roguelike-game, created on base of scandinavian mythology, 
you are brave viking, who must help the aces (the gods) to win in Ragnarok - 
the final battle against evil. This battle will determine the fate of nine worlds.

You begin in your village and can choose between the ways of viking warrior, woodsman, 
blacksmith, alchemist, conjurer or sage. Each way is different from others and has 
its own advantages and disadvantages, each new game is totally unique:
worlds and their levels, lands, creatures, items and even
merchants are randomly generated.

Playing the game you will pass through Midgard - the world of mortals, 
visit Jotenheim - the land of giants-jotuns, and Nidavellir - 
the labyrinth of caves, populated strange creatures, come down 
in dwarven great caves; you have a chance to visit lands, 
created by gods and greatest of ancient wizards, get through
terrible Niflheim - the world of deads and search the mighty 
artifacts of the gods. Then you'll go to Asgard - the world of gods, 
to take part in final battle against powers of evil.

## Common features

- 6 player classes: viking, woodsman, blacksmith, sage, conjurer and alchemist.
- More than 150 creature races.
- More than 200 item types.
- More than 230 different magic effects.
- More than 15 dynamically generated different worlds and 110 levels.
- Possibility to add new story branches, levels, creatures, items and artifacts.
- Complex game database editor (all game space objects and their attributes are available).
- Built-in dialog/event scripting via **Jint** (NPC conditions and actions).
- The tested desktop target for this fork is **Linux** with SDL2.
- Flat tiles and isometric views of design.
- Support for Russian and English (the correctness of the English localization ~90%).
- Possibility to change side for evil.

## Running on Linux (this fork)

The C# game and tests use **.NET 11**. Install the [.NET SDK and runtime dependencies](dev_info/net11.md) before launching.

```bash
./play-cs.sh                 # build if needed + run
NWR_FORCE_BUILD=1 ./play-cs.sh --normal-play   # disable developer mode, divinity and fury
```

The launcher fetches missing sibling libraries in `../BSLib` and `../ZRLib`.
It leaves existing checkouts untouched. See [the pinned revisions](dev_info/net11.md#what-changed).

**Vertical travel.** Press **Page Down** to descend or dive and **Page Up** to climb or surface. Period waits and comma picks up items. When aiming a pick or Wand of Tunneling, use the keys shown in the prompt. If you already use the Page keys for other actions, [set free keys for Go up and Go down](dev_info/test-harness.txt) in Options → Keyboard.

The [Midgard touch prototypes](project/net11/Mobile/README.md) use a separate test save for Android and offline browser experiments.

### Automated gameplay

```bash
./dev_info/fetch-java-dist.sh                    # once for Java comparisons
python3 dev_info/validate_gameplay.py --all-heroes
```

**Save compatibility.** Keep a copy of each slot’s three files before upgrading if you plan to play in an older build. This fork reads player files from 1.21 through 1.24. Ordinary saves use 1.23. While a Transformation potion is active, 1.24 also records the original hero and health needed for restoration. Older readers reject newer player formats. Versions 1.23 and later preserve unidentified item names. Earlier slots receive fresh names until saved again. The worn Quickening bonus persists from 1.22 onward.

Terrain versions advance independently. Version 1.22 stores battle and bridge events, 1.23 preserves active NPC transformations and 1.24 keeps a completed delivery when the recipient no longer has the gift. Clearing a trap over Grynr’s final pit can restore it only if the game recorded the pit when the trap formed. See the [format notes](dev_info/test-harness.txt) for details.

The [gameplay test matrix](dev_info/gameplay-test-matrix.md) tracks all six classes, combat, quest deliveries and remaining playthroughs. The runner builds private copies and leaves local saves alone. Omit `--all-heroes` for a shorter run with Viking. See the [harness guide](dev_info/test-harness.txt) for Linux dependencies.

### Isolated play sessions

```bash
python3 dev_info/play_session.py                    # new desktop session with private saves
python3 dev_info/play_session.py --fixture slot8    # start at the menu with a village save in slot 8
python3 dev_info/play_session.py --smoke            # drive save, quit and reload in Xvfb
```

Use the printed relaunch command to return to the same session. See the
[Midgard playthrough checklist](dev_info/playability-acceptance.txt) and
[harness guide](dev_info/test-harness.txt) for dependencies, checkpoints and replay.

### Java comparison

Optional **Java v0.11** baseline (Wine), for A/B comparison only:

```bash
./dev_info/fetch-java-dist.sh
cd nwr-dist-v0.11.0-win && ./play.sh
```

A/B protocol and differential harness: [dev_info/ab-test-java-vs-cs.txt](dev_info/ab-test-java-vs-cs.txt) (included in the headless suite).
CI compares creature turn eligibility under seven effect combinations in both runtimes, plus language files and save headers. Gameplay snapshots and quest checks currently run on C# alone.

### Headless tests

The wrapper below runs in a private copy. Use a disposable checkout if running `./dev_info/run-tests.sh` directly because it overwrites slot 8 and fixture reports.

```bash
python3 dev_info/validate_gameplay.py --headless-only  # private NUnit + integration scenarios with Java
```

See [dev_info/test-harness.txt](dev_info/test-harness.txt).

### C# sound (SDL_mixer)

Audio uses **SDL2_mixer** (via ZRLib) and **NVorbis** for OGG sound effects. The .NET 11 runtime supplies the memory and buffer APIs. Install the SDL mixer on Ubuntu with the following command.

```bash
sudo apt install libsdl2-mixer-2.0-0
```

Options in-game: **Music** and **Sounds** volume sliders.

Place game audio next to `NWR.dll` at repo root after staging:

- `sfx/` — sound effects, ambient loops, and land songs (`sfx/songs/*.ogg`; gitignored)
- The official v0.10.0 soundpak is no longer hosted; use the **Tier C** placeholder pack:

```bash
./dev_info/generate-sfx-pack.sh
```

`play-cs.sh` auto-generates `sfx/` when missing (set `NWR_SKIP_SFX_GENERATE=1` to skip). See [dev_info/sfx-pack.txt](dev_info/sfx-pack.txt).

To preview an authorized local effects pack, run `python3 dev_info/import_sfx.py "/path/to/local/sfx"`. Review the matches and conflicts before adding `--apply`. The importer preserves existing files and music and fills missing effects with generated placeholders. The remake pack’s sources and licenses are unverified. Keep it local. See the [installation, provenance and rollback instructions](dev_info/sfx-pack.txt).

## Authors

Project, coding and graphics processing:
  - Sergey Zhdanovskih (aka Alchemist, aka Norseman)

Manuals, graphics, audio, testing and support:
  - Dmitry Buzhinsky (Bu)
  - Gleb Buzhinsky (Quiet)

Dungeons generator development, FOV algoritm debugging:
  - Ruslan Garipov (Brigadir)

FOV algoritm improvement:
  - Dmitry Buzhinsky (Bu)

Linux-release and GUI-engine improvements:
  - Aerton
