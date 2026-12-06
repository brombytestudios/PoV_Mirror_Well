// Fenster des Spiegelbrunnens (Jotunn GUIManager.CustomGUIFront, Eingabe gesperrt solange offen):
// links die Ringe im Inventar (rollbar), rechts entweder die Eigenschaften des gewaehlten Rings mit Preis und Knopf
// "Reflect", oder bei offener Wahl die zwei Spiegelbilder nebeneinander mit je einem Knopf. Waehlen braucht zwei Klicks
// (der erste schaltet den Knopf auf "Click again", der zweite fruehestens nach 0,4 s und innerhalb von 5 s).
// Schliesst mit Escape, dem Knopf X, ueber 5 m Abstand, beim Tod oder wenn Inventar/Menue aufgehen.
// Aussehen aus der SeneaL API (Themes), sonst eigene Farben wie beim PoV Recycler; Akzent lila.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Jotunn.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Senfdeckel.PoVMirrorWell
{
    static class WellWindow
    {
        // Masse nach SeneaL UI (CraftView/TemperView, siehe Notiz spiegelbrunnen-1.1.0-vorschau.md): PadX 22, Zeilen 44 hoch
        // mit 4 Abstand, Knopf 50 hoch, Rahmen-Sprite mit 68 Schattenrand.
        const float W = 920f, H = 620f, PadX = 22f, ListW = 290f, Gap = 20f, Top = 92f, Bottom = 58f;
        const float RowH = 44f, RowGap = 4f, ListTop = 56f, FramePad = 68f, BtnH = 50f;
        const float MaxDistance = 5f, ArmDelay = 0.4f, ArmTimeout = 5f;

        class RingRow
        {
            public GameObject Go;
            public Button Button;
            public Image Back, Slot, Icon;
            public TextMeshProUGUI Name, State;
            public ItemDrop.ItemData Item;
            public bool Worn;
            public CanvasGroup Group;
        }

        static GameObject root;
        static RectTransform rt, win, listContent, right, pair, ornament;
        static Image shade, frame, inner, ruleL, ruleR, diaL, diaR, closeImg, closeIcon, listBox, detailSep, costBack, costSlot, costIcon,
            reflectImg, scrollTrack, scrollThumb;
        static Image[] takeImg = new Image[2], colBg = new Image[2], colSep = new Image[2];
        static CanvasGroup reflectGroup;
        static CanvasGroup[] takeGroup = new CanvasGroup[2];
        static Button closeBtn, reflectBtn;
        static Button[] takeBtn = new Button[2];
        static TextMeshProUGUI title, subtitle, info, listHead, listHint, ringName, ringSub, current, costName, costAmount, costHave, reflectTxt, closeTxt;
        static TextMeshProUGUI[] colHead = new TextMeshProUGUI[2], colText = new TextMeshProUGUI[2], takeTxt = new TextMeshProUGUI[2];
        static readonly List<RingRow> rows = new List<RingRow>();
        static Canvas canvas;
        static bool blocked, styleDirty = true, themeHooked, themed, dirty;
        static MirrorWell well;
        static ItemDrop.ItemData selected;
        static int armed = -1;
        static float armedAt, nextScan;
        static string lastScan = "", message = "";
        static int wornCount, freeCount;
        static Sprite sWindow, sInner, sCard, sButton, sButtonHover, sPrimary, sPrimaryHover, sRowHover, sRowOn, sTrack, sChip, sRow, sClose;
        static TMP_FontAsset fBody, fStrong, fTitle;
        // SeneaL-Palette (Theme-Farben, wo die API sie liefert; sonst die festen Werte aus SeneaL UI 1.2.10).
        static Color cText, cMuted, cOnPrimary, cGood, cBad, cShade, cLabel;
        static readonly Color Linen = Rgb(0xCF, 0xC3, 0xAB);

        static string Green { get { return Hex(cGood); } }
        static string Red { get { return Hex(cBad); } }

        public static bool IsOpen { get { return root != null && root.activeSelf; } }

        public static bool IsAt(MirrorWell w) { return IsOpen && well == w; }

        public static void Open(MirrorWell w)
        {
            if (GUIManager.IsHeadless() || GUIManager.CustomGUIFront == null) return;
            if (!PoV.Ready) { Message("The Mirror Well cannot read Path of Valheiman items (see the log)"); return; }
            if (root == null) Build();
            well = w;
            message = "";
            armed = -1;
            lastScan = "";
            nextScan = 0f;
            if (!root.activeSelf) root.SetActive(true);
            root.transform.SetAsLastSibling();
            if (!blocked) { GUIManager.BlockInput(true); blocked = true; }
            Scan(Player.m_localPlayer);
            if (selected == null || !rowsHave(selected)) SelectDefault();
            dirty = true;
            Refresh();
        }

        public static void Close()
        {
            if (root != null && root.activeSelf) root.SetActive(false);
            if (blocked) { GUIManager.BlockInput(false); blocked = false; }
            well = null;
            armed = -1;
        }

        public static void Tick()
        {
            if (!IsOpen) return;
            Player p = Player.m_localPlayer;
            if (p == null || p.IsDead() || well == null || well.gameObject == null ||
                Vector3.Distance(p.transform.position, well.transform.position) > MaxDistance ||
                InventoryGui.IsVisible() || Menu.IsVisible() || (Minimap.instance != null && Minimap.IsOpen()))
            {
                Close();
                return;
            }
            if (styleDirty) ApplyStyle();
            if (Time.unscaledTime >= nextScan)
            {
                nextScan = Time.unscaledTime + 0.5f;
                Scan(p);
            }
            if (armed >= 0 && Time.unscaledTime - armedAt > ArmTimeout) { armed = -1; message = ""; dirty = true; }
            if (dirty) Refresh();
        }

        // --- Ringe im Inventar ---

        static void Scan(Player p)
        {
            if (p == null) return;
            var rings = new List<ItemDrop.ItemData>();
            foreach (ItemDrop.ItemData it in p.GetInventory().GetAllItems())
                if (PoV.IsRing(it)) rings.Add(it);
            // Getragene Ringe ans Ende (sie bleiben gesperrt), sonst nach Platz im Inventar.
            var worn = new HashSet<ItemDrop.ItemData>();
            foreach (ItemDrop.ItemData it in rings) if (PoV.Worn(p, it)) worn.Add(it);
            rings.Sort(delegate(ItemDrop.ItemData a, ItemDrop.ItemData b)
            {
                int w = worn.Contains(a).CompareTo(worn.Contains(b));
                if (w != 0) return w;
                int c = a.m_gridPos.y.CompareTo(b.m_gridPos.y);
                return c != 0 ? c : a.m_gridPos.x.CompareTo(b.m_gridPos.x);
            });
            // Fingerabdruck der Liste: Reihenfolge, Zustand, getragen, Werte (aendert sich nach Spiegeln/Waehlen).
            var sb = new StringBuilder();
            foreach (ItemDrop.ItemData it in rings)
            {
                sb.Append(it.GetHashCode()).Append(Reflect.IsPending(it) ? 'P' : Reflect.IsMirrored(it) ? 'M' : '-')
                  .Append(worn.Contains(it) ? 'E' : '-').Append(it.m_gridPos.x).Append(',').Append(it.m_gridPos.y).Append(';');
                string raw;
                if (it.m_customData != null && it.m_customData.TryGetValue("pt.gear", out raw)) sb.Append(raw.GetHashCode());
                sb.Append('|');
            }
            sb.Append(Reflect.Have(p));
            string key = sb.ToString();
            if (key == lastScan) return;
            lastScan = key;
            Fill(rings, p);
            if (selected != null && !rings.Contains(selected)) { selected = null; armed = -1; }
            if (selected == null) SelectDefault();
            dirty = true;
        }

        static bool rowsHave(ItemDrop.ItemData it)
        {
            foreach (RingRow r in rows) if (r.Go.activeSelf && r.Item == it) return true;
            return false;
        }

        // Zuerst ein Ring mit offener Wahl, sonst der erste spiegelbare, sonst der erste ueberhaupt (damit seine Werte und
        // der Grund, warum er nicht geht, zu sehen sind).
        static void SelectDefault()
        {
            Player p = Player.m_localPlayer;
            ItemDrop.ItemData first = null, any = null;
            foreach (RingRow r in rows)
            {
                if (!r.Go.activeSelf || r.Item == null) continue;
                if (Reflect.IsPending(r.Item)) { selected = r.Item; return; }
                if (any == null) any = r.Item;
                if (first == null && SafeWhyNot(p, r.Item) == null) first = r.Item;
            }
            selected = first ?? any;
        }

        // Hinweis zu getragenen Ringen (oben ueber der Liste und unten in der Infozeile).
        static string WornHint()
        {
            if (wornCount == 0) return "";
            if (freeCount == 0) return wornCount == 1 ? "Your only ring is worn. Take it off to reflect it." : "All your rings are worn. Take one off to reflect it.";
            return "Worn rings are listed last. Take one off to reflect it.";
        }

        static string SafeWhyNot(Player p, ItemDrop.ItemData it)
        {
            try { return Reflect.WhyNot(p, it); }
            catch (Exception e) { PoVMirrorWellPlugin.WarnOnce("whynot", "Pruefung fehlgeschlagen: " + e); return "The ring cannot be read"; }
        }

        static void Fill(List<ItemDrop.ItemData> rings, Player p)
        {
            while (rows.Count < rings.Count) rows.Add(MakeRow(rows.Count));
            wornCount = freeCount = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                RingRow r = rows[i];
                bool on = i < rings.Count;
                if (r.Go.activeSelf != on) r.Go.SetActive(on);
                r.Item = on ? rings[i] : null;
                r.Worn = false;
                if (!on) continue;
                ItemDrop.ItemData it = r.Item;
                r.Worn = PoV.Worn(p, it);
                if (r.Worn) wornCount++; else freeCount++;
                Sprite icon = null;
                try { icon = it.GetIcon(); } catch { }
                r.Icon.sprite = icon;
                r.Icon.enabled = icon != null;
                r.Name.text = Localization.instance.Localize(it.m_shared.m_name);
                string state;
                if (Reflect.IsPending(it)) state = "<color=" + Hex(PoVMirrorWellPlugin.PurpleLight) + ">Choose a reflection</color>";
                else if (r.Worn) state = "Worn - take it off to reflect it";
                else if (Reflect.IsReflected(it)) state = "<color=" + Hex(PoVMirrorWellPlugin.PurpleLight) + ">Reflected</color>";
                else
                {
                    string why = SafeWhyNot(p, it);
                    state = why == null ? "Can be reflected" : why;
                }
                r.State.text = state;
            }
            listContent.sizeDelta = new Vector2(listContent.sizeDelta.x, Mathf.Max(1, rings.Count) * (RowH + RowGap) + RowGap);
            listHead.text = rings.Count == 0 ? "No rings in your inventory" : "Your rings (" + rings.Count + ")";
            listHint.text = WornHint();
        }

        // --- Rechte Seite ---

        static void Refresh()
        {
            dirty = false;
            Player p = Player.m_localPlayer;
            foreach (RingRow r in rows)
                if (r.Go.activeSelf) RowLook(r, r.Item == selected);

            string a = null, b = null;
            bool pending = selected != null && Reflect.Pending(selected, out a, out b);
            pair.gameObject.SetActive(pending);
            right.gameObject.SetActive(!pending);

            if (selected == null)
            {
                ringName.text = "No rings";
                ringName.color = cText;
                ringSub.text = "Carry a full rare ring in your inventory.";
                current.text = "<color=" + Hex(cMuted) + ">Only full rare rings (all six properties, identified, not corrupted) can be reflected. " +
                    "Mirrored rings cannot. Worn rings must be taken off first.\n\nIn the water the ring shows two reflections. In most of them some " +
                    "properties turn negative and the others double; rarely every property doubles. One reflection must be taken, there is no way back.</color>";
                SetCost(p);
                SetEnabled(reflectBtn, reflectGroup, false);
                Info(message);
                return;
            }

            string name = Localization.instance.Localize(selected.m_shared.m_name);
            if (pending)
            {
                for (int i = 0; i < 2; i++)
                {
                    string v = i == 0 ? a : b;
                    colHead[i].text = (i == 0 ? "Reflection A" : "Reflection B") +
                        (Variants.AllDoubled(v) ? "  <color=" + Green + ">perfect</color>" : "");
                    colText[i].text = Lines(selected, v);
                    takeTxt[i].text = armed == i ? "Click again" : "Take " + (i == 0 ? "A" : "B");
                    SetEnabled(takeBtn[i], takeGroup[i], !PoV.Worn(p, selected));
                }
                Info(message.Length > 0 ? message : PoV.Worn(p, selected) ? "This ring is worn. Take it off to choose a reflection." :
                    "The ring stays bound to the well until you take one reflection. You can leave and come back later.");
                return;
            }

            ringName.text = name;
            ringName.color = Reflect.IsReflected(selected) ? PoVMirrorWellPlugin.PurpleLight : cText;
            current.text = Lines(selected, null);
            SetCost(p);
            string why = SafeWhyNot(p, selected);
            bool afford = Reflect.Have(p) >= PoVMirrorWellPlugin.CostAmount;
            ringSub.text = PoV.Worn(p, selected) ? "Worn - take it off to reflect it" : why == null ? "Can be reflected" : why;
            SetEnabled(reflectBtn, reflectGroup, why == null && afford);
            reflectTxt.text = "Reflect";
            if (message.Length > 0) Info(message);
            else if (PoV.Worn(p, selected)) Info(freeCount == 0 ? WornHint() : "This ring is worn. Take it off to reflect it.");
            else if (why != null) Info(why + ".");
            else if (!afford) Info("You need " + PoVMirrorWellPlugin.CostAmount + " " + Reflect.CostName + ".");
            else Info("Reflect: pay and see two reflections. One of them must be taken; the ring then becomes Mirrored.");
        }

        // Kosten wie SeneaLs Anforderungs-Chip: Symbol im Feld, Name, rechts Menge (lila, rot wenn zu wenig) und Bestand.
        static void SetCost(Player p)
        {
            int have = Reflect.Have(p), need = PoVMirrorWellPlugin.CostAmount;
            Sprite icon = Reflect.CostIcon;
            costIcon.sprite = icon;
            costIcon.enabled = icon != null;
            costName.text = Reflect.CostName;
            costAmount.text = need.ToString(CultureInfo.InvariantCulture);
            costAmount.color = have >= need ? PoVMirrorWellPlugin.PurpleLight : cBad;
            costHave.text = "you have " + have.ToString(CultureInfo.InvariantCulture);
            costHave.color = have >= need ? cMuted : cBad;
        }

        static void SetEnabled(Button b, CanvasGroup g, bool on)
        {
            if (b.interactable != on) b.interactable = on;
            g.alpha = on ? 1f : 0.45f;
        }

        // Zahlen in einer Zeile hervorheben (fett, Farbe), Tags in der Zeile bleiben unberuehrt.
        static string Emphasize(string s, string color)
        {
            if (string.IsNullOrEmpty(s)) return s;
            var sb = new StringBuilder(s.Length + 32);
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '<')
                {
                    int end = s.IndexOf('>', i);
                    if (end < 0) { sb.Append(s, i, s.Length - i); break; }
                    sb.Append(s, i, end - i + 1);
                    i = end + 1;
                    continue;
                }
                bool sign = (c == '+' || c == '-' || c == '−') && i + 1 < s.Length && char.IsDigit(s[i + 1]);
                if (char.IsDigit(c) || sign)
                {
                    int j = i + 1;
                    while (j < s.Length && (char.IsDigit(s[j]) || ((s[j] == '.' || s[j] == ',') && j + 1 < s.Length && char.IsDigit(s[j + 1])))) j++;
                    if (j < s.Length && s[j] == '%') j++;
                    sb.Append("<b>");
                    if (color != null) sb.Append("<color=").Append(color).Append('>');
                    sb.Append(s, i, j - i);
                    if (color != null) sb.Append("</color>");
                    sb.Append("</b>");
                    i = j;
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        static string Lines(ItemDrop.ItemData it, string variant)
        {
            List<Reflect.Row> list;
            try { list = variant == null ? Reflect.Current(it) : Reflect.Preview(it, variant); }
            catch (Exception e)
            {
                PoVMirrorWellPlugin.WarnOnce("preview", "Vorschau fehlgeschlagen: " + e);
                return "<color=" + Red + ">The ring cannot be read.</color>";
            }
            string muted = Hex(cMuted), linen = Hex(Linen), accent = Hex(PoVMirrorWellPlugin.PurpleLight);
            var sb = new StringBuilder();
            foreach (Reflect.Row r in list)
            {
                string col, num, tag = "";
                if (variant == null) { col = r.Divine ? "#FF4A3A" : linen; num = r.Divine ? null : accent; }
                else if (r.Mark == Variants.Doubled) { col = Green; num = null; tag = "x" + Num(PoVMirrorWellPlugin.DoubleFactor); }
                else if (r.Mark == Variants.Inverted) { col = Red; num = null; tag = "x" + Num(PoVMirrorWellPlugin.InvertFactor); }
                else { col = muted; num = null; tag = "unchanged"; }
                sb.Append("<color=").Append(col).Append('>').Append(Emphasize(Signs.Fix(r.Text) ?? "?", num)).Append("</color>");
                if (tag.Length > 0) sb.Append("  <color=").Append(muted).Append("><size=78%>").Append(tag).Append("</size></color>");
                sb.Append('\n');
            }
            if (list.Count == 0) sb.Append("<color=").Append(muted).Append(">No properties</color>");
            return sb.ToString();
        }

        static string Num(float v)
        {
            return Mathf.Abs(v - Mathf.Round(v)) < 0.001f ? Mathf.RoundToInt(v).ToString(CultureInfo.InvariantCulture) : v.ToString("0.##", CultureInfo.InvariantCulture);
        }

        static void Info(string text)
        {
            if (info.text != text) info.text = text;
        }

        // --- Klicks ---

        static void OnRow(int i)
        {
            if (i < 0 || i >= rows.Count || rows[i].Item == null) return;
            if (selected != rows[i].Item) { selected = rows[i].Item; armed = -1; message = ""; }
            dirty = true;
        }

        static void OnReflect()
        {
            Player p = Player.m_localPlayer;
            if (selected == null || p == null) return;
            string msg;
            bool ok;
            try { ok = Reflect.TryReflect(p, selected, out msg); }
            catch (Exception e)
            {
                PoVMirrorWellPlugin.Log.LogError("Spiegeln fehlgeschlagen: " + e);
                ok = false;
                msg = "The reflection failed (see the log); nothing was paid";
            }
            message = msg ?? "";
            if (!ok) Message(message);
            armed = -1;
            lastScan = "";
            nextScan = 0f;
            dirty = true;
        }

        static void OnTake(int which)
        {
            Player p = Player.m_localPlayer;
            if (selected == null || p == null) return;
            if (armed != which)
            {
                armed = which;
                armedAt = Time.unscaledTime;
                message = "Reflection " + (which == 0 ? "A" : "B") + " will replace the ring for good. Click again to take it.";
                dirty = true;
                return;
            }
            if (Time.unscaledTime - armedAt < ArmDelay) return;
            armed = -1;
            string msg;
            bool ok;
            try { ok = Reflect.TryTake(p, selected, which, out msg); }
            catch (Exception e)
            {
                PoVMirrorWellPlugin.Log.LogError("Waehlen fehlgeschlagen: " + e);
                ok = false;
                msg = "Taking the reflection failed (see the log); the choice is still open";
            }
            message = msg ?? "";
            Message(message);
            lastScan = "";
            nextScan = 0f;
            dirty = true;
        }

        static void Message(string text)
        {
            if (string.IsNullOrEmpty(text) || Player.m_localPlayer == null) return;
            Player.m_localPlayer.Message(MessageHud.MessageType.Center, text, 0, null, false);
        }

        // --- Aufbau nach SeneaL UI 1.2.10 (Masse und Teile aus CraftView/TemperView, per Mono.Cecil gelesen): Rahmen-Sprite
        //     mit 68 Schattenrand und Innenlinie, Titel mit Zierlinien und zwei Rauten, Listenzeilen ohne Rahmen bis Hover oder
        //     Auswahl, Karten fuer die zwei Spiegelbilder, Kosten als Anforderungs-Chip, goldene Hauptknoepfe (SeneaLs Primary),
        //     Abdunkeln dahinter. Lila bleibt der Akzent (Titel, Rauten, Linien, Auswahl, Mengen, Rollbalken).
        //     Ohne SeneaL-Theme: dieselbe Anordnung mit SeneaLs festen Farben als Flaechen. ---

        static float uiMult = 1f;
        static Sprite ruleRise, ruleFall;

        static void Build()
        {
            Transform parent = GUIManager.CustomGUIFront.transform;
            canvas = GUIManager.CustomGUIFront.GetComponentInParent<Canvas>();
            root = new GameObject("PoVMirrorWellWindow", typeof(RectTransform));
            rt = root.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Stretch(rt, 0f);
            // Abdunkeln wie SeneaLs Dialoge; faengt Klicks ab, schliesst aber nicht (Escape oder X).
            shade = root.AddComponent<Image>();
            shade.raycastTarget = true;

            GameObject wg = new GameObject("Window", typeof(RectTransform));
            win = wg.GetComponent<RectTransform>();
            win.SetParent(rt, false);
            Pin(win, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W, H));
            frame = MakeImage(win, "Frame");
            inner = MakeImage(win, "Inner");
            Stretch(inner.rectTransform, 5f);

            // Titel mit Zierlinien und Rauten
            GameObject og = new GameObject("Ornament", typeof(RectTransform));
            ornament = og.GetComponent<RectTransform>();
            ornament.SetParent(win, false);
            Pin(ornament, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(W - 2 * PadX, 32));
            ruleL = MakeImage(ornament, "RuleL");
            ruleR = MakeImage(ornament, "RuleR");
            diaL = MakeImage(ornament, "DiamondL");
            diaR = MakeImage(ornament, "DiamondR");
            diaL.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            diaR.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            title = MakeText(ornament, "Title");
            Pin(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(W - 260, 32));
            title.alignment = TextAlignmentOptions.Center;
            title.text = WellPiece.DisplayName;
            subtitle = MakeText(win, "Subtitle");
            Pin(subtitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -52), new Vector2(W - 2 * PadX - 120, 22));
            subtitle.alignment = TextAlignmentOptions.Center;
            subtitle.text = "Lay a full rare ring into the water and pay: it shows two reflections, and one of them becomes the ring.";

            closeBtn = MakeButton(win, "Close", out closeImg, out closeTxt);
            Pin(closeBtn.GetComponent<RectTransform>(), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -14), new Vector2(38, 36));
            closeIcon = MakeImage(closeBtn.transform, "Icon");
            Pin(closeIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16, 16));
            closeTxt.text = "X";
            closeBtn.onClick.AddListener(Close);

            // Liste links: Kopf, Hinweis, Kasten mit Zeilen und schmalem Rollbalken
            listHead = MakeText(win, "ListHead");
            Pin(listHead.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(PadX + 4, -Top), new Vector2(ListW - 8, 16));
            listHint = MakeText(win, "ListHint");
            Wrap(listHint);
            Pin(listHint.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(PadX + 4, -(Top + 19)), new Vector2(ListW - 8, 34));
            listBox = MakeImage(win, "ListBox");
            RectTransform lb = listBox.rectTransform;
            lb.anchorMin = new Vector2(0, 0); lb.anchorMax = new Vector2(0, 1); lb.pivot = new Vector2(0, 1);
            lb.offsetMin = new Vector2(PadX, Bottom); lb.offsetMax = new Vector2(PadX + ListW, -(Top + ListTop));

            GameObject vp = new GameObject("Viewport", typeof(RectTransform));
            RectTransform vr = vp.GetComponent<RectTransform>();
            vr.SetParent(lb, false);
            vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one; vr.pivot = new Vector2(0, 1);
            vr.offsetMin = new Vector2(6, 6); vr.offsetMax = new Vector2(-12, -6);
            vp.AddComponent<RectMask2D>();
            Image vpHit = vp.AddComponent<Image>(); // fuer das Mausrad
            vpHit.color = new Color(0, 0, 0, 0);
            GameObject content = new GameObject("Content", typeof(RectTransform));
            listContent = content.GetComponent<RectTransform>();
            listContent.SetParent(vr, false);
            listContent.anchorMin = new Vector2(0, 1); listContent.anchorMax = new Vector2(1, 1); listContent.pivot = new Vector2(0.5f, 1);
            listContent.anchoredPosition = Vector2.zero;
            listContent.sizeDelta = new Vector2(0, RowH);

            GameObject sbg = new GameObject("Scrollbar", typeof(RectTransform));
            RectTransform sbr = sbg.GetComponent<RectTransform>();
            sbr.SetParent(lb, false);
            sbr.anchorMin = new Vector2(1, 0); sbr.anchorMax = new Vector2(1, 1); sbr.pivot = new Vector2(1, 0.5f);
            sbr.offsetMin = new Vector2(-7, 10); sbr.offsetMax = new Vector2(-4, -10);
            scrollTrack = sbg.AddComponent<Image>();
            scrollTrack.raycastTarget = true;
            GameObject area = new GameObject("Area", typeof(RectTransform));
            RectTransform ar = area.GetComponent<RectTransform>();
            ar.SetParent(sbr, false);
            Stretch(ar, 0f);
            scrollThumb = MakeImage(ar, "Handle");
            scrollThumb.raycastTarget = true;
            Stretch(scrollThumb.rectTransform, 0f);
            Scrollbar bar = sbg.AddComponent<Scrollbar>();
            bar.handleRect = scrollThumb.rectTransform;
            bar.targetGraphic = scrollThumb;
            bar.direction = Scrollbar.Direction.BottomToTop;
            Navigation none = new Navigation();
            none.mode = Navigation.Mode.None;
            bar.navigation = none;

            ScrollRect sr = lb.gameObject.AddComponent<ScrollRect>();
            sr.content = listContent;
            sr.viewport = vr;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 30f;
            sr.inertia = false;
            sr.verticalScrollbar = bar;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            // Rechts: gewaehlter Ring
            float rx = PadX + ListW + Gap, rw = W - rx - PadX;
            GameObject rg = new GameObject("Ring", typeof(RectTransform));
            right = rg.GetComponent<RectTransform>();
            right.SetParent(win, false);
            right.anchorMin = new Vector2(0, 0); right.anchorMax = new Vector2(0, 1); right.pivot = new Vector2(0, 1);
            right.offsetMin = new Vector2(rx, Bottom); right.offsetMax = new Vector2(rx + rw, -Top + 6);
            ringName = MakeText(right, "Name");
            Pin(ringName.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 0), new Vector2(rw - 4, 30));
            ringSub = MakeText(right, "Sub");
            Pin(ringSub.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -30), new Vector2(rw - 4, 18));
            detailSep = MakeImage(right, "Separator");
            Pin(detailSep.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -56), new Vector2(rw, 1));
            current = MakeText(right, "Lines");
            Wrap(current);
            Pin(current.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -68), new Vector2(rw, 300));

            float cwid = rw - 216f;
            costBack = MakeImage(right, "Cost");
            Pin(costBack.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(cwid, BtnH));
            costSlot = MakeImage(costBack.transform, "Slot");
            Pin(costSlot.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(36, 36));
            costIcon = MakeImage(costSlot.transform, "Icon");
            Pin(costIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28, 28));
            costIcon.preserveAspect = true;
            costName = MakeText(costBack.transform, "Name");
            Pin(costName.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(54, 0), new Vector2(cwid - 54 - 130, 24));
            costAmount = MakeText(costBack.transform, "Amount");
            Pin(costAmount.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, 8), new Vector2(120, 22));
            costAmount.alignment = TextAlignmentOptions.MidlineRight;
            costHave = MakeText(costBack.transform, "Have");
            Pin(costHave.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-12, -11), new Vector2(120, 16));
            costHave.alignment = TextAlignmentOptions.MidlineRight;
            reflectBtn = MakeButton(right, "Reflect", out reflectImg, out reflectTxt);
            Pin(reflectBtn.GetComponent<RectTransform>(), new Vector2(1, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(200, BtnH));
            reflectGroup = reflectBtn.gameObject.AddComponent<CanvasGroup>();
            reflectBtn.onClick.AddListener(OnReflect);

            // Rechts: zwei Spiegelbilder als Karten
            GameObject pg = new GameObject("Pair", typeof(RectTransform));
            pair = pg.GetComponent<RectTransform>();
            pair.SetParent(win, false);
            pair.anchorMin = new Vector2(0, 0); pair.anchorMax = new Vector2(0, 1); pair.pivot = new Vector2(0, 1);
            pair.offsetMin = new Vector2(rx, Bottom); pair.offsetMax = new Vector2(rx + rw, -Top + 6);
            float cw = (rw - 12f) / 2f;
            for (int i = 0; i < 2; i++)
            {
                int which = i;
                colBg[i] = MakeImage(pair, "Card" + i);
                RectTransform cr = colBg[i].rectTransform;
                cr.anchorMin = new Vector2(0, 0); cr.anchorMax = new Vector2(0, 1); cr.pivot = new Vector2(0, 1);
                cr.offsetMin = new Vector2(i * (cw + 12f), 0); cr.offsetMax = new Vector2(i * (cw + 12f) + cw, 0);
                colHead[i] = MakeText(cr, "Head");
                Pin(colHead[i].rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -14), new Vector2(cw - 32, 18));
                colSep[i] = MakeImage(cr, "Separator");
                Pin(colSep[i].rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -38), new Vector2(cw - 32, 1));
                colText[i] = MakeText(cr, "Lines");
                Wrap(colText[i]);
                Pin(colText[i].rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -50), new Vector2(cw - 32, 300));
                takeBtn[i] = MakeButton(cr, "Take" + i, out takeImg[i], out takeTxt[i]);
                Pin(takeBtn[i].GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(cw - 32, 46));
                takeGroup[i] = takeBtn[i].gameObject.AddComponent<CanvasGroup>();
                takeBtn[i].onClick.AddListener(delegate { OnTake(which); });
            }

            info = MakeText(win, "Info");
            Wrap(info);
            info.rectTransform.anchorMin = new Vector2(0, 0); info.rectTransform.anchorMax = new Vector2(1, 0); info.rectTransform.pivot = new Vector2(0.5f, 0);
            info.rectTransform.offsetMin = new Vector2(PadX + 4, 12); info.rectTransform.offsetMax = new Vector2(-PadX, Bottom - 12);
            info.alignment = TextAlignmentOptions.MidlineLeft;

            SetLayer(root.transform, parent.gameObject.layer);
            root.SetActive(false);
            styleDirty = true;
            ApplyStyle();
        }

        static RingRow MakeRow(int index)
        {
            var r = new RingRow();
            r.Go = new GameObject("Ring" + index, typeof(RectTransform));
            RectTransform t = r.Go.GetComponent<RectTransform>();
            t.SetParent(listContent, false);
            t.anchorMin = new Vector2(0, 1); t.anchorMax = new Vector2(1, 1); t.pivot = new Vector2(0.5f, 1);
            t.offsetMin = new Vector2(0, -(index * (RowH + RowGap) + RowH)); t.offsetMax = new Vector2(0, -(index * (RowH + RowGap)));
            r.Group = r.Go.AddComponent<CanvasGroup>();
            r.Back = r.Go.AddComponent<Image>();
            r.Button = r.Go.AddComponent<Button>();
            r.Button.targetGraphic = r.Back;
            Navigation nav = new Navigation();
            nav.mode = Navigation.Mode.None;
            r.Button.navigation = nav;
            int i = index;
            r.Button.onClick.AddListener(delegate { OnRow(i); });
            r.Slot = MakeImage(t, "Slot");
            Pin(r.Slot.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(7, 0), new Vector2(32, 32));
            r.Icon = MakeImage(r.Slot.transform, "Icon");
            Pin(r.Icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26, 26));
            r.Icon.preserveAspect = true;
            r.Name = MakeText(t, "Name");
            r.Name.rectTransform.anchorMin = new Vector2(0, 1); r.Name.rectTransform.anchorMax = new Vector2(1, 1); r.Name.rectTransform.pivot = new Vector2(0, 1);
            r.Name.rectTransform.offsetMin = new Vector2(48, -24); r.Name.rectTransform.offsetMax = new Vector2(-6, -5);
            r.State = MakeText(t, "State");
            r.State.rectTransform.anchorMin = new Vector2(0, 0); r.State.rectTransform.anchorMax = new Vector2(1, 0); r.State.rectTransform.pivot = new Vector2(0, 0);
            r.State.rectTransform.offsetMin = new Vector2(48, 5); r.State.rectTransform.offsetMax = new Vector2(-6, 20);
            SetLayer(r.Go.transform, listContent.gameObject.layer);
            StyleRow(r);
            return r;
        }

        static void ApplyStyle()
        {
            styleDirty = false;
            if (root == null) return;
            if (!themeHooked && Bridge.HasApi)
            {
                themeHooked = true;
                Bridge.OnThemeChanged(delegate { styleDirty = true; dirty = true; });
            }
            themed = Bridge.HasTheme;
            sWindow = Part("Window"); sInner = Part("Inner"); sCard = Part("Card"); sRow = Part("Row");
            sButton = Part("Button"); sButtonHover = Part("ButtonHover"); sPrimary = Part("Primary"); sPrimaryHover = Part("PrimaryHover");
            sRowHover = Part("RowHover"); sRowOn = Part("RowOn"); sTrack = Part("Track"); sChip = Part("Chip");
            sClose = themed ? Bridge.Icon("x") : null;

            // SeneaL UI 1.2.10 Palette: Parchment, Ash, AmberText, Moss, Blood, Shade (0,45).
            cText = Rgb(0xEF, 0xE6, 0xD3);
            cMuted = Rgb(0xA9, 0x9C, 0x86);
            cOnPrimary = Rgb(0x2A, 0x1F, 0x0A);
            cGood = Rgb(0x8F, 0xBF, 0x6A);
            cBad = Rgb(0xC9, 0x4A, 0x3D);
            cShade = new Color(0f, 0f, 0f, 0.45f);
            if (themed)
            {
                Color c;
                if (Bridge.Color("Text", out c)) cText = c;
                if (Bridge.Color("Muted", out c)) cMuted = c;
                if (Bridge.Color("OnPrimary", out c)) cOnPrimary = c;
                if (Bridge.Color("Good", out c)) cGood = c;
                if (Bridge.Color("Bad", out c)) cBad = c;
                if (Bridge.Color("Shade", out c)) cShade = c;
            }
            Color purple = PoVMirrorWellPlugin.PurpleMain, light = PoVMirrorWellPlugin.PurpleLight;
            cLabel = Color.Lerp(cMuted, light, 0.6f);
            uiMult = 1f;
            if (themed && canvas != null && Bridge.PixelsPerUnit > 0f) uiMult = canvas.referencePixelsPerUnit / Bridge.PixelsPerUnit;

            TMP_FontAsset vanilla = VanillaFont();
            fBody = themed ? Bridge.Font("Body") : null;
            if (fBody == null) fBody = vanilla;
            fStrong = themed ? Bridge.Font("Strong") : null;
            if (fStrong == null) fStrong = fBody;
            fTitle = themed ? Bridge.Font("Title") : null;
            if (fTitle == null) fTitle = fStrong;
            if (ruleRise == null) { ruleRise = RuleSprite(true); ruleFall = RuleSprite(false); }

            shade.color = cShade;
            // Rahmen: SeneaLs Fenster-Sprite traegt den Schatten in einem Rand von 68 um das eigentliche Fenster.
            Stretch(frame.rectTransform, sWindow != null ? -FramePad : 0f);
            Skin(frame, sWindow, new Color(0.10f, 0.08f, 0.07f, 0.95f));
            Skin(inner, sInner, new Color(0, 0, 0, 0));

            // Titel
            Font(title, fTitle, 24f);
            Upper(title, 14f);
            title.color = light;
            float tw = Mathf.Min(title.GetPreferredValues(title.text).x, W - 300f);
            float half = (W - 2 * PadX) / 2f, ruleW = Mathf.Max(40f, half - tw / 2f - 30f - 70f);
            ruleL.sprite = ruleRise; ruleR.sprite = ruleFall;
            ruleL.color = ruleR.color = new Color(light.r, light.g, light.b, 0.6f);
            Pin(ruleL.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(1, 0.5f), new Vector2(-tw / 2f - 28f, 0), new Vector2(ruleW, 1));
            Pin(ruleR.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(tw / 2f + 28f, 0), new Vector2(ruleW, 1));
            Pin(diaL.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-tw / 2f - 17f, 0), new Vector2(6, 6));
            Pin(diaR.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(tw / 2f + 17f, 0), new Vector2(6, 6));
            diaL.color = diaR.color = purple;
            Font(subtitle, fBody, 14f);
            subtitle.color = Linen;

            // Schliessen: SeneaLs Symbolknopf (dunkel, 38 x 36, Phosphor-"x")
            Skin(closeImg, sButton, Rgb(0x2E, 0x26, 0x1F));
            Hover(closeBtn, sButtonHover);
            closeIcon.sprite = sClose;
            closeIcon.enabled = sClose != null;
            closeIcon.color = cMuted;
            closeTxt.enabled = sClose == null;
            Font(closeTxt, fStrong, 18f);
            closeTxt.color = cMuted;

            // Liste
            Font(listHead, fStrong, 11f);
            Upper(listHead, 18f);
            listHead.color = cLabel;
            Font(listHint, fBody, 12f);
            listHint.color = cMuted;
            Skin(listBox, sCard, new Color(0.055f, 0.043f, 0.035f, 0.66f));
            scrollTrack.sprite = null;
            scrollTrack.color = new Color(purple.r, purple.g, purple.b, 0.12f);
            scrollThumb.sprite = null;
            scrollThumb.color = new Color(purple.r, purple.g, purple.b, 0.55f);

            // Gewaehlter Ring
            Font(ringName, fTitle, 22f);
            ringName.characterSpacing = 8f;
            Font(ringSub, fBody, 13f);
            ringSub.color = cMuted;
            detailSep.sprite = ruleFall;
            detailSep.color = new Color(light.r, light.g, light.b, 0.45f);
            Font(current, fBody, 15f);
            current.lineSpacing = 12f;
            current.color = Linen;
            Skin(costBack, sRow, new Color(0, 0, 0, 0.30f));
            Skin(costSlot, sTrack, new Color(0, 0, 0, 0.55f));
            Font(costName, fStrong, 14f);
            costName.color = cText;
            Font(costAmount, fTitle, 18f);
            Font(costHave, fBody, 12f);
            Skin(reflectImg, sPrimary, Rgb(0xD1, 0xAE, 0x5D));
            Hover(reflectBtn, sPrimaryHover);
            Font(reflectTxt, fTitle, 20f);
            Upper(reflectTxt, 14f);
            reflectTxt.color = cOnPrimary;

            // Zwei Spiegelbilder
            for (int i = 0; i < 2; i++)
            {
                Skin(colBg[i], sCard, new Color(0.055f, 0.043f, 0.035f, 0.66f));
                Font(colHead[i], fStrong, 11f);
                Upper(colHead[i], 18f);
                colHead[i].color = cLabel;
                colSep[i].sprite = ruleFall;
                colSep[i].color = new Color(light.r, light.g, light.b, 0.45f);
                Font(colText[i], fBody, 15f);
                colText[i].lineSpacing = 12f;
                colText[i].color = Linen;
                Skin(takeImg[i], sPrimary, Rgb(0xD1, 0xAE, 0x5D));
                Hover(takeBtn[i], sPrimaryHover);
                Font(takeTxt[i], fTitle, 18f);
                Upper(takeTxt[i], 10f);
                takeTxt[i].color = cOnPrimary;
            }
            Font(info, fBody, 14f);
            info.color = Linen;
            foreach (RingRow r in rows) StyleRow(r);
            dirty = true;
        }

        static Sprite Part(string name)
        {
            return themed ? Bridge.Part(name) : null;
        }

        static void StyleRow(RingRow r)
        {
            Font(r.Name, fStrong, 15f);
            r.Name.color = cText;
            Font(r.State, fBody, 11f);
            r.State.color = cMuted;
            Skin(r.Slot, sTrack, new Color(0, 0, 0, 0.55f));
            RowLook(r, r.Item != null && r.Item == selected);
        }

        // Zeile wie SeneaLs Rezeptliste: ohne Rahmen, Hover = RowHover, gewaehlt = RowOn (lila getoent).
        // Getragene Ringe: ausgegraut (0,55) mit grauem Symbol, bleiben aber waehlbar, damit ihre Werte zu sehen sind.
        static void RowLook(RingRow r, bool on)
        {
            Color light = PoVMirrorWellPlugin.PurpleLight, purple = PoVMirrorWellPlugin.PurpleMain;
            Sprite s = on ? sRowOn : sRowHover;
            if (s != null)
            {
                r.Back.sprite = s;
                r.Back.type = Image.Type.Sliced;
                r.Back.pixelsPerUnitMultiplier = uiMult;
                r.Back.color = on ? Color.Lerp(Color.white, light, 0.6f) : Color.white;
            }
            else
            {
                r.Back.sprite = null;
                r.Back.color = on ? new Color(purple.r, purple.g, purple.b, 0.22f) : new Color(1f, 1f, 1f, 0.07f);
            }
            Color vis = Color.white, hid = new Color(1f, 1f, 1f, 0f);
            ColorBlock cb = ColorBlock.defaultColorBlock;
            cb.normalColor = on ? vis : hid;
            cb.highlightedColor = vis;
            cb.pressedColor = vis;
            cb.selectedColor = on ? vis : hid;
            cb.disabledColor = hid;
            cb.colorMultiplier = 1f;
            cb.fadeDuration = 0.08f;
            r.Button.transition = Selectable.Transition.ColorTint;
            r.Button.colors = cb;
            r.Group.alpha = r.Worn ? 0.55f : 1f;
            r.Icon.color = r.Worn ? new Color(0.6f, 0.6f, 0.6f, 1f) : Color.white;
        }

        // --- Bausteine ---

        static void Skin(Image img, Sprite s, Color fallback)
        {
            if (s != null)
            {
                img.sprite = s;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = uiMult;
                img.color = Color.white;
            }
            else
            {
                img.sprite = null;
                img.color = fallback;
            }
            img.enabled = s != null || fallback.a > 0f;
        }

        static void Hover(Button b, Sprite hover)
        {
            if (hover != null)
            {
                b.transition = Selectable.Transition.SpriteSwap;
                SpriteState ss = new SpriteState();
                ss.highlightedSprite = hover;
                ss.pressedSprite = hover;
                b.spriteState = ss;
            }
            else
            {
                b.transition = Selectable.Transition.ColorTint;
                ColorBlock cb = ColorBlock.defaultColorBlock;
                cb.highlightedColor = new Color(1.2f, 1.15f, 1.25f, 1f);
                cb.disabledColor = Color.white;
                b.colors = cb;
            }
        }

        // Zierlinie: weiss, Deckkraft von 0 nach 1 (rise) bzw. 1 nach 0; Farbe ueber Image.color.
        static Sprite RuleSprite(bool rise)
        {
            const int n = 64;
            Texture2D t = new Texture2D(n, 1, TextureFormat.RGBA32, false);
            t.name = rise ? "senf_mirrorwell_rule_rise" : "senf_mirrorwell_rule_fall";
            t.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[n];
            for (int i = 0; i < n; i++)
            {
                float a = (i + 0.5f) / n;
                if (!rise) a = 1f - a;
                px[i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * a * 255f));
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, n, 1), new Vector2(0.5f, 0.5f), 100f);
        }

        static void Font(TextMeshProUGUI t, TMP_FontAsset f, float size)
        {
            if (f != null) t.font = f;
            t.fontSize = size;
        }

        static void Upper(TextMeshProUGUI t, float spacing)
        {
            t.fontStyle = FontStyles.UpperCase;
            t.characterSpacing = spacing;
        }

        static void Wrap(TextMeshProUGUI t)
        {
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.richText = true;
        }

        static TMP_FontAsset VanillaFont()
        {
            InventoryGui g = InventoryGui.instance;
            if (g != null && g.m_containerName != null && g.m_containerName.font != null) return g.m_containerName.font;
            return null;
        }

        static Button MakeButton(Transform parent, string name, out Image img, out TextMeshProUGUI txt)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            img = g.AddComponent<Image>();
            Button b = g.AddComponent<Button>();
            b.targetGraphic = img;
            Navigation nav = new Navigation();
            nav.mode = Navigation.Mode.None;
            b.navigation = nav;
            txt = MakeText(g.transform, "Text");
            RectTransform tr = txt.rectTransform;
            tr.anchorMin = Vector2.zero; tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(6, 0); tr.offsetMax = new Vector2(-6, 0);
            txt.alignment = TextAlignmentOptions.Center;
            return b;
        }

        static Image MakeImage(Transform parent, string name)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            Image img = g.AddComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        static TextMeshProUGUI MakeText(Transform parent, string name)
        {
            GameObject g = new GameObject(name, typeof(RectTransform));
            g.transform.SetParent(parent, false);
            TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset f = VanillaFont();
            if (f != null) t.font = f;
            t.raycastTarget = false;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.fontSize = 18f;
            t.alignment = TextAlignmentOptions.MidlineLeft;
            return t;
        }

        static void Pin(RectTransform r, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            r.anchorMin = anchor; r.anchorMax = anchor; r.pivot = pivot;
            r.anchoredPosition = pos; r.sizeDelta = size;
        }

        static void Stretch(RectTransform r, float inset)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f);
            r.offsetMin = new Vector2(inset, inset); r.offsetMax = new Vector2(-inset, -inset);
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        static Color Rgb(int r, int g, int b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }

        static string Hex(Color c)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(c);
        }
    }
}
