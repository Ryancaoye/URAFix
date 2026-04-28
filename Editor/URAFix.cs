// ============================================================
//  URAFix.cs  —  Unity Rig Animation Fixer  (Banana UI Style)
//  放置路径: Assets/Editor/URAFix.cs
//  菜单入口: Tools/URVX/URAFix
// ============================================================

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

public class URAFix : EditorWindow
{
    // ══════════════════════════════════════════════════════
    //  主题颜色
    // ══════════════════════════════════════════════════════
    private static readonly Color BG_Base       = new Color(0.137f, 0.137f, 0.137f, 1f);  // #232323
    private static readonly Color BG_Card       = new Color(0.165f, 0.165f, 0.165f, 1f);  // #2A2A2A
    private static readonly Color BG_CardHeader = new Color(0.184f, 0.184f, 0.184f, 1f);  // #2F2F2F
    private static readonly Color BG_Row        = new Color(0.165f, 0.165f, 0.165f, 1f);  // #2A2A2A
    private static readonly Color BG_HLine      = new Color(0.204f, 0.204f, 0.204f, 0.5f); // #343434

    private static readonly Color TX_Title  = new Color(0.92f, 0.92f, 0.92f, 1f);
    private static readonly Color TX_Sub    = new Color(0.65f, 0.65f, 0.72f, 1f);
    private static readonly Color TX_Muted  = new Color(0.45f, 0.45f, 0.52f, 1f);

    private static readonly Color C_Green  = new Color(0.290f, 1.0f, 0.827f, 1f);  // #4AFFD3
    private static readonly Color C_Orange = new Color(1.00f, 0.65f, 0.10f, 1f);
    private static readonly Color C_Red    = new Color(0.95f, 0.35f, 0.35f, 1f);
    private static readonly Color C_Gray   = new Color(0.55f, 0.55f, 0.65f, 1f);
    private static readonly Color C_Cyan   = new Color(0.35f, 0.80f, 1.00f, 1f);

    private const string ICON_ARROW  = "→";
    private const string ICON_FOLD   = "▼";
    private const string ICON_UNFOLD = "▶";
    private const string ICON_WRENCH = "✕";
    private const string ICON_PEN    = "…";
    private const string ICON_SCAN   = "↺";

    // ══════════════════════════════════════════════════════
    //  1×1 背景纹理（彻底替代 EditorGUI.DrawRect）
    // ══════════════════════════════════════════════════════
    private Texture2D _texBase;
    private Texture2D _texCard;
    private Texture2D _texCardHdr;
    private Texture2D _texRow;
    private Texture2D _texHLine;

    // 圆角按钮纹理
    private Texture2D _texBtnNormal, _texBtnHover, _texBtnActive;
    private Texture2D _texBtnPriNormal, _texBtnPriHover, _texBtnPriActive;
    private Texture2D _texMiniBtnNormal, _texMiniBtnHover, _texMiniBtnActive;
    private Texture2D _texMiniBtnSelN, _texMiniBtnSelH, _texMiniBtnSelA;  // 选中态渐变
    private Texture2D _texMiniBtnDangerN, _texMiniBtnDangerH, _texMiniBtnDangerA;  // 红色删除态
    // 圆角卡片/行纹理
    private Texture2D _texCardRounded;
    private Texture2D _texCardHdrRounded;
    private Texture2D _texRowRounded;
    private Texture2D _texGroupHdr;
    private Texture2D _texMenuItemHover;  // 设置菜单项悬浮高亮底板
    private Texture2D _texSegHighlight;   // 路径段高亮底色（半透明绿）

    // 功能图标
    private Texture2D _iconRenamed;
    private Texture2D _iconMoved;
    private Texture2D _iconDeleted;
    private Texture2D _iconCompMissing;
    private Texture2D _iconScan;
    private Texture2D _iconScanning;       // fallback 静态图标
    private Texture2D _scanSpriteSheet;    // 扫描中雪碧图（8×4，32帧，每帧64×64）
    private const int SCAN_SPRITE_COLS  = 8;
    private const int SCAN_SPRITE_ROWS  = 4;
    private const int SCAN_SPRITE_TOTAL = 32;
    private Texture2D _iconApply;
    private Texture2D _iconLogo;
    private Texture2D _iconSetting;

    private static Texture2D MakeTex(Color c)
    {
        var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    /// <summary>从 Icons 文件夹加载 PNG 图标</summary>
    private static Texture2D LoadIcon(string fileName)
    {
        // 方式1：通过脚本 GUID 定位（最可靠）
        string[] guids = AssetDatabase.FindAssets("t:MonoScript URAFix");
        foreach (var g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (!p.EndsWith("URAFix.cs")) continue;
            string dir = System.IO.Path.GetDirectoryName(p).Replace("\\", "/");
            string iconPath = dir + "/Icons/" + fileName;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            if (tex != null) return tex;
        }
        // 方式2：直接尝试常见路径
        string[] candidates = {
            "Assets/Editor/Icons/" + fileName,
            "Assets/Editor/URAFix/Icons/" + fileName,
        };
        foreach (var path in candidates)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;
        }
        return null;
    }

