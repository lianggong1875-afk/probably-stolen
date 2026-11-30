using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DeepSpacePawn
{
    /// <summary>
    /// 扩展原作通缉犯画像表（PaperUIManager._WantedPanel）为两页：
    ///   · 第 1 页：原版 9 位通缉犯（保持原生底图与 Grid 原封不动）。
    ///   · 第 2 页：9 格同规格空白网格（Textures/wanted_page_blank），按 SlotIndex(0..8) 挂载自定义通缉犯，
    ///     未注册的槽位留空以便后续新增角色。
    /// </summary>
    internal sealed class WantedBoardEntry
    {
        internal int SlotIndex;       // 0..8（第 2 页从左上角起按行排列，0 = 左上角）
        internal string PosterId;     // 对应 StoreClient.wantedPosterId / PlayerStore.wantedStatus key
        internal string Codename;     // 底部显示代号
        internal int Reward;          // 悬赏金
        internal string CardTextureKey; // Textures/ 下对应 192x216 卡片贴图名
    }

    internal static class DspWantedBoard
    {
        internal const int Page2Capacity = 9;
        private const string BlankPageTexKey = "wanted_page_blank";

        private static readonly List<WantedBoardEntry> _page2Entries = new List<WantedBoardEntry>();

        private static GameObject _boundPanel;
        private static Sprite _page1Sprite;
        private static Sprite _page2Sprite;
        private static readonly List<Sprite> _cardSprites = new List<Sprite>();
        private static Transform _page1Grid;
        private static Transform _page2Grid;
        private static GameObject _pagerRoot;
        private static Button _prevBtn;
        private static Button _nextBtn;
        private static TextMeshProUGUI _pageText;
        private static readonly List<WantedElement> _page2Elements = new List<WantedElement>();
        private static int _currentPage;

        internal static void RegisterEntry(WantedBoardEntry entry)
        {
            if (entry == null || string.IsNullOrEmpty(entry.PosterId)) return;
            if (entry.SlotIndex < 0 || entry.SlotIndex >= Page2Capacity) return;
            for (int i = 0; i < _page2Entries.Count; i++)
            {
                if (_page2Entries[i].PosterId == entry.PosterId || _page2Entries[i].SlotIndex == entry.SlotIndex)
                {
                    _page2Entries[i] = entry;
                    return;
                }
            }
            _page2Entries.Add(entry);
            DspLog.Info("wanted board entry registered: page2[" + entry.SlotIndex + "] "
                + entry.PosterId + " (" + entry.Codename + ", " + entry.Reward + ")");
        }

        internal static void ResetRuntime()
        {
            try
            {
                if (_boundPanel != null)
                {
                    Image bg = _boundPanel.GetComponent<Image>();
                    if (bg != null && _page1Sprite != null) bg.sprite = _page1Sprite;
                }
                if (_page1Grid != null) _page1Grid.gameObject.SetActive(true);
                if (_page2Grid != null) UnityEngine.Object.Destroy(_page2Grid.gameObject);
                if (_pagerRoot != null) UnityEngine.Object.Destroy(_pagerRoot);
            }
            catch (Exception e) { DspLog.Error("wanted board cleanup failed", e); }

            for (int i = 0; i < _cardSprites.Count; i++)
            {
                Sprite sp = _cardSprites[i];
                if (sp != null)
                {
                    Texture2D tx = sp.texture;
                    UnityEngine.Object.Destroy(sp);
                    if (tx != null) UnityEngine.Object.Destroy(tx);
                }
            }
            _cardSprites.Clear();
            if (_page2Sprite != null)
            {
                Texture2D tx = _page2Sprite.texture;
                UnityEngine.Object.Destroy(_page2Sprite);
                if (tx != null) UnityEngine.Object.Destroy(tx);
                _page2Sprite = null;
            }

            _page2Elements.Clear();
            _boundPanel = null;
            _page1Sprite = null;
            _page1Grid = null;
            _page2Grid = null;
            _pagerRoot = null;
            _prevBtn = null;
            _nextBtn = null;
            _pageText = null;
            _currentPage = 0;
        }

        internal static void EnsureInitializedAndShow(PaperUIManager ui)
        {
            if (ui == null || ui.wantedPanel == null) return;
            if (_page2Entries.Count == 0) return;

            GameObject panel = ui.wantedPanel;
            if (_boundPanel != panel || _page2Grid == null || _pagerRoot == null)
            {
                BuildBoard(panel);
            }
            ApplyPage(_currentPage);
        }

        internal static void SetPage(int pageIndex)
        {
            int clamped = pageIndex <= 0 ? 0 : 1;
            if (clamped != _currentPage)
            {
                try
                {
                    if (EmporiumAudioPlayer.Instance != null && EmporiumAudioPlayer.Instance.flip1 != null)
                        EmporiumAudioPlayer.Instance.flip1.Play();
                }
                catch (Exception e) { DspLog.Error("wanted board flip audio failed", e); }
            }
            ApplyPage(clamped);
        }

        private static void ApplyPage(int pageIndex)
        {
            if (_boundPanel == null || _page1Grid == null || _page2Grid == null) return;
            _currentPage = pageIndex <= 0 ? 0 : 1;

            Image bg = _boundPanel.GetComponent<Image>();
            if (bg != null)
            {
                if (_currentPage == 1 && _page2Sprite != null) bg.sprite = _page2Sprite;
                else if (_page1Sprite != null) bg.sprite = _page1Sprite;
            }

            _page1Grid.gameObject.SetActive(_currentPage == 0);
            _page2Grid.gameObject.SetActive(_currentPage == 1);

            if (_pageText != null) _pageText.text = (_currentPage + 1) + "/2";
            if (_prevBtn != null) _prevBtn.gameObject.SetActive(_currentPage > 0);
            if (_nextBtn != null) _nextBtn.gameObject.SetActive(_currentPage < 1);

            RefreshPage2Crosses();
        }

        internal static void RefreshPage2Crosses()
        {
            PlayerStore ps = DspHost.Store;
            for (int i = 0; i < _page2Elements.Count; i++)
            {
                WantedElement we = _page2Elements[i];
                if (we == null || we.cross == null) continue;
                bool caught = ps != null && ps.wantedStatus != null
                    && ps.wantedStatus.TryGetValue(we.identifier, out int st) && st == 1;
                we.cross.SetActive(caught);
            }
        }

        private static void BuildBoard(GameObject panel)
        {
            ResetRuntime();

            Transform grid1 = panel.transform.Find("Grid");
            if (grid1 == null || grid1.childCount == 0)
            {
                DspLog.Warn("wanted board: original Grid not found");
                return;
            }

            Image bg = panel.GetComponent<Image>();
            _boundPanel = panel;
            _page1Sprite = bg != null ? bg.sprite : null;
            _page1Grid = grid1;

            _page2Sprite = LoadUiSprite(BlankPageTexKey);
            if (_page2Sprite == null)
            {
                DspLog.Warn("wanted board: blank page sprite missing (" + BlankPageTexKey + ")");
            }

            // 1. 构建第 2 页 3x3 Grid（先设为 inactive 再克隆卡片，确保 Awake/OnEnable 不会先用旧 id 与旧本地化刷新）
            GameObject g2 = new GameObject("DspWantedPage2Grid", typeof(RectTransform), typeof(GridLayoutGroup));
            g2.SetActive(false);
            g2.transform.SetParent(panel.transform, false);
            g2.transform.SetSiblingIndex(grid1.GetSiblingIndex() + 1);

            RectTransform rt1 = grid1.GetComponent<RectTransform>();
            RectTransform rt2 = g2.GetComponent<RectTransform>();
            rt2.anchorMin = rt1.anchorMin;
            rt2.anchorMax = rt1.anchorMax;
            rt2.pivot = rt1.pivot;
            rt2.anchoredPosition = rt1.anchoredPosition;
            rt2.sizeDelta = rt1.sizeDelta;

            GridLayoutGroup glg1 = grid1.GetComponent<GridLayoutGroup>();
            GridLayoutGroup glg2 = g2.GetComponent<GridLayoutGroup>();
            glg2.cellSize = glg1.cellSize;
            glg2.spacing = glg1.spacing;
            glg2.startCorner = glg1.startCorner;
            glg2.startAxis = glg1.startAxis;
            glg2.childAlignment = glg1.childAlignment;
            glg2.constraint = glg1.constraint;
            glg2.constraintCount = glg1.constraintCount;

            _page2Grid = g2.transform;

            GameObject templateCard = grid1.GetChild(0).gameObject;
            WantedBoardEntry[] bySlot = new WantedBoardEntry[Page2Capacity];
            for (int i = 0; i < _page2Entries.Count; i++)
                bySlot[_page2Entries[i].SlotIndex] = _page2Entries[i];

            for (int slot = 0; slot < Page2Capacity; slot++)
            {
                WantedBoardEntry entry = bySlot[slot];
                if (entry == null)
                {
                    // 保留空白占位格子，后续往第 2 页任意空位加人不会错位
                    GameObject placeholder = new GameObject("WantedEmptySlot_" + slot, typeof(RectTransform));
                    placeholder.transform.SetParent(_page2Grid, false);
                    continue;
                }

                GameObject card = UnityEngine.Object.Instantiate(templateCard, _page2Grid, false);
                card.name = "WantedElement_" + entry.PosterId;

                WantedElement we = card.GetComponent<WantedElement>();
                if (we != null)
                {
                    we.identifier = entry.PosterId;
                    _page2Elements.Add(we);
                }

                // 卡片原生底图透明，叠加我们的 192x216 灰阶拍立得卡（精准对齐框线与右上角悬赏条）
                Image rootImg = card.GetComponent<Image>();
                if (rootImg != null) rootImg.color = new Color(1f, 1f, 1f, 0f);

                Sprite cardSp = LoadUiSprite(entry.CardTextureKey);
                if (cardSp != null)
                {
                    _cardSprites.Add(cardSp);
                    GameObject artGo = new GameObject("DspCardArt", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                    artGo.transform.SetParent(card.transform, false);
                    artGo.transform.SetAsFirstSibling();
                    RectTransform artRt = artGo.GetComponent<RectTransform>();
                    artRt.anchorMin = new Vector2(0f, 1f);
                    artRt.anchorMax = new Vector2(0f, 1f);
                    artRt.pivot = new Vector2(0f, 1f);
                    artRt.anchoredPosition = new Vector2(-1f, -11f);
                    artRt.sizeDelta = new Vector2(192f, 216f);
                    Image artImg = artGo.GetComponent<Image>();
                    artImg.sprite = cardSp;
                    artImg.color = Color.white;
                    artImg.raycastTarget = false;
                }

                Transform portait = card.transform.Find("Portait");
                if (portait != null) portait.gameObject.SetActive(false);

                SetCardLabel(card.transform.Find("Name"), entry.Codename);
                SetCardLabel(card.transform.Find("Reward"), entry.Reward + "<sprite name=\"c\" tint=1 >");
            }

            // 激活一瞬间让 WantedElement.Awake() 带着正确的 identifier 注册进 WantedUIManager，再交由 ApplyPage 控制显隐
            g2.SetActive(true);
            g2.SetActive(false);

            // 2. 构建底部翻页栏（复用 _MultiPage 翻页按钮与字体）
            BuildPager(panel);
            DspLog.Info("wanted board page 2 initialized (entries=" + _page2Entries.Count + ")");
        }

        private static void SetCardLabel(Transform tf, string text)
        {
            if (tf == null) return;
            // TMPLocalizer 依赖 LocalizeStringEvent（RequireComponent），必须先拆 TMPLocalizer 再拆 LocalizeStringEvent
            MonoBehaviour[] mbs = tf.GetComponents<MonoBehaviour>();
            for (int i = 0; i < mbs.Length; i++)
            {
                if (mbs[i] != null && mbs[i].GetType().Name == "TMPLocalizer")
                    UnityEngine.Object.DestroyImmediate(mbs[i]);
            }
            mbs = tf.GetComponents<MonoBehaviour>();
            for (int i = 0; i < mbs.Length; i++)
            {
                if (mbs[i] != null && mbs[i].GetType().Name == "LocalizeStringEvent")
                    UnityEngine.Object.DestroyImmediate(mbs[i]);
            }

            TextMeshProUGUI tmp = tf.GetComponent<TextMeshProUGUI>();
            if (tmp != null) tmp.text = text;
        }

        private static void BuildPager(GameObject panel)
        {
            GameObject root = new GameObject("DspWantedPager", typeof(RectTransform));
            root.transform.SetParent(panel.transform, false);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(0.5f, 0f);
            rootRt.anchorMax = new Vector2(0.5f, 0f);
            rootRt.pivot = new Vector2(0.5f, 0.5f);
            rootRt.anchoredPosition = new Vector2(0f, 65f);
            rootRt.sizeDelta = new Vector2(200f, 44f);
            _pagerRoot = root;

            MultiPageUIManager mp = MultiPageUIManager.Instance;
            if (mp != null && mp.buttonLeft != null && mp.buttonRight != null && mp.pageNumberText != null)
            {
                GameObject left = ClonePagerButton(mp.buttonLeft, root.transform, "DspWantedPrev", new Vector2(-58f, 0f));
                GameObject right = ClonePagerButton(mp.buttonRight, root.transform, "DspWantedNext", new Vector2(58f, 0f));
                _prevBtn = left.GetComponent<Button>();
                _nextBtn = right.GetComponent<Button>();

                GameObject pg = UnityEngine.Object.Instantiate(mp.pageNumberText.gameObject, root.transform, false);
                pg.name = "DspWantedPageText";
                RectTransform pgRt = pg.GetComponent<RectTransform>();
                pgRt.anchorMin = new Vector2(0.5f, 0.5f);
                pgRt.anchorMax = new Vector2(0.5f, 0.5f);
                pgRt.pivot = new Vector2(0.5f, 0.5f);
                pgRt.anchoredPosition = Vector2.zero;
                pgRt.sizeDelta = new Vector2(84f, 40f);
                _pageText = pg.GetComponent<TextMeshProUGUI>();
                if (_pageText != null)
                {
                    _pageText.alignment = TextAlignmentOptions.Center;
                    _pageText.text = "1/2";
                }
            }
            else
            {
                // 兜底纯文本按钮（复用 Title 字体）
                TextMeshProUGUI titleTmp = panel.transform.Find("Title")?.GetComponent<TextMeshProUGUI>();
                TMP_FontAsset font = titleTmp != null ? titleTmp.font : null;
                _prevBtn = CreateFallbackButton(root.transform, "DspWantedPrev", "<", new Vector2(-58f, 0f), font);
                _nextBtn = CreateFallbackButton(root.transform, "DspWantedNext", ">", new Vector2(58f, 0f), font);

                GameObject pg = new GameObject("DspWantedPageText", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
                pg.transform.SetParent(root.transform, false);
                RectTransform pgRt = pg.GetComponent<RectTransform>();
                pgRt.anchoredPosition = Vector2.zero;
                pgRt.sizeDelta = new Vector2(84f, 40f);
                _pageText = pg.GetComponent<TextMeshProUGUI>();
                if (font != null) _pageText.font = font;
                _pageText.fontSize = 24f;
                _pageText.color = new Color(0.22f, 0.21f, 0.25f, 1f);
                _pageText.alignment = TextAlignmentOptions.Center;
                _pageText.text = "1/2";
            }

            if (_prevBtn != null) _prevBtn.onClick.AddListener(() => SetPage(0));
            if (_nextBtn != null) _nextBtn.onClick.AddListener(() => SetPage(1));
        }

        private static GameObject ClonePagerButton(GameObject src, Transform parent, string name, Vector2 pos)
        {
            GameObject go = UnityEngine.Object.Instantiate(src, parent, false);
            go.name = name;
            go.SetActive(true);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            Button btn = go.GetComponent<Button>();
            if (btn != null) btn.onClick = new Button.ButtonClickedEvent();
            return go;
        }

        private static Button CreateFallbackButton(Transform parent, string name, string label, Vector2 pos, TMP_FontAsset font)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(36f, 36f);
            Image img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            GameObject lbl = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            lbl.transform.SetParent(go.transform, false);
            RectTransform lrt = lbl.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.sizeDelta = Vector2.zero;
            TextMeshProUGUI tmp = lbl.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = 26f;
            tmp.color = new Color(0.22f, 0.21f, 0.25f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.text = label;
            return go.GetComponent<Button>();
        }

        private static Sprite LoadUiSprite(string textureKey)
        {
            if (string.IsNullOrEmpty(textureKey)) return null;
            LoadedMod mod = DspHost.FindOwnMod();
            if (mod == null || mod.Textures == null) return null;
            Texture2D tex;
            if (!mod.Textures.TryGetValue(textureKey, out tex) || tex == null) return null;

            Texture2D clean = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            clean.name = textureKey + "_ui";
            clean.SetPixels32(tex.GetPixels32(0));
            clean.filterMode = FilterMode.Point;
            clean.wrapMode = TextureWrapMode.Clamp;
            clean.Apply(false, false);

            Sprite sp = Sprite.Create(
                clean,
                new Rect(0f, 0f, clean.width, clean.height),
                new Vector2(0.5f, 0.5f),
                100f);
            sp.name = textureKey;
            return sp;
        }
    }

    [HarmonyPriority(Priority.Normal)]
    [HarmonyAfter("mod.deepspace_arcade")]
    [HarmonyPatch(typeof(PaperUIManager), "OpenWantedPaper", new Type[0])]
    internal static class DspWantedPaperOpenPatch
    {
        private static void Postfix(PaperUIManager __instance)
        {
            try { DspWantedBoard.EnsureInitializedAndShow(__instance); }
            catch (Exception e) { DspLog.Error("wanted paper open patch failed", e); }
        }
    }
}
