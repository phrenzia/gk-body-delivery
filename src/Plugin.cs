using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace GKBodyDelivery
{
    /// <summary>
    /// A slot at the left end of the hotbar (left of the GK Potions and bone steed slots when those are installed).
    /// Each click delivers one body the way the donkey does: same quality, same place, same notice.
    /// </summary>
    [BepInPlugin("gkbodydelivery.button", "GK Body Delivery", "0.1.0")]
    public class Plugin : BaseUnityPlugin
    {
        public static ManualLogSource Log;
        public static bool BlockGameInput;

        // where the donkey stands when he unloads outside the mortuary
        static readonly Vector3 CemeteryPoint = new Vector3(3676f, -2016f, 0f);
        const float ClickGap = 1f; // one body per click, even on a double-click

        Rect _toolbar, _slot;
        float _nextMeasure, _toastUntil, _readyAt, _flashUntil;
        string _toast;
        int _skip;

        static readonly Color SlotEdge = Hex("17120D"), SlotFill = Hex("2E2924"), SlotRim = Hex("6C6253"), Flash = Hex("E9BE81");
        static readonly Color Parch2 = Hex("F4EBD6"), Dark = Hex("3A2E22");

        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        void Awake()
        {
            Log = Logger;
            new Harmony("gkbodydelivery.button").PatchAll();
            Log.LogInfo("GK Body Delivery 0.1.0 loaded.");
        }

        void Start()
        {
            // the slots already between us and the hotbar
            var mods = BepInEx.Bootstrap.Chainloader.PluginInfos;
            if (mods.ContainsKey("gkbonesteed.mount")) _skip += 1;
            if (mods.ContainsKey("gkenergypotion.tonic")) _skip += 2;
        }

        static bool InGame => MainGame.game_started && MainGame.me != null && MainGame.me.player != null && MainGame.me.save != null;
        static bool MetDonkey => MainGame.me.player.GetParam("met_donkey") >= 1f;

        void Update()
        {
            if (!InGame || !BaseGUI.all_guis_closed) { BlockGameInput = false; return; }
            BlockGameInput = _slot.Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y));
        }

        // ---------- the delivery ----------

        void Deliver()
        {
            if (!MetDonkey) { Toast("You haven't met the donkey yet."); return; }
            if (Time.unscaledTime < _readyAt) return;
            _readyAt = Time.unscaledTime + ClickGap;
            try
            {
                var p = MainGame.me.player;
                // the same tiers the donkey's script reads: they rise as the story goes on
                int min = Mathf.Max(1, p.GetParamInt("body_min")), max = Mathf.Max(min, p.GetParamInt("body_max"));
                int soulMin = p.GetParamInt("soul_min"), soulMax = p.GetParamInt("soul_max");
                if (soulMax <= 0 || !DLCEngine.IsDLCAvailable(DLCEngine.DLCVersion.Souls)) soulMin = soulMax = -1;
                var body = MainGame.me.save.GenerateBody(min, max, soulMin, soulMax);
                if (body == null) { Toast("No body could be found."); return; }

                var hatch = WorldMap.GetWorldGameObjectByCustomTag("morgue_throw_out");
                bool inside = hatch != null && HatchFixed(hatch);
                if (inside) hatch.DropItem(body, Direction.Down, default(Vector3), 3f, false);
                else p.DropItem(body, Direction.Up, CemeteryPoint, 3f, false);

                p.SetParam("cur_bodies_count", p.GetParam("cur_bodies_count") + 1f);
                _flashUntil = Time.unscaledTime + 0.35f;
                try { GUIElements.me.body_arrived_gui.Display(); } catch { }
                try { Sounds.PlaySound("gui_item_pickup"); } catch { }
                Toast(inside ? "A body slid down the mortuary chute." : "A body was left outside the mortuary.");
                Log.LogInfo("Delivered a body " + (inside ? "to the mortuary" : "outside") + " (tiers " + min + "-" + max + ", soul " + soulMin + "-" + soulMax + ").");
            }
            catch (Exception e) { Log.LogWarning("Delivery failed: " + e); Toast("The delivery failed."); }
        }

        /// <summary>Both ends of the corpse chute are repaired, so bodies land inside.</summary>
        static bool HatchFixed(WorldGameObject hatchOut)
        {
            if (MainGame.me.player.GetParam("fixed_morgue_throw") >= 1f) return true;
            var hatchIn = WorldMap.GetWorldGameObjectByCustomTag("morgue_throw_in");
            return hatchIn != null && hatchIn.GetParam("fixed") >= 1f && hatchOut.GetParam("fixed") >= 1f;
        }

        // ---------- the slot ----------

        void OnGUI()
        {
            if (!InGame || !BaseGUI.all_guis_closed) return;
            GUI.depth = -50;
            if (Time.unscaledTime >= _nextMeasure)
            {
                _nextMeasure = Time.unscaledTime + 1f;
                try { _toolbar = Hud.ScreenRectOf(GUIElements.me.hud.toolbar.keyboard.transform); } catch { _toolbar = Rect.zero; }
            }
            if (_toolbar.width < 10) { _slot = Rect.zero; return; }
            float k = Mathf.Max(1, Mathf.Min(Screen.height / 1080, Screen.width / 1280)); // like the game's HUD: same pixel size up to 1440p
            Hud.Slots(_toolbar, k, out float size, out float gap);
            _slot = new Rect(_toolbar.x - (_skip + 1) * (gap + size), _toolbar.y + (_toolbar.height - size) / 2f, size, size);
            DrawSlot(k);
            DrawToast(k);
        }

        void DrawSlot(float k)
        {
            var r = _slot;
            bool ready = MetDonkey && Time.unscaledTime >= _readyAt, hover = r.Contains(Event.current.mousePosition);
            Fill(r, Time.unscaledTime < _flashUntil ? Flash : SlotEdge);
            Fill(Inset(r, 3 * k), hover && ready ? Color.Lerp(SlotFill, SlotRim, 0.35f) : SlotFill);
            Fill(new Rect(r.x + 3 * k, r.y + 3 * k, r.width - 6 * k, 2 * k), SlotRim);

            // whole-pixel scaled so it stays crisp
            var area = Inset(r, 6 * k);
            float scale = Mathf.Max(1f, Mathf.Floor(Mathf.Min(area.width / BodyArt.W, area.height / BodyArt.H)));
            var old = GUI.color;
            GUI.color = ready ? Color.white : new Color(0.6f, 0.6f, 0.6f, 0.6f);
            GUI.DrawTexture(new Rect(Mathf.Round(area.center.x - BodyArt.W * scale / 2f), Mathf.Round(area.center.y - BodyArt.H * scale / 2f), BodyArt.W * scale, BodyArt.H * scale), BodyArt.Get());
            GUI.color = old;

            if (hover) Tooltip(new Vector2(r.x, r.y - 30 * k), MetDonkey ? "Body delivery · click for one body" : "Body delivery · meet the donkey first", k);

            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) { e.Use(); Deliver(); }
        }

        void Toast(string t) { _toast = t; _toastUntil = Time.unscaledTime + 2f; }

        void DrawToast(float k)
        {
            if (_toast == null || Time.unscaledTime >= _toastUntil) return;
            var st = S(Mathf.RoundToInt(14 * k), Parch2, FontStyle.Bold, TextAnchor.MiddleCenter);
            var size = st.CalcSize(new GUIContent(_toast));
            var r = new Rect(Screen.width / 2f - size.x / 2f - 14 * k, _toolbar.y - 150 * k, size.x + 28 * k, 32 * k);
            Fill(r, new Color(0.1f, 0.08f, 0.06f, 0.85f));
            GUI.Label(r, _toast, st);
        }

        // ---------- small IMGUI helpers ----------
        static readonly Dictionary<Color, Texture2D> Tex = new Dictionary<Color, Texture2D>();
        static readonly Dictionary<string, GUIStyle> Styles = new Dictionary<string, GUIStyle>();

        static Rect Inset(Rect r, float d) => new Rect(r.x + d, r.y + d, r.width - 2 * d, r.height - 2 * d);

        static void Fill(Rect r, Color c)
        {
            if (!Tex.TryGetValue(c, out var t) || t == null)
            {
                t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                t.SetPixel(0, 0, c); t.Apply(); Tex[c] = t;
            }
            GUI.DrawTexture(r, t);
        }

        static GUIStyle S(int size, Color c, FontStyle fs, TextAnchor a)
        {
            string key = size + "|" + c + "|" + fs + "|" + a;
            if (Styles.TryGetValue(key, out var st)) return st;
            st = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = fs, alignment = a, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
            st.normal.textColor = c;
            Styles[key] = st;
            return st;
        }

        static void Tooltip(Vector2 at, string tip, float k)
        {
            var st = S(Mathf.RoundToInt(12 * k), Parch2, FontStyle.Bold, TextAnchor.MiddleCenter);
            var size = st.CalcSize(new GUIContent(tip));
            var r = new Rect(at.x, at.y, size.x + 16 * k, 24 * k);
            r.x = Mathf.Max(4, Mathf.Min(r.x, Screen.width - r.width - 4));
            Fill(r, SlotEdge);
            Fill(Inset(r, 1), Dark);
            GUI.Label(r, tip, st);
        }
    }

    /// <summary>Clicking the slot doesn't swing a tool or walk the Keeper.</summary>
    [HarmonyPatch]
    static class InputBlock
    {
        [HarmonyPatch(typeof(LazyInput), nameof(LazyInput.GetKeyDown)), HarmonyPrefix]
        static bool KeyDown(GameKey key, ref bool __result)
        {
            if (!Plugin.BlockGameInput || (key != GameKey.LeftClick && key != GameKey.RightClick)) return true;
            __result = false; return false;
        }

        [HarmonyPatch(typeof(LazyInput), nameof(LazyInput.GetKey)), HarmonyPrefix]
        static bool Key(GameKey key, ref bool __result)
        {
            if (!Plugin.BlockGameInput || (key != GameKey.LeftClick && key != GameKey.RightClick)) return true;
            __result = false; return false;
        }

        [HarmonyPatch(typeof(LazyInput), nameof(LazyInput.AnyClick)), HarmonyPrefix]
        static bool Click(ref bool __result) { if (!Plugin.BlockGameInput) return true; __result = false; return false; }
    }
}
