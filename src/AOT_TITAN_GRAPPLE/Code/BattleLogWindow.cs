using System.Collections.Generic;
using System.Text;
using NeoModLoader.General;
using UnityEngine;
using UnityEngine.UI;

namespace AotWings
{
    internal static class BattleLogWindow
    {
        private const string WindowId = "aot_battle_log";
        private const string NoticeId = "aot_battle_notice";
        // Casualties get their own log asset so they land in the top-left feed
        // in red instead of the neutral orange every other battle notice uses.
        private const string CasualtyId = "aot_casualty_notice";
        private const int HistoryLimit = 40;
        private static readonly List<string> Messages = new List<string>(HistoryLimit);
        private static ScrollWindow window;
        private static Text logText;
        private static bool noticeErrorLogged;

        internal static void RegisterNotice()
        {
            LM.AddToCurrentLocale(NoticeId, "【战报】{0}");
            LM.AddToCurrentLocale(CasualtyId, "【伤亡】{0}");
            var library = AssetManager.world_log_library;
            if (!library.has(NoticeId))
                library.add(new WorldLogAsset
                {
                    id = NoticeId,
                    group = "wars",
                    path_icon = "aot/icons/wings",
                    text_replacer = delegate(WorldLogMessage entry, ref string text)
                    {
                        text = text.Contains("{0}") ? text.Replace("{0}", entry.special1) : entry.special1;
                    }
                });
            if (!library.has(CasualtyId))
                library.add(new WorldLogAsset
                {
                    id = CasualtyId,
                    group = "wars",
                    path_icon = "aot/icons/wings",
                    color = Toolbox.color_log_warning,
                    text_replacer = delegate(WorldLogMessage entry, ref string text)
                    {
                        text = text.Contains("{0}") ? text.Replace("{0}", entry.special1) : entry.special1;
                    }
                });
        }

        internal static void Record(string message, bool casualty = false)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            if (Messages.Count > 0 && Messages[Messages.Count - 1] == message) return;
            if (Messages.Count == HistoryLimit) Messages.RemoveAt(0);
            Messages.Add(message);
            if (!Main.Playing || HistoryHud.instance == null) return;
            try
            {
                var asset = AssetManager.world_log_library.get(casualty ? CasualtyId : NoticeId);
                if (asset != null)
                    HistoryHud.instance.newHistory(new WorldLogMessage(asset, message.Replace('\r', ' ').Replace('\n', ' ')));
            }
            catch (System.Exception ex)
            {
                if (noticeErrorLogged) return;
                noticeErrorLogged = true;
                Main.LogWarning("AOT native battle notice: " + ex);
            }
        }

        internal static void Clear() { Messages.Clear(); }

        internal static void Show(Font font)
        {
            if (!Main.Playing) return;
            if (window == null || logText == null) Create(font);

            var text = new StringBuilder();
            text.AppendLine(Events.Objective);
            if (Campaign.Enabled) text.AppendLine(Events.DefenseReport);
            if (Events.Enabled)
                text.AppendLine("守护人类 " + Events.CivilianCount + " · 兵团 " + Corps.Alive +
                    " · 补给 " + Events.Supplies + " · 后备 " + Events.Reserves);
            text.AppendLine().AppendLine("最近消息");
            if (Messages.Count == 0) text.Append("暂无新消息。");
            for (int i = Messages.Count - 1; i >= 0; i--)
                text.AppendLine(Messages[i]).AppendLine();

            logText.text = text.ToString().TrimEnd();
            ScrollWindow.showWindow(WindowId);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(window.scrollRect.content);
            window.scrollRect.StopMovement();
            window.scrollRect.verticalNormalizedPosition = 1;
        }

        private static void Create(Font font)
        {
            LM.AddToCurrentLocale(WindowId,"兵团日志");
            window = WindowCreator.CreateEmptyWindow(WindowId,WindowId,"aot/icons/wings");
            RectTransform content = window.scrollRect.content;
            content.anchorMin = new Vector2(0,1);
            content.anchorMax = new Vector2(1,1);
            content.pivot = new Vector2(.5f,1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;

            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12,14,6,10);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var body = new GameObject("AotBattleLog",typeof(RectTransform),typeof(Text));
            body.transform.SetParent(content,false);
            logText = body.GetComponent<Text>();
            logText.font = font;
            logText.fontSize = 11;
            logText.lineSpacing = 1.1f;
            logText.alignment = TextAnchor.UpperLeft;
            logText.color = new Color(.94f,.94f,.88f);
            logText.supportRichText = false;
            logText.horizontalOverflow = HorizontalWrapMode.Wrap;
            logText.verticalOverflow = VerticalWrapMode.Overflow;
            logText.raycastTarget = false;
        }
    }
}
