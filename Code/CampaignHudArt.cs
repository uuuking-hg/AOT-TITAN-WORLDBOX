using System.Collections.Generic;
using UnityEngine;

// ===== 战役面板的程序化像素装饰：纸张纹理、印章、丝带。 =====

namespace AotWings
{
    internal static partial class CampaignHud
    {
        private static Texture2D feltGrain, paperGrain, slipGrain, insignia;
        private static GUIStyle scrollInk, scrollHandle, compactTitle, routeName, headerNote, headerAmount, headerSeal;
        private static readonly Dictionary<string, float> SealTimes = new Dictionary<string, float>();
        private static readonly HashSet<string> PinMarks = new HashSet<string>();
        private static string lastPin;
        private static float lastPinAt;

        private static GUIStyle TextStyle(Font font, int size, Color color, FontStyle weight = FontStyle.Normal,
            TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var style = new GUIStyle
            {
                font = font, fontSize = size, fontStyle = weight, alignment = anchor,

                wordWrap = true, clipping = TextClipping.Overflow
            };
            style.normal.textColor = color;
            return style;
        }

        private static Font SystemFont(Font fallback, params string[] families)
        {
            try
            {
                var font = Font.CreateDynamicFontFromOSFont(families, 20);
                return font == null ? fallback : font;
            }
            catch { return fallback; }
        }

