# BallisticLock

A client-side Valheim mod that locks onto a creature and aims your ranged shots so they land on it. You still draw and release the bow yourself. The mod only picks the angle.

## What it does

- **Z** locks onto the creature closest to the screen centre. Hold it to keep the lock, release it to let go. Set `LockMode = Toggle` to lock with one press and release with the next.
- **B** moves the lock to the creature right next to the current one, on its right. It only looks within 15 m of the current target, so it never jumps to a stray creature far away.
- The camera turns toward the target. Move the mouse and the camera is yours again. Leave the mouse still for 1.5 s and the camera goes back to the target, unless you're running.
- Bows, crossbows, spear throws, bombs and staffs fire at the angle that lands on the target. The mod also leads a moving target.
- With the grappling hook in hand, **Z** locks the surface under the crosshair instead of a creature, and the hook flies at the angle that lands there. The reticle sits on the point: red when the rope is too short, the flight path is blocked or the hook can't attach there. The lock lets go once the hook attaches.
- On creatures with weak spots, such as a troll's head, the shot goes to the spot that takes the most damage from your weapon and ammo, when it's in view and the path to it is clear. The text shows the spot and its damage gain.
- A reticle above the creature shows the lock. With a ranged weapon it turns green when the shot reaches, yellow when you need to draw further, and red when the target is out of range or terrain, trees, rocks or buildings block the flight path. Text beside it shows distance, flight time, spread, the draw you need, and your weapon and ammo.
- When the locked target is off screen, behind you or past the screen edge, an arrow at the edge points toward it with the distance in metres, in the same colour as the reticle. It also works for a grappling hook point. The reticle comes back when the target is in view.
- While you aim, a line shows the flight path. Without a lock you aim by hand and it shows where the shot falls. With a lock it only shows up when something blocks the shot (red, up to the hit) or for bombs, which also get a ring on the ground as wide as their blast (4 m for ooze, lava and bile, 3 m for dynamite; read from each bomb's explosion).
- The text also estimates how many shots the target needs, e.g. `~3 flechas`. It counts the sneak attack bonus on an unaware creature (once every 5 minutes per creature, as the game does) and the double damage on a staggered one. Each hit on the target measures the health it really loses and corrects the estimate, which covers skill, buffs and armour the prediction leaves out.

The lock range follows the weapon in your hands. It's the distance a full-draw shot lands, cut short where the weapon's random spread passes 1 m, plus the blast radius for bombs. Weapons that fire a volley or a stream skip the spread cut. With the game's own values that's about:

| Weapon | Lock range | Limited by |
|---|---|---|
| Basic bow, Fine wood bow | 57 m | 1° spread |
| Huntsman, Draugr Fang, Spinesnap and the other 60 m/s bows, crossbows | 150 m (`MaxRange`) | nothing before the cap |
| Thrown spears | 57 m | 1° spread |
| Ooze, lava and bile bombs | 40 m | throw speed; the 4 m blast covers the 5° spread |
| Staff of Embers, Staff of the Wild | 100 m | projectile speed |
| Staff of Fracturing | 44 m | projectile lifetime and drag |
| Staff of Frost, Dundr | 150 m (`MaxRange`) | nothing before the cap; their many projectiles cover the spread |
| Grappling hook | 40 m | the hook flies for 1 s; the 60 m rope never runs out first |
| Melee, tools, empty hands | 40 m | `MeleeRange` |

Fog, darkness and Mistlands mist shorten it further.

## How the aim works

The solver uses the same physics as the game (`Attack.FireProjectileBurst`, `Projectile.FixedUpdate`):

- weapon speed plus ammo speed, scaled by the draw curve
- gravity and quadratic drag, stepped at the game's fixed timestep
- the weapon's `m_launchAngle`, pre-compensated

Weak spots are ranked with the game's own damage code: weapon plus ammo damage goes through `HitData.ApplyResistance` with the body's and each spot's modifiers, the same way `Character.ApplyDamage` handles a hit.

The solver picks the flattest arc that hits. It doesn't correct for the random spread the game adds to every shot, so a basic bow still misses by up to 1 m at 57 m.

## For mod authors

`BallisticLock.LockApi` locks a target without the Z key, so a script or an AI agent gets the same aim and lead as the player. It uses only BCL types, so bind it by reflection. Call it on the main thread.

- `string Lock(long userId, uint id)` locks the creature with that ZDOID. Returns null, or the reason it was refused (`not_in_game`, `no creature with that id loaded`, `not a valid target`).
- `void Release()` drops the lock.
- `string State()` returns JSON: `locked`, `byApi`, `target` (`id` as `userID:id`, `prefab`, `name`, `x`, `y`, `z`, `distance`) or null, `inRange`, `blocked` and `weakSpot`. `inRange` and `blocked` describe the shot in hand and are null without a lock or without a weapon and ammo.

An API lock holds until `Release()`, the target dies or unloads, or the player presses the lock key, which gives control back to the player. Range and line of sight don't break it.

## Install

Requires [BepInExPack Valheim](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/).

```sh
dotnet build src/BallisticLock -c Release -p:Deploy=true
```

This builds against your local game install and copies `BallisticLock.dll` to `BepInEx/plugins`. If Valheim isn't at the default Steam path, pass `-p:ValheimDir=/path/to/Valheim`. Close the game first: Valheim loads the DLL at startup.

## Configuration

The mod writes its config on first launch to `BepInEx/config/rkmax.ballisticlock.cfg`. The mod reloads it when you press the lock key, so you can edit it while the game runs.

| Setting | Default | What it does |
|---|---|---|
| `ToggleKey` | `Z` | Locks or releases |
| `LockMode` | `Hold` | `Hold`: lock while the key is held. `Toggle`: press to lock, press again to release |
| `NextTargetKey` / `PrevTargetKey` | `B` / none | Switches to the creature beside the target |
| `Targets` | `*` | Prefab names that can be locked, comma separated. `*` means any wild creature |
| `MaxRange` | 150 | Hard cap on the lock distance, in metres |
| `MeleeRange` | 40 | Lock distance without a ranged weapon |
| `MaxSpreadMeters` | 1 | Spread at which the lock range of a ranged weapon stops |
| `SwitchRadius` | 15 | How close to the target, in metres, a creature must be to switch to it |
| `WeatherLimits` | true | Fog and mist hide creatures |
| `DarkRangeFactor` | 0.4 | Share of the lock distance left in full darkness |
| `ResumeDelay` | 1.5 | Seconds without mouse movement before the camera returns to the target |
| `LeadMovingTargets` | true | Aims ahead of a moving target |
| `AimWeakSpots` | true | Aims at the creature's best weak spot instead of its centre |
| `ShowMarker` / `ShowShotInfo` | true | Reticle and shot text |
| `ShowEdgeArrow` | true | Arrow at the screen edge toward an off screen target, with the distance |
| `ShowTrajectory` | true | Flight path line and bomb blast ring while aiming |
| `DebugLog` | false | Logs every aimed shot: speed, draw, elevation and flight time |

Pressing the lock key on a creature that isn't in `Targets` shows its prefab name, ready to copy into the list.

## Development

```sh
dotnet test tests/BallisticLock.Tests
```

The tests cover the code that runs without Unity: the solver, reach and draw math, flight paths, target switching, weak spot ranking and the shots-to-kill estimate. Every shot test flies the projectile through the game's integrator and checks that it passes within 5 cm of the target.

## Credits

Inspired by [TargetLockOn](https://thunderstore.io/c/valheim/p/VKTR/TargetLockOn/) by VKTR: the lock-on, relocking after a kill, the target health bar and the trajectory line. The code is new, written against Valheim's own code; none of it comes from that mod.