    /// <summary>生成圆角矩形纹理（带抗锯齿）</summary>
    private static Texture2D MakeRoundedTex(int w, int h, int radius, Color fill)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        var clear = new Color(0, 0, 0, 0);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float dist = CornerDist(x, y, w, h, radius);
                if (dist < 0) { t.SetPixel(x, y, fill); continue; }
                if (dist > radius + 1f) { t.SetPixel(x, y, clear); continue; }
                // 抗锯齿：边缘 1px 渐变
                float aa = Mathf.Clamp01(radius + 0.5f - dist);
                t.SetPixel(x, y, new Color(fill.r, fill.g, fill.b, fill.a * aa));
            }
        }
        t.Apply();
        return t;
    }

    /// <summary>计算像素到最近圆角中心的距离，非圆角区域返回 -1</summary>
    private static float CornerDist(int x, int y, int w, int h, int r)
    {
        if (x < r && y < r)
            return Vector2.Distance(new Vector2(x, y), new Vector2(r, r));
        if (x >= w - r && y < r)
            return Vector2.Distance(new Vector2(x, y), new Vector2(w - r - 1, r));
        if (x < r && y >= h - r)
            return Vector2.Distance(new Vector2(x, y), new Vector2(r, h - r - 1));
        if (x >= w - r && y >= h - r)
            return Vector2.Distance(new Vector2(x, y), new Vector2(w - r - 1, h - r - 1));
        return -1f;
    }

    /// <summary>生成圆角矩形渐变纹理（左→右渐变，带抗锯齿）</summary>
    private static Texture2D MakeRoundedGradientTex(int w, int h, int radius, Color left, Color right)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        var clear = new Color(0, 0, 0, 0);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Color fill = Color.Lerp(left, right, (float)x / (w - 1));
                float dist = CornerDist(x, y, w, h, radius);
                if (dist < 0) { t.SetPixel(x, y, fill); continue; }
                if (dist > radius + 1f) { t.SetPixel(x, y, clear); continue; }
                float aa = Mathf.Clamp01(radius + 0.5f - dist);
                t.SetPixel(x, y, new Color(fill.r, fill.g, fill.b, fill.a * aa));
            }
        }
        t.Apply();
        return t;
    }

    private void EnsureTextures()
    {
        if (_texBase != null) return;
        _texBase    = MakeTex(BG_Base);
        _texCard    = MakeTex(BG_Card);
        _texCardHdr = MakeTex(BG_CardHeader);
        _texRow     = MakeTex(BG_Row);
        _texHLine   = MakeTex(BG_HLine);

        // 圆角按钮纹理（32×32, radius=6, 九宫格拉伸）
        const int sz = 32, r = 6;
        _texBtnNormal    = MakeRoundedTex(sz, sz, r, new Color(0.247f, 0.247f, 0.247f, 1f));  // #3F3F3F
        _texBtnHover     = MakeRoundedTex(sz, sz, r, new Color(0.30f, 0.30f, 0.30f, 1f));   // #4D4D4D
        _texBtnActive    = MakeRoundedTex(sz, sz, r, new Color(0.20f, 0.20f, 0.20f, 1f));   // #333333
        // Primary 按钮：蓝→绿渐变 #0071FD → #5DEDB0
        _texBtnPriNormal = MakeRoundedGradientTex(128, 32, r,
            new Color(0f, 0.443f, 0.992f, 1f), new Color(0.365f, 0.929f, 0.690f, 1f));
        _texBtnPriHover  = MakeRoundedGradientTex(128, 32, r,
            new Color(0.1f, 0.52f, 1f, 1f), new Color(0.45f, 0.96f, 0.76f, 1f));
        _texBtnPriActive = MakeRoundedGradientTex(128, 32, r,
            new Color(0f, 0.35f, 0.82f, 1f), new Color(0.28f, 0.80f, 0.58f, 1f));
        // mini 圆角按钮（20×20, radius=4）
        const int msz = 20, mr = 4;
        _texMiniBtnNormal = MakeRoundedTex(msz, msz, mr, new Color(0.247f, 0.247f, 0.247f, 1f));
        _texMiniBtnHover  = MakeRoundedTex(msz, msz, mr, new Color(0.30f, 0.30f, 0.30f, 1f));
        _texMiniBtnActive = MakeRoundedTex(msz, msz, mr, new Color(0.20f, 0.20f, 0.20f, 1f));
        // mini 选中态渐变（同 APPLY 配色，缩小尺寸）
        _texMiniBtnSelN = MakeRoundedGradientTex(msz, msz, mr,
            new Color(0f, 0.443f, 0.992f, 1f), new Color(0.365f, 0.929f, 0.690f, 1f));
        _texMiniBtnSelH = MakeRoundedGradientTex(msz, msz, mr,
            new Color(0.1f, 0.52f, 1f, 1f), new Color(0.45f, 0.96f, 0.76f, 1f));
        _texMiniBtnSelA = MakeRoundedGradientTex(msz, msz, mr,
            new Color(0f, 0.35f, 0.82f, 1f), new Color(0.28f, 0.80f, 0.58f, 1f));
        // 红色 mini 按钮（删除用）
        _texMiniBtnDangerN = MakeRoundedTex(msz, msz, mr, new Color(0.75f, 0.15f, 0.15f, 1f));  // #BF2626
        _texMiniBtnDangerH = MakeRoundedTex(msz, msz, mr, new Color(0.85f, 0.20f, 0.20f, 1f));  // #D93333
        _texMiniBtnDangerA = MakeRoundedTex(msz, msz, mr, new Color(0.60f, 0.10f, 0.10f, 1f));  // #991A1A
        // 圆角卡片/行背景
        _texCardRounded    = MakeRoundedTex(40, 40, 8, BG_Card);
        _texCardHdrRounded = MakeRoundedTex(40, 40, 8, BG_CardHeader);
        _texRowRounded     = MakeRoundedTex(40, 40, 6, BG_Row);
        _texGroupHdr       = MakeRoundedTex(40, 40, 6, new Color(0.204f, 0.204f, 0.204f, 1f));  // #343434
        _texMenuItemHover  = MakeRoundedTex(40, 40, 8, new Color(0.271f, 0.271f, 0.271f, 1f));  // #454545 — 菜单项悬浮高亮
        _texSegHighlight   = MakeRoundedTex(20, 16, 3, new Color(0.29f, 1.0f, 0.83f, 0.15f));  // C_Green 15% 半透明
    }

    /// <summary>加载功能图标（独立于纹理初始化，支持热重载）</summary>
    private void EnsureIcons()
    {
        if (_iconRenamed != null && _iconCompMissing != null) return;
        _iconRenamed    = LoadIcon("名称更新.png");
        _iconMoved      = LoadIcon("层级变化.png");
        _iconDeleted    = LoadIcon("已删除.png");
        _iconCompMissing = LoadIcon("组件缺失.png");
        _iconScan       = LoadIcon("扫描动画路径.png");
        _iconScanning   = LoadIcon("扫描中.png");
        _iconApply      = LoadIcon("应用修复.png");
        _iconLogo       = LoadIcon("LOGO.png");
        _iconSetting    = LoadIcon("Setting.png");

        // 加载扫描动画雪碧图
        if (_scanSpriteSheet == null)
        {
            _scanSpriteSheet = LoadIcon("扫描中_雪碧.png");
            if (_scanSpriteSheet != null)
                UnityEngine.Debug.Log("[URAFix] 雪碧图加载成功: " + _scanSpriteSheet.width + "x" + _scanSpriteSheet.height);
            else
                UnityEngine.Debug.LogWarning("[URAFix] 雪碧图加载失败! 请确认 Icons/扫描中_雪碧.png 存在");
        }
    }

    private void OnDisable()
    {
        // 清理异步扫描回调
        EditorApplication.update -= ScanAnimRepaint;

        DestroyImmediate(_texBase);
        DestroyImmediate(_texCard);
        DestroyImmediate(_texCardHdr);
        DestroyImmediate(_texRow);
        DestroyImmediate(_texHLine);
        DestroyImmediate(_texBtnNormal);  DestroyImmediate(_texBtnHover);  DestroyImmediate(_texBtnActive);
        DestroyImmediate(_texBtnPriNormal); DestroyImmediate(_texBtnPriHover); DestroyImmediate(_texBtnPriActive);
        DestroyImmediate(_texMiniBtnNormal); DestroyImmediate(_texMiniBtnHover); DestroyImmediate(_texMiniBtnActive);
        DestroyImmediate(_texMiniBtnSelN); DestroyImmediate(_texMiniBtnSelH); DestroyImmediate(_texMiniBtnSelA);
        DestroyImmediate(_texMiniBtnDangerN); DestroyImmediate(_texMiniBtnDangerH); DestroyImmediate(_texMiniBtnDangerA);
        DestroyImmediate(_texCardRounded); DestroyImmediate(_texCardHdrRounded);
        DestroyImmediate(_texRowRounded); DestroyImmediate(_texGroupHdr); DestroyImmediate(_texMenuItemHover);
        _texBase = _texCard = _texCardHdr = _texRow = _texHLine = null;
        _texBtnNormal = _texBtnHover = _texBtnActive = null;
        _texBtnPriNormal = _texBtnPriHover = _texBtnPriActive = null;
        _texMiniBtnNormal = _texMiniBtnHover = _texMiniBtnActive = null;
        _texCardRounded = _texCardHdrRounded = _texRowRounded = _texGroupHdr = _texMenuItemHover = null;
        _stylesInit = false;
    }

    // ══════════════════════════════════════════════════════
    //  GUIStyles（依赖纹理，必须在 EnsureTextures 后初始化）
    // ══════════════════════════════════════════════════════
    private GUIStyle _styleBg;
    private GUIStyle _styleCardBg;
    private GUIStyle _styleCardHdrBg;
    private GUIStyle _styleRowBg;
    private GUIStyle _styleHLine;

    private GUIStyle _styleTitleBar;
    private GUIStyle _styleStatNum;
    private GUIStyle _styleStatLabel;
    private GUIStyle _styleClipName;
    private GUIStyle _styleClipBadge;
    private GUIStyle _styleOldPath;
    private GUIStyle _styleNewPath;
    private GUIStyle _stylePathOrange;
    private GUIStyle _stylePathRed;
    private GUIStyle _styleBtn;
    private GUIStyle _styleBtnPrimary;
    private GUIStyle _styleMiniBtn;
    private GUIStyle _styleMiniBtnSel;  // 选中态渐变 mini 按钮
    private GUIStyle _styleMiniBtnDanger;  // 红色删除 mini 按钮
    private GUIStyle _styleStatusBar;
    private GUIStyle _styleCardRounded;
    private GUIStyle _styleCardHdrRounded;
    private GUIStyle _styleRowRounded;
    private GUIStyle _styleGroupHdr;
    private GUIStyle _styleSubTitle;
    private GUIStyle _styleVersionLabel;
    // 设置菜单
    private bool _showSettingsMenu = false;
    private int  _settingsLang = 0; // 0=中文, 1=English

    /// <summary>本地化文字</summary>
    private string L(string zh, string en) => _settingsLang == 0 ? zh : en;
    private GUIStyle _styleMenuTitle;
    private GUIStyle _styleMenuItem;
    private GUIStyle _styleMenuSub;
    private GUIStyle _styleMenuIcon;
    private GUIStyle _styleMenuItemHover;  // 菜单项悬浮底板样式
    // 自定义即时 tooltip
    private string _instantTooltip;
    private Vector2 _instantTooltipPos;
    private GUIStyle _styleTooltip;
    private bool     _stylesInit = false;

    private void EnsureStyles()
    {
        EnsureTextures();
        EnsureIcons();
        if (_stylesInit) return;
        _stylesInit = true;

        _styleBg = new GUIStyle
        {
            normal  = { background = _texBase },
            border  = new RectOffset(0, 0, 0, 0),
        };
        _styleCardBg = new GUIStyle
        {
            normal  = { background = _texCard },
            border  = new RectOffset(0, 0, 0, 0),
            margin  = new RectOffset(4, 4, 0, 0),
            padding = new RectOffset(0, 0, 0, 0),
        };
        _styleCardHdrBg = new GUIStyle
        {
            normal  = { background = _texCardHdr },
            border  = new RectOffset(0, 0, 0, 0),
            padding = new RectOffset(0, 0, 0, 0),
        };
        _styleRowBg = new GUIStyle
        {
            normal  = { background = _texRow },
            border  = new RectOffset(0, 0, 0, 0),
            margin  = new RectOffset(4, 4, 1, 1),
            padding = new RectOffset(0, 0, 0, 0),
        };
        _styleHLine = new GUIStyle
        {
            normal  = { background = _texHLine },
            border  = new RectOffset(0, 0, 0, 0),
            padding = new RectOffset(0, 0, 0, 0),
        };

        _styleTitleBar = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize  = 14,
            normal    = { textColor = TX_Title },
            alignment = TextAnchor.MiddleLeft,
            clipping  = TextClipping.Clip,
        };
        _styleStatNum = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize  = 17,
            alignment = TextAnchor.MiddleCenter,
            clipping  = TextClipping.Clip,
        };
        _styleStatLabel = new GUIStyle(EditorStyles.miniLabel)
        {
            alignment = TextAnchor.MiddleCenter,
            normal    = { textColor = TX_Sub },
            fontSize  = 10,
            clipping  = TextClipping.Clip,
        };
        _styleClipName = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize  = 12,
            normal    = { textColor = TX_Title },
            alignment = TextAnchor.MiddleLeft,
            clipping  = TextClipping.Clip,
        };
        _styleClipBadge = new GUIStyle(EditorStyles.miniLabel)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize  = 11,
        };
        _styleOldPath = new GUIStyle(EditorStyles.miniLabel)
        {
            normal   = { textColor = TX_Sub },
            fontSize = 11,
            wordWrap = false,
            clipping = TextClipping.Clip,
        };
        _styleNewPath = new GUIStyle(EditorStyles.miniLabel)
        {
            normal   = { textColor = C_Green },
            fontSize = 11,
            wordWrap = false,
            clipping = TextClipping.Clip,
        };
        _stylePathOrange = new GUIStyle(EditorStyles.miniLabel)
        {
            normal   = { textColor = C_Orange },
            fontSize = 11,
            wordWrap = false,
            clipping = TextClipping.Clip,
        };
        _stylePathRed = new GUIStyle(EditorStyles.miniLabel)
        {
            normal   = { textColor = C_Red },
            fontSize = 11,
            wordWrap = false,
            clipping = TextClipping.Clip,
        };
        var btnBorder = new RectOffset(7, 7, 7, 7);  // 九宫格切片，保护圆角区域
        _styleBtn = new GUIStyle
        {
            fontSize  = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal    = { background = _texBtnNormal,  textColor = TX_Title },
            hover     = { background = _texBtnHover,   textColor = TX_Title },
            active    = { background = _texBtnActive,  textColor = TX_Title },
            focused   = { background = _texBtnHover,   textColor = TX_Title },
            border    = btnBorder,
            padding   = new RectOffset(8, 8, 4, 4),
            margin    = new RectOffset(2, 2, 2, 2),
        };
        _styleBtnPrimary = new GUIStyle
        {
            fontSize  = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal    = { background = _texBtnPriNormal, textColor = Color.white },
            hover     = { background = _texBtnPriHover,  textColor = Color.white },
            active    = { background = _texBtnPriActive, textColor = Color.white },
            focused   = { background = _texBtnPriHover,  textColor = Color.white },
            border    = btnBorder,
            padding   = new RectOffset(8, 8, 4, 4),
            margin    = new RectOffset(2, 2, 2, 2),
        };
        var miniBtnBorder = new RectOffset(5, 5, 5, 5);
        _styleMiniBtn = new GUIStyle
        {
            fontSize  = 11,
            alignment = TextAnchor.MiddleCenter,
            normal    = { background = _texMiniBtnNormal, textColor = TX_Title },
            hover     = { background = _texMiniBtnHover,  textColor = TX_Title },
            active    = { background = _texMiniBtnActive, textColor = TX_Title },
            focused   = { background = _texMiniBtnHover,  textColor = TX_Title },
            border    = miniBtnBorder,
            padding   = new RectOffset(4, 4, 2, 2),
            margin    = new RectOffset(1, 1, 1, 1),
        };
        _styleMiniBtnSel = new GUIStyle
        {
            fontSize  = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal    = { background = _texMiniBtnSelN, textColor = Color.white },
            hover     = { background = _texMiniBtnSelH, textColor = Color.white },
            active    = { background = _texMiniBtnSelA, textColor = Color.white },
            focused   = { background = _texMiniBtnSelH, textColor = Color.white },
            border    = miniBtnBorder,
            padding   = new RectOffset(4, 4, 2, 2),
            margin    = new RectOffset(1, 1, 1, 1),
        };
        _styleMiniBtnDanger = new GUIStyle
        {
            fontSize  = 11,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal    = { background = _texMiniBtnDangerN, textColor = Color.white },
            hover     = { background = _texMiniBtnDangerH, textColor = Color.white },
            active    = { background = _texMiniBtnDangerA, textColor = Color.white },
            focused   = { background = _texMiniBtnDangerH, textColor = Color.white },
            border    = miniBtnBorder,
            padding   = new RectOffset(4, 4, 2, 2),
            margin    = new RectOffset(1, 1, 1, 1),
        };
        var cardBorder = new RectOffset(9, 9, 9, 9);
        _styleCardRounded = new GUIStyle
        {
            normal  = { background = _texCardRounded },
            border  = cardBorder,
            margin  = new RectOffset(8, 8, 4, 4),
            padding = new RectOffset(0, 0, 0, 0),
        };
        _styleCardHdrRounded = new GUIStyle
        {
            normal  = { background = _texCardHdrRounded },
            border  = cardBorder,
            padding = new RectOffset(0, 0, 0, 0),
        };
        var rowBorder = new RectOffset(7, 7, 7, 7);
        _styleRowRounded = new GUIStyle
        {
            normal  = { background = _texRowRounded },
            border  = rowBorder,
            margin  = new RectOffset(28, 4, 2, 2),
            padding = new RectOffset(0, 0, 0, 0),
        };
        _styleGroupHdr = new GUIStyle
        {
            normal  = { background = _texGroupHdr },
            border  = rowBorder,
            padding = new RectOffset(0, 0, 0, 0),
        };
        _styleSubTitle = new GUIStyle(EditorStyles.miniLabel)
        {
            fontSize  = 10,
            normal    = { textColor = TX_Sub },
            alignment = TextAnchor.MiddleLeft,
        };
        _styleVersionLabel = new GUIStyle(EditorStyles.miniLabel)
        {
            fontSize  = 12,
            fontStyle = FontStyle.Bold,
            normal    = { textColor = TX_Muted },
            alignment = TextAnchor.MiddleRight,
        };
        _styleStatusBar = new GUIStyle(EditorStyles.miniLabel)
        {
            wordWrap = true,
            fontSize = 11,
            padding  = new RectOffset(8, 8, 4, 4),
        };
        _styleTooltip = new GUIStyle(EditorStyles.helpBox)
        {
            fontSize  = 11,
            normal    = { textColor = TX_Title },
            padding   = new RectOffset(6, 6, 4, 4),
            wordWrap  = false,
        };
        _styleMenuTitle = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize  = 14,
            alignment = TextAnchor.MiddleCenter,
            normal    = { textColor = TX_Title },
        };
        _styleMenuItem = new GUIStyle(EditorStyles.label)
        {
            fontSize  = 13,
            fontStyle = FontStyle.Bold,
            normal    = { textColor = TX_Title },
            hover     = { textColor = TX_Title },
            padding   = new RectOffset(0, 0, 0, 0),
        };
        _styleMenuSub = new GUIStyle(EditorStyles.miniLabel)
        {
            fontSize  = 10,
            normal    = { textColor = TX_Muted },
            hover     = { textColor = TX_Muted },
        };
        _styleMenuIcon = new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize  = 18,
            alignment = TextAnchor.MiddleCenter,
            normal    = { textColor = C_Cyan },
            hover     = { textColor = C_Cyan },
        };
        _styleMenuItemHover = new GUIStyle
        {
            border  = new RectOffset(8, 8, 8, 8),
            margin  = new RectOffset(8, 8, 4, 4),
            padding = new RectOffset(0, 0, 0, 0),
        };
        _styleMenuItemHover.normal.background = _texMenuItemHover;
    }

    /// <summary>注册即时 tooltip：鼠标在 rect 上时立刻显示，无延迟</summary>
    private void SetInstantTooltip(Rect rect, string text)
    {
        if (Event.current.type == EventType.Repaint && rect.Contains(Event.current.mousePosition))
        {
            _instantTooltip = text;
            // 记录图标在 GUI 空间的位置（含 ScrollView 偏移）
            _instantTooltipPos = new Vector2(rect.x, rect.y);
        }
    }

    /// <summary>在 OnGUI 最后调用，绘制即时 tooltip（在 ScrollView 外绘制）</summary>
    private void DrawInstantTooltip()
    {
        if (string.IsNullOrEmpty(_instantTooltip)) return;
        var content = new GUIContent(_instantTooltip);
        var size = _styleTooltip.CalcSize(content);
        // 用鼠标的窗口坐标定位（此时已在 ScrollView 外，坐标正确）
        var mouse = Event.current.mousePosition;
        float x = mouse.x - size.x - 8;
        float y = mouse.y - size.y / 2;
        // 左边溢出则改到右侧
        if (x < 4) x = mouse.x + 20;
        if (y < 4) y = 4;
        if (y + size.y > position.height) y = position.height - size.y - 4;
        GUI.Box(new Rect(x, y, size.x, size.y), content, _styleTooltip);
    }

    // ══════════════════════════════════════════════════════
    //  数据结构
    // ══════════════════════════════════════════════════════
    private class BrokenBinding
    {
        public AnimationClip      clip;
        public EditorCurveBinding binding;
        public string             oldPath;
        public string             suggestedPath;
        public string             manualPath;
        public FixSource          source;
        public ChangeType         changeType;
        public List<string>       candidates = new();
        public int                selectedCandidate;
        public bool               selected = true;
        public string             missingComponentType;  // ComponentMissing 时缺失的组件类型名

        public string FinalPath => !string.IsNullOrEmpty(manualPath) ? manualPath : suggestedPath;
        public bool   HasFix    => !string.IsNullOrEmpty(FinalPath);
    }

    private enum FixSource { None, SvnDiff, FuzzyMatch }
    private enum ChangeType { Unknown, Deleted, Untraceable, Renamed, Moved, RenamedAndMoved, ComponentMissing }

    private class ClipResult
    {
        public AnimationClip       clip;
        public string              assetPath;
        public GameObject          animRoot;       // ★ 该 clip 所属 Animator/Animation 的 GameObject
        public List<BrokenBinding> broken = new();
        public bool                svnSuccess;
        public string              svnError;
    }

    // ══════════════════════════════════════════════════════
    //  被删除节点信息（用于恢复预览）
    // ══════════════════════════════════════════════════════
    public class DeletedNodeInfo
    {
        public string           nodeName;          // 节点名
        public string           oldPath;           // 旧版完整路径
        public string           parentPath;        // 父节点路径（用于恢复时定位挂载点）
        public string           fileId;            // 旧版 Prefab 中的 fileID
        public long             svnRev;            // 该节点存在的 SVN 版本号
        public int              siblingIndex = -1; // 旧版中的兄弟节点顺序（-1=未知）
        public string           oldRevAuthor;      // 旧版本提交人
        public string           newRevAuthor;      // 新版本（删除该节点的）提交人
        public long             newRev;            // 新版本号
        public List<string>     components = new();// 组件类型列表（如 Image, CanvasGroup）
        public List<string>     propertySnapshot = new(); // 关键属性快照（Transform 位置信息）
    }

    /// <summary>组件缺失信息（节点存在但组件被删除）</summary>
    public class ComponentMissingInfo
    {
        public string           nodePath;          // 节点路径
        public string           componentType;     // 缺失的组件类型名（如 CanvasGroup）
        public List<string>     missingProperties = new(); // 缺失的属性名列表
        public AnimationClip    clip;              // 相关的 AnimationClip
        public GameObject       animRoot;          // 动画根节点
    }

    // ══════════════════════════════════════════════════════
    //  UI 状态
    // ══════════════════════════════════════════════════════
    private GameObject               _targetPrefab;
    private List<ClipResult>         _results        = new();
    private Vector2                  _scroll;
    private bool                     _scanning       = false;
    private double                   _scanEndTime    = 0;        // 扫描结束后动画延续到这个时间点
    private const double             SCAN_ANIM_MIN   = 1.5;      // 动画最少播放秒数
    private string                   _statusMsg      = "";
    private Color                    _statusCol      = TX_Sub;
    private Dictionary<AnimationClip, bool> _foldouts    = new();
    // key = "clipName::nodePath"，控制节点分组的折叠状态
    private Dictionary<string, bool>        _groupFoldouts = new();
    private List<string>             _allPrefabPaths = new();
    private GameObject               _lastScanTarget;  // 上次扫描实际使用的目标

    // 被删除节点恢复功能
    private List<DeletedNodeInfo>    _deletedNodes   = new();  // 扫描时收集的被删除节点
    private HashSet<string>          _restoredPaths  = new();  // 已恢复的 oldPath（用于 UI 状态切换）
    private string                   _cachedOldPrefabYaml;     // 缓存旧版 Prefab YAML
    private long                     _cachedOldPrefabRev;      // 对应的 SVN 版本号
    private string                   _cachedPrefabFullPath;    // 对应的 Prefab 完整路径

    // 组件缺失信息
    private List<ComponentMissingInfo> _componentMissingInfos = new();

    // 扫描加载动画
    private static readonly string[] s_SpinnerFrames = { "◐", "◓", "◑", "◒" };
    private int    _spinnerFrame  = 0;
    private double _spinnerTimer  = 0;

    private const  string PrefKey_SvnPath = "URAFix_SvnExePath";
    private string _svnExePath      = "";
    private bool   _showSvnSettings = false;

    // ★ SVN 路径缓存：只在 OnEnable / 手动保存时解析一次，绝不在 OnGUI 里调用进程
    private string _svnExeResolved  = null;   // null = 未检测，"" = 未找到，其他 = 找到的路径
    private bool   _svnResolveDone  = false;

    private static readonly string[] s_SvnCandidates =
    {
        @"C:\Program Files\TortoiseSVN\bin\svn.exe",
        @"C:\Program Files (x86)\TortoiseSVN\bin\svn.exe",
        @"C:\Program Files\SlikSvn\bin\svn.exe",
        @"C:\Program Files (x86)\SlikSvn\bin\svn.exe",
        @"C:\Program Files\CollabNet\Subversion Client\svn.exe",
    };

    // ══════════════════════════════════════════════════════
    //  Hierarchy 恢复标记（红色 icon）
    //  恢复节点后在 Hierarchy 行尾显示标记，Prefab 保存后自动清除
    // ══════════════════════════════════════════════════════
    private static HashSet<int> s_restoredInstanceIds = new();  // 恢复节点的 instanceID
    private static Texture2D   s_restoreIcon;                   // 红色圆点纹理

    [InitializeOnLoadMethod]
    private static void InitHierarchyOverlay()
    {
        EditorApplication.hierarchyWindowItemOnGUI -= OnHierarchyItemGUI;
        EditorApplication.hierarchyWindowItemOnGUI += OnHierarchyItemGUI;
    }

    private static void EnsureRestoreIcon()
    {
        if (s_restoreIcon != null) return;
        // 生成一个 12×12 的红色圆点 + 白色 ↩ 箭头纹理
        int sz = 12;
        s_restoreIcon = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        var c = new Color(0.95f, 0.25f, 0.25f, 0.9f);
        var t = new Color(0, 0, 0, 0);
        float center = (sz - 1) * 0.5f;
        float r = sz * 0.5f;
        for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float dx = x - center, dy = y - center;
                s_restoreIcon.SetPixel(x, y, dx * dx + dy * dy <= r * r ? c : t);
            }
        // 简单的白色 ↩ 符号（3×3 像素画）
        var w = Color.white;
        s_restoreIcon.SetPixel(3, 7, w); s_restoreIcon.SetPixel(4, 7, w); s_restoreIcon.SetPixel(5, 7, w);
        s_restoreIcon.SetPixel(6, 7, w); s_restoreIcon.SetPixel(7, 7, w); s_restoreIcon.SetPixel(8, 7, w);
        s_restoreIcon.SetPixel(8, 6, w); s_restoreIcon.SetPixel(8, 5, w);
        s_restoreIcon.SetPixel(3, 6, w); s_restoreIcon.SetPixel(4, 5, w);
        s_restoreIcon.Apply();
    }

    private static void OnHierarchyItemGUI(int instanceID, Rect selectionRect)
    {
        if (s_restoredInstanceIds.Count == 0) return;
        if (!s_restoredInstanceIds.Contains(instanceID)) return;

        EnsureRestoreIcon();
        // 在行尾绘制红色标记
        float iconSz = 14f;
        Rect iconRect = new Rect(selectionRect.xMax - iconSz - 2,
                                  selectionRect.y + (selectionRect.height - iconSz) * 0.5f,
                                  iconSz, iconSz);
        GUI.DrawTexture(iconRect, s_restoreIcon);
    }

    private static void OnPrefabSaved(GameObject instance)
    {
        // Prefab 保存后清除该 Prefab 下所有恢复标记
        if (s_restoredInstanceIds.Count == 0) return;
        var toRemove = new List<int>();
        foreach (int id in s_restoredInstanceIds)
        {
            var obj = EditorUtility.InstanceIDToObject(id) as GameObject;
            if (obj == null || obj.transform.IsChildOf(instance.transform) || obj == instance)
                toRemove.Add(id);
        }
        foreach (int id in toRemove)
            s_restoredInstanceIds.Remove(id);
        EditorApplication.RepaintHierarchyWindow();
    }

    private static void OnPrefabStageSaving(GameObject prefabContentsRoot)
    {
        // Prefab Mode 下 Ctrl+S 保存 → 清除所有标记
        if (s_restoredInstanceIds.Count == 0) return;
        s_restoredInstanceIds.Clear();
        EditorApplication.RepaintHierarchyWindow();
    }

    /// <summary>标记一个 GameObject 为"已恢复"</summary>
    private static void MarkAsRestored(GameObject go)
    {
        s_restoredInstanceIds.Add(go.GetInstanceID());
        EditorApplication.RepaintHierarchyWindow();
    }

    /// <summary>清除指定 oldPath 的恢复标记（Hierarchy 红点 + UI 状态 + 从结果中移除）</summary>
    private void ClearRestoredMark(string oldPath)
    {
        _restoredPaths.Remove(oldPath);

        // 从扫描结果中移除该 oldPath 的所有 binding
        foreach (var cr in _results)
            cr.broken.RemoveAll(b => b.oldPath == oldPath);
        // 移除空的 ClipResult
        _results.RemoveAll(r => r.broken.Count == 0);

        // 通过节点名找到 Hierarchy 中的节点并移除红点
        if (_lastScanTarget != null)
        {
            string nodeName = LastSegment(oldPath);
            var allTransforms = _lastScanTarget.GetComponentsInChildren<Transform>(true);
            foreach (var tf in allTransforms)
            {
                if (tf.name == nodeName)
                    s_restoredInstanceIds.Remove(tf.gameObject.GetInstanceID());
            }
        }

        EditorApplication.RepaintHierarchyWindow();
        // ★ 自动重新扫描刷新列表
        RunScan(true);
    }

    /// <summary>删除已恢复的节点并清除相关动画曲线（支持 Undo）</summary>
    private void DeleteRestoredNodeAndCurves(string oldPath, ClipResult clipResult)
    {
        string nodeName = LastSegment(oldPath);
        int removedCurves = 0;

        // 1. 删除所有引用该 oldPath 的动画曲线（遍历所有扫描结果中的 clip）
        Undo.SetCurrentGroupName("URAFix Delete Node & Curves");
        int undoGroup = Undo.GetCurrentGroup();

        // 收集所有涉及该 oldPath 的 clip（可能跨多个 ClipResult）
        var affectedClips = new HashSet<AnimationClip>();
        foreach (var cr in _results)
        {
            foreach (var b in cr.broken)
            {
                if (b.oldPath == oldPath && cr.clip != null)
                    affectedClips.Add(cr.clip);
            }
        }

        foreach (var clip in affectedClips)
        {
            Undo.RecordObject(clip, "URAFix Remove Curves");
            var editorBindings = AnimationUtility.GetCurveBindings(clip);
            var objBindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);

            foreach (var binding in editorBindings)
            {
                if (binding.path == oldPath)
                {
                    AnimationUtility.SetEditorCurve(clip, binding, null);
                    removedCurves++;
                }
            }
            foreach (var binding in objBindings)
            {
                if (binding.path == oldPath)
                {
                    AnimationUtility.SetObjectReferenceCurve(clip, binding, null);
                    removedCurves++;
                }
            }
            EditorUtility.SetDirty(clip);
        }

        // 2. 在 Hierarchy 中找到并删除已恢复的节点
        bool nodeDeleted = false;
        if (_lastScanTarget != null)
        {
            var allTransforms = _lastScanTarget.GetComponentsInChildren<Transform>(true);
            foreach (var tf in allTransforms)
            {
                if (tf.name == nodeName)
                {
                    // 检查路径是否匹配
                    string tfPath = AnimationUtility.CalculateTransformPath(tf, _lastScanTarget.transform);
                    if (tfPath == oldPath)
                    {
                        s_restoredInstanceIds.Remove(tf.gameObject.GetInstanceID());
                        Undo.DestroyObjectImmediate(tf.gameObject);
                        nodeDeleted = true;
                        break;
                    }
                }
            }
        }

        // 3. 清除恢复标记 + 从扫描结果中移除
        _restoredPaths.Remove(oldPath);
        foreach (var cr in _results)
            cr.broken.RemoveAll(b => b.oldPath == oldPath);
        _results.RemoveAll(r => r.broken.Count == 0);

        // 4. 标记 Prefab dirty
        if (_lastScanTarget != null)
        {
            string prefabAssetPath = AssetDatabase.GetAssetPath(_lastScanTarget);
            if (string.IsNullOrEmpty(prefabAssetPath))
                prefabAssetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(_lastScanTarget);
            if (!string.IsNullOrEmpty(prefabAssetPath))
            {
                var prefabStage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
                if (prefabStage != null)
                    EditorUtility.SetDirty(prefabStage.prefabContentsRoot);
            }
        }

        Undo.CollapseUndoOperations(undoGroup);

        string msg = nodeDeleted
            ? L($"已删除节点 {nodeName}，清除 {removedCurves} 条动画曲线",
                $"Deleted node {nodeName}, removed {removedCurves} animation curves")
            : L($"已清除 {removedCurves} 条动画曲线（节点未找到）",
                $"Removed {removedCurves} animation curves (node not found)");
        SetStatus(msg, C_Green);
        UnityEngine.Debug.Log($"[URAFix] {msg}");

        EditorApplication.RepaintHierarchyWindow();
        // ★ 自动重新扫描刷新列表
        RunScan(true);
    }

    /// <summary>在 Hierarchy 中选中已恢复的节点</summary>
    private void SelectRestoredNodeInHierarchy(string oldPath)
    {
        if (_lastScanTarget == null) return;
        string nodeName = LastSegment(oldPath);
        var allTransforms = _lastScanTarget.GetComponentsInChildren<Transform>(true);
        foreach (var tf in allTransforms)
        {
            if (tf.name == nodeName)
            {
                string tfPath = AnimationUtility.CalculateTransformPath(tf, _lastScanTarget.transform);
                if (tfPath == oldPath)
                {
                    Selection.activeGameObject = tf.gameObject;
                    EditorGUIUtility.PingObject(tf.gameObject);
                    return;
                }
            }
        }
    }

    /// <summary>删除一组 binding 对应的动画曲线，并从扫描结果中移除</summary>
    private void DeleteBindingGroup(List<BrokenBinding> bindings, AnimationClip clip)
    {
        if (clip == null || bindings == null || bindings.Count == 0) return;

        Undo.RecordObject(clip, "URAFix Delete Curves");
        int removed = 0;

        foreach (var bb in bindings)
        {
            // 用 oldPath 删除（因为路径还没被修复，clip 里存的还是旧路径）
            var editorBindings = AnimationUtility.GetCurveBindings(clip);
            foreach (var eb in editorBindings)
            {
                if (eb.path == bb.oldPath && eb.propertyName == bb.binding.propertyName && eb.type == bb.binding.type)
                {
                    AnimationUtility.SetEditorCurve(clip, eb, null);
                    removed++;
                }
            }
            var objBindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
            foreach (var ob in objBindings)
            {
                if (ob.path == bb.oldPath && ob.propertyName == bb.binding.propertyName && ob.type == bb.binding.type)
                {
                    AnimationUtility.SetObjectReferenceCurve(clip, ob, null);
                    removed++;
                }
            }
        }

        EditorUtility.SetDirty(clip);

        // 从扫描结果中移除这些 binding
        string oldPath = bindings[0].oldPath;
        foreach (var cr in _results)
            cr.broken.RemoveAll(b => b.clip == clip && b.oldPath == oldPath);
        _results.RemoveAll(r => r.broken.Count == 0);

        SetStatus(L($"已删除 {removed} 条动画曲线 ({oldPath})",
                    $"Deleted {removed} animation curves ({oldPath})"), C_Green);
        UnityEngine.Debug.Log($"[URAFix] Deleted {removed} curves for {oldPath} in {clip.name}");
        // ★ 自动重新扫描刷新列表
        RunScan(true);
    }

    // ══════════════════════════════════════════════════════
    //  窗口入口
    // ══════════════════════════════════════════════════════
    [MenuItem("Tools/URVX/URAFix")]
    public static void Open()
    {
        var w = GetWindow<URAFix>("URAFix");
        w.minSize = new Vector2(360, 480);
        w.Show();
    }

    private void OnEnable()
    {
        _svnExePath    = EditorPrefs.GetString(PrefKey_SvnPath, "");
        wantsMouseMove = true;   // ★ 启用 MouseMove 事件，hover 实时响应
        // ★ SVN 检测只做一次，缓存结果，不在 OnGUI 里反复调进程
        _svnResolveDone  = false;
        _svnExeResolved  = null;
        RefreshSvnCache();
    }

    /// <summary>重新检测 svn.exe 并缓存结果（只在 OnEnable / 手动保存时调用）</summary>
    private void RefreshSvnCache()
    {
        _svnExeResolved = ResolveSvnExe();
        _svnResolveDone = true;
    }

    // ══════════════════════════════════════════════════════
    //  OnGUI 主体
    // ══════════════════════════════════════════════════════
    private void OnGUI()
    {
        EnsureStyles();

        // ★ MouseMove 时强制重绘，让 hover 状态实时响应
        if (Event.current.type == EventType.MouseMove)
            Repaint();

        // 重置即时 tooltip
        _instantTooltip = null;

        // ★ 全窗口背景：纹理 Box，不用 DrawRect
        GUI.Box(new Rect(0, 0, position.width, position.height), GUIContent.none, _styleBg);

        DrawTitleBar();
        DrawSvnSettingsPanel();
        DrawTargetSection();
        DrawHLine();

        if (_results.Count == 0)
            DrawEmptyState();
        else
        {
            _scroll = GUILayout.BeginScrollView(_scroll, GUIStyle.none, GUI.skin.verticalScrollbar);
            foreach (var cr in _results)
                DrawClipCard(cr);
            GUILayout.Space(8);
            GUILayout.EndScrollView();
        }

        GUILayout.FlexibleSpace();
        DrawStatusBar();
        DrawBottomButtons();

        // ★ 设置菜单覆盖层
        if (_showSettingsMenu)
            DrawSettingsMenu();

        // ★ 即时 tooltip 绘制（最后绘制，覆盖在最上层）
        DrawInstantTooltip();
    }

    // ══════════════════════════════════════════════════════
    //  顶部标题栏
    // ══════════════════════════════════════════════════════
    private void DrawTitleBar()
    {
        float barH   = 58f;
        Rect  barRect = EditorGUILayout.GetControlRect(false, barH);
        // ★ 圆角背景
        GUI.Box(barRect, GUIContent.none, _styleCardHdrRounded);

        int totalBroken = _results.Sum(r => r.broken.Count);
        int autoFixed   = _results.Sum(r => r.broken.Count(b => !string.IsNullOrEmpty(b.suggestedPath)));
        int noFix       = _results.Sum(r => r.broken.Count(b =>
            string.IsNullOrEmpty(b.suggestedPath) && b.candidates.Count == 0
            && b.changeType != ChangeType.ComponentMissing));
        int compMissing = _results.Sum(r => r.broken.Count(b =>
            b.changeType == ChangeType.ComponentMissing));

        // ★ 统计列宽度自适应窗口
        int colCount = compMissing > 0 ? 4 : 3;
        float statTotalW = Mathf.Min(barRect.width * 0.7f, colCount * 62f);
        float cw = statTotalW / colCount;
        float sx = barRect.xMax - statTotalW - 4;

        // Logo（左上角，仅在有足够空间时显示）
        float logoSpace = sx - barRect.x - 16;
        if (_iconLogo != null && logoSpace > 40f)
        {
            float logoH = 42f;
            float logoW = logoH * ((float)_iconLogo.width / _iconLogo.height);
            if (logoW > logoSpace) { logoH *= logoSpace / logoW; logoW = logoSpace; }
            GUI.DrawTexture(new Rect(barRect.x + 12, barRect.y + (barH - logoH) / 2f, logoW, logoH), _iconLogo, ScaleMode.ScaleToFit);
        }

        DrawStatCol(sx,          barRect.y, cw, barH, totalBroken.ToString(), L("无效绑定","Invalid"),     C_Gray);
        DrawStatCol(sx + cw,     barRect.y, cw, barH, autoFixed.ToString(),   L("可自动修复","Auto Fix"), C_Cyan);
        DrawStatCol(sx + cw * 2, barRect.y, cw, barH, noFix.ToString(),       L("无法溯源","Untraceable"), C_Red);
        if (compMissing > 0)
            DrawStatCol(sx + cw * 3, barRect.y, cw, barH, compMissing.ToString(), L("组件缺失","Comp Miss"), C_Orange);
    }

    private void DrawStatCol(float x, float y, float w, float h, string num, string lbl, Color col)
    {
        var prev = GUI.color;
        GUI.color = col;
        GUI.Label(new Rect(x, y + 4,         w, h * 0.55f), num, _styleStatNum);
        GUI.color = TX_Sub;
        GUI.Label(new Rect(x, y + h * 0.55f, w, h * 0.40f), lbl, _styleStatLabel);
        GUI.color = prev;
    }

    // ══════════════════════════════════════════════════════
    //  SVN 折叠面板
    // ══════════════════════════════════════════════════════
    private void DrawSvnSettingsPanel()
    {
        // ★ 直接读缓存，不调进程
        bool   svnOk  = !string.IsNullOrEmpty(_svnExeResolved);
        GUILayout.Space(4);
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            var prev = GUI.color;
            GUI.color = svnOk ? C_Green : C_Orange;
            _showSvnSettings = EditorGUILayout.Foldout(_showSvnSettings,
                svnOk ? L("SVN 已连接 ✓","SVN Connected ✓") : L("SVN ✗ (模糊兜底)","SVN ✗ (Fuzzy)"), true, EditorStyles.miniLabel);
            GUI.color = prev;
        }
        if (!_showSvnSettings) return;

        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(12);
            _svnExePath = EditorGUILayout.TextField("svn.exe", _svnExePath);
            if (GUILayout.Button(new GUIContent(L("浏览","Browse"), L("选择 svn.exe 路径","Select svn.exe path")), _styleMiniBtn, GUILayout.Width(46)))
            {
                string p = EditorUtility.OpenFilePanel(L("选择 svn.exe","Select svn.exe"), @"C:\Program Files", "exe");
                if (!string.IsNullOrEmpty(p)) _svnExePath = p.Replace("/", "\\");
            }
        }
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(12);
            if (GUILayout.Button(new GUIContent(L("保存","Save"), L("保存 SVN 路径设置","Save SVN path settings")), _styleMiniBtn, GUILayout.Width(60)))
            {
                EditorPrefs.SetString(PrefKey_SvnPath, _svnExePath);
                RefreshSvnCache();   // 保存后重新检测
            }
            if (GUILayout.Button(new GUIContent(L("重置","Reset"), L("清除自定义 SVN 路径","Clear custom SVN path")), _styleMiniBtn, GUILayout.Width(60)))
            {
                _svnExePath = "";
                EditorPrefs.DeleteKey(PrefKey_SvnPath);
                RefreshSvnCache();
            }
        }
        GUILayout.Space(4);
    }

    // ══════════════════════════════════════════════════════
    //  目标 Prefab
    // ══════════════════════════════════════════════════════
    private void DrawTargetSection()
    {
        GUILayout.Space(6);
        // 圆角卡片包裹
        EditorGUILayout.BeginVertical(_styleCardRounded);
        GUILayout.Space(6);
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            EditorGUI.BeginChangeCheck();
            _targetPrefab = (GameObject)EditorGUILayout.ObjectField(
                L("目标对象","Target"), _targetPrefab, typeof(GameObject), true);
            if (EditorGUI.EndChangeCheck()) { _results.Clear(); _foldouts.Clear(); _groupFoldouts.Clear(); }

            // 有目标对象时显示"单独扫描"按钮
            if (_targetPrefab != null)
            {
                if (GUILayout.Button(new GUIContent(L("单独扫描","Solo Scan"), L("仅扫描指定目标对象","Scan specified target only")), _styleMiniBtn, GUILayout.Width(68), GUILayout.Height(18)))
                    RunScan();
            }
            GUILayout.Space(8);
        }
        // 提示：未指定目标对象时，显示自动定位的扫描目标
        if (_targetPrefab == null)
        {
            var autoTarget = FindBestScanTarget();
            if (autoTarget != null)
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Space(12);
                    var prev = GUI.color;
                    GUI.color = TX_Muted;
                    GUILayout.Label(L($"未指定目标 → 自动扫描：{autoTarget.name}", $"No target → Auto scan: {autoTarget.name}"),
                        EditorStyles.miniLabel);
                    GUI.color = prev;
                    GUILayout.Space(8);
                }
            }
        }
        GUILayout.Space(4);
        EditorGUILayout.EndVertical();
    }

    // ══════════════════════════════════════════════════════
    //  空状态
    // ══════════════════════════════════════════════════════
    private void DrawEmptyState()
    {
        GUILayout.Space(40);
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();
            var prev = GUI.color; GUI.color = TX_Muted;
            GUILayout.Label(L("选择 Prefab 后点击「扫描所有动画路径」","Select a Prefab and click SCAN"), EditorStyles.miniLabel);
            GUI.color = prev;
            GUILayout.FlexibleSpace();
        }
    }

    // ══════════════════════════════════════════════════════
    //  Clip 卡片
    // ══════════════════════════════════════════════════════
    private void DrawClipCard(ClipResult cr)
    {
        if (!_foldouts.ContainsKey(cr.clip)) _foldouts[cr.clip] = true;
        GUILayout.Space(4);

        // ★ 卡片背景：圆角
        EditorGUILayout.BeginVertical(_styleCardRounded);

        // ── Header ────────────────────────────────────────
        Rect hdr = EditorGUILayout.GetControlRect(false, 34);
        GUI.Box(hdr, GUIContent.none, _styleCardHdrRounded);

        GUI.Label(new Rect(hdr.x + 8,  hdr.y + 9, 14, 16),
                  _foldouts[cr.clip] ? ICON_FOLD : ICON_UNFOLD, EditorStyles.boldLabel);

        GUI.Label(new Rect(hdr.x + 26, hdr.y, hdr.width - 140, 34),
                  cr.clip.name, _styleTitleBar);

        int broken = cr.broken.Count;
        var prev = GUI.color;
        GUI.color = broken > 0 ? C_Orange : C_Green;
        string foldIcon = _foldouts[cr.clip] ? "∧" : "∨";
        GUI.Label(new Rect(hdr.xMax - 100, hdr.y, 66, 34), $"{broken}{L("条","")} {foldIcon}", _styleClipBadge);
        GUI.color = prev;

        // 全选/全不选 切换按钮（clip 级别）
        bool allSelected = cr.broken.All(b => b.selected);
        if (GUI.Button(new Rect(hdr.xMax - 32, hdr.y + 7, 24, 20),
                       new GUIContent(allSelected ? "✓" : "○", allSelected ? L("取消全选","Deselect all") : L("全选所有绑定","Select all")),
                       allSelected ? _styleMiniBtnSel : _styleMiniBtn))
        {
            foreach (var bb in cr.broken) bb.selected = !allSelected;
            Repaint();
        }

        if (Event.current.type == EventType.MouseDown && hdr.Contains(Event.current.mousePosition))
        {
            _foldouts[cr.clip] = !_foldouts[cr.clip];
            Event.current.Use();
            Repaint();
        }

        // ── 内容（按节点名分组）──────────────────────────
        if (_foldouts[cr.clip])
        {
            var groups = cr.broken
                .GroupBy(b => LastSegment(b.oldPath))
                .ToList();

            foreach (var group in groups)
            {
                string nodeName = group.Key;
                string groupKey = $"{cr.clip.name}::{nodeName}";
                var    bindings = group.ToList();
                if (!_groupFoldouts.ContainsKey(groupKey))
                    _groupFoldouts[groupKey] = true;
                bool expanded = _groupFoldouts[groupKey];

                // 判断是否已恢复（oldPath 在 _restoredPaths 中）
                bool isRestored        = _restoredPaths.Contains(bindings[0].oldPath);
                bool isDeleted         = bindings.Any(b => b.changeType == ChangeType.Deleted);
                bool isUntraceable     = bindings.Any(b => b.changeType == ChangeType.Untraceable);
                bool isCompMissing     = bindings.Any(b => b.changeType == ChangeType.ComponentMissing);

                GUILayout.Space(6);  // 组间间距

                // ── 分组 Header ───────────────────────────
                Rect ghdr = EditorGUILayout.GetControlRect(false, 28);
                // ★ 分组 header 右缩进，形成 clip > 分组 > binding 三级层次
                ghdr.x     += 16;
                ghdr.width -= 16;

                // 圆角深色背景
                GUI.Box(ghdr, GUIContent.none, _styleGroupHdr);

                // ★ 左侧竖条
                Color barColor = isRestored ? C_Green : isDeleted ? C_Red : isCompMissing ? C_Orange : isUntraceable ? C_Gray : C_Cyan;
                EditorGUI.DrawRect(new Rect(ghdr.x, ghdr.y, 3, ghdr.height), barColor);

                // 折叠箭头（已恢复时不显示折叠箭头）
                if (!isRestored)
                {
                    GUI.Label(new Rect(ghdr.x + 10, ghdr.y + 7, 12, 14),
                              expanded ? ICON_FOLD : ICON_UNFOLD, EditorStyles.miniLabel);
                }

                // 节点名
                var prevC = GUI.color;
                GUI.color = isRestored ? C_Green : isDeleted ? C_Red : isCompMissing ? C_Orange : isUntraceable ? C_Gray : C_Cyan;
                GUI.Label(new Rect(ghdr.x + 24, ghdr.y, ghdr.width - 150, 28), nodeName, _styleClipName);
                GUI.color = prevC;

                if (isRestored)
                {
                    // ★ 已恢复状态：显示"已恢复 ✓"标签
                    GUI.color = C_Green;
                    GUI.Label(new Rect(ghdr.xMax - 80, ghdr.y, 72, 28), L("已恢复 ✓","Restored ✓"), _styleClipBadge);
                    GUI.color = Color.white;
                }
                else if (isDeleted)
                {
                    // 已删除未恢复：显示"恢复"按钮 + "节点已删除"标签（无选中按钮）
                    string delLabel = L("Deleted","Deleted");
                    string restoreLabel = L("恢复","Restore");
                    float labelW = _styleClipBadge.CalcSize(new GUIContent(delLabel)).x + 8;
                    float btnW = _styleMiniBtn.CalcSize(new GUIContent(restoreLabel)).x + 12;

                    var delInfo = _deletedNodes.Find(d => d.oldPath == bindings[0].oldPath);
                    if (delInfo != null)
                    {
                        if (GUI.Button(new Rect(ghdr.xMax - labelW - btnW - 8, ghdr.y + 4, btnW, 20),
                                       new GUIContent(restoreLabel, L("从 SVN 旧版本恢复被删除的节点","Restore deleted node from SVN")), _styleMiniBtn))
                        {
                            ShowRestorePreview(delInfo);
                        }
                    }

                    GUI.color = C_Red;
                    GUI.Label(new Rect(ghdr.xMax - labelW - 2, ghdr.y, labelW, 28), delLabel, _styleClipBadge);
                    GUI.color = Color.white;
                }
                else if (isUntraceable)
                {
                    // 无法溯源：显示灰色标签，无恢复按钮
                    string unLabel = L("无法溯源","Untraceable");
                    float unW = _styleClipBadge.CalcSize(new GUIContent(unLabel)).x + 8;
                    GUI.color = C_Gray;
                    GUI.Label(new Rect(ghdr.xMax - unW - 2, ghdr.y, unW, 28), unLabel, _styleClipBadge);
                    GUI.color = Color.white;
                }
                else if (isCompMissing)
                {
                    // 组件缺失：显示"处理"按钮 + 标签（自适应宽度）
                    string cmLabel = L("组件缺失","Comp Missing");
                    string handleLabel = L("处理","Handle");
                    float labelW = _styleClipBadge.CalcSize(new GUIContent(cmLabel)).x + 8;
                    float btnW = _styleMiniBtn.CalcSize(new GUIContent(handleLabel)).x + 12;

                    var cmInfo = _componentMissingInfos.Find(
                        c => c.nodePath == bindings[0].oldPath);
                    if (cmInfo != null)
                    {
                        if (GUI.Button(new Rect(ghdr.xMax - labelW - btnW - 8, ghdr.y + 4, btnW, 20),
                                       new GUIContent(handleLabel, L("处理缺失的组件","Handle missing component")), _styleMiniBtn))
                        {
                            ShowComponentMissingPreview(cmInfo);
                        }
                    }

                    GUI.color = C_Orange;
                    GUI.Label(new Rect(ghdr.xMax - labelW - 2, ghdr.y, labelW, 28), cmLabel, _styleClipBadge);
                    GUI.color = Color.white;
                }
                else
                {
                    // 普通节点：已选/总条数 + 删除按钮 + 全选按钮
                    GUI.color = TX_Muted;
                    GUI.Label(new Rect(ghdr.xMax - 94, ghdr.y, 32, 28),
                              $"{bindings.Count(b => b.selected)}/{bindings.Count}", _styleStatLabel);
                    GUI.color = Color.white;

                    // 删除该组所有动画曲线
                    if (GUI.Button(new Rect(ghdr.xMax - 62, ghdr.y + 4, 26, 20),
                                   new GUIContent("✕", L("删除该组所有动画曲线","Delete all animation curves in this group")),
                                   _styleMiniBtnDanger))
                    {
                        DeleteBindingGroup(bindings, cr.clip);
                    }

                    bool allSel = bindings.All(b => b.selected);
                    if (GUI.Button(new Rect(ghdr.xMax - 34, ghdr.y + 4, 26, 20),
                                   new GUIContent(allSel ? "✓" : "○", allSel ? L("取消全选该组","Deselect all") : L("全选该组","Select all")),
                                   allSel ? _styleMiniBtnSel : _styleMiniBtn))
                    {
                        foreach (var bb in bindings) bb.selected = !allSel;
                        Repaint();
                    }
                }

                // 点击折叠（已恢复时不响应折叠）
                if (!isRestored && Event.current.type == EventType.MouseDown
                    && ghdr.Contains(Event.current.mousePosition)
                    && Event.current.mousePosition.x < ghdr.xMax - 38)
                {
                    _groupFoldouts[groupKey] = !expanded;
                    Event.current.Use();
                    Repaint();
                }

                // ── 分组内内容 ────────────────────────────
                if (isRestored)
                {
                    // ★ 已恢复：提示文字（可点击定位）+ 按钮分两行
                    // ── 第一行：提示文字 ──
                    Rect tipRect = EditorGUILayout.GetControlRect(false, 26);
                    GUI.Box(tipRect, GUIContent.none, _styleRowRounded);

                    var pc = GUI.color;
                    GUI.color = C_Green;
                    Rect textRect = new Rect(tipRect.x + 12, tipRect.y + 4, tipRect.width - 24, 18);
                    GUI.Label(textRect,
                              L("节点已恢复，确认后清除红点，节点已弃用请删除","Node restored. Clear marker to confirm, or delete if deprecated."), _styleOldPath);
                    GUI.color = pc;

                    // 点击文字 → 在 Hierarchy 中选中该节点
                    EditorGUIUtility.AddCursorRect(textRect, MouseCursor.Link);
                    if (Event.current.type == EventType.MouseDown && textRect.Contains(Event.current.mousePosition))
                    {
                        Event.current.Use();
                        SelectRestoredNodeInHierarchy(bindings[0].oldPath);
                    }

                    // ── 第二行：按钮 ──
                    Rect btnRow = EditorGUILayout.GetControlRect(false, 24);
                    float btnW1 = _settingsLang == 0 ? 120 : 150;
                    float btnW2 = _settingsLang == 0 ? 72 : 90;
                    float gap = 6;
                    float btnX = btnRow.xMax - btnW1 - gap - btnW2;

                    if (GUI.Button(new Rect(btnX, btnRow.y + 2, btnW1, 20),
                                   new GUIContent(L("删除节点&动画","Delete Node & Anim"),
                                       L("删除已恢复的节点并清除相关动画曲线","Delete the restored node and remove related animation curves")),
                                   _styleMiniBtnDanger))
                    {
                        DeleteRestoredNodeAndCurves(bindings[0].oldPath, cr);
                    }

                    if (GUI.Button(new Rect(btnRow.xMax - btnW2, btnRow.y + 2, btnW2, 20),
                                   new GUIContent(L("清除红点","Clear Marker"),
                                       L("确认恢复完成，清除 Hierarchy 红点标记","Confirm restore, clear Hierarchy marker")),
                                   _styleMiniBtnSel))
                    {
                        ClearRestoredMark(bindings[0].oldPath);
                    }
                }
                else if (expanded)
                {
                    foreach (var bb in bindings)
                        DrawBindingRow(bb, cr.animRoot);
                }
            }
            GUILayout.Space(4);
        }

        EditorGUILayout.EndVertical();
    }

    // ══════════════════════════════════════════════════════
    //  路径段 diff：找出 newPath 中相对于 oldPath 新增的段索引
    // ══════════════════════════════════════════════════════
    /// <summary>
    /// 用 LCS（最长公共子序列）比较路径段，返回 newSegments 中"新增"段的索引集合。
    /// </summary>
    private static HashSet<int> FindAddedSegments(string oldPath, string newPath)
    {
        var oldSegs = oldPath.Split('/');
        var newSegs = newPath.Split('/');
        int m = oldSegs.Length, n = newSegs.Length;

        // LCS DP
        int[,] dp = new int[m + 1, n + 1];
        for (int i = 1; i <= m; i++)
            for (int j = 1; j <= n; j++)
                dp[i, j] = oldSegs[i - 1] == newSegs[j - 1]
                    ? dp[i - 1, j - 1] + 1
                    : Math.Max(dp[i - 1, j], dp[i, j - 1]);

        // 回溯找匹配的 new 索引
        var matched = new HashSet<int>();
        int ii = m, jj = n;
        while (ii > 0 && jj > 0)
        {
            if (oldSegs[ii - 1] == newSegs[jj - 1]) { matched.Add(jj - 1); ii--; jj--; }
            else if (dp[ii - 1, jj] >= dp[ii, jj - 1]) ii--;
            else jj--;
        }

        // 不在匹配集合中的即为新增
        var added = new HashSet<int>();
        for (int k = 0; k < n; k++)
            if (!matched.Contains(k)) added.Add(k);
        return added;
    }

    /// <summary>
    /// 逐段绘制新路径，对新增段加半透明高亮底色框。
    /// </summary>
    private void DrawNewPathWithHighlight(Rect area, string oldPath, string newPath)
    {
        var newSegs = newPath.Split('/');
        var added   = FindAddedSegments(oldPath, newPath);

        float x = area.x;
        float y = area.y;
        float maxX = area.xMax;

        // 先画箭头 "→ "
        string arrow = ICON_ARROW + " ";
        float arrowW = _styleNewPath.CalcSize(new GUIContent(arrow)).x;
        GUI.Label(new Rect(x, y, arrowW, area.height), arrow, _styleNewPath);
        x += arrowW;

        var segHighlightStyle = new GUIStyle
        {
            normal = { background = _texSegHighlight },
            border = new RectOffset(3, 3, 3, 3),
        };

        for (int i = 0; i < newSegs.Length; i++)
        {
            string seg = newSegs[i];
            if (i > 0)
            {
                // 画分隔符 "/"
                float slashW = _styleNewPath.CalcSize(new GUIContent("/")).x;
                if (x + slashW > maxX) break;  // 超出区域就截断
                GUI.Label(new Rect(x, y, slashW, area.height), "/", _styleNewPath);
                x += slashW;
            }

            float segW = _styleNewPath.CalcSize(new GUIContent(seg)).x;
            float drawW = Mathf.Min(segW, maxX - x);
            if (drawW <= 0) break;  // 没空间了

            if (added.Contains(i))
            {
                // ★ 新增段：画高亮底色框（裁切到可用区域内）
                float pad = 2f;
                float hlW = Mathf.Min(segW + pad * 2, maxX - x + pad);
                Rect hlRect = new Rect(x - pad, y, hlW, area.height);
                GUI.Box(hlRect, GUIContent.none, segHighlightStyle);
            }

            GUI.Label(new Rect(x, y, drawW, area.height), seg, _styleNewPath);
            x += segW;

            if (x >= maxX) break;  // 超出绘制区域就截断
        }
    }

    // ══════════════════════════════════════════════════════
    //  单条 Binding 行（显示旧路径 → 新路径）
    // ══════════════════════════════════════════════════════
    private void DrawBindingRow(BrokenBinding bb) => DrawBindingRow(bb, null);
    private void DrawBindingRow(BrokenBinding bb, GameObject animRoot)
    {
        // ★ ComponentMissing / Deleted 需要三行显示，行高加大
        float rowH = (bb.changeType == ChangeType.ComponentMissing || bb.changeType == ChangeType.Deleted) ? 56f : 40f;
        Rect rc = EditorGUILayout.BeginHorizontal(_styleRowRounded, GUILayout.Height(rowH));

        float tx = rc.x + 12;
        float tagW = 40f;    // 右侧 icon 区域宽度
        float arrowW = 20f;  // 右侧箭头
        float tw = rc.width - 12 - arrowW;           // 内容总宽
        float pathW = tw - tagW;                      // 路径文字宽度

        // 上行：属性标签（如 Scale.x、Rotation.y、Color.a）
        string propLabel = GetPropertyLabel(bb.binding);
        GUI.Label(new Rect(tx, rc.y + 4, pathW, 16), propLabel, _styleOldPath);

        // ★ 显示完整旧路径（而非仅末段），让用户一眼看出原始层级
        string oldNode = bb.oldPath;

        // 新路径 / 状态（下行）：显示 旧名 → 新名
        if (bb.changeType == ChangeType.Deleted)
        {
            // 已删除：三行展示（属性 + 路径 + 红色"节点已删除"信息）
            GUI.Label(new Rect(tx, rc.y + 20, pathW, 16), oldNode, _styleOldPath);
            // 第三行：红色已删除提示
            var prevDel = GUI.color;
            GUI.color = C_Red;
            string delLabel = $"✕ {L("节点已删除 — 该节点在新版 Prefab 中已被移除","Node Deleted — removed in new Prefab")}";
            GUI.Label(new Rect(tx, rc.y + 36, pathW, 16), delLabel, _styleOldPath);
            GUI.color = prevDel;
            // icon 右对齐
            if (_iconDeleted != null)
            {
                var iconRect = new Rect(rc.xMax - arrowW - 20, rc.y + 18, 16, 16);
                GUI.DrawTexture(iconRect, _iconDeleted, ScaleMode.ScaleToFit);
                SetInstantTooltip(iconRect, L("已删除：该节点在新版 Prefab 中已被移除","Deleted: Node removed in new Prefab"));
            }
        }
        else if (bb.changeType == ChangeType.Untraceable)
        {
            // 无法溯源：旧路径红色 + "节点无法溯源"灰色
            float oldW = Mathf.Min(_stylePathRed.CalcSize(new GUIContent(oldNode + " ")).x, pathW * 0.6f);
            GUI.Label(new Rect(tx, rc.y + 20, oldW, 16), oldNode + " ", _stylePathRed);
            var prevGray = GUI.color;
            GUI.color = C_Gray;
            GUI.Label(new Rect(tx + oldW, rc.y + 20, pathW - oldW, 16),
                      $"{ICON_ARROW} {L("节点无法溯源","Untraceable")}", _styleOldPath);
            GUI.color = prevGray;
        }
        else if (bb.changeType == ChangeType.ComponentMissing)
        {
            // 组件缺失：路径正常显示（节点存在） + 第三行黄色显示缺失组件信息
            GUI.Label(new Rect(tx, rc.y + 20, pathW, 16), oldNode, _styleOldPath);
            // 第三行：缺失组件类型 + 属性名（黄色）
            string compType = bb.missingComponentType ?? "Unknown";
            string propName = bb.binding.propertyName ?? "";
            // 去掉 m_ 前缀
            if (propName.StartsWith("m_")) propName = propName.Substring(2);
            string missingLabel = $"⚠ {compType}.{propName} {L("（组件缺失）","(Missing)")}";
            var prevYellow = GUI.color;
            GUI.color = C_Orange;
            GUI.Label(new Rect(tx, rc.y + 36, pathW, 16), missingLabel, _styleOldPath);
            GUI.color = prevYellow;
            // icon 右对齐
            if (_iconCompMissing != null)
            {
                var iconRect = new Rect(rc.xMax - arrowW - 20, rc.y + 18, 16, 16);
                GUI.DrawTexture(iconRect, _iconCompMissing, ScaleMode.ScaleToFit);
                SetInstantTooltip(iconRect, L("组件缺失：节点存在但动画绑定的组件已被移除","Component Missing: Node exists but bound component was removed"));
            }
        }
        else if (!string.IsNullOrEmpty(bb.FinalPath))
        {
            string ctTag = bb.changeType switch
            {
                ChangeType.Renamed         => "[名称更新]",
                ChangeType.Moved           => "[层级变化]",
                ChangeType.RenamedAndMoved => "[改名&层级]",
                _                          => "",
            };
            string srcTag = !string.IsNullOrEmpty(bb.manualPath) ? "[手动]"
                          : bb.source == FixSource.FuzzyMatch    ? "[模糊]"
                          :                                        "";
            string tag = (ctTag + " " + srcTag).Trim();

            string newNode = bb.FinalPath;  // 显示完整新路径，才能看出层级变化

            // 用两段绘制：旧名（红色）+ 新名（绿色，新增段高亮）
            float oldTextW = _stylePathRed.CalcSize(new GUIContent(oldNode + " ")).x;
            float maxOldW = pathW * 0.5f;  // 旧路径最多占一半宽度
            float clampedOldW = Mathf.Min(oldTextW, maxOldW);
            GUI.Label(new Rect(tx, rc.y + 20, clampedOldW, 16), oldNode + " ", _stylePathRed);
            DrawNewPathWithHighlight(
                new Rect(tx + clampedOldW, rc.y + 20, pathW - clampedOldW, 16),
                oldNode, newNode);

            // icon 右对齐（优先显示图标）
            if (!string.IsNullOrEmpty(tag))
            {
                Texture2D tagIcon = bb.changeType switch
                {
                    ChangeType.Renamed         => _iconRenamed,
                    ChangeType.Moved           => _iconMoved,
                    ChangeType.RenamedAndMoved => _iconMoved,
                    _                          => null,
                };
                if (tagIcon != null)
                {
                    var iconRect = new Rect(rc.xMax - arrowW - 20, rc.y + 10, 16, 16);
                    GUI.DrawTexture(iconRect, tagIcon, ScaleMode.ScaleToFit);
                    string tipText = bb.changeType switch
                    {
                        ChangeType.Renamed         => L("名称更新：节点被重命名","Renamed: Node was renamed"),
                        ChangeType.Moved           => L("层级变化：节点在 Prefab 层级中被移动","Moved: Node moved in hierarchy"),
                        ChangeType.RenamedAndMoved => L("改名且层级变化","Renamed & Moved"),
                        _                          => "",
                    };
                    SetInstantTooltip(iconRect, tipText);
                }
            }
        }
        else if (bb.candidates.Count > 0)
        {
            // 有候选但未选择 → 显示 旧名 + … 按钮
            float btnW = 24f;
            GUI.Label(new Rect(tx, rc.y + 20, pathW - btnW - 4, 16),
                      $"{oldNode} {ICON_ARROW} {L("需手动选择...","Manual select...")}", _stylePathOrange);
            Rect btnR = new Rect(rc.xMax - btnW - arrowW, rc.y + 9, btnW, btnW);
            if (GUI.Button(btnR, new GUIContent(ICON_PEN, L("手动选择匹配路径","Select matching path")), _styleMiniBtn))
            {
                var menu = new GenericMenu();
                foreach (var c in bb.candidates)
                {
                    string cap = c;
                    menu.AddItem(new GUIContent(c), false, () => { bb.manualPath = cap; Repaint(); });
                }
                menu.ShowAsContext();
            }
        }
        else
        {
            GUI.Label(new Rect(tx, rc.y + 20, pathW, 16),
                      $"{oldNode} {ICON_ARROW} {L("无法匹配","No Match")}", _stylePathRed);
        }

        // 右侧箭头 ">"
        var prevCol = GUI.color;
        GUI.color = TX_Muted;
        GUI.Label(new Rect(rc.xMax - 18, rc.y + 10, 16, 20), "›", new GUIStyle(EditorStyles.boldLabel)
        {
            fontSize = 16, alignment = TextAnchor.MiddleCenter, normal = { textColor = TX_Muted }
        });
        GUI.color = prevCol;

        // ★ 点击行 → 在 Hierarchy 中选中对应节点
        if (animRoot != null && Event.current.type == EventType.MouseDown
            && rc.Contains(Event.current.mousePosition))
        {
            // 优先用新路径（修复后的目标），其次用旧路径
            string locatePath = bb.FinalPath ?? bb.oldPath;
            if (!string.IsNullOrEmpty(locatePath))
            {
                var target = animRoot.transform.Find(locatePath);
                if (target != null)
                {
                    Selection.activeGameObject = target.gameObject;
                    EditorGUIUtility.PingObject(target.gameObject);
                }
                else
                {
                    // 新路径找不到就试旧路径
                    var fallback = animRoot.transform.Find(bb.oldPath);
                    if (fallback != null)
                    {
                        Selection.activeGameObject = fallback.gameObject;
                        EditorGUIUtility.PingObject(fallback.gameObject);
                    }
                }
            }
            Event.current.Use();
        }

        GUILayout.Space(1);
        EditorGUILayout.EndHorizontal();
    }

    // ══════════════════════════════════════════════════════
    //  底部按钮
    // ══════════════════════════════════════════════════════
    private void DrawBottomButtons()
    {
        DrawHLine();

        // 统计：按节点分组计数（因为修复是按节点路径批量的）
        int totalGroups   = _results.Sum(r => r.broken.GroupBy(b => b.oldPath).Count());
        int selectedGroups = _results.Sum(r => r.broken.GroupBy(b => b.oldPath)
            .Count(g => g.Any(b => b.selected)));
        int fixableGroups = _results.Sum(r => r.broken.GroupBy(b => b.oldPath)
            .Count(g => g.Any(b => b.HasFix && b.selected)));
        bool anyResults   = totalGroups > 0;

        // ── 主操作按钮行（两个按钮等分填满）────────────────
        float btnAreaW = position.width - 16;  // 左右各 8px margin
        float gap = 4f;
        float btnW1 = (btnAreaW - gap) * 0.40f;   // 扫描 40%
        float btnW2 = (btnAreaW - gap) * 0.60f;   // 应用修复 60%

        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            bool showScanAnim = _scanning || EditorApplication.timeSinceStartup < _scanEndTime;
            if (showScanAnim)
            {
                // 扫描中：显示雪碧图帧动画
                GUI.enabled = false;

                // 先用空内容占位拿到按钮区域
                var scanningTip = L("正在扫描动画路径...","Scanning animation paths...");
                GUILayout.Button(GUIContent.none, _styleBtn,
                    GUILayout.Width(btnW1), GUILayout.Height(32));
                var btnRect = GUILayoutUtility.GetLastRect();

                if (_scanSpriteSheet != null)
                {
                    // 计算当前帧在雪碧图中的 UV（左上角为原点，UV 翻转 Y）
                    int frame = _spinnerFrame % SCAN_SPRITE_TOTAL;
                    int col = frame % SCAN_SPRITE_COLS;
                    int row = frame / SCAN_SPRITE_COLS;
                    float u  = (float)col / SCAN_SPRITE_COLS;
                    float v  = 1f - (float)(row + 1) / SCAN_SPRITE_ROWS;  // UV Y 翻转
                    float uw = 1f / SCAN_SPRITE_COLS;
                    float vh = 1f / SCAN_SPRITE_ROWS;
                    Rect uvRect = new Rect(u, v, uw, vh);

                    // 在按钮中央绘制 28×28 的帧
                    float iconSize = 28f;
                    Rect iconRect = new Rect(
                        btnRect.x + (btnRect.width - iconSize) * 0.5f,
                        btnRect.y + (btnRect.height - iconSize) * 0.5f,
                        iconSize, iconSize);
                    GUI.DrawTextureWithTexCoords(iconRect, _scanSpriteSheet, uvRect);
                }
                else if (_iconScanning != null)
                {
                    // fallback：静态图标
                    float iconSize = 28f;
                    Rect iconRect = new Rect(
                        btnRect.x + (btnRect.width - iconSize) * 0.5f,
                        btnRect.y + (btnRect.height - iconSize) * 0.5f,
                        iconSize, iconSize);
                    GUI.DrawTexture(iconRect, _iconScanning, ScaleMode.ScaleToFit);
                }
                else
                {
                    GUI.Label(btnRect, "⏳", _styleBtn);
                }

                GUI.enabled = true;

                // 驱动动画刷新（40ms/帧 ≈ 25fps）
                if (EditorApplication.timeSinceStartup - _spinnerTimer > 0.04)
                {
                    _spinnerTimer = EditorApplication.timeSinceStartup;
                    _spinnerFrame++;
                    Repaint();
                }
            }
            else
            {
                bool canScan = _targetPrefab != null || FindBestScanTarget() != null;
                GUI.enabled = canScan;
                var scanContent = _iconScan != null
                    ? new GUIContent(" SCAN", _iconScan, L("扫描 Prefab 上所有 AnimationClip 的失效路径绑定","Scan all broken AnimationClip path bindings"))
                    : new GUIContent("⚙ SCAN", L("扫描 Prefab 上所有 AnimationClip 的失效路径绑定","Scan all broken AnimationClip path bindings"));
                if (GUILayout.Button(scanContent, _styleBtn,
                    GUILayout.Width(btnW1), GUILayout.Height(32)))
                    RunScan();
                GUI.enabled = true;
            }
            GUI.enabled = true;

            GUILayout.Space(gap);

            // 应用修复（icon + APPLY 文字）
            GUI.enabled = selectedGroups > 0 && !showScanAnim;
            string applyText = selectedGroups > 0
                ? $"APPLY  {selectedGroups}/{totalGroups}"
                : "APPLY";
            var applyContent = _iconApply != null
                ? new GUIContent(" " + applyText, _iconApply, L("将选中的路径修复写入 AnimationClip（支持 Undo）","Apply selected fixes to AnimationClip (Undo supported)"))
                : new GUIContent("✓ " + applyText, L("将选中的路径修复写入 AnimationClip（支持 Undo）","Apply selected fixes to AnimationClip (Undo supported)"));
            if (GUILayout.Button(applyContent, _styleBtnPrimary,
                GUILayout.Width(btnW2), GUILayout.Height(32)))
                ApplyAllFixes();
            GUI.enabled = true;

            GUILayout.Space(8);
        }
        GUILayout.Space(4);

        // ── 底部工具栏 ────────────────────────────────────
        DrawHLine();
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(4);
            var settingContent = _iconSetting != null
                ? new GUIContent(_iconSetting, "设置")
                : new GUIContent("⚙", "设置");
            if (GUILayout.Button(settingContent, GUIStyle.none,
                GUILayout.Width(18), GUILayout.Height(18)))
            {
                _showSettingsMenu = true;
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label("v1.0.0", _styleVersionLabel);
            GUILayout.Space(8);
        }
        GUILayout.Space(4);
    }

    /// <summary>设置所有 binding 的选中状态</summary>
    private void SetAllSelected(bool value)
    {
        foreach (var cr in _results)
            foreach (var bb in cr.broken)
                bb.selected = value;
        Repaint();
    }

    // ══════════════════════════════════════════════════════
    //  状态栏
    // ══════════════════════════════════════════════════════

    // ── 设置菜单（全屏覆盖层）──────────────────────────
    private void DrawSettingsMenu()
    {
        var fullRect = new Rect(0, 0, position.width, position.height);
        // 全屏暗色背景
        GUI.DrawTexture(fullRect, _texBase);

        float pad = 12f;
        float headerH = 40f;

        // ── 标题栏：MENU + × 关闭 ──
        GUI.Label(new Rect(0, 8, position.width, headerH), "MENU", _styleMenuTitle);
        Rect closeRect = new Rect(position.width - 36, 12, 24, 24);
        if (GUI.Button(closeRect, new GUIContent("✕", L("关闭设置","Close")), _styleMiniBtn))
            _showSettingsMenu = false;

        float y = headerH + 16;
        float itemH = 56f;
        float itemW = position.width - pad * 2;

        // ── 菜单项 ──
        string[][] items = new string[][]
        {
            new[] { "↑", L("检查更新","Check Update"),  L("管理更新","Manage updates") },
            new[] { "≡", L("语言设置","Language"),       _settingsLang == 0 ? "English" : "中文" },
            new[] { "i", L("关于","About"),              L("更多信息","More info") },
        };

        bool anyHover = false;
        for (int i = 0; i < items.Length; i++)
        {
            Rect itemRect = new Rect(pad, y, itemW, itemH);
            bool hover = itemRect.Contains(Event.current.mousePosition);
            if (hover) anyHover = true;

            // ── 整个底板都是热区：背景 + 悬浮高亮 ──
            // ── 整个底板：九宫格圆角背景 + 悬浮高亮 ──
            GUI.Box(itemRect, GUIContent.none, hover ? _styleMenuItemHover : _styleCardRounded);

            GUI.Label(new Rect(itemRect.x + 12, itemRect.y + 8, 32, 32), items[i][0], _styleMenuIcon);
            GUI.Label(new Rect(itemRect.x + 52, itemRect.y + 8, itemW - 60, 22), items[i][1], _styleMenuItem);
            GUI.Label(new Rect(itemRect.x + 52, itemRect.y + 30, itemW - 60, 16), items[i][2], _styleMenuSub);

            // ── 手型光标，提示整行可点击 ──
            EditorGUIUtility.AddCursorRect(itemRect, MouseCursor.Link);

            // ── 点击检测：直接用 MouseDown，避免与 GUI.Box 事件冲突 ──
            if (Event.current.type == EventType.MouseDown && itemRect.Contains(Event.current.mousePosition))
            {
                Event.current.Use();
                switch (i)
                {
                    case 0:
                        EditorUtility.DisplayDialog(L("检查更新","Check Update"),
                            L("当前版本 v1.0.0\n暂无可用更新。","Current version v1.0.0\nNo updates available."),
                            L("确定","OK"));
                        break;
                    case 1:
                        _settingsLang = _settingsLang == 0 ? 1 : 0;
                        Repaint();
                        break;
                    case 2:
                        EditorUtility.DisplayDialog(L("关于 URAFix","About URAFix"),
                            "URAFix v1.0.0\nAnimation Path Repair Expert\n\n" +
                            L("自动检测并修复 AnimationClip 中的失效路径绑定。\n支持 SVN 历史对比、节点恢复、模糊匹配。",
                              "Automatically detect and repair broken AnimationClip path bindings.\nSupports SVN history diff, node restore, and fuzzy matching."),
                            L("确定","OK"));
                        break;
                }
            }

            y += itemH + 6;
        }
        // ── 持续刷新，保证悬浮态实时响应 ──
        if (anyHover && Event.current.type == EventType.Repaint)
            Repaint();

        // ── 底部信息 ──
        GUI.Label(new Rect(pad, position.height - 30, 100, 20), "URAFix", _styleMenuSub);
        GUI.Label(new Rect(position.width - 70, position.height - 30, 60, 20), "v1.0.0", _styleVersionLabel);

        // 拦截所有点击，不穿透到下层（但不关闭菜单）
        if (Event.current.type == EventType.MouseDown)
            Event.current.Use();
    }
    private void DrawStatusBar()
    {
        if (string.IsNullOrEmpty(_statusMsg)) return;
        var prev = GUI.color;
        GUI.color = _statusCol;
        GUILayout.Label(_statusMsg, _styleStatusBar);
        GUI.color = prev;
    }

    // ══════════════════════════════════════════════════════
    //  分隔线（★ 纹理 Box，不用 DrawRect）
    // ══════════════════════════════════════════════════════
    private void DrawHLine()
    {
        GUILayout.Space(2);
        GUI.Box(EditorGUILayout.GetControlRect(false, 1), GUIContent.none, _styleHLine);
        GUILayout.Space(2);
    }

    /// <summary>
    /// 自动定位最佳扫描目标：
    /// 1. Prefab Mode → 直接用 Prefab 根节点
    /// 2. 有 Selection → 向上找到 Prefab 根 / 带 Animator 的最高节点
    /// 3. 都没有 → null
    /// </summary>
    private GameObject FindBestScanTarget()
    {
        // ★ Prefab Mode 优先：直接拿 Prefab 根节点
        var prefabStage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
        if (prefabStage != null)
            return prefabStage.prefabContentsRoot;

        // ★ 有 Selection：向上找到 Prefab 根 / 最高带 Animator 的节点
        var sel = Selection.activeGameObject;
        if (sel == null) return null;

        // 尝试获取 Prefab 根
        var prefabRoot = PrefabUtility.GetOutermostPrefabInstanceRoot(sel);
        if (prefabRoot != null) return prefabRoot;

        // 没有 Prefab 实例信息，向上找带 Animator 的最高节点
        Transform cur = sel.transform;
        GameObject best = sel;
        while (cur.parent != null)
        {
            cur = cur.parent;
            if (cur.GetComponent<Animator>() != null)
                best = cur.gameObject;
        }
        // 如果根节点有 Animator，返回根
        if (cur.GetComponent<Animator>() != null)
            return cur.gameObject;
        // 否则返回找到的最高带 Animator 的节点，或者直接返回层级最顶层
        return best == sel ? cur.gameObject : best;
    }

    // ══════════════════════════════════════════════════════
    //  扫描逻辑
    // ══════════════════════════════════════════════════════
    private void RunScan(bool preserveFoldState = false)
    {
        // 确定扫描目标：优先用目标对象，否则自动定位 Prefab 根节点
        GameObject scanTarget = _targetPrefab;
        if (scanTarget == null)
            scanTarget = FindBestScanTarget();
        if (scanTarget == null)
        {
            SetStatus(L("请在 Hierarchy 中选择一个 Prefab，或拖入「目标对象」","Select a Prefab in Hierarchy, or drag into Target field"), C_Orange);
            return;
        }

        _results.Clear(); _deletedNodes.Clear(); _componentMissingInfos.Clear();
        if (!preserveFoldState) { _foldouts.Clear(); _groupFoldouts.Clear(); }
        // ★ _restoredPaths 不清除，保留恢复标记直到用户手动清除
        _scanning = true;
        _spinnerFrame = 0;
        _spinnerTimer = EditorApplication.timeSinceStartup;
        SetStatusQuiet(L("扫描中...","Scanning..."), TX_Sub);
        Repaint();

        // ★ 用 delayCall 链式分步执行扫描，让 OnGUI 有机会重绘动画
        _asyncScanTarget = scanTarget;
        _asyncScanStep = 0;
        _asyncPreserveFoldState = preserveFoldState;
        _asyncClipQueue = null;
        _asyncClipRootMap = null;
        // 注册 update 仅用于驱动动画重绘（不做扫描逻辑）
        EditorApplication.update += ScanAnimRepaint;
        // 用 delayCall 链式推进扫描步骤
        EditorApplication.delayCall += AsyncScanTick;
    }

    /// <summary>仅驱动动画重绘的 update 回调</summary>
    private void ScanAnimRepaint()
    {
        if (this != null) this.Repaint();
        // 扫描结束且动画延续时间已过，取消注册
        if (!_scanning && EditorApplication.timeSinceStartup >= _scanEndTime)
        {
            EditorApplication.update -= ScanAnimRepaint;
            if (this != null) this.Repaint();
        }
    }

    // ── 异步扫描状态 ──
    private GameObject _asyncScanTarget;
    private int _asyncScanStep;
    private bool _asyncPreserveFoldState;
    private List<KeyValuePair<AnimationClip, GameObject>> _asyncClipQueue;
    private Dictionary<AnimationClip, GameObject> _asyncClipRootMap;
    private int _asyncClipIndex;

    /// <summary>每次 delayCall 推进一步扫描，完成后链式调用下一步</summary>
    private void AsyncScanTick()
    {
        // 安全检查
        if (_asyncScanTarget == null)
        {
            FinishAsyncScan();
            return;
        }

        switch (_asyncScanStep)
        {
            case 0:
                // Step 0: 收集路径和 clip
                _allPrefabPaths.Clear();
                CollectChildPaths(_asyncScanTarget.transform, "", _allPrefabPaths);
                _asyncClipRootMap = CollectAllClipsWithRoots(_asyncScanTarget);
                if (_asyncClipRootMap.Count == 0)
                {
                    SetStatus(L("未找到任何 AnimationClip","No AnimationClip found"), C_Orange);
                    FinishAsyncScan();
                    return;
                }
                _lastScanTarget = _asyncScanTarget;
                _asyncClipQueue = new List<KeyValuePair<AnimationClip, GameObject>>(_asyncClipRootMap);
                _asyncClipIndex = 0;
                _asyncScanStep = 1;
                EditorApplication.delayCall += AsyncScanTick;
                break;

            case 1:
                // Step 1: 每次分析一批 clip（最多 2 个）
                int batch = Mathf.Min(2, _asyncClipQueue.Count - _asyncClipIndex);
                for (int i = 0; i < batch; i++)
                {
                    var kv = _asyncClipQueue[_asyncClipIndex++];
                    var cr = AnalyzeClip(kv.Key, kv.Value);
                    if (cr.broken.Count > 0) _results.Add(cr);
                }
                SetStatusQuiet(L($"扫描中... ({_asyncClipIndex}/{_asyncClipQueue.Count})",
                            $"Scanning... ({_asyncClipIndex}/{_asyncClipQueue.Count})"), TX_Sub);
                if (_asyncClipIndex >= _asyncClipQueue.Count)
                    _asyncScanStep = 2;
                EditorApplication.delayCall += AsyncScanTick;
                break;

            case 2:
                // Step 2: SVN Prefab diff
                TrySvnPrefabDiff();
                _asyncClipIndex = 0;
                _asyncScanStep = 3;
                EditorApplication.delayCall += AsyncScanTick;
                break;

            case 3:
                // Step 3: SVN anim diff（每次处理 2 个 clip）
                {
                    int svnBatch = Mathf.Min(2, _results.Count - _asyncClipIndex);
                    for (int i = 0; i < svnBatch; i++)
                        TrySvnAnimDiff(_results[_asyncClipIndex++]);
                    if (_asyncClipIndex >= _results.Count)
                    {
                        _asyncClipIndex = 0;
                        _asyncScanStep = 4;
                    }
                }
                EditorApplication.delayCall += AsyncScanTick;
                break;

            case 4:
                // Step 4: Prefab 同名匹配兜底
                foreach (var cr in _results) TryPrefabPathMatch(cr);
                _asyncScanStep = 5;
                EditorApplication.delayCall += AsyncScanTick;
                break;

            case 5:
                // Step 5: 兜底分类 + 组件缺失收集 + 后处理
                RunScanPostProcess(_asyncClipRootMap);
                FinishAsyncScan();
                break;
        }
    }

    private void FinishAsyncScan()
    {
        _scanning = false;
        _asyncScanTarget = null;
        _asyncClipQueue = null;
        _asyncClipRootMap = null;
        // 扫描结束后保持动画播放一段时间，确保用户能看到
        double elapsed = EditorApplication.timeSinceStartup - _spinnerTimer;
        if (elapsed < SCAN_ANIM_MIN)
            _scanEndTime = EditorApplication.timeSinceStartup + (SCAN_ANIM_MIN - elapsed);
        else
        {
            _scanEndTime = 0;
            EditorApplication.update -= ScanAnimRepaint;
        }
    }

    private void RunScanInternal(GameObject scanTarget)
    {
        _allPrefabPaths.Clear();
        CollectChildPaths(scanTarget.transform, "", _allPrefabPaths);

        var clipRootMap = CollectAllClipsWithRoots(scanTarget);
        if (clipRootMap.Count == 0)
        {
            SetStatus(L("未找到任何 AnimationClip","No AnimationClip found"), C_Orange);
            _scanning = false;
            Repaint();
            return;
        }

        // 缓存当前扫描目标，供后续 PrefabDiff 等流程使用
        _lastScanTarget = scanTarget;

        foreach (var kv in clipRootMap)
        {
            var cr = AnalyzeClip(kv.Key, kv.Value);
            if (cr.broken.Count > 0) _results.Add(cr);
        }

        // ★ 1. SVN Prefab fileID 对比（精确追踪改名+移动）
        TrySvnPrefabDiff();

        // ★ 2. SVN .anim diff 推断（补充：.anim 本身路径变化的情况）
        foreach (var cr in _results) TrySvnAnimDiff(cr);

        // ★ 3. Prefab 同名匹配兜底（无需 SVN，处理层级移动但未改名的情况）
        foreach (var cr in _results) TryPrefabPathMatch(cr);

        RunScanPostProcess(clipRootMap);

        _scanning = false;
        Repaint();
    }

    /// <summary>扫描后处理：兜底分类、组件缺失收集、过滤、状态更新</summary>
    private void RunScanPostProcess(Dictionary<AnimationClip, GameObject> clipRootMap)
    {
        // ★ 3.5 兜底：三个策略都未匹配到的 binding，若节点确实不存在，标为 Untraceable
        foreach (var cr in _results)
        {
            foreach (var bb in cr.broken)
            {
                if (bb.changeType == ChangeType.Unknown
                    && string.IsNullOrEmpty(bb.suggestedPath)
                    && string.IsNullOrEmpty(bb.manualPath)
                    && bb.candidates.Count == 0)
                {
                    // 节点在当前层级中不存在且无匹配 → 标记为无法溯源
                    if (cr.animRoot == null || cr.animRoot.transform.Find(bb.oldPath) == null)
                        bb.changeType = ChangeType.Untraceable;
                }
            }
        }

        // ★ 3.6 收集组件缺失信息（用于弹窗预览）
        foreach (var cr in _results)
        {
            foreach (var bb in cr.broken)
            {
                if (bb.changeType != ChangeType.ComponentMissing) continue;
                string infoKey = $"{bb.oldPath}::{bb.missingComponentType}";
                var existing = _componentMissingInfos.Find(
                    c => c.nodePath == bb.oldPath && c.componentType == bb.missingComponentType);
                if (existing == null)
                {
                    existing = new ComponentMissingInfo
                    {
                        nodePath      = bb.oldPath,
                        componentType = bb.missingComponentType,
                        clip          = cr.clip,
                        animRoot      = cr.animRoot,
                    };
                    _componentMissingInfos.Add(existing);
                }
                string propLabel = GetPropertyLabel(bb.binding);
                if (!existing.missingProperties.Contains(propLabel))
                    existing.missingProperties.Add(propLabel);
            }
        }

        // ★ 4. 把仍有恢复标记的 oldPath 注入回结果，保证 UI 能显示"已恢复"提示行
        if (_restoredPaths.Count > 0)
        {
            // 收集已经在结果中出现过的 oldPath
            var existingPaths = new HashSet<string>();
            foreach (var cr in _results)
                foreach (var bb in cr.broken)
                    existingPaths.Add(bb.oldPath);

            // 对不在结果中的已恢复路径，创建占位 binding
            foreach (string restoredPath in _restoredPaths)
            {
                if (existingPaths.Contains(restoredPath)) continue;

                // 找一个相关的 clip（从 _deletedNodes 或任意 clip）
                AnimationClip placeholderClip = _results.Count > 0 ? _results[0].clip : clipRootMap.Keys.First();
                var existingCr = _results.Find(r => r.clip == placeholderClip);
                if (existingCr == null)
                {
                    existingCr = new ClipResult { clip = placeholderClip, assetPath = AssetDatabase.GetAssetPath(placeholderClip) };
                    _results.Add(existingCr);
                }

                existingCr.broken.Add(new BrokenBinding
                {
                    clip       = placeholderClip,
                    binding    = default,
                    oldPath    = restoredPath,
                    changeType = ChangeType.Deleted,
                    source     = FixSource.SvnDiff,
                    selected   = false,
                });
            }
        }

        // ★ 5. 过滤：如果一个 clip 的所有 broken binding 都是 Untraceable，
        //       说明是通用动画复用到不匹配的节点上，直接隐藏不显示
        _results.RemoveAll(cr => cr.broken.Count > 0
            && cr.broken.All(b => b.changeType == ChangeType.Untraceable));

        int tot = _results.Sum(r => r.broken.Count);
        SetStatus(tot == 0 ? L("扫描完成。所有路径均有效！","Scan complete. All paths valid!") : L($"扫描完成。找到 {tot} 个无效绑定。",$"Scan complete. Found {tot} invalid binding(s)."),
                  tot == 0 ? C_Green : TX_Sub);

        // ★ 扫描完成后默认全不选，让用户主动确认再修复
        SetAllSelected(false);

        // ★ clip 超过 3 条时，默认收起所有卡片，避免信息过载（自动重扫时保留原状态）
        if (_results.Count > 3 && !_asyncPreserveFoldState)
        {
            foreach (var cr in _results)
                _foldouts[cr.clip] = false;
        }

        Repaint();
    }

    /// <summary>
    /// 收集所有 AnimationClip，同时建立 clip → 所属 Animator/Animation 的 GameObject 映射。
    /// 如果同一个 clip 被多个 Animator 引用，以最先找到的为准。
    /// </summary>
    private Dictionary<AnimationClip, GameObject> CollectAllClipsWithRoots(GameObject root)
    {
        var map = new Dictionary<AnimationClip, GameObject>();
        foreach (var a in root.GetComponentsInChildren<Animator>(true))
        {
            if (a.runtimeAnimatorController == null) continue;
            foreach (var c in a.runtimeAnimatorController.animationClips)
                if (c != null && !map.ContainsKey(c)) map[c] = a.gameObject;
        }
        foreach (var a in root.GetComponentsInChildren<Animation>(true))
            foreach (AnimationState s in a)
                if (s?.clip != null && !map.ContainsKey(s.clip)) map[s.clip] = a.gameObject;
        return map;
    }

    private GameObject GetAnimatorRoot(GameObject prefab)
    {
        var a = prefab.GetComponentInChildren<Animator>(true);
        return a != null ? a.gameObject : prefab;
    }

    private ClipResult AnalyzeClip(AnimationClip clip, GameObject animRoot)
    {
        var cr = new ClipResult { clip = clip, assetPath = AssetDatabase.GetAssetPath(clip), animRoot = animRoot };
        var bindings = AnimationUtility.GetCurveBindings(clip)
            .Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip));
        foreach (var b in bindings)
        {
            // ★ path 为空串表示绑定在 animRoot 自身，始终有效
            if (string.IsNullOrEmpty(b.path)) continue;
            Transform node = animRoot != null ? animRoot.transform.Find(b.path) : null;
            bool pathValid = node != null;
            if (!pathValid)
            {
                cr.broken.Add(new BrokenBinding { clip = clip, binding = b, oldPath = b.path });
            }
            else
            {
                // ★ 路径有效但组件可能已被删除（如 CanvasGroup 被移除但节点还在）
                // 排除 GameObject（m_IsActive）和 Transform/RectTransform 等始终存在的类型
                if (b.type != null
                    && b.type != typeof(GameObject)
                    && b.type != typeof(Transform)
                    && b.type != typeof(RectTransform)
                    && node.GetComponent(b.type) == null)
                {
                    cr.broken.Add(new BrokenBinding
                    {
                        clip                 = clip,
                        binding              = b,
                        oldPath              = b.path,
                        changeType           = ChangeType.ComponentMissing,
                        missingComponentType = b.type.Name,
                        selected             = false,  // 组件缺失默认不选中，需用户通过弹窗决定
                    });
                }
            }
        }
        return cr;
    }

    // ══════════════════════════════════════════════════════
    //  SVN Prefab fileID 对比（精确追踪改名+移动）
    //  对比 .anim 最后修改版本时的 Prefab 和当前 Prefab
    //  通过 fileID 追踪节点改名/移动，建立旧路径→新路径映射
    // ══════════════════════════════════════════════════════
    private void TrySvnPrefabDiff()
    {
        if (string.IsNullOrEmpty(_svnExeResolved))
        { UnityEngine.Debug.Log("[URAFix] PrefabDiff: skipped - no svn exe"); return; }

        string prefabAssetPath = AssetDatabase.GetAssetPath(_lastScanTarget);
        if (string.IsNullOrEmpty(prefabAssetPath))
            prefabAssetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(_lastScanTarget);
        if (string.IsNullOrEmpty(prefabAssetPath))
        {
            // 最后兜底：通过 source 对象获取
            var srcObj = PrefabUtility.GetCorrespondingObjectFromSource(_lastScanTarget);
            if (srcObj != null)
                prefabAssetPath = AssetDatabase.GetAssetPath(srcObj);
        }
        if (string.IsNullOrEmpty(prefabAssetPath))
        {
            // 终极兜底：通过名字在 AssetDatabase 里搜索
            string[] guids = AssetDatabase.FindAssets($"t:Prefab {_lastScanTarget.name}");
            foreach (string g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (Path.GetFileNameWithoutExtension(p) == _lastScanTarget.name)
                { prefabAssetPath = p; break; }
            }
        }
        if (string.IsNullOrEmpty(prefabAssetPath))
        { UnityEngine.Debug.Log("[URAFix] PrefabDiff: skipped - no prefab asset path"); return; }

        UnityEngine.Debug.Log($"[URAFix] PrefabDiff: prefab = {prefabAssetPath}");
        string prefabFullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", prefabAssetPath));

        // 找所有失效 clip 中最早的 Last Changed Rev → 用那个版本的 Prefab 做对比
        long oldestRev = long.MaxValue;
        foreach (var cr in _results)
        {
            if (string.IsNullOrEmpty(cr.assetPath)) continue;
            string animFull = Path.GetFullPath(Path.Combine(Application.dataPath, "..", cr.assetPath));
            long rev = GetSvnLastChangedRev(animFull);
            if (rev > 0 && rev < oldestRev) oldestRev = rev;
        }
        if (oldestRev == long.MaxValue) return;

        UnityEngine.Debug.Log($"[URAFix] PrefabDiff: using anim rev {oldestRev} for prefab comparison");

        // 拿旧版 Prefab YAML
        string oldPrefabYaml = SvnCatRev(prefabFullPath, oldestRev, out string prefabSvnErr);
        if (oldPrefabYaml == null)
        { UnityEngine.Debug.Log($"[URAFix] PrefabDiff: failed to get old prefab - {prefabSvnErr}"); return; }

        // 拿当前 Prefab YAML
        string curPrefabYaml;
        try { curPrefabYaml = File.ReadAllText(prefabFullPath); }
        catch { return; }

        // 解析 fileID → 全路径 映射
        var oldMap = ParsePrefabFileIdPaths(oldPrefabYaml);
        var curMap = ParsePrefabFileIdPaths(curPrefabYaml);

        UnityEngine.Debug.Log($"[URAFix] PrefabDiff: oldMap={oldMap.Count} entries, curMap={curMap.Count} entries");

        // 建立 旧路径 → 新路径 映射 + 变化类型
        var pathRemap   = new Dictionary<string, string>();
        var changeTypes = new Dictionary<string, ChangeType>();
        // 记录已删除的旧路径（旧版有、新版 fileID 消失）
        var deletedPaths   = new HashSet<string>();
        var deletedFileIds = new HashSet<string>();  // 对应的 fileID

        foreach (var kvp in oldMap)
        {
            string fid     = kvp.Key;
            string oldPath = kvp.Value;

            if (!curMap.TryGetValue(fid, out string newPath))
            {
                // fileID 在新版不存在 → 节点已删除
                deletedPaths.Add(oldPath);
                deletedFileIds.Add(fid);
                continue;
            }

            if (oldPath == newPath) continue;  // 无变化

            if (!pathRemap.ContainsKey(oldPath))
            {
                pathRemap[oldPath] = newPath;

                // 判断变化类型
                string oldLeaf   = LastSegment(oldPath);
                string newLeaf   = LastSegment(newPath);
                string oldParent = ParentPath(oldPath);
                string newParent = ParentPath(newPath);
                bool   nameChanged  = oldLeaf != newLeaf;
                bool   levelChanged = oldParent != newParent;

                if (nameChanged && levelChanged)
                    changeTypes[oldPath] = ChangeType.RenamedAndMoved;
                else if (nameChanged)
                    changeTypes[oldPath] = ChangeType.Renamed;
                else
                    changeTypes[oldPath] = ChangeType.Moved;
            }
        }

        UnityEngine.Debug.Log($"[URAFix] PrefabDiff: pathRemap={pathRemap.Count}, deleted={deletedPaths.Count}");

        // ★ 收集被删除节点的详细信息（用于恢复预览）
        _deletedNodes.Clear();
        if (deletedPaths.Count > 0)
        {
            // 缓存旧版 Prefab，恢复时复用
            _cachedOldPrefabYaml = oldPrefabYaml;
            _cachedOldPrefabRev  = oldestRev;
            _cachedPrefabFullPath = prefabFullPath;

            // 解析旧版 Prefab 中被删除节点的组件信息
            var deletedNodeDetails = ParseDeletedNodeComponents(oldPrefabYaml, deletedFileIds);

            // 解析旧版 Prefab 中每个节点的 sibling index
            var siblingIndices = ParseSiblingIndices(oldPrefabYaml);

            // 获取 SVN 提交人信息
            string oldAuthor = GetSvnRevAuthor(prefabFullPath, oldestRev);
            var curInfo = GetSvnCurrentInfo(prefabFullPath);

            foreach (var kvp in deletedNodeDetails)
            {
                string fid  = kvp.Key;
                var    info = kvp.Value;
                if (oldMap.TryGetValue(fid, out string path))
                {
                    info.oldPath    = path;
                    info.parentPath = ParentPath(path);
                    info.fileId     = fid;
                    info.svnRev     = oldestRev;
                    info.oldRevAuthor = oldAuthor;
                    info.newRevAuthor = curInfo.author;
                    info.newRev       = curInfo.rev;
                    if (siblingIndices.TryGetValue(fid, out int si))
                        info.siblingIndex = si;
                    _deletedNodes.Add(info);
                }
            }
            UnityEngine.Debug.Log($"[URAFix] PrefabDiff: collected {_deletedNodes.Count} deleted node details");
        }

        // 应用映射到所有失效 binding
        foreach (var cr in _results)
        {
            cr.svnSuccess = true;
            foreach (var bb in cr.broken)
            {
                if (bb.source != FixSource.None) continue;

                if (deletedPaths.Contains(bb.oldPath))
                {
                    bb.changeType = ChangeType.Deleted;
                    bb.source     = FixSource.SvnDiff;
                    bb.selected   = false;  // 已删除的节点无法修复，默认不选
                    continue;
                }

                if (pathRemap.TryGetValue(bb.oldPath, out string mapped) && mapped != bb.oldPath)
                {
                    bb.suggestedPath = mapped;
                    bb.source        = FixSource.SvnDiff;
                    bb.changeType    = changeTypes.TryGetValue(bb.oldPath, out var ct)
                                        ? ct : ChangeType.Unknown;
                }
            }
        }
    }

    /// <summary>
    /// 解析 Prefab YAML，提取每个 GameObject 的 fileID 和完整层级路径
    /// </summary>
    private Dictionary<string, string> ParsePrefabFileIdPaths(string yaml)
    {
        // 1. 解析所有 GameObject：fileID → name
        // 2. 解析所有 Transform/RectTransform：找到 m_GameObject fileID → m_Father fileID
        // 3. 重建层级路径

        var goNames     = new Dictionary<string, string>();  // go-fileID → name
        var tfToGo      = new Dictionary<string, string>();  // tf-fileID → go-fileID
        var tfParent    = new Dictionary<string, string>();  // tf-fileID → parent-tf-fileID
        var goToTf      = new Dictionary<string, string>();  // go-fileID → tf-fileID

        string currentObjId = null;
        int    currentClass = 0;
        string pendingGoRef = null;
        string pendingFather = null;
        string pendingName  = null;

        var lines = yaml.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];

            // 新对象头: --- !u!{classID} &{fileID}
            var mHdr = Regex.Match(line, @"^--- !u!(\d+) &(\d+)");
            if (mHdr.Success)
            {
                // 保存上一个对象
                FlushPrefabObj(currentClass, currentObjId, pendingName, pendingGoRef, pendingFather,
                               goNames, tfToGo, tfParent, goToTf);
                currentClass = int.Parse(mHdr.Groups[1].Value);
                currentObjId = mHdr.Groups[2].Value;
                pendingName = null; pendingGoRef = null; pendingFather = null;
                continue;
            }

            // m_Name: xxx（GameObject classID=1）
            if (currentClass == 1)
            {
                var mn = Regex.Match(line, @"^\s+m_Name:\s*(.+)");
                if (mn.Success) { pendingName = mn.Groups[1].Value.Trim(); continue; }
            }

            // Transform(4) / RectTransform(224)
            if (currentClass == 4 || currentClass == 224)
            {
                var mg = Regex.Match(line, @"m_GameObject:\s*\{fileID:\s*(\d+)");
                if (mg.Success) { pendingGoRef = mg.Groups[1].Value; continue; }

                var mf = Regex.Match(line, @"m_Father:\s*\{fileID:\s*(\d+)");
                if (mf.Success) { pendingFather = mf.Groups[1].Value; continue; }
            }
        }
        // 最后一个对象
        FlushPrefabObj(currentClass, currentObjId, pendingName, pendingGoRef, pendingFather,
                       goNames, tfToGo, tfParent, goToTf);

        // 重建路径: go-fileID → 完整路径
        var result = new Dictionary<string, string>();
        foreach (var kvp in goNames)
        {
            string goId = kvp.Key;
            string path = BuildPath(goId, goNames, goToTf, tfParent, tfToGo);
            if (!string.IsNullOrEmpty(path))
                result[goId] = path;
        }
        return result;
    }

    private void FlushPrefabObj(int cls, string id, string name, string goRef, string father,
        Dictionary<string, string> goNames,
        Dictionary<string, string> tfToGo,
        Dictionary<string, string> tfParent,
        Dictionary<string, string> goToTf)
    {
        if (id == null) return;
        if (cls == 1 && name != null)
            goNames[id] = name;
        if ((cls == 4 || cls == 224) && goRef != null)
        {
            tfToGo[id] = goRef;
            goToTf[goRef] = id;
            if (father != null && father != "0")
                tfParent[id] = father;
        }
    }

    /// <summary>
    /// 解析 Prefab YAML 中每个 Transform/RectTransform 的 m_Children 列表，
    /// 返回 go-fileID → siblingIndex 映射
    /// </summary>
    private Dictionary<string, int> ParseSiblingIndices(string yaml)
    {
        var tfToGo      = new Dictionary<string, string>();
        var tfChildren  = new Dictionary<string, List<string>>();

        string currentObjId = null;
        int    currentClass = 0;
        string pendingGoRef = null;
        bool   inChildren   = false;
        List<string> pendingChildList = null;

        var lines = yaml.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];

            var mHdr = Regex.Match(line, @"^--- !u!(\d+) &(\d+)");
            if (mHdr.Success)
            {
                // Flush
                if (currentObjId != null && (currentClass == 4 || currentClass == 224))
                {
                    if (pendingGoRef != null) tfToGo[currentObjId] = pendingGoRef;
                    if (pendingChildList != null) tfChildren[currentObjId] = pendingChildList;
                }
                currentClass = int.Parse(mHdr.Groups[1].Value);
                currentObjId = mHdr.Groups[2].Value;
                pendingGoRef = null; inChildren = false; pendingChildList = null;
                continue;
            }

            if (currentClass != 4 && currentClass != 224) continue;

            var mg = Regex.Match(line, @"m_GameObject:\s*\{fileID:\s*(\d+)");
            if (mg.Success) { pendingGoRef = mg.Groups[1].Value; continue; }

            if (Regex.IsMatch(line, @"^\s+m_Children:"))
            {
                inChildren = true;
                pendingChildList = new List<string>();
                if (line.Contains("[]")) { inChildren = false; }
                continue;
            }

            if (inChildren)
            {
                var mc = Regex.Match(line, @"\{fileID:\s*(\d+)\}");
                if (mc.Success) { pendingChildList.Add(mc.Groups[1].Value); continue; }
                if (!line.TrimStart().StartsWith("-")) inChildren = false;
            }
        }
        // Flush 最后一个
        if (currentObjId != null && (currentClass == 4 || currentClass == 224))
        {
            if (pendingGoRef != null) tfToGo[currentObjId] = pendingGoRef;
            if (pendingChildList != null) tfChildren[currentObjId] = pendingChildList;
        }

        // go-fileID → siblingIndex
        var result = new Dictionary<string, int>();
        foreach (var kvp in tfChildren)
        {
            var children = kvp.Value;
            for (int idx = 0; idx < children.Count; idx++)
            {
                string childTfId = children[idx];
                if (tfToGo.TryGetValue(childTfId, out string childGoId))
                    result[childGoId] = idx;
            }
        }
        return result;
    }

    /// <summary>
    /// 解析旧版 Prefab YAML，提取被删除节点挂载的组件信息
    /// 返回 go-fileID → DeletedNodeInfo 映射
    /// </summary>
    private Dictionary<string, DeletedNodeInfo> ParseDeletedNodeComponents(
        string yaml, HashSet<string> deletedGoFileIds)
    {
        var result = new Dictionary<string, DeletedNodeInfo>();
        // 已知的 Unity classID → 人类可读名
        var classNames = new Dictionary<int, string>
        {
            {1, "GameObject"}, {4, "Transform"}, {224, "RectTransform"},
            {212, "SpriteRenderer"}, {222, "CanvasRenderer"}, {223, "Canvas"},
            {225, "CanvasGroup"}, {226, "ContentSizeFitter"}, {228, "HorizontalLayoutGroup"},
            {229, "VerticalLayoutGroup"}, {230, "GridLayoutGroup"},
            {114, "MonoBehaviour"}, {12, "ParticleSystem"},
        };

        // 1) 找出所有组件的 m_GameObject → 组件 classID + 属性快照
        //    只关注 m_GameObject 指向 deletedGoFileIds 中 GO 的组件
        string currentObjId = null;
        int    currentClass = 0;
        string pendingGoRef = null;
        string pendingName  = null;
        var    pendingProps  = new List<string>();
        string pendingScriptName = null;

        // 先为每个 deleted GO 初始化 info
        foreach (var fid in deletedGoFileIds)
            result[fid] = new DeletedNodeInfo();

        var lines = yaml.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];

            var mHdr = Regex.Match(line, @"^--- !u!(\d+) &(\d+)");
            if (mHdr.Success)
            {
                // Flush 上一个组件
                FlushComponentInfo(currentClass, pendingGoRef, pendingScriptName,
                                   pendingProps, deletedGoFileIds, result, classNames);

                currentClass = int.Parse(mHdr.Groups[1].Value);
                currentObjId = mHdr.Groups[2].Value;
                pendingGoRef = null; pendingName = null; pendingScriptName = null;
                pendingProps.Clear();
                continue;
            }

            // GameObject（classID=1）：提取名字
            if (currentClass == 1)
            {
                var mn = Regex.Match(line, @"^\s+m_Name:\s*(.+)");
                if (mn.Success && deletedGoFileIds.Contains(currentObjId))
                {
                    if (result.TryGetValue(currentObjId, out var info))
                        info.nodeName = mn.Groups[1].Value.Trim();
                }
            }

            // 所有组件：提取 m_GameObject 引用
            var mg = Regex.Match(line, @"m_GameObject:\s*\{fileID:\s*(\d+)");
            if (mg.Success) { pendingGoRef = mg.Groups[1].Value; continue; }

            // MonoBehaviour（114）：提取 m_Script 的名字
            if (currentClass == 114)
            {
                var ms = Regex.Match(line, @"m_Script:\s*\{.*guid:\s*([a-f0-9]+)");
                if (ms.Success) { continue; }
                // 尝试通过 m_Name 或注释获取脚本名
            }

            // 收集关键属性行（只对被删节点的组件）
            if (pendingGoRef != null && deletedGoFileIds.Contains(pendingGoRef))
            {
                // 收集有意义的属性（跳过 fileID 引用等杂项）
                var mp = Regex.Match(line, @"^\s+(m_\w+):\s*(.+)");
                if (mp.Success)
                {
                    string pName = mp.Groups[1].Value;
                    string pVal  = mp.Groups[2].Value.Trim();
                    // 过滤掉 fileID 引用（{fileID: xxx}），但保留坐标值（{x: 0, y: 0}）
                    bool isFileIdRef = pVal.StartsWith("{") && pVal.Contains("fileID");
                    if (!isFileIdRef && pVal.Length < 80 &&
                        pName != "m_ObjectHideFlags" && pName != "m_CorrespondingSourceObject" &&
                        pName != "m_PrefabInstance" && pName != "m_PrefabAsset" &&
                        pName != "m_GameObject" && pName != "m_Father" && pName != "m_Children")
                    {
                        pendingProps.Add($"  {pName}: {pVal}");
                    }
                }
            }
        }
        // Flush 最后一个
        FlushComponentInfo(currentClass, pendingGoRef, pendingScriptName,
                           pendingProps, deletedGoFileIds, result, classNames);

        return result;
    }

    private void FlushComponentInfo(int cls, string goRef, string scriptName,
        List<string> props, HashSet<string> deletedGoFileIds,
        Dictionary<string, DeletedNodeInfo> result, Dictionary<int, string> classNames)
    {
        if (goRef == null || !deletedGoFileIds.Contains(goRef)) return;
        if (!result.TryGetValue(goRef, out var info)) return;

        // 跳过 GameObject 自身
        if (cls == 1) return;

        // Transform/RectTransform（classID 4/224）：提取位置信息到属性快照
        if (cls == 4 || cls == 224)
        {
            if (props.Count > 0)
            {
                info.propertySnapshot.Add(cls == 224 ? "[RectTransform]" : "[Transform]");
                foreach (var p in props)
                {
                    string trimmed = p.Trim();
                    // 只保留位置相关属性
                    if (trimmed.StartsWith("m_LocalPosition:") ||
                        trimmed.StartsWith("m_LocalRotation:") ||
                        trimmed.StartsWith("m_LocalScale:") ||
                        trimmed.StartsWith("m_AnchoredPosition:") ||
                        trimmed.StartsWith("m_SizeDelta:") ||
                        trimmed.StartsWith("m_AnchorMin:") ||
                        trimmed.StartsWith("m_AnchorMax:") ||
                        trimmed.StartsWith("m_Pivot:") ||
                        trimmed.StartsWith("m_LocalEulerAnglesHint:"))
                    {
                        // 转换为更友好的格式
                        string friendly = trimmed
                            .Replace("m_LocalPosition:", "Position:")
                            .Replace("m_LocalRotation:", "Rotation:")
                            .Replace("m_LocalScale:", "Scale:")
                            .Replace("m_AnchoredPosition:", "AnchoredPos:")
                            .Replace("m_SizeDelta:", "SizeDelta:")
                            .Replace("m_AnchorMin:", "AnchorMin:")
                            .Replace("m_AnchorMax:", "AnchorMax:")
                            .Replace("m_Pivot:", "Pivot:")
                            .Replace("m_LocalEulerAnglesHint:", "EulerAngles:");
                        info.propertySnapshot.Add("  " + friendly);
                    }
                }
            }
            return;
        }

        // 跳过 CanvasRenderer（222）和 MonoBehaviour（114）
        if (cls == 222 || cls == 114) return;

        string compName = classNames.TryGetValue(cls, out string cn) ? cn : $"Component({cls})";
        info.components.Add(compName);

        // 附加关键属性到快照
        if (props.Count > 0)
        {
            info.propertySnapshot.Add($"[{compName}]");
            info.propertySnapshot.AddRange(props.Take(8));
        }
    }

    private string BuildPath(string goId,
        Dictionary<string, string> goNames,
        Dictionary<string, string> goToTf,
        Dictionary<string, string> tfParent,
        Dictionary<string, string> tfToGo)
    {
        var parts = new List<string>();
        string cur = goId;
        int safety = 100;
        while (cur != null && safety-- > 0)
        {
            if (!goNames.TryGetValue(cur, out string n)) break;
            parts.Add(n);
            // 找当前 GO 的 Transform
            if (!goToTf.TryGetValue(cur, out string tfId)) break;
            // 找父 Transform
            if (!tfParent.TryGetValue(tfId, out string parentTfId)) break;
            // 父 Transform → 父 GO
            if (!tfToGo.TryGetValue(parentTfId, out string parentGoId)) break;
            cur = parentGoId;
        }
        if (parts.Count <= 1) return null; // 根节点或无层级，不是有效路径
        parts.Reverse();
        // 跳过根节点（Prefab 根）
        return string.Join("/", parts.Skip(1));
    }

    /// <summary>
    /// 获取文件的 SVN Last Changed Rev
    /// </summary>
    private long GetSvnLastChangedRev(string filePath)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = _svnExeResolved,
                Arguments = $"info \"{filePath}\"",
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit();
            var m = Regex.Match(output, @"Last Changed Rev:\s*(\d+)");
            return m.Success ? long.Parse(m.Groups[1].Value) : -1;
        }
        catch { return -1; }
    }

    /// <summary>
    /// 获取指定版本的 SVN 提交人（author）
    /// </summary>
    private string GetSvnRevAuthor(string filePath, long rev)
    {
        if (string.IsNullOrEmpty(_svnExeResolved) || rev <= 0) return null;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = _svnExeResolved,
                Arguments = $"log -r {rev} --limit 1 \"{filePath}\"",
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit();
            // SVN log 格式: r123456 | username | 2026-04-21 ...
            var m = Regex.Match(output, @"^r\d+\s*\|\s*(.+?)\s*\|", RegexOptions.Multiline);
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }
        catch { return null; }
    }

    /// <summary>
    /// 获取文件当前的 Last Changed Rev + Author
    /// </summary>
    private (long rev, string author) GetSvnCurrentInfo(string filePath)
    {
        if (string.IsNullOrEmpty(_svnExeResolved)) return (-1, null);
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = _svnExeResolved,
                Arguments = $"info \"{filePath}\"",
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            string output = proc.StandardOutput.ReadToEnd();
            proc.WaitForExit();
            var mRev    = Regex.Match(output, @"Last Changed Rev:\s*(\d+)");
            var mAuthor = Regex.Match(output, @"Last Changed Author:\s*(.+)");
            long rev = mRev.Success ? long.Parse(mRev.Groups[1].Value) : -1;
            string author = mAuthor.Success ? mAuthor.Groups[1].Value.Trim() : null;
            return (rev, author);
        }
        catch { return (-1, null); }
    }

    /// <summary>
    /// svn cat -r {rev} 拿指定版本文件内容
    /// </summary>
    private string SvnCatRev(string filePath, long rev, out string error)
    {
        error = null;
        if (string.IsNullOrEmpty(_svnExeResolved)) { error = "未找到 svn.exe"; return null; }
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = _svnExeResolved,
                Arguments = $"cat -r {rev} \"{filePath}\"",
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            string output = proc.StandardOutput.ReadToEnd();
            string err    = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            if (proc.ExitCode != 0 || string.IsNullOrEmpty(output))
            { error = string.IsNullOrEmpty(err) ? "svn cat 返回空" : err.Trim(); return null; }
            return output;
        }
        catch (Exception ex) { error = $"SVN异常：{ex.Message}"; return null; }
    }

    private void TrySvnAnimDiff(ClipResult cr)
    {
        if (string.IsNullOrEmpty(cr.assetPath)) return;
        string fullPath   = Path.GetFullPath(Path.Combine(Application.dataPath, "..", cr.assetPath));
        string oldContent = SvnCatBase(fullPath, out string svnErr);
        if (oldContent == null)
        {
            cr.svnSuccess = false; cr.svnError = svnErr;
            // 模糊匹配已屏蔽，SVN 不可用时不做自动推断
            return;
        }
        cr.svnSuccess = true;

        var oldPaths    = ParseAnimPaths(oldContent);
        var newPaths    = AnimationUtility.GetCurveBindings(cr.clip)
            .Concat(AnimationUtility.GetObjectReferenceCurveBindings(cr.clip))
            .Select(b => b.path).Distinct().ToHashSet();

        // 旧版本有、当前没有 → 消失的旧路径（失效的来源）
        var disappearedOld = oldPaths.Where(p => !newPaths.Contains(p)).ToHashSet();
        // 当前有、旧版本没有 → 新增路径（改名/移动后的目标）
        var appearedNew    = newPaths.Where(p => !oldPaths.Contains(p)).ToList();

        foreach (var bb in cr.broken)
        {
            // ★ 只处理旧版本里存在的路径（真正改名/移动了的）
            // 如果旧版本也没有这条路径，说明是其他原因失效，跳过 SVN 推断
            if (!disappearedOld.Contains(bb.oldPath)) continue;

            string leaf = LastSegment(bb.oldPath);
            var hit = appearedNew.Where(p => LastSegment(p) == leaf).ToList();

            if (hit.Count == 1 && hit[0] != bb.oldPath)
            {
                bb.suggestedPath = hit[0]; bb.source = FixSource.SvnDiff; continue;
            }
            if (hit.Count > 1)
            {
                string pen     = PenultimateSegment(bb.oldPath);
                var    refined = hit.Where(p => PenultimateSegment(p) == pen).ToList();
                if (refined.Count == 1 && refined[0] != bb.oldPath) { bb.suggestedPath = refined[0]; bb.source = FixSource.SvnDiff; continue; }
                bb.candidates = hit; bb.source = FixSource.SvnDiff; continue;
            }

            // appearedNew 里找不到同名节点 → 暂不做模糊匹配，留空让用户手动处理
            bb.source = FixSource.None;
        }

        // 剩余未处理（source == None）→ 暂不做模糊兜底
        // foreach (var bb in cr.broken.Where(b => b.source == FixSource.None))
        //     FuzzyMatchSingle(bb, appearedNew);
    }

    // ══════════════════════════════════════════════════════
    //  Prefab 层级精准匹配（不依赖 SVN）
    //  策略：对每个失效 binding，在 animRoot 的子节点路径里找末段节点名相同的路径
    //  比如 anim 记录 "img_Glow_3"，animRoot 下有 "cengji_test/img_Glow_3" → 精准匹配
    // ══════════════════════════════════════════════════════
    private void TryPrefabPathMatch(ClipResult cr)
    {
        // ★ 用 clip 自己的 animRoot 收集子路径（而非全局 _allPrefabPaths）
        var animRootPaths = new List<string>();
        if (cr.animRoot != null)
            CollectChildPaths(cr.animRoot.transform, "", animRootPaths);
        else
            animRootPaths = _allPrefabPaths; // 兜底：animRoot 未知时仍用全局

        // 对还没有推断结果（source == None）的 binding 做 Prefab 路径匹配
        foreach (var bb in cr.broken)
        {
            if (bb.source != FixSource.None) continue;   // 已被 SVN 推断到，跳过

            string oldLeaf = LastSegment(bb.oldPath);

            // 在 animRoot 子节点路径里找末段名完全相同的
            var exactMatches = animRootPaths
                .Where(p => LastSegment(p) == oldLeaf)
                .ToList();

            if (exactMatches.Count == 1)
            {
                // 唯一匹配 → 但必须确保新路径和旧路径不同（否则是误匹配）
                if (exactMatches[0] != bb.oldPath)
                {
                    bb.suggestedPath = exactMatches[0];
                    bb.source        = FixSource.SvnDiff;
                    bb.changeType    = ChangeType.Moved;  // 同名不同路径 = 层级变化
                }
            }
            else if (exactMatches.Count > 1)
            {
                // 多个同名节点 → 用倒数第二段筛选
                string oldPen = PenultimateSegment(bb.oldPath);
                var refined   = exactMatches
                    .Where(p => PenultimateSegment(p) == oldPen)
                    .ToList();
                if (refined.Count == 1 && refined[0] != bb.oldPath)
                {
                    bb.suggestedPath = refined[0];
                    bb.source        = FixSource.SvnDiff;
                }
                else
                {
                    // 仍有歧义 → 列为候选让用户选
                    bb.candidates = exactMatches;
                    bb.source     = FixSource.FuzzyMatch;
                }
            }
            // exactMatches.Count == 0 → 节点不存在，保持 None（无法匹配）
        }
    }

    /// <summary>
    /// 对 leaf（末段节点名）在候选列表里按编辑距离排序，返回最多5条
    /// </summary>
    private List<string> FuzzyRank(string leaf, List<string> candidates)
        => candidates.OrderBy(p => EditDistance(leaf, LastSegment(p))).Take(5).ToList();

    private string SvnCatBase(string filePath, out string error)
    {
        error = null;
        // ★ 读缓存，不再重复调 ResolveSvnExe()
        string svnExe = _svnExeResolved;
        if (string.IsNullOrEmpty(svnExe)) { error = "未找到 svn.exe"; return null; }
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = svnExe, Arguments = $"cat -r BASE \"{filePath}\"",
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            string output = proc.StandardOutput.ReadToEnd();
            string err    = proc.StandardError.ReadToEnd();
            proc.WaitForExit();
            if (proc.ExitCode != 0 || string.IsNullOrEmpty(output))
            { error = string.IsNullOrEmpty(err) ? "svn cat 返回空" : err.Trim(); return null; }
            return output;
        }
        catch (Exception ex) { error = $"SVN异常：{ex.Message}"; return null; }
    }

    private static List<string> ParseAnimPaths(string yaml)
    {
        var result = new List<string>();
        var rx = new Regex(@"^\s+path:\s*(.+)$", RegexOptions.Multiline);
        foreach (Match m in rx.Matches(yaml))
        {
            string p = m.Groups[1].Value.Trim();
            if (!string.IsNullOrEmpty(p) && !result.Contains(p)) result.Add(p);
        }
        return result;
    }

    private void FuzzyMatchFallback(ClipResult cr, List<string> preferPool)
    {
        foreach (var bb in cr.broken) FuzzyMatchSingle(bb, preferPool);
    }

    private void FuzzyMatchSingle(BrokenBinding bb, List<string> preferPool)
    {
        string leaf = LastSegment(bb.oldPath);

        // 优先在 preferPool（SVN 新增路径）里找，再兜底全节点池
        var pool = (preferPool != null && preferPool.Count > 0)
            ? preferPool
            : _allPrefabPaths;

        var ranked = pool.OrderBy(p => EditDistance(leaf, LastSegment(p))).Take(5).ToList();
        bb.candidates = ranked;
        bb.source     = FixSource.FuzzyMatch;

        if (ranked.Count > 0)
        {
            string bestMatch = LastSegment(ranked[0]);
            int best   = EditDistance(leaf, bestMatch);
            int second = ranked.Count > 1 ? EditDistance(leaf, LastSegment(ranked[1])) : int.MaxValue;

            // ★ 自动建议条件更严格：
            // 1. 编辑距离 = 0（完全相同名字，只是层级变了） → 直接建议
            // 2. 编辑距离 = 1 且唯一最优 → 建议（可能只是拼写修正）
            // 3. 编辑距离 ≥ 2 → 不自动建议，留给用户手动选
            // 这避免了 img_Glow 被匹配到 img_Glow_3 的问题（距离=2）
            if (best == 0 || (best == 1 && second > best))
            {
                if (ranked[0] != bb.oldPath)
                    bb.suggestedPath = ranked[0];
            }
        }
    }

    // ══════════════════════════════════════════════════════
    //  被删除节点恢复 — 预览弹窗
    // ══════════════════════════════════════════════════════
    private void ShowRestorePreview(DeletedNodeInfo info)
    {
        var win = URAFixRestorePreview.Open(info, this);
    }

    private void ShowComponentMissingPreview(ComponentMissingInfo info)
    {
        var win = URAFixComponentMissingPreview.Open(info, this);
    }

    /// <summary>
    /// 删除指定节点+组件类型的所有无效 binding
    /// </summary>
    public void RemoveComponentMissingBindings(ComponentMissingInfo info)
    {
        int removed = 0;
        foreach (var cr in _results)
        {
            var toRemove = cr.broken.Where(b =>
                b.changeType == ChangeType.ComponentMissing
                && b.oldPath == info.nodePath
                && b.missingComponentType == info.componentType).ToList();

            foreach (var bb in toRemove)
            {
                // 从 AnimationClip 中删除该 binding 的曲线
                Undo.RecordObject(bb.clip, "URAFix Remove Missing Component Binding");

                // 尝试 float 曲线
                AnimationUtility.SetEditorCurve(bb.clip, bb.binding, null);
                // 尝试 object reference 曲线
                AnimationUtility.SetObjectReferenceCurve(bb.clip, bb.binding, null);

                EditorUtility.SetDirty(bb.clip);
                removed++;
            }
            cr.broken.RemoveAll(b =>
                b.changeType == ChangeType.ComponentMissing
                && b.oldPath == info.nodePath
                && b.missingComponentType == info.componentType);
        }

        // 清理空 clip
        _results.RemoveAll(r => r.broken.Count == 0);

        // 清理对应的 info
        _componentMissingInfos.RemoveAll(c =>
            c.nodePath == info.nodePath && c.componentType == info.componentType);

        AssetDatabase.SaveAssets();
        SetStatus(L($"已删除 {removed} 条 {info.componentType} 的无效动画绑定。",
                     $"Removed {removed} invalid {info.componentType} binding(s)."), C_Green);
        Repaint();
    }

    /// <summary>
    /// 恢复缺失的组件：从 SVN 旧版 Prefab 复制组件到当前节点
    /// </summary>
    public void RestoreMissingComponent(ComponentMissingInfo info)
    {
        if (_lastScanTarget == null)
        { SetStatus(L("无扫描目标，无法恢复组件","No scan target, cannot restore component"), C_Red); return; }
        if (string.IsNullOrEmpty(_cachedPrefabFullPath) || string.IsNullOrEmpty(_cachedOldPrefabYaml))
        { SetStatus(L("无旧版 Prefab 数据，无法恢复组件（需要 SVN 支持）","No old Prefab data, cannot restore component (SVN required)"), C_Red); return; }

        // 1. 找到当前节点
        Transform currentNode = _lastScanTarget.transform.Find(info.nodePath);
        if (currentNode == null)
        { SetStatus(L($"当前 Prefab 中找不到节点: {info.nodePath}",$"Node not found in current Prefab: {info.nodePath}"), C_Red); return; }

        // 2. 写旧版 Prefab 到临时文件并加载
        string tempDir  = "Assets/_URAFix_Temp";
        string tempFile = $"{tempDir}/old_prefab_r{_cachedOldPrefabRev}.prefab";
        try
        {
            if (!Directory.Exists(tempDir))
                Directory.CreateDirectory(tempDir);
            File.WriteAllText(tempFile, _cachedOldPrefabYaml);
            AssetDatabase.Refresh();

            var oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(tempFile);
            if (oldPrefab == null)
            { SetStatus(L($"无法加载旧版 Prefab: {tempFile}",$"Failed to load old Prefab: {tempFile}"), C_Red); return; }

            // 3. 在旧版 Prefab 里找到对应节点
            Transform oldNode = oldPrefab.transform.Find(info.nodePath);
            if (oldNode == null)
            { SetStatus(L($"旧版 Prefab 中找不到节点: {info.nodePath}",$"Node not found in old Prefab: {info.nodePath}"), C_Red); return; }

            // 4. 在旧版节点上找到对应组件
            var oldComponents = oldNode.GetComponents<Component>();
            Component sourceComp = null;
            foreach (var comp in oldComponents)
            {
                if (comp != null && comp.GetType().Name == info.componentType)
                { sourceComp = comp; break; }
            }
            if (sourceComp == null)
            { SetStatus(L($"旧版节点上找不到组件: {info.componentType}",$"Component not found on old node: {info.componentType}"), C_Red); return; }

            // 5. 在当前节点上添加组件并复制数据
            Undo.SetCurrentGroupName("URAFix Restore Component");
            var newComp = Undo.AddComponent(currentNode.gameObject, sourceComp.GetType());
            EditorUtility.CopySerialized(sourceComp, newComp);

            // 6. 如果是 Prefab 资产，标记 dirty
            var prefabStage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
            if (prefabStage != null)
                EditorUtility.SetDirty(prefabStage.prefabContentsRoot);

            // 7. 从结果中移除这些 binding（已经不再 broken）
            foreach (var cr in _results)
            {
                cr.broken.RemoveAll(b =>
                    b.changeType == ChangeType.ComponentMissing
                    && b.oldPath == info.nodePath
                    && b.missingComponentType == info.componentType);
            }
            _results.RemoveAll(r => r.broken.Count == 0);
            _componentMissingInfos.RemoveAll(c =>
                c.nodePath == info.nodePath && c.componentType == info.componentType);

            SetStatus(L($"已恢复组件: {info.componentType} → {info.nodePath}",
                         $"Restored component: {info.componentType} → {info.nodePath}"), C_Green);
            UnityEngine.Debug.Log($"[URAFix] Restored missing component: {info.componentType} on {info.nodePath}");
        }
        catch (Exception ex)
        {
            SetStatus(L($"恢复组件失败: {ex.Message}",$"Restore component failed: {ex.Message}"), C_Red);
            UnityEngine.Debug.LogError($"[URAFix] Restore component failed: {ex}");
        }
        finally
        {
            try
            {
                if (File.Exists(tempFile))
                {
                    AssetDatabase.DeleteAsset(tempFile);
                    if (Directory.Exists(tempDir) && Directory.GetFiles(tempDir).Length == 0)
                        AssetDatabase.DeleteAsset(tempDir);
                }
            }
            catch { }
        }

        Repaint();
    }

    /// <summary>
    /// 执行节点恢复：从旧版 Prefab 复制被删节点到当前 Prefab
    /// </summary>
    public void ExecuteRestore(DeletedNodeInfo info)
    {
        if (_lastScanTarget == null)
        { SetStatus(L("无扫描目标，无法恢复","No scan target, cannot restore"), C_Red); return; }
        if (string.IsNullOrEmpty(_cachedPrefabFullPath) || string.IsNullOrEmpty(_cachedOldPrefabYaml))
        { SetStatus(L("无旧版 Prefab 数据，无法恢复","No old Prefab data, cannot restore"), C_Red); return; }

        // 1. 写旧版 Prefab 到临时文件
        string tempDir  = "Assets/_URAFix_Temp";
        string tempFile = $"{tempDir}/old_prefab_r{_cachedOldPrefabRev}.prefab";
        try
        {
            if (!Directory.Exists(tempDir))
                Directory.CreateDirectory(tempDir);
            File.WriteAllText(tempFile, _cachedOldPrefabYaml);
            AssetDatabase.Refresh();

            // 2. 加载旧版 Prefab
            var oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(tempFile);
            if (oldPrefab == null)
            { SetStatus(L($"无法加载旧版 Prefab: {tempFile}",$"Failed to load old Prefab: {tempFile}"), C_Red); return; }

            // 3. 在旧版 Prefab 里找到被删节点
            Transform oldNode = oldPrefab.transform.Find(info.oldPath);
            if (oldNode == null)
            { SetStatus(L($"旧版 Prefab 中找不到节点: {info.oldPath}",$"Node not found in old Prefab: {info.oldPath}"), C_Red); return; }

            // 4. 在当前 Prefab 里找到父节点
            Transform currentParent;
            if (string.IsNullOrEmpty(info.parentPath))
                currentParent = _lastScanTarget.transform;
            else
            {
                currentParent = _lastScanTarget.transform.Find(info.parentPath);
                if (currentParent == null)
                {
                    SetStatus(L($"当前 Prefab 中找不到父节点: {info.parentPath}，将挂到根节点",$"Parent not found: {info.parentPath}, attaching to root"), C_Orange);
                    currentParent = _lastScanTarget.transform;
                }
            }

            // 5. 实例化并挂载
            Undo.SetCurrentGroupName("URAFix Restore Node");
            var newNode = UnityEngine.Object.Instantiate(oldNode.gameObject, currentParent);
            newNode.name = info.nodeName; // 去掉 (Clone) 后缀
            Undo.RegisterCreatedObjectUndo(newNode, "URAFix Restore Node");

            // ★ 恢复 sibling index（原来在父节点下的顺序）
            if (info.siblingIndex >= 0)
            {
                int clampedIdx = Mathf.Min(info.siblingIndex, currentParent.childCount - 1);
                newNode.transform.SetSiblingIndex(clampedIdx);
            }

            // 6. 如果是 Prefab 资产，需要 Apply
            string prefabAssetPath = AssetDatabase.GetAssetPath(_lastScanTarget);
            if (string.IsNullOrEmpty(prefabAssetPath))
                prefabAssetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(_lastScanTarget);
            if (!string.IsNullOrEmpty(prefabAssetPath))
            {
                // 检查是否在 Prefab Mode 中编辑
                var prefabStage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
                if (prefabStage != null)
                {
                    // Prefab Mode 中，标记 dirty 即可
                    EditorUtility.SetDirty(prefabStage.prefabContentsRoot);
                }
            }

            SetStatus(L($"已恢复节点: {info.nodeName} → {info.parentPath}/{info.nodeName}",$"Restored node: {info.nodeName} → {info.parentPath}/{info.nodeName}"), C_Green);
            UnityEngine.Debug.Log($"[URAFix] Restored deleted node: {info.oldPath}");

            // ★ 在 Hierarchy 中标记恢复的节点（红色 icon）
            MarkAsRestored(newNode);

            // ★ 记录已恢复路径，UI 切换为"已恢复"状态
            _restoredPaths.Add(info.oldPath);
        }
        catch (Exception ex)
        {
            SetStatus(L($"恢复失败: {ex.Message}",$"Restore failed: {ex.Message}"), C_Red);
            UnityEngine.Debug.LogError($"[URAFix] Restore failed: {ex}");
        }
        finally
        {
            // 7. 清理临时文件
            try
            {
                if (File.Exists(tempFile))
                {
                    AssetDatabase.DeleteAsset(tempFile);
                    if (Directory.Exists(tempDir) && Directory.GetFiles(tempDir).Length == 0)
                        AssetDatabase.DeleteAsset(tempDir);
                }
            }
            catch { }
        }

        Repaint();
    }

    private void ApplyAllFixes()
    {
        int total = 0;
        int fixedGroups = 0;

        // ── 先统计需要手动处理的 binding（修复前统计，因为修复后 _results 会被清空）──
        int manualDeleted  = 0;   // 已删除（需要恢复节点）
        int manualCompMiss = 0;   // 组件缺失
        int manualUntrace  = 0;   // 无法溯源
        foreach (var cr in _results)
        {
            foreach (var bb in cr.broken)
            {
                if (bb.HasFix) continue;  // 有自动修复方案的不算
                switch (bb.changeType)
                {
                    case ChangeType.Deleted:          manualDeleted++;  break;
                    case ChangeType.ComponentMissing:  manualCompMiss++; break;
                    case ChangeType.Untraceable:       manualUntrace++;  break;
                }
            }
        }

        // ── 执行自动修复 ──
        foreach (var cr in _results)
        {
            var fixable = cr.broken.Where(b => b.HasFix && b.selected).ToList();
            if (fixable.Count == 0) continue;

            // 按节点路径分组计数（跟 UI 上显示的分组一致）
            fixedGroups += fixable.Select(b => b.oldPath).Distinct().Count();

            // ★ 用 SerializedObject 直接修改 path 字段
            // 这样完全不碰曲线数据本身，Quaternion rotation 不会被烘焙
            int fixed_count = ApplyFixesViaSerialized(cr.clip, fixable);
            if (fixed_count > 0)
            {
                total += fixed_count;
                EditorUtility.SetDirty(cr.clip);
            }
        }
        AssetDatabase.SaveAssets();
        SetStatus(L($"已修复 {fixedGroups} 组路径绑定，请重新扫描确认。",$"Fixed {fixedGroups} group(s). Please re-scan to confirm."), C_Green);
        _results.Clear();
        Repaint();

        // ── 弹窗提示需要手动处理的部分 ──
        int manualTotal = manualDeleted + manualCompMiss + manualUntrace;
        if (fixedGroups > 0)
        {
            URAFixApplyResultDialog.Open(fixedGroups, manualDeleted, manualCompMiss, manualUntrace, _settingsLang == 0);
        }
    }

    /// <summary>
    /// 通过 SerializedObject 直接修改 .anim 文件里的 path 字段，
    /// 完全不调用 GetEditorCurve / SetEditorCurve，
    /// 避免 Unity 对 Quaternion Rotation 进行"烘焙"展开。
    /// </summary>
    private int ApplyFixesViaSerialized(AnimationClip clip, List<BrokenBinding> fixable)
    {
        var pathMap = new Dictionary<string, string>();
        foreach (var bb in fixable)
        {
            string np = bb.FinalPath;
            if (!string.IsNullOrEmpty(np) && np != bb.oldPath && !pathMap.ContainsKey(bb.oldPath))
                pathMap[bb.oldPath] = np;
        }
        if (pathMap.Count == 0) return 0;

        // ★ Undo.RecordObject 必须在任何修改之前调用
        Undo.RecordObject(clip, "URAFix");

        var so = new SerializedObject(clip);
        so.Update();

        int count = 0;

        string[] curveArrayNames =
        {
            "m_RotationCurves",
            "m_CompressedRotationCurves",
            "m_EulerCurves",
            "m_PositionCurves",
            "m_ScaleCurves",
            "m_FloatCurves",
            "m_EditorCurves",         // Unity 2022 float 属性实际用这个
            "m_EulerEditorCurves",    // Unity 2022 Euler 编辑器曲线
            "m_PPtrCurves",
        };

        foreach (var arrayName in curveArrayNames)
        {
            var array = so.FindProperty(arrayName);
            if (array == null || !array.isArray) continue;

            for (int i = 0; i < array.arraySize; i++)
            {
                var element  = array.GetArrayElementAtIndex(i);
                var pathProp = element.FindPropertyRelative("path");
                if (pathProp == null) continue;

                string oldPath = pathProp.stringValue;
                if (pathMap.TryGetValue(oldPath, out string newPath))
                {
                    pathProp.stringValue = newPath;
                    count++;
                }
            }
        }

        if (count > 0)
        {
            so.ApplyModifiedProperties();
            UnityEngine.Debug.Log($"[URAFix] {clip.name}：成功修改 {count} 条 path");
        }
        else
        {
            UnityEngine.Debug.LogWarning($"[URAFix] {clip.name}：未找到匹配的 path（查找：{string.Join(", ", pathMap.Keys)}）");
        }

        return count;
    }

    // ══════════════════════════════════════════════════════
    //  工具函数
    // ══════════════════════════════════════════════════════
    private void CollectChildPaths(Transform t, string prefix, List<string> result)
    {
        foreach (Transform child in t)
        {
            string path = string.IsNullOrEmpty(prefix) ? child.name : $"{prefix}/{child.name}";
            result.Add(path);
            CollectChildPaths(child, path, result);
        }
    }

    private static string LastSegment(string path)
    {
        if (string.IsNullOrEmpty(path)) return path;
        int i = path.LastIndexOf('/');
        return i < 0 ? path : path.Substring(i + 1);
    }

    private static string ParentPath(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        int i = path.LastIndexOf('/');
        return i < 0 ? "" : path.Substring(0, i);
    }

    private static string PenultimateSegment(string path)
    {
        if (string.IsNullOrEmpty(path)) return "";
        var p = path.Split('/');
        return p.Length >= 2 ? p[p.Length - 2] : "";
    }

    /// <summary>
    /// 从 EditorCurveBinding 的 propertyName + type 提取人类可读的属性标签
    /// 例: "m_LocalScale.x" → "Scale.x",  "m_Color.a" → "Color.a"
    /// </summary>
    private static string GetPropertyLabel(EditorCurveBinding binding)
    {
        string prop = binding.propertyName ?? "";
        string typeName = binding.type?.Name ?? "";

        // 常见属性映射
        if (prop.StartsWith("m_LocalPosition"))     return "Position"   + prop.Substring("m_LocalPosition".Length);
        if (prop.StartsWith("localPosition"))        return "Position"   + prop.Substring("localPosition".Length);
        if (prop.StartsWith("m_LocalRotation"))      return "Rotation"   + prop.Substring("m_LocalRotation".Length);
        if (prop.StartsWith("localRotation"))        return "Rotation"   + prop.Substring("localRotation".Length);
        if (prop.StartsWith("m_LocalScale"))         return "Scale"      + prop.Substring("m_LocalScale".Length);
        if (prop.StartsWith("localScale"))           return "Scale"      + prop.Substring("localScale".Length);
        if (prop.StartsWith("localEulerAnglesRaw"))  return "EulerRot"   + prop.Substring("localEulerAnglesRaw".Length);
        if (prop.StartsWith("localEulerAngles"))     return "EulerRot"   + prop.Substring("localEulerAngles".Length);

        if (prop.StartsWith("m_AnchoredPosition"))   return "AnchorPos"  + prop.Substring("m_AnchoredPosition".Length);
        if (prop.StartsWith("m_SizeDelta"))          return "SizeDelta"  + prop.Substring("m_SizeDelta".Length);
        if (prop.StartsWith("m_AnchorMin"))          return "AnchorMin"  + prop.Substring("m_AnchorMin".Length);
        if (prop.StartsWith("m_AnchorMax"))          return "AnchorMax"  + prop.Substring("m_AnchorMax".Length);
        if (prop.StartsWith("m_Pivot"))              return "Pivot"      + prop.Substring("m_Pivot".Length);

        if (prop.StartsWith("m_Color"))              return "Color"      + prop.Substring("m_Color".Length);
        if (prop.StartsWith("m_Alpha"))              return "Alpha"      + prop.Substring("m_Alpha".Length);

        if (prop == "m_IsActive")                    return "Active";
        if (prop == "m_Enabled")                     return "Enabled";

        if (prop.StartsWith("m_fontColor"))          return "FontColor"  + prop.Substring("m_fontColor".Length);
        if (prop.StartsWith("m_FontSize"))           return "FontSize";

        if (prop.StartsWith("material."))            return "Mat." + prop.Substring("material.".Length);

        // 带组件类型的通用兜底：Image.Color, CanvasGroup.Alpha 等
        if (!string.IsNullOrEmpty(typeName) && typeName != "Transform" && typeName != "RectTransform" && typeName != "GameObject")
            return $"{typeName}.{prop.TrimStart('m', '_')}";

        // 最终兜底：去掉 m_ 前缀
        if (prop.StartsWith("m_")) return prop.Substring(2);
        return prop;
    }

    private static int EditDistance(string a, string b)
    {
        int m = a.Length, n = b.Length;
        var dp = new int[m + 1, n + 1];
        for (int i = 0; i <= m; i++) dp[i, 0] = i;
        for (int j = 0; j <= n; j++) dp[0, j] = j;
        for (int i = 1; i <= m; i++)
        for (int j = 1; j <= n; j++)
            dp[i, j] = a[i-1] == b[j-1] ? dp[i-1, j-1]
                : 1 + Math.Min(dp[i-1, j-1], Math.Min(dp[i-1, j], dp[i, j-1]));
        return dp[m, n];
    }

    private string ResolveSvnExe()
    {
        if (!string.IsNullOrEmpty(_svnExePath) && File.Exists(_svnExePath)) return _svnExePath;
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "where.exe", Arguments = "svn",
                RedirectStandardOutput = true, RedirectStandardError = true,
                UseShellExecute = false, CreateNoWindow = true,
            };
            using var p = Process.Start(psi);
            string line = p.StandardOutput.ReadLine();
            p.WaitForExit();
            if (!string.IsNullOrEmpty(line) && File.Exists(line.Trim())) return line.Trim();
        }
        catch { }
        foreach (var c in s_SvnCandidates) if (File.Exists(c)) return c;
        return null;
    }

    private void SetStatus(string msg, Color col) { _statusMsg = msg; _statusCol = col; Repaint(); }
    /// <summary>仅设置状态文字，不触发 Repaint（用于异步扫描循环内）</summary>
    private void SetStatusQuiet(string msg, Color col) { _statusMsg = msg; _statusCol = col; }
}

