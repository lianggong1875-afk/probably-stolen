using System;

namespace DeepSpacePawn
{
    /// <summary>
    /// 模组自带的 PaperUI 文档（Books/*.json）取用口。
    ///
    /// Books 目录由配套的美术/文档侧负责产出，C# 这边只按完整 id 取：
    ///   PaperBookRegistry.SpawnItem("模组ID:文档ID")
    /// 取不到（文档还没装、或条目没登记）时返回 null，由调用方回退到手写纸条，
    /// 保证任何情况下玩家都能拿到一份东西，不会出现空手离开的节拍。
    /// </summary>
    internal static class DspBooks
    {
        internal const string BusinessCard = "freya_cornell:business_card";
        internal const string ZeusBriefing = "freya_cornell:zeus_briefing";
        internal const string ShuangluoluoCard = "freya_cornell:shuangluoluo_card";
        internal const string SirenCard = "freya_cornell:siren_card";

        internal static GameItem Spawn(string bookId)
        {
            if (string.IsNullOrEmpty(bookId)) return null;
            GameItem item = null;
            try { item = PaperBookRegistry.SpawnItem(bookId); }
            catch (Exception e) { DspLog.Error("paper book spawn failed: " + bookId, e); }
            if (item == null) DspLog.Warn("paper book not available: " + bookId + " (will fall back)");
            return item;
        }
    }
}
