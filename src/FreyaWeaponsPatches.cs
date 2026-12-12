using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DeepSpacePawn
{
    // =========================================================================
    // Harmony 补丁组：配件白名单 + 枪托图层/占格 + 拆解返还 + 展示柜引流
    // 1.0.1.5 起其余 11 个图层与 6 个占格改走官方登记表（见 FreyaGunModPlacements.cs），不再打补丁。
    // 铁律：所有补丁方法体 100% 包裹 try/catch，异常只落日志，绝不冒泡回原版 UI / 渲染调用链。
    // =========================================================================

    /// <summary>
    /// 解锁原版锁死白名单的配件，使孤品真品与制式左轮可以合法安装加长枪管、前握把、枪托、短枪托与快慢机。
    /// </summary>
    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(GunModHelper), "AllowOnlyWeapon", new Type[] { typeof(string[]), typeof(GameItem) })]
    internal static class GunModHelperAllowOnlyWeaponPatch
    {
        private static void Prefix(ref string[] weaponIds, GameItem item)
        {
            try
            {
                if (weaponIds == null || item == null) return;
                // 弹匣类配件不往左轮上扩白名单（左轮无弹匣槽）
                if (item.IsTag("MOD_MAGAZINE_TAG")) return;

                // 幂等判断必须逐 id 做，不能"看到真品就整体早退"：
                // 若有别的模组/原版数据只把 freya_verdict 加进了白名单，
                // 旧写法会让 freya_verdict_replica 永远补不进去，复刻品就装不上任何配件。
                bool hasVerdict = false, hasReplica = false;
                for (int i = 0; i < weaponIds.Length; i++)
                {
                    if (weaponIds[i] == FreyaWeapons.IdVerdict) hasVerdict = true;
                    else if (weaponIds[i] == FreyaWeapons.IdReplica) hasReplica = true;
                }
                if (hasVerdict && hasReplica) return;

                int add = (hasVerdict ? 0 : 1) + (hasReplica ? 0 : 1);
                string[] expanded = new string[weaponIds.Length + add];
                Array.Copy(weaponIds, expanded, weaponIds.Length);
                int p = weaponIds.Length;
                if (!hasVerdict) expanded[p++] = FreyaWeapons.IdVerdict;
                if (!hasReplica) expanded[p++] = FreyaWeapons.IdReplica;
                weaponIds = expanded;
            }
            catch (Exception e)
            {
                DspLog.Error("AllowOnlyWeapon patch failed", e);
            }
        }
    }

    // ---- 枪托配件（向左扩展格子 + priority -1 置于握把后层自然衔接） ---------

    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(GunModDirectory), "SetStockShape", new Type[] { typeof(GameItem), typeof(GameItem) })]
    internal static class VerdictSetStockShapePatch
    {
        private static void Postfix(GameItem parent, GameItem item, ref GridShapeBuilder __result)
        {
            try
            {
                if (__result == null && FreyaWeapons.IsVerdictFamily(parent) && item != null)
                {
                    __result = new GridShapeBuilder()
                        .SetDataFill(item.modifiedShape.width, item.modifiedShape.height + 1, 1)
                        .SetTransform(-2, 0, flipped: false, 0);
                }
            }
            catch (Exception e)
            {
                DspLog.Error("SetStockShape patch failed", e);
            }
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(GunModDirectory), "SetStockMod", new Type[] { typeof(GameItem), typeof(List<ItemSpriteModifier>) })]
    internal static class VerdictSetStockModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "stock_view"),
                        new Vector2(-32f, -6f), 0, isFlipped: false, priority: -1));
                }
            }
            catch (Exception e)
            {
                DspLog.Error("SetStockMod patch failed", e);
            }
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(GunModDirectory), "SetShortStockShape", new Type[] { typeof(GameItem), typeof(GameItem) })]
    internal static class VerdictSetShortStockShapePatch
    {
        private static void Postfix(GameItem parent, GameItem item, ref GridShapeBuilder __result)
        {
            try
            {
                if (__result == null && FreyaWeapons.IsVerdictFamily(parent) && item != null)
                {
                    __result = new GridShapeBuilder()
                        .SetDataFill(item.modifiedShape.width, item.modifiedShape.height + 1, 1)
                        .SetTransform(-1, 0, flipped: false, 0);
                }
            }
            catch (Exception e)
            {
                DspLog.Error("SetShortStockShape patch failed", e);
            }
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(GunModDirectory), "SetShortStockMod", new Type[] { typeof(GameItem), typeof(List<ItemSpriteModifier>) })]
    internal static class VerdictSetShortStockModPatch
    {
        private static void Postfix(GameItem parent, List<ItemSpriteModifier> list)
        {
            try
            {
                if (FreyaWeapons.IsVerdictFamily(parent) && list != null)
                {
                    list.Add(new ItemSpriteModifier(
                        RenderHandler.LoadFromAtlas("Items/items_mod", "short_stock_view"),
                        new Vector2(-18f, -6f), 0, isFlipped: false, priority: -1));
                }
            }
            catch (Exception e)
            {
                DspLog.Error("SetShortStockMod patch failed", e);
            }
        }
    }

    // ---- 拆解返还零件（防止玩家在枪匠台误拆孤品/制式左轮时零产出吞没） ----------

    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(GunHelper), "DisassembleWeapon", new Type[] { typeof(GameItem) })]
    internal static class VerdictDisassembleWeaponPatch
    {
        private static void Prefix(GameItem targetItem, out GameInventory __state)
        {
            __state = null;
            try
            {
                // 读档恢复阶段（子物品校验 / 形状重建）禁止创建新对象与查询工厂。
                if (SaveManager.IsDecoding) return;
                if (FreyaWeapons.IsVerdictFamily(targetItem) && targetItem.IsTag("ADV_GUN_TAG"))
                {
                    __state = targetItem.parentInventory;
                }
            }
            catch (Exception e)
            {
                __state = null;
                DspLog.Error("VerdictDisassembleWeaponPatch.Prefix failed", e);
            }
        }

        private static void Postfix(bool __runOriginal, GameItem targetItem, GameInventory __state)
        {
            try
            {
                // 若原版拆解被防误拆/锁定模组 Prefix 拦截，绝不凭空刷零件
                if (!__runOriginal) return;
                // 读档恢复阶段禁止调用 DirectoryMaster.Item 生成零件。
                if (SaveManager.IsDecoding) return;
                if (__state == null || targetItem == null) return;
                int parts = targetItem.IsID(FreyaWeapons.IdVerdict) ? 6 : 5;
                for (int i = 0; i < parts; i++)
                {
                    GameItem part = DspHost.TrySpawnItem("gun_part");
                    if (part != null) GraphUtils.EmporiumTryAdd(__state, part);
                }
            }
            catch (Exception e)
            {
                DspLog.Error("VerdictDisassembleWeaponPatch failed", e);
            }
        }
    }

    // =========================================================================
    // Harmony 补丁组：展示柜隐藏吸客效果
    // =========================================================================

    /// <summary>
    /// 当“裁决”孤品真品（或制式左轮）陈列于展示柜时，向客流预测结果追加高概率吸引项。
    /// 真品：权重 75 吸引「防务采购专员」 + 权重 60 吸引原版「私人安保承包商」。
    /// 制式左轮：权重 35 吸引原版「私人安保承包商」。
    /// </summary>
    [HarmonyPriority(Priority.Normal)]
    [HarmonyAfter("mod.deepspace_arcade")]
    [HarmonyPatch(typeof(ShowcaseHelper), "GetDisplayCasePrediction", new Type[0])]
    internal static class ShowcaseHelperGetDisplayCasePredictionPatch
    {
        private static void Postfix(ref List<(string, int, string)> __result)
        {
            try
            {
                if (__result == null) __result = new List<(string, int, string)>();

                // 1. 芙蕾雅武器展柜吸客（须满足枪械条件）
                if (FreyaWeapons.PlayerMeetsGunCondition())
                {
                    if (FreyaWeapons.ShowcaseContains(FreyaWeapons.IdVerdict))
                    {
                        if (!__result.Exists(x => x.Item1 == FreyaWeapons.IdArmsConnoisseur))
                        {
                            __result.Add((FreyaWeapons.IdArmsConnoisseur,
                                FreyaWeapons.VerdictConnoisseurWeight, FreyaWeapons.IdVerdict));
                        }
                        if (!__result.Exists(x => x.Item1 == "privateSecurityContractor"))
                        {
                            __result.Add(("privateSecurityContractor",
                                FreyaWeapons.VerdictSecurityWeight, FreyaWeapons.IdVerdict));
                        }
                    }
                    else if (FreyaWeapons.ShowcaseContains(FreyaWeapons.IdReplica))
                    {
                        if (!__result.Exists(x => x.Item1 == "privateSecurityContractor"))
                        {
                            __result.Add(("privateSecurityContractor",
                                FreyaWeapons.ReplicaSecurityWeight, FreyaWeapons.IdReplica));
                        }
                    }
                }

                // 2. 塞壬展柜吸客：陈列纯水/优质水/瓶装优质水时，以 35% 概率吸引塞壬买家上门
                string sirenItem;
                if (Siren.TryFindShowcaseAttractionItem(out sirenItem)
                    && !__result.Exists(x => x.Item1 == Siren.BuyClientId))
                {
                    __result.Add((Siren.BuyClientId, Siren.ShowcaseAttractChance, sirenItem));
                }

                // 3. 伞萝萝展柜吸客：店铺吸引力达标且陈列点心/种子/饮料时，以 35% 概率吸引伞萝萝买家上门
                string slItem;
                if (Shuangluoluo.TryFindShowcaseAttractionItem(out slItem)
                    && !__result.Exists(x => x.Item1 == Shuangluoluo.BuyClientId))
                {
                    __result.Add((Shuangluoluo.BuyClientId, Shuangluoluo.ShowcaseAttractChance, slItem));
                }
            }
            catch (Exception e)
            {
                DspLog.Error("ShowcaseHelperGetDisplayCasePredictionPatch failed", e);
            }
        }
    }

    /// <summary>
    /// 当“裁决”孤品真品陈列于展示柜时，直接提升店铺吸引力；制式左轮则提供小幅加成。
    /// 真品 +120 点，制式左轮 +45 点（仅当无真品时），让每日总客流量也实打实增加。
    /// </summary>
    [HarmonyPriority(Priority.Normal)]
    [HarmonyPatch(typeof(PlayerStore), "GetCurrentStoreAttractiveness", new Type[0])]
    internal static class PlayerStoreGetCurrentStoreAttractivenessPatch
    {
        private static void Postfix(ref int __result)
        {
            try
            {
                if (FreyaWeapons.ShowcaseContains(FreyaWeapons.IdVerdict))
                {
                    __result += FreyaWeapons.VerdictAttractivenessBonus;
                }
                else if (FreyaWeapons.ShowcaseContains(FreyaWeapons.IdReplica))
                {
                    __result += FreyaWeapons.ReplicaAttractivenessBonus;
                }
            }
            catch (Exception e)
            {
                DspLog.Error("PlayerStoreGetCurrentStoreAttractivenessPatch failed", e);
            }
        }
    }
}
