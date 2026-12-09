using HarmonyLib;
using HMLLibrary;
using RaftModLoader;
using I2.Loc;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AzureSky;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

// 고급 자가발전 배터리 모드 (Advanced Solar Battery)
// 원래 고급 배터리(Battery_Advanced)에 작은 태양광 판을 얹은 새 배터리. 기계 배터리 칸에 꽂혀 있으면
// 비가 오지 않는 낮 동안 스스로 충전되고, 낮 한 번(일어나는 시각 ~ 잘 수 있는 시각 1시간 전)에 빈 배터리가 가득 참.
// 충전은 방장만 계산하고, 원래 게임의 배터리 갱신 메시지로 손님에게 전달됨(풍력발전기와 같은 방식).
namespace AdvancedSolarBattery
{
    public class Main : Mod
    {
        // 기계 배터리 칸 기준 축(미터)으로 렌더러들의 상자 크기 재기
        public static string LocalBox(Transform basis, IEnumerable<Renderer> rs)
        {
            var inv = Quaternion.Inverse(basis.rotation);
            Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f; var names = new List<string>();
            foreach (var r in rs)
            {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                var b = mf.sharedMesh.bounds; names.Add(mf.sharedMesh.name);
                for (int i = 0; i < 8; i++)
                {
                    var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = inv * (r.transform.TransformPoint(c) - basis.position);
                    mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p);
                }
            }
            if (names.Count == 0) return "메시 없음";
            var s = mx - mn;
            return "크기=" + s.ToString("F4") + " 최소=" + mn.ToString("F4") + " 최대=" + mx.ToString("F4") + " 메시=" + string.Join(",", names.ToArray());
        }

        public const int ItemIndex = 24001;
        public const string ItemName = "ASB_SolarBattery";
        public static Main instance;
        public static Item_Base item, baseBattery, infItem, energyItem;
        public const int InfIndex = 24002; public const string InfName = "ASB_InfiniteBattery";
        public const int EnergyIndex = 24003; public const string EnergyName = "ASB_EnergySource";
        public static float EnergyChance = 0.002f; public static bool ForceDrop;
        public static readonly List<Object> created = new List<Object>();
        public static readonly List<Battery> batteries = new List<Battery>();
        static LanguageSourceData language;
        Harmony harmony;

        public static string DevDir { get { return System.IO.Path.Combine(Application.persistentDataPath, "RMF_dev"); } }
        public static string ShotDir { get { return System.IO.Path.Combine(Application.persistentDataPath, "RMF_shots"); } }
        public static bool DevMode { get { try { return System.IO.Directory.Exists(DevDir); } catch { return false; } } }

        public override bool CanUnload()
        {
            if (RAPI.IsCurrentSceneMainMenu()) return base.CanUnload();
            return false;
        }

        public Main()
        {
            if (!RAPI.IsCurrentSceneMainMenu())
                throw new ModLoadException("메인 메뉴에서만 불러올 수 있어요 (Mod must be loaded on the main menu)");
        }

        public void Start()
        {
            instance = this;
            try { SetupLanguage(); CreateItem(); }
            catch (Exception e) { Debug.LogError("[ASB] 아이템 만들기 실패: " + e); }
            harmony = new Harmony("com.geonu.advancedsolarbattery");
            foreach (var t in typeof(Main).Assembly.GetTypes())
            {
                if (t.GetCustomAttributes(typeof(HarmonyPatch), true).Length == 0) continue;
                try { harmony.CreateClassProcessor(t).Patch(); }
                catch (Exception e) { Debug.LogError("[ASB] 패치 실패 " + t.Name + ": " + e.Message); }
            }
            var go = new GameObject("ASB_Charger");
            DontDestroyOnLoad(go);
            go.AddComponent<SolarCharger>();
            if (DevMode) go.AddComponent<SbDevCmd>();
            created.Add(go);
            Debug.Log("[ASB] 고급 자가발전 배터리 불러오기 완료 (아이템 #" + ItemIndex + ", 최대 " + (item != null ? item.MaxUses : 0) + ")");
        }

        public void OnModUnload()
        {
            harmony?.UnpatchAll(harmony.Id);
            if (language != null) LocalizationManager.Sources.Remove(language);
            ItemManager.GetAllItems().RemoveAll(x => x != null && (x.UniqueIndex == ItemIndex || x.UniqueIndex == InfIndex || x.UniqueIndex == EnergyIndex));
            foreach (var o in created) if (o) Destroy(o);
            created.Clear(); batteries.Clear();
            item = null; baseBattery = null; infItem = null; energyItem = null;
        }

        public static bool IsKorean
        {
            get { try { var c = LocalizationManager.CurrentLanguageCode; return !string.IsNullOrEmpty(c) && c.StartsWith("ko", StringComparison.OrdinalIgnoreCase); } catch { return false; } }
        }
        public static string Lang(string ko, string en) { return IsKorean ? ko : en; }

        void SetupLanguage()
        {
            var langs = new List<LanguageData>();
            if (LocalizationManager.Sources.Count > 0 && LocalizationManager.Sources[0].mLanguages != null)
                foreach (var l in LocalizationManager.Sources[0].mLanguages) langs.Add(new LanguageData() { Code = l.Code, Name = l.Name });
            if (langs.Count == 0) langs.Add(new LanguageData() { Code = "en", Name = "English" });
            language = new LanguageSourceData() { mDictionary = new Dictionary<string, TermData>(), mLanguages = langs };
            LocalizationManager.Sources.Add(language);
        }

        static void SetName(Item_Base it, string ko, string en, string descKo, string descEn)
        {
            it.settings_Inventory.LocalizationTerm = "Item/" + it.UniqueName;
            it.settings_Inventory.DisplayName = Lang(ko, en);
            it.settings_Inventory.Description = Lang(descKo, descEn);
            language.mDictionary[it.settings_Inventory.LocalizationTerm] = new TermData()
            {
                Term = it.settings_Inventory.LocalizationTerm,
                Languages = language.mLanguages.Select(l => l.Code != null && l.Code.StartsWith("ko", StringComparison.OrdinalIgnoreCase) ? ko + "@" + descKo : en + "@" + descEn).ToArray()
            };
        }

