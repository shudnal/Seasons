# Seasons
![](https://staticdelivery.nexusmods.com/mods/3667/images/headers/2654_1705107480.jpg)

Four customizable seasons.

Seasons changes Valheim through spring, summer, fall and winter. Each season can affect the world, weather, lighting, resources, creatures and character stats, while still keeping the vanilla game recognizable.

## Conditional Config Sync
* Config values marked with `[Synced with Server]` are synchronized from the server by default. Most of them control whether an entire feature or section is enabled, while its visual presentation and formatting remain configurable by each client
* Server administrators can change the synchronization policy for policy-controlled settings in `BepInEx/config/shudnal.ConditionalConfigSync/ConditionalConfigSync.SyncPolicy.cfg`
* Prefix an exact setting or whole-section identifier with `+` to force server control or `-` to make it client-controlled. Exact-setting rules take precedence over whole-section rules
* Use shared modpack configs or distribute your config manually if you also want client-controlled appearance and formatting settings to be identical for all players initially
* Seasons must be installed on the server and every connecting client
* The current season and day, seasonal JSON settings, generated runtime data, and settings that affect shared world state or networked physics are always controlled by the server and cannot be made client-controlled through the synchronization policy
* Settings without `[Synced with Server]` are client-controlled by default, but a server administrator can still force them to be server-controlled through the synchronization policy
* If you install this mod manually do not forget to install [ConditionalConfigSync](https://thunderstore.io/c/valheim/p/shudnal/ConditionalConfigSync/)

## If you experience FPS issues

If you notice FPS drops, your GPU might handle more. Try adding these launch options:

```
-gfx-enable-gfx-jobs -gfx-enable-native-gfx-jobs
```

in Valheim's launch options on Steam.

This unlocks more GPU power for the game, which might help. It is more convenient than editing the **boot.config** file and is safe to try.

If you use the RenderLimits mod and have the "Distance area" setting higher than 10, it may cause noticeable FPS loss in areas with many trees. This cannot be further optimized with modding tools alone.

## What can be customized per season

- Environments: add new weather types, modify weather properties, or remove weather.
- Random events: adjust event frequency, remove events, or change biome restrictions.
- Lighting: control luminance, fog density for different times of day and indoors.
- Stats: modify regeneration rates, stamina usage, skill levels, skill gain speed, damage modifiers, and more.
- Seasonal settings: adjust season length, night length, production rates, and other multipliers.
- Trader items: add seasonal trader inventory to balance resource availability.

## Configuring the mod

The mod uses general settings through BepInEx configuration.

### Custom settings

Custom seasonal settings are defined using JSON files.

The mod creates a `shudnal.Seasons` directory inside the BepInEx `config` folder. This is where default and custom settings are stored.

### Default settings

On each world load, the mod generates a `Default settings` folder containing files with default values.

```
BepInEx\config\shudnal.Seasons\Default settings
```

You need to launch the world at least once after installing the mod to generate these default files.

**Important:** Do not edit files inside the `Default settings` folder directly. Any changes will be overwritten the next time you load a world or update the mod.

### How to create custom settings

To create custom seasonal settings:

1. Open the folder:
   ```
   BepInEx\config\shudnal.Seasons\Default settings
   ```
2. Copy the file you want to edit (e.g., `Winter.json`).
3. Paste it into the main `shudnal.Seasons` config folder:
   ```
   BepInEx\config\shudnal.Seasons\
   ```
4. Edit the copied file as needed.

If your changes are applied, you will see this message in the BepInEx console or `LogOutput.log`:

```
[Info   :   Seasons] Settings updated: Winter
```

**Note:** For the seasonal files such as `Winter.json`, omitted properties use their built-in values. `Seasonal snow.json` is different: it replaces the entire snow rule set. Missing piece or material rules are not copied from the default file.

### Seasonal snow rules

`Seasonal snow.json` controls snow behavior for individual building pieces and snow-cover ranges for creature materials and player capes. General snow switches, buildup limits and melting multipliers remain in the BepInEx configuration.

Copy `Default settings/Seasonal snow.json` to the main `shudnal.Seasons` folder to customize it. The override file replaces the complete built-in rule set. When connected to a server, the server file replaces both local defaults and the local override. An empty object `{}` means that no individual rules are configured. Remove the override file to return to the built-in defaults. Changes reload while a world is running.

#### Pieces

The keys in `pieces` are prefab names. Each piece can use these fields:

- **buildup:** Snow processing mode. `Seasonal` uses normal seasonal buildup, `Reduced` uses the reduced buildup limits, `Ignore` leaves the piece outside Seasons snow processing, and `Disabled` forces snow buildup to zero and keeps its snow caps disabled. If omitted, `Seasonal` is used.
- **copyFrom:** Prefab whose main snow cap is copied when the target piece has no snow cap of its own.
- **position:** Local snow-cap position override. `x`, `y` and `z` are optional; omitted axes keep their original values.
- **scale:** Local snow-cap scale override. `x`, `y` and `z` are optional; omitted axes keep their original values.

```json
"stone_fence": {
  "copyFrom": "stone_wall_2x1",
  "position": { "y": 0.19 },
  "scale": { "x": 1.9, "z": 0.75 }
}
```

#### Creature and player cape materials

`creatureMaterials` and `playerCapeMaterials` use material names as keys. Each material rule contains:

- **min / max:** The `_SnowCover` range used by the material. Creature snow selects a value within this range; player cape snow moves from `min` to `max` as snow accumulates.
- **renderers:** Optional list of renderer names. If omitted, the rule applies to every renderer using that material.

```json
"GoblinShaman_mat": {
  "min": 0.45,
  "max": 0.65,
  "renderers": ["Shaman"]
}
```

#### Example: Changing winter length

To make winter last 20 days instead of 10:

1. Copy `Winter.json` from:
   ```
   BepInEx\config\shudnal.Seasons\Default settings
   ```
   to:
   ```
   BepInEx\config\shudnal.Seasons\
   ```
2. Open the copied file and modify:
   ```json
   "daysInSeason": 10
   ```
   to:
   ```json
   "daysInSeason": 20
   ```
3. Save the file. The change will apply in-game when the season system updates.

## Texture recoloring

The mod does not include built-in textures; they are generated on the first launch.

You can adjust cache settings if you dislike the defaults. Cache settings are synced from the server on login.

Textures and the rules for applying them are stored in:

```
BepInEx\cache\shudnal.Seasons
```

If you experience any issue with textures or just want to rebuild cache you can safely delete the files inside this folder.

By default, the cache stores Brotli-compressed texture data in separate files for each season. Seasons loads only the current season's textures into memory. Cache generation writes texture data to a temporary directory instead of keeping all generated textures in memory. The previous cache is replaced only after the new cache is ready.

The `Test - Cache format` option also supports JSON and PNG files for inspection and custom texture development. `SaveBothLoadBinary` saves both formats and uses the binary cache in game. The old `cache.bin` format is no longer used; Seasons rebuilds it automatically.

You can replace generated textures with your own custom textures using approach described in Custom textures. There is no need to alter files in cache folder.

The mod's main idea is to change vanilla colors without altering other object properties.

[Recoloring settings](https://valheim.thunderstore.io/package/shudnal/Seasons/wiki/1483-recoloring-settings/)

## Seasonal settings

Basic seasonal settings are located in JSON files: `Spring.json`, `Summer.json`, `Fall.json`, `Winter.json`.

See the "Default settings" and customization instructions above.

### Settings descriptions

- **daysInSeason (integer, default 10):** Season length in days. Changing this value recalculates the current day and season immediately.
- **nightLength (integer, default 30):** Percentage of the day that is night. 30 means 30% of the day is night.
- **torchAsFiresource (bool):** Makes torches provide warmth but drain durability faster.
- **torchDurabilityDrain (float):** Default drain is 0.0333; warm torches wear at 0.1.
- **plantsGrowthMultiplier (float):** Speed multiplier for plant and pickable growth.
- **beehiveProductionMultiplier (float):** Multiplier for beehive production speed.
- **foodDrainMultiplier (float):** Multiplier for food drain speed.
- **staminaDrainMultiplier (float):** Affects all stamina-consuming actions.
- **fireplaceDrainMultiplier (float):** Wood consumption multiplier for fireplaces, ovens, and baths.
- **sapCollectingSpeedMultiplier (float):** Multiplier for sap collection speed.
- **rainProtection (bool):** Prevents building pieces from weather damage.
- **woodFromTreesMultiplier (float):** Multiplier for wood drops from trees and bushes.
- **windIntensityMultiplier (float):** Multiplier for wind force (affects boats and windmills).
- **restedBuffDurationMultiplier (float):** Multiplier for rested buff duration.
- **livestockProcreationMultiplier (float):** Affects breeding speed and conditions for creatures.
- **overheatIn2WarmClothes (bool):** Wearing two frost-resistant armor pieces applies a "Warm" effect, reducing stamina and eitr regeneration by 20%.
- **meatFromAnimalsMultiplier (float):** Multiplier for meat drops from animals.
- **treesRegrowthChance (float):** Chance for tree stumps to leave a sapling when destroyed.

### Ideas behind default settings

- Default season length of 10 days balances challenge and seasonal benefits.
- Short nights in summer and long nights in winter reflect Scandinavian cycles. White snow in winter even at night makes environment look brighter.
- Plants grow slower in fall and stop in winter but grow quickly in spring and summer.
- Bees sleep in winter but work harder in summer and fall.
- Snow in winter does no damage to buildings.
- Summer and fall are windier.
- Overheating occurs if you wear two warm clothes in summer. Change your cape or consume eyescream to not get overheat.
- You could face freezing at some moments of fall and winter. It is handy to use torch to get warm.
- You need less firewood at spring and summer but more in fall and winter
- It is harder to stay rested in winter

## Seasonal environments

Default vanilla environment data is stored in:

- `Default environments.json` (weather list)
- `Default biome environments.json` (weather distribution by biome)

These files are for reference only.

### Environment structure

- **m\_default (bool):** Default weather (true for "Clear").
- **m\_name (string):** Environment name, must be unique.
- **m\_isWet (bool):** Characters get the Wet debuff.
- **m\_isFreezing (bool):** Characters get the Freezing debuff.
- **m\_isFreezingAtNight (bool):** Freezing debuff only at night.
- **m\_isCold (bool):** Characters get the Cold debuff.
- **m\_isColdAtNight (bool):** Cold debuff only at night.
- **m\_alwaysDark (bool):** Darkens all colors (e.g., Swamp).
- **m\_snowBuildup (float):** Snow buildup rate supplied by the environment. Vanilla uses this for the Deep North building snow system.
- **m\_auroraColors:** Aurora color gradient. Uses `colorKeys`, `alphaKeys`, and `mode`.
- **m\_auroraIntensityNight / Morning / Day / Evening (float):** Aurora intensity by time of day.
- **m\_cloudOpacityNight / Morning / Day / Evening (float):** Cloud opacity by time of day.
- **m\_psystems (string):** Particle system names (mist, rain, snow, etc.). Comma separated.
- **m\_ambientOcclusionColor (string):** Ambient occlusion color in `#RRGGBBAA` format.
- **m\_aoIntensityNight / Morning / Day / Evening (float):** Ambient occlusion intensity by time of day.
- **m\_ambientLoop (string):** Looping ambient audio (sounds of wind, snow, rain, etc).

Aurora gradient example:

```json
{
  "m_auroraColors": {
    "colorKeys": [
      { "color": "#80FFD0FF", "time": 0.0 },
      { "color": "#8090FFFF", "time": 1.0 }
    ],
    "alphaKeys": [
      { "alpha": 1.0, "time": 0.0 },
      { "alpha": 1.0, "time": 1.0 }
    ],
    "mode": "Blend"
  }
}
```

Custom properties:
- **m\_cloneFrom (string):** Which vanilla environment properties should be copied to custom environment

### Biome environments

Biome environment files define weather distribution per biome.

Customized biome environment settings:

- **m\_name (string):** Name of the biome settings, in most cases the biome name
- **m\_environments:** Array of environments represented by name and weight. More weight the environment have means the weather will be like this more often.

Weather are chosed from environments list based on pseudorandom value common to all clients.

### Custom environments

File `Custom environments.json` defines custom weather, similar to Environment properties but only listing changes.

There are seasonal variants of vanilla weather mostly.

### Custom music

Place music files in:

```
BepInEx\config\shudnal.Seasons\Custom music
```

Any Unity-compatible audio file will be loaded as a music track. Create a `.json` file with the same name as your track to define settings.

For example track "runichills.mp3" will be loaded as "runichills" music track. It will try to find "runichills.json" settings file otherwise default settings will be used.

To set custom music track settings create file with **.json** extension and the same name as music track.

Example (default settings):
```
{
  "m_enabled": true,
  "m_volume": 1.0,
  "m_fadeInTime": 3.0,
  "m_alwaysFadeout": false,
  "m_loop": true,
  "m_resume": true,
  "m_ambientMusic": true
}
```
- **m\_enabled (bool):** Music is enabled
- **m\_volume (float):** Volume level of that track
- **m\_fadeInTime (float):** Time in seconds where track volume will be gradually increased on track start
- **m\_alwaysFadeout (bool):** Track will always have fade out effect no matter if it crossed with another track or not
- **m\_loop (bool):** If enabled then track will be played continuously, if disabled it will play just once with random start interval
- **m\_resume (bool):** Resume track playback from the moment it stopped previously
- **m\_ambientMusic (bool):** If set to true then track will be played on loop if game setting "Continuous music" is enabled

Both music and its settings file must be shared with all clients. Otherwise the music just will not be played.

### Custom biome environments

File "Custom Biome Environments.json" contains default custom environments and their distribution between seasons.

Environments set in property "add" will be added to m_environments list in vanilla Biome environments.
Environments set in property "replace" will be replace set "m_environment" with the same weight in m_environments list in vanilla Biome environments.
Environments set in property "remove" will be completely removed from biome environment.

Use Add to add completely new weather to the biome environment.
Use Replace if you made some seasonal variant of the weather (like changing particle system from "Rain" to "Snow" in "LightRain" Meadows weather means what used to be rainy weather becomes snowy weather without other parameters to be changed)
Use Remove to get rid of some weather.

### Some explanations and ideas behind default settings
* Rain component of weather was replaced by snow one for winter variants
* Added summer swamp weather without wet status
* Added summer swamp darklands weather (a bit different color scheme)
* Winter weather variants have combination of freezing status (freezing at night or in the wet rain/storm)
* Added summer weather variation without cold at night
* Added more clear weather at summer
* Added more rainy weather at fall
* Spring is default weather
* Added dark variants of winter weathers (to represent cloudy days IRL)

## Random events

Default vanilla randon events are saved in "Default events.json".
They represent the name of the event and biome distribution. Weight value can be ignored. This file is for informational purposes only to copy event name and biomes.

### Custom events

File "Custom events.json" contains default custom events and their distribution between seasons. Every other settings have no meaningful purpose in seasonal logic hence were omitted.

Event structure:
* m_name (string) - event with that name will be modified
* m_biomes (string) - comma separated biome list in which the event can be started
* m_weight (integer) - how much more likely that event will be started. 0 to never, 1 to usual probability

That parameters only counts when possible events are being selected. 

### Some explanations and ideas behind default settings
* in winter there could be wolves not only in mountains and plains
* there are no skeletons, blobs, trolls and surtlings in winter but increased chance of dragons and wolves raid
* there are more draugrs, blobs and skeletons in fall due to rainy weather
* in summer there are no wolves but more surtlings, bats and cackling goblins
* in spring there are more trolls, meaties and greydwarves

That way overall raids should be balanced and immersive.

## Custom lightings

File "Custom lightings.json" contains default custom lighting settings and their distribution between seasons.

There are distinct luminance and fog density settings for morning, day, evening, night and indoors.
"luminanceMultiplier" controls the luminance component of HSL color model of environment lightings.
"fogDensityMultiplier" control how much the "air" itself will block lights.

You better test it yourself to find out how it actually looks.

Settings "lightIntensityDayMultiplier" and "lightIntensityNightMultiplier" controls how much light will come from sun and moon. Less luminanceMultiplier and more lightIntensityNightMultiplier makes nights more realistic, moonlit swamp looks terrific.

"screenColorTemperature" applies a subtle seasonal color-temperature offset to the rendered game world. Positive values make the image warmer and negative values make it cooler. It uses the current camera color temperature as the baseline and does not accumulate when settings are reapplied.

### Some explanations and ideas behind default settings
* Spring is default 
* Summer has more light at night
* Fall have more darker lightings
* Winter have dark nights which compensated by more moonlight and overall white surroundings reflecting more light

## Custom stats

File "Custom stats.json" contains default custom stats settings and their distribution between seasons.

Current stats tooltip will be shown in almanac to see actual effect. Reopen the almanac after background stats config was changed.

Stats file structure reflects vanilla SE_Stats status effect which has properties:
* m_tickInterval (float) - time in seconds in which m_healthPerTick will apply damage or heal
* m_healthPerTickMinHealthPercentage (float) - percent of max hp you will be affected by m_healthPerTick heal/damage
* m_healthPerTick (float) - actual number HP. If m_healthPerTick > 0 you will be healed otherwise damaged
* m_healthHitType (string) - type of damage m_healthPerTick damage
* m_staminaDrainPerSec (float) - how much stamina will be drained per second
* m_runStaminaDrainModifier (float) - 1.0 for 100%, 0.1 for 10%, -0.5 for -50% means less stamina used
* m_jumpStaminaUseModifier (float) - 1.0 for 100%, 0.1 for 10%, -0.5 for -50% means less stamina used
* m_healthRegenMultiplier (float) - 1.2 for +20% regeneration, 0.8 for -20% regeneration
* m_staminaRegenMultiplier (float) - 1.2 for +20% regeneration, 0.8 for -20% regeneration
* m_eitrRegenMultiplier (float) - 1.2 for +20% regeneration, 0.8 for -20% regeneration
* m_raiseSkills (string, float) - set pairs of skill and its raise multiplier, means more/less skill point gained on action
* m_skillLevels (string, float) - set pairs of common skill and its addition, i.e. "Jump": 15.0 to get +15 to jump skill
* m_modifyAttackSkills (string, float) - set pairs of weapon skill and its addition, i.e. "Swords": 15.0 to get +15 to swords skill
* m_damageModifiers (string, string) - set pairs of damage type and damage modifiers listed below
* m_noiseModifier (float) - 0.2 for 20% more noise generated, -0.2 for 20% less noise generated
* m_stealthModifier (float) - 0.2 for 20% more effective stealth, -0.2 for 20% less effective stealth
* m_speedModifier (float) - 0.05 for 5% more movement speed, -0.05 for 5% less movement speed
* m_maxMaxFallSpeed (float) - 5 is the default value of Feather SlowFall cape
* m_fallDamageModifier (float) - fall damage modifier, 0.7 for 30% less damage from falling

### Damage types 
* Blunt
* Slash
* Pierce
* Chop
* Pickaxe
* Fire
* Frost
* Lightning
* Poison
* Spirit
* Physical
* Elemental

### Damage modifiers
* Normal
* Resistant
* Weak
* Immune
* Ignore
* VeryResistant
* VeryWeak

### Some explanations and ideas behind default settings
* there are poison resistance and slow healing in spring
* spring and summer are easier to move and get more skill from that actions
* fall and winter are focused at resource gathering and fishing
* in summer you move faster, use less stamina, make less noise and better hiding
* good weather in summer makes your health restore faster
* pessimistic thoughts in fall make your eitr restore faster
* fresh winter air makes your stamina regen faster
* you are more resistant to fire in winter
* you make more noise on the snow and worse at hiding
* snow traversal takes 5% of your movement speed
* but you take less damage from falling in the snow

## Custom trader items

File "Custom trader items.json" contains default custom trader items and their distribution between seasons.

Items can be customized distinctly between seasons and traders. You can use custom traders names.

You can adapt items list from https://valheim.thunderstore.io/package/shudnal/TradersExtended/ as it shares the item structure.

### Trader names
You can use different names of the same trader. Case insensitive
* original prefab name (internal ID, haldor has "Haldor")
* unlocalized name (m_name value, haldor has "$npc_haldor")
* localized name (result of translation of unlocalized name to current language, in english "$npc_haldor" becomes "Haldor")
* for vanilla Haldor and Hildir you are just fine using "haldor" and "hildir"

### Trader item
The structure of the trader item reflects adapted ingame tradeable item description:
* prefab (string) - game object prefab name. Current list of items [here](https://valheim-modding.github.io/Jotunn/data/objects/item-list.html). Wrongly set prefab names will be ignored. 
* stack (int) - how much of item will be sold
* price (int) - price for stack
* requiredGlobalKey (string) - global key used to track progress in game worlds. Current list of keys [here](https://valheim.fandom.com/wiki/Global_Keys)

### Some explanations and ideas behind default settings
* Hildir hats are there merely to get an example of file structure. Yet it's seasonal hats why wouldn't she had it.
* Haldor stacks meat through winter to sell it to you in spring
* Haldor has some surpluses from the current harvest in fall (you may get some to prepare for winter)
* Haldor has some potentially unavailable items in winter
* Haldor has some seeds in winter because he knows you will need some in spring

## Grass control

If you ever used grass tweaks mods you should be familiar with that settings.

You can set default grass settings in "Season - Grass" section in general mod config.
* Patch size (float) - size of terrain square populated with grass (sparseness or how wide a single grass "node" is across the ground). Increase to make grass more sparse and decrease to make grass more tight
* Amount scale (float) - grass density or how many grass patches created around you at once
* List of affected grass prefabs - string, comma separated - in case you have custom grass prefabs you should add it to that list

Settings change will be applied on the fly to see effect immediately.

File "Custom grass settings.json" contains distribution of grass settings between days and seasons.

Grass settings depends on day and grass settings will be interpolated between two settings. 

For example if scaleMax is set 1.1 in day 1 and 1.3 in day 5 it means intermediate values will be 
* day 1 - 1.1
* day 2 - 1.15
* day 3 - 1.2
* day 4 - 1.25
* day 5 - 1.3

The same logic works for other values. If value is not set it takes default value set in general settings.

### Grass settings
* m_day (int)
* m_grassPatchSize (float)
* m_amountScale (float)
* m_scaleMin (float) - multiplier of minimum size of grass
* m_scaleMax (float) - multiplier of maximum size of grass. If set to 0 the grass will be completely disabled.

### Some explanations and ideas behind default settings
* main goal was completely disabled grass in winter after set day. That should help greatly to performance in snow storms.
* grass size will be gradually reduced to zero in winter to make it looks like more and more snow
* grass will return in spring gradually
* in spring grass size will be decreased a little in comparison to default grass state
* in summer grass size will be increased but it will be a bit sparser to not hit performance
* in fall grass size will be a bit increase and gradually decreased and made sparser on the last day

## Seasonal clutter

There is 3 new clutter prefabs:
* Meadows flowers (red and blue)
* Black forest flowers (pink)
* Swamp flowers (white)

By default that prefabs are only enabled in Spring adding some heavily needed flavor.

File "Custom clutter settings.json" contains seasonal clutter distribution settings between seasons.

You can add your own clutter using other mods and control its seasonal state through that file.

### Seasonal clutter settings
* clutterName - string - clutter name as it set in ClutterSystem.m_clutter
* spring - bool - should it be enabled in spring
* summer - bool - should it be enabled in summer
* fall - bool - should it be enabled in fall
* winter - bool - should it be enabled in winter

## Custom textures

Custom textures could be placed in **\BepInEx\config\shudnal.Seasons\Custom textures** folder.

Mod comes with some predefined default textures. It will be placed in **\BepInEx\config\shudnal.Seasons\Custom textures\Defaults** folder. Default textures will be overwritten after mod version change.

If you want to make changes to default textures then copy needed folder into **\BepInEx\config\shudnal.Seasons\Custom textures**.

Folders inside of **\BepInEx\config\shudnal.Seasons\Custom textures** folder should be named as texture name. If different objects use the same texture it will be replaced for all of them.

To find what texture name is you should set general config option "Test - Cache format" to "SaveBothLoadBinary" and rebuild the cache (by running console command or just deleting old one in **\BepInEx\cache\shudnal.Seasons**).

After the rebuild, the cache folder contains **cache.json**, the **textures** folder, and the binary files **cache.dat**, **Spring.dat**, **Summer.dat**, **Fall.dat**, **Winter.dat** and **recolor.dat**. The `cache.json` file lists controlled objects, their materials, and color variants. 

In that file you can find prefab and texture number which corresponds with folder in "texture\" directory. 

In that texture directory you can find file with name ending on ".orig.png". That is the name of texture you want to replace.

Texture numbers could be generated differently on every cache build.

Files inside of texture folder corresponds with season and variant. Naming convention is Season_Number.png. Your textures should be named accordingly.

### Example

You want to replace winter texture of Beech.

Find your current cache revision folder. It's located in **\BepInEx\cache\shudnal.Seasons** folder and named as cache revision number.
To get your current cache revision number you can enable logging and look for it in log file. Or simply delete every other folder and rebuild cache. 

Most recent folder will be your current cache folder. In that example it's 2054891382. Go inside.

Open **cache.json** file and look for beech prefab name. You can find its name on [Jotunn's prefab list](https://valheim-modding.github.io/Jotunn/data/prefabs/prefab-list.html) or using [RuntimeUnityEditor](https://github.com/ManlyMarco/RuntimeUnityEditor).

In that case there are three beech prefabs in **cache.json**.
* Beech_Sapling - small plantable version of beech
* Beech_small1 - small variant
* Beech_small2 - small variant
* Beech1 - actual big meadows tree and our current target to change texture

Beech_Sapling, Beech_small1 and Beech_small2 shares the same texture with number *112892* (your number might be different).

Beech1 have material **beech_leaf** and its **_MainTex** (main texture) with number *171264*.
There are also bark material and _MossTex. It should be ignored.

So we take number *171264* and go into **\BepInEx\cache\shudnal.Seasons\2054891382\textures\171264** folder.
There are set of seasonal files, **properties.json** file and **beech_leaf.orig.png** file. Last file is original texture used in vanilla game. Original texture file name convention is *{Texture name}.orig.png* so our texture name will be **beech_leaf**.

Now we create new folder in **\BepInEx\config\shudnal.Seasons\Custom textures** and name it **beech_leaf**.

For that example we take file Winter_1.png from **\BepInEx\cache\shudnal.Seasons\2054891382\textures\171264** folder to **\BepInEx\config\shudnal.Seasons\Custom textures\beech_leaf**.

You can now edit that file as you wish. It will be loaded as Winter variant number 1 for Beech1 prefab in game.

Any changes done to that file will be applied on the fly.

Only textures appeared in **cache.json** file could be replaced.

## Custom biome settings

File "Custom biome settings.json" contains settings for biome terrain color seasonal override and winter colors for minimap.

Changes made to terrain colors requires change of current season to get effect. You can simply override and change season in general config section "Season - Override".

Changes made to winter minimap colors requires world restart.

### Seasonal ground colors
* biome - string -  biome name, case insensitive, custom biomes supported (you can set biome name if it added properly like in [Expand World Data](https://thunderstore.io/c/valheim/p/JereKuusela/Expand_World_Data/) or you can set biome numeric ID)
* spring - string - biome terrain that should be used for that biome in Spring
* summer - string - biome terrain that should be used for that biome in Summer
* fall - string - biome terrain that should be used for that biome in Fall
* winter - string - biome terrain that should be used for that biome in Winter

### Winter colors

Being set as pairs "Biome": "Color Hex Code".

Vanilla winter colors made by interpolating original biome color to "#FAFAFF" preserving original alpha channel. #FAFAFF also called Ghost White and it's not just white color but has a bit snowy tint.

### Some explanations and ideas behind default settings
* Ashlands, Mountain and Deep north do not change its terrain.
* All controlled biomes become mountain in Winter to get snow effect on the ground
* Meadows have Plains color in Fall to get yellowish ground color
* Black forest has Swamp color in Fall to get effect of wet dirt ground
* Plains has Meadows color in Spring to get effect of blooming surroundings

## Shallow water and shore ice

In winter, ice crystals form in shallow water and reduce wave height near the
shore. As temperatures drop, shore ice gradually spreads into deeper water.

Shallow water stays calm all winter, even before ice appears. In
`Seasonal shore ice.json`, the highest value of `maxCornerDepthByDay` sets
the depth limit for calm water (5 m by default). The daily values control
how far the ice spreads. Waves in the Deep North and the Ashlands are
unaffected.

Turn off `Enable inland shore ice in winter` to disable both shore ice and
the reduction in wave height.

## Frozen ocean sliding

Run steadily on seasonal ice for 2 seconds, then continue running for 2 seconds
to charge a long glide. Release movement after the charge completes to start
gliding. Use the camera to steer, or run again during a glide to recharge it.
Wind can affect the speed, duration and direction of the glide.

Configure sliding in `Season - Winter ocean - Slipperiness`. The camera cue
approaches 110 degrees of horizontal FOV at full charge by default. Basic
slipperiness, long glides, and native slipping for players and creatures have
separate controls. Native ice, ice skates and ice shoes retain their own movement
rules. The new section replaces the previous frozen ocean slipperiness factor
setting.

## Snow trampling

Footsteps on supported snow-covered building pieces reduce the snow and use
the native snow footstep effect while clearing it. In `Season - Winter snow`,
set `Snow reduction per footstep` to zero to disable trampling or enable
`Footsteps can clear snow completely` to allow footsteps to remove the entire
snow cap. Otherwise footsteps stop at the configured minimum snow depth.
Heat and the snow-clearing hoe action can still remove snow below this limit.

## Seasonal controls and timer

Use the independent controls in `Season - Control` to disable individual
seasonal gameplay rules without changing their configured values.
Select the Fuzzy timer format in `Season - Buff` for configurable seasonal
stages instead of exact dates. Optional morning messages can announce those
stages.

## Summer Heat
Summer is meant to feel like a good time to travel, gather and explore. A small amount of warmth is pleasant and can give you a gentle boost. During the hottest days, however, the open sun can push that warmth too far. If you keep running, fighting or travelling under harsh sunlight without cooling down, you can overheat and take small penalties.

The mechanic is built around light risk and reward management rather than harsh punishment: enjoy the benefits of summer warmth, but respect the midday sun, shade, night air and your equipment choices when the day gets too hot. It is supported by small visual touches such as summer haze and personal heat distortion, both configurable.

## General settings
* minimap will be recolored using the seasonal colors setting
* seasonal items will be enabled in the corresponding season
* you won't die from freezing debuff if you're not in the mountains or deep north. You will stay at very low hp.
* seasonal stats will be applied only outdoors. In dungeons you won't have advantage.
* current seasonal buff can be hidden and timer format can bet set to current day or the time left to next season
* seasons are changed in the morning of first day
* seasons are changed with small fade effect which can be disabled
* seasons are changed instantly and current season can be overriden
* you can set localization strings for season names and tooltips
* due to seasonal change of honey production and plants growth there are settings to show estimates of plants and beehive production (like in BetterUI)
* seasons can be set changeable only when sleeping
* ice floes will spawn in ocean in set period of days in winter
* water will freeze in set period of days in winter
* ships can be pushed out of water when the surface is frozen
* fish will be pushed below surface when it freezes
* summer heat can be enabled or disabled, including its world haze and personal heat distortion visuals

## Custom world settings for realtime seasons calculations

File "Custom world settings.json" contains example entry of custom world settings.

You can set start time in UTC timezone and the day length in seconds.
Your world name should be equal the set world name in settings for them to activate.

If the world setting is set then seasons will be calculated from set datetime using current UTC time, set daylength in seconds and days in season from season settings.

That way you will not have an option to change season on the sleep. Season will change when time is come.

For example you can 
* set start time as 0:00 of Monday
* set day length 86400 seconds (1 day)
* set days in season = 7

It will mean your world has week long seasons starting from set Monday.

## Seasonal buff icon replacement

You can place files in the config folder to replace current buff icon (restart required):
* season_fall.png
* season_spring.png
* season_summer.png
* season_winter.png

## Seasonal global key

You can enable setting of season related server wide global key. It's disabled by default. You can customize the key in case you need it.

Default seasonal keys:
* season_fall
* season_spring
* season_summer
* season_winter

## Localization
To add your own localization create a file with the name **Seasons.LanguageName.yml** or **Seasons.LanguageName.json** anywhere inside of the Bepinex folder.
For example, to add a French translation you could create a **Seasons.French.yml** file inside of the config folder and add French translations there.

Localization file will be loaded on the next game launch or on the next language change.

You can send me a file with your localization at [Discord](https://discord.gg/e3UtQB8GFK), [GitHub](https://github.com/shudnal/Seasons/issues) or [Nexus](https://www.nexusmods.com/valheim/mods/2654?tab=posts) so I can add it to mod's bundle.

[Language list](https://valheim-modding.github.io/Jotunn/data/localization/language-list.html).

English localization example is located in `Seasons.English.json` file next to plugin dll.

## Installation (manual)
extract Seasons folder to your BepInEx\Plugins\ folder

## Configurating
The best way to handle configs is [Configuration Manager](https://thunderstore.io/c/valheim/p/shudnal/ConfigurationManager/).

Or [Official BepInEx Configuration Manager](https://valheim.thunderstore.io/package/Azumatt/Official_BepInEx_ConfigurationManager/).

## Mirrors
[Nexus](https://www.nexusmods.com/valheim/mods/2654)

## Donation
[Buy Me a Coffee](https://buymeacoffee.com/shudnal)

## Discord
[Join server](https://discord.gg/e3UtQB8GFK)