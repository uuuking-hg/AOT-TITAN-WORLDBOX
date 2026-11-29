using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    /// <summary>
    /// The corner briefing bubble.
    ///
    /// Battle notices already go to the top-left feed, but a feed entry is a
    /// single line of text with no room for context. This is the other half: a
    /// small panel in the lower right that speaks when something significant
    /// begins or ends, carries a couple of concrete details, and then fades on
    /// its own so it never blocks play.
    /// </summary>
    internal static partial class ExpeditionBriefing
    {
        private struct Line
        {
            internal string Title;
            internal string Body;
            internal Color Ink;
            internal float Until;
        }

        private static readonly List<Line> Pending = new List<Line>(4);
        private const float HoldSeconds = 9f;
        private const float FadeSeconds = 1.2f;
        private const float PanelWidth = 336f;
        private const float PanelPad = 11f;
        private const float TitleHeight = 20f;
        private const float BodyLineHeight = 17f;

        private static GUIStyle bubbleTitle, bubbleBody;
        private static Texture2D shade;

        // Palette, matching the rest of the campaign HUD.
        private static readonly Color Back = new Color(0.09f, 0.08f, 0.07f, 0.93f);
        private static readonly Color Rule = new Color(0.42f, 0.35f, 0.24f, 0.9f);
        private static readonly Color Brass = new Color(0.79f, 0.68f, 0.42f, 1f);
        private static readonly Color Ink = new Color(0.90f, 0.91f, 0.88f, 1f);

        internal static void Reset()
        {
            Pending.Clear();
            Dialogues.Clear();
            dialogueRemaining = 0;
        }

        /// <summary>Queue a briefing. Only the newest few are kept.</summary>
        internal static void Say(string title, string body, Color? ink = null)
        {
            if (string.IsNullOrEmpty(title)) return;
            if (Pending.Count >= 3) Pending.RemoveAt(0);
            Pending.Add(new Line
            {
                Title = title,
                Body = body ?? "",
                Ink = ink ?? Brass,
                Until = Time.unscaledTime + HoldSeconds
            });
        }

        // ---- named moments -------------------------------------------------

        internal static void SiegeBegan(int ring, string side, int countdown)
        {
            Say("备战 · " + WallName(ring) + SideName(side),
                "巨人正在集结，约 " + Mathf.CeilToInt(countdown) + " 秒后接触。\n" +
                "城门与守军进入戒备。", new Color(0.86f, 0.55f, 0.42f));
        }

        internal static void SurveyDeparted(int riders, int region)
        {
            Say("墙外调查 · 出发",
                riders + " 名骑手已出城，前往第 " + (region + 1) + " 区域。\n" +
                "侦察网展开，遇到巨人会打出信号弹。", Brass);
        }

        internal static void WallBreached(int ring)
        {
            Say("城墙被突破 · " + WallName(ring),
                "巨人正从缺口涌入，持续约 25 秒。\n守军需要立刻封堵。",
                new Color(0.90f, 0.36f, 0.32f));
        }

        internal static void HeavyLosses(int alive, int lost)
        {
            Say("兵团伤亡过重",
                "本次损失 " + lost + " 人，幸存 " + alive + " 人。\n队伍开始撤离战场。",
                new Color(0.86f, 0.42f, 0.38f));
        }

        private static string WallName(int ring) =>
            ring <= 0 ? "玛利亚墙" : ring == 1 ? "罗塞墙" : "希娜墙";

        private static string SideName(string side) => side ?? "";

        // ---- drawing -------------------------------------------------------

        /// <summary>Drop messages that have been on screen long enough.</summary>
        internal static void TickOut()
        {
            float now = Time.unscaledTime;
            for (int i = Pending.Count - 1; i >= 0; i--)
                if (now > Pending[i].Until + FadeSeconds) Pending.RemoveAt(i);
        }

        internal static void Draw(float width, float height, Font font)
        {
            // Expire anything the player has had long enough to read. This runs
            // outside the drawing gate so a message that arrives while the map
            // picker is open is not silently thrown away when it closes.
            TickOut();
            if (Pending.Count == 0) return;
            Styles(font);
            // The queue exists so two events in one tick are both readable: show
            // the oldest that still has time on it and let the newer ones follow
            // as it fades, instead of the newest instantly replacing the rest.
            Line line = Pending[0];
            float now = Time.unscaledTime;
            float remain = line.Until - now;            float alpha = remain > 0f ? 1f : 1f - Mathf.Clamp01(-remain / FadeSeconds);
            if (alpha <= .01f) return;

            float bodyHeight = 0f;
            string[] rows = string.IsNullOrEmpty(line.Body) ? new string[0] : line.Body.Split('\n');
            bodyHeight = rows.Length * BodyLineHeight;
            float panelHeight = PanelPad + TitleHeight + bodyHeight + PanelPad;
            float x = width - PanelWidth - 18f;
            float y = height - panelHeight - 18f;

            Color back = Back; back.a *= alpha;
            Color rule = Rule; rule.a *= alpha;
            Color brass = line.Ink; brass.a *= alpha;
            Color ink = Ink; ink.a *= alpha;

            Box(new Rect(x, y, PanelWidth, panelHeight), back);
            // Brass hairline frame: hard edges, no gradients, in keeping with the
            // rest of the campaign UI.
            Box(new Rect(x, y, PanelWidth, 1), rule);
            Box(new Rect(x, y + panelHeight - 1, PanelWidth, 1), rule);
            Box(new Rect(x, y, 1, panelHeight), rule);
            Box(new Rect(x + PanelWidth - 1, y, 1, panelHeight), rule);
            // Left spine marks whose voice this is.
            Box(new Rect(x + 1, y + 1, 3, panelHeight - 2), brass);

            Color oldTitle = bubbleTitle.normal.textColor;
            Color oldBody = bubbleBody.normal.textColor;
            bubbleTitle.normal.textColor = brass;
            bubbleBody.normal.textColor = ink;
            GUI.Label(new Rect(x + PanelPad + 6, y + PanelPad - 2, PanelWidth - PanelPad * 2 - 6, TitleHeight),
                line.Title, bubbleTitle);
            if (rows.Length > 0)
                GUI.Label(new Rect(x + PanelPad + 6, y + PanelPad + TitleHeight,
                    PanelWidth - PanelPad * 2 - 6, bodyHeight), line.Body, bubbleBody);
            bubbleTitle.normal.textColor = oldTitle;
            bubbleBody.normal.textColor = oldBody;
        }

        private static void Styles(Font font)
        {
            if (shade == null)
            {
                shade = new Texture2D(1, 1);
                shade.SetPixel(0, 0, Color.white);
                shade.Apply();
            }
            if (bubbleTitle != null) return;
            bubbleTitle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                richText = false,
                clipping = TextClipping.Overflow
            };
            bubbleBody = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 12,
                wordWrap = true,
                richText = false,
                clipping = TextClipping.Overflow
            };
        }

        private static void Box(Rect rect, Color color)
        {
            if (shade == null) return;
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, shade);
            GUI.color = old;
        }
    }
}
