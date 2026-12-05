# PRANK NEXT DOOR: design notes

An original 2D Unity (WebGL, mobile landscape) prank-stealth puzzle game inspired by the *gameplay* of
**Neighbours From Hell** (JoWooD / Innonics, 2003) and its sequel *Neighbours From Hell 2: On Vacation*.
All names, characters, art (procedural, generated at runtime), sounds (synthesised) and levels are original.
Nothing from the original games is copied. The title is intentionally different: **Prank Next Door**.

## 1. Study of the original (research notes)
Sources: Wikipedia, MobyGames, TV Tropes, a GameFAQs review and the Steam guide "Hints on getting 100% rating".
(The game is paid, so it was not downloaded or played. These are research notes.)

- **Premise**: a reality TV show. The hero sneaks into his grumpy neighbour's house, which is wired with hidden cameras,
  and pulls pranks on him. Each level is an *episode*. Episodes are grouped into *seasons*. Later seasons open more rooms.
  The sequel moves the show to holiday locations (a cruise ship, then countries) with the same mechanics.
- **Core loop**: explore rooms → find items (in drawers, on shelves) → use an item on furniture, or sabotage furniture directly,
  to arm a prank (each setup takes a moment) → the neighbour walks into it while following his daily routine → he rages
  and the audience rating rises → reach the required number of pranks → leave through the front door to end the episode.
- **Neighbour AI**: a fixed routine of activities at objects (TV, fridge, bath and so on) with walking paths between them.
  The *next activity* is shown in a thought balloon. Pranks and noises disrupt the routine. Pets (a parrot and a guard dog)
  make noise if you don't sneak past, and he comes to check.
- **Stealth / fail**: if he sees you in the room and catches you, he beats you up and the episode fails. You can hide in a
  wardrobe or under a bed (and behind a newspaper in the sequel).
- **Scoring**: each prank raises the audience rating. An *anger meter* fills per prank and cools down over time. Hitting him
  with another prank before it cools gives an "enrage" bonus (+3% in the original). There's a time limit and a required %.
  100% = every prank plus every possible chain.
- **Look**: faceless thick white stick figures (emotion from pose only, no faces), flat charcoal rooms and grey props, dark-blue windows, crimson as the only accent (pranks, vision cone, alerts, UI highlights). Seasons share that minimal style, distinguished by a slight tint and a few props (beach sea/umbrellas, manor candelabras). Animation is snappy and puppet-like.
- **Feel**: slapstick cartoon reactions, gibberish yelling, laugh track, a TV-show presentation (cameras, ratings), and
  short, replayable puzzle levels that reward learning the routine.

## 2. Our version (what we build)
- **Controls (touch first)**: tap the floor to walk there (pathing uses the stairs automatically). Tap furniture to walk
  over and use it (pick up an item, set a prank if you hold the right item, hide, or switch on a lure). Tap again or tap
  away to leave a hiding spot. The **SNEAK** toggle walks slower but silently past pets. Keyboard and mouse work too.
- **Neighbour "Mr. Grumbold"**: a routine list of activities (prop, duration, pose, facing, blind?). Vision is *directional*:
  he sees only the way he faces, inside his current room. He can't see while sleeping or with his eyes shut in the bath.
  Suspicion fills over about 0.45s → "!" → chase. If you get out of sight and hide, he gives up and searches. If he
  reaches you, you're CAUGHT.
- **Pranks**: prop + optional item + setup time + effect (slip, soak, freeze, burn, zap, sneeze, sticky, scare, boom, itch,
  fall). They fire when he *uses* the prop, or for "pass" props (rugs, stairs, a bucket over a door) when he walks over it.
  After a prank: a rage animation, popup, laugh track, screen shake and short slow-mo, and sometimes a follow-up detour
  (for example, soaked → he goes to dry off).
- **Rating**: each prank is worth points. A prank landing while he's still angry is a **COMBO** with bonus points.
  Audience rating % = points / max points. Pass = the required pranks done, then exit by the front door (or the time runs
  out after you hit the requirement). Stars: 1 = pass, 2 = 60%+, 3 = 90%+.
- **Lures**: a radio, a doorbell, a phone and so on. Tap one to call him over and change his route.
- **Pets**: dog, parrot, seagull, bat. Walking near them without SNEAK makes them noisy, and he comes to investigate,
  looking left and right.
- **3 seasons, same mechanics, different looks**:
  1. *Season 1: Home Sweet Home*: a suburban house (warm wallpaper, wood floors). 4 episodes.
  2. *Season 2: Holiday Havoc*: a beach resort villa (sand, pool, tiki bar, sunset sky). 3 episodes.
  3. *Season 3: Spooky Manor*: a haunted mansion (purple stone, candles, moonlight, bats). 3 episodes.