// ══════════════════════════════════════════════════════════
//  恢复预览弹窗
// ══════════════════════════════════════════════════════════
public class URAFixRestorePreview : EditorWindow
{
    private static readonly Color BG_Dark    = new Color(0.13f, 0.13f, 0.17f, 1f);
    private static readonly Color C_Cyan     = new Color(0.35f, 0.80f, 1.00f, 1f);
    private static readonly Color C_Green    = new Color(0.30f, 0.90f, 0.50f, 1f);
    private static readonly Color C_Red      = new Color(0.95f, 0.35f, 0.35f, 1f);
    private static readonly Color C_Orange   = new Color(1.00f, 0.65f, 0.10f, 1f);
    private static readonly Color TX_Title   = new Color(0.92f, 0.92f, 0.92f, 1f);
    private static readonly Color TX_Sub     = new Color(0.65f, 0.65f, 0.72f, 1f);
    private static readonly Color TX_Muted   = new Color(0.45f, 0.45f, 0.52f, 1f);

    private URAFix.DeletedNodeInfo _info;
    private URAFix                 _parent;
    private Vector2                _scroll;

    // 圆角按钮
    private Texture2D _texDlgBtnN, _texDlgBtnH, _texDlgBtnA;
    private Texture2D _texDlgBtnPriN, _texDlgBtnPriH, _texDlgBtnPriA;
    private GUIStyle  _styleDlgBtn, _styleDlgBtnPri;
    private bool      _dlgStylesInit;

