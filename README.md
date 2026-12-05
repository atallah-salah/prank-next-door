# Prank Next Door
An original 2D Unity (2022.3.62f3) mobile-landscape prank-stealth puzzle game, inspired by the gameplay of *Neighbours From Hell*. All art is procedural (faceless stick figures, flat charcoal/grey rooms, crimson accents only) and all audio is synthesised at runtime. See DESIGN.md.

- Build: `./build.sh` (headless WebGL → Build/WebGL)
- Live: https://atallah-games.netlify.app/hell/ (debug: `?unlock=1`, `?lv=N`)
- Deploy: `flock /workspace/atallah-games-deploy.lock python3 tools/portal_deploy.py` (scoped digest deploy that touches only /hell/* and the portal card)
- Code: `Game.cs` (flow/UI), `World.cs` (gameplay/AI), `Levels.cs` (episode data), `Art.cs`/`Paint.cs` (procedural art), `Sfx.cs` (synth audio), `UI.cs` (uGUI helpers)
