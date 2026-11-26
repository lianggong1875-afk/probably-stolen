using System;
using System.Collections.Generic;

namespace DeepSpacePawn
{
    /// <summary>
    /// 一个角色的全部"身份参数"集中在这里。
    ///
    /// 为什么要有这个文件：原来这些东西散在 6 个文件里（名字 3 份、电话号 2 份、
    /// 服务名 1 份、立绘 key 1 份、客户 id 白名单 1 份）。只做一个角色时无所谓，
    /// 但接下来要在同一个模组里加第二个、第三个角色 —— 那时每一份散落都是漏改的风险。
    ///
    /// 约定：
    ///   · 这里的 const 是**编译期常量**，各业务文件用 `internal const X = FreyaDef.X;`
    ///     转发过去，所以既有代码一行都不用改签名，行为也完全不变。
    ///   · 需要运行时拼接的（比如名片正文里要塞电话号）用 static readonly。
    ///   · 加新角色时：在本文件底部照着 Self 再写一份 Def，然后把它加进 DspCharacters.All。
    /// </summary>
    internal static class FreyaDef
    {
        // ---- 身份 ----
        internal const string Id = "freya";
        internal const string ModId = "freya_cornell";
        internal const string DisplayName = "芙蕾雅·柯涅尔";
        internal const string ShortName = "芙蕾雅";              // 通讯录里用的短名
        internal const string LocId = "name_freya_cornell";     // LocHelper 查名字用的 key
        internal const string PhoneDialogFuncId = "Freya";      // PhoneClientList.DialogFuncs 的 key

        // ---- 立绘 ----
        internal const string SpriteKey = "freya_cornell_portrait";
        internal const string TextureKey = "freya_portrait";

        // ---- 电话 ----
        internal const long PhoneNumber = 7712L;
        internal const int PhoneCooldownDays = 3;

        // ---- 睡前服务 ----
        internal const string ServiceId = "FREYA_MERC_REFERRAL";
        internal const string ServiceName = "芙蕾雅的雇佣兵渠道";
        internal const int ServiceCost = 30;
        internal const string TooltipKey = "freya_service_merc_referral";

        // ---- 每周固定日（7 个槽位里原版供应商占 %7==0）----
        internal const int WeeklyPremiumDayMod = 3;
        internal const int WeeklyOrderDayMod = 5;

        /// <summary>名片正文：名字与专线号都从上面的常量拼，改号时不会漏改这张纸。</summary>
        internal static readonly string CardBody =
            DisplayName + "\n加密专线：" + PhoneNumber + "\n精密改枪 · 外勤委托";

        /// <summary>
        /// 她本人的客户蓝图 id（不含附属 NPC）。
        /// 白名单而不是 displayName 匹配：派送员与防务采购专员也挂着"柯涅尔"相关身份，
        /// 但他们是另一个角色，不该继承她本人的特殊规则。
        /// </summary>
        internal static readonly string[] SelfClientIds =
        {
            "freya_story", "freya_scrap", "freya_gate_intro", "freya_firstjob",
            "freya_favor", "freya_record", "freya_record_no", "freya_epilogue",
            "freya_premium", "freya_gun_order",
        };

        /// <summary>附属 NPC（同属这条线，但不算"她本人"）。</summary>
        internal static readonly string[] AttendantClientIds =
        {
            "freya_courier",            // 工坊外勤派送员
            "freya_arms_connoisseur",   // 展示柜吸引来的防务采购专员
        };
    }

    /// <summary>
    /// 第二个角色：伞萝萝 · 上层区大小姐（随机上门的散客）。
    /// 参数集中在这里，业务实现见 Shuangluoluo.cs。
    /// </summary>
    internal static class ShuangluoluoDef
    {
        internal const string Id = "shuangluoluo";
        internal const string DisplayName = "伞萝萝";
        internal const string ShortName = "伞萝萝";