    private void EnsureDlgStyles()
    {
        if (_dlgStylesInit) return;
        _dlgStylesInit = true;
        const int sz = 32, r = 6;
        _texDlgBtnN    = MakeRoundedTex(sz, sz, r, new Color(0.24f, 0.24f, 0.30f, 1f));
        _texDlgBtnH    = MakeRoundedTex(sz, sz, r, new Color(0.30f, 0.30f, 0.38f, 1f));
        _texDlgBtnA    = MakeRoundedTex(sz, sz, r, new Color(0.18f, 0.18f, 0.24f, 1f));
        _texDlgBtnPriN = MakeRoundedTex(sz, sz, r, new Color(0.20f, 0.65f, 0.35f, 1f));
        _texDlgBtnPriH = MakeRoundedTex(sz, sz, r, new Color(0.25f, 0.75f, 0.42f, 1f));
        _texDlgBtnPriA = MakeRoundedTex(sz, sz, r, new Color(0.15f, 0.55f, 0.28f, 1f));
        var b = new RectOffset(7, 7, 7, 7);
        _styleDlgBtn = new GUIStyle
        {
            fontSize = 12, alignment = TextAnchor.MiddleCenter,
            normal = { background = _texDlgBtnN, textColor = TX_Title },
            hover  = { background = _texDlgBtnH, textColor = TX_Title },
            active = { background = _texDlgBtnA, textColor = TX_Title },
            border = b, padding = new RectOffset(8, 8, 4, 4),
        };
        _styleDlgBtnPri = new GUIStyle
        {
            fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            normal = { background = _texDlgBtnPriN, textColor = Color.white },
            hover  = { background = _texDlgBtnPriH, textColor = Color.white },
            active = { background = _texDlgBtnPriA, textColor = Color.white },
            border = b, padding = new RectOffset(8, 8, 4, 4),
        };
    }