        static Item_Base CloneItem(Item_Base source, int uniqueIndex, string uniqueName)
        {
            var clash = ItemManager.GetItemByIndex(uniqueIndex);
            if (clash != null && clash.UniqueName != uniqueName) Debug.LogWarning("[ASB] 아이템 번호가 다른 모드와 겹침 #" + uniqueIndex + ": " + clash.UniqueName);
            var it = ScriptableObject.CreateInstance<Item_Base>();
            it.Initialize(uniqueIndex, uniqueName, source.MaxUses);
            it.name = uniqueName;
            var grad = source.BarGradient;
            if (grad == null)
            {
                grad = new Gradient();
                grad.SetKeys(new[] { new GradientColorKey(new Color(0.85f, 0.25f, 0.2f), 0f), new GradientColorKey(new Color(0.55f, 0.8f, 0.3f), 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            }
            Traverse.Create(it).Field("barGradient").SetValue(grad);
            it.settings_buildable = source.settings_buildable.Clone();
            it.settings_consumeable = source.settings_consumeable.Clone();
            it.settings_cookable = source.settings_cookable.Clone();
            it.settings_equipment = source.settings_equipment.Clone();
            it.settings_Inventory = source.settings_Inventory.Clone();
            it.settings_recipe = source.settings_recipe.Clone();
            it.settings_usable = source.settings_usable.Clone();
            created.Add(it);
            return it;
        }

        void CreateItem()
        {
            baseBattery = ItemManager.GetItemByName("Battery_Advanced");
            if (baseBattery == null) { Debug.LogError("[ASB] Battery_Advanced 없음"); return; }
            item = CloneItem(baseBattery, ItemIndex, ItemName);
            SetName(item, "태양광 배터리", "Solar Battery",
                "태양광 판이 달린 배터리예요. 기계에 꽂아 두면 비가 오지 않는 낮 동안 스스로 충전돼요. 낮 한 번 충전이면 기계를 켜 둔 채로 밤까지 쓸 수 있어요. 지붕 아래에서도 충전돼요.",
                "A battery with a solar panel. While installed in a machine it charges itself during the day when it isn't raining. One day of charging keeps a running machine powered through the night. Works under a roof too.");
            var ic = MakeIcon(baseBattery.settings_Inventory.Sprite); if (ic != null) item.settings_Inventory.Sprite = ic;
            var r = Traverse.Create(item.settings_recipe);
            r.Field("amountToCraft").SetValue(1);
            r.Field("learnedFromBeginning").SetValue(true);
            var costs = new List<CostMultiple>();
            foreach (var c in new[] { "Battery_Advanced:1", "Glass:2", "CopperIngot:2", "CircuitBoard:1" })
            {
                var ci = ItemManager.GetItemByName(c.Split(':')[0]);
                if (ci == null) { Debug.LogWarning("[ASB] 재료 없음: " + c); continue; }
                costs.Add(new CostMultiple(new[] { ci }, int.Parse(c.Split(':')[1])));
            }
            item.settings_recipe.NewCost = costs.ToArray();
            RAPI.RegisterItem(item);
            try { CreateEnergy(); CreateInfinite(); } catch (Exception e) { Debug.LogError("[ASB] 무한 동력 배터리·에너지원 만들기 실패: " + e); }
        }

        // 정체불명의 에너지원: 낚시로만 얻는 재료(제작 불가). 쌓이는 재료 아이템(고철)을 바탕으로 복제
        void CreateEnergy()
        {
            var src = ItemManager.GetItemByName("Scrap") ?? ItemManager.GetItemByName("Plastic");
            if (src == null) { Debug.LogError("[ASB] 에너지원 바탕 아이템 없음"); return; }
            energyItem = CloneItem(src, EnergyIndex, EnergyName);
            SetName(energyItem, "정체불명의 에너지원", "Mysterious Energy Source",
                "낚시를 하다 아주 드물게 걸려 올라오는, 정체를 알 수 없는 에너지 덩어리예요. 무한 동력 배터리를 만드는 데 써요.",
                "A strange lump of energy that very rarely comes up while fishing. Nobody knows what it is. Used to make the Infinite Power Battery.");
            var ic = MakeOrbIcon(); if (ic != null) energyItem.settings_Inventory.Sprite = ic;
            var r = Traverse.Create(energyItem.settings_recipe);
            r.Field("learnedFromBeginning").SetValue(false);
            r.Field("craftingCategory").SetValue(CraftingCategory.Nothing);
            energyItem.settings_recipe.NewCost = new CostMultiple[0];
            RAPI.RegisterItem(energyItem);
        }

        // 무한 동력 배터리: 고급 배터리 1 + 에너지원 1. 기계에 꽂으면 닳지 않음(방장이 늘 가득 채움). 태양광 판 없음
        void CreateInfinite()
        {
            if (energyItem == null) return;
            infItem = CloneItem(baseBattery, InfIndex, InfName);
            SetName(infItem, "무한 동력 배터리", "Infinite Power Battery",
                "깊은 바다에서 낚은 정체불명의 에너지원으로 움직이는 배터리예요. 기계에 꽂아 두면 닳지 않고 항상 동력을 줘요.",
                "A battery powered by a mysterious energy source fished up from the deep sea. Installed in a machine, it never runs out.");
            var ic = MakeIcon(baseBattery.settings_Inventory.Sprite, false); if (ic != null) infItem.settings_Inventory.Sprite = ic;
            var r = Traverse.Create(infItem.settings_recipe);
            r.Field("amountToCraft").SetValue(1);
            r.Field("learnedFromBeginning").SetValue(true);
            infItem.settings_recipe.NewCost = new[] { new CostMultiple(new[] { baseBattery }, 1), new CostMultiple(new[] { energyItem }, 1) };
            RAPI.RegisterItem(infItem);
        }

        // 에너지원 아이콘(임시): 금 캡슐 사이의 청록·보라 소용돌이 구슬
        static Sprite MakeOrbIcon()
        {
            try
            {
                const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, false); var px = new Color[N * N];
                float cx = N * 0.5f, cy = N * 0.5f, R = N * 0.33f;
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float dx = x - cx, dy = y - cy, d = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = new Color(0, 0, 0, 0);
                    if (d < R + 1.5f) c = OrbColor(dx, dy, R);
                    // 금 캡슐 위·아래
                    float capW = R * 0.62f, capH = R * 0.26f, capY = R * 0.92f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float yy = (dy * s) - capY;
                        if (yy > -capH * 0.4f && yy < capH && Mathf.Abs(dx) < capW * (1f - Mathf.Max(0f, yy / capH) * 0.35f))
                        {
                            float sh = 0.55f + 0.45f * Mathf.Clamp01(1f - Mathf.Abs(dx + capW * 0.3f) / capW);
                            bool edge = Mathf.Abs(dx) > capW * (1f - Mathf.Max(0f, yy / capH) * 0.35f) - 2f || yy > capH - 2f;
                            c = edge ? new Color(0.30f, 0.20f, 0.06f, 1f) : new Color(0.98f * sh, 0.78f * sh, 0.32f * sh, 1f);
                        }
                    }
                    px[y * N + x] = c;
                }
                t.SetPixels(px); t.Apply(); t.name = "ASB_IconEnergy"; t.wrapMode = TextureWrapMode.Clamp; created.Add(t);
                var sp = Sprite.Create(t, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f)); sp.name = "ASB_IconEnergy"; created.Add(sp); return sp;
            }
            catch (Exception e) { Debug.LogWarning("[ASB] 에너지원 아이콘 실패: " + e.Message); return null; }
        }
        // 구슬 한 점의 색: 가운데 밝고, 바깥 보라, 각도·거리로 소용돌이 줄무늬, 어두운 테두리
        public static Color OrbColor(float dx, float dy, float R)
        {
            float d = Mathf.Sqrt(dx * dx + dy * dy); if (d > R + 1.5f) return new Color(0, 0, 0, 0);
            if (d > R - 1.5f) return new Color(0.10f, 0.12f, 0.22f, 1f);
            float q = d / R, ang = Mathf.Atan2(dy, dx);
            float swirl = 0.5f + 0.5f * Mathf.Sin(ang * 2f + q * 9f);
            var cyan = new Color(0.30f, 0.90f, 1.00f); var vio = new Color(0.62f, 0.42f, 1.00f); var deep = new Color(0.08f, 0.16f, 0.40f);
            var c = Color.Lerp(cyan, vio, Mathf.Clamp01(q * 0.9f + (swirl - 0.5f) * 0.6f));
            c = Color.Lerp(c, deep, Mathf.Clamp01((q - 0.55f) * 1.6f) * (1f - swirl * 0.7f));
            c = Color.Lerp(c, Color.white, Mathf.Clamp01(1f - q * 2.6f) * 0.9f);
            float hl = Mathf.Clamp01(1f - new Vector2(dx + R * 0.38f, dy - R * 0.40f).magnitude / (R * 0.22f));
            c = Color.Lerp(c, Color.white, hl * 0.8f); c.a = 1f; return c;
        }

        // ---------------- 아이콘: 원래 고급 배터리 아이콘에 작은 태양광 판을 코드로 그려 얹음 ----------------
        public static Texture2D iconTex;
        static Sprite MakeIcon(Sprite sp, bool panel = true)
        {
            try
            {
                if (sp == null) return null;
                var rc = sp.textureRect; var src = sp.texture;
                var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(src, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
                int w = (int)rc.width, h = (int)rc.height;
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.ReadPixels(new Rect(rc.x, rc.y, w, h), 0, 0); t.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                var px = t.GetPixels();
                // 그림 속 배터리 윗부분(불투명한 맨 위 줄)을 찾아 그 위에 판을 그림
                int top = -1, minX = w, maxX = -1;
                for (int y = h - 1; y >= 0 && top < 0; y--) for (int x = 0; x < w; x++) if (px[y * w + x].a > 0.5f) { top = y; break; }
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 0.5f) { if (x < minX) minX = x; if (x > maxX) maxX = x; }
                if (top < 0 || maxX < 0) return null;
                if (IconSkin) RecolorIcon(px, w, h);
                // 판: 아이콘 오른쪽 위 모서리에 비스듬한 평행사변형(남색 셀 + 은색 테두리 + 진한 외곽선)
                if (!panel)
                {
                    float ocx = (minX + maxX) * 0.5f, ocy = h * 0.46f, oR = (maxX - minX) * 0.19f;
                    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        var oc = OrbColor(x - ocx, y - ocy, oR); if (oc.a <= 0f) continue;
                        float ring = new Vector2(x - ocx, y - ocy).magnitude;
                        if (ring > oR - 3.5f && ring <= oR - 1.5f) oc = new Color(0.85f, 0.68f, 0.28f, 1f);
                        px[y * w + x] = oc;
                    }
                    t.SetPixels(px); t.Apply(); t.name = "ASB_IconInf"; t.wrapMode = TextureWrapMode.Clamp; created.Add(t);
                    var s2 = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f)); s2.name = "ASB_IconInf"; created.Add(s2);
                    return s2;
                }
                float pw = (maxX - minX) * IconPanelW, ph = pw * 0.5f, skew = ph * 0.55f;
                float cx = maxX - pw * 0.5f - skew * 0.5f + IconPanelDX * w, cy = h * IconPanelY;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float v = (y - (cy - ph * 0.5f)) / ph; if (v < -0.08f || v > 1.08f) continue;
                        float u = (x - (cx - pw * 0.5f) - (v * skew)) / pw; if (u < -0.06f || u > 1.06f) continue;
                        Color c;
                        bool outline = u < -0.02f || u > 1.02f || v < -0.04f || v > 1.04f;
                        bool frame = u < 0.05f || u > 0.95f || v < 0.09f || v > 0.91f;
                        bool led = !outline && !frame && (u < 0.10f || u > 0.90f || v < 0.17f || v > 0.83f);
                        if (outline) c = new Color(0.06f, 0.07f, 0.09f, 1f);
                        else if (frame) c = new Color(0.22f, 0.24f, 0.27f, 1f);
                        else if (led) c = new Color(0.40f, 0.78f, 1.00f, 1f);
                        else
                        {
                            float gu = (u - 0.10f) / 0.8f * 4f, gv = (v - 0.17f) / 0.66f * 2f;
                            bool line = Mathf.Abs(gu - Mathf.Round(gu)) < 0.07f || Mathf.Abs(gv - Mathf.Round(gv)) < 0.08f;
                            float shine = Mathf.Clamp01(1f - Mathf.Abs((u + v * 0.6f) - 0.55f) * 4f) * 0.5f;
                            c = line ? new Color(0.45f, 0.50f, 0.56f, 1f) : Color.Lerp(new Color(0.03f, 0.04f, 0.07f, 1f), new Color(0.12f, 0.22f, 0.38f, 1f), shine);
                        }
                        px[y * w + x] = c;
                    }
                t.SetPixels(px); t.Apply(); t.name = "ASB_Icon"; t.wrapMode = TextureWrapMode.Clamp; created.Add(t); iconTex = t;
                var s = Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f)); s.name = "ASB_Icon"; created.Add(s);
                return s;
            }
            catch (Exception e) { Debug.LogWarning("[ASB] 아이콘 실패: " + e.Message); return null; }
        }
        public static float IconPanelW = 0.62f, IconPanelY = 0.80f, IconPanelDX = 0f;
        // iconC: 원래 아이콘의 선·그늘은 그대로 두고 색만 포탈 스킨(흰 세라믹·흑연·파란 빛)으로 바꿈 + 번개 자리에 전원 기호
        public static bool IconSkin = true;
        static void RecolorIcon(Color[] px, int w, int h)
        {
            var cl = new int[px.Length]; float lx = 0, ly = 0; int ln = 0;
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i]; if (c.a < 0.05f) continue;
                float H, Sa, V; Color.RGBToHSV(c, out H, out Sa, out V); float hue = H * 360f;
                int k;
                if (c.a < 0.7f) k = 9;
                else if (V < 0.16f) k = 7;
                else if (Sa > 0.45f && hue >= 38f && hue < 62f && V > 0.55f) { k = 6; lx += i % w; ly += i / w; ln++; }
                else if ((hue < 45f || hue > 330f) && Sa > 0.2f) k = (V > 0.6f && hue >= 22f && hue < 45f) ? 3 : 1;
                else if (hue >= 150f && hue < 230f) k = (Sa < 0.25f && V > 0.6f) ? 5 : (V >= 0.42f ? 4 : 2);
                else if (Sa < 0.2f && V > 0.6f) k = 5;
                else k = 8;
                cl[i] = k;
            }
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i]; int k = cl[i]; if (k == 0) continue;
                float H, Sa, V; Color.RGBToHSV(c, out H, out Sa, out V); float g;
                switch (k)
                {
                    case 1: case 4: g = Mathf.Min(0.97f, SkinWhite * (0.62f + 0.55f * V)); px[i] = new Color(g, g * 0.995f, g * 0.975f, c.a); break;
                    case 6: g = SkinWhite * 0.98f; px[i] = new Color(g, g * 0.995f, g * 0.975f, c.a); break;
                    case 2: g = 0.05f + 0.22f * V; px[i] = new Color(g, g, g * 1.08f, c.a); break;
                    case 3: g = 0.06f + 0.18f * V; px[i] = new Color(g, g, g * 1.1f, c.a); break;
                    case 5: g = 0.55f + 0.4f * V; px[i] = new Color(g, g, g * 1.02f, c.a); break;
                    case 7: px[i] = new Color(V, V, V * 1.05f, c.a); break;
                    case 9: g = Mathf.Min(V, 0.25f); px[i] = new Color(g, g, g * 1.05f, c.a); break;
                    default: g = c.grayscale; px[i] = new Color(g, g, g, c.a); break;
                }
            }
            // 옛 번개 그림 둘레(테두리 선 포함)는 흰 면으로 덮음
            float lcx = ln > 0 ? lx / ln : -999f, lcy = ln > 0 ? ly / ln : -999f, LR = Mathf.Sqrt(Mathf.Max(ln, 1) / Mathf.PI) * 1.05f;
            if (ln > 10)
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x; if (cl[i] == 0) continue; float dx = x - lcx, dy = y - lcy;
                        if (dx * dx + dy * dy < LR * LR * 1.9f * 1.9f && cl[i] != 1 && cl[i] != 9) { float g0 = SkinWhite * 0.98f; px[i] = new Color(g0, g0 * 0.995f, g0 * 0.975f, px[i].a); cl[i] = 6; }
                    }
            // 띠 바로 아래 파란 빛 줄(3px)
            var glow = new Color(0.45f, 0.80f, 1f, 1f);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int i = y * w + x; int k = cl[i]; if (k != 2 && k != 3 && k != 7) continue;
                    { float ddx = x - lcx, ddy = y - lcy; if (ddx * ddx + ddy * ddy < LR * LR * 4.4f) continue; }
                    bool near = false; for (int d = 1; d <= 3 && !near; d++) if (y + d < h) { int kk = cl[(y + d) * w + x]; if (kk == 1 || kk == 6) near = true; }
                    if (near) px[i] = glow;
                }
            // 번개 자리에 전원 기호(고리 + 위쪽 막대)
            if (ln > 10)
            {
                float cx = lx / ln, cy = ly / ln, R = Mathf.Sqrt(ln / Mathf.PI) * 1.05f, th = Mathf.Max(1.6f, R * 0.17f);
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    {
                        float dx = x - cx, dy = y - cy, r = Mathf.Sqrt(dx * dx + dy * dy);
                        float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg; // 0 = 위
                        bool ring = Mathf.Abs(r - R * 0.72f) < th * 0.5f && Mathf.Abs(ang) > 38f;
                        bool bar = Mathf.Abs(dx) < th * 0.5f && dy > -R * 0.1f && dy < R * 0.95f;
                        if (ring || bar) { var o = px[y * w + x]; if (o.a > 0.05f) px[y * w + x] = glow; }
                    }
            }
        }

        // ---------------- 태양광 판 모델 ----------------
        public static float PanelInset = 0.9f, PanelThick = 0.008f, PanelLift = 0.014f; // 판C: 얇은 판을 받침 기둥 2개 위에(최첨단 느낌)
        // 판C(최첨단): 검은 단결정 셀(남색 빛 살짝) + 가는 은색 선 + 건메탈 테두리 + 안쪽 테두리 청록 LED 선(빛남)
        static Material panelMat; public static Texture2D panelEmis;
        public static Color LedCharge = new Color(0.12f, 0.55f, 1.0f), LedFull = new Color(0.25f, 1.0f, 0.45f);
        static Material PanelMat()
        {
            if (panelMat != null) return panelMat;
            const int S = 512; var t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "ASB_PanelTex" };
            var e = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "ASB_PanelEmis" };
            var px = new Color[S * S]; var ex = new Color[S * S];
            const float F = 0.045f, L0 = 0.050f, L1 = 0.062f, C0 = 0.068f; // 테두리, LED 선, 셀 시작
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (S - 1f), v = y / (S - 1f);
                    float d = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)); // 가장자리까지 거리
                    Color c = Color.black, em = Color.black;
                    if (u < 0.012f && v < 0.012f) c = new Color(0.07f, 0.075f, 0.085f); // 옆면용
                    else if (d < F) { float k = 0.13f + 0.05f * (d / F); c = new Color(k, k * 1.03f, k * 1.1f); } // 건메탈 테두리
                    else if (d < L0) c = new Color(0.05f, 0.06f, 0.07f);
                    else if (d < L1) { c = new Color(0.10f, 0.55f, 0.70f); em = Color.white; } // LED 선
                    else if (d < C0) c = new Color(0.04f, 0.045f, 0.05f);
                    else
                    {
                        float cu = (u - C0) / (1f - 2f * C0) * 8f, cv = (v - C0) / (1f - 2f * C0) * 5f;
                        float fu = cu - Mathf.Floor(cu), fv = cv - Mathf.Floor(cv);
                        bool gap = fu < 0.035f || fu > 0.965f || fv < 0.05f || fv > 0.95f;
                        bool bus = Mathf.Abs(fu - 0.33f) < 0.012f || Mathf.Abs(fu - 0.67f) < 0.012f; // 은색 버스바
                        bool cut = (fu < 0.08f || fu > 0.92f) && (fv < 0.12f || fv > 0.88f); // 셀 모서리 깎임(단결정)
                        float sheen = 0.5f + 0.5f * Mathf.Sin((u * 1.3f + v * 0.7f) * 9f);
                        if (gap || cut) c = new Color(0.16f, 0.17f, 0.19f);
                        else if (bus) c = new Color(0.55f, 0.58f, 0.62f);
                        else c = Color.Lerp(new Color(0.015f, 0.02f, 0.035f), new Color(0.04f, 0.07f, 0.14f), sheen * 0.6f);
                    }
                    px[y * S + x] = c; ex[y * S + x] = em;
                }
            t.SetPixels(px); t.Apply(true); e.SetPixels(ex); e.Apply(true); created.Add(t); created.Add(e); panelEmis = e;
            var m = new Material(Shader.Find("Standard")) { name = "ASB_PanelMat", mainTexture = t, color = Color.white };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.93f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.45f);
            m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", e); m.SetColor("_EmissionColor", LedCharge * 0.6f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            created.Add(m); panelMat = m; return m;
        }
        static Material postMat;
        static Material PostMat()
        {
            if (postMat != null) return postMat;
            var m = new Material(Shader.Find("Standard")) { name = "ASB_PostMat", color = new Color(0.08f, 0.085f, 0.095f) };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.7f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.8f);
            created.Add(m); postMat = m; return m;
        }

        static Mesh panelMesh;
        static Mesh PanelMesh()
        {
            if (panelMesh != null) return panelMesh;
            // 1x1x1 상자(가운데 원점). 윗면에만 그림 UV 전체, 옆면은 테두리 색이 나오게 UV 구석
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var m = Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(go);
            var vs = m.vertices; var ns = m.normals; var uv = m.uv;
            for (int i = 0; i < vs.Length; i++)
            {
                if (ns[i].y > 0.5f) uv[i] = new Vector2(vs[i].x + 0.5f, vs[i].z + 0.5f);
                else uv[i] = new Vector2(0.005f, 0.005f);
            }
            m.uv = uv; m.name = "ASB_PanelMesh"; created.Add(m); panelMesh = m; return m;
        }

        // 배터리 모델 위에 판을 얹음. up = 모델 기준 위쪽 축(로컬)
        public static GameObject AddPanel(GameObject model, Vector3 upLocal)
        {
            if (model == null) return null;
            var old = model.transform.Find("ASB_Panel"); if (old != null) Object.DestroyImmediate(old.gameObject);
            // 모델 로컬 좌표로 모든 메시의 범위를 잼
            var w2l = model.transform.worldToLocalMatrix; bool any = false; var b = new Bounds();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.name == "ASB_Panel" || mf.name == "ASB_Post") continue;
                var mb = mf.sharedMesh.bounds; var m = w2l * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            foreach (var sk in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (sk.sharedMesh == null) continue; var mb = sk.sharedMesh.bounds; var m = w2l * sk.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++) { var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
            }
            if (!any) return null;
            lastBounds = b;
            // 위 축을 가장 가까운 로컬 축으로
            var au = new Vector3(Mathf.Abs(upLocal.x), Mathf.Abs(upLocal.y), Mathf.Abs(upLocal.z));
            Vector3 axis = au.x >= au.y && au.x >= au.z ? new Vector3(Mathf.Sign(upLocal.x), 0, 0) : au.y >= au.z ? new Vector3(0, Mathf.Sign(upLocal.y), 0) : new Vector3(0, 0, Mathf.Sign(upLocal.z));
            float hExt = Vector3.Dot(b.extents, new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z)));
            var g = new GameObject("ASB_Panel");
            g.transform.SetParent(model.transform, false);
            g.layer = model.layer;
            g.transform.localPosition = b.center + axis * (hExt + PanelLift + PanelThick * 0.5f);
            g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
            // 판 크기: 위 축을 뺀 두 축의 크기 * PanelInset (발판 크기를 넘지 않게)
            var sz = b.size; Vector3 local;
            if (Mathf.Abs(axis.y) > 0.5f) local = new Vector3(sz.x, 0, sz.z);
            else if (Mathf.Abs(axis.x) > 0.5f) local = new Vector3(sz.y, 0, sz.z);
            else local = new Vector3(sz.x, 0, sz.y);
            g.transform.localScale = new Vector3(local.x * PanelInset, PanelThick, local.z * PanelInset);
            g.AddComponent<MeshFilter>().sharedMesh = PanelMesh();
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = PanelMat();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // 받침 기둥 2개: 배터리 윗면에서 판 아래까지(판의 긴 쪽으로 ±28%)
            if (PanelLift > 0.002f)
            {
                var top = b.center + axis * hExt; bool xLong = local.x >= local.z;
                Vector3 side = Quaternion.FromToRotation(Vector3.up, axis) * (xLong ? Vector3.right : Vector3.forward);
                float span = (xLong ? local.x : local.z) * PanelInset * 0.28f, post = Mathf.Min(local.x, local.z) * 0.06f;
                for (int s = -1; s <= 1; s += 2)
                {
                    var pg = new GameObject("ASB_Post"); pg.transform.SetParent(g.transform.parent, false); pg.layer = model.layer;
                    pg.transform.localPosition = top + side * (span * s) + axis * (PanelLift * 0.5f);
                    pg.transform.localRotation = Quaternion.FromToRotation(Vector3.up, axis);
                    pg.transform.localScale = new Vector3(post, PanelLift + 0.002f, post * 2.2f);
                    pg.AddComponent<MeshFilter>().sharedMesh = PanelMesh();
                    var pr = pg.AddComponent<MeshRenderer>(); pr.sharedMaterial = PostMat(); pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    pg.transform.SetParent(g.transform, true);
                }
            }
            g.AddComponent<AsbPanelGlow>().Init(mr);
            return g;
        }
        // ---------------- 포탈 스킨(시안 A): 원래 배터리 그림을 읽어 흰 세라믹·흑연 검정·파란 빛으로 다시 칠함 ----------------
        // 원래 그림 구역(1024 기준, 위에서부터): 띠 x112~256(세로로 길게 = 몸통을 한 바퀴 두름), 앞 문양 중심 (193,578), 코일 x256~660 y640~835, 전선 y355~405
        public static int SkinDebug = 0; public static bool SkinOn = true; public static float SkinWhite = 0.82f, SkinSmooth = 0.78f, SkinGlow = 1.6f, SkinBump = 0f; public static float TopGlowOff = 34f;
        public static float EmblemGapDeg = -90f;
        public static Color PortalBlue = new Color(0.10f, 0.55f, 1.00f);
        static Material skinMat; static Material skinSrc; static Material skinOrig;
        static Texture2D ReadTex(Texture tx)
        {
            var rt = RenderTexture.GetTemporary(tx.width, tx.height, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(tx, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(tx.width, tx.height, TextureFormat.RGBA32, false); t.ReadPixels(new Rect(0, 0, tx.width, tx.height), 0, 0); t.Apply();
            RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); return t;
        }
        public static void ResetSkin() { skinMat = null; skinSrc = null; }
        public static Material SkinMat(Material orig)
        {
            if (skinOrig == null) skinOrig = orig;
            if (skinMat != null && skinSrc == orig) return skinMat;
            var src = orig.mainTexture; if (src == null) return null;
            var rd = ReadTex(src); int w = rd.width, h = rd.height; var px = rd.GetPixels(); Object.Destroy(rd);
            var al = new Color[px.Length]; var mg = new Color[px.Length]; var em = new Color[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                var o = px[i]; int x = i % w, yTop = (h - 1) - i / w; float sx = x * 1024f / w, sy = yTop * 1024f / h;
                float H, Sa, V; Color.RGBToHSV(o, out H, out Sa, out V); float hue = H * 360f;
                float lum = o.r * 0.3f + o.g * 0.59f + o.b * 0.11f;
                Color a; Color m; Color e = Color.black;
                // skinB: 구역별 평평한 색(원래 얼룩·녹 무늬는 쓰지 않고, 밝기는 아주 약한 그늘로만)
                float ao = Mathf.Clamp01(lum / 0.65f);
                // 마감B: 어두운 구멍 판정을 부드럽게(0.12~0.30 사이를 섞음) 해서 들쭉날쭉한 경계 없앰
                float hk = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.30f, 0.12f, V));
                bool hole = hk > 0.5f;
                bool tray = sx < 110f;
                bool plate = sx >= 15f && sx < 70f && ((sy >= 269f && sy < 400f) || (sy >= 767f && sy < 901f));
                bool knobs = sx >= 540f && sx < 960f && sy >= 255f && sy < 352f && Sa < 0.35f;
                bool clip = false;
                bool strapZone = sx >= 255f && sx < 835f && sy >= 415f && sy < 640f;
                bool buckle = (sx >= 760f && sx < 945f && sy >= 100f && sy < 300f) || (sx >= 760f && sx < 945f && sy >= 348f && sy < 418f);
                bool lipCol = sx >= 945f;
                bool band = sx >= 112f && sx < 256f && sy >= 250f;
                bool coreFace = sx >= 250f && sx < 945f && sy >= 850f;
                bool coil = sx >= 256f && sx < 700f && sy >= 640f && sy < 850f;
                bool lid = sx >= 690f && sx < 950f && sy >= 640f && sy < 850f;
                bool cable = Sa > 0.35f && ((hue >= 300f || hue < 12f) || (hue >= 35f && hue < 65f)) && sy >= 255f && sy < 420f && sx >= 256f;
                bool strap = Sa > 0.18f && hue >= 90f && hue < 200f;
                Color white = new Color(SkinWhite, SkinWhite * 0.995f, SkinWhite * 0.975f);
                Color graph = new Color(0.075f, 0.078f, 0.085f);
                Color wm = new Color(0, 0, 0, SkinSmooth), gm = new Color(0.4f, 0, 0, 0.5f);
                Color strapC = new Color(0.10f, 0.105f, 0.115f);
                if (strapZone) { a = Color.Lerp(strapC, strapC * 0.7f, hk); m = new Color(0.1f, 0, 0, 0.35f); }
                else if (buckle) { a = Color.Lerp(new Color(0.15f, 0.155f, 0.17f), graph * 0.6f, hk); m = new Color(0.6f, 0, 0, 0.55f); }
                else if (lipCol) { a = white; m = wm; }
                else if (plate)
                {
                    // 받침 판: 매끈한 건메탈 판 + 위아래 은색 볼트 2개
                    float y0 = sy < 600f ? 271f : 769f, y1 = sy < 600f ? 397f : 898f;
                    float dB = Mathf.Min(new Vector2(sx - 42f, sy - (y0 + 16f)).magnitude, new Vector2(sx - 42f, sy - (y1 - 16f)).magnitude);
                    bool edge = sx < 19f || sx >= 66f || sy < y0 + 2f || sy > y1 - 2f;
                    if (dB < 7f) { a = new Color(0.62f, 0.64f, 0.67f); m = new Color(0.9f, 0, 0, 0.75f); }
                    else if (edge) { a = graph * 0.6f; m = gm; }
                    else { a = new Color(0.13f, 0.135f, 0.145f); m = new Color(0.7f, 0, 0, 0.62f); }
                }
                else if (tray) { a = Color.Lerp(white, graph * 0.8f, hk); m = Color.Lerp(wm, new Color(0.5f, 0, 0, 0.55f), hk); }
                else if (band) { a = white; m = wm; }
                else if (sy >= 120f && sy < 250f && sx >= 85f && sx < 760f && !strap) { float k = 0.22f + 0.08f * ao; a = new Color(k, k, k * 1.04f); m = new Color(0.75f, 0, 0, 0.7f); }
                else if (coreFace) { a = Color.Lerp(graph, graph * 0.55f, hk); m = new Color(0.25f, 0, 0, 0.42f); }
                else if (coil) { float k = 0.045f + 0.07f * ao; a = new Color(k, k, k * 1.08f); m = new Color(0.55f, 0, 0, 0.5f); }
                else if (lid) { a = Color.Lerp(white, graph, hk); m = Color.Lerp(wm, new Color(0.3f, 0, 0, 0.5f), hk); }
                else if (knobs) { a = new Color(0.80f, 0.81f, 0.83f) * (0.9f + 0.1f * ao); m = new Color(0.55f, 0, 0, 0.72f); }
                else if (clip) { a = strapC; m = new Color(0.35f, 0, 0, 0.5f); }
                else if (cable) { a = new Color(0.035f, 0.035f, 0.04f); m = new Color(0f, 0, 0, 0.55f); }
                else if (strap) { a = strapC * (0.9f + 0.1f * ao); m = new Color(0.1f, 0, 0, 0.35f); }
                else if (sx >= 820f && sy < 270f) { float k = 0.78f + 0.12f * ao; a = Color.Lerp(new Color(k, k, k), graph, hk); m = new Color(0.9f, 0, 0, 0.75f); }
                else { a = Color.Lerp(white, graph * 0.7f, hk); m = Color.Lerp(wm, gm, hk); }
                if (SkinDebug == 5 || SkinDebug == 6)
                {
                    var pal6 = new[] { Color.red, new Color(1f, 0.5f, 0f), Color.yellow, Color.green, Color.cyan, Color.blue, Color.magenta, Color.white };
                    int b6 = Mathf.Clamp((int)((SkinDebug == 5 ? sx : sy) / 64f), 0, 15);
                    a = pal6[b6 % 8] * (b6 < 8 ? 1f : 0.4f); a.a = 1f; m = new Color(0, 0, 0, 0.1f); e = Color.black;
                }
                if (SkinDebug == 4)
                {
                    // 확인용: 오른쪽 기둥(sx>=945)을 세로 128칸마다 색, 고리 후보 빨강
                    var pal4 = new[] { Color.red, new Color(1f, 0.5f, 0f), Color.yellow, Color.green, Color.cyan, Color.blue, Color.magenta, Color.white };
                    if (sx >= 860f && sy >= 100f && sy < 300f) { int cx5 = (int)((sx - 860f) / 41f), cy5 = (int)((sy - 100f) / 50f); a = pal4[(cx5 + cy5 * 2) % 8]; e = Color.black; }
                    if (plate) a = Color.magenta;
                    if (knobs) a = Color.yellow;
                }
                // 띠 위아래 파란 빛 줄 + 앞면(번개 그림 자리) 문양 하나: 전원 기호
                if (band && sy < 1020f)
                {
                    float dEdge = Mathf.Min(sx - 112f, 256f - sx);
                    // 위쪽 빛 줄: 검은 테두리 밑에 가려지지 않게 테두리 아래로 내림(시안처럼 위아래 두 줄)
                    float dTop = sx - 112f - TopGlowOff;
                    if (dTop >= 0f && dTop < 6f) { a = new Color(0.55f, 0.8f, 1f); e = Color.white; m = new Color(0, 0, 0, 0.9f); }
                    else if (dTop >= 6f && dTop < 9f) { a = graph; m = new Color(0.3f, 0, 0, 0.6f); }
                    else if (dEdge < 6f) { a = new Color(0.55f, 0.8f, 1f); e = Color.white; m = new Color(0, 0, 0, 0.9f); }
                    else if (dEdge < 9f) { a = graph; m = new Color(0.3f, 0, 0, 0.6f); }
                    float dx = sx - 190f, dy = sy - 577f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r < 36f) { a = Color.Lerp(a, new Color(0.88f, 0.89f, 0.9f), 0f); }
                    float ang = Mathf.Atan2(dx, -dy) * Mathf.Rad2Deg; // 0 = 바깥쪽(가장자리 x 112 방향이 위라고 보고 아래 보정)
                    bool ring = Mathf.Abs(r - 24f) < 4f && Mathf.Abs(Mathf.DeltaAngle(ang, EmblemGapDeg)) > 32f;
                    var ax = new Vector2(Mathf.Sin(EmblemGapDeg * Mathf.Deg2Rad), -Mathf.Cos(EmblemGapDeg * Mathf.Deg2Rad));
                    float along = dx * ax.x + dy * ax.y, perp = Mathf.Abs(dx * ax.y - dy * ax.x);
                    bool bar = perp < 4f && along > 4f && along < 31f;
                    if (ring || bar) { a = new Color(0.55f, 0.8f, 1f); e = Color.white; m = new Color(0, 0, 0, 0.9f); }
                }
                if (SkinDebug > 0 && SkinDebug < 4)
                {
                    // 구역 찾기: 1 = 가로 128칸마다 색, 2 = 세로 128칸마다 색, 3 = 64칸 격자 체크
                    var pal = new[] { Color.red, new Color(1f, 0.5f, 0f), Color.yellow, Color.green, Color.cyan, Color.blue, Color.magenta, Color.white };
                    int cell = SkinDebug == 1 ? Mathf.Clamp((int)(sx / 128), 0, 7) : SkinDebug == 2 ? Mathf.Clamp((int)(sy / 128), 0, 7) : ((((int)(sx / 64)) + ((int)(sy / 64))) & 1) * 7;
                    a = pal[cell] * (0.6f + 0.4f * lum); m = new Color(0, 0, 0, 0.2f); e = Color.black;
                }
                a.a = 1f; al[i] = a; mg[i] = m; em[i] = e;
            }
            if (SkinDebug == 0)
            {
                var sm = new bool[px.Length];
                for (int i = 0; i < px.Length; i++) { float H2, S2, V2; Color.RGBToHSV(px[i], out H2, out S2, out V2); float hu = H2 * 360f; sm[i] = S2 > 0.18f && hu >= 90f && hu < 200f && (i % w) >= 112 * w / 1024; }
                int R = Mathf.Max(2, 6 * w / 1024);
                var grow = new bool[px.Length];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; if (!sm[i]) continue; for (int d = -R; d <= R; d++) { if (y + d >= 0 && y + d < h) grow[(y + d) * w + x] = true; if (x + d >= 0 && x + d < w) grow[y * w + x + d] = true; } }
                var strapC = new Color(0.10f, 0.105f, 0.115f, 1f);
                for (int i = 0; i < px.Length; i++) if (grow[i] && !sm[i] && al[i].grayscale > 0.5f) { al[i] = strapC; mg[i] = new Color(0.1f, 0, 0, 0.35f); em[i] = Color.black; }
            }
            var ta = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "ASB_SkinAlbedo" }; ta.SetPixels(al); ta.Apply(true); created.Add(ta);
            var tm = new Texture2D(w, h, TextureFormat.RGBA32, true, true) { name = "ASB_SkinMetal" }; tm.SetPixels(mg); tm.Apply(true); created.Add(tm);
            var te = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "ASB_SkinEmis" }; te.SetPixels(em); te.Apply(true); created.Add(te);
            var mat = new Material(orig) { name = "ASB_SkinMat" };
            mat.mainTexture = ta; mat.color = Color.white;
            mat.SetTexture("_MetallicGlossMap", tm); mat.EnableKeyword("_METALLICGLOSSMAP"); if (mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", 1f);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", SkinBump);
            mat.EnableKeyword("_EMISSION"); mat.SetTexture("_EmissionMap", te); mat.SetColor("_EmissionColor", PortalBlue * SkinGlow); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            created.Add(mat); skinMat = mat; skinSrc = orig; Debug.Log("[ASB] 포탈 스킨 만듦 " + w + "x" + h);
            return mat;
        }
        // 모델의 배터리 몸통(판·기둥 제외)에 스킨 적용
        public static void ApplySkin(GameObject model)
        {
            if (!SkinOn || model == null) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "ASB_Panel" || r.name == "ASB_Post") continue;
                var mats = r.sharedMaterials; bool ch = false;
                for (int k = 0; k < mats.Length; k++)
                {
                    var om = mats[k]; if (om == null) continue;
                    var orig = om.name == "ASB_SkinMat" ? skinOrig : om; if (orig == null) continue;
                    var nm = SkinMat(orig); if (nm != null) { mats[k] = nm; ch = true; }
                }
                if (ch) r.sharedMaterials = mats;
            }
        }
        public static Bounds lastBounds;
        public static Vector3 upAxisLocal = Vector3.up; public static bool upKnown; public static string upMeshName; public static Vector3 upMesh = Vector3.up;
        // 손 모델: 같은 메시를 찾아 그 메시의 위쪽을 모델 기준으로 바꿈
        public static bool TryHandUp(GameObject model, out Vector3 up)
        {
            up = Vector3.up; if (!upKnown) return false;
            var mf = model.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.sharedMesh != null && f.sharedMesh.name == upMeshName);
            if (mf == null) return false;
            up = model.transform.InverseTransformDirection(mf.transform.TransformDirection(upMesh)); return true;
        }
    }

    class ModLoadException : Exception { public ModLoadException(string message) : base(message) { } }

    // 손에 든 모습: 원래 고급 배터리 손 모델을 복제하고 판을 얹음
    [HarmonyPatch(typeof(Network_Player), "Start")]
    static class Patch_Held
    {
        static void Prefix(Network_Player __instance)
        {
            try
            {
                if (Main.item == null || Main.baseBattery == null) return;
                var controller = __instance.PlayerItemManager.useItemController;
                if (controller.allConnections.Any(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == Main.ItemIndex)) return;
                var src = controller.allConnections.FirstOrDefault(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == Main.baseBattery.UniqueIndex);
                if (src == null || src.obj == null) { Debug.LogWarning("[ASB] 고급 배터리 손 모델 없음"); return; }
                var obj = Object.Instantiate(src.obj, src.obj.transform.parent, false);
                obj.name = Main.ItemName; obj.SetActive(false);
                var cl = obj.AddComponent<AsbCopyLocal>(); cl.src = src.obj.transform; cl.needPanel = true;
                var extra = new List<GameObject>();
                if (src.objs != null)
                    foreach (var o in src.objs) if (o != null) { var oc = Object.Instantiate(o, o.transform.parent, false); oc.SetActive(false); oc.AddComponent<AsbCopyLocal>().src = o.transform; extra.Add(oc); }
                var conn = new ItemConnection() { inventoryItem = Main.item, name = Main.ItemName, obj = obj, objs = extra };
                controller.allConnections.Add(conn);
                var dict = Traverse.Create(controller).Field("connectionDictionary").GetValue<Dictionary<string, ItemConnection>>();
                if (dict != null && !dict.ContainsKey(Main.ItemName)) dict.Add(Main.ItemName, conn);
                if (Main.infItem != null && !controller.allConnections.Any(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == Main.InfIndex))
                {
                    var oi = Object.Instantiate(src.obj, src.obj.transform.parent, false);
                    oi.name = Main.InfName; oi.SetActive(false);
                    var cli = oi.AddComponent<AsbCopyLocal>(); cli.src = src.obj.transform; cli.needSkin = true;
                    var extraI = new List<GameObject>();
                    if (src.objs != null)
                        foreach (var o in src.objs) if (o != null) { var oc = Object.Instantiate(o, o.transform.parent, false); oc.SetActive(false); oc.AddComponent<AsbCopyLocal>().src = o.transform; extraI.Add(oc); }
                    var connI = new ItemConnection() { inventoryItem = Main.infItem, name = Main.InfName, obj = oi, objs = extraI };
                    controller.allConnections.Add(connI);
                    if (dict != null && !dict.ContainsKey(Main.InfName)) dict.Add(Main.InfName, connI);
                }
            }
            catch (Exception e) { Debug.LogWarning("[ASB] 손 모델 실패: " + e); }
        }
    }

    // LED 선: 꽂힌 배터리가 충전 중이면 청록으로 천천히 숨쉬듯, 가득 차면 초록 고정, 밤·비면 꺼짐. 손에 든 것은 낮이면 은은히
    public class AsbPanelGlow : MonoBehaviour
    {
        Renderer r; MaterialPropertyBlock mpb; Battery bat; bool searched; float phase;
        public void Init(Renderer rr) { r = rr; mpb = new MaterialPropertyBlock(); phase = Random.value * 6f; }
        void Update()
        {
            if (r == null) return;
            if (!searched) { bat = GetComponentInParent<Battery>(); searched = true; }
            Color c;
            if (bat != null)
            {
                var inst = bat.BatterySlotIsEmpty ? null : bat.GetBatteryInstance();
                bool ours = inst != null && inst.UniqueIndex == Main.ItemIndex;
                if (!ours || !SolarCharger.Charging) c = Color.black;
                else if (inst.Uses >= inst.baseItem.MaxUses) c = Main.LedFull * 1.1f;
                else c = Main.LedCharge * (0.5f + 0.9f * (0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f + phase)));
            }
            else c = SolarCharger.Charging ? Main.LedCharge * 0.55f : Color.black;
            r.GetPropertyBlock(mpb); mpb.SetColor("_EmissionColor", c); r.SetPropertyBlock(mpb);
        }
    }

    // 3인칭 동작은 원본 이름으로 원본 위치만 움직이므로, 복제본은 원본의 로컬 위치·회전·크기·층을 매 프레임 따라감
    public class AsbCopyLocal : MonoBehaviour
    {
        public Transform src; public bool needPanel, needSkin;
        void LateUpdate()
        {
            if (needSkin) { Main.ApplySkin(gameObject); needSkin = false; }
            if (needPanel) { Vector3 up; if (Main.TryHandUp(gameObject, out up)) { Main.AddPanel(gameObject, up); Main.ApplySkin(gameObject); needPanel = false; Debug.Log("[ASB] 손 모델에 판 붙임 위=" + up.ToString("F2")); } }
            if (src == null) return;
            transform.localPosition = src.localPosition; transform.localRotation = src.localRotation; transform.localScale = src.localScale;
            if (gameObject.layer != src.gameObject.layer) foreach (var t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = src.gameObject.layer;
        }
    }

    // 기계 배터리 칸: 고급 배터리를 받는 칸이면 우리 배터리도 받게 하고, 꽂혔을 때 보일 모델(판 달린 복제본)을 더함
    [HarmonyPatch(typeof(Battery), "Awake")]
    static class Patch_BatteryAwake
    {
        static void Postfix(Battery __instance)
        {
            try
            {
                if (Main.item == null || Main.baseBattery == null || __instance.itemEnabler == null) return;
                var tr = Traverse.Create(__instance.itemEnabler).Field("itemConnections");
                var conns = tr.GetValue<ItemModelConnection[]>();
                if (conns == null) return;
                if (conns.Any(c => c != null && c.item != null && c.item.UniqueIndex == Main.ItemIndex)) return;
                var adv = conns.FirstOrDefault(c => c != null && c.item != null && c.item.UniqueIndex == Main.baseBattery.UniqueIndex && c.model != null);
                if (adv == null) return;
                var m = Object.Instantiate(adv.model, adv.model.transform.parent, false);
                m.name = Main.ItemName; m.SetActive(false);
                var up = m.transform.InverseTransformDirection(Vector3.up);
                // 손 모델은 축이 달라서, 가장 큰 메시 기준 위쪽 방향을 기억해 손 모델에도 같은 면에 판을 얹음
                var big = m.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).OrderByDescending(f => f.sharedMesh.bounds.size.sqrMagnitude).FirstOrDefault();
                if (big != null && !Main.upKnown) { Main.upMeshName = big.sharedMesh.name; Main.upMesh = big.transform.InverseTransformDirection(Vector3.up); Main.upKnown = true; }
                Main.AddPanel(m, up);
                Main.ApplySkin(m);
                var nc = new ItemModelConnection() { item = Main.item, model = m };
                var list = conns.Concat(new[] { nc }).ToList();
                if (Main.infItem != null)
                {
                    var mi = Object.Instantiate(adv.model, adv.model.transform.parent, false);
                    mi.name = Main.InfName; mi.SetActive(false);
                    Main.ApplySkin(mi);
                    list.Add(new ItemModelConnection() { item = Main.infItem, model = mi });
                }
                tr.SetValue(list.ToArray());
            }
            catch (Exception e) { Debug.LogWarning("[ASB] 배터리 칸 준비 실패: " + e.Message); }
        }
    }

    // 낚시: 물고기를 끌어올릴 때(자기 낚싯대만) 0.2% 확률로 정체불명의 에너지원 2~3개. 가방이 차면 발밑에 떨굼
    [HarmonyPatch(typeof(FishingRod), "PullItemsFromSea")]
    static class Patch_FishEnergy
    {
        static void Prefix(FishingRod __instance)
        {
            try
            {
                if (Main.energyItem == null) return;
                var pn = Traverse.Create(__instance).Field("playerNetwork").GetValue<Network_Player>();
                if (pn == null || !pn.IsLocalPlayer || pn.Inventory == null) return;
                float ch = Main.ForceDrop ? 1f : Main.EnergyChance;
                if (Random.value >= ch) return;
                int n = Random.Range(2, 4);
                int left = pn.Inventory.AddItem(Main.EnergyName, n);
                if (left > 0) pn.Inventory.DropItem(Main.energyItem, left);
                Debug.Log("[ASB] 정체불명의 에너지원 " + n + "개 낚음 (남아서 떨굼 " + left + ")");
            }
            catch (Exception e) { Debug.LogWarning("[ASB] 에너지원 낚시 오류: " + e.Message); }
        }
    }

    [HarmonyPatch(typeof(Battery), "Start")]
    static class Patch_BatteryStart
    {
        static void Postfix(Battery __instance) { if (!Main.batteries.Contains(__instance)) Main.batteries.Add(__instance); }
    }

    // 방장만 충전. 풍력발전기처럼 실제로 흐른 시간만큼 채움: 지금 시각이 낮이고 비가 오지 않으면
    // 초당 (최대량 / 낮 길이(실제 초))씩. 하루 길이 설정을 따르므로 시간이 보통으로 흐르면 낮 한 번에 가득 참.
    // 시간 고정(다른 모드)으로 낮에 멈춰 있으면 계속 충전, 밤에 멈춰 있으면 충전 안 됨. 잠으로 건너뛴 시간은 세지 않음(밤이라 원래 충전 없음)
    public class SolarCharger : MonoBehaviour
    {
        readonly Dictionary<Battery, float> acc = new Dictionary<Battery, float>();
        public static bool Charging; public static float Wake = 4.5f, Dusk = 18.5f, Hour = -1f, DaySeconds; public static string Weather = "-";
        public static int Speed = 1; // 시험용 배속(개발 명령)
        public static float HourOverride = -1f; public static string WeatherOverride = null; // 시험용(개발 명령)
        static AzureSkyController cached;
        // 게임 하늘: 관리자 값이 비었거나 꺼진 것(메인 메뉴 하늘)이면 켜져 있는 하늘을 직접 찾음
        public static AzureSkyController Sky()
        {
            var s = ComponentManager<AzureSkyController>.Value;
            if (s != null && s.isActiveAndEnabled) return s;
            if (cached != null && cached.isActiveAndEnabled) return cached;
            cached = Object.FindObjectsOfType<AzureSkyController>().FirstOrDefault(x => x != null && x.isActiveAndEnabled);
            return cached;
        }
        void Update()
        {
            try
            {
                Main.batteries.RemoveAll(b => b == null);
                var sky = Sky();
                if (sky == null || Main.item == null) { Charging = false; return; }
                float h = HourOverride >= 0f ? HourOverride : sky.timeOfDay.hour; Hour = h;
                var bm = ComponentManager<BedManager>.Value;
                if (bm != null) { Wake = bm.wakeUpTime; Dusk = bm.canSleepAfterTime - 1f; }
                var wm = ComponentManager<WeatherManager>.Value;
                var wt = wm != null ? wm.GetCurrentWeatherType() : UniqueWeatherType.Default; Weather = WeatherOverride ?? wt.ToString();
                Charging = h >= Wake && h < Dusk && Weather != UniqueWeatherType.Rain.ToString();
                float dayLen = Mathf.Max(1f, Dusk - Wake);
                DaySeconds = dayLen / 24f * Mathf.Max(0.1f, sky.timeOfDay.dayCycle) * 60f;
                if (!Raft_Network.IsHost) return;
                if (Main.infItem != null)
                    foreach (var b in Main.batteries)
                    {
                        if (b == null || b.BatterySlotIsEmpty) continue;
                        var ii = b.GetBatteryInstance(); if (ii == null || ii.UniqueIndex != Main.InfIndex) continue;
                        int need = Main.infItem.MaxUses - ii.Uses; if (need > 0) b.AddBatteryUsesNetworked(need);
                    }
                if (!Charging) return;
                float per = Main.item.MaxUses / DaySeconds * Time.deltaTime * Speed;
                foreach (var b in Main.batteries)
                {
                    if (b == null || b.BatterySlotIsEmpty) continue;
                    var inst = b.GetBatteryInstance(); if (inst == null || inst.UniqueIndex != Main.ItemIndex) continue;
                    float a; acc.TryGetValue(b, out a); a += per;
                    int add = Mathf.FloorToInt(a);
                    if (add > 0)
                    {
                        a -= add; int room = Main.item.MaxUses - inst.Uses; add = Mathf.Min(add, room);
                        if (add > 0) b.AddBatteryUsesNetworked(add);
                        if (room <= 0) a = 0f;
                    }
                    acc[b] = a;
                }
            }
            catch (Exception e) { Debug.LogWarning("[ASB] 충전 오류: " + e.Message); enabled = false; }
        }
    }

    // 개발용 명령 (RMF_dev 폴더가 있는 PC에서만): RMF_dev/sb_cmd.txt -> 결과 RMF_shots/sb_done.txt
    public class SbDevCmd : MonoBehaviour
    {
        float next;
        void Update()
        {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 0.5f;
            var p = System.IO.Path.Combine(Main.DevDir, "sb_cmd.txt");
            if (!System.IO.File.Exists(p)) return;
            string[] lines; try { lines = System.IO.File.ReadAllLines(p); System.IO.File.Delete(p); } catch { return; }
            var log = new System.Text.StringBuilder();
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            foreach (var raw in lines)
            {
                var a = raw.Trim().Split(' '); if (a.Length == 0 || a[0].Length == 0) continue;
                try
                {
                    var sky = SolarCharger.Sky();
                    switch (a[0])
                    {
                        case "info":
                            log.AppendLine("ITEM2 무한=" + (Main.infItem != null ? Main.infItem.UniqueName + " #" + Main.infItem.UniqueIndex + " 이름=" + Main.infItem.settings_Inventory.DisplayName + " 재료=" + string.Join(", ", Main.infItem.settings_recipe.NewCost.Select(c => (c.items.Length > 0 && c.items[0] != null ? c.items[0].UniqueName : "?") + "x" + c.amount)) : "없음") + " 에너지원=" + (Main.energyItem != null ? Main.energyItem.UniqueName + " #" + Main.energyItem.UniqueIndex + " 이름=" + Main.energyItem.settings_Inventory.DisplayName + " 쌓임=" + Main.energyItem.settings_Inventory.StackSize : "없음") + " 확률=" + Main.EnergyChance);
                                log.AppendLine("ITEM " + (Main.item != null ? Main.item.UniqueName + " #" + Main.item.UniqueIndex + " 최대=" + Main.item.MaxUses + " 이름=" + Main.item.settings_Inventory.DisplayName : "없음"));
                            log.AppendLine("TIME 시각=" + SolarCharger.Hour.ToString("F2") + " 낮=" + SolarCharger.Wake + "~" + SolarCharger.Dusk + " 날씨=" + SolarCharger.Weather + " 충전중=" + SolarCharger.Charging + " 배속=" + SolarCharger.Speed + " 하루(분)=" + (sky != null ? sky.timeOfDay.dayCycle.ToString("F1") : "-") + " 낮(초)=" + SolarCharger.DaySeconds.ToString("F0") + " 방장=" + Raft_Network.IsHost);
                            if (Main.item != null) log.AppendLine("COST " + string.Join(", ", Main.item.settings_recipe.NewCost.Select(c => (c.items.Length > 0 && c.items[0] != null ? c.items[0].UniqueName : "?") + "x" + c.amount).ToArray()) + " 분류=" + Main.item.settings_recipe.CraftingCategory + " 처음부터=" + Main.item.settings_recipe.LearnedFromBeginning);
                            int k = 0;
                            foreach (var b in Main.batteries)
                            {
                                if (b == null) continue;
                                var conns = Traverse.Create(b.itemEnabler).Field("itemConnections").GetValue<ItemModelConnection[]>();
                                var blk = b.GetComponentInParent<Block>();
                                var inst = b.GetBatteryInstance();
                                log.AppendLine("BAT" + k + " " + (blk != null ? blk.name : b.name) + " 받는=" + (conns != null ? string.Join("/", conns.Where(c => c != null && c.item != null).Select(c => c.item.UniqueName).ToArray()) : "-") + " 꽂힘=" + (inst != null && inst.Valid ? inst.baseItem.UniqueName + " " + inst.Uses + "/" + inst.baseItem.MaxUses : "없음") + " 켜짐=" + b.On + " 위치=" + b.transform.position.ToString("F1"));
                                k++;
                            }
                            break;
                        case "sky":
                            {
                                var cv = ComponentManager<AzureSkyController>.Value;
                                foreach (var s in Resources.FindObjectsOfTypeAll<AzureSkyController>())
                                    log.AppendLine("SKY " + s.name + " 장면=" + s.gameObject.scene.name + " 켜짐=" + s.isActiveAndEnabled + " 시각=" + (s.timeOfDay != null ? s.timeOfDay.hour.ToString("F3") : "-") + " 관리자값=" + (s == cv));
                                break;
                            }
                        case "hour": SolarCharger.HourOverride = float.Parse(a[1], ci); log.AppendLine("HOUR 판정용 " + a[1] + " (-1 = 실제)"); break;
                        case "wover": SolarCharger.WeatherOverride = a[1] == "-" ? null : a[1]; log.AppendLine("WOVER " + a[1]); break;
                        case "speed": SolarCharger.Speed = int.Parse(a[1]); log.AppendLine("SPEED " + a[1]); break;
                        case "weather":
                            {
                                var wm = ComponentManager<WeatherManager>.Value;
                                var all = Resources.FindObjectsOfTypeAll<Weather>().Where(w => w != null && w.so_weather != null && w.gameObject.scene.IsValid()).ToList();
                                var want = (UniqueWeatherType)Enum.Parse(typeof(UniqueWeatherType), a[1], true);
                                var pick = all.FirstOrDefault(w => w.so_weather.uniqueWeatherType == want);
                                if (pick == null) { log.AppendLine("WEATHER 없음 " + a[1] + " (있는 것: " + string.Join(",", all.Select(w => w.name + ":" + w.so_weather.uniqueWeatherType).ToArray()) + ")"); break; }
                                Traverse.Create(wm).Method("SetWeather", new[] { typeof(Weather), typeof(bool) }).GetValue(pick, true);
                                log.AppendLine("WEATHER " + pick.name + " -> " + wm.GetCurrentWeatherType());
                                break;
                            }
                        case "putback":
                            {
                                // putback <BAT번호> <아이템이름> <남은양> : 가방에서 그 아이템(남은양 같은 것) 1개를 빼서 그 칸에 꽂음(시험 뒤 되돌리기)
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                var me = ComponentManager<Network_Player>.Value; var bi = ItemManager.GetItemByName(a[2]); int u = int.Parse(a[3]);
                                if (!b.BatterySlotIsEmpty || bi == null || me == null) { log.AppendLine("PUTBACK 불가"); break; }
                                var sl = me.Inventory.allSlots.FirstOrDefault(s => s != null && s.HasValidItemInstance() && s.itemInstance.baseItem.UniqueIndex == bi.UniqueIndex && s.itemInstance.Uses == u);
                                if (sl == null) { log.AppendLine("PUTBACK 가방에 없음"); break; }
                                sl.RemoveItem(1); bool ok = b.Insert(null, u, bi.UniqueIndex);
                                log.AppendLine("PUTBACK " + ok + " 꽂힘=" + (b.GetBatteryInstance() != null ? b.GetBatteryInstance().baseItem.UniqueName + " " + b.BatteryUses : "-"));
                                break;
                            }
                        case "insertinf":
                            {
                                // insertinf <BAT번호> <남은양> : 그 칸에 무한 동력 배터리를 꽂음
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                if (!b.BatterySlotIsEmpty) { log.AppendLine("INSERTINF 이미 꽂힘"); break; }
                                bool ok = b.Insert(null, int.Parse(a[2]), Main.InfIndex);
                                log.AppendLine("INSERTINF " + ok + " 꽂힘=" + (b.GetBatteryInstance() != null ? b.GetBatteryInstance().baseItem.UniqueName + " " + b.BatteryUses : "-") + " 모델보임=" + b.itemEnabler.IsItemActive(Main.infItem));
                                break;
                            }
                        case "fishsim":
                            {
                                // fishsim <횟수> : 자기 낚싯대로 낚시 보상 판정만 여러 번 돌려 봄(기본 확률 그대로). 결과 = 에너지원 개수 변화
                                int times = a.Length > 1 ? int.Parse(a[1]) : 1;
                                var meP = ComponentManager<Network_Player>.Value;
                                var rod = meP != null ? meP.GetComponentsInChildren<FishingRod>(true).FirstOrDefault() : null;
                                if (rod != null && Traverse.Create(rod).Field("playerNetwork").GetValue<Network_Player>() == null) Traverse.Create(rod).Field("playerNetwork").SetValue(meP);
                                if (rod == null) { log.AppendLine("FISHSIM 낚싯대 없음"); break; }
                                var me = Traverse.Create(rod).Field("playerNetwork").GetValue<Network_Player>();
                                int before = me.Inventory.GetItemCount(Main.EnergyName);
                                var pm = typeof(Main).Assembly.GetType("AdvancedSolarBattery.Patch_FishEnergy").GetMethod("Prefix", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                                for (int i = 0; i < times; i++) pm.Invoke(null, new object[] { rod });
                                log.AppendLine("FISHSIM " + times + "번 에너지원 " + before + " -> " + me.Inventory.GetItemCount(Main.EnergyName) + " 강제=" + Main.ForceDrop);
                                break;
                            }
                        case "insert":
                            {
                                // insert <BAT번호> <남은양> : 그 칸에 우리 배터리를 꽂음(방장, 손 거치지 않음)
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                if (!b.BatterySlotIsEmpty) { log.AppendLine("INSERT 이미 꽂힘"); break; }
                                bool ok = b.Insert(null, int.Parse(a[2]), Main.ItemIndex);
                                log.AppendLine("INSERT " + ok + " 꽂힘=" + (b.GetBatteryInstance() != null ? b.GetBatteryInstance().baseItem.UniqueName + " " + b.BatteryUses : "-") + " 모델보임=" + b.itemEnabler.IsItemActive(Main.item));
                                break;
                            }
                        case "set":
                            {
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                b.Update(int.Parse(a[2])); log.AppendLine("SET " + b.BatteryUses); break;
                            }
                        case "take":
                            {
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                var me = ComponentManager<Network_Player>.Value;
                                bool ok = b.Take(me, b.BatteryUses); log.AppendLine("TAKE " + ok); break;
                            }
                        case "on":
                            {
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                b.On = a[2] == "1"; log.AppendLine("ON " + b.On); break;
                            }
                        case "panel":
                            {
                                // panel inset thick lift : 판 크기 다시 맞추고 모든 판을 다시 만듦
                                Main.PanelInset = float.Parse(a[1], ci); Main.PanelThick = float.Parse(a[2], ci); Main.PanelLift = float.Parse(a[3], ci);
                                int n = 0;
                                foreach (var pn in Resources.FindObjectsOfTypeAll<Transform>().Where(x => x.name == "ASB_Panel" && x.gameObject.scene.IsValid()).ToList())
                                {
                                    var model = pn.parent.gameObject; var up = model.transform.InverseTransformDirection(pn.parent.TransformDirection(pn.localRotation * Vector3.up));
                                    Main.AddPanel(model, up); n++;
                                }
                                log.AppendLine("PANEL " + n + " 범위=" + Main.lastBounds.size.ToString("F3"));
                                break;
                            }
                        case "fishforce": Main.ForceDrop = a.Length > 1 && a[1] == "1"; log.AppendLine("FISHFORCE " + Main.ForceDrop + " 확률=" + Main.EnergyChance); break;
                        case "give":
                            {
                                var who = ComponentManager<Network_Player>.Value; string nm = a.Length > 1 ? (a[1] == "energy" ? Main.EnergyName : a[1] == "inf" ? Main.InfName : a[1] == "solar" ? Main.ItemName : a[1]) : Main.EnergyName;
                                int cnt = a.Length > 2 ? int.Parse(a[2]) : 1;
                                int lf = who != null ? who.Inventory.AddItem(nm, cnt) : -1;
                                log.AppendLine("GIVE " + nm + " x" + cnt + " 남음=" + lf); break;
                            }
                        case "bmesh":
                            {
                                int nb = 0;
                                foreach (var b in Object.FindObjectsOfType<Battery>())
                                {
                                    if (nb++ >= 4) break;
                                    log.AppendLine("BAT " + b.name + " 부모=" + (b.transform.parent != null ? b.transform.parent.name : "-") + " 배율=" + b.transform.lossyScale.ToString("F3") + " 위쪽=" + (Quaternion.Inverse(b.transform.rotation) * Vector3.up).ToString("F2"));
                                    var hr = Traverse.Create(b).Field("batteryHolderRenderer").GetValue<Renderer>();
                                    if (hr != null) log.AppendLine("  HOLDER " + hr.name + " " + Main.LocalBox(b.transform, new Renderer[] { hr }));
                                    var cs = b.itemEnabler != null ? Traverse.Create(b.itemEnabler).Field("itemConnections").GetValue<ItemModelConnection[]>() : null;
                                    if (cs == null) continue;
                                    foreach (var c in cs)
                                    {
                                        if (c == null || c.model == null) continue;
                                        var rs = c.model.GetComponentsInChildren<Renderer>(true).Where(r => r.name != "ASB_Panel" && r.name != "ASB_Post");
                                        log.AppendLine("  MODEL " + (c.item != null ? c.item.UniqueName : "?") + " 물체=" + c.model.name + " " + Main.LocalBox(b.transform, rs));
                                    }
                                }
                                break;
                            }
                        case "bounds":
                            {
                                foreach (var tr in Resources.FindObjectsOfTypeAll<Transform>().Where(x => (x.name == Main.ItemName || x.name.StartsWith("Battery_Advanced")) && x.gameObject.scene.IsValid()))
                                {
                                    var rs = tr.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                                    var wb = rs[0].bounds; foreach (var r in rs) if (r.name != "ASB_Panel") wb.Encapsulate(r.bounds);
                                    log.AppendLine("BOUNDS " + tr.name + " 부모=" + (tr.parent != null ? tr.parent.name : "-") + " 켜짐=" + tr.gameObject.activeInHierarchy + " 세계크기=" + wb.size.ToString("F3") + " 위치=" + tr.position.ToString("F2"));
                                }
                                break;
                            }
                        case "matdump":
                            {
                                var go = Object.FindObjectsOfType<Transform>().FirstOrDefault(x => x.name == Main.ItemName && x.GetComponentInParent<Battery>() != null);
                                if (go == null) { log.AppendLine("MAT 꽂힌 모델 없음"); break; }
                                var seen = new HashSet<Texture>();
                                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                                {
                                    var mf = r.GetComponent<MeshFilter>();
                                    log.AppendLine("REN " + r.name + " 메시=" + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.name + " 정점" + mf.sharedMesh.vertexCount + " 읽기=" + mf.sharedMesh.isReadable : "-"));
                                    foreach (var m in r.sharedMaterials)
                                    {
                                        if (m == null) continue;
                                        log.AppendLine("  MAT " + m.name + " 셰이더=" + m.shader.name + " 색=" + (m.HasProperty("_Color") ? m.color.ToString() : "-") + " 키워드=" + string.Join(",", m.shaderKeywords));
                                        foreach (var pn in m.GetTexturePropertyNames())
                                        {
                                            var tx = m.GetTexture(pn); if (tx == null) continue;
                                            log.AppendLine("    TEX " + pn + " = " + tx.name + " " + tx.width + "x" + tx.height);
                                            if (seen.Add(tx))
                                            {
                                                var rt = RenderTexture.GetTemporary(tx.width, tx.height, 0, RenderTextureFormat.ARGB32);
                                                Graphics.Blit(tx, rt); var prev = RenderTexture.active; RenderTexture.active = rt;
                                                var t2 = new Texture2D(tx.width, tx.height, TextureFormat.RGBA32, false); t2.ReadPixels(new Rect(0, 0, tx.width, tx.height), 0, 0); t2.Apply();
                                                RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Main.ShotDir, "asb_tex_" + tx.name.Replace(' ', '_') + ".png"), t2.EncodeToPNG()); Object.Destroy(t2);
                                            }
                                        }
                                        foreach (var fp in new[] { "_Glossiness", "_Metallic", "_BumpScale", "_Smoothness" }) if (m.HasProperty(fp)) log.Append("    " + fp + "=" + m.GetFloat(fp));
                                        log.AppendLine();
                                    }
                                }
                                break;
                            }
                        case "iconshot":
                            {
                                // iconshot [크기] [옆 각도] [위 각도] [화각] : 꽂힌 모델(판 포함)을 멀리 복사해 투명 배경으로 찍음
                                int size = a.Length > 1 ? int.Parse(a[1]) : 512; float yaw = a.Length > 2 ? float.Parse(a[2], ci) : 35f, pitch = a.Length > 3 ? float.Parse(a[3], ci) : 22f, fov = a.Length > 4 ? float.Parse(a[4], ci) : 22f;
                                var src = Object.FindObjectsOfType<Transform>().FirstOrDefault(x => x.name == Main.ItemName && x.GetComponentInParent<Battery>() != null);
                                if (src == null) { log.AppendLine("ICONSHOT 꽂힌 모델 없음"); break; }
                                const int L = 31; var root = new GameObject("ASB_IconStage"); root.transform.position = new Vector3(0, 3000, 0);
                                var cp = Object.Instantiate(src.gameObject, root.transform.position, src.rotation, root.transform);
                                foreach (var g0 in cp.GetComponentsInChildren<AsbPanelGlow>(true)) Object.Destroy(g0);
                                foreach (var t0 in cp.GetComponentsInChildren<Transform>(true)) t0.gameObject.layer = L;
                                cp.SetActive(true);
                                var bb = new Bounds(cp.transform.position, Vector3.zero); bool any0 = false;
                                foreach (var r in cp.GetComponentsInChildren<Renderer>()) { if (!any0) { bb = r.bounds; any0 = true; } else bb.Encapsulate(r.bounds); }
                                var dir = Quaternion.Euler(pitch, yaw, 0) * Vector3.back;
                                // 모델의 앞면(번개 그림)을 보도록 원본의 앞 방향 기준
                                var fwd = src.forward; fwd.y = 0; if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward; var baseRot = Quaternion.LookRotation(-fwd.normalized);
                                dir = baseRot * Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;
                                float dist = bb.extents.magnitude / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 1.05f;
                                var cg = new GameObject("ASB_IconCam"); cg.transform.SetParent(root.transform); var cam = cg.AddComponent<Camera>();
                                cam.transform.position = bb.center + dir * dist; cam.transform.LookAt(bb.center);
                                cam.fieldOfView = fov; cam.cullingMask = 1 << L; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.nearClipPlane = 0.01f; cam.farClipPlane = dist * 4f;
                                var l1 = new GameObject("k").AddComponent<Light>(); l1.transform.SetParent(root.transform); l1.type = LightType.Directional; l1.cullingMask = 1 << L; l1.intensity = 1.1f; l1.transform.rotation = Quaternion.LookRotation(-(dir + Vector3.up * 1.2f + baseRot * Vector3.right * 0.6f));
                                var l2 = new GameObject("f").AddComponent<Light>(); l2.transform.SetParent(root.transform); l2.type = LightType.Directional; l2.cullingMask = 1 << L; l2.intensity = 0.45f; l2.transform.rotation = Quaternion.LookRotation(-(dir - baseRot * Vector3.right * 1.0f));
                                var rtx = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 }; cam.targetTexture = rtx; cam.Render();
                                var prv = RenderTexture.active; RenderTexture.active = rtx; var outT = new Texture2D(size, size, TextureFormat.RGBA32, false); outT.ReadPixels(new Rect(0, 0, size, size), 0, 0); outT.Apply(); RenderTexture.active = prv;
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Main.ShotDir, "asb_render.png"), outT.EncodeToPNG());
                                cam.targetTexture = null; Object.Destroy(rtx); Object.Destroy(outT); Object.Destroy(root);
                                log.AppendLine("ICONSHOT " + size + " yaw " + yaw + " pitch " + pitch + " 범위 " + bb.size.ToString("F3"));
                                break;
                            }
                        case "topglow": Main.TopGlowOff = float.Parse(a[1], ci); goto case "skin";
                        case "skindbg": Main.SkinDebug = int.Parse(a[1]); goto case "skin";
                        case "skin":
                            {
                                if (a.Length > 5) Main.EmblemGapDeg = float.Parse(a[5], ci);
                                if (a.Length > 4) { Main.SkinWhite = float.Parse(a[1], ci); Main.SkinSmooth = float.Parse(a[2], ci); Main.SkinGlow = float.Parse(a[3], ci); Main.SkinBump = float.Parse(a[4], ci); }
                                Main.ResetSkin(); int n = 0;
                                foreach (var tr in Resources.FindObjectsOfTypeAll<Transform>().Where(x => x.name == Main.ItemName && x.gameObject.scene.IsValid()).ToList()) { Main.ApplySkin(tr.gameObject); n++; }
                                log.AppendLine("SKIN " + n + " 흰 " + Main.SkinWhite + " 매끈 " + Main.SkinSmooth + " 빛 " + Main.SkinGlow + " 요철 " + Main.SkinBump);
                                break;
                            }
                        case "icon":
                            {
                                if (Main.iconTex != null) System.IO.File.WriteAllBytes(System.IO.Path.Combine(Main.ShotDir, "asb_icon.png"), Main.iconTex.EncodeToPNG());
                                log.AppendLine("ICON " + (Main.iconTex != null));
                                break;
                            }
                        default: log.AppendLine("?? " + a[0]); break;
                    }
                }
                catch (Exception e) { log.AppendLine("ERR " + raw + " : " + e.Message); }
            }
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(Main.ShotDir, "sb_done.txt"), log.ToString()); } catch { }
        }
    }
}
