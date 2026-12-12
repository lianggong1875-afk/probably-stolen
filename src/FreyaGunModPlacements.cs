using System;

namespace DeepSpacePawn
{
    /// <summary>
    /// 裁决系枪械的「配件图层 + 占格」改走 1.0.1.5 的官方登记接口 ModHelper.AddGunModPlacement。
    ///
    /// 原版 GunModPlacements.Bind 会把每个配件物品「挂到枪上」的两个回调各包一层：
    /// 命中登记表就用登记数据（精灵 + 占格）顶掉写死的 Set*Mod / Set*Shape，没命中才回落到原版代码。
    /// 于是原先 11 个图层补丁 + 6 个占格补丁合并成下面这张表 —— 不打补丁，原版改装编辑器里也看得见、改得动。
    ///
    /// 仍保留补丁的两处，是官方接口表达不了的：
    ///   · 枪托 / 短枪托：要 priority = -1 把精灵压在枪身后面，而 GunModPlacement 没有 priority 字段；
    ///   · 拆解返还零件、展示柜引流、配件白名单：没有对应的登记接口。
    ///
    /// 登记时机：占格里「宽高取配件自己的 modifiedShape」那几项，要等物品目录建好才读得到，
    /// 所以走 OnGameLoadedNormal，而不是 Init。
    /// </summary>
    internal static class FreyaGunModPlacements
    {
        private const string AtlasMod = "Items/items_mod";
        private const string AtlasMod2 = "Items/items_mod2";

        private sealed class Row
        {
            internal string Mod;          // 原版配件 identifier
            internal string Atlas;
            internal string Sprite;
            internal int X;               // 精灵偏移（像素）
            internal int Y;
            internal int CellsX;          // 占格原点（对应原版 Set*Shape 里的 SetTransform）
            internal int CellsY;
            internal bool ShapeFromItem;  // true：宽高取配件自己的 modifiedShape
            internal int CellsW;          // ShapeFromItem 为 false 时的常数宽高；0 = 这个配件不改枪的格子
            internal int CellsH;
        }

        private static readonly Row[] Rows =
        {
            // 顶导轨瞄具：只叠图层，不改占格
            new Row { Mod = "rds",           Atlas = AtlasMod2, Sprite = "rds_view",         X = 24, Y = 6  },
            new Row { Mod = "rds_makeshift", Atlas = AtlasMod2, Sprite = "makeshift_rds_view", X = 24, Y = 14 },

            // 枪口配件：向枪口方向扩格子，宽高跟配件自己的形状走
            new Row { Mod = "silencer",           Atlas = AtlasMod, Sprite = "silencer_view",    X = 63, Y = -5, CellsX = 4, CellsY = 0, ShapeFromItem = true },
            new Row { Mod = "silencer2",          Atlas = AtlasMod, Sprite = "silencer2_view",   X = 63, Y = -5, CellsX = 4, CellsY = 0, ShapeFromItem = true },
            new Row { Mod = "silencer_makeshift", Atlas = AtlasMod, Sprite = "bottle_view",      X = 63, Y = -4, CellsX = 4, CellsY = 0, ShapeFromItem = true },
            new Row { Mod = "compensator",        Atlas = AtlasMod, Sprite = "compensator_view", X = 63, Y = -6, CellsX = 4, CellsY = 0, ShapeFromItem = true },
            new Row { Mod = "barrel",             Atlas = AtlasMod, Sprite = "barrel_view",      X = 63, Y = -5, CellsX = 4, CellsY = 0, ShapeFromItem = true },

            // 下导轨：只叠图层
            new Row { Mod = "laser",     Atlas = AtlasMod, Sprite = "laser_view",     X = 42, Y = -21 },
            new Row { Mod = "laser2",    Atlas = AtlasMod, Sprite = "laser2_view",    X = 42, Y = -21 },
            new Row { Mod = "laser_toy", Atlas = AtlasMod, Sprite = "laser_toy_view", X = 36, Y = -17 },

            // 垂直前握把：固定 2×2 占格
            new Row { Mod = "grip", Atlas = AtlasMod, Sprite = "grip_view", X = 36, Y = -18, CellsX = 2, CellsY = 1, CellsW = 2, CellsH = 2 }
        };

        private static bool _registered;

        internal static void Register()
        {
            if (_registered) return;
            _registered = true;

            string[] guns = { FreyaWeapons.IdVerdict, FreyaWeapons.IdReplica };
            int count = 0;
            int skipped = 0;
            for (int g = 0; g < guns.Length; g++)
            {
                for (int i = 0; i < Rows.Length; i++)
                {
                    Row row = Rows[i];
                    int w = row.CellsW, h = row.CellsH;
                    if (row.ShapeFromItem)
                    {
                        GameItem proto = ModPrototype(row.Mod);
                        if (proto == null || proto.modifiedShape == null)
                        {
                            // 拿不到原配件的形状就别登记：登记了却没有占格，会把枪的格子整个吞掉。
                            DspLog.Warn("gun mod placement skipped, shape of '" + row.Mod + "' is unknown");
                            skipped++;
                            continue;
                        }
                        w = proto.modifiedShape.width;
                        h = proto.modifiedShape.height;
                    }
                    ModHelper.AddGunModPlacement(
                        DspCore.ModId, guns[g], row.Mod, row.Atlas + ":" + row.Sprite,
                        row.X, row.Y, 0, 0, false, w, h, row.CellsX, row.CellsY);
                    count++;
                }
            }
            DspLog.Info("gun mod placements registered: " + count + " row(s)");

            // 有行没登记上就别锁死：下一次读档/读新档会重来一遍（物品目录可能这一轮还没建齐）。
            if (skipped > 0) _registered = false;
        }

        internal static void Unregister()
        {
            if (!_registered) return;
            _registered = false;
            try { ModHelper.RemoveGunModPlacements(DspCore.ModId); }
            catch (Exception e) { DspLog.Error("gun mod placements unregister failed", e); }
        }

        /// <summary>取一个原版配件物品（只为读它的 modifiedShape，读完即丢，不放进任何背包）。</summary>
        private static GameItem ModPrototype(string modId)
        {
            if (string.IsNullOrEmpty(modId) || !DirectoryMaster.Has<GameItem>(modId)) return null;
            return DirectoryMaster.Item(modId, false);
        }
    }
}