    private void OnDestroy()
    {
        DestroyImmediate(_texDlgBtnN); DestroyImmediate(_texDlgBtnH); DestroyImmediate(_texDlgBtnA);
        DestroyImmediate(_texDlgBtnPriN); DestroyImmediate(_texDlgBtnPriH); DestroyImmediate(_texDlgBtnPriA);
    }

    /// <summary>生成圆角矩形纹理</summary>
    private static Texture2D MakeRoundedTex(int w, int h, int radius, Color fill)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        var clear = new Color(0, 0, 0, 0);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dist = -1f;
                if (x < radius && y < radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(radius, radius));
                else if (x >= w - radius && y < radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(w - radius - 1, radius));
                else if (x < radius && y >= h - radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(radius, h - radius - 1));
                else if (x >= w - radius && y >= h - radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(w - radius - 1, h - radius - 1));
                if (dist < 0) { t.SetPixel(x, y, fill); }
                else if (dist > radius + 1f) { t.SetPixel(x, y, clear); }
                else { float aa = Mathf.Clamp01(radius + 0.5f - dist); t.SetPixel(x, y, new Color(fill.r, fill.g, fill.b, fill.a * aa)); }
            }
        t.Apply();
        return t;
    }

    public static URAFixRestorePreview Open(URAFix.DeletedNodeInfo info, URAFix parent)
    {
        var win = GetWindow<URAFixRestorePreview>(true, "恢复被删除节点", true);
        win._info   = info;
        win._parent = parent;
        win.minSize = new Vector2(420, 340);
        win.maxSize = new Vector2(600, 600);
        win.ShowUtility();
        return win;
    }

    private void OnGUI()
    {
        if (_info == null) { Close(); return; }
        EnsureDlgStyles();

        // 标题
        GUILayout.Space(8);
        EditorGUILayout.LabelField("节点恢复预览", EditorStyles.boldLabel);
        DrawSeparator();

        // 节点信息
        GUILayout.Space(4);
        DrawInfoRow("节点名称", _info.nodeName, C_Red);
        // "（已删除）"红色标签
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(82);
            var pc = GUI.color;
            GUI.color = C_Red;
            GUILayout.Label("（已删除）", EditorStyles.boldLabel);
            GUI.color = pc;
        }
        DrawInfoRow("旧版路径", _info.oldPath, C_Cyan);
        DrawInfoRow("父节点",   string.IsNullOrEmpty(_info.parentPath) ? "(根节点)" : _info.parentPath, TX_Sub);
        DrawInfoRow("SVN 版本", $"r{_info.svnRev}", TX_Sub);
        // 提交人信息
        if (!string.IsNullOrEmpty(_info.oldRevAuthor))
            DrawInfoRow("旧版提交", $"r{_info.svnRev}  {_info.oldRevAuthor}", TX_Sub);
        if (!string.IsNullOrEmpty(_info.newRevAuthor))
            DrawInfoRow("新版提交", $"r{_info.newRev}  {_info.newRevAuthor}", C_Orange);

        DrawSeparator();

        // 组件列表
        GUILayout.Space(4);
        EditorGUILayout.LabelField("挂载组件", EditorStyles.boldLabel);
        if (_info.components.Count == 0)
        {
            var prev = GUI.color;
            GUI.color = TX_Muted;
            EditorGUILayout.LabelField("  （无额外组件，仅 Transform）", EditorStyles.miniLabel);
            GUI.color = prev;
        }
        else
        {
            foreach (var comp in _info.components)
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Space(12);
                    var prev = GUI.color;
                    GUI.color = C_Orange;
                    GUILayout.Label("●", GUILayout.Width(14));
                    GUI.color = TX_Title;
                    GUILayout.Label(comp, EditorStyles.label);
                    GUI.color = prev;
                }
            }
        }

        // 属性快照
        if (_info.propertySnapshot.Count > 0)
        {
            DrawSeparator();
            GUILayout.Space(4);
            EditorGUILayout.LabelField("位置信息", EditorStyles.boldLabel);

            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.MaxHeight(180));
            foreach (var line in _info.propertySnapshot)
            {
                bool isHeader = line.StartsWith("[");
                var prev = GUI.color;
                GUI.color = isHeader ? C_Orange : TX_Sub;
                EditorGUILayout.LabelField(line, isHeader ? EditorStyles.boldLabel : EditorStyles.miniLabel);
                GUI.color = prev;
            }
            EditorGUILayout.EndScrollView();
        }

        GUILayout.FlexibleSpace();
        DrawSeparator();

        // 警告
        GUILayout.Space(4);
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            var prev = GUI.color;
            GUI.color = C_Orange;
            EditorGUILayout.LabelField("⚠ 恢复后组件的外部引用（Sprite、Material 等）可能需要手动重新指定",
                EditorStyles.wordWrappedMiniLabel);
            GUI.color = prev;
        }

        // 操作按钮
        GUILayout.Space(8);
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("取消", _styleDlgBtn, GUILayout.Width(80), GUILayout.Height(28)))
                Close();

            GUILayout.Space(8);

            if (GUILayout.Button("确认恢复", _styleDlgBtnPri, GUILayout.Width(100), GUILayout.Height(28)))
            {
                _parent.ExecuteRestore(_info);
                Close();
            }

            GUILayout.Space(8);
        }
        GUILayout.Space(8);
    }

    private void DrawInfoRow(string label, string value, Color valueColor)
    {
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            var prev = GUI.color;
            GUI.color = TX_Muted;
            GUILayout.Label(label + ":", GUILayout.Width(70));
            GUI.color = valueColor;
            GUILayout.Label(value, EditorStyles.boldLabel);
            GUI.color = prev;
        }
    }

    private void DrawSeparator()
    {
        GUILayout.Space(4);
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
    }
}

