# Raft More Foods

[한국어](README.md) | **English**

A mod for **Raft** (Steam) that adds 40 new dishes, mostly Korean home cooking, plus new ingredients and crops. It runs on the **Raft Mod Loader (RML)**.

![All 40 dishes](docs/showcase.png)

> **Status: 0.7.34.** Dishes, ingredients, crops, recipe papers and held-item looks (3D models) all work in game, and you can play together. Item names and descriptions are in Korean when the game language is Korean, and in English for every other language.

## What it adds

- **40 dishes**: 33 cooking pot meals and 7 juicer drinks, such as Spicy Fish Stew, Seaweed Soup, Kimchi Stew, Tuna Gimbap and Seafood Pancake.
- **10 new ingredients**: Squid, Shrimp, Octopus, Tuna, Rice, Flour, Dried Seaweed (Gim), Garlic, Onion, Napa Cabbage
- **4 seeds and 4 crops**: garlic, onion, napa cabbage and rice. Grow them on a crop plot.
- **4 grilled foods**: Grilled Squid, Grilled Shrimp, Grilled Octopus, Grilled Tuna. Put raw seafood on a grill.
- **40 recipe papers**: one per dish. Place one on a recipe board or a wall to learn that dish.
- **10 buff dishes** that reuse the game's own buffs: run faster, swim faster, hold breath longer, extra health.

## Install

