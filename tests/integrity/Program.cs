using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using DeepSpacePawn;

internal static class Entry
{
    private static int _pass;
    private static int _fail;

    private static readonly string[] ForbiddenWords =
    {
        "上秤", "压柜", "收执", "风头", "掌眼", "告辞", "收摊", "品质模组", "稀有度"
    };

    private static void Check(bool cond, string name, string detail = null)
    {
        if (cond)
        {
            _pass++;
        }
        else
        {
            _fail++;
            Console.WriteLine("FAIL " + name + (string.IsNullOrEmpty(detail) ? "" : " :: " + detail));
        }
    }

    private static bool HasUtf8Bom(string path)
    {
        byte[] b = File.ReadAllBytes(path);
        return b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF;
    }

    private static bool TryReadPngSize(string path, out int width, out int height)
    {
        width = 0;
        height = 0;
        if (!File.Exists(path)) return false;
        byte[] b = File.ReadAllBytes(path);
        if (b.Length < 24) return false;
        // PNG 魔数 89 50 4E 47 0D 0A 1A 0A + IHDR(16..23 大端宽高)
        if (b[0] != 0x89 || b[1] != 0x50 || b[2] != 0x4E || b[3] != 0x47) return false;
        width = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
        height = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
        return width > 0 && height > 0;
    }

