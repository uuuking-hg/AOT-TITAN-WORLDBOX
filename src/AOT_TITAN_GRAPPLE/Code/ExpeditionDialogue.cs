using System.Collections.Generic;
using NCMS.Utils;
using UnityEngine;

namespace AotWings
{
    internal static partial class ExpeditionBriefing
    {
        private const int DialogueWindowId = 713211;
        private const float DialogueSeconds = 14f;
        private enum Voice { Survey, Watch, Command }

        private readonly struct Dialogue
        {
            internal readonly Voice Speaker;
            internal readonly string Title, Text;
            internal readonly Color Accent;
            internal Dialogue(Voice speaker, string title, string text, Color accent)
            {
                Speaker = speaker;
                Title = title;
                Text = text;
                Accent = accent;
            }
        }

        private static readonly Queue<Dialogue> Dialogues = new Queue<Dialogue>();
        private static readonly Color32 Alarm = new Color32(230, 161, 146, 255);
        private static readonly Color32 Safe = new Color32(172, 201, 146, 255);
        private static float dialogueRemaining;
        private static Rect dialogueRect;
        private static GUIStyle dialogueTitle, dialogueBody, dialogueSpeaker, dialogueButton;
        private static Sprite surveyPortrait, watchPortrait, commandPortrait;
        private static readonly Color32 SurveyAccent = new Color32(185, 201, 139, 255);
        private static readonly Color32 Outline = new Color32(25, 32, 43, 255);
        private static readonly Color32 Rim = new Color32(105, 114, 125, 255);
        private static readonly Color32 Panel = new Color32(53, 62, 77, 255);
        private static readonly Color32 Header = new Color32(65, 77, 93, 255);
        private static readonly Color32 Footer = new Color32(42, 51, 65, 255);
        private static readonly Color32 SubtitleInk = new Color32(244, 234, 214, 255);
        private static bool DialogueVisible => Dialogues.Count > 0 &&
            !ScenarioMap.SelectorOpen && !ScrollWindow.isWindowActive();

        internal static void SurveyOrdered(int region, int riders)
        {
            string destination = CampaignModel.RegionName(region);
            Speak(Voice.Survey, "墙外调查 · 开始",
                $"这次由 {riders} 名骑手调查{destination}。\n先到营地集结上马，出城后保持队形。", Brass);
        }

        internal static void SurveyResolved(int region, bool success, bool departed)
        {
            string destination = CampaignModel.RegionName(region);
            string result = success ? "调查完成" : departed ? "调查中止" : "调查取消";
            string text = success ? $"{destination}的调查队已回营，情报已经入库。"
                : departed ? $"{destination}的调查提前结束，未能完成任务。请清点人员，整备马匹。"
                : $"前往{destination}的行动已经取消，调查队没有出城。";
            Speak(Voice.Survey, "墙外调查 · " + result, text, success ? Safe : Alarm);
        }

        internal static void SiegeStarted(int ring, string side, string attacker)
        {
            Speak(Voice.Watch, "巨人袭击 · 开始",
                $"{WallName(ring)}{side}侧发现{attacker}，巨人正在逼近。\n驻屯兵上墙，协助居民撤离。", Alarm);
        }

        internal static void SiegeHeld(int ring)
        {
            Speak(Voice.Command, "巨人袭击 · 守住防线",
                $"{WallName(ring)}守住了。来袭的巨人已被击退，接下来清点部队并修复受损城墙。", Safe);
        }

        internal static void SiegeLost(int ring, bool fallen)
        {
            Speak(Voice.Command, "巨人袭击 · 防线失守", fallen
                ? $"{WallName(ring)}已经失守，三道城墙全部沦陷。尽快疏散幸存者。"
                : $"{WallName(ring)}已经失守。带居民撤向{WallName(ring + 1)}，重新组织防御。", Alarm);
        }

        internal static void WaveStarted(int wave, int attackers)
        {
            Speak(Voice.Watch, $"巨人袭击 · 第 {wave} 波",
                $"有 {attackers} 只巨人正从外围接近。守住营地，掩护居民撤离。", Alarm);
        }