1. Install the [Raft Mod Loader](https://www.raftmodding.com/loader) and launch it once.
2. Download `RaftMoreFoods.rmod` from [Releases](https://github.com/ge-onu/raft-more-foods/releases/latest) and put it in the `mods` folder inside your Raft install folder.
3. Start the game with **Play** in the launcher.

When playing together, **every player needs the same version** of the mod.

> **Playing with other mods:** Raft More Foods works on its own and does not need any other mod. But if the host also runs a mod marked "required by all players" (for example [Advanced Basic Cultivation](https://www.raftmodding.com/mods/abc), which lets you plant chili, turmeric, juniper, cave mushrooms and more), guests must install that mod too, in the same version. Every ingredient this mod uses can be found in the base game, so a farming mod is only a convenience.


## Automatic updates

- When the game starts, the mod checks GitHub for the latest version.
- If there is a new one, a download notice with progress (%) appears at the bottom right, and the mod file in your `mods` folder is replaced with the new version.
- The new version is **applied the next time you start the game**. Everyone playing together should restart too, so the versions match.
- If the download fails, you get a notice and it tries again the next time you start the game.

## Dishes

Put the ingredients in a cooking pot or juicer. "A or B" means you can use either one, or mix them. Items with a small <img src="assets/icons/rice.png" width="20"> icon are new ingredients from this mod.

### Cooking pot (33)

| Icon | Dish | Ingredients | Hunger | Thirst | Bonus hunger | Effect |
|:-:|---|---|:-:|:-:|:-:|---|
| <img src="assets/icons/maeuntang.png" width="48"> | **Spicy Fish Stew** | Raw Mackerel or Raw Tilapia ×2, Chili ×1, Raw Potato or Raw Beet ×1 | 40 | 5 | 45 | Run 25% faster (10 min) |
| <img src="assets/icons/curry.png" width="48"> | **Curry Rice** | Raw Meat or Raw Drumstick ×1, Turmeric ×1, Raw Potato ×1, <img src="assets/icons/rice.png" width="20"> Rice ×1 | 55 | 0 | 65 |  |
| <img src="assets/icons/fishcurry.png" width="48"> | **Coconut Fish Curry** | Raw Herring or Raw Pomfret ×2, Coconut ×1, Turmeric ×1 | 40 | 10 | 50 |  |
| <img src="assets/icons/miyeokguk.png" width="48"> | **Seaweed Soup** | Silver Algae ×1, Raw Meat ×1, Raw Potato ×1 | 25 | 10 | 30 | +25 extra health (no time limit) |
| <img src="assets/icons/baeksuk.png" width="48"> | **Chicken Herb Soup** | Raw Drumstick ×2, Juniper ×1, Raw Potato ×1 | 45 | 15 | 60 |  |
| <img src="assets/icons/dakbokkeum.png" width="48"> | **Spicy Braised Chicken** | Raw Drumstick ×2, Chili ×1, Raw Potato ×1 | 55 | 0 | 60 |  |
| <img src="assets/icons/honeychicken.png" width="48"> | **Honey Chicken** | Raw Drumstick ×2, Honey ×1, Chili ×1 | 55 | 0 | 60 |  |
| <img src="assets/icons/salmonsteak.png" width="48"> | **Salmon Steak** | Raw Salmon ×1, Turmeric ×1, Raw Potato ×1, Red Berries ×1 | 45 | 5 | 55 | Hold breath longer (10 min) |
| <img src="assets/icons/salmonbutter.png" width="48"> | **Butter Salmon** | Raw Salmon ×1, Bucket of Milk ×1, Raw Potato ×1 | 40 | 5 | 45 | Hold breath longer (10 min) |
| <img src="assets/icons/catfishjorim.png" width="48"> | **Braised Catfish** | Raw Catfish ×1, Chili ×1, Raw Beet ×1 | 50 | 0 | 55 |  |
| <img src="assets/icons/mackerelset.png" width="48"> | **Grilled Mackerel Set** | Raw Mackerel ×2, Raw Potato ×1, Silver Algae ×1 | 50 | 5 | 55 |  |
| <img src="assets/icons/tilapiajjim.png" width="48"> | **Steamed Tilapia** | Raw Tilapia ×2, Cave Mushroom ×1, Juniper ×1 | 45 | 10 | 50 |  |
| <img src="assets/icons/sharkjeongol.png" width="48"> | **Shark Hot Pot** | Raw Shark Meat ×1, Cave Mushroom ×1, Bucket of Milk ×1, Raw Potato ×1 | 50 | 10 | 60 |  |
| <img src="assets/icons/sharkfin.png" width="48"> | **Shark Fin Soup** | Raw Shark Meat ×1, Silver Algae ×1, Cave Mushroom ×1, Egg ×1 | 35 | 10 | 50 | +25 extra health (no time limit) |
| <img src="assets/icons/bokjiri.png" width="48"> | **Puffer Fish Clear Soup** | Poison-Puffer Head ×1, Silver Algae ×1, Juniper ×1, Raw Potato ×1 | 35 | 30 | 60 |  |
| <img src="assets/icons/jangjorim.png" width="48"> | **Soy Braised Meat** | Raw Meat ×1, Raw Beet ×2, Honey ×1 | 45 | 0 | 70 |  |
| <img src="assets/icons/skewer.png" width="48"> | **Pineapple Meat Skewer** | Raw Meat ×1, Pineapple ×1, Chili ×1 | 40 | 15 | 45 |  |
| <img src="assets/icons/mushroomsoup.png" width="48"> | **Mushroom Cream Soup** | Cave Mushroom ×2, Bucket of Milk ×1, Raw Potato ×1 | 40 | 15 | 45 |  |
| <img src="assets/icons/gratin.png" width="48"> | **Potato Gratin** | Raw Potato ×2, Bucket of Milk ×1, Egg ×1 | 40 | 5 | 45 |  |
| <img src="assets/icons/gyeranjjim.png" width="48"> | **Steamed Eggs** | Egg ×2, Bucket of Milk ×1 | 35 | 10 | 40 |  |
| <img src="assets/icons/fishomelette.png" width="48"> | **Fish Omelette** | Raw Herring or Raw Pomfret ×1, Egg ×2, Chili ×1 | 40 | 0 | 55 |  |
| <img src="assets/icons/pancake.png" width="48"> | **Banana Pancakes** | Banana ×1, Egg ×2, Bucket of Milk ×1 | 45 | 0 | 55 |  |
| <img src="assets/icons/compote.png" width="48"> | **Honey Fruit Compote** | Strawberry ×2, Mango ×1, Honey ×1 | 35 | 20 | 55 |  |
| <img src="assets/icons/ojingeobokkeum.png" width="48"> | **Spicy Stir-fried Squid** | <img src="assets/icons/squid.png" width="20"> Squid ×1, Chili ×1, <img src="assets/icons/onion.png" width="20"> Onion ×1 | 45 | 0 | 55 |  |
| <img src="assets/icons/pajeon.png" width="48"> | **Seafood Pancake** | <img src="assets/icons/flour.png" width="20"> Flour ×1, <img src="assets/icons/squid.png" width="20"> Squid ×1, <img src="assets/icons/shrimp.png" width="20"> Shrimp ×1, Egg ×1 | 55 | 0 | 65 |  |
| <img src="assets/icons/sukhoe.png" width="48"> | **Boiled Octopus** | <img src="assets/icons/octopus.png" width="20"> Octopus ×1, Chili ×1 | 40 | 5 | 50 | Swim 25% faster (10 min) |
| <img src="assets/icons/kimbap.png" width="48"> | **Tuna Gimbap** | <img src="assets/icons/rice.png" width="20"> Rice ×1, <img src="assets/icons/laver.png" width="20"> Dried Seaweed (Gim) ×1, <img src="assets/icons/tuna.png" width="20"> Tuna ×1, Egg ×1 | 60 | 0 | 75 |  |
| <img src="assets/icons/jumeokbap.png" width="48"> | **Rice Ball** | <img src="assets/icons/rice.png" width="20"> Rice ×1, <img src="assets/icons/laver.png" width="20"> Dried Seaweed (Gim) ×1, Raw Salmon or Raw Mackerel ×1 | 40 | 0 | 50 |  |
| <img src="assets/icons/kimchijjigae.png" width="48"> | **Kimchi Stew** | <img src="assets/icons/cabbage.png" width="20"> Napa Cabbage ×1, Chili ×1, Raw Meat ×1, <img src="assets/icons/garlic.png" width="20"> Garlic ×1 | 45 | 5 | 50 | Run 25% faster (10 min) |
| <img src="assets/icons/sujebi.png" width="48"> | **Hand-torn Noodle Soup** | <img src="assets/icons/flour.png" width="20"> Flour ×1, Raw Potato ×1, <img src="assets/icons/garlic.png" width="20"> Garlic ×1 | 40 | 15 | 45 |  |
| <img src="assets/icons/friedrice.png" width="48"> | **Shrimp Fried Rice** | <img src="assets/icons/rice.png" width="20"> Rice ×1, <img src="assets/icons/shrimp.png" width="20"> Shrimp ×1, Egg ×1, <img src="assets/icons/onion.png" width="20"> Onion ×1 | 55 | 0 | 60 |  |
| <img src="assets/icons/garlicshrimp.png" width="48"> | **Garlic Butter Shrimp** | <img src="assets/icons/shrimp.png" width="20"> Shrimp ×2, <img src="assets/icons/garlic.png" width="20"> Garlic ×1, Bucket of Milk ×1 | 45 | 5 | 55 |  |
| <img src="assets/icons/tunasteak.png" width="48"> | **Tuna Steak** | <img src="assets/icons/tuna.png" width="20"> Tuna ×1, <img src="assets/icons/garlic.png" width="20"> Garlic ×1, Raw Potato ×1 | 50 | 5 | 55 | Hold breath longer (10 min) |

### Juicer (7)

| Icon | Dish | Ingredients | Hunger | Thirst | Bonus thirst | Effect |
|:-:|---|---|:-:|:-:|:-:|---|
| <img src="assets/icons/bananamilk.png" width="48"> | **Banana Milk** | Banana ×2, Bucket of Milk ×1 | 10 | 45 | 50 |  |
| <img src="assets/icons/strawmilk.png" width="48"> | **Strawberry Milk** | Strawberry ×2, Bucket of Milk ×1 | 10 | 45 | 50 |  |
| <img src="assets/icons/hwachae.png" width="48"> | **Watermelon Punch** | Watermelon ×1, Strawberry ×1, Red Berries ×1, Bucket of Milk ×1 | 10 | 70 | 50 |  |
| <img src="assets/icons/lassi.png" width="48"> | **Mango Lassi** | Mango ×2, Bucket of Milk ×1 | 10 | 45 | 55 |  |
| <img src="assets/icons/punch.png" width="48"> | **Pineapple Punch** | Pineapple ×1, Coconut ×1, Red Berries ×2 | 5 | 30 | 35 | Swim 25% faster (10 min) |
| <img src="assets/icons/goldenmilk.png" width="48"> | **Golden Milk** | Turmeric ×1, Honey ×1, Bucket of Milk ×1 | 5 | 25 | 35 | +25 extra health (no time limit) |
| <img src="assets/icons/berryade.png" width="48"> | **Berry Ade** | Red Berries ×2, Strawberry ×1, Coconut ×1 | 5 | 55 | 45 |  |

## New ingredients and seeds

| Icon | Name | Where to get it |
|:-:|---|---|
| <img src="assets/icons/squid.png" width="48"> | **Squid** | Fishing without bait, 8% |
| <img src="assets/icons/shrimp.png" width="48"> | **Shrimp** | Fishing without bait, 8% |
| <img src="assets/icons/octopus.png" width="48"> | **Octopus** | Fishing without bait, 3% |
| <img src="assets/icons/tuna.png" width="48"> | **Tuna** | Fishing with the metal rod and no bait, 3% |
| <img src="assets/icons/rice.png" width="48"> | **Rice** | Floating barrels 10% (1 to 3), harvesting rice |
| <img src="assets/icons/flour.png" width="48"> | **Flour** | Floating barrels 10% (1 to 3) |
| <img src="assets/icons/laver.png" width="48"> | **Dried Seaweed (Gim)** | Crafting menu, food tab: 3 Sea Vine -> 1 |
| <img src="assets/icons/garlic.png" width="48"> | **Garlic** | Crop plot (Garlic Seeds) |
| <img src="assets/icons/onion.png" width="48"> | **Onion** | Crop plot (Onion Seeds) |
| <img src="assets/icons/cabbage.png" width="48"> | **Napa Cabbage** | Crop plot (Napa Cabbage Seeds) |
| <img src="assets/icons/seed_garlic.png" width="48"> | **Raw_Herring** | Floating barrels 5% (1 to 2), harvesting garlic |
| <img src="assets/icons/seed_onion.png" width="48"> | **Raw_Herring** | Floating barrels 5% (1 to 2), harvesting onions |
| <img src="assets/icons/seed_cabbage.png" width="48"> | **Raw_Herring** | Floating barrels 5% (1 to 2), harvesting cabbage |
| <img src="assets/icons/seed_rice.png" width="48"> | **Raw_Herring** | Floating barrels 5% (1 to 2), harvesting rice |

- The fishing chances only apply when no bait is attached. Fishing with bait is unchanged from the base game.
- Crops grow like the base game's beets. Harvesting a grown crop gives the crop plus 1 seed.
- Raw seafood (squid, shrimp, octopus, tuna) can also be eaten as is.

## Grilled foods

| Icon | Name | How to make |
|:-:|---|---|
| <img src="assets/icons/grilled_squid.png" width="48"> | **Grilled Squid** | Grill Squid |
| <img src="assets/icons/grilled_shrimp.png" width="48"> | **Grilled Shrimp** | Grill Shrimp |
| <img src="assets/icons/grilled_octopus.png" width="48"> | **Grilled Octopus** | Grill Octopus |
| <img src="assets/icons/grilled_tuna.png" width="48"> | **Grilled Tuna** | Grill Tuna |

## Where to find recipe papers

- **30 papers for dishes without a buff** are mixed into the base game's recipe drop tables (floating barrels, islands, abandoned rafts and so on) at the same weight as the original recipes. The base game's overall chance of finding a recipe stays the same.
- **10 papers for buff dishes** are sold at the Trading Post, like the base game's buff recipes, for the same price as the original recipes.

## Protecting your items (please read)

- If you open a world that used this mod **without the mod (plain Raft) and it saves**, the base game does not know the mod's items (new ingredients, dishes, recipe papers) and saves the world without them. This is how the base game behaves with every Raft mod.
- Always launch the game through the mod loader (RML), and only one copy. Launching Raft directly from Steam does not load mods.
- To help, this mod copies the latest save to `%USERPROFILE%\AppData\LocalLow\Redbeet Interactive\Raft\RMF_backups\<world name>\` every time a world is opened (last 10 per world). If items went missing, close the game and copy a backup back over the world's `-Latest` save folder.
- Your inventory is not stored in the world but in `User\User_<id>\Player\RGD_Users.rgd` on each PC. That file is also copied to `RMF_backups\_player\` every time you open a world (last 20 copies), including on a guest's PC.

## Console commands (F10)

| Command | What it does |
|---|---|
| `rmf_list` | List all dish and ingredient ids |
| `rmf_steam <0~1>` | Change how much steam rises from dishes (0 = none, 1 = normal) |

Item-giving test commands are developer-only and do not work in the release version.

## Folders

- `src/`: mod code (`RaftMoreFoods.cs`), descriptions (`desc.txt` Korean, `desc.en.txt` English), held-item and dish layout settings (`poses.txt`, `dishes.txt`), `modinfo.json`
- `assets/icons/`: inventory icons (`<id>.png`) and recipe paper icons (`recipe_<id>.png`)
- `assets/models/`: 3D models (GLB) for ingredients, dishes and crops
- `tools/build.ps1`: builds the `.rmod` file (`pwsh tools/build.ps1` -> `dist/RaftMoreFoods.rmod`)
- `docs/`: design notes and the showcase image
- The source of truth for dish stats and ingredients is `Data` in `src/RaftMoreFoods.cs`. `spec.json` is an early design note and may not match the current numbers.

## How it was made

- **Design and testing:** [@ge-onu](https://github.com/ge-onu) chose the menu, ingredients, drop rules and art style, and tests in game.
- **AI-assisted:** The code was written with an AI agent (Aside, Claude). The icons were made with AI image generation, and the 3D models with AI 3D generation tools.
- **No game files included:** This repository does not include the game's code, the game's art, or other people's mods.

Raft is a game by Redbeet Interactive. This is an unofficial fan mod. License: MIT.
