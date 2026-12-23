# Godot code

- Read `docs/PORT_BACK_TO_GODOT.md` for what changed during the earlier engine port.
- Use Godot's own physics, tweens, audio buses and scene tree. The old `Ax...2D` classes and `GodotCanvas` do not exist here.
- Autoloads (`project.godot`): `Global` (GDScript), `AuthManager` (the one local player), `SessionManager`, `LocaleService`, `UISoundManager` and others. `AuthManager` keeps its old name only because other code asks it whether a player is ready.
- Load assets with `res://` paths. Keep every `.import` file with its asset when moving or renaming; Godot rewrites `.uid` files itself.
- Mission music is a literal `return "res://assets/music/wardline/mission-NN.ogg"` in each mission's `music_path()`. `tools/assets/music_gain.py` and `tests/ported/test_music_gain_literals.gd` read those literals, so do not compute the path.
- Document every class and method in the code, as `AGENTS.md` requires.
- A scene that loads headless, or a unit test that calls a method by hand, does not prove the behaviour in real play. Say so when that is all that was run.
- Draw order and collision layers: `docs/DRAW_ORDER.md`.