/// <summary>
/// 组件缺失处理弹窗：删除无效动画 / 恢复组件 / 我再看看
/// </summary>
public class URAFixComponentMissingPreview : EditorWindow
{
    private static readonly Color BG_Dark    = new Color(0.13f, 0.13f, 0.17f, 1f);
    private static readonly Color C_Cyan     = new Color(0.35f, 0.80f, 1.00f, 1f);
    private static readonly Color C_Green    = new Color(0.30f, 0.90f, 0.50f, 1f);
    private static readonly Color C_Red      = new Color(0.95f, 0.35f, 0.35f, 1f);
    private static readonly Color C_Orange   = new Color(1.00f, 0.65f, 0.10f, 1f);
    private static readonly Color TX_Title   = new Color(0.92f, 0.92f, 0.92f, 1f);
    private static readonly Color TX_Sub     = new Color(0.65f, 0.65f, 0.72f, 1f);
    private static readonly Color TX_Muted   = new Color(0.45f, 0.45f, 0.52f, 1f);

    private URAFix.ComponentMissingInfo _info;
    private URAFix                       _parent;

    // 圆角按钮
    private Texture2D _texDlgBtnN, _texDlgBtnH, _texDlgBtnA;
    private Texture2D _texDlgBtnPriN, _texDlgBtnPriH, _texDlgBtnPriA;
    private Texture2D _texDlgBtnDangerN, _texDlgBtnDangerH, _texDlgBtnDangerA;
    private GUIStyle  _styleDlgBtn, _styleDlgBtnPri, _styleDlgBtnDanger;
    private bool      _dlgStylesInit;