        internal static void WaveResolved(int wave, bool won)
        {
            Speak(Voice.Command, won ? "巨人袭击 · 防守成功" : "巨人袭击 · 回营整顿", won
                ? $"第 {wave} 波巨人已被击退。各队回营补给，准备下一轮防御。"
                : $"第 {wave} 波防御已经结束，附近仍有巨人。先回营补给，再清理残敌。", won ? Safe : Alarm);
        }

        private static void Speak(Voice speaker, string title, string text, Color accent)
        {
            if (Dialogues.Count == 0) dialogueRemaining = DialogueSeconds;
            Dialogues.Enqueue(new Dialogue(speaker, title, text, accent));
        }

        /// <summary>
        /// Show a one-off message in the same dialogue card the battles use.
        ///
        /// Used by the credits button: the card already has the frame, portrait,
        /// accent and time markers, so the credits read as part of the mod rather
        /// than as a bare GUI box hung over the corner.
        /// </summary>
        internal static void Credits(string title, string text, string linkLabel = null, string linkUrl = null)
        {
            Speak(Voice.Command, title, text, Brass);
            creditLinkLabel = linkLabel;
            creditLinkUrl = linkUrl;
        }

        /// <summary>
        /// Optional clickable line under the credits body.
        ///
        /// The credits card is a general dialogue window, so the link is stored
        /// beside the queue rather than baked into the message text: only the
        /// credits use it, and a normal battle report must not sprout one.
        /// </summary>
        private static string creditLinkLabel, creditLinkUrl;

        private static bool HasCreditLink =>
            !string.IsNullOrEmpty(creditLinkLabel) && !string.IsNullOrEmpty(creditLinkUrl);

        /// <summary>
        /// The clickable author line.
        ///
        /// Drawn as a plain label with an underline rule rather than a button, so it
        /// sits in the card's text column instead of looking like a second action
        /// next to "收到". Clicking opens the link in the system browser.
        /// </summary>
        private static void DrawCreditLink(float width, float y, Color accent)
        {
            if (creditLinkStyle == null)
            {
                creditLinkStyle = new GUIStyle(dialogueBody)
                {
                    fontSize = 14,
                    wordWrap = false,
                    clipping = TextClipping.Clip
                };
            }
            float textWidth = Mathf.Min(width - 30f, creditLinkStyle.CalcSize(new GUIContent(creditLinkLabel)).x + 4f);
            var area = new Rect(15f, y, textWidth, 20f);
            bool hovered = area.Contains(Event.current.mousePosition);
            creditLinkStyle.normal.textColor = hovered ? Color.Lerp(accent, Color.white, .45f) : accent;
            GUI.Label(area, creditLinkLabel, creditLinkStyle);
            // Underline: a one pixel rule, hard edge, matching the card's frame.
            if (Event.current.type == EventType.Repaint)
            {
                Color rule = creditLinkStyle.normal.textColor;
                rule.a *= .75f;
                PaintDialogue(new Rect(area.x, area.y + 17f, textWidth, 1f), rule);
            }
            if (hovered && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                Application.OpenURL(creditLinkUrl);
            }
        }

        /// <summary>Clickable area of the credit link, for the mouse-blocking test.</summary>
        internal static bool CreditLinkContains(Vector2 pointer) =>
            HasCreditLink && DialogueVisible && dialogueRect.Contains(pointer);

        private static GUIStyle creditLinkStyle;

        private static void AdvanceDialogue()
        {
            Dialogues.Dequeue();
            dialogueRemaining = DialogueSeconds;
        }

        internal static void TickDialogue(float dt)
        {
            if (!DialogueVisible || !Application.isFocused) return;
            dialogueRemaining -= dt;
            if (dialogueRemaining <= 0) AdvanceDialogue();
        }

        /// <summary>
        /// Card geometry.
        ///
        /// The height used to be a fixed 154-186 depending only on the width, which
        /// was fine for the one and two line battle reports the card was built for
        /// and wrong for anything longer: the credits block is five lines and the
        /// bottom two were simply clipped away by the footer. Height now follows the
        /// measured text, clamped to the screen so a long message cannot push the
        /// card off the top.
        /// </summary>
        private static Rect DialogueBounds(float width, float height)
        {
            float cardWidth = Mathf.Max(0, Mathf.Min(520, width - 24));
            string text = Dialogues.Count == 0 ? "" : Dialogues.Peek().Text;
            float cardHeight = TextHeight(text, cardWidth) + CardChrome + (HasCreditLink ? 26f : 0f);
            float bottom = Mathf.Min(218, height * .28f);
            float y = Mathf.Max(12, height - bottom - cardHeight);
            // Never let the card grow past the top of the screen.
            cardHeight = Mathf.Min(cardHeight, height - y - 12);
            return new Rect((width - cardWidth) * .5f, y, cardWidth, cardHeight);
        }

