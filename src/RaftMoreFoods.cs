using HarmonyLib;
using HMLLibrary;
using RaftModLoader;
using I2.Loc;
using System;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace RaftMoreFoods
{
    // ------------------------------------------------------------------
    // 데이터 정의 (spec.json과 같은 내용)
    // ------------------------------------------------------------------
    public class IngDef
    {
        public string id, ko, desc, template, heldLike;
        public int index;
        public bool edible;
        public IngDef(int index, string id, string ko, string desc, string template, string heldLike, bool edible)
        { this.index = index; this.id = id; this.ko = ko; this.desc = desc; this.template = template; this.heldLike = heldLike; this.edible = edible; }
    }

    public class DishDef
    {
        public string id, ko, en, station, container, buff;
        public int index, hunger, thirst, bonus;
        public string[][] cost; // 각 항목: { "재료1|재료2", "개수" }
        public DishDef(int index, string id, string ko, string en, string station, string container, int hunger, int thirst, int bonus, string buff, params string[][] cost)
        { this.index = index; this.id = id; this.ko = ko; this.en = en; this.station = station; this.container = container; this.hunger = hunger; this.thirst = thirst; this.bonus = bonus; this.buff = buff; this.cost = cost; }
    }

    public class CropDef
    {
        public string seedId, cropId, plantTemplate;
        public CropDef(string seedId, string cropId, string plantTemplate) { this.seedId = seedId; this.cropId = cropId; this.plantTemplate = plantTemplate; }
    }

    // 0.7.33: 오류 보호와 알림. 오류는 경고(LogWarning)로만 남김(LogError는 모드 로더 오류 알림을 띄움). 같은 곳 오류는 알림을 한 번만
    public static class RmfSafe
    {
        static readonly HashSet<string> notified = new HashSet<string>();
        static readonly List<string> missing = new List<string>();

        public static void Report(string where, Exception e)
        {
            try
            {
                Debug.LogWarning("[RaftMoreFoods] error caught (" + where + "): " + e);
                if (notified.Add(where)) { Debug.LogWarning("[RaftMoreFoods] 오류 막음: " + where); Notify(Main.Lang("RMF: 오류를 막았어요\n게임은 그대로 계속돼요", "RMF: an error was caught\nThe game keeps running")); }
            }
            catch { }
        }

        // 원본 게임 아이템을 못 찾아 모드 아이템·레시피를 못 만든 경우 모아 두었다가 시작이 끝나면 알림
        public static void Missing(string vanilla, string what)
        {
            var s = vanilla + " -> " + what;
            if (!missing.Contains(s)) missing.Add(s);
            Debug.LogWarning("[RaftMoreFoods] vanilla item not found: " + s);
        }

        public static void ReportMissing()
        {
            if (missing.Count == 0) return;
            var list = string.Join(", ", missing.Take(6).ToArray()) + (missing.Count > 6 ? " ..." : "");
            Debug.LogWarning("[RaftMoreFoods] 원본 아이템 없음: " + list);
            Notify(Main.Lang("RMF: 아이템 " + missing.Count + "개를 못 만들었어요\n게임 업데이트 영향일 수 있어요",
                          "RMF: " + missing.Count + " item(s) could not be made\nA game update may have renamed them"), 20);
        }

        public static void Notify(string text, int seconds = 12)
        {
            // 2026-12-11: RML 알림 칸은 한 줄(한글 20자 안팎)이라 긴 글은 '...'으로 잘림 -> 줄바꿈마다 짧은 알림을 따로 띄움(위에서 아래로 읽힘)
            try { if (HNotify.instance != null) foreach (var part in text.Split('\n')) if (part.Trim().Length > 0) HNotify.instance.AddNotification(HNotify.NotificationType.normal, part.Trim(), seconds); } catch { }
            Debug.Log("[RaftMoreFoods] " + text.Replace("\n", " / "));
        }
    }

    public static class Data
    {
        public const int PaperIndexOffset = 100; // 요리 번호 + 100 = 레시피 종이 번호
        public const uint RecipeIndexBase = 4600;

        public static readonly string AnyFish = "Raw_Herring|Raw_Pomfret|Raw_Mackerel|Raw_Tilapia|Raw_Catfish|Raw_Salmon";

        public static IngDef[] Ingredients = new IngDef[]
        {
            new IngDef(23100, "squid",   "오징어",  "낚시로 잡은 오징어. 볶음이나 파전에 좋아요.", "Raw_Mackerel", "Raw_Mackerel", true),
            new IngDef(23101, "shrimp",  "새우",    "낚시로 잡은 새우. 볶음밥과 파전에 넣어요.", "Raw_Herring", "Raw_Herring", true),
            new IngDef(23102, "octopus", "문어",    "드물게 잡히는 문어. 숙회로 먹어요.", "Raw_Catfish", "Raw_Catfish", true),
            new IngDef(23103, "tuna",    "참치",    "금속 낚싯대로만 드물게 잡히는 참치.", "Raw_Salmon", "Raw_Salmon", true),
            new IngDef(23104, "rice",    "쌀",      "떠다니는 나무통에서 나오는 쌀 한 자루.", "Raw_Potato", "Raw_Potato", false),
            new IngDef(23105, "flour",   "밀가루",  "나무통에서 나오는 밀가루. 파전과 수제비 재료.", "Raw_Potato", "Raw_Potato", false),
            new IngDef(23106, "laver",   "김",      "바다덩굴을 말려 만든 김. 김밥과 주먹밥 재료.", "SilverAlgae", "SilverAlgae", true),
            new IngDef(23107, "garlic",  "마늘",    "밭에서 기른 마늘.", "Raw_Potato", "Raw_Potato", false),
            new IngDef(23108, "onion",   "양파",    "밭에서 기른 양파.", "Raw_Beet", "Raw_Beet", false),
            new IngDef(23109, "cabbage", "배추",    "밭에서 기른 배추. 김치찌개 재료.", "Raw_Beet", "Raw_Beet", true),
            new IngDef(23110, "seed_garlic",  "마늘 씨앗", "밭에 심으면 마늘이 자라요.", "Raw_Beet", "Raw_Herring", false),
            new IngDef(23111, "seed_onion",   "양파 씨앗", "밭에 심으면 양파가 자라요.", "Raw_Beet", "Raw_Herring", false),
            new IngDef(23112, "seed_cabbage", "배추 씨앗", "밭에 심으면 배추가 자라요.", "Raw_Beet", "Raw_Herring", false),
            new IngDef(23117, "seed_rice",    "볍씨",      "밭에 심으면 벼가 자라 쌀을 거둘 수 있어요.", "Raw_Beet", "Raw_Herring", false),
        };

        // 석쇠 구이: 날 해산물 -> 구운 해산물 (원본 날생선의 구이 결과를 바탕으로)
        // 0.7.35: 석쇠에서 굽지 못하게 한 날 재료(참치: 큰 생선 구이 모양 품질 문제로 사용자 결정 12/05)
        public static readonly HashSet<string> NoGrill = new HashSet<string>(); // 0.7.35: 통 참치구이 새 모델로 참치 굽기 다시 허용
        // 0.7.35: 월드에서 걷어 내는 아이템(정의는 남겨 저장 파일은 그대로 열림). 월드를 열 때 내 가방과(방장이면) 상자에서 지움
        public static readonly HashSet<string> Retired = new HashSet<string>();
        public static readonly string[][] Grilled = new string[][]
        {
            new[] { "23113", "grilled_squid",   "squid",   "오징어구이", "석쇠에 노릇하게 구운 오징어." },
            new[] { "23114", "grilled_shrimp",  "shrimp",  "새우구이",   "석쇠에 구운 통새우." },
            new[] { "23115", "grilled_octopus", "octopus", "문어구이",   "석쇠에 구운 문어 다리." },
            new[] { "23116", "grilled_tuna",    "tuna",    "참치구이",   "참치를 통째로 구웠어요." },
        };

        public static readonly CropDef[] Crops = new CropDef[]
        {
            new CropDef("seed_garlic", "garlic", "Plant_Beet"),
            new CropDef("seed_onion", "onion", "Plant_Beet"),
            new CropDef("seed_cabbage", "cabbage", "Plant_Beet"),
            new CropDef("seed_rice", "rice", "Plant_Beet"),
        };

        // 0.8 농사: 섬 재료를 그대로 밭에 심음 (원래 아이템, 모양). 모양: plant_* GLB 또는 wild:<원래 야생 모델 이름 일부>
        public static readonly string[][] IslandCrops = new[]
        {
            new[] { "Chili", "plant_chili" },
            new[] { "Turmeric", "plant_turmeric" },
            new[] { "Juniper", "wild:Juniper" },
            new[] { "CaveMushroom", "wild:Mushroom" },
            new[] { "Berries_Red", "wild:Berr" },
            new[] { "SilverAlgae", "wild:Algae" },
            new[] { "SeaVine", "wild:SeaVine" },
        };
        static string[] C(string items, int n) { return new[] { items, n.ToString() }; }

        // ---------------- 0.10 사탕수수·설탕 (개발 중: RMF_dev/feature_v010) ----------------
        public static readonly IngDef[] Ingredients010 = new IngDef[]
        {
            new IngDef(23118, "sugarcane", "사탕수수", "단물이 가득한 줄기. 밭에 줄기째 심으면 다시 자라고, 두 개로 설탕을 만들어요.", "Raw_Beet", "Raw_Beet", false),
            new IngDef(23119, "sugar",     "설탕",     "사탕수수를 졸여 만든 설탕. 달콤한 요리에 넣어요.", "Raw_Potato", "Raw_Potato", false),
        };
        public const float SugarcaneFromBarrel = 0.05f;
        // 꿀 대신 설탕도 되는 요리
        public static readonly string[] HoneyOrSugar = { "honeychicken", "jangjorim", "compote", "goldenmilk" };

        // ---------------- 0.11 요리 17종 (개발 중: RMF_dev/feature_v011, 번호 23160~23176 확정) ----------------
        // 냄비 칸은 4개라 재료 합이 4를 넘지 않게 함 (딸기 케이크: 설계안 5개 -> 우유 뺌)
        public static readonly DishDef[] Dishes011 = new DishDef[]
        {
            new DishDef(23160, "bibimbap", "비빔밥", "Bibimbap", "pot", "bowl", 55, 10, 65, null, C("KK:rice",1), C("Egg",1), C("KK:cabbage",1), C("Chili",1)),
            new DishDef(23161, "kimchifriedrice", "김치볶음밥", "Kimchi Fried Rice", "pot", "plate", 55, 0, 60, null, C("KK:rice",1), C("KK:cabbage",1), C("Chili",1), C("Egg",1)),
            new DishDef(23162, "bulgogi", "불고기", "Bulgogi", "pot", "plate", 55, 0, 65, null, C("Raw_GenericMeat",1), C("KK:onion",1), C("KK:garlic",1), C("KK:sugar",1)),
            new DishDef(23163, "jeyuk", "제육볶음", "Spicy Pork", "pot", "plate", 55, 0, 60, null, C("Raw_GenericMeat",1), C("Chili",1), C("KK:onion",1), C("KK:sugar",1)),
            new DishDef(23164, "mandu", "만두", "Dumplings", "pot", "plate", 50, 0, 55, null, C("KK:flour",1), C("Raw_GenericMeat",1), C("KK:cabbage",1), C("KK:onion",1)),
            new DishDef(23165, "kalguksu", "해물칼국수", "Seafood Kalguksu", "pot", "bowl", 50, 20, 55, null, C("KK:flour",1), C("KK:shrimp",1), C("KK:squid",1), C("KK:garlic",1)),
            new DishDef(23166, "yeonpotang", "연포탕", "Octopus Soup", "pot", "bowl", 45, 25, 55, null, C("KK:octopus",1), C("KK:garlic",1), C("KK:onion",1), C("KK:cabbage",1)),
            new DishDef(23167, "shrimptempura", "새우튀김", "Shrimp Tempura", "pot", "plate", 50, 0, 55, null, C("KK:shrimp",2), C("KK:flour",1), C("Egg",1)),
            new DishDef(23168, "paella", "해물 파에야", "Seafood Paella", "pot", "plate", 60, 0, 70, null, C("KK:rice",1), C("KK:shrimp",1), C("KK:squid",1), C("Turmeric",1)),
            new DishDef(23169, "borscht", "보르시", "Borscht", "pot", "bowl", 40, 25, 45, null, C("Raw_Beet",2), C("KK:cabbage",1), C("KK:onion",1)),
            new DishDef(23170, "fishandchips", "피시 앤 칩스", "Fish and Chips", "pot", "plate", 50, 0, 55, null, C("Raw_Herring|Raw_Pomfret|Raw_Mackerel|Raw_Tilapia",1), C("Raw_Potato",1), C("KK:flour",1)),
            new DishDef(23171, "creampasta", "크림 파스타", "Cream Pasta", "pot", "plate", 55, 0, 60, null, C("KK:flour",1), C("Egg",1), C("Bucket_Milk",1), C("Raw_GenericMeat",1)),
            new DishDef(23172, "porkribs", "바비큐 폭립", "BBQ Pork Ribs", "pot", "plate", 60, 0, 65, null, C("Raw_GenericMeat",1), C("Chili",1), C("KK:sugar",1)),
            new DishDef(23173, "tangsuyuk", "탕수육", "Tangsuyuk", "pot", "plate", 55, 5, 60, null, C("Raw_GenericMeat",1), C("KK:flour",1), C("Pineapple",1), C("KK:sugar",1)),
            new DishDef(23174, "tteokbokki", "떡볶이", "Tteokbokki", "pot", "bowl", 50, 10, 55, null, C("KK:rice",1), C("Chili",1), C("KK:cabbage",1), C("KK:sugar",1)),
            new DishDef(23175, "pudding", "푸딩", "Custard Pudding", "pot", "plate", 35, 10, 45, null, C("Egg",1), C("Bucket_Milk",1), C("KK:sugar",1)),
            new DishDef(23176, "strawberrycake", "딸기 케이크", "Strawberry Cake", "pot", "plate", 40, 5, 50, null, C("KK:flour",1), C("Egg",1), C("Strawberry",1), C("KK:sugar",1)),
        };

        // 개발 중 기능을 켜면 정의 목록에 더함 (Start 첫 단계에서 한 번)
        public static void ApplyFeatures()
        {
            bool v011 = Main.Feature("v011"), v010 = v011 || Main.Feature("v010");
            if (v010 && !Ingredients.Any(x => x.id == "sugar"))
            {
                Ingredients = Ingredients.Concat(Ingredients010).ToArray();
                EnNames["sugarcane"] = "Sugarcane"; EnNames["sugar"] = "Sugar";
                foreach (var d in Dishes) if (HoneyOrSugar.Contains(d.id)) foreach (var c in d.cost) if (c[0] == "Jar_Honey") c[0] = "Jar_Honey|KK:sugar";
            }
            if (v011 && !Dishes.Any(x => x.id == "bibimbap")) Dishes = Dishes.Concat(Dishes011).ToArray();
        }

        public static DishDef[] Dishes = new DishDef[]
        {
            new DishDef(23120, "maeuntang", "매운탕", "Spicy Fish Stew", "pot", "bowl", 40, 5, 45, "run", C("Raw_Mackerel|Raw_Tilapia",2), C("Chili",1), C("Raw_Potato|Raw_Beet",1)),
            new DishDef(23121, "curry", "카레라이스", "Curry Rice", "pot", "bowl", 55, 0, 65, null, C("Raw_GenericMeat|Raw_Drumstick",1), C("Turmeric",1), C("Raw_Potato",1), C("KK:rice",1)),
            new DishDef(23122, "fishcurry", "코코넛 생선 카레", "Coconut Curry", "pot", "bowl", 40, 10, 50, null, C("Raw_Herring|Raw_Pomfret",2), C("Coconut",1), C("Turmeric",1)),
            new DishDef(23123, "miyeokguk", "미역국", "Seaweed Soup", "pot", "bowl", 25, 10, 30, "heart", C("SilverAlgae",1), C("Raw_GenericMeat",1), C("Raw_Potato",1)),
            new DishDef(23124, "baeksuk", "닭백숙", "Chicken Herb Soup", "pot", "bowl", 45, 15, 60, null, C("Raw_Drumstick",2), C("Juniper",1), C("Raw_Potato",1)),
            new DishDef(23125, "dakbokkeum", "닭볶음탕", "Spicy Chicken", "pot", "bowl", 55, 0, 60, null, C("Raw_Drumstick",2), C("Chili",1), C("Raw_Potato",1)),
            new DishDef(23126, "honeychicken", "허니 치킨", "Honey Chicken", "pot", "plate", 55, 0, 60, null, C("Raw_Drumstick",2), C("Jar_Honey",1), C("Chili",1)),
            new DishDef(23127, "salmonsteak", "연어 스테이크", "Salmon Steak", "pot", "plate", 45, 5, 55, "lung", C("Raw_Salmon",1), C("Turmeric",1), C("Raw_Potato",1), C("Berries_Red",1)),
            new DishDef(23128, "salmonbutter", "연어 버터구이", "Butter Salmon", "pot", "plate", 40, 5, 45, "lung", C("Raw_Salmon",1), C("Bucket_Milk",1), C("Raw_Potato",1)),
            new DishDef(23129, "catfishjorim", "메기 조림", "Braised Catfish", "pot", "plate", 50, 0, 55, null, C("Raw_Catfish",1), C("Chili",1), C("Raw_Beet",1)),
            new DishDef(23130, "mackerelset", "고등어 구이 정식", "Grilled Mackerel", "pot", "plate", 50, 5, 55, null, C("Raw_Mackerel",2), C("Raw_Potato",1), C("SilverAlgae",1)),
            new DishDef(23131, "tilapiajjim", "틸라피아 버섯찜", "Steamed Tilapia", "pot", "bowl", 45, 10, 50, null, C("Raw_Tilapia",2), C("CaveMushroom",1), C("Juniper",1)),
            new DishDef(23132, "sharkjeongol", "상어 전골", "Shark Hot Pot", "pot", "bowl", 50, 10, 60, null, C("Raw_Shark",1), C("CaveMushroom",1), C("Bucket_Milk",1), C("Raw_Potato",1)),
            new DishDef(23133, "sharkfin", "상어 지느러미 수프", "Shark Fin Soup", "pot", "bowl", 35, 10, 50, "heart", C("Raw_Shark",1), C("SilverAlgae",1), C("CaveMushroom",1), C("Egg",1)),
            new DishDef(23134, "bokjiri", "복어 지리", "Pufferfish Soup", "pot", "bowl", 35, 30, 60, null, C("Head_PoisonPuffer",1), C("SilverAlgae",1), C("Juniper",1), C("Raw_Potato",1)),
            new DishDef(23135, "jangjorim", "장조림", "Soy Braised Meat", "pot", "bowl", 45, 0, 70, null, C("Raw_GenericMeat",1), C("Raw_Beet",2), C("Jar_Honey",1)),
            new DishDef(23136, "skewer", "파인애플 고기꼬치", "Pineapple Skewer", "pot", "plate", 40, 15, 45, null, C("Raw_GenericMeat",1), C("Pineapple",1), C("Chili",1)),
            new DishDef(23137, "mushroomsoup", "버섯 크림수프", "Mushroom Soup", "pot", "bowl", 40, 15, 45, null, C("CaveMushroom",2), C("Bucket_Milk",1), C("Raw_Potato",1)),
            new DishDef(23138, "gratin", "감자 그라탕", "Potato Gratin", "pot", "plate", 40, 5, 45, null, C("Raw_Potato",2), C("Bucket_Milk",1), C("Egg",1)),
            new DishDef(23139, "gyeranjjim", "계란찜", "Steamed Eggs", "pot", "bowl", 35, 10, 40, null, C("Egg",2), C("Bucket_Milk",1)),
            new DishDef(23140, "fishomelette", "생선 오믈렛", "Fish Omelette", "pot", "plate", 40, 0, 55, null, C("Raw_Herring|Raw_Pomfret",1), C("Egg",2), C("Chili",1)),
            new DishDef(23141, "pancake", "바나나 팬케이크", "Banana Pancakes", "pot", "plate", 45, 0, 55, null, C("Banana",1), C("Egg",2), C("Bucket_Milk",1)),
            new DishDef(23142, "compote", "꿀 과일 조림", "Fruit Compote", "pot", "bowl", 35, 20, 55, null, C("Strawberry",2), C("Mango",1), C("Jar_Honey",1)),
            new DishDef(23143, "bananamilk", "바나나 우유", "Banana Milk", "juicer", "glass", 10, 45, 50, null, C("Banana",2), C("Bucket_Milk",1)),
            new DishDef(23144, "strawmilk", "딸기 우유", "Strawberry Milk", "juicer", "glass", 10, 45, 50, null, C("Strawberry",2), C("Bucket_Milk",1)),
            new DishDef(23145, "hwachae", "수박 화채", "Watermelon Punch", "juicer", "glass", 10, 70, 50, null, C("Watermelon",1), C("Strawberry",1), C("Berries_Red",1), C("Bucket_Milk",1)),
            new DishDef(23146, "lassi", "망고 라씨", "Mango Lassi", "juicer", "glass", 10, 45, 55, null, C("Mango",2), C("Bucket_Milk",1)),
            new DishDef(23147, "punch", "파인애플 펀치", "Pineapple Punch", "juicer", "glass", 5, 30, 35, "swim", C("Pineapple",1), C("Coconut",1), C("Berries_Red",2)),
            new DishDef(23148, "goldenmilk", "골든 밀크", "Golden Milk", "juicer", "glass", 5, 25, 35, "heart", C("Turmeric",1), C("Jar_Honey",1), C("Bucket_Milk",1)),
            new DishDef(23149, "berryade", "베리 에이드", "Berry Ade", "juicer", "glass", 5, 55, 45, null, C("Berries_Red",2), C("Strawberry",1), C("Coconut",1)),
            new DishDef(23150, "ojingeobokkeum", "오징어볶음", "Spicy Squid", "pot", "plate", 45, 0, 55, null, C("KK:squid",1), C("Chili",1), C("KK:onion",1)),
            new DishDef(23151, "pajeon", "해물파전", "Seafood Pancake", "pot", "plate", 55, 0, 65, null, C("KK:flour",1), C("KK:squid",1), C("KK:shrimp",1), C("Egg",1)),
            new DishDef(23152, "sukhoe", "문어숙회", "Boiled Octopus", "pot", "plate", 40, 5, 50, "swim", C("KK:octopus",1), C("Chili",1)),
            new DishDef(23153, "kimbap", "참치김밥", "Tuna Gimbap", "pot", "plate", 60, 0, 75, null, C("KK:rice",1), C("KK:laver",1), C("KK:tuna",1), C("Egg",1)),
            new DishDef(23154, "jumeokbap", "주먹밥", "Rice Ball", "pot", "plate", 40, 0, 50, null, C("KK:rice",1), C("KK:laver",1), C("Raw_Salmon|Raw_Mackerel",1)),
            new DishDef(23155, "kimchijjigae", "김치찌개", "Kimchi Stew", "pot", "bowl", 45, 5, 50, "run", C("KK:cabbage",1), C("Chili",1), C("Raw_GenericMeat",1), C("KK:garlic",1)),
            new DishDef(23156, "sujebi", "수제비", "Sujebi Soup", "pot", "bowl", 40, 15, 45, null, C("KK:flour",1), C("Raw_Potato",1), C("KK:garlic",1)),
            new DishDef(23157, "friedrice", "새우 볶음밥", "Shrimp Fried Rice", "pot", "plate", 55, 0, 60, null, C("KK:rice",1), C("KK:shrimp",1), C("Egg",1), C("KK:onion",1)),
            new DishDef(23158, "garlicshrimp", "마늘 버터 새우구이", "Garlic Shrimp", "pot", "plate", 45, 5, 55, null, C("KK:shrimp",2), C("KK:garlic",1), C("Bucket_Milk",1)),
            new DishDef(23159, "tunasteak", "참치 스테이크", "Tuna Steak", "pot", "plate", 50, 5, 55, "lung", C("KK:tuna",1), C("KK:garlic",1), C("Raw_Potato",1)),
        };

        // 음료 손 모양: 원래 게임의 비슷한 음료 잔(장식 포함)을 빌리고, 음료 색만 바꿈
        public static readonly Dictionary<string, string[]> DrinkLooks = new Dictionary<string, string[]>()
        {
            { "bananamilk", new[] { "PlasticBottle_Water|DrinkingGlass_Mangonana", "F2E3B0" } },
            { "strawmilk",  new[] { "PlasticBottle_Water|DrinkingGlass_StrawberryColada", "F3B8C8" } },
            { "lassi",      new[] { "PlasticBottle_Water|DrinkingGlass_Mangonana", "F2B040" } },
            { "punch",      new[] { "PlasticBottle_Water|DrinkingGlass_SimpleSmoothie", "F5D35A" } },
            { "goldenmilk", new[] { "DrinkingGlass_Mangonana|DrinkingGlass_SimpleSmoothie", "E0A22C" } },
            { "berryade",   new[] { "PlasticBottle_Water|DrinkingGlass_RedbeetShot", "C8304E" } },
        };

        // 그릇 종류별 원본 요리 (아이템 설정과 손에 든 모습을 빌려 옴)
        public static string ContainerTemplate(string container)
        {
            if (container == "plate") return "ClayPlate_SteakWithJam";
            if (container == "glass") return "DrinkingGlass_SimpleSmoothie";
            return "Claybowl_RootVegetableSoup|Claybowl_VegetableSoup|Claybowl_SimpleFishStew|Claybowl_HeadBroth|Claybowl_CoconutChicken";
        }

        // 국물 요리 손 모양: fish=생선 스튜 그릇 바탕(생선 조각 유지), broth=국물 색(16진수), pieces=띄울 원본 재료 3D 모델
        public class BowlLook
        {
            public bool fish; public string broth; public string[] pieces;
            public BowlLook(bool fish, string broth, params string[] pieces) { this.fish = fish; this.broth = broth; this.pieces = pieces; }
        }
        public static readonly Dictionary<string, BowlLook> BowlLooks = new Dictionary<string, BowlLook>()
        {
            { "maeuntang",    new BowlLook(true,  "D9472B", "Chili", "Cooked_Potato") },
            { "fishcurry",    new BowlLook(true,  "E3A12A", "Turmeric", "Chili") },
            { "tilapiajjim",  new BowlLook(true,  "C9A97A", "CaveMushroom", "CaveMushroom") },
            { "bokjiri",      new BowlLook(true,  "E8E2C8", "Juniper", "Cooked_Potato") },
            { "curry",        new BowlLook(false, "D9961E", "Cooked_Potato", "Cooked_GenericMeat", "Cooked_Potato") },
            { "miyeokguk",    new BowlLook(false, "7A6A3A", "SilverAlgae", "Cooked_GenericMeat", "SilverAlgae") },
            { "baeksuk",      new BowlLook(false, "EADFC4", "Cooked_Drumstick", "Juniper", "Cooked_Potato") },
            { "dakbokkeum",   new BowlLook(false, "C8401E", "Cooked_Drumstick", "Chili", "Cooked_Potato") },
            { "sharkjeongol", new BowlLook(false, "DCCBA8", "Cooked_Shark", "CaveMushroom", "Cooked_Potato") },
            { "sharkfin",     new BowlLook(false, "D4A040", "Cooked_Shark", "CaveMushroom", "CaveMushroom") },
            { "jangjorim",    new BowlLook(false, "5E3018", "Cooked_GenericMeat", "Cooked_Beet", "Cooked_GenericMeat") },
            { "mushroomsoup", new BowlLook(false, "DCC6A0", "CaveMushroom", "CaveMushroom", "CaveMushroom") },
            { "gyeranjjim",   new BowlLook(false, "F0CF5E", "Juniper") },
            { "compote",      new BowlLook(false, "C84A36", "Strawberry", "Mango", "Strawberry") },
            { "kimchijjigae", new BowlLook(false, "C8381E", "Cooked_GenericMeat", "Chili", "Cooked_Beet") },
            { "sujebi",       new BowlLook(false, "D8CCA8", "Cooked_Potato", "Cooked_Potato") },
        };

        // 버프 종류별 원본 요리 (버프 설정을 복사)
        public static string BuffSource(string buff)
        {
            switch (buff)
            {
                case "run": return "ClayPlate_CatfishDeluxe";
                case "lung": return "ClayPlate_SalmonSalad";
                case "heart": return "DrinkingGlass_RedbeetShot";
                case "swim": return "DrinkingGlass_SpicyPineberry";
            }
            return null;
        }

        // 0.7.33: 재료·씨앗·구이 영어 이름 (요리는 DishDef.en)
        public static readonly Dictionary<string, string> EnNames = new Dictionary<string, string>
        {
            { "squid", "Squid" }, { "shrimp", "Shrimp" }, { "octopus", "Octopus" }, { "tuna", "Tuna" },
            { "rice", "Rice" }, { "flour", "Flour" }, { "laver", "Dried Seaweed" },
            { "garlic", "Garlic" }, { "onion", "Onion" }, { "cabbage", "Napa Cabbage" },
            { "seed_garlic", "Garlic Seeds" }, { "seed_onion", "Onion Seeds" }, { "seed_cabbage", "Napa Cabbage Seeds" }, { "seed_rice", "Rice Seeds" },
            { "grilled_squid", "Grilled Squid" }, { "grilled_shrimp", "Grilled Shrimp" }, { "grilled_octopus", "Grilled Octopus" }, { "grilled_tuna", "Grilled Tuna" },
        };
        public static string En(string id) { string s; return EnNames.TryGetValue(id, out s) ? s : null; }

        // 요리 설명: 맛 설명(desc.txt / desc.en.txt) + 실제 수치와 효과를 코드에서 붙임 (수치를 바꾸면 설명도 같이 바뀜)
        static string Fm(float x) { return x.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture); }
        public static string DishDesc(DishDef d, string flavor, bool ko) { return DishDesc(d, flavor, ko, 1f); }
        // 0.9: mul = 명인 배율(1.5). 배고픔·목마름·추가 회복·효과 시간·하트 양을 함께 늘려 적음
        public static string DishDesc(DishDef d, string flavor, bool ko, float mul)
        {
            bool juice = d.station == "juicer";
            var sb = new System.Text.StringBuilder();
            sb.Append(ko ? (juice ? "주서기 음료." : "냄비 요리.") : (juice ? "Juicer drink." : "Cooking pot dish."));
            if (mul > 1.01f) sb.Append(ko ? " 명인이 만들어 효과가 " + Mathf.RoundToInt((mul - 1f) * 100f) + "% 더 커요." : " Made by a master: " + Mathf.RoundToInt((mul - 1f) * 100f) + "% stronger.");
            if (!string.IsNullOrEmpty(flavor)) sb.Append(" ").Append(flavor);
            var parts = new List<string>();
            if (ko)
            {
                if (d.hunger > 0) parts.Add("배고픔 +" + Fm(d.hunger * mul) + (!juice && d.bonus > 0 ? " (추가 배고픔 +" + Fm(d.bonus * mul) + ")" : ""));
                if (d.thirst > 0) parts.Add("목마름 +" + Fm(d.thirst * mul) + (juice && d.bonus > 0 ? " (추가 목마름 +" + Fm(d.bonus * mul) + ")" : ""));
                sb.Append(" 먹으면 ").Append(string.Join(", ", parts.ToArray())).Append(".");
            }
            else
            {
                if (d.hunger > 0) parts.Add("Hunger +" + Fm(d.hunger * mul) + (!juice && d.bonus > 0 ? " (bonus +" + Fm(d.bonus * mul) + ")" : ""));
                if (d.thirst > 0) parts.Add("Thirst +" + Fm(d.thirst * mul) + (juice && d.bonus > 0 ? " (bonus +" + Fm(d.bonus * mul) + ")" : ""));
                sb.Append(" Restores ").Append(string.Join(", ", parts.ToArray())).Append(".");
            }
            var b = BuffText(d.buff, ko, mul);
            if (b.Length > 0) sb.Append(ko ? " 효과: " : " Effect: ").Append(b).Append(".");
            return sb.ToString();
        }

        public static string BuffText(string buff, bool ko) { return BuffText(buff, ko, 1f); }
        public static string BuffText(string buff, bool ko, float mul)
        {
            if (mul > 1.01f)
                switch (buff)
                {
                    case "run": return ko ? "달리기 속도 25% 증가 (" + Fm(10f * mul) + "분)" : "run 25% faster (" + Fm(10f * mul) + " min)";
                    case "lung": return ko ? "숨을 더 오래 참음 (" + Fm(10f * mul) + "분)" : "hold your breath longer (" + Fm(10f * mul) + " min)";
                    case "heart": return ko ? "하트 " + Fm(25f * mul) + " 추가 (다치면 먼저 줄어들고, 시간 제한 없음)" : "+" + Fm(25f * mul) + " extra health (lost first when hurt, no time limit)";
                    case "swim": return ko ? "헤엄 속도 25% 증가 (" + Fm(10f * mul) + "분)" : "swim 25% faster (" + Fm(10f * mul) + " min)";
                }
            switch (buff)
            {
                case "run": return ko ? "달리기 속도 25% 증가 (10분)" : "run 25% faster (10 min)";
                case "lung": return ko ? "숨을 더 오래 참음 (10분)" : "hold your breath longer (10 min)";
                case "heart": return ko ? "하트 25 추가 (다치면 먼저 줄어들고, 시간 제한 없음)" : "+25 extra health (lost first when hurt, no time limit)";
                case "swim": return ko ? "헤엄 속도 25% 증가 (10분)" : "swim 25% faster (10 min)";
            }
            return "";
        }

        // 드랍 확률
        public const float PaperFromMysteryPackage = 0.35f;
        public const float PaperFromBarrel = 0.08f;
        public const float PaperFromFishing = 0.03f;
        public const float RiceFromBarrel = 0.10f, FlourFromBarrel = 0.10f, SeedFromBarrel = 0.05f;
        public const float Squid = 0.08f, Shrimp = 0.08f, Octopus = 0.03f, TunaMetalRod = 0.03f;
    }

    // ------------------------------------------------------------------
    // 모드 본체
    // ------------------------------------------------------------------
    // 모드 로더는 자동 시작 모드들을 동시에 컴파일함. 다른 모드가 아직 컴파일 중일 때 게임 코드를 패치하면 로더(Mono)가 가끔 통째로 꺼짐
    // (2026-12-13 켜기 시험: 먼저 뜬 모드가 패치하는 동안 다른 모드 컴파일이 돌면 8번 중 3~4번 꺼짐).
    // 그래서 다른 자동 시작 모드가 다 뜰 때까지(최대 30초) 기다렸다가 원래 시작을 그대로 실행함. 기능·순서는 같고 시작 시점만 늦어짐
    static class RmfLoadWait
    {
        public static IEnumerator Wait(Mod self)
        {
            float until = Time.realtimeSinceStartup + 30f, calm = 0f, t0 = Time.realtimeSinceStartup; bool waited = false;
            while (Time.realtimeSinceStartup < until)
            {
                if (OthersLoading(self)) { calm = 0f; waited = true; }
                else { calm += Time.unscaledDeltaTime; if (calm >= 0.5f) break; }
                yield return null;
            }
            if (waited) Debug.Log("[RaftMoreFoods] 다른 모드가 다 뜰 때까지 기다림: " + (Time.realtimeSinceStartup - t0).ToString("0.0") + "초");
        }
        static bool OthersLoading(Mod self)
        {
            try
            {
                var start = ModManagerPage.OnStartUserPermanentMods != null ? ModManagerPage.OnStartUserPermanentMods.list : null;
                foreach (var md in ModManagerPage.modList)
                {
                    if (md == null || md.modinfo == null || (self != null && md.modinfo.mainClass == self)) continue;
                    var st = md.modinfo.modState;
                    if (st == ModInfo.ModStateEnum.compiling) return true;
                    if (st == ModInfo.ModStateEnum.idle && md.modinfo.modFile != null
                        && ((start != null && start.Contains(md.modinfo.modFile.Name.ToLower())) || (md.jsonmodinfo != null && md.jsonmodinfo.isModPermanent))) return true;
                }
            }
            catch { }
            return false;
        }
    }
    public class Main : Mod
    {
        public static Main instance;
        Harmony harmony;
        public static List<Object> created = new List<Object>();
        public static Transform prefabHolder;
        public static LanguageSourceData language;

        public static Dictionary<string, Item_Base> newItems = new Dictionary<string, Item_Base>();   // id -> 아이템
        public static List<SO_CookingTable_Recipe> newRecipes = new List<SO_CookingTable_Recipe>();
        public static List<Item_Base> recipePapers = new List<Item_Base>();
        public static List<HeldSpec> heldSpecs = new List<HeldSpec>();
        public static Dictionary<CookingRecipeType, List<Item_Base>> neededIngredients = new Dictionary<CookingRecipeType, List<Item_Base>>();
        public static List<CustomCrop> crops = new List<CustomCrop>();
        public static List<CustomCrop> islandCrops = new List<CustomCrop>();
        static readonly Dictionary<string, bool> featureCache = new Dictionary<string, bool>();
        // 배포된 기능(0.8 농사, 0.9 도감, 0.10 통발·설탕, 0.11 요리 17종)은 기본으로 켜짐. 점검용으로 끄려면 RMF_dev/feature_<이름>_off 파일.
        // 그 밖의 이름(mastery_off, farm08_force 등)은 RMF_dev/feature_<이름> 파일이 있을 때만 켜짐. 시작 때 한 번 확인(reload 명령으로 다시 확인)
        public static readonly string[] Released = { "v09", "v010", "v011", "v012", "farm08" };
        public static bool Feature(string name)
        {
            bool b; if (featureCache.TryGetValue(name, out b)) return b;
            if (Array.IndexOf(Released, name) >= 0) { try { b = !System.IO.File.Exists(System.IO.Path.Combine(DevDir, "feature_" + name + "_off")); } catch { b = true; } }
            else { try { b = System.IO.File.Exists(System.IO.Path.Combine(DevDir, "feature_" + name)); } catch { b = false; } }
            featureCache[name] = b; return b;
        }
        public static void ResetFeatures() { featureCache.Clear(); }
        public static bool Farm08 { get { return Feature("farm08"); } }
        static readonly Dictionary<int, bool> otherCropCache = new Dictionary<int, bool>();
        // 다른 모드(Cultivation 등)가 같은 재료를 이미 심을 수 있게 했으면 이 모드는 그 작물을 등록하지 않음(같은 재료가 두 번 심기는 문제 방지)
        public static bool IslandActive(CustomCrop c)
        {
            try { if (System.IO.File.Exists(System.IO.Path.Combine(DevDir, "feature_farm08_force"))) return true; } catch { }
            bool other;
            if (!otherCropCache.TryGetValue(c.seed.UniqueIndex, out other))
            {
                other = Resources.FindObjectsOfTypeAll<Plant>().Any(p => p != null && p.item != null && p.item.UniqueIndex == c.seed.UniqueIndex && !p.name.StartsWith("RMF_"));
                otherCropCache[c.seed.UniqueIndex] = other;
                if (other) { Debug.Log("[RaftMoreFoods] " + c.seed.UniqueName + " 은 다른 모드 작물이 있어 등록하지 않음"); skippedCrops.Add(c.seed.settings_Inventory.DisplayName); }
            }
            return !other;
        }
        public static IEnumerable<CustomCrop> ActiveCrops() { return crops.Concat(islandCrops.Where(IslandActive)); }
        public static readonly List<string> skippedCrops = new List<string>(); static bool skippedNotified;
        public static void NotifySkipped()
        {
            if (skippedNotified || skippedCrops.Count == 0) return; skippedNotified = true;
            RmfSafe.Notify(Lang("Raft More Foods: 다른 모드가 이미 심게 해 주는 작물은 겹치지 않게 건너뛰었어요 (" + string.Join(", ", skippedCrops.Distinct().ToArray()) + ").", "Raft More Foods: crops another mod already lets you plant were skipped to avoid duplicates (" + string.Join(", ", skippedCrops.Distinct().ToArray()) + ")."), 12);
        }
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        public class HeldSpec
        {
            public Item_Base item;
            public Item_Base template;
            public Item_Base buffSource;
            public CustomCrop crop; // 씨앗이면 심을 작물
            public string soupId;   // 국물 요리면 국물 면 그림 id
            public bool isDish;
            public bool master; // 0.9 명인 요리: 버프 시간·하트 양 x Mastery.EffectMul
        }

        public override bool CanUnload()
        {
            if (RAPI.IsCurrentSceneMainMenu())
                return base.CanUnload();
            return false;
        }

        public Main()
        {
            if (!RAPI.IsCurrentSceneMainMenu())
                throw new ModLoadException("메인 메뉴에서만 불러올 수 있어요 (Mod must be loaded on the main menu)");
        }

        // 0.11.2: 다른 자동 시작 모드가 다 뜬 뒤에 시작 (RmfLoadWait 설명 참고)
        public IEnumerator Start()
        {
            yield return StartCoroutine(RmfLoadWait.Wait(this));
            StartNow();
        }

        void StartNow()
        {
            instance = this;
            try { StartCoroutine(AutoUpdate.Run(version)); } catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 업데이트 확인 시작 실패: " + e.Message); }
            prefabHolder = new GameObject("RaftMoreFoods_Prefabs").transform;
            prefabHolder.gameObject.SetActive(false);
            DontDestroyOnLoad(prefabHolder.gameObject);
            created.Add(prefabHolder.gameObject);

            // 0.7.33: 단계마다 따로 보호. 한 단계가 실패해도 나머지는 계속 불러오고, 실패는 알림으로 알려 줌
            Step("language", SetupLanguage);
            Step("features", Data.ApplyFeatures);
            Step("ingredients", CreateIngredients);
            Step("dishes", CreateDishes);
            Step("recipe papers", CreateRecipePapers);
            Step("trap", CreateTrap);
            Step("gulltrap", CreateGullTrap);
            Step("epot", CreateElectricPot);
            Step("trophies", CreateTrophies);
            Step("descriptions", ApplyDescriptions);
            Step("crops", CreateCrops);
            Step("defaults", PlateRelief.LoadDefaults);
            Step("cooking slots", CollectNeededIngredients);
            Step("patches", PatchEach);
            // 개발용 감시(설정 바로 반영·명령 파일·손 자세 조절)는 개발 폴더(RMF_dev)가 있는 PC에서만 켬. 일반 사용자에게는 돌지 않음
            if (DevMode)
                Step("dev tools", () =>
                {
                    var watcher = new GameObject("RMF_DevWatcher");
                    DontDestroyOnLoad(watcher);
                    watcher.AddComponent<RmfDevWatcher>();
                    watcher.AddComponent<RmfDevCmd>();
                    watcher.AddComponent<RmfTuner>();
                    created.Add(watcher);
                    DevReload();
                });
            Step("cookbook", () => { if (Dex.On) { var dg = new GameObject("RMF_Dex"); DontDestroyOnLoad(dg); dg.AddComponent<RmfDexUI>(); created.Add(dg); } });
            Step("recipes", Patch_CookingRecipes.Inject);
            Step("recipe loot", RecipeLoot.InjectAllLoaded);
            Step("localize", () =>
            {
                var ev = Traverse.Create(typeof(LocalizationManager)).Field("OnLocalizeEvent").GetValue<LocalizationManager.OnLocalizeCallback>();
                if (ev != null) ev.Invoke();
            });
            var msg = "[RaftMoreFoods] 불러오기 완료: 아이템 " + newItems.Count + "개, 조리 레시피 " + newRecipes.Count + "개, 레시피 종이 " + recipePapers.Count + "장, 작물 " + crops.Count + "종";
            Debug.Log(msg); Log(msg);
            RmfSafe.ReportMissing();
        }

        static void Step(string name, Action a)
        {
            try { a(); } catch (Exception e) { RmfSafe.Report("start: " + name, e); }
        }

        // 패치를 클래스마다 따로 적용: 하나가 실패해도(게임 업데이트로 함수 이름이 바뀌는 등) 나머지 패치는 적용됨
        void PatchEach()
        {
            harmony = new Harmony("com.geonu.raftmorefoods");
            // 0.11.2: 다른 모드가 이미 고친 함수를 다시 패치할 때 하모니가 불러온 어셈블리를 모두 훑는데, 그때 게임이 가끔 꺼짐(12/01·12/03·12/04·12/13 기록).
            // 어느 곳이었는지 알 수 있게 그런 곳만 패치 직전에 기록함
            var already = new HashSet<System.Reflection.MethodBase>();
            try { foreach (var m in Harmony.GetAllPatchedMethods()) already.Add(m); } catch { }
            foreach (var t in typeof(Main).Assembly.GetTypes())
            {
                var attrs = t.GetCustomAttributes(typeof(HarmonyPatch), true);
                if (attrs.Length == 0) continue;
                try
                {
                    Type dt = null; string mn = null; Type[] at = null;
                    foreach (HarmonyPatch a in attrs) { if (a.info.declaringType != null) dt = a.info.declaringType; if (a.info.methodName != null) mn = a.info.methodName; if (a.info.argumentTypes != null) at = a.info.argumentTypes; }
                    var target = dt != null && mn != null ? AccessTools.Method(dt, mn, at) : null;
                    if (target != null && already.Contains(target))
                    {
                        var pi = Harmony.GetPatchInfo(target);
                        Debug.Log("[RaftMoreFoods] 다른 모드도 고친 곳 패치: " + dt.Name + "." + mn + " (" + (pi != null ? string.Join(", ", pi.Owners.ToArray()) : "?") + ")");
                    }
                }
                catch { }
                try { harmony.CreateClassProcessor(t).Patch(); }
                catch (Exception e) { RmfSafe.Report("patch " + t.Name, e); }
            }
        }

        public void OnModUnload()
        {
            AutoUpdate.CloseBusy();
            harmony?.UnpatchAll(harmony.Id);
            Patch_CookingRecipes.Remove();
            RecipeLoot.Restore();
            Grill.Pairs.Clear();
            if (language != null)
                LocalizationManager.Sources.Remove(language);
            var remove = new HashSet<int>(newItems.Values.Select(x => x.UniqueIndex).Concat(recipePapers.Select(x => x.UniqueIndex)).Concat(Mastery.MasterItems.Values.Where(x => x != null).Select(x => x.UniqueIndex)));
            foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockQuadType>())
                Traverse.Create(q).Field("acceptableBlockTypes").GetValue<List<Item_Base>>()?.RemoveAll(x => x != null && remove.Contains(x.UniqueIndex));
            foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockCollisionMask>())
                Traverse.Create(q).Field("blockTypesToIgnore").GetValue<List<Item_Base>>()?.RemoveAll(x => x != null && remove.Contains(x.UniqueIndex));
            ItemManager.GetAllItems().RemoveAll(x => remove.Contains(x.UniqueIndex));
            foreach (var o in created)
                if (o) Destroy(o);
            created.Clear();
            Mastery.Clear();
            newItems.Clear(); newRecipes.Clear(); recipePapers.Clear(); heldSpecs.Clear(); crops.Clear(); neededIngredients.Clear(); sprites.Clear();
            Log("Raft More Foods 내려놓기 완료");
        }

        // ---------------- 공통 도구 ----------------
        public static Item_Base V(string uniqueName)
        {
            var i = ItemManager.GetItemByName(uniqueName);
            if (i == null)
                i = ItemManager.GetAllItems().FirstOrDefault(x => x != null &&
                    (string.Equals(x.UniqueName, uniqueName, StringComparison.OrdinalIgnoreCase) || string.Equals(x.name, uniqueName, StringComparison.OrdinalIgnoreCase)));
            if (i == null)
                i = ItemManager.GetAllItems().FirstOrDefault(x => x != null && x.UniqueName != null &&
                    x.UniqueName.Replace("_", "").Equals(uniqueName.Replace("_", ""), StringComparison.OrdinalIgnoreCase));
            if (i == null) Debug.LogWarning("[RaftMoreFoods] 원본 아이템을 못 찾음: " + uniqueName);
            return i;
        }

        public static Item_Base Resolve(string token)
        {
            if (token.StartsWith("KK:"))
            {
                Item_Base it;
                return newItems.TryGetValue(token.Substring(3), out it) ? it : null;
            }
            return V(token);
        }

        public Sprite Icon(string file)
        {
            Sprite s;
            if (sprites.TryGetValue(file, out s)) return s;
            var bytes = Embedded(file + ".png");
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (bytes == null || !tex.LoadImage(bytes))
            {
                Debug.LogWarning("[RaftMoreFoods] 아이콘을 못 읽음: " + file);
                return null;
            }
            tex.name = "RMF_" + file;
            tex.wrapMode = TextureWrapMode.Clamp;
            created.Add(tex);
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            s.name = tex.name;
            created.Add(s);
            sprites[file] = s;
            return s;
        }

        static bool clashWarned;
        static Item_Base CloneItem(Item_Base source, int uniqueIndex, string uniqueName)
        {
            // 0.7.33: 다른 모드가 같은 아이템 번호를 이미 쓰고 있으면 알림 (저장된 아이템이 섞일 수 있음)
            try
            {
                var clash = ItemManager.GetItemByIndex(uniqueIndex);
                if (clash != null && clash.UniqueName != uniqueName) { Debug.LogWarning("[RaftMoreFoods] item index clash #" + uniqueIndex + ": " + clash.UniqueName + " / " + uniqueName); if (!clashWarned) { clashWarned = true; RmfSafe.Notify(Main.Lang("RMF: 다른 모드와 아이템 번호 겹침\n아이템이 섞일 수 있어요", "RMF: item ID clash with another mod\nItems may get mixed up"), 20); } }
            }
            catch { }
            var item = ScriptableObject.CreateInstance<Item_Base>();
            item.Initialize(uniqueIndex, uniqueName, source.MaxUses);
            item.name = uniqueName;
            // 남은 사용 횟수 막대 색상: 복사하지 않으면 여러 번 먹는 아이템을 칸에 넣을 때 오류(NullReference)가 나서
            // 모드 로더의 "An error occurred!" 알림이 뜸
            var grad = source.BarGradient;
            if (grad == null)
            {
                grad = new Gradient();
                grad.SetKeys(new[] { new GradientColorKey(new Color(0.85f, 0.25f, 0.2f), 0f), new GradientColorKey(new Color(0.55f, 0.8f, 0.3f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            }
            Traverse.Create(item).Field("barGradient").SetValue(grad);
            item.settings_buildable = source.settings_buildable.Clone();
            item.settings_consumeable = source.settings_consumeable.Clone();
            item.settings_cookable = source.settings_cookable.Clone();
            item.settings_equipment = source.settings_equipment.Clone();
            item.settings_Inventory = source.settings_Inventory.Clone();
            item.settings_recipe = source.settings_recipe.Clone();
            item.settings_usable = source.settings_usable.Clone();
            created.Add(item);
            return item;
        }

        void SetupLanguage()
        {
            var langs = new List<LanguageData>();
            if (LocalizationManager.Sources.Count > 0 && LocalizationManager.Sources[0].mLanguages != null)
                foreach (var l in LocalizationManager.Sources[0].mLanguages)
                    langs.Add(new LanguageData() { Code = l.Code, Name = l.Name });
            if (langs.Count == 0)
                langs.Add(new LanguageData() { Code = "en", Name = "English" });
            language = new LanguageSourceData()
            {
                mDictionary = new Dictionary<string, TermData>(),
                mLanguages = langs
            };
            LocalizationManager.Sources.Add(language);
        }

        // 아이템 설명 파일(desc.txt: 아이디=설명). 게임 시작과 '바로 반영' 때 다시 적용
        public static void ApplyDescriptions()
        {
            try
            {
                if (instance == null) return;
                var ko = ReadKv(DevFile("desc.txt") ?? Embedded("desc.txt"));
                var en = ReadKv(DevFile("desc.en.txt") ?? Embedded("desc.en.txt"));
                foreach (var kv in newItems)
                {
                    if (kv.Value == null) continue;
                    string k, e; ko.TryGetValue(kv.Key, out k); en.TryGetValue(kv.Key, out e);
                    var d = Data.Dishes.FirstOrDefault(x => x.id == kv.Key);
                    if (d != null) instance.SetDesc(kv.Value, Data.DishDesc(d, k, true), Data.DishDesc(d, e, false));
                    else if (k != null || e != null) instance.SetDesc(kv.Value, k, e);
                    Item_Base mi; if (d != null && Mastery.MasterItems.TryGetValue(d.id, out mi) && mi != null) instance.SetDesc(mi, Data.DishDesc(d, k, true, Mastery.EffectMul), Data.DishDesc(d, e, false, Mastery.EffectMul));
                }
                foreach (var p in recipePapers)
                {
                    if (p == null) continue;
                    var id = p.UniqueName.Substring("RMF_Recipe_".Length);
                    string k, e; ko.TryGetValue("recipe_" + id, out k); en.TryGetValue("recipe_" + id, out e);
                    if (k != null || e != null) instance.SetDesc(p, k, e);
                }
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] desc.txt 적용 실패: " + e.Message); }
        }

        static Dictionary<string, string> ReadKv(byte[] b)
        {
            var d = new Dictionary<string, string>();
            if (b == null) return d;
            foreach (var raw in System.Text.Encoding.UTF8.GetString(b).Split('\n'))
            {
                var line = raw.Trim(); if (line.Length == 0 || line.StartsWith("#") || !line.Contains("=")) continue;
                d[line.Substring(0, line.IndexOf('=')).Trim()] = line.Substring(line.IndexOf('=') + 1).Trim().Replace("\\n", "\n");
            }
            return d;
        }

        // 0.7.33: 영어 지원. 게임 언어가 한국어(ko)면 한국어, 그 밖의 언어는 모두 영어로 보여 줌
        public static readonly Dictionary<Item_Base, string[]> Names = new Dictionary<Item_Base, string[]>(); // 아이템 -> { 한국어 이름, 영어 이름, 한국어 설명, 영어 설명 }
        public static bool IsKorean
        {
            get { try { var c = LocalizationManager.CurrentLanguageCode; return !string.IsNullOrEmpty(c) && c.StartsWith("ko", StringComparison.OrdinalIgnoreCase); } catch { return false; } }
        }
        public static string Lang(string ko, string en) { return IsKorean || string.IsNullOrEmpty(en) ? ko : en; }
        public static string NameKo(Item_Base it) { string[] n; return it != null && Names.TryGetValue(it, out n) ? n[0] : (it != null ? it.settings_Inventory.DisplayName : ""); }
        public static string NameEn(Item_Base it) { string[] n; return it != null && Names.TryGetValue(it, out n) ? n[1] : (it != null ? it.settings_Inventory.DisplayName : ""); }

        void SetName(Item_Base item, string ko, string en, string descKo, string descEn)
        {
            if (string.IsNullOrEmpty(en)) en = ko;
            if (string.IsNullOrEmpty(descEn)) descEn = descKo;
            Names[item] = new[] { ko, en, descKo, descEn };
            item.settings_Inventory.LocalizationTerm = "Item/" + item.UniqueName;
            item.settings_Inventory.DisplayName = Lang(ko, en);
            item.settings_Inventory.Description = Lang(descKo, descEn);
            language.mDictionary[item.settings_Inventory.LocalizationTerm] = new TermData()
            {
                Term = item.settings_Inventory.LocalizationTerm,
                Languages = language.mLanguages.Select(l => l.Code != null && l.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase) ? ko + "@" + descKo : en + "@" + descEn).ToArray()
            };
        }
        void SetDesc(Item_Base item, string descKo, string descEn)
        {
            string[] n; if (!Names.TryGetValue(item, out n)) return;
            SetName(item, n[0], n[1], descKo ?? n[2], descEn ?? n[3]);
        }

        static void SetFood(Item_Base item, float hunger, float bonusHunger, float thirst, float bonusThirst, bool raw)
        {
            var t = Traverse.Create(item.settings_consumeable);
            t.Field("hungerYield").SetValue(hunger);
            t.Field("bonusHungerYield").SetValue(bonusHunger);
            t.Field("thirstYield").SetValue(thirst);
            t.Field("bonusThirstYield").SetValue(bonusThirst);
            t.Field("isRaw").SetValue(raw);
        }

        static void MakeNotEdible(Item_Base item)
        {
            SetFood(item, 0, 0, 0, 0, false);
            var t = Traverse.Create(item.settings_consumeable);
            t.Field("foodType").SetValue(FoodType.None);
            t.Field("oxygenYield").SetValue(0f);
            t.Field("itemAfterUse").SetValue(null);
        }

        static void ClearCraftRecipe(Item_Base item)
        {
            var r = Traverse.Create(item.settings_recipe);
            r.Field("craftingCategory").SetValue(CraftingCategory.Nothing);
            r.Field("learnedFromBeginning").SetValue(false);
            r.Field("learned").SetValue(false);
            item.settings_recipe.NewCost = new CostMultiple[0];
        }

        // ---------------- 재료 ----------------
        void CreateIngredients()
        {
            foreach (var d in Data.Ingredients)
            {
                var tpl = V(d.template);
                if (tpl == null) { RmfSafe.Missing(d.template, d.id); continue; }
                var item = CloneItem(tpl, d.index, "RMF_" + d.id);
                SetName(item, d.ko, Data.En(d.id), d.desc, null);
                item.settings_Inventory.Sprite = Icon(d.id) ?? tpl.settings_Inventory.Sprite;
                ClearCraftRecipe(item);
                if (!d.edible) MakeNotEdible(item);
                newItems[d.id] = item;
                heldSpecs.Add(new HeldSpec() { item = item, template = V(d.heldLike) });
                RAPI.RegisterItem(item);
                string animFrom;
                if (Models.AnimFrom.TryGetValue(d.id, out animFrom)) Models.ApplyAnim(d.id, animFrom);
            }
            // 석쇠 구이 결과물
            foreach (var g in Data.Grilled)
            {
                Item_Base raw;
                if (!newItems.TryGetValue(g[2], out raw) || raw == null) continue;
                var rawDef = Data.Ingredients.First(x => x.id == g[2]);
                var rawTpl = V(rawDef.template);
                var cookedTpl = rawTpl != null && rawTpl.settings_cookable.CookingResult != null ? rawTpl.settings_cookable.CookingResult.item : null;
                if (cookedTpl == null) { RmfSafe.Missing(rawDef.template + " (cooked)", g[1]); continue; }
                var item = CloneItem(cookedTpl, int.Parse(g[0]), "RMF_" + g[1]);
                SetName(item, g[3], Data.En(g[1]), g[4], null);
                item.settings_Inventory.Sprite = Icon(g[1]) ?? cookedTpl.settings_Inventory.Sprite;
                ClearCraftRecipe(item);
                newItems[g[1]] = item;
                heldSpecs.Add(new HeldSpec() { item = item, template = cookedTpl });
                RAPI.RegisterItem(item);
                // 날 해산물을 석쇠에 올리면 이 구이가 나오게 (NoGrill 재료는 굽기 막음)
                if (Data.NoGrill.Contains(g[2])) { Traverse.Create(raw.settings_cookable).Field("cookingResult").SetValue(new Cost(null, 0)); continue; }
                Traverse.Create(raw.settings_cookable).Field("cookingResult").SetValue(new Cost(item, 1));
                Grill.Pairs.Add(new KeyValuePair<Item_Base, Item_Base>(rawTpl, raw));
            }
            foreach (var fk in Models.FoodOverride.Keys.ToList()) Models.ApplyFood(fk);
            // 채소·곡물은 원본(감자·사탕무)의 구이 결과를 지움 (석쇠에 못 올림)
            foreach (var id in new[] { "rice", "flour", "garlic", "onion", "cabbage", "seed_garlic", "seed_onion", "seed_cabbage", "seed_rice", "laver" })
            {
                Item_Base it;
                if (newItems.TryGetValue(id, out it) && it != null) Traverse.Create(it.settings_cookable).Field("cookingResult").SetValue(new Cost(null, 0));
            }
            // 김: 바다덩굴 3개로 만들기
            Item_Base laver;
            var seaVine = V("SeaVine");
            if (newItems.TryGetValue("laver", out laver) && seaVine != null)
            {
                var r = Traverse.Create(laver.settings_recipe);
                r.Field("craftingCategory").SetValue(CraftingCategory.FoodWater);
                r.Field("amountToCraft").SetValue(1);
                r.Field("learnedFromBeginning").SetValue(true);
                laver.settings_recipe.NewCost = new[] { new CostMultiple(new[] { seaVine }, 3) };
            }
            // 0.10 설탕: 사탕수수 2개로 만들기
            Item_Base sugar, cane;
            if (newItems.TryGetValue("sugar", out sugar) && newItems.TryGetValue("sugarcane", out cane))
            {
                var r2 = Traverse.Create(sugar.settings_recipe);
                r2.Field("craftingCategory").SetValue(CraftingCategory.FoodWater);
                r2.Field("amountToCraft").SetValue(1);
                r2.Field("learnedFromBeginning").SetValue(true);
                sugar.settings_recipe.NewCost = new[] { new CostMultiple(new[] { cane }, 2) };
                Traverse.Create(cane.settings_cookable).Field("cookingResult").SetValue(new Cost(null, 0));
                Traverse.Create(sugar.settings_cookable).Field("cookingResult").SetValue(new Cost(null, 0));
            }
        }

        // ---------------- 요리와 조리 레시피 ----------------
        void CreateDishes()
        {
            var vanillaRecipes = Resources.LoadAll<SO_CookingTable_Recipe>("SO_CookingRecipes");
            // 0.7.34: 원래 게임 레시피 번호가 우리 번호(4600~4639)와 겹치면 알림
            try
            {
                var clashR = vanillaRecipes.Where(r => r != null && r.RecipeIndex >= Data.RecipeIndexBase && r.RecipeIndex < Data.RecipeIndexBase + 40).Select(r => r.name + "#" + r.RecipeIndex).ToArray();
                if (clashR.Length > 0) { Debug.LogWarning("[RaftMoreFoods] 레시피 번호 겹침: " + string.Join(", ", clashR)); RmfSafe.Notify(Main.Lang("RMF: 원래 레시피 번호와 겹쳐요", "RMF: recipe ID clash with the base game"), 20); }
            }
            catch { }
            foreach (var d in Data.Dishes)
            {
                var tplList = Data.ContainerTemplate(d.container);
                var tpl = tplList.Split('|').Select(tn => ItemManager.GetItemByName(tn) ?? ItemManager.GetAllItems().FirstOrDefault(x => x != null && string.Equals(x.UniqueName, tn, StringComparison.OrdinalIgnoreCase))).FirstOrDefault(x => x != null);
                if (tpl == null) tpl = V(Data.ContainerTemplate(d.container).Split('|')[0]);
                if (tpl == null) { RmfSafe.Missing(Data.ContainerTemplate(d.container), d.id); continue; }
                var item = CloneItem(tpl, d.index, "RMF_" + d.id);
                SetName(item, d.ko, d.en, Data.DishDesc(d, null, true), Data.DishDesc(d, null, false));
                item.settings_Inventory.Sprite = Icon(d.id) ?? tpl.settings_Inventory.Sprite;
                ClearCraftRecipe(item);
                if (d.station == "juicer")
                    SetFood(item, d.hunger, 0, d.thirst, d.bonus, false);
                else
                    SetFood(item, d.hunger, d.bonus, d.thirst, 0, false);
                newItems[d.id] = item;
                var buffSrc = d.buff != null ? V(Data.BuffSource(d.buff)) : null;
                var heldTpl = tpl;
                string[] dl;
                if (Data.DrinkLooks.TryGetValue(d.id, out dl))
                    foreach (var tn in dl[0].Split('|')) { var hv = ItemManager.GetItemByName(tn) ?? ItemManager.GetAllItems().FirstOrDefault(x => x != null && string.Equals(x.UniqueName, tn, StringComparison.OrdinalIgnoreCase)); if (hv != null) { heldTpl = hv; break; } }
                if (heldTpl != null && heldTpl != tpl && !heldTpl.UniqueName.StartsWith("DrinkingGlass"))
                {
                    // 손잡이 없는 카페 잔: 원래 유리컵(손잡이 쥐기) 대신 물병을 쥐는 손 모양
                    var tu = Traverse.Create(item.settings_usable);
                    tu.Field("animationOnSelect").SetValue(heldTpl.settings_usable.AnimationOnSelect);
                    tu.Field("forceAnimationIndex").SetValue(heldTpl.settings_usable.ForceAnimationIndex);
                }
                heldSpecs.Add(new HeldSpec() { item = item, template = heldTpl, buffSource = buffSrc, soupId = d.container == "bowl" || BowlLookDrinks.Contains(d.id) ? d.id : null, isDish = true });
                RAPI.RegisterItem(item);

                // 조리 레시피
                var type = d.station == "juicer" ? CookingRecipeType.Juicer : CookingRecipeType.CookingPot;
                var vanilla = vanillaRecipes.FirstOrDefault(x => x.Result != null && x.Result.UniqueIndex == tpl.UniqueIndex)
                              ?? vanillaRecipes.FirstOrDefault(x => x.RecipeType == type);
                var costs = new List<CostMultiple>();
                bool ok = true;
                foreach (var c in d.cost)
                {
                    var names = c[0].Split('|');
                    var list = names.Select(Resolve).ToArray();
                    if (list.Any(x => x == null)) { ok = false; RmfSafe.Missing(string.Join("|", names.Where((x, i) => list[i] == null).ToArray()), d.id + " recipe"); break; }
                    costs.Add(new CostMultiple(list, int.Parse(c[1])));
                }
                if (!ok) continue;
                var recipe = ScriptableObject.CreateInstance<SO_CookingTable_Recipe>();
                recipe.name = "RMF_Recipe_" + d.id;
                var rt = Traverse.Create(recipe);
                rt.Field("recipeType").SetValue(type);
                // 0.7.33: 레시피 번호를 요리 번호에서 바로 계산 (중간 요리가 빠져도 뒤 번호가 밀리지 않음)
                rt.Field("recipeIndex").SetValue(Data.RecipeIndexBase + (uint)(d.index - 23120));
                rt.Field("result").SetValue(item);
                rt.Field("isBuff").SetValue(d.buff != null);
                // 0.7.35: 모드 요리는 2인분 (그릇·잔으로 두 번 떠야 없어짐)
                rt.Field("portions").SetValue(2u);
                rt.Field("cookTime").SetValue(vanilla != null ? vanilla.CookTime : 60f);
                rt.Field("recipeCost").SetValue(costs.ToArray());
                created.Add(recipe);
                newRecipes.Add(recipe);

                // 0.9 숙련도: 명인 요리(같은 모습, 효과 x1.5, 번호 23400~)와 숨은 변형 레시피(번호 5600~)
                try
                {
                    var mItem = CloneItem(tpl, Mastery.MasterIndexBase + (d.index - 23120), "RMF_" + d.id + Mastery.Suffix);
                    SetName(mItem, "명인의 " + d.ko, "Master's " + d.en, Data.DishDesc(d, null, true, Mastery.EffectMul), Data.DishDesc(d, null, false, Mastery.EffectMul));
                    // 명인 요리 아이콘: 보통 아이콘 + 금빛 테두리 + 오른쪽 아래 금색 왕관(master_<요리>.png, 2026-12-11 사용자 선택 F). 없으면 보통 아이콘
                    var mIcon = Icon("master_" + d.id);
                    mItem.settings_Inventory.Sprite = mIcon != null ? mIcon : item.settings_Inventory.Sprite;
                    ClearCraftRecipe(mItem);
                    float em = Mastery.EffectMul;
                    if (d.station == "juicer") SetFood(mItem, d.hunger * em, 0, d.thirst * em, d.bonus * em, false);
                    else SetFood(mItem, d.hunger * em, d.bonus * em, d.thirst * em, 0, false);
                    if (heldTpl != null && heldTpl != tpl && !heldTpl.UniqueName.StartsWith("DrinkingGlass"))
                    {
                        var tu2 = Traverse.Create(mItem.settings_usable);
                        tu2.Field("animationOnSelect").SetValue(heldTpl.settings_usable.AnimationOnSelect);
                        tu2.Field("forceAnimationIndex").SetValue(heldTpl.settings_usable.ForceAnimationIndex);
                    }
                    heldSpecs.Add(new HeldSpec() { item = mItem, template = heldTpl, buffSource = buffSrc, soupId = d.container == "bowl" || BowlLookDrinks.Contains(d.id) ? d.id : null, isDish = true, master = true });
                    RAPI.RegisterItem(mItem);
                    Mastery.MasterItems[d.id] = mItem;
                    Mastery.Build(recipe, d, mItem);
                }
                catch (Exception e) { RmfSafe.Report("mastery " + d.id, e); }
            }
            // 원래 게임 레시피 번호가 변형 번호(5600~5999)와 겹치면 알림
            try
            {
                var clashV = vanillaRecipes.Where(r => r != null && r.RecipeIndex >= Mastery.VariantBase && r.RecipeIndex < Mastery.VariantBase + 400).Select(r => r.name + "#" + r.RecipeIndex).ToArray();
                if (clashV.Length > 0) { Debug.LogWarning("[RaftMoreFoods] 레시피 번호 겹침: " + string.Join(", ", clashV)); RmfSafe.Notify(Main.Lang("RMF: 원래 레시피 번호와 겹쳐요", "RMF: recipe ID clash with the base game"), 20); }
            }
            catch { }
        }

        // ---------------- 레시피 종이 ----------------
        void CreateRecipePapers()
        {
            var potPaper = V("Placeable_Recipe_VegetableSoup");
            var juicePaper = V("Placeable_Recipe_SimpleSmoothie");
            foreach (var recipe in newRecipes)
            {
                var tpl = recipe.RecipeType == CookingRecipeType.Juicer ? juicePaper : potPaper;
                if (tpl == null) { RmfSafe.Missing(recipe.RecipeType == CookingRecipeType.Juicer ? "Placeable_Recipe_SimpleSmoothie" : "Placeable_Recipe_VegetableSoup", recipe.name); continue; }
                var dishId = recipe.Result.UniqueName.Substring(4);
                var item = CloneItem(tpl, recipe.Result.UniqueIndex + Data.PaperIndexOffset, "RMF_Recipe_" + dishId);
                SetName(item, "레시피: " + NameKo(recipe.Result), "Recipe: " + NameEn(recipe.Result),
                    (recipe.RecipeType == CookingRecipeType.Juicer ? "주서기" : "냄비") + " 레시피. 레시피 판이나 벽에 붙여 두면 " + NameKo(recipe.Result) + " 만드는 법을 배워요.",
                    (recipe.RecipeType == CookingRecipeType.Juicer ? "Juicer" : "Cooking pot") + " recipe. Place it on a recipe board or wall to unlock " + NameEn(recipe.Result) + ".");
                item.settings_Inventory.Sprite = Icon("recipe_" + dishId) ?? recipe.Result.settings_Inventory.Sprite;

                var oldBlocks = Traverse.Create(tpl.settings_buildable).Field("blockPrefabs").GetValue<Block[]>();
                if (oldBlocks != null)
                {
                    var newBlocks = new Block[oldBlocks.Length];
                    for (int i = 0; i < oldBlocks.Length; i++)
                    {
                        if (oldBlocks[i] == null) continue;
                        var b = Instantiate(oldBlocks[i], prefabHolder, false);
                        b.name = item.UniqueName + "_" + i;
                        b.buildableItem = item;
                        // 떼었을 때 원본(채소 수프 레시피)이 아니라 이 레시피 종이를 돌려주게
                        foreach (var bb in b.GetComponentsInChildren<Block>(true))
                        {
                            if (bb.buildableItem == tpl) bb.buildableItem = item;
                            if (bb.itemToReturnOnDestroy == null || bb.itemToReturnOnDestroy == tpl || bb.itemToReturnOnDestroy.UniqueIndex == tpl.UniqueIndex)
                                bb.itemToReturnOnDestroy = item;
                        }
                        foreach (var ui in b.GetComponentsInChildren<CookingTable_Recipe_UI>(true))
                            Traverse.Create(ui).Field("recipe").SetValue(recipe);
                        created.Add(b.gameObject);
                        newBlocks[i] = b;
                    }
                    Traverse.Create(item.settings_buildable).Field("blockPrefabs").SetValue(newBlocks);
                }
                foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockQuadType>())
                    if (q.AcceptsBlock(tpl))
                        Traverse.Create(q).Field("acceptableBlockTypes").GetValue<List<Item_Base>>().Add(item);
                foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockCollisionMask>())
                    if (q.IgnoresBlock(tpl))
                        Traverse.Create(q).Field("blockTypesToIgnore").GetValue<List<Item_Base>>().Add(item);
                recipePapers.Add(item);
                // 0.7.35: 손 모양을 따로 만들지 않음. 원래 레시피 종이처럼 "Placeable_Recipe" 손 모양(설치 기능)을 씀 -> Patch_RecipePaperHeld
                RAPI.RegisterItem(item);
            }
        }

        // ---------------- 0.10 통발 (개발 중: RMF_dev/feature_v010) ----------------
        // 작은 저장소 블록을 복제: 저장·함께 플레이 동기화·부수면 내용물 돌려받기는 원래 상자 규칙 그대로
        void CreateTrap()
        {
            if (!(Feature("v010") || Feature("v011"))) return;
            var tpl = V("Placeable_Storage_Small");
            if (tpl == null) { RmfSafe.Missing("Placeable_Storage_Small", "trap"); return; }
            var item = CloneItem(tpl, RmfTrap.ItemIndex, "RMF_trap");
            SetName(item, "통발", "Fish Trap",
                "물과 맞닿은 토대 칸에 하나씩 놓아요. 바다 쪽 말뚝에 묶여 물에 매달려요. 고기 미끼를 넣어 두면 3분마다 1개씩 써서 생 새 다리 1마리, 날고기 1~2마리, 상어 고기 2~3마리를 잡아요. 미끼는 맨 앞 미끼 칸에, 잡은 것은 15마리까지 모여요.",
                "Place one per foundation tile at the sea edge; it is tied to a post and hangs in the water. Raw meat bait is used every 3 minutes: drumstick 1 catch, raw meat 1-2, shark meat 2-3. Bait goes in the bait slot; holds up to 15 catches.");
            var ic = Icon("trap"); if (ic != null) item.settings_Inventory.Sprite = ic;
            var r = Traverse.Create(item.settings_recipe);
            r.Field("craftingCategory").SetValue(CraftingCategory.Other);
            // 작은 상자를 복제해서 '저장소' 하위 분류가 따라옴 -> 같은 '놓아 두면 거두는 물건'인 아이템 그물 바로 뒤에 둠
            var netRef = V("Placeable_CollectionNet_Advanced") ?? V("Placeable_CollectionNet_Basic");
            if (netRef != null && netRef.settings_recipe != null)
            {
                var nr = Traverse.Create(netRef.settings_recipe);
                r.Field("craftingCategory").SetValue(netRef.settings_recipe.CraftingCategory);
                item.settings_recipe.categoryOrder = netRef.settings_recipe.categoryOrder + 1;
                r.Field("subCategory").SetValue(nr.Field("subCategory").GetValue<string>());
                r.Field("subCatergoryOrder").SetValue(nr.Field("subCatergoryOrder").GetValue<int>() + 1);
            }
            else r.Field("subCategory").SetValue("");
            r.Field("amountToCraft").SetValue(1);
            r.Field("learnedFromBeginning").SetValue(false); // 2026-12-11 사용자 결정: 연구대에서 배움(판자·밧줄·고철·못 연구)
            var costs = new List<CostMultiple>();
            foreach (var c in new[] { "Plank:6", "Rope:4", "Scrap:2", "Nail:4" })
            {
                var ci = V(c.Split(':')[0]); if (ci != null) costs.Add(new CostMultiple(new[] { ci }, int.Parse(c.Split(':')[1])));
            }
            item.settings_recipe.NewCost = costs.ToArray();
            var oldBlocks = Traverse.Create(tpl.settings_buildable).Field("blockPrefabs").GetValue<Block[]>();
            var floor = oldBlocks == null ? null : (oldBlocks.FirstOrDefault(b => b != null && b.name.EndsWith("_Floor")) ?? oldBlocks.FirstOrDefault(b => b != null));
            if (floor == null) { RmfSafe.Missing("Placeable_Storage_Small_Floor", "trap"); return; }
            var nb = Instantiate(floor, prefabHolder, false);
            nb.name = "RMF_trap_Floor";
            foreach (var bb in nb.GetComponentsInChildren<Block>(true)) { bb.buildableItem = item; bb.itemToReturnOnDestroy = item; }
            var st = nb.GetComponent<Storage_Small>();
            if (st != null) Traverse.Create(st).Field("storageFillers").SetValue(new Storage_Small.StorageFill[0]);
            // 칸: 작은 저장소는 8칸이라 물고기 종류가 많으면 금방 막힘 -> 중간 저장소(20칸) 창을 빌림
            try
            {
                var med = V("Placeable_Storage_Medium");
                var mbs = med != null ? Traverse.Create(med.settings_buildable).Field("blockPrefabs").GetValue<Block[]>() : null;
                var mst = mbs != null ? mbs.Where(x => x != null).Select(x => x.GetComponent<Storage_Small>()).FirstOrDefault(x => x != null && x.inventoryPrefab != null) : null;
                if (st != null && mst != null) st.inventoryPrefab = RmfTrapUi.MakePrefab(mst.inventoryPrefab, prefabHolder, Icon("trap"));
            }
            catch { }
            Material baseMat = null;
            var mb = nb.transform.Find("Model_Bottom"); if (mb != null && mb.GetComponent<Renderer>() != null) baseMat = mb.GetComponent<Renderer>().sharedMaterial;
            foreach (var rr in nb.GetComponentsInChildren<Renderer>(true)) rr.enabled = false;
            // 상자 재질은 블록 칠하기 전용 셰이더(BlockPaint)라 GLB 그림이 깨짐 -> 일반(Standard) 재질을 바탕으로
            var stdMat = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(x => x != null && x.shader != null && x.shader.name == "Standard" && x.HasProperty("_MainTex") && !x.name.StartsWith("RMF_"));
            if (stdMat != null) { Debug.Log("[RaftMoreFoods] 통발 바탕 재질 " + stdMat.name + " 키워드=" + string.Join(" ", stdMat.shaderKeywords) + " 색=" + stdMat.color); baseMat = stdMat; }
            RmfTrap.BaseMat = baseMat;
            var glb = Models.LoadGlb("trap");
            if (glb != null && baseMat != null)
            {
                // 통발 모델: 가로 긴 쪽 0.7m, 바닥을 블록 바닥에, 가운데 맞춤
                var src = glb.mesh; var vs = src.vertices; var bnd = src.bounds;
                float s = 0.7f / Mathf.Max(0.001f, Mathf.Max(bnd.size.x, bnd.size.z));
                for (int i = 0; i < vs.Length; i++) vs[i] = new Vector3((vs[i].x - bnd.center.x) * s, (vs[i].y - bnd.min.y) * s, (vs[i].z - bnd.center.z) * s);
                var m = new Mesh { name = "RMF_TrapMesh" };
                if (vs.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.vertices = vs; m.uv = src.uv; m.triangles = src.triangles; m.RecalculateNormals(); m.RecalculateBounds();
                try { var tx = glb.tex; Color avg = Color.black; int cnt = 0; if (tx != null && tx.isReadable) { for (int yy = 0; yy < tx.height; yy += 64) for (int xx = 0; xx < tx.width; xx += 64) { avg += tx.GetPixel(xx, yy); cnt++; } avg /= Mathf.Max(1, cnt); }
                    var uvs = src.uv; Vector2 umin = Vector2.one * 9, umax = -Vector2.one * 9; foreach (var u in uvs) { umin = Vector2.Min(umin, u); umax = Vector2.Max(umax, u); }
                    Debug.Log("[RaftMoreFoods] 통발 모델 점=" + vs.Length + " uv=" + uvs.Length + " uv범위=" + umin + "~" + umax + " 법선=" + src.normals.Length + " 부분=" + src.subMeshCount + " 그림평균=" + avg + " 읽기=" + (tx != null && tx.isReadable)); } catch { }
                var go = new GameObject("RMF_TrapModel"); go.transform.SetParent(nb.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var mat = RmfTrap.CleanMat(baseMat, "RMF_TrapMat", Color.white, glb.tex);
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                created.Add(m); created.Add(mat);
                RmfTrap.ModelHeight = m.bounds.size.y;
            }
            // 말뚝(바다 쪽 가장자리): 나무 기둥 + 줄 감은 띠 + 어두운 머리. 설치 미리보기에도 함께 보임
            try
            {
                if (RmfTrap.BaseMat != null)
                {
                    var post = new GameObject("RMF_TrapPost"); post.transform.SetParent(nb.transform, false); post.transform.localPosition = new Vector3(0f, 0f, RmfTrap.PostZ);
                    var wood = RmfTrap.SolidMat(new Color(0.46f, 0.32f, 0.2f), "RMF_TrapPostWood");
                    var ropeM = RmfTrap.SolidMat(new Color(0.72f, 0.58f, 0.36f), "RMF_TrapPostRope");
                    var cap = RmfTrap.SolidMat(new Color(0.28f, 0.2f, 0.13f), "RMF_TrapPostCap");
                    foreach (var part in new[] { new object[] { wood, 0.075f, RmfTrap.PostTop, RmfTrap.PostTop * 0.5f }, new object[] { ropeM, 0.095f, 0.07f, RmfTrap.PostTop - 0.08f }, new object[] { cap, 0.09f, 0.03f, RmfTrap.PostTop + 0.005f } })
                    {
                        var cy = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        Object.DestroyImmediate(cy.GetComponent<Collider>());
                        cy.transform.SetParent(post.transform, false);
                        float w = (float)part[1], h = (float)part[2];
                        cy.transform.localScale = new Vector3(w, h * 0.5f, w);
                        cy.transform.localPosition = new Vector3(0f, (float)part[3], 0f);
                        cy.GetComponent<Renderer>().sharedMaterial = (Material)part[0];
                    }
                    // 2026-12-11 사용자 요청: 말뚝을 바라봐도 열기/거두기가 되게. 통발 본체의 상호작용으로 넘겨 줌
                    var ri = nb.GetComponentInChildren<RaycastInteractable>(true);
                    if (ri != null)
                    {
                        var hitGo = new GameObject("RMF_TrapPostHit"); hitGo.layer = ri.gameObject.layer;
                        hitGo.transform.SetParent(post.transform, false);
                        var bc = hitGo.AddComponent<BoxCollider>(); bc.isTrigger = true;
                        bc.center = new Vector3(0f, (RmfTrap.PostTop + 0.1f) * 0.5f, 0f); bc.size = new Vector3(0.42f, RmfTrap.PostTop + 0.25f, 0.42f);
                        hitGo.AddComponent<RaycastInteractable_Redirect>().SetRaycastInteractableTarget(ri);
                        Debug.Log("[RaftMoreFoods] 통발 말뚝 상호작용 연결: 층=" + LayerMask.LayerToName(ri.gameObject.layer) + " 대상=" + ri.name);
                    }
                    else Debug.LogWarning("[RaftMoreFoods] 통발 상호작용 대상 없음");
                }
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 통발 말뚝 실패: " + e.Message); }
            // 2026-12-11 사용자 지적: 칸 가운데 상자 몸통 판정이 투명한 벽처럼 막음 -> 통과되는 판정으로(열기·제거 겨냥은 그대로 맞음)
            try
            {
                var csb = new StringBuilder("[RaftMoreFoods] 통발 몸통 판정: ");
                foreach (var col in nb.GetComponentsInChildren<Collider>(true))
                {
                    csb.Append(col.name + "(" + col.GetType().Name + ",층=" + LayerMask.LayerToName(col.gameObject.layer) + (col.isTrigger ? ",통과" : ",막음") + ") ");
                    if (!col.isTrigger) col.isTrigger = true;
                }
                Debug.Log(csb.ToString());
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 통발 판정 바꾸기 실패: " + e.Message); }
            // 회전은 설치 규칙이 정함(바다 쪽)
            foreach (var bb in nb.GetComponentsInChildren<Block>(true)) { bb.isRotateable = false; bb.canRotateFreely = false; }
            foreach (var bn in RmfTrap.Baits) if (V(bn) == null) Debug.LogWarning("[RaftMoreFoods] 통발 미끼 아이템 없음: " + bn);
            nb.gameObject.AddComponent<RmfTrap>();
            created.Add(nb.gameObject);
            Traverse.Create(item.settings_buildable).Field("blockPrefabs").SetValue(new Block[] { nb });
            foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockQuadType>())
                if (q.AcceptsBlock(tpl)) Traverse.Create(q).Field("acceptableBlockTypes").GetValue<List<Item_Base>>().Add(item);
            foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockCollisionMask>())
                if (q.IgnoresBlock(tpl)) Traverse.Create(q).Field("blockTypesToIgnore").GetValue<List<Item_Base>>().Add(item);
            newItems["trap"] = item;
            RAPI.RegisterItem(item);
        }

        // ---------------- 0.12 갈매기 덫 (개발 중: RMF_dev/feature_v012) ----------------
        // 2026-12-13 사용자 요청: 새집 대신 놓으면 볍씨 냄새를 맡은 갈매기가 문으로 들어가 잡히고, 생 새 다리 2·깃털 6이 쌓임
        // 작은 저장소 블록을 복제(저장·동기화·부수면 내용물 돌려받기는 원래 상자 규칙), 겉은 Meshy 모델을 몸통·문·문틀·안쪽으로 나눠 붙이고
        // 도르래 바퀴·밧줄·추는 코드로 만들어 문과 함께 움직임. 안에는 게임 새집 모델을 그대로 복사해 둠
        void CreateGullTrap()
        {
            if (!Feature("v012")) return;
            var tpl = V("Placeable_Storage_Small");
            if (tpl == null) { RmfSafe.Missing("Placeable_Storage_Small", "gulltrap"); return; }
            var item = CloneItem(tpl, RmfGullTrap.ItemIndex, "RMF_gulltrap");
            SetName(item, "갈매기 덫", "Seagull Trap",
                "새 둥지를 고쳐 만든 덫이에요. 쌀이나 볍씨를 넣어 두면 갈매기가 문으로 들어와 잡히고, 한 마리마다 미끼 1개를 써서 생 새 다리 2개와 깃털 6개가 쌓여요. 사람이 가까이 있으면 오지 않아요.",
                "Made from a bird nest. Put rice or rice seeds inside and a seagull walks in through the door and gets caught. Each seagull uses 1 bait and leaves 2 raw drumsticks and 6 feathers. Seagulls stay away while someone is nearby.");
            var ic = Icon("gulltrap"); if (ic != null) item.settings_Inventory.Sprite = ic;
            try { Traverse.Create(item.settings_Inventory).Field("stackSize").SetValue(5); } catch { }
            var r = Traverse.Create(item.settings_recipe);
            r.Field("craftingCategory").SetValue(CraftingCategory.Other);
            // 조합 창: 새집 바로 뒤
            var nestItem = V("Placeable_BirdsNest");
            if (nestItem != null && nestItem.settings_recipe != null)
            {
                var nr = Traverse.Create(nestItem.settings_recipe);
                r.Field("craftingCategory").SetValue(nestItem.settings_recipe.CraftingCategory);
                item.settings_recipe.categoryOrder = nestItem.settings_recipe.categoryOrder + 1;
                // 2026-12-14 사용자 요청: 제작 창에서 새 둥지와 같은 가로줄. 게임은 하위 분류 이름이 같은 조합법을 한 줄에 모음(침대·해먹처럼)
                string sub = nr.Field("subCategory").GetValue<string>();
                if (string.IsNullOrEmpty(sub)) { sub = "BirdNests"; nr.Field("subCategory").SetValue(sub); }
                string subTerm = "CraftingSub/" + sub; // 줄 이름(다른 줄의 "침대", "저장소"처럼)
                if (sub == "BirdNests" && !language.mDictionary.ContainsKey(subTerm))
                    language.mDictionary[subTerm] = new TermData() { Term = subTerm, Languages = language.mLanguages.Select(l => l.Code != null && l.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase) ? "새 둥지" : "Bird Nests").ToArray() };
                r.Field("subCategory").SetValue(sub);
                r.Field("subCatergoryOrder").SetValue(nr.Field("subCatergoryOrder").GetValue<int>() + 1);
            }
            else r.Field("subCategory").SetValue("");
            r.Field("amountToCraft").SetValue(1);
            r.Field("learnedFromBeginning").SetValue(false); // 연구대에서 배움
            var costs = new List<CostMultiple>();
            foreach (var c in new[] { "Placeable_BirdsNest:1", "Plank:4", "Nail:6", "Rope:3", "Scrap:2" }) // 2026-12-14 사용자 요청: 원래 새 둥지를 재료로
            {
                var ci = V(c.Split(':')[0]); if (ci != null) costs.Add(new CostMultiple(new[] { ci }, int.Parse(c.Split(':')[1]))); else Debug.LogWarning("[RaftMoreFoods] 갈매기 덫 재료 없음: " + c);
            }
            item.settings_recipe.NewCost = costs.ToArray();
            var oldBlocks = Traverse.Create(tpl.settings_buildable).Field("blockPrefabs").GetValue<Block[]>();
            var floor = oldBlocks == null ? null : (oldBlocks.FirstOrDefault(b => b != null && b.name.EndsWith("_Floor")) ?? oldBlocks.FirstOrDefault(b => b != null));
            if (floor == null) { RmfSafe.Missing("Placeable_Storage_Small_Floor", "gulltrap"); return; }
            var nb = Instantiate(floor, prefabHolder, false);
            nb.name = "RMF_gulltrap_Floor";
            foreach (var bb in nb.GetComponentsInChildren<Block>(true)) { bb.buildableItem = item; bb.itemToReturnOnDestroy = item; bb.isRotateable = true; }
            var st = nb.GetComponent<Storage_Small>();
            if (st != null) Traverse.Create(st).Field("storageFillers").SetValue(new Storage_Small.StorageFill[0]);
            try
            {
                var med = V("Placeable_Storage_Medium");
                var mbs = med != null ? Traverse.Create(med.settings_buildable).Field("blockPrefabs").GetValue<Block[]>() : null;
                var mst = mbs != null ? mbs.Where(x => x != null).Select(x => x.GetComponent<Storage_Small>()).FirstOrDefault(x => x != null && x.inventoryPrefab != null) : null;
                if (st != null && mst != null) st.inventoryPrefab = RmfTrapUi.MakePrefab(mst.inventoryPrefab, prefabHolder, Icon("gulltrap"), true);
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 갈매기 덫 창 실패: " + e.Message); }
            foreach (var rr in nb.GetComponentsInChildren<Renderer>(true)) rr.enabled = false;
            if (RmfTrap.BaseMat == null)
                RmfTrap.BaseMat = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(x => x != null && x.shader != null && x.shader.name == "Standard" && x.HasProperty("_MainTex") && !x.name.StartsWith("RMF_"));
            var gb = Models.LoadGlb("gulltrap_body");
            if (gb == null || RmfTrap.BaseMat == null) { Debug.LogWarning("[RaftMoreFoods] 갈매기 덫 모델 없음 body=" + (gb != null) + " 재질=" + (RmfTrap.BaseMat != null)); return; }
            var root = new GameObject("RMF_GullTrapModel"); root.transform.SetParent(nb.transform, false);
            RmfGullTrap.BodyMinY = gb.mesh.bounds.min.y; RmfGullTrap.BodySize = gb.mesh.bounds.size;
            Func<string, string, GameObject> part = (file, nm) =>
            {
                var g = file == "gulltrap_body" ? gb : Models.LoadGlb(file);
                if (g == null) { Debug.LogWarning("[RaftMoreFoods] 갈매기 덫 조각 없음: " + file); return null; }
                var go = new GameObject(nm); go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = g.mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = RmfTrap.CleanMat(RmfTrap.BaseMat, "RMF_" + nm + "Mat", Color.white, g.tex);
                return go;
            };
            part("gulltrap_body", "RMF_GTBody"); part("gulltrap_frame", "RMF_GTFrame"); part("gulltrap_inside", "RMF_GTInside"); part("gulltrap_door", "RMF_GTDoor");
            var fg = Models.LoadGlb("gulltrap_frame"); RmfGullTrap.WoodTex = fg != null ? fg.tex : null;
            // 안쪽 새집: 게임 새집 블록의 그려지는 조각만 복사(알·깃털 표시는 뺌)
            try
            {
                var nbks = nestItem != null ? Traverse.Create(nestItem.settings_buildable).Field("blockPrefabs").GetValue<Block[]>() : null;
                var np = nbks != null ? nbks.FirstOrDefault(x => x != null) : null;
                if (np != null)
                {
                    var bn = np.GetComponentInChildren<BirdsNest>(true);
                    var skip = new HashSet<Transform>();
                    if (bn != null) foreach (var e in (bn.eggs ?? new GameObject[0]).Concat(bn.feathers ?? new GameObject[0])) if (e != null) skip.Add(e.transform);
                    var nestGo = new GameObject("RMF_GTNest"); nestGo.transform.SetParent(nb.transform, false);
                    var inv = np.transform.worldToLocalMatrix; int nParts = 0;
                    var sbn = new StringBuilder("[RaftMoreFoods] 갈매기 덫 새집 복사: ");
                    foreach (var mr in np.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mr.enabled) continue;
                        bool sk = false; for (var t = mr.transform; t != null && t != np.transform; t = t.parent) if (skip.Contains(t)) { sk = true; break; }
                        if (sk) continue;
                        var rel = inv * mr.transform.localToWorldMatrix;
                        var g = new GameObject(mr.name); g.transform.SetParent(nestGo.transform, false);
                        g.transform.localPosition = rel.GetColumn(3); g.transform.localRotation = rel.rotation; g.transform.localScale = rel.lossyScale;
                        g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh; g.AddComponent<MeshRenderer>().sharedMaterials = mr.sharedMaterials;
                        sbn.Append(mr.name + "(" + mf.sharedMesh.bounds.size.ToString("F2") + ") "); nParts++;
                    }
                    Debug.Log(sbn.Append("조각 " + nParts).ToString());
                }
                else Debug.LogWarning("[RaftMoreFoods] 갈매기 덫: 게임 새집 블록 없음");
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 갈매기 덫 새집 복사 실패: " + e.Message); }
            try
            {
                var csb = new StringBuilder("[RaftMoreFoods] 갈매기 덫 판정: ");
                foreach (var col in nb.GetComponentsInChildren<Collider>(true)) csb.Append(col.name + "(" + col.GetType().Name + ",층=" + LayerMask.LayerToName(col.gameObject.layer) + (col.isTrigger ? ",통과" : ",막음") + (col is BoxCollider ? "," + ((BoxCollider)col).size.ToString("F2") : "") + ") ");
                Debug.Log(csb.ToString());
            }
            catch { }
            nb.gameObject.AddComponent<RmfGullTrap>();
            RmfGullTrap.Layout(nb.transform); // 미리보기(설치 그림자)에도 크기·새집 자리를 맞춤
            created.Add(nb.gameObject);
            Traverse.Create(item.settings_buildable).Field("blockPrefabs").SetValue(new Block[] { nb });
            foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockQuadType>())
                if (q.AcceptsBlock(tpl)) Traverse.Create(q).Field("acceptableBlockTypes").GetValue<List<Item_Base>>().Add(item);
            foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockCollisionMask>())
                if (q.IgnoresBlock(tpl)) Traverse.Create(q).Field("blockTypesToIgnore").GetValue<List<Item_Base>>().Add(item);
            foreach (var gbn in RmfGullTrap.Baits) if (V(gbn) == null) Debug.LogWarning("[RaftMoreFoods] 갈매기 덫 미끼 아이템 없음: " + gbn);
            newItems["gulltrap"] = item;
            RAPI.RegisterItem(item);
        }

        // ---------------- 0.13 전기 냄비 (개발 중: RMF_dev/feature_v013) ----------------
        // 2026-12-14 사용자 요청·결정: 원래 냄비와 부피·재료 4칸·냄비(재료가 들어가고 음식이 완성되는 자리)가 똑같고 배터리 넣는 곳만 다른 전기 냄비.
        // 시안 B(냄비 아래 남색 받침, 열판, 손잡이 3개, 앞쪽 배터리), 겉은 전부 금속(물만 그대로). 배터리 분당 5, 재료 원래 냄비 + 회로판1·금속 주괴2, 연구대.
        // 원래 냄비 블록을 통째로 복제해 모양·칸·냄비는 원본 부품을 그대로 쓰고, 요리 동작만 게임의 배터리 조리대(CookingTable_Juicer, 냄비 레시피)로 바꿈
        void CreateElectricPot()
        {
            if (!Feature("v013")) return;
            var tpl = V("Placeable_CookingPot"); var jItem = V("Placeable_Juicer");
            if (tpl == null || jItem == null) { RmfSafe.Missing(tpl == null ? "Placeable_CookingPot" : "Placeable_Juicer", "epot"); return; }
            var item = CloneItem(tpl, RmfEPot.ItemIndex, "RMF_epot");
            SetName(item, "전기 냄비", "Electric Cooking Pot",
                "장작 대신 배터리로 끓이는 냄비예요. 크기와 재료 칸, 냄비 자리는 원래 냄비와 똑같아요. 요리하는 동안 배터리를 1분에 5씩 써요.",
                "A cooking pot that runs on a battery instead of firewood. Same size, ingredient slots and pot as the normal cooking pot. Uses 5 battery charge per minute while cooking.");
            var r = Traverse.Create(item.settings_recipe); var jr = Traverse.Create(jItem.settings_recipe);
            // 제작 창: 음식·물 > 조리대 줄, 주스기 바로 뒤
            r.Field("craftingCategory").SetValue(jItem.settings_recipe.CraftingCategory);
            item.settings_recipe.categoryOrder = jItem.settings_recipe.categoryOrder;
            r.Field("subCategory").SetValue(jr.Field("subCategory").GetValue<string>());
            r.Field("subCatergoryOrder").SetValue(jr.Field("subCatergoryOrder").GetValue<int>() + 1);
            r.Field("amountToCraft").SetValue(1);
            r.Field("learnedFromBeginning").SetValue(false); // 연구대에서 배움
            var costs = new List<CostMultiple>();
            foreach (var c in new[] { "Plank:6", "Plastic:6", "MetalIngot:4", "Bolt:1", "VineGoo:4", "CircuitBoard:1" })
            {
                var ci = V(c.Split(':')[0]); if (ci != null) costs.Add(new CostMultiple(new[] { ci }, int.Parse(c.Split(':')[1]))); else Debug.LogWarning("[RaftMoreFoods] 전기 냄비 재료 없음: " + c);
            }
            item.settings_recipe.NewCost = costs.ToArray();
            var ic = Icon("epot") ?? RmfEPot.MakeIcon(tpl.settings_Inventory.Sprite); if (ic != null) item.settings_Inventory.Sprite = ic; // 그린 아이콘(파란 전기 냄비, 잔반색·전선 없음). 없으면 예전 합성 아이콘
            var oldBlocks = Traverse.Create(tpl.settings_buildable).Field("blockPrefabs").GetValue<Block[]>();
            var src = oldBlocks == null ? null : oldBlocks.FirstOrDefault(b => b != null && b.GetComponent<CookingTable_Pot>() != null);
            var jBlocks = Traverse.Create(jItem.settings_buildable).Field("blockPrefabs").GetValue<Block[]>();
            var jsrc = jBlocks == null ? null : jBlocks.FirstOrDefault(b => b != null && b.GetComponentInChildren<CookingTable_Juicer>(true) != null);
            if (src == null || jsrc == null) { RmfSafe.Missing(src == null ? "Placeable_CookingPot block" : "Placeable_Juicer block", "epot"); return; }
            Debug.Log("[RaftMoreFoods] 전기 냄비: 냄비 블록 " + (oldBlocks != null ? oldBlocks.Length : 0) + "개 중 " + src.name + " 복제");
            var nb = Instantiate(src, prefabHolder, false);
            nb.name = "RMF_epot_Block";
            foreach (var bb in nb.GetComponentsInChildren<Block>(true)) { bb.buildableItem = item; bb.itemToReturnOnDestroy = item; }
            if (!RmfEPot.Build(nb, jsrc)) { Destroy(nb.gameObject); return; }
            created.Add(nb.gameObject);
            RmfEPot.Proto = nb;
            Traverse.Create(item.settings_buildable).Field("blockPrefabs").SetValue(new Block[] { nb });
            foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockQuadType>())
                if (q.AcceptsBlock(tpl)) Traverse.Create(q).Field("acceptableBlockTypes").GetValue<List<Item_Base>>().Add(item);
            foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockCollisionMask>())
                if (q.IgnoresBlock(tpl)) Traverse.Create(q).Field("blockTypesToIgnore").GetValue<List<Item_Base>>().Add(item);
            newItems["epot"] = item;
            RAPI.RegisterItem(item);
        }

        // ---------------- 0.9 도감 보상 트로피 (개발 중: feature_v09) ----------------
        // 오리 장식(스크랩 메카닉 오리) 블록을 복제해 모양만 GLB로 바꾼 놓는 장식
        void CreateTrophies()
        {
            if (!Dex.On) return;
            CreateDecor("trophy_chefhat", 23300, "trophy_chefhat", 0.34f, "요리사 모자 트로피", "Chef Hat Trophy",
                "요리 도감에서 모드 요리를 33% 모으면(1번 이상 만들면) 받는 장식이에요. 바닥이나 선반에 놓을 수 있어요.", "Reward for collecting (cooking at least once) 33% of the mod dishes in the cookbook. Place it as a decoration.");
            CreateDecor("trophy_apron", 23301, "trophy_apron", 0.42f, "앞치마 트로피", "Apron Trophy",
                "요리 도감에서 모드 요리를 66% 모으면(1번 이상 만들면) 받는 장식이에요. 바닥이나 선반에 놓을 수 있어요.", "Reward for collecting (cooking at least once) 66% of the mod dishes in the cookbook. Place it as a decoration.");
            CreateDiamondRod();
        }
        // 0.9 도감 100% 보상: 다이아 낚싯대(23302). 원래 금속 낚싯대를 복제해 손 모양은 그대로 빌리고(낚시 기능 포함) 청록 광택 색만 입힘. 닳지 않음(Patch_DiamondRod)
        void CreateDiamondRod()
        {
            var tpl = V("FishingRod_Metal");
            if (tpl == null) { RmfSafe.Missing("FishingRod_Metal", "diamondrod"); return; }
            var item = CloneItem(tpl, 23302, "RMF_diamondrod");
            SetName(item, "전설의 낚싯대", "Legendary Fishing Rod",
                "요리 도감을 100% 채우면 받는 전설의 낚싯대예요. 금속 낚싯대처럼 낚이고, 아무리 써도 닳지 않아요.", "Legendary reward for completing the cookbook. Fishes like a metal rod and never wears out.");
            var ic = Icon("diamondrod"); if (ic == null) ic = DiamondSprite(tpl.settings_Inventory.Sprite); if (ic != null) item.settings_Inventory.Sprite = ic;
            Traverse.Create(item.settings_recipe).Field("craftingCategory").SetValue(CraftingCategory.Nothing);
            Traverse.Create(item.settings_recipe).Field("learnedFromBeginning").SetValue(false);
            item.settings_recipe.NewCost = new CostMultiple[0];
            heldSpecs.Add(new HeldSpec() { item = item, template = tpl });
            newItems["diamondrod"] = item; newItems["trophy_diamondrod"] = item;
            RAPI.RegisterItem(item);
        }
        public static readonly Color DiamondColor = new Color(0.55f, 0.95f, 1f);
        // 원래 아이콘을 복사해 청록으로 물들임(원래 그림은 읽을 수 없어 화면 버퍼로 옮겨 읽음)
        Sprite DiamondSprite(Sprite sp)
        {
            try
            {
                if (sp == null) return null;
                var r = sp.textureRect; var src = sp.texture;
                var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(src, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
                var t = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0); t.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                var px = t.GetPixels();
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i]; if (c.a < 0.05f) continue;
                    float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                    var d = new Color(DiamondColor.r * (0.35f + g), DiamondColor.g * (0.35f + g), DiamondColor.b * (0.35f + g), c.a);
                    px[i] = Color.Lerp(c, d, 0.7f);
                }
                t.SetPixels(px); t.Apply(); created.Add(t);
                var ns = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), sp.pixelsPerUnit); created.Add(ns);
                return ns;
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 다이아 아이콘 실패: " + e.Message); return null; }
        }
        // 다이아 낚싯대 G안(사용자 선택): 몸통만 하늘색 유리 느낌, 손잡이는 원래 색 + 원석이 감겨 붙고, 손잡이 끝에 큰 원석. 크레딧 없이 코드로
        // 낚싯대 모델: 길이 방향이 메시 y, 손잡이 0~28%, 릴 28~32%, 몸통 32%~끝 (금속 낚싯대 메시 굵기 측정, 2026-12-09)
        public static float RodShaftFrom = 0.315f, RodHandleTo = 0.275f, RodCrystalLen = 0.03f, RodCrystalWid = 0.018f, RodButtLen = 0.04f, RodSleeve = 1.15f, RodRope = 0.42f; public static Color RodSleeveColor = new Color(0.66f, 0.50f, 0.30f), RodRopeColor = new Color(0.84f, 0.69f, 0.45f); public static int RodTurns = 9, RodCrystalN = 8, RodFacetCells = 40, RodSparkN = 12; public static float RodGlow = 0.28f;
        static readonly Dictionary<string, Texture2D> rodTexCache = new Dictionary<string, Texture2D>(), rodGlowCache = new Dictionary<string, Texture2D>();
        static Mesh crystalMesh;
        // 금속 낚싯대 질감(64x64 칸)에서 몸통만 해당하는 칸 (FishingRod_Metal.obj UV로 미리 계산, 손잡이와 겹치는 칸은 뺌)
        const string RodShaftMask = "000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000000e300000000000010e30000000e100000e30000000c100000e300000000002000e300ffffffbff300e300fffffffff300e300fffffffff300e300fffffffff300e700fffffffff300ef00fffffffff300ef00fffffffff300e700fffffffff300ef00ffffffff1000ef00ffffffff1000e700ffffffff10000000ffffffff10000000ffffffff10000000ffffffff10000000ffffffff10000000ffffffff10000000ffffffff10000000ffffffff10000000ffffffff100000000000030000000000000183000000000060810700ff10000060810700ff10000060000300df100000ef100700df1000000000070030000000f301070000000000fff7000000000000fff7000000000000";
        // 손잡이(길이 0~27.5%)만 해당하는 칸: 시안 G처럼 베이지 끈 감은 색으로 (원래 흰 테이프의 명암·주름은 살림) (변형 rodD)
        const string RodHandleMask = "00000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000ffff100000000000f7cf100000000081f7ef10000000008320ef10000000008100ef1000000000c00000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000000";
        public static Color RodHandleColor = new Color(0.70f, 0.50f, 0.27f);
        // 2026-12-09 사용자 확정 시안 G1(진홍 바로크 손잡이, 왕관 릴, 진홍->다이아 몸통)을 Meshy로 만든 모델로 낚싯대 몸통을 통째로 바꿈.
        // 원래 몸통(휘는 모델)과 같은 공간·같은 뼈에 붙여서 던지기·끌어올리기·힘겨루기 때 원래처럼 휘고, 낚싯줄은 원래 끝(LineStartPosition)에서 나옴.
        // 맞춤: 길이 = 원래 길이(1.874), 단면 RodModelScale배(손잡이 지름 4.8 -> 3.2cm), 왕관 릴이 원래 릴 방향(+z)을 보게 돌림
        public static float RodModelScale = 0.667f, RodModelSpin = -90f /* 릴 손잡이 왼쪽(오른손으로 쥐고 왼손으로 감음, rodR1) */; public static Vector2 RodAxisXZ = new Vector2(-0.004f, -0.0033f), RodReelDirXZ = new Vector2(0.04f, 1f); public static float RodBaseY = -0.009f;
        public static bool UseRodModel = true;
        // 뼈대(bindposes)가 다른 복제본(1인칭·3인칭)마다 따로 맞춘 메시를 씀 (3인칭 위치 어긋남 수정)
        static readonly Dictionary<string, Mesh> rodModelMeshes = new Dictionary<string, Mesh>();
        static Material rodModelMat; static Texture2D rodTintTex; static int rodTintDone = -1;
        // 몸통 색: 0 Meshy 그대로, 1 진홍, 2 진한 빨강 (분홍·보라 기운만 바꾸고 명암·반짝임은 살림)
        public static int RodTint = 0;
        // 가이드 고리를 휘는 관절 사이 가운데로 옮기기(고리 둘레 ±RodRigid는 모양 그대로 옮김)
        public static float RodReelT = 0.284f; // 릴 원판 중심(길이 비율)
        public static bool RodAlignGuides = true; public static float RodRigid = 0.02f, RodJointBlend = 0.05f;
        static readonly float[] RodGuideT = { 0.475f, 0.655f, 0.815f }; // Meshy 모델에서 잰 가이드 고리 위치(길이 비율)
        public static void RebuildDiamondRods()
        {
            rodModelMeshes.Clear(); rodModelMat = null; rodTintDone = -1;
            foreach (var sk in Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>())
                if (sk != null && sk.gameObject.scene.IsValid() && sk.sharedMesh != null && sk.sharedMesh.name.StartsWith("RMF_DiamondRodMesh")) { try { DiamondModel(sk.gameObject); } catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 다이아 다시 만들기 실패: " + e.Message); } }
        }
        static float WarpT(float t, List<KeyValuePair<float, float>> anc, float rigidT)
        {
            // anc: (Meshy t, 게임 t) 짝, 오름차순. 고리 둘레 rigidT 안은 평행 이동, 사이는 직선 보간
            for (int i = 0; i < anc.Count; i++) if (Mathf.Abs(t - anc[i].Key) <= rigidT && i > 0 && i < anc.Count - 1) return anc[i].Value + (t - anc[i].Key);
            for (int i = 0; i + 1 < anc.Count; i++)
            {
                float a0 = anc[i].Key, a1 = anc[i + 1].Key; if (t < a0 || t > a1) continue;
                float s0 = a0 + (i > 0 ? rigidT : 0), s1 = a1 - (i + 1 < anc.Count - 1 ? rigidT : 0);
                float d0 = anc[i].Value + (i > 0 ? rigidT : 0), d1 = anc[i + 1].Value - (i + 1 < anc.Count - 1 ? rigidT : 0);
                if (t <= s0) return anc[i].Value + (t - a0); if (t >= s1) return anc[i + 1].Value - (a1 - t);
                return d0 + (t - s0) / Mathf.Max(1e-5f, s1 - s0) * (d1 - d0);
            }
            return t;
        }
        static Mesh BuildRodMesh(Models.GlbModel glb, SkinnedMeshRenderer sk, Matrix4x4[] bp, Bounds ob)
        {
            var bones = sk.bones;
            var src = glb.mesh; var vs = src.vertices; var ns = src.normals; var uv = src.uv; var tri = src.triangles;
            float xmin = float.MaxValue, xmax = float.MinValue; foreach (var v in vs) { xmin = Mathf.Min(xmin, v.x); xmax = Mathf.Max(xmax, v.x); }
            float len = xmax - xmin; float L = ob.size.y;
            double sy = 0, sz = 0; int sn = 0; foreach (var v in vs) { float t = (v.x - xmin) / len; if (t > 0.03f && t < 0.22f) { sy += v.y; sz += v.z; sn++; } }
            float cy = (float)(sy / Mathf.Max(1, sn)), cz = (float)(sz / Mathf.Max(1, sn));
            double ry = 0, rz = 0; int rn = 0; foreach (var v in vs) { float t = (v.x - xmin) / len; if (t > 0.25f && t < 0.31f) { float dy = v.y - cy, dz = v.z - cz; if (dy * dy + dz * dz > 0.04f * 0.04f) { ry += dy; rz += dz; rn++; } } }
            var reelG = new Vector3(-(float)ry, 0, (float)rz);
            var tgt = new Vector3(RodReelDirXZ.x, 0, RodReelDirXZ.y);
            var q = Quaternion.Euler(0, RodModelSpin, 0) * (reelG.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(reelG.normalized, tgt.normalized) : Quaternion.identity);
            float s = RodModelScale * (L / 1.874f);
            var chain = new List<KeyValuePair<int, float>>();
            for (int i = 0; i < bones.Length; i++) { if (bones[i] == null) continue; var nm = bones[i].name; if (!nm.StartsWith("Bone") || nm.EndsWith("_end")) continue; var head = bp[i].inverse.MultiplyPoint3x4(Vector3.zero); chain.Add(new KeyValuePair<int, float>(i, head.y)); }
            chain = chain.OrderBy(x => x.Value).ToList();
            // 고리를 관절 사이 가운데로: 관절(게임 y) -> 길이 비율
            var anc = new List<KeyValuePair<float, float>> { new KeyValuePair<float, float>(0.31f, 0.31f) };
            if (RodAlignGuides && chain.Count >= 3)
            {
                var jt = chain.Select(x => (x.Value - RodBaseY) / L).ToList(); // 관절 위치(비율)
                var gmids = new List<float>(); for (int k = 1; k + 1 < jt.Count; k++) gmids.Add((jt[k] + jt[k + 1]) * 0.5f);
                foreach (var g in RodGuideT)
                {
                    float best = g, bd = 1f; foreach (var m0 in gmids) if (Mathf.Abs(m0 - g) < bd && m0 > anc[anc.Count - 1].Value + 0.04f) { bd = Mathf.Abs(m0 - g); best = m0; }
                    if (bd < 0.12f) anc.Add(new KeyValuePair<float, float>(g, best));
                }
            }
            anc.Add(new KeyValuePair<float, float>(1f, 1f));
            float rigidT = RodRigid / L;
            // 뼈별 무게 꼭짓점: 뿌리 뼈는 첫 마디까지 고정, 그 뒤 뼈 k는 자기 구간 가운데, 마지막 뼈는 끝까지
            var mids = new float[chain.Count];
            for (int k = 0; k < chain.Count; k++) mids[k] = k == 0 ? (chain.Count > 1 ? chain[1].Value : 0f) : (k + 1 < chain.Count ? (chain[k].Value + chain[k + 1].Value) * 0.5f : (chain[k].Value + RodBaseY + L) * 0.5f);
            var nv = new Vector3[vs.Length]; var nn = new Vector3[vs.Length]; var bw = new BoneWeight[vs.Length];
            for (int i = 0; i < vs.Length; i++)
            {
                var v = vs[i]; float t0 = (v.x - xmin) / len; float t = t0 > 0.31f ? WarpT(t0, anc, rigidT) : t0;
                // 릴(손잡이 반지름 밖, 길이 비율 0.235~0.33)은 단면과 같은 비율로 길이도 줄여 둥근 원판 유지 (rodR2)
                float dy0 = v.y - cy, dz0 = v.z - cz; float rad0 = Mathf.Sqrt(dy0 * dy0 + dz0 * dz0);
                float rf = (t0 > 0.235f && t0 < 0.33f) ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.027f, 0.034f, rad0)) : 0f;
                if (rf > 0f) { float tr = RodReelT + (t0 - RodReelT) * len * s / L; t = Mathf.Lerp(t, tr, rf); }
                float gy = RodBaseY + t * L;
                var c = q * new Vector3(-dy0 * s, 0, dz0 * s);
                nv[i] = new Vector3(RodAxisXZ.x + c.x, gy, RodAxisXZ.y + c.z);
                if (ns.Length == vs.Length) { var n0 = ns[i]; nn[i] = q * new Vector3(-n0.y, n0.x, n0.z); }
                // 휨 가중치: 마디 사이 가운데를 꼭짓점으로 한 삼각 가중치로 뼈 둘씩 이어 섞음 -> 마디에서 꺾이지 않고 부드럽게 휨 (rodM4)
                // 첫 마디(Bone.001) 아래 손잡이·릴은 뿌리 뼈에 고정, 고리는 고리 중심 높이로 계산해 통째로 움직임
                float wy = gy;
                for (int ai = 1; ai + 1 < anc.Count; ai++) if (t0 > 0.31f && Mathf.Abs(t0 - anc[ai].Key) <= rigidT) { wy = RodBaseY + anc[ai].Value * L; break; }
                var w = new BoneWeight();
                if (chain.Count == 0) { w.boneIndex0 = 0; w.weight0 = 1; }
                else if (chain.Count == 1 || wy <= mids[0]) { w.boneIndex0 = chain[0].Key; w.weight0 = 1; }
                else if (wy >= mids[mids.Length - 1]) { w.boneIndex0 = chain[chain.Count - 1].Key; w.weight0 = 1; }
                else
                {
                    int k = 0; while (k + 1 < mids.Length && wy >= mids[k + 1]) k++;
                    float f = Mathf.Clamp01((wy - mids[k]) / Mathf.Max(1e-4f, mids[k + 1] - mids[k]));
                    w.boneIndex0 = chain[k].Key; w.weight0 = 1 - f; w.boneIndex1 = chain[k + 1].Key; w.weight1 = f;
                }
                bw[i] = w;
            }
            var m = new Mesh { name = "RMF_DiamondRodMesh" }; if (nv.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = nv; m.uv = uv; if (ns.Length == vs.Length) m.normals = nn; m.triangles = tri; if (ns.Length != vs.Length) m.RecalculateNormals();
            m.boneWeights = bw; m.bindposes = bp; m.RecalculateBounds(); Main.created.Add(m);
            Debug.Log("[RaftMoreFoods] 다이아 모델 맞춤(" + sk.name + "): 길이 " + len.ToString("F3") + "->" + L.ToString("F3") + " 단면배율 " + s.ToString("F3") + " 돌림 " + RodModelSpin + " 고리->" + string.Join(",", anc.Select(x => x.Key.ToString("F3") + ">" + x.Value.ToString("F3"))) + " 뼈 " + string.Join(",", chain.Select(x => bones[x.Key].name + "@" + x.Value.ToString("F2"))));
            return m;
        }
        // 둘레를 고르게 둘러야 하는 띠(금 고리·검은 띠): 시안을 보고 칠한 앞면(릴 원판 쪽, 법선 -z)의 높이별 색을 읽어 둘레 전체를 같은 색으로 다시 칠함 (rodB1)
        public static List<Vector2> RodBandZones = new List<Vector2> { new Vector2(0.303f, 0.342f), new Vector2(0.208f, 0.240f) };
        public static bool RodBandOn = true; public static float RodBandFront = 0.6f;
        static void RepairRodBands(Texture2D nt, Models.GlbModel glb, bool dumpOnly)
        {
            var vs = glb.mesh.vertices; var uv = glb.mesh.uv; var tri = glb.mesh.triangles;
            float xmin = float.MaxValue, xmax = float.MinValue; foreach (var v in vs) { xmin = Mathf.Min(xmin, v.x); xmax = Mathf.Max(xmax, v.x); } float len = xmax - xmin;
            double sy = 0, sz = 0; int sn = 0; foreach (var v in vs) { float t = (v.x - xmin) / len; if (t > 0.03f && t < 0.22f) { sy += v.y; sz += v.z; sn++; } } float cy = (float)(sy / Mathf.Max(1, sn)), cz = (float)(sz / Mathf.Max(1, sn));
            int w = nt.width, h = nt.height; var px = nt.GetPixels32();
            const float lo = 0.15f, hi = 0.45f; const int NB = 600; // 0.0005 간격
            var acc = new Vector4[3, NB]; var cnt = new int[3, NB]; // 0 앞(-z), 1 옆(+y), 2 옆(-y)
            var paint = new List<int>(); var paintT = new List<float>();
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                Vector3 v0 = vs[tri[i]], v1 = vs[tri[i + 1]], v2 = vs[tri[i + 2]];
                float t0 = (v0.x - xmin) / len, t1 = (v1.x - xmin) / len, t2 = (v2.x - xmin) / len;
                float tmin = Mathf.Min(t0, Mathf.Min(t1, t2)), tmax = Mathf.Max(t0, Mathf.Max(t1, t2)); if (tmax < lo || tmin > hi) continue;
                // 손잡이·몸통 표면만(릴 몸체 제외): 세 점 모두 축에서 0.034 안
                bool onRod = true; foreach (var vv in new[] { v0, v1, v2 }) { float dy = vv.y - cy, dz = vv.z - cz; if (dy * dy + dz * dz > 0.034f * 0.034f) onRod = false; } if (!onRod) continue;
                var cen = (v0 + v1 + v2) / 3f; float ry = cen.y - cy, rz = cen.z - cz; float rr = Mathf.Sqrt(ry * ry + rz * rz) + 1e-6f;
                int side = rz / rr < -RodBandFront ? 0 : (ry / rr > RodBandFront ? 1 : (ry / rr < -RodBandFront ? 2 : -1));
                bool inZone = false; if (pass == 1 && RodBandOn) foreach (var zz in RodBandZones) if (tmin >= zz.x && tmax <= zz.y) inZone = true;
                if (pass == 0 && side < 0) continue; if (pass == 1 && !inZone) continue;
                Vector2 p0 = uv[tri[i]], p1 = uv[tri[i + 1]], p2 = uv[tri[i + 2]];
                int x0 = Mathf.Clamp((int)(Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) * w) - 1, 0, w - 1), x1 = Mathf.Clamp((int)(Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) * w) + 1, 0, w - 1);
                int y0 = Mathf.Clamp((int)(Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y)) * h) - 1, 0, h - 1), y1 = Mathf.Clamp((int)(Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)) * h) + 1, 0, h - 1);
                if ((x1 - x0) * (y1 - y0) > 40000) continue;
                float d = (p1.y - p2.y) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.y - p2.y); if (Mathf.Abs(d) < 1e-12f) continue;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float qx = (x + 0.5f) / w, qy = (y + 0.5f) / h;
                    float l1 = ((p1.y - p2.y) * (qx - p2.x) + (p2.x - p1.x) * (qy - p2.y)) / d, l2 = ((p2.y - p0.y) * (qx - p2.x) + (p0.x - p2.x) * (qy - p2.y)) / d, l3 = 1 - l1 - l2;
                    if (l1 < -0.02f || l2 < -0.02f || l3 < -0.02f) continue;
                    float tt = l1 * t0 + l2 * t1 + l3 * t2; int b = Mathf.Clamp((int)((tt - lo) / (hi - lo) * NB), 0, NB - 1);
                    if (pass == 0) { var c = px[y * w + x]; acc[side, b] += new Vector4(c.r, c.g, c.b, c.a); cnt[side, b]++; }
                    else { paint.Add(y * w + x); paintT.Add(tt); }
                }
            }
            // 높이별 색 띠 그림 저장(앞/옆/옆)
            var prof = new Color32[3, NB];
            for (int sd = 0; sd < 3; sd++) { Vector4 last = new Vector4(128, 128, 128, 255); for (int b = 0; b < NB; b++) { if (cnt[sd, b] > 0) last = acc[sd, b] / cnt[sd, b]; prof[sd, b] = new Color32((byte)last.x, (byte)last.y, (byte)last.z, 255); } }
            try
            {
                var img = new Texture2D(NB, 90, TextureFormat.RGBA32, false);
                for (int sd = 0; sd < 3; sd++) for (int b = 0; b < NB; b++) for (int yy = 0; yy < 28; yy++) img.SetPixel(b, (2 - sd) * 30 + yy, prof[sd, b]);
                foreach (var zz in RodBandZones) for (int yy = 0; yy < 90; yy++) { int bx = (int)((zz.x - lo) / (hi - lo) * NB), by = (int)((zz.y - lo) / (hi - lo) * NB); if (bx >= 0 && bx < NB) img.SetPixel(bx, yy, Color.green); if (by >= 0 && by < NB) img.SetPixel(by, yy, Color.green); }
                img.Apply(); var dir = System.IO.Path.Combine(Application.persistentDataPath, "RMF_shots"); System.IO.Directory.CreateDirectory(dir); System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "rod_profile.png"), img.EncodeToPNG()); Object.Destroy(img);
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 띠 그림 저장 실패: " + e.Message); }
            if (dumpOnly || !RodBandOn) return;
            for (int k = 0; k < paint.Count; k++) { int b = Mathf.Clamp((int)((paintT[k] - lo) / (hi - lo) * NB), 0, NB - 1); var c = prof[0, b]; c.a = px[paint[k]].a; px[paint[k]] = c; }
            nt.SetPixels32(px); nt.Apply();
            Debug.Log("[RaftMoreFoods] 다이아 띠 다시 칠함 " + paint.Count + "점, 구간 " + string.Join(",", RodBandZones.Select(z => z.x.ToString("F3") + "~" + z.y.ToString("F3"))));
        }
        // 몸통 색 바꾸기: 몸통(길이 31% 위) 삼각형의 질감 영역에서 분홍·보라 기운이 있는 곳만 바꿈. 금색(노랑)·흰 반짝임은 그대로
        static Texture2D TintRodTex(Models.GlbModel glb)
        {
            if (glb.tex == null) return glb.tex; if (RodTint == 0 && !RodBandOn) return glb.tex;
            var src = glb.tex; var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32); Graphics.Blit(src, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
            var nt = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true); nt.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); nt.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            RepairRodBands(nt, glb, false); if (RodTint == 0) { nt.name = "RMF_DiamondRodBand"; Main.created.Add(nt); return nt; }
            int w = nt.width, h = nt.height; var mask = new bool[w * h];
            var vs = glb.mesh.vertices; var uv = glb.mesh.uv; var tri = glb.mesh.triangles; float xmin = float.MaxValue, xmax = float.MinValue; foreach (var v in vs) { xmin = Mathf.Min(xmin, v.x); xmax = Mathf.Max(xmax, v.x); } float len = xmax - xmin;
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                float tm = Mathf.Min((vs[tri[i]].x - xmin), Mathf.Min(vs[tri[i + 1]].x - xmin, vs[tri[i + 2]].x - xmin)) / len; if (tm < 0.315f) continue;
                Vector2 p0 = uv[tri[i]], p1 = uv[tri[i + 1]], p2 = uv[tri[i + 2]];
                int x0 = Mathf.Clamp((int)(Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) * w) - 1, 0, w - 1), x1 = Mathf.Clamp((int)(Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) * w) + 1, 0, w - 1);
                int y0 = Mathf.Clamp((int)(Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y)) * h) - 1, 0, h - 1), y1 = Mathf.Clamp((int)(Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)) * h) + 1, 0, h - 1);
                if ((x1 - x0) * (y1 - y0) > 40000) continue; // 큰 삼각형은 건너뜀(보통 없음)
                float d = (p1.y - p2.y) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.y - p2.y); if (Mathf.Abs(d) < 1e-12f) continue;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float px = (x + 0.5f) / w, py = (y + 0.5f) / h;
                    float l1 = ((p1.y - p2.y) * (px - p2.x) + (p2.x - p1.x) * (py - p2.y)) / d, l2 = ((p2.y - p0.y) * (px - p2.x) + (p0.x - p2.x) * (py - p2.y)) / d, l3 = 1 - l1 - l2;
                    if (l1 >= -0.05f && l2 >= -0.05f && l3 >= -0.05f) mask[y * w + x] = true;
                }
            }
            var px0 = nt.GetPixels32(); var target = RodTint == 1 ? new Color(0.62f, 0.04f, 0.14f) : new Color(0.55f, 0.02f, 0.03f); int changed = 0;
            for (int i = 0; i < px0.Length; i++)
            {
                if (!mask[i]) continue; var c = (Color)px0[i]; float H, Sa, V; Color.RGBToHSV(c, out H, out Sa, out V);
                // 분홍~보라~빨강(색상 0.7~1, 0~0.03) 기운만
                bool pinkish = (H > 0.7f || H < 0.03f) && Sa > 0.08f; if (!pinkish) continue;
                float k = Mathf.Clamp01((Sa - 0.08f) / 0.6f); // 진할수록 목표색에 가깝게
                var tc = target * (0.55f + V * 0.75f); tc.a = c.a;
                var white = new Color(V, V, Mathf.Min(1f, V * 1.03f), c.a);
                px0[i] = Color.Lerp(white, tc, Mathf.Pow(k, 0.8f)); changed++;
            }
            nt.SetPixels32(px0); nt.Apply(); nt.name = "RMF_DiamondRodTint" + RodTint; Main.created.Add(nt);
            Debug.Log("[RaftMoreFoods] 다이아 몸통 색 " + RodTint + " 바꾼 점 " + changed);
            return nt;
        }
        // 낚싯대 재질 다듬기 (rodC1): Meshy 그림은 1cm에 약 27픽셀로 해상도는 충분하지만, 금색 위 초록 얼룩·밋밋한 재질 때문에 흐려 보임.
        // 1) 금색 얼룩 정리 + 살짝 선명하게 2) 부위별 금속·광택 지도(금=금속, 빨강·분홍=광택 칠, 흰색=크롬, 검정=반광) 3) 무늬 밝기로 요철 지도 4) 비스듬한 각도 필터
        // 금속이 된 금이 배 주변 반사(갱신될 때마다 바뀜)를 받아 1초쯤마다 밝기가 출렁였음(밝기 91.9~102.4) -> 고정 반사(RmfRodProbe)를 씌움. 확인 전까지 기본 끔
        public static bool RodClean = true; public static float RodSharpen = 0.5f, RodBump = 2.5f, RodProbeI = 1f;
        static void CleanRodMaterial(Material m, Material orig)
        {
            var src = m.mainTexture as Texture2D; if (src == null) return;
            Color32[] px; try { px = src.GetPixels32(); } catch { var rc = ReadableCopy(src); px = rc.GetPixels32(); Object.Destroy(rc); }
            int w = src.width, h = src.height, n = px.Length; var mg = new Color32[n]; var lum = new float[n]; var fr = new float[n * 3];
            int olive = 0, gold = 0;
            for (int i = 0; i < n; i++)
            {
                Color c = px[i]; float H, Sa, V; Color.RGBToHSV(c, out H, out Sa, out V); byte met, sm;
                if (H > 0.17f && H < 0.33f && Sa > 0.2f && V > 0.12f && V < 0.75f) { H = 0.115f; Sa = Mathf.Max(Sa, 0.6f); V = Mathf.Min(1f, V * 1.2f); olive++; } // 초록빛 얼룩 -> 금
                bool isGold = H >= 0.06f && H <= 0.2f && Sa > 0.3f && V > 0.25f;
                if (isGold) { H = Mathf.Lerp(H, 0.118f, 0.6f); Sa = Mathf.Clamp(Sa * 1.05f, 0f, 0.9f); met = 240; sm = 195; gold++; }
                else if (Sa > 0.3f && (H > 0.83f || H < 0.05f)) { met = 30; sm = 215; }   // 빨강·분홍 칠
                else if (V < 0.22f) { met = 50; sm = 165; }                               // 검정 띠
                else if (Sa < 0.15f && V > 0.6f) { met = 200; sm = 225; }                 // 흰·은 (릴 줄, 보석 받침)
                else { met = 20; sm = 120; }
                var nc = Color.HSVToRGB(H, Sa, V); fr[i * 3] = nc.r; fr[i * 3 + 1] = nc.g; fr[i * 3 + 2] = nc.b; lum[i] = nc.r * 0.3f + nc.g * 0.59f + nc.b * 0.11f;
                mg[i] = new Color32(met, met, met, sm);
            }
            // 선명하게(3x3 평균과의 차이를 더함) + 요철 지도(밝기 기울기)
            var outp = new Color32[n]; var nm = new Color32[n];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = y * w + x; int xl = x > 0 ? i - 1 : i, xr = x < w - 1 ? i + 1 : i, yd = y > 0 ? i - w : i, yu = y < h - 1 ? i + w : i;
                for (int ch = 0; ch < 3; ch++)
                {
                    float c0 = fr[i * 3 + ch], bl = (c0 * 4f + fr[xl * 3 + ch] + fr[xr * 3 + ch] + fr[yd * 3 + ch] + fr[yu * 3 + ch]) / 8f;
                    float v = Mathf.Clamp01(c0 + RodSharpen * (c0 - bl)); if (ch == 0) outp[i].r = (byte)(v * 255f); else if (ch == 1) outp[i].g = (byte)(v * 255f); else outp[i].b = (byte)(v * 255f);
                }
                outp[i].a = px[i].a;
                float dx = (lum[xr] - lum[xl]) * RodBump, dy = (lum[yu] - lum[yd]) * RodBump; var nv = new Vector3(-dx, -dy, 1f).normalized;
                nm[i] = new Color32((byte)((nv.x * 0.5f + 0.5f) * 255f), (byte)((nv.y * 0.5f + 0.5f) * 255f), (byte)((nv.z * 0.5f + 0.5f) * 255f), 255);
            }
            var ct = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "RMF_DiamondRodClean", anisoLevel = 16, filterMode = FilterMode.Trilinear, mipMapBias = -0.3f, wrapMode = src.wrapMode }; ct.SetPixels32(outp); ct.Apply(true);
            var mt = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "RMF_DiamondRodMetal", anisoLevel = 16, filterMode = FilterMode.Trilinear, wrapMode = src.wrapMode }; mt.SetPixels32(mg); mt.Apply(true);
            var bt = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "RMF_DiamondRodBump", anisoLevel = 16, filterMode = FilterMode.Trilinear, wrapMode = src.wrapMode }; bt.SetPixels32(nm); bt.Apply(true);
            m.mainTexture = ct;
            if (m.HasProperty("_MetallicGlossMap")) { m.SetTexture("_MetallicGlossMap", mt); m.EnableKeyword("_METALLICGLOSSMAP"); if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1f); if (m.HasProperty("_SmoothnessTextureChannel")) m.SetFloat("_SmoothnessTextureChannel", 0f); }
            if (m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", bt); m.EnableKeyword("_NORMALMAP"); if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f); }
            Main.created.Add(ct); Main.created.Add(mt); Main.created.Add(bt);
            Debug.Log("[RaftMoreFoods] 낚싯대 재질 다듬음 " + w + "x" + h + " 금=" + gold + " 초록얼룩=" + olive + " 선명=" + RodSharpen + " 요철=" + RodBump + " 원래키워드=" + (orig != null ? string.Join(",", orig.shaderKeywords) : "-"));
        }
        static bool DiamondModel(GameObject o)
        {
            var glb = Models.LoadGlb("diamondrod"); if (glb == null || glb.mesh == null) return false;
            bool done = false;
            foreach (var sk in o.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (sk.sharedMesh == null) continue; var ob = sk.sharedMesh.bounds; if (ob.size.y < 1.2f) continue;
                var bones = sk.bones; if (bones == null || bones.Length == 0) continue;
                Matrix4x4[] bp = null; try { bp = sk.sharedMesh.bindposes; } catch { }
                if (bp == null || bp.Length != bones.Length) { bp = new Matrix4x4[bones.Length]; for (int i = 0; i < bones.Length; i++) bp[i] = bones[i] != null ? bones[i].worldToLocalMatrix * sk.transform.localToWorldMatrix : Matrix4x4.identity; }
                if (sk.sharedMesh.name.StartsWith("RMF_DiamondRodMesh")) ob = new Bounds(new Vector3(0, 0.928f, 0), new Vector3(0.021f, 1.874f, 0.057f)); // 다시 만들 때는 원래 크기 기준
                string key = string.Join("|", bp.Select(x => x.m03.ToString("F3") + "," + x.m13.ToString("F3") + "," + x.m23.ToString("F3") + "," + x.m00.ToString("F2") + "," + x.m11.ToString("F2"))) + "#" + ob.size.y.ToString("F3");
                Mesh mesh; if (!rodModelMeshes.TryGetValue(key, out mesh) || mesh == null) { mesh = BuildRodMesh(glb, sk, bp, ob); rodModelMeshes[key] = mesh; }
                if (rodModelMat == null || rodTintDone != RodTint)
                {
                    rodModelMat = new Material(sk.sharedMaterial) { name = "RMF_DiamondRodMat", color = Color.white, mainTexture = TintRodTex(glb) }; rodTintDone = RodTint;
                    foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" }) if (rodModelMat.HasProperty(p)) rodModelMat.SetTexture(p, null);
                    rodModelMat.DisableKeyword("_NORMALMAP"); rodModelMat.DisableKeyword("_METALLICGLOSSMAP"); rodModelMat.DisableKeyword("_EMISSION");
                    if (rodModelMat.HasProperty("_Glossiness")) rodModelMat.SetFloat("_Glossiness", 0.55f); if (rodModelMat.HasProperty("_Metallic")) rodModelMat.SetFloat("_Metallic", 0.1f);
                    if (RodClean) { try { CleanRodMaterial(rodModelMat, sk.sharedMaterial); } catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 낚싯대 재질 다듬기 실패: " + e.Message); } }
                    Main.created.Add(rodModelMat);
                }
                sk.sharedMesh = mesh; sk.sharedMaterials = new[] { rodModelMat };
                sk.updateWhenOffscreen = true; sk.enabled = true; if (sk.GetComponent<RmfKeepOn>() == null) sk.gameObject.AddComponent<RmfKeepOn>().r = sk;
                { var rp = sk.GetComponent<RmfRodProbe>(); if (RodClean) { if (rp == null) rp = sk.gameObject.AddComponent<RmfRodProbe>(); rp.Init(sk); } else if (rp != null) rp.Off(); }
                if (sk.GetComponent<RmfRodBend>() == null) sk.gameObject.AddComponent<RmfRodBend>().Init(sk, bp);
                Debug.Log("[RaftMoreFoods] 다이아 모델 붙임 " + o.name + "/" + sk.name + " 층=" + LayerMask.LayerToName(sk.gameObject.layer) + " 뿌리뼈=" + (sk.rootBone != null ? sk.rootBone.name : "-") + " 크기=" + sk.transform.lossyScale.ToString("F2") + " 원래경계=" + ob.size.ToString("F3") + " 메시종류=" + rodModelMeshes.Count);
                done = true;
            }
            return done;
        }
        // 전설의 낚싯대 기본 미끼: 물고기는 반짝이는 금속 금, 바늘은 검은 크롬 (lureB)
        // 미끼 모델을 붙어 있는 조각별로 나눠 가장 큰 조각 = 물고기, 나머지 = 바늘·고리. 각 조각이 쓰는 그림 영역을 따로 칠함
        // 미끼 물고기 눈·아가미 (원래 그림 1024 기준, 위에서부터). 앞면 머리 오른쪽, 뒷면 머리 왼쪽 (lureF)
        public static bool LureInk = true; public static float InkEyeR = 7f, InkGillR = 34f, InkThick = 3.2f, InkGillSpan = 52f;
        static readonly Vector2[] InkEyes = { new Vector2(552f, 123f), new Vector2(632f, 395f) }; static readonly float[] InkDir = { 1f, -1f };
        public static float FishInk(float sx, float sy)
        {
            if (!LureInk) return 0f; float best = 0f;
            for (int k = 0; k < 2; k++)
            {
                var e = InkEyes[k]; float dir = InkDir[k];
                float de = Mathf.Sqrt((sx - e.x) * (sx - e.x) + (sy - e.y) * (sy - e.y));
                best = Mathf.Max(best, Mathf.Clamp01(InkEyeR + 0.7f - de));
                float cx = e.x + dir * 10f, cy = e.y + 8f; float dx = sx - cx, dy = sy - cy; float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, -dir * dx) * Mathf.Rad2Deg;
                if (Mathf.Abs(ang) <= InkGillSpan)
                {
                    float taper = 1f - Mathf.Pow(Mathf.Abs(ang) / InkGillSpan, 3f);
                    float half = InkThick * 0.5f * (0.35f + 0.65f * taper);
                    best = Mathf.Max(best, Mathf.Clamp01(half + 0.7f - Mathf.Abs(r - InkGillR)));
                }
            }
            return best;
        }
        public static int LureFishComp = -1; public static Bounds LureFishBounds; public static bool LureStandard = true; public static int LureDebug = 0; public static bool LureBox = true; public static float LureBoxSize = 0.22f; /* 비늘 요철은 와플처럼 보여 끔(lureE) */ public static float LureScales = 0f, LureScaleR = 3.5f, LureKey = 2.5f; public static float LureDome = 0.7f; /* 물고기 옆면 볼록 요철(lureH): 모델이 각져 면마다 반사가 한 색이라 무광처럼 보임 -> 옆면을 둥글게 보이게 */ public static float LureMetal = 1f, LureSmooth = 0.86f, LureEmis = 0f, LureEnv = 0.6f, HookAlb = 0.10f, HookMetal = 1f, HookSmooth = 0.95f; public static Color LureGold = new Color(0.90f, 0.66f, 0.26f);
        static List<int>[] LureComps(Mesh mesh, out int fish)
        {
            var vs = mesh.vertices; var tri = mesh.triangles; int n = vs.Length; var par = new int[n]; for (int i = 0; i < n; i++) par[i] = i;
            System.Func<int, int> find = null; find = x => { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; };
            System.Action<int, int> uni = (x, y) => { x = find(x); y = find(y); if (x != y) par[x] = y; };
            var weld = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++) { var k = new Vector3Int(Mathf.RoundToInt(vs[i].x * 20000), Mathf.RoundToInt(vs[i].y * 20000), Mathf.RoundToInt(vs[i].z * 20000)); int o; if (weld.TryGetValue(k, out o)) uni(i, o); else weld[k] = i; }
            for (int i = 0; i + 2 < tri.Length; i += 3) { uni(tri[i], tri[i + 1]); uni(tri[i], tri[i + 2]); }
            var map = new Dictionary<int, int>(); var comps = new List<List<int>>(); var area = new List<float>();
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                int r = find(tri[i]); int c; if (!map.TryGetValue(r, out c)) { c = comps.Count; map[r] = c; comps.Add(new List<int>()); area.Add(0); }
                comps[c].Add(i); area[c] += Vector3.Cross(vs[tri[i + 1]] - vs[tri[i]], vs[tri[i + 2]] - vs[tri[i]]).magnitude * 0.5f;
            }
            fish = 0; for (int c = 1; c < comps.Count; c++) if (area[c] > area[fish]) fish = c;
            var sb = new System.Text.StringBuilder(); for (int c = 0; c < comps.Count; c++) { var bb = new Bounds(vs[tri[comps[c][0]]], Vector3.zero); foreach (var t0 in comps[c]) for (int q = 0; q < 3; q++) bb.Encapsulate(vs[tri[t0 + q]]); if (c == fish) LureFishBounds = bb; sb.Append(c + ":" + comps[c].Count + "삼각 넓이" + area[c].ToString("F4") + " 중심" + bb.center.ToString("F3") + " 크기" + bb.size.ToString("F3") + " | "); }
            Debug.Log("[RaftMoreFoods] 미끼 조각 " + comps.Count + "개, 물고기=" + fish + " : " + sb);
            return comps.ToArray();
        }
        static void RasterTris(Mesh mesh, List<int> tris, int w, int h, System.Action<int> put)
        {
            var uv = mesh.uv; var tri = mesh.triangles;
            foreach (var i in tris)
            {
                Vector2 p0 = uv[tri[i]], p1 = uv[tri[i + 1]], p2 = uv[tri[i + 2]];
                p0 = new Vector2(Mathf.Repeat(p0.x, 1f), Mathf.Repeat(p0.y, 1f)); p1 = new Vector2(Mathf.Repeat(p1.x, 1f), Mathf.Repeat(p1.y, 1f)); p2 = new Vector2(Mathf.Repeat(p2.x, 1f), Mathf.Repeat(p2.y, 1f));
                int x0 = Mathf.Clamp((int)(Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) * w) - 2, 0, w - 1), x1 = Mathf.Clamp((int)(Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) * w) + 2, 0, w - 1);
                int y0 = Mathf.Clamp((int)(Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y)) * h) - 2, 0, h - 1), y1 = Mathf.Clamp((int)(Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)) * h) + 2, 0, h - 1);
                if ((x1 - x0) * (y1 - y0) > 250000) continue;
                float d = (p1.y - p2.y) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.y - p2.y); if (Mathf.Abs(d) < 1e-12f) continue;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float qx = (x + 0.5f) / w, qy = (y + 0.5f) / h;
                    float l1 = ((p1.y - p2.y) * (qx - p2.x) + (p2.x - p1.x) * (qy - p2.y)) / d, l2 = ((p2.y - p0.y) * (qx - p2.x) + (p0.x - p2.x) * (qy - p2.y)) / d, l3 = 1 - l1 - l2;
                    float e = -2.5f / Mathf.Max(w, h) / Mathf.Max(1e-4f, Mathf.Sqrt(Mathf.Abs(d))); // 경계 2~3칸 여유(번짐 방지)
                    if (l1 >= e && l2 >= e && l3 >= e) put(y * w + x);
                }
            }
        }
        public static Material MakeGoldLure(Material def, Mesh mesh)
        {
            var m = new Material(def) { name = "RMF_GoldLure" }; Texture2D src = null; string prop = null;
            foreach (var pn in new[] { "_MainTex", "_Diffuse", "_BaseMap", "_Albedo" }) if (def.HasProperty(pn) && def.GetTexture(pn) is Texture2D) { src = (Texture2D)def.GetTexture(pn); prop = pn; break; }
            if (src == null) { m.color = new Color(1f, 0.76f, 0.3f); created.Add(m); return m; }
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32); Graphics.Blit(src, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
            var nt = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true); nt.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); nt.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
            int w = nt.width, h = nt.height; var px = nt.GetPixels(); var mk = new Color[w * h]; for (int i = 0; i < mk.Length; i++) mk[i] = new Color(0.9f, 0f, 0f, 0.8f);
            var orig = (Color[])px.Clone();
            Color gold = LureGold, goldDk = new Color(0.62f, 0.38f, 0.08f), ruby = new Color(0.80f, 0.04f, 0.10f);
            int fish = -1, nFish = 0, nHook = 0;
            if (mesh != null && mesh.isReadable && mesh.uv != null && mesh.uv.Length == mesh.vertexCount)
            {
                var comps = LureComps(mesh, out fish); LureFishComp = fish;
                for (int c = 0; c < comps.Length; c++)
                {
                    bool isFish = c == fish;
                    RasterTris(mesh, comps[c], w, h, idx =>
                    {
                        var o = orig[idx]; float v = o.r * 0.3f + o.g * 0.59f + o.b * 0.11f;
                        if (isFish)
                        {
                            // 금속 금: 금속은 바탕색이 반사색이 되므로 밝고 진한 금색, 무늬는 명암으로만 살림. 아주 어두운 점(눈)은 루비
                            var g = Color.Lerp(goldDk, gold, Mathf.Clamp01(0.25f + v * 1.1f)); if (v < 0.1f) g = ruby; g.a = o.a; px[idx] = g;
                            mk[idx] = v < 0.1f ? new Color(0.2f, 0f, 0f, 0.9f) : new Color(LureMetal, 0f, 0f, LureSmooth); nFish++;
                        }
                        else
                        {
                            // 바늘: 검은 크롬(아주 어두운 바탕 + 강한 반사)
                            float k = Mathf.Lerp(0.018f, 0.07f, Mathf.Clamp01(v * 1.3f)); px[idx] = new Color(k, k, k * 1.1f, o.a);
                            mk[idx] = new Color(0.95f, 0f, 0f, 0.93f); nHook++;
                        }
                    });
                }
            }
            else
            {
                // 모델이 읽기 금지일 때: 원래 그림(Purifier2 1024)에서 물고기 무늬가 그려진 두 영역을 물고기로 봄 (위에서부터 잰 좌표)
                // 물고기 영역 = 무늬 없는 순금(눈만 검은 크롬), 그 밖의 무채색(바늘) = 검은 크롬
                var boxes = new[] { new RectInt(395, 70, 200, 112), new RectInt(592, 332, 192, 118) };
                for (int i = 0; i < px.Length; i++)
                {
                    var o = orig[i]; int x = i % w, yTop = (h - 1) - i / w; float sx = x * 1024f / w, sy = yTop * 1024f / h;
                    bool inFish = false; foreach (var bx in boxes) if (sx >= bx.x && sx < bx.x + bx.width && sy >= bx.y && sy < bx.y + bx.height) inFish = true;
                    float H, Sa, V; Color.RGBToHSV(o, out H, out Sa, out V);
                    if (inFish)
                    {
                        var g = gold * (0.94f + 0.06f * V); g.a = o.a; var gm = new Color(LureMetal, 0f, 0f, LureSmooth);
                        float ink = FishInk(sx, sy); // 눈·아가미 검은 선 (lureF)
                        if (ink > 0f) { var bk = new Color(0.02f, 0.02f, 0.022f, o.a); g = Color.Lerp(g, bk, ink); g.a = o.a; gm = Color.Lerp(gm, new Color(0f, 0f, 0f, 0.92f), ink); }
                        px[i] = g; mk[i] = gm; nFish++;
                    }
                    else
                    {
                        // 바늘: 원래 그림 오른쪽 아래 짙은 회색 영역(840~1024, 790~1024) 통째로 검정(그 안의 밝은 얼룩이 금가루로 보였음)
                        // 그 밖의 무채색도 검정, 색이 있는 곳(물고기 옆면 나무색)은 금
                        if (LureDebug > 0)
                        {
                            // 구역 찾기용: 128칸 구역마다 색(1 = 가로 번호, 2 = 세로 번호)
                            var pal = new[] { Color.red, new Color(1f, 0.5f, 0f), Color.yellow, Color.green, Color.cyan, Color.blue, Color.magenta, Color.white };
                            int cell = LureDebug == 1 ? Mathf.Clamp((int)(sx / 128), 0, 7) : Mathf.Clamp((int)(sy / 128), 0, 7);
                            var pc = pal[cell]; pc.a = o.a; px[i] = pc; mk[i] = new Color(0f, 0f, 0f, 0.3f); continue;
                        }
                        // 구역 찾기(lure_dbg.jpg) 결과: 바늘·고리는 원래 그림 왼쪽 위 검은 띠(가로 0~520, 세로 40~256). 맨 위 나무 띠(세로 0~40)는 물고기 옆면 -> 금
                        bool hookBox = (sx < 520 && sy >= 40 && sy < 256) || (sx >= 840 && sy >= 790);
                        if (hookBox || Sa < 0.2f) { float k = HookAlb * (0.85f + 0.3f * V); px[i] = new Color(k, k, k * 1.06f, o.a); mk[i] = new Color(HookMetal, 0f, 0f, HookSmooth); nHook++; }
                        else { var g = gold * (0.94f + 0.06f * V); g.a = o.a; px[i] = g; mk[i] = new Color(LureMetal, 0f, 0f, LureSmooth); }
                    }
                }
            }
            if (false)
            {
                // 모델을 못 읽으면 전체를 금으로
                for (int i = 0; i < px.Length; i++) { var o = orig[i]; float v = o.r * 0.3f + o.g * 0.59f + o.b * 0.11f; var g = Color.Lerp(goldDk, gold, Mathf.Clamp01(0.25f + v * 1.1f)); g.a = o.a; px[i] = g; mk[i] = new Color(1f, 0f, 0f, 0.86f); }
            }
            nt.SetPixels(px); nt.Apply(); nt.name = "RMF_GoldLureTex"; created.Add(nt); m.SetTexture(prop, nt);
            if (m.HasProperty("_MetallicRPaintMaskGSmoothnessA")) { var mt = new Texture2D(w, h, TextureFormat.RGBA32, true); mt.SetPixels(mk); mt.Apply(); mt.name = "RMF_GoldLureMask"; created.Add(mt); m.SetTexture("_MetallicRPaintMaskGSmoothnessA", mt); }
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 1f); if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.86f);
            // 게임 미끼 재질(BlockPaint)은 나뭇결 요철 그림이 있고 금속감 값이 약하게 먹어 플라스틱처럼 보임 -> 표준 재질로 바꿔 매끈한 순금 (lureC)
            var std = Shader.Find("Standard");
            if (std != null && LureStandard)
            {
                var sm = new Material(std) { name = "RMF_GoldLureStd", color = Color.white }; sm.mainTexture = nt;
                if (LureScales > 0f)
                {
                    // 비늘: 엇갈린 줄로 놓인 둥근 비늘(반지름 LureScaleR 칸), 각 비늘은 볼록한 돔 -> 높이 차로 법선 계산
                    var nm = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "RMF_GoldLureScales" }; var np = new Color[w * h]; var flat = new Color(0.5f, 0.5f, 1f, 1f);
                    var boxesN = new[] { new RectInt(395, 70, 200, 112), new RectInt(592, 332, 192, 118) }; float R = LureScaleR;
                    System.Func<float, float, float> hgt = (fx, fy) =>
                    {
                        // 줄 간격 R, 열 간격 R*1.6, 홀수 줄은 반 칸 밀림. 가장 가까운 비늘 중심(앞쪽 줄 우선)
                        float best = 0f; int row = Mathf.FloorToInt(fy / R);
                        for (int rr = row - 1; rr <= row + 1; rr++) { float off = (rr & 1) * R * 0.8f; int col = Mathf.FloorToInt((fx - off) / (R * 1.6f)); for (int cc = col - 1; cc <= col + 1; cc++) { float cx = off + cc * R * 1.6f + R * 0.8f, cy = rr * R + R * 0.5f; float dd = ((fx - cx) * (fx - cx) + (fy - cy) * (fy - cy)) / (R * R); if (dd < 1f) { float hh = Mathf.Sqrt(1f - dd) * (0.6f + 0.4f * (rr & 1)); if (hh > best) best = hh; } } }
                        return best;
                    };
                    for (int i = 0; i < np.Length; i++) np[i] = flat;
                    foreach (var bx in boxesN)
                        for (int yy = bx.y; yy < bx.y + bx.height; yy++) for (int xx = bx.x; xx < bx.x + bx.width; xx++)
                        {
                            int x = xx * w / 1024, yRow = (h - 1) - yy * h / 1024; if (x < 0 || x >= w || yRow < 0 || yRow >= h) continue;
                            float hx = hgt(xx + 1, yy) - hgt(xx - 1, yy), hy = hgt(xx, yy + 1) - hgt(xx, yy - 1);
                            var n = new Vector3(-hx * LureScales, hy * LureScales, 1f).normalized; // 그림 y는 아래로 -> 법선 y 뒤집음
                            np[yRow * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                        }
                    nm.SetPixels(np); nm.Apply(); created.Add(nm);
                    sm.SetTexture("_BumpMap", nm); sm.EnableKeyword("_NORMALMAP"); if (sm.HasProperty("_BumpScale")) sm.SetFloat("_BumpScale", 1f);
                }
                else if (LureDome > 0f)
                {
                    // 물고기 그림 두 영역(위에서부터 잰 1024 좌표)마다 가운데가 볼록한 베개 모양 높이 -> 법선. 가장자리로 갈수록 기울어 반사가 매끄럽게 흐름
                    var nm = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "RMF_GoldLureDome" }; var np = new Color[w * h]; var flat = new Color(0.5f, 0.5f, 1f, 1f);
                    for (int i = 0; i < np.Length; i++) np[i] = flat;
                    foreach (var bx in new[] { new RectInt(395, 70, 200, 112), new RectInt(592, 332, 192, 118) })
                        for (int yy = bx.y; yy < bx.y + bx.height; yy++) for (int xx = bx.x; xx < bx.x + bx.width; xx++)
                        {
                            int x = xx * w / 1024, yRow = (h - 1) - yy * h / 1024; if (x < 0 || x >= w || yRow < 0 || yRow >= h) continue;
                            float u = Mathf.Clamp((xx - (bx.x + bx.width * 0.5f)) / (bx.width * 0.5f), -1f, 1f), v = Mathf.Clamp((yy - (bx.y + bx.height * 0.5f)) / (bx.height * 0.5f), -1f, 1f);
                            var n = new Vector3(u * LureDome, -v * LureDome, 1f).normalized; // 높이 1-u²-v²의 기울기, 그림 y는 아래로 -> y 뒤집음
                            np[yRow * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                        }
                    nm.SetPixels(np); nm.Apply(); created.Add(nm);
                    sm.SetTexture("_BumpMap", nm); sm.EnableKeyword("_NORMALMAP"); if (sm.HasProperty("_BumpScale")) sm.SetFloat("_BumpScale", 1f);
                }
                var mt2 = new Texture2D(w, h, TextureFormat.RGBA32, true); mt2.SetPixels(mk); mt2.Apply(); mt2.name = "RMF_GoldLureMetal"; created.Add(mt2);
                sm.SetTexture("_MetallicGlossMap", mt2); sm.EnableKeyword("_METALLICGLOSSMAP"); if (sm.HasProperty("_GlossMapScale")) sm.SetFloat("_GlossMapScale", 1f); if (sm.HasProperty("_SmoothnessTextureChannel")) sm.SetFloat("_SmoothnessTextureChannel", 0f);
                if (LureEmis > 0f) { sm.EnableKeyword("_EMISSION"); sm.SetTexture("_EmissionMap", nt); sm.SetColor("_EmissionColor", new Color(LureEmis, LureEmis, LureEmis)); sm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                created.Add(sm); Debug.Log("[RaftMoreFoods] 황금 루어 표준 재질 사용 금속 " + LureMetal + " 매끈 " + LureSmooth + " 방출 " + LureEmis + " 색 " + LureGold); m = sm;
            }
            else if (m.HasProperty("_Normal")) { var fl = new Texture2D(4, 4, TextureFormat.RGBA32, false); var fc = new Color[16]; for (int i = 0; i < 16; i++) fc[i] = new Color(0.5f, 0.5f, 1f, 0.5f); fl.SetPixels(fc); fl.Apply(); created.Add(fl); m.SetTexture("_Normal", fl); }
            created.Add(m); Debug.Log("[RaftMoreFoods] 황금 루어 만듦: 질감 " + w + "x" + h + " 속성 " + prop + " 물고기 점 " + nFish + " 바늘 점 " + nHook + " 모델읽기=" + (mesh != null && mesh.isReadable));
            return m;
        }
        public static void DiamondTint(GameObject o)
        {
            if (o == null) return;
            if (UseRodModel) { try { if (DiamondModel(o)) return; } catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 다이아 모델 실패, 색칠 방식으로: " + e); } }
            foreach (var r in o.GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer || r is ParticleSystemRenderer || r is TrailRenderer) continue;
                if (r.name.StartsWith("RMF_Crystal")) continue;
                Mesh mesh = null; var sk = r as SkinnedMeshRenderer; if (sk != null) mesh = sk.sharedMesh; else { var mf0 = r.GetComponent<MeshFilter>(); if (mf0 != null) mesh = mf0.sharedMesh; }
                if (mesh == null) continue;
                var b = mesh.bounds; float lng = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)); float thn = Mathf.Min(b.size.x, Mathf.Min(b.size.y, b.size.z));
                Debug.Log("[RaftMoreFoods] 다이아 검사 " + r.name + " 크기=" + b.size.ToString("F3") + " 휨=" + (sk != null));
                if (!(lng > 1.2f && lng > thn * 15f)) continue; // 낚싯대 본체만 (찌·바늘·릴은 그대로)
                try { RodShaft(r, mesh); } catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 다이아 몸통 색 실패: " + e.Message); }
                try { RodCrystals(r, b); } catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 다이아 원석 실패: " + e.Message); }
            }
        }
        static void RodShaft(Renderer r, Mesh mesh)
        {
            var mat0 = r.sharedMaterial; var tex0 = mat0 != null ? mat0.mainTexture as Texture2D : null;
            if (tex0 == null) { Debug.Log("[RaftMoreFoods] 다이아: 질감 없음"); return; }
            Texture2D nt;
            if (!rodTexCache.TryGetValue(mesh.name, out nt) || nt == null)
            {
                var rt = RenderTexture.GetTemporary(tex0.width, tex0.height, 0, RenderTextureFormat.ARGB32); Graphics.Blit(tex0, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
                nt = new Texture2D(tex0.width, tex0.height, TextureFormat.RGBA32, true); nt.ReadPixels(new Rect(0, 0, tex0.width, tex0.height), 0, 0); nt.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                var px = nt.GetPixels32(); int w = nt.width, hh = nt.height; const int N = 64; int painted = 0; var ep = new Color32[px.Length]; for (int q = 0; q < ep.Length; q++) ep[q] = new Color32(0, 0, 0, 255);
                for (int y = 0; y < hh; y++)
                {
                    int gy = Mathf.Min(N - 1, y * N / hh);
                    for (int x = 0; x < w; x++)
                    {
                        int gx = Mathf.Min(N - 1, x * N / w); int bi = gy * N + gx;
                        int nib = System.Convert.ToInt32(RodShaftMask[bi >> 2].ToString(), 16);
                        if ((nib & (1 << (bi & 3))) == 0)
                        {
                            int hb = System.Convert.ToInt32(RodHandleMask[bi >> 2].ToString(), 16); if ((hb & (1 << (bi & 3))) == 0) continue;
                            int hi = y * w + x; var hc = (Color)px[hi]; float hl = hc.r * 0.3f + hc.g * 0.59f + hc.b * 0.11f;
                            var tan = RodHandleColor * Mathf.Clamp(0.35f + hl * 0.7f, 0.3f, 1.05f); tan.a = hc.a; px[hi] = tan; continue;
                        }
                        int i = y * w + x; var c = (Color)px[i];
                        // 깎은 보석 면: 대각선 마름모 칸마다 밝기가 다르고, 일부 칸은 흰 반사·연보라 빛 (변형 rodC)
                        int cs = Mathf.Max(4, w / RodFacetCells); int fu = (x + y) / cs, fv = (x - y + 100000) / cs;
                        uint hsh = (uint)(fu * 73856093 ^ fv * 19349663); hsh ^= hsh >> 13; hsh *= 0x5bd1e995; hsh ^= hsh >> 15; float rr = (hsh & 1023) / 1023f;
                        Color d;
                        if (rr > 0.9f) d = new Color(0.97f, 1f, 1f);
                        else if (rr > 0.84f) d = new Color(0.86f, 0.82f, 1f);
                        else { float k = 0.62f + rr * 0.45f; d = new Color(0.62f * k + 0.1f, 0.88f * k + 0.08f, 1f * Mathf.Min(1f, k + 0.15f)); }
                        // 칸 경계는 살짝 밝게 (면 모서리 반사)
                        int mu = (x + y) % cs, mv = (x - y + 100000) % cs; if (mu == 0 || mv == 0) d = Color.Lerp(d, Color.white, 0.5f);
                        d.a = c.a; px[i] = d; ep[i] = new Color32((byte)(d.r * 255 * RodGlow), (byte)(d.g * 255 * RodGlow), (byte)(d.b * 255 * RodGlow), 255); painted++;
                    }
                }
                nt.SetPixels32(px); nt.Apply(); nt.name = "RMF_DiamondRodTex"; Main.created.Add(nt); rodTexCache[mesh.name] = nt;
                var et = new Texture2D(w, hh, TextureFormat.RGBA32, true); et.SetPixels32(ep); et.Apply(); et.name = "RMF_DiamondRodGlow"; Main.created.Add(et); rodGlowCache[mesh.name] = et;
                Debug.Log("[RaftMoreFoods] 다이아 몸통 칠함 " + painted + "/" + px.Length + " 원래 질감=" + tex0.name);
            }
            var mats = r.materials;
            Texture2D gt; rodGlowCache.TryGetValue(mesh.name, out gt);
            foreach (var m in mats)
            {
                if (m == null) continue; if (m.mainTexture != tex0) continue;
                m.mainTexture = nt;
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.92f);
                if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 0.92f);
                if (gt != null && m.HasProperty("_EmissionMap")) { m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", gt); m.SetColor("_EmissionColor", Color.white); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            }
            r.materials = mats;
        }
        static float Frac(float v) { return v - Mathf.Floor(v); }
        static void RodCrystals(Renderer r, Bounds b)
        {
            var host = r.transform;
            var old = host.Find("RMF_Crystals"); if (old != null) Object.DestroyImmediate(old.gameObject);
            if (crystalMesh == null)
            {
                // 육각 결정: 위 끝 뾰족(0.5), 몸통 육각(0.12 ~ -0.3, 반지름 0.22), 아래 짧은 뾰족(-0.5). 면마다 정점을 따로 둬서 각진 반사 (변형 rodE)
                var vv = new List<Vector3>(); var tt = new List<int>();
                void T3(Vector3 p, Vector3 q, Vector3 s) { int b0 = vv.Count; vv.Add(p); vv.Add(q); vv.Add(s); tt.Add(b0); tt.Add(b0 + 1); tt.Add(b0 + 2); }
                var top = new Vector3(0, 0.5f, 0); var bot = new Vector3(0, -0.5f, 0);
                for (int i = 0; i < 6; i++)
                {
                    float a0 = i * Mathf.PI / 3f, a1 = (i + 1) * Mathf.PI / 3f;
                    var u0 = new Vector3(Mathf.Cos(a0) * 0.22f, 0.12f, Mathf.Sin(a0) * 0.22f); var u1 = new Vector3(Mathf.Cos(a1) * 0.22f, 0.12f, Mathf.Sin(a1) * 0.22f);
                    var d0 = new Vector3(u0.x, -0.3f, u0.z); var d1 = new Vector3(u1.x, -0.3f, u1.z);
                    T3(top, u1, u0); T3(u0, u1, d1); T3(u0, d1, d0); T3(bot, d0, d1);
                }
crystalMesh = new Mesh { name = "RMF_CrystalMesh" }; crystalMesh.SetVertices(vv); crystalMesh.SetTriangles(tt, 0); crystalMesh.RecalculateNormals(); crystalMesh.RecalculateBounds(); Main.created.Add(crystalMesh);
            }
            var cm = new Material(r.sharedMaterial) { name = "RMF_CrystalMat", color = new Color(0.66f, 0.93f, 1f), mainTexture = null };
            foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_DetailAlbedoMap" }) if (cm.HasProperty(p)) cm.SetTexture(p, null);
            cm.DisableKeyword("_NORMALMAP"); cm.DisableKeyword("_METALLICGLOSSMAP");
            if (cm.HasProperty("_Glossiness")) cm.SetFloat("_Glossiness", 0.95f); if (cm.HasProperty("_Metallic")) cm.SetFloat("_Metallic", 0.25f);
            if (cm.HasProperty("_EmissionColor")) { cm.EnableKeyword("_EMISSION"); cm.SetColor("_EmissionColor", new Color(0.16f, 0.36f, 0.46f)); }
            Main.created.Add(cm);
            // 메시 길이 방향(가장 긴 축)을 찾아 손잡이 끝(최솟값 쪽)부터 원석을 감음. 휘는 모델이면 손잡이 가까운 뼈에 붙여 같이 움직이게
            int axI = b.size.x >= b.size.y && b.size.x >= b.size.z ? 0 : (b.size.y >= b.size.z ? 1 : 2);
            Vector3 A = axI == 0 ? Vector3.right : axI == 1 ? Vector3.up : Vector3.forward; Vector3 P1 = axI == 0 ? Vector3.up : Vector3.right, P2 = Vector3.Cross(A, P1);
            float y0 = b.min[axI], L = b.size[axI]; var cen = b.center; cen[axI] = 0f;
            var root = new GameObject("RMF_Crystals"); root.layer = r.gameObject.layer; root.transform.SetParent(host, false);
            float rad = L * 0.0095f; // 손잡이 반지름(약 1.6cm / 1.87m)
            void Add(Vector3 pos, Vector3 dir, float len, float wid)
            {
                var g = new GameObject("RMF_Crystal"); g.transform.SetParent(root.transform, false); g.layer = r.gameObject.layer;
                g.transform.localPosition = pos; g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir); g.transform.localScale = new Vector3(wid * 2f, len, wid * 2f);
                g.AddComponent<MeshFilter>().sharedMesh = crystalMesh; g.AddComponent<MeshRenderer>().sharedMaterial = cm;
            }
            // 시안 G (변형 rodE): 손잡이 덧씌움(가죽) + 나선으로 감긴 굵은 끈 + 끈 사이 홈마다 원석 묶음 + 금색 고리 + 손잡이 끝 원석 묶음
            float ts = 0.02f, te = RodHandleTo + 0.012f; int turns = RodTurns;
            float Th(float t) { return Mathf.PI * 2f * turns * (t - ts) / (te - ts); }
            Vector3 Ax(float t) { return cen + A * (y0 + L * t); }
            Vector3 Rd(float th) { return P1 * Mathf.Cos(th) + P2 * Mathf.Sin(th); }
            var gv = new List<Vector3>(); var gn = new List<Vector3>(); var tSleeve = new List<int>(); var tRope = new List<int>(); var tGold = new List<int>();
            void Tube(List<Vector3> path, float tr, List<int> tl, int ring)
            {
                int b0 = gv.Count;
                for (int s = 0; s < path.Count; s++)
                {
                    var dir = (path[Mathf.Min(s + 1, path.Count - 1)] - path[Mathf.Max(s - 1, 0)]).normalized;
                    var a1 = Vector3.Cross(dir, Mathf.Abs(Vector3.Dot(dir, A)) > 0.9f ? P1 : A).normalized; var a2 = Vector3.Cross(dir, a1);
                    for (int q = 0; q < ring; q++) { float th = q * Mathf.PI * 2f / ring; var nn = a1 * Mathf.Cos(th) + a2 * Mathf.Sin(th); gv.Add(path[s] + nn * tr); gn.Add(nn); }
                }
                for (int s = 0; s + 1 < path.Count; s++) for (int q = 0; q < ring; q++)
                { int i0 = b0 + s * ring + q, i1 = b0 + s * ring + (q + 1) % ring, i2 = i0 + ring, i3 = i1 + ring; tl.AddRange(new[] { i0, i1, i2, i1, i3, i2 }); }
            }
            // 손잡이 덧씌움
            Tube(new List<Vector3> { Ax(ts - 0.005f), Ax(te + 0.005f) }, rad * RodSleeve, tSleeve, 16);
            // 나선 끈 (두 가닥이 꼬인 느낌: 굵은 끈 + 살짝 어긋난 가는 끈)
            var rp = new List<Vector3>(); var rp2 = new List<Vector3>(); int steps = turns * 24;
            for (int s = 0; s <= steps; s++) { float t = Mathf.Lerp(ts, te, s / (float)steps); float th = Th(t); rp.Add(Ax(t) + Rd(th) * rad * (RodSleeve + 0.05f)); rp2.Add(Ax(t + 0.004f) + Rd(th + 0.5f) * rad * (RodSleeve + 0.1f)); }
            Tube(rp, rad * RodRope, tRope, 8); Tube(rp2, rad * RodRope * 0.55f, tRope, 6);
            // 금색 고리: 손잡이 위·아래, 릴 받침 양끝, 끝 마개
            foreach (var gt in new[] { ts - 0.004f, te + 0.004f, RodShaftFrom - 0.002f })
                Tube(new List<Vector3> { Ax(gt - 0.0035f), Ax(gt + 0.0035f) }, rad * (RodSleeve + 0.22f), tGold, 16);
            Tube(new List<Vector3> { Ax(ts - 0.012f), Ax(ts - 0.004f) }, rad * (RodSleeve + 0.05f), tGold, 16);
            var hm = new Mesh { name = "RMF_RodHandle" }; hm.SetVertices(gv); hm.SetNormals(gn); hm.subMeshCount = 3; hm.SetTriangles(tSleeve, 0); hm.SetTriangles(tRope, 1); hm.SetTriangles(tGold, 2); hm.RecalculateBounds(); Main.created.Add(hm);
            Material Mk(string nm, Color col, float gl, float met) { var mm = new Material(r.sharedMaterial) { name = nm, color = col, mainTexture = null }; foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_DetailAlbedoMap", "_EmissionMap" }) if (mm.HasProperty(p)) mm.SetTexture(p, null); mm.DisableKeyword("_NORMALMAP"); mm.DisableKeyword("_METALLICGLOSSMAP"); mm.DisableKeyword("_EMISSION"); if (mm.HasProperty("_Glossiness")) mm.SetFloat("_Glossiness", gl); if (mm.HasProperty("_Metallic")) mm.SetFloat("_Metallic", met); Main.created.Add(mm); return mm; }
            var hg = new GameObject("RMF_Crystal_Handle"); hg.layer = r.gameObject.layer; hg.transform.SetParent(root.transform, false);
            hg.AddComponent<MeshFilter>().sharedMesh = hm;
            hg.AddComponent<MeshRenderer>().sharedMaterials = new[] { Mk("RMF_RodSleeve", RodSleeveColor, 0.25f, 0f), Mk("RMF_RodRope", RodRopeColor, 0.2f, 0f), Mk("RMF_RodGold", new Color(1f, 0.76f, 0.28f), 0.85f, 0.9f) };
            // 원석 묶음: 끈 사이 홈(끈 각도 + 180도)에 2~3개씩
            var rnd2 = new System.Random(7);
            for (int i = 0; i < RodCrystalN; i++)
            {
                float t = ts + 0.012f + (te - ts - 0.03f) * i / (RodCrystalN - 1); float th = Th(t) + Mathf.PI;
                var od = Rd(th); var basePos = Ax(t) + od * rad * RodSleeve * 0.9f;
                int cn = 2 + (i % 2);
                for (int k = 0; k < cn; k++)
                {
                    var jitter = Rd(th + (k - 1) * 0.6f) * 0.35f + A * ((k - 1) * 0.35f + 0.2f);
                    float sz = (k == 0 ? 1f : 0.7f) * (0.85f + 0.3f * (float)rnd2.NextDouble());
                    Add(basePos + A * (L * 0.004f * (k - 1)), (od + jitter).normalized, L * RodCrystalLen * sz, L * RodCrystalWid * sz);
                }
            }
            // 손잡이 끝 원석 묶음 (가운데 큰 것 + 둘레 5개)
            Add(Ax(ts - 0.014f), -A, L * RodButtLen * 1.2f, L * RodCrystalWid * 1.6f);
            for (int k = 0; k < 5; k++) { var od = Rd(k * 1.2566f); Add(Ax(ts - 0.01f) + od * rad * 0.6f, (-A * 0.8f + od).normalized, L * RodButtLen * (0.6f + 0.15f * (k % 2)), L * RodCrystalWid * 1.1f); }
            // 몸통 반짝임 (변형 rodC): 몸통 35~97% 위에 작은 흰 빛 조각, 각자 다른 박자로 반짝
            var sm = new Material(cm) { name = "RMF_SparkMat", color = Color.white }; if (sm.HasProperty("_EmissionColor")) { sm.EnableKeyword("_EMISSION"); sm.SetColor("_EmissionColor", new Color(1.6f, 1.8f, 2f)); } Main.created.Add(sm);
            var sk0 = r as SkinnedMeshRenderer; var sparks = new List<Transform>();
            for (int i = 0; i < RodSparkN; i++)
            {
                float t = 0.36f + 0.6f * i / Mathf.Max(1, RodSparkN - 1); float th = i * 2.7f; var od = P1 * Mathf.Cos(th) + P2 * Mathf.Sin(th);
                float sr = L * (0.0055f - 0.002f * t);
                var g = new GameObject("RMF_Spark"); g.layer = r.gameObject.layer; g.transform.SetParent(host, false);
                g.transform.localPosition = cen + A * (y0 + L * t) + od * sr; g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, od);
                g.AddComponent<MeshFilter>().sharedMesh = crystalMesh; g.AddComponent<MeshRenderer>().sharedMaterial = sm;
                if (sk0 != null && sk0.bones != null && sk0.bones.Length > 0) { var bp = g.transform.position; var bn = sk0.bones.Where(x => x != null).OrderBy(x => (x.position - bp).sqrMagnitude).FirstOrDefault(); if (bn != null) g.transform.SetParent(bn, true); }
                sparks.Add(g.transform);
            }
            var tw = root.AddComponent<RmfTwinkle>(); tw.items = sparks.ToArray(); tw.size = L * 0.016f;
            var sk = r as SkinnedMeshRenderer;
            if (sk != null && sk.bones != null && sk.bones.Length > 0)
            {
                var hp = host.TransformPoint(cen + A * (y0 + L * 0.15f));
                var bone = sk.bones.Where(x => x != null).OrderBy(x => (x.position - hp).sqrMagnitude).FirstOrDefault();
                if (bone != null) root.transform.SetParent(bone, true);
                Debug.Log("[RaftMoreFoods] 다이아 원석 붙임 뼈=" + (bone != null ? bone.name : "-") + " 축=" + axI);
            }

        }
        void CreateDecor(string id, int index, string glbName, float height, string ko, string en, string dko, string den)
        {
            var tpl = V("Placeable_ScrapMechanic");
            if (tpl == null) { RmfSafe.Missing("Placeable_ScrapMechanic", id); return; }
            var item = CloneItem(tpl, index, "RMF_" + id);
            SetName(item, ko, en, dko, den);
            var ic = Icon(id); if (ic != null) item.settings_Inventory.Sprite = ic;
            Traverse.Create(item.settings_recipe).Field("craftingCategory").SetValue(CraftingCategory.Nothing);
            Traverse.Create(item.settings_recipe).Field("learnedFromBeginning").SetValue(false);
            item.settings_recipe.NewCost = new CostMultiple[0];
            var glb = Models.LoadGlb(glbName);
            var oldBlocks = Traverse.Create(tpl.settings_buildable).Field("blockPrefabs").GetValue<Block[]>();
            if (oldBlocks == null || glb == null) { RmfSafe.Missing(glb == null ? "model_" + glbName : "blockPrefabs", id); return; }
            // 그림이 바로 반영 때 지워지지 않게 따로 복사
            var tex = glb.tex != null ? Instantiate(glb.tex) : null; if (tex != null) created.Add(tex);
            var src = glb.mesh; var bnd = src.bounds; float s = height / Mathf.Max(0.001f, bnd.size.y);
            var vs = src.vertices; for (int i = 0; i < vs.Length; i++) vs[i] = new Vector3((vs[i].x - bnd.center.x) * s, (vs[i].y - bnd.min.y) * s, (vs[i].z - bnd.center.z) * s);
            var mesh = new Mesh { name = "RMF_" + id + "_Mesh" }; if (vs.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = vs; mesh.uv = src.uv; mesh.triangles = src.triangles; mesh.RecalculateNormals(); mesh.RecalculateBounds(); created.Add(mesh);
            var mat = RmfTrap.CleanMat(null, "RMF_" + id + "_Mat", Color.white, tex);
            var newBlocks = new Block[oldBlocks.Length];
            for (int i = 0; i < oldBlocks.Length; i++)
            {
                if (oldBlocks[i] == null) continue;
                var b = Instantiate(oldBlocks[i], prefabHolder, false);
                b.name = item.UniqueName + "_" + i;
                foreach (var bb in b.GetComponentsInChildren<Block>(true)) { bb.buildableItem = item; bb.itemToReturnOnDestroy = item; }
                // 원래 오리 모양 숨기고, 오리 바닥 가운데에 새 모양
                Bounds ob = new Bounds(); bool any = false;
                foreach (var r in b.GetComponentsInChildren<Renderer>(true)) { if (!any) { ob = r.bounds; any = true; } else ob.Encapsulate(r.bounds); r.enabled = false; }
                var go = new GameObject("RMF_DecorModel"); go.transform.SetParent(b.transform, false);
                if (any) { var lp = b.transform.InverseTransformPoint(new Vector3(ob.center.x, ob.min.y, ob.center.z)); go.transform.localPosition = lp; }
                go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                created.Add(b.gameObject); newBlocks[i] = b;
            }
            Traverse.Create(item.settings_buildable).Field("blockPrefabs").SetValue(newBlocks);
            foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockQuadType>())
                if (q.AcceptsBlock(tpl)) Traverse.Create(q).Field("acceptableBlockTypes").GetValue<List<Item_Base>>().Add(item);
            foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockCollisionMask>())
                if (q.IgnoresBlock(tpl)) Traverse.Create(q).Field("blockTypesToIgnore").GetValue<List<Item_Base>>().Add(item);
            newItems[id] = item;
            RAPI.RegisterItem(item);
        }

        // ---------------- 작물 ----------------
        void CreateCrops()
        {
            foreach (var c in Data.Crops)
            {
                Item_Base seed, fruit;
                if (!newItems.TryGetValue(c.seedId, out seed) || !newItems.TryGetValue(c.cropId, out fruit)) continue;
                var tpl = GetPrefabByName<Plant>(c.plantTemplate);
                if (tpl == null) { RmfSafe.Missing(c.plantTemplate, c.cropId + " crop"); continue; }
                var crop = new CustomCrop(seed, fruit, tpl);
                crops.Add(crop);
                var spec = heldSpecs.FirstOrDefault(x => x.item == seed);
                if (spec != null) spec.crop = crop;
            }
            // 0.8 농사 (개발 중: RMF_dev/feature_farm08 파일이 있을 때만)
            if (Farm08)
            {
                var btpl = GetPrefabByName<Plant>("Plant_Beet");
                foreach (var ic in Data.IslandCrops)
                {
                    try
                    {
                        var v = V(ic[0]); if (v == null || btpl == null) { RmfSafe.Missing(ic[0], "island crop"); continue; }
                        var crop = new CustomCrop(v, v, btpl, ic[1]);
                        islandCrops.Add(crop);
                    }
                    catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 섬 작물 실패 " + ic[0] + ": " + e.Message); }
                }
            }
            // 0.10 사탕수수: 줄기째 심어 다시 자람 (씨앗 = 열매)
            Item_Base cane2; var btpl2 = GetPrefabByName<Plant>("Plant_Beet");
            if (newItems.TryGetValue("sugarcane", out cane2) && btpl2 != null)
            {
                var crop = new CustomCrop(cane2, cane2, btpl2, "plant_sugarcane");
                crops.Add(crop);
                var spec = heldSpecs.FirstOrDefault(x => x.item == cane2);
                if (spec != null) spec.crop = crop;
            }
        }

        void CollectNeededIngredients()
        {
            foreach (var r in newRecipes)
            {
                List<Item_Base> list;
                if (!neededIngredients.TryGetValue(r.RecipeType, out list))
                    neededIngredients[r.RecipeType] = list = new List<Item_Base>();
                foreach (var c in r.RecipeCost)
                    foreach (var i in c.items)
                        if (i != null && !list.Any(x => x.UniqueIndex == i.UniqueIndex))
                            list.Add(i);
            }
        }

        public static T GetPrefabByName<T>(string name) where T : Object
        {
            foreach (var item in Resources.FindObjectsOfTypeAll<T>())
                if (item.name == name)
                    return item;
            Debug.LogWarning("[RaftMoreFoods] " + typeof(T).Name + " 못 찾음: " + name);
            return null;
        }

        // ---------------- 레시피 종이 드랍 ----------------
        public static bool IsFound(Item_Base paper, PlayerInventory inv)
        {
            if (inv != null && inv.GetItemCount(paper) > 0) return true;
            foreach (var b in BlockCreator.GetPlacedBlocks())
                if (b != null && b.buildableItem != null && b.buildableItem.UniqueIndex == paper.UniqueIndex) return true;
            foreach (var s in StorageManager.allStorages)
            {
                if (s == null) continue;
                var si = s.GetInventoryReference();
                if (si != null && si.GetItemCount(paper) > 0) return true;
            }
            return false;
        }

        public static Item_Base RandomUnfoundPaper(PlayerInventory inv)
        {
            var list = recipePapers.Where(p => !IsFound(p, inv)).ToList();
            if (list.Count == 0) return null;
            return list[Random.Range(0, list.Count)];
        }

        public static void Give(PlayerInventory inv, string id, int amount)
        {
            Item_Base it;
            if (inv != null && newItems.TryGetValue(id, out it))
                inv.AddItem(it.UniqueName, amount);
        }

        // ---------------- 2단계: 국물 면 그림 ----------------
        // 원본 ClayBowl 텍스처(1024 기준)에서 채소 수프 국물 면은 왼쪽 위 원 (중심 x=206, 위에서 y=230, 반지름 192)
        const float SoupCX = 206f / 1024f, SoupCY = 1f - 230f / 1024f, SoupR = 190f / 1024f;
        static Texture2D baseBowlCopy;
        static readonly Dictionary<string, Material> soupMaterials = new Dictionary<string, Material>();

        static Texture2D ReadableCopy(Texture src)
        {
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, true);
            t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
            t.Apply(true);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            created.Add(t);
            return t;
        }

        public static Material SoupMaterial(Material bowlMat, string id)
        {
            Material m;
            if (soupMaterials.TryGetValue(id, out m) && m != null) return m;
            if (bowlMat == null || bowlMat.mainTexture == null) return null;
            var painted = SoupImage(id);
            if (painted == null) return null;
            Color broth = AverageColor(painted);
            var food = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int fy = 0; fy < 64; fy++)
                for (int fx = 0; fx < 64; fx++)
                {
                    float nz = Mathf.PerlinNoise(fx * 0.09f + id.Length, fy * 0.09f) * 0.6f + Mathf.PerlinNoise(fx * 0.25f, fy * 0.25f + id.Length) * 0.4f;
                    float k = Mathf.Lerp(0.9f, 1.08f, nz);
                    food.SetPixel(fx, fy, new Color(broth.r * k, broth.g * k, broth.b * k, 1f));
                }
            food.Apply();
            if (baseBowlCopy == null) baseBowlCopy = ReadableCopy(bowlMat.mainTexture);
            int W = baseBowlCopy.width, H = baseBowlCopy.height;
            var px = baseBowlCopy.GetPixels();
            float cx = SoupCX * W, cy = SoupCY * H, r = SoupR * W;
            int x0 = Mathf.Max(0, (int)(cx - r - 2)), x1 = Mathf.Min(W - 1, (int)(cx + r + 2));
            int y0 = Mathf.Max(0, (int)(cy - r - 2)), y1 = Mathf.Min(H - 1, (int)(cy + r + 2));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = (x - cx) / r, dy = (y - cy) / r;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d >= 1f) continue;
                    float a = Mathf.Clamp01((1f - d) / 0.06f);
                    var f = food.GetPixelBilinear((dx + 1f) * 0.5f, (dy + 1f) * 0.5f);
                    // 가장자리로 갈수록 살짝 어둡게 해서 그릇 안쪽 그림자처럼
                    float shade = Mathf.Lerp(1f, 0.82f, Mathf.Clamp01((d - 0.75f) / 0.25f));
                    f = new Color(f.r * shade, f.g * shade, f.b * shade, 1f);
                    int i = y * W + x;
                    px[i] = Color.Lerp(px[i], f, a);
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true);
            tex.name = "RMF_Soup_" + id;
            tex.SetPixels(px);
            tex.Apply(true);
            created.Add(tex);
            Destroy(food);
            m = new Material(bowlMat) { name = "RMF_ClayBowl_" + id, mainTexture = tex };
            created.Add(m);
            soupMaterials[id] = m;
            return m;
        }

        // 국물 면 위에 얹는 평평한 원판 (울퉁불퉁한 원본 면에 그림을 입히면 휘어 보여서)
        public static float DiscHeight = 0.88f;   // 그릇 높이 대비 원판 높이
        public static float DiscRadius = 0.42f;
        public static float DiscRotation = 90f;    // 그림 회전 각도(도)   // 그릇 폭 대비 원판 반지름
        static Mesh discMesh;
        static readonly Dictionary<string, Texture2D> soupImages = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Material> discMaterials = new Dictionary<string, Material>();
        static readonly List<KeyValuePair<Transform, Bounds>> discs = new List<KeyValuePair<Transform, Bounds>>();

        public static readonly Dictionary<string, float> SoupBright = new Dictionary<string, float>() { { "gyeranjjim", 0.75f } };

        static Texture2D SoupImage(string id)
        {
            Texture2D t;
            if (soupImages.TryGetValue(id, out t) && t != null) return t;
            var bytes = DevFile("soup_" + id + ".png") ?? Embedded("soup_" + id + ".png");
            if (bytes == null) return null;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!t.LoadImage(bytes)) { Destroy(t); return null; }
            // 가장자리를 살짝 어둡게 해서 그릇 안쪽 그늘처럼
            float bright;
            if (!SoupBright.TryGetValue(id, out bright)) bright = 1f;
            var px = t.GetPixels();
            int W = t.width, H = t.height;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = (x + 0.5f) / W * 2f - 1f, dy = (y + 0.5f) / H * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float k = Mathf.Lerp(1f, 0.72f, Mathf.Clamp01((d - 0.72f) / 0.28f)) * bright;
                    var p = px[y * W + x];
                    px[y * W + x] = new Color(p.r * k, p.g * k, p.b * k, 1f);
                }
            t.SetPixels(px);
            t.Apply(true);
            t.wrapMode = TextureWrapMode.Clamp;
            t.name = "RMF_SoupTop_" + id;
            created.Add(t);
            soupImages[id] = t;
            return t;
        }

        static Color AverageColor(Texture2D t)
        {
            var px = t.GetPixels(t.mipmapCount > 3 ? 3 : 0);
            float r = 0, g = 0, b = 0;
            foreach (var p in px) { r += p.r; g += p.g; b += p.b; }
            float n = Mathf.Max(1, px.Length);
            return new Color(r / n, g / n, b / n, 1f);
        }

        static Mesh DiscMesh()
        {
            if (discMesh != null) return discMesh;
            const int seg = 64;
            var v = new Vector3[seg + 1]; var uv = new Vector2[seg + 1]; var tri = new int[seg * 6];
            v[0] = new Vector3(0f, 0.04f, 0f); uv[0] = new Vector2(0.5f, 0.5f); // 가운데가 아주 살짝 볼록
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                v[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                uv[i + 1] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f);
                // 양면 (어느 쪽이 앞면이든 보이게)
                tri[i * 6] = 0; tri[i * 6 + 1] = (i + 1) % seg + 1; tri[i * 6 + 2] = i + 1;
                tri[i * 6 + 3] = 0; tri[i * 6 + 4] = i + 1; tri[i * 6 + 5] = (i + 1) % seg + 1;
            }
            var nrm = new Vector3[seg + 1];
            for (int i = 0; i <= seg; i++) nrm[i] = Vector3.up;
            discMesh = new Mesh() { name = "RMF_SoupDisc", vertices = v, uv = uv, triangles = tri, normals = nrm };
            discMesh.RecalculateBounds();
            created.Add(discMesh);
            return discMesh;
        }

        static void PlaceDisc(Transform disc, Bounds b)
        {
            disc.localPosition = new Vector3(b.center.x, b.min.y + b.size.y * DiscHeight, b.center.z);
            float r = b.size.x * DiscRadius;
            disc.localScale = new Vector3(r, r, r);
            disc.localRotation = Quaternion.Euler(0f, DiscRotation, 0f);
        }

        // 국 건더기 3D: soup.<요리>=조각@x,y,z,rx,ry,rz,크기;... (국물 원판 기준 단위, 반지름 1). keepdisc 가 있으면 국물 원판도 그대로 보임
        public static readonly Dictionary<string, string> SoupCompose = new Dictionary<string, string>();
        public static readonly List<KeyValuePair<GameObject, KeyValuePair<string, UseItemController>>> Bowls = new List<KeyValuePair<GameObject, KeyValuePair<string, UseItemController>>>();
        public static void ReapplyBowls() { Bowls.RemoveAll(x => x.Key == null); foreach (var kv in Bowls.ToList()) { try { ApplyBowlLook(kv.Key, kv.Value.Key, kv.Value.Value); } catch { } } }

        public static void ApplyBowlLook(GameObject obj, string id, UseItemController controller)
        {
            var mf = obj.GetComponentInChildren<MeshFilter>(true);
            var rend = mf != null ? mf.GetComponent<Renderer>() : null;
            if (mf == null || rend == null || mf.sharedMesh == null) return;
            if (!Bowls.Any(x => x.Key == obj)) Bowls.Add(new KeyValuePair<GameObject, KeyValuePair<string, UseItemController>>(obj, new KeyValuePair<string, UseItemController>(id, controller)));
            foreach (Transform ch in mf.transform.Cast<Transform>().ToList()) if (ch.name == "RMF_SoupDisc") { discs.RemoveAll(x => x.Key == ch); Object.DestroyImmediate(ch.gameObject); }
            var mats = rend.sharedMaterials;
            Material bowlMat = null;
            // 빈 그릇 모델로 바꿔서, 원본 국물 면의 볼록한 덩어리가 아예 없게 함
            var empty = EmptyBowlModel(controller);
            if (empty != null)
            {
                mf.sharedMesh = empty.sharedMesh;
                mats = empty.GetComponent<Renderer>().sharedMaterials;
                rend.sharedMaterials = mats;
                bowlMat = mats.FirstOrDefault(m => m != null && m.name.StartsWith("ClayBowl")) ?? mats.FirstOrDefault(m => m != null);
            }
            else
            {
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name.StartsWith("ClayBowl"))
                    {
                        bowlMat = mats[i];
                        var sm = SoupMaterial(mats[i], id);
                        if (sm != null) mats[i] = sm;
                    }
                rend.sharedMaterials = mats;
            }
            var top = SoupImage(id);
            if (bowlMat == null) return;
            Material dm = null;
            // 국물 그림이 없는 그릇 요리(수박 화채)는 원판 없이 3D만 얹음
            if (top != null && (!discMaterials.TryGetValue(id, out dm) || dm == null))
            {
                dm = new Material(bowlMat) { name = "RMF_SoupDisc_" + id, mainTexture = top, color = new Color(0.93f, 0.93f, 0.93f, 1f) };
                if (dm.HasProperty("_BumpMap")) dm.SetTexture("_BumpMap", null);
                if (dm.HasProperty("_OcclusionMap")) dm.SetTexture("_OcclusionMap", null);
                ApplyWetLook(dm);
                created.Add(dm);
                discMaterials[id] = dm;
            }
            var go = new GameObject("RMF_SoupDisc");
            go.layer = mf.gameObject.layer;
            go.transform.SetParent(mf.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = DiscMesh();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = dm ?? bowlMat;
            if (dm == null) r.enabled = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var b = mf.sharedMesh.bounds;
            PlaceDisc(go.transform, b);
            discs.Add(new KeyValuePair<Transform, Bounds>(go.transform, b));
            string sspec;
            if (SoupCompose.TryGetValue(id, out sspec) && !string.IsNullOrEmpty(sspec))
            {
                Shapes.BuildCompose(go.transform, sspec, Vector3.zero, go.layer, bowlMat);
                // 국 건더기가 그릇 테두리 그림자에 덮여 국물이 어둡게 보이지 않게 함
                foreach (var pr in go.GetComponentsInChildren<Renderer>(true)) if (pr != r) { pr.receiveShadows = false; pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
                if (!sspec.Split(';').Any(x => x.Trim() == "keepdisc")) r.enabled = false;
                // nobowl: 흙 그릇은 숨기고 얹은 3D(유리 화채 그릇)만 보이게
                if (sspec.Split(';').Any(x => x.Trim() == "nobowl")) rend.enabled = false;
            }
        }

        static MeshFilter EmptyBowlModel(UseItemController controller)
        {
            var it = V("Claybowl_Empty");
            if (it == null) return null;
            var conn = controller.allConnections.FirstOrDefault(x => x.inventoryItem != null && x.inventoryItem.UniqueIndex == it.UniqueIndex);
            if (conn == null || conn.obj == null) return null;
            return conn.obj.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh != null && m.GetComponent<Renderer>() != null)
                .OrderByDescending(m => m.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
        }

        // 국물이 젖어 보이게: 거친 점토 광택 맵을 빼고 매끈하게
        public static float SoupGloss = 0.6f;
        static void ApplyWetLook(Material m)
        {
            if (m.HasProperty("_MetallicGlossMap")) m.SetTexture("_MetallicGlossMap", null);
            m.DisableKeyword("_METALLICGLOSSMAP");
            m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", SoupGloss);
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", SoupGloss);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 1f);
            if (m.HasProperty("_GlossyReflections")) m.SetFloat("_GlossyReflections", 1f);
            m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.DisableKeyword("_GLOSSYREFLECTIONS_OFF");
        }

        // 아이템 보호: 모드가 켜진 채 월드를 열 때마다 마지막 저장본(-Latest)을 RMF_backups 에 따로 복사 (월드별 최근 10개 유지)
        // 모드 없이(원래 게임으로) 같은 월드를 열고 저장하면 모드 아이템이 빠진 채 저장되므로, 그때 이 백업으로 되돌릴 수 있음
        // 0.11.2: 나무통 보상 (원래 Pickup.AddItemToInventory 패치와 같은 시점에 모드 로더가 불러 줌)
        public override void LocalPlayerEvent_PickupItem(PickupItem item)
        {
            try { var p = RAPI.GetLocalPlayer(); Patch_BarrelLoot.Apply(item, p != null ? p.Inventory : null); }
            catch (Exception e) { RmfSafe.Report("LocalPlayerEvent_PickupItem", e); }
        }

        public override void WorldEvent_WorldLoaded()
        {
            try { BackupWorld(); } catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 월드 백업 실패: " + e.Message); }
            try { StartCoroutine(RetireLater()); } catch (Exception e) { RmfSafe.Report("RetireLater", e); }
        }
        // 0.7.35: 없앤 아이템(Data.Retired)을 월드를 연 뒤 걷어 냄. 가방은 사람마다 자기 것, 상자는 방장만
        static IEnumerator RetireLater()
        {
            yield return new WaitForSeconds(8f);
            try
            {
                int n = 0;
                var me = RAPI.GetLocalPlayer();
                foreach (var id in Data.Retired)
                {
                    Item_Base it; if (!newItems.TryGetValue(id, out it) || it == null) continue;
                    if (me != null && me.Inventory != null) { int c = me.Inventory.GetItemCount(it); if (c > 0) { me.Inventory.RemoveItem(it.UniqueName, c); n += c; } }
                    if (Raft_Network.IsHost)
                        foreach (var s in StorageManager.allStorages)
                        {
                            if (s == null) continue; var si = s.GetInventoryReference(); if (si == null) continue;
                            int c = si.GetItemCount(it); if (c > 0) { si.RemoveItem(it.UniqueName, c); n += c; }
                        }
                }
                if (n > 0) Debug.Log("[RaftMoreFoods] 없앤 아이템 걷어 냄: " + n + "개");
            }
            catch (Exception e) { RmfSafe.Report("RetireLater", e); }
        }
        public static string BackupWorld()
        {
            // 0.7.34: 가방(인벤토리)은 월드가 아니라 PC마다 Player\RGD_Users.rgd 에 저장됨 -> 이것도 백업 (함께 하는 손님 PC에도 월드 폴더가 없으니 이것만 백업됨)
            try { BackupPlayer(); } catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 가방 백업 실패: " + e.Message); }
            var world = SaveAndLoad.CurrentGameFileName;
            if (string.IsNullOrEmpty(world) || string.IsNullOrEmpty(SaveAndLoad.WorldPath)) return "월드 정보 없음";
            var wdir = System.IO.Path.Combine(SaveAndLoad.WorldPath, world);
            if (!System.IO.Directory.Exists(wdir)) return "월드 폴더 없음";
            var latest = System.IO.Directory.GetDirectories(wdir).Where(d => d.EndsWith("-Latest")).OrderByDescending(d => System.IO.Directory.GetLastWriteTime(d)).FirstOrDefault();
            if (latest == null) return "최신 저장본 없음";
            var root = System.IO.Path.Combine(Application.persistentDataPath, "RMF_backups", world);
            var dst = System.IO.Path.Combine(root, DateTime.Now.ToString("yyyy.MM.dd-HH.mm.ss") + "_" + System.IO.Path.GetFileName(latest));
            System.IO.Directory.CreateDirectory(dst);
            foreach (var f in System.IO.Directory.GetFiles(latest)) System.IO.File.Copy(f, System.IO.Path.Combine(dst, System.IO.Path.GetFileName(f)), true);
            foreach (var old in System.IO.Directory.GetDirectories(root).OrderByDescending(d => d).Skip(10)) { try { System.IO.Directory.Delete(old, true); } catch { } }
            Debug.Log("[RaftMoreFoods] 월드 백업: " + dst);
            return dst;
        }

        static void BackupPlayer()
        {
            var userRoot = System.IO.Path.Combine(Application.persistentDataPath, "User");
            if (!System.IO.Directory.Exists(userRoot)) return;
            var src = System.IO.Directory.GetFiles(userRoot, "RGD_Users.rgd", System.IO.SearchOption.AllDirectories).OrderByDescending(f => System.IO.File.GetLastWriteTime(f)).FirstOrDefault();
            if (src == null) return;
            var root = System.IO.Path.Combine(Application.persistentDataPath, "RMF_backups", "_player");
            var dst = System.IO.Path.Combine(root, DateTime.Now.ToString("yyyy.MM.dd-HH.mm.ss"));
            System.IO.Directory.CreateDirectory(dst);
            System.IO.File.Copy(src, System.IO.Path.Combine(dst, "RGD_Users.rgd"), true);
            System.IO.File.WriteAllText(System.IO.Path.Combine(dst, "from.txt"), src);
            foreach (var old in System.IO.Directory.GetDirectories(root).OrderByDescending(d => d).Skip(20)) { try { System.IO.Directory.Delete(old, true); } catch { } }
            Debug.Log("[RaftMoreFoods] 가방 백업: " + dst);
        }

        // 쓰러진 캐릭터를 그 자리에서 일으킴 (인벤토리 유지). 어려움 모드에서 혼자 쓰러졌을 때용
        [ConsoleCommand("rmf_revive", "Raft More Foods: rmf_revive - 쓰러진 캐릭터를 인벤토리 그대로 그 자리에서 일으켜요")]
        public static string CmdRevive(string[] args) { if (!DevMode) return DevOnlyMsg; return Revive(); }
        public static string Revive()
        {
            var p = RAPI.GetLocalPlayer();
            if (p == null || p.PlayerScript == null) return "플레이어를 못 찾았어요";
            p.PlayerScript.RespawnWithoutBed(false);
            var s = p.Stats;
            s.stat_health.Value = s.stat_health.Max;
            s.stat_hunger.Normal.Value = s.stat_hunger.Normal.Max;
            s.stat_thirst.Normal.Value = s.stat_thirst.Normal.Max;
            return "다시 일어났어요";
        }

        // 2026-12-14 사용자 요청: 갈매기가 덫으로 날아오는 모습을 직접 볼 수 있게
        [ConsoleCommand("rmf_gull", "Raft More Foods: rmf_gull [마리 1~3] - 갈매기를 불러 미끼(쌀·볍씨)가 든 갈매기 덫으로 날아오게 해요 (방장만)")]
        public static string CmdGull(string[] args)
        {
            if (!DevMode) return DevOnlyMsg;
            if (!Raft_Network.IsHost) return "방장만 쓸 수 있어요";
            var sp = ComponentManager<SeagullParent>.Value; if (sp == null) return "월드 안에서 써 주세요";
            int n = 1; if (args != null && args.Length > 0) int.TryParse(args[0], out n); n = Mathf.Clamp(n, 1, 3);
            try { var gv = GameModeValueManager.GetCurrentGameModeValue(); if (gv != null && !gv.seagullVariables.shouldSpawn) gv.seagullVariables.shouldSpawn = true; } catch { }
            for (int i = 0; i < n; i++) Traverse.Create(sp).Method("SpawnSeagull").GetValue();
            int ready = RmfGullTrap.All.Count(x => x != null && x.Placed && x.BaitCount() > 0);
            RmfGullTrap.CallFrom = Time.time + 3f; RmfGullTrap.CallUntil = Time.time + 60f;
            return "갈매기 " + n + "마리를 불렀어요. 뗏목에서 약 70m 떨어진 하늘에서 나와요. " +
                (ready > 0 ? "3초쯤 뒤 미끼가 든 갈매기 덫(" + ready + "개)으로 날아와요. 덫에서 2.5m 넘게 떨어져 있어야 와요(1분 동안 기다려요)." : "미끼(쌀·볍씨)가 든 갈매기 덫이 없어서 뗏목 위를 맴돌기만 해요.");
        }

        [ConsoleCommand("rmf_gloss", "Raft More Foods: rmf_gloss <0~1> - 국물 윤기 조정 (개발용)")]
        public static string CmdGloss(string[] args)
        {
            if (!DevMode) return DevOnlyMsg;
            float g;
            if (args.Length >= 1 && float.TryParse(args[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out g)) SoupGloss = Mathf.Clamp01(g);
            foreach (var m in discMaterials.Values) if (m != null) ApplyWetLook(m);
            return "국물 윤기: " + SoupGloss;
        }

        static Material laverMat;
        static Material twineMat;
        public static void MakeLaverSheets(GameObject obj)
        {
            var mf = obj.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh != null && m.GetComponent<Renderer>() != null).OrderByDescending(m => m.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            if (mf == null) return;
            var srcR = mf.GetComponent<Renderer>();
            var b = mf.sharedMesh.bounds;
            float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 0.8f;
            if (laverMat == null)
            {
                var tex = new Texture2D(64, 64, TextureFormat.RGBA32, true);
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                    {
                        float n = Mathf.PerlinNoise(x * 0.18f, y * 0.18f) * 0.7f + Mathf.PerlinNoise(x * 0.6f + 3f, y * 0.6f) * 0.3f;
                        var col = Color.Lerp(new Color(0.05f, 0.08f, 0.06f), new Color(0.13f, 0.19f, 0.12f), n);
                        tex.SetPixel(x, y, col);
                    }
                tex.Apply(true);
                created.Add(tex);
                laverMat = new Material(srcR.sharedMaterial) { name = "RMF_Laver", mainTexture = tex, color = Color.white };
                foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" })
                    if (laverMat.HasProperty(p)) laverMat.SetTexture(p, null);
                laverMat.DisableKeyword("_METALLICGLOSSMAP");
                laverMat.DisableKeyword("_EMISSION");
                if (laverMat.HasProperty("_Glossiness")) laverMat.SetFloat("_Glossiness", 0.45f);
                if (laverMat.HasProperty("_Metallic")) laverMat.SetFloat("_Metallic", 0f);
                created.Add(laverMat);
            }
            foreach (var r in obj.GetComponentsInChildren<Renderer>(true))
                if (!(r is ParticleSystemRenderer)) r.enabled = false;
            var prim = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cubeMesh = prim.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(prim);
            // 김 묶음: 반듯하게 겹친 정사각형 김 여러 장 + 노끈 십자 묶음 (아이콘처럼)
            if (twineMat == null)
            {
                twineMat = new Material(laverMat) { name = "RMF_Twine", mainTexture = null, color = new Color(0.66f, 0.52f, 0.32f) };
                if (twineMat.HasProperty("_Glossiness")) twineMat.SetFloat("_Glossiness", 0.1f);
                created.Add(twineMat);
            }
            var upAx = b.size.x <= b.size.y && b.size.x <= b.size.z ? Vector3.right : (b.size.y <= b.size.z ? Vector3.up : Vector3.forward);
            var baseRot = Quaternion.FromToRotation(Vector3.up, upAx);
            float sheetT = size * 0.008f;
            int sheets = 7;
            float stackH = sheets * sheetT * 1.15f;
            Action<string, Vector3, Vector3, float, Material> part = (name, pos, scale, yaw, mat) =>
            {
                var g = new GameObject(name);
                g.layer = mf.gameObject.layer;
                g.transform.SetParent(mf.transform, false);
                g.AddComponent<MeshFilter>().sharedMesh = cubeMesh;
                g.AddComponent<MeshRenderer>().sharedMaterial = mat;
                var r = baseRot * Quaternion.Euler(0f, yaw, 0f);
                g.transform.localRotation = r;
                g.transform.localScale = scale;
                g.transform.localPosition = b.center + baseRot * pos;
            };
            var rnd = new System.Random(7);
            for (int i = 0; i < sheets; i++)
            {
                float jx = ((float)rnd.NextDouble() - 0.5f) * size * 0.025f, jz = ((float)rnd.NextDouble() - 0.5f) * size * 0.025f;
                float yaw = ((float)rnd.NextDouble() - 0.5f) * 3f;
                part("RMF_LaverSheet" + i, new Vector3(jx, i * sheetT * 1.15f - stackH * 0.5f, jz), new Vector3(size, sheetT, size * 0.92f), yaw, laverMat);
            }
            float tw = size * 0.05f, th = stackH + size * 0.012f;
            part("RMF_Twine0", Vector3.zero, new Vector3(size * 1.015f, th, tw), 0f, twineMat);
            part("RMF_Twine1", Vector3.zero, new Vector3(tw, th, size * 0.935f), 0f, twineMat);
            part("RMF_TwineKnot", new Vector3(0f, stackH * 0.5f + size * 0.01f, 0f), new Vector3(size * 0.09f, size * 0.03f, size * 0.09f), 45f, twineMat);
        }

        public static float SteamAmount = 0.3f;  // 김 양 (0=없음, 1=원래 게임만큼)
        public static bool IconStyle = false;     // true: 손에 아이콘 그림, false: 그릇 모델
        public static float IconScale = 1.0f;   // 그릇 폭 대비 아이콘 카드 크기
        public static float IconLight = 1.6f;    // 주변 밝기 반영 세기

        public static void AddIconCard(GameObject obj, Sprite sprite)
        {
            var mf = obj.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh != null).OrderByDescending(m => m.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            Transform parent = mf != null ? mf.transform : obj.transform;
            var mb = mf != null ? mf.sharedMesh.bounds : new Bounds(Vector3.zero, Vector3.one * 0.2f);
            var models = obj.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToArray();
            var card = new GameObject("RMF_IconCard");
            card.layer = parent.gameObject.layer;
            card.transform.SetParent(parent, false);
            card.transform.localPosition = mb.center - Vector3.up * mb.size.y * 0.15f;
            var sr = card.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float sw = Mathf.Max(0.0001f, sprite.bounds.size.x);
            float want = Mathf.Max(mb.size.x, mb.size.z) * IconScale;
            card.transform.localScale = Vector3.one * (want / sw);
            card.AddComponent<RmfIconCard>().Init(models, sr);
        }

        [ConsoleCommand("rmf_steam", "Raft More Foods: rmf_steam <0~1> - 요리 김(연기) 양 조절 (0=없음, 1=원래만큼)")]
        public static string CmdSteam(string[] args)
        {
            float f;
            if (args.Length >= 1 && float.TryParse(args[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)) SteamAmount = Mathf.Clamp01(f);
            return "김 양: " + SteamAmount;
        }

        [ConsoleCommand("rmf_style", "Raft More Foods: rmf_style <icon|bowl> [크기] [밝기] - 손에 든 요리 모습 전환 (개발용)")]
        public static string CmdStyle(string[] args)
        {
            if (!DevMode) return DevOnlyMsg;
            if (args.Length >= 1) IconStyle = args[0].ToLowerInvariant() != "bowl";
            float f;
            if (args.Length >= 2 && float.TryParse(args[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)) IconScale = f;
            if (args.Length >= 3 && float.TryParse(args[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f)) IconLight = f;
            return "손에 든 모습: " + (IconStyle ? "아이콘 그림" : "그릇 모델") + ", 크기 " + IconScale + ", 밝기 " + IconLight;
        }

        [ConsoleCommand("rmf_tune", "Raft More Foods: rmf_tune <높이 0~1> <반지름 0~0.5> [회전 각도] - 국물 원판 위치 조정 (개발용)")]
        public static string CmdTune(string[] args)
        {
            if (!DevMode) return DevOnlyMsg;
            float h, r;
            if (args.Length >= 1 && float.TryParse(args[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out h)) DiscHeight = h;
            if (args.Length >= 2 && float.TryParse(args[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out r)) DiscRadius = r;
            float rot;
            if (args.Length >= 3 && float.TryParse(args[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rot)) DiscRotation = rot;
            foreach (var kv in discs) if (kv.Key != null) PlaceDisc(kv.Key, kv.Value);
            return "국물 원판: 높이 " + DiscHeight + ", 반지름 " + DiscRadius + ", 회전 " + DiscRotation;
        }

        // ---------------- 개발용: 게임을 끄지 않고 그림·설정 바로 반영 ----------------
        // 폴더: (Raft 저장 폴더)/RMF_dev  - soup_<id>.png, icon_<id>.png, recipe_<id>.png, settings.txt
        public static string DevDir { get { return System.IO.Path.Combine(Application.persistentDataPath, "RMF_dev"); } }
        // 0.7.33: 치트·개발용 명령은 개발 폴더(RMF_dev)가 있는 PC에서만 동작. 일반 배포 사용자는 쓸 수 없음
        public static bool DevMode { get { try { return System.IO.Directory.Exists(DevDir); } catch { return false; } } }
        public const string DevOnlyMsg = "Raft More Foods: developer-only command (개발용 명령이라 일반 버전에서는 쓸 수 없어요)";

        // 모드에 들어 있는 파일 목록 (빌드 때 files.txt 로 만듦). 없는 파일을 읽으려 하면 모드 로더가 오류로 기록하고
        // 화면 오른쪽 아래에 "An error occurred!" 알림을 띄우므로, 목록에 있는 파일만 읽음
        static HashSet<string> embeddedFiles; static bool embeddedListMissing;
        public static HashSet<string> EmbeddedFiles { get {
            if (embeddedFiles == null) { embeddedFiles = new HashSet<string>(); try { var b = instance.GetEmbeddedFileBytes("files.txt"); if (b != null) { foreach (var l in System.Text.Encoding.UTF8.GetString(b).Split('\n')) if (l.Trim().Length > 0) embeddedFiles.Add(l.Trim()); } else embeddedListMissing = true; } catch { embeddedListMissing = true; } }
            return embeddedFiles; } }
        public static HashSet<string> EmbeddedModels { get { return EmbeddedFiles; } }
        public static byte[] Embedded(string name)
        {
            if (!EmbeddedFiles.Contains(name) && !embeddedListMissing) return null;
            try { return instance.GetEmbeddedFileBytes(name); } catch { return null; }
        }

        public static byte[] DevFile(string name)
        {
            try
            {
                var p = System.IO.Path.Combine(DevDir, name);
                return System.IO.File.Exists(p) ? System.IO.File.ReadAllBytes(p) : null;
            }
            catch { return null; }
        }

        // 0.7.19: tpl. 설정이 바뀌면 손에 드는 물체를 새 원래 아이템에서 다시 복제 (게임을 다시 켜지 않고 시험)
        static readonly Dictionary<HeldSpec, Item_Base> origTpl = new Dictionary<HeldSpec, Item_Base>();
        public static int RebuildHeldAll()
        {
            var player = RAPI.GetLocalPlayer();
            if (player == null) return 0;
            var controller = player.PlayerItemManager.useItemController;
            var dict = Traverse.Create(controller).Field("connectionDictionary").GetValue<Dictionary<string, ItemConnection>>();
            int n = 0;
            foreach (var spec in heldSpecs.ToList())
            {
                if (spec.item == null || spec.template == null || !spec.item.UniqueName.StartsWith("RMF_")) continue;
                var id = Mastery.Rid(spec.item.UniqueName);
                Item_Base orig; if (!origTpl.TryGetValue(spec, out orig)) orig = spec.template;
                string tn; var target = Models.TplOverride.TryGetValue(id, out tn) ? (V(tn) ?? orig) : orig;
                if (target == spec.template) continue;
                if (!origTpl.ContainsKey(spec)) origTpl[spec] = spec.template;
                spec.template = target;
                string af; Models.ApplyAnim(id, target == orig && Models.AnimFrom.TryGetValue(id, out af) ? af : target.UniqueName);
                try { Traverse.Create(player.PlayerItemManager).Method("SelectUsable", new[] { typeof(Item_Base) }, new object[] { null }).GetValue(); } catch { }
                var old = controller.allConnections.FirstOrDefault(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == spec.item.UniqueIndex);
                if (old != null)
                {
                    if (old.obj != null) Destroy(old.obj);
                    if (old.objs != null) foreach (var o in old.objs) if (o != null) Destroy(o);
                    controller.allConnections.Remove(old);
                    if (dict != null) dict.Remove(spec.item.UniqueName);
                }
                n++;
            }
            if (n > 0) Patch_HeldItems.Prefix(player);
            return n;
        }

        // 0.7.22: 아이템은 음료(유리잔, 마시면 잔이 돌아옴)인데 손에는 국 그릇처럼 드는 음료. 손 모양은 dishes.txt 의 tpl.<id>=Claybowl_VegetableSoup
        public static readonly HashSet<string> BowlLookDrinks = new HashSet<string> { "hwachae" };

        public static string DevReload()
        {
            var log = new List<string>();
            // 예전 모델·그림·재질은 맨 처음에 한 번만 지우고, 아래에서 모두 새로 만듦 (중간에 지우면 방금 만든 것까지 사라짐)
            PlateRelief.ClearCache();
            Models.ClearGlbCache();
            Shapes.ClearCache();
            // 설정
            var st = DevFile("settings.txt");
            ApplyDescriptions();
            Models.LoadDefaultPoses();
            PlateRelief.LoadDefaults();
            if (st != null)
            {
                foreach (var raw in System.Text.Encoding.UTF8.GetString(st).Split('\n'))
                {
                    if (Models.ParsePoseLine(raw)) continue;
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || !line.Contains("=")) continue;
                    var k = line.Substring(0, line.IndexOf('=')).Trim().ToLowerInvariant();
                    var v = line.Substring(line.IndexOf('=') + 1).Trim();
                    float f;
                    bool num = float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f);
                    if (k == "style") IconStyle = v.ToLowerInvariant() != "bowl";
                    else if (k == "handbone") RmfFollow.HandBoneName = v;
                    else if (k.StartsWith("drink.")) Dishes.DrinkColor[k.Substring(6)] = Dishes.Hex(v);
                    else if (k == "drinkkeys") Dishes.LiquidKeys = v;
                    else if (k == "drinkprops") Dishes.DrinkProps = v;
                    else if (k.StartsWith("compose.")) PlateRelief.Compose[k.Substring(8)] = v;
                    else if (k.StartsWith("glass.")) Dishes.GlassCompose[k.Substring(6)] = v;
                    else if (k.StartsWith("soup.")) SoupCompose[k.Substring(5)] = v;
                    else if (k.StartsWith("cold.")) { if (v == "1") PlateRelief.Cold.Add(k.Substring(5)); else PlateRelief.Cold.Remove(k.Substring(5)); }
                    else if (k.StartsWith("heap.")) { float hv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hv)) PlateRelief.Heap[k.Substring(5)] = hv; }
                    else if (k == "foodr" || k == "basey" || k == "lift") { float hv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hv)) { if (k == "foodr") PlateRelief.FoodR = hv; else if (k == "basey") PlateRelief.BaseY = hv; else PlateRelief.Lift = hv; } }
                    else if (k == "platesub") { float hv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hv)) PlateRelief.PlateSub = (int)hv; }
                    else if (k.StartsWith("flat.")) { float fv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fv)) Models.FlatScale[k.Substring(5)] = fv; }
                    else if (k.StartsWith("anim.")) Models.ApplyAnim(k.Substring(5), v);
                    else if (k == "dexkey") { try { RmfDexUI.Hotkey = (KeyCode)Enum.Parse(typeof(KeyCode), v, true); } catch { } }
                    else if (k.StartsWith("wild.")) { var wp = v.Split(','); float w0, w1, w2; if (wp.Length == 3 && float.TryParse(wp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out w0) && float.TryParse(wp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out w1) && float.TryParse(wp[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out w2)) Models.WildTune[k.Substring(5)] = new Vector3(w0, w1, w2); }
                    else if (Models.ParseExtra(k, v)) { }
                    else if (k == "palmlerp") { float pl; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pl)) RmfFollow.PalmLerp = pl; }
                    else if (k.StartsWith("rot."))
                    {
                        var parts = v.Split(',');
                        float rx = 0, ry = 0, rz = 0;
                        if (parts.Length == 3 && float.TryParse(parts[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rx) && float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ry) && float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rz))
                            Models.ExtraRot[k.Substring(4)] = new Vector3(rx, ry, rz);
                    }
                    else if (!num) continue;
                    else if (k == "gloss") SoupGloss = f;
                    else if (k == "height") DiscHeight = f;
                    else if (k == "radius") DiscRadius = f;
                    else if (k == "rotation") DiscRotation = f;
                    else if (k == "steam") SteamAmount = f;
                    else if (k == "iconscale") IconScale = f;
                    else if (k.StartsWith("bright.")) SoupBright[k.Substring(7)] = f;
                    else if (k.StartsWith("scale.")) Models.ExtraScale[k.Substring(6)] = f;
                    else if (k.StartsWith("slot.")) Models.SlotScale[k.Substring(5)] = f;
                }
                log.Add("설정");
            }
            foreach (var kv in discs) if (kv.Key != null) PlaceDisc(kv.Key, kv.Value);
            try { int rb = RebuildHeldAll(); if (rb > 0) log.Add("손 모양 바꿈 " + rb); } catch (Exception e) { log.Add("손 모양 바꾸기 실패: " + e.Message); }
            try { ReapplyBowls(); } catch { }
            // 국물 그림 (밝기 설정이 바뀌었을 수 있으니 모두 다시)
            int soups = 0;
            foreach (var id in discMaterials.Keys.ToList())
            {
                Texture2D oldT; if (soupImages.TryGetValue(id, out oldT) && oldT != null) { created.Remove(oldT); Destroy(oldT); }
                soupImages.Remove(id);
                var t = SoupImage(id);
                var m = discMaterials[id];
                if (t != null && m != null) { m.mainTexture = t; ApplyWetLook(m); soups++; }
            }
            if (soups > 0) log.Add("국물 " + soups);
            // 아이콘
            int icons = 0;
            foreach (var kv in newItems)
            {
                var b = DevFile("icon_" + kv.Key + ".png");
                if (b == null) continue;
                var s = SpriteFromBytes(b, "RMF_dev_" + kv.Key);
                if (s != null) { kv.Value.settings_Inventory.Sprite = s; icons++; }
            }
            foreach (var p in recipePapers)
            {
                var id = p.UniqueName.Substring("RMF_Recipe_".Length);
                var b = DevFile("recipe_" + id + ".png");
                if (b == null) continue;
                var s = SpriteFromBytes(b, "RMF_dev_recipe_" + id);
                if (s != null) { p.settings_Inventory.Sprite = s; icons++; }
            }
            if (icons > 0) log.Add("아이콘 " + icons);
            // 재료 모델 다시 적용 (GLB 파일이나 회전·크기 설정이 바뀌었을 수 있음)
            int models = 0;
            foreach (var kv in Models.applied.ToList())
                if (kv.Key != null) { try { Models.Apply(kv.Key.gameObject, kv.Value); models++; } catch { } }
            if (models > 0) log.Add("재료 모델 " + models);
            int slotN = 0;
            foreach (var kv in Models.SlotModels.ToList()) if (kv.Key != null) { try { Models.ApplySlot(kv.Key, kv.Value); slotN++; } catch { } }
            foreach (var kv in Models.GrillModels.ToList()) if (kv.Key != null) { try { Models.ApplyGrill(kv.Key, kv.Value); slotN++; } catch { } }
            if (slotN > 0) log.Add("조리대 칸 모양 " + slotN);
            Dishes.ReapplyAll();
            // 지운 모델·그림이 실제로 메모리에서 빠지도록 정리
            created.RemoveAll(o => o == null);
            Resources.UnloadUnusedAssets();
            var msg = "[RaftMoreFoods] 바로 반영: " + (log.Count > 0 ? string.Join(", ", log.ToArray()) : "바뀐 것 없음");
            Debug.Log(msg);
            return msg;
        }

        static Sprite SpriteFromBytes(byte[] bytes, string name)
        {
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!tex.LoadImage(bytes)) { Destroy(tex); return null; }
            tex.name = name; tex.wrapMode = TextureWrapMode.Clamp;
            created.Add(tex);
            var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            s.name = name; created.Add(s);
            return s;
        }

        [ConsoleCommand("rmf_reload", "Raft More Foods: 개발 폴더(RMF_dev)의 그림·설정을 바로 반영")]
        public static string CmdReload(string[] args) { if (!DevMode) return DevOnlyMsg; return DevReload(); }

        // ---------------- 시험용 콘솔 명령 (F10) ----------------
        static PlayerInventory LocalInventory()
        {
            var p = RAPI.GetLocalPlayer();
            return p != null ? p.Inventory : null;
        }

        [ConsoleCommand("rmf_list", "Raft More Foods: 아이템 id 목록")]
        public static string CmdList(string[] args)
        {
            return "요리: " + string.Join(", ", Data.Dishes.Select(d => d.id + "(" + d.ko + ")").ToArray())
                + "\n재료: " + string.Join(", ", Data.Ingredients.Select(d => d.id + "(" + d.ko + ")").ToArray());
        }

        [ConsoleCommand("rmf_give", "Raft More Foods: rmf_give <id> [개수] - 새 아이템 받기 (id는 rmf_list)")]
        public static string CmdGive(string[] args)
        {
            if (!DevMode) return DevOnlyMsg;
            var inv = LocalInventory();
            if (inv == null) return "게임 안에서만 쓸 수 있어요.";
            if (args.Length == 0) return "사용법: rmf_give <id> [개수]";
            int n = 1;
            if (args.Length > 1) int.TryParse(args[1], out n);
            Item_Base it;
            if (!newItems.TryGetValue(args[0], out it)) return "없는 id예요: " + args[0];
            inv.AddItem(it.UniqueName, Math.Max(1, n));
            return it.settings_Inventory.DisplayName + " x" + Math.Max(1, n) + " 지급";
        }

        // 2단계 준비용: 원본 그릇·접시·잔의 손에 든 모델 구조와 텍스처를 파일로 남김
        [ConsoleCommand("rmf_dump", "Raft More Foods: 손에 든 모델 구조를 기록 (개발용)")]
        public static string CmdDump(string[] args)
        {
            if (!DevMode) return DevOnlyMsg;
            var p = RAPI.GetLocalPlayer();
            if (p == null) return "게임 안에서만 쓸 수 있어요.";
            var names = args.Length > 0 ? args : new[] { "Claybowl_VegetableSoup", "ClayPlate_SteakWithJam", "DrinkingGlass_SimpleSmoothie", "RMF_maeuntang" };
            var dir = System.IO.Path.Combine(Application.persistentDataPath, "RMF_dump");
            System.IO.Directory.CreateDirectory(dir);
            var sb = new System.Text.StringBuilder();
            var ctrl = p.PlayerItemManager.useItemController;
            foreach (var n in names)
            {
                var it = V(n);
                var c = it == null ? null : ctrl.allConnections.FirstOrDefault(x => x.inventoryItem != null && x.inventoryItem.UniqueIndex == it.UniqueIndex);
                sb.AppendLine("=== " + n + " (item " + (it != null ? it.UniqueName + "#" + it.UniqueIndex : "없음") + ")");
                if (c == null || c.obj == null) { sb.AppendLine("  connection 없음"); continue; }
                DumpTransform(c.obj.transform, "", sb, dir);
                if (c.objs != null) foreach (var o in c.objs) if (o != null) DumpTransform(o.transform, "[extra]", sb, dir);
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "dump.txt"), sb.ToString());
            Debug.Log("[RMF_DUMP] " + dir);
            return "기록 완료: " + dir;
        }

        static void DumpTransform(Transform t, string prefix, System.Text.StringBuilder sb, string dir)
        {
            var path = prefix + "/" + t.name;
            sb.AppendLine(path + " active=" + t.gameObject.activeSelf + " pos=" + t.localPosition.ToString("F3") + " rot=" + t.localEulerAngles.ToString("F1") + " scale=" + t.localScale.ToString("F3")
                + " comps=" + string.Join(",", t.GetComponents<Component>().Where(x => x != null).Select(x => x.GetType().Name).ToArray()));
            var mf = t.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            var smr = t.GetComponent<SkinnedMeshRenderer>();
            if (smr != null) mesh = smr.sharedMesh;
            if (mesh != null)
            {
                sb.AppendLine("   mesh=" + mesh.name + " verts=" + mesh.vertexCount + " sub=" + mesh.subMeshCount + " bounds=" + mesh.bounds.center.ToString("F3") + "/" + mesh.bounds.size.ToString("F3") + " readable=" + mesh.isReadable);
                if (mesh.isReadable)
                {
                    try
                    {
                        var o = new System.Text.StringBuilder();
                        foreach (var v in mesh.vertices) o.AppendLine("v " + v.x.ToString("F4") + " " + v.y.ToString("F4") + " " + v.z.ToString("F4"));
                        foreach (var uv in mesh.uv) o.AppendLine("vt " + uv.x.ToString("F4") + " " + uv.y.ToString("F4"));
                        for (int s = 0; s < mesh.subMeshCount; s++)
                        {
                            o.AppendLine("g sub" + s);
                            var tri = mesh.GetTriangles(s);
                            for (int i = 0; i < tri.Length; i += 3)
                                o.AppendLine("f " + (tri[i] + 1) + "/" + (tri[i] + 1) + " " + (tri[i + 1] + 1) + "/" + (tri[i + 1] + 1) + " " + (tri[i + 2] + 1) + "/" + (tri[i + 2] + 1));
                        }
                        System.IO.File.WriteAllText(System.IO.Path.Combine(dir, Safe(mesh.name) + ".obj"), o.ToString());
                    }
                    catch (Exception e) { sb.AppendLine("   obj 실패: " + e.Message); }
                }
            }
            var r = t.GetComponent<Renderer>();
            if (r != null)
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    var tex = m.HasProperty("_MainTex") ? m.mainTexture : null;
                    sb.AppendLine("   mat=" + m.name + " shader=" + m.shader.name + " tex=" + (tex != null ? tex.name + " " + tex.width + "x" + tex.height : "없음")
                        + (m.HasProperty("_Color") ? " color=" + m.color : "") + " props=" + string.Join(",", m.GetTexturePropertyNames()));
                    if (tex != null) SaveTexture(tex, System.IO.Path.Combine(dir, Safe(tex.name) + ".png"));
                }
            foreach (Transform ch in t) DumpTransform(ch, path, sb, dir);
        }

        static string Safe(string s) { foreach (var ch in System.IO.Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_'); return s; }

        static void SaveTexture(Texture tex, string file)
        {
            if (System.IO.File.Exists(file)) return;
            try
            {
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(tex, rt);
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var t2 = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                t2.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                t2.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                System.IO.File.WriteAllBytes(file, t2.EncodeToPNG());
                Object.Destroy(t2);
            }
            catch (Exception e) { Debug.LogWarning("[RMF_DUMP] 텍스처 저장 실패 " + tex.name + ": " + e.Message); }
        }

        [ConsoleCommand("rmf_giveall", "Raft More Foods: rmf_giveall <bowl|plate|drink|ingredient|paper> [쪽] - 종류별로 한 개씩 모두 받기")]
        public static string CmdGiveAll(string[] args)
        {
            if (!DevMode) return DevOnlyMsg;
            var inv = LocalInventory();
            if (inv == null) return "게임 안에서만 쓸 수 있어요.";
            var kind = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            List<Item_Base> list;
            switch (kind)
            {
                case "bowl": list = Data.Dishes.Where(d => d.container == "bowl").Select(d => Resolve("KK:" + d.id)).ToList(); break;
                case "plate": list = Data.Dishes.Where(d => d.container == "plate").Select(d => Resolve("KK:" + d.id)).ToList(); break;
                case "drink": list = Data.Dishes.Where(d => d.container == "glass").Select(d => Resolve("KK:" + d.id)).ToList(); break;
                case "ingredient": list = Data.Ingredients.Select(d => Resolve("KK:" + d.id)).ToList(); break;
                case "paper": list = recipePapers.ToList(); break;
                default:
                    return "사용법: rmf_giveall bowl (국 16종) / plate (접시 17종) / drink (음료 7종) / ingredient (재료·씨앗 13종) / paper 1~3 (레시피 종이, 15장씩)";
            }
            list = list.Where(x => x != null).ToList();
            if (kind == "paper")
            {
                int page = 1;
                if (args.Length > 1) int.TryParse(args[1], out page);
                page = Mathf.Clamp(page, 1, 3);
                list = list.Skip((page - 1) * 15).Take(15).ToList();
            }
            foreach (var it in list) inv.AddItem(it.UniqueName, 1);
            return list.Count + "개 지급: " + string.Join(", ", list.Select(x => x.settings_Inventory.DisplayName).ToArray()) + "\n가방이 꽉 차면 일부는 바닥에 떨어질 수 있어요.";
        }

        [ConsoleCommand("rmf_ingredients", "Raft More Foods: rmf_ingredients <요리 id> - 그 요리 재료 받기")]
        public static string CmdIngredients(string[] args)
        {
            if (!DevMode) return DevOnlyMsg;
            var inv = LocalInventory();
            if (inv == null) return "게임 안에서만 쓸 수 있어요.";
            if (args.Length == 0) return "사용법: rmf_ingredients <요리 id>";
            var d = Data.Dishes.FirstOrDefault(x => x.id == args[0]);
            if (d == null) return "없는 요리 id예요: " + args[0];
            var given = new List<string>();
            foreach (var c in d.cost)
            {
                var it = Resolve(c[0].Split('|')[0]);
                if (it == null) continue;
                int n = int.Parse(c[1]);
                inv.AddItem(it.UniqueName, n);
                given.Add(it.settings_Inventory.DisplayName + " x" + n);
            }
            return d.ko + " 재료 지급: " + string.Join(", ", given.ToArray());
        }
    }

    // ------------------------------------------------------------------
    // 새 재료 입체 모양: 원본 모델 자리에 맞춰 코드로 만든 저폴리곤 모양을 넣음
    // ------------------------------------------------------------------
    public static class Models
    {
        static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
        static readonly string[] ids = { "shrimp", "squid", "octopus", "tuna", "rice", "flour", "garlic", "onion", "cabbage", "seed_garlic", "seed_onion", "seed_cabbage" };
        static readonly Dictionary<string, bool> hasCache = new Dictionary<string, bool>();
        public static bool Has(string id)
        {
            if (ids.Contains(id) || GlbAlias.ContainsKey(id) || TexFx.ContainsKey(id) || Main.DevFile("model_" + id + ".glb") != null) return true;
            bool b; if (!hasCache.TryGetValue(id, out b)) { b = Main.EmbeddedModels.Contains("model_" + id + ".glb"); hasCache[id] = b; }
            return b;
        }

        // ---- 메시 조립 ----
        class Builder
        {
            public List<Vector3> v = new List<Vector3>(); public List<Vector3> n = new List<Vector3>();
            public List<List<int>> subs = new List<List<int>>();
            public List<int> Sub(int i) { while (subs.Count <= i) subs.Add(new List<int>()); return subs[i]; }

            // 중심 c, 반지름 r(축별)인 타원체. 위도 lat, 경도 lon 분할. ridge: 세로 골(마늘), squash: 아래 납작
            public void Ellipsoid(int sub, Vector3 c, Vector3 r, int lat = 10, int lon = 14, Quaternion? rot = null, float ridge = 0f, int ridges = 0)
            {
                var q = rot ?? Quaternion.identity; int b = v.Count;
                for (int i = 0; i <= lat; i++)
                {
                    float a = Mathf.PI * i / lat; float y = -Mathf.Cos(a), s = Mathf.Sin(a);
                    for (int j = 0; j <= lon; j++)
                    {
                        float t = 2 * Mathf.PI * j / lon; float k = 1f + (ridges > 0 ? ridge * Mathf.Abs(Mathf.Sin(t * ridges * 0.5f)) * s : 0f);
                        var p = new Vector3(Mathf.Cos(t) * s * k, y, Mathf.Sin(t) * s * k);
                        v.Add(c + q * Vector3.Scale(p, r));
                        n.Add((q * new Vector3(p.x / r.x, p.y / r.y, p.z / r.z)).normalized);
                    }
                }
                var tri = Sub(sub);
                for (int i = 0; i < lat; i++) for (int j = 0; j < lon; j++)
                    {
                        int a0 = b + i * (lon + 1) + j, a1 = a0 + lon + 1;
                        tri.Add(a0); tri.Add(a1); tri.Add(a0 + 1); tri.Add(a0 + 1); tri.Add(a1); tri.Add(a1 + 1);
                    }
            }

            // 점들을 따라가는 관(다리·더듬이·촉수). radii는 점마다 반지름
            public void Tube(int sub, Vector3[] pts, float[] radii, int sides = 7)
            {
                int b = v.Count;
                for (int i = 0; i < pts.Length; i++)
                {
                    var fwd = (i < pts.Length - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]).normalized;
                    var side = Vector3.Cross(fwd, Mathf.Abs(fwd.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                    var up = Vector3.Cross(side, fwd);
                    for (int j = 0; j <= sides; j++)
                    {
                        float t = 2 * Mathf.PI * j / sides; var d = side * Mathf.Cos(t) + up * Mathf.Sin(t);
                        v.Add(pts[i] + d * radii[i]); n.Add(d);
                    }
                }
                var tri = Sub(sub);
                for (int i = 0; i < pts.Length - 1; i++) for (int j = 0; j < sides; j++)
                    {
                        int a0 = b + i * (sides + 1) + j, a1 = a0 + sides + 1;
                        tri.Add(a0); tri.Add(a0 + 1); tri.Add(a1); tri.Add(a0 + 1); tri.Add(a1 + 1); tri.Add(a1);
                    }
            }

            public Mesh Build(string name)
            {
                // 양면으로 보이게 뒤집은 삼각형도 넣음 (방향 실수 방지)
                var m = new Mesh { name = name };
                if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(v); m.SetNormals(n);
                m.subMeshCount = subs.Count;
                for (int i = 0; i < subs.Count; i++)
                {
                    var t = new List<int>(subs[i]);
                    for (int k = 0; k < subs[i].Count; k += 3) { t.Add(subs[i][k]); t.Add(subs[i][k + 2]); t.Add(subs[i][k + 1]); }
                    m.SetTriangles(t, i);
                }
                m.RecalculateBounds();
                return m;
            }
        }

        static Vector3[] Arc(Vector3 from, Vector3 to, Vector3 bend, int count)
        {
            var p = new Vector3[count];
            for (int i = 0; i < count; i++) { float t = i / (count - 1f); p[i] = Vector3.Lerp(from, to, t) + bend * Mathf.Sin(t * Mathf.PI); }
            return p;
        }
        static float[] Taper(int count, float a, float b) { var r = new float[count]; for (int i = 0; i < count; i++) r[i] = Mathf.Lerp(a, b, i / (count - 1f)); return r; }

        // 길이 방향 = +Z, 위 = +Y, 길이 약 1
        static Mesh Make(string id, out Color[] colors, out float gloss)
        {
            var b = new Builder(); gloss = 0.15f;
            switch (id)
            {
                case "shrimp":
                    {
                        colors = new[] { new Color(0.62f, 0.68f, 0.72f), new Color(0.45f, 0.52f, 0.58f) }; gloss = 0.55f;
                        // 몸통: 꼬리(-Z)에서 머리(+Z)로 살짝 굽은 마디 6개
                        for (int i = 0; i < 6; i++)
                        {
                            float t = i / 5f; float z = Mathf.Lerp(-0.38f, 0.2f, t); float y = 0.08f * Mathf.Sin(t * Mathf.PI) ;
                            float r = Mathf.Lerp(0.07f, 0.12f, t);
                            b.Ellipsoid(0, new Vector3(0, y, z), new Vector3(r, r * 0.95f, 0.08f), 7, 10);
                        }
                        b.Ellipsoid(0, new Vector3(0, 0.06f, 0.33f), new Vector3(0.12f, 0.11f, 0.17f), 8, 12);         // 머리
                        b.Ellipsoid(1, new Vector3(0.06f, 0f, -0.5f), new Vector3(0.07f, 0.015f, 0.1f), 5, 8, Quaternion.Euler(0, -20, 0)); // 꼬리 부채
                        b.Ellipsoid(1, new Vector3(-0.06f, 0f, -0.5f), new Vector3(0.07f, 0.015f, 0.1f), 5, 8, Quaternion.Euler(0, 20, 0));
                        b.Tube(1, Arc(new Vector3(0.04f, 0.1f, 0.45f), new Vector3(0.18f, 0.2f, 0.95f), new Vector3(0, 0.08f, 0), 8), Taper(8, 0.012f, 0.004f), 5); // 더듬이
                        b.Tube(1, Arc(new Vector3(-0.04f, 0.1f, 0.45f), new Vector3(-0.16f, 0.22f, 0.9f), new Vector3(0, 0.08f, 0), 8), Taper(8, 0.012f, 0.004f), 5);
                        for (int i = 0; i < 5; i++) { float z = 0.02f + i * 0.06f; b.Tube(1, new[] { new Vector3(0.05f, -0.06f, z), new Vector3(0.09f, -0.16f, z + 0.02f) }, new[] { 0.01f, 0.006f }, 4); b.Tube(1, new[] { new Vector3(-0.05f, -0.06f, z), new Vector3(-0.09f, -0.16f, z + 0.02f) }, new[] { 0.01f, 0.006f }, 4); }
                        break;
                    }
                case "squid":
                    {
                        colors = new[] { new Color(0.93f, 0.82f, 0.84f), new Color(0.82f, 0.62f, 0.70f) }; gloss = 0.6f;
                        b.Tube(0, new[] { new Vector3(0, 0, -0.5f), new Vector3(0, 0, -0.38f), new Vector3(0, 0, -0.15f), new Vector3(0, 0, 0.08f) }, new[] { 0.015f, 0.09f, 0.12f, 0.11f }, 12); // 몸통
                        b.Ellipsoid(0, new Vector3(0.12f, 0, -0.42f), new Vector3(0.1f, 0.012f, 0.08f), 5, 8);   // 지느러미
                        b.Ellipsoid(0, new Vector3(-0.12f, 0, -0.42f), new Vector3(0.1f, 0.012f, 0.08f), 5, 8);
                        b.Ellipsoid(1, new Vector3(0, 0, 0.14f), new Vector3(0.09f, 0.08f, 0.08f), 7, 10);       // 머리
                        for (int i = 0; i < 8; i++)
                        {
                            float a = i * Mathf.PI / 4f; var o = new Vector3(Mathf.Cos(a) * 0.05f, Mathf.Sin(a) * 0.05f, 0.2f);
                            b.Tube(1, Arc(o, o + new Vector3(Mathf.Cos(a) * 0.06f, Mathf.Sin(a) * 0.06f, i % 4 == 0 ? 0.42f : 0.3f), new Vector3(Mathf.Cos(a + 1) * 0.04f, 0.03f, 0), 7), Taper(7, 0.022f, 0.006f), 5);
                        }
                        break;
                    }
                case "octopus":
                    {
                        colors = new[] { new Color(0.74f, 0.30f, 0.34f), new Color(0.86f, 0.55f, 0.55f) }; gloss = 0.55f;
                        b.Ellipsoid(0, new Vector3(0, 0.02f, -0.3f), new Vector3(0.2f, 0.18f, 0.24f), 9, 14);   // 머리
                        for (int i = 0; i < 8; i++)
                        {
                            float a = i * Mathf.PI / 4f + 0.2f; var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.6f, 0);
                            var p0 = new Vector3(0, 0, -0.12f) + dir * 0.1f;
                            var pts = new Vector3[9];
                            for (int k = 0; k < 9; k++) { float t = k / 8f; pts[k] = p0 + dir * (0.08f * t) + new Vector3(0, 0, 0.55f * t) + dir * (0.12f * Mathf.Sin(t * 3.2f)); }
                            b.Tube(i % 2, pts, Taper(9, 0.045f, 0.008f), 6);
                        }
                        break;
                    }
                case "rice":
                case "flour":
                case "seed_garlic":
                case "seed_onion":
                case "seed_cabbage":
                    {
                        bool seed = id.StartsWith("seed");
                        colors = new[] { id == "flour" ? new Color(0.9f, 0.88f, 0.82f) : new Color(0.74f, 0.6f, 0.42f), new Color(0.55f, 0.42f, 0.28f), id == "rice" ? new Color(0.96f, 0.95f, 0.9f) : id == "flour" ? new Color(0.98f, 0.97f, 0.94f) : new Color(0.35f, 0.25f, 0.15f) };
                        float s = seed ? 0.75f : 1f;
                        b.Ellipsoid(0, new Vector3(0, -0.08f, 0) * s, new Vector3(0.36f, 0.32f, 0.33f) * s, 9, 14, null, 0.04f, 8); // 자루
                        b.Tube(0, new[] { new Vector3(0, 0.18f, 0) * s, new Vector3(0, 0.3f, 0) * s, new Vector3(0, 0.36f, 0) * s }, new[] { 0.16f * s, 0.11f * s, 0.15f * s }, 12); // 목
                        b.Tube(1, new[] { new Vector3(0, 0.26f, 0) * s, new Vector3(0, 0.28f, 0) * s }, new[] { 0.125f * s, 0.125f * s }, 12);  // 끈
                        b.Ellipsoid(2, new Vector3(0, 0.36f, 0) * s, new Vector3(0.13f, 0.04f, 0.13f) * s, 5, 10); // 안에 든 쌀·가루·씨앗
                        break;
                    }
                case "garlic":
                    {
                        colors = new[] { new Color(0.95f, 0.92f, 0.88f), new Color(0.72f, 0.58f, 0.68f) };
                        b.Ellipsoid(0, new Vector3(0, -0.05f, 0), new Vector3(0.34f, 0.28f, 0.34f), 10, 18, null, 0.08f, 10);
                        b.Tube(1, new[] { new Vector3(0, 0.18f, 0), new Vector3(0, 0.32f, 0), new Vector3(0.02f, 0.42f, 0) }, new[] { 0.07f, 0.04f, 0.02f }, 8);
                        break;
                    }
                case "onion":
                    {
                        colors = new[] { new Color(0.78f, 0.52f, 0.25f), new Color(0.45f, 0.62f, 0.3f) };
                        b.Ellipsoid(0, Vector3.zero, new Vector3(0.36f, 0.32f, 0.36f), 10, 16);
                        b.Tube(0, new[] { new Vector3(0, 0.25f, 0), new Vector3(0, 0.36f, 0), new Vector3(0, 0.4f, 0) }, new[] { 0.08f, 0.04f, 0.02f }, 8);
                        b.Tube(1, new[] { new Vector3(0, 0.38f, 0), new Vector3(0.03f, 0.5f, 0), new Vector3(0.06f, 0.6f, 0) }, new[] { 0.025f, 0.02f, 0.01f }, 6);
                        break;
                    }
                case "cabbage":
                    {
                        colors = new[] { new Color(0.93f, 0.92f, 0.74f), new Color(0.62f, 0.78f, 0.42f) };
                        b.Ellipsoid(0, new Vector3(0, 0, 0), new Vector3(0.18f, 0.18f, 0.5f), 9, 14);
                        for (int i = 0; i < 4; i++) b.Ellipsoid(1, new Vector3(0, 0, 0.08f), new Vector3(0.2f, 0.2f, 0.42f), 7, 12, Quaternion.Euler(0, 0, i * 90f) * Quaternion.Euler(8f, 0, 0) , 0f, 0);
                        break;
                    }
                default: // tuna 등은 원본 생선을 쓰므로 여기 안 옴
                    colors = new[] { Color.gray };
                    b.Ellipsoid(0, Vector3.zero, new Vector3(0.3f, 0.3f, 0.5f));
                    break;
            }
            return b.Build("RMF_Model_" + id);
        }

        static Material Mat(Material template, Color c, float gloss, string key)
        {
            Material m;
            if (matCache.TryGetValue(key, out m) && m != null) return m;
            m = new Material(template) { name = "RMF_Mat_" + key, color = c, mainTexture = null };
            foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" })
                if (m.HasProperty(p)) m.SetTexture(p, null);
            m.DisableKeyword("_METALLICGLOSSMAP"); m.DisableKeyword("_EMISSION"); m.DisableKeyword("_NORMALMAP");
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            Main.created.Add(m); matCache[key] = m;
            return m;
        }

        // ---- GLB 모델 (AI로 만든 질감 있는 3D) ----
        public class GlbModel { public Mesh mesh; public Texture2D tex; public Vector3 size; }
        static readonly Dictionary<string, GlbModel> glbCache = new Dictionary<string, GlbModel>();
        public static readonly List<KeyValuePair<MeshFilter, string>> applied = new List<KeyValuePair<MeshFilter, string>>();
        static readonly Dictionary<MeshFilter, Mesh> originalMesh = new Dictionary<MeshFilter, Mesh>();
        static readonly Dictionary<MeshFilter, Material[]> originalMats = new Dictionary<MeshFilter, Material[]>();
        public static readonly Dictionary<string, Vector3> ExtraRot = new Dictionary<string, Vector3> {
            // 씨앗 주머니: 묶은 입구가 위로 오게 (청어처럼 손가락으로 집어 늘어뜨림)
            { "seed_garlic", new Vector3(180, -90, 0) }, { "seed_onion", new Vector3(180, -90, 0) }, { "seed_cabbage", new Vector3(180, -90, 0) }, { "seed_rice", new Vector3(180, -90, 0) } };
        public static readonly Dictionary<string, float> ExtraScale = new Dictionary<string, float>();

        // 바로 반영 때 예전 모델·질감·재질을 지워서 메모리가 쌓이지 않게 함
        public static void ClearGlbCache()
        {
            // 밭에 심긴 작물(plant_*)은 바로 반영 때 다시 만들지 않으므로 그대로 둠
            var seen = new HashSet<Object>();
            foreach (var kv in glbCache.ToList())
            {
                if (kv.Key.StartsWith("plant_") || kv.Key == "trap" || kv.Key.StartsWith("gulltrap") || kv.Key.StartsWith("epot_")) continue; // 통발·갈매기 덫·전기 냄비는 시작 때 한 번 만든 블록 모델이 그림을 계속 씀
                var g = kv.Value;
                if (g != null) { if (g.mesh != null && seen.Add(g.mesh)) Object.Destroy(g.mesh); if (g.tex != null && seen.Add(g.tex)) Object.Destroy(g.tex); }
                glbCache.Remove(kv.Key);
            }
            foreach (var k in matCache.Keys.Where(k => k.StartsWith("glb_")).ToList()) { if (matCache[k] != null) Object.Destroy(matCache[k]); matCache.Remove(k); }
        }

        // 손에 든 자세: 1인칭(fp)·3인칭(tp)별 위치(원본 기준 m)·회전(도)·크기(배)
        public struct Pose
        {
            public Vector3 pos, rot; public float scale;
            public static readonly Pose Identity = new Pose { pos = Vector3.zero, rot = Vector3.zero, scale = 1f };
        }
        public static readonly Dictionary<string, Pose> Poses = new Dictionary<string, Pose>();
        public static readonly Dictionary<string, bool> Snap = new Dictionary<string, bool>();
        public static readonly HashSet<string> DefaultSnap = new HashSet<string>();
        // 들기 동작을 빌려 올 아이템: 감자·비트·해조류는 3인칭에서 물체 자체를 이름으로 움직여서, 복제본이 손에 안 붙음.
        // 생선 들기 동작은 손이 물체 쪽으로 오므로 복제본도 손에 붙음.
        // 0.7.19: 손에 드는 모양을 빌려 올 원래 아이템 바꾸기(tpl.<재료>=원래아이템) / 손가락 더 굽히기(curl.<재료>=축x,y,z;엄지,검지,중지,약지,새끼 각도)
        public static readonly Dictionary<string, string> TplOverride = new Dictionary<string, string>();
        public static readonly Dictionary<string, float[]> Curl = new Dictionary<string, float[]>();
        public static bool ParseExtra(string k, string v)
        {
            if (k.StartsWith("tpl.")) { TplOverride[k.Substring(4)] = v; return true; }
            if (k.StartsWith("grillyaw.")) { float yv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out yv)) GrillYaw[k.Substring(9)] = yv; return true; }
            if (k.StartsWith("food."))
            {
                // 0.7.35: food.<재료>=허기,보너스허기,갈증,보너스갈증 (요리 안 하고 먹는 재료·구이의 배부름)
                var fp = v.Split(','); var fv4 = new float[4]; int okn = 0;
                for (int fi = 0; fi < 4 && fi < fp.Length; fi++) if (float.TryParse(fp[fi], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out fv4[fi])) okn++;
                if (okn >= 1) { FoodOverride[k.Substring(5)] = fv4; ApplyFood(k.Substring(5)); }
                return true;
            }
            if (k.StartsWith("texfx."))
            {
                var tp = v.Split(';'); var ic = System.Globalization.CultureInfo.InvariantCulture; var ns = System.Globalization.NumberStyles.Float;
                var fd = new TexFxDef { src = tp[0].Trim(), col = new Color(0.55f, 0.27f, 0.12f), mix = 0.6f, chr = 0.25f, bright = 1f };
                Color hc; if (tp.Length > 1 && ColorUtility.TryParseHtmlString(tp[1].Trim(), out hc)) fd.col = hc;
                float fv; if (tp.Length > 2 && float.TryParse(tp[2], ns, ic, out fv)) fd.mix = fv;
                if (tp.Length > 3 && float.TryParse(tp[3], ns, ic, out fv)) fd.chr = fv;
                if (tp.Length > 4 && float.TryParse(tp[4], ns, ic, out fv)) fd.bright = fv;
                if (tp.Length > 5 && float.TryParse(tp[5], ns, ic, out fv)) fd.marks = fv;
                if (tp.Length > 6 && float.TryParse(tp[6], ns, ic, out fv)) fd.markW = fv;
                TexFx[k.Substring(6)] = fd; return true;
            }
            if (k.StartsWith("slotpos.") || k.StartsWith("grillpos."))
            {
                var pp = v.Split(','); float px = 0, py = 0, pz = 0;
                if (pp.Length == 3 && float.TryParse(pp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out px) && float.TryParse(pp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out py) && float.TryParse(pp[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pz))
                    (k.StartsWith("slotpos.") ? SlotPos : GrillPos)[k.Substring(k.IndexOf('.') + 1)] = new Vector3(px, py, pz);
                return true;
            }
            if (k.StartsWith("grill.")) { float gv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gv)) GrillScale[k.Substring(6)] = gv; return true; }
            if (k.StartsWith("grillheadi.")) { var lv = new List<Vector3>(); foreach (var part in v.Split(';')) { var hp = part.Split(':'); float hy, hd; if (hp.Length == 2 && float.TryParse(hp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hy) && float.TryParse(hp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hd)) lv.Add(new Vector3(hd, hy / 100f, 0)); else if (hp.Length == 1 && float.TryParse(hp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hd)) lv.Add(new Vector3(hd, -1f, 0)); } GrillHeadDeg["i." + k.Substring(11)] = lv; return true; }
            if (k.StartsWith("plantlook.")) { PlantLook[k.Substring(10)] = v.Trim(); return true; }
            if (k.StartsWith("plantpods.")) { int pn0; if (int.TryParse(v, out pn0)) PlantPods[k.Substring(10)] = pn0; return true; }
            if (k == "podlen" || k == "podrad") { float pf0; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out pf0)) { if (k == "podlen") PodLen = pf0; else PodRad = pf0; } return true; }
            if (k.StartsWith("grillmodel.")) { GrillModelAlias[k.Substring(11)] = v.Trim(); return true; }
            if (k.StartsWith("grilltophead.")) { float th; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out th)) GrillTopHead[k.Substring(13)] = th; return true; }
            if (k.StartsWith("grillhead.") || k.StartsWith("grillheadbig.")) { bool bg = k.StartsWith("grillheadbig."); var lv = new List<Vector3>(); foreach (var part in v.Split(';')) { var hp = part.Split(':'); float hy, hd; if (hp.Length == 2 && float.TryParse(hp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hy) && float.TryParse(hp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hd)) lv.Add(new Vector3(hd, hy / 100f, 0)); } GrillHeadDeg[(bg ? "big." : "") + k.Substring(bg ? 13 : 10)] = lv; return true; }
            if (k.StartsWith("grillalign.")) { float ga; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ga)) GrillAlignOff[k.Substring(11)] = ga; return true; }
            if (k.StartsWith("grillsurface.")) { var lv = new List<Vector3>(); foreach (var part in v.Split(';')) { var hp = part.Split(':'); if (hp.Length != 2) continue; var xz = hp[1].Split(','); float hy, hx, hz; if (xz.Length == 2 && float.TryParse(hp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hy) && float.TryParse(xz[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hx) && float.TryParse(xz[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hz)) lv.Add(new Vector3(hx / 100f, hy / 100f, hz / 100f)); } GrillSurface[k.Substring(13)] = lv; return true; }
            if (k.StartsWith("grillbigshift.")) { var gq = v.Split(','); float bx, bz; if (gq.Length >= 2 && float.TryParse(gq[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out bx) && float.TryParse(gq[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out bz)) GrillBigShift[k.Substring(14)] = new Vector2(bx, bz); return true; }
            if (k.StartsWith("grillshift.")) { var gp2 = v.Split(','); float sx, sz; if (gp2.Length >= 2 && float.TryParse(gp2[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sx) && float.TryParse(gp2[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sz)) GrillShift[k.Substring(11)] = new Vector2(sx, sz); return true; }
                    if (k == "grillpull") { float gp; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gp)) GrillPull = Mathf.Clamp01(gp); return true; }
                    if (k.StartsWith("grilllift.")) { float gv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gv)) GrillLift[k.Substring(10)] = gv; return true; }
            if (k.StartsWith("grillrot."))
            {
                var gp = v.Split(','); float gx = 0, gy = 0, gz = 0;
                if (gp.Length == 3 && float.TryParse(gp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gx) && float.TryParse(gp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gy) && float.TryParse(gp[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gz))
                    GrillRot[k.Substring(9)] = new Vector3(gx, gy, gz);
                return true;
            }
            if (k == "slotfacing") { float sf; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sf)) SlotFacing = sf; return true; }
            if (k.StartsWith("slotlift.")) { float lf; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out lf)) SlotLift[k.Substring(9)] = lf; return true; }
            if (k.StartsWith("slotrot."))
            {
                var p = v.Split(','); float x = 0, y = 0, z = 0;
                if (p.Length == 3 && float.TryParse(p[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x) && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out y) && float.TryParse(p[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out z))
                    SlotRot[k.Substring(8)] = new Vector3(x, y, z);
                return true;
            }
            if (k.StartsWith("curl."))
            {
                var parts = v.Split(';'); var ax = parts[0].Split(','); var dg = parts.Length > 1 ? parts[1].Split(',') : new string[0];
                var f = new float[8];
                for (int i = 0; i < 3 && i < ax.Length; i++) float.TryParse(ax[i].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f[i]);
                for (int i = 0; i < 5 && i < dg.Length; i++) float.TryParse(dg[i].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f[3 + i]);
                Curl[k.Substring(5)] = f; return true;
            }
            return false;
        }
        public static readonly Dictionary<string, string> AnimFrom = new Dictionary<string, string> { { "seed_garlic", "Raw_Herring" }, { "seed_onion", "Raw_Herring" }, { "seed_cabbage", "Raw_Herring" }, { "seed_rice", "Raw_Herring" } };

        public static void ApplyAnim(string id, string fromName)
        {
            Item_Base item, from = Main.V(fromName);
            if (from == null || !Main.newItems.TryGetValue(id, out item) || item == null) return;
            var t = Traverse.Create(item.settings_usable);
            t.Field("animationOnSelect").SetValue(from.settings_usable.AnimationOnSelect);
            t.Field("forceAnimationIndex").SetValue(from.settings_usable.ForceAnimationIndex);
            // 0.9: 명인 요리도 같은 손 동작 (빠지면 원래 그릇 동작으로 남아 손이 화면 아래로 내려가 보였음)
            Item_Base mi;
            if (Mastery.MasterItems.TryGetValue(id, out mi) && mi != null)
            {
                var tm = Traverse.Create(mi.settings_usable);
                tm.Field("animationOnSelect").SetValue(from.settings_usable.AnimationOnSelect);
                tm.Field("forceAnimationIndex").SetValue(from.settings_usable.ForceAnimationIndex);
            }
        }
        static bool posesLoaded;

        public static Pose GetPose(string id, bool tp)
        {
            if (!posesLoaded) LoadDefaultPoses();
            Pose p;
            return Poses.TryGetValue((tp ? "tp." : "fp.") + id, out p) ? p : Pose.Identity;
        }
        public static bool GetSnap(string id, bool def) { bool b; return Snap.TryGetValue(id, out b) ? b : def; }

        public static void LoadDefaultPoses()
        {
            posesLoaded = true;
            Poses.Clear(); Snap.Clear();
            try
            {
                var b = Main.Embedded("poses.txt");
                if (b != null) foreach (var line in System.Text.Encoding.UTF8.GetString(b).Split('\n')) ParsePoseLine(line);
            }
            catch { }
        }

        public static bool ParsePoseLine(string raw)
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("#") || !line.Contains("=")) return false;
            var k = line.Substring(0, line.IndexOf('=')).Trim().ToLowerInvariant();
            var v = line.Substring(line.IndexOf('=') + 1).Trim();
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            if (k.StartsWith("snap.")) { Snap[k.Substring(5)] = v == "1" || v == "true"; return true; }
            if (!(k.StartsWith("fp.") || k.StartsWith("tp."))) return false;
            var parts = v.Split(',');
            var f = new float[] { 0, 0, 0, 0, 0, 0, 1 };
            for (int i = 0; i < parts.Length && i < 7; i++) float.TryParse(parts[i].Trim(), System.Globalization.NumberStyles.Float, ci, out f[i]);
            Poses[k] = new Pose { pos = new Vector3(f[0], f[1], f[2]), rot = new Vector3(f[3], f[4], f[5]), scale = f[6] <= 0 ? 1f : f[6] };
            return true;
        }

        // 구운 해산물은 날 모델을 쓰고 색만 굽힌 색으로
        // 구운 해산물은 이제 전용 GLB(grilled_*.glb)가 있어 별칭을 쓰지 않음
        public static readonly Dictionary<string, string> GlbAlias = new Dictionary<string, string>();
        public static readonly Dictionary<string, Color> Tint = new Dictionary<string, Color> {
            { "cabbage", new Color(0.86f, 0.9f, 0.82f) } };

        // 0.7.35: texfx.<id>=<원본 모델>;#RRGGBB;섞기;그을림;밝기  예) 구운 문어 = 날 문어 모델 + 구운 색
        public static readonly Dictionary<string, float[]> FoodOverride = new Dictionary<string, float[]>();
        public static void ApplyFood(string id)
        {
            float[] fv; Item_Base it;
            if (!FoodOverride.TryGetValue(id, out fv) || !Main.newItems.TryGetValue(id, out it) || it == null) return;
            var t = Traverse.Create(it.settings_consumeable);
            t.Field("hungerYield").SetValue(fv[0]); t.Field("bonusHungerYield").SetValue(fv[1]);
            t.Field("thirstYield").SetValue(fv[2]); t.Field("bonusThirstYield").SetValue(fv[3]);
            Item_Base mi; float em = Mastery.EffectMul;
            if (Mastery.MasterItems.TryGetValue(id, out mi) && mi != null)
            {
                var tm = Traverse.Create(mi.settings_consumeable);
                tm.Field("hungerYield").SetValue(fv[0] * em); tm.Field("bonusHungerYield").SetValue(fv[1] * em);
                tm.Field("thirstYield").SetValue(fv[2] * em); tm.Field("bonusThirstYield").SetValue(fv[3] * em);
            }
        }
        public class TexFxDef { public string src; public Color col; public float mix, chr, bright, marks, markW = 0.12f; }
        public static readonly Dictionary<string, TexFxDef> TexFx = new Dictionary<string, TexFxDef>();
        static Texture2D FxTex(Texture2D t, TexFxDef fx, string id, Mesh mesh = null)
        {
            if (t == null) return null;
            Color32[] px; try { px = t.GetPixels32(); } catch { return t; }
            int w = t.width, h = t.height;
            // 0.7.35: 석쇠 자국·그을림을 그림 파일 위치가 아니라 모델 몸 위치로 계산(조각난 질감에서도 몸을 가로지르는 사선)
            float[] mk = null, bn = null;
            if (mesh != null)
            {
                var verts = mesh.vertices; var uvs = mesh.uv; var tris = mesh.triangles;
                if (uvs != null && uvs.Length == verts.Length)
                {
                    var bnd = mesh.bounds; var sz = bnd.size;
                    int a0 = sz.x >= sz.y && sz.x >= sz.z ? 0 : (sz.y >= sz.z ? 1 : 2);
                    int a2 = sz.x <= sz.y && sz.x <= sz.z ? 0 : (sz.y <= sz.z ? 1 : 2);
                    int a1 = 3 - a0 - a2;
                    float L = Mathf.Max(sz[a0], 0.0001f);
                    mk = new float[w * h]; bn = new float[w * h];
                    for (int i = 0; i < mk.Length; i++) { mk[i] = -1f; bn[i] = -1f; }
                    for (int ti = 0; ti + 2 < tris.Length; ti += 3)
                    {
                        int i0 = tris[ti], i1 = tris[ti + 1], i2 = tris[ti + 2];
                        Vector2 p0 = new Vector2(uvs[i0].x * w, uvs[i0].y * h), p1 = new Vector2(uvs[i1].x * w, uvs[i1].y * h), p2 = new Vector2(uvs[i2].x * w, uvs[i2].y * h);
                        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x))) - 1), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x))) + 1);
                        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y))) - 1), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y))) + 1);
                        float den = (p1.y - p2.y) * (p0.x - p2.x) + (p2.x - p1.x) * (p0.y - p2.y);
                        if (Mathf.Abs(den) < 1e-6f) continue;
                        for (int yy = y0; yy <= y1; yy++) for (int xx = x0; xx <= x1; xx++)
                        {
                            float cx = xx + 0.5f, cy = yy + 0.5f;
                            float l0 = ((p1.y - p2.y) * (cx - p2.x) + (p2.x - p1.x) * (cy - p2.y)) / den;
                            float l1 = ((p2.y - p0.y) * (cx - p2.x) + (p0.x - p2.x) * (cy - p2.y)) / den;
                            float l2 = 1f - l0 - l1;
                            if (l0 < -0.08f || l1 < -0.08f || l2 < -0.08f) continue;
                            var p = verts[i0] * l0 + verts[i1] * l1 + verts[i2] * l2;
                            float s0 = (p[a0] - bnd.min[a0]) / L, s1 = (p[a1] - bnd.min[a1]) / L, s2 = (p[a2] - bnd.min[a2]) / L;
                            int idx = yy * w + xx;
                            if (fx.marks > 0f)
                            {
                                float u1 = Mathf.Repeat((s0 + s1) * fx.marks, 1f), u2 = Mathf.Repeat((s0 - s1) * fx.marks, 1f);
                                float m1 = Mathf.Clamp01(1f - Mathf.Abs(u1 - 0.5f) / (fx.markW * 0.5f)), m2 = Mathf.Clamp01(1f - Mathf.Abs(u2 - 0.5f) / (fx.markW * 0.5f));
                                mk[idx] = Mathf.Max(mk[idx], Mathf.Max(m1, m2));
                            }
                            bn[idx] = Mathf.PerlinNoise(s0 * 7f + 3.1f, s1 * 7f + s2 * 3f) * 0.65f + Mathf.PerlinNoise(s0 * 26f + 9f, s1 * 26f + s2 * 13f) * 0.35f;
                        }
                    }
                }
            }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                int i = y * w + x; var c = (Color)px[i];
                float l = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b;
                var baked = new Color(fx.col.r * (0.45f + 0.9f * l), fx.col.g * (0.45f + 0.9f * l), fx.col.b * (0.45f + 0.9f * l));
                var o = Color.Lerp(c, baked, fx.mix);
                float n = bn != null && bn[i] >= 0f ? bn[i] : Mathf.PerlinNoise(x * 0.045f + 3.1f, y * 0.045f + 7.7f) * 0.7f + Mathf.PerlinNoise(x * 0.18f, y * 0.18f) * 0.3f;
                float burn = Mathf.Clamp01((n - (1f - fx.chr)) / Mathf.Max(0.05f, fx.chr)) * 0.75f;
                o = Color.Lerp(o, new Color(0.35f, 0.12f, 0.04f), burn);
                if (mk != null && mk[i] > 0f) o = Color.Lerp(o, new Color(0.2f, 0.07f, 0.03f), Mathf.Clamp01(mk[i] * 1.5f) * 0.85f);
                else if (mk == null && fx.marks > 0f)
                {
                    float sp = Mathf.Max(4f, w / fx.marks);
                    float u1 = Mathf.Repeat(x + y, sp) / sp, u2 = Mathf.Repeat(x - y, sp) / sp;
                    float mm = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(u1 - 0.5f) / (fx.markW * 0.5f)), Mathf.Clamp01(1f - Mathf.Abs(u2 - 0.5f) / (fx.markW * 0.5f)));
                    o = Color.Lerp(o, new Color(0.16f, 0.06f, 0.03f), Mathf.Clamp01(mm * 1.4f) * 0.8f);
                }
                o *= fx.bright;
                px[i] = new Color(Mathf.Clamp01(o.r), Mathf.Clamp01(o.g), Mathf.Clamp01(o.b), c.a);
            }
            var nt = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "RMF_Fx_" + id };
            nt.SetPixels32(px); nt.Apply(true);
            Main.created.Add(nt);
            return nt;
        }

        public static GlbModel LoadGlb(string id)
        {
            GlbModel g;
            if (glbCache.TryGetValue(id, out g)) return g;
            TexFxDef fx;
            if (TexFx.TryGetValue(id, out fx) && fx.src != id)
            {
                var s0 = LoadGlb(fx.src);
                g = s0 == null ? null : new GlbModel { mesh = s0.mesh, tex = FxTex(s0.tex, fx, id, s0.mesh), size = s0.size };
                glbCache[id] = g; return g;
            }
            string file; if (!GlbAlias.TryGetValue(id, out file)) file = id;
            if (file != id) { g = LoadGlb(file); glbCache[id] = g; return g; }
            var bytes = Main.DevFile("model_" + id + ".glb") ?? Main.Embedded("model_" + id + ".glb");
            g = bytes != null ? Glb.Load(bytes, "RMF_Glb_" + id) : null;
            glbCache[id] = g;
            return g;
        }

        // 접시 요리: 원본 접시(+음식) 자리에 GLB를 눕혀 넣음. 위쪽은 메시 y축, 지름은 원본 가로 크기, 바닥을 원본 바닥에 맞춤
        public static readonly Dictionary<string, float> FlatScale = new Dictionary<string, float>();
        public static bool ApplyFlat(GameObject root, string id)
        {
            glbCache.Remove(id);
            var glb = LoadGlb(id);
            if (glb == null) return false;
            var mf = root.GetComponentsInChildren<MeshFilter>(true).Where(x => x.sharedMesh != null && x.GetComponent<Renderer>() != null && !(x.GetComponent<Renderer>() is ParticleSystemRenderer)).OrderByDescending(x => x.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            if (mf == null) return false;
            var rend = mf.GetComponent<Renderer>();
            if (!originalMesh.ContainsKey(mf)) { originalMesh[mf] = mf.sharedMesh; originalMats[mf] = rend.sharedMaterials; }
            var b = originalMesh[mf].bounds;
            float w = Mathf.Max(b.size.x, b.size.z), gw = Mathf.Max(glb.size.x, glb.size.z);
            float fs; if (!FlatScale.TryGetValue(id, out fs)) fs = 1f;
            float s = gw > 0 ? w / gw * fs : 1f;
            Vector3 er; ExtraRot.TryGetValue("dish." + id, out er);
            var rot = Quaternion.Euler(er);
            var src = glb.mesh; var vs = src.vertices; var ns = src.normals;
            for (int i = 0; i < vs.Length; i++)
            {
                var v = rot * (vs[i] * s); v.y += glb.size.y * s * 0.5f;
                vs[i] = new Vector3(b.center.x, b.min.y, b.center.z) + v; if (ns.Length == vs.Length) ns[i] = rot * ns[i];
            }
            var m = new Mesh { name = src.name + "_dish" };
            if (vs.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = vs; m.uv = src.uv; if (ns.Length == vs.Length) m.normals = ns;
            m.triangles = src.triangles; m.RecalculateBounds(); if (ns.Length != vs.Length) m.RecalculateNormals();
            Main.created.Add(m);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer) && r != rend) r.enabled = false;
            mf.sharedMesh = m;
            rend.enabled = true;
            var key = "dish_" + id;
            Material gm;
            if (!matCache.TryGetValue(key, out gm) || gm == null || gm.mainTexture != glb.tex)
            {
                gm = new Material(originalMats[mf][0]) { name = "RMF_DishMat_" + id, color = Color.white, mainTexture = glb.tex };
                foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" })
                    if (gm.HasProperty(p)) gm.SetTexture(p, null);
                gm.DisableKeyword("_METALLICGLOSSMAP"); gm.DisableKeyword("_EMISSION"); gm.DisableKeyword("_NORMALMAP");
                if (gm.HasProperty("_Glossiness")) gm.SetFloat("_Glossiness", 0.3f);
                if (gm.HasProperty("_Metallic")) gm.SetFloat("_Metallic", 0f);
                Main.created.Add(gm); matCache[key] = gm;
            }
            rend.sharedMaterials = new[] { gm };
            return true;
        }

        // 0.8: 원래 게임의 야생 모델(버섯·베리 덤불·해조류·바다덩굴·주니퍼)을 밭 작물 모양으로 씀.
        // 야생 모델은 섬이 불러와져야 메모리에 있을 수 있어서, 못 찾으면 보류했다가 월드 안에서 다시 시도함
        public static readonly List<KeyValuePair<GameObject, string>> PendingWild = new List<KeyValuePair<GameObject, string>>();
        public static readonly Dictionary<string, float> WildScale = new Dictionary<string, float>();
        // wild.<힌트>=목표높이(m, 0이면 실제 크기),올림(m),최대너비(m)
        public static readonly Dictionary<string, Vector3> WildTune = new Dictionary<string, Vector3> {
            { "Berr", new Vector3(0.7f, 0.03f, 1.1f) }, { "Algae", new Vector3(0.45f, 0f, 0.8f) }, { "SeaVine", new Vector3(0.6f, 0f, 0.9f) }, { "Juniper", new Vector3(0.45f, 0.08f, 0.5f) } };
        public static void Rewild()
        {
            foreach (var c in Main.islandCrops)
            {
                if (c.look == null || !c.look.StartsWith("wild:")) continue;
                string hint = c.look.Substring(5);
                var src = FindWild(c.seed, hint);
                var targets = new List<GameObject> { c.plant.gameObject };
                foreach (var cp in PlantManager.allCropplots) if (cp != null) foreach (var ps in cp.plantationSlots)
                    if (ps != null && ps.plant != null && ps.plant.item == c.seed && ps.plant.name.StartsWith("RMF_")) targets.Add(ps.plant.gameObject);
                foreach (var tg in targets)
                {
                    if (src != null) BuildWild(tg, src, hint, false);
                    else { var oh = tg.transform.Find("RMF_Wild"); if (oh != null) Object.DestroyImmediate(oh.gameObject); ApplyCluster(tg, hint); }
                }
                Vector3 tv; WildTune.TryGetValue(hint, out tv);
                Debug.Log("[RaftMoreFoods] rewild " + hint + " " + tv + " " + (src != null ? "야생" : "모음") + " " + targets.Count);
            }
        }
        // 2026-12-11: 섬이 불러와지지 않아도 늘 있는 섬 생성용 원래 모델 묶음(SO_Brush)을 먼저 씀. "이름#번호"
        // 바다덩굴: 줍는 덩어리(납작한 흰 잎)가 아니라 장식용 덩굴(키 큰 줄기). 주니퍼: 야생 모델이 섬에 따라 없어서 작은 덤불
        public static readonly Dictionary<string, string> WildBrush = new Dictionary<string, string> { { "SeaVine", "SeavineDecorational" }, { "Juniper", "Caravan Small Bush#0" } };
        public static GameObject BrushPrefab(string spec)
        {
            try
            {
                var parts = spec.Split('#'); int idx = parts.Length > 1 ? int.Parse(parts[1]) : 0;
                var b = Resources.Load<SO_Brush>(parts[0]); if (b == null) return null;
                var lst = Traverse.Create(b).Field("prefabs").GetValue() as System.Collections.IList; if (lst == null || idx >= lst.Count) return null;
                var o = lst[idx]; var go = o as GameObject; if (go == null && o is Component) go = ((Component)o).gameObject; return go;
            }
            catch { return null; }
        }
        public static GameObject FindWild(Item_Base item, string hint)
        {
            string bn; if (WildBrush.TryGetValue(hint, out bn)) { var bp = BrushPrefab(bn); if (bp != null) return bp; }
            GameObject best = null; int bestScore = -1;
            foreach (var pi in Resources.FindObjectsOfTypeAll<PickupItem>())
            {
                if (pi == null || pi.GetComponentsInParent<Plant>(true).Length > 0 || pi.name.StartsWith("RMF_") || pi.name.StartsWith("Plant_") || pi.transform.root.name.StartsWith("Plant_")) continue;
                if (pi.GetComponentsInParent<Network_Player>(true).Length > 0) continue;
                bool gives = false;
                try
                {
                    if (pi.yieldHandler != null && pi.yieldHandler.yieldAsset != null && pi.yieldHandler.yieldAsset.yieldAssets != null)
                        gives = pi.yieldHandler.yieldAsset.yieldAssets.Any(c => c != null && c.item != null && c.item.UniqueIndex == item.UniqueIndex);
                    if (!gives && pi.dropper != null)
                    {
                        var so = Traverse.Create(pi.dropper).Field("randomDropperAsset").GetValue<SO_RandomDropper>();
                        gives = so != null && so.randomizer != null && so.randomizer.items != null && so.randomizer.items.Any(r => r.obj != null && r.obj.name == item.UniqueName);
                    }
                }
                catch { }
                bool named = pi.name.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!gives && !named) continue;
                var rs = pi.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer) && (r is MeshRenderer || r is SkinnedMeshRenderer)).ToArray();
                if (rs.Length == 0) continue;
                int score = (gives ? 10 : 0) + (named ? 5 : 0) + (pi.gameObject.scene.IsValid() ? 0 : 2) - Mathf.Min(rs.Length, 5);
                if (score > bestScore) { bestScore = score; best = pi.gameObject; }
            }
            return best;
        }

        public static bool ApplyWildPlant(GameObject root, string hint)
        {
            var plant = root.GetComponent<Plant>();
            var src = plant != null && plant.item != null ? FindWild(plant.item, hint) : null;
            if (src == null)
            {
                if (!PendingWild.Any(p => p.Key == root)) PendingWild.Add(new KeyValuePair<GameObject, string>(root, hint));
                return false;
            }
            PendingWild.RemoveAll(p => p.Key == root);
            return BuildWild(root, src, hint, false);
        }

        // 야생 모델이 아직 없을 때: 그 재료의 손 모양(버섯·베리 등)을 3개 모아 심은 모양으로 씀. 야생 모델을 만나면 바꿈
        public static void ApplyCluster(GameObject root, string hint)
        {
            var plant = root.GetComponent<Plant>(); var me = RAPI.GetLocalPlayer();
            if (plant == null || me == null || root.transform.Find("RMF_Wild") != null) return;
            var con = me.PlayerItemManager.useItemController.allConnections.FirstOrDefault(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == plant.item.UniqueIndex && c.obj != null);
            if (con == null) return;
            BuildWild(root, con.obj, hint, true);
        }

        static bool BuildWild(GameObject root, GameObject src, string hint, bool cluster)
        {
            var old = root.transform.Find("RMF_Wild"); if (old != null) Object.DestroyImmediate(old.gameObject);
            // 원래 작물(사탕무) 모양의 높이·바닥 (root 기준)
            var mf = root.GetComponentsInChildren<MeshFilter>(true).Where(x => x.sharedMesh != null && x.GetComponent<Renderer>() != null && !(x.GetComponent<Renderer>() is ParticleSystemRenderer)).OrderByDescending(x => x.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            if (mf == null) return false;
            var b0 = TransformBounds(root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix, mf.sharedMesh.bounds);
            var holder = new GameObject("RMF_Wild");
            holder.transform.SetParent(root.transform, false);
            var inner = new GameObject("model");
            inner.transform.SetParent(holder.transform, false);
            var toSrc = Matrix4x4.Scale(src.transform.lossyScale) * src.transform.worldToLocalMatrix;
            var rlog = new StringBuilder();
            bool any = false; Bounds nb = new Bounds(); bool nbSet = false;
            int copies = cluster ? 5 : 1;
            for (int k = 0; k < copies; k++)
            foreach (var r in src.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = null;
                if (cluster && r is SkinnedMeshRenderer) continue; // 손·팔
                if (r is SkinnedMeshRenderer) mesh = ((SkinnedMeshRenderer)r).sharedMesh;
                else if (r is MeshRenderer) { var f = r.GetComponent<MeshFilter>(); mesh = f != null ? f.sharedMesh : null; }
                if (mesh == null) continue;
                // 가장 자세한 LOD만 (LOD1, LOD2 이름은 건너뜀)
                if (System.Text.RegularExpressions.Regex.IsMatch(r.name, "LOD[1-9]", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) continue;
                var mtx = toSrc * r.transform.localToWorldMatrix;
                if (cluster)
                {
                    // 세로로 세우고 셋을 삼각형으로 벌려 놓음
                    // 세워서(옆으로 누운 손 모양을 위로) 다섯 개를 둥글게 모음
                    var yaw = Quaternion.Euler(0, k * 72f + 10f, 0);
                    var up = Quaternion.Euler(k == 0 ? -80f : -65f, 0, 0);
                    var off = k == 0 ? Vector3.zero : yaw * new Vector3(0.35f, 0, 0) * Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.z) * r.transform.lossyScale.x;
                    mtx = Matrix4x4.TRS(off, yaw * up, Vector3.one) * Matrix4x4.TRS(-(Vector3)(mtx.MultiplyPoint3x4(mesh.bounds.center)), Quaternion.identity, Vector3.one) * mtx;
                }
                var go = new GameObject(r.name);
                go.transform.SetParent(inner.transform, false);
                go.transform.localPosition = mtx.GetColumn(3);
                go.transform.localRotation = mtx.rotation;
                go.transform.localScale = mtx.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                // 손에 든 모양의 재질은 1인칭 전용 셰이더라 밭에서 안 보일 수 있음 -> 작물(사탕무) 재질에 그 그림만 바꿔 씀
                go.AddComponent<MeshRenderer>().sharedMaterials = cluster ? r.sharedMaterials.Select(sm => WorldMat(mf.GetComponent<Renderer>().sharedMaterial, sm)).ToArray() : r.sharedMaterials;
                var bb = TransformBounds(mtx, mesh.bounds);
                rlog.Append(r.name + (r.enabled ? "" : "(off)") + "[" + bb.size.x.ToString("0.00") + "x" + bb.size.y.ToString("0.00") + "x" + bb.size.z.ToString("0.00") + "] ");
                if (!nbSet) { nb = bb; nbSet = true; } else nb.Encapsulate(bb);
                any = true;
            }
            if (!any) { Object.DestroyImmediate(holder); return false; }
            float ws; if (!WildScale.TryGetValue(hint, out ws)) ws = cluster ? 0.7f : 1f;
            // 0.8: 실제 크기 그대로(다 자랐을 때 기준), 밭 한 칸(너비 0.55m, 높이 1.1m)을 넘으면 줄임
            var pl0 = root.GetComponent<Plant>();
            float grown = pl0 != null && pl0.maxScale.x > 0.0001f ? pl0.maxScale.x : 1f;
            float s = ws / grown;
            Vector3 tune; if (!WildTune.TryGetValue(hint, out tune)) tune = new Vector3(0f, 0f, 0.55f);
            if (tune.x > 0.001f && nb.size.y > 0.0001f) { ws = tune.x / nb.size.y; s = ws / grown; }
            float wideW = Mathf.Max(nb.size.x, nb.size.z) * ws, highW = nb.size.y * ws;
            float fit = 1f;
            if (wideW > tune.z) fit = Mathf.Min(fit, tune.z / wideW);
            if (highW > 1.1f) fit = Mathf.Min(fit, 1.1f / highW);
            s *= fit;
            inner.transform.localScale = Vector3.one * s;
            inner.transform.localPosition = new Vector3(b0.center.x - nb.center.x * s, b0.min.y - nb.min.y * s + tune.y / grown, b0.center.z - nb.center.z * s);
            foreach (var lod in root.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer) && !r.transform.IsChildOf(holder.transform)) r.enabled = false;
            Debug.Log("[RaftMoreFoods] " + (cluster ? "모음 모양 " : "야생 모양 ") + root.name + " <- " + src.name + " 배율 " + s.ToString("0.###") + " 원래크기 " + nb.size.ToString("F2") + " 다자람배율 " + grown + " 부품: " + rlog);
            return true;
        }

        static readonly Dictionary<Material, Material> worldMats = new Dictionary<Material, Material>();
        static Material WorldMat(Material baseMat, Material src)
        {
            if (src == null || baseMat == null) return src;
            Material m;
            if (worldMats.TryGetValue(src, out m) && m != null) return m;
            m = new Material(baseMat) { name = "RMF_WorldMat_" + src.name, color = Color.white };
            m.mainTexture = src.HasProperty("_MainTex") ? src.mainTexture : null;
            foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" }) if (m.HasProperty(p)) m.SetTexture(p, null);
            m.DisableKeyword("_METALLICGLOSSMAP"); m.DisableKeyword("_EMISSION"); m.DisableKeyword("_NORMALMAP");
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
            Main.created.Add(m); worldMats[src] = m;
            Debug.Log("[RaftMoreFoods] 재질 바꿈 " + src.name + " (" + (src.shader != null ? src.shader.name : "?") + ") -> " + (baseMat.shader != null ? baseMat.shader.name : "?"));
            return m;
        }

        public static void RetryWild()
        {
            foreach (var p in PendingWild.ToArray())
            {
                try
                {
                    if (p.Key == null) { PendingWild.Remove(p); continue; }
                    if (ApplyWildPlant(p.Key, p.Value))
                    {
                        var item = p.Key.GetComponent<Plant>().item;
                        foreach (var cp in PlantManager.allCropplots) if (cp != null) foreach (var ps in cp.plantationSlots)
                            if (ps != null && ps.plant != null && ps.plant.item == item && ps.plant.name.StartsWith("RMF_")) BuildWild(ps.plant.gameObject, FindWild(item, p.Value), p.Value, false);
                    }
                    else
                    {
                        ApplyCluster(p.Key, p.Value);
                        var item = p.Key.GetComponent<Plant>().item;
                        foreach (var cp in PlantManager.allCropplots) if (cp != null) foreach (var ps in cp.plantationSlots)
                            if (ps != null && ps.plant != null && ps.plant.item == item && ps.plant.name.StartsWith("RMF_") && ps.plant.transform.Find("RMF_Wild") == null) ApplyCluster(ps.plant.gameObject, p.Value);
                    }
                }
                catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 야생 모양 재시도 실패: " + e.Message); }
            }
        }
        static float nextWild;
        public static void TickWild() { if (PendingWild.Count == 0 || Time.time < nextWild) return; nextWild = Time.time + 60f; RetryWild(); }

        static Bounds TransformBounds(Matrix4x4 m, Bounds b)
        {
            var c = b.center; var e = b.extents; Bounds o = new Bounds(m.MultiplyPoint3x4(c), Vector3.zero);
            for (int i = 0; i < 8; i++) o.Encapsulate(m.MultiplyPoint3x4(c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z)));
            return o;
        }

        // 작물: 원본 작물 모양 자리에 GLB를 세워서 넣음 (아래 끝을 원본 아래 끝에 맞춤)
        public static bool ApplyPlant(GameObject root, string id)
        {
            var glb = LoadGlb(id);
            if (glb == null) return false;
            var mf = root.GetComponentsInChildren<MeshFilter>(true).Where(x => x.sharedMesh != null && x.GetComponent<Renderer>() != null && !(x.GetComponent<Renderer>() is ParticleSystemRenderer)).OrderByDescending(x => x.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            if (mf == null) return false;
            var rend = mf.GetComponent<Renderer>();
            var b = mf.sharedMesh.bounds;
            var upL = mf.transform.InverseTransformDirection(root.transform.up).normalized;
            var ax = new Vector3(Mathf.Abs(upL.x), Mathf.Abs(upL.y), Mathf.Abs(upL.z));
            float h = Vector3.Dot(b.size, ax);
            float es; if (!ExtraScale.TryGetValue(id, out es)) es = 1f;
            float s = glb.size.y > 0 ? h / glb.size.y * es : 1f;
            var rot = Quaternion.FromToRotation(Vector3.up, upL);
            var bottom = b.center - upL * (h * 0.5f);
            var src = glb.mesh; var vs = src.vertices; var ns = src.normals;
            for (int i = 0; i < vs.Length; i++)
            {
                var v = vs[i] * s; v.y += glb.size.y * s * 0.5f;
                vs[i] = bottom + rot * v; if (ns.Length == vs.Length) ns[i] = rot * ns[i];
            }
            var m = new Mesh { name = src.name + "_plant" };
            if (vs.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = vs; m.uv = src.uv; if (ns.Length == vs.Length) m.normals = ns;
            m.triangles = src.triangles; m.RecalculateBounds(); if (ns.Length != vs.Length) m.RecalculateNormals();
            Main.created.Add(m);
            foreach (var lod in root.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer) && r != rend) r.enabled = false;
            mf.sharedMesh = m;
            int podN; PlantPods.TryGetValue(id, out podN);
            var ptex = podN > 0 ? CleanRedBits(glb.tex, id) : glb.tex;
            var gm = new Material(rend.sharedMaterial) { name = "RMF_PlantMat_" + id, color = Color.white, mainTexture = ptex };
            foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" })
                if (gm.HasProperty(p)) gm.SetTexture(p, null);
            gm.DisableKeyword("_METALLICGLOSSMAP"); gm.DisableKeyword("_EMISSION"); gm.DisableKeyword("_NORMALMAP");
            if (gm.HasProperty("_Glossiness")) gm.SetFloat("_Glossiness", 0.15f);
            if (gm.HasProperty("_Metallic")) gm.SetFloat("_Metallic", 0f);
            Main.created.Add(gm);
            rend.sharedMaterials = new[] { gm };
            rend.enabled = true;
            if (podN > 0) { try { AddPods(mf, rend, m, upL, bottom, h, podN, id); } catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 고추 열매 실패: " + e.Message); } }
            return true;
        }

        // plantpods.<모델id>=개수 : 식물 바깥쪽에 코드로 만든 길쭉한 열매(고추)를 매닮. 질감의 빨간 조각은 잎색으로 지움 (2026-12-09 사용자: 빽빽하고 망고 조각 같다)
        public static readonly Dictionary<string, int> PlantPods = new Dictionary<string, int>();
        public static readonly Dictionary<string, string> PlantLook = new Dictionary<string, string>();
        public static float PodLen = 0.17f, PodRad = 0.026f; // 식물 높이 대비
        static readonly Dictionary<string, Texture2D> cleanTexCache = new Dictionary<string, Texture2D>();
        static Texture2D CleanRedBits(Texture2D t, string id)
        {
            if (t == null) return null;
            Texture2D c; if (cleanTexCache.TryGetValue(id, out c) && c != null) return c;
            Color32[] px; try { px = t.GetPixels32(); } catch { return t; }
            // 주변 잎색 평균
            double gr = 0, gg = 0, gb = 0; int gn = 0;
            for (int i = 0; i < px.Length; i += 7) { var p = px[i]; if (p.g > p.r && p.g > p.b) { gr += p.r; gg += p.g; gb += p.b; gn++; } }
            var leaf = gn > 0 ? new Color32((byte)(gr / gn), (byte)(gg / gn), (byte)(gb / gn), 255) : new Color32(110, 150, 50, 255);
            for (int i = 0; i < px.Length; i++)
            {
                var p = px[i];
                if (p.r > 90 && p.r > p.g * 1.25f && p.r > p.b * 1.4f)
                {
                    float k = Mathf.Clamp01((p.r - p.g * 1.25f) / 60f);
                    float lum = (p.r * 0.3f + p.g * 0.59f + p.b * 0.11f) / 255f; float sh = Mathf.Clamp(lum / 0.45f, 0.6f, 1.2f);
                    var lc = new Color32((byte)Mathf.Clamp(leaf.r * sh, 0, 255), (byte)Mathf.Clamp(leaf.g * sh, 0, 255), (byte)Mathf.Clamp(leaf.b * sh, 0, 255), 255);
                    px[i] = Color32.Lerp(p, lc, 0.35f + 0.65f * k);
                }
            }
            c = new Texture2D(t.width, t.height, TextureFormat.RGBA32, true); c.SetPixels32(px); c.Apply(); c.name = t.name + "_clean";
            Main.created.Add(c); cleanTexCache[id] = c; return c;
        }
        static void AddPods(MeshFilter mf, Renderer rend, Mesh plant, Vector3 upL, Vector3 bottom, float h, int n, string id)
        {
            var old = mf.transform.Find("RMF_Pods"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var vs = plant.vertices; var up = upL.normalized;
            var side = Vector3.Cross(up, Mathf.Abs(up.x) < 0.9f ? Vector3.right : Vector3.forward).normalized; var side2 = Vector3.Cross(up, side);
            // 높이 35~80% 구간에서 각도마다 가장 바깥 정점
            var best = new Vector3[n]; var bd = new float[n]; for (int i = 0; i < n; i++) bd[i] = -1f;
            var rnd = new System.Random(id.GetHashCode());
            var hf = new float[n]; for (int i = 0; i < n; i++) hf[i] = 0.38f + 0.42f * (float)rnd.NextDouble();
            var ctr = bottom;
            foreach (var v in vs)
            {
                var d = v - ctr; float y = Vector3.Dot(d, up) / h; if (y < 0.3f || y > 0.85f) continue;
                var r = d - up * Vector3.Dot(d, up); float rl = r.magnitude; if (rl < 1e-5f) continue;
                float ang = Mathf.Atan2(Vector3.Dot(r, side2), Vector3.Dot(r, side)); if (ang < 0) ang += Mathf.PI * 2;
                int k = Mathf.Clamp((int)(ang / (Mathf.PI * 2) * n), 0, n - 1);
                float score = rl - Mathf.Abs(y - hf[k]) * h * 0.8f;
                if (score > bd[k]) { bd[k] = score; best[k] = v; }
            }
            float L = h * PodLen, R = h * PodRad; int seg = 8, ring = 8;
            var pv = new List<Vector3>(); var pn = new List<Vector3>(); var tRed = new List<int>(); var tGrn = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (bd[i] < 0) continue;
                var p0 = best[i]; var outw = p0 - ctr; outw -= up * Vector3.Dot(outw, up); outw.Normalize();
                p0 += outw * R * 0.6f;
                float curl = 0.25f + 0.25f * (float)rnd.NextDouble(); bool green = i % 4 == 3; float len = L * (0.8f + 0.35f * (float)rnd.NextDouble());
                // 꼭지(초록 짧은 원뿔) + 열매(아래로 늘어지며 끝이 바깥으로 살짝 휨)
                var tgt = green ? tGrn : tRed; int baseIdx = pv.Count;
                for (int s = 0; s <= seg; s++)
                {
                    float t = s / (float)seg;
                    var c = p0 - up * (len * t) + outw * (len * curl * t * t);
                    var dir = (-up + outw * (2f * curl * t)).normalized;
                    float rr = R * (t < 0.15f ? 0.75f + t / 0.15f * 0.25f : Mathf.Lerp(1f, 0.08f, Mathf.Pow((t - 0.15f) / 0.85f, 1.3f)));
                    var a1 = Vector3.Cross(dir, outw).normalized; if (a1.sqrMagnitude < 0.01f) a1 = side; var a2 = Vector3.Cross(dir, a1).normalized;
                    for (int q = 0; q < ring; q++) { float th = q / (float)ring * Mathf.PI * 2; var nn = a1 * Mathf.Cos(th) + a2 * Mathf.Sin(th); pv.Add(c + nn * rr); pn.Add(nn); }
                }
                for (int s = 0; s < seg; s++) for (int q = 0; q < ring; q++)
                {
                    int i0 = baseIdx + s * ring + q, i1 = baseIdx + s * ring + (q + 1) % ring, i2 = i0 + ring, i3 = i1 + ring;
                    tgt.AddRange(new[] { i0, i2, i1, i1, i2, i3 });
                }
                // 꼭지
                int cb = pv.Count; var capTop = p0 + up * R * 1.2f;
                pv.Add(capTop); pn.Add(up);
                for (int q = 0; q < ring; q++) { float th = q / (float)ring * Mathf.PI * 2; var nn = side * Mathf.Cos(th) + side2 * Mathf.Sin(th); pv.Add(p0 - up * R * 0.5f + nn * R * 1.15f); pn.Add((nn + up).normalized); }
                for (int q = 0; q < ring; q++) tGrn.AddRange(new[] { cb, cb + 1 + q, cb + 1 + (q + 1) % ring });
            }
            if (pv.Count == 0) return;
            var pm = new Mesh { name = "RMF_Pods_" + id }; pm.SetVertices(pv); pm.SetNormals(pn); pm.subMeshCount = 2; pm.SetTriangles(tRed, 0); pm.SetTriangles(tGrn, 1); pm.RecalculateBounds(); Main.created.Add(pm);
            var go = new GameObject("RMF_Pods"); go.transform.SetParent(mf.transform, false); go.layer = mf.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = pm; var mr = go.AddComponent<MeshRenderer>();
            Material Mk(Color col, float gl) { var m0 = new Material(rend.sharedMaterial) { name = "RMF_PodMat", color = col, mainTexture = null }; foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" }) if (m0.HasProperty(p)) m0.SetTexture(p, null); m0.DisableKeyword("_NORMALMAP"); m0.DisableKeyword("_METALLICGLOSSMAP"); if (m0.HasProperty("_Glossiness")) m0.SetFloat("_Glossiness", gl); if (m0.HasProperty("_Metallic")) m0.SetFloat("_Metallic", 0f); Main.created.Add(m0); return m0; }
            mr.sharedMaterials = new[] { Mk(new Color(0.78f, 0.06f, 0.04f), 0.6f), Mk(new Color(0.28f, 0.5f, 0.12f), 0.3f) };
        }

        // 조리대 칸 위 모양 크기 (원본 칸 모양 대비 배율)
        public static readonly Dictionary<string, float> SlotScale = new Dictionary<string, float> {
            { "tuna", 0.45f }, { "octopus", 0.45f }, { "squid", 0.85f }, { "rice", 1.6f }, { "flour", 1.6f }, { "garlic", 1.3f }, { "onion", 0.9f }, { "cabbage", 0.8f } };
        public static readonly List<KeyValuePair<GameObject, string>> SlotModels = new List<KeyValuePair<GameObject, string>>();
        // 0.7.35: 조리대 칸 위 재료 방향 따로 맞추기 (slotrot.<재료>=x,y,z 도). 손에 든 방향(rot.)과 칸 위 방향이 다른 재료(문어 등)용
        public static readonly Dictionary<string, Vector3> SlotRot = new Dictionary<string, Vector3>();
        public static readonly Dictionary<string, float> SlotLift = new Dictionary<string, float>();
        public static readonly Dictionary<string, Vector2> GrillShift = new Dictionary<string, Vector2>(), GrillBigShift = new Dictionary<string, Vector2>();
        public static float GrillPull = 0f; // grillpull=0~1 : 작은 재료를 석쇠 가운데 쪽으로 당기는 비율
        public static float SlotFacing = 1f; // slotfacing=1|-1 : 조리대 앞쪽 방향 부호
        // 0.7.35: 석쇠 위 모습 (grill.<재료>=크기, grillrot.<재료>=세상 기준 각도, grilllift.<재료>=더 올리기). 재료 id는 날 것(squid)과 구이(grilled_squid) 따로
        public static readonly Dictionary<string, float> GrillScale = new Dictionary<string, float>(), GrillLift = new Dictionary<string, float>();
        public static readonly Dictionary<string, float> GrillYaw = new Dictionary<string, float>();
        public static readonly Dictionary<string, Vector3> GrillRot = new Dictionary<string, Vector3>(), GrillPos = new Dictionary<string, Vector3>(), SlotPos = new Dictionary<string, Vector3>();
        public static readonly List<KeyValuePair<GameObject, string>> GrillModels = new List<KeyValuePair<GameObject, string>>();
        // 석쇠가 없어지면 그 모델 기록과 새로 만든 메시를 지움(전에는 쌓이기만 해서 오래 할수록 목록 검사가 느려지고 메모리가 늘었음)
        public static void ForgetGrill(GameObject root)
        {
            try
            {
                GrillModels.RemoveAll(x => x.Key == null || x.Key == root);
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf == null) continue;
                    if (mf.sharedMesh != null && mf.sharedMesh.name.EndsWith("_fit") && originalMesh.ContainsKey(mf)) Object.Destroy(mf.sharedMesh);
                    originalMesh.Remove(mf); originalMats.Remove(mf);
                }
            }
            catch { }
        }
        public static void ApplyGrill(GameObject root, string id)
        {
            float m; if (!GrillScale.TryGetValue(id, out m)) m = 1f;
            Vector3 r; GrillRot.TryGetValue(id, out r);
            float lift; GrillLift.TryGetValue(id, out lift);
            Vector3 gpos; GrillPos.TryGetValue(id, out gpos);
            var gslot = root.GetComponentInParent<CookingSlot>(); bool gbig = false;
            try { var gconns = gslot != null ? Traverse.Create(gslot).Field("itemConnections").GetValue<List<CookItemConnection>>() : null; var gm = gconns != null ? gconns.FirstOrDefault(x => x.rawItem == root || x.cookedItem == root) : null; gbig = gm != null && gm.cookableItem != null && gm.cookableItem.settings_cookable.CookingSlotsRequired > 1; } catch { }
            // grillmodel.<재료>=<다른 모델 id> : 석쇠 위에서만 다른 모델을 빌려 씀(예: 구운새우 = 날새우 모양 + 익은 색 texfx)
            string gmid; if (!GrillModelAlias.TryGetValue(id, out gmid)) gmid = id;
            Apply(root, gmid, m, r, true, Vector3.zero);
            Ground(root, lift);
            // 0.7.35: 조리 면(석쇠·판) 가운데에 모델 정점 상자의 가운데를 정확히 맞춤 (grillsurface.<조리대>, 없으면 칸 충돌체 가운데)
            if (!CenterOnSurface(root, gbig, id)) { if (!gbig) CenterOnGrillRef(root, gpos); }
            else if (false)
            {
                // grillbigshift.<석쇠 이름>=x,z : 큰 재료(2칸)를 그 석쇠에서만 블록 기준으로 더 옮김(m). 석쇠마다 원래 메기 자리가 달라서
                try
                {
                    var bst = root.GetComponentInParent<Block>(); Vector2 bs;
                    var bmf = root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.sharedMesh != null && x.sharedMesh.name.EndsWith("_fit"));
                    if (bst != null && bmf != null && GrillBigShift.TryGetValue(bst.name.Replace("(Clone)", "").Trim().ToLowerInvariant(), out bs))
                    {
                        var ld = bmf.transform.InverseTransformVector(bst.transform.rotation * new Vector3(bs.x, 0, bs.y));
                        var vs = bmf.sharedMesh.vertices; for (int i = 0; i < vs.Length; i++) vs[i] += ld; bmf.sharedMesh.vertices = vs; bmf.sharedMesh.RecalculateBounds();
                    }
                }
                catch { }
            }
            if (!GrillModels.Any(x => x.Key == root)) GrillModels.Add(new KeyValuePair<GameObject, string>(root, id));
        } // slotlift.<재료>=m (바닥 맞춘 뒤 더 올리기)
        // 0.7.35: 석쇠 칸의 원래 생선(작은 것 고등어, 큰 것 메기) 가운데에 맞춤. 석쇠 종류마다 원래 자리 모델 가운데가 달라 어긋나던 문제
        // grillpos.<재료>=x,y,z 는 맞춘 뒤 더 옮기는 값(x 오른쪽, z 앞, 석쇠 칸 기준 cm 아닌 m)
        static Bounds? MeshWorldBounds(GameObject go, GameObject skip = null)
        {
            Bounds bb = new Bounds(); bool any = false;
            System.Action<Mesh, Transform> add = (msh, tr) => { var lb = msh.bounds; for (int cx = 0; cx < 2; cx++) for (int cy = 0; cy < 2; cy++) for (int cz = 0; cz < 2; cz++) { var p = tr.TransformPoint(new Vector3(cx == 0 ? lb.min.x : lb.max.x, cy == 0 ? lb.min.y : lb.max.y, cz == 0 ? lb.min.z : lb.max.z)); if (!any) { bb = new Bounds(p, Vector3.zero); any = true; } else bb.Encapsulate(p); } };
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true)) { if (f.sharedMesh == null || f.GetComponent<Renderer>() == null) continue; add(f.sharedMesh, f.transform); }
            foreach (var sk in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (sk.sharedMesh == null) continue; add(sk.sharedMesh, sk.transform); }
            return any ? (Bounds?)bb : null;
        }
        // grillsurface.<조리대 이름>=높이cm:x,z;높이cm:x,z  (조리대 블록 기준, 칸 충돌체 높이와 가장 가까운 층 사용). 위에서 내려 찍은 사진(topshot)으로 잰 조리 면 가운데
        public static readonly Dictionary<string, List<Vector3>> GrillSurface = new Dictionary<string, List<Vector3>>();
        static Vector3 SlotCenterLocal(CookingSlot s, Transform st)
        {
            var bc = s.GetComponent<BoxCollider>();
            return st.InverseTransformPoint(bc != null ? s.transform.TransformPoint(bc.center) : s.transform.position);
        }
        public static readonly Dictionary<string, List<Vector3>> GrillHeadDeg = new Dictionary<string, List<Vector3>>(); // x=각도, y=층 높이(m)
        public static readonly Dictionary<string, float> GrillAlignOff = new Dictionary<string, float>();
        public static readonly Dictionary<string, float> GrillTopHead = new Dictionary<string, float>();
        public static readonly Dictionary<string, string> GrillModelAlias = new Dictionary<string, string>();
        public static string LastAlign = "";
        // 원래 게임 고등어(Raw_Mackerel)가 이 칸에서 머리를 두는 각도(조리대 블록 기준, 0=+x 90=+z). 정점을 읽을 수 있으면 꼬리 쪽 치우침으로 머리를 찾고, 못 읽으면 긴 축 + 방향
        public static bool MackerelHeadDeg(CookingSlot slot, Transform st, out float deg, out string how, string fish = "Raw_Mackerel")
        {
            deg = 0; how = "";
            var cn = Traverse.Create(slot).Field("itemConnections").GetValue<List<CookItemConnection>>(); if (cn == null) return false;
            var mc = cn.FirstOrDefault(x => x.cookableItem != null && x.cookableItem.UniqueName == fish && x.rawItem != null && x.rawItem.GetComponentInChildren<Renderer>(true) != null); if (mc == null || mc.rawItem == null) return false;
            var mf = mc.rawItem.GetComponentsInChildren<MeshFilter>(true).Where(x => x.sharedMesh != null).OrderByDescending(x => x.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            Mesh mesh = mf != null ? mf.sharedMesh : null; Transform mt = mf != null ? mf.transform : null;
            if (mesh == null) { var sk = mc.rawItem.GetComponentInChildren<SkinnedMeshRenderer>(true); if (sk == null || sk.sharedMesh == null) return false; mesh = sk.sharedMesh; mt = sk.transform; }
            if (mesh.isReadable)
            {
                var vw = mesh.vertices; var tri = mesh.triangles; double W = 0, cx = 0, cz = 0; var cs = new List<KeyValuePair<double, Vector2>>();
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    var p0 = st.InverseTransformPoint(mt.TransformPoint(vw[tri[i]])); var p1 = st.InverseTransformPoint(mt.TransformPoint(vw[tri[i + 1]])); var p2 = st.InverseTransformPoint(mt.TransformPoint(vw[tri[i + 2]]));
                    double ar = System.Math.Abs((p1.x - p0.x) * (p2.z - p0.z) - (p2.x - p0.x) * (p1.z - p0.z)) * 0.5; if (ar <= 0) continue;
                    var cc = new Vector2((p0.x + p1.x + p2.x) / 3f, (p0.z + p1.z + p2.z) / 3f); cs.Add(new KeyValuePair<double, Vector2>(ar, cc)); W += ar; cx += ar * cc.x; cz += ar * cc.y;
                }
                if (W > 1e-9)
                {
                    cx /= W; cz /= W; double sxx = 0, szz = 0, sxz = 0; foreach (var kv in cs) { double dx = kv.Value.x - cx, dz = kv.Value.y - cz; sxx += kv.Key * dx * dx; szz += kv.Key * dz * dz; sxz += kv.Key * dx * dz; }
                    double th = 0.5 * System.Math.Atan2(2 * sxz, sxx - szz); double ux = System.Math.Cos(th), uz = System.Math.Sin(th);
                    double m3 = 0; foreach (var kv in cs) { double d = (kv.Value.x - cx) * ux + (kv.Value.y - cz) * uz; m3 += kv.Key * d * d * d; }
                    if (m3 > 0) { ux = -ux; uz = -uz; }
                    deg = (float)(System.Math.Atan2(uz, ux) * 180 / System.Math.PI); how = "정점"; return true;
                }
            }
            var bs = mesh.bounds.size; Vector3 ax = bs.x >= bs.y && bs.x >= bs.z ? Vector3.right : (bs.y >= bs.z ? Vector3.up : Vector3.forward);
            var la = st.InverseTransformDirection(mt.TransformDirection(ax)); deg = Mathf.Atan2(la.z, la.x) * Mathf.Rad2Deg; how = "긴축"; return true;
        }
        static void RotateFootprint(MeshFilter mf, Transform st, float headDeg, bool topHead = false)
        {
            var mesh = mf.sharedMesh; var vw = mesh.vertices; var tri = mesh.triangles; var nm = mesh.normals;
            var pl = new Vector3[vw.Length]; for (int i = 0; i < vw.Length; i++) pl[i] = st.InverseTransformPoint(mf.transform.TransformPoint(vw[i]));
            double W = 0, cx = 0, cz = 0; var cs = new List<KeyValuePair<double, Vector2>>();
            for (int i = 0; i + 2 < tri.Length; i += 3)
            {
                var p0 = pl[tri[i]]; var p1 = pl[tri[i + 1]]; var p2 = pl[tri[i + 2]];
                double ar = System.Math.Abs((p1.x - p0.x) * (p2.z - p0.z) - (p2.x - p0.x) * (p1.z - p0.z)) * 0.5; if (ar <= 0) continue;
                var c = new Vector2((p0.x + p1.x + p2.x) / 3f, (p0.z + p1.z + p2.z) / 3f); cs.Add(new KeyValuePair<double, Vector2>(ar, c)); W += ar; cx += ar * c.x; cz += ar * c.y;
            }
            if (W <= 1e-9) return; cx /= W; cz /= W;
            double sxx = 0, szz = 0, sxz = 0; foreach (var kv in cs) { double dx = kv.Value.x - cx, dz = kv.Value.y - cz; sxx += kv.Key * dx * dx; szz += kv.Key * dz * dz; sxz += kv.Key * dx * dz; }
            double th = 0.5 * System.Math.Atan2(2 * sxz, sxx - szz); double ux = System.Math.Cos(th), uz = System.Math.Sin(th);
            double tr = sxx + szz, det = sxx * szz - sxz * sxz, disc = System.Math.Sqrt(System.Math.Max(0, tr * tr / 4 - det)); double l1 = tr / 2 + disc, l2 = System.Math.Max(1e-12, tr / 2 - disc);
            if (topHead)
            {
                var ys = pl.Select(p => p.y).OrderByDescending(y => y).ToList(); float yc = ys[Mathf.Clamp((int)(ys.Count * 0.15f), 0, ys.Count - 1)];
                double hx = 0, hz = 0; int hn = 0; foreach (var p in pl) if (p.y >= yc) { hx += p.x; hz += p.z; hn++; }
                if (hn > 0) { ux = hx / hn - cx; uz = hz / hn - cz; double ln = System.Math.Sqrt(ux * ux + uz * uz); if (ln > 1e-6) { ux /= ln; uz /= ln; l1 = 4; l2 = 1; } }
            }
            else if (System.Math.Sqrt(l1 / l2) < 1.25) { LastAlign = "둥근 모양이라 그대로"; return; }
            // 가는 꼬리(더듬이·꼬리·다리) 쪽으로 치우침(3차 모멘트) -> 굵은 쪽은 반대
            if (!topHead) { double m3 = 0; foreach (var kv in cs) { double d = (kv.Value.x - cx) * ux + (kv.Value.y - cz) * uz; m3 += kv.Key * d * d * d; } if (m3 > 0) { ux = -ux; uz = -uz; } }
            double cur = System.Math.Atan2(uz, ux); double want = headDeg * System.Math.PI / 180.0; double dlt = want - cur;
            double co = System.Math.Cos(dlt), si = System.Math.Sin(dlt);
            LastAlign = "긴축/짧은축 " + System.Math.Sqrt(l1 / l2).ToString("0.00") + " 돌림 " + (dlt * 180 / System.Math.PI).ToString("0");
            for (int i = 0; i < vw.Length; i++)
            {
                double dx = pl[i].x - cx, dz = pl[i].z - cz;
                var np = new Vector3((float)(cx + dx * co - dz * si), pl[i].y, (float)(cz + dx * si + dz * co));
                vw[i] = mf.transform.InverseTransformPoint(st.TransformPoint(np));
                if (nm != null && i < nm.Length) { var nl = st.InverseTransformDirection(mf.transform.TransformDirection(nm[i])); nm[i] = mf.transform.InverseTransformDirection(st.TransformDirection(new Vector3((float)(nl.x * co - nl.z * si), nl.y, (float)(nl.x * si + nl.z * co)))).normalized; }
            }
            mesh.vertices = vw; if (nm != null && nm.Length == vw.Length) mesh.normals = nm; mesh.RecalculateBounds();
        }
        public static bool CenterOnSurface(GameObject root, bool big, string gid = "")
        {
            try
            {
                var slot = root.GetComponentInParent<CookingSlot>(); var stand = root.GetComponentInParent<Block_CookingStand>();
                if (slot == null || stand == null || stand.cookingSlots == null || stand.cookingSlots.Length == 0) return false;
                var st = stand.transform;
                var mine = SlotCenterLocal(slot, st);
                var level = stand.cookingSlots.Where(x => x != null && Mathf.Abs(SlotCenterLocal(x, st).y - mine.y) < 0.05f).ToList(); if (level.Count == 0) level.Add(slot);
                Vector3 cen = Vector3.zero; foreach (var l in level) cen += SlotCenterLocal(l, st); cen /= level.Count;
                Vector3 surf = cen; List<Vector3> sl;
                if (GrillSurface.TryGetValue(stand.name.Replace("(Clone)", "").Trim().ToLowerInvariant(), out sl) && sl.Count > 0)
                { var best = sl.OrderBy(v => Mathf.Abs(v.y - mine.y)).First(); if (Mathf.Abs(best.y - mine.y) < 0.1f) surf = new Vector3(best.x, cen.y, best.z); }
                var target = big ? surf : surf + (mine - cen);
                var mf = root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.sharedMesh != null && x.sharedMesh.name.EndsWith("_fit")); if (mf == null) return false;
                // 0.7.35: 방향 맞추기. 위에서 본 모양의 긴 축과 굵은 쪽(머리·몸통)을 찾아, 굵은 쪽이 grillhead(작은 재료)/grillheadbig(큰 재료) 각도를 보게 돌림
                // 각도는 조리대 블록 기준(0=+x, 90=+z), 층마다 "높이cm:각도;..." . 둥근 재료(긴 축/짧은 축 < 1.25)와 grillalign.<재료>=0 은 그대로
                string sname = stand.name.Replace("(Clone)", "").Trim().ToLowerInvariant(); List<Vector3> hl; float alignOn;
                string rid = root.name.StartsWith("RMF_") ? root.name.Substring(4).Replace("_raw", "").Replace("_cooked", "") : "";
                List<Vector3> hi;
                if (!string.IsNullOrEmpty(gid) && (GrillHeadDeg.TryGetValue("i." + gid + "." + sname, out hi) || GrillHeadDeg.TryGetValue("i." + gid + ".*", out hi)) && hi.Count > 0)
                {
                    var bi = hi.OrderBy(v => Mathf.Abs(v.y - mine.y)).First();
                    if (bi.y < 0 || Mathf.Abs(bi.y - mine.y) < 0.1f) { float tm; RotateFootprint(mf, st, bi.x, GrillTopHead.TryGetValue(gid, out tm) && tm != 0f); }
                }
                else if (GrillHeadDeg.TryGetValue((big ? "big." : "") + sname, out hl) && hl.Count > 0 && !(GrillAlignOff.TryGetValue(rid, out alignOn) && alignOn == 0f))
                {
                    var bh = hl.OrderBy(v => Mathf.Abs(v.y - mine.y)).First();
                    if (Mathf.Abs(bh.y - mine.y) < 0.1f)
                    {
                        float hd = bh.x; string how;
                        if (hd >= 999f) { bool got = false; if (big) { foreach (var lv2 in stand.cookingSlots) if (lv2 != null && MackerelHeadDeg(lv2, st, out hd, out how, "Raw_Salmon")) { got = true; break; } } else got = MackerelHeadDeg(slot, st, out hd, out how); if (!got) hd = 90f; }
                        if (GrillAlignOff.TryGetValue(rid, out alignOn) && alignOn != 0f && alignOn != 1f) hd += alignOn;
                        RotateFootprint(mf, st, hd);
                    }
                }
                // 위에서 본 모양의 넓이 가중 가운데(눈에 보이는 무게 중심). 더듬이·다리처럼 가는 부분은 넓이가 작아 거의 무시됨
                var vw = mf.sharedMesh.vertices; var tri = mf.sharedMesh.triangles;
                var pl = new Vector3[vw.Length]; for (int i = 0; i < vw.Length; i++) pl[i] = st.InverseTransformPoint(mf.transform.TransformPoint(vw[i]));
                double ax = 0, az = 0, aw = 0;
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    var p0 = pl[tri[i]]; var p1 = pl[tri[i + 1]]; var p2 = pl[tri[i + 2]];
                    double ar = System.Math.Abs((p1.x - p0.x) * (p2.z - p0.z) - (p2.x - p0.x) * (p1.z - p0.z)) * 0.5;
                    ax += ar * (p0.x + p1.x + p2.x) / 3.0; az += ar * (p0.z + p1.z + p2.z) / 3.0; aw += ar;
                }
                if (aw <= 1e-9) return false;
                // 윗면·아랫면이 둘 다 더해져도 같은 모양이라 가운데는 같음
                var dl = new Vector3(target.x - (float)(ax / aw), 0, target.z - (float)(az / aw));
                var ld = mf.transform.InverseTransformVector(st.TransformVector(dl));
                var vs = mf.sharedMesh.vertices; for (int i = 0; i < vs.Length; i++) vs[i] += ld;
                mf.sharedMesh.vertices = vs; mf.sharedMesh.RecalculateBounds();
                return true;
            }
            catch { return false; }
        }
        static void CenterOnGrillRef(GameObject root, Vector3 extra)
        {
            try
            {
                var slot = root.GetComponentInParent<CookingSlot>(); if (slot == null) return;
                var conns = Traverse.Create(slot).Field("itemConnections").GetValue<List<CookItemConnection>>(); if (conns == null) return;
                var mine = conns.FirstOrDefault(x => x.rawItem == root || x.cookedItem == root);
                bool big = mine != null && mine.cookableItem != null && mine.cookableItem.settings_cookable.CookingSlotsRequired > 1;
                // 큰 재료(2칸)는 기준 메기가 뼈대 모델이라 위치를 믿을 수 없음 -> 예전 방식(원래 자리 모델 가운데 + grillpos)
                if (big) return;
                var refItem = Main.V(big ? "Raw_Catfish" : "Raw_Mackerel");
                var rc = conns.FirstOrDefault(x => x.cookableItem == refItem); if (rc == null || rc.rawItem == null || rc.rawItem == root) return;
                Bounds? rb = null; { bool was = rc.rawItem.activeSelf; rc.rawItem.SetActive(true); foreach (var rr in rc.rawItem.GetComponentsInChildren<Renderer>()) { if (!rr.enabled || rr is ParticleSystemRenderer) continue; if (rb == null) rb = rr.bounds; else { var t0 = rb.Value; t0.Encapsulate(rr.bounds); rb = t0; } } rc.rawItem.SetActive(was); }
                var mb = MeshWorldBounds(root); if (rb == null || mb == null) return;
                var mf = root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.sharedMesh != null && x.sharedMesh.name.EndsWith("_fit")); if (mf == null) return;
                // 앞·오른쪽: 원래 생선이 누운 길이 방향을 좌우로
                var stand = root.GetComponentInParent<Block>();
                var rmf = rc.rawItem.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.sharedMesh != null);
                Vector3 right = stand != null ? Vector3.ProjectOnPlane(stand.transform.right, Vector3.up) : Vector3.right;
                if (rmf != null) { var rs = rmf.sharedMesh.bounds.size; var ax = rs.x >= rs.y && rs.x >= rs.z ? Vector3.right : (rs.y >= rs.z ? Vector3.up : Vector3.forward); var la = Vector3.ProjectOnPlane(rmf.transform.TransformDirection(ax), Vector3.up); if (la.sqrMagnitude > 0.0001f) right = la; }
                right.Normalize(); if (stand != null && Vector3.Dot(right, stand.transform.right) < 0) right = -right;
                var fwd = Vector3.Cross(right, Vector3.up).normalized;
                var d = rb.Value.center - mb.Value.center; d.y = 0;
                // 0.7.35: 석쇠 뒤쪽 칸은 원래 생선 가운데가 뒤 테두리에 붙어 보여서, 작은 재료는 석쇠 칸들의 가운데 쪽으로 GrillPull 만큼 당김
                if (GrillPull > 0f && stand != null)
                {
                    Vector3 sum = Vector3.zero; int cnt = 0;
                    foreach (var os in stand.GetComponentsInChildren<CookingSlot>(true))
                    {
                        var oc = Traverse.Create(os).Field("itemConnections").GetValue<List<CookItemConnection>>(); var orc = oc != null ? oc.FirstOrDefault(x => x.cookableItem == refItem) : null;
                        if (orc == null || orc.rawItem == null) continue;
                        bool ow = orc.rawItem.activeSelf; orc.rawItem.SetActive(true);
                        Bounds? ob2 = null; foreach (var rr in orc.rawItem.GetComponentsInChildren<Renderer>()) { if (!rr.enabled || rr is ParticleSystemRenderer) continue; if (ob2 == null) ob2 = rr.bounds; else { var t1 = ob2.Value; t1.Encapsulate(rr.bounds); ob2 = t1; } }
                        orc.rawItem.SetActive(ow);
                        if (ob2 != null) { sum += ob2.Value.center; cnt++; }
                    }
                    if (cnt > 1) { var pull = (sum / cnt - rb.Value.center) * GrillPull; pull.y = 0; d += pull; }
                }
                // grillshift.<석쇠 이름>=x,z : 그 석쇠의 작은 재료를 블록 기준으로 더 옮김(m). 칸들이 뒤쪽에 몰린 석쇠용
                if (stand != null) { Vector2 gs; if (GrillShift.TryGetValue(stand.name.Replace("(Clone)", "").Trim().ToLowerInvariant(), out gs)) d += stand.transform.rotation * new Vector3(gs.x, 0, gs.y); }
                d += right * extra.x + fwd * extra.z + Vector3.up * extra.y;
                var ld = mf.transform.InverseTransformVector(d);
                var vs = mf.sharedMesh.vertices; for (int i = 0; i < vs.Length; i++) vs[i] += ld;
                mf.sharedMesh.vertices = vs; mf.sharedMesh.RecalculateBounds();
            }
            catch { }
        }
        public static void ApplySlot(GameObject root, string id)
        {
            float m; if (!SlotScale.TryGetValue(id, out m)) m = 1f;
            Vector3 sr; SlotRot.TryGetValue(id, out sr);
            Vector3 spos; SlotPos.TryGetValue(id, out spos);
            Apply(root, id, m, sr, true, spos);
            float lift0; if (!SlotLift.TryGetValue(id, out lift0)) lift0 = 0f;
            Ground(root, lift0);
            if (!SlotModels.Any(x => x.Key == root)) SlotModels.Add(new KeyValuePair<GameObject, string>(root, id));
        }

        public static void Apply(GameObject root, string id) { Apply(root, id, 1f); }


        // 0.7.35: 모델 바닥을 원래 재료 바닥 높이에 맞춤 (돌려 세우면 조리대·석쇠를 뚫고 들어가던 문제)
        static void Ground(GameObject root, float lift)
        {
            try
            {
                var mf = root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.sharedMesh != null && x.sharedMesh.name.EndsWith("_fit"));
                if (mf == null || !originalMesh.ContainsKey(mf)) return;
                var up = mf.transform.InverseTransformDirection(Vector3.up).normalized;
                var ob = originalMesh[mf].bounds; float want = float.MaxValue;
                for (int cx = 0; cx < 2; cx++) for (int cy = 0; cy < 2; cy++) for (int cz = 0; cz < 2; cz++)
                    want = Mathf.Min(want, Vector3.Dot(new Vector3(cx == 0 ? ob.min.x : ob.max.x, cy == 0 ? ob.min.y : ob.max.y, cz == 0 ? ob.min.z : ob.max.z), up));
                float have = float.MaxValue; foreach (var v in mf.sharedMesh.vertices) have = Mathf.Min(have, Vector3.Dot(v, up));
                if (float.IsNaN(want) || float.IsInfinity(want) || have == float.MaxValue) return;
                var d = up * (want - have + lift / Mathf.Max(0.0001f, mf.transform.lossyScale.y));
                var vs = mf.sharedMesh.vertices; for (int i = 0; i < vs.Length; i++) vs[i] += d;
                mf.sharedMesh.vertices = vs; mf.sharedMesh.RecalculateBounds();
            }
            catch { }
        }
        public static void Apply(GameObject root, string id, float mul) { Apply(root, id, mul, Vector3.zero, false); }
        public static void Apply(GameObject root, string id, float mul, Vector3 slotRot, bool slotMode, Vector3 slotPos = default(Vector3))
        {
            Quaternion slotFrame = Quaternion.identity;
            // 0.7.35: 한 번 바꾼 메시는 원래 메시 크기로 다시 고름(바로 반영 때 다른 부품을 기준으로 잡아 자리가 바뀌던 문제)
            var mfs = root.GetComponentsInChildren<MeshFilter>(true).Where(x => x.sharedMesh != null && x.GetComponent<Renderer>() != null).ToList();
            var mf = mfs.FirstOrDefault(x => originalMesh.ContainsKey(x)) ?? mfs.OrderByDescending(x => x.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            if (mf == null) return;
            var rend = mf.GetComponent<Renderer>();
            if (!originalMesh.ContainsKey(mf)) { originalMesh[mf] = mf.sharedMesh; originalMats[mf] = rend.sharedMaterials; }
            var b = originalMesh[mf].bounds;
            var glb = LoadGlb(id);
            if (glb != null)
            {
                // 원본 메시 자리에 맞춰 GLB 메시를 옮기고(정점 자체를 변환) 같은 MeshFilter에 넣음 -> 1인칭·3인칭 모두 원본과 같은 손 위치
                var tsize = b.size; Vector3 taxis = tsize.x >= tsize.y && tsize.x >= tsize.z ? Vector3.right : (tsize.y >= tsize.z ? Vector3.up : Vector3.forward);
                var gsize = glb.size; Vector3 gaxis = gsize.x >= gsize.y && gsize.x >= gsize.z ? Vector3.right : (gsize.y >= gsize.z ? Vector3.up : Vector3.forward);
                float tl = Mathf.Max(tsize.x, Mathf.Max(tsize.y, tsize.z)), gl = Mathf.Max(gsize.x, Mathf.Max(gsize.y, gsize.z));
                Vector3 er; ExtraRot.TryGetValue(id, out er);
                float es; if (!ExtraScale.TryGetValue(id, out es)) es = 1f;
                var rot = Quaternion.FromToRotation(gaxis, taxis) * Quaternion.Euler(er);
                if (slotMode)
                {
                    // 0.7.35: 조리대 칸은 칸마다 원래 재료 모델이 다른 각도로 놓여 있어서, 원래 모델 방향을 따르지 않고
                    // 모델 본래의 위쪽을 세상 위쪽에 맞춰 세운 뒤(칸 방향으로 돌림) slotrot.<재료>(세상 기준 각도)를 더함
                    // 칸마다 원래 모델 방향이 달라서, 조리대(냄비·주서기) 앞쪽을 기준으로 모두 같은 쪽(앞)을 보게 함
                    Component table = mf.GetComponentInParent<CookingTable>(); if (table == null) table = mf.GetComponentInParent<Block>();
                    var fwd = table != null ? Vector3.ProjectOnPlane(table.transform.forward * SlotFacing, Vector3.up) : Vector3.ProjectOnPlane(mf.transform.forward, Vector3.up);
                    if (table != null && !(table is CookingTable))
                    {
                        // 0.7.35: 석쇠는 종류마다 앞뒤·좌우 축이 달라서, 같은 칸의 원래 생선이 누운 길이 방향을 좌우로 삼고
                        // 그에 수직을 앞으로 삼음. 석쇠 종류별 차이는 grillyaw.<석쇠 이름>=각도 하나로만 보정
                        // 0.7.35: 칸마다 원래 고등어 방향이 달라 재료 방향이 칸마다 달랐음 -> 조리대 블록 x축으로 통일 (방향은 CenterOnSurface가 다시 맞춤)
                        var la = Vector3.ProjectOnPlane(table.transform.right, Vector3.up);
                        if (la.sqrMagnitude < 0.0001f) la = Vector3.ProjectOnPlane(mf.transform.TransformDirection(taxis), Vector3.up);
                        la.Normalize();
                        float gy; GrillYaw.TryGetValue(table.name.Replace("(Clone)", "").Trim().ToLowerInvariant(), out gy);
                        fwd = Quaternion.AngleAxis(gy, Vector3.up) * Vector3.Cross(la, Vector3.up);
                    }
                    if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.ProjectOnPlane(mf.transform.up, Vector3.up);
                    if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                    slotFrame = Quaternion.LookRotation(fwd.normalized, Vector3.up);
                    var world = slotFrame * Quaternion.Euler(slotRot);
                    rot = Quaternion.Inverse(mf.transform.rotation) * world;
                    // 크기는 칸 쪽 단위로: 원래 메시 가장 긴 변(세상 길이)에 맞춤
                    var ls = mf.transform.lossyScale; float lsc = Mathf.Max(0.0001f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f);
                    var wsize = Vector3.Scale(tsize, new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)));
                    tl = Mathf.Max(wsize.x, Mathf.Max(wsize.y, wsize.z)) / lsc;
                }
                float s = gl > 0 ? tl / gl * es * mul : 1f;
                var src = glb.mesh;
                var vs = src.vertices; var ns = src.normals;
                // 0.7.35: 칸·석쇠는 모델 원점이 아니라 모델 가운데를 원래 자리 가운데에 맞춤(원점이 한쪽에 있으면 옆으로 쏠렸음)
                var gc = slotMode ? src.bounds.center : Vector3.zero;
                var shift = Vector3.zero;
                if (slotMode && slotPos != Vector3.zero) shift = mf.transform.InverseTransformVector(slotFrame * slotPos);
                for (int i = 0; i < vs.Length; i++) { vs[i] = b.center + shift + rot * ((vs[i] - gc) * s); if (ns.Length == vs.Length) ns[i] = rot * ns[i]; }
                var m = new Mesh { name = src.name + "_fit" };
                if (vs.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.vertices = vs; m.uv = src.uv; if (ns.Length == vs.Length) m.normals = ns;
                m.triangles = src.triangles; m.RecalculateBounds(); if (ns.Length != vs.Length) m.RecalculateNormals();
                Main.created.Add(m);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer) && r != rend) r.enabled = false;
                foreach (Transform ch in mf.transform) if (ch.name.StartsWith("RMF_Model_")) Object.Destroy(ch.gameObject);
                if (mf.sharedMesh != null && mf.sharedMesh.name.EndsWith("_fit")) { Main.created.Remove(mf.sharedMesh); Object.Destroy(mf.sharedMesh); }
                mf.sharedMesh = m;
                rend.enabled = true;
                var key = "glb_" + id;
                Material gm;
                if (!matCache.TryGetValue(key, out gm) || gm == null)
                {
                    Color tint; if (!Tint.TryGetValue(id, out tint)) tint = Color.white;
                    gm = new Material(originalMats[mf][0]) { name = "RMF_GlbMat_" + id, color = tint, mainTexture = glb.tex };
                    foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" })
                        if (gm.HasProperty(p)) gm.SetTexture(p, null);
                    gm.DisableKeyword("_METALLICGLOSSMAP"); gm.DisableKeyword("_EMISSION"); gm.DisableKeyword("_NORMALMAP");
                    if (gm.HasProperty("_Glossiness")) gm.SetFloat("_Glossiness", id == "shrimp" || id == "squid" || id == "octopus" || id == "tuna" || id.StartsWith("grilled_") ? 0.45f : 0.12f);
                    if (gm.HasProperty("_Metallic")) gm.SetFloat("_Metallic", 0f);
                    Main.created.Add(gm); matCache[key] = gm;
                }
                rend.sharedMaterials = new[] { gm };
                applied.RemoveAll(x => x.Key == mf);
                applied.Add(new KeyValuePair<MeshFilter, string>(mf, id));
                return;
            }
            if (id == "tuna")
            {
                // 참치: 원본 연어 모양을 짙은 남색으로 칠하고 조금 크게
                var mats = rend.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null) { var k = "tuna_" + mats[i].name; Material tm; if (!matCache.TryGetValue(k, out tm) || tm == null) { tm = new Material(mats[i]) { name = "RMF_Tuna" }; tm.color = new Color(0.42f, 0.52f, 0.78f); Main.created.Add(tm); matCache[k] = tm; } mats[i] = tm; }
                rend.sharedMaterials = mats;
                mf.transform.localScale = mf.transform.localScale * 1.2f;
                return;
            }
            Mesh mesh; Color[] colors; float gloss;
            if (!meshCache.TryGetValue(id, out mesh) || mesh == null)
            {
                mesh = Make(id, out colors, out gloss);
                Main.created.Add(mesh); meshCache[id] = mesh;
            }
            Make(id, out colors, out gloss); // 색 정보만 다시 얻음 (메시는 캐시 사용)
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer)) r.enabled = false;
            // 원본의 가장 긴 축에 새 모양의 길이(+Z)를 맞춤
            var size = b.size; Vector3 axis = size.x >= size.y && size.x >= size.z ? Vector3.right : (size.y >= size.z ? Vector3.up : Vector3.forward);
            float len = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            bool round = id == "rice" || id == "flour" || id == "garlic" || id == "onion" || id.StartsWith("seed");
            var go = new GameObject("RMF_Model_" + id);
            go.layer = mf.gameObject.layer;
            go.transform.SetParent(mf.transform, false);
            go.transform.localPosition = b.center;
            go.transform.localRotation = round ? Quaternion.identity : Quaternion.FromToRotation(Vector3.forward, axis);
            go.transform.localScale = Vector3.one * (round ? len * 1.1f : len);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var nr = go.AddComponent<MeshRenderer>();
            var list = new Material[mesh.subMeshCount];
            for (int i = 0; i < list.Length; i++) list[i] = Mat(rend.sharedMaterial, colors[Mathf.Min(i, colors.Length - 1)], gloss, id + i);
            nr.sharedMaterials = list;
        }
    }

    // ------------------------------------------------------------------
    // 아주 작은 GLB(glTF 바이너리) 읽기: 첫 메시의 위치·법선·UV·인덱스와 기본 색 텍스처만
    // ------------------------------------------------------------------
    // 아주 작은 JSON 파서 (Dictionary<string,object> / List<object> / double / string / bool / null)
    public static class MiniJson
    {
        public static object Parse(string s) { int i = 0; return Val(s, ref i); }
        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Val(string s, ref int i)
        {
            Ws(s, ref i);
            char c = s[i];
            if (c == '{')
            {
                var d = new Dictionary<string, object>(); i++; Ws(s, ref i);
                if (s[i] == '}') { i++; return d; }
                while (true) { Ws(s, ref i); var k = Str(s, ref i); Ws(s, ref i); i++; d[k] = Val(s, ref i); Ws(s, ref i); if (s[i] == ',') { i++; continue; } i++; return d; }
            }
            if (c == '[')
            {
                var l = new List<object>(); i++; Ws(s, ref i);
                if (s[i] == ']') { i++; return l; }
                while (true) { l.Add(Val(s, ref i)); Ws(s, ref i); if (s[i] == ',') { i++; continue; } i++; return l; }
            }
            if (c == '"') return Str(s, ref i);
            if (s.Substring(i).StartsWith("true")) { i += 4; return true; }
            if (s.Substring(i).StartsWith("false")) { i += 5; return false; }
            if (s.Substring(i).StartsWith("null")) { i += 4; return null; }
            int st = i; while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            return double.Parse(s.Substring(st, i - st), System.Globalization.CultureInfo.InvariantCulture);
        }
        static string Str(string s, ref int i)
        {
            var sb = new System.Text.StringBuilder(); i++;
            while (s[i] != '"') { if (s[i] == '\\') { i++; char e = s[i]; sb.Append(e == 'n' ? '\n' : e == 't' ? '\t' : e == 'u' ? (char)Convert.ToInt32(s.Substring(i + 1, 4), 16) : e); if (e == 'u') i += 4; } else sb.Append(s[i]); i++; }
            i++; return sb.ToString();
        }
    }

    public static class Glb
    {
        static object G(object o, string k) { var d = o as Dictionary<string, object>; object v; return d != null && d.TryGetValue(k, out v) ? v : null; }
        static object G(object o, int idx) { var l = o as List<object>; return l != null && idx < l.Count ? l[idx] : null; }
        static int I(object o) { return o == null ? 0 : Convert.ToInt32(o); }
        static int? IN(object o) { return o == null ? (int?)null : Convert.ToInt32(o); }
        static float F(object o) { return Convert.ToSingle(o); }

        public static Models.GlbModel Load(byte[] b, string name)
        {
            try
            {
                if (b.Length < 20 || BitConverter.ToUInt32(b, 0) != 0x46546C67) return null;
                int jsonLen = (int)BitConverter.ToUInt32(b, 12);
                var json = MiniJson.Parse(System.Text.Encoding.UTF8.GetString(b, 20, jsonLen));
                int binStart = 20 + jsonLen + 8;
                var accessors = G(json, "accessors");
                var views = G(json, "bufferViews");
                Func<int, int, byte[]> viewBytes = (vi, dummy) =>
                {
                    var v = G(views, vi); int off = IN(G(v, "byteOffset")) ?? 0; int len = I(G(v, "byteLength"));
                    var r = new byte[len]; Buffer.BlockCopy(b, binStart + off, r, 0, len); return r;
                };
                Func<int, float[]> floats = (ai) =>
                {
                    var a = G(accessors, ai); var v = G(views, I(G(a, "bufferView")));
                    var ty = (string)G(a, "type");
                    int comps = ty == "VEC3" ? 3 : ty == "VEC2" ? 2 : ty == "VEC4" ? 4 : 1;
                    int count = I(G(a, "count")); int stride = IN(G(v, "byteStride")) ?? comps * 4;
                    int start = binStart + (IN(G(v, "byteOffset")) ?? 0) + (IN(G(a, "byteOffset")) ?? 0);
                    var r = new float[count * comps];
                    for (int i = 0; i < count; i++) for (int k = 0; k < comps; k++) r[i * comps + k] = BitConverter.ToSingle(b, start + i * stride + k * 4);
                    return r;
                };
                Func<int, int[]> ints = (ai) =>
                {
                    var a = G(accessors, ai); var v = G(views, I(G(a, "bufferView")));
                    int ct = I(G(a, "componentType")); int count = I(G(a, "count"));
                    int start = binStart + (IN(G(v, "byteOffset")) ?? 0) + (IN(G(a, "byteOffset")) ?? 0);
                    var r = new int[count];
                    for (int i = 0; i < count; i++) r[i] = ct == 5125 ? (int)BitConverter.ToUInt32(b, start + i * 4) : ct == 5123 ? BitConverter.ToUInt16(b, start + i * 2) : b[start + i];
                    return r;
                };
                // 노드 변환(회전·크기)을 찾아 적용
                Matrix4x4 nodeM = Matrix4x4.identity;
                var nodes = G(json, "nodes") as List<object>;
                if (nodes != null)
                    foreach (var nd in nodes)
                        if (G(nd, "mesh") != null)
                        {
                            var t = G(nd, "translation"); var r = G(nd, "rotation"); var sc = G(nd, "scale");
                            var T = t != null ? new Vector3(F(G(t, 0)), F(G(t, 1)), F(G(t, 2))) : Vector3.zero;
                            var R = r != null ? new Quaternion(F(G(r, 0)), F(G(r, 1)), F(G(r, 2)), F(G(r, 3))) : Quaternion.identity;
                            var S = sc != null ? new Vector3(F(G(sc, 0)), F(G(sc, 1)), F(G(sc, 2))) : Vector3.one;
                            nodeM = Matrix4x4.TRS(T, R, S);
                            break;
                        }
                var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
                int texImage = -1;
                foreach (var prim in (List<object>)G(G(G(json, "meshes"), 0), "primitives"))
                {
                    int baseIdx = verts.Count;
                    var attr = G(prim, "attributes");
                    var P = floats(I(G(attr, "POSITION")));
                    var N = G(attr, "NORMAL") != null ? floats(I(G(attr, "NORMAL"))) : null;
                    var U = G(attr, "TEXCOORD_0") != null ? floats(I(G(attr, "TEXCOORD_0"))) : null;
                    int n = P.Length / 3;
                    for (int i = 0; i < n; i++)
                    {
                        var p = nodeM.MultiplyPoint3x4(new Vector3(P[i * 3], P[i * 3 + 1], P[i * 3 + 2]));
                        verts.Add(new Vector3(-p.x, p.y, p.z)); // glTF(오른손) -> Unity(왼손)
                        if (N != null) { var q = nodeM.MultiplyVector(new Vector3(N[i * 3], N[i * 3 + 1], N[i * 3 + 2])).normalized; norms.Add(new Vector3(-q.x, q.y, q.z)); }
                        uvs.Add(U != null ? new Vector2(U[i * 2], 1f - U[i * 2 + 1]) : Vector2.zero);
                    }
                    if (G(prim, "indices") != null)
                    {
                        var ix = ints(I(G(prim, "indices")));
                        for (int i = 0; i + 2 < ix.Length; i += 3) { tris.Add(baseIdx + ix[i]); tris.Add(baseIdx + ix[i + 2]); tris.Add(baseIdx + ix[i + 1]); }
                    }
                    if (texImage < 0 && G(prim, "material") != null && G(json, "materials") != null)
                    {
                        var mat = G(G(json, "materials"), I(G(prim, "material")));
                        var bct = G(G(mat, "pbrMetallicRoughness"), "baseColorTexture");
                        if (bct != null) texImage = I(G(G(G(json, "textures"), I(G(bct, "index"))), "source"));
                    }
                }
                if (verts.Count == 0) return null;
                // 가운데로 옮김
                var bounds = new Bounds(verts[0], Vector3.zero); foreach (var v in verts) bounds.Encapsulate(v);
                for (int i = 0; i < verts.Count; i++) verts[i] -= bounds.center;
                var mesh = new Mesh { name = name };
                if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(verts); mesh.SetUVs(0, uvs);
                if (norms.Count == verts.Count) mesh.SetNormals(norms);
                mesh.SetTriangles(tris, 0);
                if (norms.Count != verts.Count) mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                Main.created.Add(mesh);
                Texture2D tex = null;
                if (texImage >= 0)
                {
                    var img = G(G(json, "images"), texImage);
                    var data = viewBytes(I(G(img, "bufferView")), 0);
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    if (tex.LoadImage(data)) { tex.name = name + "_tex"; Main.created.Add(tex); } else tex = null;
                }
                return new Models.GlbModel { mesh = mesh, tex = tex, size = bounds.size };
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] GLB 읽기 실패 " + name + ": " + e.Message); return null; }
        }
    }

    // 손에 든 복제본이 원본 물체의 위치·회전·크기를 따라가고, 재료별 1인칭(fp)·3인칭(tp) 자세를 더함
    // snap=true인 재료는 3인칭에서 실제 오른손 뼈 위치로 옮김 (감자·비트·해조류 원본은 3인칭에서 손에서 떨어져 보임)
    public class RmfFollow : MonoBehaviour
    {
        bool rmfErr; // 0.7.33: 매 프레임 오류가 나도 알림·기록은 한 번만
        public Transform src;
        public string id;
        public bool snap;
        Network_Player player;
        Transform hand, handMid;
        bool searched;

        public static string HandBoneName = "DEF-hand_R"; // 3인칭에서 손에 든 재료를 붙일 오른손 뼈
        public static float PalmLerp = 0.6f;
        public static string LastInfo = "";
        string usedBoneName;

        void FindHand()
        {
            searched = true; usedBoneName = HandBoneName; hand = null; handMid = null;
            try
            {
                if (!string.IsNullOrEmpty(HandBoneName))
                {
                    foreach (var t in player.GetComponentsInChildren<Transform>(true))
                        if (t.name == HandBoneName) { hand = t; break; }
                    if (hand != null)
                    {
                        // 손가락 쪽 자식 중 가장 긴 것을 손바닥 방향으로
                        Transform best = null; float bd = 0f;
                        foreach (Transform ch in hand) { var d = (ch.position - hand.position).magnitude; if (d > bd) { bd = d; best = ch; } }
                        handMid = best;
                        return;
                    }
                }
                var anim = player.Animator != null ? player.Animator.anim : null;
                if (anim != null && anim.isHuman)
                {
                    hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                    handMid = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
                }
                if (hand == null)
                    foreach (var t in player.GetComponentsInChildren<Transform>(true))
                    {
                        var n = t.name.ToLowerInvariant();
                        if (hand == null && (n.EndsWith("hand_r") || n.EndsWith("righthand") || n.EndsWith("hand.r") || n == "r_hand")) hand = t;
                    }
            }
            catch { }
        }

        // 0.7.19: 손가락 더 굽히기. 애니메이션이 정한 손가락 각도에 curl 각도를 더함(매 프레임, 애니메이션이 안 건드린 뼈는 처음 각도 기준)
        static readonly string[] fingerKeys = { "thumb", "index", "middle", "ring", "pinky" };
        List<Transform>[] fingers;
        readonly Dictionary<Transform, Quaternion> curlBase = new Dictionary<Transform, Quaternion>(), curlSet = new Dictionary<Transform, Quaternion>();
        void ApplyCurl()
        {
            float[] c;
            if (!Models.Curl.TryGetValue(id, out c)) return;
            if (player == null) return;
            if (fingers == null)
            {
                fingers = new List<Transform>[5];
                for (int i = 0; i < 5; i++) fingers[i] = new List<Transform>();
                foreach (var t in player.GetComponentsInChildren<Transform>(true))
                {
                    var n = t.name.ToLowerInvariant();
                    // 손가락은 ORG- 뼈가 애니메이션으로 움직이고 DEF- 뼈(이름 끝 _R_01 등)는 그 자식으로 따라감 -> ORG- 뼈를 굽힘
                    if (!n.StartsWith("org-") || !(n.EndsWith("_r") || n.EndsWith(".r"))) continue;
                    for (int i = 0; i < 5; i++) if (n.Contains(fingerKeys[i])) { fingers[i].Add(t); break; }
                }
            }
            var axis = new Vector3(c[0], c[1], c[2]);
            if (axis.sqrMagnitude < 0.0001f) return;
            for (int i = 0; i < 5; i++)
            {
                if (c[3 + i] == 0f) continue;
                foreach (var t in fingers[i])
                {
                    Quaternion last;
                    var cur = t.localRotation;
                    var bas = curlSet.TryGetValue(t, out last) && Quaternion.Angle(last, cur) < 0.01f ? curlBase[t] : cur;
                    curlBase[t] = bas;
                    t.localRotation = bas * Quaternion.AngleAxis(c[3 + i], axis);
                    curlSet[t] = t.localRotation;
                }
            }
        }
        public static string FingerInfo(Network_Player player)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var t in player.GetComponentsInChildren<Transform>(true))
            {
                var n = t.name.ToLowerInvariant();
                if (fingerKeys.Any(k => n.Contains(k))) sb.AppendLine(t.name + " <- " + (t.parent != null ? t.parent.name : "-") + " rot=" + t.localEulerAngles.ToString("F0"));
            }
            return sb.ToString();
        }

        // 원본 물체는 애니메이션이 이름으로 움직이므로, 복제본을 든 동안 원본을 '보이지 않게 켜 두고' 그 움직임을 그대로 따라감
        readonly List<Renderer> hiddenSrc = new List<Renderer>();
        bool activatedSrc;
        int lastLayer = -1;
        MeshFilter centerMf;

        void OnDisable()
        {
            try
            {
            foreach (var r in hiddenSrc) if (r != null) r.enabled = true;
            hiddenSrc.Clear();
            if (activatedSrc && src != null) src.gameObject.SetActive(false);
            activatedSrc = false;
            }
            catch (Exception e) { if (!rmfErr) { rmfErr = true; RmfSafe.Report("RmfFollow.OnDisable", e); } }
        }

        void LateUpdate()
        {
            try
            {
            if (src == null) return;
            // 1인칭에선 손 카메라(HandCamera) 레이어, 3인칭에선 기본 레이어. 게임은 시작할 때 모은 원본 물체만 바꾸므로 복제본은 원본 레이어를 따라감
            int layer = src.gameObject.layer;
            if (layer != lastLayer)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                lastLayer = layer;
            }
            if (player == null) player = GetComponentInParent<Network_Player>();
            bool tp = player != null && (!player.IsLocalPlayer || (player.currentModel != null && player.currentModel.thirdPersonSettings != null && player.currentModel.thirdPersonSettings.ThirdPersonModel));
            var pose = id != null ? Models.GetPose(id, tp) : Models.Pose.Identity;
            if (id != null) { try { ApplyCurl(); } catch { } }
            bool doSnap = tp && (id != null ? Models.GetSnap(id, snap) : snap) && player != null;
            transform.localRotation = src.localRotation;
            transform.localScale = src.localScale;
            transform.localPosition = src.localPosition;
            if (id != null && player != null && (pose.scale != 1f || pose.rot != Vector3.zero || pose.pos != Vector3.zero))
            {
                // 기준 축: 1인칭은 카메라(오른쪽·위·앞), 3인칭은 캐릭터 몸. 크기·회전은 물체 가운데를 기준으로.
                Transform frame = tp ? player.transform : (player.Camera != null ? player.Camera.transform : player.transform);
                if (centerMf == null) centerMf = GetComponentsInChildren<MeshFilter>().FirstOrDefault(m => m.sharedMesh != null && m.GetComponent<Renderer>() != null && m.GetComponent<Renderer>().enabled);
                Func<Vector3> center = () => centerMf != null ? centerMf.transform.TransformPoint(centerMf.sharedMesh.bounds.center) : transform.position;
                var c0 = center();
                transform.localScale = src.localScale * pose.scale;
                var rq = Quaternion.AngleAxis(pose.rot.y, frame.up) * Quaternion.AngleAxis(pose.rot.x, frame.right) * Quaternion.AngleAxis(pose.rot.z, frame.forward);
                transform.rotation = rq * transform.rotation;
                transform.position += c0 - center();
                transform.position += frame.right * pose.pos.x + frame.up * pose.pos.y + frame.forward * pose.pos.z;
            }
            if (!doSnap) return;
            if (!searched || usedBoneName != HandBoneName) FindHand();
            if (hand == null) { LastInfo = id + ": 손 뼈 못 찾음"; return; }
            var palm = handMid != null ? Vector3.Lerp(hand.position, handMid.position, PalmLerp) : hand.position;
            Bounds wb = new Bounds(); bool any = false;
            foreach (var r in GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is ParticleSystemRenderer)) { if (!any) { wb = r.bounds; any = true; } else wb.Encapsulate(r.bounds); }
            var wc = any ? wb.center : transform.position;
            transform.position += palm - wc;
            LastInfo = id + ": hand=" + hand.name + " mid=" + (handMid != null ? handMid.name : "-") + " palm=" + palm.ToString("F2") + " item=" + transform.position.ToString("F2");
            }
            catch (Exception e) { if (!rmfErr) { rmfErr = true; RmfSafe.Report("RmfFollow.LateUpdate", e); } }
        }
    }

    // 개발용 명령 파일: RMF_dev/cmd.txt 에 한 줄씩 적으면 차례로 실행 (hold, view, cam, shot, wait, reload, restore)
    public class RmfDevCmd : MonoBehaviour
    {
        float next;
        bool running;
        public static string ShotDir { get { return System.IO.Path.Combine(Application.persistentDataPath, "RMF_shots"); } }

        bool autoLoading;
        // 0.7.35 개발용: RMF_dev/autoload.txt(월드 이름)가 있으면 메인 메뉴에서 그 월드를 바로 불러옴(한 번 쓰고 지움)
        System.Collections.IEnumerator AutoLoad(string world)
        {
            autoLoading = true;
            float until = Time.unscaledTime + 60f; LoadGameBox box = null;
            while (Time.unscaledTime < until && box == null) { box = Resources.FindObjectsOfTypeAll<LoadGameBox>().FirstOrDefault(x => x.gameObject.scene.IsValid()); if (box == null) yield return new WaitForSecondsRealtime(1f); }
            if (box == null) { Debug.LogWarning("[RMF] autoload: 불러오기 창 없음"); autoLoading = false; yield break; }
            yield return new WaitForSecondsRealtime(3f);
            try { box.Open(); } catch (Exception e) { Debug.LogWarning("[RMF] autoload open " + e.Message); }
            LoadGame_Selection pick = null; until = Time.unscaledTime + 30f;
            while (Time.unscaledTime < until && pick == null)
            {
                yield return new WaitForSecondsRealtime(1f);
                var sels = Traverse.Create(box).Field("loadGameSelections").GetValue<List<LoadGame_Selection>>();
                if (sels != null && sels.Count > 0) pick = sels.FirstOrDefault(x => x != null && x.text_GameName != null && x.text_GameName.text.Trim() == world) ?? (string.IsNullOrEmpty(world) ? sels[0] : null);
            }
            if (pick == null) { Debug.LogWarning("[RMF] autoload: 월드 못 찾음 " + world); autoLoading = false; yield break; }
            try { box.Button_SelectLoad(pick); } catch (Exception e) { Debug.LogWarning("[RMF] autoload select " + e.Message); }
            yield return new WaitForSecondsRealtime(1f);
            try { box.Button_LoadGame(); Debug.Log("[RMF] autoload: " + world); } catch (Exception e) { Debug.LogWarning("[RMF] autoload load " + e.Message); }
            autoLoading = false;
        }
        void Update()
        {
            if (running || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 1f;
            try
            {
                var ap = System.IO.Path.Combine(Main.DevDir, "autoload.txt");
                if (!autoLoading && System.IO.File.Exists(ap) && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "MainMenuScene")
                {
                    var w = System.IO.File.ReadAllText(ap).Trim(); System.IO.File.Delete(ap); StartCoroutine(AutoLoad(w));
                }
            }
            catch (Exception e) { Debug.LogWarning("[RMF] autoload " + e.Message); }
            try
            {
                var p = System.IO.Path.Combine(Main.DevDir, "cmd.txt");
                if (!System.IO.File.Exists(p)) return;
                var lines = System.IO.File.ReadAllLines(p);
                System.IO.File.Delete(p);
                StartCoroutine(Run(lines));
            }
            catch (Exception e) { Debug.LogWarning("[RMF_CMD] " + e.Message); }
        }

        System.Collections.IEnumerator QuitSoon() { yield return new WaitForSecondsRealtime(4f); Application.Quit(); }
        System.Collections.IEnumerator Run(string[] lines)
        {
            running = true;
            var log = new System.Text.StringBuilder();
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var a = line.Split(' ');
                float wait = 0.4f;
                try
                {
                    var player = RAPI.GetLocalPlayer();
                    var tps = player != null && player.currentModel != null ? player.currentModel.thirdPersonSettings : null;
                    switch (a[0])
                    {
                        case "pos":
                        {
                            // 2026-12-12 홍보 사진: pos : 플레이어 위치(뗏목 기준 좌표)와 보는 방향(yaw, pitch)
                            var pv = SingletonGeneric<GameManager>.Singleton.lockedPivot;
                            var lp = pv.InverseTransformPoint(player.transform.position);
                            float ry = 0, rp = 0;
                            foreach (var ml in player.GetComponentsInChildren<MouseLook>(true))
                            {
                                var tr = Traverse.Create(ml);
                                if (ml.axes == MouseLook.RotationAxes.MouseX) ry = tr.Property("rotX").GetValue<float>();
                                else if (ml.axes == MouseLook.RotationAxes.MouseY) rp = tr.Property("rotY").GetValue<float>();
                            }
                            var ci = System.Globalization.CultureInfo.InvariantCulture;
                            log.AppendLine("POS " + lp.x.ToString("0.00", ci) + " " + lp.y.ToString("0.00", ci) + " " + lp.z.ToString("0.00", ci) + " yaw=" + (ry - pv.eulerAngles.y).ToString("0.0", ci) + " pitch=" + rp.ToString("0.0", ci) + " 세계=" + player.transform.position.ToString("F1"));
                            break;
                        }
                        case "goto":
                        {
                            // goto x y z [yaw] [pitch] : 뗏목 기준 좌표로 플레이어를 옮기고 보는 방향을 맞춤 (홍보 사진 촬영용)
                            var ci = System.Globalization.CultureInfo.InvariantCulture;
                            var pv = SingletonGeneric<GameManager>.Singleton.lockedPivot;
                            var wp = pv.TransformPoint(new Vector3(float.Parse(a[1], ci), float.Parse(a[2], ci), float.Parse(a[3], ci)));
                            player.transform.position = wp;
                            if (a.Length > 5)
                            {
                                float yaw = float.Parse(a[4], ci) + pv.eulerAngles.y, pitch = float.Parse(a[5], ci);
                                foreach (var ml in player.GetComponentsInChildren<MouseLook>(true))
                                {
                                    var tr = Traverse.Create(ml);
                                    if (ml.axes == MouseLook.RotationAxes.MouseX) { tr.Field("targetRotX").SetValue(yaw); tr.Property("rotX").SetValue(yaw); }
                                    else if (ml.axes == MouseLook.RotationAxes.MouseY) { tr.Field("targetRotY").SetValue(pitch); tr.Property("rotY").SetValue(pitch); }
                                }
                            }
                            log.AppendLine("GOTO " + wp.ToString("F2"));
                            wait = 1f; break;
                        }
                        case "hud":
                        {
                            // hud 0|1 : 화면 UI(상태 막대, 단축칸, 조준점) 숨기기/되살리기. 홍보 사진용
                            bool on = a.Length > 1 && a[1] == "1";
                            if (!on)
                            {
                                RmfCookbook.HiddenCanvases.Clear();
                                foreach (var cv in Object.FindObjectsOfType<Canvas>())
                                    if (cv.isRootCanvas && cv.enabled && cv.renderMode != RenderMode.WorldSpace) { cv.enabled = false; RmfCookbook.HiddenCanvases.Add(cv); }
                            }
                            else { foreach (var cv in RmfCookbook.HiddenCanvases) if (cv != null) cv.enabled = true; RmfCookbook.HiddenCanvases.Clear(); }
                            log.AppendLine("HUD " + (on ? "켜짐" : "숨김 " + RmfCookbook.HiddenCanvases.Count));
                            wait = 0.4f; break;
                        }
                        case "hold":
                            {
                                var item = Main.V(a[1]);
                                Traverse.Create(player.PlayerItemManager).Method("SelectUsable", new[] { typeof(Item_Base) }, new object[] { item }).GetValue();
                                wait = 0.8f; break;
                            }
                        case "view":
                            if (tps != null) tps.ForceThirdPersonState(a[1] == "tp");
                            wait = 1.2f; break;
                        case "cam":
                            if (tps != null)
                            {
                                float px = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture), py = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
                                Traverse.Create(tps).Field("localCameraRotation").SetValue(new Vector3(px, py, 0f));
                                if (a.Length > 3) { float z = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture); Traverse.Create(tps).Field("targetZoom").SetValue(z); Traverse.Create(tps).Field("zoom").SetValue(z); }
                            }
                            wait = 1.5f; break;
                        case "shot":
                            System.IO.Directory.CreateDirectory(ShotDir);
                            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(ShotDir, a[1] + ".png"));
                            wait = 0.6f; break;
                        case "wait":
                            wait = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture); break;
                        case "uilist":
                            // 화면 위 캠버스 목록(사진을 가리는 RML 메뉴 찾기용)
                            foreach (var cv in Object.FindObjectsOfType<Canvas>()) if (cv.isRootCanvas) log.AppendLine("UI " + cv.gameObject.name + " order=" + cv.sortingOrder + " scene=" + cv.gameObject.scene.name);
                            break;
                        case "uihide":
                            // uihide <이름 일부> : 이름에 그 글자가 들어간 최상위 캠버스를 숨김(RML 메뉴 닫기)
                            foreach (var cv in Object.FindObjectsOfType<Canvas>()) if (cv.isRootCanvas && a.Length > 1 && cv.gameObject.name.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0) { cv.gameObject.SetActive(false); log.AppendLine("UI 숨김 " + cv.gameObject.name); }
                            wait = 0.3f; break;
                        case "reload":
                            Main.ResetFeatures(); log.AppendLine(Main.DevReload()); wait = 0.5f; break;
                        case "fingers":
                            log.AppendLine(RmfFollow.FingerInfo(player));
                            break;
                        case "bones":
                            {
                                var root = player.currentModel != null ? player.currentModel.transform : player.transform;
                                var anim = player.Animator != null ? player.Animator.anim : null;
                                log.AppendLine("isHuman=" + (anim != null && anim.isHuman) + " root=" + root.name);
                                if (anim != null && anim.isHuman) { var rh = anim.GetBoneTransform(HumanBodyBones.RightHand); log.AppendLine("humanRightHand=" + (rh != null ? rh.name : "null")); }
                                foreach (var t in player.GetComponentsInChildren<Transform>(true))
                                {
                                    var n = t.name.ToLowerInvariant();
                                    if (n.Contains("hand") || n.Contains("palm") || n.Contains("wrist") || n.Contains("finger") || n.Contains("holder"))
                                        log.AppendLine("  " + t.name + " <- " + (t.parent != null ? t.parent.name : "") + " active=" + t.gameObject.activeInHierarchy + " pos=" + t.position.ToString("F2"));
                                }
                                break;
                            }
                        case "fishing":
                            {
                                var fh = player.GetComponentInChildren<FishingBaitHandler>(true);
                                if (fh == null) { log.AppendLine("낚시 처리기 없음"); break; }
                                Action<string, RandomDropper> dump = (label, d) =>
                                {
                                    if (d == null) { log.AppendLine(label + ": 없음"); return; }
                                    var so = Traverse.Create(d).Field("randomDropperAsset").GetValue<SO_RandomDropper>();
                                    if (so == null || so.randomizer == null) { log.AppendLine(label + ": 표 없음"); return; }
                                    float tw = so.randomizer.TotalWeight;
                                    log.AppendLine(label + " (" + so.name + ", 가중치 합 " + tw + ")");
                                    foreach (var ri in so.randomizer.items)
                                    {
                                        var nm = ri.obj == null ? "(빈칸)" : ri.obj is Item_Base ? ((Item_Base)ri.obj).UniqueName : ri.obj.name + "[묶음]";
                                        log.AppendLine("   " + nm + "  " + (ri.weight / tw * 100f).ToString("0.0") + "%");
                                        var cat = ri.obj as SO_RandomizerCategory;
                                        if (cat != null && cat.randomizer != null) { float cw = cat.randomizer.TotalWeight; foreach (var ci in cat.randomizer.items) log.AppendLine("      " + (ci.obj is Item_Base ? ((Item_Base)ci.obj).UniqueName : ci.obj == null ? "(빈칸)" : ci.obj.name) + "  " + (ci.weight / cw * 100f).ToString("0.0") + "% (묶음 안)"); }
                                    }
                                };
                                dump("기본 낚싯대", Traverse.Create(fh).Field("defaultDropper").GetValue<RandomDropper>());
                                dump("금속 낚싯대", Traverse.Create(fh).Field("metalRodDropper").GetValue<RandomDropper>());
                                if (fh.baitConnections != null) foreach (var bc in fh.baitConnections) dump("미끼 " + (bc.bait != null ? bc.bait.UniqueName : "?"), bc.dropper);
                                log.AppendLine("모드 추가(미끼 없을 때 먼저 굴림): 오징어 " + Data.Squid * 100 + "%, 새우 " + Data.Shrimp * 100 + "%, 문어 " + Data.Octopus * 100 + "%, 참치(금속 낚싯대) " + Data.TunaMetalRod * 100 + "%");
                                break;
                            }
                        case "showslots":
                        case "clearslots":
                            {
                                // 가장 가까운 냄비·착즙기 칸에 재료 모양만 띄워 봄 (화면 확인용)
                                CookingTable best = null; float bd = 1e9f;
                                foreach (var ct in Object.FindObjectsOfType<CookingTable>()) { var dd = (ct.transform.position - player.transform.position).sqrMagnitude; if (dd < bd) { bd = dd; best = ct; } }
                                if (best == null) { log.AppendLine("조리대 없음"); break; }
                                var slots = Traverse.Create(best).Field("slots").GetValue<CookingTable_Slot[]>();
                                var names = a.Length > 1 ? a[1].Split(',') : new string[0];
                                for (int si = 0; slots != null && si < slots.Length; si++)
                                {
                                    var en = Traverse.Create(slots[si]).Field("objectEnabler").GetValue<ItemObjectEnabler>();
                                    if (en == null) continue;
                                    en.DeActivateAllModels();
                                    if (a[0] == "showslots" && si < names.Length) { var it = Main.V(names[si]); if (it != null) { en.ActivateModel(it); log.AppendLine("칸" + si + " " + names[si] + " 받음=" + en.DoesAcceptItem(it)); } }
                                }
                                log.AppendLine("조리대 " + best.name + " 거리 " + Mathf.Sqrt(bd).ToString("0.0") + "m, 칸 " + (slots != null ? slots.Length : 0));
                                break;
                            }
                        case "loot":
                            RecipeLoot.InjectAllLoaded();
                            RecipeLoot.EnsureBuyables();
                            foreach (var l in RecipeLoot.Log) log.AppendLine(l);
                            log.AppendLine("석쇠 칸에 더한 연결: " + Grill.Added);
                            foreach (var g in Data.Grilled) { Item_Base gi; if (Main.newItems.TryGetValue(g[2], out gi)) log.AppendLine(g[2] + " 굽기 -> " + (gi.settings_cookable.CookingResult != null && gi.settings_cookable.CookingResult.item != null ? gi.settings_cookable.CookingResult.item.UniqueName : "없음") + " (칸 " + gi.settings_cookable.CookingSlotsRequired + ", " + gi.settings_cookable.CookingTime + "초)"); }
                            break;
                        case "plantmesh":
                            {
                                // plantmesh <작물 이름 일부> : 작물 원형의 그림 부품(경로·메시·재질·크기) / wildcand <아이템> <힌트> : 야생 모델 후보 점수
                                foreach (var pp in Resources.FindObjectsOfTypeAll<Plant>().Where(x => x != null && x.name.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0 && !x.gameObject.scene.IsValid()).Take(4))
                                {
                                    log.AppendLine("PLANT " + pp.name + " item=" + (pp.item != null ? pp.item.UniqueName : "-"));
                                    foreach (var r in pp.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).Take(14))
                                    {
                                        var mf = r.GetComponent<MeshFilter>(); var mesh = mf != null ? mf.sharedMesh : (r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : null);
                                        string path = r.transform.name; for (var t = r.transform.parent; t != null && t != pp.transform; t = t.parent) path = t.name + "/" + path;
                                        log.AppendLine("  " + path + " on=" + r.gameObject.activeSelf + " mesh=" + (mesh != null ? mesh.name : "-") + " mat=" + string.Join(",", r.sharedMaterials.Where(m => m != null).Select(m => m.name + "(" + (m.shader != null ? m.shader.name : "-") + ")").ToArray()) + " 크기=" + r.bounds.size.ToString("F2") + " 로컬=" + r.transform.localPosition.ToString("F2") + " 배율=" + r.transform.lossyScale.ToString("F2"));
                                    }
                                }
                                break;
                            }
                        case "wildbrush":
                            {
                                // wildbrush <힌트> <모델묶음이름#번호> : 섬 작물 모양을 그 원래 모델로 바꿔 다시 만듦(점검용, 저장 안 함). 이름의 띄어쓰기는 _ 로
                                Models.WildBrush[a[1]] = a[2].Replace('_', ' '); var bp2 = Models.BrushPrefab(Models.WildBrush[a[1]]);
                                log.AppendLine("WILDBRUSH " + a[1] + " = " + Models.WildBrush[a[1]] + " 모델=" + (bp2 != null ? bp2.name : "없음"));
                                if (a.Length > 3) { var v3 = a[3].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); Models.WildTune[a[1]] = new Vector3(v3[0], v3[1], v3[2]); }
                                Models.Rewild(); break;
                            }
                        case "brushes":
                            {
                                // brushes [이름 일부] : 섬 생성용 원래 모델 묶음(SO_Brush) 이름과 첫 모델·크기
                                foreach (var b in Resources.LoadAll<SO_Brush>("").Where(x => x != null && (a.Length < 2 || x.name.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0)))
                                {
                                    var lst = Traverse.Create(b).Field("prefabs").GetValue() as System.Collections.IList; var g0 = lst != null && lst.Count > 0 ? lst[0] as GameObject : null;
                                    var rr = g0 != null ? g0.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray() : new Renderer[0];
                                    log.AppendLine("BRUSH " + b.name + " 모델수=" + (lst != null ? lst.Count : 0) + " 첫=" + (g0 != null ? g0.name : "-") + " 부품=" + rr.Length + " 메시=" + string.Join(",", rr.Take(3).Select(r => { var mf = r.GetComponent<MeshFilter>(); return mf != null && mf.sharedMesh != null ? mf.sharedMesh.name + "(" + mf.sharedMesh.bounds.size.ToString("F2") + ")" : r.name; }).ToArray()));
                                }
                                break;
                            }
                        case "wildcand":
                            {
                                var wi = Main.V(a[1]); string wh = a.Length > 2 ? a[2] : a[1];
                                foreach (var pi in Resources.FindObjectsOfTypeAll<PickupItem>())
                                {
                                    if (pi == null || pi.name.StartsWith("RMF_") || pi.name.StartsWith("Plant_")) continue;
                                    bool named = pi.name.IndexOf(wh, StringComparison.OrdinalIgnoreCase) >= 0; bool gives = false;
                                    try { if (pi.yieldHandler != null && pi.yieldHandler.yieldAsset != null && pi.yieldHandler.yieldAsset.yieldAssets != null) gives = pi.yieldHandler.yieldAsset.yieldAssets.Any(c => c != null && c.item != null && wi != null && c.item.UniqueIndex == wi.UniqueIndex); } catch { }
                                    if (!named && !gives) continue;
                                    var rs = pi.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer || r is SkinnedMeshRenderer).ToArray();
                                    log.AppendLine("CAND " + pi.name + " 씬=" + pi.gameObject.scene.IsValid() + " 줌=" + gives + " 이름=" + named + " 부품=" + rs.Length + " 메시=" + string.Join(",", rs.Take(4).Select(r => { var mf = r.GetComponent<MeshFilter>(); return mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : r.name; }).ToArray()) + " 크기=" + (rs.Length > 0 ? rs[0].bounds.size.ToString("F2") : "-"));
                                }
                                break;
                            }
                        case "findgo":
                            {
                                string q = a.Length > 1 ? a[1] : "";
                                int n = 0;
                                foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>().Where(g => g.transform.parent == null && g.name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).GroupBy(g => g.name).Select(g => g.First()))
                                {
                                    if (n++ > 60) break;
                                    var pi = go.GetComponentInChildren<PickupItem>(true);
                                    log.AppendLine("GO " + go.name + " scene=" + (go.scene.IsValid() ? go.scene.name : "asset") + " rend=" + go.GetComponentsInChildren<Renderer>(true).Length + " pickup=" + (pi != null) + " plant=" + (go.GetComponent<Plant>() != null));
                                }
                                foreach (var it in new[] { "Chili", "Turmeric", "Juniper", "CaveMushroom", "Berries_Red", "SilverAlgae", "SeaVine" })
                                {
                                    var iv = Main.V(it); var w = iv != null ? Models.FindWild(iv, it) : null;
                                    log.AppendLine("WILD " + it + " -> " + (w != null ? w.name + " scene=" + (w.scene.IsValid() ? w.scene.name : "asset") : "없음"));
                                }
                                log.AppendLine("pendingWild=" + Models.PendingWild.Count + " farm08=" + Main.Farm08 + " island=" + string.Join(",", Main.islandCrops.Select(c => c.seed.UniqueName + (Main.IslandActive(c) ? "" : "(다른모드)")).ToArray()));
                                break;
                            }
                        case "take":
                            {
                                // take <아이템> <개수> : 시험하다 생긴 아이템을 가방에서 뺌
                                var ti = Main.V(a[1]); int tn = a.Length > 2 ? int.Parse(a[2]) : 1;
                                if (ti != null) { int have = player.Inventory.GetItemCount(ti); int n2 = Mathf.Min(have, tn); if (n2 > 0) player.Inventory.RemoveItem(ti.UniqueName, n2); log.AppendLine("뺌 " + ti.UniqueName + " " + n2 + "/" + have); }
                                break;
                            }
                        case "grillsearch":
                            {
                                // grillsearch <재료id> [간격] : 석쇠 위 켜진 모델을 여러 각도로 돌려 보며 높이가 가장 낮은 각도 5개 (y 회전은 높이와 무관해 0)
                                string gid = a[1]; int step = a.Length > 2 ? int.Parse(a[2]) : 15;
                                var ent = Models.GrillModels.FirstOrDefault(x => x.Key != null && x.Key.activeInHierarchy && x.Value == gid);
                                if (ent.Key == null) { log.AppendLine("GSEARCH 켜진 모델 없음 " + gid); break; }
                                var stb2 = ent.Key.GetComponentInParent<Block>(); var stt2 = stb2 != null ? stb2.transform : ent.Key.transform;
                                Vector3 keep; bool had = Models.GrillRot.TryGetValue(gid, out keep);
                                var res = new List<KeyValuePair<float, string>>();
                                for (int rx = 0; rx < 360; rx += step) for (int rz = 0; rz < 360; rz += step)
                                {
                                    Models.GrillRot[gid] = new Vector3(rx, 0, rz); Models.ApplyGrill(ent.Key, gid);
                                    float mn = 1e9f, mx = -1e9f; float hx0 = 1e9f, hx1 = -1e9f, hz0 = 1e9f, hz1 = -1e9f;
                                    foreach (var mf2 in ent.Key.GetComponentsInChildren<MeshFilter>(true)) { if (mf2.sharedMesh == null || mf2.GetComponent<Renderer>() == null || !mf2.GetComponent<Renderer>().enabled) continue; foreach (var v0 in mf2.sharedMesh.vertices) { var lp = stt2.InverseTransformPoint(mf2.transform.TransformPoint(v0)) * 100f; mn = Mathf.Min(mn, lp.y); mx = Mathf.Max(mx, lp.y); hx0 = Mathf.Min(hx0, lp.x); hx1 = Mathf.Max(hx1, lp.x); hz0 = Mathf.Min(hz0, lp.z); hz1 = Mathf.Max(hz1, lp.z); } }
                                    res.Add(new KeyValuePair<float, string>(mx - mn, rx + ",0," + rz + " 높이=" + (mx - mn).ToString("0.0") + " 가로=" + (hx1 - hx0).ToString("0") + " 세로=" + (hz1 - hz0).ToString("0")));
                                }
                                if (had) Models.GrillRot[gid] = keep; else Models.GrillRot.Remove(gid);
                                Models.ApplyGrill(ent.Key, gid);
                                foreach (var r in res.OrderBy(x => x.Key).Take(8)) log.AppendLine("GSEARCH " + r.Value);
                                break;
                            }
                        case "slotitems":
                            {
                                // 가장 가까운 조리대 칸마다 받는 재료 목록 (게임은 cookingSlots 순서대로 빈 칸 중 받는 첫 칸에 넣음)
                                var st5 = Object.FindObjectsOfType<Block_CookingStand>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                                if (st5 == null) { log.AppendLine("SLOTS 조리대 없음"); break; }
                                log.AppendLine("SLOTS " + st5.name + " 칸 " + st5.cookingSlots.Length);
                                for (int si5 = 0; si5 < st5.cookingSlots.Length; si5++)
                                {
                                    var cs5 = st5.cookingSlots[si5]; var cn5 = Traverse.Create(cs5).Field("itemConnections").GetValue<List<CookItemConnection>>();
                                    var lp5 = st5.transform.InverseTransformPoint(cs5.transform.position) * 100f;
                                    log.AppendLine("SLOTS " + si5 + " (" + lp5.x.ToString("0") + "," + lp5.y.ToString("0") + "," + lp5.z.ToString("0") + ") " + (cn5 == null ? "-" : string.Join(",", cn5.Where(c => c != null && c.cookableItem != null).Select(c => c.cookableItem.UniqueName.Replace("Raw_", "")).ToArray())));
                                }
                                var cols5 = Traverse.Create(st5).Field("cookingSlotCollections").GetValue() as System.Array;
                                if (cols5 != null) for (int ci5 = 0; ci5 < cols5.Length; ci5++) { var cs6 = Traverse.Create(cols5.GetValue(ci5)).Field("cookingSlots").GetValue<CookingSlot[]>(); if (cs6 != null) log.AppendLine("SLOTS 묶음" + ci5 + " = " + string.Join(",", cs6.Select(x => System.Array.IndexOf(st5.cookingSlots, x).ToString()).ToArray())); }
                                break;
                            }
                        case "standlist":
                            {
                                // 모든 조리대(석쇠·화로·전기그릴) 목록: 번호, 이름, 거리
                                var sl7 = Object.FindObjectsOfType<Block_CookingStand>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).ToList();
                                for (int i7 = 0; i7 < sl7.Count; i7++) log.AppendLine("STAND " + i7 + " " + sl7[i7].name.Replace("(Clone)", "") + " " + (sl7[i7].transform.position - player.transform.position).magnitude.ToString("0.0") + "m 칸" + sl7[i7].cookingSlots.Length + " 사용중" + sl7[i7].cookingSlots.Count(c => c.IsBusy));
                                break;
                            }
                        case "grillput":
                            {
                                // grillput <조리대 번호(standlist)> <재료,재료,...> [cooked] : 실제 게임 규칙(빈 칸 순서, 큰 재료 묶음)대로 넣어 보기. 가방은 안 줄어듦
                                // grillput <번호> clear : 그 조리대의 모든 칸 비움(아이템 돌려주지 않음)
                                var sl8 = Object.FindObjectsOfType<Block_CookingStand>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).ToList();
                                int n8 = int.Parse(a[1]); if (n8 >= sl8.Count) { log.AppendLine("PUT 조리대 없음"); break; }
                                var st8 = sl8[n8];
                                if (a[2] == "clear") { foreach (var c8 in st8.cookingSlots) c8.ResetSlot(); log.AppendLine("PUT 비움 " + st8.name); break; }
                                bool ck8 = a.Length > 3 && a[3] == "cooked";
                                foreach (var nm8 in a[2].Split(','))
                                {
                                    var it8 = Main.V("RMF_" + nm8) ?? Main.V(nm8); if (it8 == null) { log.AppendLine("PUT 없음 " + nm8); continue; }
                                    var ss8 = st8.GetCookingSlotsForItem(it8);
                                    if (ss8 == null || ss8.Length == 0) { log.AppendLine("PUT 자리 없음 " + nm8); continue; }
                                    ss8[0].StartCooking(it8, ss8);
                                    if (ck8) foreach (var s8 in ss8) { try { s8.OnComplete(); } catch { } }
                                    log.AppendLine("PUT " + nm8 + " -> 칸 " + string.Join(",", ss8.Select(x => System.Array.IndexOf(st8.cookingSlots, x).ToString()).ToArray()));
                                }
                                break;
                            }
                        case "standparts":
                            {
                                // standparts <번호> : 조리대 부품(그림·충돌체)과 켜진 음식의 정점 상자(블록 기준 cm)
                                var sl9 = Object.FindObjectsOfType<Block_CookingStand>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).ToList();
                                var st9 = sl9[int.Parse(a[1])]; var tt9 = st9.transform;
                                System.Func<Vector3, string> F = v => v.x.ToString("0") + "," + v.y.ToString("0") + "," + v.z.ToString("0");
                                log.AppendLine("PARTS " + st9.name);
                                foreach (var mf9 in st9.GetComponentsInChildren<MeshFilter>(true))
                                {
                                    if (mf9.sharedMesh == null || mf9.GetComponentInParent<CookingSlot>() != null) continue; var r9 = mf9.GetComponent<Renderer>(); if (r9 == null || !r9.enabled || !mf9.gameObject.activeInHierarchy) continue;
                                    Vector3 mn = Vector3.one * 1e9f, mx = -mn; var lb9 = mf9.sharedMesh.bounds; for (int cx = 0; cx < 2; cx++) for (int cy = 0; cy < 2; cy++) for (int cz = 0; cz < 2; cz++) { var lp = tt9.InverseTransformPoint(mf9.transform.TransformPoint(new Vector3(cx == 0 ? lb9.min.x : lb9.max.x, cy == 0 ? lb9.min.y : lb9.max.y, cz == 0 ? lb9.min.z : lb9.max.z))) * 100f; mn = Vector3.Min(mn, lp); mx = Vector3.Max(mx, lp); }
                                    log.AppendLine("PARTS 그림 " + mf9.name + " 가운데=" + F((mn + mx) / 2) + " 크기=" + F(mx - mn) + " 정점" + mf9.sharedMesh.vertexCount);
                                }
                                foreach (var c9 in st9.GetComponentsInChildren<Collider>(true))
                                {
                                    if (c9.GetComponentInParent<CookingSlot>() != null && !(c9.GetComponent<CookingSlot>() != null)) continue;
                                    var bx9 = c9 as BoxCollider; Vector3 cc9 = bx9 != null ? tt9.InverseTransformPoint(c9.transform.TransformPoint(bx9.center)) * 100f : tt9.InverseTransformPoint(c9.bounds.center) * 100f; Vector3 sz9 = bx9 != null ? Vector3.Scale(bx9.size, c9.transform.lossyScale) * 100f : c9.bounds.size * 100f;
                                    log.AppendLine("PARTS 충돌 " + c9.name + " " + c9.GetType().Name + " 가운데=" + F(cc9) + " 크기=" + F(sz9) + (c9.GetComponent<CookingSlot>() != null ? " (칸)" : "") + " 켜짐=" + c9.enabled);
                                }
                                foreach (var cs9 in st9.cookingSlots)
                                {
                                    var cn9 = Traverse.Create(cs9).Field("itemConnections").GetValue<List<CookItemConnection>>(); if (cn9 == null) continue;
                                    foreach (var c in cn9)
                                    {
                                        foreach (var o9 in new[] { c.rawItem, c.cookedItem })
                                        {
                                            if (o9 == null || !o9.activeInHierarchy) continue;
                                            Vector3 mn = Vector3.one * 1e9f, mx = -mn; bool any9 = false;
                                            foreach (var mf9 in o9.GetComponentsInChildren<MeshFilter>()) { if (mf9.sharedMesh == null) continue; var vv9 = mf9.sharedMesh.isReadable ? mf9.sharedMesh.vertices : new Vector3[0]; if (vv9.Length == 0) { var lb8 = mf9.sharedMesh.bounds; vv9 = new[] { lb8.min, lb8.max, new Vector3(lb8.min.x, lb8.min.y, lb8.max.z), new Vector3(lb8.min.x, lb8.max.y, lb8.min.z), new Vector3(lb8.max.x, lb8.min.y, lb8.min.z), new Vector3(lb8.max.x, lb8.max.y, lb8.min.z), new Vector3(lb8.max.x, lb8.min.y, lb8.max.z), new Vector3(lb8.min.x, lb8.max.y, lb8.max.z) }; } foreach (var v0 in vv9) { var lp = tt9.InverseTransformPoint(mf9.transform.TransformPoint(v0)) * 100f; mn = Vector3.Min(mn, lp); mx = Vector3.Max(mx, lp); any9 = true; } }
                                            foreach (var sk9 in o9.GetComponentsInChildren<SkinnedMeshRenderer>()) { var b8 = sk9.bounds; foreach (var w8 in new[] { b8.min, b8.max }) { var lp = tt9.InverseTransformPoint(w8) * 100f; mn = Vector3.Min(mn, lp); mx = Vector3.Max(mx, lp); any9 = true; } }
                                            string wc9 = "";
                                            var fm9 = o9.GetComponentsInChildren<MeshFilter>().FirstOrDefault(x => x.sharedMesh != null && x.sharedMesh.isReadable && x.sharedMesh.name.EndsWith("_fit"));
                                            if (fm9 != null) { var vw9 = fm9.sharedMesh.vertices; var tr9 = fm9.sharedMesh.triangles; double ax9 = 0, az9 = 0, aw9 = 0; for (int i = 0; i + 2 < tr9.Length; i += 3) { var p0 = tt9.InverseTransformPoint(fm9.transform.TransformPoint(vw9[tr9[i]])) * 100f; var p1 = tt9.InverseTransformPoint(fm9.transform.TransformPoint(vw9[tr9[i + 1]])) * 100f; var p2 = tt9.InverseTransformPoint(fm9.transform.TransformPoint(vw9[tr9[i + 2]])) * 100f; double ar = System.Math.Abs((p1.x - p0.x) * (p2.z - p0.z) - (p2.x - p0.x) * (p1.z - p0.z)) * 0.5; ax9 += ar * (p0.x + p1.x + p2.x) / 3; az9 += ar * (p0.z + p1.z + p2.z) / 3; aw9 += ar; } if (aw9 > 0) wc9 = " 보이는가운데=" + (ax9 / aw9).ToString("0.0") + "," + (az9 / aw9).ToString("0.0"); }
                                            if (any9) log.AppendLine("PARTS 음식 칸" + System.Array.IndexOf(st9.cookingSlots, cs9) + " " + c.cookableItem.UniqueName + " 가운데=" + F((mn + mx) / 2) + " 크기=" + F(mx - mn) + wc9);
                                        }
                                    }
                                }
                                break;
                            }
                        case "topshot":
                            {
                                // topshot <번호> <파일> <가운데x cm> <가운데z cm> <높이y cm> [폭 cm=120] : 조리대 블록 기준 위에서 수직으로 내려 본 정사영 사진(1000px).
                                // 카메라는 높이 y에서 아래만 봄(뚜껑·위 선반 안 보이게). 사진 오른쪽=+x, 위쪽=+z. 음식은 잠깐 숨김
                                var sl10 = Object.FindObjectsOfType<Block_CookingStand>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).ToList();
                                var st10 = sl10[int.Parse(a[1])]; var tt10 = st10.transform;
                                float cx10 = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) / 100f, cz10 = float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture) / 100f, cy10 = float.Parse(a[5], System.Globalization.CultureInfo.InvariantCulture) / 100f;
                                float w10 = a.Length > 6 ? float.Parse(a[6], System.Globalization.CultureInfo.InvariantCulture) / 100f : 1.2f;
                                var hidden10 = new List<GameObject>();
                                if (!(a.Length > 7 && a[7] == "food")) foreach (var cs10 in st10.cookingSlots) { var cn10 = Traverse.Create(cs10).Field("itemConnections").GetValue<List<CookItemConnection>>(); if (cn10 == null) continue; foreach (var c in cn10) foreach (var o in new[] { c.rawItem, c.cookedItem }) if (o != null && o.activeSelf) { o.SetActive(false); hidden10.Add(o); } }
                                var cg10 = new GameObject("RMF_TopCam"); var cam10 = cg10.AddComponent<Camera>();
                                cam10.orthographic = true; cam10.orthographicSize = w10 / 2f; cam10.nearClipPlane = 0.005f; cam10.farClipPlane = 2f; cam10.clearFlags = CameraClearFlags.SolidColor; cam10.backgroundColor = new Color(1f, 0f, 1f); cam10.enabled = false;
                                cg10.transform.position = tt10.TransformPoint(new Vector3(cx10, cy10, cz10));
                                cg10.transform.rotation = Quaternion.LookRotation(-tt10.up, tt10.forward);
                                var rt10 = new RenderTexture(1000, 1000, 24); cam10.targetTexture = rt10; cam10.Render();
                                var prev10 = RenderTexture.active; RenderTexture.active = rt10; var tx10 = new Texture2D(1000, 1000, TextureFormat.RGB24, false); tx10.ReadPixels(new Rect(0, 0, 1000, 1000), 0, 0); tx10.Apply(); RenderTexture.active = prev10;
                                System.IO.Directory.CreateDirectory(ShotDir); System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotDir, a[2] + ".png"), tx10.EncodeToPNG());
                                cam10.targetTexture = null; Object.Destroy(rt10); Object.Destroy(tx10); Object.Destroy(cg10);
                                foreach (var o in hidden10) o.SetActive(true);
                                log.AppendLine("TOPSHOT " + a[2] + " " + st10.name + " 가운데=" + a[3] + "," + a[4] + " 높이=" + a[5] + " 폭=" + (w10 * 100).ToString("0"));
                                break;
                            }
                        case "fishhead":
                            {
                                var sl13 = Object.FindObjectsOfType<Block_CookingStand>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).ToList();
                                var st13 = sl13[int.Parse(a[1])];
                                for (int i13 = 0; i13 < st13.cookingSlots.Length; i13++) { float d13; string h13; bool ok13 = Models.MackerelHeadDeg(st13.cookingSlots[i13], st13.transform, out d13, out h13); float s13; string hs13; bool oks13 = Models.MackerelHeadDeg(st13.cookingSlots[i13], st13.transform, out s13, out hs13, "Raw_Salmon"); float cf13; string hc13; bool okc13 = Models.MackerelHeadDeg(st13.cookingSlots[i13], st13.transform, out cf13, out hc13, "Raw_Catfish"); log.AppendLine("FISH 칸" + i13 + " 메기 " + (okc13 ? cf13.ToString("0") + "도" : "없음") + " 고등어 " + (ok13 ? d13.ToString("0") + "도 " + h13 : "없음") + " / 연어 " + (oks13 ? s13.ToString("0") + "도 " + hs13 : "없음")); }
                                break;
                            }
                        case "hotswap":
                            {
                                // hotswap <아이템이름> <단축칸 0~9> : 가방의 그 아이템과 단축칸 내용을 서로 바꾸고 그 칸을 손에 듦 (다시 하면 원래대로)
                                var inv14 = player.Inventory as PlayerInventory; int hs14 = int.Parse(a[2]);
                                Slot rs14 = null; for (int i14 = 0; i14 < 60; i14++) { Slot s; try { s = inv14.GetSlot(i14); } catch { break; } if (s != null && !s.IsEmpty && s.itemInstance.baseItem.UniqueName == a[1]) { rs14 = s; break; } }
                                var hs = inv14.GetSlot(hs14);
                                if (rs14 == null || hs == null) { log.AppendLine("HOTSWAP 못찾음 " + a[1]); break; }
                                if (rs14 != hs) { var t1 = hs.itemInstance; var t2 = rs14.itemInstance; hs.itemInstance = t2; rs14.itemInstance = t1; hs.RefreshComponents(); rs14.RefreshComponents(); }
                                inv14.hotbar.SetSelectedSlotIndex(hs14); inv14.hotbar.ReselectCurrentSlot();
                                log.AppendLine("HOTSWAP 칸" + hs14 + " = " + (hs.IsEmpty ? "빈칸" : hs.itemInstance.baseItem.UniqueName + " 남은=" + hs.itemInstance.Uses + "/" + hs.itemInstance.baseItem.MaxUses));
                                break;
                            }
                        case "durtest":
                            {
                                // durtest [횟수] : 손에 든 도구의 내구도를 게임 함수로 깎아 보고 전후 비교 (다이아 낚싯대 확인용)
                                var inv15 = player.Inventory as PlayerInventory; var it15 = inv15.GetSelectedHotbarItem(); int n15 = a.Length > 1 ? int.Parse(a[1]) : 3;
                                if (it15 == null || it15.baseItem == null) { log.AppendLine("DUR 손에 든 것 없음"); break; }
                                if (it15.baseItem.UniqueName != "RMF_diamondrod") { log.AppendLine("DUR 다이아 낚싯대가 아니라 안 함: " + it15.baseItem.UniqueName); break; }
                                int u0 = it15.Uses; bool br = false; for (int i15 = 0; i15 < n15; i15++) br |= inv15.RemoveDurabillityFromHotSlot(1);
                                var it15b = inv15.GetSelectedHotbarItem();
                                log.AppendLine("DUR " + it15.baseItem.UniqueName + " " + u0 + " -> " + (it15b != null ? it15b.Uses.ToString() : "없음") + " 부러짐=" + br + " 최대=" + it15.baseItem.MaxUses);
                                break;
                            }
                        case "standshow":
                            {
                                // standshow <번호> <칸0재료,칸1재료,...|x> [cooked] : 그 조리대 칸 모양만 바꿔 보여 줌(칸 자료는 그대로). restore 로 원래대로
                                var sl11 = Object.FindObjectsOfType<Block_CookingStand>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).ToList();
                                var st11 = sl11[int.Parse(a[1])];
                                if (a[2] == "restore") { log.AppendLine("SHOW 원래대로는 게임 다시 불러오기로 (칸 자료는 바뀌지 않음)"); break; }
                                var nm11 = a[2].Split(','); bool ck11 = a.Length > 3 && a[3] == "cooked";
                                for (int i11 = 0; i11 < st11.cookingSlots.Length; i11++)
                                {
                                    var cn11 = Traverse.Create(st11.cookingSlots[i11]).Field("itemConnections").GetValue<List<CookItemConnection>>(); if (cn11 == null) continue;
                                    foreach (var c in cn11) { if (c.rawItem != null) c.rawItem.SetActive(false); if (c.cookedItem != null) c.cookedItem.SetActive(false); }
                                    if (i11 >= nm11.Length || nm11[i11] == "x") continue;
                                    var w11 = Main.V("RMF_" + nm11[i11]) ?? Main.V(nm11[i11]); var cc11 = cn11.FirstOrDefault(c => c.cookableItem == w11);
                                    if (cc11 != null) { var o = ck11 ? cc11.cookedItem : cc11.rawItem; if (o != null) o.SetActive(true); }
                                }
                                log.AppendLine("SHOW " + st11.name + " " + a[2] + (ck11 ? " cooked" : ""));
                                break;
                            }
                        case "standcam":
                            {
                                // standcam <번호> <파일> <앞쪽각도(블록 기준, 0=+x 90=+z)> <거리cm> <높이cm> [가운데x,z cm] : 사람이 서는 쪽에서 원근 사진 1280x720
                                var sl12 = Object.FindObjectsOfType<Block_CookingStand>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).ToList();
                                var st12 = sl12[int.Parse(a[1])]; var tt12 = st12.transform;
                                float fd = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) * Mathf.Deg2Rad, ds = float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture) / 100f, hg = float.Parse(a[5], System.Globalization.CultureInfo.InvariantCulture) / 100f;
                                Vector3 cen12 = Vector3.zero; foreach (var s in st12.cookingSlots) { var bc = s.GetComponent<BoxCollider>(); cen12 += tt12.InverseTransformPoint(bc != null ? s.transform.TransformPoint(bc.center) : s.transform.position); } cen12 /= Mathf.Max(1, st12.cookingSlots.Length);
                                if (a.Length > 6) { var xz = a[6].Split(','); cen12.x = float.Parse(xz[0], System.Globalization.CultureInfo.InvariantCulture) / 100f; cen12.z = float.Parse(xz[1], System.Globalization.CultureInfo.InvariantCulture) / 100f; }
                                var eye = cen12 + new Vector3(Mathf.Cos(fd), 0, Mathf.Sin(fd)) * ds + Vector3.up * hg;
                                var cg12 = new GameObject("RMF_StandCam"); var cam12 = cg12.AddComponent<Camera>(); cam12.fieldOfView = 55f; cam12.nearClipPlane = 0.02f; cam12.farClipPlane = 50f; cam12.enabled = false;
                                cg12.transform.position = tt12.TransformPoint(eye); cg12.transform.LookAt(tt12.TransformPoint(cen12), tt12.up);
                                bool hid12 = false; var pr = player.currentModel != null ? player.currentModel.GetComponentsInChildren<Renderer>() : new Renderer[0]; foreach (var r in pr) if (r.enabled) { r.enabled = false; hid12 = true; }
                                var rt12 = new RenderTexture(1280, 720, 24); cam12.targetTexture = rt12; cam12.Render();
                                if (hid12) foreach (var r in pr) r.enabled = true;
                                var prev12 = RenderTexture.active; RenderTexture.active = rt12; var tx12 = new Texture2D(1280, 720, TextureFormat.RGB24, false); tx12.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tx12.Apply(); RenderTexture.active = prev12;
                                System.IO.Directory.CreateDirectory(ShotDir); System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotDir, a[2] + ".png"), tx12.EncodeToPNG());
                                cam12.targetTexture = null; Object.Destroy(rt12); Object.Destroy(tx12); Object.Destroy(cg12);
                                log.AppendLine("STANDCAM " + a[2]);
                                break;
                            }
                        case "invlist":
                            {
                                var agg = new Dictionary<string, int>();
                                foreach (var sl in player.Inventory.allSlots) if (sl != null && !sl.IsEmpty && sl.itemInstance != null) { var nn = sl.itemInstance.UniqueName; int cc0; agg.TryGetValue(nn, out cc0); agg[nn] = cc0 + sl.itemInstance.Amount; }
                                log.AppendLine("INV " + string.Join(", ", agg.Select(kv => kv.Key + "x" + kv.Value).ToArray()));
                                break;
                            }
                        case "devcleanup":
                            {
                                // 개발 시험 정리: 통발 속 비우고 거두기, 트로피 거두기, 시험 작물 치우기, 시험 아이템 빼기
                                int tc = 0;
                                foreach (var tr in Object.FindObjectsOfType<RmfTrap>().ToList())
                                {
                                    var st = tr.GetComponent<Storage_Small>(); var inv = st != null ? st.GetInventoryReference() : null;
                                    if (inv != null) foreach (var sl in inv.allSlots) if (sl != null && !sl.IsEmpty) { sl.Reset(); tc++; }
                                }
                                log.AppendLine("CLEAN 통발 칸 비움 " + tc);
                                var rpc = player.GetComponentInChildren<RemovePlaceables>(true); int bc = 0;
                                foreach (var bk in Object.FindObjectsOfType<Block>().Where(b => b.hasBeenPlaced && b.buildableItem != null && (b.buildableItem.UniqueName == "RMF_trap" || b.buildableItem.UniqueName.StartsWith("RMF_trophy_"))).ToList())
                                { try { Traverse.Create(rpc).Method("PickupBlock", bk).GetValue(); bc++; } catch (Exception re) { log.AppendLine("거두기 오류 " + re.Message); } }
                                log.AppendLine("CLEAN 블록 거둠 " + bc);
                                int pc = 0;
                                var plantNames = new[] { "RMF_Plant_Chili", "RMF_Plant_Turmeric", "RMF_Plant_Juniper", "RMF_Plant_CaveMushroom", "RMF_Plant_Berries_Red", "RMF_Plant_SilverAlgae", "RMF_Plant_SeaVine", "RMF_Plant_RMF_sugarcane" };
                                foreach (var cp in PlantManager.allCropplots.ToArray()) if (cp != null) foreach (var ps in cp.plantationSlots.ToArray())
                                    if (ps != null && ps.plant != null && plantNames.Any(pn => ps.plant.name.StartsWith(pn + "(") || ps.plant.name == pn)) { player.PlantManager.Harvest(ps.plant, false); pc++; }
                                log.AppendLine("CLEAN 시험 작물 치움 " + pc);
                                foreach (var nm in (a.Length > 1 ? a[1] : "").Split(','))
                                {
                                    if (nm.Length == 0) continue;
                                    var it = Main.V(nm); if (it == null) { log.AppendLine("CLEAN 없음 " + nm); continue; }
                                    int have = player.Inventory.GetItemCount(it); if (have > 0) player.Inventory.RemoveItem(it.UniqueName, have);
                                    log.AppendLine("CLEAN 뺌 " + nm + " " + have);
                                }
                                wait = 1f; break;
                            }
                        case "count":
                            {
                                foreach (var cn0 in a.Skip(1)) { var ci = Main.V(cn0); log.AppendLine("COUNT " + cn0 + " " + (ci != null ? player.Inventory.GetItemCount(ci) : -1)); }
                                break;
                            }
                        case "rmfrecipes":
                            {
                                foreach (var r in Main.newRecipes.Where(x => x.Result != null && (a.Length < 2 || x.Result.UniqueName.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0)))
                                    log.AppendLine("RR " + r.Result.UniqueName + " #" + r.RecipeIndex + " " + r.RecipeType + " 인분=" + r.Portions + " 재료=" + string.Join(" + ", r.RecipeCost.Select(c => string.Join("|", c.items.Select(i => i.UniqueName).ToArray()) + "x" + c.amount).ToArray()));
                                Item_Base sg; if (Main.newItems.TryGetValue("sugar", out sg)) log.AppendLine("SUGAR 만들기=" + string.Join(",", sg.settings_recipe.NewCost.Select(c => string.Join("|", c.items.Select(i => i.UniqueName).ToArray()) + "x" + c.amount).ToArray()) + " 분류=" + sg.settings_recipe.CraftingCategory + " 처음부터=" + sg.settings_recipe.LearnedFromBeginning);
                                break;
                            }
                        case "dex":
                            {
                                // dex [open|close|reset] : 도감 창 열고 닫기(점검용)
                                string op = a.Length > 1 ? a[1] : "toggle";
                                if (op == "open" && !RmfDexUI.open) RmfDexUI.Toggle(); else if (op == "close" && RmfDexUI.open) RmfDexUI.Toggle(); else if (op == "toggle") RmfDexUI.Toggle();
                                else if (op == "tab" && a.Length > 2) RmfDexUI.SetTab(int.Parse(a[2]), a.Length > 3 ? int.Parse(a[3]) : -1);
                                else if (op == "reward" && a.Length > 2) { Dex.Ensure(); Dex.Rewards.Add(a[2]); Dex.GiveRewards(); }
                                else if (op == "fx") log.AppendLine("FX 한상=" + Mathf.CeilToInt(HiddenFx.FeastLeft) + "초 골고루=" + HiddenFx.VarietyActive + " 오늘=" + HiddenFx.TodayCount + " 최대체력=" + player.Stats.stat_health.Max + " 체력=" + player.Stats.stat_health.Value.ToString("0.0") + " 배고픔=" + player.Stats.stat_hunger.Normal.Value.ToString("0.00") + " 숨은=" + string.Join(",", Dex.Hidden.ToArray()));
                                else if (op == "pick" && a.Length > 2) { var pot = Data.Dishes.Where(d => d.station == "pot").Select(d => d.id).ToList(); int ix = pot.IndexOf(a[2]); if (ix >= 0) RmfDexUI.SetTab(0, ix); else { var ju = Data.Dishes.Where(d => d.station == "juicer").Select(d => d.id).ToList(); RmfDexUI.SetTab(1, ju.IndexOf(a[2])); } }
                                Dex.Ensure();
                                log.AppendLine("DEX 열림=" + RmfDexUI.open + " 앎=" + Dex.Known.Count + " 맛봄=" + Dex.TastedCount() + "/" + Data.Dishes.Length + " 본재료=" + Dex.Seen.Count + " 만든=" + string.Join(",", Dex.Cooked.Select(kv => kv.Key + ":" + kv.Value).ToArray()) + " 보상=" + string.Join(",", Dex.Rewards.ToArray()));
                                wait = 0.6f; break;
                            }
                        case "baitinfo":
                            {
                                // 낚시 미끼별 잡히는 표(원래 게임 값)
                                var fb = player.GetComponentInChildren<FishingBaitHandler>(true);
                                if (fb == null) { log.AppendLine("BAIT 처리기 없음"); break; }
                                System.Action<string, RandomDropper> dump = (nm, rd) =>
                                {
                                    if (rd == null) { log.AppendLine("BAIT " + nm + " 표 없음"); return; }
                                    var asset = Traverse.Create(rd).Field("randomDropperAsset").GetValue<SO_RandomDropper>();
                                    var amt = Traverse.Create(rd).Field("amountOfItems").GetValue<Interval_Int>();
                                    var its = asset != null && asset.randomizer != null && asset.randomizer.items != null ? asset.randomizer.items : new RandomItem[0];
                                    log.AppendLine("BAIT " + nm + " 개수=" + (amt != null ? amt.minValue + "~" + amt.maxValue : "?") + " : " + string.Join(", ", its.Select(x => (x.obj != null ? x.obj.name : "빈칸") + "=" + x.weight).ToArray()));
                                };
                                dump("기본", Traverse.Create(fb).Field("defaultDropper").GetValue<RandomDropper>());
                                dump("금속", Traverse.Create(fb).Field("metalRodDropper").GetValue<RandomDropper>());
                                foreach (var bc in fb.baitConnections) dump(bc.bait != null ? bc.bait.UniqueName : "?", bc.dropper);
                                break;
                            }
                        case "storageinfo":
                            {
                                foreach (var nm in new[] { "Placeable_Storage_Small", "Placeable_Storage_Medium" })
                                {
                                    var it = Main.V(nm); if (it == null) continue;
                                    var bl = Traverse.Create(it.settings_buildable).Field("blockPrefabs").GetValue<Block[]>();
                                    if (bl == null) continue;
                                    foreach (var b in bl)
                                    {
                                        if (b == null) continue;
                                        var ss = b.GetComponent<Storage_Small>();
                                        int slots = ss != null && ss.inventoryPrefab != null ? ss.inventoryPrefab.GetComponentsInChildren<Slot>(true).Length : -1;
                                        var rends = b.GetComponentsInChildren<Renderer>(true); var cols = b.GetComponentsInChildren<Collider>(true);
                                        Bounds bb = new Bounds(b.transform.position, Vector3.zero); foreach (var r in rends) bb.Encapsulate(r.bounds);
                                        log.AppendLine("STORAGE " + nm + " 블록=" + b.name + " 칸=" + slots + " 그림=" + rends.Length + " 충돌=" + cols.Length + " 크기=" + bb.size.ToString("F2") + " 가운데=" + (bb.center - b.transform.position).ToString("F2") + " 구성=" + string.Join(",", b.GetComponents<Component>().Select(c => c.GetType().Name).ToArray()));
                                        foreach (Transform ch in b.transform) log.AppendLine("  - " + ch.name + " " + string.Join(",", ch.GetComponents<Component>().Select(c => c.GetType().Name).ToArray()));
                                    }
                                }
                                break;
                            }
                        case "hour":
                            {
                                // hour <시> : 점검 사진용 하늘 시각 바꾸기(방장만)
                                var sky = Object.FindObjectsOfType<MonoBehaviour>().FirstOrDefault(m => m != null && m.GetType().Name == "AzureSkyController");
                                if (sky == null) { log.AppendLine("HOUR 하늘 없음"); break; }
                                var tod = Traverse.Create(sky).Field("timeOfDay");
                                tod.Field("hour").SetValue(float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture));
                                log.AppendLine("HOUR " + tod.Field("hour").GetValue());
                                wait = 1f; break;
                            }
                        case "gulltrap":
                            {
                                // gulltrap info|call|spawn|scale <배>|put <개>|place|close <초>|open : 갈매기 덫 점검(개발 폴더 있는 PC만)
                                string sub = a.Length > 1 ? a[1] : "info";
                                var near = RmfGullTrap.All.Where(x => x != null && x.Placed).OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                                if (sub == "spawn" && a.Length > 2 && a[2] == "force") { try { GameModeValueManager.GetCurrentGameModeValue().seagullVariables.shouldSpawn = true; log.AppendLine("GULLTRAP 이 실행 동안 갈매기 나오게 함"); } catch (Exception e) { log.AppendLine("GULLTRAP force 실패 " + e.Message); } }
                                if (sub == "stand")
                                {
                                    // gulltrap stand <거리> [옆] : 가장 가까운 덫 앞(발판에서 거리 m)에 서서 덫을 봄
                                    if (near == null) { log.AppendLine("GULLTRAP 덫 없음"); break; }
                                    float dist = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 4f, side = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                                    var fw = Vector3.ProjectOnPlane(near.transform.forward, Vector3.up).normalized; var rt = Vector3.Cross(Vector3.up, fw);
                                    var stand = near.transform.position + fw * dist + rt * side; stand.y = near.transform.position.y + 0.05f;
                                    player.transform.position = stand;
                                    var tgt = near.transform.position + Vector3.up * 0.9f;
                                    var cam = player.CameraTransform; var from = cam != null ? stand + (cam.position - player.transform.position) : stand + Vector3.up * 1.6f;
                                    var dv = tgt - from; float yaw = Mathf.Atan2(dv.x, dv.z) * Mathf.Rad2Deg; float pitch = -Mathf.Atan2(dv.y, new Vector2(dv.x, dv.z).magnitude) * Mathf.Rad2Deg;
                                    foreach (var ml in player.GetComponentsInChildren<MouseLook>(true))
                                    {
                                        var tr = Traverse.Create(ml);
                                        if (ml.axes == MouseLook.RotationAxes.MouseX) { tr.Field("targetRotX").SetValue(yaw); tr.Property("rotX").SetValue(yaw); }
                                        else if (ml.axes == MouseLook.RotationAxes.MouseY) { tr.Field("targetRotY").SetValue(pitch); tr.Property("rotY").SetValue(pitch); }
                                    }
                                    wait = 1f;
                                }
                                if (sub == "rate")
                    {
                        if (a.Length > 3) { RmfGullTrap.AttractMin = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); RmfGullTrap.AttractMax = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture); RmfGullTrap.NextAttract = -1f; } // gulltrap rate <최소분> <최대분> : 시험용
                        // gulltrap rate : 원래 게임 갈매기 출현 설정과 지금 타이머
                        var spR = ComponentManager<SeagullParent>.Value; var heR = Object.FindObjectOfType<Network_Host_Entities>();
                        if (spR != null) { var tr = Traverse.Create(spR); var iv = tr.Field("spawnSeagullInterval").GetValue();
                            log.AppendLine("GULLRATE 간격(분)=" + (iv != null ? Traverse.Create(iv).Field("minValue").GetValue() + "~" + Traverse.Create(iv).Field("maxValue").GetValue() : "?") + " 확률=" + tr.Field("spawnChance").GetValue() + " 타이머=" + tr.Field("spawnTimer").GetValue() + "s 이번간격=" + tr.Field("spawnInterval").GetValue() + "분 부모max=" + tr.Field("maxSeagullCount").GetValue()); }
                        if (heR != null) { var th = Traverse.Create(heR); log.AppendLine("GULLRATE 지금수=" + th.Field("seagullCount").GetValue() + " 최대=" + th.Field("seagullMaxCount").GetValue() + " spawnSeagulls=" + heR.spawnSeagulls); }
                        try { var sv = GameModeValueManager.GetCurrentGameModeValue().seagullVariables; log.AppendLine("GULLRATE 덫부름 " + RmfGullTrap.AttractMin + "~" + RmfGullTrap.AttractMax + "분 남은=" + (RmfGullTrap.NextAttract < 0 ? "꺼짐" : (RmfGullTrap.NextAttract - Time.time).ToString("F0") + "s")); log.AppendLine("GULLRATE shouldSpawn=" + sv.shouldSpawn + " attacksCrops=" + sv.attacksCrops + " 실제갈매기=" + Object.FindObjectsOfType<Seagull>().Length + " 덫=" + RmfGullTrap.All.Count(x => x != null && x.Placed)); } catch (Exception e) { log.AppendLine("GULLRATE sv " + e.Message); }
                    }
                    if (sub == "spawn") { var sp = ComponentManager<SeagullParent>.Value; if (sp != null) { Traverse.Create(sp).Method("SpawnSeagull").GetValue(); log.AppendLine("GULLTRAP 갈매기 부름"); } else log.AppendLine("GULLTRAP SeagullParent 없음"); }
                                else if (sub == "call") log.AppendLine("GULLTRAP 덫으로 부른 갈매기 " + RmfGullTrap.CallAll());
                                else if (sub == "view" && a.Length > 2)
                                {
                                    // gulltrap view <파일> [거리] [각도(앞=0)] [올려보기 각도] [높이] : 플레이어를 움직이지 않고 덫을 따로 운 카메라로 찍음(점검용)
                                    if (near == null) { log.AppendLine("GULLTRAP 덫 없음"); break; }
                                    var ci = System.Globalization.CultureInfo.InvariantCulture;
                                    float vd = a.Length > 3 ? float.Parse(a[3], ci) : 2.5f, vyaw = a.Length > 4 ? float.Parse(a[4], ci) : 0f, vpit = a.Length > 5 ? float.Parse(a[5], ci) : 10f, vh = a.Length > 6 ? float.Parse(a[6], ci) : 0.9f;
                                    var fwd = near.StepPos - near.InnerPos; fwd.y = 0f; fwd.Normalize();
                                    var ctr = near.transform.position + Vector3.up * vh;
                                    var dir = Quaternion.AngleAxis(vyaw, Vector3.up) * fwd; dir = Quaternion.AngleAxis(-vpit, Vector3.Cross(Vector3.up, dir)) * dir;
                                    var cgo = new GameObject("RMF_ViewCam"); var vc = cgo.AddComponent<Camera>();
                                    var mc = Camera.main; if (mc != null) { vc.CopyFrom(mc); }
                                    vc.fieldOfView = 50f; vc.nearClipPlane = 0.02f;
                                    cgo.transform.position = ctr + dir * vd; cgo.transform.LookAt(ctr);
                                    var rt = new RenderTexture(1280, 720, 24); vc.targetTexture = rt; vc.Render();
                                    var prevRt = RenderTexture.active; RenderTexture.active = rt;
                                    var tx = new Texture2D(1280, 720, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tx.Apply();
                                    RenderTexture.active = prevRt; vc.targetTexture = null;
                                    System.IO.Directory.CreateDirectory(ShotDir); System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotDir, a[2] + ".png"), tx.EncodeToPNG());
                                    Object.Destroy(tx); rt.Release(); Object.Destroy(rt); Object.Destroy(cgo);
                                    log.AppendLine("GULLTRAP 사진 " + a[2]);
                                }
                                else if (sub == "anim")
                                {
                                    // gulltrap anim : 갈매기 동작 변수와 지금 재생 중인 동작 이름(점검용)
                                    foreach (var g in Object.FindObjectsOfType<Seagull>())
                                    {
                                        var an = g.anim; if (an == null) continue; var sbA = new StringBuilder("GULLANIM " + g.currentState + " ");
                                        foreach (var p in an.parameters) sbA.Append(p.name + "(" + p.type + ")=" + (p.type == AnimatorControllerParameterType.Bool ? an.GetBool(p.name).ToString() : p.type == AnimatorControllerParameterType.Float ? an.GetFloat(p.name).ToString("F2") : p.type == AnimatorControllerParameterType.Int ? an.GetInteger(p.name).ToString() : "trig") + " ");
                                        for (int ly = 0; ly < an.layerCount; ly++) foreach (var ci in an.GetCurrentAnimatorClipInfo(ly)) sbA.Append("| L" + ly + " " + ci.clip.name + " w" + ci.weight.ToString("F2"));
                                        log.AppendLine(sbA.ToString());
                                        log.AppendLine("GULLFOOT " + RmfGullTrap.Foot(g).ToString("F3"));
                                        if (an.runtimeAnimatorController != null) log.AppendLine("GULLCLIPS " + string.Join(", ", an.runtimeAnimatorController.animationClips.Select(x => x.name + "(" + x.length.ToString("F2") + "s)").Distinct().ToArray()));
                                        var si0 = an.GetCurrentAnimatorStateInfo(0); log.AppendLine("GULLSTATE hash=" + si0.fullPathHash + " short=" + si0.shortNameHash + " t=" + si0.normalizedTime.ToString("F2"));
                                    }
                                }
                                else if (sub == "set" && a.Length > 3)
                                {
                                    // gulltrap set <변수> <값> : 모든 갈매기 동작 변수 바꿈(trigger는 값 무시)
                                    foreach (var g in Object.FindObjectsOfType<Seagull>())
                                    {
                                        var an = g.anim; var p = an != null ? an.parameters.FirstOrDefault(x => x.name == a[2]) : null; if (p == null) continue;
                                        if (p.type == AnimatorControllerParameterType.Bool) an.SetBool(p.name, a[3] == "1" || a[3] == "true");
                                        else if (p.type == AnimatorControllerParameterType.Float) an.SetFloat(p.name, float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture));
                                        else if (p.type == AnimatorControllerParameterType.Int) an.SetInteger(p.name, int.Parse(a[3]));
                                        else an.SetTrigger(p.name);
                                    }
                                    log.AppendLine("GULLTRAP set " + a[2] + "=" + a[3]);
                                }
                                else if (sub == "play" && a.Length > 2)
                                {
                                    // gulltrap play <상태 이름> [층] : 갈매기 동작 상태를 바로 재생(점검용)
                                    int lyr = a.Length > 3 ? int.Parse(a[3]) : 0; string nm = a[2].Replace("_", " ").Replace("~", "_");
                                    foreach (var g in Object.FindObjectsOfType<Seagull>()) { var an = g.anim; if (an == null) continue; bool has = an.HasState(lyr, Animator.StringToHash(nm)) || an.HasState(lyr, Animator.StringToHash("Base Layer." + nm)); log.AppendLine("GULLPLAY " + nm + " 있음=" + has); if (has) an.CrossFadeInFixedTime(nm, 0.25f, lyr); }
                                }
                                else if (sub == "posemode" && a.Length > 2) { RmfGullTrap.PoseMode = int.Parse(a[2]); log.AppendLine("GULLTRAP posemode " + RmfGullTrap.PoseMode); }
                                else if (sub == "killall")
                                {
                                    foreach (var t in RmfGullTrap.All) if (t != null) t.Release(false);
                                    int nk = 0; foreach (var g in Object.FindObjectsOfType<Seagull>()) { try { NetworkIDManager.SendIDBehaviourDead(g.ObjectIndex, typeof(Seagull)); nk++; } catch { Object.Destroy(g.gameObject); } }
                                    log.AppendLine("GULLTRAP 갈매기 없앰 " + nk);
                                }
                                else if (sub == "drift" && a.Length > 2)
                                {
                                    // gulltrap drift <m/s> [초] : 닻을 잠시 풀고 뗏목을 앞으로 밀어 움직이는 뗏목에서 덫을 점검(시간이 지나면 닻 복구)
                                    RmfGullTrap.DriftSpeed = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
                                    RmfGullTrap.DriftUntil = Time.time + (a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 60f);
                                    RmfGullTrap.DriftAngle = a.Length > 4 ? float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture) : 0f; // 덫 정면 기준 각도(0=덫 정면 쪽, 90=오른쪽, 180=뒤)
                                    RmfGullTrap.DriftSpin = a.Length > 5 ? float.Parse(a[5], System.Globalization.CultureInfo.InvariantCulture) : 0f; // 초당 회전(도)
                                    log.AppendLine("GULLTRAP 뗏목 밀기 " + RmfGullTrap.DriftSpeed + "m/s 각도 " + RmfGullTrap.DriftAngle + " 회전 " + RmfGullTrap.DriftSpin + "도/초");
                                }
                                else if (sub == "cmd") log.AppendLine("GULLTRAP rmf_gull: " + Main.CmdGull(a.Skip(2).ToArray())); // 콘솔 명령 rmf_gull 점검
                                else if (sub == "shrink" && a.Length > 2) { RmfGullTrap.GullDoorScale = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); log.AppendLine("GULLTRAP 문 지날 때 배율 " + RmfGullTrap.GullDoorScale); }
                                else if (sub == "pose" && a.Length > 2) { RmfGullTrap.NestPose = a[2] == "nest"; log.AppendLine("GULLTRAP 웅크리기 " + RmfGullTrap.NestPose); }
                                else if (sub == "stop")
                                {
                                    // gulltrap stop : 움직이는 갈매기를 발판에 멈춰 두고 자세 크기를 재기 위함(점검용)
                                    RmfGullTrap.SettleMin = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 30f; RmfGullTrap.SettleTime = Mathf.Max(4f, RmfGullTrap.SettleMin + 4f); log.AppendLine("GULLTRAP 발판 머물기 " + RmfGullTrap.SettleMin);
                                }
                                else if (sub == "scale" && a.Length > 2)
                                {
                                    RmfGullTrap.Scale = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
                                    foreach (var t in RmfGullTrap.All) if (t != null) RmfGullTrap.Layout(t.transform);
                                    log.AppendLine("GULLTRAP 크기 " + RmfGullTrap.Scale);
                                }
                                else if (sub == "tocrop") { var cp0 = PlantManager.allCropplots.FirstOrDefault(c => c != null); foreach (var g in Object.FindObjectsOfType<Seagull>()) if (cp0 != null && g.currentState == SeagullState.Hover && !RmfGullTrap.claims.ContainsKey(g)) { g.targetCropplot = cp0; g.targetPoint = Traverse.Create(g).Method("GetBirdlandingPos", new object[] { cp0.transform }).GetValue<Transform>() ?? cp0.transform; g.SwitchState(SeagullState.Dive); log.AppendLine("GULLTRAP 밭으로 보냄 " + g.currentState + " 밭 피었나=" + cp0.ContainsCrops + " 쪼기가능=" + cp0.peckable); } if (cp0 == null) log.AppendLine("GULLTRAP 밭 없음"); }
                                else if (sub == "noscare") { int ns = 0; foreach (var sc in Object.FindObjectsOfType<Scarecrow>()) { foreach (var cl in sc.GetComponentsInChildren<Collider>(true)) if (cl.tag == "Scarecrow") { cl.enabled = false; ns++; } } log.AppendLine("GULLTRAP 허수아비 끔(이번 실행만) " + ns); }
                                else if (sub == "cropattack") { var sv0 = GameModeValueManager.GetCurrentGameModeValue().seagullVariables; sv0.attacksCrops = a.Length > 2 && a[2] == "1"; log.AppendLine("GULLTRAP 밭공격(이번 실행만)=" + sv0.attacksCrops); }
                                else if (sub == "find") { int fc = 0; foreach (var g in Object.FindObjectsOfType<Seagull>()) if (g.currentState == SeagullState.Hover) { Traverse.Create(g).Method("FindCropplotAndNest").GetValue(); fc++; foreach (var cpx in PlantManager.allCropplots) { if (cpx == null) continue; var vp = cpx.mainCollider.transform.TransformPoint(cpx.mainCollider.center); var tg = Traverse.Create(g); float rr = tg.Field("raycastRadius").GetValue<float>(); var msk = tg.Field("itemSearchMask").GetValue<LayerMask>(); var dir = vp - g.transform.position; RaycastHit hh; string hit = Physics.SphereCast(g.transform.position, rr, dir, out hh, dir.magnitude + 1f, msk, QueryTriggerInteraction.Ignore) ? hh.collider.name + "[" + hh.transform.tag + "] 부모밭=" + (hh.collider.GetComponentInParent<Cropplot>() == cpx) : "안맞음"; bool vis = (bool)typeof(Seagull).GetMethod("CheckVisionToObject", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).MakeGenericMethod(typeof(Cropplot)).Invoke(g, new object[] { cpx, vp, "Cropplot", QueryTriggerInteraction.Ignore }); log.AppendLine("GULLTRAP 밭검사 작물=" + cpx.ContainsCrops + " 쪼기=" + cpx.peckable + " 보임=" + vis + " 맞은것=" + hit + " 사람가까이=" + Traverse.Create(g).Method("PlayerIsWithinVicinity", new object[] { vp, 2f }).GetValue<bool>()); var scArgs = new object[] { vp, Traverse.Create(g).Field("searchScarecrowRadius").GetValue<float>(), false }; var scr = typeof(Seagull).GetMethod("GetScarecrowInVicinity", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(g, scArgs) as Scarecrow; log.AppendLine("GULLTRAP 허수아비검사 반경=" + scArgs[1] + " 찾음=" + (scr != null ? scr.name : "없음") + " 차지됨=" + scArgs[2] + " 허수아비수=" + Object.FindObjectsOfType<Scarecrow>().Length + " 새둥지수=" + BirdsNest.AllNests.Count + " 붙잡기=" + RmfGullTrap.Holding()); }
                                    log.AppendLine("GULLTRAP 찾기 뒤 상태=" + g.currentState + " 밭=" + (g.targetCropplot != null) + " 허수아비=" + (g.targetScarecrow != null) + " 둥지=" + (g.currentNest != null)); } log.AppendLine("GULLTRAP 찾기 " + fc + "마리 밭공격=" + GameModeValueManager.GetCurrentGameModeValue().seagullVariables.attacksCrops + " 모드=" + GameModeValueManager.GetCurrentGameModeValue().GetType().Name + " 높이도달=" + string.Join(",", Object.FindObjectsOfType<Seagull>().Select(g => Traverse.Create(g).Field("reachedAltitude").GetValue<bool>().ToString()).ToArray())); }
                                else if (sub == "empty") { if (near == null) log.AppendLine("GULLTRAP 덫 없음"); else { var ginv = near.GetComponent<Storage_Small>().GetInventoryReference(); int had = 0; foreach (var gb in RmfGullTrap.Baits) { int c = RmfTrap.SlotCount(ginv, gb); if (c > 0) ginv.RemoveItem(gb, c); had += c; } log.AppendLine("GULLTRAP 미끼 비움 " + had); } }
                                else if (sub == "items") { if (near == null) log.AppendLine("GULLTRAP 덫 없음"); else { var gi = near.GetComponent<Storage_Small>().GetInventoryReference(); int k = 0; foreach (var s in gi.allSlots) { k++; if (s != null && !s.IsEmpty && s.itemInstance != null) log.AppendLine("GULLTRAP 칸" + k + " " + s.itemInstance.UniqueName + " x" + s.itemInstance.Amount); } log.AppendLine("GULLTRAP 칸 수=" + k + " 볍씨=" + near.BaitCount()); } }
                                else if (sub == "put") { if (near == null) log.AppendLine("GULLTRAP 덫 없음"); else { int pn = a.Length > 2 ? int.Parse(a[2]) : 1; string pitem = a.Length > 3 && a[3] == "rice" ? "RMF_rice" : RmfGullTrap.Bait; int left = near.GetComponent<Storage_Small>().GetInventoryReference().AddItem(pitem, pn); log.AppendLine("GULLTRAP " + pitem + " 넣기 " + pn + " 못 넣음=" + left); } }
                                else if (sub == "close") { if (near != null) near.ForceClose(a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 10f); }
                                else if (sub == "open") { if (near != null) near.ForceClose(0f); }
                                else if (sub == "place")
                                {
                                    Item_Base gi; if (!Main.newItems.TryGetValue("gulltrap", out gi)) { log.AppendLine("GULLTRAP 아이템 없음(feature_v012 꺼짐?)"); break; }
                                    var fwd = Vector3.ProjectOnPlane(player.CameraTransform != null ? player.CameraTransform.forward : player.transform.forward, Vector3.up).normalized;
                                    var want = player.transform.position + fwd * (a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 3f);
                                    var fl = Object.FindObjectsOfType<Block>().Where(b => b.hasBeenPlaced && b.buildableItem != null && (b.buildableItem.UniqueName.StartsWith("Block_Foundation") || b.buildableItem.UniqueName.StartsWith("Block_Floor")))
                                        .OrderBy(b => (b.transform.position - want).sqrMagnitude).FirstOrDefault();
                                    if (fl == null) { log.AppendLine("GULLTRAP 토대 없음"); break; }
                                    var fc = fl.GetComponentInChildren<Collider>(); var top = fc.bounds.center; top.y = fc.bounds.max.y;
                                    var piv = SingletonGeneric<GameManager>.Singleton.lockedPivot;
                                    var face = Vector3.ProjectOnPlane(player.transform.position - top, Vector3.up); if (face.sqrMagnitude < 0.01f) face = -fwd;
                                    // 문(앞)이 플레이어 쪽을 보게, 네 방향 중 가까운 쪽으로
                                    var dirs = new[] { fl.transform.forward, -fl.transform.forward, fl.transform.right, -fl.transform.right };
                                    var best = dirs.OrderByDescending(d => Vector3.Dot(Vector3.ProjectOnPlane(d, Vector3.up).normalized, face.normalized)).First();
                                    var wrot = Quaternion.LookRotation(Vector3.ProjectOnPlane(best, Vector3.up).normalized, Vector3.up);
                                    var gb2 = player.BlockCreator.CreateBlockCheat(gi, piv.InverseTransformPoint(top), (Quaternion.Inverse(piv.rotation) * wrot).eulerAngles, DPS.Default, -1);
                                    log.AppendLine("GULLTRAP 놓음 " + (gb2 != null ? gb2.transform.position.ToString("F2") : "실패"));
                                    wait = 1f;
                                }
                                log.AppendLine(RmfGullTrap.Info());
                                break;
                            }
                        case "placetrap":
                            {
                                // placetrap : 플레이어와 가까운 바다 쪽 가장자리 파운데이션 위에 통발을 놓음(방장만, 점검용)
                                Item_Base ti; if (!Main.newItems.TryGetValue("trap", out ti)) { log.AppendLine("TRAP 아이템 없음(feature_v010 꺼짐?)"); break; }
                                var wy0 = RmfTrap.WaterY(player.transform.position);
                                var founds = Object.FindObjectsOfType<Block>().Where(b => b.hasBeenPlaced && b.buildableItem != null && b.buildableItem.UniqueName.StartsWith("Block_Foundation")).ToList();
                                Block best = null; Vector3 bestDir = Vector3.zero; float bestD = float.MaxValue;
                                foreach (var fb in founds)
                                {
                                    var fc = fb.GetComponentInChildren<Collider>(); if (fc == null) continue;
                                    var top = fc.bounds.center; top.y = fc.bounds.max.y;
                                    if (top.y - wy0 > 1.5f) continue;
                                    foreach (var d in new[] { fb.transform.forward, -fb.transform.forward, fb.transform.right, -fb.transform.right })
                                    {
                                        var dir = Vector3.ProjectOnPlane(d, Vector3.up).normalized; var p = top + dir * 1.6f;
                                        bool blocked = Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 4f).Any(h => h.collider != null && !h.collider.isTrigger && h.collider.GetComponentInParent<Block>() != null);
                                        if (blocked) continue;
                                        float dd = (top - player.transform.position).sqrMagnitude;
                                        if (dd < bestD) { bestD = dd; best = fb; bestDir = dir; }
                                    }
                                }
                                if (best == null) { log.AppendLine("TRAP 가장자리 파운데이션 없음"); break; }
                                var bc0 = best.GetComponentInChildren<Collider>(); var tp = bc0.bounds.center; tp.y = bc0.bounds.max.y;
                                // 2026-12-11: 칸 가운데, 바다 쪽을 봄(실제 설치 규칙과 같게)
                                if (a.Length > 1 && a[1] == "aim")
                                {
                                    // placetrap aim [앞쪽거리] : 놓지 않고, 플레이어를 그 칸 안쪽에 세워 바다 쪽 가장자리를 겨누게 함(설치 미리보기 점검)
                                    float fwd = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 0.3f;
                                    var stand = tp - bestDir * 0.45f; stand.y = tp.y + 0.05f; // 같은 칸 안쪽(옆 칸이 구멍이면 빠졌음, 2026-12-11)
                                    player.transform.position = stand;
                                    var target = tp + bestDir * fwd;
                                    var cam = player.CameraTransform; var from = cam != null ? stand + (cam.position - player.transform.position) : stand + Vector3.up * 1.6f;
                                    var dv = target - from; float yaw = Mathf.Atan2(dv.x, dv.z) * Mathf.Rad2Deg; float pitch = -Mathf.Atan2(dv.y, new Vector2(dv.x, dv.z).magnitude) * Mathf.Rad2Deg;
                                    foreach (var ml in player.GetComponentsInChildren<MouseLook>(true))
                                    {
                                        var tr = Traverse.Create(ml);
                                        if (ml.axes == MouseLook.RotationAxes.MouseX) { tr.Field("targetRotX").SetValue(yaw); tr.Property("rotX").SetValue(yaw); }
                                        else if (ml.axes == MouseLook.RotationAxes.MouseY) { tr.Field("targetRotY").SetValue(pitch); tr.Property("rotY").SetValue(pitch); }
                                    }
                                    log.AppendLine("TRAP 겨눔 칸=" + tp.ToString("F2") + " 방향=" + bestDir.ToString("F2") + " yaw=" + yaw.ToString("F0") + " pitch=" + pitch.ToString("F0"));
                                    wait = 1f; break;
                                }
                                var piv = SingletonGeneric<GameManager>.Singleton.lockedPivot;
                                var wrot = Quaternion.LookRotation(bestDir, Vector3.up);
                                var nbk = player.BlockCreator.CreateBlockCheat(ti, piv.InverseTransformPoint(tp), (Quaternion.Inverse(piv.rotation) * wrot).eulerAngles, DPS.Default, -1);
                                log.AppendLine("TRAP 놓음 " + (nbk != null ? nbk.name + " " + nbk.transform.position.ToString("F2") + " 물높이=" + wy0.ToString("F2") : "실패"));
                                wait = 1f; break;
                            }
                        case "learnnow":
                        {
                            // learnnow <아이템> : 연구대 목록에서 그 조합법의 '배우기'를 누른 것처럼(재료 연구가 다 됐을 때만). 점검용
                            var ln = Main.V(a[1]); var rt2 = Resources.FindObjectsOfTypeAll<Inventory_ResearchTable>().FirstOrDefault(x => x != null && x.gameObject.scene.IsValid());
                            var mis = rt2 != null ? Traverse.Create(rt2).Field("menuItems").GetValue<List<ResearchMenuItem>>() : null;
                            var mi3 = mis != null && ln != null ? mis.FirstOrDefault(x => x != null && Traverse.Create(x).Field("item").GetValue<Item_Base>() == ln) : null;
                            if (mi3 == null) { log.AppendLine("LEARN 연구대 목록에 없음 " + a[1]); break; }
                            log.AppendLine("LEARN 전 배움=" + ln.settings_recipe.Learned + " 재료연구=" + (mi3.SortBingoPercent * 100f).ToString("F0") + "%");
                            mi3.LearnButton();
                            log.AppendLine("LEARN 후 배움=" + ln.settings_recipe.Learned);
                            wait = 0.5f; break;
                        }
                    case "traphit":
                        {
                            // traphit : 가장 가까운 통발의 가운데·말뚝 위에서 아래로 광선을 쏴서 제거(MASK_Block)·열기(MASK_RaycastInteractable) 판정이 맞는지
                            var th = RmfTrap.All.Where(x => x != null && x.IsPlaced).OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                            if (th == null) { log.AppendLine("TRAP 없음"); break; }
                            log.AppendLine("queriesHitTriggers=" + Physics.queriesHitTriggers);
                            foreach (var pt0 in new[] { th.transform.position, th.transform.TransformPoint(new Vector3(0f, 0f, RmfTrap.PostZ)) })
                            {
                                RaycastHit hb2, hi2; var org = pt0 + Vector3.up * 1.2f;
                                bool b1 = Physics.Raycast(org, Vector3.down, out hb2, 2f, LayerMasks.MASK_Block);
                                bool b2 = Physics.Raycast(org, Vector3.down, out hi2, 2f, LayerMasks.MASK_RaycastInteractable, QueryTriggerInteraction.Collide);
                                var bb3 = b1 ? hb2.collider.GetComponentInParent<Block>() : null;
                                log.AppendLine("TRAP 광선 " + pt0.ToString("F2") + " 제거판정=" + (b1 ? hb2.collider.name + "/" + (bb3 != null ? bb3.name : "-") : "없음") + " 열기판정=" + (b2 ? hi2.collider.name : "없음"));
                            }
                            break;
                        }
                    case "trapopen":
                    case "trapclose":
                    case "trapslots":
                    case "trapput":
                        {
                            // trapopen / trapclose / trapslots / trapput <아이템> [개] : 가장 가까운 (놓인) 통발 창 점검. trapput은 실제 넣기 함수(AddItem)로 넣어 1번 칸 규칙을 시험
                            var tq = RmfTrap.All.Where(x => x != null && x.IsPlaced).OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                            if (tq == null) { log.AppendLine("TRAP 없음"); break; }
                            var tst = tq.GetComponent<Storage_Small>(); var tiv = tst.GetInventoryReference();
                            if (a[0] == "trapopen") { bool okO = player.StorageManager.OpenStorage(tst); log.AppendLine("TRAP 열기 " + okO); wait = 1f; break; }
                            if (a[0] == "trapclose") { player.StorageManager.CloseCurrentStorage(); log.AppendLine("TRAP 닫기"); wait = 0.5f; break; }
                            if (a[0] == "trapput") { int pn = a.Length > 2 ? int.Parse(a[2]) : 1; int left = tiv.AddItem(a[1], pn); log.AppendLine("TRAP 넣기 " + a[1] + " x" + pn + " 못 넣은 것=" + left); }
                            var sbq = new StringBuilder("TRAP 칸 " + tiv.allSlots.Count + ": ");
                            for (int qi = 0; qi < tiv.allSlots.Count; qi++) { var qs = tiv.allSlots[qi]; if (qs != null && !qs.IsEmpty) sbq.Append(qi + "=" + qs.itemInstance.baseItem.UniqueName + "x" + qs.itemInstance.Amount + " "); }
                            log.AppendLine(sbq.ToString());
                            break;
                        }
                    case "traptest":
                            {
                                // traptest [미끼이름] [횟수] [주기초] : 가장 가까운 통발에 미끼를 넣고 잡기를 바로 돌려 봄
                                var tr0 = Object.FindObjectsOfType<RmfTrap>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                                if (tr0 == null) { log.AppendLine("TRAP 없음"); break; }
                                var tinv = tr0.GetComponent<Storage_Small>().GetInventoryReference();
                                string bn = a.Length > 1 ? a[1] : "Raw_Drumstick"; int times = a.Length > 2 ? int.Parse(a[2]) : 1;
                                if (a.Length > 3) RmfTrap.Period = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture);
                                if (bn != "none" && tinv.GetItemCount(bn) == 0) tinv.AddItem(bn, 5);
                                for (int k = 0; k < times; k++) { bool mx; int bcc; var bb2 = RmfTrap.SingleBait(tinv, out mx, out bcc); if (bb2 != null && !mx) tr0.TryCatch(tinv, bb2); }
                                log.AppendLine("TRAP 상태: " + tr0.Status());
                                log.AppendLine("TRAP 칸: " + string.Join(", ", tinv.allSlots.Where(s => s != null && !s.IsEmpty && s.itemInstance != null).Select(s => s.itemInstance.baseItem.UniqueName + "x" + s.itemInstance.Amount).ToArray()));
                                break;
                            }
                        case "trapcam":
                            {
                                // trapcam 파일 [거리] [높이(수면 기준)] [옆으로 돌리기 도] [up] : 바다 쪽에서 통발 찍기
                                var tc = Object.FindObjectsOfType<RmfTrap>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                                if (tc == null) { log.AppendLine("TRAP 없음"); break; }
                                float cd = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 3f;
                                float ch = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 1.2f;
                                float cy2 = a.Length > 4 ? float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                                var hd = tc.InWater ? tc.HangDir : tc.transform.forward;
                                var look = tc.transform.position + hd * 0.7f; float wyc = RmfTrap.WaterY(look); look.y = Mathf.Min(look.y, wyc + 0.2f);
                                if (ch < 0) look.y = wyc - 0.7f;
                                var cdir = Quaternion.Euler(0, cy2, 0) * hd;
                                var cgo = new GameObject("RMF_TrapCam"); var ccam = cgo.AddComponent<Camera>();
                                ccam.transform.position = look + cdir * cd + Vector3.up * (wyc + ch - look.y); ccam.transform.LookAt(look);
                                ccam.fieldOfView = 50f; ccam.nearClipPlane = 0.02f; ccam.cullingMask = ~(1 << 5);
                                var crt = new RenderTexture(1280, 720, 24); ccam.targetTexture = crt; ccam.Render();
                                var cprev = RenderTexture.active; RenderTexture.active = crt;
                                var ctx = new Texture2D(1280, 720, TextureFormat.RGB24, false); ctx.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); ctx.Apply();
                                RenderTexture.active = cprev; ccam.targetTexture = null;
                                System.IO.Directory.CreateDirectory(ShotDir);
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotDir, a[1] + ".png"), ctx.EncodeToPNG());
                                Object.Destroy(ctx); Object.Destroy(crt); Object.Destroy(cgo);
                                log.AppendLine("TRAPCAM 물속=" + tc.InWater + " 방향=" + hd.ToString("F2") + " 물높이=" + wyc.ToString("F2"));
                                break;
                            }
                        case "buildstat":
                            {
                                // buildstat : 지금 손에 든 설치 아이템의 조준·판정 상태(레시피 종이 벽 설치 점검)
                                var bc = player.BlockCreator; var tb = Traverse.Create(bc);
                                var sit = tb.Field("selectedBuildableItem").GetValue<Item_Base>(); var sbk = tb.Field("selectedBlock").GetValue<Block>(); var spf = tb.Field("selectedBuildablePrefab").GetValue<Block>();
                                var qc = tb.Field("quadAtCursor").GetValue<object>(); var qs = tb.Field("quadSurface").GetValue<BlockSurface>();
                                string err = "?"; try { err = tb.Method("CanBuildBlock", new[] { typeof(Block) }, new object[] { sbk }).GetValue().ToString(); } catch (Exception ex) { err = "예외 " + ex.Message; }
                                string ov = "?", st = "?"; try { if (sbk != null) { ov = sbk.IsOverlapping().ToString(); st = sbk.IsStable().ToString(); } } catch (Exception ex) { ov = "예외 " + ex.Message; }
                                var held = player.PlayerItemManager.useItemController != null ? Traverse.Create(player.PlayerItemManager.useItemController).Field("activeObject").GetValue<object>() : null;
                                log.AppendLine("BUILD item=" + (sit != null ? sit.UniqueName : "null") + " block=" + (sbk != null ? sbk.name + " active=" + sbk.gameObject.activeInHierarchy + " pos=" + sbk.transform.position.ToString("F2") : "null") + " prefab=" + (spf != null ? spf.name : "null"));
                                log.AppendLine("BUILD quad=" + (qc != null) + " surface=" + (qs != null ? "dps=" + qs.dpsType : "null") + " err=" + err + " overlap=" + ov + " stable=" + st + " godmode=" + Cheat.UseGodMode);
                                if (sbk != null && sbk.stableComponent != null) { var gz = sbk.stableComponent.requiredGizmoColliders; log.AppendLine("BUILD gizmo " + (gz == null ? -1 : gz.Length) + ": " + (gz == null ? "" : string.Join(" | ", gz.Where(g0 => g0 != null).Select(g0 => g0.name + " hits=" + string.Join(",", g0.GetOverlaps(false, LayerMasks.MASK_Block, 1f).Where(c0 => c0 != null).Select(c0 => c0.name).ToArray())).ToArray()))); }
                                if (sbk != null && sbk.occupyingComponent != null) { var ab = sbk.occupyingComponent.allAdvBoxColliders; log.AppendLine("BUILD occ cols " + (ab == null ? -1 : ab.Count) + " hits=" + (ab == null ? "" : string.Join(",", ab.SelectMany(c1 => Helper.GetCollisions(c1, LayerMasks.MASK_Block, ab.ToArray(), Vector3.one, QueryTriggerInteraction.Collide)).Where(c0 => c0 != null).Select(c0 => c0.name).Distinct().ToArray()))); }
                                wait = 0.3f; break;
                            }                        case "paperinfo":
                            {
                                // paperinfo [요리id] : 모드 레시피 종이와 원래 채소 수프 레시피 종이의 설치 설정 비교
                                var van = Main.V("Placeable_Recipe_VegetableSoup"); string pid = a.Length > 1 ? a[1] : "kimchijjigae";
                                var mod = Main.recipePapers.FirstOrDefault(x => x.UniqueName == "RMF_Recipe_" + pid) ?? Main.recipePapers.FirstOrDefault();
                                foreach (var it in new[] { van, mod })
                                {
                                    if (it == null) { log.AppendLine("PAPER 없음"); continue; }
                                    var sb0 = it.settings_buildable; log.AppendLine("PAPER " + it.UniqueName + " #" + it.UniqueIndex + " placeable=" + sb0.Placeable + " stack=" + it.settings_Inventory.StackSize);
                                    foreach (var f in AccessTools.GetDeclaredFields(sb0.GetType())) { object v = f.GetValue(sb0); string vs = v == null ? "null" : (v is System.Array ? ((System.Array)v).Length + "개" : v.ToString()); log.AppendLine("  " + f.Name + "=" + vs); }
                                    var bps = Traverse.Create(sb0).Field("blockPrefabs").GetValue<Block[]>();
                                    if (bps != null) foreach (var bp in bps) { if (bp == null) { log.AppendLine("  blk null"); continue; } log.AppendLine("  blk " + bp.name + " active=" + bp.gameObject.activeSelf + " buildable=" + (bp.buildableItem != null ? bp.buildableItem.UniqueName : "null") + " dpsType=" + bp.dpsType + " comps=" + string.Join(",", bp.GetComponents<Component>().Select(c => c.GetType().Name).ToArray()) + " scene=" + bp.gameObject.scene.name + " layer=" + LayerMask.LayerToName(bp.gameObject.layer)); }
                                    int qa = 0; var qn = new List<string>(); foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockQuadType>()) if (q.AcceptsBlock(it)) { qa++; qn.Add(q.name); }
                                    log.AppendLine("  quad 받음 " + qa + ": " + string.Join(",", qn.ToArray()));
                                    int ci = 0; foreach (var q in Resources.FindObjectsOfTypeAll<SO_BlockCollisionMask>()) if (q.IgnoresBlock(it)) ci++; log.AppendLine("  collision 무시 " + ci);
                                }
                                wait = 0.3f; break;
                            }                        case "placeitem":
                            {
                                // placeitem <id> [옆칸 번호] : 플레이어와 가까운 파운데이션 위 가운데에 모드 장식을 놓음(방장만, 점검용)
                                Item_Base pi0; if (!Main.newItems.TryGetValue(a[1], out pi0)) pi0 = Main.V(a[1]); if (pi0 == null) { log.AppendLine("PLACE 아이템 없음 " + a[1]); break; }
                                int skip = a.Length > 2 ? int.Parse(a[2]) : 0;
                                var fnd = Object.FindObjectsOfType<Block>().Where(b => b.hasBeenPlaced && b.buildableItem != null && b.buildableItem.UniqueName.StartsWith("Block_Foundation")).OrderBy(b => (b.transform.position - player.transform.position).sqrMagnitude).Skip(skip).FirstOrDefault();
                                if (fnd == null) { log.AppendLine("PLACE 파운데이션 없음"); break; }
                                var fcol = fnd.GetComponentInChildren<Collider>(); var ptop = fcol.bounds.center; ptop.y = fcol.bounds.max.y;
                                var piv2 = SingletonGeneric<GameManager>.Singleton.lockedPivot;
                                var fwd2 = player.transform.position - ptop; fwd2.y = 0; if (fwd2.sqrMagnitude < 0.01f) fwd2 = Vector3.forward;
                                var swP = System.Diagnostics.Stopwatch.StartNew(); var nb2 = player.BlockCreator.CreateBlockCheat(pi0, piv2.InverseTransformPoint(ptop), (Quaternion.Inverse(piv2.rotation) * Quaternion.LookRotation(fwd2.normalized, Vector3.up)).eulerAngles, DPS.Default, -1);
                                log.AppendLine("PLACE " + (nb2 != null ? nb2.name + " " + nb2.transform.position.ToString("F2") : "실패") + " " + swP.Elapsed.TotalMilliseconds.ToString("F1") + "ms");
                                wait = 1f; break;
                            }
                        case "potdump":
                        {
                            // potdump : 냄비·착즙기·전기그릴 블록 원형의 구조를 파일로(전기 냄비 설계용, 점검용). RMF_shots/potdump.txt
                            var sbP = new StringBuilder();
                            var protosP = Resources.FindObjectsOfTypeAll<Block>().Where(b => !b.gameObject.scene.IsValid() && b.buildableItem != null && (b.GetComponentInChildren<CookingTable>(true) != null || b is Block_CookingStand_Electric)).GroupBy(b => b.buildableItem.UniqueName).Select(g => g.First()).ToList();
                            System.Action<Transform, Transform, int> walk = null;
                            walk = (tr, rootT, dep) =>
                            {
                                var comps = tr.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name).ToArray();
                                string extra = "";
                                var mf = tr.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null) extra += " mesh=" + mf.sharedMesh.name + " v=" + mf.sharedMesh.vertexCount + " mb=" + mf.sharedMesh.bounds.size.ToString("F3");
                                var rnd = tr.GetComponent<Renderer>(); if (rnd != null) extra += " mats=" + string.Join("|", rnd.sharedMaterials.Where(m => m != null).Select(m => m.name + (m.mainTexture != null ? "<" + m.mainTexture.name + ">" : "")).ToArray());
                                var bc = tr.GetComponent<BoxCollider>(); if (bc != null) extra += " box(c=" + bc.center.ToString("F3") + " s=" + bc.size.ToString("F3") + (bc.isTrigger ? " trig" : "") + " L=" + LayerMask.LayerToName(tr.gameObject.layer) + ")";
                                var cs = tr.GetComponent<CookingTable_Slot>(); if (cs != null) extra += " SLOT idx=" + cs.Index;
                                sbP.AppendLine(new string(' ', dep * 2) + tr.name + (tr.gameObject.activeSelf ? "" : " (off)") + " lp=" + tr.localPosition.ToString("F3") + " lr=" + tr.localEulerAngles.ToString("F1") + " ls=" + tr.localScale.ToString("F3") + " rootPos=" + rootT.InverseTransformPoint(tr.position).ToString("F3") + " [" + string.Join(",", comps) + "]" + extra);
                                for (int ci2 = 0; ci2 < tr.childCount; ci2++) walk(tr.GetChild(ci2), rootT, dep + 1);
                            };
                            foreach (var pb in protosP)
                            {
                                sbP.AppendLine("==================== " + pb.buildableItem.UniqueName + " (" + pb.GetType().Name + ") 블록=" + pb.name + " itemIndex=" + pb.buildableItem.UniqueIndex);
                                try
                                {
                                    var bnd = new Bounds(pb.transform.position, Vector3.zero); bool anyB = false;
                                    foreach (var r in pb.GetComponentsInChildren<Renderer>(true)) { if (r is ParticleSystemRenderer) continue; var lb = r.bounds; if (!anyB) { bnd = lb; anyB = true; } else bnd.Encapsulate(lb); }
                                    sbP.AppendLine("  전체 그림 경계(원형 위치 기준) center=" + (bnd.center - pb.transform.position).ToString("F3") + " size=" + bnd.size.ToString("F3"));
                                    var ct = pb.GetComponentInChildren<CookingTable>(true);
                                    if (ct != null)
                                    {
                                        var trv = Traverse.Create(ct);
                                        sbP.AppendLine("  CookingTable=" + ct.GetType().Name + " 위치=" + ct.name + " cookingType=" + ct.cookingType);
                                        var an = trv.Field("anim").GetValue<Animator>();
                                        if (an != null)
                                        {
                                            string pars = "-"; try { pars = string.Join(",", an.parameters.Select(p => p.name + ":" + p.type).ToArray()); } catch { }
                                            sbP.AppendLine("  anim=" + an.name + " ctrl=" + (an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "-") + " params=" + pars + " clips=" + (an.runtimeAnimatorController != null ? string.Join(",", an.runtimeAnimatorController.animationClips.Select(c => c.name).Distinct().ToArray()) : "-"));
                                        }
                                        foreach (var f in new[] { "finishedModel", "gooModel", "pickupFoodItem", "startAnimDelay", "particle_active", "particle_complete", "particle_completeBuff", "particle_completeFailedRecipe", "eventEmitter_cooking", "eventEmitter_juicerActive", "battery", "batteryUsesPerMin", "eventRef_startCooking", "eventRef_stopCooking", "useKeyOffForStoppingSound", "fallbackRecipe", "localization_requiresHeldPickupItem" })
                                        {
                                            try
                                            {
                                                var fv = trv.Field(f); if (!fv.FieldExists()) continue; var v = fv.GetValue();
                                                string vs = v == null ? "null" : (v is Component ? ((Component)v).name + "<" + v.GetType().Name + "> rootPos=" + pb.transform.InverseTransformPoint(((Component)v).transform.position).ToString("F3") : (v is GameObject ? ((GameObject)v).name + " rootPos=" + pb.transform.InverseTransformPoint(((GameObject)v).transform.position).ToString("F3") : (v is UnityEngine.Object ? ((UnityEngine.Object)v).name : v.ToString())));
                                                if (v is FMODUnity.StudioEventEmitter) { try { vs += " ev=" + ((FMODUnity.StudioEventEmitter)v).EventReference.Guid; } catch { } }
                                                sbP.AppendLine("  ." + f + "=" + vs);
                                            }
                                            catch (Exception e2) { sbP.AppendLine("  ." + f + " 읽기실패 " + e2.Message); }
                                        }
                                    }
                                    if (pb is Block_CookingStand_Electric) { var bat = ((Block_CookingStand_Electric)pb).battery; sbP.AppendLine("  전기그릴 battery=" + (bat != null ? bat.name + " rootPos=" + pb.transform.InverseTransformPoint(bat.transform.position).ToString("F3") : "-")); }
                                    foreach (var bat2 in pb.GetComponentsInChildren<Battery>(true))
                                    {
                                        var tb = Traverse.Create(bat2);
                                        sbP.AppendLine("  Battery " + bat2.name + " rootPos=" + pb.transform.InverseTransformPoint(bat2.transform.position).ToString("F3") + " 필드: " + string.Join(", ", tb.Fields().Select(fn => { try { var v = tb.Field(fn).GetValue(); return fn + "=" + (v == null ? "null" : (v is UnityEngine.Object ? ((UnityEngine.Object)v).name : v.ToString())); } catch { return fn + "=?"; } }).ToArray()));
                                    }
                                    foreach (var fu in pb.GetComponentsInChildren<FuelNetwork>(true)) sbP.AppendLine("  FuelNetwork " + fu.name + " rootPos=" + pb.transform.InverseTransformPoint(fu.transform.position).ToString("F3"));
                                    walk(pb.transform, pb.transform, 1);
                                }
                                catch (Exception e) { sbP.AppendLine("  실패 " + e); }
                            }
                            var pathP = System.IO.Path.Combine(Application.persistentDataPath, "RMF_shots", "potdump.txt");
                            System.IO.File.WriteAllText(pathP, sbP.ToString());
                            log.AppendLine("POTDUMP " + protosP.Count + "개 -> " + pathP + " (" + sbP.Length + "자)");
                            break;
                        }
                        case "matdump":
                        {
                            // matdump 재질이름 ... : 재질의 셰이더·속성·텍스처(그림 파일 저장)·쓰는 메시(읽기 가능 여부) (전기 냄비 겉 설계용, 점검용)
                            var dirM = System.IO.Path.Combine(Application.persistentDataPath, "RMF_dump"); System.IO.Directory.CreateDirectory(dirM);
                            foreach (var mn in a.Skip(1))
                            {
                                var mats = Resources.FindObjectsOfTypeAll<Material>().Where(x => x != null && x.name == mn).ToList();
                                log.AppendLine("MAT " + mn + " " + mats.Count + "개");
                                foreach (var m in mats.Take(2))
                                {
                                    log.AppendLine("  셰이더=" + (m.shader != null ? m.shader.name : "-") + " 키워드=" + string.Join(",", m.shaderKeywords));
                                    if (m.shader == null) continue;
                                    for (int pi = 0; pi < m.shader.GetPropertyCount(); pi++)
                                    {
                                        var pn = m.shader.GetPropertyName(pi); var pt = m.shader.GetPropertyType(pi);
                                        if (pt == UnityEngine.Rendering.ShaderPropertyType.Texture)
                                        {
                                            var tx = m.GetTexture(pn); log.AppendLine("  T " + pn + "=" + (tx != null ? tx.name + " " + tx.width + "x" + tx.height : "-"));
                                            if (tx == null) continue;
                                            var rt = RenderTexture.GetTemporary(tx.width, tx.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                                            Graphics.Blit(tx, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
                                            var t2 = new Texture2D(tx.width, tx.height, TextureFormat.RGBA32, false); t2.ReadPixels(new Rect(0, 0, tx.width, tx.height), 0, 0); t2.Apply();
                                            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                                            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dirM, "mat__" + mn + "__" + pn + ".png"), t2.EncodeToPNG()); Object.Destroy(t2);
                                        }
                                        else if (pt == UnityEngine.Rendering.ShaderPropertyType.Color) log.AppendLine("  C " + pn + "=" + m.GetColor(pn));
                                        else if (pt == UnityEngine.Rendering.ShaderPropertyType.Float || pt == UnityEngine.Rendering.ShaderPropertyType.Range) log.AppendLine("  F " + pn + "=" + m.GetFloat(pn));
                                    }
                                }
                            }
                            // 메시 읽기 가능 여부(겉 색을 부분별로 바꾸려면 UV가 필요)
                            foreach (var mn in new[] { "CookingPot_Bench", "CookingPot_Lid", "BatteryHolder.001", "Battery" })
                            {
                                var ms = Resources.FindObjectsOfTypeAll<Mesh>().FirstOrDefault(x => x != null && x.name == mn);
                                log.AppendLine("MESH " + mn + " " + (ms != null ? "읽기=" + ms.isReadable + " v=" + ms.vertexCount + " sub=" + ms.subMeshCount + " b=" + ms.bounds.size.ToString("F3") : "없음"));
                                if (ms != null && ms.isReadable && mn == "CookingPot_Bench")
                                {
                                    // UV와 삼각형을 OBJ로(부분별 색칠 계획용)
                                    var sbO = new StringBuilder(); var ci3 = System.Globalization.CultureInfo.InvariantCulture;
                                    foreach (var v in ms.vertices) sbO.AppendLine("v " + v.x.ToString(ci3) + " " + v.y.ToString(ci3) + " " + v.z.ToString(ci3));
                                    foreach (var u in ms.uv) sbO.AppendLine("vt " + u.x.ToString(ci3) + " " + u.y.ToString(ci3));
                                    var tri = ms.triangles; for (int k = 0; k < tri.Length; k += 3) sbO.AppendLine("f " + (tri[k] + 1) + "/" + (tri[k] + 1) + " " + (tri[k + 1] + 1) + "/" + (tri[k + 1] + 1) + " " + (tri[k + 2] + 1) + "/" + (tri[k + 2] + 1));
                                    System.IO.File.WriteAllText(System.IO.Path.Combine(dirM, "mesh__" + mn + ".obj"), sbO.ToString());
                                    log.AppendLine("  OBJ 저장");
                                }
                            }
                            break;
                        }
                        case "epotcheck":
                            // epotcheck : 전기 냄비가 원래 냄비와 같은지 자동 비교(원형, 놓인 것). 차이 0이어야 통과
                            RmfEPot.Check(log); break;
                        case "epotset":
                            // epotset 이름 값... : 전기 냄비 장식 수치 바꾸기(점검용). 이어서 epotdeco로 다시 만듦
                            log.AppendLine(RmfEPot.Set(a[1], a.Skip(2).ToArray())); break;
                        case "epotmesh":
                    {
                        // epotmesh : 전기 냄비 겉 부품별 정점·그림 좌표 범위·면 방향(바깥 비율)·그림 색 표본(점검용)
                        foreach (var mr in Object.FindObjectsOfType<MeshRenderer>().Where(x => x.transform.parent != null && x.transform.parent.name == "RMF_EPotDeco").Take(12))
                        {
                            var mm = mr.GetComponent<MeshFilter>().sharedMesh; if (mm == null) continue;
                            var vv = mm.vertices; var uu = mm.uv; var nn2 = mm.normals; var cc = mm.bounds.center; int outN = 0; Vector2 umin = new Vector2(9, 9), umax = new Vector2(-9, -9);
                            for (int q = 0; q < vv.Length; q++) { if (nn2.Length == vv.Length && Vector3.Dot(nn2[q], vv[q] - cc) > 0) outN++; if (uu.Length == vv.Length) { umin = Vector2.Min(umin, uu[q]); umax = Vector2.Max(umax, uu[q]); } }
                            var tx = mr.sharedMaterial != null ? mr.sharedMaterial.mainTexture as Texture2D : null; string smp = "-";
                            if (tx != null && uu.Length > 0) { try { smp = tx.GetPixelBilinear(uu[uu.Length / 2].x, uu[uu.Length / 2].y).ToString() + "/" + tx.GetPixelBilinear(0.5f, 0.5f); } catch (Exception e) { smp = "못 읽음 " + e.Message; } }
                            log.AppendLine("EPOTMESH " + mr.name + " v=" + vv.Length + " uv=" + uu.Length + " " + umin.ToString("F2") + "~" + umax.ToString("F2") + " n=" + nn2.Length + " 바깥=" + (vv.Length > 0 ? outN * 100 / vv.Length : 0) + "% 켜짐=" + mr.enabled + " 층=" + mr.gameObject.layer + " 재질=" + (mr.sharedMaterial != null ? mr.sharedMaterial.name + "/" + (mr.sharedMaterial.shader != null ? mr.sharedMaterial.shader.name : "-") : "-") + " 그림=" + (tx != null ? tx.name + " " + tx.format : "-") + " 색=" + smp + " 그림자=" + mr.shadowCastingMode + "/" + mr.receiveShadows + " 크기=" + mr.transform.lossyScale.ToString("F2"));
                        }
                        break;
                    }
                case "epotbat":
                    {
                        // epotbat : 전기 냄비 배터리 칸 자세와 보이는 부품별 크기(블록 기준), 배터리 받침대 크기(점검용)
                        log.AppendLine("EPOTBAT 기본자세=" + RmfEPot.BatteryBase.eulerAngles.ToString("F1") + " 더함=" + RmfEPot.BatteryRot.ToString("F1"));
                        foreach (var ep in Object.FindObjectsOfType<RmfEPot>())
                        {
                            var root = ep.transform; var bt = root.Find("RMF_EPotBattery"); if (bt == null) continue;
                            log.AppendLine(" 칸 위치=" + bt.localPosition.ToString("F3") + " 회전=" + bt.localEulerAngles.ToString("F1") + " 위쪽(블록)=" + root.InverseTransformDirection(bt.up).ToString("F2"));
                            System.Func<Renderer, string> bb = r =>
                            {
                                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) return "-";
                                var mb = mf.sharedMesh.bounds; var m = root.worldToLocalMatrix * r.transform.localToWorldMatrix; Bounds o = new Bounds(m.MultiplyPoint3x4(mb.center), Vector3.zero);
                                for (int q = 0; q < 8; q++) o.Encapsulate(m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((q & 1) == 0 ? -1 : 1, (q & 2) == 0 ? -1 : 1, (q & 4) == 0 ? -1 : 1))));
                                return "x" + o.min.x.ToString("F3") + "~" + o.max.x.ToString("F3") + " y" + o.min.y.ToString("F3") + "~" + o.max.y.ToString("F3") + " z" + o.min.z.ToString("F3") + "~" + o.max.z.ToString("F3");
                            };
                            foreach (var r in bt.GetComponentsInChildren<Renderer>(false)) if (r.enabled && !(r is ParticleSystemRenderer)) log.AppendLine("  " + r.name + " " + bb(r));
                            var dk = root.Find("RMF_EPotDeco/Dock"); if (dk != null) log.AppendLine("  받침대 " + bb(dk.GetComponent<Renderer>()));
                            var bd2 = root.Find("RMF_EPotDeco/Board"); if (bd2 != null) log.AppendLine("  레시피판 " + bb(bd2.GetComponent<Renderer>()));
                            foreach (var ru in Object.FindObjectsOfType<CookingTable_Recipe_UI>()) { var pr2 = Traverse.Create(ru).Field("paperRenderer").GetValue<MeshRenderer>(); if (pr2 == null || (ru.transform.position - root.position).sqrMagnitude > 9f) continue; log.AppendLine("  붙은 레시피 " + ru.name + " " + bb(pr2)); }
                            break;
                        }
                        break;
                    }
                case "modelfind":
                    {
                        // modelfind 아이템이름 : 그 재료 모양을 가진 ItemObjectEnabler·조리 칸 연결을 모두 찾음(빌릴 모양 찾기용)
                        int nf = 0;
                        foreach (var en in Resources.FindObjectsOfTypeAll<ItemObjectEnabler>())
                        {
                            var cs = Traverse.Create(en).Field("itemConnections").GetValue<ItemModelConnection[]>(); if (cs == null) continue;
                            foreach (var c in cs) if (c != null && c.item != null && c.item.UniqueName == a[1]) { var path = ""; for (var p = en.transform; p != null && path.Length < 160; p = p.parent) path = p.name + "/" + path; log.AppendLine("MF enabler " + en.GetType().Name + " " + path + " 모양=" + (c.model != null ? c.model.name : "null") + " 씬=" + en.gameObject.scene.IsValid()); nf++; }
                        }
                        foreach (var mb in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
                        {
                            if (mb == null || mb is ItemObjectEnabler) continue; var tn = mb.GetType().Name; if (!(tn.Contains("Juicer") || tn.Contains("Slot") || tn.Contains("Blender") || tn.Contains("Enabler"))) continue;
                            if (nf > 40) break;
                            foreach (var fi in mb.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
                            {
                                if (!fi.FieldType.IsArray && !(fi.FieldType.IsGenericType)) continue; var v = fi.GetValue(mb) as System.Collections.IEnumerable; if (v == null) continue;
                                foreach (var el in v) { if (el == null) continue; foreach (var f2 in el.GetType().GetFields()) { var it = f2.GetValue(el) as Item_Base; if (it != null && it.UniqueName == a[1]) { log.AppendLine("MF " + tn + "." + fi.Name + " on " + mb.name + " 씬=" + mb.gameObject.scene.IsValid() + " 원소=" + el.GetType().Name); nf++; } } }
                            }
                        }
                        log.AppendLine("MODELFIND " + a[1] + " " + nf + "개"); break;
                    }
                case "recipelist":
                case "recipeput":
                case "recipeclear":
                    {
                        if (a[0] == "recipeclear") { int nrc = 0; foreach (var ru in Object.FindObjectsOfType<CookingTable_Recipe_UI>()) { var bk = ru.GetComponentInParent<Block>(); if (bk != null && bk.hasBeenPlaced) { try { BlockCreator.RemoveBlock(bk, player, true); } catch { Object.Destroy(bk.gameObject); } nrc++; } } log.AppendLine("RECIPECLEAR " + nrc); wait = 0.5f; break; }
                        // recipelist : 월드의 레시피 종이 전부(가장 가까운 냄비 기준 자리). recipeput e|p [각도] : 가장 가까운 냄비 레시피 판(buildquad) 앞면 가운데에 레시피 블록을 놓아 봄(점검용)
                        System.Func<Transform, Renderer, string> rb = (rt, r) => { var w = r.bounds; var mm = rt.worldToLocalMatrix; var o = new Bounds(mm.MultiplyPoint3x4(w.center), Vector3.zero); for (int q = 0; q < 8; q++) o.Encapsulate(mm.MultiplyPoint3x4(w.center + Vector3.Scale(w.extents, new Vector3((q & 1) == 0 ? -1 : 1, (q & 2) == 0 ? -1 : 1, (q & 4) == 0 ? -1 : 1)))); return "x" + o.min.x.ToString("F3") + "~" + o.max.x.ToString("F3") + " y" + o.min.y.ToString("F2") + "~" + o.max.y.ToString("F2") + " z" + o.min.z.ToString("F2") + "~" + o.max.z.ToString("F2"); };
                        if (a[0] == "recipelist")
                        {
                            foreach (var ru in Object.FindObjectsOfType<CookingTable_Recipe_UI>())
                            {
                                var pr = Traverse.Create(ru).Field("paperRenderer").GetValue<MeshRenderer>(); var near = Object.FindObjectsOfType<CookingTable>().Where(c => c.cookingType == CookingRecipeType.CookingPot).OrderBy(c => (c.transform.position - ru.transform.position).sqrMagnitude).FirstOrDefault();
                                var bk = ru.GetComponentInParent<Block>();
                                log.AppendLine("RECIPE " + ru.name + " 블록=" + (bk != null && bk.buildableItem != null ? bk.buildableItem.UniqueName : "-") + " 놓임=" + (bk != null && bk.hasBeenPlaced) + (near != null && pr != null ? " 냄비=" + (near.GetComponent<RmfEPot>() != null ? "전기" : "원래") + " 거리=" + (near.transform.position - ru.transform.position).magnitude.ToString("F2") + " 종이 " + rb(near.transform, pr) + " 블록자리 " + near.transform.InverseTransformPoint(ru.transform.position).ToString("F3") : ""));
                            }
                            break;
                        }
                        bool wE = a.Length > 1 && a[1] == "e"; float yaw = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                        var ctR = Object.FindObjectsOfType<CookingTable>().Where(c => c.cookingType == CookingRecipeType.CookingPot && (c.GetComponent<RmfEPot>() != null) == wE && c.GetComponent<Block>() != null && c.GetComponent<Block>().hasBeenPlaced).OrderBy(c => (c.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                        if (ctR == null) { log.AppendLine("RECIPEPUT 냄비 없음"); break; }
                        var rItem = ItemManager.GetAllItems().FirstOrDefault(it => it.settings_buildable != null && it.settings_buildable.GetBlockPrefab(0) != null && it.settings_buildable.GetBlockPrefab(0).GetComponent<CookingTable_Recipe_UI>() != null && it.UniqueName.Contains(a.Length > 3 ? a[3] : "Recipe"));
                        if (rItem == null) { log.AppendLine("RECIPEPUT 레시피 아이템 없음"); break; }
                        var qd = ctR.GetComponentsInChildren<Collider>(true).FirstOrDefault(c => c.name == "buildquad"); if (qd == null) { log.AppendLine("RECIPEPUT buildquad 없음"); break; }
                        var qb = qd.bounds; var rt0 = ctR.transform; var lc = rt0.InverseTransformPoint(qb.center); float fx = float.MaxValue; var mm0 = rt0.worldToLocalMatrix; for (int q = 0; q < 8; q++) fx = Mathf.Min(fx, mm0.MultiplyPoint3x4(qb.center + Vector3.Scale(qb.extents, new Vector3((q & 1) == 0 ? -1 : 1, (q & 2) == 0 ? -1 : 1, (q & 4) == 0 ? -1 : 1))).x);
                        float zoff = a.Length > 4 ? float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture) : 0f; var wp = rt0.TransformPoint(new Vector3(fx, lc.y, lc.z + zoff)); var wr = rt0.rotation * Quaternion.Euler(0f, yaw, 0f);
                        var pivR = SingletonGeneric<GameManager>.Singleton.lockedPivot;
                        var nbR = player.BlockCreator.CreateBlockCheat(rItem, pivR.InverseTransformPoint(wp), (Quaternion.Inverse(pivR.rotation) * wr).eulerAngles, DPS.Default, -1);
                        if (nbR == null) { log.AppendLine("RECIPEPUT 실패 " + rItem.UniqueName); break; }
                        var ruR = nbR.GetComponentInChildren<CookingTable_Recipe_UI>(); Renderer prR = ruR != null ? Traverse.Create(ruR).Field("paperRenderer").GetValue<MeshRenderer>() : null; if (prR == null) prR = nbR.GetComponentsInChildren<Renderer>().OrderByDescending(r => r.bounds.size.sqrMagnitude).FirstOrDefault();
                        log.AppendLine("RECIPEPUT " + rItem.UniqueName + " 판앞면 x=" + fx.ToString("F3") + " 종이 " + (prR != null ? rb(rt0, prR) + " 앞방향=" + rt0.InverseTransformDirection(prR.transform.forward).ToString("F2") + " 위=" + rt0.InverseTransformDirection(prR.transform.up).ToString("F2") : "없음"));
                        var bdR = rt0.Find("RMF_EPotDeco/Board"); if (bdR != null) log.AppendLine("  레시피판 " + rb(rt0, bdR.GetComponent<Renderer>()));
                        wait = 0.5f; break;
                    }
                case "epotslots":
                case "epotcol":
                    {
                        // epotslots e|p : 음식 4칸 x 놓일 수 있는 모든 재료 모델의 바닥 높이를 상판 윗면과 비교(뜸/묻힘/상판 밖). 전체는 RMF_dump/epotslots_e|p.txt
                        // epotcol e|p : 블록의 충돌 상자 목록(블록 기준)
                        bool isE = a.Length < 2 || a[1] != "p";
                        var ct = Object.FindObjectsOfType<CookingTable>().Where(c => (c.GetComponent<RmfEPot>() != null) == isE && c.GetComponent<Block>() != null && c.GetComponent<Block>().hasBeenPlaced).OrderBy(c => (c.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                        if (ct == null) { log.AppendLine("EPOTSLOTS 냄비 없음"); break; }
                        var root = ct.transform; var ci = System.Globalization.CultureInfo.InvariantCulture;
                        System.Func<Bounds, Bounds> toLocal = wb => { var mm = root.worldToLocalMatrix; var o = new Bounds(mm.MultiplyPoint3x4(wb.center), Vector3.zero); for (int q = 0; q < 8; q++) o.Encapsulate(mm.MultiplyPoint3x4(wb.center + Vector3.Scale(wb.extents, new Vector3((q & 1) == 0 ? -1 : 1, (q & 2) == 0 ? -1 : 1, (q & 4) == 0 ? -1 : 1)))); return o; };
                        if (a[0] == "epotcol")
                        {
                            foreach (var col in root.GetComponentsInChildren<Collider>(true)) { var lb = toLocal(col.bounds); log.AppendLine("COL " + col.name + " " + col.GetType().Name + " 트리거=" + col.isTrigger + " 켜짐=" + (col.enabled && col.gameObject.activeInHierarchy) + " 층=" + LayerMask.LayerToName(col.gameObject.layer) + " x" + lb.min.x.ToString("F3") + "~" + lb.max.x.ToString("F3") + " y" + lb.min.y.ToString("F3") + "~" + lb.max.y.ToString("F3") + " z" + lb.min.z.ToString("F3") + "~" + lb.max.z.ToString("F3")); }
                            break;
                        }
                        MeshCollider tmc = null; GameObject tgo = null;
                        var tbl = isE ? root.Find("RMF_EPotDeco/Table") : null;
                        if (tbl != null) { tgo = new GameObject("RMF_TmpTableCol"); tgo.transform.SetParent(tbl, false); tmc = tgo.AddComponent<MeshCollider>(); tmc.sharedMesh = tbl.GetComponent<MeshFilter>().sharedMesh; }
                        Physics.SyncTransforms();
                        System.Func<float, float, float?> surf = (lx, lz) => { if (tmc == null) return RmfEPot.TableTop; RaycastHit h; var o = root.TransformPoint(new Vector3(lx, 2.5f, lz)); return tmc.Raycast(new Ray(o, -root.up), out h, 5f) ? (float?)root.InverseTransformPoint(h.point).y : null; };
                        var sbS = new StringBuilder(); int total = 0, bad = 0; var badList = new List<string>();
                        foreach (var sl in ct.Slots)
                        {
                            var en = Traverse.Create(sl).Field("objectEnabler").GetValue<ItemObjectEnabler>(); if (en == null) continue;
                            var conns = Traverse.Create(en).Field("itemConnections").GetValue<ItemModelConnection[]>(); if (conns == null) continue;
                            foreach (var cn in conns)
                            {
                                if (cn == null || cn.model == null) continue; bool any = false; Bounds wb = new Bounds();
                                foreach (var r in cn.model.GetComponentsInChildren<Renderer>(true))
                                {
                                    if (r is ParticleSystemRenderer) continue; Mesh mh = r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : (r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null); if (mh == null) continue;
                                    var mb = mh.bounds; var m2 = r.transform.localToWorldMatrix;
                                    for (int q = 0; q < 8; q++) { var p = m2.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((q & 1) == 0 ? -1 : 1, (q & 2) == 0 ? -1 : 1, (q & 4) == 0 ? -1 : 1))); if (!any) { wb = new Bounds(p, Vector3.zero); any = true; } else wb.Encapsulate(p); }
                                }
                                if (!any) continue; total++;
                                var lb = toLocal(wb); var s0 = surf(lb.center.x, lb.center.z); int miss = 0; float smax = float.MinValue;
                                foreach (var fx in new[] { -0.4f, 0.4f }) foreach (var fz in new[] { -0.4f, 0.4f }) { float cx = lb.center.x + fx * lb.size.x, cz = lb.center.z + fz * lb.size.z; if (cx < -0.41f || cx > 0.463f || Mathf.Abs(cz) > 1.087f) continue; /* 원래 냄비 상판 밖은 원래도 밖 */ var sv = surf(cx, cz); if (sv == null) miss++; else smax = Mathf.Max(smax, sv.Value); }
                                float gap = s0 != null ? (lb.min.y - s0.Value) * 100f : float.NaN, gapMax = smax > float.MinValue ? (lb.min.y - smax) * 100f : float.NaN;
                                var slLine = "칸" + sl.Index + " " + (cn.item != null ? cn.item.UniqueName : cn.model.name) + " 바닥틈=" + gap.ToString("F1", ci) + "cm(높은곳 " + gapMax.ToString("F1", ci) + ") 밖=" + miss + "/4 크기=" + (lb.size * 100f).ToString("F0") + " 중심=" + lb.center.ToString("F2");
                                sbS.AppendLine(slLine);
                                if (float.IsNaN(gap) || gap > 1.5f || gapMax < -1.5f || miss > 0) { bad++; badList.Add(slLine); }
                            }
                        }
                        if (tgo != null) Object.Destroy(tgo);
                        var dirS = System.IO.Path.Combine(Application.persistentDataPath, "RMF_dump"); System.IO.Directory.CreateDirectory(dirS); System.IO.File.WriteAllText(System.IO.Path.Combine(dirS, "epotslots_" + (isE ? "e" : "p") + ".txt"), sbS.ToString());
                        log.AppendLine("EPOTSLOTS " + (isE ? "전기" : "원래") + " 모델 " + total + "개, 문제 " + bad + "개 (틈>1.5cm 뜸 / 높은곳<-1.5cm 묻힘 / 상판 밖), 다른 조리대에서 빌린 모양: " + string.Join(",", Patch_CookingSlots.Borrowed.ToArray()));
                        foreach (var l in badList.Take(60)) log.AppendLine("  " + l);
                        break;
                    }
                case "epotdeco":
                            log.AppendLine(RmfEPot.Rebuild()); break;
                        case "epottex":
                            // epottex : 전기 냄비 겉 그림을 RMF_dump에 저장(영역 확인용)
                            log.AppendLine("EPOTTEX 겉 v2(모델)에서는 없음. " + RmfEPot.LastBuild); break;
                        case "blockcam":
                        {
                            // blockcam 파일 아이템이름 x y z 보는x 보는y 보는z [fov] : 가장 가까운 그 블록 기준 같은 자리에서 찍음(원래 냄비·전기 냄비 같은 각도 비교용)
                            var ci4 = System.Globalization.CultureInfo.InvariantCulture;
                            var bk4 = Object.FindObjectsOfType<Block>().Where(b => b.hasBeenPlaced && b.buildableItem != null && b.buildableItem.UniqueName == a[2]).OrderBy(b => (b.transform.position - player.transform.position).sqrMagnitude).Skip(a.Length > 10 ? int.Parse(a[10]) : 0).FirstOrDefault();
                            if (bk4 == null) { log.AppendLine("BLOCKCAM 없음 " + a[2]); break; }
                            var cp4 = new Vector3(float.Parse(a[3], ci4), float.Parse(a[4], ci4), float.Parse(a[5], ci4));
                            var lk4 = new Vector3(float.Parse(a[6], ci4), float.Parse(a[7], ci4), float.Parse(a[8], ci4));
                            var g4 = new GameObject("RMF_BlockCam"); var cam4 = g4.AddComponent<Camera>();
                            cam4.transform.position = bk4.transform.TransformPoint(cp4); cam4.transform.LookAt(bk4.transform.TransformPoint(lk4), bk4.transform.up);
                            cam4.fieldOfView = a.Length > 9 ? float.Parse(a[9], ci4) : 40f; cam4.nearClipPlane = 0.02f; cam4.cullingMask = ~(1 << 5);
                            var rt4 = new RenderTexture(1280, 720, 24); cam4.targetTexture = rt4; cam4.Render();
                            var pv4 = RenderTexture.active; RenderTexture.active = rt4;
                            var tx4 = new Texture2D(1280, 720, TextureFormat.RGB24, false); tx4.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tx4.Apply();
                            RenderTexture.active = pv4; cam4.targetTexture = null;
                            System.IO.Directory.CreateDirectory(ShotDir);
                            System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotDir, a[1] + ".png"), tx4.EncodeToPNG());
                            Object.Destroy(tx4); Object.Destroy(rt4); Object.Destroy(g4);
                            log.AppendLine("BLOCKCAM " + a[1] + " " + bk4.buildableItem.UniqueName + " " + bk4.transform.position.ToString("F2"));
                            break;
                        }
                        case "potnear":
                        case "potput":
                        case "potstart":
                        case "potpick":
                        case "potbat":
                        case "pottake":
                        case "potclear":
                        {
                            // 가장 가까운 냄비 시험(방장, 점검용). 첫 값 e=전기 냄비, p=원래 냄비
                            // potnear e|p : 상태 / potput e|p 재료,재료,.. : 칸에 넣기 / potstart e|p : 조리 시작 / potpick e|p : 그릇으로 뜨기(그릇 줌)
                            // potbat e [충전량] : 배터리 넣기 / pottake e : 배터리 빼기 / potclear e|p : 비우기
                            bool wantE = a.Length > 1 && a[1] == "e";
                            var pt5 = Object.FindObjectsOfType<CookingTable>().Where(x => x.cookingType == CookingRecipeType.CookingPot && (x is CookingTable_Juicer) == wantE && x.GetComponent<Block>() != null && x.GetComponent<Block>().hasBeenPlaced)
                                .OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                            if (pt5 == null) { log.AppendLine("POT 없음 " + (wantE ? "전기" : "원래")); break; }
                            var tr5 = Traverse.Create(pt5); var j5 = pt5 as CookingTable_Juicer;
                            if (a[0] == "potput")
                            {
                                var names5 = a[2].Split(','); int k5 = 0;
                                foreach (var sl in pt5.Slots.OrderBy(s => s.Index))
                                {
                                    if (k5 >= names5.Length) break; var it5 = Main.V(names5[k5]) ?? Main.V("RMF_" + names5[k5]); k5++;
                                    if (it5 == null) { log.AppendLine("POT 재료 없음 " + names5[k5 - 1]); continue; }
                                    if (sl.HasItem) sl.ClearItem();
                                    sl.InsertItem(null, new ItemInstance(it5, 1, it5.MaxUses));
                                }
                            }
                            else if (a[0] == "potstart")
                            {
                                bool can = pt5.CanStartCooking();
                                var rc5 = tr5.Method("GetRecipeFromIngredients").GetValue<SO_CookingTable_Recipe>();
                                if (!can || rc5 == null) log.AppendLine("POT 시작 못 함 can=" + can + " 레시피=" + (rc5 != null ? rc5.name : "-"));
                                else { pt5.CurrentRecipe = rc5; bool ok5 = tr5.Method("StartCooking", new[] { typeof(SO_CookingTable_Recipe) }).GetValue<bool>(rc5); log.AppendLine("POT 시작 " + ok5 + " " + rc5.name); }
                            }
                            else if (a[0] == "potpick")
                            {
                                var bowl = Main.V("Claybowl_Empty"); if (bowl != null) player.Inventory.AddItem(bowl.UniqueName, 1);
                                bool ok5 = tr5.Method("PickupFood", new[] { typeof(Network_Player) }).GetValue<bool>(player);
                                log.AppendLine("POT 뜨기 " + ok5);
                            }
                            else if (a[0] == "potbat" && j5 != null)
                            {
                                int uses5 = a.Length > 2 ? int.Parse(a[2]) : 100;
                                var bi5 = a.Length > 3 ? ItemManager.GetItemByName(a[3]) : ItemManager.GetItemByIndex(176); // potbat e 충전량 [아이템이름]
                                bool ok5 = bi5 != null && j5.battery.Insert(null, Math.Min(uses5, bi5.MaxUses), bi5.UniqueIndex);
                                log.AppendLine("POT 배터리 넣기 " + ok5);
                            }
                            else if (a[0] == "pottake" && j5 != null) log.AppendLine("POT 배터리 빼기 " + j5.battery.Take(player, j5.battery.BatteryUses));
                            else if (a[0] == "potclear")
                            {
                                foreach (var sl in pt5.Slots) if (sl.HasItem) sl.ClearItem();
                                tr5.Field("finishedPortions").SetValue(0u); pt5.CurrentRecipe = null; tr5.Field("cookTimer").SetValue(0f);
                                try { tr5.Field("finishedModel").GetValue<GameObject>().SetActive(false); tr5.Field("gooModel").GetValue<GameObject>().SetActive(false); } catch { }
                                var an5 = pt5.GetComponent<Animator>(); if (an5 != null) { an5.SetBool("Cooking", false); an5.SetBool("Stalling", false); }
                            }
                            // 상태
                            var anm = pt5.GetComponent<Animator>();
                            log.AppendLine("POTINFO " + pt5.GetComponent<Block>().buildableItem.UniqueName + " 레시피=" + (pt5.CurrentRecipe != null ? pt5.CurrentRecipe.name + "(" + pt5.CurrentRecipe.CookTime + "초)" : "-") + " 시간=" + pt5.CookTimer.ToString("F1")
                                + " 그릇수=" + pt5.Portions + " 조리중=" + tr5.Method("IsCooking").GetValue<bool>() + " 칸=" + string.Join(",", pt5.Slots.OrderBy(s => s.Index).Select(s => s.HasItem ? s.CurrentItem.UniqueName : "-").ToArray())
                                + (j5 != null ? " 배터리=" + (j5.battery.BatterySlotIsEmpty ? "없음" : j5.battery.BatteryUses + "/" + j5.battery.NormalizedBatteryLeft.ToString("F3")) + " 타이머=" + tr5.Field("timer").GetValue<float>().ToString("F1") : "")
                                + (anm != null ? " 동작 Cooking=" + anm.GetBool("Cooking") + " Stalling=" + anm.GetBool("Stalling") : "")
                                + " 국물=" + tr5.Field("finishedModel").GetValue<GameObject>().activeSelf + " 실패=" + tr5.Field("gooModel").GetValue<GameObject>().activeSelf);
                            var ep5 = pt5.GetComponent<RmfEPot>(); if (ep5 != null) { var cr = pt5.transform.Find("RMF_EPotDeco/Coil"); if (cr != null) { var mpb5 = new MaterialPropertyBlock(); cr.GetComponent<Renderer>().GetPropertyBlock(mpb5); log.AppendLine("  열판 빛=" + mpb5.GetColor("_EmissionColor")); } }
                            wait = 0.5f; break;
                        }
                        case "grillbench":
                        {
                            // grillbench [횟수] : 석쇠(그릴)를 놓고 치우기를 반복하며 시간을 잼 + 예전 방식(생길 때 해산물 모델 모두 맞춤) 비용을 같은 석쇠에서 따로 잼(점검용)
                            int nb = a.Length > 1 ? int.Parse(a[1]) : 5;
                            var fndB = Object.FindObjectsOfType<Block>().Where(b => b.hasBeenPlaced && b.buildableItem != null && b.buildableItem.UniqueName.StartsWith("Block_Foundation")).OrderBy(b => (b.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                            if (fndB == null) { log.AppendLine("GRILLBENCH 파운데이션 없음"); break; }
                            var protos = Resources.FindObjectsOfTypeAll<Block>().Where(b => !b.gameObject.scene.IsValid() && b.buildableItem != null && b.GetComponentInChildren<CookingSlot>(true) != null).GroupBy(b => b.buildableItem.UniqueName).Select(g => g.First().buildableItem).ToList();
                            log.AppendLine("GRILLBENCH 석쇠 있는 블록: " + string.Join(", ", protos.Select(x => x.UniqueName).ToArray()));
                            var fcolB = fndB.GetComponentInChildren<Collider>(); var ptopB = fcolB.bounds.center; ptopB.y = fcolB.bounds.max.y;
                            var pivB = SingletonGeneric<GameManager>.Singleton.lockedPivot;
                            foreach (var gi in protos)
                            {
                                var placeMs = new List<double>(); var removeMs = new List<double>(); double oldMs = 0, firstShowMs = 0; int lazyN = 0;
                                int gm0 = Models.GrillModels.Count;
                                for (int k = 0; k < nb; k++)
                                {
                                    var sw = System.Diagnostics.Stopwatch.StartNew();
                                    var blk = player.BlockCreator.CreateBlockCheat(gi, pivB.InverseTransformPoint(ptopB + Vector3.up * 0.02f), Vector3.zero, DPS.Default, -1);
                                    sw.Stop(); placeMs.Add(sw.Elapsed.TotalMilliseconds);
                                    if (blk == null) { log.AppendLine("GRILLBENCH " + gi.UniqueName + " 놓기 실패"); break; }
                                    var lz = blk.GetComponentsInChildren<RmfGrillLazy>(true);
                                    if (k == 0)
                                    {
                                        lazyN = lz.Length;
                                        // 처음 보일 때 비용: 칸 하나의 새우만 켜 봄(실제로 재료를 올린 것과 같음)
                                        var one = lz.FirstOrDefault(); if (one != null) { var sw3 = System.Diagnostics.Stopwatch.StartNew(); one.gameObject.SetActive(true); sw3.Stop(); firstShowMs = sw3.Elapsed.TotalMilliseconds; one.gameObject.SetActive(false); }
                                        // 예전 방식 비용: 생기자마자 모든 칸·모든 해산물 모델을 맞춤
                                        var sw2 = System.Diagnostics.Stopwatch.StartNew();
                                        foreach (var z in lz) { try { Models.ApplyGrill(z.gameObject, z.id); } catch { } }
                                        sw2.Stop(); oldMs = sw2.Elapsed.TotalMilliseconds;
                                        foreach (var z in lz) Models.ForgetGrill(z.gameObject);
                                    }
                                    var sw4 = System.Diagnostics.Stopwatch.StartNew();
                                    try { BlockCreator.RemoveBlock(blk, player, true); } catch { Object.Destroy(blk.gameObject); }
                                    sw4.Stop(); removeMs.Add(sw4.Elapsed.TotalMilliseconds);
                                }
                                log.AppendLine("GRILLBENCH " + gi.UniqueName + " 지연칸 " + lazyN + "개 | 놓기 ms " + string.Join("/", placeMs.Select(x => x.ToString("F0")).ToArray()) + " | 치우기 ms " + string.Join("/", removeMs.Select(x => x.ToString("F0")).ToArray()) + " | 처음 보일 때(1개) " + firstShowMs.ToString("F0") + "ms | 예전 방식이면 놓을 때마다 +" + oldMs.ToString("F0") + "ms | 모델 목록 " + gm0 + "->" + Models.GrillModels.Count);
                            }
                            wait = 1.5f; break;
                        }
                        case "rodlist":
                {
                    // 다이아·금속 낚싯대 복제본 전부: 경로, 층, 렌더러 종류·메시·크기·켜짐
                    foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>().Where(x => x.scene.IsValid() && (x.name == "RMF_diamondrod" || x.name.StartsWith("FishingRod_Metal"))))
                    {
                        var path = go.name; var pp = go.transform.parent; int dep = 0; while (pp != null && dep < 6) { path = pp.name + "/" + path; pp = pp.parent; dep++; }
                        log.AppendLine("RODLIST " + path + " 활성=" + go.activeInHierarchy + " 층=" + LayerMask.LayerToName(go.layer));
                        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        {
                            Mesh mm = r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh : (r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null);
                            log.AppendLine("   " + r.GetType().Name + " " + r.name + " 메시=" + (mm != null ? mm.name + " " + mm.bounds.size.ToString("F2") : "-") + " 켜짐=" + r.enabled + " 크기=" + r.transform.lossyScale.ToString("F2"));
                        }
                    }
                    break;
                }
                case "kids":
                {
                    // 이름이 a[1]인 물체의 자식들: 켜짐, 로컬 위치·회전
                    foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>().Where(x => x.scene.IsValid() && x.name == a[1]))
                    {
                        log.AppendLine("KIDS " + go.name + " 부모=" + (go.transform.parent != null ? go.transform.parent.name : "-") + " 자식=" + go.transform.childCount);
                        foreach (Transform c in go.transform) log.AppendLine("   " + c.name + " 켜짐=" + c.gameObject.activeSelf + " 위치=" + c.localPosition.ToString("F3") + " 회전=" + c.localEulerAngles.ToString("F1") + " 크기=" + c.localScale.ToString("F2") + " 세계=" + c.position.ToString("F2"));
                    }
                    break;
                }
                case "kidsdeep":
                {
                    // RightHandParent 아래 켜진 물체를 깊이 5까지: 로컬 위치·회전, 애니메이터 여부
                    var rhp = Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(x => x.scene.IsValid() && x.name == "RightHandParent" && x.activeInHierarchy);
                    System.Action<Transform, int> walk = null;
                    walk = (tr, dep) =>
                    {
                        foreach (Transform c in tr)
                        {
                            if (!c.gameObject.activeSelf) continue; if (dep == 0 && (c.name.Contains("Carry") || c.name == "FOOD" || c.name.StartsWith("NoteBook") || c.name == "ZiplinePlayer")) continue;
                            var an = c.GetComponent<Animator>();
                            log.AppendLine(new string(' ', dep * 2 + 2) + c.name + " 위치=" + c.localPosition.ToString("F3") + " 회전=" + c.localEulerAngles.ToString("F1") + " 크기=" + c.localScale.ToString("F2") + (an != null ? " [애니메이터 " + (an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "-") + " 켜짐=" + an.enabled + "]" : ""));
                            if (dep < 5) walk(c, dep + 1);
                        }
                    };
                    if (rhp != null) { log.AppendLine("DEEP"); walk(rhp.transform, 0); }
                    break;
                }
                case "tp": player.currentModel.thirdPersonSettings.ThirdPersonState = a[1] == "1"; log.AppendLine("TP " + a[1]); break;
                case "rodband":
                {
                    // rodband off|on|a b [c d] : 띠 다시 칠하기 구간(길이 비율) 바꾸기
                    if (a[1] == "off") Main.RodBandOn = false; else if (a[1] == "on") Main.RodBandOn = true;
                    else { Main.RodBandOn = true; Main.RodBandZones.Clear(); for (int z = 1; z + 1 < a.Length; z += 2) Main.RodBandZones.Add(new Vector2(float.Parse(a[z], System.Globalization.CultureInfo.InvariantCulture), float.Parse(a[z + 1], System.Globalization.CultureInfo.InvariantCulture))); }
                    Main.RebuildDiamondRods(); log.AppendLine("RODBAND " + Main.RodBandOn + " " + string.Join(",", Main.RodBandZones.Select(z => z.x + "~" + z.y))); break;
                }
                case "cast":
                {
                    // cast 1 = 던지기 시작(게임처럼 동작 변수만 켬), cast 0 = 거두기
                    var fr = player.GetComponentsInChildren<FishingRod>(false).FirstOrDefault();
                    if (fr == null) { log.AppendLine("CAST 낚싯대 안 듦"); break; }
                    var pa = player.Animator;
                    var th0 = fr.GetComponent<Throwable>();
                    if (a[1] == "1") { pa.anim.SetBool("HookThrow", true); fr.rodAnimator.SetBool("HookThrow", true); }
                    else if (a[1] == "2")
                    {
                        // 실제 던지기: 게임이 왼쪽 버튼을 뗄 때 하는 것과 같이 힘을 정하고 던짐(충전 0.8)
                        var mul = Traverse.Create(th0).Field("throwForceMultiplier").GetValue<Vector3>();
                        var cam = Camera.main.transform; var force = cam.forward * (0.8f * mul.z) + cam.right * (0.8f * mul.x) + Vector3.up * (0.8f * mul.y);
                        Traverse.Create(th0).Field("lastThrowForce").SetValue(force);
                        bool byEvent = Traverse.Create(th0).Field("thrownByAnimationEvent").GetValue<bool>();
                        if (!byEvent) Traverse.Create(th0).Method("Animation_HookThrow").GetValue(); else if (th0.Action_OnThrow != null) th0.Action_OnThrow();
                        log.AppendLine("CAST 힘=" + force.ToString("F1") + " 애니이벤트=" + byEvent);
                    }
                    else if (a[1] == "i")
                    {
                        var bd = th0.throwableObject; var bb = fr.bobber.transform; var bm = Traverse.Create(fr).Field("bobberMeshFilter").GetValue<MeshFilter>();
                        log.AppendLine("CASTI 던질물체=" + (bd != null ? bd.name + "@" + bd.position.ToString("F2") + " 부모=" + (bd.parent != null ? bd.parent.name : "-") : "-") + " 찌=" + bb.name + "@" + bb.position.ToString("F2") + " 미끼모양=" + (bm != null ? bm.name + " 층=" + LayerMask.LayerToName(bm.gameObject.layer) + "@" + bm.transform.position.ToString("F2") + " 부모=" + (bm.transform.parent != null ? bm.transform.parent.name : "-") : "-"));
                        break;
                    }
                    else { Traverse.Create(fr).Method("ResetRod").GetValue(); pa.SetAnimation(PlayerAnimation.Trigger_FishingRetract); fr.rodAnimator.SetTrigger("FishingRetract"); }
                    var th = fr.GetComponent<Throwable>();
                    log.AppendLine("CAST " + a[1] + " 낚싯대=" + fr.gameObject.name + " 손=" + th.InHand + " 물=" + th.InWater + " 미끼위치=" + fr.bobber.transform.position.ToString("F2") + " 줄시작=" + fr.fishingLineStart.position.ToString("F2"));
                    var rope = Traverse.Create(fr).Field("rope").GetValue<Component>(); log.AppendLine("   줄 물체=" + (rope != null ? rope.gameObject.name + " 켜짐=" + rope.gameObject.activeInHierarchy + " 부모=" + (rope.transform.parent != null ? rope.transform.parent.name : "-") : "-"));
                    break;
                }
                case "rodbend": RmfRodBend.On = a[1] != "0"; if (a.Length > 2) RmfRodBend.Scale = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); if (a.Length > 3) RmfRodBend.MaxDeg = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture); log.AppendLine("RODBEND " + RmfRodBend.On + " " + RmfRodBend.Scale + " " + RmfRodBend.MaxDeg); break;
                case "lurecfg":
                {
                    var ci = System.Globalization.CultureInfo.InvariantCulture;
                    Main.LureMetal = float.Parse(a[1], ci); Main.LureSmooth = float.Parse(a[2], ci); Main.LureEmis = float.Parse(a[3], ci);
                    if (a.Length > 6) Main.LureGold = new Color(float.Parse(a[4], ci), float.Parse(a[5], ci), float.Parse(a[6], ci)); if (a.Length > 7) Main.LureEnv = float.Parse(a[7], ci); if (a.Length > 10) { Main.HookAlb = float.Parse(a[8], ci); Main.HookMetal = float.Parse(a[9], ci); Main.HookSmooth = float.Parse(a[10], ci); }
                    Patch_LegendLure.Reset(); log.AppendLine("LURECFG " + Main.LureMetal + " " + Main.LureSmooth + " " + Main.LureEmis + " " + Main.LureGold); break;
                }
                case "lurebox": { Main.LureBox = a[1] == "1"; if (a.Length > 2) Main.LureBoxSize = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); Patch_LegendLure.Reset(); log.AppendLine("LUREBOX " + Main.LureBox + " " + Main.LureBoxSize); break; }
                case "lureink": { var ci3 = System.Globalization.CultureInfo.InvariantCulture; Main.LureInk = a[1] == "1"; if (a.Length > 5) { Main.InkEyeR = float.Parse(a[2], ci3); Main.InkGillR = float.Parse(a[3], ci3); Main.InkThick = float.Parse(a[4], ci3); Main.InkGillSpan = float.Parse(a[5], ci3); } Patch_LegendLure.Reset(); log.AppendLine("LUREINK " + Main.LureInk + " " + Main.InkEyeR + " " + Main.InkGillR + " " + Main.InkThick + " " + Main.InkGillSpan); break; }
                case "heldcam":
                    {
                        // heldcam mod | 이름... : 아이템의 손에 드는 모양(없으면 블록 모양)을 따로 떼어 찍음 -> RMF_shots/models/<이름>.png (아이콘과 모양 비교용)
                        var hn = new List<string>();
                        if (a.Length > 1 && a[1] == "mod") { foreach (var it in ItemManager.GetAllItems()) if (it != null && it.UniqueName != null && (it.UniqueName.StartsWith("RMF_") || it.UniqueName.StartsWith("ASB_"))) hn.Add(it.UniqueName); }
                        else for (int k = 1; k < a.Length; k++) hn.Add(a[k]);
                        var dirH = System.IO.Path.Combine(ShotDir, "models"); System.IO.Directory.CreateDirectory(dirH);
                        int lay = 31; var ctrl = player.PlayerItemManager.useItemController; var sbH = new StringBuilder(); int okH = 0;
                        var camGo = new GameObject("RMF_HeldCam"); var camH = camGo.AddComponent<Camera>(); camH.enabled = false; camH.clearFlags = CameraClearFlags.SolidColor; camH.backgroundColor = new Color(0.59f, 0.47f, 0.31f, 1f); camH.cullingMask = 1 << lay; camH.fieldOfView = 22f; camH.nearClipPlane = 0.01f; camH.farClipPlane = 50f;
                        var lgGo = new GameObject("RMF_HeldLight"); var lg = lgGo.AddComponent<Light>(); lg.type = LightType.Directional; lg.intensity = 1.2f; lg.cullingMask = 1 << lay; lg.transform.rotation = Quaternion.Euler(40f, 150f, 0f);
                        var lg2Go = new GameObject("RMF_HeldLight2"); var lg2 = lg2Go.AddComponent<Light>(); lg2.type = LightType.Directional; lg2.intensity = 0.5f; lg2.cullingMask = 1 << lay; lg2.transform.rotation = Quaternion.Euler(20f, -40f, 0f);
                        var rtH = new RenderTexture(256, 256, 24); camH.targetTexture = rtH; var basePos = player.transform.position + Vector3.up * 60f;
                        foreach (var nm in hn)
                        {
                            GameObject clone = null; string src = "-";
                            try
                            {
                                Item_Base it = Main.V(nm); if (it == null) Main.newItems.TryGetValue(nm, out it); if (it == null) { sbH.AppendLine(nm + "\t없음"); continue; }
                                var con = ctrl.allConnections.FirstOrDefault(c => c != null && c.inventoryItem != null && c.inventoryItem.UniqueIndex == it.UniqueIndex && c.obj != null);
                                GameObject srcGo = con != null ? con.obj : null; src = "손";
                                if (srcGo == null && it.settings_buildable != null && it.settings_buildable.GetBlockPrefab(0) != null) { srcGo = it.settings_buildable.GetBlockPrefab(0).gameObject; src = "블록"; }
                                if (srcGo == null) { sbH.AppendLine(nm + "\t모양없음"); continue; }
                                var holderH = new GameObject("RMF_HeldHold"); holderH.SetActive(false); clone = Object.Instantiate(srcGo, holderH.transform, false); // 꺼진 부모 아래 복제: 블록·먹기 스크립트의 Awake가 돌지 않게
                                // 손 뼈에 묶인 메시는 고정 메시로 바꿈
                                foreach (var smr in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (smr.sharedMesh == null) continue; var g2 = new GameObject("baked"); g2.transform.SetParent(smr.transform, false); g2.AddComponent<MeshFilter>().sharedMesh = smr.sharedMesh; g2.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials; smr.enabled = false; }
                                RmfStrip.ToLook(clone);
                                foreach (var t in clone.GetComponentsInChildren<Transform>(true)) { t.gameObject.layer = lay; }
                                foreach (var r in clone.GetComponentsInChildren<Renderer>(true)) if (r is SkinnedMeshRenderer) r.enabled = false;
                                clone.transform.SetParent(null, false); Object.Destroy(holderH); clone.transform.position = basePos; clone.transform.rotation = Quaternion.identity; clone.SetActive(true);
                                foreach (var t in clone.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
                                Bounds b = new Bounds(); bool any = false; foreach (var r in clone.GetComponentsInChildren<MeshRenderer>(true)) { if (!r.enabled) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                                if (!any) { sbH.AppendLine(nm + "\t렌더러없음 " + src); Object.Destroy(clone); continue; }
                                float rad = b.extents.magnitude; var dirC = Quaternion.Euler(25f, 210f, 0f) * Vector3.forward;
                                camH.transform.position = b.center - dirC * (rad / Mathf.Sin(camH.fieldOfView * 0.5f * Mathf.Deg2Rad)) ; camH.transform.LookAt(b.center);
                                camH.Render(); var pv = RenderTexture.active; RenderTexture.active = rtH; var tx = new Texture2D(256, 256, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); tx.Apply(); RenderTexture.active = pv;
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dirH, nm + ".png"), tx.EncodeToPNG()); Object.Destroy(tx); okH++;
                                sbH.AppendLine(nm + "\t" + src + "\t" + srcGo.name + "\t" + (b.size * 100f).ToString("F0"));
                            }
                            catch (Exception eH) { sbH.AppendLine(nm + "\t오류 " + eH.Message); }
                            finally { if (clone != null) Object.DestroyImmediate(clone); }
                        }
                        camH.targetTexture = null; Object.Destroy(rtH); Object.Destroy(camGo); Object.Destroy(lgGo); Object.Destroy(lg2Go);
                        System.IO.File.WriteAllText(System.IO.Path.Combine(dirH, "_index.tsv"), sbH.ToString());
                        log.AppendLine("HELDCAM ok=" + okH + " / " + hn.Count); break;
                    }
                case "icondump":
                    {
                        // icondump allcost | <이름...> : 아이템 아이콘을 RMF_shots/icons/<이름>.png 로 저장(시안·점검용)
                        var names = new List<string>();
                        var idxI = new StringBuilder();
                        if (a.Length > 1 && a[1] == "mod") { foreach (var it in ItemManager.GetAllItems()) { if (it == null) continue; var un = it.UniqueName ?? ""; if (Main.newItems.ContainsKey(un) || Main.newItems.Values.Contains(it) || un.StartsWith("RMF_") || un.StartsWith("ASB_")) { names.Add(un); var spx = it.settings_Inventory != null ? it.settings_Inventory.Sprite : null; idxI.AppendLine(un + "\t" + it.UniqueIndex + "\t" + (it.settings_Inventory != null ? it.settings_Inventory.DisplayName : "") + "\t" + (spx != null ? spx.name + "|" + (spx.texture != null ? spx.texture.name + "|" + spx.texture.width + "x" + spx.texture.height : "-") : "없음")); } } System.IO.Directory.CreateDirectory(System.IO.Path.Combine(ShotDir, "icons")); System.IO.File.WriteAllText(System.IO.Path.Combine(ShotDir, "icons", "_index.tsv"), idxI.ToString()); }
                        else if (a.Length > 1 && a[1] == "allcost") { foreach (var dd in Data.Dishes) foreach (var cc in dd.cost) foreach (var tt in cc[0].Split('|')) if (!tt.StartsWith("KK:") && !names.Contains(tt)) names.Add(tt); }
                        else for (int k = 1; k < a.Length; k++) names.Add(a[k]);
                        var dirI = System.IO.Path.Combine(ShotDir, "icons"); System.IO.Directory.CreateDirectory(dirI); int okI = 0; var badI = new List<string>();
                        foreach (var nm in names)
                        {
                            try
                            {
                                Item_Base itI = Main.V(nm); if (itI == null) Main.newItems.TryGetValue(nm, out itI);
                                var spI = itI != null ? itI.settings_Inventory.Sprite : null; if (spI == null) { badI.Add(nm); continue; }
                                var txI = spI.texture; var rI = spI.textureRect;
                                var rtI = RenderTexture.GetTemporary(txI.width, txI.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                                Graphics.Blit(txI, rtI); var prevI = RenderTexture.active; RenderTexture.active = rtI;
                                var oI = new Texture2D((int)rI.width, (int)rI.height, TextureFormat.RGBA32, false); oI.ReadPixels(new Rect(rI.x, rI.y, rI.width, rI.height), 0, 0); oI.Apply();
                                RenderTexture.active = prevI; RenderTexture.ReleaseTemporary(rtI);
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dirI, nm + ".png"), oI.EncodeToPNG()); Object.Destroy(oI); okI++;
                            }
                            catch (Exception eI) { badI.Add(nm + ":" + eI.Message); }
                        }
                        log.AppendLine("ICONDUMP ok=" + okI + " bad=" + string.Join(",", badI.ToArray()) + " names=" + string.Join(",", names.ToArray()));
                        break;
                    }
                case "nbdump":
                    {
                        // nbdump : 수첩 UI 구조·글꼴·그림 이름을 RMF_shots/nbdump.txt 로(도감 페이지 설계용)
                        var sbN = new StringBuilder();
                        var fonts = Resources.FindObjectsOfTypeAll<Font>().Select(f => f.name).Distinct().ToArray(); sbN.AppendLine("FONTS " + string.Join(" | ", fonts));
                        var tmpT = AppDomain.CurrentDomain.GetAssemblies().Select(asm => { try { return asm.GetType("TMPro.TMP_FontAsset"); } catch { return null; } }).FirstOrDefault(x => x != null);
                        if (tmpT != null) sbN.AppendLine("TMPFONTS " + string.Join(" | ", Resources.FindObjectsOfTypeAll(tmpT).Select(f => f.name).Distinct().ToArray()));
                        var nbN = Object.FindObjectsOfType<NoteBookUI>().FirstOrDefault();
                        Action<Transform, int> walk = null;
                        walk = (tr, dp) =>
                        {
                            if (dp > 9) return; var rtN = tr as RectTransform; var ex = new StringBuilder();
                            foreach (var co in tr.GetComponents<Component>())
                            {
                                if (co == null) continue; var tn = co.GetType().Name;
                                if (co is UnityEngine.UI.Image) { var im = (UnityEngine.UI.Image)co; ex.Append(" [IMG " + (im.sprite != null ? im.sprite.name : "-") + " " + im.type + " col=" + ColorUtility.ToHtmlStringRGBA(im.color) + "]"); }
                                else if (co is UnityEngine.UI.RawImage) { var ri = (UnityEngine.UI.RawImage)co; ex.Append(" [RAW " + (ri.texture != null ? ri.texture.name : "-") + "]"); }
                                else if (tn.Contains("Text"))
                                {
                                    string fnt = "", txt = "", sz = "";
                                    try { var pf = co.GetType().GetProperty("font"); var fv = pf != null ? pf.GetValue(co, null) as Object : null; fnt = fv != null ? fv.name : ""; } catch { }
                                    try { var pt = co.GetType().GetProperty("text"); txt = (pt != null ? pt.GetValue(co, null) as string : "") ?? ""; txt = txt.Replace("\n", " "); if (txt.Length > 30) txt = txt.Substring(0, 30); } catch { }
                                    try { var ps = co.GetType().GetProperty("fontSize"); sz = ps != null ? Convert.ToString(ps.GetValue(co, null)) : ""; } catch { }
                                    ex.Append(" [" + tn + " font=" + fnt + " size=" + sz + " \"" + txt + "\"]");
                                }
                                else if (!(co is Transform) && !(co is CanvasRenderer)) ex.Append(" {" + tn + "}");
                            }
                            sbN.AppendLine(new string(' ', dp * 2) + tr.name + (tr.gameObject.activeSelf ? "" : " (off)") + (rtN != null ? " size=" + rtN.rect.size.ToString("F0") + " pos=" + rtN.anchoredPosition.ToString("F0") : "") + ex);
                            foreach (Transform ch in tr) walk(ch, dp + 1);
                        };
                        if (nbN != null) walk(nbN.transform, 0); else sbN.AppendLine("수첩 없음");
                        System.IO.Directory.CreateDirectory(ShotDir); System.IO.File.WriteAllText(System.IO.Path.Combine(ShotDir, "nbdump.txt"), sbN.ToString());
                        log.AppendLine("NBDUMP lines=" + sbN.ToString().Split('\n').Length + " fonts=" + fonts.Length);
                        break;
                    }
                case "dextab":
                {
                    // dextab [색r g b] : 수첩 도감 띠 다시 만들기 / 'open'이면 수첩 열기·닫기(사진용)
                    if (a.Length > 1 && a[1] == "click") { var tb = GameObject.Find("RMF_DexTab"); var bb = tb != null ? tb.GetComponentInChildren<UnityEngine.UI.Button>(true) : null; if (bb != null) bb.onClick.Invoke(); wait = 1.5f; log.AppendLine("DEXTAB 누름 " + (bb != null) + " 도감열림=" + RmfDexUI.open); break; }
                    if (a.Length > 1 && a[1] == "info") { log.AppendLine(RmfDexTab.Dump()); break; }
                    if (a.Length > 2 && a[1] == "bottom") { RmfDexTab.AtBottom = a[2] == "on"; RmfDexTab.Remake(); wait = 0.5f; log.AppendLine("DEXTAB 아래 고정=" + RmfDexTab.AtBottom); break; }
                    if (a.Length > 2 && a[1] == "gap") { var ci8 = System.Globalization.CultureInfo.InvariantCulture; RmfDexTab.TabGap = float.Parse(a[2], ci8); if (a.Length > 3) RmfDexTab.VisPad = float.Parse(a[3], ci8); if (a.Length > 4) RmfDexTab.BandTop = float.Parse(a[4], ci8); RmfDexTab.Remake(); wait = 0.5f; log.AppendLine("DEXTAB 틈=" + RmfDexTab.TabGap + " 아래투명=" + RmfDexTab.VisPad + " 모자=" + RmfDexTab.BandTop); break; }
                    if (a.Length > 2 && a[1] == "all") { log.AppendLine("DEXTAB " + RmfDexTab.ShowAll(a[2] == "on")); wait = 0.5f; break; }
                                if (a.Length > 2 && a[1] == "tuck") { var ci9 = System.Globalization.CultureInfo.InvariantCulture; RmfDexTab.TuckFrac = float.Parse(a[2], ci9); if (a.Length > 3) RmfDexTab.SortAdd = int.Parse(a[3]); if (a.Length > 4) RmfDexTab.XShift = float.Parse(a[4], ci9); if (a.Length > 5) RmfDexTab.BottomMargin = float.Parse(a[5], ci9); RmfDexTab.Remake(); log.AppendLine("DEXTAB tuck=" + RmfDexTab.TuckFrac + " sort=" + RmfDexTab.SortAdd + " x=" + RmfDexTab.XShift + " bm=" + RmfDexTab.BottomMargin); break; }
                    if (a.Length > 2 && a[1] == "place") { var ci5 = System.Globalization.CultureInfo.InvariantCulture; RmfDexTab.PlaceLevel = int.Parse(a[2]); if (a.Length > 3) RmfDexTab.BottomMargin = float.Parse(a[3], ci5); RmfDexTab.Remake(); log.AppendLine("DEXTAB " + RmfDexTab.Info); break; }
                    if (a.Length > 2 && a[1] == "img") { var ci7 = System.Globalization.CultureInfo.InvariantCulture; RmfDexTab.ImgScale = float.Parse(a[2], ci7); if (a.Length > 3) RmfDexTab.XShift = float.Parse(a[3], ci7); RmfDexTab.Remake(); log.AppendLine("DEXTAB " + RmfDexTab.Info); break; }
                    if (a.Length > 2 && a[1] == "hat") { var ci6 = System.Globalization.CultureInfo.InvariantCulture; RmfDexTab.IconScale = float.Parse(a[2], ci6); if (a.Length > 3) RmfDexTab.HatX = float.Parse(a[3], ci6); if (a.Length > 4) RmfDexTab.HatTilt = float.Parse(a[4], ci6); RmfDexTab.Remake(); log.AppendLine("DEXTAB " + RmfDexTab.Info); break; }
                    if (a.Length > 1 && a[1] == "open") { var me2 = RAPI.GetLocalPlayer(); var nb2 = Object.FindObjectsOfType<NoteBookUI>().FirstOrDefault(x => Traverse.Create(x).Field("player").GetValue<Network_Player>() == me2); if (nb2 != null) nb2.ToggleBookActivity(); wait = 1.5f; log.AppendLine("DEXTAB 수첩 " + (nb2 != null ? nb2.isDisplayed.ToString() : "없음")); break; }
                    var ci4 = System.Globalization.CultureInfo.InvariantCulture; if (a.Length > 3) RmfDexTab.TabColor = new Color(float.Parse(a[1], ci4), float.Parse(a[2], ci4), float.Parse(a[3], ci4), 1f); if (a.Length > 4) RmfDexTab.IconScale = float.Parse(a[4], ci4);
                    RmfDexTab.Remake(); log.AppendLine("DEXTAB " + RmfDexTab.Info); break;
                }
                case "camcomps":
                {
                    // 모든 카메라의 붙은 기능과 후처리 안티에일리어싱 설정
                    foreach (var c in Camera.allCameras)
                    {
                        log.AppendLine("CAM " + c.name + " 깊이=" + c.depth + " 켜짐=" + c.enabled + " 층=" + c.cullingMask + " = " + string.Join(",", c.GetComponents<Component>().Select(x => x.GetType().Name).ToArray()));
                        foreach (var comp in c.GetComponents<Component>())
                        {
                            var tp = comp.GetType(); if (tp.Name != "PostProcessLayer") continue;
                            var f = tp.GetField("antialiasingMode"); log.AppendLine("   PostProcessLayer AA=" + (f != null ? f.GetValue(comp) : "?"));
                        }
                    }
                    break;
                }
                case "ppaa":
                {
                    // ppaa [카메라|all] [off|0 FXAA|1 TAA] : 옛 후처리(PostProcessingBehaviour) 프로필의 안티에일리어싱·모션블러 확인/변경
                    foreach (var c in Camera.allCameras)
                    {
                        if (a.Length > 1 && a[1] != "all" && c.name != a[1]) continue;
                        foreach (var comp in c.GetComponents<Component>())
                        {
                            var tp = comp.GetType(); if (tp.Name != "PostProcessingBehaviour") continue;
                            var pf = tp.GetField("profile"); var prof = pf != null ? pf.GetValue(comp) as Object : null; if (prof == null) { log.AppendLine("PP " + c.name + " 프로필 없음"); continue; }
                            System.Func<object, string, object> gm = (o, n) => { var f = o.GetType().GetField(n); if (f != null) return f.GetValue(o); var p = o.GetType().GetProperty(n); return p != null ? p.GetValue(o, null) : null; };
                            var aaM = gm(prof, "antialiasing"); var enP = aaM.GetType().GetProperty("enabled"); var stP = aaM.GetType().GetProperty("settings");
                            object st = stP.GetValue(aaM, null); var mf = st.GetType().GetField("method");
                            if (a.Length > 2)
                            {
                                if (a[2] == "off") enP.SetValue(aaM, false, null);
                                else { enP.SetValue(aaM, true, null); mf.SetValue(st, System.Enum.ToObject(mf.FieldType, int.Parse(a[2]))); stP.SetValue(aaM, st, null); }
                                st = stP.GetValue(aaM, null);
                            }
                            var mb = gm(prof, "motionBlur"); var mbEn = mb != null ? mb.GetType().GetProperty("enabled").GetValue(mb, null) : "?";
                            log.AppendLine("PP " + c.name + " 프로필=" + prof.name + " id=" + prof.GetInstanceID() + " AA켜짐=" + enP.GetValue(aaM, null) + " 방식=" + mf.GetValue(st) + " 모션블러=" + mbEn);
                        }
                    }
                    break;
                }
                case "sprdump":
                {
                    // sprdump <이름 일부> : 게임 스프라이트를 찾아 이름·크기를 적고 PNG로 저장(RMF_shots/spr_*.png). UI Image에 쓰인 곳도 적음
                    string flt = a.Length > 1 ? a[1].ToLowerInvariant() : "arrow"; int saved = 0;
                    foreach (var im in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Image>())
                        if (im != null && im.sprite != null && (im.sprite.name.ToLowerInvariant().Contains(flt) || im.gameObject.name.ToLowerInvariant().Contains(flt)))
                        { var tr = im.transform; string path = tr.name; for (var p = tr.parent; p != null && path.Length < 160; p = p.parent) path = p.name + "/" + path; log.AppendLine("IMG " + path + " 스프라이트=" + im.sprite.name + " 색=" + im.color + " 크기=" + ((RectTransform)tr).rect.size); }
                    foreach (var sp in Resources.FindObjectsOfTypeAll<Sprite>())
                    {
                        if (sp == null || !sp.name.ToLowerInvariant().Contains(flt)) continue;
                        var tx = sp.texture; var r = sp.textureRect;
                        log.AppendLine("SPR " + sp.name + " 텍스처=" + (tx != null ? tx.name + " " + tx.width + "x" + tx.height : "-") + " 영역=" + r);
                        if (tx == null || saved >= 30) continue;
                        try
                        {
                            var rt = RenderTexture.GetTemporary(tx.width, tx.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var prev = RenderTexture.active;
                            Graphics.Blit(tx, rt); RenderTexture.active = rt;
                            var o = new Texture2D(Mathf.Max(1, (int)r.width), Mathf.Max(1, (int)r.height), TextureFormat.RGBA32, false); o.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0); o.Apply();
                            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath, "RMF_shots", "spr_" + saved + "_" + System.Text.RegularExpressions.Regex.Replace(sp.name, "[^A-Za-z0-9_]", "_") + ".png"), o.EncodeToPNG()); Object.Destroy(o); saved++;
                        }
                        catch (System.Exception ex) { log.AppendLine("  저장 실패 " + ex.Message); }
                    }
                    break;
                }
                case "frames":
                {
                    // frames N x y w h : 연속 N프레임 화면을 잘라 RMF_shots/fr_k.png로 저장(떨림 눈으로 확인)
                    int fn = int.Parse(a[1]); int fx = int.Parse(a[2]), fy = int.Parse(a[3]), fw = int.Parse(a[4]), fh = int.Parse(a[5]);
                    Main.instance.StartCoroutine(RmfBurst.Frames(fn, fx, fy, fw, fh)); wait = fn / 30f + 1.5f; break;
                }
                case "nbanim":
                {
                    // nbanim [i speed] : 수첩 위·아래 Animator 목록, i번 속도 바꾸기(0 = 멈춤)
                    var meP = RAPI.GetLocalPlayer(); var nbo = Object.FindObjectsOfType<NoteBookUI>().FirstOrDefault(x => Traverse.Create(x).Field("player").GetValue<Network_Player>() == meP); var lst = new List<Animator>();
                    if (nbo != null) { for (var p = nbo.transform; p != null; p = p.parent) { var an = p.GetComponent<Animator>(); if (an != null && !lst.Contains(an)) lst.Add(an); } foreach (var an in nbo.GetComponentsInChildren<Animator>(true)) if (!lst.Contains(an)) lst.Add(an); }
                    if (a.Length > 2) { int ai = int.Parse(a[1]); float spd = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); if (ai >= 0 && ai < lst.Count) lst[ai].speed = spd; }
                    for (int i = 0; i < lst.Count; i++) log.AppendLine("ANIM " + i + " " + lst[i].name + " 켜짐=" + lst[i].enabled + " 속도=" + lst[i].speed + " 갱신=" + lst[i].updateMode + " 컬링=" + lst[i].cullingMode + " 물리=" + lst[i].animatePhysics);
                    break;
                }
                case "camaa":
                {
                    // camaa <카메라이름> <0|1|2|3> : 그 카메라의 후처리 안티에일리어싱 바꾸기(0 없음,1 FXAA,2 SMAA,3 TAA)
                    foreach (var c in Camera.allCameras) if (c.name == a[1]) foreach (var comp in c.GetComponents<Component>()) { var tp = comp.GetType(); if (tp.Name != "PostProcessLayer") continue; var f = tp.GetField("antialiasingMode"); f.SetValue(comp, System.Enum.ToObject(f.FieldType, int.Parse(a[2]))); log.AppendLine("CAMAA " + c.name + " -> " + f.GetValue(comp)); }
                    break;
                }
                case "burst":
                    {
                        // burst N x0 x1 : 프레임마다 실제 화면을 읽어 좌우 이동(픽셀, 소수점) 측정 -> RMF_shots/burst.txt (x0,x1은 화면 폭 비율)
                        int bn = a.Length > 1 ? int.Parse(a[1]) : 40; float bx0 = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 0.01f, bx1 = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 0.13f;
                        Main.instance.StartCoroutine(RmfBurst.Run(bn, bx0, bx1)); wait = bn / 30f + 1.5f; break;
                    }
                case "cb":
                {
                    // cb [info|on|off|place x y w h|flip 0/1|tab n|sel id [탭]|scroll v|fav id|preview 0/1] : 요리 도감(수첩 화면) 점검
                    var ci8 = System.Globalization.CultureInfo.InvariantCulture; string op8 = a.Length > 1 ? a[1] : "info";
                    if (op8 == "on") RmfCookbook.Open(); else if (op8 == "off") RmfCookbook.Close();
                    else if (op8 == "place" && a.Length > 5) { RmfCookbook.PX = float.Parse(a[2], ci8); RmfCookbook.PY = float.Parse(a[3], ci8); RmfCookbook.PW = float.Parse(a[4], ci8); RmfCookbook.PH = float.Parse(a[5], ci8); RmfCookbook.Apply(); }
                    else if (op8 == "flip" && a.Length > 2) { RmfCookbook.FlipY = a[2] == "1"; RmfCookbook.Apply(); }
                    else if (op8 == "tab" && a.Length > 2) RmfCookbook.TabTo(int.Parse(a[2]));
                    else if (op8 == "sel" && a.Length > 2) RmfCookbook.Pick(a[2], a.Length > 3 ? int.Parse(a[3]) : (RmfCookbook.Tab > 2 ? 0 : RmfCookbook.Tab));
                    else if (op8 == "scroll" && a.Length > 2) RmfCookbook.ScrollTo(float.Parse(a[2], ci8));
                    else if (op8 == "fav" && a.Length > 2) RmfCookbook.ToggleFav(a[2]);
                    else if (op8 == "preview" && a.Length > 2) RmfCookbook.PreviewAll = a[2] == "1";
                    else if (op8 == "z" && a.Length > 2) { RmfCookbook.ZOff = float.Parse(a[2], ci8); RmfCookbook.Apply(); }
                    else if (op8 == "zt" && a.Length > 2) { RmfCookbook.ZAlways = a[2] == "1"; RmfCookbook.Apply(); }
                    else if (op8 == "jit") { if (a.Length > 2) RmfCookbook.LateFix = a[2] == "1"; RmfCookbook.JitDiff = 0; RmfCookbook.JitMax = 0f; RmfCookbook.JitFrames = 120; wait = 3f; log.AppendLine("JIT 시작 고침=" + RmfCookbook.LateFix); }
                    else if (op8 == "trace") { RmfCookbook.Tr.Length = 0; RmfCookbook.TrFrames = 90; wait = 2.5f; }
                    else if (op8 == "snap" && a.Length > 2) { RmfCookbook.SnapTol = float.Parse(a[2], ci8); log.AppendLine("SNAP " + RmfCookbook.SnapTol); }
                    else if (op8 == "stab") { if (a.Length > 2) { int sv; if (int.TryParse(a[2], out sv)) RmfCookbook.Stab = sv; } if (a.Length > 3) { float sr; if (float.TryParse(a[3], System.Globalization.NumberStyles.Float, ci8, out sr)) RmfCookbook.StabRate = sr; } RmfCookbook.Apply(); log.AppendLine("STAB " + RmfCookbook.Stab + " rate " + RmfCookbook.StabRate + " " + RmfCookbook.StabInfo); }
                    else if (op8 == "freeze" && a.Length > 2) { RmfCookbook.Freeze = a[2] == "1"; log.AppendLine("FREEZE " + RmfCookbook.Freeze); }
                    else if (op8 == "frzall" && a.Length > 2) { RmfCookbook.FrzAllLayers = a[2] == "1"; }
                    else if (op8 == "frzpp" && a.Length > 2) { RmfCookbook.FrzNoPP = a[2] == "0"; log.AppendLine("FRZ 후처리끔 " + RmfCookbook.FrzNoPP); }
                    else if (op8 == "frzinfo") { log.AppendLine("FRZ " + RmfCookbook.FrzInfo + " / " + RmfCookbook.FrzSave(ShotDir)); }
                    else if (op8 == "origin" && a.Length > 2) { RmfCookbook.OriginFix = a[2] == "1"; log.AppendLine("ORIGIN " + RmfCookbook.OriginFix); }
                    else if (op8 == "first" && a.Length > 2) { RmfCookbook.StabFirstCam = a[2] == "1"; log.AppendLine("FIRST " + RmfCookbook.StabFirstCam); }
                    else if (op8 == "cull" && a.Length > 2) { RmfCookbook.StabAtCull = a[2] == "1"; log.AppendLine("CULL " + RmfCookbook.StabAtCull); }
                            else if (op8 == "culltr") { RmfCookbook.CullTr.Length = 0; RmfCookbook.CullFrames = 90; wait = 2.5f; }
                            else if (op8 == "booktr") { RmfCookbook.BookTr.Length = 0; RmfCookbook.BookFrames = 60; wait = 2f; }
                    else if (op8 == "tracer") { System.IO.File.WriteAllText(System.IO.Path.Combine(ShotDir, "trace.txt"), RmfCookbook.Tr.ToString()); log.AppendLine("TRACE 저장"); }
                    else if (op8 == "jitr") log.AppendLine("JIT 남은=" + RmfCookbook.JitFrames + " 어긋난프레임=" + RmfCookbook.JitDiff + "/120 최대=" + RmfCookbook.JitMax.ToString("F2") + "px 고침=" + RmfCookbook.LateFix);
                    else if (op8 == "ov" && a.Length > 2) { RmfCookbook.Overlay = a[2] == "1"; RmfCookbook.Apply(); }
                    else if (op8 == "col" && a.Length > 2) RmfCookbook.ColMode = int.Parse(a[2]);
                    else if (op8 == "prog" && a.Length > 2) RmfCookbook.ProgOverride = float.Parse(a[2], ci8);
                    else if (op8 == "bookdump") { log.AppendLine(RmfCookbook.BookDump(ShotDir)); wait = 0.5f; break; }
                    else if (op8 == "uvmask") { log.AppendLine(RmfCookbook.UvMask(ShotDir)); wait = 0.5f; break; }
                    log.AppendLine(RmfCookbook.Dump()); wait = 0.5f; break;
                }
                case "luredome": Main.LureDome = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture); Patch_LegendLure.Reset(); log.AppendLine("LUREDOME " + Main.LureDome); break;
                case "luredebug": Main.LureDebug = int.Parse(a[1]); Patch_LegendLure.Reset(); log.AppendLine("LUREDEBUG " + a[1]); break;
                case "lurescale": { var ci2 = System.Globalization.CultureInfo.InvariantCulture; Main.LureScales = float.Parse(a[1], ci2); Main.LureScaleR = float.Parse(a[2], ci2); Main.LureKey = float.Parse(a[3], ci2); Patch_LegendLure.Reset(); log.AppendLine("LURESCALE " + a[1] + " " + a[2] + " " + a[3]); break; }
                case "lure": Patch_LegendLure.On = a[1] != "0"; RmfGlint.On = a[1] != "0"; if (a.Length > 2) RmfGlint.Size = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); log.AppendLine("LURE " + a[1] + " 반짝임크기 " + RmfGlint.Size); break;
                case "rodclean": Main.RodClean = a[1] != "0"; if (a.Length > 2) Main.RodSharpen = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture); if (a.Length > 3) Main.RodBump = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture); if (a.Length > 4) Main.RodProbeI = float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture); Main.RebuildDiamondRods(); log.AppendLine("RODCLEAN " + Main.RodClean + " " + Main.RodSharpen + " " + Main.RodBump); break;
                case "rodtint": Main.RodTint = int.Parse(a[1]); Main.RebuildDiamondRods(); log.AppendLine("RODTINT " + a[1]); break;
                case "rodspin": Main.RodModelSpin = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture); Main.RebuildDiamondRods(); log.AppendLine("RODSPIN " + a[1]); break;
                case "rodalign": Main.RodAlignGuides = a[1] == "1"; Main.RebuildDiamondRods(); log.AppendLine("RODALIGN " + a[1]); break;
                case "rodpose":
                {
                    // rodpose <아이템> <클립 이름 일부> <시간초> : 그 애니메이션 자세로 고정(사진용). 'off'면 원래대로
                    var pit = Main.V(a[1]); var pc = pit != null ? player.PlayerItemManager.useItemController.allConnections.FirstOrDefault(x => x.inventoryItem != null && x.inventoryItem.UniqueIndex == pit.UniqueIndex) : null;
                    var pan = pc != null && pc.obj != null ? pc.obj.GetComponentInChildren<Animator>(true) : null;
                    if (pan == null) { log.AppendLine("RODPOSE 없음"); break; }
                    if (a[2] == "off") { pan.enabled = true; log.AppendLine("RODPOSE 해제"); break; }
                    var clip = pan.runtimeAnimatorController.animationClips.FirstOrDefault(x => x.name.IndexOf(a[2], StringComparison.OrdinalIgnoreCase) >= 0);
                    if (clip == null) { log.AppendLine("RODPOSE 클립 없음"); break; }
                    pan.enabled = false; clip.SampleAnimation(pan.gameObject, float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture));
                    log.AppendLine("RODPOSE " + clip.name + " @" + a[3]);
                    break;
                }
                case "rodbake":
                {
                    var rbo = Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>().Where(x => x.sharedMesh != null && (x.sharedMesh.name == "RMF_DiamondRodMesh" || x.sharedMesh.name.StartsWith("Cylinder.039")) && x.gameObject.scene.IsValid()).ToList();
                    log.AppendLine("RODBAKE 개수=" + rbo.Count);
                    foreach (var sk in rbo)
                    {
                        if (a.Length > 1 && a[1] == "on") sk.enabled = true;
                        var bm = new Mesh(); sk.BakeMesh(bm); var bb = bm.bounds;
                        var cam = Camera.main;
                        log.AppendLine("RODBAKE " + sk.transform.root.name + "/" + sk.name + " 켜짐=" + sk.enabled + " 활성=" + sk.gameObject.activeInHierarchy + " 보임=" + sk.isVisible + " 층=" + LayerMask.LayerToName(sk.gameObject.layer) + " 구운경계(로컬)=" + bb.center.ToString("F2") + bb.size.ToString("F2") + " 위치=" + sk.transform.position.ToString("F2") + " 카메라=" + (cam != null ? cam.transform.position.ToString("F2") : "-") + " 뼈0=" + (sk.bones.Length > 0 && sk.bones[0] != null ? sk.bones[0].position.ToString("F2") : "-"));
                        var mt = sk.sharedMaterial; if (mt != null) log.AppendLine("  재질 " + mt.name + " 셰이더=" + mt.shader.name + " 큐=" + mt.renderQueue + " 모드=" + (mt.HasProperty("_Mode") ? mt.GetFloat("_Mode").ToString() : "-") + " 색=" + mt.color + " 질감=" + (mt.mainTexture != null ? mt.mainTexture.name + " " + mt.mainTexture.width : "-"));
                        Object.Destroy(bm);
                    }
                    break;
                }
                case "rodclips":
                {
                    // rodclips <아이템 이름> : 손에 든 낚싯대 애니메이션을 하나씩 샘플링해서 움직이는 부품(회전 5도 이상, 이동 1cm 이상)을 적음
                    var rit = Main.V(a.Length > 1 ? a[1] : "FishingRod_Metal");
                    var rc = rit != null ? player.PlayerItemManager.useItemController.allConnections.FirstOrDefault(x => x.inventoryItem != null && x.inventoryItem.UniqueIndex == rit.UniqueIndex) : null;
                    if (rc == null || rc.obj == null) { log.AppendLine("RODCLIPS 없음"); break; }
                    var anim = rc.obj.GetComponentInChildren<Animator>(true) ?? rc.obj.GetComponentInParent<Animator>();
                    if (anim == null || anim.runtimeAnimatorController == null) { log.AppendLine("RODCLIPS 애니메이터 없음"); break; }
                    var trs = anim.GetComponentsInChildren<Transform>(true);
                    var p0 = trs.Select(x => x.localPosition).ToArray(); var q0 = trs.Select(x => x.localRotation).ToArray();
                    log.AppendLine("RODCLIPS 애니메이터=" + anim.name + " 부품수=" + trs.Length);
                    foreach (var clip in anim.runtimeAnimatorController.animationClips.Distinct())
                    {
                        var mv = new Dictionary<string, string>();
                        for (float tt = 0; tt <= clip.length + 0.001f; tt += Mathf.Max(0.05f, clip.length / 20f))
                        {
                            clip.SampleAnimation(anim.gameObject, tt);
                            for (int i = 0; i < trs.Length; i++)
                            {
                                float ang = Quaternion.Angle(q0[i], trs[i].localRotation); float dd = (trs[i].localPosition - p0[i]).magnitude;
                                if (ang > 5f || dd > 0.01f) { string prev; mv.TryGetValue(trs[i].name, out prev); mv[trs[i].name] = "회전" + ang.ToString("F0") + " 이동" + (dd * 100).ToString("F0") + "cm"; }
                            }
                        }
                        for (int i = 0; i < trs.Length; i++) { trs[i].localPosition = p0[i]; trs[i].localRotation = q0[i]; }
                        log.AppendLine("CLIP " + clip.name + " 길이" + clip.length.ToString("F2") + " 움직임: " + (mv.Count == 0 ? "-" : string.Join(", ", mv.Select(kv => kv.Key + "(" + kv.Value + ")"))));
                    }
                    log.AppendLine("부품: " + string.Join(", ", trs.Select(x => x.name + (x.GetComponent<Renderer>() != null ? "*" : ""))));
                    break;
                }
                case "objcam":
                            {
                                // objcam 파일 이름일부 [거리] [높이] [옆으로 도] : 그 이름의 가장 가까운 물체를 찍음
                                var og = Object.FindObjectsOfType<Transform>().Where(x => x.name.IndexOf(a[2], StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(x => (x.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                                if (og == null) { log.AppendLine("OBJCAM 없음"); break; }
                                float od = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 1.2f;
                                float oh = a.Length > 4 ? float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture) : 0.6f;
                                float oy = a.Length > 5 ? float.Parse(a[5], System.Globalization.CultureInfo.InvariantCulture) : 0f;
                                Bounds obb = new Bounds(og.position, Vector3.zero); foreach (var r in og.GetComponentsInChildren<Renderer>()) if (r.enabled) obb.Encapsulate(r.bounds);
                                var odir = player.transform.position - obb.center; odir.y = 0; if (odir.sqrMagnitude < 0.01f) odir = Vector3.forward; odir = Quaternion.Euler(0, oy, 0) * odir.normalized;
                                var ogo = new GameObject("RMF_ObjCam"); var ocam = ogo.AddComponent<Camera>();
                                ocam.transform.position = obb.center + odir * od + Vector3.up * oh; ocam.transform.LookAt(obb.center);
                                ocam.fieldOfView = 45f; ocam.nearClipPlane = 0.02f; ocam.cullingMask = ~(1 << 5);
                                var ort = new RenderTexture(1280, 720, 24); ocam.targetTexture = ort; ocam.Render();
                                var oprev = RenderTexture.active; RenderTexture.active = ort;
                                var otx = new Texture2D(1280, 720, TextureFormat.RGB24, false); otx.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); otx.Apply();
                                RenderTexture.active = oprev; ocam.targetTexture = null;
                                System.IO.Directory.CreateDirectory(ShotDir);
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotDir, a[1] + ".png"), otx.EncodeToPNG());
                                Object.Destroy(otx); Object.Destroy(ort); Object.Destroy(ogo);
                                log.AppendLine("OBJCAM " + og.name + " 크기=" + obb.size.ToString("F2"));
                                break;
                            }
                        case "removeplaced":
                            {
                                // removeplaced <이름일부> : 점검용으로 놓은 모드 블록 거두기(아이템은 플레이어에게)
                                var rp2 = player.GetComponentInChildren<RemovePlaceables>(true); int rc2 = 0; var swR = System.Diagnostics.Stopwatch.StartNew();
                                foreach (var bk in Object.FindObjectsOfType<Block>().Where(b => b.hasBeenPlaced && b.buildableItem != null && b.buildableItem.UniqueName.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0).ToList())
                                { try { Traverse.Create(rp2).Method("PickupBlock", bk).GetValue(); rc2++; } catch (Exception re) { log.AppendLine("거두기 오류 " + re.Message); } }
                                log.AppendLine("REMOVED " + rc2 + " " + swR.Elapsed.TotalMilliseconds.ToString("F1") + "ms"); wait = 1f; break;
                            }
                        case "journal":
                            {
                                var ch = ComponentManager<CanvasHelper>.Value;
                                var nb = Object.FindObjectsOfType<NoteBookUI>().FirstOrDefault(x => Traverse.Create(x).Field("player").GetValue<Network_Player>() == player);
                                bool wantOpen = !(a.Length > 1 && a[1] == "close");
                                if (nb != null && nb.isDisplayed != wantOpen) nb.ToggleBookActivity();
                                log.AppendLine("JOURNAL 수첩=" + (nb != null) );
                                log.AppendLine("JOURNAL 메뉴=" + CanvasHelper.ActiveMenu); wait = 0.8f; break;
                            }
                        case "trapup": RmfTrap.ForceUp = a.Length < 2 || a[1] != "off"; log.AppendLine("TRAP 끌어올림=" + RmfTrap.ForceUp); break;
                        case "removetrap":
                            {
                                // removetrap : 점검용 통발을 모두 거둠(내용물은 플레이어에게) 
                                var rp = player.GetComponentInChildren<RemovePlaceables>(true);
                                int rn = 0;
                                foreach (var t in Object.FindObjectsOfType<RmfTrap>().ToList()) { var bk = t.GetComponent<Block>(); if (bk == null || rp == null) continue; try { Traverse.Create(rp).Method("PickupBlock", bk).GetValue(); rn++; } catch (Exception re) { log.AppendLine("TRAP 거두기 오류 " + re.Message); } }
                                log.AppendLine("TRAP 거둠 " + rn);
                                wait = 1f; break;
                            }
                        case "itemfind":
                            {
                                foreach (var it in ItemManager.GetAllItems().Where(x => x != null && x.UniqueName.IndexOf(a[1], StringComparison.OrdinalIgnoreCase) >= 0).Take(60))
                                    log.AppendLine("ITEM " + it.UniqueIndex + " " + it.UniqueName + " / " + it.settings_Inventory.DisplayName + " 쌓기=" + it.settings_Inventory.StackSize + (it.settings_buildable != null && it.settings_buildable.Placeable ? " 설치" : ""));
                                break;
                            }
                        case "mastery":
                            {
                                // mastery : 숙련도 효과 상태 / mastery set <요리> <횟수> / mastery pick <요리> [번] : 고르기 확률 시험
                                // mastery cook <요리> : 가장 가까운 빈 냄비(주서기 요리면 주서기)에서 내 숙련도로 고른 변형으로 '조리 끝'까지 실제 호출 / mastery give <요리> [개] : 명인 요리 받기
                                string op = a.Length > 1 ? a[1] : "info"; string mid = a.Length > 2 ? a[2] : null;
                                var baseR = mid == null ? null : Main.newRecipes.FirstOrDefault(x => x.Result != null && Dex.IdOf(x.Result) == mid);
                                if (op == "set" && mid != null && a.Length > 3) { int sn; if (int.TryParse(a[3], out sn) && Dex.Ensure()) { Dex.Cooked[mid] = sn; Dex.Save(); log.AppendLine("MASTERY " + mid + " 만든 횟수 = " + sn + " 단계 " + Dex.Stars(sn)); } }
                                else if (op == "pick" && baseR != null)
                                {
                                    int times = a.Length > 3 ? int.Parse(a[3]) : 1000; var cnt = new Dictionary<string, int>();
                                    for (int i = 0; i < times; i++) { var pr = Mastery.Pick(baseR); string k = pr.name + " t=" + pr.CookTime + " p=" + pr.Portions + " r=" + pr.Result.UniqueName; int c0; cnt.TryGetValue(k, out c0); cnt[k] = c0 + 1; }
                                    log.AppendLine("MASTERY pick " + mid + " 단계 " + Mastery.Level(baseR) + " 기본 t=" + baseR.CookTime + " p=" + baseR.Portions);
                                    foreach (var kv in cnt) log.AppendLine("  " + kv.Key + " : " + kv.Value);
                                }
                                else if (op == "cook" && baseR != null)
                                {
                                    var pot = Object.FindObjectsOfType<CookingTable>().Where(x => x.cookingType == baseR.RecipeType).OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                                    if (pot == null) { log.AppendLine("MASTERY 조리대 없음"); break; }
                                    var tr = Traverse.Create(pot);
                                    if (tr.Field("currentRecipe").GetValue<SO_CookingTable_Recipe>() != null) { log.AppendLine("MASTERY 조리대가 비어 있지 않아 건너뜀"); break; }
                                    var pr = Mastery.Pick(baseR); int before; Dex.Cooked.TryGetValue(mid, out before);
                                    Mastery.MarkPressed(pot); Mastery.OnStarted(pot);
                                    tr.Field("currentRecipe").SetValue(pr);
                                    try { tr.Method("FinishCooking").GetValue(); } catch (Exception ce) { log.AppendLine("MASTERY 호출 오류 " + ce.Message); }
                                    uint portions = tr.Field("finishedPortions").GetValue<uint>();
                                    tr.Field("finishedPortions").SetValue(0u); tr.Field("currentRecipe").SetValue(null);
                                    try { tr.Field("finishedModel").GetValue<GameObject>().SetActive(false); tr.Field("gooModel").GetValue<GameObject>().SetActive(false); } catch { }
                                    int after; Dex.Cooked.TryGetValue(mid, out after);
                                    log.AppendLine("MASTERY cook " + mid + " 고른 " + pr.name + " #" + pr.RecipeIndex + " 시간 " + pr.CookTime + "(기본 " + baseR.CookTime + ") 인분 " + portions + " 결과 " + pr.Result.UniqueName + " 만든 횟수 " + before + " -> " + after);
                                    wait = 1f;
                                }
                                else if (op == "give" && mid != null)
                                {
                                    Item_Base mi; int gn = a.Length > 3 ? int.Parse(a[3]) : 1;
                                    if (Mastery.MasterItems.TryGetValue(mid, out mi) && mi != null) { player.Inventory.AddItem(mi.UniqueName, gn); var cs = mi.settings_consumeable; log.AppendLine("MASTERY give " + mi.UniqueName + " x" + gn + " 이름 " + mi.settings_Inventory.DisplayName + " 배고픔 " + cs.HungerYield + "+" + cs.BonusHungerYield + " 목마름 " + cs.ThirstYield + "+" + cs.BonusThirstYield); }
                                    else log.AppendLine("MASTERY 명인 요리 없음: " + mid);
                                }
                                else if (op == "list")
                                {
                                    foreach (var r in Mastery.Variants) log.AppendLine("  " + r.name + " #" + r.RecipeIndex + " t=" + r.CookTime + " p=" + r.Portions + " r=" + (r.Result != null ? r.Result.UniqueName : "-"));
                                }
                                log.AppendLine(Mastery.Info());
                                break;
                            }
                        case "cooktest":
                            {
                                // cooktest <요리> : 가장 가까운 빈 냄비에서 '조리 끝' 함수만 실제로 불러 도감 '만든 횟수'가 오르는지 확인. 끝나면 냄비를 비움
                                var pot = Object.FindObjectsOfType<CookingTable>().Where(x => x.cookingType == CookingRecipeType.CookingPot).OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                                var want = Main.V("RMF_" + a[1]);
                                var rc = want == null ? null : Main.newRecipes.FirstOrDefault(x => x.Result == want) ?? Resources.FindObjectsOfTypeAll<SO_CookingTable_Recipe>().FirstOrDefault(x => x.Result == want);
                                if (pot == null || rc == null) { log.AppendLine("COOKTEST 냄비 또는 레시피 없음"); break; }
                                var tr = Traverse.Create(pot);
                                if (tr.Field("currentRecipe").GetValue<SO_CookingTable_Recipe>() != null) { log.AppendLine("COOKTEST 냄비가 비어 있지 않아 건너뜀"); break; }
                                int before; Dex.Cooked.TryGetValue(a[1], out before);
                                tr.Field("currentRecipe").SetValue(rc);
                                try { tr.Method("FinishCooking").GetValue(); } catch (Exception ce) { log.AppendLine("COOKTEST 호출 오류 " + ce.Message); }
                                tr.Field("finishedPortions").SetValue(0u); tr.Field("currentRecipe").SetValue(null);
                                try { tr.Field("finishedModel").GetValue<GameObject>().SetActive(false); tr.Field("gooModel").GetValue<GameObject>().SetActive(false); } catch { }
                                int after; Dex.Cooked.TryGetValue(a[1], out after);
                                log.AppendLine("COOKTEST " + a[1] + " 만든 횟수 " + before + " -> " + after);
                                wait = 1f; break;
                            }
                        case "consume":
                            {
                                // consume <아이템> : 실제 먹기 함수로 먹기(점검용, 가방에서 빼지 않음)
                                var ci2 = Main.V(a[1]) ?? Main.V("RMF_" + a[1]);
                                if (ci2 != null) { player.Stats.Consume(ci2); log.AppendLine("먹음 " + ci2.UniqueName); }
                                break;
                            }
                        case "rewild": Models.Rewild(); log.AppendLine("rewild"); break;
                        case "retrywild": Models.RetryWild(); log.AppendLine("pendingWild=" + Models.PendingWild.Count); break;
                        case "plantnear":
                            {
                                // plantnear <아이템> [개수] : 가까운 밭에 바로 심기 (방장만)
                                var me = RAPI.GetLocalPlayer(); var pm = me.PlantManager;
                                string pf = a.Length > 3 ? a[3] : "";
                                var plots = PlantManager.allCropplots.Where(c => c != null && c.name.IndexOf(pf, StringComparison.OrdinalIgnoreCase) >= 0).OrderBy(c => (c.transform.position - me.transform.position).sqrMagnitude).ToList();
                                var iv = Main.V(a.Length > 1 ? a[1] : "Chili") ?? Main.V("RMF_" + (a.Length > 1 ? a[1] : ""));
                                var pl = (iv != null ? Main.ActiveCrops().Where(c => c.seed.UniqueIndex == iv.UniqueIndex).Select(c => c.plant).FirstOrDefault() : null) ?? pm.GetPlantByIndex(iv != null ? iv.UniqueIndex : -1);
                                int want = a.Length > 2 ? int.Parse(a[2]) : 1, done = 0;
                                if (pl == null) { log.AppendLine("작물 없음: " + (iv != null ? iv.UniqueName : a[1])); break; }
                                foreach (var cp in plots)
                                {
                                    if (done >= want) break;
                                    if (!cp.AcceptsPlantType(pl.item)) { log.AppendLine("밭 " + cp.name + " 안 받음 (" + string.Join(",", cp.acceptableItemTypes.Select(x => x.UniqueName).ToArray()) + ")"); continue; }
                                    while (done < want && !cp.IsFull)
                                    {
                                        if (pm.PlantSeed(cp, pl, SaveAndLoad.GetUniqueObjectIndex(), true)) done++; else break;
                                    }
                                    log.AppendLine("밭 " + cp.name + " 거리 " + (cp.transform.position - me.transform.position).magnitude.ToString("0.0") + "m");
                                }
                                log.AppendLine("심음 " + done + "개 (" + pl.name + ")");
                                break;
                            }
                        case "plotcam":
                            {
                                // plotcam 파일이름 [거리] [높이] [작물이름 일부] : 그 작물이 심긴 밭을 따로 찍음
                                string want = a.Length > 4 ? a[4] : "RMF_";
                                var cp = PlantManager.allCropplots.Where(c => c != null && c.plantationSlots.Any(s => s != null && s.plant != null && (want == "sparkle" ? s.plant.transform.Find("RMF_Sparkle") != null : s.plant.name.IndexOf(want, StringComparison.OrdinalIgnoreCase) >= 0))).OrderBy(c => (c.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                                if (cp == null) { log.AppendLine("그 작물이 심긴 밭 없음"); break; }
                                var cen = Vector3.zero; int cn = 0; foreach (var s in cp.plantationSlots) if (s != null) { cen += s.transform.position; cn++; } cen /= Mathf.Max(1, cn);
                                float pd = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 1.6f;
                                float ph = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 1.0f;
                                var fw = cp.transform.forward; fw.y = 0; if (fw.sqrMagnitude < 0.01f) fw = Vector3.forward; fw.Normalize();
                                var pgo = new GameObject("RMF_PlotCam"); var pcam = pgo.AddComponent<Camera>();
                                pcam.transform.position = cen + fw * pd + Vector3.up * ph; pcam.transform.LookAt(cen + Vector3.up * 0.2f);
                                pcam.fieldOfView = 45f; pcam.nearClipPlane = 0.02f; pcam.cullingMask = ~(1 << 5);
                                var prt = new RenderTexture(1280, 720, 24); pcam.targetTexture = prt; pcam.Render();
                                var pprev = RenderTexture.active; RenderTexture.active = prt;
                                var ptx = new Texture2D(1280, 720, TextureFormat.RGB24, false); ptx.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); ptx.Apply();
                                RenderTexture.active = pprev; pcam.targetTexture = null;
                                System.IO.Directory.CreateDirectory(ShotDir);
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotDir, a[1] + ".png"), ptx.EncodeToPNG());
                                Object.Destroy(ptx); Object.Destroy(prt); Object.Destroy(pgo);
                                log.AppendLine("PLOTCAM " + cp.name + " 칸 " + cn + " : " + string.Join(", ", cp.plantationSlots.Where(s => s != null && s.plant != null).Select(s => s.plant.name + (s.plant.transform.Find("RMF_Wild") != null ? "(모양 바꿈)" : "")).ToArray()));
                                break;
                            }
                        case "clearplant":
                            {
                                // clearplant <작물이름 일부> : 시험으로 심은 작물을 수확물 없이 치움
                                string cq = a.Length > 1 ? a[1] : "RMF_"; int cl = 0; bool give = a.Length > 2 && a[2] == "give";
                                foreach (var cp in PlantManager.allCropplots.ToArray()) if (cp != null) foreach (var ps in cp.plantationSlots.ToArray())
                                    if (ps != null && ps.plant != null && ps.plant.name.IndexOf(cq, StringComparison.OrdinalIgnoreCase) >= 0 && (!give || ps.plant.FullyGrown()))
                                    {
                                        if (give) log.AppendLine("수확 " + ps.plant.name + " #" + ps.plant.pickupComponent.networkID.ObjectIndex + " [" + string.Join(", ", ps.plant.pickupComponent.yieldHandler.Yield.Select(c => c.item.UniqueName + " x" + c.amount).ToArray()) + "]");
                                        player.PlantManager.Harvest(ps.plant, give); cl++;
                                    }
                                log.AppendLine("치움 " + cl + "개"); break;
                            }
                        case "wstage":
                            {
                                // wstage <작물이름 일부> [자람비율 0~1] [water] : 물 여러 번 시험. 자란 정도를 옮기고(선택) 물을 준 뒤 상태 출력
                                if (a.Length > 3 && a[1] == "need") { int nn = int.Parse(a[3]); if (nn <= 0) Patch_WaterStages.Need.Remove(a[2]); else Patch_WaterStages.Need[a[2]] = nn; log.AppendLine("WNEED " + string.Join(",", Patch_WaterStages.Need.Select(kv => kv.Key + "=" + kv.Value).ToArray())); break; }
                                string wq = a.Length > 1 ? a[1] : "Plant_";
                                foreach (var cp in PlantManager.allCropplots) if (cp != null) foreach (var ps in cp.plantationSlots)
                                    if (ps != null && ps.plant != null && ps.plant.name.IndexOf(wq, StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        float tot = ps.plant.growTime * 60f;
                                        if (a.Length > 2 && a[2] != "-") ps.plant.SetGrowTimer(tot * float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture));
                                        if (a.Length > 3 && a[3] == "water" && !ps.hasWater) ps.AddWater();
                                        int nd; Patch_WaterStages.Need.TryGetValue(ps.plant.item != null ? ps.plant.item.UniqueName : "", out nd);
                                        log.AppendLine("WSTAGE " + ps.plant.name + " 아이템=" + (ps.plant.item != null ? ps.plant.item.UniqueName : "-") + " 필요=" + nd + " 자람=" + (ps.plant.GetGrowTimer() / tot).ToString("0.000") + " (" + ps.plant.GetGrowTimer().ToString("0.0") + "/" + tot.ToString("0") + "초) 물=" + ps.hasWater + " 다자람=" + ps.plant.FullyGrown() + " 말림누적=" + Patch_WaterStages.Dried + " farm08=" + Main.Farm08);
                                    }
                                break;
                            }
                        case "growall":
                            foreach (var cp in PlantManager.allCropplots) foreach (var ps in cp.plantationSlots) if (ps != null && ps.plant != null) { ps.AddWater(); ps.plant.SetGrowTimer(float.MaxValue); }
                            log.AppendLine("growall"); break;
                        case "langcheck":
                            {
                                // langcheck : 모드 아이템의 영어 이름·설명에 한글이 남았는지, 지금 언어로 보이는 아이템 이름·설명에 한글이 있는지
                                var hg = new System.Text.RegularExpressions.Regex("[\uAC00-\uD7A3]"); int bad = 0, shown = 0;
                                foreach (var kv in Main.Names) { var n = kv.Value; if (hg.IsMatch(n[1] ?? "") || hg.IsMatch(n[3] ?? "")) { bad++; if (bad <= 40) log.AppendLine("KO_IN_EN " + kv.Key.UniqueName + " | " + n[1] + " | " + n[3]); } }
                                if (!Main.IsKorean) foreach (var it in ItemManager.GetAllItems()) { if (it == null) continue; var s1 = it.settings_Inventory.DisplayName ?? ""; var s2 = it.settings_Inventory.Description ?? ""; if (hg.IsMatch(s1) || hg.IsMatch(s2)) { shown++; if (shown <= 40) log.AppendLine("KO_SHOWN " + it.UniqueName + " | " + s1 + " | " + s2); } }
                                log.Append(RmfCookbook.FitReport());
        log.AppendLine("LANGCHECK 이름 " + Main.Names.Count + " 영어칸한글 " + bad + " 보이는한글 " + shown + " ko=" + Main.IsKorean); break;
                            }
                        case "lang":
                            {
                                // lang [언어 코드] : 시험용 게임 언어 바꾸기(de, ru, zh-CN, en, ko). 인자 없으면 지금 언어만 알려 줌
                                if (a.Length > 1) { try { LocalizationManager.CurrentLanguageCode = a[1]; } catch (Exception e) { log.AppendLine("LANG 실패 " + e.Message); } }
                                log.AppendLine("LANG " + LocalizationManager.CurrentLanguage + " " + LocalizationManager.CurrentLanguageCode + " ko=" + Main.IsKorean); break;
                            }
                        case "craftcat":
                        {
                            // craftcat <분류> : 열린 제작 창을 그 분류로(점검 사진용)
                            var cm = Resources.FindObjectsOfTypeAll<CraftingMenu>().FirstOrDefault(x => x != null && x.gameObject.scene.IsValid());
                            if (cm == null) { log.AppendLine("CRAFT 제작 창 없음"); break; }
                            var cat = (CraftingCategory)Enum.Parse(typeof(CraftingCategory), a.Length > 1 ? a[1] : "Other");
                            cm.SelectCraftingCategory(cat); log.AppendLine("CRAFT 분류 " + cat + " 켜짐=" + cm.gameObject.activeInHierarchy);
                            wait = 0.5f; break;
                        }                        case "recipeinfo":
                        {
                            // recipeinfo [이름...] : 제작 분류·하위 분류·순서. 이름 없으면 Other·Tools 분류 전체를 하위 분류별로
                            System.Func<Item_Base, string> rinf = it => { var tr = Traverse.Create(it.settings_recipe); return it.UniqueName + " 분류=" + it.settings_recipe.CraftingCategory + " 순서=" + it.settings_recipe.categoryOrder + " 하위=" + tr.Field("subCategory").GetValue<string>() + " 하위순서=" + tr.Field("subCatergoryOrder").GetValue<int>() + " 이름=" + it.settings_Inventory.DisplayName + " 처음부터=" + it.settings_recipe.LearnedFromBeginning + " 배움=" + it.settings_recipe.Learned + RmfTrapUi.RinfResearch(it) + " 재료=" + (it.settings_recipe.NewCost == null ? "-" : string.Join(",", it.settings_recipe.NewCost.Select(c => (c.items != null && c.items.Length > 0 && c.items[0] != null ? c.items[0].UniqueName : "?") + "x" + c.amount).ToArray())); };
                            if (a.Length > 1) { for (int ri = 1; ri < a.Length; ri++) { var it = Main.V(a[ri]); log.AppendLine(it == null ? "RINFO 없음 " + a[ri] : "RINFO " + rinf(it)); } }
                            else foreach (var it in ItemManager.GetAllItems().Where(x => x != null && x.settings_recipe != null && (x.settings_recipe.CraftingCategory == CraftingCategory.Other || x.settings_recipe.CraftingCategory == CraftingCategory.Tools)).OrderBy(x => x.settings_recipe.CraftingCategory.ToString()).ThenBy(x => x.settings_recipe.categoryOrder)) log.AppendLine("RINFO " + rinf(it));
                            break;
                        }
                        case "plantlist":
                        {
                            // plantlist : 월드의 모든 밭에 심긴 작물을 이름별로 셈 (다른 모드 작물 확인용)
                            var pcnt = new Dictionary<string, int[]>();
                            foreach (var cp in PlantManager.allCropplots.Where(c => c != null))
                                foreach (var ps in cp.plantationSlots)
                                    if (ps != null && ps.plant != null)
                                    {
                                        string pk = ps.plant.name.Replace("(Clone)", "") + " [" + (ps.plant.item != null ? ps.plant.item.UniqueName : "-") + "]";
                                        int[] pv; if (!pcnt.TryGetValue(pk, out pv)) pcnt[pk] = pv = new int[2];
                                        pv[0]++; if (ps.plant.FullyGrown()) pv[1]++;
                                    }
                            log.AppendLine("PLANTLIST 밭 " + PlantManager.allCropplots.Count(c => c != null) + "개");
                            foreach (var kv in pcnt.OrderBy(k => k.Key)) log.AppendLine("PLANT " + kv.Key + " x" + kv.Value[0] + " 다자람=" + kv.Value[1]);
                            break;
                        }
                        case "cropinfo":
                            {
                                var me = RAPI.GetLocalPlayer();
                                foreach (var ic in Main.islandCrops)
                                {
                                    var con = me.PlayerItemManager.useItemController.allConnections.FirstOrDefault(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == ic.seed.UniqueIndex);
                                    var pcx = con != null && con.obj != null ? con.obj.GetComponent<PlantComponent>() : null;
                                    var pp = pcx != null ? Traverse.Create(pcx).Field("plantPrefab").GetValue<Plant>() : null;
                                    log.AppendLine("HELD " + ic.seed.UniqueName + " 손모양=" + (con != null && con.obj != null) + " 심기=" + (pcx != null) + " 작물=" + (pp != null ? pp.name : "-"));
                                }
                                foreach (var g in PlantManager.allCropplots.Where(c => c != null).GroupBy(c => c.name))
                                    log.AppendLine("PLOT " + g.Key + " x" + g.Count() + " 가장 가까운 " + g.Min(c => (c.transform.position - me.transform.position).magnitude).ToString("0.0") + "m 받는것=" + string.Join(",", g.First().acceptableItemTypes.Take(14).Select(x => x.UniqueName).ToArray()));
                                foreach (var cp in PlantManager.allCropplots.Where(c => c != null).OrderBy(c => (c.transform.position - me.transform.position).sqrMagnitude).Take(3))
                                    foreach (var ps in cp.plantationSlots)
                                        if (ps != null && ps.plant != null)
                                        {
                                            var y = ps.plant.pickupComponent != null && ps.plant.pickupComponent.yieldHandler != null ? string.Join(", ", ps.plant.pickupComponent.yieldHandler.Yield.Select(c => c.item.UniqueName + " x" + c.amount).ToArray()) : "-";
                                            bool sc; var mc = ps.plant.pickupComponent != null && ps.plant.pickupComponent.yieldHandler != null && ps.plant.pickupComponent.yieldHandler.Yield.Count > 0 ? Harvest08.Main(ps.plant.pickupComponent.yieldHandler.Yield, ps.plant, out sc) : null;
                                            log.AppendLine("CROP " + ps.plant.name + " #" + ps.plant.pickupComponent.networkID.ObjectIndex + " 다자람=" + ps.plant.FullyGrown() + " 물=" + ps.hasWater + " 수확=[" + y + "] 풍작판정=" + Harvest08.Roll(ps.plant, mc != null && mc.item.UniqueIndex != ps.plant.item.UniqueIndex));
                                        }
                                break;
                            }
                        case "harvestnear":
                            {
                                var me = RAPI.GetLocalPlayer(); int hn = 0; string hq = a.Length > 1 ? a[1] : null;
                                // harvestnear [작물이름 일부] : 이름을 주면 모든 밭에서 그 작물만 수확(수확 전후 가방 개수 기록)
                                var hplots = hq == null ? PlantManager.allCropplots.Where(c => c != null).OrderBy(c => (c.transform.position - me.transform.position).sqrMagnitude).Take(3) : PlantManager.allCropplots.Where(c => c != null);
                                foreach (var cp in hplots.ToList())
                                    foreach (var ps in cp.plantationSlots.ToArray())
                                        if (ps != null && ps.plant != null && ps.plant.FullyGrown() && (hq == null || ps.plant.name.IndexOf(hq, StringComparison.OrdinalIgnoreCase) >= 0))
                                        {
                                            var it0 = ps.plant.item; string pnm = ps.plant.name; int b0 = it0 != null ? me.Inventory.GetItemCount(it0) : 0; bool sp = ps.plant.transform.Find("RMF_Sparkle") != null;
                                            me.PlantManager.Harvest(ps.plant, true); hn++;
                                            log.AppendLine("HARVEST " + pnm + " 반짝임=" + sp + " " + (it0 != null ? it0.UniqueName + " " + b0 + "->" + me.Inventory.GetItemCount(it0) : ""));
                                        }
                                log.AppendLine("수확 " + hn + "개"); break;
                            }
                        case "simharvest":
                            {
                                // simharvest <작물이름> <횟수> : 가상 objectIndex로 풍작 비율 확인
                                var pl = Resources.FindObjectsOfTypeAll<Plant>().FirstOrDefault(x => x.name == (a.Length > 1 ? a[1] : "Plant_Beet"));
                                int nsim = a.Length > 2 ? int.Parse(a[2]) : 10000; var cnt = new int[3];
                                if (pl == null) { log.AppendLine("없음"); break; }
                                var yh = pl.GetComponentInChildren<YieldHandler>(true); bool sc2 = false;
                                if (yh != null && yh.yieldAsset != null) Harvest08.Main(yh.yieldAsset.yieldAssets, pl, out sc2);
                                for (int i = 0; i < nsim; i++) cnt[Harvest08.Roll((uint)(100000 + i * 7), pl.item, sc2)]++;
                                log.AppendLine(pl.name + " 씨앗작물=" + sc2 + " 보통 " + cnt[0] + " 풍작 " + cnt[1] + " 대풍작 " + cnt[2] + " / " + nsim);
                                break;
                            }
                        case "plants":
                            {
                                if (a.Length > 1 && a[1] == "all")
                                {
                                    // 0.7.35: 모든 원래 게임 작물의 수확 구조 기록 (농사 확장 설계용)
                                    foreach (var pl in Resources.FindObjectsOfTypeAll<Plant>().GroupBy(x => x.name).Select(g => g.First()))
                                    {
                                        var yh = pl.GetComponentInChildren<YieldHandler>(true);
                                        var ys = yh != null && yh.yieldAsset != null ? string.Join(", ", yh.yieldAsset.yieldAssets.Where(x => x != null && x.item != null).Select(x => x.item.UniqueName + " x" + x.amount).ToArray()) : "-";
                                        var drops = new List<string>();
                                        foreach (var pi in pl.GetComponentsInChildren<PickupItem>(true))
                                        {
                                            if (pi.dropper == null) continue;
                                            var so = Traverse.Create(pi.dropper).Field("randomDropperAsset").GetValue<SO_RandomDropper>();
                                            var iv = Traverse.Create(pi.dropper).Field("amountOfItems").GetValue<Interval_Int>();
                                            var items = so != null && so.randomizer != null && so.randomizer.items != null ? string.Join("/", so.randomizer.items.Select(r => (r.obj != null ? r.obj.name : "빈칸") + ":" + r.weight).ToArray()) : "-";
                                            drops.Add("drop(" + (iv != null ? iv.minValue + "~" + iv.maxValue : "?") + ")[" + items + "]");
                                        }
                                        log.AppendLine("PLANT " + pl.name + " | item=" + (pl.item != null ? pl.item.UniqueName : "-") + " | grow=" + pl.growTime + "분 | yield=[" + ys + "] | " + string.Join(" ", drops.ToArray()));
                                    }
                                    break;
                                }
                                foreach (var pn in new[] { "Plant_Beet", "Plant_Potato" })
                                {
                                    var pl = Main.GetPrefabByName<Plant>(pn);
                                    if (pl == null) { log.AppendLine(pn + " 없음"); continue; }
                                    var yh = pl.GetComponentInChildren<YieldHandler>(true);
                                    var ys = yh != null && yh.yieldAsset != null ? string.Join(", ", yh.yieldAsset.yieldAssets.Where(x => x != null && x.item != null).Select(x => x.item.UniqueName + " x" + x.amount).ToArray()) : "(없음)";
                                    var pis = pl.GetComponentsInChildren<PickupItem>(true);
                                    log.AppendLine(pn + ": item=" + (pl.item != null ? pl.item.UniqueName : "-") + " growTime=" + pl.growTime + " yield=[" + ys + "] dropper=" + string.Join(",", pis.Select(p => p.dropper != null ? p.dropper.name : "null").ToArray())
                                        + " renderers=" + string.Join(",", pl.GetComponentsInChildren<Renderer>(true).Select(r => r.name + (r.enabled ? "" : "(off)")).ToArray()));
                                }
                                foreach (var cr in Main.crops)
                                {
                                    var yh = cr.plant.GetComponentInChildren<YieldHandler>(true);
                                    log.AppendLine(cr.plant.name + ": yield=[" + (yh != null && yh.yieldAsset != null ? string.Join(", ", yh.yieldAsset.yieldAssets.Select(x => x.item.UniqueName + " x" + x.amount).ToArray()) : "-") + "]");
                                }
                                log.AppendLine("template: " + CustomCrop.TemplateYieldInfo);
                                break;
                            }
                        case "dump":
                            log.AppendLine(Main.CmdDump(a.Skip(1).ToArray()));
                            try { log.AppendLine(System.IO.File.ReadAllText(System.IO.Path.Combine(Application.persistentDataPath, "RMF_dump", "dump.txt"))); } catch { }
                            break;
                        case "savequit":
                            {
                                // 0.7.35 개발용: 저장하고, 다음 실행 때 이 월드를 자동으로 불러오게 표시한 뒤 게임 끄기
                                ComponentManager<SaveAndLoad>.Value.SaveGame(false);
                                System.IO.File.WriteAllText(System.IO.Path.Combine(Main.DevDir, "autoload.txt"), SaveAndLoad.CurrentGameFileName ?? "");
                                log.AppendLine("저장함, 자동 불러오기 " + SaveAndLoad.CurrentGameFileName);
                                StartCoroutine(QuitSoon());
                                break;
                            }
                        case "fitcheck":
                            {
                                // 0.7.35: 석쇠 위 모델을 숫자로 재기. 같은 칸의 원래 생선(작은 것 고등어, 큰 것 메기)과 비교
                                // 출력: 아래틈(+뜸/-뚫림, cm), 가운데 어긋남(cm), 긴 변(cm, 원래 대비 배), 석쇠 밖으로 나간 길이(cm)
                                System.Func<GameObject, Bounds?> wb = go => { Bounds b = new Bounds(); bool any = false; foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (!r.enabled || r is ParticleSystemRenderer) continue; if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); } return any ? (Bounds?)b : null; };
                                var nearSlot = Object.FindObjectsOfType<CookingSlot>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                                foreach (var st in new[] { nearSlot != null ? nearSlot.GetComponentInParent<Block_CookingStand>() : null }.Where(x => x != null))
                                {
                                    Bounds? grate = null; foreach (var r in st.GetComponentsInChildren<MeshRenderer>()) { if (!r.enabled || r.GetComponentInParent<CookingSlot>() != null) continue; if (grate == null) grate = r.bounds; else { var g0 = grate.Value; g0.Encapsulate(r.bounds); grate = g0; } }
                                    log.AppendLine("FIT 석쇠 " + st.name + " 칸 " + st.cookingSlots.Length);
                                    for (int si = 0; si < st.cookingSlots.Length; si++)
                                    {
                                        var conns = Traverse.Create(st.cookingSlots[si]).Field("itemConnections").GetValue<List<CookItemConnection>>(); if (conns == null) continue;
                                        foreach (var cc in conns)
                                        {
                                            foreach (var go in new[] { cc.rawItem, cc.cookedItem })
                                            {
                                                if (go == null || !go.activeInHierarchy) continue;
                                                var mb = wb(go); if (mb == null) continue; var m = mb.Value;
                                                bool big = cc.cookableItem != null && cc.cookableItem.settings_cookable.CookingSlotsRequired > 1;
                                                var refItem = Main.V(big ? "Raw_Catfish" : "Raw_Mackerel");
                                                var rc = conns.FirstOrDefault(x => x.cookableItem == refItem);
                                                Bounds? rb = null;
                                                if (rc != null && rc.rawItem != null && rc.rawItem != go) { bool was = rc.rawItem.activeSelf; rc.rawItem.SetActive(true); rb = wb(rc.rawItem); rc.rawItem.SetActive(was); }
                                                var sb2 = new System.Text.StringBuilder("FIT 칸" + si + " " + go.name + ":");
                                                float len = Mathf.Max(m.size.x, m.size.z) * 100f;
                                                if (rb != null) { var r0 = rb.Value; float rlen = Mathf.Max(r0.size.x, r0.size.z) * 100f;
                                                    sb2.Append(" 아래틈 " + ((m.min.y - r0.min.y) * 100f).ToString("F1") + "cm");
                                                    sb2.Append(" 가운데어긋남 " + (Vector2.Distance(new Vector2(m.center.x, m.center.z), new Vector2(r0.center.x, r0.center.z)) * 100f).ToString("F1") + "cm");
                                                    sb2.Append(" 긴변 " + len.ToString("F1") + "cm(원래 " + rlen.ToString("F1") + ", " + (len / Mathf.Max(0.1f, rlen)).ToString("F2") + "배)"); }
                                                else sb2.Append(" 긴변 " + len.ToString("F1") + "cm (비교 생선 없음)");
                                                sb2.Append(" 높이 " + (m.size.y * 100f).ToString("F1") + "cm"); sb2.Append(" 칸면기준 " + ((m.min.y - st.cookingSlots[si].transform.position.y) * 100f).ToString("F1") + "cm");
                                                if (grate != null) { var g = grate.Value; float ov = Mathf.Max(0f, g.min.x - m.min.x) + Mathf.Max(0f, m.max.x - g.max.x) + Mathf.Max(0f, g.min.z - m.min.z) + Mathf.Max(0f, m.max.z - g.max.z); sb2.Append(" 밖으로 " + (ov * 100f).ToString("F1") + "cm"); }
                                                try
                                                {
                                                    // 0.7.35: 바닥 칸별 높이(왼/가운데/오른, 앞/뒤: 지금 카메라 기준)와 무게중심 어긋남
                                                    var camT = Camera.main != null ? Camera.main.transform : player.transform;
                                                    var rgt = Vector3.ProjectOnPlane(camT.right, Vector3.up).normalized; var fwd = Vector3.ProjectOnPlane(camT.forward, Vector3.up).normalized;
                                                    var ctr = rb != null ? rb.Value.center : st.cookingSlots[si].transform.position;
                                                    float baseY = rb != null ? rb.Value.min.y : st.cookingSlots[si].transform.position.y;
                                                    var pts = new List<Vector3>();
                                                    foreach (var mf2 in go.GetComponentsInChildren<MeshFilter>()) { try { if (mf2.sharedMesh == null) continue; var rr = mf2.GetComponent<Renderer>(); if (rr == null || !rr.enabled) continue; foreach (var v in mf2.sharedMesh.vertices) pts.Add(mf2.transform.TransformPoint(v)); } catch { } }
                                                    if (pts.Count > 0)
                                                    {
                                                        float minR = float.MaxValue, maxR = float.MinValue, minF = float.MaxValue, maxF = float.MinValue; Vector3 sum = Vector3.zero;
                                                        foreach (var p in pts) { var d0 = p - ctr; float rr0 = Vector3.Dot(d0, rgt), ff0 = Vector3.Dot(d0, fwd); minR = Mathf.Min(minR, rr0); maxR = Mathf.Max(maxR, rr0); minF = Mathf.Min(minF, ff0); maxF = Mathf.Max(maxF, ff0); sum += p; }
                                                        var cell = new float[2, 3]; for (int q1 = 0; q1 < 2; q1++) for (int q2 = 0; q2 < 3; q2++) cell[q1, q2] = float.MaxValue;
                                                        foreach (var p in pts) { var d0 = p - ctr; int ci = Mathf.Clamp((int)((Vector3.Dot(d0, rgt) - minR) / (maxR - minR + 1e-5f) * 3f), 0, 2); int fi = Mathf.Clamp((int)((Vector3.Dot(d0, fwd) - minF) / (maxF - minF + 1e-5f) * 2f), 0, 1); cell[fi, ci] = Mathf.Min(cell[fi, ci], p.y - baseY); }
                                                        // 칸마다 석쇠(그릴 살) 윗면 높이: 받침 메시 꼭짓점 중 그 칸 안에서, 문어 바닥보다 8cm 넘게 높지 않은 것 중 가장 높은 것
                                                        var gtop = new float[2, 3]; for (int q1 = 0; q1 < 2; q1++) for (int q2 = 0; q2 < 3; q2++) gtop[q1, q2] = float.MinValue;
                                                        foreach (var smf in st.GetComponentsInChildren<MeshFilter>())
                                                        {
                                                            try
                                                            {
                                                                if (smf.sharedMesh == null || !smf.sharedMesh.isReadable || smf.GetComponentInParent<CookingSlot>() != null) continue; var sr = smf.GetComponent<Renderer>(); if (sr == null || !sr.enabled) continue;
                                                                foreach (var v in smf.sharedMesh.vertices)
                                                                {
                                                                    var wp = smf.transform.TransformPoint(v); var d0 = wp - ctr; float rr0 = Vector3.Dot(d0, rgt), ff0 = Vector3.Dot(d0, fwd);
                                                                    if (rr0 < minR || rr0 > maxR || ff0 < minF || ff0 > maxF) continue;
                                                                    int ci = Mathf.Clamp((int)((rr0 - minR) / (maxR - minR + 1e-5f) * 3f), 0, 2); int fi = Mathf.Clamp((int)((ff0 - minF) / (maxF - minF + 1e-5f) * 2f), 0, 1);
                                                                    float hy = wp.y - baseY; if (cell[fi, ci] != float.MaxValue && hy > cell[fi, ci] + 0.08f) continue;
                                                                    gtop[fi, ci] = Mathf.Max(gtop[fi, ci], hy);
                                                                }
                                                            }
                                                            catch { }
                                                        }
                                                        // 꼭짓점을 못 읽는 경우: 부품(렌더러) 상자로 석쇠 판 찾기. 칸 가운데를 덮고 두께 4cm 미만인 부품의 윗면
                                                        float plateTop = float.MinValue; var partList = new System.Text.StringBuilder();
                                                        foreach (var pr in st.GetComponentsInChildren<Renderer>())
                                                        {
                                                            if (!pr.enabled || pr is ParticleSystemRenderer || pr.GetComponentInParent<CookingSlot>() != null) continue; var pb = pr.bounds;
                                                            bool covers = pb.min.x <= ctr.x && ctr.x <= pb.max.x && pb.min.z <= ctr.z && ctr.z <= pb.max.z;
                                                            if (covers) partList.Append(" [" + pr.name + " " + ((pb.min.y - baseY) * 100f).ToString("F1") + "~" + ((pb.max.y - baseY) * 100f).ToString("F1") + "]");
                                                            if (covers && pb.size.y < 0.04f && pb.max.y - baseY < 0.3f) plateTop = Mathf.Max(plateTop, pb.max.y - baseY);
                                                        }
                                                        sb2.Append("\n   칸 위 부품(cm, 기준 대비 아래~위)" + partList.ToString());
                                                        if (plateTop > float.MinValue) { for (int q1 = 0; q1 < 2; q1++) for (int q2 = 0; q2 < 3; q2++) if (gtop[q1, q2] == float.MinValue) gtop[q1, q2] = plateTop; sb2.Append("\n   석쇠판 윗면 " + (plateTop * 100f).ToString("F1") + "cm"); }
                                                        System.Func<int, int, string> clr = (f1, c1) => (cell[f1, c1] == float.MaxValue || gtop[f1, c1] == float.MinValue) ? "-" : ((cell[f1, c1] - gtop[f1, c1]) * 100f).ToString("F1");
                                                        sb2.Append("\n   그릴살 위 여유(cm, -면 박힘) 앞줄 왼 " + clr(0, 0) + " 가 " + clr(0, 1) + " 오 " + clr(0, 2) + " | 뒷줄 왼 " + clr(1, 0) + " 가 " + clr(1, 1) + " 오 " + clr(1, 2));
                                                        sb2.Append("\n   그릴살 윗면(cm) 앞줄 " + string.Join("/", new[] { 0, 1, 2 }.Select(c1 => gtop[0, c1] == float.MinValue ? "-" : (gtop[0, c1] * 100f).ToString("F1")).ToArray()) + " | 뒷줄 " + string.Join("/", new[] { 0, 1, 2 }.Select(c1 => gtop[1, c1] == float.MinValue ? "-" : (gtop[1, c1] * 100f).ToString("F1")).ToArray()));
                                                        System.Func<float, string> cm = x => x == float.MaxValue ? "-" : (x * 100f).ToString("F1");
                                                        var cen = sum / pts.Count; var dc = cen - ctr; var db = m.center - ctr;
                                                        sb2.Append("\n   무게중심 좌우 " + (Vector3.Dot(dc, rgt) * 100f).ToString("F1") + "cm(+오른쪽) 앞뒤 " + (Vector3.Dot(dc, fwd) * 100f).ToString("F1") + "cm(+뒤) / 상자중심 좌우 " + (Vector3.Dot(db, rgt) * 100f).ToString("F1") + " 앞뒤 " + (Vector3.Dot(db, fwd) * 100f).ToString("F1"));
                                                        sb2.Append("\n   바닥높이(cm) 앞줄 왼 " + cm(cell[0, 0]) + " 가 " + cm(cell[0, 1]) + " 오 " + cm(cell[0, 2]) + " | 뒷줄 왼 " + cm(cell[1, 0]) + " 가 " + cm(cell[1, 1]) + " 오 " + cm(cell[1, 2]));
                                                    }
                                                }
                                                catch (System.Exception ex) { sb2.Append(" (칸별 측정 실패 " + ex.GetType().Name + ")"); }
                                                log.AppendLine(sb2.ToString());
                                            }
                                        }
                                    }
                                }
                                break;
                            }
                        case "savemesh":
                            {
                                // 0.7.35: 손에 든 물체 모양을 OBJ로 저장 (읽기 막힌 모델은 그래픽 메모리에서 꺼냄). Meshy 껍질 입히기용
                                var it = Main.V(a[1]);
                                var conn = it != null ? player.PlayerItemManager.useItemController.allConnections.FirstOrDefault(x => x.inventoryItem != null && x.inventoryItem.UniqueIndex == it.UniqueIndex) : null;
                                var dir = System.IO.Path.Combine(Application.persistentDataPath, "RMF_dump"); System.IO.Directory.CreateDirectory(dir);
                                if (conn == null || conn.obj == null) { log.AppendLine("없음"); break; }
                                var sb = new System.Text.StringBuilder(); int vbase = 1; int part = 0;
                                var root = conn.obj.transform;
                                var parts = new List<KeyValuePair<Transform, Mesh>>();
                                foreach (var mf in conn.obj.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null && mf.GetComponent<Renderer>() != null) parts.Add(new KeyValuePair<Transform, Mesh>(mf.transform, mf.sharedMesh));
                                foreach (var sk in conn.obj.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (sk.sharedMesh != null) parts.Add(new KeyValuePair<Transform, Mesh>(sk.transform, sk.sharedMesh));
                                foreach (var kv in parts)
                                {
                                    var rnd = kv.Key.GetComponent<Renderer>(); if (rnd == null || !rnd.enabled || !kv.Key.gameObject.activeInHierarchy) { log.AppendLine("건너뜀(안 보임) " + kv.Value.name); continue; }
                                    try {
                                    var mesh = kv.Value; Vector3[] pos; Vector3[] nor = null; Vector2[] uv = null; int[] idx;
                                    if (mesh.isReadable) { pos = mesh.vertices; nor = mesh.normals; uv = mesh.uv; idx = mesh.triangles; }
                                    else
                                    {
                                        mesh.vertexBufferTarget |= GraphicsBuffer.Target.Raw; mesh.indexBufferTarget |= GraphicsBuffer.Target.Raw;
                                        int n = mesh.vertexCount; pos = new Vector3[n]; nor = new Vector3[n]; uv = new Vector2[n];
                                        var bufs = new Dictionary<int, byte[]>(); var strides = new Dictionary<int, int>();
                                        foreach (var at in mesh.GetVertexAttributes())
                                        {
                                            if (!bufs.ContainsKey(at.stream)) { var gb = mesh.GetVertexBuffer(at.stream); var data = new byte[gb.count * gb.stride]; gb.GetData(data); bufs[at.stream] = data; strides[at.stream] = gb.stride; gb.Dispose(); }
                                        }
                                        foreach (var at in mesh.GetVertexAttributes())
                                        {
                                            if (at.attribute != UnityEngine.Rendering.VertexAttribute.Position && at.attribute != UnityEngine.Rendering.VertexAttribute.Normal && at.attribute != UnityEngine.Rendering.VertexAttribute.TexCoord0) continue;
                                            var data = bufs[at.stream]; int st = strides[at.stream]; int off = mesh.GetVertexAttributeOffset(at.attribute);
                                            for (int i = 0; i < n; i++)
                                            {
                                                int o = i * st + off; float[] f = new float[at.dimension];
                                                for (int d = 0; d < at.dimension; d++)
                                                {
                                                    if (at.format == UnityEngine.Rendering.VertexAttributeFormat.Float32) f[d] = System.BitConverter.ToSingle(data, o + d * 4);
                                                    else if (at.format == UnityEngine.Rendering.VertexAttributeFormat.Float16) f[d] = Mathf.HalfToFloat(System.BitConverter.ToUInt16(data, o + d * 2));
                                                    else if (at.format == UnityEngine.Rendering.VertexAttributeFormat.UNorm16) f[d] = System.BitConverter.ToUInt16(data, o + d * 2) / 65535f;
                                                    else if (at.format == UnityEngine.Rendering.VertexAttributeFormat.SNorm8) f[d] = ((sbyte)data[o + d]) / 127f;
                                                    else if (at.format == UnityEngine.Rendering.VertexAttributeFormat.UNorm8) f[d] = data[o + d] / 255f;
                                                }
                                                if (at.attribute == UnityEngine.Rendering.VertexAttribute.Position) pos[i] = new Vector3(f[0], f[1], f[2]);
                                                else if (at.attribute == UnityEngine.Rendering.VertexAttribute.Normal) nor[i] = new Vector3(f[0], f[1], f[2]);
                                                else uv[i] = new Vector2(f[0], f[1]);
                                            }
                                        }
                                        var ib = mesh.GetIndexBuffer(); var ic = ib.count; idx = new int[ic];
                                        if (mesh.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16) { var s16 = new ushort[ic]; ib.GetData(s16); for (int i = 0; i < ic; i++) idx[i] = s16[i]; } else ib.GetData(idx);
                                        ib.Dispose();
                                        log.AppendLine("그래픽 메모리에서 읽음 " + mesh.name + " " + n + "점 " + string.Join(",", mesh.GetVertexAttributes().Select(x => x.attribute + ":" + x.format + "x" + x.dimension + "@" + x.stream)));
                                    }
                                    var tr = kv.Key; sb.AppendLine("o part" + part + "_" + mesh.name);
                                    foreach (var v in pos) { var w = root.InverseTransformPoint(tr.TransformPoint(v)); sb.AppendLine("v " + (-w.x).ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + w.y.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + w.z.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
                                    foreach (var t in uv) sb.AppendLine("vt " + t.x.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + t.y.ToString(System.Globalization.CultureInfo.InvariantCulture));
                                    for (int i = 0; i + 2 < idx.Length; i += 3) { int x0 = idx[i] + vbase, x1 = idx[i + 1] + vbase, x2 = idx[i + 2] + vbase; sb.AppendLine("f " + x0 + "/" + x0 + " " + x2 + "/" + x2 + " " + x1 + "/" + x1); }
                                    vbase += pos.Length; part++;
                                    log.AppendLine("부품 " + mesh.name + " 점 " + pos.Length + " 면 " + idx.Length / 3);
                                    } catch (Exception pe) { log.AppendLine("부품 실패 " + kv.Value.name + " : " + pe.Message); }
                                }
                                var fn = System.IO.Path.Combine(dir, a[1] + ".obj"); System.IO.File.WriteAllText(fn, sb.ToString());
                                log.AppendLine("SAVEMESH " + fn);
                                break;
                            }
                        case "savetex":
                            {
                                // 손에 든 물체의 모든 재질 텍스처를 그림 파일로 저장 (분석용)
                                var it = Main.V(a[1]);
                                var conn = it != null ? player.PlayerItemManager.useItemController.allConnections.FirstOrDefault(x => x.inventoryItem != null && x.inventoryItem.UniqueIndex == it.UniqueIndex) : null;
                                var dir = System.IO.Path.Combine(Application.persistentDataPath, "RMF_dump"); System.IO.Directory.CreateDirectory(dir);
                                if (conn == null || conn.obj == null) { log.AppendLine("없음"); break; }
                                foreach (var r in conn.obj.GetComponentsInChildren<Renderer>(true))
                                    foreach (var m in r.sharedMaterials)
                                    {
                                        if (m == null || m.shader == null) continue;
                                        for (int pi = 0; pi < m.shader.GetPropertyCount(); pi++)
                                        {
                                            if (m.shader.GetPropertyType(pi) != UnityEngine.Rendering.ShaderPropertyType.Texture) continue;
                                            var pn = m.shader.GetPropertyName(pi); var tx = m.GetTexture(pn); if (tx == null) continue;
                                            var rt = RenderTexture.GetTemporary(tx.width, tx.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                                            Graphics.Blit(tx, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
                                            var t2 = new Texture2D(tx.width, tx.height, TextureFormat.RGBA32, false); t2.ReadPixels(new Rect(0, 0, tx.width, tx.height), 0, 0); t2.Apply();
                                            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                                            var fn = System.IO.Path.Combine(dir, a[1] + "__" + m.name + "__" + pn + ".png");
                                            System.IO.File.WriteAllBytes(fn, t2.EncodeToPNG()); Object.Destroy(t2);
                                            log.AppendLine("저장 " + fn + " " + tx.width + "x" + tx.height);
                                        }
                                    }
                                foreach (var kv in Dishes.Drinks) if (kv.Key == conn.obj) log.AppendLine(Dishes.GlassInfo(kv.Key));
                                break;
                            }
                        case "drinkinfo":
                            foreach (var kv in Dishes.Drinks) if (kv.Key != null) { Dishes.ApplyDrink(kv.Key, kv.Value); log.AppendLine(Dishes.Info); }
                            break;
                        case "info":
                            if (a.Length > 1 && Main.V(a[1]) != null) { var ii = Main.V(a[1]); log.AppendLine("ITEMNAME " + ii.UniqueName + " = " + ii.settings_Inventory.DisplayName + " / " + ii.settings_Inventory.Description); }
                            else log.AppendLine("INFO " + RmfFollow.LastInfo);
                            break;
                        case "saveicon":
                            {
                                // 아이템 아이콘을 그림 파일로 저장 (분석용): saveicon 아이템이름
                                var it = Main.V(a[1]); var sp = it != null ? it.settings_Inventory.Sprite : null;
                                if (sp == null) { log.AppendLine("없음"); break; }
                                var tx = sp.texture; var rc = sp.textureRect;
                                var rt = RenderTexture.GetTemporary(tx.width, tx.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                                Graphics.Blit(tx, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
                                var t2 = new Texture2D((int)rc.width, (int)rc.height, TextureFormat.RGBA32, false); t2.ReadPixels(new Rect(rc.x, rc.y, rc.width, rc.height), 0, 0); t2.Apply();
                                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                                var dir = System.IO.Path.Combine(Application.persistentDataPath, "RMF_dump"); System.IO.Directory.CreateDirectory(dir);
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "icon_" + a[1] + ".png"), t2.EncodeToPNG()); Object.Destroy(t2);
                                log.AppendLine("ICON " + a[1] + " " + rc + " tex " + tx.width + "x" + tx.height);
                                break;
                            }
                        case "names":
                            foreach (var nm1 in a.Skip(1)) { var it1 = Main.V(nm1); log.AppendLine("NAME " + nm1 + " = " + (it1 != null ? it1.settings_Inventory.DisplayName + " / " + it1.settings_Inventory.Description : "없음")); }
                            break;
                        case "slotcam":
                            {
                                // 0.7.35: 가장 가까운 냄비·주서기 칸을 따로 둔 카메라로 찍음: slotcam 파일이름 [거리] [높이]
                                CookingTable best = null; float bd = 1e9f;
                                foreach (var ct in Object.FindObjectsOfType<CookingTable>()) { var dd = (ct.transform.position - player.transform.position).sqrMagnitude; if (dd < bd) { bd = dd; best = ct; } }
                                if (best == null) { log.AppendLine("조리대 없음"); break; }
                                var slots = Traverse.Create(best).Field("slots").GetValue<CookingTable_Slot[]>();
                                var cen = Vector3.zero; int cn0 = 0;
                                foreach (var sl in slots) if (sl != null) { cen += sl.transform.position; cn0++; }
                                if (cn0 > 0) cen /= cn0;
                                float dist = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 0.9f;
                                float hgt = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 0.7f;
                                var fwd = player.Camera != null ? player.Camera.transform.forward : player.transform.forward; fwd.y = 0; fwd.Normalize();
                                var go = new GameObject("RMF_SlotCam"); var cam = go.AddComponent<Camera>();
                                cam.transform.position = cen - fwd * dist + Vector3.up * hgt; cam.transform.LookAt(cen);
                                cam.fieldOfView = 40f; cam.nearClipPlane = 0.02f; cam.cullingMask = ~(1 << 5);
                                var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render();
                                var prevRt = RenderTexture.active; RenderTexture.active = rt;
                                var tx = new Texture2D(1280, 720, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tx.Apply();
                                RenderTexture.active = prevRt; cam.targetTexture = null;
                                System.IO.Directory.CreateDirectory(ShotDir);
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotDir, a[1] + ".png"), tx.EncodeToPNG());
                                Object.Destroy(tx); Object.Destroy(rt); Object.Destroy(go);
                                log.AppendLine("SLOTCAM " + best.name + " " + Mathf.Sqrt(bd).ToString("0.0") + "m");
                                break;
                            }
                        case "showgrill":
                        case "grillcam":
                        case "grillinfo":
                            {
                                // 0.7.35: 가장 가까운 석쇠 칸들: showgrill squid,shrimp [cooked] / grillcam 파일이름 [거리] [높이]
                                var gslots = Object.FindObjectsOfType<CookingSlot>().OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).ToList();
                                if (gslots.Count == 0) { log.AppendLine("석쇠 없음"); break; }
                                var first = gslots[0]; var group = gslots.Where(x => (x.transform.position - first.transform.position).magnitude < 1.2f).ToList();
                                if (a[0] == "showgrill")
                                {
                                    var names = a.Length > 1 ? a[1].Split(',') : new string[0]; bool cooked = a.Length > 2 && a[2] == "cooked";
                                    for (int gi = 0; gi < group.Count; gi++)
                                    {
                                        var conns = Traverse.Create(group[gi]).Field("itemConnections").GetValue<List<CookItemConnection>>();
                                        if (conns == null) continue;
                                        foreach (var c in conns) { if (c.rawItem != null) c.rawItem.SetActive(false); if (c.cookedItem != null) c.cookedItem.SetActive(false); }
                                        if (gi >= names.Length) continue;
                                        var want = Main.V("RMF_" + names[gi]) ?? Main.V(names[gi]); var cc = conns.FirstOrDefault(c => c.cookableItem == want);
                                        if (cc != null) { var o = cooked ? cc.cookedItem : cc.rawItem; if (o != null) o.SetActive(true); log.AppendLine("석쇠" + gi + " " + names[gi] + (o != null ? " 켬" : " 모델 없음")); }
                                        else log.AppendLine("석쇠" + gi + " " + names[gi] + " 연결 없음");
                                    }
                                    break;
                                }
                                if (a[0] == "grillinfo")
                                {
                                    // 석쇠 칸마다: 칸 위치, 원래 고등어(작은 생선) 가운데, 지금 켜진 음식 가운데 (석쇠 블록 기준 cm)
                                    var stb = first.GetComponentInParent<Block>(); var stt = stb != null ? stb.transform : first.transform;
                                    log.AppendLine("GINFO 석쇠 " + (stb != null ? stb.buildableItem.UniqueName : "?"));
                                    System.Func<Vector3, string> P = w => { var l = stt.InverseTransformPoint(w) * 100f; return "(" + l.x.ToString("0") + "," + l.y.ToString("0") + "," + l.z.ToString("0") + ")"; };
                                    foreach (var rnd in stt.GetComponentsInChildren<Renderer>()) if (rnd.enabled && rnd.GetComponentInParent<CookingSlot>() == null) log.AppendLine("GINFO 몸통 " + rnd.name + " 가운데=" + P(rnd.bounds.center) + " 크기=" + (rnd.bounds.size * 100).ToString("0"));
                                    for (int gi = 0; gi < group.Count; gi++)
                                    {
                                        var conns3 = Traverse.Create(group[gi]).Field("itemConnections").GetValue<List<CookItemConnection>>(); if (conns3 == null) continue;
                                        string gline = "GINFO 칸" + gi + " 위치=" + P(group[gi].transform.position);
                                        foreach (var c in conns3)
                                        {
                                            if (c.cookableItem == null || c.rawItem == null) continue;
                                            bool isRef = c.cookableItem.UniqueName == "Raw_Mackerel";
                                            bool on = c.rawItem.activeInHierarchy || (c.cookedItem != null && c.cookedItem.activeInHierarchy);
                                            if (!isRef && !on) continue;
                                            var o = c.rawItem.activeInHierarchy || isRef ? c.rawItem : c.cookedItem; bool was = o.activeSelf; o.SetActive(true);
                                            Bounds fb = new Bounds(); bool fa = false; foreach (var r in o.GetComponentsInChildren<Renderer>()) { if (!fa) { fb = r.bounds; fa = true; } else fb.Encapsulate(r.bounds); }
                                            o.SetActive(was);
                                            if (fa) gline += " | " + c.cookableItem.UniqueName + " 가운데=" + P(fb.center) + " 크기=" + (fb.size * 100).ToString("0");
                                            if (!isRef)
                                            {
                                                // 정점 기준 정확한 크기(석쇠 블록 기준 x·y·z, cm)
                                                Vector3 mn = Vector3.one * 1e9f, mx = -Vector3.one * 1e9f; bool vv = false;
                                                foreach (var mf2 in o.GetComponentsInChildren<MeshFilter>(true)) { if (mf2.sharedMesh == null || mf2.GetComponent<Renderer>() == null || !mf2.GetComponent<Renderer>().enabled) continue; foreach (var v0 in mf2.sharedMesh.vertices) { var lp = stt.InverseTransformPoint(mf2.transform.TransformPoint(v0)) * 100f; mn = Vector3.Min(mn, lp); mx = Vector3.Max(mx, lp); vv = true; } }
                                                if (vv) gline += " 정점상자 x" + mn.x.ToString("0") + "~" + mx.x.ToString("0") + " y" + mn.y.ToString("0") + "~" + mx.y.ToString("0") + " z" + mn.z.ToString("0") + "~" + mx.z.ToString("0");
                                            }
                                        }
                                        log.AppendLine(gline);
                                    }
                                    break;
                                }
                                var gcen = Vector3.zero; foreach (var g in group) gcen += g.transform.position; gcen /= group.Count;
                                float gd = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 0.8f;
                                float gh = a.Length > 3 ? float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture) : 0.6f;
                                // 플레이어에서 석쇠 쪽을 보는 방향(뚜껑에 가리지 않게). a[4]=좌우로 돌리기(도)
                                var gf = gcen - player.transform.position; gf.y = 0; if (gf.sqrMagnitude < 0.01f) gf = player.transform.forward; gf.Normalize();
                                if (a.Length > 4) gf = Quaternion.Euler(0, float.Parse(a[4], System.Globalization.CultureInfo.InvariantCulture), 0) * gf;
                                var ggo = new GameObject("RMF_GrillCam"); var gcam = ggo.AddComponent<Camera>();
                                gcam.transform.position = gcen - gf * gd + Vector3.up * gh; gcam.transform.LookAt(gcen);
                                gcam.fieldOfView = 40f; gcam.nearClipPlane = 0.02f; gcam.cullingMask = ~(1 << 5);
                                if (a.Length > 5 && a[5] == "top") { gcam.transform.position = gcen + Vector3.up * gh + gf * 0.05f; gcam.transform.LookAt(gcen); }
                                // 내 몸·손이 가리지 않게 촬영하는 동안 잠깐 숨김
                                var hideR = player.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList(); foreach (var r in hideR) r.enabled = false;
                                // 칸 가운데와 음식 가운데의 차이(가로 cm), 음식 바닥 높이
                                foreach (var g in group)
                                {
                                    var conns2 = Traverse.Create(g).Field("itemConnections").GetValue<List<CookItemConnection>>(); if (conns2 == null) continue;
                                    foreach (var c in conns2) foreach (var o in new[] { c.rawItem, c.cookedItem })
                                    {
                                        if (o == null || !o.activeInHierarchy) continue;
                                        Bounds fb = new Bounds(); bool fa = false; foreach (var r in o.GetComponentsInChildren<Renderer>()) { if (!fa) { fb = r.bounds; fa = true; } else fb.Encapsulate(r.bounds); }
                                        if (!fa) continue; var off = fb.center - g.transform.position;
                                        log.AppendLine("GRILLFOOD " + o.name + " 칸과 차이 x=" + (off.x * 100).ToString("0") + " z=" + (off.z * 100).ToString("0") + "cm 바닥=" + ((fb.min.y - g.transform.position.y) * 100).ToString("0.0") + "cm 크기=" + (fb.size * 100).ToString("0"));
                                    }
                                }
                                var grt = new RenderTexture(1280, 720, 24); gcam.targetTexture = grt; gcam.Render();
                                foreach (var r in hideR) if (r != null) r.enabled = true;
                                var gprev = RenderTexture.active; RenderTexture.active = grt;
                                var gtx = new Texture2D(1280, 720, TextureFormat.RGB24, false); gtx.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); gtx.Apply();
                                RenderTexture.active = gprev; gcam.targetTexture = null;
                                System.IO.Directory.CreateDirectory(ShotDir);
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(ShotDir, a[1] + ".png"), gtx.EncodeToPNG());
                                Object.Destroy(gtx); Object.Destroy(grt); Object.Destroy(ggo);
                                log.AppendLine("GRILLCAM 칸 " + group.Count);
                                break;
                            }
                        case "stats":
                            {
                                // 0.7.35: 내 허기·갈증 숫자 (먹은 뒤 20초 동안 천천히 오르므로 20초 뒤 다시 보기)
                                var ps = player.Stats;
                                log.AppendLine("STATS 허기 " + ps.stat_hunger.Normal.Value.ToString("0.0") + "/" + ps.stat_hunger.Normal.Max + " 보너스허기 " + ps.stat_hunger.Bonus.Value.ToString("0.0") + "/" + ps.stat_hunger.Bonus.Max
                                    + " | 갈증 " + ps.stat_thirst.Normal.Value.ToString("0.0") + "/" + ps.stat_thirst.Normal.Max + " 보너스갈증 " + ps.stat_thirst.Bonus.Value.ToString("0.0") + "/" + ps.stat_thirst.Bonus.Max);
                                if (a.Length > 1 && a[1] == "set") { float hv = a.Length > 2 ? float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture) : 20f; ps.stat_hunger.Normal.Value = hv; ps.stat_hunger.Bonus.Value = 0; log.AppendLine("STATS 허기를 " + hv + "로 맞춤"); }
                                break;
                            }
                        case "give":
                            {
                                // 0.7.35: give 문어,판자 [개수] - 점검용으로 플레이어에게 재료 넣기 (모드 이름 또는 원래 게임 이름)
                                int gn = 1; if (a.Length > 2) int.TryParse(a[2], out gn);
                                foreach (var gid in (a.Length > 1 ? a[1] : "").Split(','))
                                {
                                    var git = Main.V("RMF_" + gid) ?? Main.V(gid);
                                    if (git == null) { log.AppendLine("GIVE " + gid + " 없음"); continue; }
                                    player.Inventory.AddItem(git.UniqueName, Math.Max(1, gn)); log.AppendLine("GIVE " + git.UniqueName + " x" + Math.Max(1, gn));
                                }
                                break;
                            }
                        case "foodinfo":
                            {
                                // 0.7.35: 먹을 수 있는 재료·구이와 원래 게임 생선·고기의 배부름 비교
                                var fl = new List<string>();
                                foreach (var d in Data.Ingredients) fl.Add("RMF_" + d.id);
                                foreach (var g in Data.Grilled) fl.Add("RMF_" + g[1]);
                                fl.AddRange(new[] { "Raw_Herring", "Cooked_Herring", "Raw_Pomfret", "Cooked_Pomfret", "Raw_Mackerel", "Cooked_Mackerel", "Raw_Tilapia", "Cooked_Tilapia", "Raw_Catfish", "Cooked_Catfish", "Raw_Salmon", "Cooked_Salmon", "Raw_Meat", "Cooked_Meat", "Raw_Sharkmeat", "Cooked_Sharkmeat", "Raw_Drumstick", "Cooked_Drumstick", "Raw_Potato", "Cooked_Potato", "Raw_Beet", "Cooked_Beet", "Banana", "Coconut", "SilverAlgae", "Turmeric", "Chili" });
                                foreach (var nm in fl)
                                {
                                    var it = Main.V(nm); if (it == null) { log.AppendLine("FOOD " + nm + " 없음"); continue; }
                                    var c = it.settings_consumeable;
                                    log.AppendLine("FOOD " + nm + " 허기=" + c.HungerYield + " 보너스=" + c.BonusHungerYield + " 갈증=" + c.ThirstYield + " 보너스갈증=" + c.BonusThirstYield + " 횟수=" + it.MaxUses + " 날것=" + c.IsRaw + " 종류=" + c.FoodType + " 남는것=" + (c.ItemAfterUse != null && c.ItemAfterUse.item != null ? c.ItemAfterUse.item.UniqueName : "-"));
                                }
                                break;
                            }
                        case "placecheck":
                            {
                                // 0.7.35: 가까운 냄비·주서기·석쇠가 재료를 실제로 받아 주는지 게임 판정 그대로 검사
                                var items = new List<Item_Base>();
                                foreach (var d in Data.Ingredients) { Item_Base it; if (Main.newItems.TryGetValue(d.id, out it) && it != null) items.Add(it); }
                                foreach (var vn in new[] { "Raw_Catfish", "Raw_Salmon", "Raw_Mackerel", "Raw_Herring", "Raw_Potato", "Turmeric" }) { var v = Main.V(vn); if (v != null) items.Add(v); }
                                foreach (var tb in Object.FindObjectsOfType<CookingTable>().GroupBy(x => x.cookingType).Select(g => g.OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).First()))
                                {
                                    var tslots = Traverse.Create(tb).Field("slots").GetValue<CookingTable_Slot[]>();
                                    if (tslots == null || tslots.Length == 0) { log.AppendLine("[" + tb.cookingType + "] 칸 없음"); continue; }
                                    var ok = new List<string>(); var no = new List<string>();
                                    foreach (var it in items)
                                    {
                                        int acc = 0;
                                        foreach (var ts in tslots) { var en = Traverse.Create(ts).Field("objectEnabler").GetValue<ItemObjectEnabler>(); if (en != null && en.DoesAcceptItem(it)) acc++; }
                                        (acc == tslots.Length ? ok : no).Add(it.UniqueName.Replace("RMF_", "") + (acc > 0 && acc < tslots.Length ? "(" + acc + "/" + tslots.Length + ")" : ""));
                                    }
                                    log.AppendLine("[" + tb.cookingType + " " + Mathf.Round((tb.transform.position - player.transform.position).magnitude) + "m] 받음: " + string.Join(", ", ok));
                                    log.AppendLine("[" + tb.cookingType + "] 안 받음: " + string.Join(", ", no));
                                }
                                foreach (var st in Object.FindObjectsOfType<Block_CookingStand>().Where(x => !(x is Block_CookingStand_Purifier)).OrderBy(x => (x.transform.position - player.transform.position).sqrMagnitude).Take(2))
                                {
                                    var cols = Traverse.Create(st).Field("cookingSlotCollections").GetValue<Block_CookingStand.CookingSlotCollection[]>();
                                    log.AppendLine("[석쇠 " + st.name + " " + Mathf.Round((st.transform.position - player.transform.position).magnitude) + "m] 칸 " + (st.cookingSlots == null ? -1 : st.cookingSlots.Length) + ", 묶음 " + (cols == null ? "없음" : string.Join("/", cols.Select(c => c.cookingSlots == null ? "null" : c.cookingSlots.Length.ToString()))));
                                    if (st.cookingSlots != null) for (int si = 0; si < st.cookingSlots.Length; si++) { var cs = st.cookingSlots[si]; log.AppendLine("  칸" + si + " 사용중 " + cs.IsBusy + " 물건 " + (cs.CurrentItem != null ? cs.CurrentItem.UniqueName : "-") + " 연결칸 " + (cs.connectedSlot != null) + " | " + string.Join(",", items.Where(i => cs.CanCookItem(i)).Select(i => i.UniqueName.Replace("RMF_", "")))); }
                                    if (cols != null) foreach (var c in cols) if (c.cookingSlots != null) log.AppendLine("  묶음(" + c.cookingSlots.Length + ") 들어감: " + string.Join(",", items.Where(i => c.CanCookItem(i)).Select(i => i.UniqueName.Replace("RMF_", ""))) + " | 묶음 칸이 본 칸과 같음 " + c.cookingSlots.All(x => st.cookingSlots != null && st.cookingSlots.Contains(x)));
                                    var put = new List<string>(); foreach (var it in items) { var arr = st.GetCookingSlotsForItem(it); put.Add(it.UniqueName.Replace("RMF_", "") + (arr != null ? "=O" : "=X") + "(" + it.settings_cookable.CookingSlotsRequired + ")"); }
                                    log.AppendLine("  놓기 판정: " + string.Join(", ", put));
                                }
                                break;
                            }
                        case "recipes":
                            // 0.7.35: 원래 게임 레시피의 인분·조리 시간 기록
                            foreach (var r in Resources.LoadAll<SO_CookingTable_Recipe>("SO_CookingRecipes"))
                                if (r != null) log.AppendLine("RECIPE " + r.name + " #" + r.RecipeIndex + " type=" + r.RecipeType + " portions=" + r.Portions + " time=" + r.CookTime + " result=" + (r.Result != null ? r.Result.UniqueName : "-"));
                            break;
                        case "comps":
                            // 0.7.34: 손에 드는 물체에 붙은 기능(버프·하트·심기 등) 확인
                            foreach (var nm1 in a.Skip(1))
                            {
                                var it1 = Main.V(nm1);
                                var cn = it1 == null ? null : player.PlayerItemManager.useItemController.allConnections.FirstOrDefault(x => x.inventoryItem != null && x.inventoryItem.UniqueIndex == it1.UniqueIndex);
                                if (cn == null || cn.obj == null) { log.AppendLine("COMPS " + nm1 + " 연결 없음"); continue; }
                                var hb = cn.obj.GetComponent<AddBonusHealthComponent>(); var ab = cn.obj.GetComponent<ApplyBuffComponent>();
                                log.AppendLine("COMPS " + nm1 + " = " + string.Join(",", cn.obj.GetComponents<Component>().Select(c => c.GetType().Name).ToArray())
                                    + (hb != null ? " | heart=" + Traverse.Create(hb).Field("amount").GetValue<float>() : "") + (ab != null && ab.buffEffect != null ? " | buff=" + ab.buffEffect.name : ""));
                            }
                            break;
                        case "terms":
                            // 0.7.33: 언어별 이름·설명 확인 (terms 아이템이름...): 게임이 실제로 쓰는 번역 표를 그대로 보여 줌
                            foreach (var nm1 in a.Skip(1))
                            {
                                var it1 = Main.V(nm1); TermData td;
                                if (it1 == null || Main.language == null || !Main.language.mDictionary.TryGetValue(it1.settings_Inventory.LocalizationTerm, out td)) { log.AppendLine("TERM " + nm1 + " 없음"); continue; }
                                for (int li = 0; li < td.Languages.Length && li < Main.language.mLanguages.Count; li++)
                                    if (li < 3 || Main.language.mLanguages[li].Code.StartsWith("ko")) log.AppendLine("TERM " + nm1 + " [" + Main.language.mLanguages[li].Code + "] " + td.Languages[li]);
                            }
                            log.AppendLine("LANG now=" + LocalizationManager.CurrentLanguageCode);
                            break;
                        case "buffinfo":
                            // 원본 음식에 붙은 효과(지속시간, 하트 양) 기록
                            foreach (var ab in Resources.FindObjectsOfTypeAll<ApplyBuffComponent>())
                                if (ab != null && ab.buffEffect != null) log.AppendLine("BUFF " + ab.gameObject.name + " | " + ab.buffEffect.name + " | dur=" + ab.buffEffect.BuffDuration + " | " + JsonUtility.ToJson(ab.buffEffect));
                            foreach (var bh in Resources.FindObjectsOfTypeAll<AddBonusHealthComponent>())
                                if (bh != null) log.AppendLine("HEART " + bh.gameObject.name + " | amount=" + Traverse.Create(bh).Field("amount").GetValue());
                            foreach (var nm0 in new[] { "ClayPlate_CatfishDeluxe", "ClayPlate_SalmonSalad", "DrinkingGlass_RedbeetShot", "DrinkingGlass_SpicyPineberry", "ClayPlate_SharkDinner", "Claybowl_HeadBroth", "DrinkingGlass_SimpleSmoothie" })
                            {
                                var it0 = Main.V(nm0); if (it0 == null) continue; var c0 = it0.settings_consumeable;
                                log.AppendLine("FOOD " + nm0 + " h=" + c0.HungerYield + " bh=" + c0.BonusHungerYield + " t=" + c0.ThirstYield + " ox=" + c0.OxygenYield + " desc=" + it0.settings_Inventory.Description);
                            }
                            break;
                        case "selfupdate":
                            // 자동 업데이트 시험: 내 버전을 a[1](기본 0.0.1)로 보고 최신 버전을 받아 봄
                            Main.instance.StartCoroutine(AutoUpdate.Run(a.Length > 1 ? a[1] : "0.0.1"));
                            log.AppendLine("SELFUPDATE 시작");
                            break;
                        case "updatestatus":
                            log.AppendLine("UPDATE " + AutoUpdate.Status);
                            break;
                        case "revive":
                            log.AppendLine("REVIVE " + Main.Revive());
                            break;
                        case "restore":
                            if (tps != null) tps.ForceThirdPersonState(false);
                            player.Inventory.hotbar.ReselectCurrentSlot();
                            break;
                    }
                    log.AppendLine("ok " + line);
                }
                catch (Exception e) { log.AppendLine("ERR " + line + " : " + e.Message); }
                yield return new WaitForSecondsRealtime(wait);
            }
            try { System.IO.Directory.CreateDirectory(ShotDir); System.IO.File.WriteAllText(System.IO.Path.Combine(ShotDir, "done.txt"), DateTime.Now.ToString("HH:mm:ss") + "\n" + log); } catch { }
            running = false;
        }
    }

    // 접시 요리: 원래 게임 접시(초밥 접시의 접시 부분)를 그대로 쓰고, 그 위에 음식 그림(food_<id>.png)으로 높낮이를 만든 음식 층을 올림
    // food_<id>.png 의 알파(128~255)는 음식 부분 표시(높이용)
    public static class PlateRelief
    {
        public static float FoodR = 0.78f, BaseY = 0.004f, Lift = 0.002f;
        public static Mesh PlateMesh; public static Material PlateMat; public static int PlateSub = 0;
        public static readonly Dictionary<string, string> Compose = new Dictionary<string, string>();
        // 차가운 요리는 김을 끔
        public static readonly HashSet<string> Cold = new HashSet<string> { "kimbap", "jumeokbap", "sukhoe", "hwachae" };
        static void ColdCheck(GameObject root, string id)
        {
            bool cold = Cold.Contains(id);
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) { var em = ps.emission; em.enabled = !cold; }
            foreach (var st in root.GetComponentsInChildren<RmfSteam>(true)) st.enabled = !cold;
        }
        static readonly Dictionary<string, Material> pieceMats = new Dictionary<string, Material>();
        public static readonly Dictionary<string, float> Heap = new Dictionary<string, float> {
            { "honeychicken", 0.2f }, { "salmonsteak", 0.15f }, { "salmonbutter", 0.15f }, { "catfishjorim", 0.15f }, { "mackerelset", 0.13f },
            { "skewer", 0.12f }, { "gratin", 0.15f }, { "fishomelette", 0.14f }, { "pancake", 0.2f }, { "ojingeobokkeum", 0.18f }, { "pajeon", 0.08f },
            { "sukhoe", 0.12f }, { "kimbap", 0.16f }, { "jumeokbap", 0.22f }, { "friedrice", 0.22f }, { "garlicshrimp", 0.15f }, { "tunasteak", 0.15f } };
        static readonly Dictionary<MeshFilter, Mesh> origMesh = new Dictionary<MeshFilter, Mesh>();
        static readonly Dictionary<MeshFilter, Material[]> origMats = new Dictionary<MeshFilter, Material[]>();
        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        public static void ClearCache() { foreach (var t in texCache.Values) if (t != null) Object.Destroy(t); texCache.Clear(); }

        // 기본 배치(src/dishes.txt): compose.<요리>=..., glass.<음료>=...
        public static void LoadDefaults()
        {
            try
            {
                Models.TplOverride.Clear(); Models.Curl.Clear(); Models.SlotRot.Clear(); Models.SlotLift.Clear(); Models.GrillScale.Clear(); Models.GrillRot.Clear(); Models.GrillLift.Clear(); Models.GrillPos.Clear(); Models.SlotPos.Clear(); Models.TexFx.Clear(); Models.GrillYaw.Clear(); Models.GrillShift.Clear(); Models.GrillBigShift.Clear(); Models.GrillSurface.Clear(); Models.GrillHeadDeg.Clear(); Models.GrillAlignOff.Clear(); Models.GrillTopHead.Clear(); Models.GrillModelAlias.Clear();
                var b = Main.Embedded("dishes.txt");
                if (b == null) return;
                foreach (var raw in System.Text.Encoding.UTF8.GetString(b).Split('\n'))
                {
                    var line = raw.Trim(); if (line.Length == 0 || line.StartsWith("#") || !line.Contains("=")) continue;
                    var k = line.Substring(0, line.IndexOf('=')).Trim(); var v = line.Substring(line.IndexOf('=') + 1).Trim();
                    if (Models.ParseExtra(k, v)) continue;
                    if (k.StartsWith("compose.")) Compose[k.Substring(8)] = v;
                    else if (k.StartsWith("glass.")) Dishes.GlassCompose[k.Substring(6)] = v;
                    else if (k.StartsWith("soup.")) Main.SoupCompose[k.Substring(5)] = v;
                    // 0.7.16: 차가운 요리 김 끄기(cold.)·쌓기 높이(heap.)도 기본 설정에서 읽음 (전에는 개발 폴더 settings.txt 에서만 읽어서, 개발 폴더가 없으면 김밥 말고는 김이 났음)
                    else if (k.StartsWith("cold.")) { if (v == "1") Cold.Add(k.Substring(5)); else Cold.Remove(k.Substring(5)); }
                    else if (k.StartsWith("heap.")) { float hv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out hv)) Heap[k.Substring(5)] = hv; }
                    // 재료를 손에 든 방향(rot.)·크기(scale.) 기본값
                    else if (k.StartsWith("rot.")) { var ps = v.Split(','); float rx, ry, rz; if (ps.Length == 3 && float.TryParse(ps[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rx) && float.TryParse(ps[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ry) && float.TryParse(ps[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out rz)) Models.ExtraRot[k.Substring(4)] = new Vector3(rx, ry, rz); }
                    else if (k.StartsWith("scale.")) { float sv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sv)) Models.ExtraScale[k.Substring(6)] = sv; }
                    else if (k.StartsWith("slot.")) { float sv; if (float.TryParse(v, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sv)) Models.SlotScale[k.Substring(5)] = sv; }
                }
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] dishes.txt 읽기 실패: " + e.Message); }
        }

        public static void FindPlate(UseItemController controller)
        {
            if (PlateMesh != null || controller == null) return;
            var sushi = Main.V("ClayPlate_Sushi");
            var conn = sushi != null ? controller.allConnections.FirstOrDefault(x => x.inventoryItem != null && x.inventoryItem.UniqueIndex == sushi.UniqueIndex) : null;
            var mf = conn != null && conn.obj != null ? conn.obj.GetComponentInChildren<MeshFilter>(true) : null;
            if (mf == null) return;
            PlateMesh = mf.sharedMesh;
            var mats = mf.GetComponent<Renderer>().sharedMaterials;
            PlateMat = mats.FirstOrDefault(m => m != null && m.name.StartsWith("Meals")) ?? mats[0];
            PlateSub = Array.IndexOf(mats, PlateMat);
        }

        static Texture2D Tex(string id)
        {
            Texture2D t;
            if (texCache.TryGetValue(id, out t) && t != null) return t;
            var bytes = Main.DevFile("food_" + id + ".png") ?? Main.Embedded("food_" + id + ".png");
            if (bytes == null) return null;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!t.LoadImage(bytes)) return null;
            t.name = "RMF_Food_" + id; t.wrapMode = TextureWrapMode.Clamp;
            Main.created.Add(t); texCache[id] = t;
            return t;
        }

        public static bool Apply(GameObject root, string id)
        {
            // 0.7.33: 조각 배치(compose)가 있는 요리는 음식 그림(food_<id>.png)이 없어도 됨 (그림 파일은 모드에서 뺌)
            string spec;
            bool hasCompose = Compose.TryGetValue(id, out spec) && !string.IsNullOrEmpty(spec);
            var tex = hasCompose && !spec.Split(';').Any(x => x.Trim() == "relief") ? null : Tex(id);
            if ((tex == null && !hasCompose) || PlateMesh == null) return false;
            var mf = root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => origMesh.ContainsKey(x))
                ?? root.GetComponentsInChildren<MeshFilter>(true).Where(x => x.sharedMesh != null && x.GetComponent<Renderer>() != null && !(x.GetComponent<Renderer>() is ParticleSystemRenderer) && x.name != "RMF_Plate" && !x.name.StartsWith("RMF_Food")).OrderByDescending(x => x.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            if (mf == null) return false;
            var rend = mf.GetComponent<Renderer>();
            if (!origMesh.ContainsKey(mf)) { origMesh[mf] = mf.sharedMesh; origMats[mf] = rend.sharedMaterials; }
            foreach (Transform ch in mf.transform) if (ch.name.StartsWith("RMF_Plate") || ch.name.StartsWith("RMF_Food")) Object.Destroy(ch.gameObject);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (!(r is ParticleSystemRenderer)) r.enabled = false;
            // 원래 스테이크 접시가 다시 켜지지 않게: 메시를 비우고, 아이콘 카드 전환 기능도 뗌
            mf.sharedMesh = null;
            foreach (var ic in root.GetComponentsInChildren<RmfIconCard>(true)) Object.Destroy(ic);
            // 접시: 초밥 접시 메시의 접시 부분만 그림
            var plate = new GameObject("RMF_Plate");
            plate.layer = mf.gameObject.layer;
            plate.transform.SetParent(mf.transform, false);
            var dr = plate.AddComponent<RmfSubmeshDrawer>(); dr.mesh = PlateMesh; dr.mat = PlateMat; dr.sub = PlateSub;
            var b = PlateMesh.bounds;
            // 조각 배치: compose.<요리>=조각@x,y,z,rx,ry,rz,크기;... (도형 조각 또는 GLB, y = 접시 바닥 기준)
            if (hasCompose)
            {
                Shapes.BuildCompose(mf.transform, spec, new Vector3(b.center.x, BaseY, b.center.z), mf.gameObject.layer, PlateMat);
                if (tex == null) { ColdCheck(root, id); return true; }
            }
            ColdCheck(root, id);
            // 음식 층
            float R = Mathf.Max(b.size.x, b.size.z) * 0.5f;
            float heap; if (!Heap.TryGetValue(id, out heap)) heap = 0.15f;
            var m = Build(tex, R * FoodR, heap * R, new Vector3(b.center.x, BaseY + Lift, b.center.z));
            m.name = "RMF_FoodMesh_" + id;
            Main.created.Add(m);
            var food = new GameObject("RMF_Food");
            food.layer = mf.gameObject.layer;
            food.transform.SetParent(mf.transform, false);
            food.AddComponent<MeshFilter>().sharedMesh = m;
            var fr = food.AddComponent<MeshRenderer>();
            var gm = new Material(PlateMat) { name = "RMF_FoodMat_" + id, color = Color.white, mainTexture = tex };
            foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" })
                if (gm.HasProperty(p)) gm.SetTexture(p, null);
            gm.DisableKeyword("_METALLICGLOSSMAP"); gm.DisableKeyword("_EMISSION"); gm.DisableKeyword("_NORMALMAP");
            if (gm.HasProperty("_Glossiness")) gm.SetFloat("_Glossiness", 0.25f);
            if (gm.HasProperty("_Metallic")) gm.SetFloat("_Metallic", 0f);
            Main.created.Add(gm);
            fr.sharedMaterial = gm;
            return true;
        }

        static Mesh Build(Texture2D tex, float R, float heap, Vector3 origin)
        {
            const int N = 128;
            var col = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) col[y * N + x] = tex.GetPixelBilinear(x / (N - 1f), y / (N - 1f));
            var mask = new float[N * N];
            for (int i = 0; i < N * N; i++) mask[i] = Mathf.Clamp01((col[i].a - 0.5f) * 2f);
            Func<float[], int, float[]> blur = (src, rad) =>
            {
                var o = new float[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float s = 0; int n = 0;
                    for (int dy = -rad; dy <= rad; dy++) for (int dx = -rad; dx <= rad; dx++) { int xx = x + dx, yy = y + dy; if (xx < 0 || yy < 0 || xx >= N || yy >= N) continue; s += src[yy * N + xx]; n++; }
                    o[y * N + x] = s / n;
                }
                return o;
            };
            var hm = blur(blur(blur(mask, 3), 3), 2);
            Func<float, float, float> H = (u, v) =>
            {
                int x = Mathf.Clamp(Mathf.RoundToInt(u * (N - 1)), 0, N - 1), y = Mathf.Clamp(Mathf.RoundToInt(v * (N - 1)), 0, N - 1);
                float mm = hm[y * N + x]; var c = col[y * N + x]; float lum = (c.r + c.g + c.b) / 3f;
                float s = mm * mm * (3 - 2 * mm);
                return heap * s * (0.8f + 0.4f * lum);
            };
            const int RINGS = 48, SEG = 96;
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
            for (int i = 0; i <= RINGS; i++)
            {
                float r = i / (float)RINGS;
                for (int j = 0; j <= SEG; j++)
                {
                    float a = j / (float)SEG * Mathf.PI * 2f;
                    float u = 0.5f + 0.5f * r * Mathf.Cos(a), v = 0.5f + 0.5f * r * Mathf.Sin(a);
                    pos.Add(origin + new Vector3(r * Mathf.Cos(a) * R, H(u, v), r * Mathf.Sin(a) * R));
                    uv.Add(new Vector2(u, v));
                }
            }
            for (int i = 0; i < RINGS; i++) for (int j = 0; j < SEG; j++) { int a = i * (SEG + 1) + j, bb = a + SEG + 1; idx.Add(a); idx.Add(a + 1); idx.Add(bb); idx.Add(a + 1); idx.Add(bb + 1); idx.Add(bb); }
            var mesh = new Mesh();
            mesh.SetVertices(pos); mesh.SetUVs(0, uv); mesh.SetTriangles(idx, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }
    }

    // 초밥처럼 반듯한 도형 조각 (원래 게임 초밥과 같은 방식: 단순 도형 + 그림 질감)
    public static class Shapes
    {
        // 조각 목록을 parent 아래에 만듦. origin = 기준점(부모 좌표)
        public static int BuildCompose(Transform parent, string spec, Vector3 origin, int layer, Material baseMat)
        {
            int n = 0;
            foreach (var part in spec.Split(';'))
            {
                var t = part.Trim(); if (t.Length == 0 || t == "relief") continue;
                var at = t.Split('@');
                // 위치 x,y,z, 회전 x,y,z, 크기, (선택) 가로·세로·깊이 배율
                var f = new float[] { 0, 0, 0, 0, 0, 0, 1f, 1f, 1f, 1f };
                if (at.Length > 1) { var ps = at[1].Split(','); for (int i = 0; i < ps.Length && i < 10; i++) float.TryParse(ps[i].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f[i]); }
                GameObject g;
                var nm = at[0].Trim();
                // 이름!비율 : 모델의 위쪽 비율만 남기고 아래는 평평하게 깎음 (국 건더기를 얇게 써서 원기둥 옆면이 안 보이게). 깎인 바닥이 y=0
                float cut = 0f, taper = 0f, crop = 0f; int bang = nm.IndexOf('!');
                if (bang > 0)
                {
                    var cs = nm.Substring(bang + 1).Split('~');
                    float.TryParse(cs[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out cut);
                    if (cs.Length > 1) float.TryParse(cs[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out taper);
                    if (cs.Length > 2) float.TryParse(cs[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out crop);
                    nm = nm.Substring(0, bang);
                }
                if (nm.Contains("(")) g = Piece(nm, baseMat);
                else
                {
                    var glb = Models.LoadGlb(nm);
                    if (glb == null) continue;
                    g = new GameObject("RMF_Glb");
                    g.AddComponent<MeshFilter>().sharedMesh = cut > 0f && cut < 1f ? CutMesh(nm, glb, cut, taper, crop) : glb.mesh;
                    Color tint; if (!Models.Tint.TryGetValue(nm, out tint)) tint = Color.white;
                    var key = "glb:" + nm;
                    Material pm;
                    if (!matCache.TryGetValue(key, out pm) || pm == null)
                    {
                        pm = new Material(baseMat) { name = "RMF_PieceMat_" + nm, color = tint, mainTexture = glb.tex };
                        foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" }) if (pm.HasProperty(p)) pm.SetTexture(p, null);
                        pm.DisableKeyword("_METALLICGLOSSMAP"); pm.DisableKeyword("_EMISSION"); pm.DisableKeyword("_NORMALMAP");
                        if (pm.HasProperty("_Glossiness")) pm.SetFloat("_Glossiness", 0.3f);
                        if (pm.HasProperty("_Metallic")) pm.SetFloat("_Metallic", 0f);
                        Main.created.Add(pm); matCache[key] = pm;
                    }
                    g.AddComponent<MeshRenderer>().sharedMaterial = pm;
                    float mx = Mathf.Max(glb.size.x, Mathf.Max(glb.size.y, glb.size.z));
                    f[6] = mx > 0 ? f[6] / mx : 1f; // GLB는 크기 = 가장 긴 변(m)
                }
                if (g == null) continue;
                g.name = "RMF_Food_" + (n++) + "_" + nm.Split('(')[0];
                g.layer = layer;
                g.transform.SetParent(parent, false);
                g.transform.localRotation = Quaternion.Euler(f[3], f[4], f[5]);
                g.transform.localScale = new Vector3(f[6] * f[7], f[6] * f[8], f[6] * f[9]);
                g.transform.localPosition = origin + new Vector3(f[0], f[1], f[2]);
            }
            return n;
        }

        static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
        public static void ClearCache()
        {
            foreach (var t in texCache.Values) if (t != null) Object.Destroy(t);
            foreach (var m in meshCache.Values) if (m != null) Object.Destroy(m);
            foreach (var m in matCache.Values) if (m != null) Object.Destroy(m);
            texCache.Clear(); meshCache.Clear(); matCache.Clear();
        }

        // 모델 아래쪽을 평평하게 깎은 메시 (위쪽 cut 비율만 남김, 바닥면이 y=0)
        // taper: 위 끝에서 아래로 내려갈수록(모델 가장 긴 변 기준 깊이) 가운데 쪽으로 좁힘 -> 그릇 안쪽 벽을 따라감
        // crop: 가운데에서 (가로 반지름 x crop) 밖에 있는 면은 버림 -> 원래 모델에 붙어 있던 냄비·그릇 테두리를 없앰
        static Mesh CutMesh(string nm, Models.GlbModel glb, float cut, float taper = 0f, float crop = 0f)
        {
            var key = nm + "!" + cut.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "~" + taper.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) + "~" + crop.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
            Mesh m;
            if (meshCache.TryGetValue(key, out m) && m != null) return m;
            var src = glb.mesh; var vs = src.vertices; var ns = src.normals;
            var b = src.bounds; float plane = b.max.y - b.size.y * cut;
            float mx = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            var outside = new bool[vs.Length];
            float lim = crop > 0f ? crop * Mathf.Max(b.size.x, b.size.z) * 0.5f : float.MaxValue;
            for (int i = 0; i < vs.Length; i++)
            {
                float dx = vs[i].x - b.center.x, dz = vs[i].z - b.center.z;
                outside[i] = dx * dx + dz * dz > lim * lim;
                if (taper > 0f)
                {
                    float depth = (b.max.y - vs[i].y) / mx;
                    float f = Mathf.Max(0.3f, 1f - taper * depth);
                    vs[i].x = b.center.x + (vs[i].x - b.center.x) * f; vs[i].z = b.center.z + (vs[i].z - b.center.z) * f;
                }
                if (vs[i].y < plane) { vs[i].y = plane; if (ns.Length == vs.Length) ns[i] = Vector3.down; }
                vs[i].y -= plane;
            }
            m = new Mesh { name = src.name + "_cut" };
            if (vs.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var tris = src.triangles;
            if (crop > 0f)
            {
                var keep = new List<int>(tris.Length);
                for (int t = 0; t + 2 < tris.Length; t += 3)
                    if (!outside[tris[t]] && !outside[tris[t + 1]] && !outside[tris[t + 2]]) { keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]); }
                tris = keep.ToArray();
            }
            m.vertices = vs; m.uv = src.uv; if (ns.Length == vs.Length) m.normals = ns; m.triangles = tris; m.RecalculateBounds();
            if (ns.Length != vs.Length) m.RecalculateNormals();
            meshCache[key] = m; Main.created.Add(m);
            return m;
        }

        public static Texture2D Tex(string name)
        {
            Texture2D t;
            if (texCache.TryGetValue(name, out t) && t != null) return t;
            var bytes = Main.DevFile("tex_" + name + ".png") ?? Main.Embedded("tex_" + name + ".png");
            if (bytes == null) return null;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            if (!t.LoadImage(bytes)) return null;
            t.name = "RMF_Tex_" + name; t.wrapMode = TextureWrapMode.Repeat; t.anisoLevel = 4;
            Main.created.Add(t); texCache[name] = t;
            return t;
        }

        public static Material Mat(string tex, Material baseMat)
        {
            Material m;
            if (matCache.TryGetValue(tex, out m) && m != null) return m;
            var t = Tex(tex);
            if (t == null) return null;
            m = new Material(baseMat) { name = "RMF_ShapeMat_" + tex, color = Color.white, mainTexture = t };
            foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap" }) if (m.HasProperty(p)) m.SetTexture(p, null);
            m.DisableKeyword("_METALLICGLOSSMAP"); m.DisableKeyword("_EMISSION"); m.DisableKeyword("_NORMALMAP");
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.25f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            Main.created.Add(m); matCache[tex] = m;
            return m;
        }

        static float P(string[] a, int i, float d) { float v; return i < a.Length && float.TryParse(a[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : d; }
        static GameObject Make(string key, Func<Mesh> build, params Material[] mats)
        {
            if (mats.Any(m => m == null)) return null;
            Mesh mesh;
            if (!meshCache.TryGetValue(key, out mesh) || mesh == null) { mesh = build(); Main.created.Add(mesh); meshCache[key] = mesh; }
            var go = new GameObject("RMF_Shape");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return go;
        }

        // 조각 종류:
        //  cyl(윗면, 옆면, 반지름, 높이[, 옆면반복])      원기둥 (김밥 조각, 팬케이크, 꼬치 막대)
        //  box(윗면, 옆면, 가로, 세로, 높이[, 옆면반복])   모서리 깎은 상자 (고기·두부 조각, 계란말이)
        //  mound(윗면, 반지름, 높이)                      둥근 더미 (밥, 볶음, 소스, 그라탕)
        //  tri(앞면, 옆면, 크기, 두께)                     둥근 삼각 기둥 (주먹밥)
        //  ring(질감, 큰반지름, 굵기)                      고리 (오징어 링, 양파 링)
        //  ball(질감, 반지름[, 세로비율])                  공 (열매, 새알, 감자 조각)
        public static GameObject Piece(string spec, Material baseMat)
        {
            var kind = spec.Substring(0, spec.IndexOf('(')).Trim();
            var inner = spec.Substring(spec.IndexOf('(') + 1).TrimEnd(')');
            var a = inner.Split(',').Select(x => x.Trim()).ToArray();
            if (kind == "box") { float bw = P(a, 2, 0.04f), bd = P(a, 3, 0.03f), bh = P(a, 4, 0.02f), rp = P(a, 5, 1f); return Make("box|" + bw + "|" + bd + "|" + bh + "|" + rp, () => Box(bw, bd, bh, rp), Mat(a[0], baseMat), Mat(a[1], baseMat)); }
            if (kind == "mound") { float mr = P(a, 1, 0.08f), mh = P(a, 2, 0.03f); return Make("mound|" + mr + "|" + mh, () => Mound(mr, mh), Mat(a[0], baseMat)); }
            if (kind == "tri") { float s = P(a, 2, 0.06f), t = P(a, 3, 0.03f); return Make("tri|" + s + "|" + t, () => Tri(s, t), Mat(a[0], baseMat), Mat(a[1], baseMat)); }
            if (kind == "ring") { float gR = P(a, 1, 0.02f), gr = P(a, 2, 0.006f); return Make("ring|" + gR + "|" + gr, () => Ring(gR, gr), Mat(a[0], baseMat)); }
            if (kind == "curl") { float cR = P(a, 1, 0.018f), cr = P(a, 2, 0.008f), cd = P(a, 3, 250f); return Make("curl|" + cR + "|" + cr + "|" + cd, () => Curl(cR, cr, cd), Mat(a[0], baseMat)); }
            if (kind == "ball") { float br = P(a, 1, 0.01f), sy = P(a, 2, 1f); return Make("ball|" + br + "|" + sy, () => Ball(br, sy), Mat(a[0], baseMat)); }
            if (a.Length < 4) return null;
            float r, h, rep = 3f;
            var ci = System.Globalization.CultureInfo.InvariantCulture; var ns = System.Globalization.NumberStyles.Float;
            float.TryParse(a[2], ns, ci, out r); float.TryParse(a[3], ns, ci, out h);
            if (a.Length > 4) float.TryParse(a[4], ns, ci, out rep);
            var capMat = Mat(a[0], baseMat); var sideMat = Mat(a[1], baseMat);
            if (capMat == null || sideMat == null) return null;
            var key = "cyl|" + r + "|" + h + "|" + rep;
            Mesh mesh;
            if (!meshCache.TryGetValue(key, out mesh) || mesh == null) { mesh = Cylinder(r, h, rep); Main.created.Add(mesh); meshCache[key] = mesh; }
            var go = new GameObject("RMF_Shape");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { capMat, sideMat };
            return go;
        }

        static Mesh Finish(List<Vector3> v, List<Vector2> uv, params List<int>[] subs)
        {
            var m = new Mesh { name = "RMF_Shape" };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetUVs(0, uv); m.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        // 모서리를 둥글린 상자: 윗면 그림은 위에서 내려다본 0~1, 옆면은 둘레 따라 반복
        static Mesh Box(float w, float d, float h, float rep)
        {
            float rr = Mathf.Min(w, d) * 0.18f, bev = Mathf.Min(h * 0.3f, rr);
            const int CS = 4; // 모서리 나눔
            // 둘레 점 (둥근 사각형)
            var ring = new List<Vector2>();
            var cs = new[] { new Vector2(w / 2 - rr, d / 2 - rr), new Vector2(-w / 2 + rr, d / 2 - rr), new Vector2(-w / 2 + rr, -d / 2 + rr), new Vector2(w / 2 - rr, -d / 2 + rr) };
            for (int k = 0; k < 4; k++) for (int j = 0; j <= CS; j++) { float an = (k * 90 + j * 90f / CS) * Mathf.Deg2Rad; ring.Add(cs[k] + new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * rr); }
            int RN = ring.Count;
            float per = 0; for (int i = 0; i < RN; i++) per += (ring[(i + 1) % RN] - ring[i]).magnitude;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var top = new List<int>(); var side = new List<int>();
            Func<Vector2, float, Vector2> tuv = (p, s) => new Vector2(0.5f + p.x / w * s, 0.5f + p.y / d * s);
            foreach (var up in new[] { true, false })
            {
                float y = up ? h : 0f, yb = up ? h - bev : bev, sh = 1f - bev / Mathf.Min(w, d);
                int c0 = v.Count; v.Add(new Vector3(0, y, 0)); uv.Add(new Vector2(0.5f, 0.5f));
                int r1 = v.Count; for (int i = 0; i <= RN; i++) { var p = ring[i % RN] * sh; v.Add(new Vector3(p.x, y, p.y)); uv.Add(tuv(p, 0.96f)); }
                int r2 = v.Count; for (int i = 0; i <= RN; i++) { var p = ring[i % RN]; v.Add(new Vector3(p.x, yb, p.y)); uv.Add(tuv(p, 0.99f)); }
                for (int i = 0; i < RN; i++)
                {
                    if (up) { top.Add(c0); top.Add(r1 + i + 1); top.Add(r1 + i); top.Add(r1 + i); top.Add(r1 + i + 1); top.Add(r2 + i); top.Add(r2 + i); top.Add(r1 + i + 1); top.Add(r2 + i + 1); }
                    else { top.Add(c0); top.Add(r1 + i); top.Add(r1 + i + 1); top.Add(r1 + i); top.Add(r2 + i); top.Add(r1 + i + 1); top.Add(r2 + i); top.Add(r2 + i + 1); top.Add(r1 + i + 1); }
                }
            }
            int s0 = v.Count; float acc = 0;
            for (int i = 0; i <= RN; i++)
            {
                var p = ring[i % RN]; if (i > 0) acc += (ring[i % RN] - ring[i - 1]).magnitude;
                float u = acc / per * rep;
                v.Add(new Vector3(p.x, bev, p.y)); uv.Add(new Vector2(u, 0)); v.Add(new Vector3(p.x, h - bev, p.y)); uv.Add(new Vector2(u, (h - 2 * bev) / per * rep));
            }
            for (int i = 0; i < RN; i++) { int a0 = s0 + i * 2; side.Add(a0); side.Add(a0 + 1); side.Add(a0 + 2); side.Add(a0 + 2); side.Add(a0 + 1); side.Add(a0 + 3); }
            return Finish(v, uv, top, side);
        }

        // 둥근 더미: 위에서 내려다본 그림을 그대로 덮음
        static Mesh Mound(float R, float H)
        {
            const int RINGS = 16, SEG = 36;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= RINGS; i++)
            {
                float r = i / (float)RINGS; float y = H * Mathf.Pow(Mathf.Max(0f, 1f - r * r), 0.6f);
                for (int j = 0; j <= SEG; j++) { float an = j / (float)SEG * Mathf.PI * 2; v.Add(new Vector3(Mathf.Cos(an) * r * R, y, Mathf.Sin(an) * r * R)); uv.Add(new Vector2(0.5f + 0.48f * r * Mathf.Cos(an), 0.5f + 0.48f * r * Mathf.Sin(an))); }
            }
            for (int i = 0; i < RINGS; i++) for (int j = 0; j < SEG; j++) { int a0 = i * (SEG + 1) + j, b0 = a0 + SEG + 1; t.Add(a0); t.Add(a0 + 1); t.Add(b0); t.Add(a0 + 1); t.Add(b0 + 1); t.Add(b0); }
            return Finish(v, uv, t);
        }

        // 둥근 삼각 기둥 (주먹밥): 앞뒤 면은 정면 그림(0~1), 옆면은 둘레 반복. 세워진 상태(위가 꼭짓점), z 방향 두께
        static Mesh Tri(float s, float th)
        {
            float rr = s * 0.22f; const int CS = 6;
            var cen = new[] { new Vector2(0, s * 0.55f - rr), new Vector2(-s * 0.5f + rr, -s * 0.38f + rr), new Vector2(s * 0.5f - rr, -s * 0.38f + rr) };
            var ring = new List<Vector2>();
            float[] startA = { 30, 150, 270 };
            for (int k = 0; k < 3; k++) for (int j = 0; j <= CS; j++) { float an = (startA[k] + j * 120f / CS) * Mathf.Deg2Rad; ring.Add(cen[k] + new Vector2(Mathf.Cos(an), Mathf.Sin(an)) * rr); }
            int RN = ring.Count; float minY = ring.Min(p => p.y), maxY = ring.Max(p => p.y);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var face = new List<int>(); var side = new List<int>();
            float bev = th * 0.25f;
            foreach (var front in new[] { true, false })
            {
                float z = front ? -th / 2 : th / 2, zb = front ? -th / 2 + bev : th / 2 - bev;
                int c0 = v.Count; v.Add(new Vector3(0, (minY + maxY) / 2 * 0.9f, z)); uv.Add(new Vector2(0.5f, 0.5f - 0.05f));
                int r1 = v.Count; for (int i = 0; i <= RN; i++) { var p = ring[i % RN] * 0.88f; v.Add(new Vector3(p.x, p.y, z)); uv.Add(new Vector2(0.5f + p.x / s * 0.96f, (p.y - minY) / (maxY - minY) * 0.96f + 0.02f)); }
                int r2 = v.Count; for (int i = 0; i <= RN; i++) { var p = ring[i % RN]; v.Add(new Vector3(p.x, p.y, zb)); uv.Add(new Vector2(0.5f + p.x / s, (p.y - minY) / (maxY - minY))); }
                for (int i = 0; i < RN; i++)
                {
                    if (front) { face.Add(c0); face.Add(r1 + i); face.Add(r1 + i + 1); face.Add(r1 + i); face.Add(r2 + i); face.Add(r1 + i + 1); face.Add(r2 + i); face.Add(r2 + i + 1); face.Add(r1 + i + 1); }
                    else { face.Add(c0); face.Add(r1 + i + 1); face.Add(r1 + i); face.Add(r1 + i); face.Add(r1 + i + 1); face.Add(r2 + i); face.Add(r2 + i); face.Add(r1 + i + 1); face.Add(r2 + i + 1); }
                }
            }
            int s0 = v.Count; float acc = 0, per = 0; for (int i = 0; i < RN; i++) per += (ring[(i + 1) % RN] - ring[i]).magnitude;
            for (int i = 0; i <= RN; i++) { var p = ring[i % RN]; if (i > 0) acc += (ring[i % RN] - ring[i - 1]).magnitude; float u = acc / per * 3f; v.Add(new Vector3(p.x, p.y, -th / 2 + bev)); uv.Add(new Vector2(u, 0)); v.Add(new Vector3(p.x, p.y, th / 2 - bev)); uv.Add(new Vector2(u, 0.3f)); }
            for (int i = 0; i < RN; i++) { int a0 = s0 + i * 2; side.Add(a0); side.Add(a0 + 2); side.Add(a0 + 1); side.Add(a0 + 2); side.Add(a0 + 3); side.Add(a0 + 1); }
            return Finish(v, uv, face, side);
        }

        static Mesh Ring(float R, float r)
        {
            const int SEG = 32, TS = 10;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= SEG; i++) for (int j = 0; j <= TS; j++)
            {
                float a = i / (float)SEG * Mathf.PI * 2, b = j / (float)TS * Mathf.PI * 2;
                var cc = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R; var n = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                v.Add(cc + n * r); uv.Add(new Vector2(i / (float)SEG * 3f, j / (float)TS));
            }
            for (int i = 0; i < SEG; i++) for (int j = 0; j < TS; j++) { int a0 = i * (TS + 1) + j, b0 = a0 + TS + 1; t.Add(a0); t.Add(b0); t.Add(a0 + 1); t.Add(a0 + 1); t.Add(b0); t.Add(b0 + 1); }
            return Finish(v, uv, t);
        }

        // 굽은 몸통 (익힌 새우): 큰 반지름 R로 deg도만큼 말리고, 끝으로 갈수록 가늘어짐. 끝에 납작한 꼬리
        static Mesh Curl(float R, float r, float deg)
        {
            const int SEG = 28, TS = 12;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= SEG; i++)
            {
                float k = i / (float)SEG, a = k * deg * Mathf.Deg2Rad;
                float rad = r * Mathf.Lerp(1.15f, 0.45f, k * k);
                var cc = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R;
                for (int j = 0; j <= TS; j++)
                {
                    float b = j / (float)TS * Mathf.PI * 2;
                    var n = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b) * 0.85f, Mathf.Sin(a) * Mathf.Cos(b));
                    v.Add(cc + n * rad + Vector3.up * rad * 0.85f); uv.Add(new Vector2(k * 2.5f, j / (float)TS));
                }
            }
            for (int i = 0; i < SEG; i++) for (int j = 0; j < TS; j++) { int a0 = i * (TS + 1) + j, b0 = a0 + TS + 1; t.Add(a0); t.Add(b0); t.Add(a0 + 1); t.Add(a0 + 1); t.Add(b0); t.Add(b0 + 1); }
            // 머리 쪽 마개
            int c0 = v.Count; v.Add(new Vector3(R, r * 1.15f * 0.85f, 0)); uv.Add(new Vector2(0, 0.5f));
            for (int j = 0; j < TS; j++) { t.Add(c0); t.Add(j + 1); t.Add(j); }
            // 꼬리 부채
            float ea = deg * Mathf.Deg2Rad; var ec = new Vector3(Mathf.Cos(ea), 0, Mathf.Sin(ea)) * R; var tang = new Vector3(-Mathf.Sin(ea), 0, Mathf.Cos(ea));
            var side = Vector3.Cross(tang, Vector3.up);
            int f0 = v.Count; float fl = r * 2.2f, fw = r * 1.6f, fy = r * 0.45f;
            v.Add(ec + Vector3.up * fy); uv.Add(new Vector2(2.5f, 0.5f));
            v.Add(ec + tang * fl + side * fw + Vector3.up * fy); uv.Add(new Vector2(2.9f, 0.1f));
            v.Add(ec + tang * fl * 1.15f + Vector3.up * fy); uv.Add(new Vector2(3f, 0.5f));
            v.Add(ec + tang * fl - side * fw + Vector3.up * fy); uv.Add(new Vector2(2.9f, 0.9f));
            t.Add(f0); t.Add(f0 + 1); t.Add(f0 + 2); t.Add(f0); t.Add(f0 + 2); t.Add(f0 + 3);
            t.Add(f0); t.Add(f0 + 2); t.Add(f0 + 1); t.Add(f0); t.Add(f0 + 3); t.Add(f0 + 2);
            return Finish(v, uv, t);
        }

        static Mesh Ball(float r, float sy)
        {
            const int LAT = 12, LON = 18;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= LAT; i++) for (int j = 0; j <= LON; j++)
            {
                float th = i / (float)LAT * Mathf.PI, ph = j / (float)LON * Mathf.PI * 2;
                v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph) * r, Mathf.Cos(th) * r * sy + r * sy, Mathf.Sin(th) * Mathf.Sin(ph) * r)); uv.Add(new Vector2(j / (float)LON, 1f - i / (float)LAT));
            }
            for (int i = 0; i < LAT; i++) for (int j = 0; j < LON; j++) { int a0 = i * (LON + 1) + j, b0 = a0 + LON + 1; t.Add(a0); t.Add(a0 + 1); t.Add(b0); t.Add(a0 + 1); t.Add(b0 + 1); t.Add(b0); }
            return Finish(v, uv, t);
        }

        // 원기둥: 서브메시 0 = 윗면·아랫면(가장자리 살짝 깎음), 1 = 옆면
        static Mesh Cylinder(float r, float h, float rep)
        {
            const int SEG = 28;
            float bev = Mathf.Min(r, h) * 0.12f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var caps = new List<int>(); var side = new List<int>();
            // 윗면 가운데 + 고리 2개(평면 끝, 깎인 끝)
            foreach (var top in new[] { true, false })
            {
                float y = top ? h : 0f, yb = top ? h - bev : bev;
                int c0 = v.Count; v.Add(new Vector3(0, y, 0)); uv.Add(new Vector2(0.5f, 0.5f));
                int r1 = v.Count;
                for (int j = 0; j <= SEG; j++) { float an = j / (float)SEG * Mathf.PI * 2; v.Add(new Vector3(Mathf.Cos(an) * (r - bev), y, Mathf.Sin(an) * (r - bev))); uv.Add(new Vector2(0.5f + 0.5f * 0.94f * Mathf.Cos(an), 0.5f + 0.5f * 0.94f * Mathf.Sin(an))); }
                int r2 = v.Count;
                for (int j = 0; j <= SEG; j++) { float an = j / (float)SEG * Mathf.PI * 2; v.Add(new Vector3(Mathf.Cos(an) * r, yb, Mathf.Sin(an) * r)); uv.Add(new Vector2(0.5f + 0.5f * 0.995f * Mathf.Cos(an), 0.5f + 0.5f * 0.995f * Mathf.Sin(an))); }
                for (int j = 0; j < SEG; j++)
                {
                    if (top) { caps.Add(c0); caps.Add(r1 + j + 1); caps.Add(r1 + j); caps.Add(r1 + j); caps.Add(r1 + j + 1); caps.Add(r2 + j); caps.Add(r2 + j); caps.Add(r1 + j + 1); caps.Add(r2 + j + 1); }
                    else { caps.Add(c0); caps.Add(r1 + j); caps.Add(r1 + j + 1); caps.Add(r1 + j); caps.Add(r2 + j); caps.Add(r1 + j + 1); caps.Add(r2 + j); caps.Add(r2 + j + 1); caps.Add(r1 + j + 1); }
                }
            }
            // 옆면
            int s0 = v.Count;
            for (int j = 0; j <= SEG; j++)
            {
                float an = j / (float)SEG * Mathf.PI * 2, u = j / (float)SEG * rep;
                v.Add(new Vector3(Mathf.Cos(an) * r, bev, Mathf.Sin(an) * r)); uv.Add(new Vector2(u, 0f));
                v.Add(new Vector3(Mathf.Cos(an) * r, h - bev, Mathf.Sin(an) * r)); uv.Add(new Vector2(u, (h - 2 * bev) / (2 * Mathf.PI * r / rep)));
            }
            for (int j = 0; j < SEG; j++) { int a0 = s0 + j * 2; side.Add(a0); side.Add(a0 + 1); side.Add(a0 + 2); side.Add(a0 + 2); side.Add(a0 + 1); side.Add(a0 + 3); }
            var m = new Mesh { name = "RMF_Cylinder" };
            m.SetVertices(v); m.SetUVs(0, uv); m.subMeshCount = 2; m.SetTriangles(caps, 0); m.SetTriangles(side, 1);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }

    // 읽을 수 없는 메시의 한 부분(서브메시)만 그리기
    public class RmfSubmeshDrawer : MonoBehaviour
    {
        public Mesh mesh; public Material mat; public int sub;
        void OnEnable() { Camera.onPreCull += Draw; }
        void OnDisable() { Camera.onPreCull -= Draw; }
        void Draw(Camera cam)
        {
            if (this == null || mesh == null || mat == null || !isActiveAndEnabled) return;
            if ((cam.cullingMask & (1 << gameObject.layer)) == 0) return;
            Graphics.DrawMesh(mesh, transform.localToWorldMatrix, mat, gameObject.layer, cam, sub);
        }
    }

    // 요리 손 모양: 음료 색, 접시 요리 3D 모델
    public static class Dishes
    {
        public static readonly List<KeyValuePair<GameObject, string>> Drinks = new List<KeyValuePair<GameObject, string>>();
        public static readonly List<KeyValuePair<GameObject, string>> Plates = new List<KeyValuePair<GameObject, string>>();
        public static readonly Dictionary<string, Color> DrinkColor = new Dictionary<string, Color>();
        public static string LiquidKeys = "";
        public static string Info = "";
        static readonly Dictionary<Renderer, Material[]> origMats = new Dictionary<Renderer, Material[]>();

        public static Color Hex(string h) { Color col; return ColorUtility.TryParseHtmlString("#" + h, out col) ? col : Color.white; }

        public static void RegisterDrink(GameObject obj, string id) { Drinks.Add(new KeyValuePair<GameObject, string>(obj, id)); ApplyDrink(obj, id); ApplyGlass(obj, id); }
        public static readonly Dictionary<string, string> GlassCompose = new Dictionary<string, string>();
        static readonly Dictionary<MeshFilter, Mesh> gOrig = new Dictionary<MeshFilter, Mesh>();
        static readonly Dictionary<MeshFilter, Material[]> gOrigMats = new Dictionary<MeshFilter, Material[]>();
        // 음료 잔: 원래 장식(토핑) 부분을 숨기고, 음료 그림(tex_drink_<id>.png)과 새 장식 조각(glass.<id>)으로 바꿈
        public static void ApplyGlass(GameObject obj, string id)
        {
            string spec; GlassCompose.TryGetValue(id, out spec);
            var tex = Shapes.Tex("drink_" + id);
            if (string.IsNullOrEmpty(spec) && tex == null) return;
            var mf = obj.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => gOrig.ContainsKey(x)) ?? obj.GetComponentsInChildren<MeshFilter>(true).Where(x => x.sharedMesh != null && !x.name.StartsWith("RMF_Glass") && !x.name.StartsWith("RMF_Food") && !x.name.StartsWith("RMF_Icon")).OrderByDescending(x => x.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
            if (mf == null) return;
            var rend = mf.GetComponent<Renderer>();
            if (!gOrig.ContainsKey(mf)) { gOrig[mf] = mf.sharedMesh; gOrigMats[mf] = rend.sharedMaterials; }
            var mesh = gOrig[mf]; var mats = gOrigMats[mf];
            foreach (Transform ch in mf.transform) if (ch.name.StartsWith("RMF_Glass") || ch.name.StartsWith("RMF_Food")) Object.Destroy(ch.gameObject);
            rend.enabled = false; mf.sharedMesh = null;
            foreach (var ic in obj.GetComponentsInChildren<RmfIconCard>(true)) Object.Destroy(ic);
            // noglass: 원래 잔을 전부 숨기고 새 잔(GLB)만 보여 줌
            bool noGlass = !string.IsNullOrEmpty(spec) && spec.Split(';').Any(x => x.Trim() == "noglass");
            if (noGlass) foreach (var r0 in obj.GetComponentsInChildren<Renderer>(true)) if (!(r0 is ParticleSystemRenderer) && !r0.name.StartsWith("RMF_Food") && !r0.name.StartsWith("RMF_Glass")) r0.enabled = false;
            for (int i = 0; i < mats.Length && !noGlass; i++)
            {
                if (mats[i] == null || mats[i].name.Contains("Topping")) continue;
                var m = mats[i];
                if (tex != null && m.HasProperty("_Diffuse")) { m = new Material(m) { name = m.name + "_RMF_" + id }; m.SetTexture("_Diffuse", tex); Main.created.Add(m); }
                var g = new GameObject("RMF_Glass" + i); g.layer = mf.gameObject.layer; g.transform.SetParent(mf.transform, false);
                var dr = g.AddComponent<RmfSubmeshDrawer>(); dr.mesh = mesh; dr.mat = m; dr.sub = i;
            }
            if (!string.IsNullOrEmpty(spec))
            {
                var b = mesh.bounds;
                var baseMat = PlateRelief.PlateMat ?? mats.FirstOrDefault(x => x != null && x.shader != null && x.shader.name == "Standard") ?? mats[0];
                Shapes.BuildCompose(mf.transform, spec, new Vector3(b.center.x, b.min.y, b.center.z), mf.gameObject.layer, baseMat);
            }
        }
        public static string GlassInfo(GameObject obj)
        {
            var mf = obj.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => gOrig.ContainsKey(x));
            var mesh = mf != null ? gOrig[mf] : null;
            return mesh != null ? "bounds " + mesh.bounds.center.ToString("F3") + " / " + mesh.bounds.size.ToString("F3") + " sub " + mesh.subMeshCount : "없음";
        }
        public static void RegisterPlate(GameObject obj, string id) { Plates.Add(new KeyValuePair<GameObject, string>(obj, id)); if (!PlateRelief.Apply(obj, id)) Models.ApplyFlat(obj, id); }

        public static void ApplyDrink(GameObject obj, string id)
        {
            Color tint; if (!DrinkColor.TryGetValue(id, out tint)) tint = Hex(Data.DrinkLooks[id][1]);
            var keys = LiquidKeys.ToLowerInvariant().Split(',').Where(k => k.Length > 0).ToArray();
            var sb = new System.Text.StringBuilder(id + ":");
            foreach (var r in obj.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                Material[] om; if (!origMats.TryGetValue(r, out om)) { om = r.sharedMaterials; origMats[r] = om; }
                var nm = new Material[om.Length];
                for (int i = 0; i < om.Length; i++)
                {
                    var m = om[i]; nm[i] = m;
                    if (m == null) continue;
                    var n = m.name.ToLowerInvariant();
                    bool liquid = !n.Contains("glass") && !n.Contains("topping") && keys.Any(k => n.Contains(k));
                    sb.Append(" " + r.name + "/" + m.name + (liquid ? "*" : ""));
                    if (!liquid) continue;
                    var mm = new Material(m) { name = m.name + "_RMF_" + id };
                    // 음료 잔 전용 셰이더(DrinkingGlass): 색 속성 이름을 찾아 바꿈. 바꿀 속성은 개발 설정 drinkprops로 조정
                    var sh = m.shader;
                    var props = new List<string>();
                    for (int pi = 0; sh != null && pi < sh.GetPropertyCount(); pi++)
                    {
                        var pn = sh.GetPropertyName(pi); var pt = sh.GetPropertyType(pi);
                        if (pt == UnityEngine.Rendering.ShaderPropertyType.Color)
                        {
                            var cv = m.GetColor(pn);
                            sb.Append(" [" + pn + "=" + ColorUtility.ToHtmlStringRGB(cv) + "]");
                            var pnl = pn.ToLowerInvariant();
                            bool hit = DrinkProps.Length > 0 ? DrinkProps.Split(',').Any(x => x.Trim().ToLowerInvariant() == pnl) : (pnl.Contains("liquid") || pnl.Contains("juice") || pnl.Contains("drink") || pnl.Contains("top") || pnl.Contains("side") || pnl == "_color");
                            if (hit)
                            {
                                float hh, ss, vv; Color.RGBToHSV(cv, out hh, out ss, out vv);
                                float th, ts, tv; Color.RGBToHSV(tint, out th, out ts, out tv);
                                // 원래 밝기 차이(윗면·옆면)는 살리고 색상·채도는 새 색으로
                                var nc = Color.HSVToRGB(th, ts, Mathf.Clamp01(tv * (vv / Mathf.Max(0.05f, DrinkRefV(m, pn)))));
                                nc.a = cv.a;
                                mm.SetColor(pn, nc); props.Add(pn);
                            }
                        }
                        else if (pt == UnityEngine.Rendering.ShaderPropertyType.Texture) sb.Append(" {" + pn + "}");
                    }
                    // 음료 색은 _Diffuse 텍스처에 들어 있음: 밝기 무늬만 남기고 새 색을 구워 넣음
                    foreach (var tp in new[] { "_Diffuse", "_MainTex" })
                    {
                        if (!m.HasProperty(tp)) continue;
                        var src = m.GetTexture(tp);
                        var tt = TintTex(src, tint, id);
                        if (tt != null) { mm.SetTexture(tp, tt); sb.Append(" (" + tp + " 색 바꿈)"); }
                        break;
                    }
                    Main.created.Add(mm); nm[i] = mm;
                }
                r.sharedMaterials = nm;
            }
            Info = sb.ToString();
        }

        public static string DrinkProps = "";
        // 같은 재질의 색 속성 중 가장 밝은 값 (밝기 비율 기준)
        static float DrinkRefV(Material m, string except)
        {
            float best = 0.05f; var sh = m.shader;
            for (int i = 0; i < sh.GetPropertyCount(); i++)
                if (sh.GetPropertyType(i) == UnityEngine.Rendering.ShaderPropertyType.Color)
                {
                    var pn = sh.GetPropertyName(i).ToLowerInvariant();
                    bool hit = DrinkProps.Length > 0 ? DrinkProps.Split(',').Any(x => x.Trim().ToLowerInvariant() == pn) : (pn.Contains("liquid") || pn.Contains("juice") || pn.Contains("drink") || pn.Contains("top") || pn.Contains("side") || pn == "_color");
                    if (!hit) continue;
                    float h, s, v; Color.RGBToHSV(m.GetColor(sh.GetPropertyName(i)), out h, out s, out v); if (v > best) best = v;
                }
            return best;
        }
        static readonly Dictionary<string, Texture2D> tintCache = new Dictionary<string, Texture2D>();
        public static Texture2D TintTex(Texture src, Color tint, string id)
        {
            if (src == null) return null;
            var key = src.name + "|" + ColorUtility.ToHtmlStringRGB(tint);
            Texture2D t;
            if (tintCache.TryGetValue(key, out t) && t != null) return t;
            var g = GrayTex(src);
            if (g == null) return null;
            var px = g.GetPixels();
            for (int i = 0; i < px.Length; i++) { float l = px[i].r; px[i] = new Color(Mathf.Clamp01(tint.r * l), Mathf.Clamp01(tint.g * l), Mathf.Clamp01(tint.b * l), px[i].a); }
            t = new Texture2D(g.width, g.height, TextureFormat.RGBA32, true);
            t.SetPixels(px); t.Apply(true); t.name = src.name + "_RMF_" + id;
            Main.created.Add(t); tintCache[key] = t;
            return t;
        }
        static readonly Dictionary<Texture, Texture2D> grayCache = new Dictionary<Texture, Texture2D>();
        public static Texture2D GrayTex(Texture src)
        {
            if (src == null) return null;
            Texture2D g;
            if (grayCache.TryGetValue(src, out g) && g != null) return g;
            try
            {
                int w = Mathf.Min(512, src.width), h = Mathf.Min(512, src.height);
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(src, rt);
                var prev = RenderTexture.active; RenderTexture.active = rt;
                g = new Texture2D(w, h, TextureFormat.RGBA32, true);
                g.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                var px = g.GetPixels();
                float sum = 0; foreach (var p in px) sum += p.grayscale; float avg = Mathf.Max(0.05f, sum / px.Length);
                for (int i = 0; i < px.Length; i++) { float l = Mathf.Clamp(px[i].grayscale / avg * 0.92f, 0f, 1.15f); px[i] = new Color(Mathf.Min(1f, l), Mathf.Min(1f, l), Mathf.Min(1f, l), px[i].a); }
                g.SetPixels(px); g.Apply(true);
                g.name = src.name + "_RMF_gray";
                Main.created.Add(g); grayCache[src] = g;
                return g;
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 음료 텍스처 변환 실패: " + e.Message); return null; }
        }

        public static void ReapplyAll()
        {
            foreach (var kv in Drinks.ToList()) if (kv.Key != null) { ApplyDrink(kv.Key, kv.Value); ApplyGlass(kv.Key, kv.Value); }
            foreach (var kv in Plates.ToList()) if (kv.Key != null) { if (!PlateRelief.Apply(kv.Key, kv.Value)) Models.ApplyFlat(kv.Key, kv.Value); }
        }
    }

    // 석쇠: 원본 생선의 석쇠 모양을 복제해 새 해산물(날·구운) 모양으로 바꿔 넣음
    public static class Grill
    {
        public static readonly List<KeyValuePair<Item_Base, Item_Base>> Pairs = new List<KeyValuePair<Item_Base, Item_Base>>();
        public static int Added;
    }

    [HarmonyPatch(typeof(CookingSlot), "Awake")]
    static class Patch_GrillSlot
    {
        static void Prefix(CookingSlot __instance, List<CookItemConnection> ___itemConnections)
        {
            try
            {
            if (___itemConnections == null) return;
            foreach (var pair in Grill.Pairs)
            {
                if (pair.Key == null || pair.Value == null) continue;
                if (___itemConnections.Any(x => x != null && x.cookableItem == pair.Value)) continue;
                var src = ___itemConnections.FirstOrDefault(x => x != null && x.cookableItem != null && x.cookableItem.UniqueIndex == pair.Key.UniqueIndex);
                if (src == null) continue;
                var rawId = pair.Value.UniqueName.Substring(4);
                GameObject raw = null, cooked = null;
                if (src.rawItem != null) { raw = Object.Instantiate(src.rawItem, src.rawItem.transform.parent, false); raw.name = "RMF_" + rawId + "_raw"; }
                if (src.cookedItem != null) { cooked = Object.Instantiate(src.cookedItem, src.cookedItem.transform.parent, false); cooked.name = "RMF_" + rawId + "_cooked"; }
                // 0.7.35: 연결을 먼저 넣은 뒤 모양을 맞춤. 전에는 연결이 없을 때 맞춰서 큰 재료(문어·참치)가 작은 재료로 취급돼
                // 한 칸(고등어 자리)에 붙어 한쪽으로 치우쳤음. 개발 PC에서는 설정 다시 읽기 때 고쳐져서 안 보였음
                ___itemConnections.Add(new CookItemConnection() { name = pair.Value.UniqueName, cookableItem = pair.Value, rawItem = raw, cookedItem = cooked });
                // 2026-12-14: 석쇠가 생길 때마다(설치, 손에 든 미리보기) 칸마다 해산물 모델을 모두 맞추느라 게임이 잠깐 멈췄음.
                // 이제 그 재료가 실제로 석쇠에 올라가 처음 보일 때 한 번만 맞춤(미리보기 석쇠는 아예 안 맞춤)
                RmfGrillLazy.Hook(raw, rawId);
                RmfGrillLazy.Hook(cooked, "grilled_" + rawId);
                Grill.Added++;
            }
            }
            catch (Exception e) { RmfSafe.Report("Patch_GrillSlot.Prefix", e); }
        }
    }

    public class RmfGrillLazy : MonoBehaviour
    {
        public string id; bool done;
        public static void Hook(GameObject go, string id)
        {
            if (go == null) return;
            go.SetActive(false); // 게임의 CookingSlot.Awake도 어차피 모두 끔(DisableItems)
            go.AddComponent<RmfGrillLazy>().id = id;
        }
        void OnEnable() { if (done) return; done = true; try { Models.ApplyGrill(gameObject, id); } catch (Exception e) { RmfSafe.Report("RmfGrillLazy", e); } }
        void OnDestroy() { if (done) Models.ForgetGrill(gameObject); }
    }

    // 레시피 종이: 원래 게임 레시피가 나오는 드롭 표(나무통·섬·버려진 뗏목 상자)에 같은 가중치로 섞음.
    // 효과가 붙은 요리 레시피는 원래 게임처럼 상점(Trading Post)에서 팜.
    public static class RecipeLoot
    {
        static readonly Dictionary<Randomizer, RandomItem[]> original = new Dictionary<Randomizer, RandomItem[]>();
        public static readonly List<string> Log = new List<string>();
        public static readonly List<SO_TradingPost_Buyable> Buyables = new List<SO_TradingPost_Buyable>();

        public static bool IsBuffPaper(Item_Base paper)
        {
            if (paper == null || !paper.UniqueName.StartsWith("RMF_Recipe_")) return false;
            var id = paper.UniqueName.Substring(11);
            var d = Data.Dishes.FirstOrDefault(x => x.id == id);
            return d != null && !string.IsNullOrEmpty(d.buff);
        }

        public static CookingRecipeType? PaperType(Item_Base paper)
        {
            if (paper == null) return null;
            var blocks = Traverse.Create(paper.settings_buildable).Field("blockPrefabs").GetValue<Block[]>();
            if (blocks == null) return null;
            foreach (var b in blocks)
            {
                if (b == null) continue;
                var ui = b.GetComponentInChildren<CookingTable_Recipe_UI>(true);
                if (ui == null) continue;
                var r = Traverse.Create(ui).Field("recipe").GetValue<SO_CookingTable_Recipe>();
                if (r != null) return r.RecipeType;
            }
            return null;
        }

        static bool IsVanillaPaper(Object o) { var i = o as Item_Base; return i != null && i.UniqueName.StartsWith("Placeable_Recipe_"); }

        public static void Inject(Randomizer r, string owner)
        {
            if (r == null || r.items == null || original.ContainsKey(r)) return;
            // 하위 묶음도 살핌
            foreach (var ri in r.items) { var cat = ri != null ? ri.obj as SO_RandomizerCategory : null; if (cat != null) Inject(cat.randomizer, owner + "/" + cat.name); }
            var vanilla = r.items.Where(x => x != null && IsVanillaPaper(x.obj)).ToList();
            if (vanilla.Count == 0) return;
            original[r] = r.items;
            float w = vanilla.Average(x => x.weight);
            var types = vanilla.Select(x => PaperType((Item_Base)x.obj)).Where(t => t.HasValue).Select(t => t.Value).Distinct().ToList();
            var list = r.items.ToList();
            int added = 0;
            foreach (var p in Main.recipePapers)
            {
                if (IsBuffPaper(p)) continue;
                var t = PaperType(p);
                if (t.HasValue && types.Contains(t.Value)) { list.Add(new RandomItem() { obj = p, weight = w, spawnChance = "" }); added++; }
            }
            // 원래 게임에서 '레시피가 나올 확률'(빈칸 대비)을 그대로 유지: 빈칸 가중치를 같은 비율로 늘림
            float vSum0 = vanilla.Sum(x => x.weight), nullW0 = list.Where(x => x.obj == null).Sum(x => x.weight);
            if (nullW0 > 0 && added > 0)
            {
                float k = (vSum0 + added * w) / vSum0;
                list = list.Select(x => x.obj == null ? new RandomItem() { obj = null, weight = x.weight * k, spawnChance = "" } : x).ToList();
            }
            r.items = list.ToArray();
            float total = list.Sum(x => x.weight), vSum = vanilla.Sum(x => x.weight), nullW = list.Where(x => x.obj == null).Sum(x => x.weight);
            Log.Add(owner + ": 원래 레시피 " + vanilla.Count + "종, 새 레시피 +" + added + "종, 레시피가 나올 확률 " + ((total - nullW) / total * 100f).ToString("0.#") + "% (원래 " + (vSum0 / (vSum0 + nullW0) * 100f).ToString("0.#") + "%)");
        }

        public static void InjectDropper(RandomDropper d, string owner)
        {
            if (d == null) return;
            var so = Traverse.Create(d).Field("randomDropperAsset").GetValue<SO_RandomDropper>();
            if (so != null) Inject(so.randomizer, owner + ":" + so.name);
        }

        public static void InjectAllLoaded()
        {
            foreach (var p in Resources.FindObjectsOfTypeAll<Pickup_Specific_CookingTableRecipe>())
                foreach (var d in Traverse.Create(p).Field("droppers").GetValue<RandomDropper[]>() ?? new RandomDropper[0])
                    InjectDropper(d, p.name);
        }

        public static void Restore()
        {
            foreach (var kv in original) if (kv.Key != null) kv.Key.items = kv.Value;
            original.Clear(); Log.Clear(); Buyables.Clear();
        }

        public static void EnsureBuyables()
        {
            if (Buyables.Count > 0) return;
            var stock = Traverse.Create(typeof(TradingPost)).Field("startingStock").GetValue<List<SO_TradingPost_Buyable>>() ?? new List<SO_TradingPost_Buyable>();
            if (stock.Count == 0) stock = Resources.LoadAll<SO_TradingPost_Buyable>("SO_TradingPost").ToList();
            var vr = stock.Where(b => b != null && b.reward != null && b.reward.item != null && IsVanillaPaper(b.reward.item)).OrderBy(b => b.sortingOrder).ToList();
            int i = 0;
            foreach (var p in Main.recipePapers.Where(IsBuffPaper))
            {
                var t = vr.Count > 0 ? vr[i % vr.Count] : null;
                var so = ScriptableObject.CreateInstance<SO_TradingPost_Buyable>();
                so.name = "RMF_Buy_" + p.UniqueName;
                so.reward = new Cost(p, 1);
                so.cost = t != null ? t.cost.Select(c => new Cost(c.item, c.amount)).ToArray() : new Cost[0];
                so.tier = t != null ? t.tier : TradingPost.Tier.Tier1;
                so.startStock = t != null ? t.startStock : 1;
                so.sortingOrder = (t != null ? t.sortingOrder : 0) + 1;
                Main.created.Add(so);
                Buyables.Add(so);
                i++;
            }
            Log.Add("상점: 원래 레시피 " + vr.Count + "종(" + string.Join(", ", vr.Select(b => b.reward.item.UniqueName + " " + b.tier + " " + string.Join("+", b.cost.Select(c => c.item.UniqueName + "x" + c.amount).ToArray())).ToArray()) + ") -> 효과 요리 레시피 +" + Buyables.Count);
        }
    }

    [HarmonyPatch(typeof(Pickup_Specific_CookingTableRecipe), "PickupSpecific")]
    static class Patch_RecipeLoot
    {
        static void Prefix(Pickup_Specific_CookingTableRecipe __instance, RandomDropper[] ___droppers)
        {
            try
            {
            if (___droppers == null) return;
            foreach (var d in ___droppers) RecipeLoot.InjectDropper(d, __instance.name);
            }
            catch (Exception e) { RmfSafe.Report("Patch_RecipeLoot.Prefix", e); }
        }
    }

    [HarmonyPatch(typeof(TradingPost), "ResetItemsForSale")]
    static class Patch_TradingPost
    {
        static void Postfix(TradingPost __instance)
        {
            try
            {
            RecipeLoot.EnsureBuyables();
            foreach (var so in RecipeLoot.Buyables)
                if (!__instance.buyableItems.Any(x => x != null && x.reward != null && x.reward.item == so.reward.item))
                    __instance.buyableItems.Add(so.CreateInstance());
            }
            catch (Exception e) { RmfSafe.Report("Patch_TradingPost.Postfix", e); }
        }
    }

    // 개발 폴더를 2초마다 보고, 파일이 바뀌면 자동으로 다시 읽음
    // 0.7.26: 게임 안에서 키로 손 자세 조절(개발 폴더가 있는 PC에서만). 들고 있는 RMF 아이템의 1인칭 자세(fp.)와 손가락 굽힘(curl.)을 바로 바꾸고, 저장 키로 RMF_dev/settings.txt 에 씀
    // \ : 조절할 것 바꾸기   [ ] : 줄이기/늘리기 (Shift 누르면 5배)   ; : 저장   ' : 처음 값으로   Shift+\ : 안내 숨기기/보이기
    public class RmfTuner : MonoBehaviour
    {
        bool rmfErr; // 0.7.33: 매 프레임 오류가 나도 알림·기록은 한 번만
        static readonly string[] modes = { "손가락 전체", "엄지", "검지", "중지", "약지", "새끼", "높이(위/아래)", "좌우", "앞뒤", "크기", "앞으로 기울기", "옆으로 기울기", "돌리기" };
        int mode;
        bool show = true;
        string heldId, msg = ""; float msgUntil;
        readonly Dictionary<string, Models.Pose> startPose = new Dictionary<string, Models.Pose>();
        readonly Dictionary<string, float[]> startCurl = new Dictionary<string, float[]>();

        static bool Playing()
        {
            try { return CanvasHelper.ActiveMenu == MenuType.None && !Cursor.visible; } catch { return false; }
        }

        string HeldId()
        {
            try
            {
                var p = RAPI.GetLocalPlayer(); if (p == null) return null;
                // 실제로 손에 든 아이템(단축칸 선택과 다를 수 있음: 개발 명령 hold)
                var inHand = p.PlayerItemManager.useItemController.GetCurrentItemInHand();
                if (inHand == null) return null;
                var n = inHand.UniqueName;
                return Mastery.Rid(n);
            }
            catch { return null; }
        }

        void Update()
        {
            try
            {
            heldId = HeldId();
            if (heldId == null || !Playing()) return;
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (Input.GetKeyDown(KeyCode.Backslash)) { if (shift) show = !show; else mode = (mode + 1) % modes.Length; }
            int dir = Input.GetKeyDown(KeyCode.RightBracket) ? 1 : Input.GetKeyDown(KeyCode.LeftBracket) ? -1 : 0;
            var key = "fp." + heldId;
            Models.Pose pose; if (!Models.Poses.TryGetValue(key, out pose)) pose = Models.Pose.Identity;
            float[] curl; Models.Curl.TryGetValue(heldId, out curl);
            if (!startPose.ContainsKey(heldId)) { startPose[heldId] = pose; startCurl[heldId] = curl != null ? (float[])curl.Clone() : null; }
            if (dir != 0)
            {
                float k = shift ? 5f : 1f;
                if (mode <= 5)
                {
                    if (curl == null) { curl = new float[8]; curl[1] = 1f; }
                    else curl = (float[])curl.Clone();
                    if (mode == 0) for (int i = 0; i < 5; i++) curl[3 + i] += 2f * dir * k;
                    else curl[3 + mode - 1] += 2f * dir * k;
                    Models.Curl[heldId] = curl;
                }
                else
                {
                    float step = 0.005f * dir * k;
                    switch (mode)
                    {
                        case 6: pose.pos.y += step; break;
                        case 7: pose.pos.x += step; break;
                        case 8: pose.pos.z += step; break;
                        case 9: pose.scale = Mathf.Max(0.1f, pose.scale + 0.02f * dir * k); break;
                        case 10: pose.rot.x += 2f * dir * k; break;
                        case 11: pose.rot.z += 2f * dir * k; break;
                        case 12: pose.rot.y += 5f * dir * k; break;
                    }
                    Models.Poses[key] = pose;
                }
            }
            if (Input.GetKeyDown(KeyCode.Quote))
            {
                Models.Poses[key] = startPose[heldId];
                if (startCurl[heldId] != null) Models.Curl[heldId] = (float[])startCurl[heldId].Clone(); else Models.Curl.Remove(heldId);
                Say("처음 값으로 되돌림");
            }
            if (Input.GetKeyDown(KeyCode.Semicolon)) Save(heldId);
            }
            catch (Exception e) { if (!rmfErr) { rmfErr = true; RmfSafe.Report("RmfTuner.Update", e); } }
        }

        void Say(string m) { msg = m; msgUntil = Time.unscaledTime + 3f; }

        static string F(float v) { return v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
        static string PoseLine(string id, Models.Pose p) { return "fp." + id + "=" + F(p.pos.x) + "," + F(p.pos.y) + "," + F(p.pos.z) + "," + F(p.rot.x) + "," + F(p.rot.y) + "," + F(p.rot.z) + "," + F(p.scale); }
        static string CurlLine(string id, float[] c) { return "curl." + id + "=" + F(c[0]) + "," + F(c[1]) + "," + F(c[2]) + ";" + F(c[3]) + "," + F(c[4]) + "," + F(c[5]) + "," + F(c[6]) + "," + F(c[7]); }

        void Save(string id)
        {
            try
            {
                var lines = new List<string>();
                Models.Pose p; if (Models.Poses.TryGetValue("fp." + id, out p)) lines.Add(PoseLine(id, p));
                float[] c; if (Models.Curl.TryGetValue(id, out c)) lines.Add(CurlLine(id, c));
                var path = System.IO.Path.Combine(Main.DevDir, "settings.txt");
                var old = System.IO.File.Exists(path) ? System.IO.File.ReadAllLines(path).ToList() : new List<string>();
                foreach (var l in lines)
                {
                    var k = l.Substring(0, l.IndexOf('=') + 1);
                    old.RemoveAll(x => x.Trim().StartsWith(k, StringComparison.OrdinalIgnoreCase));
                    old.Add(l);
                }
                System.IO.File.WriteAllLines(path, old.Where(x => x.Trim().Length > 0).ToArray());
                System.IO.File.AppendAllText(System.IO.Path.Combine(Main.DevDir, "tuner_saved.txt"), DateTime.Now.ToString("MM-dd HH:mm:ss") + " " + string.Join(" | ", lines.ToArray()) + "\n");
                startPose[id] = p; startCurl[id] = c != null ? (float[])c.Clone() : null;
                Say("저장함: " + id);
            }
            catch (Exception e) { Say("저장 실패: " + e.Message); }
        }

        GUIStyle style;
        void OnGUI()
        {
            try
            {
            if (!show || heldId == null || !Playing()) return;
            if (style == null) { style = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.UpperLeft, wordWrap = false }; style.normal.textColor = Color.white; }
            Models.Pose p; if (!Models.Poses.TryGetValue("fp." + heldId, out p)) p = Models.Pose.Identity;
            float[] c; Models.Curl.TryGetValue(heldId, out c);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("[손 자세 조절] " + heldId);
            sb.AppendLine("조절 중: " + modes[mode] + "   (\\ 키로 바꾸기)");
            sb.AppendLine("손가락(엄지,검지,중지,약지,새끼): " + (c != null ? F(c[3]) + ", " + F(c[4]) + ", " + F(c[5]) + ", " + F(c[6]) + ", " + F(c[7]) : "기본"));
            sb.AppendLine("위치(좌우,높이,앞뒤): " + F(p.pos.x) + ", " + F(p.pos.y) + ", " + F(p.pos.z) + "   크기: " + F(p.scale));
            sb.AppendLine("기울기(앞,돌리기,옆): " + F(p.rot.x) + ", " + F(p.rot.y) + ", " + F(p.rot.z));
            sb.AppendLine("[ ] 줄이기/늘리기 (Shift: 크게)   ; 저장   ' 처음 값   Shift+\\ 숨기기");
            if (Time.unscaledTime < msgUntil) sb.AppendLine(">> " + msg);
            var text = sb.ToString().TrimEnd();
            var size = style.CalcSize(new GUIContent(text));
            GUI.Box(new Rect(Screen.width - size.x - 30, 20, size.x + 16, size.y + 10), text, style);
            }
            catch (Exception e) { if (!rmfErr) { rmfErr = true; RmfSafe.Report("RmfTuner.OnGUI", e); } }
        }
    }

    // ------------------------------------------------------------------
    // 0.10 통발: 뗏목 가장자리에서 바다에 매달려 3분마다 미끼 1개로 물고기를 잡음 (판정은 방장 컴퓨터에서만)
    // ------------------------------------------------------------------
    public class RmfTrap : MonoBehaviour
    {
        public const int ItemIndex = 23310;
        public static float Period = 180f;
        public const int MaxBait = 10, MaxCatch = 15;
        public static Material BaseMat; public static float ModelHeight = 0.45f;
        // 2026-12-11 사용자 결정: 통발 미끼는 고기 3종(낚시 미끼는 낚싯대 전용). 생 새 다리 1마리, 날고기 1~2마리, 상어 고기 2~3마리
        public static readonly string[] Baits = { "Raw_Drumstick", "Raw_GenericMeat", "Raw_Shark" };
        // 말뚝: 칸 가운데에서 바다 쪽으로 이만큼(파운데이션 반 폭 0.75, 테두리 안쪽), 줄은 말뚝 꼭대기에서 시작
        public const float PostZ = 0.6f, PostTop = 0.5f;
        public static readonly HashSet<RmfTrap> All = new HashSet<RmfTrap>();
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }
        public bool IsPlaced { get { return Placed; } }
        static readonly string[] Fish = { "Raw_Herring", "Raw_Pomfret", "Raw_Mackerel", "Raw_Tilapia", "Raw_Salmon", "Raw_Catfish", "RMF_shrimp", "RMF_squid", "RMF_octopus", "RMF_tuna" };
        // 미끼 등급별 무게(비율). 높은 미끼일수록 큰 생선·해산물이 잘 잡힘
        static readonly float[][] Weights = { new[] { 8f, 8f, 6f, 6f, 1f, 1f, 4f, 2f, 0.5f, 0f }, new[] { 5f, 5f, 7f, 7f, 3f, 3f, 4f, 4f, 1.5f, 0.3f }, new[] { 3f, 3f, 6f, 6f, 5f, 5f, 3f, 4f, 3f, 1f } };
        // 트로피 물고기 확률: 2026-12-10 사용자 결정으로 통발에서는 나오지 않음(트로피는 낚싯대 전용). 먹는 물고기·해산물만 잡힘
        static readonly float[] TrophyChance = { 0f, 0f, 0f };
        public static readonly HashSet<string> CatchNames = new HashSet<string>(Fish);

        Storage_Small st; Block block; Transform model, buoy; LineRenderer rope;
        Vector3 baseLocal, hangDir; bool inWater; float nextWaterCheck, timer = -1f, dipUntil, nextPoll, lift = 1f;
        int lastCatch = -1;
        static WaterPointGetter wpg;
        static Material ropeMat, whiteMat, redMat;
        public float TimeLeft { get { return timer; } }
        public Vector3 HangDir { get { return hangDir; } } public bool InWater { get { return inWater; } }
        public static bool ForceUp;

        void Start()
        {
            st = GetComponent<Storage_Small>(); block = GetComponent<Block>();
            model = transform.Find("RMF_TrapModel");
            if (model != null) baseLocal = model.localPosition;
            timer = Period;
        }

        bool Placed { get { return block != null && block.hasBeenPlaced && st != null && st.GetInventoryReference() != null; } }

        public static float WaterY(Vector3 p)
        {
            try
            {
                if (wpg == null) { wpg = Object.FindObjectOfType<WaterPointGetter>(); if (wpg == null) { var g = new GameObject("RMF_WaterPoint"); wpg = g.AddComponent<WaterPointGetter>(); } }
                return wpg.GetWaterPoint(p);
            }
            catch { return 0f; }
        }

        // 칸 가운데(center)에서 dir 쪽 바로 바깥이 바다인지(다른 블록이 없는지)
        public static bool SideOpen(Vector3 center, Vector3 dir, Block self)
        {
            float wy = WaterY(center);
            if (center.y - wy > 4.5f) return false; // 너무 높은 층
            var p = center + dir * 1.1f;
            foreach (var h in Physics.RaycastAll(p + Vector3.up * 2f, Vector3.down, 2f + (center.y - wy) + 1.5f))
            {
                if (h.collider == null || h.collider.isTrigger) continue;
                var hb = h.collider.GetComponentInParent<Block>();
                if (hb != null && hb != self) return false;
            }
            return true;
        }

        // 2026-12-11: 칸 가운데에 바다 쪽(앞)을 보고 고정되므로 앞쪽만 봄
        void FindWater()
        {
            var dir = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            inWater = SideOpen(transform.position, dir, block);
            if (inWater) hangDir = dir;
        }

        // 상자 재질은 무늬·요철 지도가 함께 붙어 있어 그대로 쓰면 통발 그림이 얼룩져 보임 -> 기본 그림만 남김
        public static Material CleanMat(Material baseMat, string n, Color c, Texture tex)
        {
            var sh = baseMat != null ? baseMat.shader : null;
            if (sh == null || sh.name != "Standard") { var s2 = Shader.Find("Standard"); if (s2 != null) sh = s2; }
            if (sh == null && baseMat == null) { var any = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(x => x != null && x.shader != null && x.shader.name == "Standard"); if (any != null) { baseMat = any; sh = any.shader; } }
            var m = sh != null && sh.name == "Standard" ? new Material(sh) { name = n, color = c } : new Material(baseMat) { name = n, color = c };
            foreach (var p in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailAlbedoMap", "_DetailNormalMap", "_ParallaxMap", "_DetailMask", "_SpecGlossMap" }) if (m.HasProperty(p)) m.SetTexture(p, null);
            m.DisableKeyword("_METALLICGLOSSMAP"); m.DisableKeyword("_EMISSION"); m.DisableKeyword("_NORMALMAP"); m.DisableKeyword("_DETAIL_MULX2"); m.DisableKeyword("_PARALLAXMAP");
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.12f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            m.mainTexture = tex; m.mainTextureScale = Vector2.one; m.mainTextureOffset = Vector2.zero;
            Main.created.Add(m);
            return m;
        }
        public static Material SolidMat(Color c, string n) { return CleanMat(BaseMat, n, c, null); }

        void BuildExtras()
        {
            if (BaseMat == null) return;
            if (ropeMat == null) { ropeMat = SolidMat(new Color(0.72f, 0.58f, 0.36f), "RMF_TrapRope"); whiteMat = SolidMat(new Color(0.93f, 0.92f, 0.88f), "RMF_TrapBuoyW"); redMat = SolidMat(new Color(0.8f, 0.18f, 0.15f), "RMF_TrapBuoyR"); }
            var rg = new GameObject("RMF_TrapRope"); rg.transform.SetParent(transform, false);
            rope = rg.AddComponent<LineRenderer>(); rope.sharedMaterial = ropeMat; rope.widthMultiplier = 0.022f; rope.positionCount = 3; rope.useWorldSpace = true;
            rope.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 부표: 흰 원통 + 빨간 띠
            var b = new GameObject("RMF_TrapBuoy"); b.transform.SetParent(transform, false); buoy = b.transform;
            foreach (var part in new[] { new object[] { whiteMat, 0f, 0.11f }, new object[] { redMat, 0.0f, 0.045f } })
            {
                var cy = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(cy.GetComponent<Collider>());
                cy.transform.SetParent(buoy, false);
                float hgt = (float)part[2];
                bool isRed = ReferenceEquals(part[0], redMat);
                cy.transform.localScale = new Vector3(isRed ? 0.142f : 0.14f, hgt * 0.5f, isRed ? 0.142f : 0.14f);
                cy.GetComponent<Renderer>().sharedMaterial = (Material)part[0];
            }
        }

        public static int SlotCount(Inventory inv, string name)
        {
            int n = 0; if (inv == null || inv.allSlots == null) return 0;
            foreach (var s in inv.allSlots) if (s != null && !s.IsEmpty && s.itemInstance != null && s.itemInstance.UniqueName == name) n += s.itemInstance.Amount;
            return n;
        }
        public static string SingleBait(Inventory inv, out bool mixed, out int count)
        {
            mixed = false; count = 0; string found = null;
            foreach (var bn in Baits)
            {
                int c = SlotCount(inv, bn); // 2026-12-14: 무한 자원 모드에서 GetItemCount가 항상 최대값이라 칸을 직접 셈
                if (c <= 0) continue;
                if (found != null) mixed = true; else { found = bn; count = c; }
            }
            return found;
        }
        public static int CatchCount(Inventory inv)
        {
            int n = 0;
            foreach (var s in inv.allSlots)
            {
                if (s == null || s.IsEmpty || s.itemInstance == null || s.itemInstance.baseItem == null) continue;
                var nm = s.itemInstance.baseItem.UniqueName;
                if (CatchNames.Contains(nm) || nm.StartsWith("TrophyFish_")) n += s.itemInstance.Amount;
            }
            return n;
        }

        void Update()
        {
            try
            {
                if (model == null || !Placed) return;
                if (rope == null) BuildExtras();
                if (Time.time > nextWaterCheck) { nextWaterCheck = Time.time + 5f; FindWater(); }
                bool open = st.IsOpen;
                lift = Mathf.MoveTowards(lift, (open || !inWater || ForceUp) ? 1f : 0f, Time.deltaTime * 1.2f);
                var hangPt = transform.position + hangDir * 1.3f; // 칸 가운데에서 1.3m(가장자리 밖 약 0.55m): 뗏목 옆면에 붙어 보이지 않게
                float wy = WaterY(hangPt);
                float bob = Mathf.Sin(Time.time * 1.3f + transform.position.x) * 0.025f;
                if (Time.time < dipUntil) bob -= Mathf.Abs(Mathf.Sin((dipUntil - Time.time) * 9f)) * 0.07f;
                var hangPos = new Vector3(hangPt.x, wy - 0.5f - ModelHeight, hangPt.z);
                var deckPos = transform.TransformPoint(baseLocal);
                // 끌어올릴 때: 물속 -> 수면 위로 올라온 뒤 갑판 가장자리로
                Vector3 pos;
                if (lift < 0.5f) pos = Vector3.Lerp(hangPos, new Vector3(hangPt.x, wy + 0.1f, hangPt.z), lift * 2f);
                else pos = Vector3.Lerp(new Vector3(hangPt.x, wy + 0.1f, hangPt.z), deckPos, (lift - 0.5f) * 2f);
                model.position = pos;
                bool showLine = inWater && lift < 0.999f;
                if (buoy != null)
                {
                    buoy.gameObject.SetActive(inWater && lift < 0.5f);
                    buoy.position = new Vector3(hangPt.x + hangDir.z * 0.15f, wy + bob, hangPt.z - hangDir.x * 0.15f);
                }
                if (rope != null)
                {
                    rope.enabled = showLine;
                    var tie = transform.TransformPoint(new Vector3(0f, PostTop - 0.06f, PostZ));
                    var top = pos + Vector3.up * ModelHeight;
                    rope.SetPosition(0, tie);
                    rope.SetPosition(1, buoy != null && buoy.gameObject.activeSelf ? buoy.position : Vector3.Lerp(tie, top, 0.5f));
                    rope.SetPosition(2, top);
                }
                // 잡힌 순간 표시(모든 사람): 잡은 수가 늘면 물보라 + 참방 한 번 + 부표 톡톡
                if (Time.time > nextPoll)
                {
                    nextPoll = Time.time + 1f;
                    int cc = CatchCount(st.GetInventoryReference());
                    if (lastCatch >= 0 && cc > lastCatch && !open && inWater) Splash(buoy != null ? buoy.position : hangPt);
                    lastCatch = cc;
                }
                if (Raft_Network.IsHost && inWater && !open && Main.Feature("v010") | Main.Feature("v011"))
                {
                    var inv = st.GetInventoryReference();
                    bool mixed; int bc; var bait = SingleBait(inv, out mixed, out bc);
                    bool can = bait != null && !mixed && CatchCount(inv) < MaxCatch; // 2026-12-11: 미끼 칸 하나라 개수 제한은 칸 한도로
                    if (can)
                    {
                        timer -= Time.deltaTime;
                        if (timer <= 0f) { timer = Period; TryCatch(inv, bait); }
                    }
                }
            }
            catch (Exception e) { RmfSafe.Report("RmfTrap.Update", e); enabled = false; }
        }

        public void TryCatch(Inventory inv, string bait)
        {
            int tier = Array.IndexOf(Baits, bait); if (tier < 0) return;
            int n = tier == 0 ? 1 : tier == 1 ? UnityEngine.Random.Range(1, 3) : UnityEngine.Random.Range(2, 4);
            n = Mathf.Min(n, MaxCatch - CatchCount(inv));
            int got = 0;
            for (int i = 0; i < n; i++)
            {
                var it = Roll(tier, bait);
                if (it == null) continue;
                if (inv.AddItem(it.UniqueName, 1) == 0) got++;
            }
            if (got > 0) { inv.RemoveItem(bait, 1); Sync(); }
            Debug.Log("[RaftMoreFoods] 통발 " + bait + " -> " + got + "마리");
        }

        static Item_Base Roll(int tier, string bait)
        {
            if (TrophyChance[tier] > 0f && UnityEngine.Random.value < TrophyChance[tier])
            {
                try
                {
                    var me = RAPI.GetLocalPlayer(); var fb = me != null ? me.GetComponentInChildren<FishingBaitHandler>(true) : null;
                    var bc = fb != null ? fb.baitConnections.FirstOrDefault(x => x.bait != null && x.bait.UniqueName == bait) : null;
                    var t = bc != null && bc.dropper != null ? bc.dropper.GetRandomItem() : null;
                    if (t != null) return t;
                }
                catch { }
            }
            var w = Weights[tier]; float total = w.Sum(), r = UnityEngine.Random.value * total;
            for (int i = 0; i < Fish.Length; i++) { r -= w[i]; if (r <= 0f && w[i] > 0f) return Main.V(Fish[i]); }
            return Main.V(Fish[0]);
        }

        // 방장이 넣은 물고기를 손님에게 보냄: 원래 상자 '닫기' 메시지를 그대로 써서 칸 내용만 맞춤(열려 있지 않으면 닫기 동작은 없음)
        void Sync()
        {
            try
            {
                var hp = RAPI.GetLocalPlayer(); if (hp == null || hp.StorageManager == null) return;
                var msg = new Message_Storage_Close(Messages.StorageManager_Close, hp.StorageManager, st);
                hp.Network.RPC(msg, Target.Other, Steamworks.EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 통발 동기화 실패: " + e.Message); }
        }

        void Splash(Vector3 at)
        {
            dipUntil = Time.time + 1.6f;
            try
            {
                var ws = Resources.FindObjectsOfTypeAll<WaterSplash>().FirstOrDefault(x => Traverse.Create(x).Field("particleSystem").GetValue<ParticleSystem>() != null);
                if (ws == null) return;
                var ps = Traverse.Create(ws).Field("particleSystem").GetValue<ParticleSystem>();
                var go = Object.Instantiate(ps.gameObject, at, Quaternion.identity);
                go.SetActive(true); var p2 = go.GetComponent<ParticleSystem>(); if (p2 != null) p2.Play(true);
                Object.Destroy(go, 4f);
                FMODUnity.RuntimeManager.PlayOneShot(ws.field_downSound, at);
            }
            catch { }
        }

        public string Status()
        {
            if (!Placed) return "";
            var inv = st.GetInventoryReference();
            bool mixed; int bc; var bait = SingleBait(inv, out mixed, out bc);
            int cc = CatchCount(inv);
            var sb = new StringBuilder();
            sb.Append(Main.Lang("통발: 잡은 것 ", "Trap: caught ") + cc + "/" + MaxCatch);
            if (!inWater) return sb.Append(Main.Lang("  ·  바다 쪽 가장자리에 놓아야 잡혀요", "  ·  place it at the edge facing the sea")).ToString();
            if (bait == null) return sb.Append(Main.Lang("  ·  미끼를 넣어 주세요", "  ·  add bait")).ToString();
            if (mixed) return sb.Append(Main.Lang("  ·  같은 미끼만 넣을 수 있어요", "  ·  use only one kind of bait")).ToString();
            
            if (cc >= MaxCatch) return sb.Append(Main.Lang("  ·  가득 찼어요", "  ·  full")).ToString();
            sb.Append(Main.Lang("  ·  미끼 ", "  ·  bait ") + bc);
            if (Raft_Network.IsHost && timer > 0) sb.Append(Main.Lang("  ·  다음 확인 ", "  ·  next check ") + Mathf.FloorToInt(timer / 60) + ":" + Mathf.FloorToInt(timer % 60).ToString("00"));
            return sb.ToString();
        }
    }


    // ------------------------------------------------------------------
    // 2026-12-11 통발 창(사용자 요청): 20칸 중 1번 = 미끼 전용(고기 3종만), 2~5번 자리 = 안내 글, 6~20번 = 잡은 것 15칸. 제목 '통발' + 통발 그림
    // ------------------------------------------------------------------
    // ------------------------------------------------------------------
    // 0.12 갈매기 덫 (2026-12-13 사용자 요청): 볍씨가 들어 있으면 갈매기가 밭·새집보다 먼저 덫으로 와서 앞 발판에 내려앉고,
    // 문으로 걸어 들어가면 문이 내려와 닫히고 잠시 뒤 생 새 다리 2·깃털 6이 쌓임. 약 1분 뒤 문이 다시 열림.
    // 판정은 방장 컴퓨터에서만. 손님은 갈매기 위치(원래 동기화)로 문 여닫힘을 따라 그림
    // ------------------------------------------------------------------
    // ---------------- 0.13 전기 냄비 ----------------
    // 원래 냄비 블록 복제본에서 장작·불만 빼고 배터리 조리대로 바꿈. 모양·재료 칸·냄비·판정은 원본 부품 그대로(epotcheck로 자동 비교).
    // 겉은 원래 냄비 그림을 게임 안에서 읽어 영역별로 금속색으로 다시 칠함(게임 그림을 레포에 넣지 않음). 장식(받침·열판·손잡이·스티커)은 장작 자리 안쪽에만 둠
    public class RmfEPot : MonoBehaviour
    {
        public const int ItemIndex = 23312;
        public const int UsesPerMin = 5; // 2026-12-14 사용자 결정(착즙기와 같음)
        public static Block Proto;
        // 겉 v2 (2026-12-14 사용자 시안: 철제 상판, 두 장 레시피 판, 바닥 막힌 냄비, 전기 받침, 오른쪽 상판 아래 배터리 받침대): Meshy 5부품.
        // 수치는 블록 기준(앞 = -x, 앞에서 볼 때 오른쪽 = -z). 원래 냄비의 기능 부품(재료 칸·뚜껑·국물·실패 요리·효과·판정)은 그대로, 원래 통짜 겉(CookingPot_Bench)만 숨김
        public static Vector3 PotCenter = new Vector3(-0.286f, 0f, -0.006f);
        public static float TableFront = -0.43f, TableBack = 0.47f, TableHalfW = 1.09f, TableTop = 0.735f, NotchR = 0.32f, NotchDepth = 0.444f;
        public static float PotR = 0.265f, RimY = 0.735f, StoveR = 0.276f, StoveGap = 0.036f, CoilR = 0.15f, CableR = 0.011f;
        // 받침대: 배터리 몸통(21~23 x 31~34cm, 높이 최대 39cm)이 옆 테(높이 12cm) 사이·뒤판 앞에 들어가게 넓힘(2026-12-14 사용자 지적: 옆 테 침범)
        // 2026-12-14 두 번째 지적(너무 넓어 배터리가 작아 보임): 옆 브래킷 안쪽 폭을 배터리 몸통+1cm(약 24cm)에 맞춰 거의 같은 배율로 줄임(소켓이 찌그러지지 않게)
        public static Vector3 DockCenter = new Vector3(-0.163f, 0f, -0.624f); public static float DockW = 0.436f, DockD = 0.409f, DockH = 0.24f, DockSide = 0.035f, DockFront = 0.045f, SockScale = 0.11f; // 2026-12-14 세 번째: 틀 둘레 고르게(옆 3.5cm, 앞 4.5cm)
        // TableMapTop: 상판 모델 맨 위(볼트·테두리) 높이. 평평한 면이 원래 냄비 상판(0.735)과 같게 조금 높임(epotslots 측정: 1.3cm 낮았음, 2026-12-14)
        public static float TableMapTop = 0.748f;
        public static float BoardX = 0.45f, BoardW = 2.07f, BoardTop = 1.40f, BoardThick = 0.05f, BoardFace = 0.45f, PaperGap = 0.004f; // 2026-12-14 비판 검토: 판 테두리(두께 앞 50%)도 종이 뒤로, 상판 뒤로 덜 튀어나오게 얇게 // BoardX는 종이를 못 찾을 때만 씀
        public static Vector3 BatteryPos = new Vector3(-0.17f, 0.117f, -0.62f), BatteryRot = Vector3.zero; // 바닥이 받침대 판 윗면(3cm)에 닿게 // BatteryRot = 착즙기 원래 자세(바로 선 자세)에 더하는 회전
        public static Quaternion BatteryBase = Quaternion.identity; // 착즙기 블록 안 배터리 자세. 눕히면 RMB 배터리가 옆면을 바닥으로 알고 크게 맞춰짐(2026-12-14 사용자 지적)
        public static Quaternion BatteryRotQ() { return Quaternion.Euler(BatteryRot) * BatteryBase; }
        public static float BatteryScale = 1f;
        public static Color Tint = Color.white, Navy = new Color(0.17f, 0.23f, 0.37f), CoilGlow = new Color(1f, 0.33f, 0.07f);
        public static float Metallic = 0.25f, Gloss = 0.35f, WaterDrop = -0.006f;
        // Meshy 모델 안 기준값(모델 좌표, 앞 = +z): 상판 홈 반지름·홈 끝·홈 띠 폭, 냄비 몸통 반지름·테·몸통 바닥, 받침 몸통 반지름, 전선 꽂는 곳
        const float TNotchR = 0.225f, TNotchBack = 0.162f, TBand = 0.36f, PBodyR = 0.808f, PRimY = 0.729f, PBodyBot = -0.461f, SBodyR = 0.95f;
        static readonly Vector3 StoveSocket = new Vector3(-0.83f, -0.277f, 0.60f), DockSocket = new Vector3(0.611f, -0.506f, 0.771f); // 받침대 앞 왼쪽 둥근 소켓 가운데·윗면(모델 좌표)
        static Material coilMat, cableMat, plugMat;
        static Mesh cylMesh;

        CookingTable_Juicer juicer; Renderer coil; MaterialPropertyBlock mpb; float glow = -1f;

        void Start() { juicer = GetComponent<CookingTable_Juicer>(); FindCoil(); }
        void FindCoil() { var c = transform.Find("RMF_EPotDeco/Coil"); coil = c != null ? c.GetComponent<Renderer>() : null; glow = -1f; }
        public static bool Cooking(CookingTable_Juicer j) { return j != null && j.battery != null && j.battery.CanGiveElectricity && j.CurrentRecipe != null && j.Portions == 0; }
        void Update()
        {
            if (juicer == null) return;
            if (coil == null) { FindCoil(); if (coil == null) return; }
            float t = Cooking(juicer) ? 1f : 0f;
            if (glow == t) return;
            glow = glow < 0f ? t : Mathf.MoveTowards(glow, t, Time.deltaTime * (t > 0f ? 0.7f : 0.4f));
            coil.enabled = glow > 0.01f;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            coil.GetPropertyBlock(mpb); mpb.SetColor("_EmissionColor", CoilGlow * (glow * 2.4f)); coil.SetPropertyBlock(mpb);
        }

        public static bool Build(Block nb, Block jsrc)
        {
            var go = nb.gameObject;
            var pot = go.GetComponent<CookingTable_Pot>();
            var jsTable = jsrc.GetComponentInChildren<CookingTable_Juicer>(true);
            if (pot == null || jsTable == null || jsTable.battery == null) { Debug.LogWarning("[RaftMoreFoods] 전기 냄비: 원본 부품 없음 pot=" + (pot != null) + " juicer=" + (jsTable != null)); return false; }
            // 1) 요리 동작: 냄비(장작) -> 배터리 조리대. 원래 냄비 값(레시피 종류·국물 모델·효과·소리·동작·그릇)을 그대로 옮김
            var vals = new List<KeyValuePair<System.Reflection.FieldInfo, object>>();
            for (var t = typeof(CookingTable); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
                foreach (var f in t.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
                    vals.Add(new KeyValuePair<System.Reflection.FieldInfo, object>(f, f.GetValue(pot)));
            Object.DestroyImmediate(pot);
            var j = go.AddComponent<CookingTable_Juicer>();
            int copied = 0;
            foreach (var kv in vals) { try { kv.Key.SetValue(j, kv.Value); copied++; } catch { } }
            j.cookingType = CookingRecipeType.CookingPot;
            var jt = Traverse.Create(j);
            jt.Field("batteryUsesPerMin").SetValue(UsesPerMin);
            jt.Field("eventEmitter_juicerActive").SetValue(null); // 착즙기 모터 소리는 없음(끓는 소리는 원래 냄비 것 그대로)
            // 2) 배터리 받침: 착즙기와 같은 배터리 부품(배터리 모델·받침·잔량 불빛·넣기/빼기)을 복사
            var bgo = Object.Instantiate(jsTable.battery.gameObject, go.transform, false);
            bgo.name = "RMF_EPotBattery";
            BatteryBase = Quaternion.Inverse(jsrc.transform.rotation) * jsTable.battery.transform.rotation;
            bgo.transform.localPosition = BatteryPos; bgo.transform.localRotation = BatteryRotQ(); bgo.transform.localScale = Vector3.one * BatteryScale;
            var bat = bgo.GetComponent<Battery>();
            Traverse.Create(bat).Field("networkBehaviourID").SetValue(j);
            j.battery = bat;
            // 3) 장작 자리: 장작 6개·장작 넣기 기능을 빼고, 같은 크기의 막는 판정은 남김(부피 유지). 그 판정을 보면 배터리를 가리킴
            var fuelNet = go.GetComponentInChildren<FuelNetwork>(true);
            if (fuelNet != null)
            {
                var fgo = fuelNet.gameObject;
                for (int i = fgo.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(fgo.transform.GetChild(i).gameObject);
                Object.DestroyImmediate(fuelNet);
                var fu = fgo.GetComponent<Fuel>(); if (fu != null) Object.DestroyImmediate(fu);
                var ri = fgo.GetComponent<RaycastInteractable>(); if (ri != null) Object.DestroyImmediate(ri);
                fgo.AddComponent<RaycastInteractable_Redirect>().SetRaycastInteractableTarget(bgo.GetComponent<RaycastInteractable>());
                fgo.name = "RMF_EPotBase";
            }
            else Debug.LogWarning("[RaftMoreFoods] 전기 냄비: 장작 자리 없음");
            foreach (var n in new[] { "Fire_v2", "FireEmitter_Cookingstand" }) { var t = go.transform.Find(n); if (t != null) Object.DestroyImmediate(t.gameObject); }
            // 4) 겉: 원래 통짜 겉은 숨기고 Meshy 5부품. 뚜껑·국물·실패 요리·물은 원래 그대로
            BuildDeco(go.transform);
            go.AddComponent<RmfEPot>();
            Debug.Log("[RaftMoreFoods] 전기 냄비 만듦: 값 " + copied + "/" + vals.Count + "개 옮김, 배터리 분당 " + UsesPerMin);
            return true;
        }

        static Mesh Prim(PrimitiveType p)
        {
            var g = GameObject.CreatePrimitive(p); var m = g.GetComponent<MeshFilter>().sharedMesh; Object.DestroyImmediate(g); return m;
        }
        static GameObject Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 rot, Vector3 scale, int layer)
        {
            var g = new GameObject(name); g.layer = layer; g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localEulerAngles = rot; g.transform.localScale = scale;
            g.AddComponent<MeshFilter>().sharedMesh = mesh; g.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return g;
        }
        static Material Metal(string n, Color c, float metallic, float gloss, Texture tex)
        {
            if (RmfTrap.BaseMat == null)
                RmfTrap.BaseMat = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(x => x != null && x.shader != null && x.shader.name == "Standard" && x.HasProperty("_MainTex") && !x.name.StartsWith("RMF_"));
            var m = RmfTrap.CleanMat(RmfTrap.BaseMat, n, c, tex);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", gloss);
            return m;
        }
        static Texture2D MakeTex(string n, int s, Func<float, float, Color> f, bool linear)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, true, linear); t.name = n; t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[s * s];
            for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) px[y * s + x] = f((x + 0.5f) / s * 2f - 1f, (y + 0.5f) / s * 2f - 1f);
            t.SetPixels(px); t.Apply(true); Main.created.Add(t); return t;
        }
        // 열판 코일: 바깥에서 안으로 도는 줄(나선). 줄만 빛남
        static float CoilLine(float u, float v)
        {
            float r = Mathf.Sqrt(u * u + v * v); if (r < 0.16f || r > 0.86f) return 0f;
            float th = Mathf.Atan2(v, u) / (Mathf.PI * 2f);
            float k = r * 5.2f - th; k -= Mathf.Floor(k);
            return Mathf.Clamp01(1f - Mathf.Abs(k - 0.5f) * 5.5f);
        }
        static void EnsureMats()
        {
            if (cylMesh == null) cylMesh = Prim(PrimitiveType.Cylinder);
            if (cableMat == null) cableMat = Metal("RMF_EPotCableMat", new Color(0.07f, 0.07f, 0.08f), 0f, 0.45f, null);
            if (plugMat == null) plugMat = Metal("RMF_EPotPlugMat", new Color(0.36f, 0.37f, 0.40f), 0.7f, 0.5f, null);
            if (coilMat == null)
            {
                var ct = MakeTex("RMF_EPotCoil", 128, (u, v) => { float l = CoilLine(u, v); return new Color(l, l, l, 1f); }, false);
                coilMat = Metal("RMF_EPotCoilMat", new Color(0.25f, 0.12f, 0.06f), 0.3f, 0.35f, ct);
                coilMat.EnableKeyword("_EMISSION"); coilMat.SetTexture("_EmissionMap", ct); coilMat.SetColor("_EmissionColor", Color.black);
                coilMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
        }
        // 모델 정점을 블록 기준 자리로 옮김(늘림·줄임 포함). 면 방향은 변환의 역전치로 다시 계산
        static Mesh FitMesh(Mesh src, string name, Func<Vector3, Vector3> map)
        {
            var v = src.vertices; var n = src.normals; bool hasN = n != null && n.Length == v.Length;
            var nv = new Vector3[v.Length]; var nn = hasN ? new Vector3[v.Length] : null; const float e = 0.002f;
            for (int i = 0; i < v.Length; i++)
            {
                var q = map(v[i]); nv[i] = q;
                if (!hasN) continue;
                var a = map(v[i] + new Vector3(e, 0f, 0f)) - q; var b = map(v[i] + new Vector3(0f, e, 0f)) - q; var c = map(v[i] + new Vector3(0f, 0f, e)) - q;
                var w = Vector3.Cross(b, c) * n[i].x + Vector3.Cross(c, a) * n[i].y + Vector3.Cross(a, b) * n[i].z;
                w /= e * e; // 작은 벡터는 Unity normalized가 0을 돌려줌(면 방향 0 -> 검게 보임, epotmesh로 확인) -> 먼저 키움
                float wl = w.magnitude; nn[i] = wl > 1e-6f ? w / wl : n[i];
            }
            var m = new Mesh { name = name }; if (v.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = nv; m.uv = src.uv; m.triangles = src.triangles; if (hasN) m.normals = nn; else m.RecalculateNormals();
            m.RecalculateBounds(); Main.created.Add(m); return m;
        }
        static Material PartMat(string n, Texture2D tex) { return Metal("RMF_EPot" + n + "Mat", Tint, Metallic, Gloss, tex); }
        // 원래 통짜 겉에서 물(그림 좌표 원 안 삼각형)만 떼어 냄: 쉬는 냄비에 원래처럼 물이 보이게. 게임 메시를 게임 안에서만 씀
        static Mesh WaterMesh(Mesh bench)
        {
            var uv = bench.uv; var v = bench.vertices; var n = bench.normals; var t = bench.triangles;
            if (uv == null || uv.Length != v.Length || t == null || t.Length == 0) return null;
            var c = new Vector2(473f / 1024f, 1f - 268f / 1024f); float r = 80f / 1024f;
            var map = new Dictionary<int, int>(); var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>(); var nt = new List<int>();
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                bool ok = true; for (int k = 0; k < 3; k++) if ((uv[t[i + k]] - c).magnitude > r) { ok = false; break; }
                if (!ok) continue;
                for (int k = 0; k < 3; k++)
                {
                    int a = t[i + k], b; if (!map.TryGetValue(a, out b)) { b = nv.Count; map[a] = b; nv.Add(v[a]); nn.Add(n != null && n.Length > a ? n[a] : Vector3.up); nu.Add(uv[a]); }
                    nt.Add(b);
                }
            }
            if (nt.Count == 0) return null;
            var m = new Mesh { name = "RMF_EPotWater" }; m.SetVertices(nv); m.SetNormals(nn); m.SetUVs(0, nu); m.SetTriangles(nt, 0); m.RecalculateBounds(); Main.created.Add(m); return m;
        }
        // 물 원판: 원래 재질 그림의 물 부분(가운데 473,268 반지름 78, 1024 기준)을 씀. 게임 메시를 못 읽을 때
        static Mesh WaterDisc(float r)
        {
            const int seg = 32; var v = new List<Vector3> { Vector3.zero }; var uv = new List<Vector2> { new Vector2(473f / 1024f, 1f - 268f / 1024f) }; var nm = new List<Vector3> { Vector3.up }; var t = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg; v.Add(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); nm.Add(Vector3.up);
                uv.Add(new Vector2((473f + Mathf.Cos(a) * 70f) / 1024f, 1f - (268f + Mathf.Sin(a) * 70f) / 1024f));
                t.Add(0); t.Add(1 + (i + 1) % seg); t.Add(1 + i);
            }
            var m = new Mesh { name = "RMF_EPotWaterDisc" }; m.SetVertices(v); m.SetNormals(nm); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); Main.created.Add(m); return m;
        }
        // 전선: 점들을 부드럽게 잇는 관
        static Mesh TubeMesh(Vector3[] pts, float r)
        {
            var path = new List<Vector3>();
            for (int i = 0; i < pts.Length - 1; i++)
            {
                Vector3 p0 = pts[Mathf.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(i + 2, pts.Length - 1)];
                for (int s = 0; s < 10; s++)
                {
                    float u = s / 10f, u2 = u * u, u3 = u2 * u;
                    path.Add(0.5f * (2f * p1 + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3));
                }
            }
            path.Add(pts[pts.Length - 1]);
            const int sides = 8; var v = new List<Vector3>(); var nm = new List<Vector3>(); var tr = new List<int>(); var prev = Vector3.zero;
            for (int i = 0; i < path.Count; i++)
            {
                var tan = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                var nrm = i == 0 ? Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right).normalized : (prev - tan * Vector3.Dot(prev, tan)).normalized;
                prev = nrm; var bin = Vector3.Cross(tan, nrm);
                for (int k = 0; k < sides; k++) { float a = k * Mathf.PI * 2f / sides; var dir = nrm * Mathf.Cos(a) + bin * Mathf.Sin(a); v.Add(path[i] + dir * r); nm.Add(dir); }
                if (i > 0) for (int k = 0; k < sides; k++) { int a0 = (i - 1) * sides + k, a1 = (i - 1) * sides + (k + 1) % sides, b0 = i * sides + k, b1 = i * sides + (k + 1) % sides; tr.Add(a0); tr.Add(a1); tr.Add(b0); tr.Add(a1); tr.Add(b1); tr.Add(b0); }
            }
            var m = new Mesh { name = "RMF_EPotCable" }; m.SetVertices(v); m.SetNormals(nm); m.SetTriangles(tr, 0); m.RecalculateBounds(); Main.created.Add(m); return m;
        }
        public static string LastBuild = "", trayInfo = "";
        static readonly Dictionary<int, KeyValuePair<Vector3, Vector3>> trayOrig = new Dictionary<int, KeyValuePair<Vector3, Vector3>>();
        const float DockBackZ = -0.769f; // 받침대 뒤판 앞면(모델 좌표)
        public static Bounds BlockBounds(Transform root, Renderer r)
        {
            var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) return new Bounds();
            var mb = mf.sharedMesh.bounds; var m = root.worldToLocalMatrix * r.transform.localToWorldMatrix; var o = new Bounds(m.MultiplyPoint3x4(mb.center), Vector3.zero);
            for (int q = 0; q < 8; q++) o.Encapsulate(m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((q & 1) == 0 ? -1 : 1, (q & 2) == 0 ? -1 : 1, (q & 4) == 0 ? -1 : 1))));
            return o;
        }
        public static void BuildDeco(Transform root)
        {
            EnsureMats();
            var old = root.Find("RMF_EPotDeco"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var bench = root.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(x => x.name == "CookingPot_Bench");
            int layer = bench != null ? bench.gameObject.layer : root.gameObject.layer;
            var tg = Models.LoadGlb("epot_table"); var bg = Models.LoadGlb("epot_board"); var pg = Models.LoadGlb("epot_pot"); var sg = Models.LoadGlb("epot_stove"); var dg = Models.LoadGlb("epot_dock");
            if (tg == null || bg == null || pg == null || sg == null || dg == null)
            {
                LastBuild = "모델 없음 table=" + (tg != null) + " board=" + (bg != null) + " pot=" + (pg != null) + " stove=" + (sg != null) + " dock=" + (dg != null);
                Debug.LogWarning("[RaftMoreFoods] 전기 냄비 " + LastBuild); return; // 원래 겉 그대로(숨기지 않음)
            }
            var d = new GameObject("RMF_EPotDeco"); d.layer = layer; d.transform.SetParent(root, false);
            string water = "-";
            if (bench != null)
            {
                bench.enabled = false;
                var ow = bench.transform.Find("RMF_EPotWater"); if (ow != null) Object.DestroyImmediate(ow.gameObject);
                try
                {
                    var bmf = bench.GetComponent<MeshFilter>(); var wm = bmf != null && bmf.sharedMesh != null && bmf.sharedMesh.isReadable ? WaterMesh(bmf.sharedMesh) : null;
                    if (wm != null) { Part(bench.transform, "RMF_EPotWater", wm, bench.sharedMaterial, Vector3.zero, Vector3.zero, Vector3.one, layer); water = wm.vertexCount + "점"; }
                    else
                    {
                        var stew = root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(x => x.name == "CookingPot_Stew");
                        if (stew != null && stew.sharedMesh != null)
                        {
                            var sbn = stew.sharedMesh.bounds; var lp = bench.transform.InverseTransformPoint(stew.transform.TransformPoint(sbn.center));
                            Part(bench.transform, "RMF_EPotWater", WaterDisc(Mathf.Max(sbn.extents.x, sbn.extents.z)), bench.sharedMaterial, lp + Vector3.up * WaterDrop, Vector3.zero, Vector3.one, layer);
                            water = "원판 y=" + root.InverseTransformPoint(bench.transform.TransformPoint(lp)).y.ToString("F3") + " r=" + Mathf.Max(sbn.extents.x, sbn.extents.z).ToString("F3");
                        }
                        else water = "없음";
                    }
                }
                catch (Exception e) { water = "실패 " + e.Message; }
            }
            // 상판: 폭은 홈 둘레 띠를 넓히고 나머지는 거의 그대로, 깊이는 홈 앞쪽은 거의 그대로·뒤쪽만 줄임(홈이 원래 냄비를 감싸게)
            var tb = tg.mesh.bounds; float kBand = NotchR / TNotchR, wOut = (TableHalfW - TBand * kBand) / (tb.max.x - TBand);
            float kF = NotchDepth / (tb.max.z - TNotchBack), kB = (TableBack - TableFront - NotchDepth) / (TNotchBack - tb.min.z);
            Func<Vector3, Vector3> mapT = p =>
            {
                float ax = Mathf.Abs(p.x), gz = ax <= TBand ? ax * kBand : TBand * kBand + (ax - TBand) * wOut;
                float dd = p.z >= TNotchBack ? (tb.max.z - p.z) * kF : NotchDepth + (TNotchBack - p.z) * kB;
                return new Vector3(TableFront + dd, (p.y - tb.min.y) / tb.size.y * TableMapTop, Mathf.Sign(p.x) * gz);
            };
            // 레시피 종이는 따로 놓는 블록이라 원래 판의 충돌 상자 앞면에 붙음. 판 안쪽 면(모델 두께의 앞 BoardFace 지점)을 그 앞면 바로 뒤에 둠(2026-12-14 사용자 지적: 종이가 판 속에 묻힘)
            float boardX = BoardX; string paperInfo = "판 충돌 없음";
            {
                float front = float.MaxValue; int pc = 0;
                foreach (var col in root.GetComponentsInChildren<Collider>(true))
                {
                    var bx = col as BoxCollider; if (col.isTrigger || bx == null) continue; // 원형(꺼진 상태)에선 col.bounds가 0이라 상자 값으로 직접 계산
                    var mm = root.worldToLocalMatrix * bx.transform.localToWorldMatrix; var lb = new Bounds(mm.MultiplyPoint3x4(bx.center), Vector3.zero);
                    for (int q = 0; q < 8; q++) lb.Encapsulate(mm.MultiplyPoint3x4(bx.center + Vector3.Scale(bx.size * 0.5f, new Vector3((q & 1) == 0 ? -1 : 1, (q & 2) == 0 ? -1 : 1, (q & 4) == 0 ? -1 : 1))));
                    if (lb.max.y < TableTop + 0.3f || lb.size.z < 0.4f || lb.size.x > 0.1f) continue; // 상판 위로 솟은 넓고 얇은 판(레시피가 붙는 buildquad·wall)만
                    front = Mathf.Min(front, lb.min.x); pc++;
                    paperInfo = "판 충돌 " + pc + "개 앞면 x=" + front.ToString("F3") + " (" + col.name + " y" + lb.min.y.ToString("F2") + "~" + lb.max.y.ToString("F2") + " 두께 " + lb.size.x.ToString("F3") + ")";
                }
                if (pc > 0) boardX = front + PaperGap + BoardFace * BoardThick;
            }
            var bb = bg.mesh.bounds;
            Func<Vector3, Vector3> mapB = p => new Vector3(boardX - (p.z - bb.center.z) / bb.size.z * BoardThick, TableTop - 0.01f + (p.y - bb.min.y) / bb.size.y * (BoardTop - TableTop + 0.01f), (p.x - bb.center.x) / bb.size.x * BoardW);
            float ps = PotR / PBodyR, potBottom = RimY + (PBodyBot - PRimY) * ps;
            Func<Vector3, Vector3> mapP = p => new Vector3(PotCenter.x - p.z * ps, RimY + (p.y - PRimY) * ps, PotCenter.z + p.x * ps);
            var sb = sg.mesh.bounds; float sxz = StoveR / SBodyR, stoveTop = potBottom - StoveGap, sy = stoveTop / sb.size.y;
            Func<Vector3, Vector3> mapS = p => new Vector3(PotCenter.x - (p.z - sb.center.z) * sxz, (p.y - sb.min.y) * sy, PotCenter.z + (p.x - sb.center.x) * sxz);
            Part(d.transform, "Table", FitMesh(tg.mesh, "RMF_EPotTable", mapT), PartMat("Table", tg.tex), Vector3.zero, Vector3.zero, Vector3.one, layer);
            Part(d.transform, "Board", FitMesh(bg.mesh, "RMF_EPotBoard", mapB), PartMat("Board", bg.tex), Vector3.zero, Vector3.zero, Vector3.one, layer);
            Part(d.transform, "Pot", FitMesh(pg.mesh, "RMF_EPotPot", mapP), PartMat("Pot", pg.tex), Vector3.zero, Vector3.zero, Vector3.one, layer);
            Part(d.transform, "Stove", FitMesh(sg.mesh, "RMF_EPotStove", mapS), PartMat("Stove", sg.tex), Vector3.zero, Vector3.zero, Vector3.one, layer);
            // 열판 빛: 요리 중에만 켜짐(받침 위, 냄비 바닥과의 틈으로 보임)
            Part(d.transform, "Coil", cylMesh, coilMat, new Vector3(PotCenter.x, stoveTop + 0.002f, PotCenter.z), Vector3.zero, new Vector3(CoilR * 2f, 0.0015f, CoilR * 2f), layer).GetComponent<Renderer>().enabled = false;
            // 배터리 칸: 착즙기 자세 그대로, 배터리 틀(잔량 불빛 쟁반)은 원래 길이·원래 자리(배터리가 꼭 맞게 들어감)
            var bt = root.Find("RMF_EPotBattery"); Bounds tray = new Bounds(new Vector3(-0.129f, 0.098f, -0.617f), new Vector3(0.42f, 0.136f, 0.22f));
            if (bt != null)
            {
                bt.localPosition = BatteryPos; bt.localRotation = BatteryRotQ(); bt.localScale = Vector3.one * BatteryScale;
                foreach (var hr in bt.GetComponentsInChildren<MeshRenderer>(true).Where(x => x.name.StartsWith("Battery_Holder")))
                {
                    hr.enabled = true; var ht = hr.transform; int hid = ht.GetInstanceID();
                    if (!trayOrig.ContainsKey(hid)) trayOrig[hid] = new KeyValuePair<Vector3, Vector3>(ht.localPosition, ht.localScale);
                    ht.localPosition = trayOrig[hid].Key; ht.localScale = trayOrig[hid].Value;
                    var hb = BlockBounds(root, hr); if (hb.size.x > 0.05f) tray = hb;
                }
            }
            // 받침대: 틀 둘레에 고르게(옆 DockSide, 앞 DockFront, 뒤판은 틀 바로 뒤). 옆 브래킷·테는 얇게 줄이고, 소켓은 둥근 모양 그대로 앞 왼쪽 구석에
            var db = dg.mesh.bounds; float sdH = DockH / db.size.y;
            const float xi = 0.488f, zb = -0.769f, sockR = 0.17f; var sockC = new Vector3(DockSocket.x, 0f, DockSocket.z);
            float plateTopM = db.min.y + db.size.y * 0.12f, plateTop = (plateTopM - db.min.y) * sdH;
            float kIn = (tray.extents.z + 0.004f) / xi, kOut = Mathf.Max(0.01f, DockSide - 0.004f) / (db.max.x - xi);
            float backX = tray.max.x + 0.006f, frontX = tray.min.x - DockFront, kD = (backX - frontX) / (db.max.z - zb), kBk = 0.2f, cz = tray.center.z;
            var sockT = new Vector3(frontX + DockFront * 0.5f, plateTop, tray.max.z - 0.035f);
            Func<Vector3, Vector3> mapD = p =>
            {
                if (p.y > plateTopM + 0.005f && new Vector2(p.x - sockC.x, p.z - sockC.z).magnitude < sockR)
                    return new Vector3(sockT.x - (p.z - sockC.z) * SockScale, plateTop + (p.y - plateTopM) * SockScale, sockT.z + (p.x - sockC.x) * SockScale);
                float ax = Mathf.Abs(p.x), w = ax <= xi ? ax * kIn : xi * kIn + (ax - xi) * kOut;
                float x = p.z >= zb ? backX - (p.z - zb) * kD : backX + (zb - p.z) * kBk;
                return new Vector3(x, (p.y - db.min.y) * sdH, cz + Mathf.Sign(p.x) * w);
            };
            Part(d.transform, "Dock", FitMesh(dg.mesh, "RMF_EPotDock", mapD), PartMat("Dock", dg.tex), Vector3.zero, Vector3.zero, Vector3.one, layer);
            // 전선: 받침 오른쪽 꽂는 곳 -> 바닥 -> 받침대 판 가장자리 위로 넘어 -> 받침대 소켓에 꽂힌 플러그 위
            var a0 = mapS(StoveSocket); var out0 = new Vector3(a0.x - PotCenter.x, 0f, a0.z - PotCenter.z).normalized;
            var sock = sockT + Vector3.up * ((DockSocket.y - plateTopM) * SockScale); float plugH = 0.028f, plugR = 0.011f; var a3 = sock + Vector3.up * plugH;
            float edgeZ = mapD(new Vector3(db.max.x, plateTopM - 0.01f, 0f)).z;
            var c0 = a0 + out0 * 0.03f; var c1 = new Vector3(c0.x + out0.x * 0.06f, CableR + 0.003f, c0.z + out0.z * 0.06f);
            var c3 = new Vector3(a3.x - 0.008f, a3.y + 0.03f, a3.z + 0.015f);
            var c2 = new Vector3(sock.x - 0.02f, plateTop + CableR + 0.018f, edgeZ + 0.012f);
            var cF = new Vector3(sock.x - 0.045f, CableR + 0.003f, edgeZ + 0.06f);
            Part(d.transform, "Cable", TubeMesh(new[] { a0, c0, c1, cF, c2, c3, a3 }, CableR), cableMat, Vector3.zero, Vector3.zero, Vector3.one, layer);
            Part(d.transform, "PlugS", cylMesh, plugMat, a0 + out0 * 0.008f, Quaternion.FromToRotation(Vector3.up, out0).eulerAngles, new Vector3(CableR * 3f, 0.01f, CableR * 3f), layer);
            // 받침대 플러그: 소켓 위에 선 고무 몸통 + 금속 테(꽂힌 모양)
            Part(d.transform, "PlugD", cylMesh, cableMat, sock + Vector3.up * (plugH * 0.5f), Vector3.zero, new Vector3(plugR * 2f, plugH * 0.5f, plugR * 2f), layer);
            Part(d.transform, "PlugDRing", cylMesh, plugMat, sock + Vector3.up * 0.003f, Vector3.zero, new Vector3(plugR * 2.6f, 0.003f, plugR * 2.6f), layer);
            trayInfo = "틀 " + tray.min.ToString("F3") + "~" + tray.max.ToString("F3") + " 받침 앞 " + frontX.ToString("F3") + " 뒤판 " + backX.ToString("F3") + " 옆 " + (cz - tray.extents.z - DockSide).ToString("F3") + "~" + (cz + tray.extents.z + DockSide).ToString("F3") + " 소켓 " + sock.ToString("F3");
            LastBuild = trayInfo + ", " + paperInfo + " 판 x=" + boardX.ToString("F3") + ", 물 " + water + ", 냄비 바닥 " + potBottom.ToString("F3") + " 안쪽 바닥 " + (RimY + (0.098f - PRimY) * ps).ToString("F3") + ", 받침 위 " + stoveTop.ToString("F3") + ", 전선 " + a0.ToString("F3") + "->" + a3.ToString("F3");
        }

        // ----- 아이콘: 원래 냄비 아이콘을 금속색으로, 불은 전기 빛으로, 오른쪽 아래 번개 표시 -----
        static bool InPoly(float x, float y, Vector2[] p)
        {
            bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                if (((p[i].y > y) != (p[j].y > y)) && (x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x)) inside = !inside;
            return inside;
        }
        public static Sprite MakeIcon(Sprite sp)
        {
            try
            {
                if (sp == null) return null;
                var r = sp.textureRect; var src = sp.texture;
                var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(src, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
                int w = (int)r.width, h = (int)r.height;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(r.x, r.y, r.width, r.height), 0, 0); t.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                var px = t.GetPixels();
                for (int i = 0; i < px.Length; i++)
                {
                    var c = px[i]; if (c.a < 0.05f) continue;
                    float hh, ss, vv; Color.RGBToHSV(c, out hh, out ss, out vv);
                    if (ss > 0.22f && (hh < 0.15f || hh > 0.93f))
                    {
                        if (vv > 0.62f && ss > 0.4f) continue; // 불빛은 그대로(게임 안 열판도 주황으로 빛남)
                        var n = Navy * (0.55f + 0.9f * vv);
                        px[i] = new Color(n.r, n.g, n.b, c.a);
                    }
                }
                // 번개 표시(오른쪽 아래 42%)
                var bolt = new[] { new Vector2(0.58f, 0.97f), new Vector2(0.22f, 0.45f), new Vector2(0.47f, 0.45f), new Vector2(0.36f, 0.03f), new Vector2(0.80f, 0.60f), new Vector2(0.54f, 0.60f), new Vector2(0.70f, 0.97f) };
                float bs = 0.44f, bx0 = 1f - bs, by0 = 0f;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float u = ((x + 0.5f) / w - bx0) / bs, v = ((y + 0.5f) / h - by0) / bs;
                        if (u < 0f || u > 1f || v < 0f || v > 1f) continue;
                        float dc = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f));
                        int i = y * w + x;
                        if (dc < 0.48f) px[i] = dc > 0.41f ? new Color(0.35f, 0.85f, 1f, 1f) : new Color(0.10f, 0.14f, 0.24f, 1f);
                        if (InPoly(u, v, bolt)) px[i] = new Color(1f, 0.85f, 0.15f, 1f);
                    }
                t.SetPixels(px); t.Apply(); t.name = "RMF_epot_icon"; Main.created.Add(t);
                var ns = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), sp.pixelsPerUnit); ns.name = "RMF_epot_icon"; Main.created.Add(ns);
                return ns;
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 전기 냄비 아이콘 실패: " + e.Message); return null; }
        }

        // ----- 점검: 원래 냄비와 같은지 자동 비교 -----
        static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent)
            {
                int k = 0; if (x.parent != null) for (int i = 0; i < x.GetSiblingIndex(); i++) if (x.parent.GetChild(i).name == x.name) k++;
                parts.Insert(0, x.name + "#" + k);
            }
            return string.Join("/", parts.ToArray());
        }
        static bool Removed(string p) { return p.StartsWith("Fuel#0/") || p.StartsWith("Fire_v2#0") || p.StartsWith("FireEmitter_Cookingstand#0"); }
        static string MapPath(string p) { return p.StartsWith("Fuel#0") ? "RMF_EPotBase#0" + p.Substring(6) : p; }
        static readonly HashSet<string> ExpectedComp = new HashSet<string> { "CookingTable_Pot", "CookingTable_Juicer", "Fuel", "FuelNetwork", "RaycastInteractable", "RaycastInteractable_Redirect", "RmfEPot" };
        static Bounds MeshBounds(Transform root, bool onlyOriginal, out int n)
        {
            n = 0; var b = new Bounds(); bool any = false;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue; var mr = mf.GetComponent<MeshRenderer>(); if (mr == null || !mr.enabled) continue;
                bool act = true; for (var x = mf.transform; x != null && x != root; x = x.parent) if (!x.gameObject.activeSelf) { act = false; break; }
                if (!act) continue;
                var mb = mf.sharedMesh.bounds; var m = root.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
                n++;
            }
            return b;
        }
        public static int Compare(Transform ro, Transform rn, StringBuilder log, string label)
        {
            int diffs = 0, checkedN = 0; const float eps = 0.0005f;
            var nmap = new Dictionary<string, Transform>();
            foreach (var t in rn.GetComponentsInChildren<Transform>(true)) if (t != rn) nmap[PathOf(t, rn)] = t;
            Action<string> D = s => { diffs++; if (diffs <= 40) log.AppendLine("  차이 " + s); };
            foreach (var o in ro.GetComponentsInChildren<Transform>(true))
            {
                if (o == ro) continue;
                var p = PathOf(o, ro); if (Removed(p)) continue;
                Transform n; if (!nmap.TryGetValue(MapPath(p), out n)) { D(p + " 없음"); continue; }
                checkedN++;
                var po = ro.InverseTransformPoint(o.position); var pn = rn.InverseTransformPoint(n.position);
                if ((po - pn).magnitude > eps) D(p + " 위치 " + po.ToString("F4") + " -> " + pn.ToString("F4"));
                var qo = Quaternion.Inverse(ro.rotation) * o.rotation; var qn = Quaternion.Inverse(rn.rotation) * n.rotation;
                if (Quaternion.Angle(qo, qn) > 0.01f) D(p + " 회전 " + qo.eulerAngles.ToString("F2") + " -> " + qn.eulerAngles.ToString("F2"));
                if ((o.lossyScale - n.lossyScale).magnitude > eps) D(p + " 크기 " + o.lossyScale.ToString("F4") + " -> " + n.lossyScale.ToString("F4"));
                if (o.gameObject.activeSelf != n.gameObject.activeSelf) D(p + " 켜짐 " + o.gameObject.activeSelf + " -> " + n.gameObject.activeSelf);
                if (o.gameObject.layer != n.gameObject.layer) D(p + " 층 " + o.gameObject.layer + " -> " + n.gameObject.layer);
                var co = o.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name).Where(x => !ExpectedComp.Contains(x)).ToArray();
                var cn = n.GetComponents<Component>().Where(c => c != null).Select(c => c.GetType().Name).Where(x => !ExpectedComp.Contains(x)).ToArray();
                if (string.Join(",", co) != string.Join(",", cn)) D(p + " 부품 [" + string.Join(",", co) + "] -> [" + string.Join(",", cn) + "]");
                var bo = o.GetComponents<BoxCollider>(); var bn = n.GetComponents<BoxCollider>();
                for (int i = 0; i < Math.Min(bo.Length, bn.Length); i++)
                    if ((bo[i].center - bn[i].center).magnitude > eps || (bo[i].size - bn[i].size).magnitude > eps || bo[i].isTrigger != bn[i].isTrigger || bo[i].enabled != bn[i].enabled)
                        D(p + " 판정 c=" + bo[i].center.ToString("F3") + " s=" + bo[i].size.ToString("F3") + " -> c=" + bn[i].center.ToString("F3") + " s=" + bn[i].size.ToString("F3"));
                var mo = o.GetComponent<MeshFilter>(); var mn = n.GetComponent<MeshFilter>();
                if (mo != null && mn != null && mo.sharedMesh != mn.sharedMesh && !(mo.sharedMesh != null && mn.sharedMesh != null && mo.sharedMesh.name == mn.sharedMesh.name && mo.sharedMesh.vertexCount == mn.sharedMesh.vertexCount && (mo.sharedMesh.bounds.size - mn.sharedMesh.bounds.size).magnitude < eps)) D(p + " 모양 " + (mo.sharedMesh != null ? mo.sharedMesh.name : "-") + " -> " + (mn.sharedMesh != null ? mn.sharedMesh.name : "-"));
                var so = o.GetComponent<CookingTable_Slot>(); var sn = n.GetComponent<CookingTable_Slot>();
                if (so != null && sn != null && so.Index != sn.Index) D(p + " 칸 번호 " + so.Index + " -> " + sn.Index);
                var ro2 = o.GetComponent<Renderer>(); var rn2 = n.GetComponent<Renderer>();
                if (ro2 != null && rn2 != null && ro2.enabled != rn2.enabled && !p.EndsWith("CookingPot_Bench#0")) D(p + " 그림 켜짐 다름");
            }
            // 새로 생긴 것: 막는 판정(부피를 바꿈)이 있으면 차이
            int added = 0;
            var opaths = new HashSet<string>(); foreach (var o in ro.GetComponentsInChildren<Transform>(true)) if (o != ro) opaths.Add(MapPath(PathOf(o, ro)));
            foreach (var kv in nmap)
            {
                if (kv.Key.StartsWith("RMF_EPotBase#0") || opaths.Contains(kv.Key)) continue;
                added++;
                foreach (var col in kv.Value.GetComponents<Collider>()) if (!col.isTrigger) D(kv.Key + " 새 막는 판정(부피 바뀜)");
            }
            // 조리 값
            var to = ro.GetComponent<CookingTable>(); var tn = rn.GetComponent<CookingTable>();
            if (to == null || tn == null) D("조리대 없음");
            else
            {
                var a = Traverse.Create(to); var b = Traverse.Create(tn);
                if (to.cookingType != tn.cookingType) D("레시피 종류 " + to.cookingType + " -> " + tn.cookingType);
                foreach (var f in new[] { "fallbackRecipe", "pickupFoodItem", "startAnimDelay", "eventRef_stopCooking", "eventRef_startCooking", "useKeyOffForStoppingSound", "localization_requiresHeldPickupItem" })
                {
                    var va = a.Field(f).GetValue(); var vb = b.Field(f).GetValue();
                    if (!object.Equals(va, vb)) D("조리 값 " + f + " " + va + " -> " + vb);
                }
                foreach (var f in new[] { "finishedModel", "gooModel", "particle_active", "particle_complete", "particle_completeBuff", "particle_completeFailedRecipe", "eventEmitter_cooking", "anim" })
                {
                    var va = a.Field(f).GetValue() as Component; var vb = b.Field(f).GetValue() as Component;
                    var ga = a.Field(f).GetValue() as GameObject; var gb = b.Field(f).GetValue() as GameObject;
                    var ta = va != null ? va.transform : (ga != null ? ga.transform : null); var tb = vb != null ? vb.transform : (gb != null ? gb.transform : null);
                    string pa = ta == null ? "-" : (ta == ro ? "(뿌리)" : PathOf(ta, ro)), pb = tb == null ? "-" : (tb == rn ? "(뿌리)" : PathOf(tb, rn));
                    if (MapPath(pa) != pb) D("조리 연결 " + f + " " + pa + " -> " + pb);
                }
                var ao = to.GetComponent<Animator>(); var an = tn.GetComponent<Animator>();
                if (ao == null || an == null || ao.runtimeAnimatorController != an.runtimeAnimatorController) D("동작(애니메이터) 다름");
                var j = tn as CookingTable_Juicer;
                if (j == null) D("배터리 조리대 아님");
                else
                {
                    int per = Traverse.Create(j).Field("batteryUsesPerMin").GetValue<int>();
                    if (per != UsesPerMin) D("배터리 분당 " + per);
                    if (j.battery == null) D("배터리 없음");
                    else if (Traverse.Create(j.battery).Field("networkBehaviourID").GetValue<MonoBehaviour_ID_Network>() != j) D("배터리 연결이 이 냄비가 아님");
                    else if (!j.battery.transform.IsChildOf(rn)) D("배터리가 냄비 밖");
                    log.AppendLine("  배터리 분당 " + per + ", 배터리 받침 " + (j.battery != null ? PathOf(j.battery.transform, rn) : "-"));
                }
            }
            int no, nn; var bO = MeshBounds(ro, true, out no); var bN = MeshBounds(rn, false, out nn);
            bool inside = bN.min.x >= bO.min.x - 0.002f && bN.min.y >= bO.min.y - 0.002f && bN.min.z >= bO.min.z - 0.002f && bN.max.x <= bO.max.x + 0.002f && bN.max.y <= bO.max.y + 0.002f && bN.max.z <= bO.max.z + 0.002f;
            log.AppendLine("  그림 경계 원래 c=" + bO.center.ToString("F3") + " s=" + bO.size.ToString("F3") + " (" + no + "개) / 전기 c=" + bN.center.ToString("F3") + " s=" + bN.size.ToString("F3") + " (" + nn + "개)");
            if (!inside) D("그림 경계가 원래보다 커짐");
            if ((bO.size - bN.size).magnitude > 0.002f) log.AppendLine("  참고: 그림 경계 크기 차이 " + (bN.size - bO.size).ToString("F4") + " (원형은 장작 포함, 놓인 것 비교가 기준)");
            // 장식이 원래 장작 자리 상자 안에 있는지
            var fuelO = ro.Find("Fuel"); var fbox = fuelO != null ? fuelO.GetComponent<BoxCollider>() : null;
            var deco = rn.Find("RMF_EPotDeco");
            if (fbox != null && deco != null)
            {
                var fc = ro.InverseTransformPoint(fbox.transform.TransformPoint(fbox.center)); var fs = Vector3.Scale(fbox.size, fbox.transform.lossyScale);
                var fb = new Bounds(fc, fs); fb.Expand(new Vector3(0.14f, 0.02f, 0.02f)); // 앞쪽 손잡이·배터리 여유는 아래 따로 표시
                int dn; var db = MeshBounds(deco, false, out dn); var dbr = new Bounds(rn.InverseTransformPoint(deco.TransformPoint(db.center)), db.size);
                log.AppendLine("  장작 자리 상자 c=" + fc.ToString("F3") + " s=" + fs.ToString("F3") + " / 장식 c=" + dbr.center.ToString("F3") + " s=" + dbr.size.ToString("F3"));
            }
            log.AppendLine("EPOTCHECK " + label + ": 비교 " + checkedN + "곳, 새로 붙인 것 " + added + "개, 차이 " + diffs);
            return diffs;
        }
        public static void Check(StringBuilder log)
        {
            var tpl = Main.V("Placeable_CookingPot"); Item_Base ep; Main.newItems.TryGetValue("epot", out ep);
            if (tpl == null || ep == null) { log.AppendLine("EPOTCHECK 아이템 없음 (feature_v013?)"); return; }
            var ob = Traverse.Create(tpl.settings_buildable).Field("blockPrefabs").GetValue<Block[]>().FirstOrDefault(b => b != null && b.GetComponent<CookingTable_Pot>() != null);
            var nb = Traverse.Create(ep.settings_buildable).Field("blockPrefabs").GetValue<Block[]>().FirstOrDefault(b => b != null);
            if (ob == null || nb == null) { log.AppendLine("EPOTCHECK 블록 없음"); return; }
            Compare(ob.transform, nb.transform, log, "원형");
            var placed = Object.FindObjectsOfType<Block>().Where(b => b.hasBeenPlaced && b.buildableItem != null).ToList();
            var po = placed.FirstOrDefault(b => b.buildableItem == tpl); var pn = placed.FirstOrDefault(b => b.buildableItem == ep);
            if (po != null && pn != null) Compare(po.transform, pn.transform, log, "놓인 것");
            else log.AppendLine("EPOTCHECK 놓인 것: 원래 " + (po != null) + " 전기 " + (pn != null) + " (둘 다 있어야 비교)");
        }
        public static string Set(string name, string[] vals)
        {
            var f = typeof(RmfEPot).GetField(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
            if (f == null) return "EPOTSET 없음 " + name;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            if (f.FieldType == typeof(float)) f.SetValue(null, float.Parse(vals[0], ci));
            else if (f.FieldType == typeof(Vector3)) f.SetValue(null, new Vector3(float.Parse(vals[0], ci), float.Parse(vals[1], ci), float.Parse(vals[2], ci)));
            else if (f.FieldType == typeof(Color)) f.SetValue(null, new Color(float.Parse(vals[0], ci), float.Parse(vals[1], ci), float.Parse(vals[2], ci)));
            else return "EPOTSET 못 바꾸는 종류 " + f.FieldType.Name;
            return "EPOTSET " + name + "=" + f.GetValue(null);
        }
        public static string Rebuild()
        {
            int n = 0;
            if (Proto != null) { BuildDeco(Proto.transform); n++; }
            foreach (var e in Object.FindObjectsOfType<RmfEPot>()) { BuildDeco(e.transform); e.FindCoil(); n++; }
            return "EPOTDECO " + n + "곳 다시 만듦 " + LastBuild;
        }
    }

    // 전기 냄비: 네트워크로 블록을 만들 때 보낼 정보(원래 냄비 블록은 장작 정보를 읽음) -> 배터리 조리대 정보로
    [HarmonyPatch(typeof(Block_CookingTable_Pot), "GetBlockCreationData")]
    static class Patch_EPotCreation
    {
        static bool Prefix(Block_CookingTable_Pot __instance, ref RGD_Block __result)
        {
            var j = __instance.GetComponent<CookingTable_Juicer>(); if (j == null) return true;
            __result = new RGD_Block_CookingPot(__instance, new RGD_CookingTable_Juicer(j)); return false;
        }
    }
    // 전기 냄비에는 착즙기 모터 소리가 없음: 원래 함수는 소리 부품이 비어 있으면 오류가 나서 건너뜀
    [HarmonyPatch(typeof(CookingTable_Juicer), "HandleSound")]
    static class Patch_EPotSound
    {
        static bool Prefix(FMODUnity.StudioEventEmitter ___eventEmitter_juicerActive) { return ___eventEmitter_juicerActive != null; }
    }

    public class RmfGullTrap : MonoBehaviour
    {
        public const int ItemIndex = 23311;
        public const string Bait = "RMF_seed_rice";
        // 2026-12-14 사용자 결정: 미끼는 쌀 또는 볍씨(미끼 칸이 하나라 한 번에 한 종류). 볍씨만 쓰면 농사 씨앗이 줄어서 쌀도 받음
        public static readonly string[] Baits = { "RMF_rice", "RMF_seed_rice" };
        public static int BaitIn(Inventory inv) { int n = 0; if (inv != null) foreach (var b in Baits) n += RmfTrap.SlotCount(inv, b); return n; }
        public const int Legs = 2, Feathers = 6;
        public static float Scale = 1.0f; // 모델 1단위 = Scale m (gulltrap scale 명령으로 점검)
        // 2026-12-14 사용자 지적: 들어갈 때 너무 느려짐 -> 걸음 0.35 -> 0.9 m/s, 발판에서 머물름 1.2 -> 0.5초
        public static float CloseTime = 60f, CatchDelay = 3f, PlayerRadius = 2.25f, WalkSpeed = 0.6f, SettleTime = 4f, GullDoorScale = 1f, LandFrom = 0.2f;
        // 2026-12-14 사용자 지적: 너무 낮게(입구보다 아래로) 들어감 -> 갈매기 기준점은 발보다 약 0.33m 위(앉은 자세 실측). 발이 발판·문턱에 닿게 올림
        public static float FootLift = 0.01f; // 웅크린 자세는 기준점이 발바닥(실측 최저 -0.01)
        public static bool NestPose = true; // 둥지에 웅크리는 동작(날개 접음)으로 걸어 들어감
        // 2026-12-14 사용자 지적: 날개 편 채 미끄러져 들어감 -> 발판에 날개 접고 앉은 뒤 걸어 들어가게
        // PoseMode 0=동작 건드리지 않음(점검용) 1=계속 둥지 자세 2=둥지 자세 끔 3=안에 들어간 뒤에만 둥지 자세
        public static int PoseMode = 1;
        public static float LandTime = 0.35f, StepHz = 5f, StepHop = 0.012f, SlamAccel = 40f, DescendSpeed = 1.3f, SettleMin = 0.3f;
        public Vector3 StepSurf { get { return transform.TransformPoint(StepLocal); } }
        public Vector3 SillSurf { get { return transform.TransformPoint(RootLocal + M(0f, SillY, 0.36f) * Scale); } }
        public Vector3 InnerSurf { get { return transform.TransformPoint(InnerLocal); } }
        int wp; Vector3 walkLocal, flyLocal; bool flyInit; float closeVel; // walkLocal: 덫 기준 좌표(뗏목이 움직여도 따라감)
        static void ApplyPose(Seagull s, int stage)
        {
            if (PoseMode == 0) return;
            try { bool nest = PoseMode == 1 || (PoseMode == 3 && stage >= 4); if (s.anim.GetBool("Nest") != nest) s.anim.SetBool("Nest", nest); } catch { }
        }
        // 갈매기 기준점에서 가장 낮은 점까지(양수면 기준점이 바닥보다 위). 0.08초마다 다시 재고 부드럽게 따라감
        static Mesh bakeTmp; static readonly Dictionary<Seagull, Vector3> footState = new Dictionary<Seagull, Vector3>(); // x=현재, y=목표, z=잰 시각
        static readonly Dictionary<Seagull, float> widthNow = new Dictionary<Seagull, float>(); // 날개 폭(접으면 약 0.31)
        public static float Width(Seagull s) { float w; return widthNow.TryGetValue(s, out w) ? w : 9f; }
        // 착지 동작(Land)이 끝나고 날개 접은 앉은 동작(Nest_1)이 주로 재생 중인가(날개를 위로 세우면 폭이 좁게 재져서 폭만으로는 부족)
        public static bool Folded(Seagull s)
        {
            try { var ci = s.anim.GetCurrentAnimatorClipInfo(0); if (s.anim.IsInTransition(0)) return false; foreach (var c in ci) if (c.weight > 0.8f && c.clip != null && c.clip.name.Contains("Nest")) return true; }
            catch { }
            return false;
        }
        public static float Foot(Seagull s)
        {
            Vector3 fs; if (!footState.TryGetValue(s, out fs)) fs = new Vector3(0.12f, 0.12f, -1f);
            if (Time.time - fs.z > 0.08f)
            {
                fs.z = Time.time;
                try
                {
                    if (bakeTmp == null) { bakeTmp = new Mesh { name = "RMF_GullBake" }; Main.created.Add(bakeTmp); }
                    float mn = 1e9f; float py = s.transform.position.y; float wx0 = 1e9f, wx1 = -1e9f; var inv = Quaternion.Inverse(s.transform.rotation); var sp = s.transform.position;
                    foreach (var smr in s.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        if (!smr.enabled) continue;
                        smr.BakeMesh(bakeTmp); var tr = smr.transform;
                        foreach (var v in bakeTmp.vertices) { var w = tr.position + tr.rotation * v; if (w.y < mn) mn = w.y; float lx = (inv * (w - sp)).x; if (lx < wx0) wx0 = lx; if (lx > wx1) wx1 = lx; }
                    }
                    if (mn < 1e8f) { fs.y = Mathf.Clamp(py - mn, -0.1f, 0.4f); widthNow[s] = wx1 - wx0; }
                }
                catch { }
            }
            fs.x = fs.z < 0f ? fs.y : Mathf.Lerp(fs.x, fs.y, Mathf.Clamp01(Time.deltaTime * 12f));
            footState[s] = fs; return fs.x;
        }
        // 착지 동작(Land, 원래 2초)을 빨리 틀어 날개를 곧 접게 함
        public static float LandAnimSpeed = 2.2f;
        public static float WalkTimeout = 20f, LostDist = 4f;
        // 점검용(gulltrap drift): 움직이는 뗏목 흉내
        public static float DriftSpeed, DriftAngle, DriftSpin, DriftUntil = -1f; static int driftFrame = -1, driftSavedAnchors = -1, driftFix = 0; static bool driftAlways;
        static void Drift()
        {
            if (DriftUntil < 0f || driftFrame == Time.frameCount) return; driftFrame = Time.frameCount;
            var raft = ComponentManager<Raft>.Value; if (raft == null) return;
            var body = Traverse.Create(raft).Field("body").GetValue<Rigidbody>();
            var rsv = GameModeValueManager.GetCurrentGameModeValue().raftSpecificVariables;
            if (Time.time > DriftUntil)
            {
                DriftUntil = -1f; if (body != null) { body.velocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                if (driftSavedAnchors > 0) Traverse.Create(raft).Field("_anchorCount").SetValue(driftSavedAnchors); driftSavedAnchors = -1;
                if (driftFix == 1) rsv.isRaftAlwaysAnchored = driftAlways; driftFix = 0;
                Debug.Log("[RaftMoreFoods] 갈매기 덫 점검: 뗏목 밀기 끝 " + raft.transform.position.ToString("F1")); return;
            }
            // 시험 월드는 뗏목이 늘 고정(isRaftAlwaysAnchored)이라 물리 몸통만 움직였음 -> 밀기 동안 잠시 끔(끝나면 되돌림)
            if (driftFix == 0) { driftAlways = rsv.isRaftAlwaysAnchored; rsv.isRaftAlwaysAnchored = false; driftFix = 1; }
            if (driftSavedAnchors < 0) { driftSavedAnchors = raft.AnchorCount; Traverse.Create(raft).Field("_anchorCount").SetValue(0); }
            var trap = All.FirstOrDefault(x => x != null);
            var fwd = trap != null ? Vector3.ProjectOnPlane(trap.transform.forward, Vector3.up).normalized : Vector3.forward;
            var dirv = Quaternion.Euler(0f, DriftAngle, 0f) * fwd;
            if (body != null) { var v = body.velocity; v.x = dirv.x * DriftSpeed; v.z = dirv.z * DriftSpeed; body.velocity = v; body.angularVelocity = new Vector3(0f, DriftSpin * Mathf.Deg2Rad, 0f); }
        }
        static void LandSpeed(Seagull s)
        {
            try { bool land = false; foreach (var c in s.anim.GetCurrentAnimatorClipInfo(0)) if (c.weight > 0.4f && c.clip != null && c.clip.name.Contains("Land")) land = true; s.anim.speed = land ? LandAnimSpeed : 1f; } catch { }
        }
        static FMODUnity.EventReference thudEv; static bool thudInit;
        void Thud()
        {
            try
            {
                if (!thudInit) { thudInit = true; var dd = Resources.FindObjectsOfTypeAll<Door>().FirstOrDefault(); if (dd != null) thudEv = dd.er_Close; }
                if (!thudEv.IsNull) FMODUnity.RuntimeManager.PlayOneShot(thudEv, door != null ? door.position : transform.position);
            }
            catch { }
        }
        public static float BodyMinY = -0.952f; public static Vector3 BodySize = new Vector3(1.21f, 1.904f, 1.428f);
        public static Texture WoodTex;
        public static Vector3 InnerLocal = new Vector3(0f, 0.47f, -0.17f);
        public static readonly HashSet<RmfGullTrap> All = new HashSet<RmfGullTrap>();
        public static readonly Dictionary<Seagull, RmfGullTrap> claims = new Dictionary<Seagull, RmfGullTrap>();
        // Meshy 원본(glTF) 좌표 -> 모델 뿌리 좌표: x 반전, 경계 가운데로 옮김(Glb.Load와 같게)
        const float CX = -0.00075f, CY = 0.0006f, CZ = -0.00433f;
        // 2026-12-14 사용자 지적: 평소 문이 덜 열려 입구가 좁음 -> 문틀 윗부분까지 올림(0.27 -> 0.42)
        // 밧줄은 바퀴에서 용마루 뒷모서리(높이 0.73)까지 비스듬히 내려간 뒤 뒷면으로 (예전엔 허공 0.915에서 꺾임)
        // 2026-12-14 사용자 요청: 갈매기를 줄이지 말고 날개를 접고 그대로 들어가게 -> 입구를 위로 늘림(폭 0.35 × 높이 약 0.48, 문판 0.39 × 0.515).
        // 웅크린 갈매기 실측 폭 0.31 · 높이 0.49. 문은 처마(0.52)에 닿지 않게 0.495 올라감. 용마루는 덮개(윗면 0.765)로 덮음
        public const float DoorLift = 0.495f, DoorTopY = 0.025f, WheelY = 0.82f, WheelZ = 0.25f, WheelR = 0.125f, StepY = -0.526f, StepZ = 0.60f, SillY = -0.47f, RopeZ = 0.387f, BackZ = -0.74f, CornerY = 0.777f, CornerZ = -0.728f;
        public static Vector3 M(float x, float y, float z) { return new Vector3(-x + CX, y - CY, z - CZ); }
        public static Vector3 RootLocal { get { return new Vector3(0f, -BodyMinY * Scale, 0f); } }
        public static Vector3 StepLocal { get { return RootLocal + M(0f, StepY, StepZ) * Scale; } }

        Storage_Small st; Block block; Transform root, door, wheel, weight, target; LineRenderer rope;
        float lift = 1f, closedUntil = -1f, nextScan, nextPlayerCheck, stageT;
        Seagull claimed; int stage;
        static Material ropeMat, weightMat, wheelMat; static Mesh wheelMesh;
        static Seagull[] gulls = new Seagull[0]; static float gullsAt = -10f;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); Release(true); }
        public bool Placed { get { return block != null && block.hasBeenPlaced && st != null && st.GetInventoryReference() != null; } }
        public bool DoorOpen { get { return lift > 0.99f && Time.time >= closedUntil; } }
        public float Lift { get { return lift; } }
        public int Stage { get { return claimed != null ? stage : -1; } }
        public Vector3 StepPos { get { return transform.TransformPoint(StepLocal) + Vector3.up * FootLift; } }
        public Vector3 HighPos { get { return transform.TransformPoint(StepLocal + new Vector3(0f, 1.2f, 1.6f)); } }
        public Vector3 InnerPos { get { return transform.TransformPoint(InnerLocal) + Vector3.up * FootLift * GullDoorScale; } }
        // 문턱 위(문 평면): 발판 -> 문턱 -> 안쪽 순서로 걸음(직선으로 가면 문턱 아래로 파고듦)
        public Vector3 SillPos { get { return transform.TransformPoint(RootLocal + M(0f, SillY, 0.36f) * Scale) + Vector3.up * FootLift * Mathf.Lerp(GullDoorScale, 1f, 0.15f); } }
        Vector3 Into { get { var v = Vector3.ProjectOnPlane(-transform.forward, Vector3.up); return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward; } }

        void Start() { st = GetComponent<Storage_Small>(); block = GetComponent<Block>(); Layout(transform); }

        // 크기·새집 자리·몸통 판정 맞춤(블록 원형과 놓인 블록 모두)
        public static void Layout(Transform b)
        {
            var root = b.Find("RMF_GullTrapModel"); if (root == null) return;
            root.localScale = Vector3.one * Scale; root.localPosition = RootLocal; root.localRotation = Quaternion.identity;
            var lr = b.GetComponentInChildren<LineRenderer>(true); if (lr != null) lr.widthMultiplier = 0.024f * Scale;
            var nest = b.Find("RMF_GTNest");
            InnerLocal = RootLocal + M(0f, SillY, -0.17f) * Scale;
            if (nest != null)
            {
                nest.localScale = Vector3.one; nest.localPosition = Vector3.zero; nest.localRotation = Quaternion.identity;
                Bounds nbd = new Bounds(); bool any = false;
                foreach (var mf in nest.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    var mb = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        var p = nest.InverseTransformPoint(mf.transform.TransformPoint(c));
                        if (!any) { nbd = new Bounds(p, Vector3.zero); any = true; } else nbd.Encapsulate(p);
                    }
                }
                if (any)
                {
                    float s = Mathf.Min(0.78f * Scale / Mathf.Max(0.01f, Mathf.Max(nbd.size.x, nbd.size.z)), 0.3f * Scale / Mathf.Max(0.01f, nbd.size.y));
                    nest.localScale = Vector3.one * s;
                    nest.localPosition = InnerLocal - new Vector3(nbd.center.x, nbd.min.y, nbd.center.z) * s;
                    InnerLocal = nest.localPosition + new Vector3(nbd.center.x, nbd.max.y - nbd.size.y * 0.25f, nbd.center.z) * s; // 둥지 우물 안쪽
                }
            }
            // 몸통 판정(열기·부수기·부딪힘): 모델 크기에 맞춤
            try
            {
                var cc = RootLocal; var sz = BodySize * Scale;
                foreach (var col in b.GetComponentsInChildren<BoxCollider>(true))
                {
                    if (col.transform.IsChildOf(root) || (nest != null && col.transform.IsChildOf(nest))) continue;
                    var t = col.transform;
                    col.center = t.InverseTransformPoint(b.TransformPoint(cc));
                    var sx = t.InverseTransformVector(b.TransformVector(new Vector3(sz.x, 0f, 0f)));
                    var sy = t.InverseTransformVector(b.TransformVector(new Vector3(0f, sz.y, 0f)));
                    var sz2 = t.InverseTransformVector(b.TransformVector(new Vector3(0f, 0f, sz.z)));
                    col.size = new Vector3(Mathf.Abs(sx.x) + Mathf.Abs(sy.x) + Mathf.Abs(sz2.x), Mathf.Abs(sx.y) + Mathf.Abs(sy.y) + Mathf.Abs(sz2.y), Mathf.Abs(sx.z) + Mathf.Abs(sy.z) + Mathf.Abs(sz2.z));
                }
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 갈매기 덫 판정 맞춤 실패: " + e.Message); }
        }

        static Mesh MakeWheel()
        {
            int seg = 20; float r = WheelR, w = 0.05f;
            var vs = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
            for (int s = 0; s <= seg; s++)
            {
                float a = s / (float)seg * Mathf.PI * 2f; var p = new Vector3(0f, r * Mathf.Cos(a), r * Mathf.Sin(a));
                vs.Add(p + Vector3.left * w / 2); vs.Add(p + Vector3.right * w / 2); uv.Add(new Vector2(0.2f, s / (float)seg)); uv.Add(new Vector2(0.8f, s / (float)seg));
            }
            for (int s = 0; s < seg; s++) { int a = 2 * s; tr.AddRange(new[] { a, a + 2, a + 3, a, a + 3, a + 1 }); }
            foreach (float side in new[] { -1f, 1f })
            {
                int c0 = vs.Count; vs.Add(new Vector3(side * w / 2, 0f, 0f)); uv.Add(new Vector2(0.5f, 0.5f));
                int b0 = vs.Count;
                for (int s = 0; s <= seg; s++) { float a = s / (float)seg * Mathf.PI * 2f; vs.Add(new Vector3(side * w / 2, r * Mathf.Cos(a), r * Mathf.Sin(a))); uv.Add(new Vector2(0.5f + 0.45f * Mathf.Cos(a), 0.5f + 0.45f * Mathf.Sin(a))); }
                for (int s = 0; s < seg; s++) { if (side > 0) tr.AddRange(new[] { c0, b0 + s, b0 + s + 1 }); else tr.AddRange(new[] { c0, b0 + s + 1, b0 + s }); }
            }
            var m = new Mesh { name = "RMF_GullWheel" }; m.SetVertices(vs); m.SetUVs(0, uv); m.SetTriangles(tr, 0); m.RecalculateNormals(); m.RecalculateBounds();
            Main.created.Add(m); return m;
        }

        void Init()
        {
            root = transform.Find("RMF_GullTrapModel"); if (root == null) return;
            door = root.Find("RMF_GTDoor");
            if (ropeMat == null)
            {
                var tex = new Texture2D(64, 16, TextureFormat.RGBA32, true) { name = "RMF_GullRopeTex", wrapMode = TextureWrapMode.Repeat };
                for (int y = 0; y < 16; y++) for (int x = 0; x < 64; x++)
                    {
                        bool dark = ((x + y * 2) % 16) < 5; float sh = 0.8f + 0.2f * Mathf.Sin(y / 15f * Mathf.PI);
                        var c = dark ? new Color(0.55f, 0.41f, 0.24f) : new Color(0.84f, 0.69f, 0.45f); c *= sh; c.a = 1f; tex.SetPixel(x, y, c);
                    }
                tex.Apply(); Main.created.Add(tex);
                ropeMat = RmfTrap.CleanMat(RmfTrap.BaseMat, "RMF_GullRope", Color.white, tex); ropeMat.mainTextureScale = new Vector2(16f, 1f);
                wheelMat = RmfTrap.CleanMat(RmfTrap.BaseMat, "RMF_GullWheel", new Color(0.95f, 0.93f, 0.88f), WoodTex);
                weightMat = RmfTrap.SolidMat(new Color(0.33f, 0.24f, 0.16f), "RMF_GullWeight");
                wheelMesh = MakeWheel();
            }
            var wg = new GameObject("RMF_GTWheel"); wg.transform.SetParent(root, false); wg.transform.localPosition = M(0f, WheelY, WheelZ);
            wg.AddComponent<MeshFilter>().sharedMesh = wheelMesh; wg.AddComponent<MeshRenderer>().sharedMaterial = wheelMat; wheel = wg.transform;
            var wt = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(wt.GetComponent<Collider>()); wt.name = "RMF_GTWeight";
            wt.transform.SetParent(root, false); wt.transform.localScale = new Vector3(0.075f, 0.05f, 0.075f); wt.GetComponent<Renderer>().sharedMaterial = weightMat; weight = wt.transform;
            var rg = new GameObject("RMF_GTRope"); rg.transform.SetParent(transform, false);
            rope = rg.AddComponent<LineRenderer>(); rope.sharedMaterial = ropeMat; rope.widthMultiplier = 0.024f * Scale; rope.useWorldSpace = true;
            rope.textureMode = LineTextureMode.Tile; rope.numCornerVertices = 2; rope.alignment = LineAlignment.View;
            Pose();
        }

        void Update()
        {
            try
            {
                if (!Placed) return;
                if (Raft_Network.IsHost) { PendingCall(); Redirect(); Drift(); AttractTick(); }
                if (root == null) Init();
                if (root == null) return;
                // 방장·손님 모두: 안쪽에 갈매기가 있으면 문을 닫아 둠(갈매기가 사라진 뒤 CloseTime 동안 닫힘)
                if (GullInside()) closedUntil = Mathf.Max(closedUntil, Time.time + CloseTime);
                bool wantOpen = Time.time >= closedUntil;
                // 2026-12-14 사용자 요청: 새가 안쪽까지 들어간 뒤 문이 빠르게 '덜컥' 떨어져 닫힘(한 번 살짝 튀고 나무문 소리)
                if (wantOpen) { closeVel = 0f; lift = Mathf.MoveTowards(lift, 1f, Time.deltaTime * 0.3f); }
                else if (lift > 0f || closeVel < 0f)
                {
                    closeVel += SlamAccel * Time.deltaTime; lift -= closeVel * Time.deltaTime;
                    if (lift <= 0f) { lift = 0f; if (closeVel > 2f) { Thud(); closeVel = -closeVel * 0.18f; } else closeVel = 0f; }
                }
                Pose();
                if (claimed == null && stage != 0) stage = 0;
            }
            catch (Exception e) { RmfSafe.Report("RmfGullTrap.Update", e); enabled = false; }
        }

        // 방장·손님 모두(갈매기 위치는 원래 동기화됨): 안에 들어간 갈매기가 있나 + 모양 맞춤
        // 2026-12-14 사용자 지적: 안에서 날갯짓이 벽 밖으로 보임 -> 발판에서 문까지 걸으며 몸을 줄이고, 문을 지나면 그리지 않음
        static readonly Dictionary<Seagull, RmfGullTrap> shaped = new Dictionary<Seagull, RmfGullTrap>();
        bool GullInside()
        {
            if (Time.time - gullsAt > 1f) { gullsAt = Time.time; gulls = Object.FindObjectsOfType<Seagull>(); }
            bool inside = false;
            float doorZ = M(0f, 0f, 0.345f).z, stepZ = M(0f, 0f, StepZ).z, backZ = M(0f, 0f, -0.64f).z, innerZ = (InnerLocal.z - RootLocal.z) / Scale;
            foreach (var g in gulls)
            {
                if (g == null) continue;
                var q = transform.InverseTransformPoint(g.transform.position) - RootLocal; q /= Scale;
                bool near = Mathf.Abs(q.x) < 0.6f && q.y > StepY - 0.2f && q.y < 0.35f && q.z > backZ && q.z < stepZ + 0.15f;
                RmfGullTrap owner; shaped.TryGetValue(g, out owner);
                if (!near) { if (owner == this) { Shape(g, 1f, true); shaped.Remove(g); } continue; }
                bool inBox = q.z < doorZ - 0.05f;
                bool settled = q.z < innerZ + 0.06f; // 안쪽 둥지 자리까지 들어감(문 닫기 기준)
                float k = Mathf.Clamp01((q.z - doorZ) / Mathf.Max(0.01f, stepZ - doorZ));
                // 문이 다 닫힌 뒤에만 안 보이게(들어가는 모습은 그대로 보임)
                Shape(g, inBox ? GullDoorScale : Mathf.Lerp(GullDoorScale, 1f, k), !(inBox && lift < 0.05f));
                shaped[g] = this;
                // 방장은 이 덫이 부른 갈매기만 
            }
            return inside;
        }
        static readonly Dictionary<Seagull, Vector3> baseScale = new Dictionary<Seagull, Vector3>();
        static readonly Dictionary<Seagull, List<Renderer>> hidden = new Dictionary<Seagull, List<Renderer>>();
        static void Shape(Seagull g, float s, bool visible)
        {
            Vector3 b; if (!baseScale.TryGetValue(g, out b)) { b = g.transform.localScale; baseScale[g] = b; }
            g.transform.localScale = b * s;
            List<Renderer> hl; hidden.TryGetValue(g, out hl);
            if (!visible && hl == null) { hl = g.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToList(); foreach (var r in hl) r.enabled = false; hidden[g] = hl; }
            else if (visible && hl != null) { foreach (var r in hl) if (r != null) r.enabled = true; hidden.Remove(g); }
            if (visible && s >= 0.999f) baseScale.Remove(g);
            if (baseScale.Count > 20) foreach (var k in baseScale.Keys.Where(k => k == null).ToList()) { baseScale.Remove(k); hidden.Remove(k); shaped.Remove(k); }
        }

        void Pose()
        {
            float d = lift * DoorLift;
            if (door != null) door.localPosition = new Vector3(0f, d, 0f);
            if (wheel != null) wheel.localRotation = Quaternion.Euler(-d / WheelR * Mathf.Rad2Deg, 0f, 0f);
            float wy = 0.6f - d; // 문이 오르면 뒷면 추가 내려감
            if (weight != null) weight.localPosition = M(0f, wy - 0.05f, BackZ);
            if (rope != null)
            {
                float rr = WheelR + 0.012f;
                var pts = new List<Vector3>();
                pts.Add(M(-0.01f, DoorTopY + d + 0.012f, RopeZ)); // 문 위 가운데 고리
                // 바퀴 위를 감아 넘어간 뒤, 용마루 뒷모서리로 접선을 따라 비스듬히 내려감
                float cz = CornerZ - WheelZ, cy = CornerY - WheelY, dist = Mathf.Sqrt(cz * cz + cy * cy);
                float aEnd = Mathf.Atan2(cy, cz) - Mathf.Acos(Mathf.Clamp(rr / dist, -1f, 1f));
                if (aEnd < 0f) aEnd += Mathf.PI * 2f;
                for (int i = 0; i <= 10; i++) { float a = i / 10f * aEnd; pts.Add(M(0f, WheelY + rr * Mathf.Sin(a), WheelZ + rr * Mathf.Cos(a))); }
                pts.Add(M(0f, CornerY, CornerZ)); pts.Add(M(0f, CornerY - 0.02f, BackZ));
                pts.Add(M(0f, wy, BackZ));
                rope.positionCount = pts.Count;
                for (int i = 0; i < pts.Count; i++) rope.SetPosition(i, root.TransformPoint(pts[i]));
            }
        }

        // ---------------- 방장: 갈매기 다루기 ----------------
        static bool PlayerNear(Seagull s, Vector3 p)
        {
            try { var m = Traverse.Create(s).Field("playerSearchMask").GetValue<LayerMask>(); return Physics.CheckSphere(p, PlayerRadius, m); } catch { return false; }
        }
        public int BaitCount() { var inv = st != null ? st.GetInventoryReference() : null; return BaitIn(inv); }
        bool HasRoom()
        {
            var inv = st.GetInventoryReference(); if (inv == null) return false;
            int needL = Legs, needF = Feathers, empty = 0;
            for (int i = 1; i < inv.allSlots.Count; i++)
            {
                var sl = inv.allSlots[i]; if (sl == null || !sl.active) continue;
                if (sl.IsEmpty) { empty++; continue; }
                var it = sl.itemInstance.baseItem; int room = it.settings_Inventory.StackSize - sl.itemInstance.Amount;
                if (it.UniqueName == "Raw_Drumstick") needL -= room; else if (it.UniqueName == "Feather") needF -= room;
            }
            return empty >= (needL > 0 ? 1 : 0) + (needF > 0 ? 1 : 0);
        }
        public string Why(Seagull s)
        {
            if (!Placed) return "안 놓임"; if (claimed != null) return "갈매기 오는 중"; if (!DoorOpen) return "문 닫힘";
            if (BaitCount() <= 0) return "미끼 없음"; if (!HasRoom()) return "가득 참"; if (s != null && PlayerNear(s, StepPos)) return "사람이 가까이 있음"; return "준비됨";
        }
        public bool Available(Seagull s) { return Why(s) == "준비됨"; }

        // FindCropplotAndNest 앞: 준비된 덫이 있으면 밭·새집보다 먼저 덫으로
        public static bool TryLure(Seagull s, bool force)
        {
            if (!Raft_Network.IsHost || !Main.Feature("v012") || s == null || claims.ContainsKey(s)) return false;
            if (!force && !Traverse.Create(s).Field("reachedAltitude").GetValue<bool>()) return false;
            if (s.currentState != SeagullState.Hover) return false;
            // 2026-12-14 점검: 갓 나온 갈매기는 2초 뒤(LateStart)에 맴돌 자리(pointToFollow)를 정함. 그 전에 부르면 게임의 상태 전환(CancelInvoke)이 그 예약을 지워서,
            // 나중에 놓아주면 맴돌 자리가 없어 허공에 영영 멈춤(잡히지도 떠나지도 않아 갈매기 2마리 상한을 차지). 자리가 정해진 뒤에만 부름
            if (!HasPoint(s)) return false;
            var t = All.Where(x => x != null && x.Available(s)).OrderBy(x => (x.transform.position - s.transform.position).sqrMagnitude).FirstOrDefault();
            if (t == null) return false;
            if (t.target == null) { var g = new GameObject("RMF_GTTarget"); g.transform.SetParent(t.transform, false); t.target = g.transform; }
            t.target.localPosition = StepLocal;
            if (s.targetScarecrow != null) s.targetScarecrow.Occupied = false;
            s.targetCropplot = null; s.targetScarecrow = null; s.currentNest = null; s.targetPoint = t.target;
            claims[s] = t; t.claimed = s; t.stage = 0; t.stageT = 0f; t.flyInit = false;
            s.SwitchState(SeagullState.Dive);
            Debug.Log("[RaftMoreFoods] 갈매기 덫: 갈매기를 불러옴 " + t.transform.position.ToString("F1"));
            return true;
        }

        // Update_Dive 대신: 덫 앞 위로 날아온 뒤 발판으로 내려앉음
        public static bool DriveDive(Seagull s)
        {
            RmfGullTrap t; if (!claims.TryGetValue(s, out t)) return false;
            if (t == null || !t.Placed) { claims.Remove(s); s.SwitchState(SeagullState.Hover); return true; }
            t.stageT += Time.deltaTime;
            var tgt = t.stage == 0 ? t.HighPos : t.StepSurf + Vector3.up * (LandFrom + Foot(s)); // 발판 조금 위까지 날아옴(날개가 발판 아래로 파고들지 않게)
            var p = s.transform.position; var dir = tgt - p;
            // 2026-12-14 사용자 지적(뗏목이 움직이면 갈매기가 허공에 멈춰 멀어짐): 덫 기준 좌표에서 다가가게 함
            // 갈매기 부모(raftFollowParent)가 덫과 다르게 움직여도 상관없게, 덫 기준 위치를 직접 기억해서 옮김
            if (!t.flyInit) { t.flyLocal = t.transform.InverseTransformPoint(p); t.flyInit = true; }
            float fsc = Mathf.Max(1e-4f, Mathf.Abs(t.transform.lossyScale.x));
            t.flyLocal = Vector3.MoveTowards(t.flyLocal, t.transform.InverseTransformPoint(tgt), (t.stage == 0 ? 7f : DescendSpeed) * Time.deltaTime / fsc);
            s.transform.position = t.transform.TransformPoint(t.flyLocal);
            var look = t.stage == 0 ? dir : t.Into;
            if (look.sqrMagnitude > 0.0001f) s.transform.rotation = Quaternion.Slerp(s.transform.rotation, Quaternion.LookRotation(look.normalized), Time.deltaTime * 5f);
            if (t.stage == 0 && dir.magnitude < 2.5f) ApplyPose(s, 1); // 2026-12-14 사용자 지적(날개 편 채 한참 멈춤): 덫 앞에 오기 전부터 착지 동작을 켬(동작이 바뀌는 데 약 1초 걸림)
            LandSpeed(s);
            if (t.stage == 0 && dir.magnitude < 0.35f) { t.stage = 1; t.stageT = 0f; ApplyPose(s, 1); } // 내려오기 시작하면 착지 동작(날개 접기)
            else if (t.stage == 1 && (tgt - s.transform.position).magnitude < 0.03f)
            {
                t.stage = 2; t.stageT = 0f;
                ApplyPose(s, 2); // 앉자마자 날개를 접는 자세로
                s.SwitchState(SeagullState.Peck);
            }
            else if (t.stageT > 30f) t.Release(true); // 막혔으면 놓아줌
            return true;
        }

        // Update_Pick 대신: 발판에서 잠시 앉았다가 문으로 걸어 들어감 -> 안에 들어가면 문이 닫히고 잠시 뒤 잡힘
        public static bool DrivePick(Seagull s)
        {
            RmfGullTrap t; if (!claims.TryGetValue(s, out t)) return false;
            if (t == null || !t.Placed) { claims.Remove(s); s.SwitchState(SeagullState.Hover); return true; }
            t.stageT += Time.deltaTime;
            s.transform.rotation = Quaternion.Slerp(s.transform.rotation, Quaternion.LookRotation(t.Into), Time.deltaTime * 4f);
            s.Sitting = true;
            if (t.stage <= 3 && Time.time > t.nextPlayerCheck)
            {
                t.nextPlayerCheck = Time.time + 0.5f;
                if (PlayerNear(s, s.transform.position)) { Debug.Log("[RaftMoreFoods] 갈매기 덫: 사람이 가까워 날아감"); t.Release(true); return true; }
            }
            if (t.stage >= 2) ApplyPose(s, t.stage);
            // 안전장치: 앉은 뒤 덫 발판에서 LostDist 넘게 떨어지면(어떤 이유로든 못 따라감) 놓아줘서 원래대로 날아가게 함
            if ((s.transform.position - t.StepSurf).magnitude > LostDist) { Debug.Log("[RaftMoreFoods] 갈매기 덫: 덫에서 멀어져 놓아줌"); t.Release(true); return true; }
            LandSpeed(s);
            // 2026-12-14 사용자 지적: 입구보다 낮게 들어감 -> 갈매기 실제 모양(뼈대로 구운 메시)의 가장 낮은 점을 재서 발이 발판·문턱·바닥에 닿게 올림
            float foot = Foot(s);
            if (t.stage == 2)
            {
                // 발판 위 LandFrom에서 내려앉고, 날개를 접은 채 잠깐 머묾
                float k = Mathf.Clamp01(t.stageT / Mathf.Max(0.05f, LandTime));
                s.transform.position = t.StepSurf + Vector3.up * (foot + LandFrom * (1f - Mathf.SmoothStep(0f, 1f, k)));
                bool folded = Folded(s) && Width(s) < 0.45f && t.stageT > LandTime;
                if ((folded && t.stageT > SettleMin) || t.stageT > SettleTime) { t.stage = 3; t.stageT = 0f; t.wp = 0; t.walkLocal = t.transform.InverseTransformPoint(t.StepSurf); } // 날개를 다 접고 나서(최대 SettleTime 초) 걸어 들어감
            }
            else if (t.stage == 3)
            {
                // 걸어 들어감: 0 문턱 바로 앞(문턱 높이로 올라섬) -> 1 문턱 위 -> 2 안쪽(둥지). 걸음마다 살짝 통통 튐
                var sillS = t.SillSurf;
                Vector3 goal = t.wp == 0 ? sillS - t.Into * 0.10f : t.wp == 1 ? sillS : t.InnerSurf;
                // 2026-12-14: 예전엔 걷는 자리를 월드 좌표로 기억해서, 뗏목이 초당 0.6m보다 빨리 가면 갈매기가 바다 위에 남아 영영 못 들어감
                // (잡히지도 날아가지도 않아 갈매기 2마리 상한을 차지 -> 새 갈매기가 안 나옴). 이제 덫 기준 좌표로 걸음
                float sc = Mathf.Max(1e-4f, Mathf.Abs(t.transform.lossyScale.x));
                var goalL = t.transform.InverseTransformPoint(goal);
                t.walkLocal = Vector3.MoveTowards(t.walkLocal, goalL, WalkSpeed * Time.deltaTime / sc);
                bool there = (t.walkLocal - goalL).magnitude * sc < 0.006f;
                if (there && t.wp < 2) t.wp++;
                float hop = Mathf.Abs(Mathf.Sin(t.stageT * Mathf.PI * StepHz)) * StepHop;
                s.transform.position = t.transform.TransformPoint(t.walkLocal) + Vector3.up * (foot + hop);
                if (t.stageT > WalkTimeout) { Debug.Log("[RaftMoreFoods] 갈매기 덫: 들어가다 막혀서 놓아줌"); t.Release(true); return true; }
                if (there && t.wp == 2) { t.stage = 4; t.stageT = 0f; t.closedUntil = Time.time + CloseTime + CatchDelay; }
            }
            else if (t.stage == 4)
            {
                s.transform.position = t.InnerSurf + Vector3.up * foot;
                if (t.stageT >= CatchDelay) t.Catch(s);
            }
            return true;
        }

        void Catch(Seagull s)
        {
            var inv = st.GetInventoryReference();
            try
            {
                // 2026-12-14: 게임 RemoveItem(이름)이 쌀에서 오류가 나서 미끼 칸에서 직접 1개를 뺌
                var bslot = inv != null ? inv.allSlots.FirstOrDefault(x => x != null && !x.IsEmpty && x.itemInstance != null && Array.IndexOf(Baits, x.itemInstance.UniqueName) >= 0) : null;
                if (bslot != null)
                {
                    string used = bslot.itemInstance.UniqueName;
                    bslot.RemoveItem(1);
                    int l1 = inv.AddItem("Raw_Drumstick", Legs), l2 = inv.AddItem("Feather", Feathers);
                    Sync();
                    Debug.Log("[RaftMoreFoods] 갈매기 덫: 잡음(미끼 " + used + ", 못 넣은 다리 " + l1 + ", 깃털 " + l2 + ")");
                }
            }
            catch (Exception e) { RmfSafe.Report("GullTrap.Catch", e); }
            claims.Remove(s); claimed = null; stage = 0;
            closedUntil = Time.time + CloseTime;
            try { NetworkIDManager.SendIDBehaviourDead(s.ObjectIndex, typeof(Seagull)); }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 갈매기 없애기 실패: " + e.Message); Object.Destroy(s.gameObject); }
        }

        public void Release(bool toHover)
        {
            var s = claimed; int was = stage; claimed = null; stage = 0;
            if (s == null) return;
            claims.Remove(s);
            try { s.anim.speed = 1f; } catch { }
            // 2026-12-14 점검: 갈매기는 바라보는 쪽으로 날아감. 발판·문턱에서 덫 안쪽을 보고 있다가 놀라 떠나면 덫 벽을 뚫고 지나가며 문이 닫혔음 -> 덫 반대쪽 위를 보게 돌려 놓음
            if (was >= 2) { try { s.transform.rotation = Quaternion.LookRotation((-Into + Vector3.up * 0.7f).normalized); } catch { } }
            if (toHover && Raft_Network.IsHost) { EnsurePoint(s); try { s.SwitchState(SeagullState.Hover); } catch { } }
        }

        static bool HasPoint(Seagull s) { try { return Traverse.Create(s).Field("pointToFollow").GetValue<Transform>() != null; } catch { return true; } }
        // 맴돌 자리가 없으면 만들어 줌(예전 버전에서 멈춘 갈매기 구제 포함)
        public static void EnsurePoint(Seagull s)
        {
            try
            {
                if (s == null || HasPoint(s)) return; var sp = ComponentManager<SeagullParent>.Value; if (sp == null) return;
                Traverse.Create(s).Field("pointToFollow").SetValue(sp.AddSeagullPoint());
                Debug.Log("[RaftMoreFoods] 갈매기 덫: 맴돌 자리가 없던 갈매기에게 자리를 만들어 줌");
            }
            catch { }
        }
        public static void OnSwitch(Seagull s, SeagullState ns)
        {
            RmfGullTrap t; if (!claims.TryGetValue(s, out t)) return;
            // 덫이 부른 갈매기가 게임 쪽 이유로 맴돌기로 돌아갈 때만 자리 확인(갓 나온 갈매기는 게임이 2초 뒤 스스로 정함 -> 여기서 만들면 자리가 하나 더 남음)
            if (ns == SeagullState.Hover && Raft_Network.IsHost) EnsurePoint(s);
            if (ns == SeagullState.Peck) { s.CancelInvoke("Peck"); return; } // 원래 '쪼기' 예약(10초 뒤 떠남)을 지움
            if (ns == SeagullState.Dive) return;
            claims.Remove(s);
            if (t != null && t.claimed == s) { t.claimed = null; t.stage = 0; }
        }

        void Sync()
        {
            try
            {
                var hp = RAPI.GetLocalPlayer(); if (hp == null || hp.StorageManager == null) return;
                var msg = new Message_Storage_Close(Messages.StorageManager_Close, hp.StorageManager, st);
                hp.Network.RPC(msg, Target.Other, Steamworks.EP2PSend.k_EP2PSendReliable, NetworkChannel.Channel_Game);
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 갈매기 덫 동기화 실패: " + e.Message); }
        }

        // 점검용(gulltrap 명령)
        public static string Info()
        {
            var sb = new StringBuilder("GULLTRAP 크기=" + Scale + " 덫 " + All.Count + "개, 갈매기 " + Object.FindObjectsOfType<Seagull>().Length + "마리\n");
            foreach (var g in Object.FindObjectsOfType<Seagull>())
            {
                var b = new Bounds(g.transform.position, Vector3.zero); foreach (var r in g.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                // 실제 자세 크기: 뼈대로 움직인 현재 모양을 구워서 잼(렌더러 경계는 동작과 상관없이 고정값)
                try
                {
                    Vector3 mn = Vector3.one * 1e9f, mx = -Vector3.one * 1e9f; var tmpM = new Mesh();
                    foreach (var smr in g.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        smr.BakeMesh(tmpM);
                        foreach (var v in tmpM.vertices) { var w = smr.transform.position + smr.transform.rotation * v; var l = Quaternion.Inverse(g.transform.rotation) * (w - g.transform.position); mn = Vector3.Min(mn, l); mx = Vector3.Max(mx, l); }
                    }
                    Object.Destroy(tmpM);
                    sb.AppendLine("  실제자세(갈매기 기준, 옆x·위y·앞z) 최소=" + mn.ToString("F2") + " 최대=" + mx.ToString("F2") + " 크기=" + (mx - mn).ToString("F2") + " 렌더러배율=" + (g.GetComponentInChildren<SkinnedMeshRenderer>() != null ? g.GetComponentInChildren<SkinnedMeshRenderer>().transform.lossyScale.ToString("F2") : "-"));
                }
                catch (Exception e) { sb.AppendLine("  실제자세 재기 실패 " + e.Message); }
                string an = HasPoint(g) ? "" : " [맴돌자리 없음]"; try { an += " 동작(앉기=" + g.anim.GetBool("Sit") + ",둥지=" + g.anim.GetBool("Nest") + ",비행=" + g.anim.GetBool("FlyingAltitude") + ") 배율=" + g.transform.localScale.x.ToString("F2"); } catch { }
                sb.AppendLine("  갈매기" + an + " 상태=" + g.currentState + " 위치=" + g.transform.position.ToString("F2") + " 크기(그림)=" + b.size.ToString("F2") + " 발기준위높이=" + (b.max.y - g.transform.position.y).ToString("F2") + " 밑=" + (b.min.y - g.transform.position.y).ToString("F2") + " 덫=" + (claims.ContainsKey(g) ? "예" : "아니오") + " 밭=" + (g.targetCropplot != null ? "예" : "아니오") + " 허수아비=" + (g.targetScarecrow != null ? "예" : "아니오") + " 덫판단=" + string.Join("/", All.Where(x => x != null).Select(x => x.Why(g)).ToArray()));
            }
            foreach (var t in All) sb.AppendLine("  덫 " + t.transform.position.ToString("F2") + " 상태=" + t.Why(null) + " 단계=" + t.Stage + " 문=" + t.lift.ToString("F2") + " 미끼=" + t.BaitCount() + " 발판=" + t.StepPos.ToString("F2") + " 안=" + t.InnerPos.ToString("F2"));
            return sb.ToString();
        }
        public static float CallFrom = -1f, CallUntil = -1f; static int callFrame = -1; static float callNext;
        // rmf_gull 뒤: 새로 나온 갈매기를 덫으로 부름(맴돌기 상태가 될 때까지 1초마다 다시 시도, 최대 60초. 사람이 덫 2.25m 안에 있으면 안 옴)
        static void PendingCall()
        {
            if (CallUntil < 0f || callFrame == Time.frameCount) return; callFrame = Time.frameCount;
            if (Time.time > CallUntil) { CallUntil = -1f; return; }
            if (Time.time < CallFrom || Time.time < callNext) return; callNext = Time.time + 1f;
            if (CallAll() > 0 && !Object.FindObjectsOfType<Seagull>().Any(g => g.currentState == SeagullState.Hover)) CallUntil = -1f;
        }
        // 2026-12-14 사용자 요청: 덫이 있으면 밭보다 덫이 먼저 갈매기를 끎
        // Holding: 볍씨와 빈칸이 있는 덫이 하나라도 놓여 있으면(문이 닫혔거나 다른 갈매기가 들어가는 중이어도) 갈매기는 밭을 노리지 않고 차례를 기다림
        // 2026-12-15 사용자 지적(갈매기가 너무 드물게 옴): 원래 게임은 5~7분마다 50%로 1마리(평균 약 12분, 동시에 최대 2마리).
        // 미끼(쌀·볍씨)와 빈칸이 있는 덫이 놓여 있으면 방장이 2~3분마다 갈매기를 1마리 더 부름. 최대 마릿수·갈매기 안 나오는 모드는 원래 게임 규칙 그대로.
        public static float AttractMin = 2f, AttractMax = 3f; // 분
        public static float NextAttract = -1f; static int attractFrame = -1;
        static void AttractTick()
        {
            if (attractFrame == Time.frameCount) return; attractFrame = Time.frameCount;
            if (!Holding()) { NextAttract = -1f; return; }
            try { if (!GameModeValueManager.GetCurrentGameModeValue().seagullVariables.shouldSpawn) { NextAttract = -1f; return; } } catch { return; }
            if (NextAttract < 0f) { NextAttract = Time.time + Random.Range(AttractMin, AttractMax) * 60f; return; }
            if (Time.time < NextAttract) return;
            NextAttract = Time.time + Random.Range(AttractMin, AttractMax) * 60f;
            var sp = ComponentManager<SeagullParent>.Value; var he = Object.FindObjectOfType<Network_Host_Entities>(); if (sp == null || he == null) return;
            var th = Traverse.Create(he); int now = th.Field("seagullCount").GetValue<int>(), max = th.Field("seagullMaxCount").GetValue<int>();
            if (now >= max) return; // 이미 최대면 이번 차례는 넘김
            Traverse.Create(sp).Method("SpawnSeagull").GetValue();
            Debug.Log("[RaftMoreFoods] 갈매기 덫 미끼로 갈매기 부름 (" + (now + 1) + "/" + max + ")");
        }
        public static bool Holding() { return Main.Feature("v012") && All.Any(x => x != null && x.Placed && x.BaitCount() > 0 && x.HasRoom()); }
        static float redirectNext;
        // 이미 밭·허수아비로 내려가는 중이거나 쪼는 중인 갈매기도, 덫이 준비되면 그쪽으로 돌림(0.5초마다, 가장 가까운 한 마리)
        static void Redirect()
        {
            if (Time.time < redirectNext) return; redirectNext = Time.time + 0.5f;
            if (!Main.Feature("v012")) return;
            foreach (var t in All)
            {
                if (t == null || !t.Available(null)) continue;
                // 밭·허수아비를 노리는 갈매기 먼저, 없으면 하늘을 맴도는 갈매기(원래는 5분마다 찾으므로 볍씨를 넣자마자 오게 함)
                var gs = Object.FindObjectsOfType<Seagull>().Where(x => x != null && !claims.ContainsKey(x) && !PlayerNear(x, t.StepPos)).ToList();
                var g = gs.Where(x => (x.currentState == SeagullState.Dive || x.currentState == SeagullState.Peck) && (x.targetCropplot != null || x.targetScarecrow != null))
                    .OrderBy(x => (x.transform.position - t.transform.position).sqrMagnitude).FirstOrDefault();
                if (g != null)
                {
                    g.SwitchState(SeagullState.Hover); // 밭·허수아비 목표와 쪼기 예약을 게임이 지움
                    if (TryLure(g, true)) Debug.Log("[RaftMoreFoods] 갈매기 덫: 밭으로 가던 갈매기를 덫으로 돌림");
                    continue;
                }
                g = gs.Where(x => x.currentState == SeagullState.Hover).OrderBy(x => (x.transform.position - t.transform.position).sqrMagnitude).FirstOrDefault();
                if (g != null && TryLure(g, true)) Debug.Log("[RaftMoreFoods] 갈매기 덫: 맴돌던 갈매기를 덫으로 부름");
            }
        }        public static int CallAll()
        {
            int n = 0;
            foreach (var g in Object.FindObjectsOfType<Seagull>()) if (g.currentState == SeagullState.Hover && TryLure(g, true)) n++;
            return n;
        }
        public void ForceClose(float secs) { closedUntil = Time.time + secs; }
    }

    [HarmonyPatch(typeof(Seagull), "FindCropplotAndNest")]
    static class Patch_GullFind
    {
        static bool Prefix(Seagull __instance, out bool __state)
        {
            __state = false;
            try
            {
                if (RmfGullTrap.TryLure(__instance, false)) return false;
                if (RmfGullTrap.Holding()) { var sv = GameModeValueManager.GetCurrentGameModeValue().seagullVariables; if (sv.attacksCrops) { sv.attacksCrops = false; __state = true; } }
                return true;
            }
            catch (Exception e) { RmfSafe.Report("Patch_GullFind", e); return true; }
        }
        static void Postfix(bool __state) { if (__state) { try { GameModeValueManager.GetCurrentGameModeValue().seagullVariables.attacksCrops = true; } catch { } } }
    }
    [HarmonyPatch(typeof(Seagull), "Update_Dive")]
    static class Patch_GullDive
    {
        static bool Prefix(Seagull __instance) { try { return !RmfGullTrap.DriveDive(__instance); } catch (Exception e) { RmfSafe.Report("Patch_GullDive", e); return true; } }
    }
    [HarmonyPatch(typeof(Seagull), "Update_Pick")]
    static class Patch_GullPick
    {
        static bool Prefix(Seagull __instance) { try { return !RmfGullTrap.DrivePick(__instance); } catch (Exception e) { RmfSafe.Report("Patch_GullPick", e); return true; } }
    }
    [HarmonyPatch(typeof(Seagull), "SwitchState")]
    static class Patch_GullSwitch
    {
        static void Postfix(Seagull __instance, SeagullState newState) { try { RmfGullTrap.OnSwitch(__instance, newState); } catch (Exception e) { RmfSafe.Report("Patch_GullSwitch", e); } }
    }

    public class RmfTrapInv : MonoBehaviour { }
    public class RmfGullTrapInv : MonoBehaviour { } // 2026-12-13 갈매기 덫 창(통발 창과 같은 모양, 미끼는 볍씨)

    public static class RmfTrapUi
    {
        public static Inventory MakePrefab(Inventory src, Transform holder, Sprite trapIcon, bool gull = false)
        {
            var inv = Object.Instantiate(src, holder, false);
            inv.name = gull ? "RMF_GullTrapInventory" : "RMF_TrapInventory";
            if (gull) inv.gameObject.AddComponent<RmfGullTrapInv>(); else inv.gameObject.AddComponent<RmfTrapInv>();
            var log = new StringBuilder("[RaftMoreFoods] 통발 창 구조:\n");
            Dump(inv.transform, 0, log); Debug.Log(log.ToString());
            var slots = inv.GetComponentsInChildren<Slot>(true).ToList();
            var grid = inv.gridLayoutGroup;
            Vector2 cell = grid != null ? grid.cellSize : new Vector2(64, 64), sp = grid != null ? grid.spacing : new Vector2(6, 6);
            // 제목·그림: 칸 밖에 있는 글자 중 첫째를 제목으로, 그 옆 그림을 통발 그림으로
            UnityEngine.UI.Text title = inv.GetComponentsInChildren<UnityEngine.UI.Text>(true).FirstOrDefault(t => t.GetComponentInParent<Slot>() == null && !string.IsNullOrEmpty(t.text) && t.gameObject.name.IndexOf("amount", StringComparison.OrdinalIgnoreCase) < 0);
            if (title != null)
            {
                foreach (var lc in title.GetComponents<Localize>()) Object.DestroyImmediate(lc);
                title.text = gull ? Main.Lang("갈매기 덫", "Seagull Trap") : Main.Lang("통발", "Fish Trap");
                var head = title.transform.parent;
                // 원래 창: DescriptionBox/IconBackground/Icon(Item_StorageSmall). 바탕칸(IconBackground)은 그대로 둠
                var iconT = head != null ? head.Find("Icon") : null;
                UnityEngine.UI.Image icon = iconT != null ? iconT.GetComponent<UnityEngine.UI.Image>() : null;
                if (icon == null) icon = inv.GetComponentsInChildren<UnityEngine.UI.Image>(true).FirstOrDefault(im => im.sprite != null && im.sprite.name == "Item_StorageSmall");
                if (icon != null && trapIcon != null) { icon.sprite = trapIcon; icon.preserveAspect = true; }
                Debug.Log("[RaftMoreFoods] 통발 창 제목=" + title.name + " 그림=" + (icon != null ? icon.name : "못 찾음"));
            }
            else Debug.LogWarning("[RaftMoreFoods] 통발 창 제목 글자 못 찾음");
            // 2~5번 칸 -> 빈 자리(격자 칸 차지) + 안내 글
            if (slots.Count >= 20)
            {
                UnityEngine.UI.Text guide = null;
                for (int i = 1; i <= 4; i++)
                {
                    var s = slots[i]; var par = s.transform.parent; int idx = s.transform.GetSiblingIndex();
                    var ph = new GameObject("RMF_TrapGuide" + i, typeof(RectTransform));
                    ph.transform.SetParent(par, false); ph.transform.SetSiblingIndex(idx);
                    Object.DestroyImmediate(s.gameObject);
                    if (i == 1)
                    {
                        var tg = new GameObject("RMF_TrapGuideText", typeof(RectTransform)); tg.transform.SetParent(ph.transform, false);
                        var rt = (RectTransform)tg.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f); rt.pivot = new Vector2(0f, 0.5f);
                        rt.anchoredPosition = new Vector2(cell.x * 0.09f, 0f); rt.sizeDelta = new Vector2(cell.x * 4f + sp.x * 3f - cell.x * 0.09f, cell.y);
                        guide = tg.AddComponent<UnityEngine.UI.Text>();
                        guide.font = title != null ? title.font : Resources.GetBuiltinResource<Font>("Arial.ttf");
                        guide.color = title != null ? title.color : new Color(0.3f, 0.2f, 0.12f);
                        guide.alignment = TextAnchor.MiddleLeft; guide.horizontalOverflow = HorizontalWrapMode.Overflow; guide.verticalOverflow = VerticalWrapMode.Overflow;
                        guide.supportRichText = true; guide.raycastTarget = false; guide.lineSpacing = 0.92f;
                        // 제목과 같은 그림자(글자가 바탕에 묻혀 흐려 보였음)
                        var tsh = title != null ? title.GetComponent<UnityEngine.UI.Shadow>() : null;
                        if (tsh != null) { var gsh = tg.AddComponent<UnityEngine.UI.Shadow>(); gsh.effectColor = tsh.effectColor; gsh.effectDistance = tsh.effectDistance * 0.7f; }
                        int big = Mathf.RoundToInt(cell.y * 0.31f), small = Mathf.RoundToInt(cell.y * 0.27f); // 칸 70 기준 22 / 19 (17은 가늘고 작아 보였음, 2026-12-11)
                        guide.fontSize = small;
                        guide.text = gull
                            ? Main.Lang("<b><size=" + big + ">미끼를 넣어 주세요.</size></b>\n쌀이나 볍씨만\n넣을 수 있어요.",
                                        "<b><size=" + big + ">Add bait here.</size></b>\nRice or rice seeds\nonly.")
                            : Main.Lang("<b><size=" + big + ">미끼를 넣어 주세요.</size></b>\n생 새 다리, 날고기, 상어 고기만\n넣을 수 있어요.",
                                               "<b><size=" + big + ">Add bait here.</size></b>\nRaw drumstick, raw meat\nor raw shark meat.");
                    }
                }
                Debug.Log("[RaftMoreFoods] 통발 창: 칸 " + inv.GetComponentsInChildren<Slot>(true).Length + "개(미끼 1 + 잡은 것 15), 칸 크기=" + cell + " 간격=" + sp + " 안내=" + (guide != null));
            }
            else Debug.LogWarning("[RaftMoreFoods] 통발 창 칸 수가 예상과 다름: " + slots.Count);
            return inv;
        }

        static void Dump(Transform t, int depth, StringBuilder sb)
        {
            if (depth > 4) return;
            var rt = t as RectTransform;
            sb.Append(new string(' ', depth * 2)).Append(t.name).Append(rt != null ? " [" + rt.rect.size.x.ToString("F0") + "x" + rt.rect.size.y.ToString("F0") + "]" : "");
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null || c is Transform) continue;
                sb.Append(" ").Append(c.GetType().Name);
                var tx = c as UnityEngine.UI.Text; if (tx != null) sb.Append("('" + tx.text + "')");
                var im = c as UnityEngine.UI.Image; if (im != null && im.sprite != null) sb.Append("(" + im.sprite.name + ")");
            }
            sb.Append('\n');
            if (t.GetComponent<Slot>() != null) return;
            int n = 0; foreach (Transform ch in t) { if (++n > 25) { sb.Append(new string(' ', depth * 2 + 2)).Append("...\n"); break; } Dump(ch, depth + 1, sb); }
        }

        public static string RinfResearch(Item_Base it)
        {
            try
            {
                var rt = Resources.FindObjectsOfTypeAll<Inventory_ResearchTable>().FirstOrDefault(x => x != null && x.gameObject.scene.IsValid()); if (rt == null) return " 연구대=없음";
                var mis = Traverse.Create(rt).Field("menuItems").GetValue<List<ResearchMenuItem>>();
                var mi = mis != null ? mis.FirstOrDefault(x => x != null && Traverse.Create(x).Field("item").GetValue<Item_Base>() == it) : null;
                return mi == null ? " 연구대목록=아님" : " 연구대목록=있음 재료연구=" + (mi.SortBingoPercent * 100f).ToString("F0") + "% 보임=" + mi.gameObject.activeSelf;
            }
            catch (Exception e) { return " 연구대=오류 " + e.Message; }
        }
        public static bool IsGullInv(Inventory inv) { return inv != null && inv.GetComponent<RmfGullTrapInv>() != null; }
        public static bool IsTrapInv(Inventory inv) { return inv != null && (inv.GetComponent<RmfTrapInv>() != null || inv.GetComponent<RmfGullTrapInv>() != null); }
        public static bool IsBait(Item_Base it) { return it != null && Array.IndexOf(RmfTrap.Baits, it.UniqueName) >= 0; }
        // 창마다 미끼가 다름: 통발=고기 3종, 갈매기 덫=볍씨(생 새 다리는 덫에서는 잡은 것)
        public static bool IsBait(Inventory inv, Item_Base it) { return it != null && (IsGullInv(inv) ? Array.IndexOf(RmfGullTrap.Baits, it.UniqueName) >= 0 : IsBait(it)); }
        public static bool IsBaitSlot(Slot s) { return s != null && IsTrapInv(s.inventory) && s.inventory.allSlots.Count > 0 && s.inventory.allSlots[0] == s; }
        // 이 칸에 이 물건을 둘 수 있나: 미끼 칸=미끼만, 잡은 것 칸=미끼 아닌 것만
        public static bool Allowed(Slot s, Item_Base it)
        {
            if (s == null || it == null || !IsTrapInv(s.inventory)) return true;
            return IsBaitSlot(s) ? IsBait(s.inventory, it) : !IsBait(s.inventory, it);
        }
    }

    [HarmonyPatch(typeof(Inventory), "FindSuitableSlot", new[] { typeof(Item_Base) })]
    static class Patch_TrapFindSlot
    {
        static bool Prefix(Inventory __instance, Item_Base stackableItem, ref Slot __result)
        {
            try
            {
                if (!RmfTrapUi.IsTrapInv(__instance) || stackableItem == null || __instance.allSlots.Count == 0) return true;
                var bs = __instance.allSlots[0];
                if (RmfTrapUi.IsBait(__instance, stackableItem))
                {
                    // 미끼는 1번 칸에만: 비었거나 같은 미끼이고 덜 찼을 때
                    __result = bs != null && bs.active && (bs.IsEmpty || (bs.itemInstance.UniqueIndex == stackableItem.UniqueIndex && !bs.StackIsFull())) ? bs : null;
                    return false;
                }
                bool stack = stackableItem.settings_Inventory.Stackable; Slot empty = null;
                for (int i = 1; i < __instance.allSlots.Count; i++)
                {
                    var s = __instance.allSlots[i]; if (s == null || !s.active) continue;
                    if (s.IsEmpty) { if (empty == null) empty = s; continue; }
                    if (stack && !s.StackIsFull() && s.itemInstance.UniqueIndex == stackableItem.UniqueIndex) { __result = s; return false; }
                }
                __result = empty; return false;
            }
            catch { return true; }
        }
    }

    [HarmonyPatch(typeof(Inventory), "MoveSlotToEmpty")]
    static class Patch_TrapMoveEmpty
    {
        static bool Prefix(Slot fromSlot, Slot toSlot)
        {
            try { return fromSlot == null || fromSlot.itemInstance == null || RmfTrapUi.Allowed(toSlot, fromSlot.itemInstance.baseItem); } catch { return true; }
        }
    }

    [HarmonyPatch(typeof(Inventory), "SwitchSlots")]
    static class Patch_TrapSwitch
    {
        static bool Prefix(Slot fromSlot, Slot toSlot)
        {
            try
            {
                if (fromSlot != null && fromSlot.itemInstance != null && !RmfTrapUi.Allowed(toSlot, fromSlot.itemInstance.baseItem)) return false;
                if (toSlot != null && toSlot.itemInstance != null && !RmfTrapUi.Allowed(fromSlot, toSlot.itemInstance.baseItem)) return false;
                return true;
            }
            catch { return true; }
        }
    }

    // 2026-12-11 사용자 요청: 투척식 앵커처럼 바다와 맞닿은 (네모) 파운데이션 칸에만, 칸 가운데에 바다 쪽을 보고 고정, 한 칸에 하나
    [HarmonyPatch(typeof(BlockCreator), "SetGhostBlockPositionAndRotation")]
    static class Patch_TrapGhost
    {
        public static bool Valid; public static string Why = "";
        public static bool IsTrap(Block b) { return b != null && b.buildableItem != null && b.buildableItem.UniqueIndex == RmfTrap.ItemIndex; }
        static void Postfix(Block ___selectedBlock, BlockQuad ___quadAtCursor, RaycastHit ___quadHit)
        {
            try
            {
                if (!IsTrap(___selectedBlock)) return;
                Valid = false;
                var f = ___quadAtCursor != null ? ___quadAtCursor.ParentBlock : null;
                int fi = f != null && f.buildableItem != null ? f.buildableItem.UniqueIndex : -1;
                if (f == null || !(fi == 2 || fi == 382) || ___quadHit.normal.y < 0.7f)
                { Why = Main.Lang("물과 맞닿은 토대 위에 놓아 주세요", "Place on a foundation next to the sea"); return; }
                var qp = ___quadAtCursor.transform.position;
                var center = new Vector3(qp.x, ___quadHit.point.y, qp.z);
                var aim = Vector3.ProjectOnPlane(___quadHit.point - center, Vector3.up);
                Vector3 best = Vector3.zero; float bestDot = float.MinValue;
                foreach (var d0 in new[] { f.transform.forward, -f.transform.forward, f.transform.right, -f.transform.right })
                {
                    var d = Vector3.ProjectOnPlane(d0, Vector3.up).normalized;
                    if (!RmfTrap.SideOpen(center, d, ___selectedBlock)) continue;
                    float dot = Vector3.Dot(d, aim);
                    if (dot > bestDot) { bestDot = dot; best = d; }
                }
                if (best == Vector3.zero) { ___selectedBlock.transform.position = center; Why = Main.Lang("바다와 맞닿은 칸에만 놓을 수 있어요", "Only on a tile next to the sea"); return; }
                ___selectedBlock.transform.position = center;
                ___selectedBlock.transform.rotation = Quaternion.LookRotation(best, Vector3.up);
                foreach (var t in RmfTrap.All)
                {
                    if (t == null || !t.IsPlaced) continue;
                    var dp = t.transform.position - center; dp.y = 0f;
                    if (dp.magnitude < 0.5f && Mathf.Abs(t.transform.position.y - center.y) < 1f) { Why = Main.Lang("한 칸에 통발 하나만 놓을 수 있어요", "One trap per tile"); return; }
                }
                Valid = true; Why = "";
            }
            catch (Exception e) { Valid = false; RmfSafe.Report("Patch_TrapGhost", e); }
        }
    }

    [HarmonyPatch(typeof(BlockCreator), "CanBuildBlock")]
    static class Patch_TrapCanBuild
    {
        static void Postfix(Block block, ref BuildError __result)
        {
            try
            {
                if (!Patch_TrapGhost.IsTrap(block) || __result != BuildError.None || Patch_TrapGhost.Valid) return;
                __result = BuildError.PositionOccupied;
                var canvas = ComponentManager<CanvasHelper>.Value;
                if (canvas != null && canvas.displayTextManager != null && !string.IsNullOrEmpty(Patch_TrapGhost.Why)) canvas.displayTextManager.ShowText(Patch_TrapGhost.Why, 1, false);
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(Storage_Small), "OnIsRayed")]
    static class Patch_TrapRay
    {
        static void Postfix(Storage_Small __instance)
        {
            try
            {
                var t = __instance.GetComponent<RmfTrap>(); if (t == null || __instance.IsOpen || CanvasHelper.ActiveMenu != MenuType.None) return;
                var canvas = ComponentManager<CanvasHelper>.Value; if (canvas == null || canvas.displayTextManager == null) return;
                canvas.displayTextManager.ShowText(t.Status(), 1, false);
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------
    // 0.9 요리 도감 (개발 중: RMF_dev/feature_v09). 월드마다(이 컴퓨터 기준) 따로 저장, 원래 게임 저장 파일은 건드리지 않음
    // ------------------------------------------------------------------
    public static class Dex
    {
        public static bool On { get { return Main.Feature("v09"); } }
        static string loadedKey;
        public static readonly HashSet<string> Known = new HashSet<string>(), Tasted = new HashSet<string>(), Seen = new HashSet<string>(), Rewards = new HashSet<string>(), Given = new HashSet<string>(), Hidden = new HashSet<string>();
        public static readonly Dictionary<string, int> Cooked = new Dictionary<string, int>();
        static bool dirty; static float nextSave, nextScan; static int savedTotal;

        static string Key()
        {
            try { var g = SaveAndLoad.WorldGuid; return g == Guid.Empty ? null : g.ToString("N"); } catch { return null; }
        }
        static string FilePath(string key) { return System.IO.Path.Combine(Application.persistentDataPath, "RMF_dex", key + ".txt"); }

        public static bool Ensure()
        {
            var k = Key(); if (k == null) return false;
            if (k == loadedKey) return true;
            if (loadedKey != null && dirty) Save();
            Known.Clear(); Tasted.Clear(); Seen.Clear(); Rewards.Clear(); Given.Clear(); Hidden.Clear(); Cooked.Clear(); savedTotal = 0;
            loadedKey = k;
            try
            {
                var p = FilePath(k);
                if (System.IO.File.Exists(p))
                    foreach (var line in System.IO.File.ReadAllLines(p))
                    {
                        int eq = line.IndexOf('='); if (eq <= 0) continue;
                        string key = line.Substring(0, eq), v = line.Substring(eq + 1);
                        var list = v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                        if (key == "known") foreach (var x in list) Known.Add(x);
                        else if (key == "tasted") foreach (var x in list) Tasted.Add(x);
                        else if (key == "seen") foreach (var x in list) Seen.Add(x);
                        else if (key == "reward") foreach (var x in list) Rewards.Add(x);
                        else if (key == "given") foreach (var x in list) Given.Add(x);
                        else if (key == "hidden") foreach (var x in list) Hidden.Add(x);
                        else if (key.StartsWith("cooked.")) { int n; if (int.TryParse(v, out n)) Cooked[key.Substring(7)] = n; }
                        else if (key == "total") int.TryParse(v, out savedTotal);
                    }
                // 0.7.35: 예전 규칙(레시피 종이만 있어도 등록)으로 들어간 것 정리. 만들었거나 먹은 요리만 남김
                int before = Known.Count; Known.RemoveWhere(x => !IsCollected(x));
                if (Known.Count != before) { dirty = true; Debug.Log("[RaftMoreFoods] 도감 정리: 레시피만 있던 요리 " + (before - Known.Count) + "개 등록 해제"); }
                // 업데이트로 요리가 늘었으면 알림(받은 보상은 그대로 유지)
                int nowTotal = Data.Dishes.Length;
                if (savedTotal > 0 && nowTotal > savedTotal) RmfSafe.Notify(Main.Lang("요리 도감: 새 요리 " + (nowTotal - savedTotal) + "종 추가", "Cookbook: " + (nowTotal - savedTotal) + " new dishes"), 12);
                // 개발 기능을 잠깐 꺼서 요리 수가 줄어도 기록은 낮추지 않음(다시 켤 때 같은 알림이 반복되지 않게)
                if (nowTotal > savedTotal) { savedTotal = nowTotal; dirty = true; }
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 도감 읽기 실패: " + e.Message); }
            return true;
        }

        public static void Save()
        {
            if (loadedKey == null) return;
            try
            {
                var p = FilePath(loadedKey);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p));
                var sb = new StringBuilder();
                sb.AppendLine("# Raft More Foods 요리 도감 (월드 " + loadedKey + ")");
                sb.AppendLine("known=" + string.Join(",", Known.ToArray()));
                sb.AppendLine("tasted=" + string.Join(",", Tasted.ToArray()));
                sb.AppendLine("seen=" + string.Join(",", Seen.ToArray()));
                sb.AppendLine("reward=" + string.Join(",", Rewards.ToArray()));
                sb.AppendLine("given=" + string.Join(",", Given.ToArray()));
                sb.AppendLine("hidden=" + string.Join(",", Hidden.ToArray()));
                sb.AppendLine("total=" + Mathf.Max(savedTotal, Data.Dishes.Length));
                foreach (var kv in Cooked) sb.AppendLine("cooked." + kv.Key + "=" + kv.Value);
                var tmp = p + ".tmp"; System.IO.File.WriteAllText(tmp, sb.ToString());
                if (System.IO.File.Exists(p)) System.IO.File.Delete(p);
                System.IO.File.Move(tmp, p);
                dirty = false;
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 도감 저장 실패: " + e.Message); }
        }

        public static bool IsDish(string id) { return Data.Dishes.Any(d => d.id == id); }
        public static string IdOf(Item_Base it) { return it != null ? Mastery.Rid(it.UniqueName) : null; }

        public static void MarkKnown(string id) { if (id != null && Ensure() && Known.Add(id)) { dirty = true; } }
        public static void MarkHidden(string id) { if (Ensure() && Hidden.Add(id)) dirty = true; }
        public static void MarkSeen(string id) { if (id != null && Ensure() && Seen.Add(id)) dirty = true; }
        public static void MarkTasted(string id)
        {
            if (id == null || !IsDish(id) || !Ensure()) return;
            // 0.7.35: 먹은 기록만 남김(숨은 효과용). 도감 등록·진행도는 1번 이상 만든 요리 기준
            if (Tasted.Add(id)) dirty = true;
        }
        public static void AddCooked(string id)
        {
            if (id == null || !IsDish(id) || !Ensure()) return;
            int n; Cooked.TryGetValue(id, out n); n++; Cooked[id] = n; dirty = true;
            Known.Add(id);
            int s0 = Stars(n - 1), s1 = Stars(n); var d = Data.Dishes.First(x => x.id == id);
            string[] sk = { "", "초보", "숙련", "명인" }, se = { "", "Novice", "Skilled", "Master" };
            if (n == 1) { RmfSafe.Notify(Main.Lang("도감 등록: " + d.ko + " (" + CollectedCount() + "/" + Data.Dishes.Length + ")", "Cookbook: " + d.en + " (" + CollectedCount() + "/" + Data.Dishes.Length + ")"), 5); CheckRewards(); }
            else if (s1 > s0) RmfSafe.Notify(Main.Lang(sk[s1] + " 도장: " + d.ko, se[s1] + " stamp: " + d.en), 5);
        }
        public static int Stars(int cooked) { return cooked >= 10 ? 3 : cooked >= 3 ? 2 : cooked >= 1 ? 1 : 0; }
        public static int TastedCount() { return Data.Dishes.Count(d => Tasted.Contains(d.id)); }
        // 0.7.35: 수집한 요리 = 1번 이상 만든 요리(도감 등록). 진행도·보상 기준
        public static bool IsCollected(string id) { int n; return id != null && Cooked.TryGetValue(id, out n) && n > 0; }
        public static int CollectedCount() { return Data.Dishes.Count(d => IsCollected(d.id)); }
        public static float Ratio() { return Data.Dishes.Length == 0 ? 0 : (float)CollectedCount() / Data.Dishes.Length; }

        // 보상: 수집한(1번 이상 만든) 비율 33%·66%·100%. 한 번 받으면 유지 (요리가 늘어 비율이 내려가도)
        public static readonly string[][] RewardDefs = { new[] { "chefhat", "0.33", "요리사 모자 트로피", "Chef Hat Trophy" }, new[] { "apron", "0.66", "앞치마 트로피", "Apron Trophy" }, new[] { "diamondrod", "1", "전설의 낚싯대", "Legendary Fishing Rod" } };
        static void CheckRewards()
        {
            float r = Ratio();
            foreach (var rd in RewardDefs)
            {
                float need = float.Parse(rd[1], System.Globalization.CultureInfo.InvariantCulture);
                if (r + 0.0001f >= need && Rewards.Add(rd[0]))
                {
                    dirty = true;
                    Debug.Log("[RaftMoreFoods] 도감 보상 달성: " + rd[0]); // 알림은 받을 때 한 번만(GiveRewards)
                }
            }
            GiveRewards();
        }
        // 받을 보상 아이템이 있으면 가방에 넣음(가득 차면 발밑에 떨어짐). 아이템이 아직 없는 보상(다이아 낚싯대)은 나중에 줌
        public static void GiveRewards()
        {
            try
            {
                var me = RAPI.GetLocalPlayer(); if (me == null || me.Inventory == null) return;
                foreach (var r in Rewards.ToArray())
                {
                    if (Given.Contains(r)) continue;
                    Item_Base it; if (!Main.newItems.TryGetValue("trophy_" + r, out it) || it == null) continue;
                    me.Inventory.AddItem(it.UniqueName, 1);
                    Given.Add(r); dirty = true;
                    RmfSafe.Notify(Main.Lang("도감 보상: " + it.settings_Inventory.DisplayName, "Cookbook reward: " + it.settings_Inventory.DisplayName), 8);
                }
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 도감 보상 지급 실패: " + e.Message); }
        }

        // 5초마다: 가방의 레시피 종이·재료, 붙여 둔 레시피 종이를 보고 '레시피 얻음'·'본 재료'를 기록
        public static void Tick()
        {
            if (!On || Time.unscaledTime < nextScan) return;
            nextScan = Time.unscaledTime + 5f;
            if (!Ensure()) return;
            if (Rewards.Count > Given.Count) GiveRewards();
            try
            {
                var me = RAPI.GetLocalPlayer();
                if (me != null && me.Inventory != null)
                {
                    foreach (var kv in Main.newItems)
                    {
                        if (kv.Value == null) continue;
                        if (me.Inventory.GetItemCount(kv.Value) <= 0) continue;
                        // 0.7.35: 레시피 종이를 갖고 있거나 붙여 둔 것만으로는 등록하지 않음(규칙: 1번 만들거나 먹어야 등록). 재료만 본 것으로 기록
                        if (!kv.Key.StartsWith("Recipe_") && !IsDish(kv.Key)) MarkSeen(kv.Key);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 도감 확인 실패: " + e.Message); }
            if (dirty && Time.unscaledTime > nextSave) { nextSave = Time.unscaledTime + 10f; Save(); }
        }
    }

    // 0.9 숨은 효과 (사람마다, 이 컴퓨터에서만 계산. 저장하지 않는 잠깐 효과)
    public static class HiddenFx
    {
        public const float FeastWindow = 600f, FeastTime = 1200f, VarietyBonus = 20f; public const int VarietyNeed = 5;
        static float lastRice = -9999f, lastSoup = -9999f, lastSide = -9999f, feastUntil;
        static int day = -1; static readonly HashSet<string> today = new HashSet<string>();
        public static bool VarietyActive; static int varietyDay = -1; static float baseMax = -1f;
        public static float FeastLeft { get { return Mathf.Max(0f, feastUntil - Time.time); } }
        public static int TodayCount { get { return WorldManager.DayCounter == day ? today.Count : 0; } }
        public static bool FeastOn { get { return Time.time < feastUntil; } }

        static bool IsRice(DishDef d) { return d.cost.Any(c => c[0].Split('|').Contains("KK:rice")); }
        public static void OnEat(string id, Network_Player np)
        {
            var d = Data.Dishes.FirstOrDefault(x => x.id == id); if (d == null || d.station != "pot") { CountVariety(id, np); return; }
            float now = Time.time;
            if (IsRice(d)) lastRice = now; else if (d.container == "bowl") lastSoup = now; else lastSide = now;
            if (now - lastRice <= FeastWindow && now - lastSoup <= FeastWindow && now - lastSide <= FeastWindow)
            {
                feastUntil = now + FeastTime; lastRice = lastSoup = lastSide = -9999f;
                bool first = !Dex.Hidden.Contains("feast"); Dex.MarkHidden("feast");
                RmfSafe.Notify(Main.Lang(first ? "숨은 효과 발견: 한 상 차림\n20분 동안 배고픔·목마름 유지" : "한 상 차림: 20분 지속", first ? "Hidden effect: Full Table\nHunger and thirst hold for 20 min" : "Full Table: 20 minutes"), 10);
            }
            CountVariety(id, np);
        }
        static void CountVariety(string id, Network_Player np)
        {
            int dc = WorldManager.DayCounter;
            if (dc != day) { day = dc; today.Clear(); }
            today.Add(id);
            if (!VarietyActive && today.Count >= VarietyNeed && varietyDay != dc)
            {
                var hp = np != null && np.Stats != null ? np.Stats.stat_health : null; if (hp == null) return;
                baseMax = hp.Max; hp.SetMaxValue(baseMax + VarietyBonus); hp.Value += VarietyBonus;
                VarietyActive = true; varietyDay = dc;
                bool first = !Dex.Hidden.Contains("variety"); Dex.MarkHidden("variety");
                RmfSafe.Notify(Main.Lang(first ? "숨은 효과 발견: 골고루 먹기\n다음 날까지 최대 체력 +20" : "골고루 먹기: 최대 체력 +20", first ? "Hidden effect: Balanced Diet\nMax health +20 until tomorrow" : "Balanced Diet: max health +20"), 10);
            }
        }
        // 매 프레임(도감 창 Update에서): 한 상 차림 체력 회복, 날이 바뀌면 골고루 먹기 끝
        public static void Tick()
        {
            try
            {
                var me = RAPI.GetLocalPlayer(); if (me == null || me.Stats == null) return;
                var hp = me.Stats.stat_health;
                if (FeastOn && hp != null && hp.Value > 0f && hp.Value < hp.Max) hp.Value = Mathf.Min(hp.Max, hp.Value + 0.25f * Time.deltaTime);
                if (VarietyActive && WorldManager.DayCounter != varietyDay) End();
            }
            catch { }
        }
        public static void End()
        {
            try
            {
                if (VarietyActive && baseMax > 0f) { var me = RAPI.GetLocalPlayer(); var hp = me != null && me.Stats != null ? me.Stats.stat_health : null; if (hp != null) { hp.SetMaxValue(baseMax); if (hp.Value > baseMax) hp.Value = baseMax; } }
            }
            catch { }
            VarietyActive = false; baseMax = -1f;
        }
        public static void Reset() { End(); feastUntil = 0f; lastRice = lastSoup = lastSide = -9999f; day = -1; today.Clear(); varietyDay = -1; }
    }

    // 한 상 차림 중에는 내 배고픔·목마름이 줄지 않음(먹어서 오르는 것은 그대로)
    [HarmonyPatch(typeof(Stat_Consumable), "HandleValue")]
    static class Patch_FeastNoDecay
    {
        static readonly Dictionary<int, bool> mine = new Dictionary<int, bool>();
        static bool Prefix(Stat_Consumable __instance)
        {
            if (!HiddenFx.FeastOn || __instance.Consuming) return true;
            bool m; int k = __instance.GetInstanceID();
            if (!mine.TryGetValue(k, out m)) { var np = __instance.GetComponentInParent<Network_Player>(); m = np != null && np.IsLocalPlayer; mine[k] = m; }
            return !m;
        }
    }

    [HarmonyPatch(typeof(PlayerStats), "Consume", new[] { typeof(Item_Base) })]
    static class Patch_DexConsume
    {
        static void Postfix(PlayerStats __instance, Item_Base edibleItem)
        {
            try
            {
                if (!Dex.On || edibleItem == null) return;
                var np = __instance.GetComponent<Network_Player>(); if (np == null || !np.IsLocalPlayer) return;
                var did = Dex.IdOf(edibleItem);
                Dex.MarkTasted(did);
                if (did != null && Dex.IsDish(did)) HiddenFx.OnEat(did, np);
            }
            catch (Exception e) { RmfSafe.Report("Patch_DexConsume", e); }
        }
    }

    // 0.9 요리 숙련도 효과 (사람마다, 조리를 시작한 사람 기준)
    // 초보(1번): 조리 시간 x TimeMul / 숙련(3번): ExtraChance 확률로 1인분 더 / 명인(10번): 명인 요리(효과 x EffectMul)
    // 방법: 결과만 다른 '숨은 변형 레시피'(번호 VariantBase~)를 시작한 사람 컴퓨터가 골라 조리 시작 메시지 번호로 보냄.
    //   호스트는 같은 요리의 변형일 때만 받아들이고 그 번호로 다른 사람에게 다시 보냄(원래 게임 전달 경로 그대로).
    //   조리 시간(호스트만 계산), 인분, 결과 아이템이 모두 레시피에 들어 있어 저장·동기화를 따로 만들지 않음.
    // 만든 횟수: 시작 버튼을 누른 사람 컴퓨터만 셈(전에는 모든 사람이 같이 셌음).
    public static class Mastery
    {
        public const uint VariantBase = 5600; public const int MasterIndexBase = 23400; public const string Suffix = "@m";
        public static float TimeMul = 0.5f, ExtraChance = 0.10f, EffectMul = 1.5f;
        public static bool On { get { return Dex.On && !Main.Feature("mastery_off"); } }
        public static readonly List<SO_CookingTable_Recipe> Variants = new List<SO_CookingTable_Recipe>();
        // 기본 레시피 번호 -> [초보, 초보+1인분, 명인, 명인+1인분]
        public static readonly Dictionary<uint, SO_CookingTable_Recipe[]> ByBase = new Dictionary<uint, SO_CookingTable_Recipe[]>();
        public static readonly Dictionary<uint, uint> BaseOf = new Dictionary<uint, uint>();
        public static readonly Dictionary<string, Item_Base> MasterItems = new Dictionary<string, Item_Base>();
        static readonly Dictionary<int, SO_Buff> longBuffs = new Dictionary<int, SO_Buff>();
        public static CookingTable pressing, inRemote; public static int remoteDesired = -1; public static bool skip;
        static readonly Dictionary<int, float> pressedAt = new Dictionary<int, float>();
        static readonly Dictionary<int, bool> mine = new Dictionary<int, bool>();
        public static int Picked, Honored, Counted; public static string LastPick = "-";

        // 아이템 이름 -> 요리 id. "RMF_kimchistew@m" -> "kimchistew"
        public static string Rid(string n)
        {
            if (n == null || !n.StartsWith("RMF_")) return null;
            var s = n.Substring(4);
            return s.EndsWith(Suffix) ? s.Substring(0, s.Length - Suffix.Length) : s;
        }
        public static bool IsMaster(Item_Base it) { return it != null && it.UniqueName != null && it.UniqueName.StartsWith("RMF_") && it.UniqueName.EndsWith(Suffix); }

        public static void Build(SO_CookingTable_Recipe baseR, DishDef d, Item_Base master)
        {
            var arr = new SO_CookingTable_Recipe[4];
            for (int v = 0; v < 4; v++)
            {
                var r = Object.Instantiate(baseR);
                r.name = "RMFV_" + d.id + "_" + v;
                var t = Traverse.Create(r);
                uint idx = VariantBase + (uint)((d.index - 23120) * 4 + v);
                t.Field("recipeIndex").SetValue(idx);
                t.Field("result").SetValue(v >= 2 && master != null ? master : baseR.Result);
                t.Field("portions").SetValue(baseR.Portions + (v % 2 == 1 ? 1u : 0u));
                t.Field("cookTime").SetValue(Mathf.Max(1f, baseR.CookTime * TimeMul));
                Main.created.Add(r); Variants.Add(r); BaseOf[idx] = baseR.RecipeIndex; arr[v] = r;
            }
            ByBase[baseR.RecipeIndex] = arr;
        }
        public static void Clear() { Variants.Clear(); ByBase.Clear(); BaseOf.Clear(); MasterItems.Clear(); longBuffs.Clear(); pressedAt.Clear(); mine.Clear(); pressing = inRemote = null; }

        // 명인 요리 버프: 원래 버프를 복제해 지속 시간만 x EffectMul (같은 버프 종류라 겹침 규칙은 원래와 같음)
        public static SO_Buff LongBuff(SO_Buff src)
        {
            if (src == null) return null;
            SO_Buff b; if (longBuffs.TryGetValue(src.GetInstanceID(), out b) && b != null) return b;
            b = Object.Instantiate(src); b.name = src.name + "_RMF_master";
            var tb = Traverse.Create(b).Field("buffDuration"); tb.SetValue(tb.GetValue<float>() * EffectMul);
            Main.created.Add(b); longBuffs[src.GetInstanceID()] = b; return b;
        }

        public static int Level(SO_CookingTable_Recipe baseR)
        {
            var id = baseR != null ? Dex.IdOf(baseR.Result) : null; int n;
            if (id == null || !Dex.Ensure()) return 0;
            Dex.Cooked.TryGetValue(id, out n); return Dex.Stars(n);
        }
        // 내 숙련도로 변형 고르기(기본 레시피가 모드 요리일 때만)
        public static SO_CookingTable_Recipe Pick(SO_CookingTable_Recipe baseR)
        {
            if (!On || baseR == null) return baseR;
            SO_CookingTable_Recipe[] arr; if (!ByBase.TryGetValue(baseR.RecipeIndex, out arr)) return baseR;
            int lv = Level(baseR); if (lv <= 0) return baseR;
            bool extra = lv >= 2 && UnityEngine.Random.value < ExtraChance;
            var r = arr[(lv >= 3 ? 2 : 0) + (extra ? 1 : 0)] ?? baseR;
            Picked++; LastPick = r.name + " lv" + lv;
            return r;
        }
        // 호스트: 손님이 고른 번호가 이 재료로 만든 요리의 변형이면 그대로 씀. 아니면 원래대로
        public static SO_CookingTable_Recipe Honor(SO_CookingTable_Recipe baseR, int desired)
        {
            if (baseR == null || desired < 0) return baseR;
            uint b; if (!BaseOf.TryGetValue((uint)desired, out b) || b != baseR.RecipeIndex) return baseR;
            var r = ByBase[b].FirstOrDefault(x => x != null && x.RecipeIndex == (uint)desired) ?? baseR;
            if (r != baseR) { Honored++; LastPick = "remote " + r.name; }
            return r;
        }
        public static void MarkPressed(CookingTable t) { if (t != null) pressedAt[t.GetInstanceID()] = Time.time; }
        public static void OnStarted(CookingTable t)
        {
            int k = t.GetInstanceID(); float at;
            mine[k] = pressedAt.TryGetValue(k, out at) && Time.time - at < 5f; pressedAt.Remove(k);
        }
        // 이 조리대의 지금 조리를 내가 시작했는지(한 번 읽으면 지움). 저장에서 불러온 조리처럼 모르면 혼자일 때만 내 것으로 봄
        public static bool TakeMine(CookingTable t)
        {
            int k = t.GetInstanceID(); bool m;
            if (mine.TryGetValue(k, out m)) { mine.Remove(k); return m; }
            try { return Object.FindObjectsOfType<Network_Player>().Length <= 1; } catch { return false; }
        }
        public static bool IsExtra(SO_CookingTable_Recipe r) { uint b; return r != null && BaseOf.TryGetValue(r.RecipeIndex, out b) && (r.RecipeIndex - VariantBase) % 2 == 1; }
        public static string Info()
        {
            return "숙련도 효과 " + (On ? "켜짐" : "꺼짐") + " 변형 " + Variants.Count + " 명인요리 " + MasterItems.Count + " 시간x" + TimeMul + " 1인분더 " + ExtraChance + " 효과x" + EffectMul
                + " / 고름 " + Picked + " 손님것받음 " + Honored + " 셈 " + Counted + " 마지막 " + LastPick;
        }
    }

    // 조리 시작 버튼을 누르는 중인 조리대 표시(호스트·손님 모두)
    [HarmonyPatch(typeof(CookingTable), "HandleStartCooking")]
    static class Patch_MasteryPress
    {
        static void Prefix(CookingTable __instance) { Mastery.pressing = __instance; }
        static void Postfix() { Mastery.pressing = null; }
    }

    // 호스트: 내가 누른 시작이면 내 숙련도로, 손님이 보낸 시작이면 손님이 고른 변형을 받아들임
    [HarmonyPatch(typeof(CookingTable), "GetRecipeFromIngredients")]
    static class Patch_MasteryPick
    {
        static void Postfix(CookingTable __instance, ref SO_CookingTable_Recipe __result)
        {
            try
            {
                if (Mastery.skip || !Raft_Network.IsHost) return;
                if (Mastery.inRemote == __instance) { __result = Mastery.Honor(__result, Mastery.remoteDesired); return; }
                if (Mastery.pressing == __instance) { Mastery.MarkPressed(__instance); __result = Mastery.Pick(__result); }
            }
            catch (Exception e) { RmfSafe.Report("Patch_MasteryPick", e); }
        }
    }

    // 손님: 시작 메시지를 만들 때 내 숙련도로 고른 변형 번호를 넣음(원래는 -1, 호스트가 다시 정함)
    [HarmonyPatch(typeof(Message_CookingPot_Recipe), MethodType.Constructor, new[] { typeof(Messages), typeof(MonoBehaviour_Network), typeof(uint), typeof(int) })]
    static class Patch_MasteryClientStart
    {
        static void Postfix(Message_CookingPot_Recipe __instance)
        {
            try
            {
                var t = Mastery.pressing;
                if (t == null || Raft_Network.IsHost || __instance.Type != Messages.CookingPot_Start) return;
                Mastery.MarkPressed(t);
                if (!Mastery.On) return;
                SO_CookingTable_Recipe b;
                Mastery.skip = true;
                try { b = Traverse.Create(t).Method("GetRecipeFromIngredients").GetValue<SO_CookingTable_Recipe>(); }
                finally { Mastery.skip = false; }
                var v = Mastery.Pick(b);
                if (v != null && v != b) __instance.recipeIndex = (int)v.RecipeIndex;
            }
            catch (Exception e) { RmfSafe.Report("Patch_MasteryClientStart", e); }
        }
    }

    // 호스트가 손님의 시작 메시지를 받는 동안 표시
    [HarmonyPatch(typeof(CookingTable), "Deserialize")]
    static class Patch_MasteryRemote
    {
        static void Prefix(CookingTable __instance, Message_NetworkBehaviour msg)
        {
            if (msg == null || msg.Type != Messages.CookingPot_Start || !Raft_Network.IsHost) return;
            var m = msg as Message_CookingPot_Recipe;
            Mastery.inRemote = __instance; Mastery.remoteDesired = m != null ? m.recipeIndex : -1;
        }
        static void Postfix() { Mastery.inRemote = null; Mastery.remoteDesired = -1; }
    }

    // 0.8 농사: 물 여러 번 (Advanced Basic Cultivation 기능 참고, 코드는 새로 씀). 자라는 시간을 N등분해 한 단계 자랄 때마다 밭이 마름.
    // 우리 모드가 등록한 작물(RMF_Plant_)에만 적용. Advanced Basic Cultivation이 있으면 섬 작물 7종은 그 모드가 맡고(물 여러 번도 그 모드가 함), 우리 것은 등록하지 않음 (2026-12-11 게임에서 확인)
    // 다시 물을 주거나 비가 오면(원래 게임이 자동으로 적심) 이어서 자람. 각 컴퓨터가 같은 자람 시간으로 같은 때 말리므로 메시지 불필요
    [HarmonyPatch(typeof(Plant), "Grow")]
    static class Patch_WaterStages
    {
        public static readonly Dictionary<string, int> Need = new Dictionary<string, int> { { "SilverAlgae", 3 }, { "SeaVine", 10 } };
        public static int Dried;
        static void Prefix(Plant __instance, out float __state)
        {
            __state = -1f;
            try { if (Main.Farm08 && __instance != null && !__instance.FullyGrown() && __instance.item != null && __instance.name.StartsWith("RMF_Plant_") && Need.ContainsKey(__instance.item.UniqueName)) __state = __instance.GetGrowTimer(); } catch { }
        }
        static void Postfix(Plant __instance, float __state)
        {
            if (__state < 0f) return;
            try
            {
                int n = Need[__instance.item.UniqueName]; float total = __instance.growTime * 60f; if (n <= 1 || total <= 0f) return;
                float after = __instance.GetGrowTimer(); if (after >= total) return;
                int s0 = (int)(__state / total * n), s1 = (int)(after / total * n);
                if (s1 <= s0) return;
                var cp = __instance.cropplot; int si = __instance.plantationSlotIndex;
                if (cp != null && cp.plantationSlots != null && si >= 0 && si < cp.plantationSlots.Count && cp.plantationSlots[si].hasWater) { cp.plantationSlots[si].RemoveWater(); Dried++; }
            }
            catch (Exception e) { RmfSafe.Report("Patch_WaterStages", e); }
        }
    }

    // 조리가 시작되면(모든 컴퓨터) 내가 누른 시작인지 기록
    [HarmonyPatch(typeof(CookingTable), "StartCooking")]
    static class Patch_MasteryStarted
    {
        static void Postfix(CookingTable __instance, bool __result) { try { if (__result) Mastery.OnStarted(__instance); } catch { } }
    }

    // 조리가 끝나면: 내가 시작한 조리만 만든 횟수를 셈(사람마다)
    [HarmonyPatch(typeof(CookingTable), "FinishCooking")]
    static class Patch_DexCooked
    {
        static void Prefix(CookingTable __instance)
        {
            try
            {
                bool m = Mastery.TakeMine(__instance);
                if (!Dex.On || !m) return;
                var rc = Traverse.Create(__instance).Field("currentRecipe").GetValue<SO_CookingTable_Recipe>();
                if (rc == null || rc.Result == null) return;
                var id = Dex.IdOf(rc.Result);
                if (id == null || !Dex.IsDish(id)) return;
                Mastery.Counted++;
                if (Mastery.IsExtra(rc)) RmfSafe.Notify(Main.Lang("숙련 솜씨: 1인분 더!", "Skilled cook: +1 serving!"), 5);
                Dex.AddCooked(id);
            }
            catch (Exception e) { RmfSafe.Report("Patch_DexCooked", e); }
        }
    }

    // T 수첩 왼쪽 색 띠 목록 맨 아래에 '요리 도감' 띠 (dexTab1): 원래 띠(Notebook_ThumbnailShortcut) 맨 아래 것을 복제해 글자·색·요리사 모자 그림만 바꿈. 누르면 수첩 닫고 도감 열기
    // 2026-12-15: 복제 물체에서 모양(메시·그림)만 남기고 나머지 부품을 지움.
    // 다른 부품이 [RequireComponent]로 기대는 부품을 먼저 지우면 Unity가 "Can't remove X because Y depends on it" 오류를 남겨 RML에 Error Occured가 쏟아졌음 -> 기대는 쪽부터 지움
    public static class RmfStrip
    {
        static bool Keep(Component c) { return c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer; }
        static bool Required(Component c)
        {
            var t = c.GetType();
            foreach (var o in c.GetComponents<Component>())
            {
                if (o == null || o == c || Keep(o)) continue;
                foreach (RequireComponent rq in o.GetType().GetCustomAttributes(typeof(RequireComponent), true))
                    if ((rq.m_Type0 != null && rq.m_Type0.IsAssignableFrom(t)) || (rq.m_Type1 != null && rq.m_Type1.IsAssignableFrom(t)) || (rq.m_Type2 != null && rq.m_Type2.IsAssignableFrom(t))) return true;
            }
            return false;
        }
        public static void ToLook(GameObject go)
        {
            for (int pass = 0; pass < 8; pass++)
            {
                bool left = false;
                foreach (var c in go.GetComponentsInChildren<Component>(true))
                {
                    if (Keep(c)) continue;
                    if (Required(c)) { left = true; continue; } // 기대는 부품이 먼저 지워진 다음 판에서
                    try { Object.DestroyImmediate(c); } catch { }
                }
                if (!left) break;
            }
        }
    }

    public static class RmfDexTab
    {
        public static bool On = true; public static Color TabColor = new Color(1f, 0.78f, 0.55f, 1f); public static float IconScale = 1.15f, GapScale = 1f, HatTilt = -12f, HatX = 0f;
        // 위치(dexTab3): 책 맨 아래. PlaceLevel = 띠 묶음에서 몇 단계 위 부모의 아래 끝에 붙일지(-1이면 띠 바로 아래), BottomMargin = 그 끝에서 띠 높이 몇 배 위
        // 2026-12-15 사용자 결정: 도감 띠는 열린 장 수와 상관없이 늘 같은 자리(책 아래쪽)에 둔다. 12/14 지적은 띠가 왼쪽 수첩에 가려 잘린 것(가로 자리, 꺼진 띠 기준 문제)이었는데 내가 '멀리 떨어짐'으로 잘못 읽고 위로 올렸었음
        public static bool AtBottom = true;
        public static float VisPad = 0.21f, BandTop = 0.2f; // VisPad: 원래 띠 칸 아래 투명 부분(띠 높이 배, 1920x1080에서 13px/62px 실측). BandTop: 우리 그림 위 투명·모자 부분(그림 높이 배, png 실측 0.20)
        public static int PlaceLevel = 1; public static float BottomMargin = 0.105f, TabGap = 0.2f; // TabGap: 마지막 띠와 도감 띠 사이 틈(띠 높이 배)
        static GameObject hatObj;
        // 그림 띠(dexTab4): 사용자 승인 그림 dextab_ko / dextab_en(언어 따라). ImgScale = 원래 띠 높이의 몇 배, XShift = 오른쪽 끝을 띠 높이 몇 배만큼 왼쪽으로
        public static bool UseImage = true; public static float ImgScale = 1.05f, XShift = 0f; public static bool OnTop = true;
        // 사용자 키보드 조절(dexTab5): 수첩 열고 F8. 값은 RMF_dextab.txt에 바로 저장(이 PC). OffX/OffY = 띠 높이 단위 이동
        public static float OffX = 0f, OffY = 0f; public static bool Edit; static NoteBookUI nbRef; static bool loaded;
        static readonly float D_Img = 1.05f, D_XShift = 0f; static readonly bool D_Top = true;
        static string CfgPath { get { return System.IO.Path.Combine(Application.persistentDataPath, "RMF_dextab.txt"); } }
        static void LoadCfg()
        {
            loaded = true; try { if (!System.IO.File.Exists(CfgPath)) return; var ci = System.Globalization.CultureInfo.InvariantCulture; foreach (var l in System.IO.File.ReadAllLines(CfgPath)) { var kv = l.Split('='); if (kv.Length != 2) continue; float f; if (kv[0] == "top") OnTop = kv[1].Trim() == "1"; else if (float.TryParse(kv[1], System.Globalization.NumberStyles.Float, ci, out f)) { if (kv[0] == "scale") ImgScale = f; else if (kv[0] == "x") OffX = f; else if (kv[0] == "y2") OffY = f; /* 2026-12-14: 기준이 '책 맨 아래'에서 '마지막 띠 아래'로 바뀌어 옛 y는 무시 */ } } } catch { }
        }
        static void SaveCfg() { try { var ci = System.Globalization.CultureInfo.InvariantCulture; System.IO.File.WriteAllText(CfgPath, "scale=" + ImgScale.ToString("F3", ci) + "\nx=" + OffX.ToString("F3", ci) + "\ny2=" + OffY.ToString("F3", ci) + "\ntop=" + (OnTop ? 1 : 0) + "\n"); } catch { } }
        // 매 프레임: 수첩이 열려 있으면 자리 다시 맞춤(닫힌 상태에서 만들면 자리 계산이 어긋남) + 조절 키
        public static void Frame()
        {
            if (made == null || nbRef == null) return; bool shown = false; try { shown = nbRef.isDisplayed; } catch { }
            if (!shown) { Edit = false; return; }
            if (Input.GetKeyDown(KeyCode.F8)) Edit = !Edit;
            if (Edit)
            {
                float st = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? 0.25f : 0.05f; bool ch = false, re = false;
                if (Input.GetKeyDown(KeyCode.LeftArrow)) { OffX -= st; ch = true; } if (Input.GetKeyDown(KeyCode.RightArrow)) { OffX += st; ch = true; }
                if (Input.GetKeyDown(KeyCode.UpArrow)) { OffY += st; ch = true; } if (Input.GetKeyDown(KeyCode.DownArrow)) { OffY -= st; ch = true; }
                if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) { ImgScale = Mathf.Max(0.6f, ImgScale - st * 2f); re = true; }
                if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) { ImgScale = Mathf.Min(5f, ImgScale + st * 2f); re = true; }
                if (Input.GetKeyDown(KeyCode.PageUp)) { OnTop = true; re = true; } if (Input.GetKeyDown(KeyCode.PageDown)) { OnTop = false; re = true; }
                if (Input.GetKeyDown(KeyCode.Home)) { ImgScale = D_Img; OffX = 0f; OffY = 0f; OnTop = D_Top; re = true; }
                if (re) { SaveCfg(); Remake(); return; } if (ch) SaveCfg();
            }
            Place();
        }
        public static void DrawHelp()
        {
            if (!Edit || made == null) return;
            var r = new Rect(20, 20, 470, 150); GUI.Box(r, ""); GUI.Box(r, "");
            GUI.Label(new Rect(32, 28, 450, 140), Main.Lang("[요리 도감 띠 조절]  F8 끝내기 (바로 저장)\n방향키: 상하좌우 이동 (Shift: 크게)\n- / = : 작게 / 크게\nPageUp: 앞으로 당기기   PageDown: 뒤로 밀기\nHome: 처음 값\n지금: 크기 ", "[Cookbook tab adjust]  F8 done (auto-saved)\nArrows: move (Shift: bigger)\n- / = : smaller / bigger\nPageUp: bring front   PageDown: send back\nHome: reset\nNow: size ") + ImgScale.ToString("F2") + "  x " + OffX.ToString("F2") + "  y " + OffY.ToString("F2") + "  " + (OnTop ? Main.Lang("앞", "front") : Main.Lang("뒤", "back")));
        } static string madeLang;
        static GameObject made; static float next; public static string Info = "";
        public static void Tick()
        {
            if (!On || Time.unscaledTime < next) return; next = Time.unscaledTime + 2f;
            if (made != null) { if (madeLang != Main.Lang("ko", "en")) Remake(); return; }
            try { Make(); } catch (Exception e) { Info = "실패 " + e.Message; Debug.LogWarning("[RaftMoreFoods] 도감 띠 실패: " + e.Message); }
        }
        static RectTransform colLast; static List<RectTransform> tabsAll;
        static Rect ScreenRect(RectTransform r)
        {
            var cs = new Vector3[4]; r.GetWorldCorners(cs); var cv = r.GetComponentInParent<Canvas>(); Camera cam = cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay ? (cv.worldCamera ?? Camera.main) : null;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue; foreach (var c in cs) { var p = RectTransformUtility.WorldToScreenPoint(cam, c); x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y); }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }
        public static void Place()
        {
            if (made == null || colLast == null) return; var rt = (RectTransform)made.transform;
            if (tabsAll != null) { RectTransform low = null; foreach (var t in tabsAll) if (t != null && t.gameObject.activeSelf && (low == null || t.anchoredPosition.y < low.anchoredPosition.y)) low = t; if (low != null && low != colLast) { colLast = low; Info = Info.Replace(" | 놓음", " | 옛놓음"); } } try { PlaceInner(rt); } finally { if (tuck != null) { var tr = (RectTransform)tuck.transform; tr.anchorMin = rt.anchorMin; tr.anchorMax = rt.anchorMax; tr.pivot = rt.pivot; tr.sizeDelta = rt.sizeDelta; tr.localScale = rt.localScale; tr.rotation = rt.rotation; tr.position = rt.position; tuck.SetActive(made.activeInHierarchy); } }
        }
        static void PlaceInner(RectTransform rt)
        {
            Transform anc = colLast.parent; for (int i = 0; i < PlaceLevel && anc.parent != null; i++) anc = anc.parent;
            var ar = anc as RectTransform; if (ar == null) return;
            var ac = new Vector3[4]; ar.GetWorldCorners(ac); var lc = new Vector3[4]; colLast.GetWorldCorners(lc);
            // 세계 좌표에서 띠 한 칸 높이 방향(아래->위)과 크기
            Vector3 up = lc[1] - lc[0]; float hgt = up.magnitude; Vector3 upN = up / Mathf.Max(1e-6f, hgt);
            float ancBottom = Mathf.Min(Vector3.Dot(ac[0], upN), Vector3.Dot(ac[3], upN)); float lastBottom = Vector3.Dot(lc[0], upN);
            Vector3 rightN = (lc[3] - lc[0]).normalized;
            // 2026-12-14 사용자 지적: 열린 장이 적으면(예: 첫 번째 장만) 띠가 책 맨 아래에 붙어 멀리 떨어져 보였음 -> 켜진 띠 중 가장 아래 것 바로 밑(띠 간격만큼)에 두고, 책 맨 아래보다 내려가지는 않게
            // 2026-12-15 사용자 지적(정한 자리와 다름): 틈을 보이지 않는 칸 테두리끼리 재서, 눈에는 0.2칸이 아니라 약 0.6칸 떠 보였음.
            // 원래 띠는 칸 아래 약 0.21칸이 투명(종이는 그 위에서 끝남), 우리 그림은 위 20%가 모자만 있고 띠는 그 아래에서 시작 -> 보이는 종이 끝과 보이는 띠 윗선 사이를 TabGap으로 맞춤
            float ourH = rt.rect.height * rt.lossyScale.y, visLast = lastBottom + VisPad * hgt, below = visLast - TabGap * hgt + BandTop * ourH - ourH, bookBottom = ancBottom + BottomMargin * hgt, targetBottom = AtBottom ? bookBottom : Mathf.Max(below, bookBottom);
            if (rt.pivot == new Vector2(1f, 0f)) rt.position = lc[3] + rightN * (TuckFrac * rt.rect.width * rt.lossyScale.x) - rightN * ((XShift - OffX) * hgt) + upN * (targetBottom + OffY * hgt - lastBottom);
            else rt.position = colLast.position + upN * (ancBottom + BottomMargin * hgt - lastBottom);
            if (Info.Contains(" | 놓음")) return; Info += " | 놓음 단계=" + PlaceLevel + "(" + anc.name + ") 내림=" + ((lastBottom - ancBottom) / hgt).ToString("F2") + "칸";
        }
        // 시험용(dextab all on|off): 꺼진 장 띠를 잠시 켜서 여러 장이 열린 모습 확인. 수첩 UI만 바꾸고 저장 안 됨
        static List<GameObject> tmpOn = new List<GameObject>();
        public static string ShowAll(bool on)
        {
            if (on) { if (tabsAll != null) foreach (var t in tabsAll) if (t != null && !t.gameObject.activeSelf) { t.gameObject.SetActive(true); tmpOn.Add(t.gameObject); } }
            else { foreach (var g in tmpOn) if (g != null) g.SetActive(false); tmpOn.Clear(); }
            return "잠시 켬 " + tmpOn.Count;
        }
        public static string Dump()
        {
            if (colLast == null) return "띠 없음"; var sb = new System.Text.StringBuilder(); var t = colLast.parent; int lv = 0;
            sb.AppendLine("탭 " + colLast.name + " 화면=" + ScreenRect(colLast));
            if (tabsAll != null) foreach (var tb2 in tabsAll) sb.AppendLine("  띠 " + tb2.name + " 켜짐=" + tb2.gameObject.activeSelf + " 자리=" + tb2.anchoredPosition.ToString("F1"));
            while (t != null && lv < 8) { var r = t as RectTransform; var masks = string.Join(",", t.GetComponents<Component>().Where(c => c != null && (c.GetType().Name.Contains("Mask") || c.GetType().Name.Contains("Layout") || c is Canvas)).Select(c => c.GetType().Name).ToArray()); sb.AppendLine("단계" + lv + " " + t.name + (r != null ? " 화면=" + ScreenRect(r) : "") + " [" + masks + "]"); if (t.GetComponent<NoteBookUI>() != null) break; t = t.parent; lv++; }
            return sb.ToString();
        }
        public static void Remake() { if (made != null) Object.Destroy(made); if (tuck != null) Object.Destroy(tuck); made = null; tuck = null; next = 0f; Tick(); }
        // 0.7.35: 원래 인덱스처럼 오른쪽 끝을 곧게 잘라(TuckFrac = 그림 너비 비율) 원래 인덱스 오른쪽 끝선에 맞춤 -> 책장 사이에 꽂힌 모양.
        // 띠 묶음의 잘라내기(마스크)에 걸리지 않게 maskable 끔(모자 왼쪽·띠 아래가 대각선으로 잘리던 문제)
        static GameObject tuck; public static float TuckFrac = 0.05f; public static int SortAdd = 1000;
        static void Make()
        {
            if (!loaded) LoadCfg();
            var me = RAPI.GetLocalPlayer(); if (me == null) return;
            var nb = Object.FindObjectsOfType<NoteBookUI>().FirstOrDefault(x => Traverse.Create(x).Field("player").GetValue<Network_Player>() == me);
            if (nb == null) { Info = "수첩 없음"; return; }
            var all = nb.GetComponentsInChildren<Notebook_ThumbnailShortcut>(true).Where(x => x.transform is RectTransform).ToList();
            if (all.Count == 0) { Info = "띠 없음"; return; }
            // 같은 부모에 있는 띠 중 화면에서 가장 아래(로컬 y 최소) 두 개로 간격 계산
            var par = all.GroupBy(x => x.transform.parent).OrderByDescending(g => g.Count()).First().Select(x => (RectTransform)x.transform).ToList();
            par.Sort((a, b) => b.anchoredPosition.y.CompareTo(a.anchoredPosition.y));
            // 2026-12-14: 아직 안 열린 장(예: 유토피아) 띠는 꺼져 있어 세로 정렬이 자리를 안 잡아 줌(옛 자리 그대로). 그 띠 기준이면 도감 띠가 멀리 떨어짐 -> 켜진 띠만 기준
            var vis = par.Where(x => x.gameObject.activeSelf).ToList(); if (vis.Count == 0) vis = par; tabsAll = par;
            var last = vis[vis.Count - 1]; var prev = vis.Count > 1 ? vis[vis.Count - 2] : null;
            // 복제 원본(dexTab2): 지역 띠 글씨체엔 한글이 없어 네모로 깨지고 보라 위 주황이 갈색이 됨 -> 한글이 나오는 '첫 번째 장' 띠(밝은 노랑)를 복제
            System.Func<Component, string> txt = c => { var pi = c.GetType().GetProperty("text"); return pi != null && pi.PropertyType == typeof(string) ? (pi.GetValue(c, null) as string ?? "") : null; };
            RectTransform src = par.FirstOrDefault(x => x.GetComponentsInChildren<Component>(true).Any(c => c != null && !(c is UnityEngine.UI.InputField) && (txt(c) ?? "").Any(ch => ch >= 0xAC00 && ch <= 0xD7A3)));
            if (src == null) src = par.OrderBy(x => x.GetSiblingIndex()).First();
            var go = Object.Instantiate(src.gameObject, last.parent, false); go.name = "RMF_DexTab";
            var sc = go.GetComponent<Notebook_ThumbnailShortcut>(); if (sc != null) Object.DestroyImmediate(sc);
            // 번역·글자 자동 교체 부품 제거(우리 글자를 덮어쓰지 않게)
            foreach (var c in go.GetComponentsInChildren<Component>(true)) { if (c == null) continue; var tn = c.GetType().Name; if (tn.Contains("Localize") || tn.Contains("EventTrigger")) Object.DestroyImmediate(c); }
            var btn = go.GetComponent<UnityEngine.UI.Button>() ?? go.GetComponentInChildren<UnityEngine.UI.Button>(true);
            if (btn != null) { btn.onClick = new UnityEngine.UI.Button.ButtonClickedEvent(); btn.onClick.AddListener(() => { RmfCookbook.Open(); }); }
            var rt = (RectTransform)go.transform; bool layout = last.parent.GetComponents<Component>().Any(c => c != null && c.GetType().Name.Contains("LayoutGroup"));
            if (layout) go.transform.SetSiblingIndex(par.Max(x => x.GetSiblingIndex()) + 1);
            if (layout && PlaceLevel >= 0) { var le = go.GetComponent<UnityEngine.UI.LayoutElement>() ?? go.AddComponent<UnityEngine.UI.LayoutElement>(); le.ignoreLayout = true; rt.anchorMin = last.anchorMin; rt.anchorMax = last.anchorMax; rt.pivot = last.pivot; rt.sizeDelta = last.sizeDelta; }
            else { var step = prev != null ? (last.anchoredPosition - prev.anchoredPosition) : new Vector2(0, -last.rect.height * 1.25f); rt.anchoredPosition = last.anchoredPosition + step * GapScale; }
            // 글자
            int texts = 0; foreach (var c in go.GetComponentsInChildren<Component>(true)) { if (c == null) continue; var pi = c.GetType().GetProperty("text"); if (pi == null || pi.PropertyType != typeof(string) || !pi.CanWrite || c is UnityEngine.UI.InputField) continue; pi.SetValue(c, Main.Lang("요리 도감", "Cookbook"), null); texts++; }
            // 띠 색: 가장 큰 그림(띠 바탕)만
            var imgs = go.GetComponentsInChildren<UnityEngine.UI.Image>(true).ToList(); var bgImg = imgs.OrderByDescending(i => i.rectTransform.rect.width * i.rectTransform.rect.height).FirstOrDefault(); if (bgImg != null) bgImg.color = TabColor;
            madeLang = Main.Lang("ko", "en");
            Sprite tabSp = UseImage && Main.instance != null ? Main.instance.Icon("dextab_" + madeLang) : null; bool img = tabSp != null && bgImg != null;
            if (img)
            {
                foreach (var c in go.GetComponentsInChildren<Component>(true)) { if (c == null) continue; var pi = c.GetType().GetProperty("text"); if (pi != null && pi.PropertyType == typeof(string) && pi.CanWrite && !(c is UnityEngine.UI.InputField)) pi.SetValue(c, "", null); }
                foreach (var im2 in imgs) if (im2 != bgImg) im2.enabled = false;
                bgImg.sprite = tabSp; bgImg.color = Color.white; bgImg.preserveAspect = true;
                bgImg.type = UnityEngine.UI.Image.Type.Filled; bgImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal; bgImg.fillOrigin = 0; bgImg.fillAmount = 1f - TuckFrac; bgImg.maskable = false;
                try { var zm = new Material(bgImg.materialForRendering); zm.name = "RMF_DexTabMat"; zm.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always); bgImg.material = zm; } catch { }
                float hh = last.rect.height * ImgScale, ww = hh * tabSp.rect.width / tabSp.rect.height;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(1f, 0f); rt.sizeDelta = new Vector2(ww, hh);
                // 왼쪽 책장 모서리가 모자를 덮지 않게 이 띠만 수첩 위에 그림(겹친 캔버스 + 클릭 받기)
                if (OnTop) { var pc = last.GetComponentInParent<Canvas>(); var cv = go.GetComponent<Canvas>() ?? go.AddComponent<Canvas>(); cv.overrideSorting = true; cv.sortingOrder = (pc != null ? pc.sortingOrder : 0) + SortAdd; if (go.GetComponent<UnityEngine.UI.GraphicRaycaster>() == null) go.AddComponent<UnityEngine.UI.GraphicRaycaster>(); }
                if (bgImg.transform != go.transform) { var br = bgImg.rectTransform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero; }
            }
            // 요리사 모자 그림(트로피 아이콘)을 띠 왼쪽 끝에 (그림 띠가 없을 때만)
            var hat = ItemManager.GetItemByName("RMF_trophy_chefhat"); Sprite sp = !img && hat != null ? hat.settings_Inventory.Sprite : null;
            if (sp != null)
            {
                var ig = new GameObject("RMF_DexTabHat", typeof(RectTransform)); ig.transform.SetParent(go.transform, false); var im = ig.AddComponent<UnityEngine.UI.Image>(); im.sprite = sp; im.preserveAspect = true; im.raycastTarget = false;
                var irt = (RectTransform)ig.transform; float h = rt.rect.height * IconScale; irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f); irt.pivot = new Vector2(0.5f, 0.5f); irt.sizeDelta = new Vector2(h, h); irt.anchoredPosition = new Vector2(HatX * h, 0f); irt.localEulerAngles = new Vector3(0, 0, HatTilt); hatObj = ig;
            }
            go.SetActive(true); made = go; colLast = last; nbRef = nb; if (layout && PlaceLevel >= 0) Place();
            Info = "만듦 띠수=" + par.Count + " 원본=" + src.name + " 맨아래=" + last.name + " 위치=" + last.anchoredPosition + " 새위치=" + rt.anchoredPosition + " 크기=" + rt.rect.size + " 레이아웃=" + layout + " 글자=" + texts + " 그림수=" + imgs.Count + " 모자=" + (sp != null) + " 버튼=" + (btn != null);
            Debug.Log("[RaftMoreFoods] 도감 띠 " + Info);
        }
    }

    // 0.7.35: 요리 도감(수첩 화면). 수첩 캔버스(NotebookCanvas)에 그림 한 장(RawImage)을 붙이고, 그 그림(RenderTexture)에 시안 좌표(1672x941 기준)로 그림
    // 시안 v16: 탭 모든 요리/식사/음료/숨은 효과/모드 설명, 왼쪽 쪽 카드 4줄 스크롤, 오른쪽 쪽 상세
    public static class RmfBurst
    {
        public static System.Collections.IEnumerator Frames(int n, int x, int y, int w, int h)
        {
            for (int k = 0; k < n; k++)
            {
                yield return new WaitForEndOfFrame();
                try
                {
                    var tex = ScreenCapture.CaptureScreenshotAsTexture(); int yy = tex.height - y - h; var px = tex.GetPixels(x, yy, w, h);
                    var o = new Texture2D(w, h, TextureFormat.RGB24, false); o.SetPixels(px); o.Apply();
                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath, "RMF_shots", "fr_" + k + ".png"), o.EncodeToPNG()); Object.Destroy(o); Object.Destroy(tex);
                }
                catch { }
            }
        }
        public static System.Collections.IEnumerator Run(int n, float fx0, float fx1)
        {
            var rows = new List<float[][]>(); int w = 0, h = 0; var times = new List<float>();
            for (int k = 0; k < n; k++)
            {
                yield return new WaitForEndOfFrame();
                Texture2D tex = null;
                try
                {
                    tex = ScreenCapture.CaptureScreenshotAsTexture(); w = tex.width; h = tex.height;
                    var ys = new[] { 0.3f, 0.5f, 0.72f }; var pr = new float[ys.Length][];
                    for (int li = 0; li < ys.Length; li++) { var px = tex.GetPixels(0, (int)(h * ys[li]), w, 1); pr[li] = px.Select(c => 0.3f * c.r + 0.59f * c.g + 0.11f * c.b).ToArray(); }
                    rows.Add(pr); times.Add(Time.unscaledTime);
                }
                catch { }
                if (tex != null) Object.Destroy(tex);
            }
            var sb = new StringBuilder(); int x0 = (int)(w * fx0), x1 = (int)(w * fx1); const int R = 12;
            sb.AppendLine("BURST " + rows.Count + "장 화면 " + w + "x" + h + " 구간 x " + x0 + "~" + x1 + " 간격 " + (times.Count > 1 ? ((times[times.Count - 1] - times[0]) / (times.Count - 1) * 1000f).ToString("F1") : "-") + "ms");
            var sh = new List<float>(); float prev = 0f; var steps = new List<float>();
            for (int k = 1; k < rows.Count; k++)
            {
                var ssd = new double[2 * R + 1];
                for (int s = -R; s <= R; s++) { double v = 0; for (int li = 0; li < 3; li++) for (int x = Mathf.Max(x0, R); x < Mathf.Min(x1, w - R); x++) { double d = rows[0][li][x] - rows[k][li][x + s]; v += d * d; } ssd[s + R] = v; }
                int bi = 0; for (int i = 1; i < ssd.Length; i++) if (ssd[i] < ssd[bi]) bi = i;
                float sub = 0f; if (bi > 0 && bi < ssd.Length - 1) { double den = ssd[bi - 1] - 2 * ssd[bi] + ssd[bi + 1]; if (den > 1e-9) sub = (float)(0.5 * (ssd[bi - 1] - ssd[bi + 1]) / den); }
                float val = bi - R + sub; sh.Add(val); steps.Add(Mathf.Abs(val - prev)); prev = val;
            }
            if (sh.Count > 0) sb.AppendLine("이동 폭 " + (sh.Max() - Mathf.Min(0f, sh.Min())).ToString("F2") + "px, 프레임간 평균 " + steps.Average().ToString("F2") + "px 최대 " + steps.Max().ToString("F2") + "px");
            sb.AppendLine(string.Join(",", sh.Select(v => v.ToString("F2")).ToArray()));
            System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "RMF_shots", "burst.txt"), sb.ToString());
        }
    }

    public static class RmfCookbook
    {
        public static bool Active, Edit, PreviewAll; public static string Info = ""; public static float ZOff = -1f; public static bool ZAlways = true; static Material zMat; public static bool Overlay = true; public static int ColMode = 1; /* 0=그대로 1=sRGB 쓰기 켬 2=끔 */ static GameObject ovGo; static UnityEngine.UI.RawImage ovRaw;
        public static void Apply() { SaveCfg(); Place(); }
        public static void TabTo(int i) { if (i >= NTAB) { SetTab(3); GPage = Mathf.Min(NPG - 1, i - 3); } else SetTab(i); } // 점검 명령: tab 4 = 모드 설명 2쪽, tab 5 = 3쪽(통발), tab 6 = 4쪽
        public static void ScrollTo(float v) { scrollT = scroll = v; }
        const float TX = 590f, TY = 26f, TW = 990f, TH = 800f, K = 1.25f; // 0.7.35: 펼친 면 전체를 덮도록 넓힘(예전 600,30,970,790)
        // 그림을 붙일 자리(캔버스 단위, 가운데 기준). RMF_cookbook.txt 에 저장(F10 으로 조절)
        public static float PX = -1.3f, PY = -3.4f, PW = 518.5f, PH = 431f; public static bool FlipY; // 2026-12-11: 기본 책 종이(아래 쌓인 종이 포함)에 맞춤. 배경 cb_bg는 기본 책처럼 가운데로 휘는 한 장 종이 모양
        static readonly float D_PX = -1.3f, D_PY = -3.4f, D_PW = 518.5f, D_PH = 431f;
        static RenderTexture rt; static GameObject host; static UnityEngine.UI.RawImage raw; static NoteBookUI nb; static Canvas canvas; static readonly List<GameObject> hiddenPages = new List<GameObject>();
        public static int Tab; static int listTab; static string sel; static float scroll, scrollT; static bool dragThumb; static bool cfgLoaded;
        // 카드 칸(시안 v16)
        const float GX0 = 642f, CW = 100f, CH = 103f, GAP = 4f, GY0 = 313f, CLIPB = 795f, LASTB = 742f, TRX = 1061f, TRW = 6f;
        const float TABIW = 330f / 294f, TABIH = 150f / 120f; static readonly Color TON = new Color(0.11f, 0.10f, 0.20f, 1f);
        const float TX0 = 1114.5f /* 2026-12-11: 탭 4개, 오른쪽 면(1079~1578) 양쪽 여백 35.5 */, TABW = 98f, TABH = 40f, TABP = 110f /* 탭 사이 틈 12 */, TABCY = 112f;
        static Color C(int r, int g, int b, int a) { return new Color(r / 255f, g / 255f, b / 255f, a / 255f); }
        static Color C(int r, int g, int b) { return C(r, g, b, 255); }
        static readonly Color INK = C(45, 42, 60), SUB = C(95, 80, 65), TCOL = C(42, 37, 70), TOFF = C(46, 44, 74), TITLE = C(42, 47, 83), BROWN = C(62, 40, 25), ORC = C(160, 105, 55);
        static string L(string ko, string en) { return Main.Lang(ko, en); }
        static string CfgPath { get { return System.IO.Path.Combine(Application.persistentDataPath, "RMF_cookbook.txt"); } }
        static string FavPath { get { return System.IO.Path.Combine(Application.persistentDataPath, "RMF_dexfav.txt"); } }
        public static readonly HashSet<string> Fav = new HashSet<string>(); static bool favLoaded;

        static void LoadCfg()
        {
            cfgLoaded = true;
            try
            {
                if (!System.IO.File.Exists(CfgPath)) return; var ci = System.Globalization.CultureInfo.InvariantCulture;
                foreach (var l in System.IO.File.ReadAllLines(CfgPath))
                {
                    var kv = l.Split('='); if (kv.Length != 2) continue; float f; if (kv[0] == "flip") { FlipY = kv[1].Trim() == "1"; continue; }
                    if (!float.TryParse(kv[1], System.Globalization.NumberStyles.Float, ci, out f)) continue;
                    if (kv[0] == "x") PX = f; else if (kv[0] == "y") PY = f; else if (kv[0] == "w") PW = f; else if (kv[0] == "h") PH = f; else if (kv[0] == "stab") Stab = (int)f; else if (kv[0] == "stabrate") StabRate = f;
                }
            }
            catch { }
        }
        static void SaveCfg() { try { var ci = System.Globalization.CultureInfo.InvariantCulture; System.IO.File.WriteAllText(CfgPath, "x=" + PX.ToString("F2", ci) + "\ny=" + PY.ToString("F2", ci) + "\nw=" + PW.ToString("F2", ci) + "\nh=" + PH.ToString("F2", ci) + "\nflip=" + (FlipY ? 1 : 0) + "\nstab=" + Stab + "\nstabrate=" + StabRate.ToString("F2", ci) + "\n"); } catch { } }
        static void LoadFav() { favLoaded = true; try { if (System.IO.File.Exists(FavPath)) foreach (var x in System.IO.File.ReadAllText(FavPath).Split(new[] { ',', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries)) Fav.Add(x.Trim()); } catch { } }
        public static void ToggleFav(string id) { if (!favLoaded) LoadFav(); if (id == null) return; if (!Fav.Remove(id)) Fav.Add(id); try { System.IO.File.WriteAllText(FavPath, string.Join(",", Fav.ToArray())); } catch { } }

        // ---------- 그림 ----------
        static readonly Dictionary<string, Texture> texs = new Dictionary<string, Texture>();
        static Texture T(string n)
        {
            Texture t; if (texs.TryGetValue(n, out t)) return t;
            var sp = Main.instance != null ? Main.instance.Icon(n) : null; t = sp != null ? sp.texture : null;
            // 0.7.35: Clamp. 기본(Repeat)이면 그림 반대편 끝 테두리가 비쳐 카드 위·왼쪽에 옅은 직각 선이 생겼음
            if (t != null) { t.filterMode = FilterMode.Trilinear; t.anisoLevel = 4; t.wrapMode = TextureWrapMode.Clamp; }
            texs[n] = t; return t;
        }
        static Rect clip = new Rect(-100000f, -100000f, 200000f, 200000f);
        static readonly Rect UV1 = new Rect(0f, 0f, 1f, 1f);
        // d: 시안 좌표, uv: 0~1 (아래가 0)
        static void Q(Texture t, Rect d, Rect uv, Color c)
        {
            if (t == null || d.width <= 0f || d.height <= 0f) return;
            float x0 = Mathf.Max(d.xMin, clip.xMin), x1 = Mathf.Min(d.xMax, clip.xMax), y0 = Mathf.Max(d.yMin, clip.yMin), y1 = Mathf.Min(d.yMax, clip.yMax);
            if (x1 <= x0 || y1 <= y0) return;
            if (x0 != d.xMin || x1 != d.xMax || y0 != d.yMin || y1 != d.yMax)
            {
                float u0 = uv.xMin + (x0 - d.xMin) / d.width * uv.width, u1 = uv.xMin + (x1 - d.xMin) / d.width * uv.width;
                float vT = uv.yMax - (y0 - d.yMin) / d.height * uv.height, vB = uv.yMax - (y1 - d.yMin) / d.height * uv.height;
                uv = Rect.MinMaxRect(u0, vB, u1, vT); d = Rect.MinMaxRect(x0, y0, x1, y1);
            }
            Graphics.DrawTexture(new Rect((d.x - TX) * K, (d.y - TY) * K, d.width * K, d.height * K), t, uv, 0, 0, 0, 0, new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, c.a * 0.5f));
        }
        static void Img(string n, float cx, float cy, float w, float h) { Q(T(n), new Rect(cx - w / 2f, cy - h / 2f, w, h), UV1, Color.white); }
        static void ImgTL(string n, float x, float y, float w, float h) { Q(T(n), new Rect(x, y, w, h), UV1, Color.white); }
        static void Spr(Sprite s, float cx, float cy, float size, Color c)
        {
            if (s == null || s.texture == null) return; var tr = s.textureRect; var tx = s.texture; float asp = tr.width / Mathf.Max(1f, tr.height);
            float w = asp >= 1f ? size : size * asp, h = asp >= 1f ? size / asp : size;
            Q(tx, new Rect(cx - w / 2f, cy - h / 2f, w, h), new Rect(tr.x / tx.width, tr.y / tx.height, tr.width / tx.width, tr.height / tx.height), c);
        }
        static Sprite ItemSprite(string id) { Item_Base it; return Main.newItems.TryGetValue(id, out it) && it != null ? it.settings_Inventory.Sprite : null; }

        // ---------- 글자(Jua 글자판) ----------
        class Gl { public Rect uv; public float adv, x0, y0, x1, y1; public bool ink; }
        static Texture2D fontTex; static Dictionary<int, Gl> gl; static float fCell = 56f, fCellH = 60f, fSize = 44f, refMid = 30f;
        static bool LoadFont()
        {
            if (gl != null) return fontTex != null;
            gl = new Dictionary<int, Gl>();
            try
            {
                var b = Main.Embedded("cb_font.png"); var m = Main.Embedded("cb_font.txt"); if (b == null || m == null) { Info += " 글자판없음"; return false; }
                fontTex = new Texture2D(2, 2, TextureFormat.RGBA32, true); if (!fontTex.LoadImage(b, true)) { fontTex = null; return false; }
                fontTex.name = "RMF_cb_font"; fontTex.filterMode = FilterMode.Trilinear; fontTex.anisoLevel = 4; fontTex.wrapMode = TextureWrapMode.Clamp; fontTex.mipMapBias = -0.4f; Main.created.Add(fontTex);
                var ci = System.Globalization.CultureInfo.InvariantCulture; var lines = Encoding.UTF8.GetString(m).Split('\n'); var h0 = lines[0].Trim().Split(' ');
                fCell = float.Parse(h0[1], ci); fCellH = float.Parse(h0[2], ci); fSize = float.Parse(h0[4], ci); int cols = int.Parse(h0[6]); float W = fontTex.width, H = fontTex.height;
                for (int i = 1; i < lines.Length; i++)
                {
                    var p = lines[i].Trim().Split(' '); if (p.Length < 7) continue; int code = int.Parse(p[0]), idx = int.Parse(p[1]);
                    float cx = (idx % cols) * fCell, cy = (idx / cols) * fCellH;
                    var g = new Gl { uv = new Rect(cx / W, 1f - (cy + fCellH) / H, fCell / W, fCellH / H), adv = float.Parse(p[2], ci), x0 = float.Parse(p[3], ci), y0 = float.Parse(p[4], ci), x1 = float.Parse(p[5], ci), y1 = float.Parse(p[6], ci) };
                    g.ink = g.x1 > g.x0; gl[code] = g;
                }
                Gl ga; if (gl.TryGetValue(0xAC00, out ga) && ga.ink) refMid = (ga.y0 + ga.y1) / 2f;
                return true;
            }
            catch (Exception e) { Info += " 글자판오류 " + e.Message; fontTex = null; return false; }
        }
        struct TBox { public float x0, y0, x1, y1, w; }
        static TBox Measure(string s)
        {
            var t = new TBox { x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f }; float pen = 0f;
            foreach (var ch in s)
            {
                Gl g; if (!gl.TryGetValue(ch, out g)) { pen += fSize * 0.5f; continue; }
                if (g.ink) { t.x0 = Mathf.Min(t.x0, pen + g.x0); t.x1 = Mathf.Max(t.x1, pen + g.x1); t.y0 = Mathf.Min(t.y0, g.y0); t.y1 = Mathf.Max(t.y1, g.y1); }
                pen += g.adv;
            }
            t.w = t.x1 > t.x0 ? t.x1 - t.x0 : 0f; return t;
        }
        static float TxtW(string s, float px) { if (string.IsNullOrEmpty(s) || !LoadFont()) return 0f; return Measure(s).w * px / fSize; }
        // 잉크 기준 배치: ax 0=왼쪽 0.5=가운데 1=오른쪽, cy=잉크 세로 가운데(fixedV면 '가' 기준 줄 가운데)
        static float Txt(string s, float x, float cy, float px, Color c, float ax, bool fixedV)
        {
            if (string.IsNullOrEmpty(s) || !LoadFont()) return 0f; var t = Measure(s); if (t.w <= 0f) return 0f; float k = px / fSize;
            float ox = x - (t.x0 + t.w * ax) * k, oy = cy - (fixedV ? refMid : (t.y0 + t.y1) / 2f) * k, pen = 0f;
            foreach (var ch in s) { Gl g; if (!gl.TryGetValue(ch, out g)) { pen += fSize * 0.5f; continue; } if (g.ink) Q(fontTex, new Rect(ox + pen * k, oy, fCell * k, fCellH * k), g.uv, c); pen += g.adv; }
            return t.w * k;
        }
        static float Txt(string s, float x, float cy, float px, Color c, float ax) { return Txt(s, x, cy, px, c, ax, false); }
        // 2026-12-12: 한국어가 아닌 게임 언어(독일어·러시아어·중국어 등)에서는 원래 게임 재료 이름이 그 언어로 와서 도감 글자판(한글+영문)에 없는 글자가 빠짐 -> 영어 이름으로, 그래도 없는 글자가 있으면 아이템 코드 이름으로
        public static readonly List<Canvas> HiddenCanvases = new List<Canvas>();
        static readonly Dictionary<string, string> ShortEn = new Dictionary<string, string> { { "Head_PoisonPuffer", "Puffer Head" } };
        static readonly Dictionary<Item_Base, string> ingNameCache = new Dictionary<Item_Base, string>(); static string ingNameLang = "";
        static string IngName(Item_Base x)
        {
            if (x == null) return "";
            string n = x.settings_Inventory.DisplayName;
            if (Main.IsKorean) return n;
            string lc = ""; try { lc = LocalizationManager.CurrentLanguageCode ?? ""; } catch { }
            if (lc != ingNameLang) { ingNameCache.Clear(); ingNameLang = lc; }
            string cached; if (ingNameCache.TryGetValue(x, out cached)) return cached;
            string[] nm;
            if (Main.Names.TryGetValue(x, out nm) && !string.IsNullOrEmpty(nm[1])) n = nm[1];
            else
            {
                try { var t = LocalizationManager.GetTranslation(x.settings_Inventory.LocalizationTerm, true, 0, true, false, null, "English"); if (!string.IsNullOrEmpty(t)) n = t.Split('@')[0]; } catch { }
            }
            // 2026-12-12: 영어 이름이 한국어보다 많이 줄어드는 원래 게임 재료는 도감에서만 짧은 이름으로(화면 배치는 그대로)
            string sn; if (ShortEn.TryGetValue(x.UniqueName, out sn)) n = sn;
            if (LoadFont() && (string.IsNullOrEmpty(n) || n.Any(ch => ch != ' ' && !gl.ContainsKey(ch))))
                n = x.UniqueName.Replace("Placeable_", "").Replace('_', ' ');
            ingNameCache[x] = n; return n;
        }
        // 2026-12-12 langcheck: 지금 언어로 도감 글자가 얼마나 줄어드는지(카드 이름·상세 제목·재료 이름). 한국어 최소(카드 11.5, 제목 24)와 비교용
        public static string FitReport()
        {
            if (!LoadFont()) return "FIT 글자판 없음";
            var sb = new StringBuilder(); float minCard = 99f, minTitle = 99f, minIng = 99f; int small = 0;
            foreach (var d in Data.Dishes)
            {
                string nm = L(d.ko, d.en); float fs = nm.Length > 7 ? 11.5f : 13.5f;
                float card = Fit(nm, fs, CW - 12f, 1f), title = Fit(nm, 34f, 164f, 1f);
                minCard = Mathf.Min(minCard, card); minTitle = Mathf.Min(minTitle, title);
                if (card < 10.5f || title < 20f) { small++; sb.AppendLine("FIT_DISH " + d.id + " '" + nm + "' 카드 " + card.ToString("F1") + " 제목 " + title.ToString("F1")); }
                foreach (var c in d.cost) foreach (var tk in c[0].Split('|'))
                {
                    Item_Base x = null; if (tk.StartsWith("KK:")) Main.newItems.TryGetValue(tk.Substring(3), out x); else x = Main.V(tk);
                    string inm = x != null ? IngName(x) : tk; float ip = Fit(inm, 15f, 80f, 1f); minIng = Mathf.Min(minIng, ip);
                    if (ip < 10.5f) { small++; sb.AppendLine("FIT_ING " + d.id + " '" + inm + "' " + ip.ToString("F1")); }
                }
            }
            sb.AppendLine("FIT 최소 카드 " + minCard.ToString("F1") + " 제목 " + minTitle.ToString("F1") + " 재료 " + minIng.ToString("F1") + " 작은것 " + small);
            return sb.ToString();
        }
        // 폭에 맞춰 글자 크기 줄이기
        static float Fit(string s, float px, float maxW, float minPx) { float w = TxtW(s, px); if (w <= maxW || w <= 0f) return px; return Mathf.Max(minPx, px * maxW / w); }
        static List<string> DescLines(string desc, float px, float w)
        {
            var res = new List<string>(); if (string.IsNullOrEmpty(desc)) return res;
            string s = desc.Replace("\r", "");
            foreach (var pre in new[] { "냄비 요리.", "주서기 음료.", "Cooking pot dish.", "Juicer drink." }) if (s.StartsWith(pre)) { s = s.Substring(pre.Length).TrimStart(); break; }
            foreach (var k in new[] { " 먹으면 ", " Restores ", " 효과: ", " Effect: " }) s = s.Replace(k, "\n" + k.TrimStart());
            foreach (var para in s.Split('\n'))
            {
                string p = para.Trim(); if (p.Length == 0) continue;
                if (p.StartsWith("먹으면") || p.StartsWith("Restores") || p.StartsWith("효과:") || p.StartsWith("Effect:")) { res.AddRange(Wrap(p, px, w)); continue; }
                foreach (var sen in System.Text.RegularExpressions.Regex.Split(p, @"(?<=[.!?])\s+")) if (sen.Trim().Length > 0) res.AddRange(Wrap(sen.Trim(), px, w));
            }
            return res;
        }
        static List<string> Wrap(string s, float px, float maxW)
        {
            var res = new List<string>(); if (string.IsNullOrEmpty(s)) return res;
            foreach (var para in s.Replace("\r", "").Split('\n'))
            {
                string cur = "";
                foreach (var w in para.Split(' '))
                {
                    if (w.Length == 0) continue; string t = cur.Length == 0 ? w : cur + " " + w;
                    if (TxtW(t, px) <= maxW) { cur = t; continue; }
                    if (cur.Length > 0) { res.Add(cur); cur = ""; }
                    // 한 낱말이 너무 길면 글자 단위로 자름
                    string part = "";
                    foreach (var ch in w) { if (TxtW(part + ch, px) > maxW && part.Length > 0) { res.Add(part); part = ""; } part += ch; }
                    cur = part;
                }
                if (cur.Length > 0) res.Add(cur);
            }
            return res;
        }

        // ---------- 열기·닫기 ----------
        static bool EnsureHost()
        {
            if (host != null && nb != null && canvas != null) return true;
            if (!cfgLoaded) LoadCfg(); if (!favLoaded) LoadFav();
            var me = RAPI.GetLocalPlayer(); if (me == null) return false;
            nb = Object.FindObjectsOfType<NoteBookUI>().FirstOrDefault(x => Traverse.Create(x).Field("player").GetValue<Network_Player>() == me); if (nb == null) { Info = "수첩 없음"; return false; }
            canvas = nb.GetComponentsInChildren<Canvas>(true).FirstOrDefault(c => c.name == "NotebookCanvas"); if (canvas == null) canvas = nb.GetComponentInChildren<Canvas>(true); if (canvas == null) { Info = "캔버스 없음"; return false; }
            if (rt == null) { rt = new RenderTexture(Mathf.RoundToInt(TW * K), Mathf.RoundToInt(TH * K), 0, RenderTextureFormat.ARGB32) { name = "RMF_Cookbook", filterMode = FilterMode.Bilinear }; rt.Create(); }
            host = new GameObject("RMF_Cookbook", typeof(RectTransform)); host.layer = canvas.gameObject.layer; host.transform.SetParent(canvas.transform, false);
            raw = host.AddComponent<UnityEngine.UI.RawImage>(); raw.texture = rt; raw.raycastTarget = true;
            Place(); host.SetActive(false);
            Info = "만듦 캔버스=" + canvas.name + " 방식=" + canvas.renderMode + " 크기=" + ((RectTransform)canvas.transform).rect.size;
            return true;
        }
        static void Place()
        {
            if (host == null) return; var r = (RectTransform)host.transform;
            float pz = 0f; if (canvas != null) foreach (Transform ch in canvas.transform) if (ch.name.StartsWith("NoteBookPage")) { pz = Mathf.Min(pz, ch.localPosition.z); }
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f); r.anchoredPosition3D = new Vector3(PX, PY, pz + ZOff); r.sizeDelta = new Vector2(PW, PH); r.localScale = Vector3.one; r.localRotation = Quaternion.identity;
            if (raw != null) { if (zMat == null) { zMat = new Material(raw.material); zMat.name = "RMF_CookbookMat"; } zMat.SetInt("unity_GUIZTestMode", ZAlways ? (int)UnityEngine.Rendering.CompareFunction.Always : (int)UnityEngine.Rendering.CompareFunction.LessEqual); raw.material = zMat; }
            if (raw != null) { raw.uvRect = FlipY ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f); raw.color = Overlay ? new Color(1f, 1f, 1f, 0f) : Color.white; raw.texture = Overlay ? null : rt; }
            host.transform.SetAsLastSibling();
        }
        public static void Open()
        {
            if (!Dex.On || !EnsureHost()) return; Dex.Ensure();
            bool shown = false; try { shown = nb.isDisplayed; } catch { }
            if (!shown && CanvasHelper.ActiveMenu == MenuType.None) { try { nb.ToggleBookActivity(); } catch { } }
            if (Active) return;
            Active = true; host.SetActive(true); Place(); HidePages(); Late();
            if (sel == null || !Data.Dishes.Any(d => d.id == sel)) { var l = List(listTab); sel = l.Count > 0 ? l[0] : null; }
        }
        public static void Close() { if (!Active) return; Unfreeze(); Active = false; Edit = false; dragThumb = false; if (host != null) host.SetActive(false); if (ovGo != null) ovGo.SetActive(false); foreach (var g in hiddenPages) if (g != null) g.SetActive(true); hiddenPages.Clear(); }
        // 도감 닫고 수첩도 닫기(F7)
        public static void CloseBook() { Close(); try { if (nb != null && nb.isDisplayed) nb.ToggleBookActivity(); } catch { } }
        static void HidePages()
        {
            if (canvas == null) return;
            foreach (Transform ch in canvas.transform) { if (ch.gameObject == host || !ch.gameObject.activeSelf || !ch.name.StartsWith("NoteBookPage")) continue; ch.gameObject.SetActive(false); hiddenPages.Add(ch.gameObject); }
        }

        // 2026-12-11: 기본 책 떨림 없애기. 원점에서 먼 곳에서는 Raft 원래 책도 프레임마다 0.2px 안팎 떨림(모드 없어도 같음).
        // 도감이 열려 자세가 잡히면 손 카메라 장면(손·책)을 한 번 찍어 정지 그림으로 보여 주고, 실제 손 카메라 그리기는 잠시 끔. 닫으면 원래대로
        public static bool Freeze = false; static RenderTexture frzRT; static UnityEngine.UI.RawImage frzRaw; static int frzMaskOld = -1; static Camera frzCam; public static string FrzInfo = "-";
        static void FreezeTick()
        {
            var cam = canvas != null ? canvas.worldCamera : null;
            bool want = Freeze && Active && Overlay && ovGo != null && cam != null && stabHas && Time.unscaledTime - stabSince > StabSettle + 0.3f;
            if (want && frzRT != null && (frzRT.width != Screen.width || frzRT.height != Screen.height)) Unfreeze();
            if (!want) { FrzInfo = "대기 Freeze=" + Freeze + " Active=" + Active + " Overlay=" + Overlay + " ov=" + (ovGo != null) + " cam=" + (cam != null ? cam.name : "-") + " stabHas=" + stabHas + " 지난초=" + (Time.unscaledTime - stabSince).ToString("F2") + " Stab=" + Stab + " " + StabInfo; Unfreeze(); return; }
            if (frzMaskOld >= 0) return;
            int lay = -1; try { var rend = Traverse.Create(nb).Field("noteBookRenderer").GetValue<Renderer>(); if (rend != null) lay = rend.gameObject.layer; } catch { }
            if (lay < 0 || (cam.cullingMask & (1 << lay)) == 0) { FrzInfo = "층 없음"; return; }
            if (frzRT == null) { frzRT = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32); frzRT.Create(); }
            var oldT = cam.targetTexture; var oldF = cam.clearFlags; var oldBg = cam.backgroundColor;
            Behaviour pp = null; foreach (var b in cam.GetComponents<Behaviour>()) if (b != null && b.GetType().Name == "PostProcessingBehaviour") pp = b; bool ppOn = pp != null && pp.enabled;
            // 손 카메라 설정을 그대로 복사한 촬영용 카메라로 한 번 찍음(원래 카메라는 건드리지 않음)
            int opaque = 0;
            try
            {
                if (frzShotCam == null) { var cg = new GameObject("RMF_FreezeCam"); Object.DontDestroyOnLoad(cg); frzShotCam = cg.AddComponent<Camera>(); frzShotCam.enabled = false; }
                frzShotCam.CopyFrom(cam); frzShotCam.transform.position = cam.transform.position; frzShotCam.transform.rotation = cam.transform.rotation;
                frzShotCam.clearFlags = CameraClearFlags.SolidColor; frzShotCam.backgroundColor = new Color(0f, 0f, 0f, 0f); frzShotCam.targetTexture = frzRT; frzShotCam.cullingMask = FrzAllLayers ? ~0 : (1 << lay); frzShotCam.depth = -100;
                frzShotCam.Render(); frzShotCam.targetTexture = null;
                var prev = RenderTexture.active; RenderTexture.active = frzRT; var tt = new Texture2D(64, 36, TextureFormat.RGBA32, false);
                var small = RenderTexture.GetTemporary(64, 36, 0, RenderTextureFormat.ARGB32); Graphics.Blit(frzRT, small); RenderTexture.active = small; tt.ReadPixels(new Rect(0, 0, 64, 36), 0, 0); tt.Apply();
                foreach (var px in tt.GetPixels()) if (px.a > 0.05f) opaque++; RenderTexture.active = prev; RenderTexture.ReleaseTemporary(small); Object.Destroy(tt);
            }
            catch (System.Exception ex) { FrzInfo = "찍기 실패 " + ex.Message; return; }
            if (opaque < 50 || FrzAllLayers) { FrzInfo = "찍은 그림 불투명 " + opaque + "/2304 -> 정지 안 함"; Freeze = false; return; }
            if (frzRaw == null)
            {
                var g = new GameObject("frz", typeof(RectTransform)); g.transform.SetParent(ovGo.transform, false); g.transform.SetAsFirstSibling();
                frzRaw = g.AddComponent<UnityEngine.UI.RawImage>(); frzRaw.raycastTarget = false;
                var rr = frzRaw.rectTransform; rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one; rr.offsetMin = rr.offsetMax = Vector2.zero;
            }
            frzRaw.texture = frzRT; frzRaw.gameObject.SetActive(true);
            frzCam = cam; frzMaskOld = cam.cullingMask; cam.cullingMask = frzMaskOld & ~(1 << lay);
            FrzInfo = "정지 그림 사용 " + Screen.width + "x" + Screen.height + " 층 " + lay;
        }
        public static bool FrzNoPP = true, FrzAllLayers; static Camera frzShotCam;
        static void Unfreeze()
        {
            if (frzMaskOld >= 0 && frzCam != null) frzCam.cullingMask = frzMaskOld;
            frzMaskOld = -1; frzCam = null;
            if (frzRaw != null) frzRaw.gameObject.SetActive(false);
        }
        public static string FrzSave(string dir)
        {
            if (frzRT == null) return "정지 그림 없음";
            var prev = RenderTexture.active; RenderTexture.active = frzRT; var t = new Texture2D(frzRT.width, frzRT.height, TextureFormat.RGBA32, false); t.ReadPixels(new Rect(0, 0, frzRT.width, frzRT.height), 0, 0); t.Apply(); RenderTexture.active = prev;
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "frz.png"), t.EncodeToPNG()); var c = t.GetPixel(t.width / 2, t.height / 2); var c0 = t.GetPixel(5, t.height - 5); Object.Destroy(t);
            return "frz 저장 가운데=" + c + " 모서리=" + c0;
        }
        // 화면 맨 위 겹 캔버스(색 보정·그림자를 받지 않음)에 같은 그림을 수첩 자리에 맞춰 올림. 매 프레임 LateUpdate에서
        public static void Late()
        {
            if (!Active || !Overlay || host == null || rt == null) { Unfreeze(); if (ovGo != null && ovGo.activeSelf) ovGo.SetActive(false); return; }
            if (ovGo == null)
            {
                ovGo = new GameObject("RMF_CookbookOverlay", typeof(RectTransform)); Object.DontDestroyOnLoad(ovGo);
                var cv = ovGo.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = -10;
                var ch = new GameObject("img", typeof(RectTransform)); ch.transform.SetParent(ovGo.transform, false); ovRaw = ch.AddComponent<UnityEngine.UI.RawImage>(); ovRaw.raycastTarget = false;
            }
            if (!ovGo.activeSelf) ovGo.SetActive(true);
            var r = SR((RectTransform)host.transform); var cvs = ovGo.GetComponent<Canvas>(); float sf = cvs != null && cvs.scaleFactor > 0f ? cvs.scaleFactor : 1f;
            // 0.7.35: 수첩의 미세한 흔들림(프레임마다 0.1~0.9px)을 그대로 따라가면 글자·그림이 부들부들 떨려 보임 -> 정수 픽셀에 고정, SnapTol px 넘게 바뀔 때만 따라감
            if (SnapTol > 0f) { if (snapR.width <= 0f || Mathf.Abs(r.x - snapR.x) > SnapTol || Mathf.Abs(r.y - snapR.y) > SnapTol || Mathf.Abs(r.xMax - snapR.xMax) > SnapTol || Mathf.Abs(r.yMax - snapR.yMax) > SnapTol) snapR = new Rect(Mathf.Round(r.x), Mathf.Round(r.y), Mathf.Round(r.width), Mathf.Round(r.height)); r = snapR; }
            var rr = ovRaw.rectTransform; rr.anchorMin = rr.anchorMax = rr.pivot = Vector2.zero; rr.anchoredPosition = new Vector2(r.x, Screen.height - r.yMax) / sf; rr.sizeDelta = new Vector2(r.width, r.height) / sf;
            ovRaw.texture = rt; ovRaw.uvRect = FlipY ? new Rect(0f, 1f, 1f, -1f) : new Rect(0f, 0f, 1f, 1f);
            lastPos = rr.anchoredPosition;
            FreezeTick();
            if (TrFrames > 0) { TrFrames--; Tr.Append(Time.frameCount).Append(" ").Append(rr.anchoredPosition.x.ToString("F2")).Append(" ").Append(r.x.ToString("F2")).Append(" ").Append(r.y.ToString("F2")).Append(" ").Append(r.width.ToString("F2")).Append(" ").Append(r.height.ToString("F2")).Append("\n"); }
        }

        // 0.7.35: 수첩(원래 3D 수첩 모델 + 글자판) 떨림 줄이기. 도감이 열려 있는 동안만 작동, 닫으면 원래대로
        // Stab: 0 끔, 1 부드럽게(빠른 떨림만 거름, StabRate 초당), 2 고정(열고 StabSettle초 뒤 자세로 멈춤, 기본). 2026-12-11 측정: 끔 1.66mm/프레임·2초 55mm, 1은 0.77mm·32mm, 2는 0.03mm·0.02mm. RMF_cookbook.txt 의 stab=, stabrate= 로 저장
        public static int Stab = 2; public static float StabRate = 3f, StabSettle = 0.8f, StabJump = 0.05f; public static string StabInfo = "-";
        static Transform stabT; static bool stabHas, stabBad; static float stabSince; static Vector3 stabP, restLP, setLP; static Quaternion stabQ, restLR, setLR; static bool stabSet;
        static Transform BookRoot(Camera cam)
        {
            if (nb == null || canvas == null) return null;
            var rend = Traverse.Create(nb).Field("noteBookRenderer").GetValue<Renderer>(); if (rend == null) { StabInfo = "수첩 그림 없음"; return null; }
            var anc = new HashSet<Transform>(); for (var p = rend.transform; p != null; p = p.parent) anc.Add(p);
            Transform root = null; for (var q = canvas.transform; q != null; q = q.parent) if (anc.Contains(q)) { root = q; break; }
            // 안전: 카메라나 플레이어 몸을 움직이게 되는 부모면 쓰지 않음
            if (root == null || cam.transform.IsChildOf(root) || root.GetComponent<Network_Player>() != null || root.GetComponentInParent<Network_Player>() == null && root.parent == null) { StabInfo = "공통 부모 부적합: " + (root != null ? root.name : "없음"); stabBad = true; return null; }
            StabInfo = "고정 대상 " + root.name + " (부모 " + (root.parent != null ? root.parent.name : "-") + ")";
            return root;
        }
        static void StabRelease()
        {
            if (stabT != null && stabSet && stabT.localPosition == setLP && stabT.localRotation == setLR) { stabT.localPosition = restLP; stabT.localRotation = restLR; }
            stabHas = false; stabSet = false;
        }
        // t 에서 anc(제외)까지 로컬 TRS를 곱한 행렬(작은 숫자만 씀)
        static Matrix4x4 Rel(Transform t, Transform anc) { var m = Matrix4x4.identity; for (var p = t; p != null && p != anc; p = p.parent) m = Matrix4x4.TRS(p.localPosition, p.localRotation, p.localScale) * m; return m; }
        static Transform Lca(Transform a, Transform b) { if (a == null || b == null) return null; var s = new HashSet<Transform>(); for (var p = a; p != null; p = p.parent) s.Add(p); for (var q = b; q != null; q = q.parent) if (s.Contains(q)) return q; return null; }
        public static void Stabilize()
        {
            var cam = canvas != null ? canvas.worldCamera : null;
            if (Stab <= 0 || !Active || cam == null || stabBad) { if (stabHas || stabSet) StabRelease(); return; }
            if (stabT == null) { stabT = BookRoot(cam); stabSet = false; if (stabT == null) return; }
            // 이 프레임에 애니메이션이 자세를 다시 썼는지 확인: 안 썼으면(지난번 우리가 놓은 그대로) 원래 자세로 되돌린 뒤 잼 -> 쌓이지 않게
            if (stabSet && stabT.localPosition == setLP && stabT.localRotation == setLR) { stabT.localPosition = restLP; stabT.localRotation = restLR; }
            else { restLP = stabT.localPosition; restLR = stabT.localRotation; }
            var ct = cam.transform;
            // 2026-12-11: 월드 좌표(원점에서 약 1300)로 계산·대입하면 float 반올림(약 0.0002)으로 책이 프레임마다 0.3~1px 떨림(원래 게임보다 심해짐).
            // 카메라와 책의 공통 부모 기준 로컬 행렬(작은 숫자)만으로 계산해 localPosition/localRotation으로 넣음
            var anc = Lca(ct, stabT.parent);
            Vector3 p; Quaternion q; Matrix4x4 camA = Matrix4x4.identity;
            if (anc != null) { camA = Rel(ct, anc); var rel = camA.inverse * Rel(stabT, anc); p = rel.GetColumn(3); q = rel.rotation; }
            else { p = ct.InverseTransformPoint(stabT.position); q = Quaternion.Inverse(ct.rotation) * stabT.rotation; }
            if (!stabHas || (p - stabP).magnitude > StabJump) { stabP = p; stabQ = q; stabHas = true; stabSince = Time.unscaledTime; }
            else if (Stab == 1 || Time.unscaledTime - stabSince < StabSettle)
            {
                float k = 1f - Mathf.Exp(-StabRate * Mathf.Max(0.0001f, Time.unscaledDeltaTime));
                stabP = Vector3.Lerp(stabP, p, k); stabQ = Quaternion.Slerp(stabQ, q, k);
            }
            if (anc != null)
            {
                var loc = Rel(stabT.parent, anc).inverse * camA * Matrix4x4.TRS(stabP, stabQ, Vector3.one);
                stabT.localPosition = loc.GetColumn(3); stabT.localRotation = loc.rotation;
            }
            else { stabT.position = ct.TransformPoint(stabP); stabT.rotation = ct.rotation * stabQ; }
            setLP = stabT.localPosition; setLR = stabT.localRotation; stabSet = true;
        }
        // 수첩(3D) 자체 흔들림 점검: 카메라 기준 수첩 캔버스 위치·회전, 부모 줄기
        public static int BookFrames; public static readonly StringBuilder BookTr = new StringBuilder();
        public static void BookTrace()
        {
            if (BookFrames <= 0 || canvas == null) return; BookFrames--; var cam = canvas.worldCamera != null ? canvas.worldCamera : Camera.main; if (cam == null) return;
            BookTr.Append(Time.frameCount);
            var p = canvas.transform; for (int lv = 0; lv < 7 && p != null; lv++, p = p.parent) { Vector3 lp = cam.transform.InverseTransformPoint(p.position); Vector3 le = (Quaternion.Inverse(cam.transform.rotation) * p.rotation).eulerAngles; BookTr.Append(" | L").Append(lv).Append(" ").Append(lp.x.ToString("F5")).Append(",").Append(lp.y.ToString("F5")).Append(",").Append(lp.z.ToString("F5")).Append(" r").Append(le.x.ToString("F3")).Append(",").Append(le.y.ToString("F3")).Append(",").Append(le.z.ToString("F3")); }
            BookTr.Append("\n");
            if (BookFrames == 0) { var q = canvas.transform; var chain = ""; while (q != null) { chain = q.name + "/" + chain; q = q.parent; } BookTr.Append("chain ").Append(chain).Append(" cam=").Append(cam.name).Append(" camChain="); var cq = cam.transform; while (cq != null) { BookTr.Append(cq.name).Append("<"); cq = cq.parent; } BookTr.Append("\n"); System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "RMF_shots", "booktrace.txt"), BookTr.ToString()); }
        }        public static int TrFrames; public static readonly StringBuilder Tr = new StringBuilder(); public static float SnapTol = 1.5f; static Rect snapR;
        // 0.7.35: 떨림 점검/고침. LateUpdate에서 놓은 자리와 화면 그리기 직전(카메라가 다 움직인 뒤) 자리가 다르면 한 프레임 늦게 따라가 떨려 보임
        public static bool LateFix = true; public static int JitFrames, JitDiff; public static float JitMax; static Vector2 lastPos; static bool hooked;
        // 2026-12-11: 그리기 직전(카메라 onPreCull)에 고정. LateUpdate에서 고정하면 그 뒤 다른 스크립트가 손·카메라를 더 움직여 화면에서는 여전히 떨렸음(사용자 지적)
        public static bool StabFirstCam = false; static string layerInfo;
        // 2026-12-11: 원점에서 먼 곳(월드 좌표 약 1300)에서는 GPU 소수점 반올림으로 손에 든 책이 프레임마다 1px씩 떨림.
        // 손 카메라가 그리는 동안만 플레이어를 원점 근처로 옮겨 그리고, 그린 직후 원래 자리로 되돌림(게임 상태는 그대로)
        public static bool OriginFix = false; static Transform oShiftT; static Vector3 oShiftPos; static bool oShifted, postHooked;
        static void OriginShift(Camera c)
        {
            if (oShifted) return; var me = RAPI.GetLocalPlayer(); if (me == null) return;
            // 물리 몸체가 붙은 플레이어 뿌리는 건드리지 않고, 카메라·손이 함께 들어 있는 캐릭터 모델 쪽만 옮김
            Transform t = null; for (var p = c.transform; p != null && p != me.transform; p = p.parent) if (p.name == "CharacterPivot") { t = p; break; }
            if (t == null) return;
            if (!postHooked) { postHooked = true; Camera.onPostRender += cc => { try { if (oShifted && oShiftT != null) { oShiftT.position = oShiftPos; oShifted = false; } } catch { } }; }
            oShiftT = t; oShiftPos = t.position; Vector3 off = c.transform.position; t.position = oShiftPos - off; oShifted = true;
        }
        static string LayerOf() { if (layerInfo != null) return layerInfo; try { var rend = Traverse.Create(nb).Field("noteBookRenderer").GetValue<Renderer>(); if (rend == null) return "-"; var s = rend.gameObject.layer + "(" + LayerMask.LayerToName(rend.gameObject.layer) + ")"; foreach (var cc in Camera.allCameras) s += " " + cc.name + ((cc.cullingMask & (1 << rend.gameObject.layer)) != 0 ? "=그림" : "=안그림"); layerInfo = s.Replace(' ', '_'); } catch { layerInfo = "?"; } return layerInfo; }
        public static bool StabAtCull = true; public static int CullFrames; public static readonly StringBuilder CullTr = new StringBuilder(); static bool cullHooked;
        static void CullHook()
        {
            if (cullHooked) return; cullHooked = true;
            Camera.onPreCull += c =>
            {
                try
                {
                    if (canvas == null) return;
                    // 2026-12-11: 기본 책은 손 카메라보다 먼저 그리는 플레이어 카메라에도 그려질 수 있음 -> 그 프레임 첫 카메라 앞에서도 고정
                    bool camFirst = StabFirstCam && c.name == "PlayerCamera";
                    if (c != canvas.worldCamera && !camFirst) return;
                    // 원점 근처로 먼저 옮긴 뒤 고정해야 고정 위치를 써넣을 때 반올림이 생기지 않음
                    if (OriginFix && c == canvas.worldCamera) OriginShift(c);
                    if (StabAtCull) Stabilize();
                    if (CullFrames > 0 && stabT != null)
                    {
                        CullFrames--;
                        Vector3 p = c.transform.InverseTransformPoint(stabT.position); var e = (Quaternion.Inverse(c.transform.rotation) * stabT.rotation).eulerAngles;
                        Transform rr = null; try { var rend = Traverse.Create(nb).Field("noteBookRenderer").GetValue<Renderer>(); if (rend != null) rr = rend.transform; } catch { }
                        Vector3 rp = rr != null ? c.transform.InverseTransformPoint(rr.position) : Vector3.zero;
                        CullTr.Append(Time.frameCount).Append(' ').Append(p.x.ToString("F5")).Append(',').Append(p.y.ToString("F5")).Append(',').Append(p.z.ToString("F5"))
                            .Append(" r").Append(e.x.ToString("F3")).Append(',').Append(e.y.ToString("F3")).Append(',').Append(e.z.ToString("F3"))
                            .Append(" R ").Append(rp.x.ToString("F5")).Append(',').Append(rp.y.ToString("F5")).Append(',').Append(rp.z.ToString("F5"))
                            .Append(" W ").Append(c.transform.position.ToString("F3")).Append(" PJ ").Append(c.projectionMatrix.m02.ToString("F6")).Append(',').Append(c.projectionMatrix.m12.ToString("F6"))
                            .Append(" V ").Append(c.worldToCameraMatrix.MultiplyPoint(stabT.position).ToString("F5")).Append(" C ").Append(c.name).Append(" lay ").Append(LayerOf()).Append(" T ").Append(Time.frameCount % 2).Append(" dt ").Append((Time.deltaTime * 1000f).ToString("F1")).Append(" fx ").Append(Time.fixedTime.ToString("F3")).Append('\n');
                        if (CullFrames == 0) System.IO.File.WriteAllText(System.IO.Path.Combine(Application.persistentDataPath, "RMF_shots", "culltrace.txt"), CullTr.ToString());
                    }
                }
                catch { }
            };
        }
        public static void Hook() { CullHook(); if (hooked) return; hooked = true; Canvas.willRenderCanvases += () => { try { if (!Active || !Overlay || ovRaw == null) return; Vector2 before = lastPos; if (LateFix) Late(); else { var r = SR((RectTransform)host.transform); var cvs = ovGo.GetComponent<Canvas>(); float sf = cvs != null && cvs.scaleFactor > 0f ? cvs.scaleFactor : 1f; lastPos = new Vector2(r.x, Screen.height - r.yMax) / sf; } if (JitFrames > 0) { JitFrames--; float d = (lastPos - before).magnitude; if (d > 0.05f) JitDiff++; JitMax = Mathf.Max(JitMax, d); if (!LateFix) lastPos = before; } } catch { } }; }        static bool MouseT(out Vector2 t)
        {
            t = Vector2.zero; if (host == null || canvas == null) return false; var r = (RectTransform)host.transform;
            Camera cam = null; if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) { cam = canvas.worldCamera; if (cam == null) cam = Camera.main; }
            Vector2 lp; if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r, Input.mousePosition, cam, out lp)) return false;
            var rr = r.rect; float nx = (lp.x - rr.xMin) / rr.width, ny = (lp.y - rr.yMin) / rr.height; t = new Vector2(TX + nx * TW, TY + (1f - ny) * TH);
            return nx >= 0f && nx <= 1f && ny >= 0f && ny <= 1f;
        }

        // ---------- 목록 ----------
        static List<string> List(int t)
        {
            var ds = Data.Dishes.ToList();
            if (t == 1) ds = ds.Where(d => d.station == "pot").ToList(); else if (t == 2) ds = ds.Where(d => d.station == "juicer").ToList();
            if (t == 0) ds = ds.Select((d, i) => new { d, i }).OrderBy(x => Fav.Contains(x.d.id) ? 0 : 1).ThenBy(x => x.d.station == "pot" ? 0 : 1).ThenBy(x => x.i).Select(x => x.d).ToList();
            return ds.Select(d => d.id).ToList();
        }
        static float MaxScroll(int n) { int rows = (n + 3) / 4; float ch = rows * (CH + GAP) - GAP; return Mathf.Max(0f, GY0 + ch - LASTB); }
        static void SetTab(int i)
        {
            if (i <= 2) { if (i != listTab) { scroll = scrollT = 0f; } listTab = i; var l = List(i); if (sel == null || !l.Contains(sel)) sel = l.Count > 0 ? l[0] : null; }
            if (i == 3) GPage = 0; // 모드 설명 탭을 누르면 늘 1쪽부터
            Tab = i;
        }
        public static void Pick(string id, int tab) { SetTab(tab); if (id != null) sel = id; var l = List(listTab); int ix = l.IndexOf(sel); if (ix >= 0) { scrollT = Mathf.Clamp((ix / 4) * (CH + GAP) - (CH + GAP), 0f, MaxScroll(l.Count)); scroll = scrollT; } }
        static float ThumbT0 { get { return GY0 + 2f; } }
        static float ThumbT1 { get { return CLIPB - 9f; } }
        static void DragTo(float my, int n)
        {
            float ms = MaxScroll(n); if (ms <= 0f) return; float t0 = ThumbT0, t1 = ThumbT1, view = (LASTB - GY0) / ((((n + 3) / 4) * (CH + GAP)) - GAP), th = Mathf.Max(24f, (t1 - t0) * view);
            scrollT = Mathf.Clamp01((my - t0 - th / 2f) / Mathf.Max(1f, t1 - t0 - th)) * ms; scroll = scrollT;
        }

        public static void Tick()
        {
            if (!Active) return;
            bool shown = false; try { shown = nb != null && nb.isDisplayed; } catch { }
            if (!shown || RAPI.GetLocalPlayer() == null || !Dex.On) { Close(); return; }
            if (host != null && !host.activeSelf) host.SetActive(true);
            HidePages();
            var lst = List(listTab); float ms = MaxScroll(lst.Count);
            Vector2 m; bool inside = MouseT(out m); lastM = inside ? m : new Vector2(-999f, -999f);
            if (Input.GetMouseButtonDown(0))
            {
                if (!inside) { bool ui = false; try { ui = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject(); } catch { } if (ui) { Close(); return; } }
                else Click(m, lst, ms);
            }
            if (!Input.GetMouseButton(0)) dragThumb = false;
            if (dragThumb) DragTo(m.y, lst.Count);
            float wd = Input.mouseScrollDelta.y;
            if (inside && wd != 0f && m.x < 1080f && m.y > 290f) scrollT -= Mathf.Sign(wd) * Mathf.Max(1f, Mathf.Abs(wd)) * (CH + GAP);
            scrollT = Mathf.Clamp(scrollT, 0f, ms);
            scroll = Mathf.Abs(scroll - scrollT) < 0.3f ? scrollT : Mathf.Lerp(scroll, scrollT, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            EditKeys();
        }
        static float TabCX(int i) { return TX0 + TABW / 2f + i * TABP; }
        static void Click(Vector2 m, List<string> lst, float ms)
        {
            for (int i = 0; i < NTAB; i++) if (Mathf.Abs(m.x - TabCX(i)) <= TABW / 2f + 2f && Mathf.Abs(m.y - TABCY) <= TABH / 2f + 3f) { SetTab(i); return; }
            if (Tab == 3 && Mathf.Abs(m.y - PGY) <= PGH / 2f + 3f)
            {
                if (GPage > 0 && Mathf.Abs(m.x - PGL) <= PGW / 2f + 3f) { GPage--; return; }
                if (GPage < NPG - 1 && Mathf.Abs(m.x - PGR) <= PGW / 2f + 3f) { GPage++; return; }
            }
            // 0.7.35: 오른쪽 제목 옆 별은 뺌. 즐겨찾기는 왼쪽 카드 별에서만
            if (ms > 0f && m.x >= 1052f && m.x <= 1074f && m.y >= ThumbT0 - 4f && m.y <= ThumbT1 + 4f) { dragThumb = true; DragTo(m.y, lst.Count); return; }
            if (m.x >= GX0 && m.x < GX0 + 4f * (CW + GAP) && m.y >= 300f && m.y <= CLIPB)
            {
                int col = (int)((m.x - GX0) / (CW + GAP)); if (m.x - GX0 - col * (CW + GAP) > CW) return;
                float yy = m.y - GY0 + scroll; if (yy < 0f) return; int row = (int)(yy / (CH + GAP)); if (yy - row * (CH + GAP) > CH) return;
                int idx = row * 4 + col; if (idx < 0 || idx >= lst.Count) return; string id = lst[idx];
                float x = GX0 + col * (CW + GAP), y = GY0 + row * (CH + GAP) - scroll;
                if ((m - new Vector2(x + 15f, y + CH - 15f)).magnitude <= 13f) { ToggleFav(id); return; }
                sel = id; if (Tab > 2) Tab = listTab;
            }
        }

        // ---------- 조절(F10) ----------
        static void EditKeys()
        {
            if (Input.GetKeyDown(KeyCode.F10)) Edit = !Edit; if (!Edit) return;
            bool sh = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); float st = sh ? 2f : 0.5f; bool ch = false;
            if (Input.GetKeyDown(KeyCode.LeftArrow)) { PX -= st; ch = true; } if (Input.GetKeyDown(KeyCode.RightArrow)) { PX += st; ch = true; }
            if (Input.GetKeyDown(KeyCode.UpArrow)) { PY += st; ch = true; } if (Input.GetKeyDown(KeyCode.DownArrow)) { PY -= st; ch = true; }
            float sc = sh ? 0.02f : 0.005f;
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) { PW *= 1f - sc; PH *= 1f - sc; ch = true; }
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.KeypadPlus)) { PW *= 1f + sc; PH *= 1f + sc; ch = true; }
            if (Input.GetKeyDown(KeyCode.LeftBracket)) { PW *= 1f - sc; ch = true; } if (Input.GetKeyDown(KeyCode.RightBracket)) { PW *= 1f + sc; ch = true; }
            if (Input.GetKeyDown(KeyCode.Home)) { PX = D_PX; PY = D_PY; PW = D_PW; PH = D_PH; ch = true; }
            if (ch) { SaveCfg(); Place(); }
        }
        public static void DrawHelp()
        {
            if (!Edit || !Active) return;
            var r = new Rect(20, 20, 520, 150); GUI.Box(r, ""); GUI.Box(r, "");
            GUI.Label(new Rect(32, 28, 500, 140), L("[요리 도감 자리 조절]  F10 끝내기 (바로 저장)\n방향키: 이동 (Shift: 크게)\n- / = : 작게 / 크게    [ / ] : 가로만\nHome: 처음 값\n지금: x ", "[Cookbook placement]  F10 done (auto-saved)\nArrows: move (Shift: bigger)\n- / = : smaller / bigger    [ / ] : width only\nHome: reset\nNow: x ") + PX.ToString("F1") + "  y " + PY.ToString("F1") + "  w " + PW.ToString("F1") + "  h " + PH.ToString("F1"));
        }
        public static string Dump()
        {
            if (!EnsureHost()) return "도감 " + Info; var sb = new StringBuilder(); sb.AppendLine("도감 " + Info + " 켜짐=" + Active + " 자리 x=" + PX + " y=" + PY + " w=" + PW + " h=" + PH + " 뒤집기=" + FlipY + " 화면=" + Screen.width + "x" + Screen.height);
            sb.AppendLine("그림 화면=" + SR((RectTransform)host.transform) + " 캔버스 화면=" + SR((RectTransform)canvas.transform));
            foreach (Transform ch in canvas.transform) if (ch.name.StartsWith("NoteBookPage") && (ch.gameObject.activeSelf || hiddenPages.Contains(ch.gameObject))) sb.AppendLine(ch.name + " 화면=" + SR((RectTransform)ch) + " 로컬=" + ch.localPosition.ToString("F2") + " 회전=" + ch.localEulerAngles.ToString("F1") + " 캔버스=" + (ch.GetComponent<Canvas>() != null));
            sb.AppendLine("색모드=" + ColMode + " sRGB쓰기=" + GL.sRGBWrite + " rt sRGB=" + (rt != null && rt.sRGB) + " 색공간=" + QualitySettings.activeColorSpace + " 겹그림=" + Overlay); sb.AppendLine("그림 로컬=" + host.transform.localPosition.ToString("F2") + " z깊이항상=" + ZAlways + " 재질=" + (raw.material != null ? raw.material.shader.name : "-") + " 캔버스 정렬=" + canvas.sortingOrder + " 크기비=" + canvas.transform.lossyScale.ToString("F5"));
            Vector2 m; bool ins = MouseT(out m); sb.AppendLine("마우스 시안좌표=" + m + " 안=" + ins + " 탭=" + Tab + " 고름=" + sel + " 스크롤=" + scroll.ToString("F0"));
            return sb.ToString();
        }
        // 개발용: 손에 든 기본 책의 종이가 무엇으로 그려지는지(3D 모델 재질/화면 이미지) 찾고 그림을 저장
        static Texture2D ReadTex(Texture t)
        {
            var tmp = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(t, tmp);
            var prev = RenderTexture.active; RenderTexture.active = tmp; var o = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false); o.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); o.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(tmp); return o;
        }
        // 개발용: 기본 책 3D 모델의 삼각형을 화면에 투영해, 화면 픽셀마다 (u,v,깊이)를 기록(앞에 있는 면만). bookuv.bin 저장
        public static string UvMask(string dir)
        {
            var smr = Object.FindObjectsOfType<SkinnedMeshRenderer>().FirstOrDefault(s => s.name == "Notebook" && s.gameObject.activeInHierarchy); if (smr == null) return "책 모델 없음";
            Camera cam = null; foreach (var c in Camera.allCameras) if (c.enabled && (c.cullingMask & (1 << smr.gameObject.layer)) != 0 && (cam == null || c.depth > cam.depth)) cam = c;
            if (cam == null) return "카메라 없음";
            var mesh = new Mesh(); smr.BakeMesh(mesh); var vs = mesh.vertices; var uv = mesh.uv; var tris = mesh.triangles;
            int W = Screen.width, H = Screen.height; var zb = new float[W * H]; var ub = new float[W * H * 2]; for (int i = 0; i < zb.Length; i++) zb[i] = float.MaxValue;
            var sc = smr.transform.lossyScale; var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var sp = new Vector3[vs.Length]; for (int i = 0; i < vs.Length; i++) { var w = m.MultiplyPoint3x4(vs[i]); var p = cam.WorldToScreenPoint(w); sp[i] = new Vector3(p.x, H - p.y, p.z); }
            int cnt = 0;
            for (int t = 0; t < tris.Length; t += 3)
            {
                Vector3 a = sp[tris[t]], b = sp[tris[t + 1]], c = sp[tris[t + 2]]; if (a.z <= 0 || b.z <= 0 || c.z <= 0) continue;
                Vector2 ua = uv[tris[t]], ub2 = uv[tris[t + 1]], uc = uv[tris[t + 2]];
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                float den = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); if (Mathf.Abs(den) < 1e-6f) continue;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f, py = y + 0.5f; float l1 = ((b.y - c.y) * (px - c.x) + (c.x - b.x) * (py - c.y)) / den, l2 = ((c.y - a.y) * (px - c.x) + (a.x - c.x) * (py - c.y)) / den, l3 = 1 - l1 - l2;
                    if (l1 < 0 || l2 < 0 || l3 < 0) continue; float z = l1 * a.z + l2 * b.z + l3 * c.z; int k = y * W + x; if (z >= zb[k]) continue;
                    zb[k] = z; var u = ua * l1 + ub2 * l2 + uc * l3; ub[k * 2] = u.x; ub[k * 2 + 1] = u.y; cnt++;
                }
            }
            using (var fs = System.IO.File.Create(System.IO.Path.Combine(dir, "bookuv.bin"))) using (var bw = new System.IO.BinaryWriter(fs)) { bw.Write(W); bw.Write(H); for (int i = 0; i < zb.Length; i++) { bw.Write(zb[i] == float.MaxValue ? -1f : zb[i]); bw.Write(ub[i * 2]); bw.Write(ub[i * 2 + 1]); } }
            string corners = ""; if (EnsureHost()) { var cs4 = new Vector3[4]; ((RectTransform)host.transform).GetWorldCorners(cs4); foreach (var c4 in cs4) { var p4 = cam.WorldToScreenPoint(c4); corners += " " + p4.x.ToString("F2", System.Globalization.CultureInfo.InvariantCulture) + "," + (H - p4.y).ToString("F2", System.Globalization.CultureInfo.InvariantCulture); } }
            return "UVMASK 모서리(왼아래,왼위,오위,오아래)=" + corners + " 카메라=" + cam.name + " 정점=" + vs.Length + " 삼각형=" + tris.Length / 3 + " 칠한픽셀=" + cnt + " 배율=" + sc.ToString("F3");
        }
        public static string BookDump(string dir)
        {
            var sb = new StringBuilder(); if (!EnsureHost()) return "책 없음";
            var cpos = canvas.transform.position; int n = 0; var done = new HashSet<Texture>();
            foreach (var r in Object.FindObjectsOfType<Renderer>())
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue; float d = Vector3.Distance(r.bounds.center, cpos); if (d > 1.2f) continue;
                string path = r.name; var p = r.transform.parent; for (int k = 0; k < 4 && p != null; k++, p = p.parent) path = p.name + "/" + path;
                var mf = r.GetComponent<MeshFilter>(); string mesh = mf != null && mf.sharedMesh != null ? mf.sharedMesh.name : (r is SkinnedMeshRenderer ? ((SkinnedMeshRenderer)r).sharedMesh?.name : "-");
                sb.AppendLine("R " + r.GetType().Name + " " + path + " 메시=" + mesh + " 거리=" + d.ToString("F2") + " 층=" + r.gameObject.layer + " 크기=" + r.bounds.size.ToString("F3"));
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue; var t = m.mainTexture; sb.AppendLine("   재질=" + m.name + " 셰이더=" + m.shader.name + " 그림=" + (t != null ? t.name + " " + t.width + "x" + t.height : "-") + " 색=" + (m.HasProperty("_Color") ? m.color.ToString() : "-"));
                    if (t != null && !done.Contains(t) && n < 12) { done.Add(t); try { var rd = ReadTex(t); System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "book_" + (n++) + "_" + t.name + ".png"), rd.EncodeToPNG()); Object.Destroy(rd); } catch (System.Exception e) { sb.AppendLine("   저장 실패 " + e.Message); } }
                }
            }
            foreach (var g in canvas.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                var rr = SR(g.rectTransform); if (rr.width < 150 || rr.height < 150) continue; var im = g as UnityEngine.UI.Image;
                string path = g.name; var p = g.transform.parent; for (int k = 0; k < 3 && p != null; k++, p = p.parent) path = p.name + "/" + path;
                sb.AppendLine("UI " + g.GetType().Name + " " + path + " 켜짐=" + g.gameObject.activeInHierarchy + " 화면=" + rr + " 그림=" + (im != null && im.sprite != null ? im.sprite.name + " " + im.sprite.texture.name + " " + im.sprite.rect : (g.mainTexture != null ? g.mainTexture.name : "-")) + " 색=" + g.color);
            }
            return sb.ToString();
        }
        static Rect SR(RectTransform r)
        {
            var cs = new Vector3[4]; r.GetWorldCorners(cs); Camera cam = null; if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) { cam = canvas.worldCamera; if (cam == null) cam = Camera.main; }
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue; foreach (var c in cs) { var p = RectTransformUtility.WorldToScreenPoint(cam, c); x0 = Mathf.Min(x0, p.x); y0 = Mathf.Min(y0, p.y); x1 = Mathf.Max(x1, p.x); y1 = Mathf.Max(y1, p.y); }
            return Rect.MinMaxRect(x0, Screen.height - y1, x1, Screen.height - y0);
        }

        // ---------- 그리기 ----------
        public static void Render()
        {
            if (!Active || rt == null || Event.current == null || Event.current.type != EventType.Repaint) return;
            bool oldSrgb = GL.sRGBWrite; if (ColMode == 1) GL.sRGBWrite = true; else if (ColMode == 2) GL.sRGBWrite = false;
            var prev = RenderTexture.active; RenderTexture.active = rt; GL.PushMatrix(); GL.LoadPixelMatrix(0, rt.width, rt.height, 0); GL.Clear(true, true, new Color(0f, 0f, 0f, 0f));
            try { DrawAll(); }
            catch (Exception e) { if (!Info.Contains("그리기오류")) Info += " 그리기오류 " + e.Message; Debug.LogWarning("[RaftMoreFoods] 요리 도감 그리기 오류: " + e); }
            finally { clip = new Rect(-100000f, -100000f, 200000f, 200000f); GL.PopMatrix(); RenderTexture.active = prev; GL.sRGBWrite = oldSrgb; }
        }
        static void DrawAll()
        {
            Q(T("cb_bg"), new Rect(TX, TY, TW, TH), UV1, Color.white);
            DrawLeft(); DrawTabs();
            if (Tab <= 2) DrawDetail(sel); else DrawTextPage(Tab);
        }
        public static float ProgOverride = -1f;
        // 진행도 -> 홈 안 x (0=651, 33%=764, 66%=891, 100%=1029)
        static float GX(float r) { float[] rr = { 0f, 0.33f, 0.66f, 1f }, xx = { 651f, 764f, 891f, 1029f }; if (r <= 0f) return xx[0]; for (int i = 1; i < 4; i++) if (r <= rr[i]) return xx[i - 1] + (xx[i] - xx[i - 1]) * (r - rr[i - 1]) / (rr[i] - rr[i - 1]); return xx[3]; }
        static void DrawLeft()
        {
            Txt(L("요리 도감", "Cookbook"), 864.5f, 122f, Fit(L("요리 도감", "Cookbook"), 55f, 240f, 30f), TITLE, 0.5f);
            int n = Dex.CollectedCount(), N = Data.Dishes.Length;
            Txt(L("수집한 요리 ", "Collected ") + n + " / " + N, 852.5f, 184f, 24f, BROWN, 0.5f);
            // 0.7.35: 진행 막대 = 종이에 파인 홈(배경) + 주황 채움(cb_gfill, 끝 둥글게) + 도달한 자리에 구슬(cb_gem)
            float r = ProgOverride >= 0f ? ProgOverride : Dex.Ratio(); float[] need = { 0.33f, 0.66f, 1f };
            if (r > 0.001f) { float xf = GX(r); var ft = T("cb_gfill"); Q(ft, new Rect(630f, 252f, xf - 630f, 30f), new Rect(0f, 0f, (xf - 630f) / 420f, 1f), Color.white); if (r < 0.999f) Q(ft, new Rect(xf, 252f, 4.6f, 30f), new Rect(404f / 420f, 0f, 4.6f / 420f, 1f), Color.white); }
            float[] mx = { 764f, 891f, 1029f }; string[] mi = { "trophy_chefhat", "trophy_apron", "diamondrod" }; string[] rk = { "chefhat", "apron", "diamondrod" };
            for (int k = 0; k < 3; k++) if (r + 0.0001f >= need[k]) Img("cb_gem", mx[k], 266.5f, 24f, 24f);
            for (int k = 0; k < 3; k++)
            {
                bool got = Dex.Rewards.Contains(rk[k]) || (ProgOverride >= 0f && r + 0.0001f >= need[k]); float sz = k == 2 ? 60f : 56f;
                // 0.7.35: 홈(y 260~272)을 침범하지 않게 아이콘 아래 끝을 y 254에 맞추고, 못 받은 것도 불투명하게(반투명이면 홈 선이 비침)
                if (got) ImgTL("cb_glow", mx[k] - 40f, 178f, 80f, 76f);
                Spr(ItemSprite(mi[k]), mx[k], 254f - sz / 2f, sz, got ? Color.white : new Color(0.80f, 0.76f, 0.70f, 1f));
            }
            // 카드
            var lst = List(listTab); clip = Rect.MinMaxRect(600f, 296f, 1085f, CLIPB);
            int first = Mathf.Max(0, (int)(scroll / (CH + GAP)) * 4), last = Mathf.Min(lst.Count, first + 24);
            for (int i = first; i < last; i++)
            {
                string id = lst[i]; var d = Data.Dishes.FirstOrDefault(q => q.id == id); if (d == null) continue;
                float x = GX0 + (i % 4) * (CW + GAP), y = GY0 + (i / 4) * (CH + GAP) - scroll, cx = x + CW / 2f, cy = y + CH / 2f;
                if (y > CLIPB || y + CH < 290f) continue;
                ImgTL("cb_card", x, y, CW, CH);
                if (id == sel && Tab <= 2) { float kk = CW / 106f; ImgTL("cb_sel", x - 6f * kk, y - 9f * kk, 124f * kk, 135f * kk); }
                bool known = PreviewAll || Dex.IsCollected(id); var sp = ItemSprite(id);
                if (!known) { Spr(sp, cx, cy + 5f, 58f, new Color(0f, 0f, 0f, 0.30f)); Txt("?", cx, cy + 5f, 28f, C(70, 60, 50, 200), 0.5f); Txt("???", cx, cy - 36f, 13f, INK, 0.5f); }
                else { Spr(sp, cx, cy + 5f, 62f, Color.white); string nm = L(d.ko, d.en); float fs = nm.Length > 7 ? 11.5f : 13.5f; Txt(nm, cx, cy - 36f, Fit(nm, fs, CW - 12f, 9f), INK, 0.5f); }
                int c; Dex.Cooked.TryGetValue(id, out c); int st = Dex.Stars(c); if (st > 0) Img("stamp_m" + st, cx + 32f, cy + 32f, 32f, 32f);
                Img(Fav.Contains(id) ? "cb_star_on" : "cb_star_off", x + 15f, y + CH - 15f, 20.4f, 20.4f);
            }
            clip = new Rect(-100000f, -100000f, 200000f, 200000f);
            Q(T("cb_fadetop"), new Rect(628f, 292f, 456f, 22f), UV1, Color.white);
            Q(T("cb_fadebot"), new Rect(628f, 740f, 456f, 60f), new Rect(0f, 12f / 72f, 1f, 60f / 72f), Color.white);
            float ms = MaxScroll(lst.Count);
            if (ms > 0f)
            {
                float t0 = ThumbT0, t1 = ThumbT1, view = (LASTB - GY0) / ((((lst.Count + 3) / 4) * (CH + GAP)) - GAP), th = Mathf.Max(24f, (t1 - t0) * view), ty = t0 + (t1 - t0 - th) * (scroll / ms);
                Pill(TRX, t0, TRW, t1 - t0, C(120, 92, 64, 105)); Pill(TRX, ty, TRW, th, C(150, 105, 60, 210));
            }
        }
        // 둥근 막대(위·아래 반원 + 가운데)
        static void Pill(float x, float y, float w, float h, Color c)
        {
            var t = T("cb_dot"); float r = w / 2f; if (h < w) h = w;
            Q(t, new Rect(x, y, w, r), new Rect(0f, 0.5f, 1f, 0.5f), c); Q(t, new Rect(x, y + r, w, h - w), new Rect(0f, 0.49f, 1f, 0.02f), c); Q(t, new Rect(x, y + h - r, w, r), new Rect(0f, 0f, 1f, 0.5f), c);
        }
        // 2026-12-11: 숨은 효과 탭은 모드 설명 2쪽으로 옮김(사용자 의견: 두 개뿐이라 탭 하나를 차지할 일 아님)
        static readonly string[] TabKo = { "모든 요리", "식사", "음료", "모드 설명" }, TabEn = { "All", "Meals", "Drinks", "Guide" }; const int NTAB = 4;
        public static int GPage; const int NPG = 4; // 모드 설명 쪽(0·1 = 안내, 2 = 통발, 3 = 숨은 효과·풍작)
        static Vector2 lastM; // 쪽 넘김 화살표 마우스 올림 표시
        const float PGY = 762f, PGW = 56f, PGH = 35.5f /* Raft Notebook_Arrow 90x57 비율 */, PGL = 1154f, PGR = 1484f;
        static void DrawTabs()
        {
            for (int pass = 0; pass < 2; pass++) for (int i = 0; i < NTAB; i++)
                {
                    bool on = i == Tab; if ((pass == 0) == on) continue; float cx = TabCX(i), cy = TABCY;
                    string nm = L(TabKo[i], TabEn[i]);
                    if (on)
                    {
                        // 2026-12-11: 찢은 색종이 탭(그림 297x150 = 몸통 261x120 + 그림자 여백). 그림자는 그림에 들어 있음
                        float w = (TABW + 2f) * 1.08f, h = (TABH + 2f) * 1.08f; cy -= 3f;
                        Img("cb_tab" + i, cx, cy + h * 0.0167f, w * TABIW, h * TABIH); Txt(nm, cx, cy, Fit(nm, 20f, TABW * 1.08f - 24f, 12f), TON, 0.5f);
                    }
                    else { Img("cb_tab" + i + "_off", cx, cy + (TABH + 2f) * 0.0167f, (TABW + 2f) * TABIW, (TABH + 2f) * TABIH); Txt(nm, cx, cy, Fit(nm, 19f, TABW - 22f, 12f), TOFF, 0.5f); }
                }
        }
        static void DrawDetail(string id)
        {
            var d = id != null ? Data.Dishes.FirstOrDefault(x => x.id == id) : null; if (d == null) return;
            bool known = PreviewAll || Dex.IsCollected(id); Item_Base it; Main.newItems.TryGetValue(id, out it);
            // 제목(가운데 1319, 오른쪽 끝 1386 넘지 않게)
            string title = known ? L(d.ko, d.en) : "?"; float tpx = Fit(title, 34f, 164f, 18f), tw = TxtW(title, tpx);
            Txt(title, 1319f, 209f, tpx, Color.white, 0.5f);

            var sp = it != null ? it.settings_Inventory.Sprite : null;
            if (known) Spr(sp, 1222f, 398f, 170f, Color.white); else { Spr(sp, 1222f, 398f, 160f, new Color(0f, 0f, 0f, 0.30f)); Txt("?", 1222f, 398f, 64f, C(70, 60, 50, 200), 0.5f); }
            Txt(L("재료", "Ingredients"), 1369.5f, 283f, Fit(L("재료", "Ingredients"), 24.5f, 72f, 12f), C(43, 46, 76), 0.5f);
            if (known) DrawIngredients(d); else Txt("?", 1418f, 398f, 40f, C(120, 100, 80, 150), 0.5f);
            // 설명(최대 4줄)
            string desc = known ? (it != null ? it.settings_Inventory.Description : "") : L("아직 등록되지 않은 요리예요.\n한 번 만들면 재료와 설명이 보여요.\n레시피 종이는 나무통, 수수께끼 상자, 낚시에서 나와요.", "Not in the cookbook yet.\nCook it once to see the ingredients.\nRecipe papers come from barrels, mystery packages and fishing.");
            // 0.7.35: 문장마다 줄바꿈, 먹으면·효과는 항상 따로 한 줄. 종이 안쪽(1110~1535)에서 양쪽 16px 띄움: x 1126 너비 390
            float px = 16f, pitch = 22f; var lines = DescLines(desc, px, 390f);
            if (lines.Count > 4) { px = 15f; pitch = 21f; lines = DescLines(desc, px, 390f); }
            if (lines.Count > 4) { px = 14f; pitch = 19.5f; lines = DescLines(desc, px, 390f); }
            for (int i = 0; i < lines.Count && i < 4; i++) { string ln = lines[i]; if (i == 3 && lines.Count > 4) ln = ln + "..."; Txt(ln, 1126f, 530f + i * pitch, px, INK, 0f, true); }
            // 형광펜 줄: 만든 횟수 + 다음 단계
            int n; Dex.Cooked.TryGetValue(id, out n); int g = Dex.Stars(n);
            Txt(L("만든 횟수: ", "Cooked: ") + n, 1153f, 676f, 21f, INK, 0f);
            string nx = n <= 0 ? L("초보까지 1번", "Novice in 1") : n < 3 ? L("숙련까지 " + (3 - n) + "번", "Skilled in " + (3 - n)) : n < 10 ? L("명인까지 " + (10 - n) + "번", "Master in " + (10 - n)) : L("최고 단계", "Top grade");
            Txt(nx, 1372f, 677f, 15f, SUB, 1f);
            if (g > 0) Img("stamp_m" + g, 1466f, 680f, 92f, 92f);
        }
        class IngRow { public Sprite sp; public string name; }
        static void DrawIngredients(DishDef d)
        {
            var groups = new List<List<IngRow>>(); var qty = new List<string>();
            foreach (var c in d.cost)
            {
                var g = new List<IngRow>();
                foreach (var tk in c[0].Split('|'))
                {
                    Item_Base x = null; if (tk.StartsWith("KK:")) Main.newItems.TryGetValue(tk.Substring(3), out x); else x = Main.V(tk);
                    g.Add(new IngRow { sp = x != null ? x.settings_Inventory.Sprite : null, name = x != null ? IngName(x) : tk });
                }
                groups.Add(g); qty.Add("x" + c[1]);
            }
            int rows = groups.Sum(g => g.Count), G = groups.Count; if (rows == 0) return;
            float hNeed = (rows - G) * 38f + (G - 1) * 42f, avail = 482f - 318f, s = hNeed > avail ? avail / hNeed : 1f;
            float top = Mathf.Max(318f, 400f - hNeed * s / 2f); if (top + hNeed * s > 482f) top = 482f - hNeed * s; float y = top;
            float slot = Mathf.Min(28f, 38f * s - 2f), icon = slot * 24f / 28f;
            for (int k = 0; k < G; k++)
            {
                float y0 = y;
                for (int j = 0; j < groups[k].Count; j++)
                {
                    if (j > 0) { float os = 16f / 64f; Q(T("cb_or"), new Rect(1362f - 44f * os, y - 19f * s - 42f * os, 90f * os, 80f * os), UV1, Color.white); }
                    Img("cb_slot", 1362f, y, slot, slot); Spr(groups[k][j].sp, 1362f, y, icon, Color.white);
                    string nm = groups[k][j].name; Txt(nm, 1386f, y, Fit(nm, 15f, 80f, 10f), INK, 0f);
                    if (j < groups[k].Count - 1) y += 38f * s;
                }
                Txt(qty[k], 1496f, (y0 + y) / 2f, 17f, INK, 1f);
                if (k < G - 1) { float ly = y + 21f * s; for (float lx = 1346f; lx <= 1500f; lx += 3f) Q(T("cb_dot"), new Rect(lx, ly - 0.5f, 1.2f, 1.2f), UV1, C(120, 95, 70, 110)); y += 42f * s; }
            }
        }
        // 2026-12-11: 모드 설명 쪽 넘김(아래 가운데 "1 / 2", 양쪽 종이 태그)
        static void DrawPager()
        {
            Txt((GPage + 1) + " / " + NPG, 1319f, PGY, 16f, SUB, 0.5f);
            // Raft 수첩의 쪽 넘김 화살표 그림(글자 화살표 쓰지 않음). 마우스를 올리면 조금 커짐
            for (int s = 0; s < 2; s++)
            {
                bool show = s == 0 ? GPage > 0 : GPage < NPG - 1; if (!show) continue; float cx = s == 0 ? PGL : PGR;
                bool hov = Mathf.Abs(lastM.x - cx) <= PGW / 2f + 3f && Mathf.Abs(lastM.y - PGY) <= PGH / 2f + 3f; float k = hov ? 1.1f : 1f;
                Img(s == 0 ? "cb_pgl" : "cb_pgr", cx, PGY, PGW * k, PGH * k);
            }
        }
        static float GuideHead(string s, float yy) { float w = TxtW(s, 20f) + 22f; Img("cb_hl", 1126f - 8f + w / 2f, yy + 5f, w, 18f); Txt(s, 1126f, yy, 20f, HEADC, 0f, true); return yy + 32f; }
        static float GuideLines(string s, float yy, Color c) { foreach (var ln in s.Split('\n')) foreach (var w in Wrap(ln, 16f, 390f)) { Txt(w, 1126f, yy, 16f, c, 0f, true); yy += 21f; } return yy; }
        static float GuideSep(float yy) { float ly = yy + 4f; for (float lx = 1130f; lx <= 1512f; lx += 1.5f) Q(T("cb_dot"), new Rect(lx, ly - 1.2f, 2.4f, 2.4f), UV1, C(140, 108, 78, 70)); return yy + 18f; }
        static readonly Color HEADC = new Color(0.17f, 0.22f, 0.43f, 1f);
        // 2026-12-11: 모드 설명 1·2쪽(소제목 + 문단). 3쪽은 숨은 효과·풍작(DrawGuide2)
        static readonly string[][][] GuideKo = {
            new[] {
                new[] { "레시피 얻기", "레시피 종이는 떠다니는 나무통, 수수께끼 상자, 낚시에서 얻어요.\n레시피 판이나 벽에 붙이면 냄비와 주서기에서 만들 수 있어요." },
                new[] { "새 재료", "쌀, 밀가루, 씨앗은 떠다니는 나무통에서 나와요.\n씨앗은 밭에 심어 농사를 지을 수 있어요.\n김은 만들기 메뉴에서 바다덩굴 3개로 만들어요." },
                new[] { "해산물", "오징어, 새우, 문어는 낚시로 잡아요.\n참치는 금속 낚싯대로만 드물게 잡혀요." },
                new[] { "2인분 요리", "모드 요리는 만들면 2인분이 나와요.\n그릇이나 잔으로 두 번 떠요." } },
            new[] {
                new[] { "도감 보상", "요리를 1번 만들면 그 요리가 도감에 등록돼요.\n수집한 요리가 33%, 66%, 100%가 되면 보상을 받아요." },
                new[] { "숙련도 도장", "요리를 만들면 만든 횟수를 세어 도장이 찍혀요.\n조리를 시작한 사람이 만든 것으로 세요.\n#1|1번|초보|(조리 시간 50% 감소)\n#2|3번|숙련|(10% 확률로 1인분 더)\n#3|10번|명인|(요리 효과 50% 증가)" },
                new[] { "즐겨찾기", "카드의 별을 누르면 즐겨찾기가 되어 모든 요리 맨 위에 보여요." } },
            new[] {
                new[] { "통발 만들기와 놓기", "연구대에서 판자, 밧줄, 고철, 못을 연구하면 배워요.\n만들기 메뉴의 기타 탭, 포획 그물 옆에 있어요.\n물과 맞닿은 토대에만, 한 칸에 하나씩 놓아요.\n바다 쪽 말뚝에 묶여 물속에 매달려요." },
                new[] { "통발의 미끼와 잡는 양", "맨 앞 미끼 칸에 고기를 한 종류만 넣어요.\n3분마다 미끼 1개를 써서 물고기를 잡아요.\n생 새 다리 1마리, 날고기 1~2마리,\n상어 고기 2~3마리. 좋은 고기일수록 큰 생선이 잘 잡혀요." },
                new[] { "통발에 대해 알아 둘 점", "잡은 것은 15마리까지 모이고, 가득 차면 멈춰요.\n열어 둔 동안은 끌어올려져서 잡지 않아요.\n말뚝이나 통발을 바라보면 잡은 수와 미끼가 보여요." } } };
        static readonly string[][][] GuideEn = {
            new[] {
                new[] { "Getting recipes", "Recipe papers come from floating barrels, mystery packages and fishing.\nPut them on a recipe board or wall to cook in a pot or juicer." },
                new[] { "New ingredients", "Rice, flour and seeds come from floating barrels.\nPlant seeds in crop plots to farm them.\nCraft dried seaweed from 3 sea vines." },
                new[] { "Seafood", "Catch squid, shrimp and octopus by fishing.\nTuna bites rarely, and only on a metal rod." },
                new[] { "Two portions", "Mod dishes make 2 portions when cooked.\nScoop twice with bowls or cups." } },
            new[] {
                new[] { "Cookbook rewards", "Cook a dish once to add it to the cookbook.\nCollect 33%, 66% and 100% of dishes for rewards." },
                new[] { "Mastery stamps", "Each time you cook, the dish gets a stamp count.\nThe player who starts cooking gets the count.\n#1|1x|Novice|(cooking time -50%)\n#2|3x|Skilled|(10% chance of 1 more portion)\n#3|10x|Master|(dish effects +50%)" },
                new[] { "Favourites", "Tap a card's star to favourite it. Favourites stay at the top of All." } },
            new[] {
                new[] { "Fish trap: craft and place", "Learn it at the research table after researching plank, rope, scrap and nail.\nFind it in the Other tab, next to the item nets.\nPlace it only on a foundation next to the sea, one per tile.\nIt is tied to a post and hangs in the water." },
                new[] { "Fish trap: bait and catch", "Put one kind of raw meat in the first (bait) slot.\nEvery 3 minutes it uses 1 bait to catch fish.\nDrumstick 1 fish, raw meat 1-2, shark meat 2-3.\nBetter meat catches bigger fish more often." },
                new[] { "Fish trap: good to know", "It holds up to 15 catches and stops when full.\nWhile open it is pulled up and does not fish.\nLook at the post or trap to see catches and bait." } } };
        static void DrawGuidePage(int pg)
        {
            var secs = Main.Lang("k", "e") == "k" ? GuideKo[pg] : GuideEn[pg]; float yy = 280f; const float LX = 1126f, FPX = 16f, LH = 21f;
            for (int si = 0; si < secs.Length; si++)
            {
                if (si > 0) yy += 16f;
                yy = GuideHead(secs[si][0], yy);
                foreach (var ln in secs[si][1].Split('\n'))
                {
                    if (ln.StartsWith("#"))
                    {
                        var p = ln.Split('|'); int lv = p[0][1] - '0'; Color sc = lv == 1 ? C(62, 128, 58) : lv == 2 ? C(48, 88, 160) : C(160, 110, 28);
                        Img("stamp_m" + lv, LX + 10f, yy + 1f, 20f, 20f);
                        Txt(p[1], LX + 58f, yy, FPX, INK, 1f, true); Txt(p[2], LX + 66f, yy, FPX, sc, 0f, true); Txt(p[3], LX + 66f + TxtW(p[2], FPX) + 8f, yy, FPX, SUB, 0f, true);
                        yy += LH; continue;
                    }
                    foreach (var w in Wrap(ln, FPX, 390f)) { Txt(w, LX, yy, FPX, INK, 0f, true); yy += LH; }
                }
            }
        }
        static void DrawGuide2()
        {
            bool f = Dex.Hidden.Contains("feast"), v = Dex.Hidden.Contains("variety");
            float yy = 280f;
            yy = GuideHead(L("숨은 효과", "Hidden effects"), yy);
            yy = GuideLines(L("요리를 잘 골라 먹으면 숨은 효과가 생겨요.\n찾아낸 효과는 이름과 내용이 여기에 적혀요.", "Eat the right dishes to trigger hidden effects.\nEffects you find are written here."), yy, SUB) + 8f;
            Txt("1. " + (f ? L("한 상 차림", "Full Table") : "???"), 1126f, yy, 17f, INK, 0f, true); yy += 23f;
            yy = GuideLines(f ? L("10분 안에 밥 요리, 국물 요리, 반찬 요리를 하나씩 먹으면 20분 동안 배고픔과 목마름이 줄지 않고 체력이 천천히 차요.", "Eat a rice dish, a soup and a side dish within 10 minutes: for 20 minutes hunger and thirst stop dropping and health slowly recovers.") : L("힌트: 한국식 밥상을 떠올려 보세요.", "Hint: think of a Korean table."), yy, f ? INK : SUB);
            if (HiddenFx.FeastLeft > 0) yy = GuideLines(L("지금 효과 중: ", "Active: ") + Mathf.CeilToInt(HiddenFx.FeastLeft / 60f) + L("분 남음", " min left"), yy, C(62, 128, 58));
            yy += 8f;
            Txt("2. " + (v ? L("골고루 먹기", "Balanced Diet") : "???"), 1126f, yy, 17f, INK, 0f, true); yy += 23f;
            yy = GuideLines(v ? L("게임 하루 안에 서로 다른 모드 요리 5가지를 먹으면 다음 날까지 최대 체력이 20 늘어요.", "Eat 5 different mod dishes in one in-game day: max health +20 until the next day.") : L("힌트: 편식하지 마세요.", "Hint: don't be a picky eater."), yy, v ? INK : SUB);
            if (HiddenFx.VarietyActive) yy = GuideLines(L("지금 효과 중 (오늘까지)", "Active (until tomorrow)"), yy, C(62, 128, 58));
            else if (HiddenFx.TodayCount > 0) yy = GuideLines(L("오늘 먹은 서로 다른 요리: ", "Different dishes today: ") + HiddenFx.TodayCount + "/5", yy, SUB);
            if (Main.Farm08)
            {
                yy += 16f;
                yy = GuideHead(L("풍작", "Good harvest"), yy);
                yy = GuideLines(L("작물이 다 자라는 순간 가끔 풍작이 정해져요.\n풍작은 1개, 대풍작은 2개를 더 거둬요.\n풍작 작물은 하얗게, 대풍작 작물은 금빛으로 반짝여요.", "When a crop finishes growing it may become a good harvest.\nGood harvest gives 1 extra, bumper crop gives 2 extra.\nGood harvests sparkle white, bumper crops sparkle gold."), yy, INK);
            }
        }
        static void DrawTextPage(int t)
        {
            ImgTL("cb_textpage", 1062f, 250f, 484f, 476f); // 2026-12-11: 새 배경과 같은 맨 종이 조각(재료 카드·줄·노란 띠만 가림, 이음매 없음)
            Txt(L(TabKo[t], TabEn[t]), 1319f, 209f, 34f, Color.white, 0.5f);
            if (t == 3) DrawPager();
            var items = new List<KeyValuePair<string, string>>(); // (머리, 본문)
            if (t == 3) { if (GPage >= 3) DrawGuide2(); else DrawGuidePage(GPage); return; }
            if (t == 99)
            {
                bool f = Dex.Hidden.Contains("feast"), v = Dex.Hidden.Contains("variety");
                items.Add(new KeyValuePair<string, string>("1. " + (f ? L("한 상 차림", "Full Table") : "???"), f ? L("10분 안에 밥 요리, 국물 요리, 반찬 요리를 하나씩 먹으면 20분 동안 배고픔과 목마름이 줄지 않고 체력이 천천히 차요.", "Eat a rice dish, a soup and a side dish within 10 minutes: for 20 minutes hunger and thirst stop dropping and health slowly recovers.") : L("힌트: 한국식 밥상을 떠올려 보세요.", "Hint: think of a Korean home-style meal.")));
                if (HiddenFx.FeastLeft > 0) items.Add(new KeyValuePair<string, string>("", L("지금 효과 중: ", "Active: ") + Mathf.CeilToInt(HiddenFx.FeastLeft / 60f) + L("분 남음", " min left")));
                items.Add(new KeyValuePair<string, string>("2. " + (v ? L("골고루 먹기", "Balanced Diet") : "???"), v ? L("게임 하루 안에 서로 다른 모드 요리 5가지를 먹으면 다음 날까지 최대 체력이 20 늘어요.", "Eat 5 different mod dishes in one in-game day: max health +20 until the next day.") : L("힌트: 편식하지 마세요.", "Hint: don't be a picky eater.")));
                if (HiddenFx.VarietyActive) items.Add(new KeyValuePair<string, string>("", L("지금 효과 중 (오늘까지)", "Active (until tomorrow)")));
                else if (HiddenFx.TodayCount > 0) items.Add(new KeyValuePair<string, string>("", L("오늘 먹은 서로 다른 요리: ", "Different dishes today: ") + HiddenFx.TodayCount + "/5"));
            }
            else
            {
                // 0.7.35: 글머리·들여쓰기 없이 문장마다 줄바꿈. 묶음 사이만 띄움. "#n|" 줄은 도장 줄(n=1·2·3)
                string ko = "레시피 종이는 떠다니는 나무통, 수수께끼 상자, 낚시에서 얻어요.\n레시피 판이나 벽에 붙이면 냄비와 주서기에서 만들 수 있어요."
                    + "\n\n쌀, 밀가루, 씨앗은 떠다니는 나무통에서 나와요.\n씨앗은 밭에 심어 농사를 지을 수 있어요.\n김은 만들기 메뉴에서 바다덩굴 3개로 만들어요."
                    + "\n\n오징어, 새우, 문어는 낚시로 잡아요.\n참치는 금속 낚싯대로만 드물게 잡혀요."
                    + "\n\n모드 요리는 만들면 2인분이 나와요.\n그릇이나 잔으로 두 번 떠요."
                    + "\n\n요리를 1번 만들면 그 요리가 도감에 등록돼요.\n수집한 요리가 33%, 66%, 100%가 되면 보상을 받아요."
                    + "\n\n요리를 만들면 만든 횟수를 세어 도장이 찍혀요.\n조리를 시작한 사람이 만든 것으로 세요.\n#1|1번|초보|(조리 시간 50% 감소)\n#2|3번|숙련|(10% 확률로 1인분 더)\n#3|10번|명인|(요리 효과 50% 증가)"
                    + "\n\n카드의 별을 누르면 즐겨찾기가 되어 모든 요리 맨 위에 보여요.";
                string en = "Recipe papers come from floating barrels, mystery packages and fishing.\nPut them on a recipe board or wall to cook in a pot or juicer."
                    + "\n\nRice, flour and seeds come from floating barrels.\nPlant seeds in crop plots to farm them.\nCraft dried seaweed from 3 sea vines."
                    + "\n\nCatch squid, shrimp and octopus by fishing.\nTuna bites rarely, and only on a metal rod."
                    + "\n\nMod dishes make 2 portions when cooked.\nScoop twice with bowls or cups."
                    + "\n\nCook a dish once to add it to the cookbook.\nCollect 33%, 66% and 100% of dishes for rewards."
                    + "\n\nEach time you cook, the dish gets a stamp count.\nThe player who starts cooking gets the count.\n#1|1x|Novice|(cooking time -50%)\n#2|3x|Skilled|(10% chance of 1 more portion)\n#3|10x|Master|(dish effects +50%)"
                    + "\n\nTap a card's star to favourite it. Favourites stay at the top of All.";
                float yy = 280f; const float LX = 1126f, LW = 390f, FPX = 16f, LH = 21f, PG = 15f; bool firstPara = true;
                foreach (var para in Main.Lang(ko, en).Split(new[] { "\n\n" }, StringSplitOptions.None))
                {
                    // 묶음 사이 옅은 구분선(재료 칸 점선과 같은 점)
                    if (!firstPara) { float ly = yy - LH / 2f + PG / 2f - 1f; for (float lx = LX + 4f; lx <= LX + LW - 4f; lx += 1.5f) Q(T("cb_dot"), new Rect(lx, ly - 1.2f, 2.4f, 2.4f), UV1, C(140, 108, 78, 70)); yy += PG; }
                    firstPara = false;
                    foreach (var ln in para.Split('\n'))
                    {
                        if (ln.StartsWith("#"))
                        {
                            var p = ln.Split('|'); int lv = p[0][1] - '0'; Color sc = lv == 1 ? C(62, 128, 58) : lv == 2 ? C(48, 88, 160) : C(160, 110, 28);
                            Img("stamp_m" + lv, LX + 10f, yy, 20f, 20f);
                            Txt(p[1], LX + 58f, yy, FPX, INK, 1f, true); Txt(p[2], LX + 66f, yy, FPX, sc, 0f, true); Txt(p[3], LX + 66f + TxtW(p[2], FPX) + 8f, yy, FPX, SUB, 0f, true);
                            yy += LH; continue;
                        }
                        foreach (var w in Wrap(ln, FPX, LW)) { Txt(w, LX, yy, FPX, INK, 0f, true); yy += LH; }
                    }
                    if (yy > 730f) break;
                }
                return;
            }
            float y = 290f;
            foreach (var kv in items)
            {
                if (kv.Key.Length > 0) { y += 6f; Txt(kv.Key, 1126f, y, 21f, INK, 0f, true); y += 30f; }
                var lines = Wrap(kv.Value, 15f, 390f);
                for (int i = 0; i < lines.Count; i++) { Txt(lines[i], 1126f, y, 15f, kv.Key.Length == 0 ? SUB : INK, 0f, true); y += 21f; }
                y += 10f; if (y > 730f) break;
            }
        }
    }

    // 도감 키(F7)·띠·숨은 효과를 돌리는 부분. 예전 F7 창은 0.7.35에서 수첩 화면(RmfCookbook)으로 바뀜
    public class RmfDexUI : MonoBehaviour
    {
        public static KeyCode Hotkey = KeyCode.F7;
        public static bool open { get { return RmfCookbook.Active; } }
        public static void Toggle() { if (RmfCookbook.Active) RmfCookbook.CloseBook(); else RmfCookbook.Open(); }
        // 예전 명령 호환: t 0=냄비(식사) 1=주서기(음료), s=그 안 순번
        public static void SetTab(int t, int s)
        {
            var l = Data.Dishes.Where(d => d.station == (t == 1 ? "juicer" : "pot")).Select(d => d.id).ToList();
            RmfCookbook.Open(); RmfCookbook.Pick(s >= 0 && s < l.Count ? l[s] : null, t == 1 ? 2 : 1);
        }

        void Update()
        {
            try
            {
                CoopGuard.Tick();
                Dex.Tick();
                if (!Dex.On) { if (RmfCookbook.Active) RmfCookbook.Close(); return; }
                RmfDexTab.Tick(); Patch_CookingSlots.FixPending();
                RmfDexTab.Frame();
                HiddenFx.Tick();
                RmfCookbook.Tick();
                if (RAPI.GetLocalPlayer() == null && (HiddenFx.VarietyActive || HiddenFx.FeastOn)) HiddenFx.Reset();
                if (Input.GetKeyDown(Hotkey) && (RmfCookbook.Active || CanvasHelper.ActiveMenu == MenuType.None || CanvasHelper.ActiveMenu == MenuType.Journal)) Toggle();
            }
            catch { }
        }

        void LateUpdate() { try { RmfCookbook.Hook(); if (!RmfCookbook.StabAtCull) RmfCookbook.Stabilize(); RmfCookbook.Late(); RmfCookbook.BookTrace(); } catch { } }
        void OnGUI()
        {
            if (!Dex.On) return;
            try { RmfDexTab.DrawHelp(); RmfCookbook.Render(); RmfCookbook.DrawHelp(); }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 도감 오류: " + e.Message); }
        }
    }

    // 함께 플레이 안전 알림: 새 기능은 기본으로 켜져 있지만 RMF_dev/feature_<이름>_off 파일로 이 PC에서만 끌 수 있음. 끈 채로 다른 사람과 놀면
    // 아이템·레시피 목록이 상대 PC와 달라 저장이 꼬일 수 있어서, 다른 플레이어가 보이면 한 번 알림(모드 버전 차이는 모드 로더가 접속을 막음)
    public static class CoopGuard
    {
        static float next; static bool warned; public static readonly string[] Flags = { "v09", "v010", "v011", "farm08" };
        public static string[] OnFlags() { return Flags.Where(f => !Main.Feature(f)).ToArray(); }
        public static void Tick()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 5f;
            try
            {
                if (Object.FindObjectsOfType<Network_Player>().Length <= 1) { warned = false; return; }
                if (warned) return;
                var on = OnFlags(); if (on.Length == 0) return;
                warned = true;
                Debug.LogWarning("[RaftMoreFoods] 함께 플레이 중 이 PC에서 꺼 둔 기능: " + string.Join(", ", on));
                RmfSafe.Notify(Main.Lang("이 PC에서 꺼 둔 기능이 있어요\n상대 PC와 아이템이 다를 수 있어요", "Some features are off on this PC\nItems may differ from the other PC"), 30);
            }
            catch { }
        }
    }

    public class RmfDevWatcher : MonoBehaviour
    {
        float next;
        DateTime last = DateTime.MinValue;
        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 2f;
            try
            {
                if (!System.IO.Directory.Exists(Main.DevDir)) return;
                // 명령 파일(cmd.txt)·자동 불러오기 파일은 빼고 봄: 명령을 보낼 때마다 다시 읽으면 실제 게임과 다른 상태를 보게 됨
                var newest = System.IO.Directory.GetFiles(Main.DevDir).Where(f => { var fn = System.IO.Path.GetFileName(f).ToLowerInvariant(); return fn != "cmd.txt" && fn != "autoload.txt" && !fn.StartsWith("cmd"); }).Select(f => System.IO.File.GetLastWriteTimeUtc(f)).DefaultIfEmpty(DateTime.MinValue).Max();
                if (last == DateTime.MinValue) { last = newest; return; }
                if (newest > last) { last = newest; Main.DevReload(); }
            }
            catch { }
        }
    }

    public class RmfSteam : MonoBehaviour
    {
        bool rmfErr; // 0.7.33: 매 프레임 오류가 나도 알림·기록은 한 번만
        ParticleSystem[] systems;
        float[] baseRate; Color[] baseColor;
        float applied = -1f;

        void Awake()
        {
            try
            {
            systems = GetComponentsInChildren<ParticleSystem>(true);
            baseRate = new float[systems.Length]; baseColor = new Color[systems.Length];
            for (int i = 0; i < systems.Length; i++)
            {
                baseRate[i] = systems[i].emission.rateOverTimeMultiplier;
                baseColor[i] = systems[i].main.startColor.color;
            }
            }
            catch (Exception e) { if (!rmfErr) { rmfErr = true; RmfSafe.Report("RmfSteam.Awake", e); } }
        }

        void Update()
        {
            try
            {
            if (applied == Main.SteamAmount) return;
            applied = Main.SteamAmount;
            for (int i = 0; i < systems.Length; i++)
            {
                var em = systems[i].emission;
                em.enabled = applied > 0.001f;
                em.rateOverTimeMultiplier = baseRate[i] * applied;
                var main = systems[i].main;
                var col = baseColor[i];
                main.startColor = new Color(col.r, col.g, col.b, col.a * Mathf.Lerp(0.4f, 1f, applied));
            }
            }
            catch (Exception e) { if (!rmfErr) { rmfErr = true; RmfSafe.Report("RmfSteam.Update", e); } }
        }
    }

    public class RmfIconCard : MonoBehaviour
    {
        bool rmfErr; // 0.7.33: 매 프레임 오류가 나도 알림·기록은 한 번만
        Renderer[] models;
        SpriteRenderer sr;
        Vector3 baseScale;
        float lastScale = -1f;
        bool lastIcon = false;
        readonly HashSet<Renderer> hidden = new HashSet<Renderer>();
        int frame;
        static readonly Vector3[] upDir = new[] { Vector3.up, Vector3.forward };
        static readonly Color[] shOut = new Color[2];

        public void Init(Renderer[] models, SpriteRenderer sr)
        {
            this.models = models; this.sr = sr;
            baseScale = transform.localScale;
            lastScale = Main.IconScale;
        }

        void LateUpdate()
        {
            try
            {
            bool icon = Main.IconStyle;
            if (sr.enabled != icon) sr.enabled = icon;
            // 0.7.19: 아이콘 모드가 바뀔 때만 모델을 켜고 끔. 예전에는 매 프레임 모델을 다시 켜서,
            // 일부러 숨긴 흙 그릇(nobowl)·국물 원판이 게임을 새로 켠 뒤 다시 보였음(화채 그릇 겹침)
            if (icon != lastIcon)
            {
                if (models != null)
                    foreach (var r in models)
                        if (r != null) { if (icon) { if (r.enabled) { r.enabled = false; hidden.Add(r); } } else if (hidden.Remove(r)) r.enabled = true; }
                lastIcon = icon;
            }
            if (!icon) return;
            if (lastScale != Main.IconScale && lastScale > 0f)
            {
                baseScale = baseScale * (Main.IconScale / lastScale);
                lastScale = Main.IconScale;
                transform.localScale = baseScale;
            }
            var cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
            if (++frame % 10 == 0)
            {
                try
                {
                    UnityEngine.Rendering.SphericalHarmonicsL2 sh;
                    LightProbes.GetInterpolatedProbe(transform.position, null, out sh);
                    sh.Evaluate(upDir, shOut);
                    float b = Mathf.Clamp((shOut[0].grayscale + shOut[1].grayscale) * 0.5f * Main.IconLight, 0.22f, 1f);
                    sr.color = new Color(b, b, b, 1f);
                }
                catch { }
            }
            }
            catch (Exception e) { if (!rmfErr) { rmfErr = true; RmfSafe.Report("RmfIconCard.LateUpdate", e); } }
        }
    }

    class ModLoadException : Exception
    {
        public ModLoadException(string message) : base(message) { }
    }

    // ------------------------------------------------------------------
    // 작물 (Advanced Basic Cultivation 방식 참고: 원본 식물을 복제)
    // ------------------------------------------------------------------
    public class CustomCrop
    {
        public static string TemplateYieldInfo = "";
        public Item_Base seed, fruit;
        public Plant template;
        public Plant plant;

        public string look;
        public CustomCrop(Item_Base seed, Item_Base fruit, Plant template, string look = null)
        {
            this.seed = seed; this.fruit = fruit; this.template = template; this.look = look;
            var go = Object.Instantiate(template.gameObject, Main.prefabHolder, false);
            go.name = "RMF_Plant_" + fruit.UniqueName;
            Main.created.Add(go);
            plant = go.GetComponent<Plant>();
            plant.item = seed;

            // 수확량: 원본 사탕무·감자는 심은 것 1개가 2개로 돌아옴(씨앗 겸 열매). 같은 셈이 되게
            // 원본 총 개수에서 1개는 씨앗으로 확정, 나머지는 열매로 줌 (사탕무 2개 -> 열매 1 + 씨앗 1)
            var yield = go.GetComponentInChildren<YieldHandler>(true);
            int total = 2;
            if (yield != null && yield.yieldAsset != null && yield.yieldAsset.yieldAssets != null)
                total = Mathf.Max(2, yield.yieldAsset.yieldAssets.Where(x => x != null).Sum(x => x.amount));
            TemplateYieldInfo = template.name + " 총 " + total + "개";
            if (yield != null)
            {
                var so = ScriptableObject.CreateInstance<SO_ItemYield>();
                so.yieldAssets = seed == fruit ? new List<Cost> { new Cost(fruit, total) } : new List<Cost> { new Cost(fruit, Mathf.Max(1, total - 1)), new Cost(seed, 1) };
                Main.created.Add(so);
                yield.yieldAsset = so;
            }
            foreach (var pi in go.GetComponentsInChildren<PickupItem>(true)) pi.dropper = null;

            // 자라는 모습: plant_<작물>.glb 가 있으면 사탕무 모양 대신 사용
            try { if (look != null && look.StartsWith("wild:")) Models.ApplyWildPlant(go, look.Substring(5)); else Models.ApplyPlant(go, look ?? ("plant_" + fruit.UniqueName.Replace("RMF_", ""))); }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 작물 모양 실패 " + fruit.UniqueName + ": " + e.Message); }
            foreach (var p in go.GetComponentsInChildren<PickupItem>(true))
                p.pickupTerm = "Item/" + fruit.UniqueName;
        }
    }

    // ------------------------------------------------------------------
    // Harmony 패치
    // ------------------------------------------------------------------

    // 냄비·주서기 레시피 목록에 새 레시피를 더함
    [HarmonyPatch(typeof(CookingTable), "RetrieveAllRecipes")]
    static class Patch_CookingRecipes
    {
        static void Postfix() { try { Inject(); } catch (Exception e) { RmfSafe.Report("Patch_CookingRecipes.Postfix", e); } }

        public static void Inject()
        {
            var f = Traverse.Create(typeof(CookingTable)).Field("allRecipes");
            var arr = f.GetValue<SO_CookingTable_Recipe[]>();
            if (arr == null)
            {
                arr = Resources.LoadAll<SO_CookingTable_Recipe>("SO_CookingRecipes");
            }
            if (Main.newRecipes.Count == 0 || arr.Contains(Main.newRecipes[0])) { f.SetValue(arr); return; }
            f.SetValue(arr.Concat(Main.newRecipes).Concat(Mastery.Variants).ToArray());
        }

        public static void Remove()
        {
            var f = Traverse.Create(typeof(CookingTable)).Field("allRecipes");
            var arr = f.GetValue<SO_CookingTable_Recipe[]>();
            if (arr != null)
                f.SetValue(arr.Where(x => !Main.newRecipes.Contains(x) && !Mastery.Variants.Contains(x)).ToArray());
        }
    }

    // 조리대 칸이 새 재료를 받도록 재료 모델을 더함
    [HarmonyPatch(typeof(CookingTable), "InitializeSlots")]
    static class Patch_CookingSlots
    {
        public static HashSet<string> Borrowed = new HashSet<string>(); static Dictionary<int, GameObject> foreignCache; static float foreignAt = -10f;
        public static List<KeyValuePair<ItemObjectEnabler, Item_Base>> Pending = new List<KeyValuePair<ItemObjectEnabler, Item_Base>>(); static float pendingNext;
        // 2초마다: 감자 자리표시로 남은 칸 모양을 손 모양으로 바꿈(비판 검토: 불러오기·손님 접속 때 영구히 감자로 남을 수 있었음)
        public static void FixPending()
        {
            if (Pending.Count == 0 || Time.unscaledTime < pendingNext) return; pendingNext = Time.unscaledTime + 2f;
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                var en = Pending[i].Key; var ing = Pending[i].Value; if (en == null) { Pending.RemoveAt(i); continue; }
                var held = HeldModel(ing); if (held == null) continue;
                try
                {
                    var cs = Traverse.Create(en).Field("itemConnections").GetValue<ItemModelConnection[]>(); var c = cs != null ? cs.FirstOrDefault(x => x != null && x.item != null && x.item.UniqueIndex == ing.UniqueIndex) : null;
                    if (c != null && c.model != null) { var old = c.model; var nm = Object.Instantiate(held, old.transform.parent, false); StripToLook(nm); FitLike(nm, old); nm.name = old.name; nm.SetActive(old.activeSelf); c.model = nm; Object.Destroy(old); Borrowed.Add(ing.UniqueName + "(손,나중)"); }
                }
                catch (Exception e) { RmfSafe.Report("Patch_CookingSlots.FixPending", e); }
                Pending.RemoveAt(i);
            }
        }
        static GameObject HeldModel(Item_Base ing)
        {
            try { var pl = RAPI.GetLocalPlayer(); if (pl == null) return null; var c = pl.PlayerItemManager.useItemController.allConnections.FirstOrDefault(x => x != null && x.inventoryItem != null && x.inventoryItem.UniqueIndex == ing.UniqueIndex && x.obj != null); return c != null ? c.obj : null; } catch { return null; }
        }
        // 손 모양 복제에서 모양(메시·그림)만 남기고 나머지(먹기 ConsumeComponent·애니메이터·충돌 등)는 지움: 남기면 매 프레임 오류(2026-12-14 확인)
        static void StripToLook(GameObject go)
        {
            RmfStrip.ToLook(go);
        }
        // 부모 기준 메시 상자(꺼진 물체도 됨)
        static Bounds LocalMeshBounds(GameObject go, Transform space)
        {
            bool any = false; var b = new Bounds();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) { if (mf.sharedMesh == null) continue; var mb = mf.sharedMesh.bounds; var mm = space.worldToLocalMatrix * mf.transform.localToWorldMatrix; for (int q = 0; q < 8; q++) { var p = mm.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((q & 1) == 0 ? -1 : 1, (q & 2) == 0 ? -1 : 1, (q & 4) == 0 ? -1 : 1))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); } }
            foreach (var sr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { if (sr.sharedMesh == null) continue; var mb = sr.sharedMesh.bounds; var mm = space.worldToLocalMatrix * sr.transform.localToWorldMatrix; for (int q = 0; q < 8; q++) { var p = mm.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((q & 1) == 0 ? -1 : 1, (q & 2) == 0 ? -1 : 1, (q & 4) == 0 ? -1 : 1))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); } }
            return b;
        }
        // 손 모양을 바로 세우고, 감자 모양 상자 크기(긴 변)·가운데·바닥에 맞춤
        static void FitLike(GameObject model, GameObject like)
        {
            var sp = like.transform.parent; foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = like.layer; /* 손 카메라 층 대신 칸 층 */ model.transform.localRotation = Quaternion.identity; model.transform.localPosition = like.transform.localPosition; model.transform.localScale = Vector3.one;
            var tb = LocalMeshBounds(like, sp); var mb = LocalMeshBounds(model, sp); if (mb.size.sqrMagnitude < 1e-8f) return;
            float k = Mathf.Max(tb.size.x, tb.size.y, tb.size.z) * 0.9f / Mathf.Max(mb.size.x, mb.size.y, mb.size.z); model.transform.localScale = Vector3.one * k;
            mb = LocalMeshBounds(model, sp); model.transform.localPosition += new Vector3(tb.center.x - mb.center.x, tb.min.y - mb.min.y, tb.center.z - mb.center.z);
        }
        static GameObject ForeignModel2(Item_Base ing) { var keep = foreignAt; var r = ForeignModel(ing); foreignAt = keep; return r; }
        // 모든 조리대 원형·놓인 것의 칸에서 이 재료의 원래 모양(우리가 만든 RMF_ 복제 제외)을 찾음
        static GameObject ForeignModel(Item_Base ing)
        {
            if (foreignCache == null)
            {
                foreignCache = new Dictionary<int, GameObject>();
                try
                {
                    foreach (var en in Resources.FindObjectsOfTypeAll<ItemObjectEnabler>())
                    {
                        var cs = Traverse.Create(en).Field("itemConnections").GetValue<ItemModelConnection[]>(); if (cs == null) continue;
                        foreach (var c in cs) if (c != null && c.item != null && c.model != null && !c.model.name.StartsWith("RMF_") && !foreignCache.ContainsKey(c.item.UniqueIndex) && en.GetComponentInParent<CookingTable>(true) != null) foreignCache[c.item.UniqueIndex] = c.model; // 원형(씬 밖)은 꺼져 있어 true 필요
                    }
                }
                catch (Exception e) { RmfSafe.Report("Patch_CookingSlots.ForeignModel", e); }
            }
            GameObject m; if (foreignCache.TryGetValue(ing.UniqueIndex, out m) && m != null) return m;
            if (Time.realtimeSinceStartup - foreignAt > 5f) { foreignAt = Time.realtimeSinceStartup; foreignCache = null; return ForeignModel2(ing); } return null;
        }
        static void Postfix(CookingTable __instance, CookingTable_Slot[] ___slots)
        {
            try
            {
            List<Item_Base> needed;
            if (___slots == null || !Main.neededIngredients.TryGetValue(__instance.cookingType, out needed)) return;
            foreach (var slot in ___slots)
            {
                if (slot == null) continue;
                var enabler = Traverse.Create(slot).Field("objectEnabler").GetValue<ItemObjectEnabler>();
                if (enabler == null) continue;
                var tr = Traverse.Create(enabler).Field("itemConnections");
                var conns = (tr.GetValue<ItemModelConnection[]>() ?? new ItemModelConnection[0]).ToList();
                if (conns.Count == 0) continue;
                bool changed = false;
                foreach (var ing in needed)
                {
                    if (conns.Any(c => c != null && c.item != null && c.item.UniqueIndex == ing.UniqueIndex)) continue;
                    var look = Main.heldSpecs.FirstOrDefault(h => h.item == ing);
                    var lookItem = look != null ? look.template : null;
                    var src = conns.FirstOrDefault(c => c != null && c.model != null && lookItem != null && c.item != null && c.item.UniqueIndex == lookItem.UniqueIndex)
                              ?? conns.FirstOrDefault(c => c != null && c.model != null);
                    if (src == null) continue;
                    // 2026-12-14: 게임 재료(바나나·딸기·꿀단지 등)인데 이 칸에 모양이 없으면 첫 모양(감자)이 보이던 문제 -> 다른 조리대(착즙기 등) 칸에 있는 그 재료의 진짜 모양을 빌려 옴
                    GameObject foreign = lookItem == null && !(ing.UniqueName.StartsWith("RMF_") && Models.Has(ing.UniqueName.Substring(4))) ? ForeignModel(ing) : null;
                    var model = Object.Instantiate(foreign ?? src.model, src.model.transform.parent, false);
                    if (foreign != null) { model.transform.localPosition = src.model.transform.localPosition; Borrowed.Add(ing.UniqueName); }
                    else if (lookItem == null && !ing.UniqueName.StartsWith("RMF_"))
                    {
                        // 조리대 어디에도 모양이 없는 게임 재료(꿀단지 등): 손에 드는 모양을 빌려 감자 자리 크기·바닥에 맞춤
                        var held = HeldModel(ing);
                        if (held != null) { Object.Destroy(model); model = Object.Instantiate(held, src.model.transform.parent, false); StripToLook(model); FitLike(model, src.model); Borrowed.Add(ing.UniqueName + "(손)"); }
                        else Pending.Add(new KeyValuePair<ItemObjectEnabler, Item_Base>(enabler, ing)); // 플레이어가 아직 없음(불러오기 중·손님 접속) -> FixPending이 나중에 바꿈
                    }
                    model.name = "RMF_" + ing.UniqueName;
                    model.SetActive(false);
                    if (ing.UniqueName.StartsWith("RMF_") && Models.Has(ing.UniqueName.Substring(4)))
                        try { Models.ApplySlot(model, ing.UniqueName.Substring(4)); } catch { }
                    conns.Add(new ItemModelConnection() { item = ing, model = model });
                    changed = true;
                }
                if (changed) tr.SetValue(conns.ToArray());
            }
            }
            catch (Exception e) { RmfSafe.Report("Patch_CookingSlots.Postfix", e); }
        }
    }

    // 다이아 낚싯대: 3인칭 동작은 원래 이름(FishingRod_Metal)의 위치·회전을 움직이므로, 복제본은 원래 낚싯대의 자리를 그대로 따라감 (음식용 손바닥 맞춤 없이)
    public class RmfCopyLocal : MonoBehaviour
    {
        public Transform src;
        Transform[] mine; Renderer srcR; int hc = -1, df = 0;
        // 게임(PlayerFOVManager)은 시작 때 손 카메라 층 물체 목록을 만들어 두고 3인칭 전환 때 그 목록만 일반 층으로 옮김.
        // 복제본은 목록에 없어서 3인칭에서도 손 카메라로 그려져 손 옆에 떠 보였음 -> 원래 낚싯대 몸통의 층을 그대로 따라감
        void LateUpdate()
        {
            if (src == null) return;
            transform.localPosition = src.localPosition; transform.localRotation = src.localRotation; transform.localScale = src.localScale;
            if (hc < 0) { hc = LayerMask.NameToLayer("HandCamera"); df = LayerMask.NameToLayer("Default"); }
            if (srcR == null) srcR = src.GetComponentInChildren<Renderer>(true);
            // 미끼(Bobber, I_Bobber) 아래는 게임(FishingRod)이 던질 때 층을 직접 바꾸므로 건드리지 않음.
            // (전에는 날아가는 미끼까지 손 카메라 층으로 되돌려 줄 끝에서 떨어져 보였음, 던지면 부모도 바뀌므로 매번 우리 아래인지 확인)
            if (mine == null) mine = GetComponentsInChildren<Transform>(true).Where(x => x.GetComponentInParent<Bobber>() == null && x.name != "I_Bobber" && (x.parent == null || x.parent.name != "I_Bobber")).ToArray();
            if (srcR == null) return; int L = srcR.gameObject.layer; if (L != hc && L != df) return;
            for (int i = 0; i < mine.Length; i++) { var t = mine[i]; if (t == null || !t.IsChildOf(transform)) continue; int l = t.gameObject.layer; if (l != L && (l == hc || l == df)) t.gameObject.layer = L; }
        }
    }

    // 다이아 낚싯대 모델: 복제 과정에서 렌더러가 꺼진 채로 남는 경우가 있어(원인 미상, 강제로 켜면 정상) 들고 있는 동안 켜 둠
    public class RmfKeepOn : MonoBehaviour
    {
        public Renderer r;
        void LateUpdate() { if (r != null && !r.enabled) r.enabled = true; }
    }

    // 다이아 낚싯대 몸통 반짝임: 조각마다 다른 박자로 0 -> 최대 -> 0 크기
    public class RmfTwinkle : MonoBehaviour
    {
        public Transform[] items; public float size = 0.03f; float[] ph, sp;
        void Update()
        {
            if (items == null) return;
            if (ph == null) { ph = new float[items.Length]; sp = new float[items.Length]; var rnd = new System.Random(items.Length * 31); for (int i = 0; i < ph.Length; i++) { ph[i] = (float)rnd.NextDouble() * 10f; sp[i] = 0.35f + (float)rnd.NextDouble() * 0.35f; } }
            float t = Time.time;
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i]; if (it == null) continue;
                float f = Mathf.Repeat(t * sp[i] + ph[i], 1f); float k = f < 0.18f ? Mathf.Sin(f / 0.18f * Mathf.PI) : 0f; // 짧게 번쩍
                it.localScale = new Vector3(size * k * 0.35f, size * k, size * k * 0.35f) / Mathf.Max(0.0001f, it.parent != null ? it.parent.lossyScale.x : 1f);
                if (it.gameObject.activeSelf != (k > 0.01f)) it.gameObject.SetActive(k > 0.01f);
            }
        }
    }

    // 2026-12-09: 다른 모드(Advanced Basic Cultivation 등)가 심는 식물도 우리 개선 모양으로 보이게 (보이는 모양만, 자료·수확은 그대로)
    // dishes.txt plantlook.<원래 아이템 이름 소문자>=<plant_ 모델 id>
    [HarmonyPatch(typeof(Plant), "Start")]
    static class Patch_PlantLook
    {
        static void Postfix(Plant __instance)
        {
            try
            {
                if (__instance == null || __instance.item == null) return;
                string look; if (!Models.PlantLook.TryGetValue(__instance.item.UniqueName.ToLowerInvariant(), out look)) return;
                if (__instance.GetComponentInChildren<Transform>(true) != null && __instance.transform.Find("RMF_LookDone") != null) return;
                if (Models.ApplyPlant(__instance.gameObject, look)) { var mk = new GameObject("RMF_LookDone"); mk.transform.SetParent(__instance.transform, false); }
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 식물 모양 바꾸기 실패: " + e.Message); }
        }
    }

    // 전설의 낚싯대 휨: 게임 동작이 정한 전체 휨 각도는 그대로 두고, 마디별로 손잡이 쪽은 적게·끝으로 갈수록 많이 나눠
    // 늘 한 방향의 부드러운 활 모양으로 만듦(입질 동작의 끝 출렁임 때문에 S자로 꺾여 보이던 것, rodM5)
    public class RmfRodBend : MonoBehaviour
    {
        public static bool On = true; public static float[] Share = { 0.08f, 0.14f, 0.20f, 0.26f, 0.32f }; public static float Scale = 0.7f, MaxDeg = 110f;
        Transform[] bones; Quaternion[] rest; Quaternion[] written;
        public void Init(SkinnedMeshRenderer sk, Matrix4x4[] bp)
        {
            var bs = sk.bones; var list = new List<KeyValuePair<int, float>>();
            for (int i = 0; i < bs.Length; i++) { if (bs[i] == null) continue; var nm = bs[i].name; if (!nm.StartsWith("Bone") || nm.EndsWith("_end")) continue; list.Add(new KeyValuePair<int, float>(i, bp[i].inverse.MultiplyPoint3x4(Vector3.zero).y)); }
            list = list.OrderBy(x => x.Value).ToList();
            if (list.Count < 3) return;
            bones = new Transform[list.Count]; rest = new Quaternion[list.Count];
            for (int k = 0; k < list.Count; k++)
            {
                bones[k] = bs[list[k].Key];
                var wk = bp[list[k].Key].inverse.rotation;
                var wp = k > 0 ? bp[list[k - 1].Key].inverse.rotation : Quaternion.identity;
                rest[k] = Quaternion.Inverse(wp) * wk;
            }
        }
        void LateUpdate()
        {
            if (!On || bones == null) return;
            // 동작(Animator)이 이번 프레임에 뼈를 새로 쓰지 않았으면(우리가 쓴 값 그대로면) 다시 줄이지 않음 -> 휨이 점점 펴지는 것 방지
            if (written != null) { bool same = true; for (int k = 1; k < bones.Length; k++) if (bones[k] == null || Quaternion.Angle(bones[k].localRotation, written[k]) > 0.01f) { same = false; break; } if (same) return; }
            var total = Quaternion.identity;
            for (int k = 1; k < bones.Length; k++) { if (bones[k] == null) return; total = total * (Quaternion.Inverse(rest[k]) * bones[k].localRotation); }
            float A; Vector3 ax; total.ToAngleAxis(out A, out ax); if (A > 180f) A -= 360f; if (Mathf.Abs(A) < 0.05f || float.IsNaN(ax.x)) return; A = Mathf.Clamp(A * Scale, -MaxDeg, MaxDeg); // 단단한 낚싯대: 전체 휨을 줄이고 상한 (rodM5)
            int n = bones.Length - 1; float sum = 0; for (int k = 0; k < n; k++) sum += Share[Mathf.Min(k, Share.Length - 1)];
            if (written == null) written = new Quaternion[bones.Length];
            for (int k = 1; k < bones.Length; k++) { bones[k].localRotation = rest[k] * Quaternion.AngleAxis(A * Share[Mathf.Min(k - 1, Share.Length - 1)] / sum, ax); written[k] = bones[k].localRotation; }
        }
    }

    // 황금 루어 반짝임: 물고기 겉면 몇 곳에 카메라를 보는 작은 별빛(✦)이 번갈아 짧게 번쩍
    public class RmfGlint : MonoBehaviour
    {
        public static bool On = false; public static int N = 4; public static float Size = 0.035f; // 사용자: 번쩍임은 섬광탄 같아 끔(순금 재질만)
        Transform[] st; float[] ph, sp; Renderer host;
        static Mesh star; static Material mat;
        public void Init(Renderer r, MeshFilter f)
        {
            host = r; if (f == null || f.sharedMesh == null) return;
            if (star == null)
            {
                var v = new List<Vector3> { Vector3.zero }; var t = new List<int>();
                for (int i = 0; i < 8; i++) { float an = i * Mathf.PI / 4f; float rr = i % 2 == 0 ? 1f : 0.16f; v.Add(new Vector3(Mathf.Cos(an) * rr, Mathf.Sin(an) * rr, 0)); }
                for (int i = 0; i < 8; i++) { int a0 = 1 + i, a1 = 1 + (i + 1) % 8; t.Add(0); t.Add(a0); t.Add(a1); t.Add(0); t.Add(a1); t.Add(a0); }
                star = new Mesh { name = "RMF_GlintStar" }; star.SetVertices(v); star.SetTriangles(t, 0); star.RecalculateNormals(); Main.created.Add(star);
            }
            if (mat == null)
            {
                var sh = Shader.Find("Standard"); mat = sh != null ? new Material(sh) : new Material(r.sharedMaterial); mat.name = "RMF_GlintMat"; mat.color = Color.white;
                if (mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(2.2f, 2.0f, 1.5f)); }
                Main.created.Add(mat);
            }
            var b = Main.LureFishBounds.size.sqrMagnitude > 0 ? Main.LureFishBounds : f.sharedMesh.bounds;
            st = new Transform[N]; ph = new float[N]; sp = new float[N]; var rnd = new System.Random(7);
            for (int i = 0; i < N; i++)
            {
                var g = new GameObject("RMF_Glint"); g.transform.SetParent(transform, false);
                g.transform.localPosition = b.center + Vector3.Scale(b.extents, new Vector3((float)rnd.NextDouble() * 1.4f - 0.7f, (float)rnd.NextDouble() * 1.2f - 0.6f, (i % 2 == 0 ? 1f : -1f) * 1.05f));
                g.AddComponent<MeshFilter>().sharedMesh = star; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                st[i] = g.transform; ph[i] = (float)rnd.NextDouble(); sp[i] = 0.28f + (float)rnd.NextDouble() * 0.3f;
            }
        }
        void LateUpdate()
        {
            if (st == null) return; var cam = Camera.main; float t = Time.time;
            for (int i = 0; i < st.Length; i++)
            {
                var s = st[i]; if (s == null) continue; s.gameObject.layer = gameObject.layer;
                float f = Mathf.Repeat(t * sp[i] + ph[i], 1f); float k = On && host != null && host.enabled ? (f < 0.14f ? Mathf.Sin(f / 0.14f * Mathf.PI) : 0f) : 0f;
                if (cam != null) s.rotation = Quaternion.LookRotation(s.position - cam.transform.position) * Quaternion.Euler(0, 0, t * 40f);
                float ls = Mathf.Max(1e-4f, transform.lossyScale.x); s.localScale = Vector3.one * (Size * k / ls);
            }
        }
    }

    // 전설의 낚싯대 고정 반사 (rodC2, rodC3): 루어와 같은 사진관 반사를 씌움.
    // rodC3: 루어 반사(중요도 100, 0.22m)가 흔들리며 낚싯대 경계 상자에 들어올 때마다 낚싯대가 루어 반사로 바뀌어 밝기 88<->101로 깜빡였음
    //  -> 낚싯대 반사 중요도 101(루어보다 위), 범위는 릴 둘레 1.2m만(끝의 루어와 안 겹치게 해서 루어는 자기 반사 유지)
    public class RmfRodProbe : MonoBehaviour
    {
        public static float Size = 1.2f, AlongT = 0.87f; // 뼈 Bone(0m)->Bone.001(0.61m) 사이 0.87 = 릴 근처(0.53m)
        ReflectionProbe pr; Renderer host; Transform b0, b1;
        public void Init(Renderer r)
        {
            host = r; if (pr == null) { var g = new GameObject("RMF_RodProbe"); g.transform.SetParent(transform, false); pr = g.AddComponent<ReflectionProbe>(); }
            var smr = r as SkinnedMeshRenderer; if (smr != null && smr.bones != null) foreach (var bb in smr.bones) { if (bb == null) continue; if (bb.name == "Bone") b0 = bb; else if (bb.name == "Bone.001") b1 = bb; }
            pr.enabled = true; pr.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom; pr.customBakedTexture = RmfLureProbe.Cube(); pr.size = Vector3.one * Size; pr.importance = 101; pr.blendDistance = 0f; pr.boxProjection = false; pr.intensity = Main.RodProbeI;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Simple;
        }
        public void Off() { if (pr != null) pr.enabled = false; if (host != null) host.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes; }
        void LateUpdate() { if (pr == null || !pr.enabled) return; pr.transform.localScale = Vector3.one / Mathf.Max(1e-4f, transform.lossyScale.x); pr.transform.position = b0 != null && b1 != null ? Vector3.Lerp(b0.position, b1.position, AlongT) : (host != null ? host.bounds.center : transform.position); }
    }

    // 황금 루어 전용 반사 환경: 게임 하늘 반사가 흐려 금속 금이 탁해 보이므로, 루어 둘레 0.3m에만 사진관 조명 같은 반사(위 밝음, 수평 밝은 띠, 아래 어두움)를 씌움 (lureD)
    public class RmfLureProbe : MonoBehaviour
    {
        static Cubemap cube; static float cubeEnv = -1f;
        ReflectionProbe pr; Renderer host;
        public static Cubemap Cube()
        {
            if (cube != null && cubeEnv == Main.LureEnv * 1000f + Main.LureKey) return cube;
            const int N = 64; var c = new Cubemap(N, TextureFormat.RGBA32, true) { name = "RMF_GoldEnv" };
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            var key1 = new Vector3(0.6f, 0.7f, 0.4f).normalized; var key2 = new Vector3(-0.7f, 0.3f, -0.5f).normalized;
            foreach (var f in faces)
            {
                var px = new Color[N * N];
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f; Vector3 d;
                    switch (f) { case CubemapFace.PositiveX: d = new Vector3(1, -v, -u); break; case CubemapFace.NegativeX: d = new Vector3(-1, -v, u); break; case CubemapFace.PositiveY: d = new Vector3(u, 1, v); break; case CubemapFace.NegativeY: d = new Vector3(u, -1, -v); break; case CubemapFace.PositiveZ: d = new Vector3(u, -v, 1); break; default: d = new Vector3(-u, -v, -1); break; }
                    d.Normalize();
                    float up = d.y; float k = up > 0 ? Mathf.Lerp(0.55f, 0.85f, up) : Mathf.Lerp(0.55f, 0.06f, Mathf.Clamp01(-up * 2.2f)); // 위 밝음, 아래 어두움
                    k += 0.9f * Mathf.Exp(-up * up * 90f); // 수평선 밝은 띠
                    k += Main.LureKey * (1.6f * Mathf.Pow(Mathf.Max(0, Vector3.Dot(d, key1)), 90f) + 0.9f * Mathf.Pow(Mathf.Max(0, Vector3.Dot(d, key2)), 70f)); // 조명 두 개(좁고 강하게)
                    k *= Main.LureEnv; px[y * N + x] = new Color(k, k, k, 1);
                }
                c.SetPixels(px, f);
            }
            c.Apply(true); Main.created.Add(c); cube = c; cubeEnv = Main.LureEnv * 1000f + Main.LureKey; return c;
        }
        public void Init(Renderer r) { host = r; Rebuild(); }
        public void Rebuild()
        {
            if (pr == null) { var g = new GameObject("RMF_GoldProbe"); g.transform.SetParent(transform, false); pr = g.AddComponent<ReflectionProbe>(); }
            pr.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom; pr.customBakedTexture = Cube(); pr.size = Vector3.one * Main.LureBoxSize; pr.importance = 100; pr.blendDistance = 0f; pr.boxProjection = Main.LureBox; /* 상자 투영: 평평한 면도 위치마다 반사가 달라져 금빛이 흐름 (lureE) */ pr.intensity = 1f;
            if (host != null) host.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Simple;
        }
        void LateUpdate() { if (pr != null) pr.transform.localScale = Vector3.one / Mathf.Max(1e-4f, transform.lossyScale.x); }
    }

    // 전설의 낚싯대 기본 미끼: 미끼를 안 끼웠을 때 보이는 기본 물고기 미끼를 이 낚싯대에서만 황금 물고기 루어로 (lureA)
    [HarmonyPatch(typeof(FishingBaitHandler), "SetBaitModelFromCurrentBait")]
    static class Patch_LegendLure
    {
        static Material gold; static Material srcMat; static readonly HashSet<int> Mine = new HashSet<int>();
        public static bool On = true;
        public static void Reset() { gold = null; srcMat = null; foreach (var lp in Object.FindObjectsOfType<RmfLureProbe>()) lp.Rebuild(); }
        static void Postfix(FishingBaitHandler __instance, MeshRenderer renderer, MeshFilter filter)
        {
            try
            {
                if (!On || renderer == null) return;
                var def = Traverse.Create(__instance).Field("defaultBobberMaterial").GetValue<Material>();
                if (def == null || renderer.sharedMaterial != def) return;
                // 던지면 미끼가 낚싯대에서 떨어져 나가(부모 끊김) 우리 것인지 못 알아봐 기본 미끼로 돌아갔음 -> 손에 있을 때 한 번 본 미끼는 기억 (lureG)
                int rid = renderer.GetInstanceID(); bool ours = Mine.Contains(rid);
                if (!ours) { var t = renderer.transform; while (t != null) { if (t.name == "RMF_diamondrod") { ours = true; Mine.Add(rid); break; } t = t.parent; } }
                if (!ours) return;
                if (gold == null || srcMat != def) { gold = Main.MakeGoldLure(def, filter != null ? filter.sharedMesh : null); srcMat = def; }
                if (gold != null) renderer.sharedMaterial = gold;
                { var lp = renderer.GetComponent<RmfLureProbe>(); if (lp == null) renderer.gameObject.AddComponent<RmfLureProbe>().Init(renderer); }
                if (RmfGlint.On && renderer.GetComponent<RmfGlint>() == null) renderer.gameObject.AddComponent<RmfGlint>().Init(renderer, filter);
            }
            catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 황금 루어 실패: " + e.Message); On = false; }
        }
    }

    // 0.9: 다이아 낚싯대는 닳지 않음 (false = 부러지지 않음, 사용 횟수도 줄이지 않음)
    [HarmonyPatch(typeof(PlayerInventory), "RemoveDurabillityFromHotSlot")]
    static class Patch_DiamondRod
    {
        static bool Prefix(PlayerInventory __instance, ref bool __result)
        {
            try
            {
                var it = __instance.GetSelectedHotbarItem();
                if (it != null && it.baseItem != null && it.baseItem.UniqueName == "RMF_diamondrod") { __result = false; return false; }
            }
            catch { }
            return true;
        }
    }

    // 손에 드는 모습: 비슷한 원본 아이템의 모습을 복제 (2단계에서 새 모델로 교체 예정)
        // 0.7.35: 모드 레시피 종이를 손에 들면 원래 레시피 종이와 같은 손 모양(Placeable_Recipe, 설치 기능 포함)을 쓰게 함.
    // 게임은 이름이 "Placeable_Recipe_"로 시작하는 것만 이 손 모양으로 묶어서, 모드 종이는 벽에 붙이는 설치 모드가 켜지지 않았음
    [HarmonyPatch(typeof(UseItemController), "GetItemNameFromUsable")]
    static class Patch_RecipePaperHeld
    {
        static void Postfix(UseItemController __instance, Item_Base item, ref string __result)
        {
            try
            {
                if (item == null || !item.UniqueName.StartsWith("RMF_Recipe_")) return;
                var dict = Traverse.Create(__instance).Field("connectionDictionary").GetValue<Dictionary<string, ItemConnection>>();
                if (dict != null && dict.ContainsKey("Placeable_Recipe")) __result = "Placeable_Recipe";
            }
            catch { }
        }
    }
[HarmonyPatch(typeof(Network_Player), "Start")]
    static class Patch_HeldItems
    {
        internal static void Prefix(Network_Player __instance)
        {
            try
            {
            var controller = __instance.PlayerItemManager.useItemController;
            // 0.8: 섬 재료(고추 등)를 손에 들면 밭에 심을 수 있게 원래 아이템 손 모양에 심기 기능을 붙임
            if (Main.Farm08)
                foreach (var ic in Main.islandCrops.Where(Main.IslandActive))
                {
                    try
                    {
                        var con = controller.allConnections.FirstOrDefault(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == ic.seed.UniqueIndex);
                        if (con == null || con.obj == null) { Debug.LogWarning("[RaftMoreFoods] 손 모양 없음(심기 불가): " + ic.seed.UniqueName); continue; }
                        var pc = con.obj.GetComponent<PlantComponent>() ?? con.obj.AddComponent<PlantComponent>();
                        Traverse.Create(pc).Field("plantPrefab").SetValue(ic.plant);
                        Traverse.Create(pc).Field("plantManager").SetValue(__instance.PlantManager);
                    }
                    catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 심기 기능 실패 " + ic.seed.UniqueName + ": " + e.Message); }
                }
            // 0.7.19: dishes.txt 의 tpl.<재료>=원래아이템 으로 손 모양(빌려 올 원래 아이템)을 바꿈
            foreach (var sp in Main.heldSpecs)
            {
                string tn;
                if (sp.item == null || !sp.item.UniqueName.StartsWith("RMF_") || !Models.TplOverride.TryGetValue(Mastery.Rid(sp.item.UniqueName), out tn)) continue;
                var t = Main.V(tn);
                if (t != null && sp.template != t) { sp.template = t; Models.ApplyAnim(Mastery.Rid(sp.item.UniqueName), tn); }
            }
            var dict = Traverse.Create(controller).Field("connectionDictionary").GetValue<Dictionary<string, ItemConnection>>();
            foreach (var spec in Main.heldSpecs)
            {
              // 0.7.19: 아이템 하나에서 오류가 나도 플레이어 생성 전체가 깨지지 않게 하나씩 감쌈
              try
              {
                if (spec.item == null || spec.template == null) continue;
                if (controller.allConnections.Any(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == spec.item.UniqueIndex)) continue;
                var src = controller.allConnections.FirstOrDefault(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == spec.template.UniqueIndex);
                if (src == null || src.obj == null) { Fallback(controller, dict, spec, null); continue; }
                var obj = Object.Instantiate(src.obj, src.obj.transform.parent, false);
                obj.name = spec.item.UniqueName;
                if (spec.item.UniqueName == "RMF_diamondrod") Main.DiamondTint(obj);
                obj.SetActive(false);
                // 3인칭 동작은 원본 이름(예: Raw_Herring)으로 위치를 움직이므로, 복제본은 원본의 위치·회전을 매 프레임 따라감
                var fol = obj.AddComponent<RmfFollow>();
                fol.src = src.obj.transform;
                fol.id = spec.item.UniqueName.StartsWith("RMF_") ? Mastery.Rid(spec.item.UniqueName) : spec.item.UniqueName;
                fol.snap = Models.DefaultSnap.Contains(fol.id);
                // 0.9: 다이아 낚싯대는 원래 낚싯대와 같은 자리·같은 부모라 따라가기 없이 그대로 둠(음식용 손바닥 맞춤이 낚싯대를 밀어냄)
                bool rodLike = spec.item.UniqueName == "RMF_diamondrod"; if (rodLike) { Object.DestroyImmediate(fol); obj.AddComponent<RmfCopyLocal>().src = src.obj.transform; }
                var extra = new List<GameObject>();
                if (src.objs != null)
                    foreach (var o in src.objs)
                        if (o != null)
                        {
                            // 낚싯대 부속(줄 등)은 복사하지 않고 원래 것을 같이 씀: 게임(FishingRod)은 원래 줄만 매 순간 미끼에 맞춰 다시 그리므로,
                            // 복사본 줄은 처음 모양으로 멈춰 있어 던질 때 미끼가 줄에서 떨어져 보였음
                            if (rodLike) { Debug.Log("[RaftMoreFoods] 다이아 낚싯대 부속 공유: " + o.name + " 부모=" + (o.transform.parent != null ? o.transform.parent.name : "-")); extra.Add(o); continue; }
                            var oc = Object.Instantiate(o, o.transform.parent, false);
                            oc.SetActive(false);
                            // 차가운 요리(김밥)는 김이 나지 않게
                            if (spec.isDish && PlateRelief.Cold.Contains(Mastery.Rid(spec.item.UniqueName)) && oc.GetComponentInChildren<ParticleSystem>(true) != null)
                            {
                                foreach (var ps0 in oc.GetComponentsInChildren<ParticleSystem>(true)) { var em0 = ps0.emission; em0.enabled = false; var mn0 = ps0.main; mn0.playOnAwake = false; ps0.Clear(); }
                                foreach (var rr0 in oc.GetComponentsInChildren<Renderer>(true)) rr0.enabled = false;
                                extra.Add(oc);
                                continue;
                            }
                            if (!rodLike) oc.AddComponent<RmfFollow>().src = o.transform; else Main.DiamondTint(oc);
                            if (spec.isDish && oc.GetComponentInChildren<ParticleSystem>(true) != null)
                                oc.AddComponent<RmfSteam>();
                            extra.Add(oc);
                        }

                // 씨앗만 심기 기능을 남기고, 나머지는 원본의 심기 기능을 지움
                foreach (var pc in obj.GetComponentsInChildren<PlantComponent>(true))
                {
                    if (spec.crop != null)
                    {
                        Traverse.Create(pc).Field("plantPrefab").SetValue(spec.crop.plant);
                        Traverse.Create(pc).Field("plantManager").SetValue(__instance.PlantManager);
                    }
                    else
                        Object.DestroyImmediate(pc);
                }
                // 씨앗인데 심기 기능이 없으면(청어처럼 집어 드는 손 모양을 빌려 와서 사탕무의 심기 기능이 없어진 경우) 직접 붙임
                if (spec.crop != null && obj.GetComponentInChildren<PlantComponent>(true) == null)
                {
                    var npc = obj.AddComponent<PlantComponent>();
                    Traverse.Create(npc).Field("plantPrefab").SetValue(spec.crop.plant);
                    Traverse.Create(npc).Field("plantManager").SetValue(__instance.PlantManager);
                }

                // 0.7.34: 손 모양을 먹을 수 없는 원래 아이템(주니퍼·강황 등)에서 빌려 오면 먹기 기능(ConsumeComponent)이 빠짐 -> 먹을 수 있는 아이템이면 붙임
                // (오징어·바나나 우유·골든 밀크가 먹히지 않던 문제)
                var cs0 = spec.item.settings_consumeable;
                bool edible0 = cs0 != null && (cs0.HungerYield != 0f || cs0.ThirstYield != 0f || cs0.BonusHungerYield != 0f || cs0.BonusThirstYield != 0f || cs0.OxygenYield != 0f);
                if (edible0 && obj.GetComponent<ConsumeComponent>() == null) obj.AddComponent<ConsumeComponent>();

                // 버프 요리: 원본 버프 요리의 버프를 복사
                if (spec.buffSource != null)
                {
                    var bsrc = controller.allConnections.FirstOrDefault(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == spec.buffSource.UniqueIndex);
                    var srcBuff = bsrc != null && bsrc.obj != null ? bsrc.obj.GetComponentInChildren<ApplyBuffComponent>(true) : null;
                    if (srcBuff != null)
                    {
                        var mine = obj.GetComponent<ApplyBuffComponent>() ?? obj.AddComponent<ApplyBuffComponent>();
                        mine.buffEffect = spec.master ? Mastery.LongBuff(srcBuff.buffEffect) : srcBuff.buffEffect;
                        mine.er_applyBuff = srcBuff.er_applyBuff;
                    }
                    // 0.7.34: 하트 추가는 버프가 아니라 AddBonusHealthComponent(양)가 따로 처리함 -> 이것도 복사 (전에는 빠져서 하트가 안 붙었을 수 있음)
                    var srcHeart = bsrc != null && bsrc.obj != null ? bsrc.obj.GetComponentInChildren<AddBonusHealthComponent>(true) : null;
                    foreach (var bh in obj.GetComponentsInChildren<AddBonusHealthComponent>(true)) Object.DestroyImmediate(bh);
                    if (srcHeart != null)
                    {
                        var mh = obj.AddComponent<AddBonusHealthComponent>();
                        Traverse.Create(mh).Field("amount").SetValue(Traverse.Create(srcHeart).Field("amount").GetValue<float>() * (spec.master ? Mastery.EffectMul : 1f));
                    }
                }
                else
                {
                    foreach (var ab in obj.GetComponentsInChildren<ApplyBuffComponent>(true))
                        Object.DestroyImmediate(ab);
                    foreach (var bh in obj.GetComponentsInChildren<AddBonusHealthComponent>(true))
                        Object.DestroyImmediate(bh);
                }

                // 국물 요리: 국물 색을 바꾸고 원본 재료 3D 조각을 띄움
                if (spec.soupId != null)
                {
                    try { Main.ApplyBowlLook(obj, spec.soupId, controller); }
                    catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 국물 모양 적용 실패 " + spec.soupId + ": " + e); }
                }

                // 새 재료: 코드로 만든 입체 모양 (새우·오징어·문어·참치·쌀·밀가루·마늘·양파·배추·씨앗)
                if (spec.item.UniqueName.StartsWith("RMF_") && Models.Has(Mastery.Rid(spec.item.UniqueName)))
                {
                    try { Models.Apply(obj, Mastery.Rid(spec.item.UniqueName)); }
                    catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 재료 모양 실패 " + spec.item.UniqueName + ": " + e.Message); }
                }

                // 김: 원본(은빛 해조류) 모양 대신 검푸른 김 몇 장을 겹친 모양
                if (spec.item.UniqueName == "RMF_laver" && !Models.Has("laver"))
                {
                    try { Main.MakeLaverSheets(obj); }
                    catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 김 모양 실패: " + e.Message); }
                }

                // 음료: 음료 색 바꾸기 / 접시 요리: 3D 모델(GLB)이 있으면 접시째 바꿈
                if (spec.isDish)
                {
                    var did = Mastery.Rid(spec.item.UniqueName);
                    try
                    {
                        if (Data.DrinkLooks.ContainsKey(did)) Dishes.RegisterDrink(obj, did);
                        else if (spec.soupId == null) { PlateRelief.FindPlate(controller); Dishes.RegisterPlate(obj, did); }
                    }
                    catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 요리 모양 실패 " + did + ": " + e.Message); }
                }

                // 요리: 아이콘 그림을 손에 든 모습으로도 보여 줌 (rmf_style로 그릇 모습과 전환)
                if (spec.isDish && spec.item.settings_Inventory.Sprite != null)
                {
                    try { Main.AddIconCard(obj, spec.item.settings_Inventory.Sprite); }
                    catch (Exception e) { Debug.LogWarning("[RaftMoreFoods] 아이콘 카드 실패 " + spec.item.UniqueName + ": " + e.Message); }
                }

                var conn = new ItemConnection() { inventoryItem = spec.item, name = spec.item.UniqueName, obj = obj, objs = extra };
                controller.allConnections.Add(conn);
                if (dict != null && !dict.ContainsKey(spec.item.UniqueName))
                    dict.Add(spec.item.UniqueName, conn);
              }
              catch (Exception e) { Fallback(controller, dict, spec, e); }
            }
            }
            catch (Exception e) { RmfSafe.Report("Patch_HeldItems.Prefix", e); }
        }

        // 0.7.34: 손에 드는 모습을 못 만들면 연결이 없어서 그 아이템을 들 때 게임이 오류(KeyNotFound)를 냄
        // -> 꾸밈 없는 원본 모습(없으면 감자)으로라도 연결을 넣어, 들고 먹고 쓰는 데는 지장이 없게 함
        static void Fallback(UseItemController controller, Dictionary<string, ItemConnection> dict, Main.HeldSpec spec, Exception e)
        {
            try
            {
                if (spec == null || spec.item == null) return;
                if (e != null) RmfSafe.Report("held " + spec.item.UniqueName, e);
                var old = controller.allConnections.FirstOrDefault(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == spec.item.UniqueIndex);
                if (old != null) { if (dict != null && !dict.ContainsKey(spec.item.UniqueName)) dict.Add(spec.item.UniqueName, old); return; }
                var potato = Main.V("Raw_Potato");
                var src = controller.allConnections.FirstOrDefault(c => c.inventoryItem != null && spec.template != null && c.inventoryItem.UniqueIndex == spec.template.UniqueIndex && c.obj != null)
                          ?? controller.allConnections.FirstOrDefault(c => c.inventoryItem != null && potato != null && c.inventoryItem.UniqueIndex == potato.UniqueIndex && c.obj != null);
                if (src == null) return;
                var obj = Object.Instantiate(src.obj, src.obj.transform.parent, false);
                obj.name = spec.item.UniqueName; obj.SetActive(false);
                obj.AddComponent<RmfFollow>().src = src.obj.transform;
                foreach (var pc in obj.GetComponentsInChildren<PlantComponent>(true)) Object.DestroyImmediate(pc);
                var conn = new ItemConnection() { inventoryItem = spec.item, name = spec.item.UniqueName, obj = obj, objs = new List<GameObject>() };
                controller.allConnections.Add(conn);
                if (dict != null && !dict.ContainsKey(spec.item.UniqueName)) dict.Add(spec.item.UniqueName, conn);
            }
            catch (Exception e2) { Debug.LogWarning("[RaftMoreFoods] held fallback failed " + (spec != null && spec.item != null ? spec.item.UniqueName : "?") + ": " + e2.Message); }
        }
    }

    // 0.8 농사: 풍작 (설계 "안 2"). 다 자라는 순간 정해서 원래 게임의 작물별 수확 목록에 넣음.
    // 작물 번호(objectIndex)+재료 번호로 만든 고정 난수라 방장·손님 결과가 같고, 수확 목록은 원래 게임이 저장함.
    public static class Harvest08
    {
        // 반환: 0 보통, 1 풍작(+1), 2 대풍작(+2)
        public static int Roll(Plant p, bool seedCrop)
        {
            if (p == null || p.pickupComponent == null || p.pickupComponent.networkID == null || p.item == null) return 0;
            return Roll(p.pickupComponent.networkID.ObjectIndex, p.item, seedCrop);
        }
        public static int Roll(uint oi, Item_Base item, bool seedCrop)
        {
            var p = new { item = item };
            var rng = new System.Random(unchecked((int)(oi * 2654435761u) ^ (p.item.UniqueIndex * 40503)));
            double v = rng.NextDouble();
            double two = seedCrop ? 0.05 : 0.02, one = seedCrop ? 0.15 : 0.08;
            return v < two ? 2 : v < two + one ? 1 : 0;
        }
        public static int SeedExtra(Plant p)
        {
            uint oi = p.pickupComponent.networkID.ObjectIndex;
            var rng = new System.Random(unchecked((int)(oi * 2246822519u) ^ (p.item.UniqueIndex * 7919)));
            double v = rng.NextDouble();
            return v < 0.02 ? 2 : v < 0.35 ? 1 : 0; // 씨앗 1(65%) / 2(33%) / 3(2%)
        }
        public static bool Skip(Plant p)
        {
            if (p == null || p.item == null) return true;
            if (p is Plant_Palm || p.name.IndexOf("Tree", StringComparison.OrdinalIgnoreCase) >= 0 || p.name.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
        // 주 수확물: 심은 재료가 수확 목록에 있으면 그 재료(재료 작물), 아니면 씨앗이 아닌 첫 수확물(씨앗 작물)
        public static Cost Main(List<Cost> y, Plant p, out bool seedCrop)
        {
            seedCrop = false;
            var self = y.FirstOrDefault(c => c != null && c.item != null && c.item.UniqueIndex == p.item.UniqueIndex);
            if (self != null && y.Count(c => c != null && c.item != null) == 1) return self;
            seedCrop = true;
            return y.FirstOrDefault(c => c != null && c.item != null && c.item.UniqueIndex != p.item.UniqueIndex);
        }
        public static void Apply(Plant p)
        {
            if (!RaftMoreFoods.Main.Farm08 || Skip(p) || p.pickupComponent == null || p.pickupComponent.yieldHandler == null) return;
            var y = p.pickupComponent.yieldHandler.Yield;
            if (y == null || y.Count == 0) return;
            bool seedCrop; var main = Main(y, p, out seedCrop);
            if (main == null) return;
            int bonus = Roll(p, seedCrop);
            var ny = y.Where(c => c != null).Select(c => new Cost(c.item, c.amount)).ToList();
            if (bonus > 0) ny.First(c => c.item == main.item).amount += bonus;
            // 이 모드 씨앗 작물: 씨앗 수 1~3
            if (seedCrop && p.name.StartsWith("RMF_"))
            {
                var sd = ny.FirstOrDefault(c => c.item.UniqueIndex == p.item.UniqueIndex);
                if (sd != null) sd.amount = Mathf.Max(sd.amount, 1 + SeedExtra(p));
            }
            p.SetYield(ny);
            Sparkle(p, bonus);
        }
        // 풍작 표시: 흰 반짝임(+1), 금빛 반짝임(+2). 원래 게임 입자 재질을 빌려 씀
        static Material sparkMat;
        public static void Sparkle(Plant p, int bonus)
        {
            var old = p.transform.Find("RMF_Sparkle"); if (old != null) Object.Destroy(old.gameObject);
            if (bonus <= 0) return;
            if (sparkMat == null)
            {
                var pr = Resources.FindObjectsOfTypeAll<ParticleSystemRenderer>().FirstOrDefault(r => r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null && r.sharedMaterial.shader.name.IndexOf("Particle", StringComparison.OrdinalIgnoreCase) >= 0 && r.sharedMaterial.mainTexture != null && r.sharedMaterial.name.IndexOf("Smoke", StringComparison.OrdinalIgnoreCase) < 0);
                if (pr == null) return;
                sparkMat = new Material(pr.sharedMaterial) { name = "RMF_Sparkle" };
                RaftMoreFoods.Main.created.Add(sparkMat);
            }
            var go = new GameObject("RMF_Sparkle");
            go.transform.SetParent(p.transform, false);
            // 키 큰 작물(사탕수수 등)은 잎 사이에 묻혀 안 보여서 작물 높이의 60% 쯤에 띄움
            float ph = 0.4f; try { Bounds pb = new Bounds(p.transform.position, Vector3.zero); foreach (var r in p.GetComponentsInChildren<Renderer>()) if (!(r is ParticleSystemRenderer)) pb.Encapsulate(r.bounds); ph = Mathf.Clamp(pb.max.y - p.transform.position.y, 0.3f, 2f); } catch { }
            go.transform.localPosition = new Vector3(0, Mathf.Max(0.25f, ph * 0.6f), 0);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.startLifetime = 1.2f; main.startSpeed = 0.08f; main.startSize = 0.045f; main.maxParticles = 30; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = bonus >= 2 ? new Color(1f, 0.82f, 0.25f, 0.9f) : new Color(1f, 1f, 1f, 0.8f);
            main.gravityModifier = -0.02f;
            var em = ps.emission; em.rateOverTime = bonus >= 2 ? 11f : 7f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = Mathf.Clamp(ph * 0.35f, 0.2f, 0.4f);
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var rend = go.GetComponent<ParticleSystemRenderer>(); rend.sharedMaterial = sparkMat;
            ps.Play();
        }
        public static string Label(int b) { return b >= 2 ? RaftMoreFoods.Main.Lang("대풍작! +2", "Bumper crop! +2") : RaftMoreFoods.Main.Lang("풍작! +1", "Good harvest! +1"); }
    }

    // 0.8: 밭에 심은 과일나무는 도끼질마다 5%로 과일 +1 (나무 번호+남은 도끼질 수로 만든 고정 난수)
    [HarmonyPatch(typeof(HarvestableTree), "Harvest")]
    static class Patch_TreeHarvest08
    {
        static void Prefix(HarvestableTree __instance, ref int __state) { try { __state = __instance.PickupItem != null && __instance.PickupItem.yieldHandler != null ? __instance.PickupItem.yieldHandler.Yield.Count : -1; } catch { __state = -1; } }
        static void Postfix(HarvestableTree __instance, PlayerInventory playerInventory, bool __result, int __state)
        {
            try
            {
                if (!__result || playerInventory == null || __state < 0 || !RaftMoreFoods.Main.Farm08) return;
                var plant = __instance.GetComponentInParent<Plant>();
                if (plant == null || plant.cropplot == null || plant.pickupComponent == null || plant.pickupComponent.networkID == null) return;
                var pi = __instance.PickupItem; if (pi == null || pi.dropper == null) return;
                var so = Traverse.Create(pi.dropper).Field("randomDropperAsset").GetValue<SO_RandomDropper>();
                var fruitObj = so != null && so.randomizer != null && so.randomizer.items != null ? so.randomizer.items.Select(r => r.obj).FirstOrDefault(o => o != null && !o.name.StartsWith("Seed_")) : null;
                var fruit = fruitObj != null ? RaftMoreFoods.Main.V(fruitObj.name) : null;
                if (fruit == null) return;
                var rng = new System.Random(unchecked((int)(plant.pickupComponent.networkID.ObjectIndex * 2654435761u) ^ (__state * 97) ^ 0x5eed));
                if (rng.NextDouble() >= 0.05) return;
                playerInventory.AddItem(fruit.UniqueName, 1);
                RmfSafe.Notify(fruit.settings_Inventory.DisplayName + " " + Harvest08.Label(1), 5);
            }
            catch (Exception e) { RmfSafe.Report("Patch_TreeHarvest08", e); }
        }
    }

    [HarmonyPatch(typeof(PlantManager), "Update")]
    static class Patch_PlantManagerTick08
    {
        static void Postfix() { try { Models.TickWild(); } catch { } }
    }

    [HarmonyPatch(typeof(Plant), "Complete")]
    static class Patch_PlantComplete08
    {
        static void Postfix(Plant __instance) { try { Harvest08.Apply(__instance); } catch (Exception e) { RmfSafe.Report("Patch_PlantComplete08", e); } }
    }

    [HarmonyPatch(typeof(Plant), "SetYield")]
    static class Patch_PlantSetYield08
    {
        static void Postfix(Plant __instance)
        {
            try
            {
                if (!RaftMoreFoods.Main.Farm08 || Harvest08.Skip(__instance) || __instance.transform.Find("RMF_Sparkle") == null) return;
                var y = __instance.pickupComponent != null && __instance.pickupComponent.yieldHandler != null ? __instance.pickupComponent.yieldHandler.Yield : null;
                if (y == null || y.Count == 0) { Harvest08.Sparkle(__instance, 0); return; }
                bool sc; var m = Harvest08.Main(y, __instance, out sc); int b = Harvest08.Roll(__instance, sc);
                var yh0 = __instance.GetComponentInChildren<YieldHandler>(true);
                int baseAmt = yh0 != null && yh0.yieldAsset != null && m != null ? yh0.yieldAsset.yieldAssets.Where(c => c != null && c.item != null && c.item.UniqueIndex == m.item.UniqueIndex).Sum(c => c.amount) : 0;
                if (m == null || b == 0 || (baseAmt > 0 && m.amount < baseAmt + b)) Harvest08.Sparkle(__instance, 0);
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(PlantManager), "Harvest")]
    static class Patch_Harvest08
    {
        static void Prefix(PlantManager __instance, Plant plant, bool giveYield)
        {
            try
            {
                if (!RaftMoreFoods.Main.Farm08 || !giveYield || plant == null || Harvest08.Skip(plant) || plant.pickupComponent == null || plant.pickupComponent.yieldHandler == null) return;
                var np = __instance.GetComponentInParent<Network_Player>();
                if (np == null || !np.IsLocalPlayer) return;
                var y = plant.pickupComponent.yieldHandler.Yield; if (y == null || y.Count == 0) return;
                bool seedCrop; var main = Harvest08.Main(y, plant, out seedCrop); if (main == null) return;
                int b = Harvest08.Roll(plant, seedCrop); if (b == 0) return;
                // 예전에 다 자란 작물(보너스가 안 들어간 저장 값)은 알리지 않음
                var pf = __instance != null ? Traverse.Create(__instance).Field("allPlants").GetValue<List<Plant>>() : null;
                var pre = pf != null ? pf.FirstOrDefault(x => x != null && x.item != null && x.item.UniqueIndex == plant.item.UniqueIndex) : null;
                var yh0 = pre != null ? pre.GetComponentInChildren<YieldHandler>(true) : null;
                int baseAmt = yh0 != null && yh0.yieldAsset != null ? yh0.yieldAsset.yieldAssets.Where(c => c != null && c.item != null && c.item.UniqueIndex == main.item.UniqueIndex).Sum(c => c.amount) : 0;
                if (baseAmt > 0 && main.amount < baseAmt + b) return;
                RmfSafe.Notify(main.item.settings_Inventory.DisplayName + " " + Harvest08.Label(b), 5);
            }
            catch (Exception e) { RmfSafe.Report("Patch_Harvest08", e); }
        }
    }

    // 작물 등록
    [HarmonyPatch(typeof(PlantManager))]
    static class Patch_PlantManager
    {
        static readonly List<PlantManager> modified = new List<PlantManager>();
        [HarmonyPatch("Start")]
        [HarmonyPrefix]
        static void Start(PlantManager __instance, ref List<Plant> ___allPlants)
        {
            try
            {
            if (modified.Contains(__instance)) return;
            if (Models.PendingWild.Count > 0) Models.RetryWild();
            if (Main.Farm08) { Main.ActiveCrops().ToList(); Main.NotifySkipped(); }
            foreach (var c in Main.ActiveCrops())
                if (!___allPlants.Contains(c.plant))
                    ___allPlants.Add(c.plant);
            modified.Add(__instance);
            }
            catch (Exception e) { RmfSafe.Report("Patch_PlantManager.Start", e); }
        }
        [HarmonyPatch("GetPlantByIndex")]
        [HarmonyPrefix]
        static void GetPlantByIndex(PlantManager __instance, ref List<Plant> ___allPlants) { try { Start(__instance, ref ___allPlants); } catch (Exception e) { RmfSafe.Report("Patch_PlantManager.GetPlantByIndex", e); } }
    }

    [HarmonyPatch(typeof(Cropplot), "OnFinishedPlacement")]
    static class Patch_Cropplot
    {
        static void Prefix(Cropplot __instance)
        {
            try
            {
            if (__instance is Cropplot_Grass) return;
            foreach (var c in Main.ActiveCrops())
                if (__instance.AcceptsPlantType(c.template.item) && !__instance.acceptableItemTypes.Contains(c.seed))
                    __instance.acceptableItemTypes.Add(c.seed);
            }
            catch (Exception e) { RmfSafe.Report("Patch_Cropplot.Prefix", e); }
        }
    }

    // 떠다니는 나무통: 쌀, 밀가루, 씨앗, 레시피 종이
    // 0.11.2: Pickup.AddItemToInventory는 모드 로더도 패치하는 곳이라, 같은 곳을 다시 패치하다 게임 시작 때 가끔 꺼지는 일을 피하려고
    // 하모니 패치 대신 모드 로더가 그 자리에서 불러 주는 줍기 알림(LocalPlayerEvent_PickupItem)으로 받음. 부르는 시점·대상(내 캐릭터)은 같음
    static class Patch_BarrelLoot
    {
        internal static void Apply(PickupItem item, PlayerInventory ___playerInventory)
        {
            try
            {
            if (item == null || ___playerInventory == null || item.dropper == null) return;
            if (item.gameObject.name.IndexOf("Barrel", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (Random.value < Data.RiceFromBarrel) Main.Give(___playerInventory, "rice", Random.Range(1, 4));
            if (Random.value < Data.FlourFromBarrel) Main.Give(___playerInventory, "flour", Random.Range(1, 4));
            if (Random.value < Data.SeedFromBarrel) Main.Give(___playerInventory, "seed_garlic", Random.Range(1, 3));
            if (Random.value < Data.SeedFromBarrel) Main.Give(___playerInventory, "seed_onion", Random.Range(1, 3));
            if (Random.value < Data.SeedFromBarrel) Main.Give(___playerInventory, "seed_cabbage", Random.Range(1, 3));
            if (Random.value < Data.SeedFromBarrel) Main.Give(___playerInventory, "seed_rice", Random.Range(1, 3));
            if (Main.newItems.ContainsKey("sugarcane") && Random.value < Data.SugarcaneFromBarrel) Main.Give(___playerInventory, "sugarcane", Random.Range(1, 3));
            }
            catch (Exception e) { RmfSafe.Report("Patch_BarrelLoot.Postfix", e); }
        }
    }

    // 낚시: 해산물과 레시피 종이 (미끼 낚시는 건드리지 않음)
    [HarmonyPatch(typeof(FishingBaitHandler), "GetRandomItemFromCurrentBaitPool")]
    static class Patch_Fishing
    {
        static void Postfix(bool advancedRod, ref Item_Base __result, Item_Base ___currentBait, Network_Player ___playerNetwork)
        {
            try
            {
            if (___currentBait != null) return;
            var r = Random.value;
            float acc = 0;
            Item_Base it;
            if (r < (acc += Data.Squid) && Main.newItems.TryGetValue("squid", out it)) { __result = it; return; }
            if (r < (acc += Data.Shrimp) && Main.newItems.TryGetValue("shrimp", out it)) { __result = it; return; }
            if (r < (acc += Data.Octopus) && Main.newItems.TryGetValue("octopus", out it)) { __result = it; return; }
            if (advancedRod && r < (acc += Data.TunaMetalRod) && Main.newItems.TryGetValue("tuna", out it)) { __result = it; return; }
            }
            catch (Exception e) { RmfSafe.Report("Patch_Fishing.Postfix", e); }
        }
    }


    // 자동 업데이트: 게임을 켤 때 GitHub에 올린 최신 버전을 확인하고, 새 버전이면 mods 폴더의 모드 파일을 바꿔 둠
    // (모드 로더는 모드 파일을 메모리로 읽어 두므로 켜진 상태에서도 파일을 바꿀 수 있고, 다음 실행 때 적용됨)
    // 오류는 경고(LogWarning)로만 남김: 오류(LogError)로 남기면 모드 로더가 오른쪽 아래에 오류 알림을 띄움
    public static class AutoUpdate
    {
        public const string VersionUrl = "https://raw.githubusercontent.com/ge-onu/raft-more-foods/main/version.txt";
        // 0.7.34: "latest"가 아니라 version.txt 에 적힌 버전의 릴리스 파일을 받음 (version.txt 와 릴리스가 어긋나도 옛 파일을 새 버전으로 착각하지 않음)
        public static string FileUrlFor(string version) { return "https://github.com/ge-onu/raft-more-foods/releases/download/v" + version + "/RaftMoreFoods.rmod"; }
        public static string Status = "";

        static bool Newer(string local, string remote)
        {
            try { return new Version(remote.Trim()) > new Version(local.Trim()); } catch { return false; }
        }

        static HNotification Notify(string text, bool spinning = false, int close = 12)
        {
            HNotification n = null;
            try { if (HNotify.instance != null) n = HNotify.instance.AddNotification(spinning ? HNotify.NotificationType.spinning : HNotify.NotificationType.normal, text, close); } catch { }
            Debug.Log("[RaftMoreFoods] " + text);
            return n;
        }
        static void CloseNote(HNotification n) { try { if (n != null) n.Close(); } catch { } }
        static HNotification Busy;
        public static void CloseBusy() { CloseNote(Busy); Busy = null; }

        public static System.Collections.IEnumerator Run(string localVersion)
        {
            yield return new WaitForSecondsRealtime(4f);
            string remote = null;
            using (var req = UnityEngine.Networking.UnityWebRequest.Get(VersionUrl + "?t=" + DateTime.UtcNow.Ticks))
            {
                req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result != UnityEngine.Networking.UnityWebRequest.Result.Success) { Status = "확인 실패: " + req.error; Debug.LogWarning("[RaftMoreFoods] 업데이트 확인 실패: " + req.error); yield break; }
                remote = req.downloadHandler.text.Trim();
            }
            if (!Newer(localVersion, remote)) { Status = "최신 버전 (" + localVersion + ")"; Debug.Log("[RaftMoreFoods] 업데이트 확인: 최신 버전 " + localVersion + " (서버 " + remote + ")"); yield break; }

            // 0.7.33: 받는 중 알림에 진행률(%)을 보여 주고, 무슨 일이 있어도 15분 뒤에는 스스로 닫힘(0으로 두면 코루틴이 멈췄을 때 영원히 돎).
            // 모드를 내려놓거나 다시 불러올 때도 닫음(OnModUnload -> AutoUpdate.CloseBusy)
            string busyText = Main.Lang("Raft More Foods 새 버전 " + remote + " 받는 중", "Raft More Foods: downloading " + remote);
            Busy = Notify(busyText + "...", true, 900);
            var mods = HLib.path_modsFolder;
            var tmp = System.IO.Path.Combine(mods, "RaftMoreFoods.rmod.download");
            using (var req = new UnityEngine.Networking.UnityWebRequest(FileUrlFor(remote), "GET"))
            {
                req.downloadHandler = new UnityEngine.Networking.DownloadHandlerFile(tmp) { removeFileOnAbort = true };
                req.timeout = 600;
                var op = req.SendWebRequest();
                while (!op.isDone)
                {
                    try { if (Busy != null) Busy.SetText(busyText + " " + (int)(req.downloadProgress * 100f) + "%"); } catch { }
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                if (req.result != UnityEngine.Networking.UnityWebRequest.Result.Success) { CloseBusy(); Status = "받기 실패: " + req.error; Debug.LogWarning("[RaftMoreFoods] 새 버전 받기 실패: " + req.error); Notify(Main.Lang("RMF 업데이트 받기 실패", "RMF update download failed")); Notify(Main.Lang("다음에 켤 때 다시 시도해요", "Will retry next launch")); yield break; }
            }
            CloseBusy();
            try
            {
                var info = new System.IO.FileInfo(tmp);
                bool ok = info.Exists && info.Length > 1000000;
                if (ok) using (var fsr = System.IO.File.OpenRead(tmp)) { ok = fsr.ReadByte() == 'P' && fsr.ReadByte() == 'K'; }
                if (!ok) { System.IO.File.Delete(tmp); throw new Exception("받은 파일이 올바르지 않아요"); }
                var target = System.IO.Directory.GetFiles(mods, "*.rmod").FirstOrDefault(p => System.IO.Path.GetFileName(p).ToLowerInvariant().Contains("raftmorefoods")) ?? System.IO.Path.Combine(mods, "RaftMoreFoods.rmod");
                System.IO.File.Copy(tmp, target, true);
                System.IO.File.Delete(tmp);
                Status = "새 버전 " + remote + " 받음";
                Notify(Main.Lang("RMF " + remote + " 받음", "RMF " + remote + " downloaded"), false, 30);
                Notify(Main.Lang("게임을 다시 켜면 적용돼요", "Restart the game to apply"), false, 30);
                Notify(Main.Lang("같이 하는 사람도 다시 켜야 해요", "Co-op partners must restart too"), false, 30);
            }
            catch (Exception e) { Status = "바꾸기 실패: " + e.Message; Debug.LogWarning("[RaftMoreFoods] 새 버전으로 바꾸지 못함: " + e.Message); Notify(Main.Lang("RMF 업데이트 설치 실패", "RMF update install failed"), false, 15); Notify(Main.Lang("다음에 켤 때 다시 시도해요", "Will retry next launch"), false, 15); }
        }
    }
}