    private void EnsureDlgStyles()
    {
        if (_dlgStylesInit) return;
        _dlgStylesInit = true;
        const int sz = 32, r = 6;
        _texDlgBtnN    = MakeRoundedTex(sz, sz, r, new Color(0.24f, 0.24f, 0.30f, 1f));
        _texDlgBtnH    = MakeRoundedTex(sz, sz, r, new Color(0.30f, 0.30f, 0.38f, 1f));
        _texDlgBtnA    = MakeRoundedTex(sz, sz, r, new Color(0.18f, 0.18f, 0.24f, 1f));
        _texDlgBtnPriN = MakeRoundedTex(sz, sz, r, new Color(0.20f, 0.65f, 0.35f, 1f));
        _texDlgBtnPriH = MakeRoundedTex(sz, sz, r, new Color(0.25f, 0.75f, 0.42f, 1f));
        _texDlgBtnPriA = MakeRoundedTex(sz, sz, r, new Color(0.15f, 0.55f, 0.28f, 1f));
        _texDlgBtnDangerN = MakeRoundedTex(sz, sz, r, new Color(0.75f, 0.20f, 0.20f, 1f));
        _texDlgBtnDangerH = MakeRoundedTex(sz, sz, r, new Color(0.85f, 0.28f, 0.28f, 1f));
        _texDlgBtnDangerA = MakeRoundedTex(sz, sz, r, new Color(0.60f, 0.15f, 0.15f, 1f));
        var b = new RectOffset(7, 7, 7, 7);
        _styleDlgBtn = new GUIStyle
        {
            fontSize = 12, alignment = TextAnchor.MiddleCenter,
            normal = { background = _texDlgBtnN, textColor = TX_Title },
            hover  = { background = _texDlgBtnH, textColor = TX_Title },
            active = { background = _texDlgBtnA, textColor = TX_Title },
            border = b, padding = new RectOffset(8, 8, 4, 4),
        };
        _styleDlgBtnPri = new GUIStyle
        {
            fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            normal = { background = _texDlgBtnPriN, textColor = Color.white },
            hover  = { background = _texDlgBtnPriH, textColor = Color.white },
            active = { background = _texDlgBtnPriA, textColor = Color.white },
            border = b, padding = new RectOffset(8, 8, 4, 4),
        };
        _styleDlgBtnDanger = new GUIStyle
        {
            fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            normal = { background = _texDlgBtnDangerN, textColor = Color.white },
            hover  = { background = _texDlgBtnDangerH, textColor = Color.white },
            active = { background = _texDlgBtnDangerA, textColor = Color.white },
            border = b, padding = new RectOffset(8, 8, 4, 4),
        };
    }

