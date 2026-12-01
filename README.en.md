# Raft More Foods

[한국어](README.md) | **English**

A mod for **Raft** (Steam) that adds 40 new dishes, mostly Korean home cooking, plus new ingredients and crops. It runs on the **Raft Mod Loader (RML)**.

![All 40 dishes](docs/showcase.png)

> **Status: early beta (0.2.x).** The new dishes, icons, recipes and recipe papers work in game. The look of soups held in hand has been updated. Plates and drinks still borrow the original game models.

## What it adds

- **40 dishes**: 33 cooking pot meals and 7 juicer drinks, such as spicy fish stew (maeuntang), kimchi stew, tuna gimbap and seafood pancake.
- **10 new ingredients**
  - Fishing: squid, shrimp, octopus, tuna (tuna needs a metal rod)
  - Floating barrels: rice, flour
  - Crafting: dried laver (from Sea Vine)
  - Farming: garlic, onion, napa cabbage
- **3 new seeds**: garlic, onion, cabbage. They drop from floating barrels.
- **40 recipe papers**
  - You only find the ones you don't have yet. They come from fishing (3%), floating barrels (8%) and decoration packages (35%).
  - Pin them on the cooking pot board or a wall. The game draws the ingredient icons for you.
- **Buff dishes** reuse the game's own buffs: run faster, swim faster, hold breath longer, extra hearts.

## Install