        /// <summary>默认表情立绘（贴图同名）。</summary>
        internal const string SpriteKey = "shuangluoluo_portrait";

        /// <summary>她自己的状态键——与芙蕾雅的 `__freya_state__` 完全隔离。</summary>
        internal const string StateKey = "__shuangluoluo_state__";

        internal static readonly string[] ClientIds = { "shuangluoluo_buy", "shuangluoluo_sell" };
    }

    /// <summary>
    /// 第三个角色：塞壬 · 上层区高级水商（随机上门的散客）。
    /// 参数集中在这里，业务实现见 Siren.cs。
    /// </summary>
    internal static class SirenDef
    {
        internal const string Id = "siren";
        internal const string DisplayName = "塞壬";
        internal const string ShortName = "塞壬";

        /// <summary>默认表情立绘（贴图同名）。</summary>
        internal const string SpriteKey = "siren_portrait";

        /// <summary>她自己的状态键，与另外两位完全隔离。</summary>
        internal const string StateKey = "__siren_state__";

        internal static readonly string[] ClientIds = { "siren_buy", "siren_sell" };
    }

    /// <summary>
    /// 角色注册表。所有"按 id 找角色"的判定都走这里，
    /// 加角色只需要在 AllIds 里补一行，判定逻辑不用改。
    /// </summary>
    internal static class DspCharacters
    {
        /// <summary>目前模组内的全部角色。加新角色时在这里追加。</summary>
        internal static readonly string[] AllIds = { FreyaDef.Id, ShuangluoluoDef.Id, SirenDef.Id };

        /// <summary>这个客户蓝图是不是芙蕾雅本人。</summary>
        internal static bool IsSelf(string clientIdentifier)
        {
            if (string.IsNullOrEmpty(clientIdentifier)) return false;
            string[] ids = FreyaDef.SelfClientIds;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] == clientIdentifier) return true;
            return false;
        }

        /// <summary>这个客户蓝图是不是她的附属 NPC（派送员 / 防务买手）。</summary>
        internal static bool IsAttendant(string clientIdentifier)
        {
            if (string.IsNullOrEmpty(clientIdentifier)) return false;
            string[] ids = FreyaDef.AttendantClientIds;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] == clientIdentifier) return true;
            return false;
        }

        /// <summary>
        /// 这个客户蓝图是不是本模组的（任一角色本人 + 附属 NPC）。
        /// 加新角色时只要把它自己的 client id 加进 ShuangluoluoDef / 对应的 *Def 里即可。
        /// </summary>
        internal static bool IsOurs(string clientIdentifier)
        {
            if (string.IsNullOrEmpty(clientIdentifier)) return false;
            if (IsSelf(clientIdentifier)) return true;
            if (IsAttendant(clientIdentifier)) return true;
            string[] sl = ShuangluoluoDef.ClientIds;
            for (int i = 0; i < sl.Length; i++)
                if (sl[i] == clientIdentifier) return true;
            string[] si = SirenDef.ClientIds;
            for (int i = 0; i < si.Length; i++)
                if (si[i] == clientIdentifier) return true;
            return false;
        }

        /// <summary>某个电话号码是否属于本模组的角色（以后多角色就遍历多个号）。</summary>
        internal static bool IsOursPhone(long number)
        {
            return number == FreyaDef.PhoneNumber;
        }

        /// <summary>某个睡前服务的 id 是否属于本模组的角色。</summary>
        internal static bool IsOursService(string serviceId)
        {
            return serviceId == FreyaDef.ServiceId;
        }

        /// <summary>注册表摘要（启动日志用，方便一眼看出当前有几个角色）。</summary>
        internal static string Summary()
        {
            List<string> parts = new List<string>();
            for (int i = 0; i < AllIds.Length; i++) parts.Add(AllIds[i]);
            return "characters=" + parts.Count + " [" + string.Join(", ", parts.ToArray()) + "]";
        }
    }
}
