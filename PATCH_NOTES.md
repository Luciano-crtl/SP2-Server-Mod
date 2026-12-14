# Patch notes

## 0.9.0 (Alpha)

Everything that changed since 0.8.0. Matches are now set up on a map, from above, with your own spawn types.

This is an alpha. Much of it has only been built and checked outside the game: see "What has been tried in the game" at the end.

### Spawn map (new)

- "Open spawn map" in a match's editor shows the real world from above, with the game's own interface.
- Mouse: drag to move, wheel to zoom (50 m to 26 km), middle drag to rotate and tilt, click the compass to put north up again.
- Right click on the ground adds a spawn (pick its type); right click on a spawn edits it; drag it to move it.
- "Spawns for" at the top says which team the new spawns belong to (adding one for team 2 turns the match into two teams).
- Drag the tip of a spawn's arrow to turn it. **Right-drag the tip** to turn it into a velocity arrow: its length is the start speed (5 to 400 m/s), on the ground and on water too.
- Height as **AGL** (above the ground or water, the default, up to 3000 m) or **ASL** (above sea level, up to 5000 m).
- "Show spawn areas": a circle in the team's color at every spawn, as wide as its spread.
- Keys on the map: H = your craft, F = all spawns, 1 to 9 = add a spawn of that type at the mouse.

### Spawn types (new)

- The organizer's own list of up to 12 types (Fighter, Bomber, Ship and Land vehicle to start with): create, rename and delete them.
- Ten built-in icons, or your own .png/.jpg (other players need the same file to see it).
- Each team has its own crafts for each type (up to 8 per type), and **every player starts at a spawn of the type of their craft**. Only the host needs the mod for this.

### Interface

- One big window became three: a short main window (the list of matches and folded settings), a match editor, and the map.
- The match editor only has the match's settings, a multi-line description box and the button to the map. The spawn list and "Add spawn here" are gone: spawns are set up on the map.
- Spawn markers and the spectator box are now the game's own widgets.

### Teams

- Players of the other team have the game's **red** marker instead of the blue one.
- **Weapons and radar lock on the other side again.** The game gives both sides of a team deathmatch the same team number; the mod fixes it (for everybody when the host has the mod, otherwise on your computer only). Setting: `Teams/FixTeamNumbers`.

### Spawn beams

- The switch on each spawn is gone. Beams are seen **only by the player who created the activity**, while in it, when "Spawn beams" is on. It is **off by default**.

### Upgrading from 0.8.0

- Your match files are still read; their spawns and crafts become the Fighter type.
- A file saved by 0.9.0 and then edited with 0.8.0 loses the spawn types.
- Everyone in a match who has the mod should use 0.9.0.

### What has been tried in the game

- **Tried:** the red enemy marker; weapon lock on the other team (playing on someone else's server); the three-window layout (before the match editor was slimmed down); opening the map and adding and deleting spawns (an early version of it).
- **Not tried yet:** spawn types and starting at the spawn of your type, custom icons, the compass and rotate/tilt, AGL/ASL, the right-drag velocity arrow, spawn areas, the new beam rule, the description box, the team numbers fix when hosting.
- As in 0.8.0, a full match with several players has not been verified.

## 0.8.0

A team can have several crafts and every player with the mod picks one.
