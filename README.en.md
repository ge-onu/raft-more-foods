# Raft More Foods

[한국어](README.md) | **English**

A cooking mod for **Raft** (Steam) that makes the table on your raft a lot bigger. It adds 57 dishes, mostly Korean home cooking, and new ingredients that you grow on your farm, catch in a fish trap and collect in a cookbook. It runs on the **Raft Mod Loader (RML)**.

<a href="https://ge-onu.github.io/raft-more-foods/slides/?lang=en"><img src="docs/pamphlet/pamphlet_en.gif" width="800" alt="The 10-page pamphlet turning every 3 seconds: cover, dishes, ingredients, farming, fish trap, seagull trap, electric pot, cookbook, Raft More Batteries, install"></a>

**[Flip through the pamphlet as slides](https://ge-onu.github.io/raft-more-foods/slides/?lang=en)** (arrow buttons, keyboard ← →, swipe, English/한국어)

<details>
<summary>Show all 10 pamphlet pages</summary>

<img src="docs/pamphlet/en/01_cover.webp" width="800" alt="Page 1: Cover">
<img src="docs/pamphlet/en/02_dishes.webp" width="800" alt="Page 2: Dishes">
<img src="docs/pamphlet/en/03_ingredients.webp" width="800" alt="Page 3: Ingredients">
<img src="docs/pamphlet/en/04_farming.webp" width="800" alt="Page 4: Farming">
<img src="docs/pamphlet/en/05_trap.webp" width="800" alt="Page 5: Fish trap">
<img src="docs/pamphlet/en/06_gulltrap.webp" width="800" alt="Page 6: Seagull trap">
<img src="docs/pamphlet/en/07_epot.webp" width="800" alt="Page 7: Electric cooking pot">
<img src="docs/pamphlet/en/08_cookbook.webp" width="800" alt="Page 8: Cookbook">
<img src="docs/pamphlet/en/09_batteries.webp" width="800" alt="Page 9: Raft More Batteries">
<img src="docs/pamphlet/en/10_install.webp" width="800" alt="Page 10: Install">

</details>

> **Status: 1.0.2.** Dishes, ingredients, crops, farming, the cookbook, the fish trap, the seagull trap, the electric cooking pot and held-item looks (3D models) all work in game, and you can play together (a few features haven't been tested on two PCs yet, see [Known issues](#known-issues)). Item names and descriptions are in Korean when the game language is Korean, and in English for every other language.

## What it adds

- **57 dishes**: 50 cooking pot meals and 7 juicer drinks. Mostly Korean home cooking (Spicy Fish Stew, Kimchi Stew, Bibimbap, Bulgogi, Tteokbokki) plus dishes like Seafood Paella, Cream Pasta and Strawberry Cake.
- **Mod dishes make 2 portions**: scoop twice with bowls or cups.
- **12 new ingredients**: Squid, Shrimp, Octopus, Tuna, Rice, Flour, Dried Seaweed, Garlic, Onion, Napa Cabbage, Sugarcane, Sugar
- **4 seeds and 5 crops**: garlic, onion, napa cabbage, rice and sugarcane. Grow them on a crop plot.
- **More farming**: plant 7 island ingredients such as chili, turmeric and juniper, and crops sometimes finish as a good harvest (+1) or bumper crop (+2).
- **Cookbook and mastery**: see collected dishes, ingredients and cook counts in the notebook (T). Fill the cookbook for rewards, and earn mastery stamps by cooking a dish again and again.
- **Fish trap**: place it on a foundation next to the sea, add raw meat as bait, and it catches fish every 3 minutes.
- **Electric cooking pot**: a cooking pot that runs on a battery instead of firewood. Same size and ingredient slots as the normal pot.
- **Seagull trap**: built from a bird nest. Put rice or rice seeds in and a seagull walks inside, leaving raw drumsticks and feathers.
- **4 grilled foods**: Grilled Squid, Grilled Shrimp, Grilled Octopus, Grilled Tuna. Put raw seafood on a grill.
- **57 recipe papers**: one per dish. Place one on a recipe board or a wall to learn that dish.
- **10 buff dishes** that reuse the game's own buffs: run faster, swim faster, hold breath longer, extra health.

## Install

1. Download the RML launcher (`RMLLauncher.exe`) from [RaftModding](https://www.raftmodding.com/loader) and run it. Accept the terms and wait while it downloads what it needs.
2. [Download `RaftMoreFoods.rmod`](https://github.com/ge-onu/raft-more-foods/releases/latest/download/RaftMoreFoods.rmod).
3. Put the file in the `mods` folder inside your Raft install folder. The folder icon in the launcher or in the in-game mod menu opens it for you. (You can also find it in Steam: right-click Raft > Manage > Browse local files.)
4. Start the game with **Play in the launcher, not from Steam**. Starting from Steam doesn't load mods.
5. On the main menu, open **Mod Manager** in the mod menu (press F9 if you don't see it) and click the plug button on the Raft More Foods row so it says **RUNNING**. Click the (i) button and tick **Load this mod at startup** so it turns on by itself next time. Do this before you open a world.

When playing together, **every player needs the same version** of the mod.

> **Playing with other mods:** Raft More Foods works on its own, and farming the 7 island ingredients is built in. If a mod such as [Advanced Basic Cultivation](https://www.raftmodding.com/mods/abc) already lets you plant the same crop, that mod's crop is used and this mod does not register its own. If the host runs a mod marked "required by all players", guests must install that mod too, in the same version. Before removing such a mod, harvest the crops planted with it (they disappear from the plots once it is removed).


## Known issues

As of 1.0.2. This list gets shorter as things are fixed. If you find a problem, please report it in [Issues](https://github.com/ge-onu/raft-more-foods/issues).

- **Playing together:** features added after 0.12 haven't been tested on two PCs yet: the seagull trap on a guest's screen, blocking others from picking up a trap while it's open, and the electric cooking pot battery. Features from before 0.12 were tested on two PCs.
- **Other mods:** it hasn't been tested much alongside other mods. If something breaks, please say which mods you were using.
- **Held dishes:** a few dishes may still look a little unnatural in your hands. I'm still polishing them.
- **Looks and colors:** fried shrimp, braised catfish, rib bones, salmon steak skin, curry rice and dumplings look slightly off in shape or color.
- **Small UI issues:** the small "or" text in the cookbook ingredient slots, the icons of 4 seeds, and the sprout color on the onion icon.

## Companion mod: Raft More Batteries

<img src="docs/media/orb.gif" width="480" alt="An Infinite Power Battery wired to the base of an electric cooking pot, its orb glowing and swirling">

[Raft More Batteries](https://github.com/ge-onu/raft-more-batteries), by the same author, adds a Solar Battery that charges itself in daylight and an Infinite Power Battery that never runs down. Plug them into anything that takes a battery, such as the electric cooking pot. It is installed separately and has its own repository and releases.

## Automatic updates

- When the game starts, the mod checks GitHub for the latest version.
- If there is a new one, a download notice with progress (%) appears at the bottom right, and the mod file in your `mods` folder is replaced with the new version.
- The new version is **applied the next time you start the game**. Everyone playing together should restart too, so the versions match.
- If the download fails, you get a notice and it tries again the next time you start the game.
- If the two players have different versions, the mod loader blocks the connection with "Missing mods!". After an update, both players should restart the game.
- The downloaded file only replaces your mod if it matches the checksum (SHA-256, `version.sha256`) published in this repository. If it does not match, or the checksum is not up yet, nothing is replaced and it checks again next time.

## Dishes

![Mod dishes](docs/showcase.webp)

Put the ingredients in a cooking pot or juicer. "A or B" means you can use either one, or mix them. Items with a small <img alt="new ingredient" src="assets/icons/rice.png" width="20"> icon are new ingredients from this mod.

### Cooking pot (33)

| Icon | Dish | Ingredients | Hunger | Thirst | Bonus hunger | Effect |
|:-:|---|---|:-:|:-:|:-:|---|
| <img alt="Spicy Fish Stew" src="assets/icons/maeuntang.png" width="48"> | **Spicy Fish Stew** | Raw Mackerel or Raw Tilapia ×2, Chili ×1, Raw Potato or Raw Beet ×1 | 40 | 5 | 45 | Run 25% faster (10 min) |
| <img alt="Curry Rice" src="assets/icons/curry.png" width="48"> | **Curry Rice** | Raw Meat or Raw Drumstick ×1, Turmeric ×1, Raw Potato ×1, <img alt="new ingredient" src="assets/icons/rice.png" width="20"> Rice ×1 | 55 | 0 | 65 |  |
| <img alt="Coconut Curry" src="assets/icons/fishcurry.png" width="48"> | **Coconut Curry** | Raw Herring or Raw Pomfret ×2, Coconut ×1, Turmeric ×1 | 40 | 10 | 50 |  |
| <img alt="Seaweed Soup" src="assets/icons/miyeokguk.png" width="48"> | **Seaweed Soup** | Silver Algae ×1, Raw Meat ×1, Raw Potato ×1 | 25 | 10 | 30 | +25 extra health (no time limit) |
| <img alt="Chicken Herb Soup" src="assets/icons/baeksuk.png" width="48"> | **Chicken Herb Soup** | Raw Drumstick ×2, Juniper ×1, Raw Potato ×1 | 45 | 15 | 60 |  |
| <img alt="Spicy Chicken" src="assets/icons/dakbokkeum.png" width="48"> | **Spicy Chicken** | Raw Drumstick ×2, Chili ×1, Raw Potato ×1 | 55 | 0 | 60 |  |
| <img alt="Honey Chicken" src="assets/icons/honeychicken.png" width="48"> | **Honey Chicken** | Raw Drumstick ×2, Honey ×1, Chili ×1 | 55 | 0 | 60 |  |
| <img alt="Salmon Steak" src="assets/icons/salmonsteak.png" width="48"> | **Salmon Steak** | Raw Salmon ×1, Turmeric ×1, Raw Potato ×1, Red Berries ×1 | 45 | 5 | 55 | Hold breath longer (10 min) |
| <img alt="Butter Salmon" src="assets/icons/salmonbutter.png" width="48"> | **Butter Salmon** | Raw Salmon ×1, Bucket of Milk ×1, Raw Potato ×1 | 40 | 5 | 45 | Hold breath longer (10 min) |
| <img alt="Braised Catfish" src="assets/icons/catfishjorim.png" width="48"> | **Braised Catfish** | Raw Catfish ×1, Chili ×1, Raw Beet ×1 | 50 | 0 | 55 |  |
| <img alt="Grilled Mackerel" src="assets/icons/mackerelset.png" width="48"> | **Grilled Mackerel** | Raw Mackerel ×2, Raw Potato ×1, Silver Algae ×1 | 50 | 5 | 55 |  |
| <img alt="Steamed Tilapia" src="assets/icons/tilapiajjim.png" width="48"> | **Steamed Tilapia** | Raw Tilapia ×2, Cave Mushroom ×1, Juniper ×1 | 45 | 10 | 50 |  |
| <img alt="Shark Hot Pot" src="assets/icons/sharkjeongol.png" width="48"> | **Shark Hot Pot** | Raw Shark Meat ×1, Cave Mushroom ×1, Bucket of Milk ×1, Raw Potato ×1 | 50 | 10 | 60 |  |
| <img alt="Shark Fin Soup" src="assets/icons/sharkfin.png" width="48"> | **Shark Fin Soup** | Raw Shark Meat ×1, Silver Algae ×1, Cave Mushroom ×1, Egg ×1 | 35 | 10 | 50 | +25 extra health (no time limit) |
| <img alt="Pufferfish Soup" src="assets/icons/bokjiri.png" width="48"> | **Pufferfish Soup** | Poison-Puffer Head ×1, Silver Algae ×1, Juniper ×1, Raw Potato ×1 | 35 | 30 | 60 |  |
| <img alt="Soy Braised Meat" src="assets/icons/jangjorim.png" width="48"> | **Soy Braised Meat** | Raw Meat ×1, Raw Beet ×2, Honey ×1 | 45 | 0 | 70 |  |
| <img alt="Pineapple Skewer" src="assets/icons/skewer.png" width="48"> | **Pineapple Skewer** | Raw Meat ×1, Pineapple ×1, Chili ×1 | 40 | 15 | 45 |  |
| <img alt="Mushroom Soup" src="assets/icons/mushroomsoup.png" width="48"> | **Mushroom Soup** | Cave Mushroom ×2, Bucket of Milk ×1, Raw Potato ×1 | 40 | 15 | 45 |  |
| <img alt="Potato Gratin" src="assets/icons/gratin.png" width="48"> | **Potato Gratin** | Raw Potato ×2, Bucket of Milk ×1, Egg ×1 | 40 | 5 | 45 |  |
| <img alt="Steamed Eggs" src="assets/icons/gyeranjjim.png" width="48"> | **Steamed Eggs** | Egg ×2, Bucket of Milk ×1 | 35 | 10 | 40 |  |
| <img alt="Fish Omelette" src="assets/icons/fishomelette.png" width="48"> | **Fish Omelette** | Raw Herring or Raw Pomfret ×1, Egg ×2, Chili ×1 | 40 | 0 | 55 |  |
| <img alt="Banana Pancakes" src="assets/icons/pancake.png" width="48"> | **Banana Pancakes** | Banana ×1, Egg ×2, Bucket of Milk ×1 | 45 | 0 | 55 |  |
| <img alt="Fruit Compote" src="assets/icons/compote.png" width="48"> | **Fruit Compote** | Strawberry ×2, Mango ×1, Honey ×1 | 35 | 20 | 55 |  |
| <img alt="Spicy Squid" src="assets/icons/ojingeobokkeum.png" width="48"> | **Spicy Squid** | <img alt="new ingredient" src="assets/icons/squid.png" width="20"> Squid ×1, Chili ×1, <img alt="new ingredient" src="assets/icons/onion.png" width="20"> Onion ×1 | 45 | 0 | 55 |  |
| <img alt="Seafood Pancake" src="assets/icons/pajeon.png" width="48"> | **Seafood Pancake** | <img alt="new ingredient" src="assets/icons/flour.png" width="20"> Flour ×1, <img alt="new ingredient" src="assets/icons/squid.png" width="20"> Squid ×1, <img alt="new ingredient" src="assets/icons/shrimp.png" width="20"> Shrimp ×1, Egg ×1 | 55 | 0 | 65 |  |
| <img alt="Boiled Octopus" src="assets/icons/sukhoe.png" width="48"> | **Boiled Octopus** | <img alt="new ingredient" src="assets/icons/octopus.png" width="20"> Octopus ×1, Chili ×1 | 40 | 5 | 50 | Swim 25% faster (10 min) |
| <img alt="Tuna Gimbap" src="assets/icons/kimbap.png" width="48"> | **Tuna Gimbap** | <img alt="new ingredient" src="assets/icons/rice.png" width="20"> Rice ×1, <img alt="new ingredient" src="assets/icons/laver.png" width="20"> Dried Seaweed ×1, <img alt="new ingredient" src="assets/icons/tuna.png" width="20"> Tuna ×1, Egg ×1 | 60 | 0 | 75 |  |
| <img alt="Rice Ball" src="assets/icons/jumeokbap.png" width="48"> | **Rice Ball** | <img alt="new ingredient" src="assets/icons/rice.png" width="20"> Rice ×1, <img alt="new ingredient" src="assets/icons/laver.png" width="20"> Dried Seaweed ×1, Raw Salmon or Raw Mackerel ×1 | 40 | 0 | 50 |  |
| <img alt="Kimchi Stew" src="assets/icons/kimchijjigae.png" width="48"> | **Kimchi Stew** | <img alt="new ingredient" src="assets/icons/cabbage.png" width="20"> Napa Cabbage ×1, Chili ×1, Raw Meat ×1, <img alt="new ingredient" src="assets/icons/garlic.png" width="20"> Garlic ×1 | 45 | 5 | 50 | Run 25% faster (10 min) |
| <img alt="Sujebi Soup" src="assets/icons/sujebi.png" width="48"> | **Sujebi Soup** | <img alt="new ingredient" src="assets/icons/flour.png" width="20"> Flour ×1, Raw Potato ×1, <img alt="new ingredient" src="assets/icons/garlic.png" width="20"> Garlic ×1 | 40 | 15 | 45 |  |
| <img alt="Shrimp Fried Rice" src="assets/icons/friedrice.png" width="48"> | **Shrimp Fried Rice** | <img alt="new ingredient" src="assets/icons/rice.png" width="20"> Rice ×1, <img alt="new ingredient" src="assets/icons/shrimp.png" width="20"> Shrimp ×1, Egg ×1, <img alt="new ingredient" src="assets/icons/onion.png" width="20"> Onion ×1 | 55 | 0 | 60 |  |
| <img alt="Garlic Shrimp" src="assets/icons/garlicshrimp.png" width="48"> | **Garlic Shrimp** | <img alt="new ingredient" src="assets/icons/shrimp.png" width="20"> Shrimp ×2, <img alt="new ingredient" src="assets/icons/garlic.png" width="20"> Garlic ×1, Bucket of Milk ×1 | 45 | 5 | 55 |  |
| <img alt="Tuna Steak" src="assets/icons/tunasteak.png" width="48"> | **Tuna Steak** | <img alt="new ingredient" src="assets/icons/tuna.png" width="20"> Tuna ×1, <img alt="new ingredient" src="assets/icons/garlic.png" width="20"> Garlic ×1, Raw Potato ×1 | 50 | 5 | 55 | Hold breath longer (10 min) |

### Juicer (7)

| Icon | Dish | Ingredients | Hunger | Thirst | Bonus thirst | Effect |
|:-:|---|---|:-:|:-:|:-:|---|
| <img alt="Banana Milk" src="assets/icons/bananamilk.png" width="48"> | **Banana Milk** | Banana ×2, Bucket of Milk ×1 | 10 | 45 | 50 |  |
| <img alt="Strawberry Milk" src="assets/icons/strawmilk.png" width="48"> | **Strawberry Milk** | Strawberry ×2, Bucket of Milk ×1 | 10 | 45 | 50 |  |
| <img alt="Watermelon Punch" src="assets/icons/hwachae.png" width="48"> | **Watermelon Punch** | Watermelon ×1, Strawberry ×1, Red Berries ×1, Bucket of Milk ×1 | 10 | 70 | 50 |  |
| <img alt="Mango Lassi" src="assets/icons/lassi.png" width="48"> | **Mango Lassi** | Mango ×2, Bucket of Milk ×1 | 10 | 45 | 55 |  |
| <img alt="Pineapple Punch" src="assets/icons/punch.png" width="48"> | **Pineapple Punch** | Pineapple ×1, Coconut ×1, Red Berries ×2 | 5 | 30 | 35 | Swim 25% faster (10 min) |
| <img alt="Golden Milk" src="assets/icons/goldenmilk.png" width="48"> | **Golden Milk** | Turmeric ×1, Honey ×1, Bucket of Milk ×1 | 5 | 25 | 35 | +25 extra health (no time limit) |
| <img alt="Berry Ade" src="assets/icons/berryade.png" width="48"> | **Berry Ade** | Red Berries ×2, Strawberry ×1, Coconut ×1 | 5 | 55 | 45 |  |

### More cooking pot dishes (17)

| Icon | Dish | Ingredients | Hunger | Thirst | Bonus hunger | Effect |
|:-:|---|---|:-:|:-:|:-:|---|
| <img alt="Bibimbap" src="assets/planned/icons/bibimbap.png" width="48"> | **Bibimbap** | <img alt="new ingredient" src="assets/icons/rice.png" width="20"> Rice ×1, Egg ×1, <img alt="new ingredient" src="assets/icons/cabbage.png" width="20"> Napa Cabbage ×1, Raw Meat or Raw Drumstick ×1 | 55 | 10 | 65 |  |
| <img alt="Kimchi Fried Rice" src="assets/planned/icons/kimchifriedrice.png" width="48"> | **Kimchi Fried Rice** | <img alt="new ingredient" src="assets/icons/rice.png" width="20"> Rice ×1, <img alt="new ingredient" src="assets/icons/cabbage.png" width="20"> Napa Cabbage ×1, Chili ×1, Egg ×1 | 55 | 0 | 60 |  |
| <img alt="Bulgogi" src="assets/planned/icons/bulgogi.png" width="48"> | **Bulgogi** | Raw Meat ×1, <img alt="new ingredient" src="assets/icons/onion.png" width="20"> Onion ×1, <img alt="new ingredient" src="assets/icons/garlic.png" width="20"> Garlic ×1, <img alt="new ingredient" src="assets/planned/icons/sugar.png" width="20"> Sugar ×1 | 55 | 0 | 65 |  |
| <img alt="Spicy Pork" src="assets/planned/icons/jeyuk.png" width="48"> | **Spicy Pork** | Raw Meat ×1, Chili ×1, <img alt="new ingredient" src="assets/icons/onion.png" width="20"> Onion ×1, <img alt="new ingredient" src="assets/planned/icons/sugar.png" width="20"> Sugar ×1 | 55 | 0 | 60 |  |
| <img alt="Dumplings" src="assets/planned/icons/mandu.png" width="48"> | **Dumplings** | <img alt="new ingredient" src="assets/icons/flour.png" width="20"> Flour ×1, Raw Meat ×1, <img alt="new ingredient" src="assets/icons/cabbage.png" width="20"> Napa Cabbage ×1, <img alt="new ingredient" src="assets/icons/onion.png" width="20"> Onion ×1 | 50 | 0 | 55 |  |
| <img alt="Seafood Kalguksu" src="assets/planned/icons/kalguksu.png" width="48"> | **Seafood Kalguksu** | <img alt="new ingredient" src="assets/icons/flour.png" width="20"> Flour ×1, <img alt="new ingredient" src="assets/icons/shrimp.png" width="20"> Shrimp ×1, <img alt="new ingredient" src="assets/icons/squid.png" width="20"> Squid ×1, <img alt="new ingredient" src="assets/icons/garlic.png" width="20"> Garlic ×1 | 50 | 20 | 55 |  |
| <img alt="Octopus Soup" src="assets/planned/icons/yeonpotang.png" width="48"> | **Octopus Soup** | <img alt="new ingredient" src="assets/icons/octopus.png" width="20"> Octopus ×1, <img alt="new ingredient" src="assets/icons/garlic.png" width="20"> Garlic ×1, <img alt="new ingredient" src="assets/icons/onion.png" width="20"> Onion ×1, <img alt="new ingredient" src="assets/icons/cabbage.png" width="20"> Napa Cabbage ×1 | 45 | 25 | 55 |  |
| <img alt="Shrimp Tempura" src="assets/planned/icons/shrimptempura.png" width="48"> | **Shrimp Tempura** | <img alt="new ingredient" src="assets/icons/shrimp.png" width="20"> Shrimp ×2, <img alt="new ingredient" src="assets/icons/flour.png" width="20"> Flour ×1, Egg ×1 | 50 | 0 | 55 |  |
| <img alt="Seafood Paella" src="assets/planned/icons/paella.png" width="48"> | **Seafood Paella** | <img alt="new ingredient" src="assets/icons/rice.png" width="20"> Rice ×1, <img alt="new ingredient" src="assets/icons/shrimp.png" width="20"> Shrimp ×1, <img alt="new ingredient" src="assets/icons/squid.png" width="20"> Squid ×1, Turmeric ×1 | 60 | 0 | 70 |  |
| <img alt="Borscht" src="assets/planned/icons/borscht.png" width="48"> | **Borscht** | Raw Beet ×2, <img alt="new ingredient" src="assets/icons/cabbage.png" width="20"> Napa Cabbage ×1, <img alt="new ingredient" src="assets/icons/onion.png" width="20"> Onion ×1 | 40 | 25 | 45 |  |
| <img alt="Fish and Chips" src="assets/planned/icons/fishandchips.png" width="48"> | **Fish and Chips** | Raw Herring, Raw Pomfret, Raw Mackerel or Raw Tilapia ×1, Raw Potato ×1, <img alt="new ingredient" src="assets/icons/flour.png" width="20"> Flour ×1 | 50 | 0 | 55 |  |
| <img alt="Cream Pasta" src="assets/planned/icons/creampasta.png" width="48"> | **Cream Pasta** | <img alt="new ingredient" src="assets/icons/flour.png" width="20"> Flour ×1, Egg ×1, Bucket of Milk ×1, Raw Meat ×1 | 55 | 0 | 60 |  |
| <img alt="BBQ Pork Ribs" src="assets/planned/icons/porkribs.png" width="48"> | **BBQ Pork Ribs** | Raw Meat ×1, Chili ×1, <img alt="new ingredient" src="assets/planned/icons/sugar.png" width="20"> Sugar ×1 | 60 | 0 | 65 |  |
| <img alt="Tangsuyuk" src="assets/planned/icons/tangsuyuk.png" width="48"> | **Tangsuyuk** | Raw Meat ×1, <img alt="new ingredient" src="assets/icons/flour.png" width="20"> Flour ×1, Pineapple ×1, <img alt="new ingredient" src="assets/planned/icons/sugar.png" width="20"> Sugar ×1 | 55 | 5 | 60 |  |
| <img alt="Tteokbokki" src="assets/planned/icons/tteokbokki.png" width="48"> | **Tteokbokki** | <img alt="new ingredient" src="assets/icons/rice.png" width="20"> Rice ×1, Chili ×1, <img alt="new ingredient" src="assets/icons/cabbage.png" width="20"> Napa Cabbage ×1, <img alt="new ingredient" src="assets/planned/icons/sugar.png" width="20"> Sugar ×1 | 50 | 10 | 55 |  |
| <img alt="Custard Pudding" src="assets/planned/icons/pudding.png" width="48"> | **Custard Pudding** | Egg ×1, Bucket of Milk ×1, <img alt="new ingredient" src="assets/planned/icons/sugar.png" width="20"> Sugar ×1 | 35 | 10 | 45 |  |
| <img alt="Strawberry Cake" src="assets/planned/icons/strawberrycake.png" width="48"> | **Strawberry Cake** | <img alt="new ingredient" src="assets/icons/flour.png" width="20"> Flour ×1, Egg ×1, Strawberry ×1, <img alt="new ingredient" src="assets/planned/icons/sugar.png" width="20"> Sugar ×1 | 40 | 5 | 50 |  |

## New ingredients and seeds

| Icon | Name | Where to get it |
|:-:|---|---|
| <img alt="Squid" src="assets/icons/squid.png" width="48"> | **Squid** | Fishing without bait, 8% |
| <img alt="Shrimp" src="assets/icons/shrimp.png" width="48"> | **Shrimp** | Fishing without bait, 8% |
| <img alt="Octopus" src="assets/icons/octopus.png" width="48"> | **Octopus** | Fishing without bait, 3% |
| <img alt="Tuna" src="assets/icons/tuna.png" width="48"> | **Tuna** | Fishing with the metal rod and no bait, 3% |
| <img alt="Rice" src="assets/icons/rice.png" width="48"> | **Rice** | Floating barrels 10% (1 to 3), harvesting rice |
| <img alt="Flour" src="assets/icons/flour.png" width="48"> | **Flour** | Floating barrels 10% (1 to 3) |
| <img alt="Dried Seaweed" src="assets/icons/laver.png" width="48"> | **Dried Seaweed** | Crafting menu, food tab: 3 Sea Vine -> 1 |
| <img alt="Garlic" src="assets/icons/garlic.png" width="48"> | **Garlic** | Crop plot (Garlic Seeds) |
| <img alt="Onion" src="assets/icons/onion.png" width="48"> | **Onion** | Crop plot (Onion Seeds) |
| <img alt="Napa Cabbage" src="assets/icons/cabbage.png" width="48"> | **Napa Cabbage** | Crop plot (Napa Cabbage Seeds) |
| <img alt="Garlic Seeds" src="assets/icons/seed_garlic.png" width="48"> | **Garlic Seeds** | Floating barrels 5% (1 to 2), harvesting garlic |
| <img alt="Onion Seeds" src="assets/icons/seed_onion.png" width="48"> | **Onion Seeds** | Floating barrels 5% (1 to 2), harvesting onions |
| <img alt="Napa Cabbage Seeds" src="assets/icons/seed_cabbage.png" width="48"> | **Napa Cabbage Seeds** | Floating barrels 5% (1 to 2), harvesting cabbage |
| <img alt="Rice Seeds" src="assets/icons/seed_rice.png" width="48"> | **Rice Seeds** | Floating barrels 5% (1 to 2), harvesting rice |
| <img alt="Sugarcane" src="assets/planned/icons/sugarcane.png" width="48"> | **Sugarcane** | Floating barrels 5% (1 to 2), replant the stalk on a crop plot |
| <img alt="Sugar" src="assets/planned/icons/sugar.png" width="48"> | **Sugar** | Crafting menu, Food tab: 2 Sugarcane -> 1 Sugar |

- The fishing chances only apply when no bait is attached. Fishing with bait is unchanged from the base game.
- Crops grow like the base game's beets. Harvesting a grown crop gives the crop plus 1 to 3 seeds (see More farming below for good harvests).
- Raw seafood (squid, shrimp, octopus, tuna) can also be eaten as is.

## Grilled foods

| Icon | Name | How to make |
|:-:|---|---|
| <img alt="Grilled Squid" src="assets/icons/grilled_squid.png" width="48"> | **Grilled Squid** | Grill Squid |
| <img alt="Grilled Shrimp" src="assets/icons/grilled_shrimp.png" width="48"> | **Grilled Shrimp** | Grill Shrimp |
| <img alt="Grilled Octopus" src="assets/icons/grilled_octopus.png" width="48"> | **Grilled Octopus** | Grill Octopus |
| <img alt="Grilled Tuna" src="assets/icons/grilled_tuna.png" width="48"> | **Grilled Tuna** | Grill Tuna |

## More farming

<img src="docs/media/harvest.gif" width="640" alt="Three ripe napa cabbages in a plot: normal on the left, a good harvest with a bluish silver sparkle in the middle, a bumper crop with a gold sparkle on the right">

*From left: normal, good harvest (bluish silver), bumper crop (gold)*

- **Good harvests:** when a crop finishes growing it may become a good harvest (+1) or bumper crop (+2), and sparkles appear around its top (bluish silver for good, gold for bumper). The sparkles are attached to the crop, so they stay on it even while the raft moves. This also applies to the base game's crops.
  - Crops with separate seeds (garlic, onion, napa cabbage, rice and so on): 1 crop, 15% good, 5% bumper. 1 to 3 seeds.
  - Crops you plant as themselves (chili, potato, beet, sugarcane and so on): 2, 8% good, 2% bumper.
  - Fruit trees planted in plots: 5% chance of 1 extra per axe hit.
- **Plant 7 island ingredients:** hold chili, turmeric, juniper, cave mushroom, red berries, silver algae or sea vine and plant it on a crop plot. Silver algae needs water 3 times and sea vine 10 times to finish (rain counts).

## Fish trap

<img src="docs/media/trap.gif" width="640" alt="A fish trap tied by a rope to a post at the raft edge hangs in the water under a buoy, is pulled up onto the deck, then goes back down">

*Tied to a post and hanging in the water; open its window and it is pulled up.*

- **Learn:** not known from the start. Research plank, rope, scrap and nail at the research table, then learn it there like the base game's item nets.
- **Craft:** Crafting menu, Other tab, next to the item nets. Plank ×6, Rope ×4, Scrap ×2, Nail ×4
- **Place:** only on a foundation next to the sea, one per tile. It snaps to the middle of the tile and turns to face the sea (where it can't go, the preview turns red with a reason). A post goes in at the sea edge and the trap hangs from it in the water.
- **Bait:** the first slot of the trap window is the bait slot. Only raw drumstick, raw meat and raw shark meat go there, one kind at a time. Other items can't go in the bait slot, and bait can't go in the catch slots.
- **Catch:** every 3 minutes it uses 1 bait.

  | Bait | Fish per catch |
  |---|---|
  | Raw drumstick | 1 |
  | Raw meat | 1-2 |
  | Raw shark meat | 2-3 |

  It catches herring, pomfret, mackerel, tilapia, salmon, catfish and this mod's shrimp, squid, octopus and tuna. Better meat catches bigger fish more often; tuna comes rarely and only with raw meat or shark meat. Trophy fish are rod-only and never come from the trap.
- **Good to know:** it holds up to 15 catches in 15 slots and stops when full. While the window is open the trap is pulled up and does not fish. Look at the post or the trap to see catches and bait; you can also open it from the post.

## Seagull trap

<img src="docs/media/gulltrap.gif" width="640" alt="A seagull flies in, lands on the perch of the blue seagull trap, walks inside and the door shuts">

*A seagull flies to the baited trap, walks in, and the door shuts.*

- **Learn:** not known from the start. Research bird nest, plank, nail, rope and scrap at the research table, then learn it there.
- **Craft:** Crafting menu, Other tab, in the same row as the bird nest. Bird nest ×1, Plank ×4, Nail ×6, Rope ×3, Scrap ×2
- **Place:** on the raft like a bird nest. The blue house has a perch in front and a door that slides up and down.
- **Bait and catch:** put rice or rice seeds (one kind at a time) in the first slot. A seagull flies in, lands on the perch, folds its wings and walks inside. The door shuts and 1 bait becomes **2 raw drumsticks and 6 feathers** (the same as killing a seagull). The door opens again after a while.
- **Priority:** while a trap holds bait, seagulls go to it before crop plots, scarecrows and bird nests. Seagulls heading for or pecking crops turn to the trap. While the door is shut after a catch (with bait left), they leave crops alone and wait. A trap with no bait or no room is ignored and seagulls behave as in the base game.
- **Good to know:** seagulls stay away while someone is within about 2.5 m. Handy for collecting drumstick bait for the fish trap.

## Cookbook and mastery

<img src="docs/media/cookbook_en.gif" width="640" alt="The cookbook screen showing Spicy Fish Stew with a Novice stamp, Bibimbap with a Master stamp, Kimchi Stew with a Skilled stamp and Tuna Gimbap with a Novice stamp">

*Cook the same dish 1, 3 and 10 times for Novice, Skilled and Master stamps.*

- In the notebook (T), open **Cookbook** to browse the 57 mod dishes by All, Meals and Drinks, with ingredients and cook counts. The Guide tab explains this mod.
- Cooking a dish once adds it to the cookbook. Collect 33%, 66% and 100% to receive the **Chef Hat Trophy**, the **Apron Trophy** and the **Legendary Fishing Rod** (fishes like a metal rod and never wears out).
- **Mastery stamps:** cook the same dish 1, 3 and 10 times for Novice (cooking time -50%), Skilled (10% chance of 1 more portion) and Master (dish effects +50%). The player who starts cooking gets the count.
- **Hidden effects:** some dishes give a hidden effect when eaten together. They are revealed in the cookbook the first time they trigger, so try to find them.
- Cookbook and mastery progress is saved per world **on each player's PC** in `RMF_dex\<world id>.txt`, not in the world save. It is saved right away when a dish is finished, when the game saves, and when you return to the main menu. If you move a world to another PC, copy this file too to keep your progress.

## Electric cooking pot

<img src="docs/media/epot_cook.gif" width="640" alt="Two potatoes and two beets on the electric cooking pot table go into the pot when cooking starts, the lid closes and it steams. A battery is plugged in at the front">

*Fill the 4 slots and start cooking: the lid closes and it bubbles away, powered by the battery at the front instead of firewood.*

- **Learn:** not known from the start. Research Plank, Plastic, Metal Ingot, Bolt, Vine Goo and Circuit Board at the research table.
- **Craft:** Food & Water tab, right after the juicer. Plank ×6, Plastic ×6, Metal Ingot ×4, Bolt ×1, Vine Goo ×4, Circuit Board ×1
- **Use:** works like the normal cooking pot with 4 ingredient slots. Put a battery in the front instead of firewood; it uses 5 battery charge per minute while cooking. Cooks both base game and mod dishes.

## Where to find recipe papers

<img src="docs/media/barrel.jpg" width="480" alt="A wooden barrel floating in the sea next to the raft (a base game object)">

*A floating barrel. Mod recipe papers turn up wherever the base game hands out recipes, like these barrels and the crates on islands and abandoned rafts.*

- **47 papers for dishes without a buff** are mixed into the base game's recipe drop tables (floating barrels, crates on islands and abandoned rafts and so on) at the same weight as the original recipes. The base game's overall chance of finding a recipe stays the same.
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

## Using it with other mods

- This mod adds to the base game's functions before or after they run instead of skipping them. It only blocks the original behaviour for its own objects (electric pot, seagull trap, fish trap slots).
- It can still overlap with mods that change the same things. In particular, **inventory or storage sorting mods** (moving or auto-sorting slots) can clash with the fish trap and seagull trap slot rules (bait only in the first slot), and **mods that change seagull behaviour** can clash with the seagull trap.
- When another mod also patches a function this mod patches, the game log (`Player.log`) gets a line saying so ("다른 모드도 고친 곳 패치", meaning "patched a spot another mod also patched"). Please include that line if you report a problem.

## Folders

- `src/`: mod code (`RaftMoreFoods.cs`), descriptions (`desc.txt` Korean, `desc.en.txt` English), held-item and dish layout settings (`poses.txt`, `dishes.txt`), `modinfo.json`
- `assets/icons/`: inventory icons (`<id>.png`) and recipe paper icons (`recipe_<id>.png`)
- `assets/models/`: 3D models (GLB) for ingredients, dishes and crops
- `assets/planned/`: icons and 3D models for the dishes, ingredients, fish trap, seagull trap, electric cooking pot and rewards added from 0.8 on. The seagull trap 3D parts are made from the game's bird nest model, so they ship only in the release file, not in this repo.
- `tools/build.ps1`: builds the `.rmod` file (`pwsh tools/build.ps1` -> `dist/RaftMoreFoods.rmod`)
- `docs/`: design notes, feature images (`docs/media/`), the pamphlet (`docs/pamphlet/`) and the slide viewer (`docs/slides/`)
- The source of truth for dish stats and ingredients is `Data` in `src/RaftMoreFoods.cs`. `spec.json` is an early design note and may not match the current numbers.

## How it was made

- **Design:** [@ge-onu](https://github.com/ge-onu) chose the menu, ingredients, drop rules and art style.
- **In-game checks:** there are two kinds: things @ge-onu checked by playing, and things an AI agent checked automatically with developer test commands.
- **Code and specs:** written by Aside (an AI agent running Anthropic's Claude models). Aside (Claude) also ran the automated in-game tests, captured the feature images and GIFs, and reviewed them.
- **Icons:** drawn with Aside's AI image generation.
- **3D models:** made with [Meshy](https://www.meshy.ai) (AI 3D generation). The first 8 ingredients (0.4) were tried with Stable Fast 3D on Hugging Face, but all of them were replaced by Meshy models in 0.7.1 and none remain in the mod.
- **Pamphlet and slide viewer:** laid out by OpenAI Codex (the coding agent that comes with a ChatGPT subscription); Aside filled in the text and images.
- **Non-AI tools:** Raft Mod Loader, Harmony (patching game functions), ffmpeg (making GIFs). Fonts: Black Han Sans (English stamps), Jua (cookbook text, pamphlet), Caveat (the "or" in the cookbook), Gaegu and Patrick Hand (pamphlet), all under the SIL Open Font License.
- **No game files included:** This repository does not include the game's code, the game's art, or other people's mods.

Raft is a game by Redbeet Interactive. This is an unofficial fan mod. License: MIT.
