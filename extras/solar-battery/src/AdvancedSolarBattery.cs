using HarmonyLib;
using HMLLibrary;
using RaftModLoader;
using I2.Loc;
using System;
using System.Collections;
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
    // 모드 로더는 자동 시작 모드들을 동시에 컴파일함. 다른 모드가 아직 컴파일 중일 때 게임 코드를 패치하면 로더(Mono)가 가끔 통째로 꺼짐
    // (2026-12-13 켜기 시험: 먼저 뜬 모드가 패치하는 동안 다른 모드 컴파일이 돌면 8번 중 3~4번 꺼짐).
    // 그래서 다른 자동 시작 모드가 다 뜰 때까지(최대 30초) 기다렸다가 원래 시작을 그대로 실행함. 기능·순서는 같고 시작 시점만 늦어짐
    static class AsbLoadWait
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
            if (waited) Debug.Log("[ASB] 다른 모드가 다 뜰 때까지 기다림: " + (Time.realtimeSinceStartup - t0).ToString("0.0") + "초");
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

        // 높이별 단면 상자(basis 축 기준, 미터). 메시를 읽을 수 없으면 '읽기불가'
        public static string SliceBoxes(Transform basis, IEnumerable<MeshFilter> mfs, float[] fr)
        {
            var inv = Quaternion.Inverse(basis.rotation); var pts = new List<Vector3>(); var un = new List<string>();
            foreach (var mf in mfs)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                if (!mf.sharedMesh.isReadable) { un.Add(mf.sharedMesh.name); continue; }
                foreach (var v in mf.sharedMesh.vertices) pts.Add(inv * (mf.transform.TransformPoint(v) - basis.position));
            }
            if (pts.Count == 0) return "점 없음 읽기불가=" + string.Join(",", un.ToArray());
            float y0 = pts.Min(p => p.y), y1 = pts.Max(p => p.y), H = y1 - y0; var sb = new System.Text.StringBuilder("H=" + (H * 100).ToString("F1") + "cm y0=" + (y0 * 100).ToString("F1") + (un.Count > 0 ? " 읽기불가=" + string.Join(",", un.ToArray()) : ""));
            foreach (var f in fr)
            {
                float a = y0 + H * (f - 0.03f), b = y0 + H * (f + 0.03f); var s = pts.Where(p => p.y >= a && p.y <= b).ToList(); if (s.Count == 0) continue;
                sb.Append(" | h" + f.ToString("F2") + " x " + (s.Min(p => p.x) * 100).ToString("F1") + ".." + (s.Max(p => p.x) * 100).ToString("F1") + " z " + (s.Min(p => p.z) * 100).ToString("F1") + ".." + (s.Max(p => p.z) * 100).ToString("F1") + " n" + s.Count);
            }
            return sb.ToString();
        }

        // 아래에서 위로 정사영 카메라로 찍어 밑바닥 frac 높이까지의 실루엣 범위(칸 축 기준 m)를 잼. 메시를 못 읽을 때 씀
        public static string Silhouette(Transform basis, GameObject model, float[] fracs, out Rect[] rects)
        {
            rects = new Rect[fracs.Length];
            var rs = model.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToList(); if (rs.Count == 0) { return "렌더러 없음"; }
            var inv = Quaternion.Inverse(basis.rotation); Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
            foreach (var r in rs) { var bb = r.bounds; for (int i = 0; i < 8; i++) { var p = inv * (bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)) - basis.position); mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); } }
            var layers = rs.Select(r => r.gameObject.layer).ToList(); foreach (var r in rs) r.gameObject.layer = 31;
            var cgo = new GameObject("ASB_SilCam"); var cam = cgo.AddComponent<Camera>(); cam.enabled = false; cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.cullingMask = 1 << 31;
            float half = Mathf.Max(mx.x - mn.x, mx.z - mn.z) * 0.6f; cam.orthographicSize = half;
            var ctr = new Vector3((mn.x + mx.x) * 0.5f, mn.y - 0.5f, (mn.z + mx.z) * 0.5f);
            cgo.transform.position = basis.position + basis.rotation * ctr; cgo.transform.rotation = basis.rotation * Quaternion.LookRotation(Vector3.up, Vector3.forward);
            const int N = 512; var rt = new RenderTexture(N, N, 24); cam.targetTexture = rt; var tx = new Texture2D(N, N, TextureFormat.RGB24, false);
            var sh = Shader.Find("Unlit/Color"); var sb = new System.Text.StringBuilder("상자 x " + (mn.x * 100).ToString("F1") + ".." + (mx.x * 100).ToString("F1") + " z " + (mn.z * 100).ToString("F1") + ".." + (mx.z * 100).ToString("F1") + " H " + ((mx.y - mn.y) * 100).ToString("F1"));
            for (int k = 0; k < fracs.Length; k++)
            {
                cam.nearClipPlane = 0.01f; cam.farClipPlane = 0.5f + (mx.y - mn.y) * fracs[k];
                cam.RenderWithShader(sh, ""); RenderTexture.active = rt; tx.ReadPixels(new Rect(0, 0, N, N), 0, 0); tx.Apply(); RenderTexture.active = null;
                var px = tx.GetPixels32(); int x0 = N, x1 = -1, y0 = N, y1 = -1;
                for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { var c = px[y * N + x]; if (c.r + c.g + c.b > 12) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; } }
                if (x1 < 0) { sb.Append(" | f" + fracs[k] + " 빈 화면"); continue; }
                // 카메라 오른쪽/위 -> 칸 축
                var right = inv * cgo.transform.right; var upv = inv * cgo.transform.up; float pxm = half * 2f / N;
                Vector3 pa = ctr + right * ((x0 - N * 0.5f) * pxm) + upv * ((y0 - N * 0.5f) * pxm), pb = ctr + right * ((x1 + 1 - N * 0.5f) * pxm) + upv * ((y1 + 1 - N * 0.5f) * pxm);
                float ax = Mathf.Min(pa.x, pb.x), bx = Mathf.Max(pa.x, pb.x), az = Mathf.Min(pa.z, pb.z), bz = Mathf.Max(pa.z, pb.z);
                rects[k] = Rect.MinMaxRect(ax, az, bx, bz);
                sb.Append(" | f" + fracs[k].ToString("F2") + " x " + (ax * 100).ToString("F1") + ".." + (bx * 100).ToString("F1") + " z " + (az * 100).ToString("F1") + ".." + (bz * 100).ToString("F1"));
                if (k == fracs.Length - 1) System.IO.File.WriteAllBytes(System.IO.Path.Combine(Main.ShotDir, "silh_" + model.name + ".png"), tx.EncodeToPNG());
            }
            cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(tx); Object.Destroy(cgo);
            for (int i = 0; i < rs.Count; i++) rs[i].gameObject.layer = layers[i];
            return sb.ToString();
        }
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

        // 0.2.2: 다른 자동 시작 모드가 다 뜬 뒤에 시작 (AsbLoadWait 설명 참고)
        public IEnumerator Start()
        {
            yield return StartCoroutine(AsbLoadWait.Wait(this));
            StartNow();
        }

        void StartNow()
        {
            instance = this;
            try { StartCoroutine(AsbAutoUpdate.Run(version)); } catch (Exception e) { Debug.LogWarning("[ASB] 업데이트 확인 시작 실패: " + e.Message); }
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
            Debug.Log("[ASB] Raft More Batteries " + version + " 불러오기 완료 (아이템 #" + ItemIndex + ", 최대 " + (item != null ? item.MaxUses : 0) + ")");
        }

        public void OnModUnload()
        {
            AsbAutoUpdate.CloseBusy();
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
            var ic = LoadIcon("asb_icon_solar.png") ?? MakeIcon(baseBattery.settings_Inventory.Sprite); if (ic != null) item.settings_Inventory.Sprite = ic;
            var r = Traverse.Create(item.settings_recipe);
            r.Field("amountToCraft").SetValue(1);
            r.Field("learnedFromBeginning").SetValue(false); // 2026-12-11 사용자: 연구대에 고급 배터리를 넣어 연구하면 배움(재료 4종 모두 연구 필요)
            // 고급 배터리를 복제하며 '설계도로 배움'·'연구대에서 숨김' 표시가 따라와 연구대 목록에서 숨겨졌음 -> 끔
            r.Field("learnedViaBlueprint").SetValue(false); r.Field("_hiddenInResearchTable").SetValue(false); r.Field("blueprintItem").SetValue(null);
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
            var ic = LoadIcon("asb_icon_energy.png") ?? MakeOrbIcon(); if (ic != null) energyItem.settings_Inventory.Sprite = ic;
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
            var ic = LoadIcon("asb_icon_inf.png") ?? MakeIcon(baseBattery.settings_Inventory.Sprite, false); if (ic != null) infItem.settings_Inventory.Sprite = ic;
            var r = Traverse.Create(infItem.settings_recipe);
            r.Field("amountToCraft").SetValue(1);
            // 0.2.1 (2026-12-12 사용자): 처음부터 보이지 않게. 연구대에서 고급 배터리와 정체불명의 에너지원을 둘 다 연구하면 배움
            r.Field("learnedFromBeginning").SetValue(false);
            r.Field("learnedViaBlueprint").SetValue(false); r.Field("_hiddenInResearchTable").SetValue(false); r.Field("blueprintItem").SetValue(null);
            infItem.settings_recipe.NewCost = new[] { new CostMultiple(new[] { baseBattery }, 1), new CostMultiple(new[] { energyItem }, 1) };
            RAPI.RegisterItem(infItem);
        }

        // 에너지원 아이콘(임시): 금 캡슐 사이의 청록·보라 소용돌이 구슬
        // 2026-12-12 게임 안 모델을 찍어 만든 아이콘(모드에 넣은 PNG). 없으면 예전 임시 아이콘
        static Sprite LoadIcon(string file)
        {
            try
            {
                byte[] b = null; try { b = instance.GetEmbeddedFileBytes(file); } catch { }
                if (b == null) return null; var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); if (!t.LoadImage(b)) return null;
                t.name = "ASB_" + file; t.wrapMode = TextureWrapMode.Clamp; created.Add(t);
                var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f)); s.name = t.name; created.Add(s); return s;
            }
            catch (Exception e) { Debug.LogWarning("[ASB] 아이콘 읽기 실패 " + file + " " + e.Message); return null; }
        }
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


        // ---------------- Meshy 모델로 겉모양 바꾸기 ----------------
        // 원래 고급 배터리 모델의 밑판 가로·세로에 정확히 맞춤(긴 쪽은 긴 쪽에). 높이는 두 배율 중 작은 쪽을 따름(덜 늘어남)
        public static readonly Dictionary<string, float> GlbRotY = new Dictionary<string, float> { { "solar", 0f }, { "inf", 0f } };
        public static Color NeonColor = new Color(0.22f, 1.00f, 0.42f); public static float NeonMul = 1.4f, NeonLow = 0.25f, NeonHigh = 0.85f, NeonFull = 0.40f, NeonSpeed = 1.6f, NeonForce = -1f;
        // 원래 고급 배터리 몸통 밑바닥(높이 25%까지 실루엣)의 범위를 원래 상자(모델 로컬) 비율로. footfit 명령으로 잼
        // 2026-12-11 footfit 측정값(원래 몸통 밑바닥 19.7 x 29.1cm, 칸 중심과 0.2cm 이내)
        public static Vector3 FootMin = new Vector3(0.0072f, 0f, 0.0273f), FootMax = new Vector3(0.9292f, 1f, 0.9378f);
        // 2026-12-12 사용자: 구슬은 창에 반쯤 박힌 둥근 구(납작 렌즈 아님). 옆 돌출 약 6.9cm, 이웃 칸과 안 닿음(위에서 확인)
        public static Vector3 InfOrbCenter = new Vector3(-0.03f, 0.14f, 0.29f); public static float InfOrbR = 0.31f, InfOrbFlat = 1f;
        static bool IsOurs(Transform t, Transform root) { for (var x = t; x != null && x != root; x = x.parent) if (x.name.StartsWith("ASB_")) return true; return false; }

        // ---------------- 단자(받침대 집게와 맞닿는 부분) ----------------
        // 태양광: Meshy 모델의 단자 정점만 옮김(상자 영역 안은 그대로 이동, 바깥 Fall 거리까지 서서히 줄어듦). 좌표는 모델(GLB) 기준
        public class TermDef { public Vector3 c, h; public float fall; public Vector3 d; public Vector3 s = Vector3.one, pv; public bool cover; public Vector3 coverFrom; }
        public static readonly Dictionary<string, List<TermDef>> TermDefs = new Dictionary<string, List<TermDef>>
        {
            // 2026-12-11 태양광: 볼트·고무링을 받침대 집게(칸 x ±3.7cm, 높이 4.3cm) 자리로 옮기고, 앞뒤로 0.7배 눌러 앞면이 집게 바로 뒤(-16.6cm)에 오게
            { "solar", new List<TermDef> {
                new TermDef { c = new Vector3(0.167f, -0.385f, 0.505f), h = new Vector3(0.125f, 0.125f, 0.095f), fall = 0.03f, d = new Vector3(0.025f, 0.048f, 0f), s = new Vector3(1f, 1f, 0.70f), pv = new Vector3(0f, 0f, 0.41f) },
                new TermDef { c = new Vector3(-0.136f, -0.385f, 0.505f), h = new Vector3(0.125f, 0.125f, 0.095f), fall = 0.03f, d = new Vector3(-0.042f, 0.048f, 0f), s = new Vector3(1f, 1f, 0.70f), pv = new Vector3(0f, 0f, 0.41f) } } },
            // 무한 동력: 앞면 아래 손잡이 두 개를 몸통 면(0.613) 뒤로 눌러 숨김(대신 코드로 만든 단자 기둥을 집게 자리에)
            { "inf", new List<TermDef> {
                new TermDef { c = new Vector3(0.6585f, -0.640f, -0.046f), h = new Vector3(0.0415f, 0.13f, 0.21f), fall = 0.003f, d = Vector3.zero, s = new Vector3(0f, 1f, 1f), pv = new Vector3(0.6125f, 0f, 0f), cover = true, coverFrom = new Vector3(0.613f, -0.45f, -0.05f) },
                // 앞면 아래 띠의 어두운 얼룩(칸 좌우 ±7cm)을 흰 몸통 색으로 덮음(움직임 없음)
                new TermDef { c = new Vector3(0.645f, -0.65f, -0.065f), h = new Vector3(0.04f, 0.20f, 0.29f), fall = 0f, d = Vector3.zero, pv = new Vector3(0.625f, 0f, 0f), cover = true, coverFrom = new Vector3(0.613f, -0.45f, -0.05f) },
                // 집게 발(칸 높이 -2.6~-0.8cm)이 몸통에 가려지지 않게 집게 폭만큼 0.4cm 홈
                new TermDef { c = new Vector3(0.613f, -0.66f, -0.205f), h = new Vector3(0.01f, 0.04f, 0.03f), fall = 0.012f, d = new Vector3(-0.02f, 0f, 0f) },
                new TermDef { c = new Vector3(0.613f, -0.66f, 0.063f), h = new Vector3(0.01f, 0.04f, 0.03f), fall = 0.012f, d = new Vector3(-0.02f, 0f, 0f) },
                // 옆면 원형 창 테두리가 몸통 밖으로 2.7cm 나와 이웃 칸 쪽으로 튀어나옴 -> 0.4배로 눌러 약 1.1cm
                new TermDef { c = new Vector3(0f, 0f, 0.36f), h = new Vector3(0.8f, 1.0f, 0.067f), fall = 0.002f, d = Vector3.zero, s = new Vector3(1f, 1f, 0.4f), pv = new Vector3(0f, 0f, 0.291f) } } },
        };
        static readonly Dictionary<string, Vector3[]> origVerts = new Dictionary<string, Vector3[]>(), origNrm = new Dictionary<string, Vector3[]>();
        static readonly Dictionary<string, Vector2[]> origUv = new Dictionary<string, Vector2[]>();
        public static void ApplyTermDefs(string id)
        {
            var gm = AsbModels.Get(id); if (gm == null) return;
            Vector3[] ov; if (!origVerts.TryGetValue(id, out ov)) { ov = gm.mesh.vertices; origVerts[id] = ov; }
            List<TermDef> defs; TermDefs.TryGetValue(id, out defs);
            var nv = new Vector3[ov.Length];
            for (int i = 0; i < ov.Length; i++)
            {
                var v = ov[i]; var acc = Vector3.zero;
                if (defs != null) foreach (var t in defs)
                {
                    var q = v - t.c; float ex = Mathf.Max(0, Mathf.Abs(q.x) - t.h.x), ey = Mathf.Max(0, Mathf.Abs(q.y) - t.h.y), ez = Mathf.Max(0, Mathf.Abs(q.z) - t.h.z);
                    float e = Mathf.Max(ex, Mathf.Max(ey, ez)); float w = e <= 0 ? 1f : t.fall <= 0 ? 0f : Mathf.Clamp01(1f - e / t.fall);
                    if (w > 0) { float ww = w * w * (3f - 2f * w); var sc = t.pv + Vector3.Scale(v - t.pv, t.s) - v; acc += (t.d + sc) * ww; }
                }
                nv[i] = v + acc;
            }
            gm.mesh.vertices = nv;
            Vector3[] on; if (!origNrm.TryGetValue(id, out on)) { on = gm.mesh.normals; origNrm[id] = on; }
            Vector2[] ou; if (!origUv.TryGetValue(id, out ou)) { ou = gm.mesh.uv; origUv[id] = ou; }
            var nn = (Vector3[])on.Clone(); var nu = (Vector2[])ou.Clone();
            if (defs != null) foreach (var t in defs)
            {
                if (!t.cover) continue;
                System.Func<Vector3, bool> inside = (v) => { var q = v - t.c; return Mathf.Abs(q.x) <= t.h.x && Mathf.Abs(q.y) <= t.h.y && Mathf.Abs(q.z) <= t.h.z; };
                int best = -1; float bd = 1e9f;
                for (int i = 0; i < ov.Length; i++) { if (inside(ov[i])) continue; float dd = (ov[i] - t.coverFrom).sqrMagnitude; if (dd < bd) { bd = dd; best = i; } }
                if (best < 0) continue;
                for (int i = 0; i < ov.Length; i++) if (inside(ov[i]) || (ov[i].x > t.pv.x - 0.02f && Mathf.Abs(ov[i].y - t.c.y) <= t.h.y + 0.05f && Mathf.Abs(ov[i].z - t.c.z) <= t.h.z + 0.05f)) { nn[i] = on[best]; nu[i] = ou[best]; }
            }
            gm.mesh.normals = nn; gm.mesh.uv = nu; gm.mesh.RecalculateBounds();
        }
        // 무한 동력: 코드로 만든 은색 단자 기둥(육각 너트 + 원기둥 + 둥근 머리). 좌표는 모델(GLB) 기준, 앞으로 향하는 방향 dir
        // 2026-12-11 ipost 측정: 칸 x -3.72/+3.70cm, 높이 4.3cm, 몸통 면 -14.45cm에서 앞으로(집게 -16.55cm까지). 너트 반지름 2.0, 기둥 1.35, 길이 1.75, 너트 0.8cm
        public static Vector3[] PostPos = { new Vector3(0.6069f, -0.3914f, -0.2047f), new Vector3(0.6070f, -0.3914f, 0.0629f) }; public static Vector3 PostDir = Vector3.right; public static float PostNutR = 0.0200f, PostR = 0.0135f, PostLen = 0.0175f, PostNutLen = 0.0080f;
        // 집게 받이: 집게 아래 말린 발이 몸통 앞에서 드러나지 않게 짙은 작은 블록(원래 배터리는 아랫단이 가려 줌). GLB 좌표 중심, 크기는 원래 모델 로컬 단위(폭, 높이, 앞뒤)
        // 2026-12-12 isock 시험값: 칸 x -3.69/+3.70cm, 높이 중심 -1.7cm, 앞뒤 중심 -15.0cm, 폭 2.8 높이 1.2 앞뒤 1.2cm(3차 검토: 2.4는 집게 발 끝이 옆으로 삐져나옴)
        public static Vector3[] SockPos = { new Vector3(0.6314f, -0.6594f, -0.2035f), new Vector3(0.6314f, -0.6594f, 0.0631f) }; public static Vector3 SockSize = new Vector3(0.0280f, 0.0120f, 0.0120f); static Mesh boxMesh;
        static Material postMat2, nutMat; public static Color PostColor = new Color(0.80f, 0.66f, 0.42f), NutColor = new Color(0.26f, 0.28f, 0.31f);
        static Mesh Prism(int sides)
        {
            var m = new Mesh { name = "ASB_Prism" + sides }; var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides; var p0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0) * 0.5f; var p1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0) * 0.5f;
                var nn = new Vector3(Mathf.Cos((a0 + a1) / 2), Mathf.Sin((a0 + a1) / 2), 0); int b = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p1 + Vector3.forward); v.Add(p0 + Vector3.forward); for (int k = 0; k < 4; k++) n.Add(nn);
                t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
                b = v.Count; v.Add(Vector3.forward); v.Add(p0 + Vector3.forward); v.Add(p1 + Vector3.forward); for (int k = 0; k < 3; k++) n.Add(Vector3.forward); t.AddRange(new[] { b, b + 1, b + 2 });
            }
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); Main.created.Add(m); return m;
        }
        static Mesh hexMesh, cylMesh;
        public static void AddPosts(Transform glb)
        {
            foreach (Transform c in glb) if (c.name == "ASB_Post2" || c.name == "ASB_Sock") Object.Destroy(c.gameObject);
            if (PostPos == null || PostPos.Length == 0) return;
            if (hexMesh == null) hexMesh = Prism(6); if (cylMesh == null) cylMesh = Prism(20);
            if (postMat2 == null) { postMat2 = new Material(Shader.Find("Standard")) { name = "ASB_PostMat2" }; postMat2.color = PostColor; postMat2.SetFloat("_Metallic", 0.85f); postMat2.SetFloat("_Glossiness", 0.62f); Main.created.Add(postMat2); }
            if (nutMat == null) { nutMat = new Material(Shader.Find("Standard")) { name = "ASB_NutMat" }; nutMat.color = NutColor; nutMat.SetFloat("_Metallic", 0.8f); nutMat.SetFloat("_Glossiness", 0.5f); Main.created.Add(nutMat); }
            var inv = new Vector3(1f / glb.localScale.x, 1f / glb.localScale.y, 1f / glb.localScale.z);
            foreach (var p in PostPos)
            {
                // 기둥은 실제 크기(원래 모델 로컬 단위)로 만들고, glb 배율을 되돌려 찌그러짐 없게
                var root = new GameObject("ASB_Post2"); root.layer = glb.gameObject.layer; root.transform.SetParent(glb, false);
                root.transform.localPosition = p; root.transform.localScale = inv;
                var piv = new GameObject("ASB_PostPivot"); piv.layer = root.layer; piv.transform.SetParent(root.transform, false); piv.transform.localRotation = Quaternion.LookRotation(PostDir, Vector3.up);
                System.Action<Mesh, float, float, float, Material> part = (mesh, r, z0, len, pm) =>
                {
                    var g = new GameObject("ASB_PostPart"); g.layer = root.layer; g.transform.SetParent(piv.transform, false);
                    g.transform.localPosition = new Vector3(0, 0, z0); g.transform.localScale = new Vector3(r * 2f, r * 2f, len);
                    g.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = pm;
                };
                part(hexMesh, PostNutR, -0.01f, PostNutLen + 0.01f, nutMat);
                part(cylMesh, PostR, 0f, PostLen, postMat2);
                part(cylMesh, PostR * 0.8f, PostLen, PostR * 0.25f, postMat2);
            }
            if (SockPos != null && SockSize.x > 0f)
            {
                if (boxMesh == null) { var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube); boxMesh = tmp.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(tmp); }
                foreach (var p in SockPos)
                {
                    var root = new GameObject("ASB_Sock"); root.layer = glb.gameObject.layer; root.transform.SetParent(glb, false);
                    root.transform.localPosition = p; root.transform.localScale = inv;
                    var g = new GameObject("ASB_SockBox"); g.layer = root.layer; g.transform.SetParent(root.transform, false);
                    g.transform.localRotation = Quaternion.LookRotation(PostDir, Vector3.up); g.transform.localScale = SockSize;
                    g.AddComponent<MeshFilter>().sharedMesh = boxMesh; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = nutMat;
                }
            }
        }
        public static Bounds ModelBounds(GameObject model)
        {
            var w2l = model.transform.worldToLocalMatrix; bool any = false; var b = new Bounds();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || IsOurs(mf.transform, model.transform)) continue; var mb = mf.sharedMesh.bounds; var mm = w2l * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++) { var p = mm.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
            }
            return b;
        }
        public static Transform ApplyGlb(GameObject model, string id, Vector3 upLocal)
        {
            var gm = AsbModels.Get(id); if (gm == null || model == null) return null;
            foreach (var nm in new[] { "ASB_Glb", "ASB_Panel", "ASB_InfOrb" }) { var old = model.transform.Find(nm); if (old != null) Object.DestroyImmediate(old.gameObject); }
            var w2l = model.transform.worldToLocalMatrix; bool any = false; var b = new Bounds();
            System.Action<Mesh, Transform> enc = (mesh, tr) =>
            {
                var mb = mesh.bounds; var mm = w2l * tr.localToWorldMatrix;
                for (int i = 0; i < 8; i++) { var p = mm.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))); if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p); }
            };
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null && !IsOurs(mf.transform, model.transform)) enc(mf.sharedMesh, mf.transform);
            foreach (var sk in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (sk.sharedMesh != null && !IsOurs(sk.transform, model.transform)) enc(sk.sharedMesh, sk.transform);
            if (!any) return null;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) if (!IsOurs(r.transform, model.transform)) r.enabled = false;
            var au = new Vector3(Mathf.Abs(upLocal.x), Mathf.Abs(upLocal.y), Mathf.Abs(upLocal.z));
            Vector3 up = au.x >= au.y && au.x >= au.z ? new Vector3(Mathf.Sign(upLocal.x), 0, 0) : au.y >= au.z ? new Vector3(0, Mathf.Sign(upLocal.y), 0) : new Vector3(0, 0, Mathf.Sign(upLocal.z));
            Vector3 a1 = Mathf.Abs(up.x) > 0.5f ? Vector3.up : Vector3.right, a2 = Mathf.Abs(up.z) > 0.5f ? Vector3.up : Vector3.forward;
            if (Mathf.Abs(up.y) > 0.5f) { a1 = Vector3.right; a2 = Vector3.forward; }
            float s1 = Vector3.Dot(b.size, a1), s2 = Vector3.Dot(b.size, a2), hgt = Vector3.Dot(b.size, new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z)));
            Vector3 longA = s1 >= s2 ? a1 : a2; float L = Mathf.Max(s1, s2), S = Mathf.Min(s1, s2);
            bool gx = gm.size.x >= gm.size.z; float gL = gx ? gm.size.x : gm.size.z, gS = gx ? gm.size.z : gm.size.x;
            var fwd = gx ? Vector3.Cross(longA, up) : longA;
            float rot; GlbRotY.TryGetValue(id, out rot);
            var q = Quaternion.LookRotation(fwd, up) * Quaternion.Euler(0, rot, 0);
            // 목표: 원래 배터리 몸통 밑바닥(FootMin~FootMax, 원래 상자 비율). 모르면 원래 상자 전체
            Vector3 tMin = b.min + Vector3.Scale(FootMin, b.size), tMax = b.min + Vector3.Scale(FootMax, b.size);
            Vector3 gxA = q * Vector3.right, gzA = q * Vector3.forward;
            System.Func<Vector3, Vector2> rng = (ax) => { int i = Mathf.Abs(ax.x) > 0.5f ? 0 : Mathf.Abs(ax.y) > 0.5f ? 1 : 2; return new Vector2(tMin[i], tMax[i]); };
            System.Func<Vector3, float> sgn = (ax) => ax.x + ax.y + ax.z;
            var rX = rng(gxA); var rZ = rng(gzA);
            float sx = (rX.y - rX.x) / gm.foot.width, sz = (rZ.y - rZ.x) / gm.foot.height, sU = Mathf.Min(sx, sz);
            float sL = gx ? sx : sz, sS = gx ? sz : sx;
            var g = new GameObject("ASB_Glb"); g.layer = model.layer; g.transform.SetParent(model.transform, false);
            g.transform.localRotation = q; g.transform.localScale = new Vector3(sx, sU, sz);
            float newH = gm.size.y * sU;
            // 몸통 밑바닥 중심을 목표 중심에, 모델 바닥을 원래 바닥 높이에
            var tc = Vector3.zero; tc += gxA * Mathf.Abs(sgn(gxA)) * 0f;
            Vector3 target = b.center - up * (hgt * 0.5f);
            { int ix = Mathf.Abs(gxA.x) > 0.5f ? 0 : Mathf.Abs(gxA.y) > 0.5f ? 1 : 2, iz = Mathf.Abs(gzA.x) > 0.5f ? 0 : Mathf.Abs(gzA.y) > 0.5f ? 1 : 2; target[ix] = (rX.x + rX.y) * 0.5f; target[iz] = (rZ.x + rZ.y) * 0.5f; }
            var footC = new Vector3(gm.foot.center.x, gm.minY, gm.foot.center.y);
            g.transform.localPosition = target - q * Vector3.Scale(g.transform.localScale, footC);
            g.AddComponent<MeshFilter>().sharedMesh = gm.mesh; var mr2 = g.AddComponent<MeshRenderer>(); mr2.sharedMaterial = gm.mat;
            var tag = g.AddComponent<AsbGlbTag>(); tag.id = id; tag.up = upLocal;
            if (id == "solar") g.AddComponent<AsbSolarNeon>();
            if (id == "inf") { AddPosts(g.transform); AsbVeins.Attach(g.transform, gm.mesh); }
            var ls = model.transform.lossyScale;
            tag.info = id + " 목표밑판=" + ((rX.y - rX.x) * ls.x * 100f).ToString("F1") + "x" + ((rZ.y - rZ.x) * ls.x * 100f).ToString("F1") + "cm 높이=" + (newH * ls.x * 100f).ToString("F1") + "cm 배율 " + sx.ToString("F3") + "/" + sz.ToString("F3");
            if (id == "inf")
            {
                var orb = AsbOrb.InfGlass ? AsbOrb.MakeGlass(1f, model.transform, model.transform.position) : AsbOrb.Make(1f, model.transform, model.transform.position); orb.name = "ASB_InfOrb"; orb.layer = model.layer; foreach (Transform c in orb.transform) c.gameObject.layer = model.layer;
                orb.transform.localPosition = g.transform.localPosition + q * Vector3.Scale(g.transform.localScale, InfOrbCenter);
                orb.transform.localRotation = Quaternion.LookRotation(q * Vector3.forward, up);
                orb.transform.localScale = new Vector3(1f, 1f, InfOrbFlat) * (InfOrbR * 2f * sU);
                // 창 안 구슬은 빛 무리 판을 쓰지 않음: 납작한 구슬에 붙으면 찌그러져 몸통 밖 허공에 무지개 띠처럼 보였음(2차 검토)
                var hl = orb.transform.Find("ASB_OrbHalo"); if (hl != null) Object.Destroy(hl.gameObject);
            }
            return g.transform;
        }
        // 모든 바꾼 모델을 다시 맞춤(개발용)
        public static string ReapplyGlb()
        {
            var tags = Resources.FindObjectsOfTypeAll<AsbGlbTag>().Where(t => t.gameObject.scene.IsValid()).ToList(); var sb = new System.Text.StringBuilder();
            foreach (var t in tags) { var model = t.transform.parent.gameObject; string id = t.id; var up = t.up; var nt = ApplyGlb(model, id, up); if (nt != null) sb.Append(nt.GetComponent<AsbGlbTag>().info + " | "); }
            return "GLB " + tags.Count + " " + sb;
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
    // 0.2.2: Network_Player.Start는 Raft More Foods도 패치하는 곳이라, 같은 곳을 두 모드가 패치하다 게임 시작 때 가끔 꺼지는 일을 피하려고
    // 손 아이템 연결표(connectionDictionary)를 만드는 UseItemController.Awake 바로 뒤로 옮김. 목록과 연결표에 둘 다 넣으므로 결과는 같음
    [HarmonyPatch(typeof(UseItemController), "Awake")]
    static class Patch_Held
    {
        static void Postfix(UseItemController __instance)
        {
            try
            {
                if (Main.item == null || Main.baseBattery == null) return;
                var controller = __instance;
                if (controller.allConnections.Any(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == Main.ItemIndex)) return;
                var src = controller.allConnections.FirstOrDefault(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == Main.baseBattery.UniqueIndex);
                if (src == null || src.obj == null) { Debug.LogWarning("[ASB] 고급 배터리 손 모델 없음"); return; }
                var obj = Object.Instantiate(src.obj, src.obj.transform.parent, false);
                obj.name = Main.ItemName; obj.SetActive(false);
                var cl = obj.AddComponent<AsbCopyLocal>(); cl.src = src.obj.transform; cl.glbId = "solar";
                var extra = new List<GameObject>();
                if (src.objs != null)
                    foreach (var o in src.objs) if (o != null) { var oc = Object.Instantiate(o, o.transform.parent, false); oc.SetActive(false); var ocl = oc.AddComponent<AsbCopyLocal>(); ocl.src = o.transform; ocl.glbId = "solar"; extra.Add(oc); }
                var conn = new ItemConnection() { inventoryItem = Main.item, name = Main.ItemName, obj = obj, objs = extra };
                controller.allConnections.Add(conn);
                var dict = Traverse.Create(controller).Field("connectionDictionary").GetValue<Dictionary<string, ItemConnection>>();
                if (dict != null && !dict.ContainsKey(Main.ItemName)) dict.Add(Main.ItemName, conn);
                if (Main.infItem != null && !controller.allConnections.Any(c => c.inventoryItem != null && c.inventoryItem.UniqueIndex == Main.InfIndex))
                {
                    var oi = Object.Instantiate(src.obj, src.obj.transform.parent, false);
                    oi.name = Main.InfName; oi.SetActive(false);
                    var cli = oi.AddComponent<AsbCopyLocal>(); cli.src = src.obj.transform; cli.glbId = "inf";
                    var extraI = new List<GameObject>();
                    if (src.objs != null)
                        foreach (var o in src.objs) if (o != null) { var oc = Object.Instantiate(o, o.transform.parent, false); oc.SetActive(false); var ocl = oc.AddComponent<AsbCopyLocal>(); ocl.src = o.transform; ocl.glbId = "inf"; extraI.Add(oc); }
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
        public Transform src; public bool needPanel, needSkin; public string glbId;
        void LateUpdate()
        {
            if (glbId != null) { Vector3 gu; if (Main.TryHandUp(gameObject, out gu)) { Main.ApplyGlb(gameObject, glbId, gu); Debug.Log("[ASB] 손 모델을 " + glbId + " 모델로 바꿈"); glbId = null; } }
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
                Main.ApplyGlb(m, "solar", up);
                var nc = new ItemModelConnection() { item = Main.item, model = m };
                var list = conns.Concat(new[] { nc }).ToList();
                if (Main.infItem != null)
                {
                    var mi = Object.Instantiate(adv.model, adv.model.transform.parent, false);
                    mi.name = Main.InfName; mi.SetActive(false);
                    Main.ApplyGlb(mi, "inf", up);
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

    // 2026-12-11 무한 동력 배터리 빛 효과 시험(개발용): fxtest 로 눈앞에 시험 상자 3개. A 숨 쉬는 균열 / B 흐르는 네온 / C 오로라
    // 정체불명의 에너지원 구슬(시험): 미리 만든 소용돌이 그림 + 스스로 빛남 + 뒤쪽 빛 무리. 그림은 처음 한 번만 읽음.


    // 2026-12-12 무한 동력 P1 효과(2판, 시안 imagegen-WPmkFVL0 기준): 구슬 고리에서 뻗는 균열(굵게 시작해 가늘어짐, 지그재그, 짙은 홈+밝은 심, 끝 잔가지, 모서리 넘어 휘감음)
    // + 넓고 흐릿한 물결 혈관 + 꼭짓점 한 점에서 만나는 모서리 선. 정적 발광 띠(그림자 없음, 한 번 만든 메시를 공유). 좌표는 GLB 기준
    public static class AsbVeins
    {
        static Mesh cache; static Material mat; static Texture2D tex;
        public static Color Teal = new Color(0.10f, 1.00f, 0.86f), Violet = new Color(0.66f, 0.28f, 1.00f), Groove = new Color(0.12f, 0.06f, 0.30f);
        public static int Seed = 11, Cracks = 0, VeinN = 0; public static float CoreW = 0.020f, GlowW = 0.13f, GlowA = 0.55f, EdgeW = 0.018f, VeinA = 0.42f, Bright = 1f, VeinW = 0.26f, GrooveA = 0.55f, CrackW = 1.6f;
        public static float RingR = 0.53f; public static Vector2 RingC = new Vector2(-0.03f, 0.14f);
        public static float FX0 = -0.688f, FX1 = 0.613f, FZ0 = -0.420f, FZ1 = 0.291f, YLow = -0.62f;
        public static string Info = "", InfoX = "";
        public static void Reset() { cache = null; }
        public static void Tick(float br) { if (mat != null) mat.color = new Color(Bright, Bright, Bright, 0.80f + 0.20f * br); }
        static Material Mat()
        {
            if (mat != null) return mat;
            const int W = 32; tex = new Texture2D(W, 4, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ASB_VeinTex" }; var px = new Color[W * 4];
            for (int x = 0; x < W; x++) { float u = (x + 0.5f) / W, d = Mathf.Abs(u * 2f - 1f), a = Mathf.Pow(Mathf.Clamp01(1f - d), 1.3f); for (int y = 0; y < 4; y++) px[y * W + x] = new Color(1f, 1f, 1f, a); }
            tex.SetPixels(px); tex.Apply(); Main.created.Add(tex);
            var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            mat = new Material(sh) { name = "ASB_VeinMat", mainTexture = tex }; mat.renderQueue = 3000; Main.created.Add(mat); return mat;
        }
        public static void Attach(Transform glb, Mesh body)
        {
            foreach (Transform c in glb) if (c.name == "ASB_Veins") Object.Destroy(c.gameObject);
            if (cache == null) { try { cache = Build(body); } catch (Exception e) { Info = "실패 " + e.Message; Debug.LogWarning("[ASB] 무늬 실패 " + e); } }
            if (cache == null) return;
            var go = new GameObject("ASB_Veins"); go.layer = glb.gameObject.layer; go.transform.SetParent(glb, false);
            go.AddComponent<MeshFilter>().sharedMesh = cache; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        }
        // ---- 메시 만들기 ----
        static List<Vector3> V; static List<Color> C; static List<Vector2> U; static List<int> T;
        static MeshCollider mc; static Transform probe; static float yTop;
        static bool Shoot(Vector3 o, Vector3 d, float max, out Vector3 p, out Vector3 n)
        {
            RaycastHit h; var ray = new Ray(probe.TransformPoint(o), d.normalized);
            if (mc.Raycast(ray, out h, max)) { p = probe.InverseTransformPoint(h.point); n = h.normal.normalized; return true; }
            p = n = Vector3.zero; return false;
        }
        // 띠 가장자리 점도 표면에 붙임(몸통이 살짝 불룩해서 넓은 띠 가장자리가 파묻히던 문제)
        static Vector3 Stick(Vector3 q, Vector3 n, float lift)
        {
            Vector3 hp, hn; if (Shoot(q + n * 0.12f, -n, 0.3f, out hp, out hn) && Vector3.Dot(hn, n) > 0.2f) return hp + hn * lift;
            return q + n * lift;
        }
        static float Sm(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        static Color ColorAt(Vector3 p, float ph) { float t = 0.5f + 0.5f * Mathf.Sin(Vector3.Dot(p, new Vector3(2.6f, 1.9f, 3.1f)) + ph); return Color.Lerp(Teal, Violet, Sm(t)); }
        static void Strip(List<Vector3> P, List<Vector3> N, List<Color> Cs, List<float> W, List<float> A, float w, float a, float whiten, bool useTint, Color tint, float lift)
        {
            if (P.Count < 2) return;
            int b0 = V.Count;
            for (int i = 0; i < P.Count; i++)
            {
                var t = P[Mathf.Min(i + 1, P.Count - 1)] - P[Mathf.Max(i - 1, 0)];
                var side = Vector3.Cross(N[i], t).normalized * (w * W[i] * 0.5f);
                var c = useTint ? tint : Color.Lerp(Cs[i], Color.white, whiten); c.a = a * A[i];
                V.Add(Stick(P[i] - side, N[i], lift)); V.Add(Stick(P[i] + side, N[i], lift)); C.Add(c); C.Add(c); U.Add(new Vector2(0, 0)); U.Add(new Vector2(1, 0));
                if (i > 0) { int q = b0 + (i - 1) * 2; T.AddRange(new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 }); }
            }
        }
        // 표면 위 한 걸음: 접선 방향으로 나간 점을 다시 표면으로 붙임(모서리에선 안쪽으로 꺾어 쏴서 둥근 면을 따라 넘어감)
        static bool Project(Vector3 aim, Vector3 n, Vector3 t, out Vector3 p, out Vector3 nn)
        {
            foreach (var k in new[] { 0f, 0.6f, 1.5f, 4f })
            {
                var d = (-n - t * k).normalized;
                if (Shoot(aim - d * 0.25f, d, 0.6f, out p, out nn)) return true;
            }
            p = nn = Vector3.zero; return false;
        }
        static bool InRing(Vector3 p, Vector3 n)
        {
            if (p.z > FZ1 + 0.02f) return true; // 고리 테두리 위
            return n.z > 0.7f && new Vector2(p.x - RingC.x, p.y - RingC.y).magnitude < RingR - 0.01f;
        }
        static void SurfWalk(System.Random r, Vector3 p0, Vector3 n0, Vector3 dir0, float len, float step, float jit, float pull, List<Vector3> P, List<Vector3> N, List<float> S)
        {
            var p = p0; var n = n0; var g = dir0.normalized; var t = Vector3.ProjectOnPlane(g, n).normalized; float s = 0f;
            P.Add(p); N.Add(n); S.Add(0f);
            while (s < len && P.Count < 240)
            {
                t = Quaternion.AngleAxis(((float)r.NextDouble() * 2f - 1f) * jit * Mathf.Rad2Deg, n) * t;
                var gp = Vector3.ProjectOnPlane(g, n); if (gp.magnitude > 0.3f) t = Vector3.Slerp(t, gp.normalized, pull);
                t = Vector3.ProjectOnPlane(t, n).normalized;
                Vector3 np, nn; if (!Project(p + t * step, n, t, out np, out nn)) break;
                if ((np - p).magnitude > step * 2.5f || np.y < YLow || np.y > yTop + 0.01f || InRing(np, nn)) break;
                g = Quaternion.FromToRotation(n, nn) * g; t = Vector3.ProjectOnPlane(np - p, nn).normalized;
                s += (np - p).magnitude; p = np; n = nn; P.Add(p); N.Add(n); S.Add(s);
            }
        }
        static void Crack(System.Random r, Vector3 p0, Vector3 n0, Vector3 dir, float len, float w0, float c0, float c1, int depth)
        {
            var P = new List<Vector3>(); var N = new List<Vector3>(); var S = new List<float>();
            SurfWalk(r, p0, n0, dir, len, depth == 0 ? 0.022f : 0.016f, depth == 0 ? 0.42f : 0.5f, 0.32f, P, N, S);
            if (P.Count < 3) return;
            float L = Mathf.Max(S[S.Count - 1], 1e-4f); var W = new List<float>(); var A = new List<float>(); var Cs = new List<Color>(); var tcs = new List<float>();
            for (int i = 0; i < P.Count; i++)
            {
                float u = S[i] / L; W.Add(w0 * Mathf.Lerp(1f, 0.12f, Mathf.Pow(u, 0.75f))); A.Add(Mathf.Lerp(1f, 0.55f, u));
                float tc = Mathf.Lerp(c0, c1, u); tcs.Add(tc); Cs.Add(Color.Lerp(Teal, Violet, Sm(tc)));
            }
            Strip(P, N, Cs, W, A, GlowW, GlowA, 0f, false, Color.clear, 0.003f);
            Strip(P, N, Cs, W, A, CoreW * 2.6f, GrooveA, 0f, true, Groove, 0.004f);
            Strip(P, N, Cs, W, A, CoreW, 1f, 0.40f, false, Color.clear, 0.005f);
            if (depth >= 2) return;
            int last = P.Count - 1; var tEnd = (P[last] - P[last - 1]).normalized;
            int nt = depth == 0 ? 2 + r.Next(2) : 2;
            for (int k = 0; k < nt; k++)
            {
                float ang = (k % 2 == 0 ? 1f : -1f) * (0.35f + (float)r.NextDouble() * 0.55f);
                var d = Quaternion.AngleAxis(ang * Mathf.Rad2Deg, N[last]) * tEnd;
                Crack(r, P[last], N[last], d, len * (0.14f + (float)r.NextDouble() * 0.14f), W[last] * 1.4f, tcs[last], c1, 2);
            }
            if (depth == 0)
            {
                int nb = 1 + r.Next(2);
                for (int b = 0; b < nb; b++)
                {
                    int i = Mathf.Clamp((int)(P.Count * (0.35f + (float)r.NextDouble() * 0.35f)), 1, P.Count - 2);
                    var tt = (P[i + 1] - P[i - 1]).normalized; float ang = ((r.NextDouble() < 0.5) ? 1f : -1f) * (0.55f + (float)r.NextDouble() * 0.45f);
                    Crack(r, P[i], N[i], Quaternion.AngleAxis(ang * Mathf.Rad2Deg, N[i]) * tt, len * (0.28f + (float)r.NextDouble() * 0.17f), W[i] * 0.75f, tcs[i], c1, 1);
                }
            }
        }
        static void Wisp(System.Random r, Vector3 p0, Vector3 n0, Vector3 dir, float len, bool violet)
        {
            var P = new List<Vector3>(); var N = new List<Vector3>(); var S = new List<float>();
            SurfWalk(r, p0, n0, dir, len, 0.035f, 0.22f, 0.06f, P, N, S);
            if (P.Count < 4) return;
            float L = Mathf.Max(S[S.Count - 1], 1e-4f); var W = new List<float>(); var A = new List<float>(); var Cs = new List<Color>();
            float ph = (float)r.NextDouble() * 6.28f;
            for (int i = 0; i < P.Count; i++)
            {
                float u = Mathf.Clamp01(S[i] / L), e = Mathf.Max(0f, Mathf.Sin(Mathf.PI * u)); W.Add(Mathf.Lerp(0.35f, 1f, e) * (0.75f + 0.25f * Mathf.Sin(u * 9f + ph))); A.Add(Mathf.Pow(e, 0.8f));
                float tc = violet ? 0.75f : 0.25f; tc += 0.25f * Mathf.Sin(u * 5f + ph); Cs.Add(Color.Lerp(Teal, Violet, Sm(tc)));
            }
            Strip(P, N, Cs, W, A, VeinW, VeinA, 0f, false, Color.clear, 0.002f);
            Strip(P, N, Cs, W, A, VeinW * 0.35f, VeinA * 0.9f, 0.15f, false, Color.clear, 0.0025f);
        }
        // 모서리: a->b 를 따라 쏘되 꼭짓점(끝) 가까이서는 쏘는 방향을 대각선으로 돌려, 세 모서리가 꼭짓점 한 점에서 만나게 함
        static void EdgeRun(Vector3 a, Vector3 b, Vector3 dMid, Vector3 dA, Vector3 dB, bool cornerA, bool cornerB, float ph)
        {
            var P = new List<Vector3>(); var N = new List<Vector3>(); var W = new List<float>(); var A = new List<float>(); var Cs = new List<Color>();
            float L = (b - a).magnitude, R = 0.22f; int n = Mathf.Max(8, (int)(L / 0.02f));
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, da = t * L, db = (1f - t) * L; var aim = Vector3.Lerp(a, b, t); var d = dMid.normalized; float al = 1f;
                if (cornerA && da < R) { d = Vector3.Slerp(dA.normalized, dMid.normalized, Sm(da / R)); al = Mathf.Lerp(0.7f, 1f, Sm(da / R)); }
                if (cornerB && db < R) { d = Vector3.Slerp(dB.normalized, dMid.normalized, Sm(db / R)); al = Mathf.Lerp(0.7f, 1f, Sm(db / R)); }
                if (!cornerA && da < 0.12f) al *= Sm(da / 0.12f);
                Vector3 p, nn; if (!Shoot(aim + d * 1.0f, -d, 2f, out p, out nn)) continue;
                if (p.y < YLow - 0.01f) continue;
                P.Add(p); N.Add(nn); W.Add(1f); A.Add(al); Cs.Add(ColorAt(p, ph));
            }
            Strip(P, N, Cs, W, A, GlowW * 0.8f, GlowA * 0.85f, 0f, false, Color.clear, 0.003f);
            Strip(P, N, Cs, W, A, EdgeW, 1f, 0.35f, false, Color.clear, 0.005f);
        }
        public static float EdgeR = 0.10f, EdgeWhite = 0.12f, EdgeGap = 0.03f;
        // 호 위 점들: 면 평면(xy 또는 zy)의 원호를 따라 겨누고, 쏘는 방향은 호의 바깥 방향 + 면 바깥 방향
        static void ArcPts(List<Vector3> aims, List<Vector3> dirs, Vector3 c, float rc, float a0, float a1, float s, bool xyPlane)
        {
            int n = 10;
            for (int i = 0; i <= n; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)n) * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                if (xyPlane) { aims.Add(c + new Vector3(ca * rc, sa * rc, 0f)); dirs.Add(new Vector3(ca, sa, s)); }
                else { aims.Add(c + new Vector3(0f, sa * rc, ca * rc)); dirs.Add(new Vector3(s, sa, ca)); }
            }
        }
        static void EdgePath(List<Vector3> aims, List<Vector3> dirs, float ph, bool fadeStart, bool fadeEnd)
        {
            var P = new List<Vector3>(); var N = new List<Vector3>(); var W = new List<float>(); var A = new List<float>(); var Cs = new List<Color>();
            for (int i = 0; i < aims.Count; i++)
            {
                var d = dirs[i].normalized; Vector3 p, nn; if (!Shoot(aims[i] + d * 1.0f, -d, 2f, out p, out nn)) continue;
                if ((p - aims[i]).magnitude > 0.15f || Vector3.Dot(nn, d) < 0.2f) continue; // 겨눈 모서리에서 먼 곳(창 고리·뒷면)에 맞은 점은 버림
                if (P.Count > 0 && (p - P[P.Count - 1]).magnitude < 0.004f) continue;
                P.Add(p); N.Add(nn); W.Add(1f); A.Add(1f); Cs.Add(ColorAt(p, ph));
            }
            if (P.Count < 2) return;
            // 끝(장치 칸 쪽 아래)은 부드럽게 사라지게
            float acc = 0f; for (int i = 0; i < P.Count && fadeStart; i++) { if (i > 0) acc += (P[i] - P[i - 1]).magnitude; if (acc > 0.14f) break; A[i] *= Sm(acc / 0.14f); }
            acc = 0f; for (int i = P.Count - 1; i >= 0 && fadeEnd; i--) { if (i < P.Count - 1) acc += (P[i] - P[i + 1]).magnitude; if (acc > 0.14f) break; A[i] *= Sm(acc / 0.14f); }
            Strip(P, N, Cs, W, A, GlowW * 1.25f, GlowA * 0.55f, 0f, false, Color.clear, 0.003f);
            Strip(P, N, Cs, W, A, GlowW * 0.45f, GlowA * 0.8f, 0.05f, false, Color.clear, 0.004f);
            Strip(P, N, Cs, W, A, EdgeW, 0.95f, EdgeWhite, false, Color.clear, 0.005f);
        }
        // ---- 2026-12-12 혈관 2판: 몸통 텍스처에 대리석 무늬를 구움(3D 위치 기준 노이즈라 UV 이음매 없음, 한 번만 계산 -> 렉 없음) ----
        public static Material BodyMat; public static Mesh BodyMesh; static Texture2D mDet, mEmi;
        public static float MarbMix = 0.45f, MarbFreq = 1.3f, MarbSharp = 2.5f, MarbCloud = 0.30f, MarbAlb = 1.0f, MarbEmi = 1.1f; public static int MarbSize = 1024, MarbSeed = 3;
        public static string MarbInfo = "";
        static float Hash(int x, int y, int z) { unchecked { int h = x * 374761393 + y * 668265263 + z * 1274126177 + MarbSeed * 1442695041; h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16; return (h & 0xffffff) / 16777215f; } }
        static float VN(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z); float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy); fz = fz * fz * (3f - 2f * fz);
            float a = Mathf.Lerp(Hash(x, y, z), Hash(x + 1, y, z), fx), b = Mathf.Lerp(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), fx);
            float c = Mathf.Lerp(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), fx), d = Mathf.Lerp(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), fx);
            return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
        }
        static float Fbm(Vector3 p) { float s = 0f, a = 0.5f; for (int i = 0; i < 4; i++) { s += a * VN(p); p = p * 2.03f + new Vector3(1.7f, 9.2f, 3.1f); a *= 0.5f; } return s / 0.9375f; }
        // ---- 연기 줄기(시안의 S자 혈관): 표면을 따라 부드럽게 휘는 곡선을 만들어 텍스처에 빛줄기로 구움 ----
        public static int StrandN = 0, StrandSeed = 33; public static float StrandCore = 0.03f, StrandGlow = 0.15f, StrandK = 0.85f, CurlA = 1.3f, CurlF = 5f;
        class Strand { public List<Vector3> P = new List<Vector3>(); public List<float> W = new List<float>(); public Color c0, c1; public Bounds b; public List<float> D; public float cw = -1f, gw = -1f; public bool vein; }
        // ---- 구슬에서 뻗어나가는 혈관 나무: 창 둘레에서 시작해 몸통 겉면을 타고 뻗으며 Y자로 갈라짐 ----
        public static int VTreeN = 3, VTreeSeed = 5, VTreeDepth = 1; public static float VTreeW = 0.014f, VTreeGlow = 0.02f, VTreeLen = 0.9f, VTreeK = 1.2f, VTreeAng0 = 100f, VTreeColD = 0.45f, VTreeWhite = 0.75f, VTreeJit = 0.15f;

        public static float VChanA = 1.0f, VJag = 0f, VGlowE = 0.35f, VDeep = 0.15f, VCoreW = 0.35f; public static Color VeinViolet = new Color(0.54f, 0.30f, 1.0f);

        // ---- 2026-12-12 '혈관 말고 다르게도' 실험: 몸통 무늬 모드(PatMode) ----
        public static int PatMode = 0, PatVein = 0; public static float PatF = 6f, PatN = 8f, PatW = 0.018f, PatFall = 0.6f, PatColD = 0.6f, PatK = 1f, PatTwist = 0f, PatSeed = 1f;
        static float H21(float x, float y) { float h = Mathf.Sin(x * 127.1f + y * 311.7f + PatSeed * 17.3f) * 43758.5453f; return h - Mathf.Floor(h); }
        static float H31(Vector3 q) { float h = Mathf.Sin(q.x * 127.1f + q.y * 311.7f + q.z * 74.7f + PatSeed * 17.3f) * 43758.5453f; return h - Mathf.Floor(h); }
        static float PMod(float x, float m) { return x - m * Mathf.Floor(x / m); }
        static void PatAt(Vector3 p, Vector3 n, out Color col, out float core, out float chan, out float glow)
        {
            core = chan = glow = 0f;
            var dxy = new Vector2(p.x - RingC.x, p.y - RingC.y);
            float d = dxy.magnitude + Mathf.Max(0f, FZ1 - 0.03f - p.z), th = Mathf.Atan2(dxy.y, dxy.x), dr = Mathf.Max(0f, d - RingR);
            float A = Mathf.Exp(-dr / Mathf.Max(0.01f, PatFall)) * PatK;
            col = Color.Lerp(Teal, VeinViolet, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(dr / Mathf.Max(0.01f, PatColD))));
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            Vector2 s2 = ax >= ay && ax >= az ? new Vector2(p.z, p.y) : ay >= az ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
            float hw = PatW, dl = 9f;
            switch (PatMode)
            {
                case 1: { float x = dr * PatF; float f = x - Mathf.Floor(x); dl = Mathf.Min(f, 1f - f) / PatF; break; }
                case 2: case 3:
                    {
                        float x = th / (2f * Mathf.PI) * PatN + dr * PatTwist + (PatMode == 3 ? 0.12f * Mathf.Sin(dr * PatF) : 0f); float f = x - Mathf.Floor(x);
                        dl = Mathf.Min(f, 1f - f) * 2f * Mathf.PI * Mathf.Max(d, 0.05f) / PatN; if (PatMode == 3) hw = PatW * (0.4f + 0.6f * Mathf.Exp(-dr * 1.5f)); break;
                    }
                case 4: { float v = Fbm(p * PatF + new Vector3(3f, 7f, 1f) * PatSeed) * PatN; float f = v - Mathf.Floor(v); dl = Mathf.Min(f, 1f - f) / (PatN * PatF * 0.35f); break; }
                case 5:
                    {
                        var q = s2 * PatF; var r = new Vector2(1f, 1.7320508f); var h = r * 0.5f;
                        var a = new Vector2(PMod(q.x, r.x) - h.x, PMod(q.y, r.y) - h.y); var b = new Vector2(PMod(q.x - h.x, r.x) - h.x, PMod(q.y - h.y, r.y) - h.y);
                        var g = a.sqrMagnitude < b.sqrMagnitude ? a : b; g = new Vector2(Mathf.Abs(g.x), Mathf.Abs(g.y));
                        float e = Mathf.Max(Vector2.Dot(g, new Vector2(0.5f, 0.8660254f)), g.x); dl = Mathf.Abs(0.5f - e) / PatF; break;
                    }
                case 6:
                    {
                        float G = 1f / PatF; var c = new Vector2(Mathf.Floor(s2.x / G), Mathf.Floor(s2.y / G)); var l = new Vector2(s2.x / G - c.x, s2.y / G - c.y);
                        float hh = H21(c.x + 0.37f * Mathf.Round(n.x * 3f), c.y + 0.71f * Mathf.Round(n.z * 3f));
                        if (hh < 0.4f) dl = Mathf.Abs(l.y - 0.5f) * G; else if (hh < 0.7f) dl = Mathf.Abs(l.x - 0.5f) * G;
                        float hp = H21(c.x + 5.1f, c.y + 2.3f); if (hp < 0.3f) { float pd = (l - new Vector2(0.5f, 0.5f)).magnitude * G - hw * 1.6f; dl = Mathf.Min(dl, Mathf.Abs(pd)); }
                        break;
                    }
                case 7:
                    {
                        float x = p.y * PatF + (Fbm(p * 1.6f + new Vector3(PatSeed, 0f, 0f)) - 0.5f) * PatN; float f = x - Mathf.Floor(x); dl = Mathf.Min(f, 1f - f) / PatF;
                        col = Color.Lerp(Teal, VeinViolet, Mathf.Clamp01(Mathf.InverseLerp(YLow, yTop, p.y))); A = PatK * (0.35f + 0.65f * Mathf.Exp(-dr / Mathf.Max(0.01f, PatFall))); break;
                    }
                case 8:
                    {
                        float cl = Fbm(p * PatF + new Vector3(PatSeed * 3f, 1f, 2f)); cl = Sm((cl - 0.45f) / 0.25f);
                        col = Color.Lerp(Teal, VeinViolet, Fbm(p * PatF * 0.6f + new Vector3(9f, 4f, PatSeed)));
                        var cell = new Vector3(Mathf.Floor(p.x * PatN), Mathf.Floor(p.y * PatN), Mathf.Floor(p.z * PatN)); float st = 0f;
                        if (H31(cell) < 0.35f) { var cp = (cell + new Vector3(H31(cell + Vector3.one), H31(cell + Vector3.up * 2f), H31(cell + Vector3.right * 3f))) / PatN; st = Mathf.Exp(-Mathf.Pow((p - cp).magnitude / (PatW * 0.5f), 2f)); }
                        core = st * A; glow = cl * A; chan = 0f; return;
                    }
            }
            chan = Sm((hw - dl) / (hw * 0.45f) + 0.5f) * A; core = Mathf.Exp(-Mathf.Pow(dl / (hw * VCoreW), 2f)) * A; glow = Mathf.Exp(-Mathf.Pow(dl / (hw * 3.5f), 2f)) * A;
        }
        static void VeinAt(Vector3 p, out Color col, out float core, out float chan, out float glow)
        {
            col = Teal; core = chan = glow = 0f; float best = 0f;
            if (strands == null) return;
            foreach (var s in strands)
            {
                if (!s.vein || !s.b.Contains(p)) continue;
                float dmin = 9f; int bi = 0; float bu = 0f;
                for (int i = 0; i + 1 < s.P.Count; i++)
                {
                    var a = s.P[i]; var ab = s.P[i + 1] - a; float tt = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
                    float d = (p - (a + ab * tt)).sqrMagnitude; if (d < dmin) { dmin = d; bi = i; bu = tt; }
                }
                float wgt = Mathf.Lerp(s.W[bi], s.W[bi + 1], bu); if (wgt <= 0.0005f) continue;
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(wgt / 0.3f));
                float dd = Mathf.Sqrt(dmin), w = s.cw * Mathf.Max(VTipFloor, wgt);
                float jag = (Mathf.PerlinNoise(p.x * 55f + p.z * 41f + 3.1f, p.y * 55f + p.z * 17f) - 0.5f) * 2f;
                float d2 = Mathf.Max(0f, dd + jag * w * VJag);
                float ch = Sm((w - d2) / (w * 0.45f) + 0.5f) * fade;
                float co = Mathf.Exp(-Mathf.Pow(d2 / (w * VCoreW), 2f)) * Mathf.Pow(Mathf.Clamp01(wgt), VCorePow) * fade;
                float gl = Mathf.Exp(-Mathf.Pow(dd / (s.gw * Mathf.Max(VTipFloor * 1.5f, wgt)), 2f)) * fade;
                float sc = ch + gl * 0.5f;
                if (sc > best)
                {
                    best = sc; chan = ch; core = co; glow = gl;
                    float f = Mathf.Lerp(s.D[bi], s.D[bi + 1], bu);
                    col = Color.Lerp(Teal, VeinViolet, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(f)));
                }
            }
        }
        public static string VTreeAngs = "14:0,31:0,62:0,86:0,112:0,140:0,161:0,178:0,206:0,236:0,260:0,280:0,314:0,337:0"; public static float VKink = 90f, VKinkEvery = 0.12f, VRootSwell = 0f, VTipW = 0.35f, VHairN = 0f, VTwigN = 0f; public static bool VNoBack = true; public static float VCurve = 0f, VCurveF = 6f, VStepJit = 0f, VForkA = 90f, VRootLen = 0.03f, VTaperStart = 0.5f, VForkU = 0.3f, VYMinSide = -0.3f, VTipFloor = 0.08f, VCorePow = 1f, VForkJit = 7f, VForkBias = 0f, VKidSwell = 0f, VSpin = 0f, VSpinEnd = 1f; public static int VKids = 3, VSharp = 1; public static float VGap = 0.05f;
        static bool TooClose(Vector3 q)
        {
            if (strands == null) return false; float g2 = VGap * VGap;
            foreach (var o in strands) { if (!o.vein || o.b.SqrDistance(q) > g2) continue; for (int i = 0; i < o.P.Count; i++) if ((o.P[i] - q).sqrMagnitude < g2) return true; }
            return false;
        } public static bool VNoTop = false;
        static void BuildVeinTrees(System.Random r)
        {
            var angs = new List<float>();
            var tans = new List<float>(); if (!string.IsNullOrEmpty(VTreeAngs)) foreach (var s0 in VTreeAngs.Split(',')) { var sp = s0.Split(':'); float a, tg = 0f; if (float.TryParse(sp[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a)) { angs.Add(a); if (sp.Length > 1) float.TryParse(sp[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out tg); tans.Add(tg); } }
            if (angs.Count == 0) for (int i = 0; i < VTreeN; i++) angs.Add(VTreeAng0 + i * 360f / Mathf.Max(1, VTreeN));
            for (int ai = 0; ai < angs.Count; ai++)
            {
                float a0 = angs[ai], tg0 = ai < tans.Count ? tans[ai] : 0f; float ang = a0 * Mathf.Deg2Rad;
                var d2 = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                Vector3 p = Vector3.zero, n = Vector3.zero; bool ok = false;
                for (int k = 0; k < 14 && !ok; k++)
                {
                    var xy = RingC + d2 * (RingR + 0.005f + k * 0.015f);
                    ok = Shoot(new Vector3(xy.x, xy.y, FZ1 + 1.5f), Vector3.back, 3f, out p, out n) && !InRing(p, n) && n.z > 0.5f;
                }
                if (!ok) continue;
                var dd = Quaternion.AngleAxis(tg0, Vector3.forward) * new Vector3(d2.x, d2.y, 0f);
                VBranch(r, p, n, dd, VTreeLen * (0.85f + 0.3f * (float)r.NextDouble()), 1f, 0, 0f);
            }
        }
        // 꺾이며 걷기: 일정 길이마다 진행 방향을 ±VKink도 꺾음(지그재그 경향)
        static void VWalk(System.Random r, Vector3 p0, Vector3 n0, Vector3 dir0, float len, float step, float kink, float every, List<Vector3> P, List<Vector3> N, List<float> S, float bias = 0f)
        {
            var p = p0; var n = n0; var g = dir0.normalized; var t = Vector3.ProjectOnPlane(g, n).normalized; float s = 0f, next = every * (0.5f + (float)r.NextDouble()); float sign = r.NextDouble() < 0.5 ? 1f : -1f; float cph = (float)r.NextDouble() * 6.28f, cph2 = (float)r.NextDouble() * 6.28f;
            P.Add(p); N.Add(n); S.Add(0f);
            while (s < len && P.Count < 400)
            {
                if (s >= next) { sign = VSharp > 0 ? -sign : (r.NextDouble() < 0.75 ? -sign : sign); g = Quaternion.AngleAxis(sign * kink * (VSharp > 0 ? 1f : 0.5f + 0.5f * (float)r.NextDouble()), n) * g; next = s + every * (0.6f + 0.8f * (float)r.NextDouble()); }
                if (VCurve > 0f) g = Quaternion.AngleAxis(VCurve * step * (Mathf.Sin(s * VCurveF + cph) + 0.5f * Mathf.Sin(s * VCurveF * 2.3f + cph2)) * (bias != 0f ? Mathf.Clamp01(s / (0.35f * len)) : 1f), n) * g;
                if (bias != 0f && s < 0.35f * len) g = Quaternion.AngleAxis(bias * step, n) * g;
                if (VSpin != 0f) g = Quaternion.AngleAxis(VSpin * step * Mathf.Lerp(1f, VSpinEnd, Mathf.Clamp01(s / Mathf.Max(len, 0.01f))), n) * g;
                t = Quaternion.AngleAxis(((float)r.NextDouble() * 2f - 1f) * VStepJit * Mathf.Rad2Deg, n) * t;
                var gp = Vector3.ProjectOnPlane(g, n); if (gp.magnitude > 0.3f) t = VSharp > 0 ? gp.normalized : Vector3.Slerp(t, gp.normalized, 0.45f);
                t = Vector3.ProjectOnPlane(t, n).normalized;
                Vector3 np, nn; if (!Project(p + t * step, n, t, out np, out nn)) break;
                if ((np - p).magnitude > step * 2.5f || np.y < YLow || np.y > yTop + 0.01f || InRing(np, nn) || (VNoBack && nn.z < -0.5f) || (nn.z < 0.5f && np.y < VYMinSide) || (VNoTop && nn.y > 0.6f) || (VGap > 0f && s > VGap * 2.5f && TooClose(np))) break;
                g = Quaternion.FromToRotation(n, nn) * g; t = Vector3.ProjectOnPlane(np - p, nn).normalized;
                s += (np - p).magnitude; p = np; n = nn; P.Add(p); N.Add(n); S.Add(s);
            }
        }
        static void VBranch(System.Random r, Vector3 p0, Vector3 n0, Vector3 dir, float len, float w0, int depth, float d0, float bias = 0f)
        {
            var P = new List<Vector3>(); var N = new List<Vector3>(); var S = new List<float>();
            bool twig = depth >= 9;
            VWalk(r, p0, n0, dir, len, twig ? 0.008f : 0.014f, twig ? VKink * 0.6f : VKink, twig ? 0.04f : VKinkEvery * (depth == 0 ? 1f : 0.7f), P, N, S, bias);
            if (P.Count < 3) return;
            var s = new Strand(); s.P = P; s.D = new List<float>(); s.cw = VTreeW; s.gw = VTreeGlow; s.vein = true;
            float ph = (float)r.NextDouble() * 6.28f, tot = Mathf.Max(S[S.Count - 1], 1e-4f);
            for (int k = 0; k < P.Count; k++)
            {
                float u = S[k] / tot, tip = Mathf.Clamp01((1f - u) / (twig ? 0.6f : 0.3f));
                float swell = depth == 0 ? 1f + VRootSwell * Mathf.Exp(-Mathf.Pow(S[k] / VRootLen, 2f)) : 1f + VKidSwell * Mathf.Exp(-Mathf.Pow(S[k] / 0.05f, 2f));
                s.W.Add(w0 * Mathf.Lerp(1f, twig ? 0.3f : VTipW, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - VTaperStart) / Mathf.Max(0.01f, 1f - VTaperStart)))) * Mathf.Sqrt(tip) * swell * (VSharp > 0 ? 1f : 0.9f + 0.1f * Mathf.Sin(S[k] * 40f + ph)));
                s.D.Add((d0 + S[k]) / VTreeColD);
            }
            s.b = new Bounds(P[0], Vector3.zero); foreach (var q in P) s.b.Encapsulate(q); s.b.Expand(VTreeGlow * 6f + 0.04f + VTreeW * 4f);
            strands.Add(s);
            if (twig) return;
            // Y 갈래
            if (depth < VTreeDepth)
            {
                int kids = depth == 0 ? VKids : (r.NextDouble() < 0.6 ? 1 : 0);
                for (int c = 0; c < kids; c++)
                {
                    float u = depth == 0 ? (c == 0 ? VForkU + 0.15f * (float)r.NextDouble() : c == 1 ? Mathf.Max(VForkU + 0.25f, 0.6f) + 0.15f * (float)r.NextDouble() : Mathf.Min(0.85f, VForkU + 0.15f * c) + 0.1f * (float)r.NextDouble()) : 0.45f + 0.3f * (float)r.NextDouble();
                    int idx = Mathf.Clamp((int)(u * (P.Count - 1)), 0, P.Count - 2);
                    var t = (P[idx + 1] - P[idx]).normalized; float side = (c % 2 == 0 ? 1f : -1f) * (r.NextDouble() < 0.5 ? 1f : -1f);
                    var cd = Quaternion.AngleAxis(side * (VForkA + (VSharp > 0 ? 0f : VForkJit * (float)r.NextDouble())), N[idx]) * t;
                    VBranch(r, P[idx], N[idx], cd, len * (0.45f + 0.25f * (float)r.NextDouble()), s.W[idx] * 0.72f, depth + 1, d0 + S[idx], side * VForkBias);
                }
            }
            // 끝 실가지 2~3개
            int tw = Mathf.FloorToInt(VTwigN + (float)r.NextDouble() * 0.999f) - (depth == 0 ? 0 : 0);
            int hn = Mathf.RoundToInt(VHairN * (0.7f + 0.6f * (float)r.NextDouble()));
            for (int c = 0; c < hn; c++)
            {
                int idx = Mathf.Clamp((int)((0.15f + 0.6f * (float)r.NextDouble()) * (P.Count - 1)), 0, P.Count - 2);
                var t = (P[idx + 1] - P[idx]).normalized; float side = r.NextDouble() < 0.5 ? 1f : -1f;
                var cd = Quaternion.AngleAxis(side * (40f + 30f * (float)r.NextDouble()), N[idx]) * t;
                VBranch(r, P[idx], N[idx], cd, 0.02f + 0.03f * (float)r.NextDouble(), Mathf.Max(s.W[idx], 0.2f) * 0.4f, 9, d0 + S[idx]);
            }
            for (int c = 0; c < tw; c++)
            {
                int idx = Mathf.Clamp((int)((0.7f + 0.22f * (float)r.NextDouble()) * (P.Count - 1)), 0, P.Count - 2);
                var t = (P[idx + 1] - P[idx]).normalized; float side = (c % 2 == 0 ? 1f : -1f);
                var cd = Quaternion.AngleAxis(side * (25f + 30f * (float)r.NextDouble()), N[idx]) * t;
                VBranch(r, P[idx], N[idx], cd, 0.05f + 0.07f * (float)r.NextDouble(), Mathf.Max(s.W[idx], 0.25f) * 0.55f, 9, d0 + S[idx]);
            }
        }

        static List<Strand> strands;
        static void BuildStrands(Mesh body)
        {
            strands = new List<Strand>();
            var go = new GameObject("ASB_StrandProbe"); go.layer = 2; go.transform.position = new Vector3(0f, -5000f, 0f); probe = go.transform;
            mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = body; Physics.SyncTransforms();
            try
            {
                if (yTop == 0f) yTop = body.bounds.max.y;
                var r = new System.Random(StrandSeed);
                foreach (var f in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                    for (int j = 0; j < StrandN; j++)
                    {
                        Vector3 p, n;
                        Vector2 uv = new Vector2((j + 0.2f + 0.6f * (float)r.NextDouble()) / StrandN, 0.08f + 0.45f * (float)r.NextDouble());
                        if (!FacePoint(f, uv, out p, out n)) continue;
                        // 대체로 위로 흐르되 비스듬히, S자로 휨
                        float tilt = ((float)r.NextDouble() * 2f - 1f) * 50f;
                        var up = Vector3.ProjectOnPlane(Vector3.up, n).normalized; var t = Quaternion.AngleAxis(tilt, n) * up;
                        var s = new Strand(); float ph = (float)r.NextDouble() * 6.28f, len = 0.55f + 0.5f * (float)r.NextDouble(), step = 0.025f, acc = 0f;
                        var cp = p; var cn = n; s.P.Add(cp);
                        for (int k = 0; k < 80 && acc < len; k++)
                        {
                            t = Quaternion.AngleAxis(CurlA * Mathf.Sin(acc * CurlF + ph) * step * Mathf.Rad2Deg * 2.5f, cn) * t; t = Vector3.ProjectOnPlane(t, cn).normalized;
                            Vector3 np, nn; if (!Project(cp + t * step, cn, t, out np, out nn)) break;
                            if ((np - cp).magnitude > step * 2.5f || np.y < YLow + 0.04f || np.y > yTop + 0.01f || InRing(np, nn)) break;
                            t = Vector3.ProjectOnPlane(np - cp, nn).normalized; acc += (np - cp).magnitude; cp = np; cn = nn; s.P.Add(cp);
                        }
                        if (s.P.Count < 6) continue;
                        for (int k = 0; k < s.P.Count; k++) { float u = k / (float)(s.P.Count - 1); s.W.Add(Mathf.Pow(Mathf.Sin(Mathf.PI * u), 0.7f) * (0.75f + 0.25f * Mathf.Sin(u * 7f + ph))); }
                        bool vio = r.NextDouble() < 0.5; s.c0 = vio ? Violet : Teal; s.c1 = r.NextDouble() < 0.5 ? s.c0 : (vio ? Teal : Violet);
                        s.b = new Bounds(s.P[0], Vector3.zero); foreach (var q in s.P) s.b.Encapsulate(q); s.b.Expand(StrandGlow * 6f);
                        strands.Add(s);
                    }
                if (VTreeN > 0) BuildVeinTrees(new System.Random(VTreeSeed));
            }
            finally { Object.DestroyImmediate(go); mc = null; probe = null; }
        }
        static float StrandAt(Vector3 p, out Color col)
        {
            float best = 0f; col = Teal;
            if (strands == null) return 0f;
            foreach (var s in strands)
            {
                if (s.vein || !s.b.Contains(p)) continue;
                float dmin = 9f; int bi = 0; float bu = 0f;
                for (int i = 0; i + 1 < s.P.Count; i++)
                {
                    var a = s.P[i]; var ab = s.P[i + 1] - a; float tt = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f));
                    float d = (p - (a + ab * tt)).sqrMagnitude; if (d < dmin) { dmin = d; bi = i; bu = tt; }
                }
                float dd = Mathf.Sqrt(dmin), wgt = Mathf.Lerp(s.W[bi], s.W[bi + 1], bu);
                float core = Mathf.Exp(-Mathf.Pow(dd / (StrandCore * Mathf.Max(0.25f, wgt)), 2f)), glow = Mathf.Exp(-Mathf.Pow(dd / StrandGlow, 2f)) * 0.45f;
                float val = (core + glow) * wgt;
                if (val > best) { best = val; col = Color.Lerp(s.c0, s.c1, (bi + bu) / Mathf.Max(1, s.P.Count - 1)); }
            }
            return Mathf.Clamp01(best * StrandK);
        }
        public static float BodyDesat = 0f, BodyLift = 0f, HaloAlb = 0f, BodyEmi = 0f, BodyGloss = -1f; public static float PearlK = 0f, HaloK = 1.0f, EdgeGlowK = 0f, NoiseWispK = 0f;
        // 2026-12-12 시안 맞춤 2판: ① 진주빛 바탕 번짐(아래·가장자리 연보라, 위 청록) ② 듬성한 큰 연기 혈관 ③ 창 둘레 청록 후광 ④ 모서리 빛 번짐
        static void Marble(Vector3 p, Vector3 n, out Color alb, out Color em)
        {
            float yN = Mathf.InverseLerp(YLow, yTop, p.y);
            // ① 진주빛 바탕
            float g = Fbm(p * 0.8f + new Vector3(4f, 1f, 9f));
            float tv = Sm((0.55f - yN) * 1.2f + (g - 0.5f) * 1.6f + 0.5f);
            var baseC = Color.Lerp(Teal, Violet, tv);
            // ② 연기 혈관: 세로로 늘인 좌표 + 비틀기, 부드러운 능선, 군데군데만
            var q = new Vector3(p.x * MarbFreq, p.y * MarbFreq * 0.55f, p.z * MarbFreq);
            var w = new Vector3(Fbm(q * 0.7f), Fbm(q * 0.7f + new Vector3(5.2f, 1.3f, 2.8f)), Fbm(q * 0.7f + new Vector3(1.7f, 9.2f, 4.1f)));
            float v = Fbm(q + w * 1.4f), ridge = 1f - Mathf.Abs(2f * v - 1f);
            float lines = Mathf.Pow(ridge, MarbSharp);
            float patch = Sm((Fbm(p * 0.9f + new Vector3(7f, 2f, 5f)) - 0.42f) / 0.16f);
            float wv = lines * patch * Sm((p.y - YLow) / 0.08f) * NoiseWispK;
            var wc = Color.Lerp(Teal, Violet, Sm((Fbm(q * 0.35f + new Vector3(11f, 4f, 7f)) - MarbMix) / 0.09f + 0.5f));
            { Color sc; float sv = StrandAt(p, out sc); if (sv > wv) { wv = sv; wc = sc; } }
            // ③ 창 둘레 청록 후광(구슬 쪽 면)
            float halo = 0f, inRing = 1f;
            if (n.z > 0.5f && p.z > FZ1 - 0.06f)
            {
                float dr = new Vector2(p.x - RingC.x, p.y - RingC.y).magnitude;
                inRing = Sm((dr - RingR - 0.02f) / 0.05f);
                halo = Mathf.Exp(-Mathf.Pow((dr - RingR - 0.03f) / 0.13f, 2f)) * inRing;
            }
            // ④ 모서리 빛 번짐: 이 면의 테두리(옆 모서리·윗모서리)까지 거리
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z); float dE = 9f;
            float dX = Mathf.Min(Mathf.Abs(p.x - FX0), Mathf.Abs(p.x - FX1)), dZ = Mathf.Min(Mathf.Abs(p.z - FZ0), Mathf.Abs(p.z - FZ1)), dY = Mathf.Abs(yTop - p.y);
            if (ax >= ay && ax >= az) dE = Mathf.Min(dZ, dY); else if (az >= ay) dE = Mathf.Min(dX, dY); else dE = Mathf.Min(dX, dZ);
            float edge = Mathf.Exp(-dE / 0.07f) * Sm((p.y - YLow) / 0.12f);
            var ec = ColorAt(p, 0.9f);
            wv *= inRing;
            // 바탕색(곱하기): 흰색을 각 색 쪽으로
            var t = Color.white;
            t = Color.Lerp(t, Color.Lerp(Color.white, baseC, 0.6f), PearlK * inRing);
            t = Color.Lerp(t, Color.Lerp(Color.white, wc, 0.8f), Mathf.Clamp01(wv * MarbAlb));
            t = Color.Lerp(t, Color.Lerp(Color.white, Teal, 0.7f), Mathf.Clamp01(halo * 0.45f * HaloK * HaloAlb));
            t = Color.Lerp(t, Color.Lerp(Color.white, ec, 0.7f), Mathf.Clamp01(edge * 0.4f * EdgeGlowK));
            Color vcol; float vcore, vchan, vglow; VeinAt(p, out vcol, out vcore, out vchan, out vglow);
            if (PatMode > 0) { Color pc; float pco, pch, pgl; PatAt(p, n, out pc, out pco, out pch, out pgl); if (PatVein == 0 || pch + pgl * 0.5f > vchan + vglow * 0.5f) { vcol = pc; vcore = pco; vchan = pch; vglow = pgl; } }
            float inRingV = 1f; if (n.z > 0.5f && p.z > FZ1 - 0.06f) inRingV = Sm((new Vector2(p.x - RingC.x, p.y - RingC.y).magnitude - RingR + 0.005f) / 0.02f);
            float rawChan = vchan; vcore *= inRingV; vchan *= inRingV; vglow *= inRingV;
            t = Color.Lerp(t, Color.Lerp(Color.white, vcol, 0.55f), Mathf.Clamp01(vglow * 0.55f * VTreeK));
            t = Color.Lerp(t, Color.Lerp(vcol, Groove, VDeep), Mathf.Clamp01(vchan * VChanA));
            t = Color.Lerp(t, Color.Lerp(vcol, Color.white, 0.55f), Mathf.Clamp01(vcore * 0.9f));
            alb = t;
            em = wc * (wv * 0.9f) + Teal * (halo * 0.55f * HaloK) + ec * (edge * 0.45f * EdgeGlowK) + baseC * (0.06f * inRing * BodyEmi)
               + vcol * ((vglow * VGlowE + vchan * 0.35f) * VTreeK) + Color.Lerp(vcol, Color.white, VTreeWhite) * (vcore * VTreeK);
            if (MarbDebug == 1) em = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
            else if (MarbDebug == 4) em = new Color(Mathf.Repeat(p.x * 4f, 1f), Mathf.Repeat(p.y * 4f, 1f), Mathf.Repeat(p.z * 4f, 1f));
            else if (MarbDebug == 5) em = new Color(rawChan, vglow, inRing);
            else if (MarbDebug == 2) em = new Color(inRing, Mathf.Clamp01(halo), (n.z > 0.5f && p.z > FZ1 - 0.06f) ? 1f : 0f);
            em.r = Mathf.Clamp01(em.r); em.g = Mathf.Clamp01(em.g); em.b = Mathf.Clamp01(em.b);
        }
        public static int MarbDebug = 0;

        // ---- 몸통 UV 새 배치(겹침 없음): Meshy UV는 조각이 겹쳐 선명한 무늬가 다각형으로 잘림 -> 면 방향별로 펼쳐 선반 쌓기 ----
        public static Texture2D DumpDet, DumpEmi, AtlasMain, AtlasMR; public static Color32[] AtlasMRBase; public static float BodyMetal = -1f; static float lastMetal = -2f; public static Color32[] AtlasBase; public static int AtlasR; public static bool MarbAtlas = true; static bool atlasDone; public static Vector2[] AtlasUV; public static string AtlasInfo = "";
        static Vector2 AProj(Vector3 p, int ax) { return ax < 2 ? new Vector2(p.z, p.y) : ax < 4 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y); }
        static void MakeAtlas()
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var m = BodyMesh; var vs = m.vertices; var ns = m.normals; var ou = m.uv; var tr = m.triangles; int nt = tr.Length / 3;
            var ax = new int[nt];
            for (int t = 0; t < nt; t++)
            {
                var a = vs[tr[3 * t]]; var fn = Vector3.Cross(vs[tr[3 * t + 1]] - a, vs[tr[3 * t + 2]] - a);
                var sn = ns[tr[3 * t]] + ns[tr[3 * t + 1]] + ns[tr[3 * t + 2]]; if (sn.sqrMagnitude > 1e-8f) fn = sn;
                float x = Mathf.Abs(fn.x), y = Mathf.Abs(fn.y), z = Mathf.Abs(fn.z);
                ax[t] = x >= y && x >= z ? (fn.x >= 0 ? 0 : 1) : y >= z ? (fn.y >= 0 ? 2 : 3) : (fn.z >= 0 ? 4 : 5);
            }
            var par = new int[nt]; for (int i = 0; i < nt; i++) par[i] = i;
            System.Func<int, int> find = null; find = i => { while (par[i] != i) { par[i] = par[par[i]]; i = par[i]; } return i; };
            var first = new Dictionary<long, int>();
            for (int t = 0; t < nt; t++) for (int c = 0; c < 3; c++)
                {
                    var p = vs[tr[3 * t + c]];
                    long key = ((((long)(Mathf.RoundToInt(p.x * 20000f) + 65536)) << 40) | (((long)(Mathf.RoundToInt(p.y * 20000f) + 65536)) << 20) | (long)(Mathf.RoundToInt(p.z * 20000f) + 65536)) * 8 + ax[t];
                    int f; if (first.TryGetValue(key, out f)) { int ra = find(t), rb = find(f); if (ra != rb) par[ra] = rb; } else first[key] = t;
                }
            var cid = new Dictionary<int, int>(); var chart = new int[nt]; var cax = new List<int>(); var mn = new List<Vector2>(); var mx = new List<Vector2>();
            for (int t = 0; t < nt; t++)
            {
                int r = find(t), c; if (!cid.TryGetValue(r, out c)) { c = cid.Count; cid[r] = c; cax.Add(ax[t]); mn.Add(new Vector2(1e9f, 1e9f)); mx.Add(new Vector2(-1e9f, -1e9f)); }
                chart[t] = c;
                for (int k = 0; k < 3; k++) { var pr = AProj(vs[tr[3 * t + k]], cax[c]); mn[c] = Vector2.Min(mn[c], pr); mx[c] = Vector2.Max(mx[c], pr); }
            }
            int nc = cid.Count; double area = 0; for (int c = 0; c < nc; c++) { var d = mx[c] - mn[c]; area += (d.x + 0.004) * (d.y + 0.004); }
            float pad = 4f / 1024f, k0 = (float)Math.Sqrt(0.62 / area);
            var order = Enumerable.Range(0, nc).OrderByDescending(c => mx[c].y - mn[c].y).ToArray();
            var ox = new float[nc]; var oy = new float[nc]; float kk = k0; bool fit = false;
            for (int tries = 0; tries < 40 && !fit; tries++)
            {
                float cx = pad, cy = pad, sh = 0f; fit = true;
                foreach (int c in order)
                {
                    float w = (mx[c].x - mn[c].x) * kk, h = (mx[c].y - mn[c].y) * kk;
                    if (cx + w + pad > 1f) { cx = pad; cy += sh + pad; sh = 0f; }
                    if (cy + h + pad > 1f) { fit = false; break; }
                    ox[c] = cx; oy[c] = cy; cx += w + pad; sh = Mathf.Max(sh, h);
                }
                if (!fit) kk *= 0.95f;
            }
            if (!fit) { AtlasInfo = "배치 실패"; return; }
            var map = new Dictionary<long, int>(); var V = new List<Vector3>(); var N = new List<Vector3>(); var U = new List<Vector2>(); var OU = new List<Vector2>(); var T = new int[tr.Length];
            for (int t = 0; t < nt; t++) for (int k = 0; k < 3; k++)
                {
                    int vi = tr[3 * t + k], c = chart[t]; long key = (long)vi * nc + c; int ni;
                    if (!map.TryGetValue(key, out ni))
                    {
                        ni = V.Count; map[key] = ni; V.Add(vs[vi]); N.Add(ns[vi]); OU.Add(ou[vi]);
                        var pr = AProj(vs[vi], cax[c]); U.Add(new Vector2(ox[c] + (pr.x - mn[c].x) * kk, oy[c] + (pr.y - mn[c].y) * kk));
                    }
                    T[3 * t + k] = ni;
                }
            // 원래 색·금속 그림을 새 배치로 다시 굽기
            var ct = BodyMat.mainTexture as Texture2D; var mr = BodyMat.GetTexture("_MetallicGlossMap") as Texture2D;
            int R = 1024; var cpx = new Color32[R * R]; var mpx = new Color32[R * R]; var has = new bool[R * R];
            for (int t = 0; t < nt; t++)
            {
                int i0 = T[3 * t], i1 = T[3 * t + 1], i2 = T[3 * t + 2]; Vector2 a = U[i0] * R, b = U[i1] * R, c = U[i2] * R;
                float ar = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (Mathf.Abs(ar) < 1e-7f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))) - 1), x1 = Mathf.Min(R - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))) + 1);
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))) - 1), y1 = Mathf.Min(R - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))) + 1);
                for (int py = y0; py <= y1; py++) for (int px = x0; px <= x1; px++)
                    {
                        int id = py * R + px; if (has[id]) continue; float sx = px + 0.5f, sy = py + 0.5f;
                        float w1 = ((sx - a.x) * (c.y - a.y) - (c.x - a.x) * (sy - a.y)) / ar, w2 = ((b.x - a.x) * (sy - a.y) - (sx - a.x) * (b.y - a.y)) / ar, w0 = 1f - w1 - w2;
                        if (w0 < -0.001f || w1 < -0.001f || w2 < -0.001f) continue;
                        var q = OU[i0] * w0 + OU[i1] * w1 + OU[i2] * w2;
                        cpx[id] = ct != null ? (Color32)ct.GetPixelBilinear(q.x, q.y) : new Color32(255, 255, 255, 255);
                        mpx[id] = mr != null ? (Color32)mr.GetPixelBilinear(q.x, q.y) : new Color32(0, 0, 0, 128); has[id] = true;
                    }
            }
            Dilate(R, has, cpx, mpx, 6);
            var nct = new Texture2D(R, R, TextureFormat.RGBA32, true) { name = "ASB_InfAtlasC", wrapMode = TextureWrapMode.Clamp }; nct.SetPixels32(cpx); nct.Apply(true); Main.created.Add(nct);
            var nmr = new Texture2D(R, R, TextureFormat.RGBA32, true, true) { name = "ASB_InfAtlasMR", wrapMode = TextureWrapMode.Clamp }; nmr.SetPixels32(mpx); nmr.Apply(true); Main.created.Add(nmr);
            m.Clear(); if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, U); m.triangles = T; m.RecalculateBounds();
            BodyMat.mainTexture = nct; if (mr != null) BodyMat.SetTexture("_MetallicGlossMap", nmr); AtlasBase = (Color32[])cpx.Clone(); AtlasR = R; AtlasMain = nct; AtlasMRBase = (Color32[])mpx.Clone(); AtlasMR = mr != null ? nmr : null;
            AtlasUV = U.ToArray(); atlasDone = true;
            AtlasInfo = " 새UV 조각" + nc + " 정점" + vs.Length + "->" + V.Count + " " + sw.ElapsedMilliseconds + "ms";
        }
        static void Dilate(int S, bool[] has, Color32[] a, Color32[] b, int passes)
        {
            for (int pass = 0; pass < passes; pass++)
            {
                var nh = (bool[])has.Clone();
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                    {
                        int id = y * S + x; if (has[id]) continue;
                        for (int k = 0; k < 4; k++) { int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0); if (nx < 0 || ny < 0 || nx >= S || ny >= S) continue; int j = ny * S + nx; if (has[j]) { a[id] = a[j]; b[id] = b[j]; nh[id] = true; break; } }
                    }
                Array.Copy(nh, has, has.Length);
            }
        }
        static Color UnDB(Color32 c, bool lin) { return lin ? new Color(Mathf.GammaToLinearSpace(c.r / 255f) * 4.594794f, Mathf.GammaToLinearSpace(c.g / 255f) * 4.594794f, Mathf.GammaToLinearSpace(c.b / 255f) * 4.594794f) : new Color(c.r / 255f * 2f, c.g / 255f * 2f, c.b / 255f * 2f); }
        public static void ApplyMarble()
        {
            if (BodyMat == null || BodyMesh == null) return;
            if (MarbAtlas && !atlasDone) { try { MakeAtlas(); } catch (Exception e) { AtlasInfo = " 새UV 실패 " + e.Message; Debug.LogWarning("[ASB] 새 UV 실패 " + e); } }
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try { BuildStrands(BodyMesh); } catch (Exception e) { strands = null; Debug.LogWarning("[ASB] 줄기 실패 " + e); }
            int S = MarbSize; var det = new Color32[S * S]; var emi = new Color32[S * S]; var has = new bool[S * S]; var dep = new float[S * S]; int ovw = 0, ovk = 0;
            var ctr = BodyMesh.bounds.center;
            bool lin = QualitySettings.activeColorSpace == ColorSpace.Linear; int cov = 0;
            Func<float, byte> DB = f => { float val = lin ? Mathf.LinearToGammaSpace(f / 4.594794f) : f * 0.5f; return (byte)Mathf.Clamp(Mathf.RoundToInt(val * 255f), 0, 255); };
            var vs = BodyMesh.vertices; var uv = (AtlasUV != null && AtlasUV.Length == vs.Length) ? AtlasUV : BodyMesh.uv; var tr = BodyMesh.triangles; var ns = BodyMesh.normals; if (yTop == 0f) yTop = BodyMesh.bounds.max.y;
            for (int t = 0; t < tr.Length; t += 3)
            {
                int i0 = tr[t], i1 = tr[t + 1], i2 = tr[t + 2]; Vector2 a = uv[i0] * S, b = uv[i1] * S, c = uv[i2] * S;
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y); if (Mathf.Abs(area) < 1e-6f) continue;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y)))), y1 = Mathf.Min(S - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                for (int py = y0; py <= y1; py++) for (int px = x0; px <= x1; px++)
                    {
                        int id = py * S + px;
                        float sx = px + 0.5f, sy = py + 0.5f;
                        float w1 = ((sx - a.x) * (c.y - a.y) - (c.x - a.x) * (sy - a.y)) / area, w2 = ((b.x - a.x) * (sy - a.y) - (sx - a.x) * (b.y - a.y)) / area, w0 = 1f - w1 - w2;
                        if (w0 < -0.001f || w1 < -0.001f || w2 < -0.001f) continue;
                        var pos = vs[i0] * w0 + vs[i1] * w1 + vs[i2] * w2; var nrm = (ns[i0] * w0 + ns[i1] * w1 + ns[i2] * w2).normalized;
                        // 겹친 텍셀: 몸통 중심에서 더 먼(바깥쪽) 면이 이김
                        float dp = (pos - ctr).sqrMagnitude;
                        if (has[id]) { if (dp <= dep[id] + 1e-4f) { ovk++; continue; } ovw++; cov--; }
                        dep[id] = dp; Color f, em; Marble(pos, nrm, out f, out em);
                        det[id] = new Color32(DB(f.r), DB(f.g), DB(f.b), 255);
                        emi[id] = new Color32((byte)(em.r * 255f), (byte)(em.g * 255f), (byte)(em.b * 255f), 255); has[id] = true; cov++;
                    }
            }
            // 이음매 번짐 방지: 빈 칸을 이웃 값으로 4번 채움
            for (int pass = 0; pass < 6; pass++)
            {
                var nh = (bool[])has.Clone();
                for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
                    {
                        int id = y * S + x; if (has[id]) continue;
                        for (int k = 0; k < 4; k++) { int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0); if (nx < 0 || ny < 0 || nx >= S || ny >= S) continue; int j = ny * S + nx; if (has[j]) { det[id] = det[j]; emi[id] = emi[j]; nh[id] = true; break; } }
                    }
                has = nh;
            }
            var neutral = new Color32(DB(1f), DB(1f), DB(1f), 255);
            for (int i = 0; i < det.Length; i++) if (!has[i]) { det[i] = neutral; emi[i] = new Color32(0, 0, 0, 255); }
            if (mDet == null) { mDet = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "ASB_MarbDet", wrapMode = TextureWrapMode.Clamp }; Main.created.Add(mDet); }
            if (mEmi == null) { mEmi = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "ASB_MarbEmi", wrapMode = TextureWrapMode.Clamp }; Main.created.Add(mEmi); }
            if (mDet.width != S) { mDet.Resize(S, S); mEmi.Resize(S, S); }
            mDet.SetPixels32(det); mDet.Apply(true); mEmi.SetPixels32(emi); mEmi.Apply(true); DumpDet = mDet; DumpEmi = mEmi;
            if (AtlasMain != null && AtlasBase != null && AtlasUV != null)
            {
                // 디테일 곱하기 셰이더 변형이 게임에 없음 -> 무늬 색을 기본 색 그림에 직접 구움
                int R = AtlasR; var outp = new Color32[R * R];
                for (int y = 0; y < R; y++) for (int x = 0; x < R; x++)
                    {
                        float fx = (x + 0.5f) / R * S - 0.5f, fy = (y + 0.5f) / R * S - 0.5f; int x0 = Mathf.Clamp((int)Mathf.Floor(fx), 0, S - 1), y0 = Mathf.Clamp((int)Mathf.Floor(fy), 0, S - 1), x1 = Mathf.Min(x0 + 1, S - 1), y1 = Mathf.Min(y0 + 1, S - 1); float tx = Mathf.Clamp01(fx - x0), ty = Mathf.Clamp01(fy - y0);
                        Color d00 = UnDB(det[y0 * S + x0], lin), d10 = UnDB(det[y0 * S + x1], lin), d01 = UnDB(det[y1 * S + x0], lin), d11 = UnDB(det[y1 * S + x1], lin);
                        var df = Color.Lerp(Color.Lerp(d00, d10, tx), Color.Lerp(d01, d11, tx), ty);
                        Color bc = AtlasBase[y * R + x]; var lc = bc.linear; { float lum = lc.r * 0.3f + lc.g * 0.59f + lc.b * 0.11f; lc = Color.Lerp(lc, new Color(lum, lum, lum), BodyDesat); lc = Color.Lerp(lc, Color.white, BodyLift); } var rc = new Color(lc.r * df.r, lc.g * df.g, lc.b * df.b).gamma;
                        outp[y * R + x] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(rc.r * 255f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(rc.g * 255f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(rc.b * 255f), 0, 255), 255);
                    }
                AtlasMain.SetPixels32(outp); AtlasMain.Apply(true); BodyMat.mainTexture = AtlasMain;
                if (AtlasMR != null && AtlasMRBase != null && BodyMetal != lastMetal) { var mo = new Color32[AtlasMRBase.Length]; float km = BodyMetal < 0f ? 1f : BodyMetal; for (int i = 0; i < mo.Length; i++) { var c0 = AtlasMRBase[i]; mo[i] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(c0.r * km), 0, 255), c0.g, c0.b, c0.a); } AtlasMR.SetPixels32(mo); AtlasMR.Apply(true); lastMetal = BodyMetal; }
                BodyMat.SetTexture("_DetailAlbedoMap", null); BodyMat.DisableKeyword("_DETAILALBEDOMAP"); BodyMat.DisableKeyword("_DETAIL_MULX2");
            }
            else { BodyMat.SetTexture("_DetailAlbedoMap", mDet); BodyMat.EnableKeyword("_DETAILALBEDOMAP"); BodyMat.EnableKeyword("_DETAIL_MULX2"); }
            if (BodyGloss >= 0f && BodyMat.HasProperty("_GlossMapScale")) BodyMat.SetFloat("_GlossMapScale", BodyGloss); BodyMat.SetTexture("_EmissionMap", mEmi); BodyMat.EnableKeyword("_EMISSION"); BodyMat.SetColor("_EmissionColor", Color.white * MarbEmi); BodyMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            MarbInfo = "대리석 " + S + "px 칠함 " + cov + " " + sw.ElapsedMilliseconds + "ms 선형=" + lin + " 줄기 " + (strands == null ? -1 : strands.Count) + AtlasInfo + " 겹침 덮어씀" + ovw + " 유지" + ovk;
        }
        static bool FacePoint(Vector3 f, Vector2 uv, out Vector3 p, out Vector3 n)
        {
            // f: 면 바깥 방향(축), uv: 면 위 0~1 위치
            float x = Mathf.Lerp(FX0 + 0.12f, FX1 - 0.12f, uv.x), y = Mathf.Lerp(YLow + 0.12f, yTop - 0.12f, uv.y), z = Mathf.Lerp(FZ0 + 0.12f, FZ1 - 0.12f, uv.x);
            Vector3 o;
            if (Mathf.Abs(f.z) > 0.5f) o = new Vector3(x, y, f.z > 0 ? FZ1 + 1.5f : FZ0 - 1.5f);
            else if (Mathf.Abs(f.x) > 0.5f) o = new Vector3(f.x > 0 ? FX1 + 1.5f : FX0 - 1.5f, y, z);
            else o = new Vector3(x, yTop + 1.5f, Mathf.Lerp(FZ0 + 0.12f, FZ1 - 0.12f, uv.y));
            return Shoot(o, -f, 3f, out p, out n) && Vector3.Dot(n, f) > 0.8f && !InRing(p, n);
        }
        static Mesh Build(Mesh body)
        {
            V = new List<Vector3>(); C = new List<Color>(); U = new List<Vector2>(); T = new List<int>();
            var go = new GameObject("ASB_VeinProbe"); go.layer = 2; go.transform.position = new Vector3(0f, -5000f, 0f); probe = go.transform;
            mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = body; Physics.SyncTransforms();
            try
            {
                var r = new System.Random(Seed); yTop = body.bounds.max.y;
                string bevel = ""; { Vector3 bp, bn; float yF = yTop, xF = FX1;
                    for (float y = yTop; y > yTop - 0.4f; y -= 0.004f) if (Shoot(new Vector3(FX0 + 0.15f, y, FZ1 + 1.5f), Vector3.back, 3f, out bp, out bn) && bn.z > 0.985f) { yF = y; break; }
                    for (float x = FX1; x > FX1 - 0.4f; x -= 0.004f) if (Shoot(new Vector3(x, yTop + 1.5f, (FZ0 + FZ1) * 0.5f), Vector3.down, 3f, out bp, out bn) && bn.y > 0.985f) { xF = x; break; }
                    bevel = " 둥글기 위" + (yTop - yF).ToString("F3") + " 옆" + (FX1 - xF).ToString("F3"); InfoX = bevel; }
                // 1) 혈관(가장 아래에 깔림): 네 옆면 + 윗면
                foreach (var f in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up })
                    for (int j = 0; j < (f == Vector3.up ? 2 : VeinN); j++)
                    {
                        Vector3 p, n; if (!FacePoint(f, new Vector2((float)r.NextDouble(), (float)r.NextDouble()), out p, out n)) continue;
                        var tdir = Quaternion.AngleAxis((float)r.NextDouble() * 360f, n) * Vector3.ProjectOnPlane(f == Vector3.up ? Vector3.right : Vector3.up, n).normalized;
                        Wisp(r, p, n, tdir, 0.7f + (float)r.NextDouble() * 0.5f, j % 2 == 1);
                    }
                // 2) 모서리 선(2026-12-12 '각진 느낌' 수정): 세로 선이 위에서 둥근 호로 윗모서리에 이어지는 둥근 사각형 테두리.
                //    꼭짓점에서 세로 선이 두 호(가로·세로 방향)로 매끈하게 갈라짐. 한 점으로 모으지 않음
                float ph = (float)r.NextDouble() * 6.28f; float rc = EdgeR;
                var xs = new[] { FX0, FX1 }; var zs = new[] { FZ0, FZ1 };
                float cx = (FX0 + FX1) * 0.5f, cz = (FZ0 + FZ1) * 0.5f;
                // 큰 옆면(±z) 테두리: 왼쪽 세로 -> 호 -> 윗모서리 -> 호 -> 오른쪽 세로
                foreach (var z in zs)
                {
                    float sz = Mathf.Sign(z - cz); var aims = new List<Vector3>(); var dirs = new List<Vector3>();
                    for (float y = YLow + 0.02f; y < yTop - rc; y += 0.02f) { aims.Add(new Vector3(FX0, y, z)); dirs.Add(new Vector3(-1f, 0f, sz)); }
                    ArcPts(aims, dirs, new Vector3(FX0 + rc, yTop - rc, z), rc, 180f, 90f, sz, true);
                    for (float x = FX0 + rc; x <= FX1 - rc; x += 0.02f) { aims.Add(new Vector3(x, yTop, z)); dirs.Add(new Vector3(0f, 1f, sz)); }
                    ArcPts(aims, dirs, new Vector3(FX1 - rc, yTop - rc, z), rc, 90f, 0f, sz, true);
                    for (float y = yTop - rc; y > YLow + 0.02f; y -= 0.02f) { aims.Add(new Vector3(FX1, y, z)); dirs.Add(new Vector3(1f, 0f, sz)); }
                    EdgePath(aims, dirs, ph, true, true);
                }
                // 좁은 면(±x) 윗모서리: 꼭짓점 앞에서 부드럽게 사라짐(세 갈래 교차 없앰)
                foreach (var x in xs)
                {
                    float sx = Mathf.Sign(x - cx); var aims = new List<Vector3>(); var dirs = new List<Vector3>();
                    for (float z = FZ0 + rc + EdgeGap; z <= FZ1 - rc - EdgeGap; z += 0.02f) { aims.Add(new Vector3(x, yTop, z)); dirs.Add(new Vector3(sx, 1f, 0f)); }
                    EdgePath(aims, dirs, ph, true, true);
                }
                // 3) 균열: 구슬 고리 바깥에서 시작, 표면을 따라 걸으며 모서리를 넘어 휘감음
                var ang = new[] { 62f, 196f, 292f, 128f, 18f, 245f };
                for (int i = 0; i < Mathf.Min(Cracks, ang.Length); i++)
                {
                    float a0 = (ang[i] + ((float)r.NextDouble() - 0.5f) * 14f) * Mathf.Deg2Rad; var dir = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
                    var st = RingC + new Vector2(dir.x, dir.y) * (RingR + 0.01f);
                    Vector3 p, n; if (!Shoot(new Vector3(st.x, st.y, FZ1 + 1.5f), Vector3.back, 3f, out p, out n) || InRing(p, n)) continue;
                    bool rev = r.NextDouble() < 0.4; Crack(r, p, n, dir, 0.75f + (float)r.NextDouble() * 0.35f, CrackW, rev ? 1f : 0f, rev ? 0.1f : 1f, 0);
                }
                // 반대 옆면·뒷면에도 하나씩(작게). 2026-12-12 사용자 '균열 빼자' -> Cracks 0이면 모두 안 그림
                if (Cracks > 0) foreach (var f in new[] { Vector3.back, Vector3.left })
                {
                    Vector3 p, n; if (!FacePoint(f, new Vector2(0.3f + (float)r.NextDouble() * 0.4f, 0.55f + (float)r.NextDouble() * 0.3f), out p, out n)) continue;
                    var tdir = Quaternion.AngleAxis(-60f - (float)r.NextDouble() * 60f, n) * Vector3.ProjectOnPlane(Vector3.up, n).normalized;
                    Crack(r, p, n, tdir, 0.45f, CrackW * 0.7f, 0.2f, 0.9f, 1);
                }
            }
            finally { Object.DestroyImmediate(go); }
            var m = new Mesh { name = "ASB_VeinMesh" }; if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(V); m.SetColors(C); m.SetUVs(0, U); m.SetTriangles(T, 0); m.RecalculateBounds(); Main.created.Add(m);
            Info = "무늬 정점 " + V.Count + " 삼각형 " + (T.Count / 3) + InfoX;
            V = null; C = null; U = null; T = null; mc = null; probe = null; return m;
        }
    }

    // 2026-12-11 Meshy 모델(태양광·무한 동력·에너지원). GLB를 미리 풀어 둔 모양 파일(asb_*.bin) + 색 그림(_c.jpg) + 금속·매끈함 그림(_mr.png)
    public static class AsbModels
    {
        public class M { public Mesh mesh; public Material mat; public Vector3 size; public float minY; public Rect foot; }
        static readonly Dictionary<string, M> cache = new Dictionary<string, M>();
        static float F(byte[] b, int o) { return BitConverter.ToSingle(b, o); }
        static Texture2D Tex(string file)
        {
            byte[] b = null; try { b = Main.instance.GetEmbeddedFileBytes(file); } catch { }
            if (b == null) return null; var t = new Texture2D(2, 2, TextureFormat.RGBA32, true); if (!t.LoadImage(b)) return null; t.name = "ASB_" + file; Main.created.Add(t); return t;
        }
        public static M Get(string id)
        {
            M m; if (cache.TryGetValue(id, out m)) return m; m = null;
            try
            {
                byte[] bin = null; try { bin = Main.instance.GetEmbeddedFileBytes("asb_" + id + ".bin"); } catch { }
                if (bin != null)
                {
                    int n = BitConverter.ToInt32(bin, 0), ni = BitConverter.ToInt32(bin, 4), o = 8;
                    var v = new Vector3[n]; var nr = new Vector3[n]; var uv = new Vector2[n];
                    for (int i = 0; i < n; i++) { v[i] = new Vector3(F(bin, o), F(bin, o + 4), F(bin, o + 8)); nr[i] = new Vector3(F(bin, o + 12), F(bin, o + 16), F(bin, o + 20)); uv[i] = new Vector2(F(bin, o + 24), F(bin, o + 28)); o += 32; }
                    var tri = new int[ni]; for (int i = 0; i < ni; i++) { tri[i] = BitConverter.ToInt32(bin, o); o += 4; }
                    var mesh = new Mesh { name = "ASB_M_" + id }; if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.vertices = v; mesh.normals = nr; mesh.uv = uv; mesh.triangles = tri; mesh.RecalculateBounds(); Main.created.Add(mesh);
                    var mat = new Material(Shader.Find("Standard")) { name = "ASB_Mat_" + id };
                    var ct = Tex("asb_" + id + "_c.jpg"); if (ct != null) mat.mainTexture = ct;
                    var mr = Tex("asb_" + id + "_mr.png");
                    if (mr != null)
                    {
                        // glTF: G=거칠기, B=금속 -> Standard: R=금속, A=매끈함
                        var px = mr.GetPixels32(); for (int i = 0; i < px.Length; i++) { byte met = px[i].b, rough = px[i].g; px[i] = new Color32(met, met, met, (byte)(255 - rough)); }
                        mr.SetPixels32(px); mr.Apply(true); mat.SetTexture("_MetallicGlossMap", mr); mat.EnableKeyword("_METALLICGLOSSMAP"); mat.SetFloat("_GlossMapScale", 0.9f);
                    }
                    if (id == "inf") { AsbVeins.BodyMat = mat; AsbVeins.BodyMesh = mesh; try { AsbVeins.ApplyMarble(); } catch (Exception e) { Debug.LogWarning("[ASB] 대리석 실패 " + e); } }
                    if (id == "solar")
                    {
                        var et = Tex("asb_solar_e.png");
                        if (et != null) { mat.SetTexture("_EmissionMap", et); mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Color.black); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                    }
                    Main.created.Add(mat);
                    m = new M { mesh = mesh, mat = mat, size = mesh.bounds.size, minY = mesh.bounds.min.y };
                    {
                        float y0 = mesh.bounds.min.y + mesh.bounds.size.y * 0.08f, y1 = mesh.bounds.min.y + mesh.bounds.size.y * 0.20f; float ax = 1e9f, bx = -1e9f, az = 1e9f, bz = -1e9f;
                        foreach (var p in v) if (p.y >= y0 && p.y <= y1) { ax = Mathf.Min(ax, p.x); bx = Mathf.Max(bx, p.x); az = Mathf.Min(az, p.z); bz = Mathf.Max(bz, p.z); }
                        m.foot = bx > ax ? Rect.MinMaxRect(ax, az, bx, bz) : Rect.MinMaxRect(mesh.bounds.min.x, mesh.bounds.min.z, mesh.bounds.max.x, mesh.bounds.max.z);
                        // 무한 동력: 앞쪽 손잡이 두 개(x 0.62~0.69)가 밑바닥 단면에 섞여 몸통이 작아졌음 -> 몸통만
                        if (id == "inf") m.foot = Rect.MinMaxRect(-0.688f, -0.420f, 0.613f, 0.291f);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[ASB] 모델 읽기 실패 " + id + ": " + e.Message); }
            cache[id] = m; if (m != null) Main.ApplyTermDefs(id); return m;
        }
    }

    // 태양광 패널 초록 네온(2026-12-11): 해가 떠 충전 중이면 패널 선이 천천히 숨쉬듯 빛나고, 가득 차면 은은하게 고정, 밤·비면 서서히 꺼짐. 재질 발광만 바꿔서 추가 물체·그림 없음
    public class AsbSolarNeon : MonoBehaviour
    {
        Renderer r; MaterialPropertyBlock mpb; Battery bat; bool searched; float phase, cur = -1f, sent = -1f;
        void Start() { r = GetComponent<Renderer>(); mpb = new MaterialPropertyBlock(); phase = Random.value * 6f; }
        void Update()
        {
            if (r == null || (!r.isVisible && Main.NeonForce < 0f)) return;
            if (!searched) { bat = GetComponentInParent<Battery>(); searched = true; }
            float target;
            if (bat != null)
            {
                var inst = bat.BatterySlotIsEmpty ? null : bat.GetBatteryInstance();
                bool ours = inst != null && inst.UniqueIndex == Main.ItemIndex;
                if (!ours || !SolarCharger.Charging) target = 0f;
                else if (inst.Uses >= inst.baseItem.MaxUses) target = Main.NeonFull;
                else target = Main.NeonLow + (Main.NeonHigh - Main.NeonLow) * (0.5f + 0.5f * Mathf.Sin(Time.time * Main.NeonSpeed + phase));
            }
            else target = SolarCharger.Charging ? Main.NeonFull : 0f;
            if (Main.NeonForce >= 0f) target = Main.NeonForce;
            cur = cur < 0f ? target : Mathf.MoveTowards(cur, target, Time.deltaTime * 0.8f);
            if (Mathf.Abs(cur - sent) < 0.004f) return;
            sent = cur; r.GetPropertyBlock(mpb); mpb.SetColor("_EmissionColor", Main.NeonColor * (cur * Main.NeonMul)); r.SetPropertyBlock(mpb);
        }
    }
    // 바꾼 모델 정보(다시 맞출 때 씀)
    public class AsbGlbTag : MonoBehaviour { public string id; public Vector3 up; public string info; }

    // 2026-12-12 고급 유리: 보는 방향에 따라 가장자리만 빛나는 테두리(프레넬). 정점 색을 매 프레임 계산

    // 2026-12-12 자동 업데이트(RMF와 같은 방식): extras/solar-battery/version.txt 를 읽어 더 새 버전이면 그 버전 릴리스(rmb-v<버전>)의 rmod를 받아 교체
    public static class AsbAutoUpdate
    {
        public const string VersionUrl = "https://raw.githubusercontent.com/ge-onu/raft-more-foods/main/extras/solar-battery/version.txt";
        public static string FileUrlFor(string version) { return "https://github.com/ge-onu/raft-more-foods/releases/download/rmb-v" + version + "/AdvancedSolarBattery.rmod"; }
        public static string Status = "";
        static bool Newer(string local, string remote) { try { return new Version(remote.Trim()) > new Version(local.Trim()); } catch { return false; } }
        static HNotification Notify(string text, bool spinning = false, int close = 12)
        {
            HNotification n = null;
            try { if (HNotify.instance != null) n = HNotify.instance.AddNotification(spinning ? HNotify.NotificationType.spinning : HNotify.NotificationType.normal, text, close); } catch { }
            Debug.Log("[ASB] " + text); return n;
        }
        static HNotification Busy;
        public static void CloseBusy() { try { if (Busy != null) Busy.Close(); } catch { } Busy = null; }
        public static System.Collections.IEnumerator Run(string localVersion)
        {
            yield return new WaitForSecondsRealtime(6f);
            string remote = null;
            using (var req = UnityEngine.Networking.UnityWebRequest.Get(VersionUrl + "?t=" + DateTime.UtcNow.Ticks))
            {
                req.timeout = 15; yield return req.SendWebRequest();
                if (req.result != UnityEngine.Networking.UnityWebRequest.Result.Success) { Status = "확인 실패: " + req.error; Debug.LogWarning("[ASB] 업데이트 확인 실패: " + req.error); yield break; }
                remote = req.downloadHandler.text.Trim();
            }
            if (!Newer(localVersion, remote)) { Status = "최신 버전 (" + localVersion + ")"; Debug.Log("[ASB] 업데이트 확인: 최신 버전 " + localVersion + " (서버 " + remote + ")"); yield break; }
            string busyText = Main.Lang("Raft More Batteries 새 버전 " + remote + " 받는 중", "Raft More Batteries: downloading " + remote);
            Busy = Notify(busyText + "...", true, 900);
            var mods = HLib.path_modsFolder; var tmp = System.IO.Path.Combine(mods, "AdvancedSolarBattery.rmod.download");
            using (var req = new UnityEngine.Networking.UnityWebRequest(FileUrlFor(remote), "GET"))
            {
                req.downloadHandler = new UnityEngine.Networking.DownloadHandlerFile(tmp) { removeFileOnAbort = true }; req.timeout = 600;
                var op = req.SendWebRequest();
                while (!op.isDone) { try { if (Busy != null) Busy.SetText(busyText + " " + (int)(req.downloadProgress * 100f) + "%"); } catch { } yield return new WaitForSecondsRealtime(0.5f); }
                if (req.result != UnityEngine.Networking.UnityWebRequest.Result.Success) { CloseBusy(); Status = "받기 실패: " + req.error; Debug.LogWarning("[ASB] 새 버전 받기 실패: " + req.error); Notify(Main.Lang("배터리 모드 업데이트 받기 실패", "Battery mod update download failed")); Notify(Main.Lang("다음에 켤 때 다시 시도해요", "Will retry next launch")); yield break; }
            }
            CloseBusy();
            try
            {
                var info = new System.IO.FileInfo(tmp); bool ok = info.Exists && info.Length > 300000;
                if (ok) using (var fsr = System.IO.File.OpenRead(tmp)) { ok = fsr.ReadByte() == 'P' && fsr.ReadByte() == 'K'; }
                if (!ok) { System.IO.File.Delete(tmp); throw new Exception("받은 파일이 올바르지 않아요"); }
                var target = System.IO.Directory.GetFiles(mods, "*.rmod").FirstOrDefault(p => System.IO.Path.GetFileName(p).ToLowerInvariant().Contains("advancedsolarbattery")) ?? System.IO.Path.Combine(mods, "AdvancedSolarBattery.rmod");
                System.IO.File.Copy(tmp, target, true); System.IO.File.Delete(tmp);
                Status = "새 버전 " + remote + " 받음";
                Notify(Main.Lang("배터리 모드 " + remote + " 받음", "Battery mod " + remote + " downloaded"), false, 30);
                Notify(Main.Lang("게임을 다시 켜면 적용돼요", "Restart the game to apply"), false, 30);
                Notify(Main.Lang("같이 하는 사람도 다시 켜야 해요", "Co-op partners must restart too"), false, 30);
            }
            catch (Exception e) { Status = "바꾸기 실패: " + e.Message; Debug.LogWarning("[ASB] 새 버전으로 바꾸지 못함: " + e.Message); Notify(Main.Lang("배터리 모드 업데이트 설치 실패", "Battery mod update install failed"), false, 15); }
        }
    }

    public class AsbFresnel : MonoBehaviour
    {
        public static float FresK = 0.6f, FresP = 4f, FresMin = 0f, FresCol = 1f, FresMax = 0.6f; public bool maskOnly;
        Mesh m; Vector3[] vs, ns; Color[] cs; MeshRenderer mr; int skip;
        void Start() { var mf = GetComponent<MeshFilter>(); m = Instantiate(mf.sharedMesh); mf.sharedMesh = m; vs = m.vertices; ns = m.normals; cs = new Color[vs.Length]; mr = GetComponent<MeshRenderer>(); }
        static readonly List<AsbFresnel> all = new List<AsbFresnel>(); static bool hooked;
        void OnEnable() { all.Add(this); if (!hooked) { Camera.onPreCull += PreCull; hooked = true; } }
        void OnDisable() { all.Remove(this); }
        static void PreCull(Camera cam) { if (cam == null) return; for (int i = 0; i < all.Count; i++) if (all[i] != null) all[i].ForCam(cam); }
        void ForCam(Camera cam)
        {
            if (m == null || mr == null) return;
            if (((1 << gameObject.layer) & cam.cullingMask) == 0) return;
            var cp = transform.InverseTransformPoint(cam.transform.position);
            for (int i = 0; i < vs.Length; i++)
            {
                var v = (cp - vs[i]).normalized; float dr = Vector3.Dot(ns[i], v), d = Mathf.Clamp01(dr);
                float face = Mathf.Clamp01(dr * 10f); // 뒤를 향한 면은 투명(양면 셰이더라 안쪽 벽이 비쳐 보였음)
                if (maskOnly) { cs[i] = new Color(1f, 1f, 1f, face); continue; }
                float f = Mathf.Clamp01(Mathf.Pow(1f - d, FresP) * FresK + FresMin) * face;
                float t = 0.5f + 0.5f * Mathf.Sin(Mathf.Atan2(vs[i].y, vs[i].x) * 1.5f);
                var c = Color.Lerp(Color.Lerp(new Color(0.75f, 1f, 0.97f), new Color(0.92f, 0.82f, 1f), t), Color.Lerp(new Color(0.15f, 1f, 0.88f), new Color(0.66f, 0.35f, 1f), t), FresCol); c.a = Mathf.Min(f, FresMax); cs[i] = c;
            }
            m.colors = cs;
        }
    }

    public class AsbOrb : MonoBehaviour
    {
        public static List<GameObject> spawned = new List<GameObject>();
        static Material orbMat, haloMat; static Mesh orbMesh; static Texture2D orbTex, haloTex; static int lastFrame = -1; public static string haloShader = "";
        static readonly Color Teal = new Color(0.15f, 0.95f, 0.85f), Violet = new Color(0.62f, 0.3f, 1f);
        Transform halo; float spinSpeed = 12f; public bool animate = true; public int variant;
        static Material[] vMats = new Material[3]; static readonly float[] vEmi = { 1.5f, 0.75f, 1.1f }, vBreath = { 0.6f, 0.25f, 0.35f };
        // 0 지금 그대로, 1 은은(채도·빛 줄임), 2 깊은 유리(어두운 바탕 + 밝은 빛줄기만 빛남)
        static Material VarMat(int v)
        {
            Init(); if (v <= 0) return orbMat; if (vMats[v] != null) return vMats[v];
            var src = orbTex.GetPixels(); var em = new Color[src.Length]; var al = new Color[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var c = src[i]; float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f; var gray = new Color(l, l, l);
                if (v == 1) { var d = Color.Lerp(c, gray, 0.35f); d = new Color(Mathf.Pow(d.r, 1.5f), Mathf.Pow(d.g, 1.5f), Mathf.Pow(d.b, 1.5f)); em[i] = d; al[i] = d * 0.6f; }
                else { float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.95f, l)); var d = Color.Lerp(c, gray, 0.2f); em[i] = new Color(d.r * k, d.g * k, d.b * k); al[i] = Color.Lerp(new Color(0.02f, 0.025f, 0.07f), c * 0.25f, 0.35f); }
                em[i].a = 1f; al[i].a = 1f;
            }
            var te = new Texture2D(orbTex.width, orbTex.height, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "ASB_OrbEmi" + v }; te.SetPixels(em); te.Apply();
            var ta = new Texture2D(orbTex.width, orbTex.height, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "ASB_OrbAlb" + v }; ta.SetPixels(al); ta.Apply();
            var m = new Material(orbMat) { name = "ASB_OrbMat" + v, mainTexture = ta }; m.color = Color.white; m.SetTexture("_EmissionMap", te); m.SetColor("_EmissionColor", Color.white * vEmi[v]);
            m.SetFloat("_Glossiness", v == 2 ? 0.96f : 0.9f); vMats[v] = m; return m;
        }
        static Shader FindAny(params string[] names) { foreach (var n in names) { var s = Shader.Find(n); if (s != null) { haloShader = n; return s; } } return null; }
        public static void Init()
        {
            if (orbMat != null) return;
            orbTex = new Texture2D(2, 2, TextureFormat.RGBA32, true); orbTex.name = "ASB_OrbTex";
            byte[] b = null; try { b = Main.instance.GetEmbeddedFileBytes("asb_orb.png"); } catch { }
            if (b != null) orbTex.LoadImage(b); orbTex.wrapMode = TextureWrapMode.Clamp;
            orbMat = new Material(Shader.Find("Standard")); orbMat.name = "ASB_OrbMat"; orbMat.mainTexture = orbTex; orbMat.color = new Color(0.35f, 0.35f, 0.4f);
            orbMat.SetFloat("_Metallic", 0f); orbMat.SetFloat("_Glossiness", 0.92f);
            orbMat.EnableKeyword("_EMISSION"); orbMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            orbMat.SetTexture("_EmissionMap", orbTex); orbMat.SetColor("_EmissionColor", Color.white * 1.5f);
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Sphere); var srcMesh = tmp.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(tmp);
            orbMesh = Object.Instantiate(srcMesh); orbMesh.name = "ASB_OrbMesh"; var vs = orbMesh.vertices; var uv = new Vector2[vs.Length];
            for (int i = 0; i < vs.Length; i++) uv[i] = new Vector2(vs[i].x + 0.5f, vs[i].y + 0.5f); // 앞에서 비추듯(앞뒤 같은 무늬)
            orbMesh.uv = uv;
            int N = 128; haloTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ASB_HaloTex" }; var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f; float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.4f); var c = Color.Lerp(Teal, Violet, 0.5f + 0.5f * Mathf.Sin(Mathf.Atan2(dy, dx) * 2f)); c.a = a; px[y * N + x] = c;
            }
            haloTex.SetPixels(px); haloTex.Apply();
            var hs = FindAny("Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive", "Sprites/Default");
            haloMat = new Material(hs) { name = "ASB_HaloMat", mainTexture = haloTex };
            if (haloMat.HasProperty("_TintColor")) haloMat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.35f));
            if (haloMat.HasProperty("_Color")) haloMat.SetColor("_Color", new Color(1f, 1f, 1f, 0.45f));
        }
        // ---- 2026-12-12 유리구슬(에너지원): 투명 유리 껍질 + 안쪽 에너지 핵(돎) + 반대로 감도는 옅은 기운 + 유리 테두리 빛 ----
        public static bool InfGlass = true; public static float GCore = 0.9f, GWisp = 1.0f, GShellA = -1f, GRimA = 0.9f, GShellS = 1.12f, GRimK = 0f, GRimP = 6f, GRimStart = 0.7f, GLineK = 0f, GHlK = 0.25f, GHlS = 3f, GArcK = 0.5f, GGloss = 0f; public static int GRimMode = 3, GAdd = 1;
        static Material gShell, gWisp, gRim, gFres; static Texture2D gRimTex; Transform wisp; bool rimMode;
        public static void ResetGlass() { gShell = null; gWisp = null; gRim = null; gFres = null; }
        static Material MakeTransparentStd(Color c, float gloss)
        {
            var m = new Material(Shader.Find("Standard")) { name = "ASB_GlassShell" }; m.color = c; m.SetFloat("_Metallic", 0f); m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Mode", 3f); m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHABLEND_ON"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.renderQueue = 3001; return m;
        }
        static void InitGlass()
        {
            Init(); if (gShell != null) return;
            gShell = MakeTransparentStd(new Color(0.85f, 0.95f, 1f, GShellA), GGloss);
            var addSh = FindAny("Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive", "Sprites/Default");
            gWisp = new Material(addSh) { name = "ASB_GlassWisp", mainTexture = orbTex }; gWisp.renderQueue = 3000;
            if (gWisp.HasProperty("_TintColor")) gWisp.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.32f));
            // 유리 테두리: 가운데 투명, 가장자리 얇게 밝음(프레넬 흉내) + 왼쪽 위 하이라이트
            int N = 256; gRimTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "ASB_GlassRim" }; var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
                float rim = d > 1f ? Mathf.Clamp01(1f - (d - 1f) / 0.025f) : Mathf.Pow(Mathf.Clamp01((d - GRimStart) / (1f - GRimStart)), GRimP) * GRimK / 0.8f;
                rim += GLineK * Mathf.Exp(-Mathf.Pow((d - 0.965f) / 0.018f, 2f)); // 가장자리 얇은 빛 선(고급 유리)
                float hl = Mathf.Exp(-(Mathf.Pow((dx + 0.38f) / (0.20f / GHlS), 2f) + Mathf.Pow((dy - 0.45f) / (0.12f / GHlS), 2f))) * GHlK; // 왼쪽 위 반사
                float hl2 = Mathf.Exp(-(Mathf.Pow((dx - 0.42f) / (0.08f / GHlS), 2f) + Mathf.Pow((dy + 0.5f) / (0.05f / GHlS), 2f))) * 0.35f * GHlK / 0.9f; // 오른쪽 아래 작은 반사
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg; float am = Mathf.Exp(-Mathf.Pow(Mathf.DeltaAngle(ang, 132f) / 22f, 2f));
                hl += GArcK * am * Mathf.Exp(-Mathf.Pow((d - 0.80f) / 0.028f, 2f)); // 왼쪽 위 휘어진 반사 줄
                var tint = Color.Lerp(new Color(0.75f, 1f, 0.97f), new Color(0.9f, 0.8f, 1f), 0.5f + 0.5f * Mathf.Sin(Mathf.Atan2(dy, dx) * 1.5f));
                float a = Mathf.Clamp01(rim * 0.8f + hl + hl2); if (d > 1.03f) a = 0f;
                var c = Color.Lerp(tint, Color.white, Mathf.Clamp01(hl * 1.2f + hl2)); c.a = a; px[y * N + x] = c;
            }
            gRimTex.SetPixels(px); gRimTex.Apply(true);
            gRim = new Material(Shader.Find("Sprites/Default")) { name = "ASB_GlassRimMat", mainTexture = gRimTex }; gRim.renderQueue = 3002; gRim.color = new Color(1f, 1f, 1f, GRimA);
            if (GAdd == 1) { gRim = new Material(addSh) { name = "ASB_GlassRimAdd", mainTexture = gRimTex }; gRim.renderQueue = 3002; if (gRim.HasProperty("_TintColor")) gRim.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f * GRimA)); }
        }
        static GameObject Ball(string name, Transform parent, float s, Material m, int layer)
        {
            var g = new GameObject(name); g.layer = layer; g.transform.SetParent(parent, false); g.transform.localScale = Vector3.one * s;
            g.AddComponent<MeshFilter>().sharedMesh = orbMesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; return g;
        }
        public static GameObject MakeGlass(float diameter, Transform parent, Vector3 worldPos)
        {
            InitGlass();
            var go = new GameObject("ASB_GlassOrb"); go.transform.position = worldPos; if (parent != null) go.transform.SetParent(parent, true);
            go.transform.localScale = Vector3.one * diameter; int L = go.layer;
            var core = Ball("ASB_GlassCore", go.transform, GCore, orbMat, L);
            var w = Ball("ASB_GlassWisp", go.transform, GWisp, gWisp, L); w.transform.localRotation = Quaternion.Euler(20f, 40f, 0f);
            if (GWisp <= 0.01f) w.SetActive(false);
            if (GShellA >= 0f) Ball("ASB_GlassShell", go.transform, GShellS, gShell, L); // 음수면 회색 껍질 없음
            Transform haloT = null;
            if (GRimMode == 0)
            {
                var hq = GameObject.CreatePrimitive(PrimitiveType.Quad); hq.name = "ASB_GlassRim"; Object.Destroy(hq.GetComponent<Collider>());
                hq.transform.SetParent(go.transform, false); hq.transform.localScale = Vector3.one * 1.03f; var hr = hq.GetComponent<MeshRenderer>(); hr.sharedMaterial = gRim;
                hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; hr.receiveShadows = false; haloT = hq.transform;
            }
            else if (GRimMode == 2) Ball("ASB_GlassSkin", go.transform, GShellS * 1.004f, gRim, L); // 유리 테두리·반사를 껍질 표면에 붙임(창에 반쯤 박힌 구슬용)
            else if (GRimMode == 3)
            {
                var sk = Ball("ASB_GlassSkin", go.transform, GShellS * 1.004f, gRim, L); sk.AddComponent<AsbFresnel>().maskOnly = true; // 반사(하이라이트)만, 뒷면 가림
                if (gFres == null)
                {
                    if (GAdd == 1) { gFres = new Material(FindAny("Legacy Shaders/Particles/Additive", "Particles/Additive", "Mobile/Particles/Additive", "Sprites/Default")) { name = "ASB_GlassFresAdd" }; if (gFres.HasProperty("_TintColor")) gFres.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f)); }
                    else gFres = new Material(Shader.Find("Sprites/Default")) { name = "ASB_GlassFresMat" };
                    gFres.renderQueue = 3003;
                }
                var fz = Ball("ASB_GlassFresnel", go.transform, GShellS * 1.006f, gFres, L); fz.AddComponent<AsbFresnel>();
            }
            var orb = go.AddComponent<AsbOrb>(); orb.halo = haloT; orb.wisp = w.transform; orb.rimMode = true;
            return go;
        }
        public static GameObject Make(float diameter, Transform parent, Vector3 worldPos, int v = 0)
        {
            Init(); var vm = VarMat(v);
            var go = new GameObject("ASB_Orb"); go.transform.position = worldPos; if (parent != null) go.transform.SetParent(parent, true);
            go.transform.localScale = Vector3.one * diameter;
            go.AddComponent<MeshFilter>().sharedMesh = orbMesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = vm;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            var orb = go.AddComponent<AsbOrb>(); orb.variant = v;
            var hq = GameObject.CreatePrimitive(PrimitiveType.Quad); hq.name = "ASB_OrbHalo"; Object.Destroy(hq.GetComponent<Collider>());
            hq.transform.SetParent(go.transform, false); hq.transform.localScale = Vector3.one * (v == 0 ? 2.4f : v == 1 ? 1.9f : 1.7f); var hr = hq.GetComponent<MeshRenderer>(); hr.sharedMaterial = haloMat;
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; hr.receiveShadows = false; orb.halo = hq.transform;
            return go;
        }
        void Update()
        {
            if (!animate) return;
            if (rimMode) { if (wisp != null) wisp.Rotate(0f, -spinSpeed * 1.6f * Time.deltaTime, spinSpeed * 0.7f * Time.deltaTime, Space.Self); if (transform.childCount > 0) transform.GetChild(0).Rotate(0f, 0f, spinSpeed * 1.2f * Time.deltaTime, Space.Self); }
            else transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime, Space.Self); // 소용돌이가 제자리에서 천천히 돎
            if (lastFrame != Time.frameCount) // 재질은 함께 쓰므로 한 화면에 한 번만
            {
                lastFrame = Time.frameCount; float br = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.1f);
                orbMat.SetColor("_EmissionColor", Color.white * (1.15f + 0.6f * br)); AsbVeins.Tick(br);
                for (int k = 1; k < vMats.Length; k++) if (vMats[k] != null) vMats[k].SetColor("_EmissionColor", Color.white * (vEmi[k] + vBreath[k] * (br - 0.5f)));
                if (haloMat.HasProperty("_TintColor")) haloMat.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.22f + 0.2f * br));
            }
            var cam = Camera.main; var who = ComponentManager<Network_Player>.Value; if (who != null && who.Camera != null) cam = who.Camera;
            if (rimMode && halo != null && cam != null) { var dc = (cam.transform.position - transform.position).normalized; halo.position = transform.position + dc * (transform.lossyScale.x * 0.5f); halo.rotation = Quaternion.LookRotation(halo.position - cam.transform.position); halo.localScale = Vector3.one * 1.03f; }
            else if (halo != null && cam != null) { halo.position = transform.position + (transform.position - cam.transform.position).normalized * (transform.lossyScale.x * 0.3f); halo.rotation = Quaternion.LookRotation(halo.position - cam.transform.position); }
        }
        public static string Spawn()
        {
            Clear();
            var who = ComponentManager<Network_Player>.Value; var cam = who != null && who.Camera != null ? who.Camera : Camera.main; if (cam == null) return "ORB 카메라 없음";
            var fwd = cam.transform.forward; fwd.y = 0; fwd.Normalize(); var right = Vector3.Cross(Vector3.up, fwd);
            var raftT = ComponentManager<Raft>.Value != null ? ComponentManager<Raft>.Value.transform : null;
            var basePos = cam.transform.position + fwd * 0.9f + Vector3.down * 0.25f;
            var list = new List<GameObject>();
            for (int v = 0; v < 3; v++) list.Add(Make(0.26f, raftT, basePos + fwd * 0.2f + right * ((v - 1) * 0.36f), v)); // 왼쪽부터 A 지금, B 은은, C 깊은 유리
            list.Add(Make(0.13f, raftT, basePos + fwd * 0.2f + right * 0.62f, 2)); // C 실제 크기
            foreach (var g in list) g.transform.rotation = Quaternion.LookRotation(-(cam.transform.position - g.transform.position).normalized) ; // 무늬 면이 나를 보게(앞 = -z 쪽)
            spawned.AddRange(list);
            return "ORB " + list.Count + "개 셰이더=" + haloShader + " 그림=" + (orbTex != null ? orbTex.width + "x" + orbTex.height : "없음");
        }
        // orbmany N : A 구슬 N개를 앞쪽에 격자로(배터리 N개 상황 시험)
        public static string SpawnMany(int n)
        {
            Clear();
            var who = ComponentManager<Network_Player>.Value; var cam = who != null && who.Camera != null ? who.Camera : Camera.main; if (cam == null) return "ORB 카메라 없음";
            var fwd = cam.transform.forward; fwd.y = 0; fwd.Normalize(); var right = Vector3.Cross(Vector3.up, fwd);
            var raftT = ComponentManager<Raft>.Value != null ? ComponentManager<Raft>.Value.transform : null;
            int cols = 5; var basePos = cam.transform.position + fwd * 1.3f + Vector3.down * 0.45f;
            for (int i = 0; i < n; i++)
            {
                int c = i % cols, r = i / cols;
                var g = Make(0.13f, raftT, basePos + right * ((c - (cols - 1) * 0.5f) * 0.32f) + fwd * (r * 0.32f) + Vector3.up * (r * 0.06f), 0);
                g.transform.rotation = Quaternion.LookRotation(-(cam.transform.position - g.transform.position).normalized); spawned.Add(g);
            }
            return "ORB " + n + "개";
        }
        public static void Clear() { foreach (var g in spawned) if (g != null) Object.Destroy(g); spawned.Clear(); }
        // fpsm 초 : 평균 화면 속도와 가장 느린 장면을 RMF_shots/fps.txt 에
        public static System.Collections.IEnumerator Fps(float sec)
        {
            float t0 = Time.realtimeSinceStartup; int n = 0; float worst = 0f;
            while (Time.realtimeSinceStartup - t0 < sec) { yield return null; n++; if (Time.unscaledDeltaTime > worst) worst = Time.unscaledDeltaTime; }
            float el = Time.realtimeSinceStartup - t0;
            System.IO.File.WriteAllText(System.IO.Path.Combine(Main.ShotDir, "fps.txt"), "평균 " + (n / el).ToString("F1") + "fps, 가장 느린 장면 " + (worst * 1000f).ToString("F1") + "ms, " + n + "장");
        }
    }
    public class AsbFxTest : MonoBehaviour
    {
        public static List<GameObject> spawned = new List<GameObject>();
        public int mode; Material mat; Texture2D emi; Light lt; Color32[] px; float[] mask, along; int W = 128, H = 256; float seed;
        static readonly Color Teal = new Color(0.15f, 0.95f, 0.85f), Violet = new Color(0.62f, 0.3f, 1f), Green = new Color(0.3f, 1f, 0.55f);
        public static Shader Std() { return Shader.Find("Standard"); }
        public void Setup(int m)
        {
            mode = m; seed = m * 13.7f;
            var rend = GetComponent<Renderer>();
            mat = new Material(Std()); rend.material = mat;
            // 바탕: 짙은 흑요석/짙은 남색
            var alb = new Texture2D(W, H, TextureFormat.RGBA32, true); var ap = new Color32[W * H];
            mask = new float[W * H]; along = new float[W * H];
            var pts = new Vector2[16]; var rnd = new System.Random(7 + m); for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble());
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                float u = x / (float)W, v = y / (float)H; float d1 = 9, d2 = 9; int c1 = 0;
                for (int i = 0; i < pts.Length; i++)
                {
                    float dx = Mathf.Abs(u - pts[i].x); dx = Mathf.Min(dx, 1 - dx); float dy = (v - pts[i].y) * 2f; float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < d1) { d2 = d1; d1 = d; c1 = i; } else if (d < d2) d2 = d;
                }
                float e = d2 - d1; int k = y * W + x;
                mask[k] = Mathf.Exp(-e * 70f) + 0.35f * Mathf.Exp(-e * 18f);
                along[k] = v * 2.2f + Mathf.Sin(u * 6.28f + c1) * 0.15f + c1 * 0.37f;
                float g = 0.05f + 0.05f * d1;
                ap[k] = m == 2 ? new Color(0.03f, 0.05f, 0.12f) : new Color(g * 0.8f, g * 0.85f, g * 1.2f);
            }
            alb.SetPixels32(ap); alb.Apply(); mat.mainTexture = alb;
            mat.SetFloat("_Metallic", 0.5f); mat.SetFloat("_Glossiness", 0.85f);
            emi = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat }; px = new Color32[W * H];
            mat.EnableKeyword("_EMISSION"); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.SetTexture("_EmissionMap", emi); mat.SetColor("_EmissionColor", Color.white * 2.5f);
            var lg = new GameObject("ASB_FxLight"); lg.transform.SetParent(transform, false); lg.transform.localPosition = new Vector3(0, 0, 0);
            lt = lg.AddComponent<Light>(); lt.type = LightType.Point; lt.range = 1.6f; lt.intensity = 1.2f; lt.shadows = LightShadows.None;
            if (m == 0) { for (int k = 0; k < px.Length; k++) { float a = Mathf.Clamp01(mask[k]); px[k] = new Color(a, a, a); } emi.SetPixels32(px); emi.Apply(); }
        }
        void Update()
        {
            if (mat == null) return; float t = Time.time + seed;
            if (mode == 0)
            {
                // 은은하게 켜졌다 꺼짐 + 청록-보라 오감
                float br = 0.15f + 0.85f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(t * 1.1f), 2f);
                var col = Color.Lerp(Teal, Violet, 0.5f + 0.5f * Mathf.Sin(t * 0.35f));
                mat.SetColor("_EmissionColor", col * (0.4f + 3.2f * br)); lt.color = col; lt.intensity = 0.2f + 1.4f * br;
                return;
            }
            float avg = 0f;
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
            {
                int k = y * W + x; float u = x / (float)W, v = y / (float)H; Color c;
                if (mode == 1)
                {
                    // 흐르는 네온: 어두운 선 + 선을 따라 올라가는 빛 덩어리
                    float ph = Mathf.Repeat(along[k] - t * 0.35f, 1f); float pulse = Mathf.Exp(-ph * 5f) + 0.5f * Mathf.Exp(-(1f - ph) * 25f);
                    float a = mask[k] * (0.05f + 2.2f * pulse);
                    var cc = Color.Lerp(Teal, Violet, 0.5f + 0.5f * Mathf.Sin(along[k] * 2f + t * 0.3f)); c = cc * a;
                }
                else
                {
                    // 오로라: 커튼 띠가 일렁이며 색이 바뀜
                    // 여러 겹의 부드러운 빛 커튼이 옆으로 흐르며 위아래로 일렁임
                    float sum = 0f; Color acc = Color.black;
                    for (int L = 0; L < 3; L++)
                    {
                        float sp = 0.25f + L * 0.12f, fq = 1.3f + L * 0.7f;
                        float wv = Mathf.Sin(u * 6.28f * fq + t * sp * 2f + L * 2.1f) * 0.12f + Mathf.Sin(u * 6.28f * (fq * 2.3f) - t * sp * 1.3f + L) * 0.05f;
                        float cy = 0.35f + L * 0.2f + wv; float dv = v - cy;
                        float band = dv > 0 ? Mathf.Exp(-dv * dv * 60f) : Mathf.Exp(-dv * dv * 400f); // 위로 길게 번지는 커튼
                        float rays = 0.65f + 0.35f * Mathf.Sin(u * 6.28f * 7f + Mathf.Sin(t * 0.5f + u * 9f + L) * 2f);
                        float fl = 0.55f + 0.45f * Mathf.Sin(t * (0.6f + L * 0.25f) + u * 4f + L * 1.7f);
                        float hue = Mathf.Repeat(u * 0.8f + L * 0.33f + t * 0.06f, 1f);
                        var cc = hue < 0.33f ? Color.Lerp(Green, Teal, hue * 3f) : hue < 0.66f ? Color.Lerp(Teal, Violet, (hue - 0.33f) * 3f) : Color.Lerp(Violet, Green, (hue - 0.66f) * 3f);
                        float a2 = band * rays * fl; acc += cc * a2; sum += a2;
                    }
                    c = acc * 1.1f;
                }
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); px[k] = c; avg += c.g + c.b;
            }
            emi.SetPixels32(px); emi.Apply(false);
            float al = avg / (W * H * 2f);
            mat.SetColor("_EmissionColor", Color.white * 2.6f);
            lt.color = mode == 1 ? Color.Lerp(Teal, Violet, 0.5f + 0.5f * Mathf.Sin(t * 0.3f)) : Color.Lerp(Green, Violet, 0.5f + 0.5f * Mathf.Sin(t * 0.25f));
            lt.intensity = 0.3f + 6f * al;
        }
        public static string Spawn()
        {
            Clear();
            var who = ComponentManager<Network_Player>.Value; var cam = who != null && who.Camera != null ? who.Camera : Camera.main; if (cam == null) return "FX 카메라 없음";
            var fwd = cam.transform.forward; fwd.y = 0; fwd.Normalize(); var right = Vector3.Cross(Vector3.up, fwd);
            var center = cam.transform.position + fwd * 1.5f - right * 0.35f;
            float floorY = cam.transform.position.y - 1.6f; RaycastHit h;
            if (Physics.Raycast(center + Vector3.up * 0.5f, Vector3.down, out h, 3f, ~0, QueryTriggerInteraction.Ignore)) floorY = h.point.y;
            var sb = new System.Text.StringBuilder("FX ");
            for (int m = 0; m < 3; m++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = "ASB_FxTest" + m;
                Object.Destroy(go.GetComponent<Collider>());
                go.transform.localScale = new Vector3(0.214f, 0.411f, 0.32f);
                go.transform.position = new Vector3(0, cam.transform.position.y - 0.35f, 0) + Vector3.ProjectOnPlane(center + right * ((m - 1) * 0.5f), Vector3.up); // 시야 안(눈높이 조금 아래 허공)
                go.transform.rotation = Quaternion.LookRotation(-fwd) * Quaternion.Euler(0, 35f, 0);
                var raftT = ComponentManager<Raft>.Value != null ? ComponentManager<Raft>.Value.transform : null; if (raftT != null) go.transform.SetParent(raftT, true); // 뗏목이 움직여도 따라가게
                go.AddComponent<AsbFxTest>().Setup(m); spawned.Add(go);
                sb.Append(m + ":" + go.transform.position.ToString("F2") + " ");
            }
            return sb.ToString() + " 카메라=" + cam.name + " " + cam.transform.position.ToString("F2") + " 셰이더=" + (Std() != null ? Std().name : "없음");
        }
        public static void Clear() { foreach (var g in spawned) if (g != null) Object.Destroy(g); spawned.Clear(); }
        // fxrec 장수 간격 : 화면을 연속으로 찍어 RMF_shots/fxrec_00.png ... (움직이는 그림 만들기용)
        public static System.Collections.IEnumerator Rec(int n, float dt)
        {
            for (int i = 0; i < n; i++) { ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Main.ShotDir, "fxrec_" + i.ToString("00") + ".png")); yield return new WaitForSecondsRealtime(dt); }
            System.IO.File.WriteAllText(System.IO.Path.Combine(Main.ShotDir, "fxrec_done.txt"), n.ToString());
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
                        case "fxtest": log.AppendLine(AsbFxTest.Spawn()); break;
                        case "orbtest": log.AppendLine(AsbOrb.Spawn()); break;
                        case "snap":
                            {
                                // snap <BAT번호> <거리> <방위각> <내려다봄> <이름> : 그 배터리 칸을 따로 둔 카메라로 찍음(플레이어 시점 그대로)
                                var bt = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                var rs = bt.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && r.name.StartsWith("ASB_Glb")).ToList();
                                if (rs.Count == 0) rs = bt.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToList();
                                var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                                float dist = float.Parse(a[2], ci), yaw = float.Parse(a[3], ci), pitch = float.Parse(a[4], ci);
                                var dir = bt.transform.rotation * (Quaternion.Euler(pitch, yaw, 0) * Vector3.back);
                                if (a.Length > 6) bb.center += bt.transform.rotation * new Vector3(0, float.Parse(a[6], ci), 0);
                                var cgo = new GameObject("ASB_SnapCam"); var cam = cgo.AddComponent<Camera>();
                                var pc = ComponentManager<Network_Player>.Value != null ? ComponentManager<Network_Player>.Value.Camera : Camera.main;
                                if (pc != null) { cam.CopyFrom(pc); cam.cullingMask = pc.cullingMask; }
                                cam.fieldOfView = 35f; cam.nearClipPlane = 0.02f; cam.enabled = false;
                                cgo.transform.position = bb.center + dir * dist; cgo.transform.LookAt(bb.center, bt.transform.up);
                                var rt = new RenderTexture(1280, 960, 24); cam.targetTexture = rt; cam.Render();
                                RenderTexture.active = rt; var tx = new Texture2D(1280, 960, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 1280, 960), 0, 0); tx.Apply(); RenderTexture.active = null;
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Main.ShotDir, a[5] + ".png"), tx.EncodeToPNG());
                                cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(tx); Object.Destroy(cgo);
                                log.AppendLine("SNAP " + a[5] + " 중심=" + bb.center.ToString("F2") + " 크기=" + bb.size.ToString("F3") + " 렌더러=" + rs.Count);
                                break;
                            }
                        case "neon":
                            // neon <배율> <약> <강> <가득> <속도> <강제(-1=끔)>
                            Main.NeonMul = float.Parse(a[1], ci); if (a.Length > 2) { Main.NeonLow = float.Parse(a[2], ci); Main.NeonHigh = float.Parse(a[3], ci); Main.NeonFull = float.Parse(a[4], ci); Main.NeonSpeed = float.Parse(a[5], ci); }
                            if (a.Length > 6) Main.NeonForce = float.Parse(a[6], ci);
                            log.AppendLine("NEON 배율=" + Main.NeonMul + " 약=" + Main.NeonLow + " 강=" + Main.NeonHigh + " 가득=" + Main.NeonFull + " 속도=" + Main.NeonSpeed + " 강제=" + Main.NeonForce + " 충전중=" + SolarCharger.Charging + " 네온수=" + Resources.FindObjectsOfTypeAll<AsbSolarNeon>().Count(x => x.gameObject.scene.IsValid()));
                            break;
                        case "glbinfo": log.AppendLine(string.Join(" | ", Resources.FindObjectsOfTypeAll<AsbGlbTag>().Where(t => t.gameObject.scene.IsValid()).Select(t => t.info + (t.gameObject.activeInHierarchy ? " 보임" : " 숨음")).ToArray())); break;
                        case "glbrot": Main.GlbRotY[a[1]] = float.Parse(a[2], ci); log.AppendLine(Main.ReapplyGlb()); break;
                        case "inforb": Main.InfOrbCenter = new Vector3(float.Parse(a[1], ci), float.Parse(a[2], ci), float.Parse(a[3], ci)); Main.InfOrbR = float.Parse(a[4], ci); if (a.Length > 5) Main.InfOrbFlat = float.Parse(a[5], ci); log.AppendLine(Main.ReapplyGlb()); break;
                        case "orbmany": log.AppendLine(AsbOrb.SpawnMany(a.Length > 1 ? int.Parse(a[1]) : 20)); break;
                        case "orbclear": AsbOrb.Clear(); log.AppendLine("ORB 지움"); break;
                        case "orbstill": foreach (var g in AsbOrb.spawned) if (g != null) g.GetComponent<AsbOrb>().animate = false; log.AppendLine("ORB 멈춤"); break;
                        case "fpsm": { try { System.IO.File.Delete(System.IO.Path.Combine(Main.ShotDir, "fps.txt")); } catch { } StartCoroutine(AsbOrb.Fps(a.Length > 1 ? float.Parse(a[1], ci) : 4f)); log.AppendLine("FPS 측정 시작"); break; }
                        case "fxclear": AsbFxTest.Clear(); log.AppendLine("FX 지움"); break;
                        case "fxrec": { try { System.IO.File.Delete(System.IO.Path.Combine(Main.ShotDir, "fxrec_done.txt")); } catch { } StartCoroutine(AsbFxTest.Rec(a.Length > 1 ? int.Parse(a[1]) : 40, a.Length > 2 ? float.Parse(a[2], ci) : 0.15f)); log.AppendLine("FXREC 시작"); break; }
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
                        case "foot":
                            {
                                // foot <BAT번호> : 받침 틀·원래 고급 배터리·우리 모델의 높이별 단면(칸 축 기준 cm)
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1])); var fr = new[] { 0.03f, 0.08f, 0.15f, 0.3f, 0.5f, 0.8f };
                                var hr = Traverse.Create(b).Field("batteryHolderRenderer").GetValue<Renderer>();
                                if (hr != null) log.AppendLine("HOLDER " + hr.name + " " + Main.SliceBoxes(b.transform, hr.GetComponentsInChildren<MeshFilter>(true), fr));
                                var cs = Traverse.Create(b.itemEnabler).Field("itemConnections").GetValue<ItemModelConnection[]>();
                                foreach (var c in cs)
                                {
                                    if (c == null || c.model == null || c.item == null) continue;
                                    var orig = c.model.GetComponentsInChildren<MeshFilter>(true).Where(f => !f.name.StartsWith("ASB_")).ToList();
                                    log.AppendLine("MODEL " + c.item.UniqueName + " 원래: " + Main.SliceBoxes(b.transform, orig, fr));
                                    var ours = c.model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "ASB_Glb").ToList();
                                    if (ours.Count > 0) log.AppendLine("   우리: " + Main.SliceBoxes(b.transform, ours, fr));
                                }
                                break;
                            }
                        case "footfit":
                            {
                                // footfit <원래 배터리 BAT번호> [높이비율=0.25]
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1])); float fr = a.Length > 2 ? float.Parse(a[2], ci) : 0.25f;
                                var cs = Traverse.Create(b.itemEnabler).Field("itemConnections").GetValue<ItemModelConnection[]>();
                                var on = cs.FirstOrDefault(c => c != null && c.model != null && c.model.activeInHierarchy && c.item.UniqueIndex == Main.baseBattery.UniqueIndex);
                                if (on == null) { log.AppendLine("FOOTFIT 원래 배터리 아님"); break; }
                                Rect[] rr; var txt = Main.Silhouette(b.transform, on.model, new[] { fr }, out rr);
                                var bb = Main.ModelBounds(on.model); var mt = on.model.transform; float yb = 0f;
                                Vector3 mn = Vector3.one * 1e9f, mx = Vector3.one * -1e9f;
                                foreach (var cx in new[] { rr[0].xMin, rr[0].xMax }) foreach (var cz in new[] { rr[0].yMin, rr[0].yMax })
                                { var ww = b.transform.position + b.transform.rotation * new Vector3(cx, yb, cz); var pq = mt.InverseTransformPoint(ww); mn = Vector3.Min(mn, pq); mx = Vector3.Max(mx, pq); }
                                var up = mt.InverseTransformDirection(Vector3.up); int iu = Mathf.Abs(up.x) > 0.5f ? 0 : Mathf.Abs(up.y) > 0.5f ? 1 : 2;
                                Vector3 fmin = Vector3.zero, fmax = Vector3.one;
                                for (int i = 0; i < 3; i++) if (i != iu) { fmin[i] = (mn[i] - bb.min[i]) / bb.size[i]; fmax[i] = (mx[i] - bb.min[i]) / bb.size[i]; }
                                Main.FootMin = fmin; Main.FootMax = fmax;
                                log.AppendLine("FOOTFIT " + txt + " 비율 min=" + fmin.ToString("F4") + " max=" + fmax.ToString("F4") + " 위축=" + iu);
                                log.AppendLine(Main.ReapplyGlb());
                                break;
                            }
                        case "ofront":
                            {
                                // ofront <BAT번호> <이름> <all|model|holder> [방위각=0] : 칸 정면 정사영(1024px = 24cm, 가운데 = 칸 중심, 아래끝 = 칸 바닥-2cm)
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1])); string mode = a[3]; float yawO = a.Length > 4 ? float.Parse(a[4], ci) : 0f;
                                var cs = Traverse.Create(b.itemEnabler).Field("itemConnections").GetValue<ItemModelConnection[]>();
                                var on = cs.FirstOrDefault(c => c != null && c.model != null && c.model.activeInHierarchy);
                                var hr = Traverse.Create(b).Field("batteryHolderRenderer").GetValue<Renderer>();
                                var list = new List<Renderer>();
                                if (mode != "holder" && on != null) list.AddRange(on.model.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled));
                                if (mode != "model" && hr != null) list.Add(hr);
                                var lay = list.Select(r => r.gameObject.layer).ToList(); foreach (var r in list) r.gameObject.layer = 31;
                                var cgo = new GameObject("ASB_OCam"); var cam = cgo.AddComponent<Camera>(); cam.enabled = false; cam.orthographic = true; float osz = a.Length > 5 ? float.Parse(a[5], ci) : 0.12f; cam.orthographicSize = osz;
                                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(1, 0, 1, 1); cam.cullingMask = 1 << 31; cam.nearClipPlane = 0.01f; cam.farClipPlane = 2f;
                                var pc = ComponentManager<Network_Player>.Value != null ? ComponentManager<Network_Player>.Value.Camera : Camera.main;
                                var rot = b.transform.rotation * Quaternion.Euler(0, yawO, 0);
                                var hb = hr != null ? hr.bounds : new Bounds(b.transform.position, Vector3.zero);
                                float yBottom = Vector3.Dot(hb.min - b.transform.position, b.transform.up);
                                var center = b.transform.position + b.transform.up * (yBottom - 0.02f + osz);
                                cgo.transform.position = center + rot * Vector3.back * 1f; cgo.transform.rotation = rot;
                                var rt = new RenderTexture(1024, 1024, 24); cam.targetTexture = rt; cam.Render();
                                RenderTexture.active = rt; var tx = new Texture2D(1024, 1024, TextureFormat.RGB24, false); tx.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); tx.Apply(); RenderTexture.active = null;
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Main.ShotDir, a[2] + ".png"), tx.EncodeToPNG());
                                cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(tx); Object.Destroy(cgo);
                                for (int i = 0; i < list.Count; i++) list[i].gameObject.layer = lay[i];
                                log.AppendLine("OFRONT " + a[2] + " 렌더러=" + list.Count + " 바닥=" + (yBottom * 100).ToString("F1"));
                                break;
                            }
                        case "termpos":
                            {
                                // termpos <BAT번호> [y0 y1 zmax (cm)] : 우리 모델에서 칸 -z(집게 쪽) 앞으로 나온 정점을 좌/우로 나눠 칸 기준 cm 범위 + 모델(GLB) 좌표 중심
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                var mf = b.GetComponentsInChildren<MeshFilter>(false).FirstOrDefault(f => f.name == "ASB_Glb"); if (mf == null) { log.AppendLine("TERMPOS 모델 없음"); break; }
                                float y0 = a.Length > 2 ? float.Parse(a[2], ci) / 100f : -0.02f, y1 = a.Length > 3 ? float.Parse(a[3], ci) / 100f : 0.10f, zmax = a.Length > 4 ? float.Parse(a[4], ci) / 100f : -0.13f;
                                var inv = Quaternion.Inverse(b.transform.rotation); var vs = mf.sharedMesh.vertices;
                                var sel = new List<KeyValuePair<Vector3, Vector3>>();
                                foreach (var v in vs) { var pp = inv * (mf.transform.TransformPoint(v) - b.transform.position); if (pp.y >= y0 && pp.y <= y1 && pp.z <= zmax) sel.Add(new KeyValuePair<Vector3, Vector3>(pp, v)); }
                                float zf = vs.Select(v => inv * (mf.transform.TransformPoint(v) - b.transform.position)).Where(pq => pq.y > 0.12f && pq.y < 0.2f).Select(pq => pq.z).DefaultIfEmpty(0).Min();
                                log.AppendLine("TERMPOS n=" + sel.Count + " 몸통앞면z(12~20cm높이)=" + (zf * 100).ToString("F2"));
                                foreach (var side in new[] { -1, 1 })
                                {
                                    var s = sel.Where(kv => Mathf.Sign(kv.Key.x) == side).ToList(); if (s.Count == 0) continue;
                                    var gmn = s.Aggregate(Vector3.one * 1e9f, (m, kv) => Vector3.Min(m, kv.Value)); var gmx = s.Aggregate(Vector3.one * -1e9f, (m, kv) => Vector3.Max(m, kv.Value));
                                    log.AppendLine((side < 0 ? " 왼(-x)" : " 오(+x)") + " n" + s.Count + " x " + (s.Min(kv => kv.Key.x) * 100).ToString("F2") + ".." + (s.Max(kv => kv.Key.x) * 100).ToString("F2") + " y " + (s.Min(kv => kv.Key.y) * 100).ToString("F2") + ".." + (s.Max(kv => kv.Key.y) * 100).ToString("F2") + " z최소 " + (s.Min(kv => kv.Key.z) * 100).ToString("F2") + " | GLB min " + gmn.ToString("F3") + " max " + gmx.ToString("F3"));
                                }
                                break;
                            }
                        case "tdef":
                            {
                                // tdef <id> clear | tdef <id> cx cy cz hx hy hz fall dx dy dz (모두 GLB 좌표) | tdefs <id> <BAT> cx cy cz hx hy hz fall dxcm dycm dzcm (이동량은 칸 기준 cm)
                                string id = a[1]; if (!Main.TermDefs.ContainsKey(id)) Main.TermDefs[id] = new List<Main.TermDef>();
                                if (a[2] == "clear") { Main.TermDefs[id].Clear(); Main.ApplyTermDefs(id); log.AppendLine("TDEF 지움"); break; }
                                var f = a.Skip(2).Select(x => float.Parse(x, ci)).ToArray();
                                var td = new Main.TermDef { c = new Vector3(f[0], f[1], f[2]), h = new Vector3(f[3], f[4], f[5]), fall = f[6], d = new Vector3(f[7], f[8], f[9]) };
                                if (f.Length >= 16) { td.s = new Vector3(f[10], f[11], f[12]); td.pv = new Vector3(f[13], f[14], f[15]); }
                                Main.TermDefs[id].Add(td);
                                Main.ApplyTermDefs(id); log.AppendLine("TDEF " + id + " " + Main.TermDefs[id].Count + "개"); break;
                            }
                        case "tdefc":
                            {
                                // tdefc <id> cx cy cz hx hy hz pvx fromx fromy fromz : 색 덮개(움직임 없음, GLB 좌표). 기존 덮개는 그대로 두고 추가
                                string id = a[1]; if (!Main.TermDefs.ContainsKey(id)) Main.TermDefs[id] = new List<Main.TermDef>();
                                var f = a.Skip(2).Select(x => float.Parse(x, ci)).ToArray();
                                Main.TermDefs[id].Add(new Main.TermDef { c = new Vector3(f[0], f[1], f[2]), h = new Vector3(f[3], f[4], f[5]), fall = 0f, d = Vector3.zero, pv = new Vector3(f[6], 0f, 0f), cover = true, coverFrom = new Vector3(f[7], f[8], f[9]) });
                                Main.ApplyTermDefs(id); log.AppendLine("TDEFC " + id + " " + Main.TermDefs[id].Count + "개"); break;
                            }
                        case "tdefpop":
                            {
                                string id = a[1]; List<Main.TermDef> l; if (Main.TermDefs.TryGetValue(id, out l) && l.Count > 0) l.RemoveAt(l.Count - 1); Main.ApplyTermDefs(id); log.AppendLine("TDEFPOP " + id + " " + (l != null ? l.Count : 0) + "개"); break;
                            }
                        case "slot2glb":
                            {
                                // slot2glb <BAT> <dx dy dz cm> : 칸 기준 이동량(cm)을 GLB 좌표 이동량으로, 점이면 p
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                var mf = b.GetComponentsInChildren<MeshFilter>(false).FirstOrDefault(ff => ff.name == "ASB_Glb");
                                var d = new Vector3(float.Parse(a[2], ci), float.Parse(a[3], ci), float.Parse(a[4], ci)) / 100f;
                                var wv = b.transform.rotation * d; var gv = mf.transform.InverseTransformVector(wv); var gp = mf.transform.InverseTransformPoint(b.transform.position + wv);
                                log.AppendLine("SLOT2GLB 벡터=" + gv.ToString("F4") + " 점=" + gp.ToString("F4") + " 앞(-z)방향GLB=" + mf.transform.InverseTransformDirection(b.transform.rotation * Vector3.back).ToString("F3") + " glb배율=" + mf.transform.localScale.ToString("F4") + " lossy=" + mf.transform.lossyScale.ToString("F4"));
                                break;
                            }
                        case "veins":
                            {
                                // veins <seed> <균열수> <심선폭> <빛폭> <빛투명> <모서리폭> <혈관투명> [고리반지름] : 무한 동력 무늬 다시 만듦(GLB 단위)
                                if (a.Length > 1) AsbVeins.Seed = int.Parse(a[1]); if (a.Length > 2) AsbVeins.Cracks = int.Parse(a[2]); if (a.Length > 3) AsbVeins.CoreW = float.Parse(a[3], ci); if (a.Length > 4) AsbVeins.GlowW = float.Parse(a[4], ci); if (a.Length > 5) AsbVeins.GlowA = float.Parse(a[5], ci); if (a.Length > 6) AsbVeins.EdgeW = float.Parse(a[6], ci); if (a.Length > 7) AsbVeins.VeinA = float.Parse(a[7], ci); if (a.Length > 8) AsbVeins.RingR = float.Parse(a[8], ci); if (a.Length > 9) AsbVeins.Bright = float.Parse(a[9], ci); if (a.Length > 10) AsbVeins.VeinW = float.Parse(a[10], ci); if (a.Length > 11) AsbVeins.GrooveA = float.Parse(a[11], ci); if (a.Length > 12) AsbVeins.CrackW = float.Parse(a[12], ci); if (a.Length > 13) AsbVeins.VeinN = int.Parse(a[13]); if (a.Length > 14) AsbVeins.EdgeR = float.Parse(a[14], ci); if (a.Length > 15) AsbVeins.EdgeWhite = float.Parse(a[15], ci); if (a.Length > 16) AsbVeins.EdgeGap = float.Parse(a[16], ci);
                                AsbVeins.Reset(); log.AppendLine(Main.ReapplyGlb()); log.AppendLine("VEINS " + AsbVeins.Info); break;
                            }
                        case "orbglass":
                            {
                                // orbglass <0|1> [핵크기] [기운크기] [유리투명] [테두리] : 무한 동력 창 구슬을 유리구슬로(미리보기)
                                if (a.Length > 1) AsbOrb.InfGlass = a[1] == "1"; if (a.Length > 2) AsbOrb.GCore = float.Parse(a[2], ci); if (a.Length > 3) AsbOrb.GWisp = float.Parse(a[3], ci);
                                if (a.Length > 4) AsbOrb.GShellA = float.Parse(a[4], ci); if (a.Length > 5) AsbOrb.GRimA = float.Parse(a[5], ci); if (a.Length > 6) AsbOrb.GShellS = float.Parse(a[6], ci); if (a.Length > 7) AsbOrb.GRimMode = int.Parse(a[7], ci);
                                System.Func<int, float, float> GP = (i, dv) => a.Length > i && a[i] != "-" ? float.Parse(a[i], ci) : dv;
                                AsbOrb.GRimK = GP(8, AsbOrb.GRimK); AsbOrb.GRimP = GP(9, AsbOrb.GRimP); AsbOrb.GLineK = GP(10, AsbOrb.GLineK); AsbOrb.GHlK = GP(11, AsbOrb.GHlK); AsbOrb.GHlS = GP(12, AsbOrb.GHlS); AsbOrb.GArcK = GP(13, AsbOrb.GArcK); AsbOrb.GGloss = GP(14, AsbOrb.GGloss); AsbOrb.GRimStart = GP(15, AsbOrb.GRimStart); AsbFresnel.FresK = GP(16, AsbFresnel.FresK); AsbFresnel.FresP = GP(17, AsbFresnel.FresP); AsbFresnel.FresMin = GP(18, AsbFresnel.FresMin); AsbOrb.GAdd = (int)GP(19, AsbOrb.GAdd); AsbFresnel.FresCol = GP(20, AsbFresnel.FresCol); AsbFresnel.FresMax = GP(21, AsbFresnel.FresMax); AsbOrb.ResetGlass();
                                log.AppendLine(Main.ReapplyGlb()); log.AppendLine("ORBGLASS " + AsbOrb.InfGlass); break;
                            }
                        case "marble":
                            {
                                // marble <빈도> <선날카로움> <구름> <색섞기> <발광> [씨앗] [크기] : 무한 동력 몸통 대리석 무늬 다시 굽기
                                if (a.Length > 1) AsbVeins.MarbFreq = float.Parse(a[1], ci); if (a.Length > 2) AsbVeins.MarbSharp = float.Parse(a[2], ci); if (a.Length > 3) AsbVeins.MarbCloud = float.Parse(a[3], ci); if (a.Length > 4) AsbVeins.MarbAlb = float.Parse(a[4], ci); if (a.Length > 5) AsbVeins.MarbEmi = float.Parse(a[5], ci); if (a.Length > 6) AsbVeins.MarbSeed = int.Parse(a[6]); if (a.Length > 7) AsbVeins.MarbSize = int.Parse(a[7]); if (a.Length > 8) AsbVeins.MarbMix = float.Parse(a[8], ci); if (a.Length > 9) AsbVeins.PearlK = float.Parse(a[9], ci); if (a.Length > 10) AsbVeins.HaloK = float.Parse(a[10], ci); if (a.Length > 11) AsbVeins.EdgeGlowK = float.Parse(a[11], ci); if (a.Length > 12) AsbVeins.StrandN = int.Parse(a[12]); if (a.Length > 13) AsbVeins.StrandSeed = int.Parse(a[13]); if (a.Length > 14) AsbVeins.StrandCore = float.Parse(a[14], ci); if (a.Length > 15) AsbVeins.StrandGlow = float.Parse(a[15], ci); if (a.Length > 16) AsbVeins.StrandK = float.Parse(a[16], ci); if (a.Length > 17) AsbVeins.CurlA = float.Parse(a[17], ci); if (a.Length > 18) AsbVeins.NoiseWispK = float.Parse(a[18], ci); if (a.Length > 19) AsbVeins.VTreeN = int.Parse(a[19]); if (a.Length > 20) AsbVeins.VTreeSeed = int.Parse(a[20]); if (a.Length > 21) AsbVeins.VTreeW = float.Parse(a[21], ci); if (a.Length > 22) AsbVeins.VTreeGlow = float.Parse(a[22], ci); if (a.Length > 23) AsbVeins.VTreeLen = float.Parse(a[23], ci); if (a.Length > 24) AsbVeins.VTreeDepth = int.Parse(a[24]); if (a.Length > 25) AsbVeins.VTreeK = float.Parse(a[25], ci); if (a.Length > 26) AsbVeins.VTreeAng0 = float.Parse(a[26], ci); if (a.Length > 27) AsbVeins.VTreeJit = float.Parse(a[27], ci); if (a.Length > 28) AsbVeins.VTreeWhite = float.Parse(a[28], ci); if (a.Length > 29) AsbVeins.VTreeColD = float.Parse(a[29], ci); if (a.Length > 30) AsbVeins.VChanA = float.Parse(a[30], ci); if (a.Length > 31) AsbVeins.VJag = float.Parse(a[31], ci); if (a.Length > 32) AsbVeins.VGlowE = float.Parse(a[32], ci); if (a.Length > 33) AsbVeins.VTreeAngs = a[33] == "-" ? "" : a[33]; if (a.Length > 34) AsbVeins.VKink = float.Parse(a[34], ci); if (a.Length > 35) AsbVeins.VKinkEvery = float.Parse(a[35], ci); if (a.Length > 36) AsbVeins.VRootSwell = float.Parse(a[36], ci); if (a.Length > 37) AsbVeins.VDeep = float.Parse(a[37], ci); if (a.Length > 38) AsbVeins.VCoreW = float.Parse(a[38], ci); if (a.Length > 39) AsbVeins.BodyDesat = float.Parse(a[39], ci); if (a.Length > 40) AsbVeins.BodyLift = float.Parse(a[40], ci); if (a.Length > 41) AsbVeins.HaloAlb = float.Parse(a[41], ci); if (a.Length > 42) AsbVeins.BodyEmi = float.Parse(a[42], ci); if (a.Length > 43) AsbVeins.BodyGloss = float.Parse(a[43], ci); if (a.Length > 44) AsbVeins.BodyMetal = float.Parse(a[44], ci); if (a.Length > 45) AsbVeins.VTipW = float.Parse(a[45], ci); if (a.Length > 46) AsbVeins.VHairN = float.Parse(a[46], ci); if (a.Length > 47) AsbVeins.VTwigN = float.Parse(a[47], ci); if (a.Length > 48) AsbVeins.VNoBack = a[48] == "1"; if (a.Length > 50) AsbVeins.VCurve = float.Parse(a[50], ci); if (a.Length > 51) AsbVeins.VCurveF = float.Parse(a[51], ci); if (a.Length > 52) AsbVeins.VStepJit = float.Parse(a[52], ci); if (a.Length > 53) AsbVeins.VForkA = float.Parse(a[53], ci); if (a.Length > 54) AsbVeins.VRootLen = float.Parse(a[54], ci); if (a.Length > 55) AsbVeins.VTaperStart = float.Parse(a[55], ci); if (a.Length > 56) AsbVeins.VForkU = float.Parse(a[56], ci); if (a.Length > 57) AsbVeins.VYMinSide = float.Parse(a[57], ci); if (a.Length > 58 && a[58] != "-") AsbVeins.VTipFloor = float.Parse(a[58], ci); if (a.Length > 59 && a[59] != "-") AsbVeins.VCorePow = float.Parse(a[59], ci); if (a.Length > 60 && a[60] != "-") AsbVeins.VForkJit = float.Parse(a[60], ci); if (a.Length > 61 && a[61] != "-") AsbVeins.VForkBias = float.Parse(a[61], ci); if (a.Length > 62 && a[62] != "-") AsbVeins.VKidSwell = float.Parse(a[62], ci); if (a.Length > 63 && a[63] != "-") AsbVeins.VNoTop = a[63] == "1"; if (a.Length > 64 && a[64] != "-") AsbVeins.VSpin = float.Parse(a[64], ci); if (a.Length > 65 && a[65] != "-") AsbVeins.VSpinEnd = float.Parse(a[65], ci); if (a.Length > 66 && a[66] != "-") AsbVeins.VKids = int.Parse(a[66], ci); if (a.Length > 67 && a[67] != "-") AsbVeins.VSharp = int.Parse(a[67], ci); if (a.Length > 68 && a[68] != "-") AsbVeins.VGap = float.Parse(a[68], ci); if (a.Length > 49) { var vc = a[49].Split('/'); AsbVeins.VeinViolet = new Color(float.Parse(vc[0], ci), float.Parse(vc[1], ci), float.Parse(vc[2], ci)); }
                                AsbVeins.ApplyMarble(); log.AppendLine("MARBLE " + AsbVeins.MarbInfo); break;
                            }
                        case "pat":
                            {
                                // pat <모드 0~8> [F] [N] [W] [Fall] [ColD] [K] [Twist] [Seed] [혈관같이 0/1]
                                System.Func<int, float, float> P = (i, dv) => a.Length > i && a[i] != "-" ? float.Parse(a[i], ci) : dv;
                                AsbVeins.PatMode = (int)P(1, AsbVeins.PatMode); AsbVeins.PatF = P(2, AsbVeins.PatF); AsbVeins.PatN = P(3, AsbVeins.PatN); AsbVeins.PatW = P(4, AsbVeins.PatW); AsbVeins.PatFall = P(5, AsbVeins.PatFall); AsbVeins.PatColD = P(6, AsbVeins.PatColD); AsbVeins.PatK = P(7, AsbVeins.PatK); AsbVeins.PatTwist = P(8, AsbVeins.PatTwist); AsbVeins.PatSeed = P(9, AsbVeins.PatSeed); AsbVeins.PatVein = (int)P(10, AsbVeins.PatVein);
                                AsbVeins.ApplyMarble(); log.AppendLine("PAT " + AsbVeins.PatMode + " " + AsbVeins.MarbInfo); break;
                            }
                        case "marbdbg":
                            {
                                AsbVeins.MarbDebug = int.Parse(a[1]); AsbVeins.ApplyMarble(); log.AppendLine("MARBDBG " + AsbVeins.MarbDebug + " " + AsbVeins.MarbInfo); break;
                            }
                        case "marbdump":
                            {
                                // marbdump : 구운 대리석 그림(디테일·발광)과 몸통 메시 정보를 RMF_shots에 저장
                                var dir = System.IO.Path.Combine(Application.persistentDataPath, "RMF_shots");
                                foreach (var tx in new[] { AsbVeins.DumpDet, AsbVeins.DumpEmi, AsbVeins.BodyMat != null ? AsbVeins.BodyMat.mainTexture as Texture2D : null })
                                {
                                    if (tx == null) continue; var rt = RenderTexture.GetTemporary(tx.width, tx.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); Graphics.Blit(tx, rt);
                                    var prev = RenderTexture.active; RenderTexture.active = rt; var cp = new Texture2D(tx.width, tx.height, TextureFormat.RGB24, false); cp.ReadPixels(new Rect(0, 0, tx.width, tx.height), 0, 0); cp.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "dump_" + tx.name + ".png"), cp.EncodeToPNG()); UnityEngine.Object.Destroy(cp);
                                }
                                var bm = AsbVeins.BodyMesh; log.AppendLine("MDUMP 정점 " + (bm != null ? bm.vertexCount : -1) + " 부분메시 " + (bm != null ? bm.subMeshCount : -1));
                                foreach (var b2 in Main.batteries.Where(x => x != null).Take(20))
                                {
                                    var cs2 = Traverse.Create(b2.itemEnabler).Field("itemConnections").GetValue<ItemModelConnection[]>(); var on2 = cs2.FirstOrDefault(c => c != null && c.model != null && c.model.activeInHierarchy); if (on2 == null) continue;
                                    foreach (var r in on2.model.GetComponentsInChildren<Renderer>(false)) { var mf = r.GetComponent<MeshFilter>(); log.AppendLine("  R " + r.name + " en=" + r.enabled + " mesh=" + (mf != null && mf.sharedMesh != null ? mf.sharedMesh.name + "/" + mf.sharedMesh.vertexCount : "-") + " mat=" + string.Join(",", r.sharedMaterials.Select(mm => mm == null ? "null" : mm.name).ToArray())); }
                                    log.AppendLine("  --");
                                }
                                break;
                            }
                        case "isock":
                            {
                                // isock <BAT> <x1 x2 y중심 z중심 (칸 cm)> <폭 높이 앞뒤 (cm)> : 집게 받이 블록 위치·크기를 GLB 좌표로 바꿔 저장 후 다시 맞춤. 폭 0이면 없앰
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                var mf = b.GetComponentsInChildren<MeshFilter>(false).FirstOrDefault(ff => ff.name == "ASB_Glb");
                                float x1 = float.Parse(a[2], ci) / 100f, x2 = float.Parse(a[3], ci) / 100f, yy = float.Parse(a[4], ci) / 100f, zz = float.Parse(a[5], ci) / 100f;
                                System.Func<float, Vector3> toG = (xx) => mf.transform.InverseTransformPoint(b.transform.position + b.transform.rotation * new Vector3(xx, yy, zz));
                                Main.SockPos = new[] { toG(x1), toG(x2) };
                                float u = 1f / (mf.transform.parent.lossyScale.x * 100f);
                                Main.SockSize = new Vector3(float.Parse(a[6], ci) * u, float.Parse(a[7], ci) * u, float.Parse(a[8], ci) * u);
                                log.AppendLine("ISOCK GLB=" + Main.SockPos[0].ToString("F4") + "," + Main.SockPos[1].ToString("F4") + " 크기(로컬)=" + Main.SockSize.ToString("F4"));
                                log.AppendLine(Main.ReapplyGlb());
                                break;
                            }
                        case "ipost":
                            {
                                // ipost <BAT> <x1 x2 y z (칸 cm)> <너트반지름 기둥반지름 기둥길이 너트길이 (cm)> : 무한 동력 단자 기둥 위치(칸 기준)를 GLB 좌표로 바꿔 저장 후 다시 맞춤
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                var mf = b.GetComponentsInChildren<MeshFilter>(false).FirstOrDefault(ff => ff.name == "ASB_Glb");
                                float x1 = float.Parse(a[2], ci) / 100f, x2 = float.Parse(a[3], ci) / 100f, yy = float.Parse(a[4], ci) / 100f, zz = float.Parse(a[5], ci) / 100f;
                                System.Func<float, Vector3> toG = (xx) => mf.transform.InverseTransformPoint(b.transform.position + b.transform.rotation * new Vector3(xx, yy, zz));
                                Main.PostPos = new[] { toG(x1), toG(x2) };
                                Main.PostDir = mf.transform.InverseTransformDirection(b.transform.rotation * Vector3.back).normalized;
                                // 크기: 칸 cm -> glb 부모(원래 모델) 로컬 단위
                                float u = 1f / (mf.transform.parent.lossyScale.x * 100f);
                                Main.PostNutR = float.Parse(a[6], ci) * u; Main.PostR = float.Parse(a[7], ci) * u; Main.PostLen = float.Parse(a[8], ci) * u; Main.PostNutLen = float.Parse(a[9], ci) * u;
                                log.AppendLine("IPOST GLB=" + Main.PostPos[0].ToString("F4") + "," + Main.PostPos[1].ToString("F4") + " dir=" + Main.PostDir.ToString("F3") + " 크기(로컬)=" + Main.PostNutR.ToString("F4") + "/" + Main.PostR.ToString("F4") + "/" + Main.PostLen.ToString("F4") + "/" + Main.PostNutLen.ToString("F4"));
                                log.AppendLine(Main.ReapplyGlb());
                                break;
                            }
                        case "silh":
                            {
                                // silh <BAT번호> : 그 칸에 지금 꽂혀 보이는 모델 밑바닥 실루엣
                                var b = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                var cs = Traverse.Create(b.itemEnabler).Field("itemConnections").GetValue<ItemModelConnection[]>();
                                var on = cs.FirstOrDefault(c => c != null && c.model != null && c.model.activeInHierarchy);
                                if (on == null) { log.AppendLine("SILH 꽂힌 모델 없음"); break; }
                                Rect[] rr; log.AppendLine("SILH " + on.item.UniqueName + " " + Main.Silhouette(b.transform, on.model, new[] { 0.05f, 0.12f, 0.25f, 0.5f, 1f }, out rr));
                                var hr = Traverse.Create(b).Field("batteryHolderRenderer").GetValue<Renderer>();
                                if (hr != null) log.AppendLine("HOLDER " + Main.Silhouette(b.transform, hr.gameObject, new[] { 0.3f, 0.6f, 1f }, out rr));
                                break;
                            }
                        case "update":
                            {
                                // update [가짜 현재 버전] : 자동 업데이트 확인을 지금 돌림(기본 0.0.1이면 새 버전을 받아 봄)
                                Main.instance.StartCoroutine(AsbAutoUpdate.Run(a.Length > 1 ? a[1] : "0.0.1")); log.AppendLine("UPDATE 시작, 이전 상태 " + AsbAutoUpdate.Status); break;
                            }
                        case "updatestatus": log.AppendLine("UPDATE " + AsbAutoUpdate.Status); break;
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
                        case "icondump":
                            {
                                // icondump : 원래 고급 배터리·우리 아이템 아이콘을 PNG로(크기·여백 비교용)
                                foreach (var nm in new[] { "Battery_Advanced", Main.ItemName, Main.InfName, Main.EnergyName })
                                {
                                    var it = ItemManager.GetItemByName(nm); var sp = it != null ? it.settings_Inventory.Sprite : null; if (sp == null) { log.AppendLine("ICONDUMP 없음 " + nm); continue; }
                                    var rc = sp.textureRect; var rt = RenderTexture.GetTemporary(sp.texture.width, sp.texture.height, 0, RenderTextureFormat.ARGB32);
                                    Graphics.Blit(sp.texture, rt); var pv = RenderTexture.active; RenderTexture.active = rt;
                                    var tt = new Texture2D((int)rc.width, (int)rc.height, TextureFormat.RGBA32, false); tt.ReadPixels(new Rect(rc.x, rc.y, rc.width, rc.height), 0, 0); tt.Apply(); RenderTexture.active = pv; RenderTexture.ReleaseTemporary(rt);
                                    System.IO.File.WriteAllBytes(System.IO.Path.Combine(Main.ShotDir, "icon_" + nm + ".png"), tt.EncodeToPNG()); log.AppendLine("ICONDUMP " + nm + " " + rc.width + "x" + rc.height); Object.Destroy(tt);
                                }
                                break;
                            }
                        case "iconbat":
                            {
                                // iconbat <BAT|orb> <이름> [크기] [옆 각도] [위 각도] [화각] : 칸에 꽂힌 모델(또는 에너지원 구슬)을 투명 배경으로 찍음
                                int size = a.Length > 3 ? int.Parse(a[3]) : 512; float yaw = a.Length > 4 ? float.Parse(a[4], ci) : 35f, pitch = a.Length > 5 ? float.Parse(a[5], ci) : 22f, fov = a.Length > 6 ? float.Parse(a[6], ci) : 22f;
                                const int L = 31; var root = new GameObject("ASB_IconStage"); root.transform.position = new Vector3(0, 3000, 0);
                                GameObject cp; Quaternion baseRot;
                                if (a[1] == "orb" || a[1] == "glass") { cp = a[1] == "glass" ? AsbOrb.MakeGlass(0.25f, root.transform, root.transform.position) : AsbOrb.Make(0.25f, root.transform, root.transform.position); var ob = cp.GetComponent<AsbOrb>(); if (ob != null) ob.animate = false; baseRot = Quaternion.identity; }
                                else
                                {
                                    var bt = Main.batteries.Where(x => x != null).ElementAt(int.Parse(a[1]));
                                    var mf0 = bt.GetComponentsInChildren<MeshFilter>(false).FirstOrDefault(ff => ff.name == "ASB_Glb"); if (mf0 == null) { log.AppendLine("ICONBAT 모델 없음"); Object.Destroy(root); break; }
                                    var src = mf0.transform.parent;
                                    cp = Object.Instantiate(src.gameObject, root.transform.position, src.rotation, root.transform);
                                    var fwd = bt.transform.rotation * Vector3.back; fwd.y = 0; baseRot = Quaternion.LookRotation(fwd.normalized);
                                }
                                foreach (var t0 in cp.GetComponentsInChildren<Transform>(true)) t0.gameObject.layer = L;
                                cp.SetActive(true);
                                foreach (var hl in cp.GetComponentsInChildren<Transform>(true).Where(x => x.name == "ASB_OrbHalo").ToList()) Object.Destroy(hl.gameObject);
                                var bb = new Bounds(cp.transform.position, Vector3.zero); bool any0 = false;
                                foreach (var r in cp.GetComponentsInChildren<Renderer>()) { if (!r.enabled || r.name == "ASB_OrbHalo") continue; if (!any0) { bb = r.bounds; any0 = true; } else bb.Encapsulate(r.bounds); }
                                var dir = baseRot * Quaternion.Euler(pitch, yaw, 0) * Vector3.back;
                                float dist = bb.extents.magnitude / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) * 1.05f;
                                var cg = new GameObject("ASB_IconCam"); cg.transform.SetParent(root.transform); var cam = cg.AddComponent<Camera>();
                                cam.transform.position = bb.center + dir * dist; cam.transform.LookAt(bb.center);
                                cam.fieldOfView = fov; cam.cullingMask = 1 << L; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0); cam.nearClipPlane = 0.01f; cam.farClipPlane = dist * 4f; cam.allowHDR = false;
                                var right = cam.transform.right;
                                var l1 = new GameObject("k").AddComponent<Light>(); l1.transform.SetParent(root.transform); l1.type = LightType.Directional; l1.cullingMask = 1 << L; l1.intensity = 1.15f; l1.transform.rotation = Quaternion.LookRotation(-(dir + Vector3.up * 1.3f - right * 0.7f));
                                var l2 = new GameObject("f").AddComponent<Light>(); l2.transform.SetParent(root.transform); l2.type = LightType.Directional; l2.cullingMask = 1 << L; l2.intensity = 0.5f; l2.transform.rotation = Quaternion.LookRotation(-(dir + right * 1.0f));
                                var rtx = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 }; cam.targetTexture = rtx; cam.Render();
                                var prv = RenderTexture.active; RenderTexture.active = rtx; var outT = new Texture2D(size, size, TextureFormat.RGBA32, false); outT.ReadPixels(new Rect(0, 0, size, size), 0, 0); outT.Apply(); RenderTexture.active = prv;
                                System.IO.File.WriteAllBytes(System.IO.Path.Combine(Main.ShotDir, a[2] + ".png"), outT.EncodeToPNG());
                                cam.targetTexture = null; Object.Destroy(rtx); Object.Destroy(outT); Object.DestroyImmediate(root);
                                log.AppendLine("ICONBAT " + a[2] + " " + size + " 범위 " + bb.size.ToString("F3"));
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