        /// <summary>Title band, body padding and footer, in card units.</summary>
        private const float CardChrome = 56f + 14f + 46f;

        /// <summary>
        /// Measured height of a body string at the current card width.
        ///
        /// Falls back to a line count before the styles exist, which happens on the
        /// first frame and in the pointer test.
        /// </summary>
        private static float TextHeight(string text, float cardWidth)
        {
            if (string.IsNullOrEmpty(text)) return 20f;
            float usable = cardWidth - 30f;
            if (dialogueBody != null && Event.current != null)
            {
                float measured = dialogueBody.CalcHeight(new GUIContent(text), usable);
                if (measured > 0) return measured;
            }
            // Rough fallback: about one CJK character per 16 units at size 16.
            int perLine = Mathf.Max(1, Mathf.FloorToInt(usable / 17f));
            int lines = 0;
            foreach (string row in text.Split('\n'))
                lines += Mathf.Max(1, Mathf.CeilToInt(row.Length / (float)perLine));
            return lines * 21f;
        }

        internal static bool DialogueContains(Vector2 pointer, float width, float height) =>
            DialogueVisible && DialogueBounds(width, height).Contains(pointer);

        internal static void DrawDialogue(float width, float height, Font font)
        {
            if (!DialogueVisible) return;
            Styles(font);
            DialogueStyles(font);
            dialogueRect = DialogueBounds(width, height);
            GUI.Window(DialogueWindowId, dialogueRect, DrawDialogueWindow, "", GUIStyle.none);
            GUI.BringWindowToFront(DialogueWindowId);
        }

        private static void DrawDialogueWindow(int id)
        {
            if (Dialogues.Count == 0) return;
            Dialogue line = Dialogues.Peek();
            float width = dialogueRect.width;
            float height = dialogueRect.height;
            bool survey = line.Speaker == Voice.Survey;
            Color accent = survey ? Color.Lerp(SurveyAccent, line.Accent, .25f) : line.Accent;
            Color portraitTile = survey ? new Color32(63, 79, 56, 255) :
                line.Speaker == Voice.Watch ? new Color32(91, 60, 64, 255) : new Color32(70, 75, 88, 255);
            Sprite portrait = survey ? surveyPortrait :
                line.Speaker == Voice.Watch ? watchPortrait : commandPortrait;
            string speaker = survey ? "调查兵团 · 队长" :
                line.Speaker == Voice.Watch ? "驻屯兵团 · 哨兵" : "城防指挥部";
            Color old = GUI.color;
            Color oldContent = GUI.contentColor;
            Color oldBackground = GUI.backgroundColor;
            try
            {
                GUI.color = GUI.contentColor = GUI.backgroundColor = Color.white;
                DrawDialogueFrame(width, height, portraitTile);
                DrawPortrait(portrait, new Rect(13, 8, 48, 48));

                dialogueTitle.normal.textColor = accent;
                dialogueTitle.fontSize = width >= 440 ? 18 : 16;
                GUI.Label(new Rect(74, 10, width - 88, 24), line.Title, dialogueTitle);
                GUI.Label(new Rect(74, 35, width - 88, 18), speaker, dialogueSpeaker);

                dialogueBody.fontSize = width >= 440 ? 16 : 15;
                // Size the body to its measured height instead of a fixed guess.
                float bodyTop = 63f;
                float bodyHeight = Mathf.Max(20f, height - bodyTop - 42f);
                if (HasCreditLink) bodyHeight = Mathf.Max(20f, bodyHeight - 26f);
                GUI.Label(new Rect(15, bodyTop, width - 30, bodyHeight), line.Text, dialogueBody);
                if (HasCreditLink) DrawCreditLink(width, bodyTop + bodyHeight + 2f, accent);
                DrawTimeMarkers(height, accent);

                var button = new Rect(width - 97, height - 36, 82, 26);
                PaintDialogue(button, Outline);
                var face = new Rect(button.x + 2, button.y + 2, button.width - 4, button.height - 4);
                bool hovered = button.Contains(Event.current.mousePosition) && GUI.enabled;
                PaintDialogue(face, hovered ? new Color32(113, 123, 94, 255) : new Color32(91, 104, 83, 255));
                PaintDialogue(new Rect(face.x, face.y, face.width, 2), new Color32(131, 144, 114, 255));
                if (GUI.Button(button, "收到", dialogueButton)) AdvanceDialogue();
            }
            finally
            {
                GUI.color = old;
                GUI.contentColor = oldContent;
                GUI.backgroundColor = oldBackground;
            }
        }