    private static int Main(string[] args)
    {
        string projectDir = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();

        // 1. 角色注册表不变量
        Check(DspCharacters.AllIds.Length >= 3, "characters.count", "actual=" + DspCharacters.AllIds.Length);
        Check(DspCharacters.IsSelf("freya_story"), "characters.freya.isSelf");
        Check(!DspCharacters.IsSelf("freya_courier"), "characters.attendant.notSelf");
        Check(DspCharacters.IsAttendant("freya_courier"), "characters.attendant.isAttendant");
        Check(DspCharacters.IsAttendant("freya_arms_connoisseur"), "characters.connoisseur.isAttendant");
        Check(DspCharacters.IsOurs("shuangluoluo_buy") && DspCharacters.IsOurs("shuangluoluo_sell"), "characters.shuangluoluo.isOurs");
        Check(DspCharacters.IsOurs("siren_buy") && DspCharacters.IsOurs("siren_sell"), "characters.siren.isOurs");
        Check(!DspCharacters.IsOurs("vanilla_customer"), "characters.vanilla.notOurs");
        Check(DspCharacters.IsOursPhone(FreyaDef.PhoneNumber), "characters.phone.freya");
        Check(DspCharacters.IsOursPhone(ShuangluoluoDef.PhoneNumber), "characters.phone.shuangluoluo");
        Check(DspCharacters.IsOursPhone(SirenDef.PhoneNumber), "characters.phone.siren");
        Check(ShuangluoluoDef.PhoneNumber != FreyaDef.PhoneNumber && SirenDef.PhoneNumber != FreyaDef.PhoneNumber && ShuangluoluoDef.PhoneNumber != SirenDef.PhoneNumber, "characters.phone.distinct");
        Check(ShuangluoluoDef.MinAttractiveness >= 200, "characters.shuangluoluo.minAttractiveness");
        Check(!DspCharacters.IsOursPhone(7699L), "characters.phone.notArcade");
        Check(DspCharacters.IsOursService(FreyaDef.ServiceId), "characters.service.ours");
        Check(DspCharacters.IsPortraitKey(FreyaDef.SpriteKey), "characters.portrait.freya");
        Check(DspCharacters.TextureKeyFor(FreyaDef.SpriteKey) == FreyaDef.TextureKey, "characters.portrait.freyaTexMap");
        Check(DspCharacters.IsPortraitKey("siren_happy") && DspCharacters.TextureKeyFor("siren_happy") == "siren_happy", "characters.portrait.siren");
        Check(!string.IsNullOrWhiteSpace(FreyaDef.CardBody) && FreyaDef.CardBody.Contains(FreyaDef.PhoneNumber.ToString()), "characters.cardBody");

        Check(StarDef.CanGrantToken(3, true, false, false), "star.token.finalVisit");
        Check(!StarDef.CanGrantToken(3, false, false, false), "star.token.notDuringEarlierRegularVisits");
        Check(!StarDef.CanGrantToken(2, true, false, false), "star.token.notBeforeFinalVisit");
        Check(StarDef.CanGrantToken(4, false, false, false), "star.token.pendingRetryAfterFinalAct");
        Check(!StarDef.CanGrantToken(4, false, true, false), "star.token.noDuplicate");
        Check(!StarDef.CanGrantToken(4, false, false, true), "star.token.noGrantIfDisqualified");

        // 动态角色自注册扩展性实测（验证新角色无需改核心判断表即可被 IsOurs/IsPortraitKey/IsOursPhone/IsOursService 识别）
        DspCharacters.RegisterProfile(new DspCharacterProfile
        {
            Id = "test_guest",
            DisplayName = "测试访客",
            ShortName = "测试",
            StateKey = "__test_guest_state__",
            ClientIds = new[] { "test_guest_buy" },
            PhoneNumber = 9991L,
            ServiceId = "TEST_GUEST_SVC",
            PortraitTextures = DspCharacters.SameNamePortraits("test_guest_portrait"),
        });
        Check(DspCharacters.IsOurs("test_guest_buy"), "ext.dynamicProfile.isOurs");
        Check(DspCharacters.IsOursPhone(9991L), "ext.dynamicProfile.phone");
        Check(DspCharacters.IsOursService("TEST_GUEST_SVC"), "ext.dynamicProfile.service");
        Check(DspCharacters.IsPortraitKey("test_guest_portrait"), "ext.dynamicProfile.portrait");

        // 客户 ID 全局唯一性
        var seenClients = new HashSet<string>(StringComparer.Ordinal);
        foreach (string id in FreyaDef.SelfClientIds) Check(seenClients.Add(id), "clientId.unique." + id);
        foreach (string id in FreyaDef.AttendantClientIds) Check(seenClients.Add(id), "clientId.unique." + id);
        foreach (string id in ShuangluoluoDef.ClientIds) Check(seenClients.Add(id), "clientId.unique." + id);
        foreach (string id in SirenDef.ClientIds) Check(seenClients.Add(id), "clientId.unique." + id);

        // 2. manifest.xml 合法性与零能力
        string manifestPath = Path.Combine(projectDir, "manifest.xml");
        Check(File.Exists(manifestPath), "manifest.exists");
        if (File.Exists(manifestPath))
        {
            Check(!HasUtf8Bom(manifestPath), "manifest.noBom");
            XDocument doc = XDocument.Load(manifestPath);
            XElement root = doc.Root;
            Check(root != null && root.Name == "Manifest", "manifest.root");
            string modId = root?.Element("ID")?.Value?.Trim();
            Check(modId == FreyaDef.ModId, "manifest.idMatchesDef", "manifest=" + modId);
            string ver = root?.Element("ModVersion")?.Value?.Trim();
            Check(!string.IsNullOrEmpty(ver) && Regex.IsMatch(ver, @"^\d+\.\d+\.\d+"), "manifest.versionFormat", ver);
            XElement caps = root?.Element("Capabilities");
            Check(caps == null || !caps.HasElements, "manifest.zeroCapabilities");
            string desc = root?.Element("Description")?.Value ?? "";
            foreach (string w in ForbiddenWords)
                Check(!desc.Contains(w), "manifest.desc.noForbidden." + w);
        }

        // 3. Books/*.json 合法 JSON、无 BOM、无违禁词
        string booksDir = Path.Combine(projectDir, "Books");
        string[] expectedBooks = { "business_card.json", "zeus_briefing.json", "shuangluoluo_card.json", "siren_card.json" };
        foreach (string bf in expectedBooks)
        {
            string bp = Path.Combine(booksDir, bf);
            Check(File.Exists(bp), "books.exists." + bf);
            if (!File.Exists(bp)) continue;
            Check(!HasUtf8Bom(bp), "books.noBom." + bf);
            string json = File.ReadAllText(bp, Encoding.UTF8);
            bool validJson = true;
            try { using (JsonDocument.Parse(json)) { } }
            catch { validJson = false; }
            Check(validJson, "books.validJson." + bf);
            foreach (string w in ForbiddenWords)
                Check(!json.Contains(w), "books.noForbidden." + bf + "." + w);
        }

        // 4. 立绘纹理与 DspPortraitDeclaration 静态声明一致性
        string texDir = Path.Combine(projectDir, "Textures");
        string[] expectedPortraits =
        {
            "freya_portrait",
            "shuangluoluo_portrait", "shuangluoluo_happy", "shuangluoluo_sad", "shuangluoluo_afraid",
            "siren_portrait", "siren_happy", "siren_sad", "siren_afraid",
            "star_portrait", "star_happy", "star_sad", "star_afraid",
        };
        foreach (string key in expectedPortraits)
        {
            string png = Path.Combine(texDir, key + ".png");
            Check(File.Exists(png) && new FileInfo(png).Length > 1024, "texture.portrait." + key);
        }

        // 4a-wanted. 通缉犯画像表第 2 页底图 (666x930) 与斯塔通缉卡 (192x216)
        {
            string blankPng = Path.Combine(texDir, "wanted_page_blank.png");
            bool blankOk = TryReadPngSize(blankPng, out int bw, out int bh) && bw == 666 && bh == 930;
            Check(blankOk, "texture.wanted.blankPage666x930", blankOk ? null : "missing or size mismatch");

            string cardPng = Path.Combine(texDir, "wanted_card_star.png");
            bool cardOk = TryReadPngSize(cardPng, out int cw, out int ch) && cw == 192 && ch == 216;
            Check(cardOk, "texture.wanted.cardStar192x216", cardOk ? null : "missing or size mismatch");
        }

        // 4b. 访客名片底图 (720x420) 与专属道具图标 (16px 网格整数倍) 资产完整性
        string paperDir = Path.Combine(texDir, "Paper");
        string[] expectedCards =
        {
            "shuangluoluo_card_front", "shuangluoluo_card_back",
            "siren_card_front", "siren_card_back",
        };
        foreach (string key in expectedCards)
        {
            string png = Path.Combine(paperDir, key + ".png");
            bool ok = TryReadPngSize(png, out int w, out int h) && w == 720 && h == 420;
            Check(ok, "texture.paper." + key, ok ? null : "missing or not 720x420");
        }

        string itemsDir = Path.Combine(texDir, "Items");
        string[] expectedExclusiveIcons =
        {
            "shuangluoluo_business_card", "siren_business_card",
            "shuangluoluo_master_keycard",
            "shuangluoluo_crate_sec", "shuangluoluo_crate_sec_u",
            "shuangluoluo_crate_eng", "shuangluoluo_crate_eng_u",
            "shuangluoluo_crate_med", "shuangluoluo_crate_med_u",
            "shuangluoluo_crate_ser", "shuangluoluo_crate_ser_u",
            "siren_tidal_filter",
            "siren_chelation_tablet", "siren_chelation_tablet_box",
        };
        foreach (string key in expectedExclusiveIcons)
        {
            string png = Path.Combine(itemsDir, key + ".png");
            bool ok = TryReadPngSize(png, out int w, out int h) && w >= 16 && h >= 16 && (w % 16 == 0) && (h % 16 == 0);
            Check(ok, "texture.item.gridAligned." + key, ok ? null : "missing or not 16px grid-aligned");
        }

        // 4c. 伞萝萝 4 款清仓箱：密封态与开箱态贴图必须均为 48x32 (3x2 格) 且视觉显著区分（字节不同）
        string[] crateBaseKeys =
        {
            "shuangluoluo_crate_sec", "shuangluoluo_crate_eng",
            "shuangluoluo_crate_med", "shuangluoluo_crate_ser",
        };
        foreach (string ck in crateBaseKeys)
        {
            string sealedPng = Path.Combine(itemsDir, ck + ".png");
            string unlockedPng = Path.Combine(itemsDir, ck + "_u.png");
            bool szOk = TryReadPngSize(sealedPng, out int sw, out int sh) && sw == 48 && sh == 32
                        && TryReadPngSize(unlockedPng, out int uw, out int uh) && uw == 48 && uh == 32;
            Check(szOk, "texture.crate.size48x32." + ck);
            if (szOk)
            {
                byte[] sb = File.ReadAllBytes(sealedPng);
                byte[] ub = File.ReadAllBytes(unlockedPng);
                bool diff = sb.Length != ub.Length;
                if (!diff)
                {
                    for (int bi = 0; bi < sb.Length; bi++)
                    {
                        if (sb[bi] != ub[bi]) { diff = true; break; }
                    }
                }
                Check(diff, "texture.crate.unlockedDistinct." + ck);
            }
        }

        // 4d. 立绘口型/眨眼动画图集：每个 spec 的源图集和目标基准立绘必须存在，且所有 PatchRect 严格不越界
        var animSpecs = DspPortraitAnimAtlas.Specs;
        Check(animSpecs.Length == 13, "portraitAnim.specCount13", "count=" + animSpecs.Length);
        foreach (var spec in animSpecs)
        {
            string atlasPath = Path.Combine(texDir, spec.AtlasKey + ".png");
            bool atlasOk = TryReadPngSize(atlasPath, out int aw, out int ah);
            Check(atlasOk, "portraitAnim.atlasExists." + spec.SpriteKey, atlasOk ? null : "missing " + spec.AtlasKey + ".png");
            string baseTexKey = DspCharacters.TextureKeyFor(spec.SpriteKey);
            string basePath = Path.Combine(texDir, baseTexKey + ".png");
            bool baseOk = TryReadPngSize(basePath, out int bw, out int bh) && bw == spec.BaseW && bh == spec.BaseH;
            Check(baseOk, "portraitAnim.baseMatch." + spec.SpriteKey, baseOk ? null : "size mismatch vs " + baseTexKey);
            if (atlasOk && baseOk)
            {
                bool boundsOk = true;
                if (spec.Blink.Valid)
                {
                    var r = spec.Blink;
                    if (r.X < 0 || r.Y < 0 || r.X + r.W > aw || r.Y + r.H > ah) boundsOk = false;
                    if (spec.EyeDstX < 0 || spec.EyeDstY < 0 || spec.EyeDstX + r.W > bw || spec.EyeDstY + r.H > bh) boundsOk = false;
                }
                PatchRect[] mouths = { spec.M0, spec.M1, spec.M2, spec.M3 };
                int validMouths = 0;
                foreach (var mr in mouths)
                {
                    if (!mr.Valid) continue;
                    validMouths++;
                    if (mr.X < 0 || mr.Y < 0 || mr.X + mr.W > aw || mr.Y + mr.H > ah) boundsOk = false;
                    if (spec.MouthDstX < 0 || spec.MouthDstY < 0 || spec.MouthDstX + mr.W > bw || spec.MouthDstY + mr.H > bh) boundsOk = false;
                }
                Check(validMouths >= 3, "portraitAnim.mouthCount." + spec.SpriteKey, "mouths=" + validMouths);
                Check(boundsOk, "portraitAnim.rectBounds." + spec.SpriteKey);
            }
        }

        string declPath = Path.Combine(projectDir, "src", "DspPortraitDeclaration.cs");
        Check(File.Exists(declPath), "portraitDecl.exists");
        if (File.Exists(declPath))
        {
            string declText = File.ReadAllText(declPath, Encoding.UTF8);
            string[] expectedSpriteKeys =
            {
                FreyaDef.SpriteKey,
                "shuangluoluo_portrait", "shuangluoluo_happy", "shuangluoluo_sad", "shuangluoluo_afraid",
                "siren_portrait", "siren_happy", "siren_sad", "siren_afraid",
                "star_portrait", "star_happy", "star_sad", "star_afraid",
            };
            foreach (string sk in expectedSpriteKeys)
            {
                bool declared = declText.Contains("spriteName = \"" + sk + "\"");
                Check(declared, "portraitDecl.literal." + sk);
            }
        }

        // 5. 全源码对话/文案红线检查（剥离注释后仅扫中文字符串字面量，禁止出现古风当铺词与游戏化词）
        string srcDir = Path.Combine(projectDir, "src");
        var badWords = new List<string>();
        int patchTotal = 0, patchMissingTypes = 0;
        var blockComment = new Regex(@"/\*.*?\*/", RegexOptions.Singleline);
        var lineComment = new Regex(@"//[^\n]*");
        var strLit = new Regex("\"([^\"\\\\]|\\\\.)*\"");
        var patchRe = new Regex(@"\[HarmonyPatch\s*\(((?:[^()\[\]]|\([^()]*\)|\[[^\]]*\]){1,400}?)\)\s*\]", RegexOptions.Singleline);
        foreach (string cs in Directory.GetFiles(srcDir, "*.cs"))
        {
            string fname = Path.GetFileName(cs);
            string raw = File.ReadAllText(cs, Encoding.UTF8);
            string code = lineComment.Replace(blockComment.Replace(raw, ""), "");

            foreach (Match m in strLit.Matches(code))
            {
                string val = m.Value.Substring(1, m.Value.Length - 2);
                bool hasZh = false;
                for (int i = 0; i < val.Length; i++) if (val[i] >= 0x4E00 && val[i] <= 0x9FFF) { hasZh = true; break; }
                if (!hasZh) continue;
                foreach (string w in ForbiddenWords)
                    if (val.Contains(w)) badWords.Add(fname + ":" + w);
            }

            foreach (Match pm in patchRe.Matches(code))
            {
                patchTotal++;
                string body = pm.Groups[1].Value;
                if (!body.Contains("new Type")) patchMissingTypes++;
            }
        }
        Check(badWords.Count == 0, "src.noForbiddenWords", string.Join(" ", badWords.ToArray()));
        // 门槛只防「手滑把整批补丁删掉」，不锁死具体数量：
        // 1.0.1.5 起 17 个配件图层/占格补丁改走官方登记表（FreyaGunModPlacements），数量从 45 降到 28。
        Check(patchTotal >= 20, "src.harmonyPatchCount", "count=" + patchTotal);
        Check(patchMissingTypes == 0, "src.harmonyAllExplicitTypeArgs", "missing=" + patchMissingTypes);

        Console.WriteLine("PASS=" + _pass + " FAIL=" + _fail);
        return _fail == 0 ? 0 : 1;
    }
}