        private static void Styles(Font font)
        {
            if (window != null) return;
            var serif = SystemFont(font, "Source Han Serif SC", "Noto Serif CJK SC", "SimSun", "FangSong", "Georgia");
            var ledger = SystemFont(serif, "NSimSun", "Courier New");
            window = new GUIStyle();
            hit = new GUIStyle();
            title = TextStyle(serif, 29, Gold, FontStyle.Bold, TextAnchor.MiddleLeft);
            compactTitle = TextStyle(serif, 20, Gold, FontStyle.Bold, TextAnchor.MiddleLeft);
            headerNote = TextStyle(font, 12, CanvasMuted);
            headerAmount = TextStyle(ledger, 18, Gold, FontStyle.Bold);
            headerSeal = TextStyle(serif, 13, Gold, FontStyle.Bold, TextAnchor.MiddleCenter);
            heading = TextStyle(serif, 17, Ink, FontStyle.Bold);
            numerals = TextStyle(ledger, 16, Ink, FontStyle.Bold);
            label = TextStyle(font, 14, Ink);
            small = TextStyle(font, 12, SoftInk);
            handwritten = TextStyle(serif, 13, SoftInk, FontStyle.Italic);
            stampText = TextStyle(serif, 13, AlertInk, FontStyle.Bold, TextAnchor.MiddleCenter);
            mutedStamp = TextStyle(serif, 13, Wash, FontStyle.Bold, TextAnchor.MiddleCenter);
            pinText = TextStyle(font, 12, Ink, FontStyle.Normal, TextAnchor.MiddleLeft);
            tabText = TextStyle(serif, 13, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            mapText = TextStyle(serif, 13, Ink, FontStyle.Italic);
            mapKey = TextStyle(ledger, 13, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            dangerText = TextStyle(font, 14, AlertInk);
            routeName = TextStyle(font, 14, Ink, FontStyle.Normal, TextAnchor.MiddleLeft);
            routeName.wordWrap = false;
            scrollInk = new GUIStyle { fixedWidth = 8, padding = new RectOffset(2, 1, 0, 0) };
            scrollInk.normal.background = Texture(1, 1, (x, y) => PaperTone);
            scrollInk.active.background = scrollInk.normal.background;
            scrollHandle = new GUIStyle { fixedWidth = 6, fixedHeight = 24 };
            scrollHandle.normal.background = Texture(1, 1, (x, y) => Brass);
            scrollHandle.hover.background = Texture(1, 1, (x, y) => Gold);
            scrollHandle.active.background = scrollHandle.hover.background;
            feltGrain = Texture(32, 32, (x, y) => ((x + y) & 7) == 0 && ((x - y) & 3) == 0 ? Canvas : Felt);
            paperGrain = Texture(96, 96, (x, y) => Fiber(x, y, false));
            slipGrain = Texture(96, 96, (x, y) => Fiber(x, y, true));
            insignia = Texture(40, 40, EmblemPixel);
        }

        private static Color32 Fiber(int x, int y, bool light)
        {
            uint thread = Grain(x / 4, y);
            uint spot = Grain(x, y);
            if (spot % 2521 == 0) return Rule;
            if (thread % 137 == 0 && (x & 3) != 0) return light ? PaperTone : CardPaper;
            return light ? CardPaper : PaperTone;
        }

        private static Color32 EmblemPixel(int x, int y)
        {
            int row = 39 - y;
            int dx = x - 20;
            int edge = row < 22 ? 16 : Mathf.Max(0, 16 - (row - 22));
            if (row < 4 || row > 37 || Mathf.Abs(dx) > edge) return default;
            if (row == 4 || Mathf.Abs(dx) == edge || row == 37) return Brass;
            if (row == 5 || Mathf.Abs(dx) == edge - 1) return row < 24 ? Gold : Wash;
            int feather = Mathf.Abs(dx);
            int sweep = row + feather / 2;
            int band = (sweep - 9) / 4;
            if (sweep >= 9 && band < 6 && feather >= 2 && feather <= 13 - band &&
                ((sweep - 9) % 4 < 2 || feather <= 3))
                return dx > 0 ? Gold : CanvasMuted;
            return CanvasDark;
        }

        private static uint Grain(int x, int y)
        {
            uint hash = unchecked((uint)x * 374761393u + (uint)y * 668265263u);
            hash = (hash ^ (hash >> 13)) * 1274126177u;
            return hash ^ (hash >> 16);
        }

        private static Texture2D Texture(int width, int height, System.Func<int, int, Color32> paint)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Repeat;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = paint(x, y);
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private static bool Painting => Event.current.type == EventType.Repaint;
        private static bool Hover(Rect rect) => GUI.enabled && rect.Contains(Event.current.mousePosition);

        private static void Fill(Rect r, Color tint)
        {
            if (!Painting || r.width <= 0 || r.height <= 0) return;
            Color previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void Outline(Rect r, Color tint)
        {
            Fill(new Rect(r.x, r.y, r.width, 1), tint);
            Fill(new Rect(r.x, r.yMax - 1, r.width, 1), tint);
            Fill(new Rect(r.x, r.y, 1, r.height), tint);
            Fill(new Rect(r.xMax - 1, r.y, 1, r.height), tint);
        }

        private static void Tiled(Rect rect, Texture2D texture)
        {
            if (Painting && rect.width > 0 && rect.height > 0)
                GUI.DrawTextureWithTexCoords(rect, texture,
                    new Rect(0, 0, rect.width / texture.width, rect.height / texture.height));
        }

        private static void Dot(Vector2 center, int radius, Color tint)
        {
            if (!Painting) return;
            int x = Mathf.RoundToInt(center.x), y = Mathf.RoundToInt(center.y);
            for (int j = -radius; j <= radius; j++)
            {
                int span = Mathf.FloorToInt(Mathf.Sqrt(radius * radius - j * j));
                Fill(new Rect(x - span, y + j, span * 2 + 1, 1), tint);
            }
        }

        private static void Stroke(Vector2 from, Vector2 to, Color tint, int width = 1, bool dash = false)
        {
            if (!Painting) return;
            Vector2 delta = to - from;
            int count = Mathf.CeilToInt(Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y)));
            if (count == 0) return;
            for (int i = 0; i <= count; i++)
            {
                if (dash && i % 9 >= 4) continue;
                Vector2 p = from + delta * (i / (float)count);
                Fill(new Rect(Mathf.Round(p.x), Mathf.Round(p.y), width, width), tint);
            }
        }

        private static void PaperSlip(Rect rect, bool warning, int angle)
        {
            if (!Painting) return;
            Matrix4x4 matrix = GUI.matrix;
            if (angle != 0) GUIUtility.RotateAroundPivot(angle, rect.center);
            try
            {
                var face = warning ? AlertPaper : CardPaper;
                var edge = warning ? Red : Rule;
                Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 2, rect.height), Wash);
                Fill(new Rect(rect.x + 2, rect.y, rect.width - 4, rect.height - 1), face);
                Fill(new Rect(rect.x, rect.y + 3, rect.width, rect.height - 8), face);
                if (!warning)
                    Tiled(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 5), slipGrain);
                Fill(new Rect(rect.x + 2, rect.y + 1, rect.width - 5, 1), warning ? PaperTone : Gold);
                Fill(new Rect(rect.x + 3, rect.yMax - 2, rect.width - 8, 1), edge);
                if (rect.height >= 28 && rect.width >= 45)
                {
                    Vector2 crease = new Vector2(rect.xMax - 11, rect.yMax - 2);
                    Stroke(crease, crease + new Vector2(8, -8), edge);
                    Stroke(crease + new Vector2(2, -2), crease + new Vector2(8, -2), warning ? Red : PaperTone);
                    Stroke(crease + new Vector2(4, -4), crease + new Vector2(8, -4), edge);
                }
            }
            finally { GUI.matrix = matrix; }
        }

        private static void BrassPin(Vector2 at, bool pressed)
        {
            Dot(at + new Vector2(2, 2), 5, Wash);
            Dot(at, pressed ? 4 : 6, SoftInk);
            Dot(at + new Vector2(-1, -1), pressed ? 3 : 5, Brass);
            Stroke(at + new Vector2(-3, -3), at + new Vector2(1, -3), Gold);
            Fill(new Rect(Mathf.Round(at.x) + 2, Mathf.Round(at.y) + 1, 2, 2), Wash);
            if (pressed)
            {
                Stroke(at + new Vector2(-8, 0), at + new Vector2(-5, 1), Rule);
                Stroke(at + new Vector2(5, 0), at + new Vector2(8, -1), Rule);
                Stroke(at + new Vector2(0, 5), at + new Vector2(2, 8), Rule);
            }
        }

        private static void Insignia(Vector2 point)
        {
            if (Painting) GUI.DrawTexture(new Rect(point.x - 20, point.y - 17, 40, 40), insignia);
            BrassPin(new Vector2(point.x, point.y - 13), false);
        }

        private static bool Click(Rect rect, bool enabled)
        {
            bool before = GUI.enabled;
            GUI.enabled = before && enabled;
            try { return GUI.Button(rect, GUIContent.none, hit); }
            finally { GUI.enabled = before; }
        }

        private static bool Pin(Rect rect, string text, string key, bool enabled = true)
        {
            bool pressed = PinMarks.Contains(key);
            float down = pressed && lastPin == key && Time.unscaledTime - lastPinAt < .10f ? 1 : 0;
            Vector2 point = new Vector2(rect.x + 9, rect.center.y + down);
            if (enabled && Hover(rect)) Dot(point, 8, Gold);
            if (enabled) BrassPin(point, pressed);
            else Dot(point, 4, Wash);
            GUI.Label(new Rect(rect.x + 20, rect.y + down, rect.width - 20, rect.height), text, enabled ? pinText : small);
            if (!Click(rect, enabled)) return false;
            MarkPin(key);
            return true;
        }

        private static void MarkPin(string key)
        {
            PinMarks.Add(key);
            lastPin = key;
            lastPinAt = Time.unscaledTime;
        }

        private static bool Ribbon(Rect rect, string text, bool taut, bool enabled, bool moving)
        {
            Vector2 center = new Vector2(rect.x + 7, rect.center.y);
            float slack = !taut ? 4 : moving ? 1 : 0;
            Dot(center, 3, SoftInk);
            Dot(center, 1, Brass);
            Stroke(center, center + new Vector2(5, slack), Wash);
            Stroke(center + new Vector2(5, slack), center + new Vector2(12, 0), SoftInk);
            Stroke(center + new Vector2(1, -1), center + new Vector2(6, slack - 1), Brass);
            var slip = new Rect(rect.x + 13, rect.y + Mathf.Min(slack, 2), rect.width - 13, rect.height);
            Fill(new Rect(slip.x + 1, slip.y + 2, slip.width - 3, slip.height), Wash);
            Color32 paper = taut || enabled && Hover(rect) ? CardPaper : PaperTone;
            Fill(new Rect(slip.x, slip.y + 1, slip.width - 2, slip.height - 2), paper);
            Fill(new Rect(slip.x + 2, slip.y, slip.width - 5, 1), Gold);
            Fill(new Rect(slip.x + 2, slip.yMax - 1, slip.width - 5, 1), Rule);
            if (taut)
            {
                Fill(new Rect(slip.x, slip.y + 2, 2, slip.height - 5), Brass);
                Fill(new Rect(slip.xMax - 3, slip.y + 4, 1, slip.height - 9), Brass);
            }
            GUI.Label(slip, text, enabled ? tabText : mutedStamp);
            return Click(rect, enabled);
        }

        private static int SealBit(string key)
        {
            switch (key)
            {
                case "found": return 1;
                case "repair": return 2;
                case "stable": return 4;
                case "enroll": return 8;
                case "intercept": return 16;
                case "assign-0": return 32;
                case "assign-1": return 64;
                case "assign-2": return 128;
                case "build-0": return 256;
                case "build-1": return 512;
                case "build-2": return 1024;
                case "build-3": return 2048;
                case "build-4": return 4096;
                case "research-0": return 8192;
                case "research-1": return 16384;
                case "research-2": return 32768;
                default: return 0;
            }
        }

        private static bool HasRecordedSeal(string key)
        {
            var save = Campaign.Save;
            return save != null && (save.CommandSeals & SealBit(key)) != 0;
        }

        private static void RecordSeal(string key)
        {
            SealTimes[key] = Time.unscaledTime;
            var save = Campaign.Save;
            int mark = SealBit(key);
            if (save == null || mark == 0 || (save.CommandSeals & mark) != 0) return;
            save.CommandSeals |= mark;
            Campaign.Persist();
        }

        private static bool Seal(Rect rect, string caption, string key, bool enabled = true, bool red = false,
            bool round = false, bool permanent = false)
        {
            bool marked = SealTimes.TryGetValue(key, out float time);
            int frame = marked ? Mathf.FloorToInt((Time.unscaledTime - time) * 28) : 4;
            bool landed = marked ? frame >= 4 : permanent || HasRecordedSeal(key);
            float offset = marked && frame < 4 ? -6 + frame * 2 : enabled && Hover(rect) ? -1 : 0;
            Color32 ink = !enabled && !landed ? Wash : red ? Red : landed ? AlertInk : SoftInk;
            Rect mark = new Rect(rect.x, rect.y + offset, rect.width, rect.height);
            if (round)
            {
                if (enabled && Hover(rect)) Dot(mark.center + Vector2.one, Mathf.FloorToInt(rect.width * .48f), Wash);
                Dot(mark.center, Mathf.FloorToInt(rect.width * .40f), ink);
                Dot(mark.center, Mathf.FloorToInt(rect.width * .32f), red ? AlertPaper : CardPaper);
            }
            else
            {
                if (!landed && enabled && Hover(rect))
                    Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 3), red ? AlertPaper : PaperTone);
                SealEdge(mark, ink, landed);
            }
            GUI.Label(mark, caption, enabled || landed ? stampText : mutedStamp);
            return Click(rect, enabled);
        }

        private static void SealEdge(Rect mark, Color32 ink, bool filed)
        {
            float x = mark.x + 2, y = mark.y + 3, end = mark.xMax - 3, bottom = mark.yMax - 4;
            float length = end - x;
            if (length < 13 || bottom <= y) return;
            if (filed)
            {
                for (int step = 0; step < length; step += 8)
                {
                    float run = Mathf.Min(length - step, 5 + Grain(step, (int)mark.width) % 3);
                    Fill(new Rect(x + step, y, run, 1), ink);
                    Fill(new Rect(x + step, bottom, run, 1), ink);
                }
                Fill(new Rect(x, y + 2, 1, bottom - y - 3), ink);
                Fill(new Rect(end, y + 2, 1, bottom - y - 3), ink);
            }
            else
            {
                Fill(new Rect(x + 4, y, length - 8, 1), ink);
                Fill(new Rect(x + 4, bottom, length - 8, 1), ink);
                Stroke(new Vector2(x + 3, y), new Vector2(x, y + 3), ink);
                Stroke(new Vector2(end - 3, y), new Vector2(end, y + 3), ink);
                Stroke(new Vector2(x, bottom - 3), new Vector2(x + 3, bottom), ink);
                Stroke(new Vector2(end, bottom - 3), new Vector2(end - 3, bottom), ink);
                Fill(new Rect(x, y + 4, 1, bottom - y - 7), ink);
                Fill(new Rect(end, y + 4, 1, bottom - y - 7), ink);
            }
        }

        private static void LedgerStat(float x, float width, string name, string value)
        {
            Fill(new Rect(x - 8, 27, 1, 24), Wash);
            GUI.Label(new Rect(x, 22, 45, 16), name, headerNote);
            GUI.Label(new Rect(x, 37, width - 8, 25), value, headerAmount);
        }

        private static bool HeaderSeal(Rect rect, string text, bool alert)
        {
            bool hovered = Hover(rect);
            if (alert || hovered)
                Fill(new Rect(rect.x + 1, rect.y + 2, rect.width - 2, rect.height - 4), alert ? Red : Canvas);
            SealEdge(rect, alert ? Gold : Brass, alert);
            GUI.Label(rect, text, headerSeal);
            return Click(rect, true);
        }

        private static void SheetEntry(Rect rect, bool damaged)
        {
            if (damaged) Fill(new Rect(rect.x + 2, rect.y + 2, rect.width - 4, rect.height - 6), AlertPaper);
            Fill(new Rect(rect.x + 6, rect.yMax - 2, rect.width - 12, 1), damaged ? Red : Rule);
        }

        private static void SheetTitle(float width, string text)
        {
            GUI.Label(new Rect(6, 4, width - 33, 29), text, heading);
            Fill(new Rect(6, 33, width - 13, 1), Rule);
            Fill(new Rect(6, 35, Mathf.Min(48, width - 13), 1), Brass);
            Fill(new Rect(5, 32, 3, 3), Brass);
        }

        private static void InkLevels(Vector2 point, int level)
        {
            for (int i = 0; i < 3; i++)
            {
                var here = point + new Vector2(i * 15, 0);
                Dot(here, 4, i < level ? Ink : Wash);
                if (i >= level) Dot(here, 2, CardPaper);
            }
        }

        private static void Singe(Rect rect)
        {
            for (int x = 2; x < 43 && x < rect.width - 4; x += 3)
            {
                int length = 2 + (int)(Grain(x, 97) % (uint)Mathf.Max(2, (44 - x) / 5));
                Fill(new Rect(rect.x + x, rect.y, 3, length), Red);
                Fill(new Rect(rect.x + x, rect.y, 2, Mathf.Max(1, length - 2)), Ink);
            }
        }

        private static void FacilitySketch(Vector2 at, int kind)
        {
            Vector2 left = at + new Vector2(-12, 6), right = at + new Vector2(13, 6);
            Stroke(left, right, Rule);
            if (kind == 0)
            {
                for (int blade = -1; blade <= 1; blade++)
                {
                    Vector2 stalk = at + new Vector2(blade * 6, 0);
                    Stroke(stalk + Vector2.down * 10, stalk + Vector2.up * 5, SoftInk);
                    Stroke(stalk + new Vector2(-3, -8), stalk + new Vector2(0, -4), Ink);
                    Stroke(stalk + new Vector2(3, -6), stalk + new Vector2(0, -2), Ink);
                }
                return;
            }
            if (kind == 2)
            {
                Outline(new Rect(at.x - 11, at.y - 7, 13, 12), Ink);
                Stroke(at + new Vector2(-13, -7), at + new Vector2(3, -7), Ink);
                Outline(new Rect(at.x + 5, at.y - 14, 5, 19), SoftInk);
                return;
            }
            Stroke(left, left + Vector2.down * 10, Ink);
            Stroke(right, right + Vector2.down * 10, Ink);
            Stroke(left + Vector2.down * 10, at + Vector2.down * 13, Ink);
            Stroke(at + Vector2.down * 13, right + Vector2.down * 10, Ink);
            if (kind == 4)
            {
                Fill(new Rect(at.x - 1, at.y - 6, 3, 10), Red);
                Fill(new Rect(at.x - 4, at.y - 3, 9, 3), Red);
            }
            else if (kind == 3)
            {
                for (int i = -1; i <= 1; i++) Fill(new Rect(at.x + i * 7, at.y - 3, 2, 8), Ink);
            }
            else
            {
                Outline(new Rect(at.x - 3, at.y - 2, 6, 8), Ink);
                Stroke(at + new Vector2(7, -9), at + new Vector2(7, -16), Ink);
            }
        }

        private static void Quill(Vector2 at)
        {
            Outline(new Rect(at.x - 10, at.y, 12, 9), Ink);
            Fill(new Rect(at.x - 8, at.y - 2, 8, 2), Ink);
            Stroke(at + new Vector2(1, 3), at + new Vector2(13, -15), Ink);
            for (int i = 0; i < 5; i++)
                Stroke(at + new Vector2(5 + i, -4 - 2 * i), at + new Vector2(9 + i, -5 - 2 * i), SoftInk);
        }
    }
}
