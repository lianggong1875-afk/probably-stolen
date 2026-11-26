using System;

namespace FreyaCornell
{
    /// <summary>
    /// 芙蕾雅自己调出来的定制模组。
    ///
    /// 设计目标（用户设定）：基础属性比常规好 30~50%、价格更高、负面效果更低。
    ///
    /// 基准来自原版 ModuleDirectory 的舰船通用模组（isShipModule = true）：
    ///   system_module_performance   (16, 0, 0)    70₵
    ///   system_module_efficiancy    (0, 16, 0)    70₵
    ///   system_module_quality       (0, 0, 8)     70₵
    ///   system_module_overclock     (36, -44, 0) 100₵   ← 正面高但负面也重
    ///   system_module_eco           (-16, 32, 0) 100₵
    ///   system_module_streamlining  (8, 25, -16) 125₵
    ///
    /// 注意：ModuleDirectory 里还有一组 Equipment*Module（isShipModule: false），
    /// 但它们在 Add 列表里**没有注册**，是从未被调用的死代码。
    /// 所以模板只能用 system_module_*，并且重新初始化时 isShipModule 必须保持 true，
    /// 因为 InitModuleItem 只会 EnableTag 对应的那个，不会 Disable 另一个——
    /// 拿舰船模组做模板却传 false，会让物品同时带 SHIP_MODULE_TAG 和 EQUIPMENT_MODULE_TAG。
    /// </summary>
    internal static class FreyaModules
    {
        private sealed class Spec
        {
            internal string BaseId;
            internal string Name;
            internal long Value;
            internal int Perf;
            internal int Eff;
            internal int Qual;
        }

        /// <summary>四条手工模组，覆盖性能 / 节能 / 超频 / 均衡四种取向。</summary>
        private static readonly Spec[] Specs =
        {
            // 对比原版 16 → +37.5%
            new Spec { BaseId = "system_module_performance", Name = "芙蕾雅特调 · 精密性能模组", Value = 130, Perf = 22 },
            // 对比原版 16 → +37.5%
            new Spec { BaseId = "system_module_efficiancy", Name = "芙蕾雅特调 · 高效节能模组", Value = 130, Eff = 22 },
            // 对比原版 (36,-44) → 正面 +39%，负面从 -44 收到 -20（减轻 55%）
            new Spec { BaseId = "system_module_overclock", Name = "芙蕾雅特调 · 稳压超频模组", Value = 220, Perf = 50, Eff = -20 },
            // 全能无负面，原版没有对应物
            new Spec { BaseId = "system_module_quality", Name = "芙蕾雅特调 · 均衡模组", Value = 250, Perf = 12, Eff = 12, Qual = 10 },
        };

        internal static int Count { get { return Specs.Length; } }

        /// <summary>按索引造一个芙蕾雅模组；索引会被夹到合法范围。</summary>
        internal static GameItem Create(int index)
        {
            if (Specs.Length == 0) return null;
            if (index < 0 || index >= Specs.Length) index = 0;
            Spec s = Specs[index];
            try
            {
                GameItem m = DirectoryMaster.Item(s.BaseId);
                if (m == null)
                {
                    FreyaLog.Warn("module template missing: " + s.BaseId);
                    return null;
                }
                m.name = s.Name;
                m.shortDescription = "芙蕾雅工坊手工调校的定制模组，逐件试过性能，绝不虚标。";
                m.unitValue = s.Value;
                // 覆盖式重初始化（InitModuleItem 内部全是 ModifyTag 覆盖，不会累加）
                ModuleHelper.InitModuleItem(m, "MODULE_TYPE_UNIVERSAL", s.Perf, s.Eff, s.Qual, isShipModule: true);
                return m;
            }
            catch (Exception e)
            {
                FreyaLog.Error("FreyaModules.Create failed for " + s.BaseId, e);
                return null;
            }
        }

        internal static GameItem CreateRandom()
        {
            return Create(UnityEngine.Random.Range(0, Specs.Length));
        }

        internal static string Describe(int index)
        {
            if (Specs.Length == 0) return "";
            if (index < 0 || index >= Specs.Length) index = 0;
            Spec s = Specs[index];
            return s.Name + "(" + s.Perf + "," + s.Eff + "," + s.Qual + ") " + s.Value + "₵";
        }
    }
}
