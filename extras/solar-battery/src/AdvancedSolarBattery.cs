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
        public const int ItemIndex = 24001;
        public const string ItemName = "ASB_SolarBattery";
        public static Main instance;
        public static Item_Base item, baseBattery;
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
            ItemManager.GetAllItems().RemoveAll(x => x != null && x.UniqueIndex == ItemIndex);
            foreach (var o in created) if (o) Destroy(o);
            created.Clear(); batteries.Clear();
            item = null; baseBattery = null;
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
            SetName(item, "고급 자가발전 배터리", "Advanced Solar Battery",
                "작은 태양광 판이 달린 고급 배터리예요. 기계에 꽂아 두면 비가 오지 않는 낮 동안 스스로 충전되고, 낮 한 번이면 빈 배터리가 가득 차요. 지붕 아래에서도 충전돼요.",
                "An advanced battery with a small solar panel. While installed in a machine it charges itself during the day when it isn't raining; one full day fills an empty battery. Works under a roof too.");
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
        }

        // ---------------- 아이콘: 원래 고급 배터리 아이콘에 작은 태양광 판을 코드로 그려 얹음 ----------------
        public static Texture2D iconTex;
        static Sprite MakeIcon(Sprite sp)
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
                // 판: 아이콘 오른쪽 위 모서리에 비스듬한 평행사변형(남색 셀 + 은색 테두리 + 진한 외곽선)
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
                        else if (led) c = new Color(0.30f, 0.92f, 1.00f, 1f);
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

        // ---------------- 태양광 판 모델 ----------------
        public static float PanelInset = 0.9f, PanelThick = 0.008f, PanelLift = 0.014f; // 판C: 얇은 판을 받침 기둥 2개 위에(최첨단 느낌)
        // 판C(최첨단): 검은 단결정 셀(남색 빛 살짝) + 가는 은색 선 + 건메탈 테두리 + 안쪽 테두리 청록 LED 선(빛남)
        static Material panelMat; public static Texture2D panelEmis;
        public static Color LedCharge = new Color(0.15f, 0.85f, 1.0f), LedFull = new Color(0.25f, 1.0f, 0.45f);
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
        public Transform src; public bool needPanel;
        void LateUpdate()
        {
            if (needPanel) { Vector3 up; if (Main.TryHandUp(gameObject, out up)) { Main.AddPanel(gameObject, up); needPanel = false; Debug.Log("[ASB] 손 모델에 판 붙임 위=" + up.ToString("F2")); } }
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
                var nc = new ItemModelConnection() { item = Main.item, model = m };
                tr.SetValue(conns.Concat(new[] { nc }).ToArray());
            }
            catch (Exception e) { Debug.LogWarning("[ASB] 배터리 칸 준비 실패: " + e.Message); }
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
                if (!Raft_Network.IsHost || !Charging) return;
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