        private static void DrawDialogueFrame(float width, float height, Color portraitTile)
        {
            PaintDialogue(new Rect(2, 0, width - 4, height), Outline);
            PaintDialogue(new Rect(0, 2, width, height - 4), Outline);
            PaintDialogue(new Rect(3, 2, width - 6, height - 4), Rim);
            PaintDialogue(new Rect(2, 4, width - 4, height - 8), Rim);
            PaintDialogue(new Rect(4, 4, width - 8, height - 8), Panel);
            PaintDialogue(new Rect(4, 4, width - 8, 54), Header);
            PaintDialogue(new Rect(4, 56, width - 8, 2), Outline);
            PaintDialogue(new Rect(4, height - 38, width - 8, 34), Footer);
            PaintDialogue(new Rect(12, 7, 50, 50), Outline);
            PaintDialogue(new Rect(13, 8, 48, 48), portraitTile);
        }

        private static void DrawTimeMarkers(float height, Color accent)
        {
            int filled = Mathf.CeilToInt(Mathf.Clamp01(dialogueRemaining / DialogueSeconds) * 14);
            for (int i = 0; i < 14; i++)
                PaintDialogue(new Rect(15 + i * 8, height - 21, 6, 3), i < filled ? accent : Header);
        }

        private static void PaintDialogue(Rect area, Color color)
        {
            if (Event.current.type == EventType.Repaint) Box(area, color);
        }

        private static void DrawPortrait(Sprite sprite, Rect area)
        {
            if (sprite == null || Event.current.type != EventType.Repaint) return;
            Texture2D texture = sprite.texture;
            Rect source = sprite.rect;
            GUI.DrawTextureWithTexCoords(area, texture, new Rect(source.x / texture.width,
                source.y / texture.height, source.width / texture.width, source.height / texture.height), true);
        }

        private static Sprite LoadPixelPortrait(string role)
        {
            Sprite sprite = SpriteTextureLoader.getSprite("aot/ui/dialogue/" + role);
            if (sprite != null) sprite.texture.filterMode = FilterMode.Point;
            return sprite;
        }

        private static void DialogueStyles(Font font)
        {
            if (dialogueTitle != null) return;
            dialogueBody = new GUIStyle(bubbleBody)
            {
                font = font,
                padding = new RectOffset(),
                fontSize = 16,
                clipping = TextClipping.Clip,
                normal = { textColor = SubtitleInk }
            };
            dialogueTitle = new GUIStyle(dialogueBody)
            {
                fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = false,
                alignment = TextAnchor.MiddleLeft
            };
            dialogueSpeaker = new GUIStyle(dialogueTitle)
            {
                fontSize = 13, fontStyle = FontStyle.Normal,
                normal = { textColor = new Color32(214, 200, 167, 255) }
            };
            dialogueButton = new GUIStyle(dialogueTitle)
            {
                fontSize = 13, alignment = TextAnchor.MiddleCenter
            };
            Color buttonInk = new Color32(255, 240, 191, 255);
            dialogueButton.normal.textColor = dialogueButton.hover.textColor =
                dialogueButton.active.textColor = dialogueButton.focused.textColor = buttonInk;
            surveyPortrait = LoadPixelPortrait("survey");
            watchPortrait = LoadPixelPortrait("watch");
            commandPortrait = LoadPixelPortrait("command");
        }
    }
}
