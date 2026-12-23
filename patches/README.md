# First test patch: client-side observations

This patch adds a passive observation module for suspected high damage and
unusual minion-slot counts. It does not verify online users, punish players,
send reports, mutate packets, or change world/character difficulty.

## Rules

- Damage threshold: 2000.
- Minions: observed slots must not exceed base slots plus configured buff/table
  bonus plus 2. The two-slot allowance covers normal rounding and edge cases.
- A repeated message is emitted at most once every 10 seconds per player and
  event category.
- Records are written to
  `My Games/Terraria/ZazaObservations/observations-YYYY-MM-DD.log`.
- Weak or delayed connections are not used to judge a player.

## Integration

The two source patches in this directory are for the decompiled 1.4.6.1
`Terraria/Player.cs`. `AntiCheatObservation.cs` must also be included in the
Terraria project.

The integration call for damage should use the final `dmg` returned by
`StrikeNPC`; the minion call should use the counted slot total. The module
prints each observation through the existing Terraria chat/UI after a log entry
is created.
