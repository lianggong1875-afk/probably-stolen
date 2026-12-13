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
        internal const string SpriteKey = "shuangluoluo_portrait";
        internal const string StateKey = "__shuangluoluo_state__";
        internal const long PhoneNumber = 7721L;
        internal const string PhoneLocId = "shuangluoluo_phone";
        internal const string PhoneDialogFuncId = "dsp_shuangluoluo_phone";
        internal const int PhoneCooldownDays = 7;
        /// <summary>主动上门与展示柜吸引所需的最低店铺吸引力（避免前期买不起她的清仓货）。</summary>
        internal const int MinAttractiveness = 300;
        internal static readonly string[] ClientIds = { "shuangluoluo_buy", "shuangluoluo_sell" };
    }

    /// <summary>
    /// 第三个角色：塞壬 · 人鱼族净水商（独立周池额外角色：首见给名片+电话与全套净水货，后续每周固定买家，电话7734约次日进货 7天CD）。
    /// </summary>
    internal static class SirenDef
    {
        internal const string Id = "siren";
        internal const string DisplayName = "塞壬";
        internal const string ShortName = "塞壬";
        internal const string SpriteKey = "siren_portrait";
        internal const string StateKey = "__siren_state__";
        internal const long PhoneNumber = 7734L;
        internal const string PhoneLocId = "siren_phone";
        internal const string PhoneDialogFuncId = "dsp_siren_phone";
        internal const int PhoneCooldownDays = 7;
        internal static readonly string[] ClientIds = { "siren_buy", "siren_sell" };
    }

    /// <summary>
    /// 第四个角色：斯塔 · 外星间谍（下层区伪装身份，每周三/日固定上门；四幕剧情线）。
    /// 参数集中在这里，业务实现见 Star.cs。
    /// </summary>
    internal static class StarDef
    {
        internal const string Id = "star";
        internal const string DisplayName = "斯塔";
        internal const string ShortName = "斯塔";
        internal const string SpriteKey = "star_portrait";
        internal const string StateKey = "__star_state__";
        internal const int FinalAct = 4;

        internal static bool CanGrantToken(int actsDone, bool onFinalVisit, bool tokenAlreadyGiven, bool disqualified)
            => !tokenAlreadyGiven && !disqualified && (actsDone >= FinalAct || (onFinalVisit && actsDone == FinalAct - 1));
        internal static readonly string[] ClientIds =
        {
            "star_buy", "star_sell",
            "star_story_1", "star_story_2", "star_story_3", "star_story_4",
        };

        internal static readonly string[] AttendantClientIds =
        {
            "star_rev_trader",
        };
    }

    /// <summary>
    /// 单个角色的声明式扩展档案（单一事实源）。
    /// 新增角色时只需在角色文件内注册一份 DspCharacterProfile，
    /// 归属判断、立绘自愈映射、电话/服务识别与随机访客调度全部自动接通。
    /// </summary>
    internal sealed class DspCharacterProfile
    {
        internal string Id;
        internal string DisplayName;
        internal string ShortName;
        internal string StateKey;
        internal string[] ClientIds = Array.Empty<string>();
        internal string[] AttendantClientIds = Array.Empty<string>();
        internal long PhoneNumber;      // 0 = 无专线电话
        internal string ServiceId;      // null/空 = 无睡前服务
        /// <summary>spriteKey → textureKey 映射（多数角色两者同名）。</summary>
        internal Dictionary<string, string> PortraitTextures = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>可选：每天开店时由统一调度器触发的随机来访回调。</summary>
        internal Func<object, int, bool> RandomVisitDispatcher;
    }

    /// <summary>
    /// 角色注册表（单一事实源）。
    /// 所有"按 id/电话/服务/立绘找角色"的判定都查这里；新角色调用 RegisterProfile 即可零散落接入。
    /// </summary>
    internal static class DspCharacters
    {
        private static readonly List<DspCharacterProfile> _profiles = new List<DspCharacterProfile>();
        private static readonly Dictionary<string, DspCharacterProfile> _byId = new Dictionary<string, DspCharacterProfile>(StringComparer.Ordinal);
        private static readonly HashSet<string> _allClientIds = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> _attendantIds = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> _spriteToTexture = new Dictionary<string, string>(StringComparer.Ordinal);
        private static bool _defaultsSeeded;

        static DspCharacters()
        {
            EnsureDefaults();
        }

        internal static void EnsureDefaults()
        {
            if (_defaultsSeeded) return;
            _defaultsSeeded = true;

            RegisterProfile(new DspCharacterProfile
            {
                Id = FreyaDef.Id,
                DisplayName = FreyaDef.DisplayName,
                ShortName = FreyaDef.ShortName,
                StateKey = "__freya_state__",
                ClientIds = FreyaDef.SelfClientIds,
                AttendantClientIds = FreyaDef.AttendantClientIds,
                PhoneNumber = FreyaDef.PhoneNumber,
                ServiceId = FreyaDef.ServiceId,
                PortraitTextures = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { FreyaDef.SpriteKey, FreyaDef.TextureKey }
                },
            });

            RegisterProfile(new DspCharacterProfile
            {
                Id = ShuangluoluoDef.Id,
                DisplayName = ShuangluoluoDef.DisplayName,
                ShortName = ShuangluoluoDef.ShortName,
                StateKey = ShuangluoluoDef.StateKey,
                PhoneNumber = ShuangluoluoDef.PhoneNumber,
                ClientIds = ShuangluoluoDef.ClientIds,
                PortraitTextures = SameNamePortraits("shuangluoluo_portrait", "shuangluoluo_happy", "shuangluoluo_sad", "shuangluoluo_afraid"),
            });

            RegisterProfile(new DspCharacterProfile
            {
                Id = SirenDef.Id,
                DisplayName = SirenDef.DisplayName,
                ShortName = SirenDef.ShortName,
                StateKey = SirenDef.StateKey,
                PhoneNumber = SirenDef.PhoneNumber,
                ClientIds = SirenDef.ClientIds,
                PortraitTextures = SameNamePortraits("siren_portrait", "siren_happy", "siren_sad", "siren_afraid"),
            });
        }

        internal static Dictionary<string, string> SameNamePortraits(params string[] keys)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (keys == null) return map;
            for (int i = 0; i < keys.Length; i++)
                if (!string.IsNullOrEmpty(keys[i])) map[keys[i]] = keys[i];
            return map;
        }

        /// <summary>注册或覆盖一份角色档案（幂等，支持热重载覆盖与新角色接入）。</summary>
        internal static void RegisterProfile(DspCharacterProfile profile)
        {
            if (profile == null || string.IsNullOrEmpty(profile.Id)) return;
            DspCharacterProfile prev;
            if (_byId.TryGetValue(profile.Id, out prev))
            {
                int idx = _profiles.IndexOf(prev);
                if (idx >= 0) _profiles[idx] = profile;
                else _profiles.Add(profile);
            }
            else
            {
                _profiles.Add(profile);
            }
            _byId[profile.Id] = profile;
            RebuildIndexes();
        }

        private static void RebuildIndexes()
        {
            _allClientIds.Clear();
            _attendantIds.Clear();
            _spriteToTexture.Clear();
            for (int i = 0; i < _profiles.Count; i++)
            {
                DspCharacterProfile p = _profiles[i];
                if (p.ClientIds != null)
                    for (int j = 0; j < p.ClientIds.Length; j++)
                        if (!string.IsNullOrEmpty(p.ClientIds[j])) _allClientIds.Add(p.ClientIds[j]);
                if (p.AttendantClientIds != null)
                    for (int j = 0; j < p.AttendantClientIds.Length; j++)
                        if (!string.IsNullOrEmpty(p.AttendantClientIds[j]))
                        {
                            _allClientIds.Add(p.AttendantClientIds[j]);
                            _attendantIds.Add(p.AttendantClientIds[j]);
                        }
                if (p.PortraitTextures != null)
                    foreach (KeyValuePair<string, string> kv in p.PortraitTextures)
                        _spriteToTexture[kv.Key] = kv.Value;
            }
        }

        internal static IReadOnlyList<DspCharacterProfile> Profiles
        {
            get { EnsureDefaults(); return _profiles; }
        }

        /// <summary>目前模组内的全部角色 id（动态由注册档案生成）。</summary>
        internal static string[] AllIds
        {
            get
            {
                EnsureDefaults();
                string[] ids = new string[_profiles.Count];
                for (int i = 0; i < _profiles.Count; i++) ids[i] = _profiles[i].Id;
                return ids;
            }
        }

        internal static bool IsSelf(string clientIdentifier)
        {
            if (string.IsNullOrEmpty(clientIdentifier)) return false;
            string[] ids = FreyaDef.SelfClientIds;
            for (int i = 0; i < ids.Length; i++)
                if (ids[i] == clientIdentifier) return true;
            return false;
        }

        internal static bool IsAttendant(string clientIdentifier)
        {
            EnsureDefaults();
            return !string.IsNullOrEmpty(clientIdentifier) && _attendantIds.Contains(clientIdentifier);
        }

        internal static bool IsOurs(string clientIdentifier)
        {
            EnsureDefaults();
            return !string.IsNullOrEmpty(clientIdentifier) && _allClientIds.Contains(clientIdentifier);
        }

        internal static bool IsOursPhone(long number)
        {
            EnsureDefaults();
            if (number == 0) return false;
            for (int i = 0; i < _profiles.Count; i++)
                if (_profiles[i].PhoneNumber == number) return true;
            return false;
        }

        internal static bool IsOursService(string serviceId)
        {
            EnsureDefaults();
            if (string.IsNullOrEmpty(serviceId)) return false;
            for (int i = 0; i < _profiles.Count; i++)
                if (_profiles[i].ServiceId == serviceId) return true;
            return false;
        }

        internal static bool IsPortraitKey(string spriteKey)
        {
            EnsureDefaults();
            return !string.IsNullOrEmpty(spriteKey) && _spriteToTexture.ContainsKey(spriteKey);
        }

        internal static string TextureKeyFor(string spriteKey)
        {
            EnsureDefaults();
            if (string.IsNullOrEmpty(spriteKey)) return spriteKey;
            string tex;
            return _spriteToTexture.TryGetValue(spriteKey, out tex) ? tex : spriteKey;
        }

        internal static Dictionary<string, string> AllPortraitMappings()
        {
            EnsureDefaults();
            return new Dictionary<string, string>(_spriteToTexture, StringComparer.Ordinal);
        }

        /// <summary>统一触发所有注册了随机来访调度器的角色（新角色注册后零改 FreyaModCore 自动生效）。</summary>
        internal static void DispatchRandomVisitors(object storeClientManager, int day)
        {
            EnsureDefaults();
            for (int i = 0; i < _profiles.Count; i++)
            {
                Func<object, int, bool> fn = _profiles[i].RandomVisitDispatcher;
                if (fn != null) fn(storeClientManager, day);
            }
        }

        internal static string Summary()
        {
            EnsureDefaults();
            string[] ids = AllIds;
            return "characters=" + ids.Length + " [" + string.Join(", ", ids) + "]";
        }
    }
}
