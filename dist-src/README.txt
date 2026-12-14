SP2 Server Mod {version}  (ALPHA)
======================================

Custom matches for SimplePlanes 2 hosts: spawns set up on a map, one or two teams,
your own spawn types with crafts for each, lives and a kill limit, on-screen feedback,
and a spectator camera for the players who are out.

This is an alpha. Parts of it have never run in a real
multiplayer match. Please read TEST-PLAN.txt and send back the log (see REPORTING).


WHO NEEDS THE MOD
-----------------
* The HOST (the game that runs the server) needs it: it counts lives, ends the match,
  refuses a new craft to a player who is out, checks the crafts and writes the messages.
* Players WITH the mod also get: the match bars on the left of the screen, spawn markers
  before the start, the spectator camera when they are out, and their team's craft
  swapped in automatically.
* Players WITHOUT the mod can play the same match. They see the game's own on-screen
  messages (start, who was shot down, lives left, the winner) and, for a team whose craft
  is on the SimplePlanes website, a clickable link in their chat. They are not given the
  craft: they load it themselves.


REQUIREMENTS
------------
* SimplePlanes 2 (written and tested against game version 0.1.100).
* BepInEx 5.4.23.5 x64 (Mono) installed in the game folder (the official release).


INSTALL
-------
1. Close the game.
2. Unzip this archive INTO THE GAME FOLDER (the one that has the SimplePlanes 2 exe and
   the BepInEx folder). You should end up with
       BepInEx\plugins\SP2ServerMod\SP2ServerMod.dll
3. Start the game. Open BepInEx\LogOutput.log and look for the lines
       SP2 Server Mod {version} loaded.
       [COMPAT] everything the mod uses was found
   If the second line says something is missing, the game has changed: send the log.

Do not put the DLL in BepInEx\scripts as well (it would load twice).
It lives happily next to the Armor Mod and other mods.


MAKING A MATCH
--------------
1. Start a flight. In the flight menu press the blue "SP2 Server Mod" button: a window
   opens at the top right.
2. Press "+ New match". In its editor set the name, the description, "Two teams" (off =
   every player for themselves), "Time limit", "Lives" and "Kill limit" (0 = no limit).
3. Press "Open spawn map". There:
     drag = move, wheel = zoom, middle drag = rotate and tilt, click the compass = north up
     right click on the ground = add a spawn (pick its type)
     right click on a spawn = type, height (AGL or ASL), speed, spread, go there, delete
     drag a spawn = move it; drag the tip of its arrow = turn it
     right-drag the tip of the arrow = velocity arrow (its length is the start speed)
     "Spawns for" (top) = the team of new spawns
     H = your craft, F = all spawns, 1 to 9 = add a spawn of that type at the mouse
   Keep spawns at least 10 m apart. Team deathmatch needs at least one spawn per team.
4. Spawn types and crafts (optional), in the "Spawn types" window of the map. Open a
   type to rename it, change its icon (yours too: "+ My own picture") or delete it, and
   to set each team's crafts for it (up to 8 per type):
   - "+ Craft I'm flying": the craft you are flying. It is saved to
     BepInEx\config\sp2servermod\crafts; a player with the mod needs the same file
     there, so give them the files.
   - "+ Link or name": a craft published on the SimplePlanes website (players with the
     mod download it by themselves) or one of your own craft list.
   Without any craft, players fly their own. Each player starts at a spawn of the type
   of their craft. A player with the mod picks theirs in the main window ("This match")
   or by clicking the "Craft" bar on the left of the flight screen. Before the match
   starts the craft is swapped at once; once it runs, at your next spawn.
5. Everything is saved at once to BepInEx\config\sp2servermod\<match>.match.xml.
6. Start it: Activities menu > Combat > your match. Players join the activity and pick a
   team. The match must be created from the game of a player who has the mod.

If the match is not in the activity list, its editor says why (for example: a team
without a spawn).


SETTINGS
--------
The main window has three folded sections:
"My screen": Match bars, Spawn markers, Spectator camera.
"When I host":
  Referee                  ends the match at the kill limit or when one player/team is left
  No spawn without lives   a player who is out cannot come back; no joining a running match with lives
  Announce on screen       the game's own messages, seen by everybody
  Craft link in the chat   the website links of the team's crafts, for players without the mod
  Craft check              off / log only / enforce. Starts on "log only": it only writes
                           "[craft check]" lines. Switch to "enforce" (removes a craft that is
                           not one of the team's) once the log says "the hash matches" for your crafts.
"Spawn beams and files": "Spawn beams" (off at first) puts a vertical beam at every spawn
of a match whose activity YOU created, seen only by you.
All of it is also in BepInEx\config\com.yourname.sp2servermod.cfg, with "EnemyTint" (red
markers for the other team) and "FixTeamNumbers" (weapons lock on the other team).

Keys (changeable in the .cfg):  Insert = copy a <Spawn> line for where you are,
End = read the match files again, "." and "," = next / previous player while spectating.


REPORTING
---------
Send BepInEx\LogOutput.log from the host AND from each player involved, right after the
problem (the log is overwritten each time the game starts). Say who was host, who had the
mod, what you did and what you expected. Lines of interest all contain "SP2 Server Mod",
"Loadout", "Referee", "[craft check]", "Spectator" or "[COMPAT]". Screenshots help.


KNOWN LIMITS
------------
* Only the game's deathmatch matches (free for all, or two teams).
* A craft is never forced on a player without the mod: the game loads each player's craft
  from their own computer. They get the website link, or can copy a teammate's craft from
  the player list.
* No spectator for players without the mod.
* Alpha: the map and the spawn types have had very little use in the game so far.


UNINSTALL
---------
Delete BepInEx\plugins\SP2ServerMod. Your matches stay in BepInEx\config\sp2servermod.