    private void OnDestroy()
    {
        DestroyImmediate(_texDlgBtnN); DestroyImmediate(_texDlgBtnH); DestroyImmediate(_texDlgBtnA);
        DestroyImmediate(_texDlgBtnPriN); DestroyImmediate(_texDlgBtnPriH); DestroyImmediate(_texDlgBtnPriA);
        DestroyImmediate(_texDlgBtnDangerN); DestroyImmediate(_texDlgBtnDangerH); DestroyImmediate(_texDlgBtnDangerA);
    }

    /// <summary>生成圆角矩形纹理</summary>
    private static Texture2D MakeRoundedTex(int w, int h, int radius, Color fill)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        var clear = new Color(0, 0, 0, 0);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dist = -1f;
                if (x < radius && y < radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(radius, radius));
                else if (x >= w - radius && y < radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(w - radius - 1, radius));
                else if (x < radius && y >= h - radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(radius, h - radius - 1));
                else if (x >= w - radius && y >= h - radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(w - radius - 1, h - radius - 1));
                if (dist < 0) { t.SetPixel(x, y, fill); }
                else if (dist > radius + 1f) { t.SetPixel(x, y, clear); }
                else { float aa = Mathf.Clamp01(radius + 0.5f - dist); t.SetPixel(x, y, new Color(fill.r, fill.g, fill.b, fill.a * aa)); }
            }
        t.Apply();
        return t;
    }

    public static URAFixComponentMissingPreview Open(URAFix.ComponentMissingInfo info, URAFix parent)
    {
        var win = GetWindow<URAFixComponentMissingPreview>(true, "组件缺失处理", true);
        win._info   = info;
        win._parent = parent;
        win.minSize = new Vector2(420, 320);
        win.maxSize = new Vector2(600, 500);
        win.ShowUtility();
        return win;
    }

    private void OnGUI()
    {
        if (_info == null) { Close(); return; }
        EnsureDlgStyles();

        // 标题
        GUILayout.Space(8);
        EditorGUILayout.LabelField("组件缺失处理", EditorStyles.boldLabel);
        DrawSeparator();

        // 节点信息
        GUILayout.Space(4);
        DrawInfoRow("节点路径", _info.nodePath, C_Cyan);
        DrawInfoRow("缺失组件", _info.componentType, C_Orange);

        DrawSeparator();

        // 受影响的属性列表
        GUILayout.Space(4);
        EditorGUILayout.LabelField("受影响的动画属性", EditorStyles.boldLabel);
        if (_info.missingProperties.Count == 0)
        {
            var prev = GUI.color;
            GUI.color = TX_Muted;
            EditorGUILayout.LabelField("  （无）", EditorStyles.miniLabel);
            GUI.color = prev;
        }
        else
        {
            foreach (var prop in _info.missingProperties)
            {
                using (new GUILayout.HorizontalScope())
                {
                    GUILayout.Space(12);
                    var prev = GUI.color;
                    GUI.color = C_Orange;
                    GUILayout.Label("●", GUILayout.Width(14));
                    GUI.color = TX_Title;
                    GUILayout.Label($"{_info.componentType}.{prop}", EditorStyles.label);
                    GUI.color = prev;
                }
            }
        }

        GUILayout.FlexibleSpace();
        DrawSeparator();

        // 警告
        GUILayout.Space(4);
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            var prev = GUI.color;
            GUI.color = C_Orange;
            EditorGUILayout.LabelField(
                "⚠ 该节点上的 " + _info.componentType + " 组件已被移除，导致动画绑定失效。\n" +
                "  「删除无效动画」将永久移除这些动画曲线。\n" +
                "  「恢复组件」将从 SVN 旧版本恢复该组件（外部引用可能需手动修复）。",
                EditorStyles.wordWrappedMiniLabel, GUILayout.Height(48));
            GUI.color = prev;
        }

        // 操作按钮（三个）
        GUILayout.Space(8);
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("我再看看", _styleDlgBtn, GUILayout.Width(80), GUILayout.Height(28)))
                Close();

            GUILayout.Space(8);

            if (GUILayout.Button("删除无效动画", _styleDlgBtnDanger, GUILayout.Width(110), GUILayout.Height(28)))
            {
                _parent.RemoveComponentMissingBindings(_info);
                Close();
            }

            GUILayout.Space(8);

            if (GUILayout.Button("恢复组件", _styleDlgBtnPri, GUILayout.Width(100), GUILayout.Height(28)))
            {
                _parent.RestoreMissingComponent(_info);
                Close();
            }

            GUILayout.Space(8);
        }
        GUILayout.Space(8);
    }

    private void DrawInfoRow(string label, string value, Color valueColor)
    {
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            var prev = GUI.color;
            GUI.color = TX_Muted;
            GUILayout.Label(label + ":", GUILayout.Width(70));
            GUI.color = valueColor;
            GUILayout.Label(value, EditorStyles.boldLabel);
            GUI.color = prev;
        }
    }

    private void DrawSeparator()
    {
        GUILayout.Space(4);
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
    }
}

// ══════════════════════════════════════════════════════════════
//  URAFixApplyResultDialog — 修复完成后的提示弹窗（Banana Dark 风格）
// ══════════════════════════════════════════════════════════════
public class URAFixApplyResultDialog : EditorWindow
{
    private static readonly Color BG_Dark    = new Color(0.13f, 0.13f, 0.17f, 1f);
    private static readonly Color C_Green    = new Color(0.290f, 1.0f, 0.827f, 1f);
    private static readonly Color C_Orange   = new Color(1.00f, 0.65f, 0.10f, 1f);
    private static readonly Color C_Red      = new Color(0.95f, 0.35f, 0.35f, 1f);
    private static readonly Color TX_Title   = new Color(0.92f, 0.92f, 0.92f, 1f);
    private static readonly Color TX_Sub     = new Color(0.65f, 0.65f, 0.72f, 1f);
    private static readonly Color TX_Muted   = new Color(0.45f, 0.45f, 0.52f, 1f);

    private int  _fixedGroups;
    private int  _manualDeleted;
    private int  _manualCompMiss;
    private int  _manualUntrace;
    private bool _isZh = true;

    // 圆角按钮
    private Texture2D _texBtnN, _texBtnH, _texBtnA;
    private Texture2D _texBtnPriN, _texBtnPriH, _texBtnPriA;
    private GUIStyle  _styleDlgBtn, _styleDlgBtnPri;
    private bool      _stylesInit;

    private void EnsureStyles()
    {
        if (_stylesInit) return;
        _stylesInit = true;
        const int sz = 32, r = 6;
        _texBtnN    = MakeRoundedTex(sz, sz, r, new Color(0.24f, 0.24f, 0.30f, 1f));
        _texBtnH    = MakeRoundedTex(sz, sz, r, new Color(0.30f, 0.30f, 0.38f, 1f));
        _texBtnA    = MakeRoundedTex(sz, sz, r, new Color(0.18f, 0.18f, 0.24f, 1f));
        _texBtnPriN = MakeRoundedTex(sz, sz, r, new Color(0.00f, 0.44f, 0.99f, 1f));
        _texBtnPriH = MakeRoundedTex(sz, sz, r, new Color(0.10f, 0.52f, 1.00f, 1f));
        _texBtnPriA = MakeRoundedTex(sz, sz, r, new Color(0.00f, 0.35f, 0.80f, 1f));
        var b = new RectOffset(7, 7, 7, 7);
        _styleDlgBtn = new GUIStyle
        {
            fontSize = 12, alignment = TextAnchor.MiddleCenter,
            normal = { background = _texBtnN, textColor = TX_Title },
            hover  = { background = _texBtnH, textColor = TX_Title },
            active = { background = _texBtnA, textColor = TX_Title },
            border = b, padding = new RectOffset(8, 8, 4, 4),
        };
        _styleDlgBtnPri = new GUIStyle
        {
            fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
            normal = { background = _texBtnPriN, textColor = Color.white },
            hover  = { background = _texBtnPriH, textColor = Color.white },
            active = { background = _texBtnPriA, textColor = Color.white },
            border = b, padding = new RectOffset(8, 8, 4, 4),
        };
    }

    private void OnDestroy()
    {
        DestroyImmediate(_texBtnN); DestroyImmediate(_texBtnH); DestroyImmediate(_texBtnA);
        DestroyImmediate(_texBtnPriN); DestroyImmediate(_texBtnPriH); DestroyImmediate(_texBtnPriA);
    }

    public static void Open(int fixedGroups, int manualDeleted, int manualCompMiss, int manualUntrace, bool isZh)
    {
        var win = GetWindow<URAFixApplyResultDialog>(true, isZh ? "URAFix — 修复完成" : "URAFix — Fix Complete", true);
        win._fixedGroups   = fixedGroups;
        win._manualDeleted = manualDeleted;
        win._manualCompMiss = manualCompMiss;
        win._manualUntrace  = manualUntrace;
        win._isZh          = isZh;
        win.minSize = new Vector2(380, 260);
        win.maxSize = new Vector2(480, 360);
        win.ShowUtility();
    }

    private string L(string zh, string en) => _isZh ? zh : en;

    private void OnGUI()
    {
        EnsureStyles();
        int manualTotal = _manualDeleted + _manualCompMiss + _manualUntrace;

        // ── 标题 ──
        GUILayout.Space(8);
        EditorGUILayout.LabelField(L("修复完成", "Fix Complete"), EditorStyles.boldLabel);
        DrawSeparator();

        // ── 自动修复结果 ──
        GUILayout.Space(4);
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            var prev = GUI.color;
            GUI.color = C_Green;
            GUILayout.Label("✓", GUILayout.Width(16));
            GUI.color = TX_Title;
            GUILayout.Label(L($"已自动修复 {_fixedGroups} 组路径绑定。",
                               $"Auto-fixed {_fixedGroups} path group(s)."), EditorStyles.boldLabel);
            GUI.color = prev;
        }

        if (manualTotal > 0)
        {
            DrawSeparator();

            // ── 需要手动处理 ──
            GUILayout.Space(4);
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Space(8);
                var prev = GUI.color;
                GUI.color = C_Orange;
                GUILayout.Label("⚠", GUILayout.Width(16));
                GUI.color = TX_Title;
                GUILayout.Label(L($"还有 {manualTotal} 条动画绑定需要手动处理：",
                                   $"{manualTotal} binding(s) require manual attention:"), EditorStyles.boldLabel);
                GUI.color = prev;
            }

            GUILayout.Space(4);

            if (_manualDeleted > 0)
                DrawManualItem(L($"已删除节点：{_manualDeleted} 条", $"Deleted nodes: {_manualDeleted}"),
                               L("需恢复节点或删除动画", "Restore node or remove animation"), C_Red);
            if (_manualCompMiss > 0)
                DrawManualItem(L($"组件缺失：{_manualCompMiss} 条", $"Missing components: {_manualCompMiss}"),
                               L("需恢复组件或删除动画", "Restore component or remove animation"), C_Orange);
            if (_manualUntrace > 0)
                DrawManualItem(L($"无法溯源：{_manualUntrace} 条", $"Untraceable: {_manualUntrace}"),
                               L("建议删除无效动画", "Consider removing invalid animation"), TX_Muted);
        }

        GUILayout.FlexibleSpace();
        DrawSeparator();

        // ── 底部提示 ──
        GUILayout.Space(4);
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(8);
            var prev = GUI.color;
            GUI.color = TX_Muted;
            EditorGUILayout.LabelField(
                manualTotal > 0
                    ? L("请重新扫描后手动处理这些项目。", "Please re-scan and handle these items manually.")
                    : L("所有问题已自动修复，请重新扫描确认。", "All issues auto-fixed. Please re-scan to confirm."),
                EditorStyles.wordWrappedMiniLabel);
            GUI.color = prev;
        }

        // ── 按钮 ──
        GUILayout.Space(8);
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(L("知道了", "OK"), _styleDlgBtnPri, GUILayout.Width(100), GUILayout.Height(28)))
                Close();
            GUILayout.Space(8);
        }
        GUILayout.Space(8);
    }

    private void DrawManualItem(string title, string desc, Color dotColor)
    {
        using (new GUILayout.HorizontalScope())
        {
            GUILayout.Space(20);
            var prev = GUI.color;
            GUI.color = dotColor;
            GUILayout.Label("●", GUILayout.Width(14));
            GUI.color = TX_Title;
            GUILayout.Label(title, EditorStyles.label);
            GUILayout.Space(4);
            GUI.color = TX_Muted;
            GUILayout.Label($"（{desc}）", EditorStyles.miniLabel);
            GUI.color = prev;
        }
    }

    private void DrawSeparator()
    {
        GUILayout.Space(4);
        EditorGUILayout.LabelField("", GUI.skin.horizontalSlider);
    }

    private static Texture2D MakeRoundedTex(int w, int h, int radius, Color fill)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        var clear = new Color(0, 0, 0, 0);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dist = -1f;
                if (x < radius && y < radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(radius, radius));
                else if (x >= w - radius && y < radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(w - radius - 1, radius));
                else if (x < radius && y >= h - radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(radius, h - radius - 1));
                else if (x >= w - radius && y >= h - radius)
                    dist = Vector2.Distance(new Vector2(x, y), new Vector2(w - radius - 1, h - radius - 1));
                if (dist < 0) { t.SetPixel(x, y, fill); }
                else if (dist > radius + 1f) { t.SetPixel(x, y, clear); }
                else { float aa = Mathf.Clamp01(radius + 0.5f - dist); t.SetPixel(x, y, new Color(fill.r, fill.g, fill.b, fill.a * aa)); }
            }
        t.Apply();
        return t;
    }
}
#endif