1. Install the [Raft Mod Loader](https://www.raftmodding.com/loader) and launch it once.
2. Put `RaftMoreFoods.rmod` in the `mods` folder inside your Raft install folder.
3. Start the game with **Play** in the launcher.

In multiplayer, **every player needs the same version** of the mod.

## Protecting your items (please read)

- If you open a world that used this mod **without the mod (plain Raft) and it saves**, the base game does not know the mod's items (new ingredients, dishes, recipe papers) and saves the world without them. This is how the base game behaves with every Raft mod.
- Always launch the game through the mod loader (RML), and only one copy. Launching Raft directly from Steam does not load mods.
- To help, this mod copies the latest save to `%USERPROFILE%\AppData\LocalLow\Redbeet Interactive\Raft\RMF_backups\<world name>\` every time a world is opened (last 10 per world). If items went missing, close the game and copy a backup back over the world's `-Latest` save folder.
- Knocked out alone on Hard? Type `rmf_revive` in the F10 console to get back up with your inventory.

## Console commands (F10)

These are for testing.

| Command | What it does |
|---|---|
| `rmf_list` | List all dish and ingredient ids |
| `rmf_give <id> [amount]` | Give a new item |
| `rmf_ingredients <dish id>` | Give the ingredients for one dish |
| `rmf_giveall <bowl\|plate\|drink\|ingredient\|paper> [page]` | Give one of each item in a group |

## Dishes

"A or B" means you can use either one, or mix them.

### Cooking pot (33)

| Icon | Dish | Ingredient 1 | Ingredient 2 | Ingredient 3 | Ingredient 4 | Effect |
|:-:|---|---|---|---|---|---|
| <img src="assets/icons/maeuntang.png" width="48"> | **Spicy Fish Stew** (매운탕) | Raw Mackerel or Raw Tilapia ×2 | Chili ×1 | Potato or Beet ×1 |  | Run faster |
| <img src="assets/icons/curry.png" width="48"> | **Curry Rice** (카레라이스) | Raw Meat or Raw Drumstick ×1 | Turmeric ×1 | Potato ×1 | <img src="assets/icons/rice.png" width="20"> Rice ×1 |  |
| <img src="assets/icons/fishcurry.png" width="48"> | **Coconut Fish Curry** (코코넛 생선 카레) | Raw Herring or Raw Pomfret ×2 | Coconut ×1 | Turmeric ×1 |  |  |
| <img src="assets/icons/miyeokguk.png" width="48"> | **Seaweed Soup** (미역국) | Silver Algae ×2 | Raw Meat ×1 | Potato ×1 |  | Extra hearts |
| <img src="assets/icons/baeksuk.png" width="48"> | **Chicken Herb Soup** (닭백숙) | Raw Drumstick ×2 | Juniper ×1 | Potato ×1 |  |  |
| <img src="assets/icons/dakbokkeum.png" width="48"> | **Spicy Braised Chicken** (닭볶음탕) | Raw Drumstick ×2 | Chili ×1 | Potato ×1 |  |  |
| <img src="assets/icons/honeychicken.png" width="48"> | **Honey Chicken** (허니 치킨) | Raw Drumstick ×2 | Honey ×1 | Chili ×1 |  |  |
| <img src="assets/icons/salmonsteak.png" width="48"> | **Salmon Steak** (연어 스테이크) | Raw Salmon ×1 | Turmeric ×1 | Potato ×1 | Red Berries ×1 | Hold breath longer |
| <img src="assets/icons/salmonbutter.png" width="48"> | **Butter Salmon** (연어 버터구이) | Raw Salmon ×1 | Bucket of Milk ×1 | Potato ×1 |  | Hold breath longer |
| <img src="assets/icons/catfishjorim.png" width="48"> | **Braised Catfish** (메기 조림) | Raw Catfish ×1 | Chili ×1 | Beet ×1 |  |  |
| <img src="assets/icons/mackerelset.png" width="48"> | **Grilled Mackerel Set** (고등어 구이 정식) | Raw Mackerel ×2 | Potato ×1 | Silver Algae ×1 |  |  |
| <img src="assets/icons/tilapiajjim.png" width="48"> | **Steamed Tilapia** (틸라피아 버섯찜) | Raw Tilapia ×2 | Cave Mushroom ×1 | Juniper ×1 |  |  |
| <img src="assets/icons/sharkjeongol.png" width="48"> | **Shark Hot Pot** (상어 전골) | Raw Shark Meat ×1 | Cave Mushroom ×1 | Bucket of Milk ×1 | Potato ×1 |  |
| <img src="assets/icons/sharkfin.png" width="48"> | **Shark Fin Soup** (상어 지느러미 수프) | Raw Shark Meat ×1 | Silver Algae ×1 | Cave Mushroom ×1 | Egg ×1 | Extra hearts |
| <img src="assets/icons/bokjiri.png" width="48"> | **Puffer Fish Clear Soup** (복어 지리) | Poison-Puffer Head ×1 | Silver Algae ×1 | Juniper ×1 | Potato ×1 |  |
| <img src="assets/icons/jangjorim.png" width="48"> | **Soy Braised Meat** (장조림) | Raw Meat ×1 | Beet ×2 | Honey ×1 |  |  |
| <img src="assets/icons/skewer.png" width="48"> | **Pineapple Meat Skewer** (파인애플 고기꼬치) | Raw Meat ×1 | Pineapple ×1 | Chili ×1 |  |  |
| <img src="assets/icons/mushroomsoup.png" width="48"> | **Mushroom Cream Soup** (버섯 크림수프) | Cave Mushroom ×2 | Bucket of Milk ×1 | Potato ×1 |  |  |
| <img src="assets/icons/gratin.png" width="48"> | **Potato Gratin** (감자 그라탕) | Potato ×2 | Bucket of Milk ×1 | Egg ×1 |  |  |
| <img src="assets/icons/gyeranjjim.png" width="48"> | **Steamed Eggs** (계란찜) | Egg ×2 | Bucket of Milk ×1 |  |  |  |
| <img src="assets/icons/fishomelette.png" width="48"> | **Fish Omelette** (생선 오믈렛) | Raw Herring or Raw Pomfret ×1 | Egg ×2 | Chili ×1 |  |  |
| <img src="assets/icons/pancake.png" width="48"> | **Banana Pancakes** (바나나 팬케이크) | Banana ×1 | Egg ×2 | Bucket of Milk ×1 |  |  |
| <img src="assets/icons/compote.png" width="48"> | **Honey Fruit Compote** (꿀 과일 조림) | Strawberry ×2 | Mango ×1 | Honey ×1 |  |  |
| <img src="assets/icons/ojingeobokkeum.png" width="48"> | **Spicy Stir-fried Squid** (오징어볶음) | <img src="assets/icons/squid.png" width="20"> Squid ×1 | Chili ×1 | <img src="assets/icons/onion.png" width="20"> Onion ×1 |  |  |
| <img src="assets/icons/pajeon.png" width="48"> | **Seafood Pancake** (해물파전) | <img src="assets/icons/flour.png" width="20"> Flour ×1 | <img src="assets/icons/squid.png" width="20"> Squid ×1 | <img src="assets/icons/shrimp.png" width="20"> Shrimp ×1 | Egg ×1 |  |
| <img src="assets/icons/sukhoe.png" width="48"> | **Boiled Octopus** (문어숙회) | <img src="assets/icons/octopus.png" width="20"> Octopus ×1 | Chili ×1 |  |  | Swim faster |
| <img src="assets/icons/kimbap.png" width="48"> | **Tuna Gimbap** (참치김밥) | <img src="assets/icons/rice.png" width="20"> Rice ×1 | <img src="assets/icons/laver.png" width="20"> Dried Laver (Gim) ×1 | <img src="assets/icons/tuna.png" width="20"> Tuna ×1 | Egg ×1 |  |
| <img src="assets/icons/jumeokbap.png" width="48"> | **Rice Ball** (주먹밥) | <img src="assets/icons/rice.png" width="20"> Rice ×1 | <img src="assets/icons/laver.png" width="20"> Dried Laver (Gim) ×1 | Raw Salmon or Raw Mackerel ×1 |  |  |
| <img src="assets/icons/kimchijjigae.png" width="48"> | **Kimchi Stew** (김치찌개) | <img src="assets/icons/cabbage.png" width="20"> Napa Cabbage ×1 | Chili ×1 | Raw Meat ×1 | <img src="assets/icons/garlic.png" width="20"> Garlic ×1 | Run faster |
| <img src="assets/icons/sujebi.png" width="48"> | **Hand-torn Noodle Soup** (수제비) | <img src="assets/icons/flour.png" width="20"> Flour ×1 | Potato ×1 | <img src="assets/icons/garlic.png" width="20"> Garlic ×1 |  |  |
| <img src="assets/icons/friedrice.png" width="48"> | **Shrimp Fried Rice** (새우 볶음밥) | <img src="assets/icons/rice.png" width="20"> Rice ×1 | <img src="assets/icons/shrimp.png" width="20"> Shrimp ×1 | Egg ×1 | <img src="assets/icons/onion.png" width="20"> Onion ×1 |  |
| <img src="assets/icons/garlicshrimp.png" width="48"> | **Garlic Butter Shrimp** (마늘 버터 새우구이) | <img src="assets/icons/shrimp.png" width="20"> Shrimp ×2 | <img src="assets/icons/garlic.png" width="20"> Garlic ×1 | Bucket of Milk ×1 |  |  |
| <img src="assets/icons/tunasteak.png" width="48"> | **Tuna Steak** (참치 스테이크) | <img src="assets/icons/tuna.png" width="20"> Tuna ×1 | <img src="assets/icons/garlic.png" width="20"> Garlic ×1 | Potato ×1 |  | Hold breath longer |

### Juicer (7)

| Icon | Dish | Ingredient 1 | Ingredient 2 | Ingredient 3 | Ingredient 4 | Effect |
|:-:|---|---|---|---|---|---|
| <img src="assets/icons/bananamilk.png" width="48"> | **Banana Milk** (바나나 우유) | Banana ×2 | Bucket of Milk ×1 |  |  |  |
| <img src="assets/icons/strawmilk.png" width="48"> | **Strawberry Milk** (딸기 우유) | Strawberry ×2 | Bucket of Milk ×1 |  |  |  |
| <img src="assets/icons/hwachae.png" width="48"> | **Watermelon Punch** (수박 화채) | Watermelon ×1 | Strawberry ×1 | Red Berries ×1 | Bucket of Milk ×1 |  |
| <img src="assets/icons/lassi.png" width="48"> | **Mango Lassi** (망고 라씨) | Mango ×2 | Bucket of Milk ×1 |  |  |  |
| <img src="assets/icons/punch.png" width="48"> | **Pineapple Punch** (파인애플 펀치) | Pineapple ×1 | Coconut ×1 | Red Berries ×2 |  | Swim faster |
| <img src="assets/icons/goldenmilk.png" width="48"> | **Golden Milk** (골든 밀크) | Turmeric ×1 | Honey ×1 | Bucket of Milk ×1 |  | Extra hearts |
| <img src="assets/icons/berryade.png" width="48"> | **Berry Ade** (베리 에이드) | Red Berries ×2 | Strawberry ×1 | Coconut ×1 |  |  |

## New ingredients and seeds

| Icon | Name | Where to get it |
|:-:|---|---|
| <img src="assets/icons/squid.png" width="48"> | **Squid** (오징어) | Fishing |
| <img src="assets/icons/shrimp.png" width="48"> | **Shrimp** (새우) | Fishing |
| <img src="assets/icons/octopus.png" width="48"> | **Octopus** (문어) | Fishing (rare) |
| <img src="assets/icons/tuna.png" width="48"> | **Tuna** (참치) | Fishing with a metal rod (rare) |
| <img src="assets/icons/rice.png" width="48"> | **Rice** (쌀) | Floating barrels, decoration packages |
| <img src="assets/icons/flour.png" width="48"> | **Flour** (밀가루) | Floating barrels, decoration packages |
| <img src="assets/icons/laver.png" width="48"> | **Dried Laver (Gim)** (김) | Crafted: 3 Sea Vine |
| <img src="assets/icons/garlic.png" width="48"> | **Garlic** (마늘) | Grown from Garlic Seed |
| <img src="assets/icons/onion.png" width="48"> | **Onion** (양파) | Grown from Onion Seed |
| <img src="assets/icons/cabbage.png" width="48"> | **Napa Cabbage** (배추) | Grown from Cabbage Seed |
| <img src="assets/icons/seed_garlic.png" width="48"> | **Garlic Seed** (마늘 씨앗) | Floating barrels |
| <img src="assets/icons/seed_onion.png" width="48"> | **Onion Seed** (양파 씨앗) | Floating barrels |
| <img src="assets/icons/seed_cabbage.png" width="48"> | **Cabbage Seed** (배추 씨앗) | Floating barrels |

## Roadmap

| Stage | What | Status |
|---|---|---|
| 1 | Items, icons, cooking recipes, recipe papers and drops, crops | Done, testing in game |
| 2 | Held-item looks in the same art style (soups first, then plates and drinks), 3D models for new ingredients | In progress |

## How it was made

- **Design and testing:** [@ge-onu](https://github.com/ge-onu) chose the menu, ingredients, drop rules and art style, and tests in game.
- **AI-assisted:** The code was written with an AI agent (Aside, Claude). The icons and soup textures were made with AI image generation.
- **No game files included:** This repository does not include the game's code, the game's art, or other people's mods.

Raft is a game by Redbeet Interactive. This is an unofficial fan mod. License: MIT.
