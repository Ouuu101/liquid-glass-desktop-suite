// MacShelf - Ultra-lightweight (<5MB RAM) native Win32 C++ macOS Liquid Glass Desktop File Shelf
// Outer Shelf: Crystal-clear optical Liquid Glass (15px edge chromatic refraction) OR macOS Vibrancy Frosted Glass
// Item Appearance (Switchable):
//   1. Vellum Frosted Pocket Folder (inspired by Ternyon Vellum: Field Studies / Proofs / Night Reels)
//      - Real cream-white paper sheets (#FAF8F4) & real image thumbnails peeking and fanning out on hover
//      - Real folder content peeking (reads up to 3 real sub-files inside pinned folders!)
//      - Real-time translucent frosted front pocket blurring the cards & wallpaper underneath
//      - Spring-physics fan-out with strict zero-clipping bounds & top Z-order rendering
//      - 10 pocket materials/colors (Light Pearl, Dark Smoked, Crystal Liquid + 7 frosted colors), global or per-item
//   2. Classic macOS Folder Icons (compact unified colored folder icons)

#ifndef UNICODE
#define UNICODE
#endif
#ifndef _UNICODE
#define _UNICODE
#endif
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX

#include <windows.h>
#include <windowsx.h>
#include <shellapi.h>
#include <shlobj.h>
#include <commdlg.h>
#include <objidl.h>
#include <gdiplus.h>

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <fstream>
#include <string>
#include <vector>

#pragma comment(lib, "user32.lib")
#pragma comment(lib, "gdi32.lib")
#pragma comment(lib, "shell32.lib")
#pragma comment(lib, "ole32.lib")
#pragma comment(lib, "comdlg32.lib")
#pragma comment(lib, "gdiplus.lib")

using namespace Gdiplus;

// Context Menu IDs
enum MenuId {
    IDM_OPEN = 1001,
    IDM_REVEAL = 1002,
    IDM_RENAME = 1003,
    IDM_REMOVE = 1004,

    // Per-item custom color / pocket style
    IDM_ITEM_STYLE_INHERIT = 1019,
    IDM_ITEM_STYLE_BASE = 1020, // 1020..1029 (10 Vellum/folder presets)
    IDM_ITEM_COLOR_CUSTOM = 1032,

    // Icon appearance toggle
    IDM_ICON_VELLUM = 1035,
    IDM_ICON_CLASSIC = 1036,

    // Shelf glass toggle
    IDM_SHELF_LIQUID = 1041,
    IDM_SHELF_FROSTED = 1042,

    // Global default Vellum pocket style (10 options)
    IDM_GLOBAL_STYLE_BASE = 1060, // 1060..1069

    IDM_TOGGLE_PIN = 1040,
    IDM_ADD_FILES = 1043,
    IDM_ADD_FOLDER = 1044,
    IDM_REFRESH_THEME = 1045,
    IDM_RESET_SIZE = 1046,
    IDM_EXIT = 1099,
};

enum VellumStyle {
    VS_LIGHT_PEARL = 0,  // 浅色珠光磨砂 (Proofs / Field Studies)
    VS_DARK_SMOKED = 1,  // 深色烟熏黑玻璃 (Night Reels)
    VS_LIQUID_CLEAR = 2, // 清透液态玻璃
    VS_FROST_BLUE = 3,   // 经典天蓝磨砂
    VS_FROST_TEAL = 4,   // 薄荷青磨砂
    VS_FROST_PURPLE = 5, // 星光紫磨砂
    VS_FROST_PINK = 6,   // 珊瑚粉磨砂
    VS_FROST_ORANGE = 7, // 暖阳橙磨砂
    VS_FROST_GREEN = 8,  // 翡翠绿磨砂
    VS_FROST_GRAY = 9,   // 石墨灰磨砂
    VS_COUNT = 10
};

static const wchar_t* kStyleNames[VS_COUNT] = {
    L"浅色珠光磨砂",
    L"深色烟熏黑玻璃",
    L"清透液态玻璃",
    L"经典天蓝磨砂",
    L"薄荷青磨砂",
    L"星光紫磨砂",
    L"珊瑚粉磨砂",
    L"暖阳橙磨砂",
    L"翡翠绿磨砂",
    L"石墨灰磨砂",
};

static const COLORREF kPresetColors[VS_COUNT] = {
    RGB(242, 238, 234), // Light Pearl (warm alabaster)
    RGB(34, 30, 38),    // Dark Smoked
    RGB(170, 210, 245), // Liquid Clear tint
    RGB(96, 178, 248),  // Sky Blue
    RGB(86, 206, 198),  // Mint Teal
    RGB(164, 134, 244), // Iris Purple
    RGB(244, 144, 172), // Coral Pink
    RGB(246, 178, 114), // Amber Orange
    RGB(102, 208, 158), // Emerald Green
    RGB(122, 130, 144), // Graphite Gray
};

enum ResizeZone {
    RZ_NONE = 0,
    RZ_LEFT = 1,
    RZ_RIGHT = 2,
    RZ_TOP = 4,
    RZ_BOTTOM = 8,
};

static const COLORREF kDefaultClassicColor = RGB(56, 178, 255);
static const UINT_PTR kTimerBg = 1;
static const UINT_PTR kTimerAnim = 2;

struct PreviewCard {
    std::wstring path;
    std::wstring name;
    bool isImage = false;
    bool thumbTried = false;
    Bitmap* thumb = nullptr; // Small 140x96 cached thumbnail
};

struct ShelfItem {
    std::wstring path;
    std::wstring name;
    bool isDir = false;
    int subCount = 0;                // Actual count of items if folder, else 1
    int styleOverride = -1;          // -1 = inherit global pocket style, 0..9 = VellumStyle, -2 = custom RGB color
    COLORREF color = kDefaultClassicColor;
    std::vector<PreviewCard> cards;  // 1..3 cards inside this pocket (real sub-files for folders, self for files)
    bool cardsScanned = false;

    // Per-item spring animation state for silky smooth Vellum hover fan-out
    float openPos = 0.0f;
    float openVel = 0.0f;
    float cardLift[3] = { 0.0f, 0.0f, 0.0f };
};

// ---------- Global State ----------
static HINSTANCE g_hInst = nullptr;
static HWND g_hwnd = nullptr;
static std::wstring g_appDir;
static std::wstring g_dataFile;
static std::vector<ShelfItem> g_items;

static bool g_vellumIcons = true;         // true = Vellum Frosted Pocket Folders, false = Classic macOS Blue Folders
static int g_globalVellumStyle = VS_LIGHT_PEARL;
static bool g_shelfFrosted = false;       // Outer shelf: false = Liquid Glass, true = Frosted Glass
static bool g_pinnedTop = false;
static bool g_isDark = true;

static int g_winX = -1;
static int g_winY = -1;
static int g_winW = 0;
static int g_winH = 0;
static int g_scrollY = 0;

// Cached wallpaper crop + pre-shaded outer glass shelf (w x h, premultiplied ARGB)
static std::vector<uint32_t> g_wpCrop;
static std::vector<uint32_t> g_glassPixels;
static int g_glassW = 0;
static int g_glassH = 0;
static std::wstring g_lastWpPath;
static ULONGLONG g_lastWpWriteTime = 0;
static COLORREF g_customColors[16] = {};

// Temporary in-memory screen wallpaper cache active ONLY during drag/resize for 60fps zero-lag glass tracking!
// Freed immediately on mouse-up so resting memory stays < 5 MB.
static std::vector<uint32_t> g_dragWpBuf;
static int g_dragWpW = 0;
static int g_dragWpH = 0;

// Layout constants (logical 96-DPI px)
static float g_dpiScale = 1.0f;
// Classic icon mode cell size
static const int kClassicPadX = 16;
static const int kClassicPadY = 16;
static const int kClassicCellW = 74;
static const int kClassicCellH = 74;
static const int kClassicGapX = 6;
static const int kClassicGapY = 8;

// Vellum pocket folder mode cell size (72x57, spacing 29x20)
static const int kVellumPadX = 22;
static const int kVellumPadTop = 26;
static const int kVellumPadBot = 18;
static const int kVellumCellW = 72;
static const int kVellumCellH = 57;
static const int kVellumGapX = 29;
static const int kVellumGapY = 20;

static const int kMinW = 148;
static const int kMinH = 124;
static const int kResizeGrip = 9;

// Interaction state
static bool g_windowHovered = false;
static bool g_toggleGlassHovered = false;
static bool g_toggleIconHovered = false;
static int g_hoverIndex = -1;
static int g_hoverSubCard = -1;      // 0..2 when hovering a fanned-out sub-card inside hovered Vellum folder
static int g_pressIndex = -1;
static int g_pressSubCard = -1;
static int g_dragIndex = -1;
static int g_dropTargetIndex = -1;
static POINT g_pressPt = { 0, 0 };
static bool g_mouseTracking = false;
static bool g_animRunning = false;

static bool g_movingWindow = false;
static int g_resizeZone = RZ_NONE;
static POINT g_dragStartScreen = { 0, 0 };
static RECT g_dragStartRect = { 0, 0, 0, 0 };
static ULONGLONG g_lastDragRedraw = 0;

// Hit boxes for currently hovered folder's fanned-out sub-cards
struct SubCardHit {
    int slot = -1;
    RectF rect;
};
static int g_subHitOwner = -1;
static std::vector<SubCardHit> g_subCardHits;

static int S(int v) { return static_cast<int>(std::lround(v * g_dpiScale)); }
static float SF(float v) { return v * g_dpiScale; }

// ---------- String / Path / Memory Helpers ----------
static std::string ToUtf8(const std::wstring& ws) {
    if (ws.empty()) return {};
    int len = WideCharToMultiByte(CP_UTF8, 0, ws.c_str(), (int)ws.size(), nullptr, 0, nullptr, nullptr);
    std::string out(len, '\0');
    WideCharToMultiByte(CP_UTF8, 0, ws.c_str(), (int)ws.size(), &out[0], len, nullptr, nullptr);
    return out;
}

static std::wstring FromUtf8(const std::string& s) {
    if (s.empty()) return {};
    int len = MultiByteToWideChar(CP_UTF8, 0, s.c_str(), (int)s.size(), nullptr, 0);
    std::wstring out(len, L'\0');
    MultiByteToWideChar(CP_UTF8, 0, s.c_str(), (int)s.size(), &out[0], len);
    return out;
}

static std::wstring ExtractFileName(const std::wstring& path) {
    std::wstring clean = path;
    while (clean.size() > 3 && (clean.back() == L'\\' || clean.back() == L'/')) clean.pop_back();
    size_t pos = clean.find_last_of(L"\\/");
    return (pos == std::wstring::npos) ? clean : clean.substr(pos + 1);
}

static bool IsImageExtension(const std::wstring& path) {
    size_t dot = path.find_last_of(L'.');
    if (dot == std::wstring::npos) return false;
    std::wstring ext = path.substr(dot);
    std::transform(ext.begin(), ext.end(), ext.begin(), ::towlower);
    return ext == L".png" || ext == L".jpg" || ext == L".jpeg" || ext == L".bmp" || ext == L".gif" || ext == L".tif" || ext == L".tiff";
}

static bool PathExists(const std::wstring& path) {
    return GetFileAttributesW(path.c_str()) != INVALID_FILE_ATTRIBUTES;
}

static bool IsDirectory(const std::wstring& path) {
    DWORD attr = GetFileAttributesW(path.c_str());
    return (attr != INVALID_FILE_ATTRIBUTES) && ((attr & FILE_ATTRIBUTE_DIRECTORY) != 0);
}

static ULONGLONG GetFileWriteTime(const std::wstring& path) {
    WIN32_FILE_ATTRIBUTE_DATA fad = {};
    if (!GetFileAttributesExW(path.c_str(), GetFileExInfoStandard, &fad)) return 0;
    ULARGE_INTEGER ui;
    ui.LowPart = fad.ftLastWriteTime.dwLowDateTime;
    ui.HighPart = fad.ftLastWriteTime.dwHighDateTime;
    return ui.QuadPart;
}

static std::string ColorToHex(COLORREF c) {
    char buf[16];
    snprintf(buf, sizeof(buf), "%02X%02X%02X", GetRValue(c), GetGValue(c), GetBValue(c));
    return buf;
}

static COLORREF HexToColor(const std::string& hex) {
    if (hex.size() != 6) return kDefaultClassicColor;
    try {
        unsigned int v = std::stoul(hex, nullptr, 16);
        return RGB((v >> 16) & 255, (v >> 8) & 255, v & 255);
    } catch (...) {
        return kDefaultClassicColor;
    }
}

static void TrimMemory() {
    SetProcessWorkingSetSize(GetCurrentProcess(), (SIZE_T)-1, (SIZE_T)-1);
}

static void FreeItemCards(ShelfItem& it) {
    for (auto& c : it.cards) {
        if (c.thumb) { delete c.thumb; c.thumb = nullptr; }
    }
    it.cards.clear();
    it.cardsScanned = false;
}

static void EnsureCardThumb(PreviewCard& card) {
    if (!card.isImage || card.thumbTried) return;
    card.thumbTried = true;
    if (!PathExists(card.path)) return;

    Bitmap* raw = Bitmap::FromFile(card.path.c_str(), FALSE);
    if (raw && raw->GetLastStatus() == Ok && raw->GetWidth() > 0 && raw->GetHeight() > 0) {
        const int tw = 148, th = 98;
        double rw = (double)raw->GetWidth(), rh = (double)raw->GetHeight();
        double scale = std::max(tw / rw, th / rh);
        double sw = tw / scale, sh = th / scale;
        float sx = (float)((rw - sw) * 0.5);
        float sy = (float)((rh - sh) * 0.5);

        Bitmap* smallBmp = new Bitmap(tw, th, PixelFormat32bppPARGB);
        Graphics g(smallBmp);
        g.SetInterpolationMode(InterpolationModeHighQualityBicubic);
        g.DrawImage(raw, RectF(0, 0, (float)tw, (float)th), sx, sy, (float)sw, (float)sh, UnitPixel);
        card.thumb = smallBmp;
    }
    delete raw;
    TrimMemory();
}

static void EnsureItemCardsScanned(ShelfItem& it) {
    if (it.cardsScanned) return;
    it.cardsScanned = true;
    it.isDir = IsDirectory(it.path);
    it.cards.clear();

    if (it.isDir) {
        // Scan real files inside the folder (prioritize up to 3 items, images first for visual richness!)
        std::wstring pattern = it.path;
        if (!pattern.empty() && pattern.back() != L'\\') pattern += L'\\';
        pattern += L'*';

        WIN32_FIND_DATAW fd = {};
        HANDLE hFind = FindFirstFileW(pattern.c_str(), &fd);
        std::vector<PreviewCard> imgCards, docCards;
        int totalCount = 0;

        if (hFind != INVALID_HANDLE_VALUE) {
            do {
                if (wcscmp(fd.cFileName, L".") == 0 || wcscmp(fd.cFileName, L"..") == 0) continue;
                if (fd.dwFileAttributes & FILE_ATTRIBUTE_HIDDEN) continue;
                totalCount++;
                if ((int)(imgCards.size() + docCards.size()) < 12) {
                    std::wstring full = it.path + (it.path.back() == L'\\' ? L"" : L"\\") + fd.cFileName;
                    PreviewCard pc;
                    pc.path = full;
                    pc.name = fd.cFileName;
                    pc.isImage = ((fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) == 0) && IsImageExtension(full);
                    if (pc.isImage) imgCards.push_back(pc);
                    else docCards.push_back(pc);
                }
            } while (FindNextFileW(hFind, &fd));
            FindClose(hFind);
        }

        it.subCount = totalCount;
        // Put up to 3 representative cards (mix images + docs nicely so paper & photos both shine!)
        for (const auto& c : docCards) { if (it.cards.size() < 2) it.cards.push_back(c); }
        for (const auto& c : imgCards) { if (it.cards.size() < 3) it.cards.push_back(c); }
        for (const auto& c : docCards) {
            if (it.cards.size() >= 3) break;
            bool exists = false;
            for (const auto& ex : it.cards) if (ex.path == c.path) exists = true;
            if (!exists) it.cards.push_back(c);
        }

        // If folder is empty, provide 2 elegant blank cream-white paper sheets so the pocket still looks lush
        if (it.cards.empty()) {
            PreviewCard p1; p1.path = it.path; p1.name = it.name; p1.isImage = false;
            PreviewCard p2; p2.path = it.path; p2.name = L""; p2.isImage = false;
            it.cards.push_back(p2);
            it.cards.push_back(p1);
        }
    } else {
        // Single file item: 2 layered cream-white sheets (back blank paper + front file/image card)
        it.subCount = 1;
        PreviewCard backSheet;
        backSheet.path = it.path;
        backSheet.name = L"";
        backSheet.isImage = false;

        PreviewCard frontCard;
        frontCard.path = it.path;
        frontCard.name = it.name;
        frontCard.isImage = IsImageExtension(it.path);

        it.cards.push_back(backSheet);
        it.cards.push_back(frontCard);
    }
}

// ---------- Persistence ----------
static void InitPaths() {
    wchar_t buf[MAX_PATH] = {};
    GetModuleFileNameW(nullptr, buf, MAX_PATH);
    std::wstring exe(buf);
    size_t pos = exe.find_last_of(L"\\/");
    g_appDir = (pos != std::wstring::npos) ? exe.substr(0, pos) : L".";
    g_dataFile = g_appDir + L"\\shelf_data.txt";
}

static void SaveState() {
    std::ofstream out(g_dataFile, std::ios::binary | std::ios::trunc);
    if (!out) return;
    out << "PIN=" << (g_pinnedTop ? "1" : "0") << "\n";
    out << "ICON=" << (g_vellumIcons ? "vellum" : "classic") << "\n";
    out << "VSTYLE=" << g_globalVellumStyle << "\n";
    out << "STYLE=" << (g_shelfFrosted ? "frosted" : "liquid") << "\n";
    out << "X=" << g_winX << "\n";
    out << "Y=" << g_winY << "\n";
    out << "W=" << g_winW << "\n";
    out << "H=" << g_winH << "\n";
    for (const auto& item : g_items) {
        std::wstring safeName = item.name;
        std::replace(safeName.begin(), safeName.end(), L'|', L' ');
        out << "ITEM3=" << item.styleOverride << "|" << ColorToHex(item.color) << "|"
            << ToUtf8(safeName) << "|" << ToUtf8(item.path) << "\n";
    }
}

static void LoadState() {
    for (auto& it : g_items) FreeItemCards(it);
    g_items.clear();

    std::ifstream in(g_dataFile, std::ios::binary);
    if (!in) return;
    std::string line;
    while (std::getline(in, line)) {
        if (!line.empty() && line.back() == '\r') line.pop_back();
        if (line.rfind("PIN=", 0) == 0) g_pinnedTop = (line.substr(4) == "1");
        else if (line.rfind("ICON=", 0) == 0) g_vellumIcons = (line.substr(5) != "classic");
        else if (line.rfind("VSTYLE=", 0) == 0) {
            try { g_globalVellumStyle = std::clamp(std::stoi(line.substr(7)), 0, VS_COUNT - 1); } catch (...) {}
        }
        else if (line.rfind("STYLE=", 0) == 0) g_shelfFrosted = (line.substr(6) == "frosted");
        else if (line.rfind("X=", 0) == 0) { try { g_winX = std::stoi(line.substr(2)); } catch (...) {} }
        else if (line.rfind("Y=", 0) == 0) { try { g_winY = std::stoi(line.substr(2)); } catch (...) {} }
        else if (line.rfind("W=", 0) == 0) { try { g_winW = std::stoi(line.substr(2)); } catch (...) {} }
        else if (line.rfind("H=", 0) == 0) { try { g_winH = std::stoi(line.substr(2)); } catch (...) {} }
        else if (line.rfind("ITEM3=", 0) == 0) {
            std::string body = line.substr(6);
            size_t p1 = body.find('|');
            size_t p2 = (p1 != std::string::npos) ? body.find('|', p1 + 1) : std::string::npos;
            size_t p3 = (p2 != std::string::npos) ? body.find('|', p2 + 1) : std::string::npos;
            if (p1 != std::string::npos && p2 != std::string::npos && p3 != std::string::npos) {
                ShelfItem it;
                try { it.styleOverride = std::stoi(body.substr(0, p1)); } catch (...) { it.styleOverride = -1; }
                it.color = HexToColor(body.substr(p1 + 1, p2 - p1 - 1));
                it.name = FromUtf8(body.substr(p2 + 1, p3 - p2 - 1));
                it.path = FromUtf8(body.substr(p3 + 1));
                if (!it.path.empty()) {
                    if (it.name.empty()) it.name = ExtractFileName(it.path);
                    g_items.push_back(it);
                }
            }
        }
        else if (line.rfind("ITEM2=", 0) == 0) {
            std::string body = line.substr(6);
            size_t p1 = body.find('|');
            size_t p2 = (p1 != std::string::npos) ? body.find('|', p1 + 1) : std::string::npos;
            if (p1 != std::string::npos && p2 != std::string::npos) {
                ShelfItem it;
                it.color = HexToColor(body.substr(0, p1));
                it.name = FromUtf8(body.substr(p1 + 1, p2 - p1 - 1));
                it.path = FromUtf8(body.substr(p2 + 1));
                if (!it.path.empty()) {
                    if (it.name.empty()) it.name = ExtractFileName(it.path);
                    g_items.push_back(it);
                }
            }
        }
        else if (line.rfind("ITEM=", 0) == 0) {
            std::wstring p = FromUtf8(line.substr(5));
            if (!p.empty()) {
                ShelfItem it;
                it.path = p;
                it.name = ExtractFileName(p);
                g_items.push_back(it);
            }
        }
    }
}

static bool AddItemPath(const std::wstring& rawPath) {
    if (rawPath.empty() || !PathExists(rawPath)) return false;
    for (const auto& existing : g_items) {
        if (_wcsicmp(existing.path.c_str(), rawPath.c_str()) == 0) return false;
    }
    ShelfItem it;
    it.path = rawPath;
    it.name = ExtractFileName(rawPath);
    g_items.push_back(it);
    return true;
}

// ---------- Optical Glass Math & Fast Box Blur ----------
static inline int ClampI(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
static inline double Clamp01(double v) { return v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v); }

static inline uint32_t Premul(int a, int r, int g, int b) {
    if (a >= 255) return 0xFF000000u | ((uint32_t)r << 16) | ((uint32_t)g << 8) | (uint32_t)b;
    if (a <= 0) return 0;
    return ((uint32_t)a << 24) | ((uint32_t)(r * a / 255) << 16) | ((uint32_t)(g * a / 255) << 8) | (uint32_t)(b * a / 255);
}

static double RoundedRectDist(double px, double py, double hw, double hh, double r) {
    double qx = std::abs(px) - (hw - r);
    double qy = std::abs(py) - (hh - r);
    if (qx > 0.0 && qy > 0.0) return r - std::sqrt(qx * qx + qy * qy);
    return r - std::max(qx, qy);
}

static double RoundedRectDistNorm(double px, double py, double hw, double hh, double r, double& nx, double& ny) {
    double qx = std::abs(px) - (hw - r);
    double qy = std::abs(py) - (hh - r);
    if (qx > 0.0 && qy > 0.0) {
        double l = std::sqrt(qx * qx + qy * qy);
        if (l < 1e-6) l = 1.0;
        nx = (qx / l) * (px >= 0.0 ? 1.0 : -1.0);
        ny = (qy / l) * (py >= 0.0 ? 1.0 : -1.0);
        return r - l;
    }
    if (qx > qy) { nx = (px >= 0.0 ? 1.0 : -1.0); ny = 0.0; return r - qx; }
    nx = 0.0; ny = (py >= 0.0 ? 1.0 : -1.0); return r - qy;
}

static inline uint32_t SampleBilinear(const std::vector<uint32_t>& img, int w, int h, double fx, double fy) {
    int x0 = ClampI((int)std::floor(fx), 0, w - 1), x1 = ClampI(x0 + 1, 0, w - 1);
    int y0 = ClampI((int)std::floor(fy), 0, h - 1), y1 = ClampI(y0 + 1, 0, h - 1);
    double wx = fx - std::floor(fx), wy = fy - std::floor(fy);

    uint32_t c00 = img[(size_t)y0 * w + x0], c10 = img[(size_t)y0 * w + x1];
    uint32_t c01 = img[(size_t)y1 * w + x0], c11 = img[(size_t)y1 * w + x1];
    double w00 = (1.0 - wx) * (1.0 - wy), w10 = wx * (1.0 - wy), w01 = (1.0 - wx) * wy, w11 = wx * wy;

    int r = (int)(((c00 >> 16) & 255) * w00 + ((c10 >> 16) & 255) * w10 + ((c01 >> 16) & 255) * w01 + ((c11 >> 16) & 255) * w11);
    int g = (int)(((c00 >> 8) & 255) * w00 + ((c10 >> 8) & 255) * w10 + ((c01 >> 8) & 255) * w01 + ((c11 >> 8) & 255) * w11);
    int b = (int)((c00 & 255) * w00 + (c10 & 255) * w10 + (c01 & 255) * w01 + (c11 & 255) * w11);
    return 0xFF000000u | ((uint32_t)r << 16) | ((uint32_t)g << 8) | (uint32_t)b;
}

static void BoxBlurH(const std::vector<uint32_t>& src, std::vector<uint32_t>& dst, int w, int h, int r) {
    if (r < 1) { dst = src; return; }
    int d = r * 2 + 1;
    for (int y = 0; y < h; ++y) {
        size_t row = (size_t)y * w;
        int sr = 0, sg = 0, sb = 0;
        for (int i = -r; i <= r; ++i) {
            uint32_t c = src[row + ClampI(i, 0, w - 1)];
            sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255;
        }
        for (int x = 0; x < w; ++x) {
            dst[row + x] = 0xFF000000u | ((uint32_t)(sr / d) << 16) | ((uint32_t)(sg / d) << 8) | (uint32_t)(sb / d);
            uint32_t cOut = src[row + ClampI(x - r, 0, w - 1)];
            uint32_t cIn  = src[row + ClampI(x + r + 1, 0, w - 1)];
            sr += ((cIn >> 16) & 255) - ((cOut >> 16) & 255);
            sg += ((cIn >> 8) & 255)  - ((cOut >> 8) & 255);
            sb += (cIn & 255)         - (cOut & 255);
        }
    }
}

static void BoxBlurV(const std::vector<uint32_t>& src, std::vector<uint32_t>& dst, int w, int h, int r) {
    if (r < 1) { dst = src; return; }
    int d = r * 2 + 1;
    for (int x = 0; x < w; ++x) {
        int sr = 0, sg = 0, sb = 0;
        for (int i = -r; i <= r; ++i) {
            uint32_t c = src[(size_t)ClampI(i, 0, h - 1) * w + x];
            sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255;
        }
        for (int y = 0; y < h; ++y) {
            dst[(size_t)y * w + x] = 0xFF000000u | ((uint32_t)(sr / d) << 16) | ((uint32_t)(sg / d) << 8) | (uint32_t)(sb / d);
            uint32_t cOut = src[(size_t)ClampI(y - r, 0, h - 1) * w + x];
            uint32_t cIn  = src[(size_t)ClampI(y + r + 1, 0, h - 1) * w + x];
            sr += ((cIn >> 16) & 255) - ((cOut >> 16) & 255);
            sg += ((cIn >> 8) & 255)  - ((cOut >> 8) & 255);
            sb += (cIn & 255)         - (cOut & 255);
        }
    }
}

static double ShadeLiquidGlass(std::vector<uint32_t>& buf, int w, int h, double radius) {
    std::vector<uint32_t> blur = buf;
    std::vector<uint32_t> tmp((size_t)w * h);
    int blurR = std::max(1, S(2));
    BoxBlurH(blur, tmp, w, h, blurR);
    BoxBlurV(tmp, blur, w, h, blurR);

    double hw = w * 0.5, hh = h * 0.5;
    double band = SF(15.0f);
    double lumaSum = 0.0;
    int lumaCnt = 0;

    for (int y = 0; y < h; y += 2) {
        for (int x = 0; x < w; x += 2) {
            if (RoundedRectDist(x + 0.5 - hw, y + 0.5 - hh, hw, hh, radius) >= band) {
                uint32_t c = blur[(size_t)y * w + x];
                lumaSum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
                lumaCnt++;
            }
        }
    }
    double bgLuma = lumaCnt > 0 ? lumaSum / lumaCnt : 0.4;
    bool isDark = bgLuma < 0.50;
    double whiteTint = isDark ? 0.03 : 0.10;
    double sheenPeak = isDark ? 0.10 : 0.16;

    for (int y = 0; y < h; ++y) {
        double py = y + 0.5 - hh;
        double topRatio = (double)y / h;
        for (int x = 0; x < w; ++x) {
            double px = x + 0.5 - hw, nx = 0.0, ny = 0.0;
            double dist = RoundedRectDistNorm(px, py, hw, hh, radius, nx, ny);
            if (dist < -1.0) { buf[(size_t)y * w + x] = 0; continue; }

            double r, g, b;
            if (dist < band && dist >= 0.0) {
                double t = 1.0 - dist / band;
                double s = t * t * (3.0 - 2.0 * t);
                double disp = s * SF(10.5f);
                uint32_t cR = SampleBilinear(blur, w, h, x - nx * disp * 0.90, y - ny * disp * 0.90);
                uint32_t cG = SampleBilinear(blur, w, h, x - nx * disp * 1.05, y - ny * disp * 1.05);
                uint32_t cB = SampleBilinear(blur, w, h, x - nx * disp * 1.22, y - ny * disp * 1.22);
                r = (cR >> 16) & 255; g = (cG >> 8) & 255; b = cB & 255;
            } else {
                uint32_t c = blur[(size_t)y * w + x];
                r = (c >> 16) & 255; g = (c >> 8) & 255; b = c & 255;
            }

            double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
            r = lum + (r - lum) * 1.25; g = lum + (g - lum) * 1.25; b = lum + (b - lum) * 1.25;

            if (topRatio < 0.36) {
                double sh = 1.0 - topRatio / 0.36;
                sh = sh * sh * sheenPeak;
                r = r * (1.0 - sh) + 255.0 * sh; g = g * (1.0 - sh) + 255.0 * sh; b = b * (1.0 - sh) + 255.0 * sh;
            }
            r = r * (1.0 - whiteTint) + 255.0 * whiteTint;
            g = g * (1.0 - whiteTint) + 255.0 * whiteTint;
            b = b * (1.0 - whiteTint) + 255.0 * whiteTint;

            if (dist < 10.0 && dist >= 0.0 && ny > 0.3) {
                double sh = (1.0 - dist / 10.0) * ny * (isDark ? 0.20 : 0.14);
                r *= (1.0 - sh); g *= (1.0 - sh); b *= (1.0 - sh);
            }

            double dir = (-nx - ny) * 0.7071;
            if (dist >= 2.0 && dist < 5.5) {
                double bv = 1.0 - std::abs(dist - 3.5) / 2.0;
                if (bv > 0.0) {
                    double bevel = bv * bv * (dir > 0.0 ? 0.15 : 0.08);
                    r = r * (1.0 - bevel) + 255.0 * bevel; g = g * (1.0 - bevel) + 255.0 * bevel; b = b * (1.0 - bevel) + 255.0 * bevel;
                }
            }
            if (dist >= 0.0 && dist < 2.0) {
                double spec = dir > 0.0 ? (0.40 + 0.56 * dir) : (0.18 + 0.36 * (-dir));
                double edge = 1.0 - dist / 2.0;
                edge = edge * edge * spec;
                r = r * (1.0 - edge) + 255.0 * edge; g = g * (1.0 - edge) + 255.0 * edge; b = b * (1.0 - edge) + 255.0 * edge;
            }

            int aa = (dist < 0.0) ? (int)(Clamp01(1.0 + dist) * 255.0) : 255;
            buf[(size_t)y * w + x] = Premul(aa, ClampI((int)r, 0, 255), ClampI((int)g, 0, 255), ClampI((int)b, 0, 255));
        }
    }
    return bgLuma;
}

static double ShadeFrostedGlass(std::vector<uint32_t>& buf, int w, int h, double radius) {
    std::vector<uint32_t> tmp((size_t)w * h);
    int br = std::max(4, S(10));
    BoxBlurH(buf, tmp, w, h, br); BoxBlurV(tmp, buf, w, h, br);
    BoxBlurH(buf, tmp, w, h, br); BoxBlurV(tmp, buf, w, h, br);
    BoxBlurH(buf, tmp, w, h, std::max(2, br / 2)); BoxBlurV(tmp, buf, w, h, std::max(2, br / 2));

    double hw = w * 0.5, hh = h * 0.5;
    double lumaSum = 0.0;
    int lumaCnt = 0;
    for (int y = 0; y < h; y += 3) {
        for (int x = 0; x < w; x += 3) {
            uint32_t c = buf[(size_t)y * w + x];
            lumaSum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
            lumaCnt++;
        }
    }
    double bgLuma = lumaCnt > 0 ? lumaSum / lumaCnt : 0.4;
    bool isDark = bgLuma < 0.52;

    uint32_t seed = 2463534242u;
    for (int y = 0; y < h; ++y) {
        double py = y + 0.5 - hh;
        for (int x = 0; x < w; ++x) {
            uint32_t c = buf[(size_t)y * w + x];
            double r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;

            if (isDark) {
                r = r * 0.58 + 22.0 * 0.42; g = g * 0.58 + 24.0 * 0.42; b = b * 0.58 + 30.0 * 0.42;
            } else {
                r = r * 0.44 + 255.0 * 0.56; g = g * 0.44 + 255.0 * 0.56; b = b * 0.44 + 255.0 * 0.56;
            }

            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            double n = ((int)(seed & 15) - 7.5) * (isDark ? 0.35 : 0.45);
            r += n; g += n; b += n;

            double nx = 0.0, ny = 0.0;
            double dist = RoundedRectDistNorm(x + 0.5 - hw, py, hw, hh, radius, nx, ny);
            if (dist < -1.0) { buf[(size_t)y * w + x] = 0; continue; }
            if (dist < 0.0) {
                double alpha = Clamp01(1.0 + dist);
                buf[(size_t)y * w + x] = Premul((int)(alpha * 255.0), ClampI((int)r, 0, 255), ClampI((int)g, 0, 255), ClampI((int)b, 0, 255));
                continue;
            }
            if (dist < 1.4) {
                double dir = (-nx - ny) * 0.7071;
                double rim = isDark ? (1.0 - dist / 1.4) * (dir > 0.0 ? 0.24 : 0.10) : (1.0 - dist / 1.4) * 0.65;
                r = r * (1.0 - rim) + 255.0 * rim; g = g * (1.0 - rim) + 255.0 * rim; b = b * (1.0 - rim) + 255.0 * rim;
            }
            buf[(size_t)y * w + x] = 0xFF000000u | ((uint32_t)ClampI((int)r, 0, 255) << 16)
                                   | ((uint32_t)ClampI((int)g, 0, 255) << 8)
                                   | (uint32_t)ClampI((int)b, 0, 255);
        }
    }
    return bgLuma;
}

// Fast drag wallpaper cache: decodes wallpaper ONCE at drag start into a compact half-res screen buffer,
// enabling <1ms zero-lag real-time glass updates on every mouse move, then frees immediately on mouse up!
static void BeginDragWallpaperCache() {
    g_dragWpBuf.clear();
    g_dragWpW = 0;
    g_dragWpH = 0;

    int sw = std::max(1, GetSystemMetrics(SM_CXSCREEN));
    int sh = std::max(1, GetSystemMetrics(SM_CYSCREEN));
    int cw = std::max(320, sw / 2);
    int ch = std::max(180, sh / 2);

    Bitmap tmpBmp(cw, ch, PixelFormat32bppARGB);
    bool loaded = false;
    wchar_t wpPath[MAX_PATH] = {};
    SystemParametersInfoW(SPI_GETDESKWALLPAPER, MAX_PATH, wpPath, 0);

    if (wpPath[0] != L'\0' && PathExists(wpPath)) {
        Bitmap* wp = Bitmap::FromFile(wpPath, FALSE);
        if (wp && wp->GetLastStatus() == Ok && wp->GetWidth() > 0 && wp->GetHeight() > 0) {
            double imgW = (double)wp->GetWidth(), imgH = (double)wp->GetHeight();
            double scale = std::max((double)sw / imgW, (double)sh / imgH);
            double visW = sw / scale, visH = sh / scale;
            float srcX = (float)((imgW - visW) * 0.5);
            float srcY = (float)((imgH - visH) * 0.5);
            Graphics g(&tmpBmp);
            g.SetInterpolationMode(InterpolationModeLowQuality);
            g.DrawImage(wp, RectF(0, 0, (float)cw, (float)ch), srcX, srcY, (float)visW, (float)visH, UnitPixel);
            loaded = true;
        }
        delete wp;
    }
    if (!loaded) {
        DWORD bg = GetSysColor(COLOR_DESKTOP);
        Graphics g(&tmpBmp);
        g.Clear(Color(255, GetRValue(bg), GetGValue(bg), GetBValue(bg)));
    }

    g_dragWpBuf.assign((size_t)cw * ch, 0);
    g_dragWpW = cw;
    g_dragWpH = ch;
    BitmapData bd = {};
    Rect lockRc(0, 0, cw, ch);
    if (tmpBmp.LockBits(&lockRc, ImageLockModeRead, PixelFormat32bppARGB, &bd) == Ok) {
        for (int y = 0; y < ch; ++y) {
            memcpy(&g_dragWpBuf[(size_t)y * cw], (const BYTE*)bd.Scan0 + y * bd.Stride, (size_t)cw * sizeof(uint32_t));
        }
        tmpBmp.UnlockBits(&bd);
    }
}

static void EndDragWallpaperCache() {
    g_dragWpBuf.clear();
    g_dragWpBuf.shrink_to_fit();
    g_dragWpW = 0;
    g_dragWpH = 0;
}

static void RebuildGlassSurface(bool fastDragMode = false) {
    if (g_winW <= 0 || g_winH <= 0) return;

    int sw = std::max(1, GetSystemMetrics(SM_CXSCREEN));
    int sh = std::max(1, GetSystemMetrics(SM_CYSCREEN));
    int w = g_winW, h = g_winH;

    g_wpCrop.assign((size_t)w * h, 0);
    g_glassW = w;
    g_glassH = h;

    if (fastDragMode && g_dragWpW > 0 && g_dragWpH > 0 && g_dragWpBuf.size() == (size_t)g_dragWpW * g_dragWpH) {
        // Ultra-fast pure in-memory nearest/linear crop (< 0.4ms, zero disk I/O!)
        double sxScale = (double)g_dragWpW / sw;
        double syScale = (double)g_dragWpH / sh;
        for (int y = 0; y < h; ++y) {
            int sy = ClampI((int)((g_winY + y) * syScale), 0, g_dragWpH - 1);
            const uint32_t* sRow = &g_dragWpBuf[(size_t)sy * g_dragWpW];
            uint32_t* dRow = &g_wpCrop[(size_t)y * w];
            for (int x = 0; x < w; ++x) {
                int sx = ClampI((int)((g_winX + x) * sxScale), 0, g_dragWpW - 1);
                dRow[x] = sRow[sx];
            }
        }
    } else {
        wchar_t wpPath[MAX_PATH] = {};
        SystemParametersInfoW(SPI_GETDESKWALLPAPER, MAX_PATH, wpPath, 0);
        g_lastWpPath = wpPath;
        g_lastWpWriteTime = (wpPath[0] != L'\0') ? GetFileWriteTime(wpPath) : 0;

        Bitmap cropBmp(w, h, PixelFormat32bppARGB);
        bool loadedWp = false;

        if (wpPath[0] != L'\0' && PathExists(wpPath)) {
            Bitmap* wp = Bitmap::FromFile(wpPath, FALSE);
            if (wp && wp->GetLastStatus() == Ok && wp->GetWidth() > 0 && wp->GetHeight() > 0) {
                double imgW = (double)wp->GetWidth(), imgH = (double)wp->GetHeight();
                double scale = std::max((double)sw / imgW, (double)sh / imgH);
                double visW = sw / scale, visH = sh / scale;
                double offX = (imgW - visW) * 0.5, offY = (imgH - visH) * 0.5;

                float srcX = (float)(offX + (g_winX / (double)sw) * visW);
                float srcY = (float)(offY + (g_winY / (double)sh) * visH);
                float srcW = (float)((w / (double)sw) * visW);
                float srcH = (float)((h / (double)sh) * visH);

                Graphics g(&cropBmp);
                g.SetInterpolationMode(InterpolationModeHighQualityBilinear);
                g.DrawImage(wp, RectF(0, 0, (float)w, (float)h), srcX, srcY, srcW, srcH, UnitPixel);
                loadedWp = true;
            }
            delete wp;
        }

        if (!loadedWp) {
            DWORD bg = GetSysColor(COLOR_DESKTOP);
            Graphics g(&cropBmp);
            g.Clear(Color(255, GetRValue(bg), GetGValue(bg), GetBValue(bg)));
        }

        BitmapData bd = {};
        Rect lockRc(0, 0, w, h);
        if (cropBmp.LockBits(&lockRc, ImageLockModeRead, PixelFormat32bppARGB, &bd) == Ok) {
            for (int y = 0; y < h; ++y) {
                const uint32_t* srcRow = (const uint32_t*)((const BYTE*)bd.Scan0 + y * bd.Stride);
                memcpy(&g_wpCrop[(size_t)y * w], srcRow, (size_t)w * sizeof(uint32_t));
            }
            cropBmp.UnlockBits(&bd);
        }
    }

    g_glassPixels = g_wpCrop;
    double radius = SF(22.0f);
    double luma = g_shelfFrosted
        ? ShadeFrostedGlass(g_glassPixels, w, h, radius)
        : ShadeLiquidGlass(g_glassPixels, w, h, radius);
    g_isDark = (luma < 0.52);

    if (!fastDragMode) TrimMemory();
}

// ---------- Grid Layout Geometry ----------
static int ActivePadX() { return g_vellumIcons ? S(kVellumPadX) : S(kClassicPadX); }
static int ActivePadTop() { return g_vellumIcons ? S(kVellumPadTop) : S(kClassicPadY); }
static int ActivePadBot() { return g_vellumIcons ? S(kVellumPadBot) : S(kClassicPadY); }
static int ActiveCellW() { return g_vellumIcons ? S(kVellumCellW) : S(kClassicCellW); }
static int ActiveCellH() { return g_vellumIcons ? S(kVellumCellH) : S(kClassicCellH); }
static int ActiveGapX() { return g_vellumIcons ? S(kVellumGapX) : S(kClassicGapX); }
static int ActiveGapY() { return g_vellumIcons ? S(kVellumGapY) : S(kClassicGapY); }

static int CalcCols() {
    int innerW = std::max(1, g_winW - ActivePadX() * 2);
    int pitch = ActiveCellW() + ActiveGapX();
    return std::max(1, (innerW + ActiveGapX()) / pitch);
}

static int CalcTotalRows() {
    int cols = CalcCols();
    if (g_items.empty()) return 1;
    return ((int)g_items.size() + cols - 1) / cols;
}

static int MaxScrollY() {
    int rows = CalcTotalRows();
    int contentH = ActivePadTop() + ActivePadBot() + rows * ActiveCellH() + std::max(0, rows - 1) * ActiveGapY();
    return std::max(0, contentH - g_winH);
}

static RECT GetItemRect(int index) {
    int cols = CalcCols();
    int row = index / cols;
    int col = index % cols;
    int cw = ActiveCellW(), ch = ActiveCellH(), gx = ActiveGapX(), gy = ActiveGapY();
    int gridW = cols * cw + (cols - 1) * gx;
    int startX = std::max(ActivePadX(), (g_winW - gridW) / 2);
    int x = startX + col * (cw + gx);
    int y = ActivePadTop() + row * (ch + gy) - g_scrollY;
    return { x, y, x + cw, y + ch };
}

static RectF GetVellumPocketRect(const RECT& cell) {
    // Sleek compact Vellum ~1.44:1 landscape folder centered inside the cell
    float cw = (float)(cell.right - cell.left);
    float ch = (float)(cell.bottom - cell.top);
    float pw = cw - SF(4.0f);
    float ph = ch - SF(4.0f);
    return RectF(cell.left + (cw - pw) * 0.5f, cell.top + (ch - ph) * 0.5f, pw, ph);
}

static RECT GetToggleGlassRect() {
    int bw = S(26), bh = S(20);
    return { g_winW - bw - S(12), S(10), g_winW - S(12), S(10) + bh };
}

static RECT GetToggleIconRect() {
    RECT gr = GetToggleGlassRect();
    int bw = S(26), bh = S(20);
    return { gr.left - bw - S(6), S(10), gr.left - S(6), S(10) + bh };
}

static bool PtInRectSimple(const RECT& r, int x, int y) {
    return x >= r.left && x < r.right && y >= r.top && y < r.bottom;
}

static bool PtInRectF(const RectF& r, int x, int y) {
    return x >= r.X && x <= r.X + r.Width && y >= r.Y && y <= r.Y + r.Height;
}

static int HitTestItem(int x, int y, int* outSubCard = nullptr) {
    if (outSubCard) *outSubCard = -1;

    // First test hovered Vellum folder's fanned-out sub-cards (since they pop above the cell!)
    if (g_vellumIcons && g_subHitOwner >= 0 && g_subHitOwner < (int)g_items.size() && g_items[g_subHitOwner].openPos > 0.25f) {
        for (int i = (int)g_subCardHits.size() - 1; i >= 0; --i) {
            if (PtInRectF(g_subCardHits[i].rect, x, y)) {
                if (outSubCard) *outSubCard = g_subCardHits[i].slot;
                return g_subHitOwner;
            }
        }
    }

    for (int i = 0; i < (int)g_items.size(); ++i) {
        RECT r = GetItemRect(i);
        if (PtInRectSimple(r, x, y)) return i;
    }
    return -1;
}

static int HitTestResizeZone(int x, int y) {
    int g = S(kResizeGrip);
    int zone = RZ_NONE;
    if (x < g) zone |= RZ_LEFT;
    else if (x >= g_winW - g) zone |= RZ_RIGHT;
    if (y < g) zone |= RZ_TOP;
    else if (y >= g_winH - g) zone |= RZ_BOTTOM;
    return zone;
}

static void SetResizeCursor(int zone, bool hand) {
    if (zone == (RZ_LEFT | RZ_TOP) || zone == (RZ_RIGHT | RZ_BOTTOM))
        SetCursor(LoadCursorW(nullptr, IDC_SIZENWSE));
    else if (zone == (RZ_RIGHT | RZ_TOP) || zone == (RZ_LEFT | RZ_BOTTOM))
        SetCursor(LoadCursorW(nullptr, IDC_SIZENESW));
    else if (zone & (RZ_LEFT | RZ_RIGHT))
        SetCursor(LoadCursorW(nullptr, IDC_SIZEWE));
    else if (zone & (RZ_TOP | RZ_BOTTOM))
        SetCursor(LoadCursorW(nullptr, IDC_SIZENS));
    else
        SetCursor(LoadCursorW(nullptr, hand ? IDC_HAND : IDC_ARROW));
}

// ---------- Drawing Primitives ----------
static void AddRoundedRect(GraphicsPath& path, float x, float y, float w, float h, float r) {
    r = std::min(r, std::min(w, h) * 0.48f);
    float d = r * 2.0f;
    path.AddArc(x, y, d, d, 180.0f, 90.0f);
    path.AddArc(x + w - d, y, d, d, 270.0f, 90.0f);
    path.AddArc(x + w - d, y + h - d, d, d, 0.0f, 90.0f);
    path.AddArc(x, y + h - d, d, d, 90.0f, 90.0f);
    path.CloseFigure();
}

static Color AdjustColor(COLORREF base, float mul, int add, BYTE alpha = 255) {
    int r = ClampI((int)(GetRValue(base) * mul) + add, 0, 255);
    int g = ClampI((int)(GetGValue(base) * mul) + add, 0, 255);
    int b = ClampI((int)(GetBValue(base) * mul) + add, 0, 255);
    return Color(alpha, (BYTE)r, (BYTE)g, (BYTE)b);
}

// ---------- Authentic Compact Vellum Pocket Geometry (Proportional to 40%-smaller pocket!) ----------
static void BuildVellumBackPath(GraphicsPath& path, const RectF& pr) {
    float x = pr.X, y = pr.Y, w = pr.Width, h = pr.Height;
    float r = std::min(SF(7.2f), h * 0.145f);
    float tabW = w * 0.36f;
    float tabH = h * 0.13f;
    float tr = std::min(SF(4.2f), tabH * 0.72f);

    path.AddArc(x, y, tr * 2, tr * 2, 180.0f, 90.0f);
    path.AddLine(x + tr, y, x + tabW - tr, y);
    path.AddBezier(
        x + tabW - tr, y,
        x + tabW + SF(1.5f), y,
        x + tabW + SF(2.5f), y + tabH,
        x + tabW + SF(6.5f), y + tabH
    );
    path.AddLine(x + tabW + SF(6.5f), y + tabH, x + w - r, y + tabH);
    path.AddArc(x + w - r * 2, y + tabH, r * 2, r * 2, 270.0f, 90.0f);
    path.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0.0f, 90.0f);
    path.AddArc(x, y + h - r * 2, r * 2, r * 2, 90.0f, 90.0f);
    path.CloseFigure();
}

static void BuildVellumFrontPath(GraphicsPath& path, const RectF& pr) {
    float x = pr.X, w = pr.Width, h = pr.Height;
    float r = std::min(SF(7.2f), h * 0.145f);
    float topLeftY = pr.Y + h * 0.37f;
    float topRightY = pr.Y + h * 0.28f;
    float stepX = x + w * 0.34f;
    float botY = pr.Y + h;

    path.AddArc(x, topLeftY, r * 1.15f, r * 1.15f, 180.0f, 90.0f);
    path.AddLine(x + r * 0.58f, topLeftY, stepX - SF(3.2f), topLeftY);
    path.AddBezier(
        stepX - SF(3.2f), topLeftY,
        stepX + SF(1.6f), topLeftY,
        stepX + SF(2.8f), topRightY,
        stepX + SF(8.5f), topRightY
    );
    path.AddLine(stepX + SF(8.5f), topRightY, x + w - r * 0.58f, topRightY);
    path.AddArc(x + w - r * 1.15f, topRightY, r * 1.15f, r * 1.15f, 270.0f, 90.0f);
    path.AddArc(x + w - r * 2.0f, botY - r * 2.0f, r * 2.0f, r * 2.0f, 0.0f, 90.0f);
    path.AddArc(x, botY - r * 2.0f, r * 2.0f, r * 2.0f, 90.0f, 90.0f);
    path.CloseFigure();
}

struct VellumPalette {
    Color backTop, backBot;
    Color frontTop, frontBot;
    Color rimTop, rimBot;
    Color textPrimary, textSub;
    Color badgeBg, badgeBgHover, badgeInk;
    int blurRadius;
    bool isLiquid;
    bool darkInk;
};

static VellumPalette ResolveVellumPalette(const ShelfItem& it) {
    int st = (it.styleOverride == -1) ? g_globalVellumStyle : it.styleOverride;
    VellumPalette p;
    p.isLiquid = false;
    p.blurRadius = std::max(2, S(4));
    p.darkInk = true;

    auto makeTintedFrost = [&](BYTE r, BYTE g, BYTE b) {
        double luma = (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255.0;
        bool dkText = (luma > 0.48);
        p.darkInk = dkText;
        p.backTop  = Color(135, (BYTE)ClampI(r - 12, 0, 255), (BYTE)ClampI(g - 12, 0, 255), (BYTE)ClampI(b - 12, 0, 255));
        p.backBot  = Color(165, (BYTE)ClampI(r - 30, 0, 255), (BYTE)ClampI(g - 30, 0, 255), (BYTE)ClampI(b - 30, 0, 255));
        // Translucent frosted glass: luminous clear top (shows card bleed!), softly tinted bottom
        p.frontTop = Color(76,  (BYTE)ClampI(r + 28, 0, 255), (BYTE)ClampI(g + 28, 0, 255), (BYTE)ClampI(b + 28, 0, 255));
        p.frontBot = Color(138, r, g, b);
        p.rimTop   = Color(225, 255, 255, 255);
        p.rimBot   = Color(88, 255, 255, 255);
        p.textPrimary  = dkText ? Color(236, 22, 24, 28) : Color(246, 255, 255, 255);
        p.textSub      = dkText ? Color(148, 52, 56, 64) : Color(178, 232, 236, 244);
        p.badgeBg      = dkText ? Color(205, 28, 30, 34) : Color(62, 255, 255, 255);
        p.badgeBgHover = dkText ? Color(245, 14, 16, 20) : Color(108, 255, 255, 255);
        p.badgeInk     = Color(248, 255, 255, 255);
    };

    if (st == -2) {
        makeTintedFrost(GetRValue(it.color), GetGValue(it.color), GetBValue(it.color));
        return p;
    }

    switch (st) {
    case VS_LIGHT_PEARL: // Video Proofs / Field Studies: luminous translucent alabaster vellum glass
        p.backTop  = Color(128, 236, 234, 232);
        p.backBot  = Color(156, 212, 210, 214);
        p.frontTop = Color(64,  255, 254, 252);  // Silky translucent top so cream paper & photos glow through!
        p.frontBot = Color(148, 244, 242, 240);  // Delicate pearl frosted base
        p.rimTop   = Color(242, 255, 255, 255);
        p.rimBot   = Color(118, 255, 255, 255);
        p.darkInk  = true;
        p.textPrimary  = Color(235, 26, 26, 30);
        p.textSub      = Color(142, 74, 76, 82);
        p.badgeBg      = Color(212, 32, 32, 36);
        p.badgeBgHover = Color(248, 16, 16, 20);
        p.badgeInk     = Color(248, 255, 255, 255);
        break;

    case VS_DARK_SMOKED: // Video Night Reels: rich dark obsidian smoked glass
        p.backTop  = Color(176, 36, 32, 38);
        p.backBot  = Color(206, 18, 16, 22);
        p.frontTop = Color(96,  34, 30, 38);     // Smoked translucent top letting paper/photos glow through
        p.frontBot = Color(188, 18, 16, 22);     // Deep velvety smoked glass base
        p.rimTop   = Color(155, 255, 255, 255);
        p.rimBot   = Color(52, 255, 255, 255);
        p.darkInk  = false;
        p.textPrimary  = Color(246, 255, 255, 255);
        p.textSub      = Color(168, 218, 216, 224);
        p.badgeBg      = Color(56, 255, 255, 255);
        p.badgeBgHover = Color(102, 255, 255, 255);
        p.badgeInk     = Color(246, 255, 255, 255);
        break;

    case VS_LIQUID_CLEAR: // Crystal-clear refractive Liquid Glass pocket
        p.isLiquid = true;
        p.blurRadius = std::max(1, S(2));
        p.backTop  = g_isDark ? Color(68, 26, 30, 42) : Color(85, 248, 250, 255);
        p.backBot  = g_isDark ? Color(86, 18, 22, 32) : Color(104, 232, 236, 244);
        p.frontTop = g_isDark ? Color(32, 255, 255, 255) : Color(58, 255, 255, 255);
        p.frontBot = g_isDark ? Color(46, 18, 22, 32) : Color(78, 244, 246, 252);
        p.rimTop   = Color(238, 255, 255, 255);
        p.rimBot   = Color(142, 232, 244, 255);
        p.darkInk  = !g_isDark;
        p.textPrimary  = g_isDark ? Color(248, 255, 255, 255) : Color(238, 18, 22, 30);
        p.textSub      = g_isDark ? Color(185, 232, 240, 255) : Color(155, 42, 48, 60);
        p.badgeBg      = g_isDark ? Color(68, 255, 255, 255) : Color(210, 26, 30, 38);
        p.badgeBgHover = g_isDark ? Color(112, 255, 255, 255) : Color(245, 14, 18, 26);
        p.badgeInk     = Color(248, 255, 255, 255);
        break;

    default: {
        int idx = ClampI(st, 0, VS_COUNT - 1);
        COLORREF c = kPresetColors[idx];
        makeTintedFrost(GetRValue(c), GetGValue(c), GetBValue(c));
        break;
    }
    }
    return p;
}

// Draw a crisp CREAM-WHITE PAPER sheet (#FAF8F4) OR real image thumbnail card inside a Vellum pocket!
static void DrawVellumPaperCard(Graphics& g, PreviewCard& card, float cw, float ch, bool isHovered, float textAlpha) {
    float r = SF(5.0f);
    RectF rc(-cw * 0.5f, -ch, cw, ch);

    // Delicate realistic paper shadow
    {
        GraphicsPath sp;
        AddRoundedRect(sp, rc.X + SF(0.6f), rc.Y + SF(2.0f), rc.Width, rc.Height, r);
        SolidBrush sb(Color(isHovered ? 82 : 48, 0, 0, 0));
        g.FillPath(&sb, &sp);
    }

    GraphicsPath cp;
    AddRoundedRect(cp, rc.X, rc.Y, rc.Width, rc.Height, r);
    GraphicsState saved = g.Save();
    g.SetClip(&cp);

    bool drewPhoto = false;
    if (card.isImage) {
        EnsureCardThumb(card);
        if (card.thumb) {
            // Pure, clean photo thumbnail with zero scrim or filename overlay
            g.DrawImage(card.thumb, rc);
            drewPhoto = true;
        }
    }

    if (!drewPhoto) {
        // WARM CREAM-WHITE PAPER (#FDFBF7 -> #F3EFE7)
        LinearGradientBrush paperBr(rc, Color(255, 253, 251, 247), Color(255, 243, 239, 231), 160.0f);
        g.FillPath(&paperBr, &cp);

        // Ultra-fine editorial lines scaled cleanly for compact card
        SolidBrush lineBr(Color(105, 186, 180, 170));
        float lx = rc.X + SF(5.0f);
        float ly = rc.Y + SF(13.5f);
        float lw = rc.Width - SF(10.0f);
        g.FillRectangle(&lineBr, lx, ly,            lw * 0.84f, SF(1.2f));
        g.FillRectangle(&lineBr, lx, ly + SF(3.6f), lw * 0.68f, SF(1.2f));
        g.FillRectangle(&lineBr, lx, ly + SF(7.2f), lw * 0.76f, SF(1.2f));

        // Filename shown only on non-image paper sheets when fanned out
        if (!card.name.empty() && textAlpha > 0.02f) {
            FontFamily fontFam(L"Microsoft YaHei UI");
            Font nameFont(&fontFam, SF(7.4f), FontStyleBold, UnitPixel);
            StringFormat sf;
            sf.SetAlignment(StringAlignmentNear);
            sf.SetLineAlignment(StringAlignmentNear);
            sf.SetTrimming(StringTrimmingEllipsisCharacter);
            sf.SetFormatFlags(StringFormatFlagsNoWrap);

            RectF textRc(rc.X + SF(4.5f), rc.Y + SF(3.2f), rc.Width - SF(9.0f), SF(10.5f));
            SolidBrush ink(Color((BYTE)(232 * textAlpha), 34, 32, 30));
            g.DrawString(card.name.c_str(), -1, &nameFont, textRc, &sf, &ink);
        }
    }

    g.Restore(saved);

    Pen rim(drewPhoto
        ? Color(isHovered ? 235 : 140, 255, 255, 255)
        : Color(isHovered ? 235 : 195, 224, 218, 208),
        isHovered ? SF(1.1f) : SF(0.75f));
    g.DrawPath(&rim, &cp);
}

// Render ONE Vellum Frosted Pocket Folder inside the File Shelf (with real-time localized pocket blur!)
static void DrawVellumFolderItem(
    uint32_t* dibPixels, int winW, int winH,
    Graphics& g, ShelfItem& item, int itemIdx, const RECT& cell,
    bool isHovered, bool isDropTarget)
{
    EnsureItemCardsScanned(item);
    RectF pr = GetVellumPocketRect(cell);
    VellumPalette pal = ResolveVellumPalette(item);

    // 1. Soft grounded contact shadow beneath the pocket
    {
        GraphicsPath sp;
        RectF sr(pr.X + SF(3.0f), pr.Y + SF(4.5f), pr.Width - SF(6.0f), pr.Height - SF(2.5f));
        AddRoundedRect(sp, sr.X, sr.Y, sr.Width, sr.Height, SF(8.5f));
        SolidBrush sb(Color(isHovered ? 64 : 38, 0, 0, 0));
        g.FillPath(&sb, &sp);
    }

    // 2. Folder Back Shell
    GraphicsPath backPath;
    BuildVellumBackPath(backPath, pr);
    {
        LinearGradientBrush backBr(pr, pal.backTop, pal.backBot, 90.0f);
        g.FillPath(&backBr, &backPath);
        Pen backRim(Color(115, 255, 255, 255), SF(0.85f));
        g.DrawPath(&backRim, &backPath);
    }

    // 3. Cream-White Paper / Photo Cards tucked inside & fanning out on hover (ZERO CLIPPING!)
    int nCards = std::min(3, (int)item.cards.size());
    if (isHovered) {
        g_subHitOwner = itemIdx;
        g_subCardHits.clear();
    }

    if (nCards > 0) {
        float t = item.openPos;
        float cardW = pr.Width * (0.78f * (1.0f - t) + 0.70f * t);
        float cardH = pr.Height * 0.65f;
        float pivotX = pr.X + pr.Width * 0.5f;
        float baseBottomY = pr.Y + pr.Height * 0.79f;

        float margin = SF(6.0f);
        float maxLiftAllowed = std::max(SF(8.0f), (baseBottomY - cardH) - margin);
        float maxLeftSpread  = std::max(SF(3.0f), (pivotX - cardW * 0.54f) - margin);
        float maxRightSpread = std::max(SF(3.0f), (winW - margin) - (pivotX + cardW * 0.54f));
        float safeSpreadX = std::min({ pr.Width * 0.14f, maxLeftSpread, maxRightSpread });
        float safeLiftY   = std::min(pr.Height * 0.30f, maxLiftAllowed);

        float titleAlpha = (float)Clamp01((t - 0.18) / 0.42);

        std::vector<int> order;
        int hovSlot = (isHovered && g_hoverSubCard >= 0 && g_hoverSubCard < nCards) ? g_hoverSubCard : -1;
        for (int s = 0; s < nCards; ++s) {
            if (s != hovSlot) order.push_back(s);
        }
        if (hovSlot >= 0) order.push_back(hovSlot);

        // Organic, hand-tucked resting stagger tables (varied gently per folder index)
        static const float kRestRotPatterns[3][3] = {
            { -5.2f,  3.8f, -1.6f },
            {  4.6f, -4.2f,  2.2f },
            { -3.8f,  5.0f, -2.6f },
        };
        static const float kRestXPatterns[3][3] = {
            { -4.2f,  3.8f, -0.8f },
            {  3.6f, -4.0f,  1.4f },
            { -3.2f,  4.4f, -1.8f },
        };
        static const float kRestYPatterns[3][3] = {
            {  0.5f,  3.4f,  1.2f },
            {  2.6f,  0.2f,  3.2f },
            {  1.4f,  3.6f,  0.0f },
        };
        int pat = std::abs(itemIdx) % 3;

        for (int s : order) {
            float norm = (nCards == 1) ? 0.0f : ((float)s / (nCards - 1) - 0.5f) * 2.0f;
            float lift = item.cardLift[s];
            int slotIdx = ClampI(s, 0, 2);

            float restY = SF(kRestYPatterns[pat][slotIdx]);
            float restX = SF(kRestXPatterns[pat][slotIdx]);
            float restRot = kRestRotPatterns[pat][slotIdx];

            float openX = norm * safeSpreadX;
            float extraLift = std::min(SF(7.0f), std::max(0.0f, maxLiftAllowed - safeLiftY)) * lift;
            float openY = -safeLiftY + std::abs(norm) * SF(4.0f) - extraLift;
            float openRot = norm * 9.0f * (1.0f - lift * 0.45f);

            float tx = restX * (1.0f - t) + openX * t;
            float ty = restY * (1.0f - t) + openY * t;
            float rot = restRot * (1.0f - t) + openRot * t;
            float sc = (1.0f - (nCards - 1 - s) * 0.03f) * (1.0f - t) + (1.0f + lift * 0.04f) * t;

            float finalCx = std::clamp(pivotX + tx, margin + cardW * 0.5f, winW - margin - cardW * 0.5f);
            float finalBotY = std::max(margin + cardH, baseBottomY + ty);

            Matrix oldM;
            g.GetTransform(&oldM);
            g.TranslateTransform(finalCx, finalBotY);
            g.RotateTransform(rot);
            g.ScaleTransform(sc, sc);

            DrawVellumPaperCard(g, item.cards[s], cardW, cardH, (s == hovSlot), titleAlpha);

            g.SetTransform(&oldM);

            if (isHovered) {
                RectF hitRc(finalCx - cardW * 0.48f * sc, finalBotY - cardH * sc, cardW * 0.96f * sc, cardH * 0.62f * sc);
                g_subCardHits.push_back({ s, hitRc });
            }
        }
    }

    // 4. REAL-TIME FROSTED / LIQUID VELLUM FRONT POCKET
    GraphicsPath frontPath;
    BuildVellumFrontPath(frontPath, pr);

    int fx0 = ClampI((int)std::ceil(pr.X + SF(2.0f)), 0, winW - 2);
    int fy0 = ClampI((int)std::ceil(pr.Y + pr.Height * 0.26f), 0, winH - 2);
    int fx1 = ClampI((int)std::floor(pr.X + pr.Width - SF(2.0f)), fx0 + 2, winW);
    int fy1 = ClampI((int)std::floor(pr.Y + pr.Height - SF(2.0f)), fy0 + 2, winH);
    int fw = fx1 - fx0, fh = fy1 - fy0;

    if (fw > 4 && fh > 4) {
        std::vector<uint32_t> region((size_t)fw * fh);
        for (int y = 0; y < fh; ++y) {
            memcpy(&region[(size_t)y * fw], &dibPixels[(size_t)(fy0 + y) * winW + fx0], (size_t)fw * sizeof(uint32_t));
        }

        std::vector<uint32_t> tmp((size_t)fw * fh);
        int br = pal.blurRadius;
        BoxBlurH(region, tmp, fw, fh, br);
        BoxBlurV(tmp, region, fw, fh, br);
        if (!pal.isLiquid) {
            BoxBlurH(region, tmp, fw, fh, br);
            BoxBlurV(tmp, region, fw, fh, br);
        }

        Bitmap blurBmp(fw, fh, fw * 4, PixelFormat32bppPARGB, (BYTE*)region.data());
        GraphicsState saved = g.Save();
        g.SetClip(&frontPath);
        g.DrawImage(&blurBmp, RectF(pr.X, pr.Y + pr.Height * 0.25f, pr.Width, pr.Height * 0.76f));

        RectF frontRect(pr.X, pr.Y + pr.Height * 0.26f, pr.Width, pr.Height * 0.74f);
        LinearGradientBrush veil(frontRect, pal.frontTop, pal.frontBot, 90.0f);
        g.FillPath(&veil, &frontPath);

        LinearGradientBrush lipSheen(
            RectF(frontRect.X, frontRect.Y, frontRect.Width, frontRect.Height * 0.26f),
            Color(pal.isLiquid ? 74 : 52, 255, 255, 255),
            Color(0, 255, 255, 255),
            90.0f
        );
        g.FillRectangle(&lipSheen, frontRect.X, frontRect.Y, frontRect.Width, frontRect.Height * 0.26f);
        g.Restore(saved);
    }

    // Specular rim around front pocket
    {
        LinearGradientBrush rimBr(pr, pal.rimTop, pal.rimBot, 135.0f);
        Pen rimPen(&rimBr, isDropTarget ? SF(1.6f) : (pal.isLiquid ? SF(1.2f) : SF(0.95f)));
        if (isDropTarget) {
            Pen tp(Color(210, 110, 215, 255), SF(1.6f));
            g.DrawPath(&tp, &frontPath);
        } else {
            g.DrawPath(&rimPen, &frontPath);
        }
    }

    // 5. Crisp EXTRA-BOLD Pocket Title + Bold Item Count
    //    For Liquid Glass pockets, sample the ACTUAL rendered pixels behind the text area (since cream paper
    //    or bright photos shine straight through!) so ink contrast is always 100% razor-sharp!
    {
        float padL = SF(5.8f);
        float padR = SF(5.8f);
        float padB = SF(4.8f);

        FontFamily fontFam(L"Microsoft YaHei UI");
        Font titleFont(&fontFam, SF(9.5f), FontStyleBold, UnitPixel);
        Font subFont(&fontFam, SF(7.4f), FontStyleRegular, UnitPixel);

        StringFormat sf;
        sf.SetAlignment(StringAlignmentNear);
        sf.SetLineAlignment(StringAlignmentNear);
        sf.SetTrimming(StringTrimmingEllipsisCharacter);
        sf.SetFormatFlags(StringFormatFlagsNoWrap);

        float textW = std::max(SF(28.0f), pr.Width - padL - padR);
        float subH = SF(10.0f);
        float titleH = SF(13.2f);
        float subY = pr.Y + pr.Height - padB - subH;
        float titleY = subY - titleH;

        Color primaryCol = pal.textPrimary;
        Color subCol = pal.textSub;
        bool useLightInk = !pal.darkInk;

        if (pal.isLiquid) {
            // Sample actual composited luminance right behind the title band!
            int sx0 = ClampI((int)(pr.X + padL), 0, winW - 1);
            int sy0 = ClampI((int)titleY, 0, winH - 1);
            int sx1 = ClampI((int)(pr.X + pr.Width - padR), sx0 + 1, winW);
            int sy1 = ClampI((int)(titleY + titleH), sy0 + 1, winH);
            double lumaSum = 0.0;
            int cnt = 0;
            for (int y = sy0; y < sy1; y += 2) {
                for (int x = sx0; x < sx1; x += 2) {
                    uint32_t px = dibPixels[(size_t)y * winW + x];
                    int r = (px >> 16) & 255, gg = (px >> 8) & 255, b = px & 255;
                    lumaSum += (0.2126 * r + 0.7152 * gg + 0.0722 * b) / 255.0;
                    cnt++;
                }
            }
            double localLuma = cnt > 0 ? (lumaSum / cnt) : 0.5;
            useLightInk = (localLuma < 0.52);

            // Subtle adaptive bottom readability glaze clipped inside front pocket so text stays crisp
            // even when a cream paper card crosses directly behind the title!
            GraphicsState sv = g.Save();
            g.SetClip(&frontPath);
            RectF glazeRc(pr.X, titleY - SF(4.0f), pr.Width, (pr.Y + pr.Height) - (titleY - SF(4.0f)));
            LinearGradientBrush glaze(
                glazeRc,
                useLightInk ? Color(0, 8, 12, 20) : Color(0, 255, 255, 255),
                useLightInk ? Color(108, 8, 12, 20) : Color(92, 255, 255, 255),
                90.0f
            );
            g.FillRectangle(&glaze, glazeRc);
            g.Restore(sv);

            if (useLightInk) {
                primaryCol = Color(255, 255, 255, 255);
                subCol     = Color(220, 236, 244, 255);
            } else {
                primaryCol = Color(252, 16, 20, 28);
                subCol     = Color(195, 44, 50, 62);
            }
        }

        RectF titleRc(pr.X + padL, titleY, textW, titleH);
        RectF subRc(pr.X + padL, subY, textW, subH);

        // Crisp readability shadow/halo for Liquid Glass
        if (pal.isLiquid) {
            SolidBrush haloBr(useLightInk ? Color(185, 0, 0, 0) : Color(145, 255, 255, 255));
            RectF hr1 = titleRc; hr1.Y += SF(1.0f);
            g.DrawString(item.name.c_str(), -1, &titleFont, hr1, &sf, &haloBr);
            RectF hr2 = titleRc; hr2.X += SF(0.8f); hr2.Y += SF(0.8f);
            g.DrawString(item.name.c_str(), -1, &titleFont, hr2, &sf, &haloBr);
        }

        SolidBrush tb(primaryCol);
        g.DrawString(item.name.c_str(), -1, &titleFont, titleRc, &sf, &tb);

        std::wstring meta = item.isDir
            ? (std::to_wstring(item.subCount) + L" 项")
            : L"1 项";
        SolidBrush sb(subCol);
        g.DrawString(meta.c_str(), -1, &subFont, subRc, &sf, &sb);
    }
}

// Classic macOS folder icon (for optional toggle back to classic compact grid)
static void DrawClassicMacFolderIcon(Graphics& g, float cx, float topY, float w, float h, COLORREF col, bool hovered) {
    float x = cx - w * 0.5f;
    float y = topY + (hovered ? SF(-2.0f) : 0.0f);
    float r = SF(6.0f);

    {
        GraphicsPath sp;
        AddRoundedRect(sp, x + SF(1.0f), y + SF(4.0f), w - SF(2.0f), h - SF(2.0f), r);
        SolidBrush sb(Color(hovered ? 78 : 50, 0, 8, 22));
        g.FillPath(&sb, &sp);
    }
    {
        float tabW = w * 0.42f, tabH = h * 0.19f, tr = SF(3.6f);
        GraphicsPath back;
        back.AddArc(x, y, tr * 2, tr * 2, 180.0f, 90.0f);
        back.AddLine(x + tr, y, x + tabW - tr, y);
        back.AddArc(x + tabW - tr * 2, y, tr * 2, tr * 2, 270.0f, 50.0f);
        back.AddLine(x + tabW + SF(3.5f), y + tabH, x + w - r, y + tabH);
        back.AddArc(x + w - r * 2, y + tabH, r * 2, r * 2, 270.0f, 90.0f);
        back.AddArc(x + w - r * 2, y + h - r * 2, r * 2, r * 2, 0.0f, 90.0f);
        back.AddArc(x, y + h - r * 2, r * 2, r * 2, 90.0f, 90.0f);
        back.CloseFigure();

        LinearGradientBrush bb(PointF(x, y), PointF(x, y + h), AdjustColor(col, 0.94f, 18), AdjustColor(col, 0.72f, 0));
        g.FillPath(&bb, &back);
    }
    {
        float fy = y + h * 0.16f, fh = h * 0.84f;
        GraphicsPath front;
        AddRoundedRect(front, x, fy, w, fh, r);

        float lift = hovered ? 1.08f : 1.0f;
        LinearGradientBrush fb(PointF(x, fy), PointF(x, fy + fh), AdjustColor(col, 1.06f * lift, 36), AdjustColor(col, 0.84f * lift, -6));
        g.FillPath(&fb, &front);

        Pen topLip(AdjustColor(col, 0.5f, 140, 170), SF(1.1f));
        g.DrawLine(&topLip, x + r * 0.7f, fy + SF(0.8f), x + w - r * 0.7f, fy + SF(0.8f));
        Pen crease(AdjustColor(col, 0.35f, 0, 52), SF(1.0f));
        g.DrawLine(&crease, x + SF(2.0f), fy + SF(4.5f), x + w - SF(2.0f), fy + SF(4.5f));
        Pen rim(Color(70, 255, 255, 255), SF(0.9f));
        g.DrawPath(&rim, &front);
    }
}

// ---------- Compose Complete File Shelf Frame ----------
static void RenderShelfToBuffer(uint32_t* dibPixels, int w, int h) {
    if (g_glassPixels.size() == (size_t)w * h) {
        memcpy(dibPixels, g_glassPixels.data(), (size_t)w * h * sizeof(uint32_t));
    } else {
        ZeroMemory(dibPixels, (size_t)w * h * sizeof(uint32_t));
    }

    Bitmap dibBmp(w, h, w * 4, PixelFormat32bppPARGB, (BYTE*)dibPixels);
    Graphics g(&dibBmp);
    g.SetSmoothingMode(SmoothingModeAntiAlias);
    g.SetInterpolationMode(InterpolationModeHighQualityBicubic);
    g.SetPixelOffsetMode(PixelOffsetModeHighQuality);
    g.SetCompositingQuality(CompositingQualityHighQuality);
    g.SetTextRenderingHint(TextRenderingHintAntiAlias);

    FontFamily fontFam(L"Microsoft YaHei UI");
    Font labelFont(&fontFam, SF(11.5f), FontStyleRegular, UnitPixel);
    Font hintFont(&fontFam, SF(13.0f), FontStyleRegular, UnitPixel);

    StringFormat sf;
    sf.SetAlignment(StringAlignmentCenter);
    sf.SetLineAlignment(StringAlignmentNear);
    sf.SetTrimming(StringTrimmingEllipsisCharacter);
    sf.SetFormatFlags(StringFormatFlagsNoWrap);

    Color textColor = g_isDark ? Color(248, 255, 255, 255) : Color(238, 16, 20, 28);
    Color hintColor = g_isDark ? Color(195, 244, 248, 255) : Color(175, 24, 30, 42);
    SolidBrush textBrush(textColor);

    if (g_items.empty()) {
        StringFormat centerSf;
        centerSf.SetAlignment(StringAlignmentCenter);
        centerSf.SetLineAlignment(StringAlignmentCenter);
        SolidBrush hb(hintColor);
        RectF box(SF(16.0f), SF(10.0f), (float)w - SF(32.0f), (float)h - SF(20.0f));
        g.DrawString(L"拖入文件或文件夹固定至此\n拖边缘可调大小 · 右键切换外观与配色", -1, &hintFont, box, &centerSf, &hb);
    } else if (g_vellumIcons) {
        // Draw all non-hovered/non-animating items first, then draw animating/hovered item LAST (top Z-order!)
        std::vector<int> drawOrder;
        int topItem = -1;
        for (int i = 0; i < (int)g_items.size(); ++i) {
            if (i == g_hoverIndex) topItem = i;
            else drawOrder.push_back(i);
        }
        if (topItem >= 0) drawOrder.push_back(topItem);

        // Sort non-hovered items with active closing animations after static items
        std::stable_sort(drawOrder.begin(), drawOrder.end() - (topItem >= 0 ? 1 : 0), [](int a, int b) {
            return g_items[a].openPos < g_items[b].openPos;
        });

        if (g_hoverIndex < 0) {
            g_subHitOwner = -1;
            g_subCardHits.clear();
        }

        for (int i : drawOrder) {
            RECT ir = GetItemRect(i);
            if (ir.bottom < -S(60) || ir.top > h + S(20)) continue;
            bool isTarget = (g_dragIndex >= 0 && i == g_dropTargetIndex && i != g_dragIndex);
            DrawVellumFolderItem(dibPixels, w, h, g, g_items[i], i, ir, (i == g_hoverIndex), isTarget);
        }
    } else {
        // Classic compact macOS folder icons inside the glass shelf
        for (int i = 0; i < (int)g_items.size(); ++i) {
            RECT ir = GetItemRect(i);
            if (ir.bottom < 0 || ir.top > h) continue;

            bool hovered = (i == g_hoverIndex);
            bool isTarget = (g_dragIndex >= 0 && i == g_dropTargetIndex && i != g_dragIndex);

            if (hovered || isTarget) {
                GraphicsPath hp;
                AddRoundedRect(hp, (float)ir.left + SF(2.0f), (float)ir.top + SF(2.0f),
                               (float)(ir.right - ir.left) - SF(4.0f), (float)(ir.bottom - ir.top) - SF(4.0f), SF(12.0f));
                SolidBrush hb(Color(isTarget ? 68 : (g_isDark ? 36 : 42), g_isDark ? 255 : 0, g_isDark ? 255 : 0, g_isDark ? 255 : 0));
                g.FillPath(&hb, &hp);
                if (isTarget) {
                    Pen tp(Color(180, 110, 215, 255), SF(1.3f));
                    g.DrawPath(&tp, &hp);
                }
            }

            float cx = (ir.left + ir.right) * 0.5f;
            float iconW = SF(44.0f), iconH = SF(35.0f), iconTop = (float)ir.top + SF(8.0f);
            DrawClassicMacFolderIcon(g, cx, iconTop, iconW, iconH, g_items[i].color, hovered);

            RectF textRect((float)ir.left + SF(2.0f), iconTop + iconH + SF(7.0f), (float)(ir.right - ir.left) - SF(4.0f), SF(20.0f));
            if (g_isDark) {
                SolidBrush shBrush(Color(125, 0, 0, 0));
                RectF shRect = textRect; shRect.Y += SF(1.0f);
                g.DrawString(g_items[i].name.c_str(), -1, &labelFont, shRect, &sf, &shBrush);
            }
            g.DrawString(g_items[i].name.c_str(), -1, &labelFont, textRect, &sf, &textBrush);
        }
    }

    // Subtle hover-only top-right toolbar: [Icon Style Toggle] [Glass Style Toggle]
    if (g_windowHovered) {
        // 1. Shelf Glass Toggle (Liquid <-> Frosted)
        RECT gr = GetToggleGlassRect();
        GraphicsPath gp;
        AddRoundedRect(gp, (float)gr.left, (float)gr.top, (float)(gr.right - gr.left), (float)(gr.bottom - gr.top), SF(10.0f));
        SolidBrush gbg(g_isDark
            ? Color(g_toggleGlassHovered ? 82 : 42, 255, 255, 255)
            : Color(g_toggleGlassHovered ? 48 : 22, 0, 0, 0));
        g.FillPath(&gbg, &gp);

        float gx = (gr.left + gr.right) * 0.5f, gy = (gr.top + gr.bottom) * 0.5f;
        Pen p(textColor, SF(1.25f));
        if (!g_shelfFrosted) {
            GraphicsPath drop;
            drop.AddBezier(gx, gy - SF(4.8f), gx + SF(2.6f), gy - SF(1.4f), gx + SF(3.6f), gy + SF(0.6f), gx + SF(3.6f), gy + SF(1.8f));
            drop.AddArc(gx - SF(3.6f), gy - SF(1.8f), SF(7.2f), SF(7.2f), 0.0f, 180.0f);
            drop.AddBezier(gx - SF(3.6f), gy + SF(1.8f), gx - SF(3.6f), gy + SF(0.6f), gx - SF(2.6f), gy - SF(1.4f), gx, gy - SF(4.8f));
            g.DrawPath(&p, &drop);
        } else {
            GraphicsPath fp;
            AddRoundedRect(fp, gx - SF(5.6f), gy - SF(3.4f), SF(11.2f), SF(6.8f), SF(3.4f));
            g.DrawPath(&p, &fp);
            g.DrawEllipse(&p, gx + SF(0.4f), gy - SF(1.8f), SF(3.6f), SF(3.6f));
        }

        // 2. Folder Icon Style Toggle (Vellum Pocket <-> Classic macOS Blue)
        RECT ir = GetToggleIconRect();
        GraphicsPath ip;
        AddRoundedRect(ip, (float)ir.left, (float)ir.top, (float)(ir.right - ir.left), (float)(ir.bottom - ir.top), SF(10.0f));
        SolidBrush ibg(g_isDark
            ? Color(g_toggleIconHovered ? 82 : 42, 255, 255, 255)
            : Color(g_toggleIconHovered ? 48 : 22, 0, 0, 0));
        g.FillPath(&ibg, &ip);

        float ix = (ir.left + ir.right) * 0.5f, iy = (ir.top + ir.bottom) * 0.5f;
        GraphicsPath fp2;
        AddRoundedRect(fp2, ix - SF(5.8f), iy - SF(3.6f), SF(11.6f), SF(7.6f), SF(2.0f));
        g.DrawPath(&p, &fp2);
        if (g_vellumIcons) {
            g.DrawLine(&p, ix - SF(5.2f), iy - SF(0.4f), ix + SF(5.2f), iy - SF(0.4f));
        }
    }
}

static void RenderAndPresent() {
    if (!g_hwnd || !IsWindow(g_hwnd) || g_winW <= 0 || g_winH <= 0) return;
    int w = g_winW, h = g_winH;
    if (g_glassW != w || g_glassH != h || g_glassPixels.size() != (size_t)w * h) {
        RebuildGlassSurface();
    }

    BITMAPINFO bmi = {};
    bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
    bmi.bmiHeader.biWidth = w;
    bmi.bmiHeader.biHeight = -h;
    bmi.bmiHeader.biPlanes = 1;
    bmi.bmiHeader.biBitCount = 32;
    bmi.bmiHeader.biCompression = BI_RGB;

    HDC screenDC = GetDC(nullptr);
    HDC memDC = CreateCompatibleDC(screenDC);
    void* bits = nullptr;
    HBITMAP hbm = CreateDIBSection(memDC, &bmi, DIB_RGB_COLORS, &bits, nullptr, 0);
    HGDIOBJ oldBmp = SelectObject(memDC, hbm);

    if (bits) RenderShelfToBuffer((uint32_t*)bits, w, h);

    POINT dstPt = { g_winX, g_winY };
    SIZE sz = { w, h };
    POINT srcPt = { 0, 0 };
    BLENDFUNCTION bf = {};
    bf.BlendOp = AC_SRC_OVER;
    bf.SourceConstantAlpha = 255;
    bf.AlphaFormat = AC_SRC_ALPHA;

    UpdateLayeredWindow(g_hwnd, screenDC, &dstPt, &sz, memDC, &srcPt, 0, &bf, ULW_ALPHA);

    SelectObject(memDC, oldBmp);
    DeleteObject(hbm);
    DeleteDC(memDC);
    ReleaseDC(nullptr, screenDC);
}

// ---------- Spring Animation Engine (Per-Item, 0% CPU when idle!) ----------
static void StartAnimIfNeeded() {
    if (!g_animRunning && g_hwnd) {
        g_animRunning = true;
        SetTimer(g_hwnd, kTimerAnim, 16, nullptr);
    }
}

static void StepSpringAnim() {
    const float dt = 0.016f;
    const float stiffness = 280.0f;
    const float damping = 21.0f;
    bool allSettled = true;

    for (int i = 0; i < (int)g_items.size(); ++i) {
        ShelfItem& it = g_items[i];
        float target = (g_vellumIcons && i == g_hoverIndex && g_dragIndex < 0) ? 1.0f : 0.0f;

        if (std::abs(target - it.openPos) > 0.003f || std::abs(it.openVel) > 0.008f) {
            float force = (target - it.openPos) * stiffness;
            it.openVel = (it.openVel + force * dt) * std::exp(-damping * dt);
            it.openPos += it.openVel * dt;
            if (it.openPos < 0.0f) { it.openPos = 0.0f; it.openVel = 0.0f; }
            allSettled = false;
        } else {
            it.openPos = target;
            it.openVel = 0.0f;
        }

        for (int s = 0; s < 3; ++s) {
            float cTarget = (i == g_hoverIndex && s == g_hoverSubCard && target > 0.5f) ? 1.0f : 0.0f;
            if (std::abs(cTarget - it.cardLift[s]) > 0.008f) {
                it.cardLift[s] += (cTarget - it.cardLift[s]) * 0.28f;
                allSettled = false;
            } else {
                it.cardLift[s] = cTarget;
            }
        }
    }

    RenderAndPresent();

    if (allSettled && g_animRunning) {
        g_animRunning = false;
        KillTimer(g_hwnd, kTimerAnim);
    }
}

static void ApplyWindowLayer(HWND hwnd) {
    if (!hwnd || !IsWindow(hwnd)) return;
    if (IsIconic(hwnd)) ShowWindow(hwnd, SW_RESTORE);
    if (g_pinnedTop) {
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    } else {
        SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }
}

// ---------- Native Rename Dialog ----------
struct RenameDialogState {
    std::wstring prompt;
    std::wstring text;
    bool accepted = false;
    HWND editHwnd = nullptr;
};

static LRESULT CALLBACK RenameDlgProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    RenameDialogState* st = reinterpret_cast<RenameDialogState*>(GetWindowLongPtrW(hwnd, GWLP_USERDATA));
    switch (msg) {
    case WM_CREATE: {
        CREATESTRUCTW* cs = reinterpret_cast<CREATESTRUCTW*>(lParam);
        st = reinterpret_cast<RenameDialogState*>(cs->lpCreateParams);
        SetWindowLongPtrW(hwnd, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(st));

        HFONT hFont = CreateFontW(-S(14), 0, 0, 0, FW_NORMAL, FALSE, FALSE, FALSE,
                                  DEFAULT_CHARSET, OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS,
                                  CLEARTYPE_QUALITY, DEFAULT_PITCH, L"Microsoft YaHei UI");

        HWND lbl = CreateWindowW(L"STATIC", st->prompt.c_str(),
                                 WS_CHILD | WS_VISIBLE, S(16), S(14), S(288), S(20), hwnd, nullptr, g_hInst, nullptr);
        st->editHwnd = CreateWindowExW(WS_EX_CLIENTEDGE, L"EDIT", st->text.c_str(),
                                       WS_CHILD | WS_VISIBLE | ES_AUTOHSCROLL,
                                       S(16), S(40), S(288), S(28), hwnd, (HMENU)101, g_hInst, nullptr);
        HWND btnOk = CreateWindowW(L"BUTTON", L"确定", WS_CHILD | WS_VISIBLE | BS_DEFPUSHBUTTON,
                                   S(152), S(82), S(72), S(28), hwnd, (HMENU)IDOK, g_hInst, nullptr);
        HWND btnCancel = CreateWindowW(L"BUTTON", L"取消", WS_CHILD | WS_VISIBLE,
                                       S(232), S(82), S(72), S(28), hwnd, (HMENU)IDCANCEL, g_hInst, nullptr);

        SendMessageW(lbl, WM_SETFONT, (WPARAM)hFont, TRUE);
        SendMessageW(st->editHwnd, WM_SETFONT, (WPARAM)hFont, TRUE);
        SendMessageW(btnOk, WM_SETFONT, (WPARAM)hFont, TRUE);
        SendMessageW(btnCancel, WM_SETFONT, (WPARAM)hFont, TRUE);
        SendMessageW(st->editHwnd, EM_SETSEL, 0, -1);
        SetFocus(st->editHwnd);
        return 0;
    }
    case WM_COMMAND:
        if (LOWORD(wParam) == IDOK && st) {
            int len = GetWindowTextLengthW(st->editHwnd);
            std::wstring buf(len + 1, L'\0');
            GetWindowTextW(st->editHwnd, &buf[0], len + 1);
            buf.resize(len);
            if (!buf.empty()) { st->text = buf; st->accepted = true; }
            DestroyWindow(hwnd);
            return 0;
        }
        if (LOWORD(wParam) == IDCANCEL) { DestroyWindow(hwnd); return 0; }
        break;
    case WM_CLOSE:
        DestroyWindow(hwnd);
        return 0;
    }
    return DefWindowProcW(hwnd, msg, wParam, lParam);
}

static bool PromptText(HWND owner, const std::wstring& title, const std::wstring& prompt, std::wstring& inOutText) {
    static bool registered = false;
    if (!registered) {
        WNDCLASSEXW wc = {};
        wc.cbSize = sizeof(wc);
        wc.lpfnWndProc = RenameDlgProc;
        wc.hInstance = g_hInst;
        wc.hCursor = LoadCursorW(nullptr, IDC_ARROW);
        wc.hbrBackground = (HBRUSH)(COLOR_WINDOW + 1);
        wc.lpszClassName = L"MacShelfRenameDlg";
        RegisterClassExW(&wc);
        registered = true;
    }

    RenameDialogState st;
    st.prompt = prompt;
    st.text = inOutText;

    int dw = S(336), dh = S(156);
    int sx = GetSystemMetrics(SM_CXSCREEN), sy = GetSystemMetrics(SM_CYSCREEN);
    int dx = std::clamp(g_winX + (g_winW - dw) / 2, 20, sx - dw - 20);
    int dy = std::clamp(g_winY + (g_winH - dh) / 2, 20, sy - dh - 20);

    HWND dlg = CreateWindowExW(WS_EX_DLGMODALFRAME | WS_EX_TOPMOST, L"MacShelfRenameDlg", title.c_str(),
                               WS_POPUP | WS_CAPTION | WS_SYSMENU | WS_VISIBLE,
                               dx, dy, dw, dh, owner, nullptr, g_hInst, &st);
    if (!dlg) return false;

    EnableWindow(owner, FALSE);
    MSG msg;
    while (IsWindow(dlg) && GetMessageW(&msg, nullptr, 0, 0) > 0) {
        if (msg.message == WM_KEYDOWN && msg.wParam == VK_RETURN) { SendMessageW(dlg, WM_COMMAND, IDOK, 0); continue; }
        if (msg.message == WM_KEYDOWN && msg.wParam == VK_ESCAPE) { SendMessageW(dlg, WM_COMMAND, IDCANCEL, 0); continue; }
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    EnableWindow(owner, TRUE);

    if (st.accepted) { inOutText = st.text; return true; }
    return false;
}

static bool PickCustomColor(HWND owner, COLORREF& inOutColor) {
    CHOOSECOLORW cc = {};
    cc.lStructSize = sizeof(cc);
    cc.hwndOwner = owner;
    cc.rgbResult = inOutColor;
    cc.lpCustColors = g_customColors;
    cc.Flags = CC_FULLOPEN | CC_RGBINIT;
    if (ChooseColorW(&cc)) { inOutColor = cc.rgbResult; return true; }
    return false;
}

// ---------- File & Folder Actions ----------
// Move or copy one or more files into a target real Windows folder (supports Ctrl+Z undo!)
static bool TransferFilesToFolder(const std::vector<std::wstring>& srcPaths, const std::wstring& destDir, bool copyOnly) {
    if (srcPaths.empty() || !IsDirectory(destDir)) return false;

    // Build double-null-terminated source list for SHFileOperationW
    std::wstring fromBuf;
    for (const auto& p : srcPaths) {
        if (!PathExists(p)) continue;
        // Prevent moving a folder into itself
        if (_wcsicmp(p.c_str(), destDir.c_str()) == 0) continue;
        fromBuf += p;
        fromBuf.push_back(L'\0');
    }
    if (fromBuf.empty()) return false;
    fromBuf.push_back(L'\0');

    std::wstring toBuf = destDir;
    toBuf.push_back(L'\0');
    toBuf.push_back(L'\0');

    SHFILEOPSTRUCTW op = {};
    op.hwnd = g_hwnd;
    op.wFunc = copyOnly ? FO_COPY : FO_MOVE;
    op.pFrom = fromBuf.c_str();
    op.pTo = toBuf.c_str();
    op.fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMMKDIR | FOF_RENAMEONCOLLISION;

    int res = SHFileOperationW(&op);
    return (res == 0 && !op.fAnyOperationsAborted);
}

static bool IsInsideFolderCenter(int itemIdx, int x, int y) {
    if (itemIdx < 0 || itemIdx >= (int)g_items.size()) return false;
    RECT r = GetItemRect(itemIdx);
    int padX = (r.right - r.left) / 6;
    int padY = (r.bottom - r.top) / 6;
    return x >= r.left + padX && x <= r.right - padX && y >= r.top + padY && y <= r.bottom - padY;
}

static void OpenPath(const std::wstring& path) {
    if (!PathExists(path)) {
        MessageBoxW(g_hwnd, L"原文件或文件夹已不存在。", L"桌面文件架", MB_OK | MB_ICONINFORMATION);
        return;
    }
    ShellExecuteW(nullptr, L"open", path.c_str(), nullptr, nullptr, SW_SHOWNORMAL);
}

static void RevealPath(const std::wstring& path) {
    if (!PathExists(path)) {
        MessageBoxW(g_hwnd, L"原路径已不存在。", L"桌面文件架", MB_OK | MB_ICONINFORMATION);
        return;
    }
    std::wstring arg = L"/select,\"" + path + L"\"";
    ShellExecuteW(nullptr, L"open", L"explorer.exe", arg.c_str(), nullptr, SW_SHOWNORMAL);
}

static void PickFilesDialog(HWND hwnd) {
    std::vector<wchar_t> buf(32768, L'\0');
    OPENFILENAMEW ofn = {};
    ofn.lStructSize = sizeof(ofn);
    ofn.hwndOwner = hwnd;
    ofn.lpstrFilter = L"所有文件\0*.*\0";
    ofn.lpstrFile = buf.data();
    ofn.nMaxFile = (DWORD)buf.size();
    ofn.Flags = OFN_ALLOWMULTISELECT | OFN_EXPLORER | OFN_FILEMUSTEXIST | OFN_NOCHANGEDIR;

    if (!GetOpenFileNameW(&ofn)) return;

    const wchar_t* p = buf.data();
    std::wstring dir = p;
    p += dir.size() + 1;

    bool changed = false;
    if (*p == L'\0') {
        changed = AddItemPath(dir);
    } else {
        while (*p != L'\0') {
            std::wstring name = p;
            std::wstring full = dir + (dir.back() == L'\\' ? L"" : L"\\") + name;
            if (AddItemPath(full)) changed = true;
            p += name.size() + 1;
        }
    }
    if (changed) {
        SaveState();
        g_scrollY = std::clamp(g_scrollY, 0, MaxScrollY());
        RenderAndPresent();
    }
    TrimMemory();
}

static void PickFolderDialog(HWND hwnd) {
    IFileDialog* pfd = nullptr;
    if (SUCCEEDED(CoCreateInstance(CLSID_FileOpenDialog, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&pfd)))) {
        DWORD opts = 0;
        pfd->GetOptions(&opts);
        pfd->SetOptions(opts | FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM);
        if (SUCCEEDED(pfd->Show(hwnd))) {
            IShellItem* psi = nullptr;
            if (SUCCEEDED(pfd->GetResult(&psi))) {
                PWSTR path = nullptr;
                if (SUCCEEDED(psi->GetDisplayName(SIGDN_FILESYSPATH, &path)) && path) {
                    if (AddItemPath(path)) {
                        SaveState();
                        g_scrollY = std::clamp(g_scrollY, 0, MaxScrollY());
                        RenderAndPresent();
                    }
                    CoTaskMemFree(path);
                }
                psi->Release();
            }
        }
        pfd->Release();
    }
    TrimMemory();
}

static void ShowContextMenu(HWND hwnd, int screenX, int screenY, int itemIdx) {
    HMENU menu = CreatePopupMenu();

    if (itemIdx >= 0 && itemIdx < (int)g_items.size()) {
        ShelfItem& it = g_items[itemIdx];
        AppendMenuW(menu, MF_STRING, IDM_OPEN, L"打开");
        AppendMenuW(menu, MF_STRING, IDM_REVEAL, L"打开所在位置");
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, MF_STRING, IDM_RENAME, L"重命名显示名称...");

        HMENU colorMenu = CreatePopupMenu();
        if (g_vellumIcons) {
            AppendMenuW(colorMenu, MF_STRING | (it.styleOverride == -1 ? MF_CHECKED : 0), IDM_ITEM_STYLE_INHERIT, L"跟随全局材质");
            AppendMenuW(colorMenu, MF_SEPARATOR, 0, nullptr);
            for (int i = 0; i < VS_COUNT; ++i) {
                AppendMenuW(colorMenu, MF_STRING | (it.styleOverride == i ? MF_CHECKED : 0), IDM_ITEM_STYLE_BASE + i, kStyleNames[i]);
            }
            AppendMenuW(colorMenu, MF_SEPARATOR, 0, nullptr);
            AppendMenuW(colorMenu, MF_STRING | (it.styleOverride == -2 ? MF_CHECKED : 0), IDM_ITEM_COLOR_CUSTOM, L"自定义磨砂颜色...");
        } else {
            for (int i = 3; i < VS_COUNT; ++i) {
                AppendMenuW(colorMenu, MF_STRING, IDM_ITEM_STYLE_BASE + i, kStyleNames[i]);
            }
            AppendMenuW(colorMenu, MF_SEPARATOR, 0, nullptr);
            AppendMenuW(colorMenu, MF_STRING, IDM_ITEM_COLOR_CUSTOM, L"自定义颜色...");
        }
        AppendMenuW(menu, MF_POPUP, (UINT_PTR)colorMenu, L"更改文件夹颜色 / 材质");

        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, MF_STRING, IDM_REMOVE, L"从文件架移除");
    } else {
        AppendMenuW(menu, MF_STRING, IDM_ADD_FILES, L"添加文件...");
        AppendMenuW(menu, MF_STRING, IDM_ADD_FOLDER, L"添加文件夹...");
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);

        // Folder icon style switcher
        AppendMenuW(menu, MF_STRING | (g_vellumIcons ? MF_CHECKED : 0), IDM_ICON_VELLUM, L"Vellum 毛玻璃口袋文件夹");
        AppendMenuW(menu, MF_STRING | (!g_vellumIcons ? MF_CHECKED : 0), IDM_ICON_CLASSIC, L"经典 macOS 图标");

        if (g_vellumIcons) {
            HMENU styleMenu = CreatePopupMenu();
            for (int i = 0; i < VS_COUNT; ++i) {
                AppendMenuW(styleMenu, MF_STRING | (g_globalVellumStyle == i ? MF_CHECKED : 0), IDM_GLOBAL_STYLE_BASE + i, kStyleNames[i]);
            }
            AppendMenuW(menu, MF_POPUP, (UINT_PTR)styleMenu, L"默认口袋材质与配色");
        }

        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, MF_STRING | (!g_shelfFrosted ? MF_CHECKED : 0), IDM_SHELF_LIQUID, L"文件架底板：清透液态玻璃");
        AppendMenuW(menu, MF_STRING | (g_shelfFrosted ? MF_CHECKED : 0), IDM_SHELF_FROSTED, L"文件架底板：柔雾磨砂玻璃");
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, MF_STRING | (g_pinnedTop ? MF_CHECKED : 0), IDM_TOGGLE_PIN, L"始终置顶悬浮");
        AppendMenuW(menu, MF_STRING, IDM_REFRESH_THEME, L"刷新壁纸配色");
        AppendMenuW(menu, MF_STRING, IDM_RESET_SIZE, L"恢复默认大小");
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, MF_STRING, IDM_EXIT, L"退出文件架");
    }

    SetForegroundWindow(hwnd);
    UINT cmd = TrackPopupMenu(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON, screenX, screenY, 0, hwnd, nullptr);
    DestroyMenu(menu);

    if (cmd >= IDM_GLOBAL_STYLE_BASE && cmd < IDM_GLOBAL_STYLE_BASE + VS_COUNT) {
        g_globalVellumStyle = (int)(cmd - IDM_GLOBAL_STYLE_BASE);
        SaveState();
        RenderAndPresent();
        if (!g_pinnedTop) ApplyWindowLayer(hwnd);
        return;
    }

    if (itemIdx >= 0 && itemIdx < (int)g_items.size()) {
        ShelfItem& it = g_items[itemIdx];
        if (cmd == IDM_ITEM_STYLE_INHERIT) {
            it.styleOverride = -1;
            SaveState(); RenderAndPresent();
            if (!g_pinnedTop) ApplyWindowLayer(hwnd);
            return;
        }
        if (cmd >= IDM_ITEM_STYLE_BASE && cmd < IDM_ITEM_STYLE_BASE + VS_COUNT) {
            int idx = (int)(cmd - IDM_ITEM_STYLE_BASE);
            if (g_vellumIcons) it.styleOverride = idx;
            it.color = kPresetColors[idx];
            SaveState(); RenderAndPresent();
            if (!g_pinnedTop) ApplyWindowLayer(hwnd);
            return;
        }
        if (cmd == IDM_ITEM_COLOR_CUSTOM) {
            COLORREF col = it.color;
            if (PickCustomColor(hwnd, col)) {
                it.color = col;
                if (g_vellumIcons) it.styleOverride = -2;
                SaveState(); RenderAndPresent();
            }
            if (!g_pinnedTop) ApplyWindowLayer(hwnd);
            return;
        }
    }

    switch (cmd) {
    case IDM_OPEN:
        if (itemIdx >= 0 && itemIdx < (int)g_items.size()) OpenPath(g_items[itemIdx].path);
        break;
    case IDM_REVEAL:
        if (itemIdx >= 0 && itemIdx < (int)g_items.size()) RevealPath(g_items[itemIdx].path);
        break;
    case IDM_RENAME:
        if (itemIdx >= 0 && itemIdx < (int)g_items.size()) {
            if (PromptText(hwnd, L"重命名显示名称", L"输入在文件架上显示的名称（不修改原文件）：", g_items[itemIdx].name)) {
                if (!g_items[itemIdx].isDir && g_items[itemIdx].cards.size() >= 2) {
                    g_items[itemIdx].cards.back().name = g_items[itemIdx].name;
                }
                SaveState(); RenderAndPresent();
            }
        }
        break;
    case IDM_REMOVE:
        if (itemIdx >= 0 && itemIdx < (int)g_items.size()) {
            FreeItemCards(g_items[itemIdx]);
            g_items.erase(g_items.begin() + itemIdx);
            g_hoverIndex = -1;
            g_hoverSubCard = -1;
            SaveState();
            g_scrollY = std::clamp(g_scrollY, 0, MaxScrollY());
            RenderAndPresent();
        }
        break;
    case IDM_ADD_FILES:  PickFilesDialog(hwnd); break;
    case IDM_ADD_FOLDER: PickFolderDialog(hwnd); break;
    case IDM_ICON_VELLUM:
        g_vellumIcons = true;
        g_scrollY = 0; SaveState(); RebuildGlassSurface(); RenderAndPresent();
        break;
    case IDM_ICON_CLASSIC:
        g_vellumIcons = false;
        g_scrollY = 0; SaveState(); RebuildGlassSurface(); RenderAndPresent();
        break;
    case IDM_SHELF_LIQUID:
        g_shelfFrosted = false; SaveState(); RebuildGlassSurface(); RenderAndPresent();
        break;
    case IDM_SHELF_FROSTED:
        g_shelfFrosted = true; SaveState(); RebuildGlassSurface(); RenderAndPresent();
        break;
    case IDM_TOGGLE_PIN:
        g_pinnedTop = !g_pinnedTop; SaveState(); ApplyWindowLayer(hwnd);
        break;
    case IDM_REFRESH_THEME:
        for (auto& it : g_items) FreeItemCards(it);
        RebuildGlassSurface(); RenderAndPresent();
        break;
    case IDM_RESET_SIZE:
        if (g_vellumIcons) {
            g_winW = S(kVellumPadX * 2 + 4 * kVellumCellW + 3 * kVellumGapX);
            g_winH = S(kVellumPadTop + kVellumPadBot + 2 * kVellumCellH + kVellumGapY);
        } else {
            g_winW = S(kClassicPadX * 2 + 5 * kClassicCellW + 4 * kClassicGapX);
            g_winH = S(kClassicPadY * 2 + 2 * kClassicCellH + kClassicGapY);
        }
        g_scrollY = 0; SaveState(); RebuildGlassSurface(); RenderAndPresent();
        break;
    case IDM_EXIT:
        DestroyWindow(hwnd);
        break;
    default:
        break;
    }

    if (!g_pinnedTop) ApplyWindowLayer(hwnd);
}

// ---------- Window Procedure ----------
static LRESULT CALLBACK WndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    switch (msg) {
    case WM_CREATE:
        DragAcceptFiles(hwnd, TRUE);
        SetTimer(hwnd, kTimerBg, 2500, nullptr);
        return 0;

    case WM_WINDOWPOSCHANGING:
        if (!g_pinnedTop) {
            WINDOWPOS* wp = reinterpret_cast<WINDOWPOS*>(lParam);
            if (!(wp->flags & SWP_NOZORDER)) wp->hwndInsertAfter = HWND_BOTTOM;
        }
        return 0;

    case WM_DROPFILES: {
        HDROP hDrop = reinterpret_cast<HDROP>(wParam);
        POINT dropPt = { 0, 0 };
        DragQueryPoint(hDrop, &dropPt);

        UINT count = DragQueryFileW(hDrop, 0xFFFFFFFF, nullptr, 0);
        std::vector<std::wstring> droppedPaths;
        for (UINT i = 0; i < count; ++i) {
            UINT len = DragQueryFileW(hDrop, i, nullptr, 0);
            if (len > 0) {
                std::wstring path(len + 1, L'\0');
                DragQueryFileW(hDrop, i, &path[0], len + 1);
                path.resize(len);
                droppedPaths.push_back(path);
            }
        }
        DragFinish(hDrop);

        // If dropped directly onto a pinned real folder in the shelf, move (or Ctrl=copy) files into that folder!
        int targetIdx = HitTestItem(dropPt.x, dropPt.y);
        if (targetIdx >= 0 && targetIdx < (int)g_items.size()) {
            EnsureItemCardsScanned(g_items[targetIdx]);
            if (g_items[targetIdx].isDir) {
                bool copyOnly = (GetKeyState(VK_CONTROL) < 0);
                if (TransferFilesToFolder(droppedPaths, g_items[targetIdx].path, copyOnly)) {
                    FreeItemCards(g_items[targetIdx]);
                    EnsureItemCardsScanned(g_items[targetIdx]);
                    RenderAndPresent();
                }
                return 0;
            }
        }

        // Otherwise pin dropped files/folders onto the shelf as shortcut references
        bool changed = false;
        for (const auto& path : droppedPaths) {
            if (AddItemPath(path)) changed = true;
        }
        if (changed) {
            SaveState();
            g_scrollY = std::clamp(g_scrollY, 0, MaxScrollY());
            RenderAndPresent();
        }
        return 0;
    }

    case WM_MOUSEMOVE: {
        if (!g_mouseTracking) {
            TRACKMOUSEEVENT tme = { sizeof(tme), TME_LEAVE, hwnd, 0 };
            TrackMouseEvent(&tme);
            g_mouseTracking = true;
        }
        bool needRedraw = false;
        if (!g_windowHovered) { g_windowHovered = true; needRedraw = true; }

        int x = GET_X_LPARAM(lParam);
        int y = GET_Y_LPARAM(lParam);

        if (g_resizeZone != RZ_NONE) {
            POINT pt; GetCursorPos(&pt);
            int dx = pt.x - g_dragStartScreen.x, dy = pt.y - g_dragStartScreen.y;
            int newL = g_dragStartRect.left, newT = g_dragStartRect.top;
            int newR = g_dragStartRect.right, newB = g_dragStartRect.bottom;
            int minW = S(kMinW), minH = S(kMinH);

            if (g_resizeZone & RZ_LEFT)   newL = std::min(newR - minW, newL + dx);
            if (g_resizeZone & RZ_RIGHT)  newR = std::max(newL + minW, newR + dx);
            if (g_resizeZone & RZ_TOP)    newT = std::min(newB - minH, newT + dy);
            if (g_resizeZone & RZ_BOTTOM) newB = std::max(newT + minH, newB + dy);

            g_winX = newL; g_winY = newT; g_winW = newR - newL; g_winH = newB - newT;
            g_scrollY = std::clamp(g_scrollY, 0, MaxScrollY());

            ULONGLONG now = GetTickCount64();
            if (now - g_lastDragRedraw >= 16) {
                g_lastDragRedraw = now;
                RebuildGlassSurface(true);
                RenderAndPresent();
            }
            return 0;
        }

        if (g_movingWindow) {
            POINT pt; GetCursorPos(&pt);
            g_winX = g_dragStartRect.left + (pt.x - g_dragStartScreen.x);
            g_winY = g_dragStartRect.top + (pt.y - g_dragStartScreen.y);

            ULONGLONG now = GetTickCount64();
            if (now - g_lastDragRedraw >= 16) {
                g_lastDragRedraw = now;
                RebuildGlassSurface(true);
                RenderAndPresent();
            } else {
                SetWindowPos(hwnd, nullptr, g_winX, g_winY, g_winW, g_winH, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            }
            return 0;
        }

        bool overGlass = PtInRectSimple(GetToggleGlassRect(), x, y);
        bool overIcon = PtInRectSimple(GetToggleIconRect(), x, y);
        if (overGlass != g_toggleGlassHovered || overIcon != g_toggleIconHovered) {
            g_toggleGlassHovered = overGlass;
            g_toggleIconHovered = overIcon;
            needRedraw = true;
        }

        int zone = (overGlass || overIcon) ? RZ_NONE : HitTestResizeZone(x, y);
        int subCard = -1;
        int hit = (zone == RZ_NONE && !overGlass && !overIcon) ? HitTestItem(x, y, &subCard) : -1;
        SetResizeCursor(zone, overGlass || overIcon || hit >= 0);

        if (g_pressIndex >= 0 && g_pressSubCard < 0 && (wParam & MK_LBUTTON)) {
            int dx = std::abs(x - g_pressPt.x), dy = std::abs(y - g_pressPt.y);
            if (dx > 8 || dy > 8) {
                g_dragIndex = g_pressIndex;
                g_dropTargetIndex = hit;
                needRedraw = true;
            }
        } else if (hit != g_hoverIndex || subCard != g_hoverSubCard) {
            g_hoverIndex = hit;
            g_hoverSubCard = subCard;
            if (g_vellumIcons) StartAnimIfNeeded();
            else needRedraw = true;
        }

        if (needRedraw && !g_animRunning) RenderAndPresent();
        return 0;
    }

    case WM_MOUSELEAVE:
        g_mouseTracking = false;
        if (!g_movingWindow && g_resizeZone == RZ_NONE) {
            g_windowHovered = false;
            g_toggleGlassHovered = false;
            g_toggleIconHovered = false;
            g_hoverIndex = -1;
            g_hoverSubCard = -1;
            if (g_vellumIcons) StartAnimIfNeeded();
            else RenderAndPresent();
        }
        return 0;

    case WM_LBUTTONDOWN: {
        int x = GET_X_LPARAM(lParam);
        int y = GET_Y_LPARAM(lParam);

        if (g_windowHovered && PtInRectSimple(GetToggleGlassRect(), x, y)) {
            g_shelfFrosted = !g_shelfFrosted;
            SaveState(); RebuildGlassSurface(); RenderAndPresent();
            return 0;
        }
        if (g_windowHovered && PtInRectSimple(GetToggleIconRect(), x, y)) {
            g_vellumIcons = !g_vellumIcons;
            g_hoverIndex = -1; g_hoverSubCard = -1; g_scrollY = 0;
            SaveState(); RenderAndPresent();
            return 0;
        }

        int zone = HitTestResizeZone(x, y);
        if (zone != RZ_NONE) {
            g_resizeZone = zone;
            GetCursorPos(&g_dragStartScreen);
            g_dragStartRect = { g_winX, g_winY, g_winX + g_winW, g_winY + g_winH };
            BeginDragWallpaperCache();
            SetCapture(hwnd);
            return 0;
        }

        int subCard = -1;
        int hit = HitTestItem(x, y, &subCard);
        if (hit >= 0) {
            g_pressIndex = hit;
            g_pressSubCard = subCard;
            g_dragIndex = -1;
            g_dropTargetIndex = -1;
            g_pressPt = { x, y };
            SetCapture(hwnd);
        } else {
            g_movingWindow = true;
            GetCursorPos(&g_dragStartScreen);
            g_dragStartRect = { g_winX, g_winY, g_winX + g_winW, g_winY + g_winH };
            BeginDragWallpaperCache();
            SetCapture(hwnd);
        }
        return 0;
    }

    case WM_LBUTTONUP: {
        if (GetCapture() == hwnd) ReleaseCapture();

        if (g_resizeZone != RZ_NONE) {
            g_resizeZone = RZ_NONE;
            EndDragWallpaperCache();
            SaveState(); RebuildGlassSurface(); RenderAndPresent();
            return 0;
        }
        if (g_movingWindow) {
            g_movingWindow = false;
            EndDragWallpaperCache();
            SaveState(); RebuildGlassSurface(); RenderAndPresent();
            return 0;
        }

        int x = GET_X_LPARAM(lParam);
        int y = GET_Y_LPARAM(lParam);
        int subCard = -1;
        int hit = HitTestItem(x, y, &subCard);

        if (g_dragIndex >= 0) {
            if (hit >= 0 && hit < (int)g_items.size() && hit != g_dragIndex) {
                EnsureItemCardsScanned(g_items[hit]);
                // If dragging a shelf item onto the center of a real folder item, move it into that folder!
                if (g_items[hit].isDir && IsInsideFolderCenter(hit, x, y)) {
                    bool copyOnly = (GetKeyState(VK_CONTROL) < 0);
                    std::vector<std::wstring> src = { g_items[g_dragIndex].path };
                    if (TransferFilesToFolder(src, g_items[hit].path, copyOnly)) {
                        FreeItemCards(g_items[hit]);
                        EnsureItemCardsScanned(g_items[hit]);
                        if (!copyOnly) {
                            FreeItemCards(g_items[g_dragIndex]);
                            g_items.erase(g_items.begin() + g_dragIndex);
                            SaveState();
                        }
                    }
                } else {
                    ShelfItem moved = g_items[g_dragIndex];
                    g_items.erase(g_items.begin() + g_dragIndex);
                    g_items.insert(g_items.begin() + hit, moved);
                    SaveState();
                }
            }
        } else if (g_pressIndex >= 0 && hit == g_pressIndex && hit < (int)g_items.size()) {
            if (g_pressSubCard >= 0 && g_pressSubCard == subCard && g_pressSubCard < (int)g_items[hit].cards.size()) {
                OpenPath(g_items[hit].cards[g_pressSubCard].path);
            } else {
                OpenPath(g_items[hit].path);
            }
        }

        g_pressIndex = -1;
        g_pressSubCard = -1;
        g_dragIndex = -1;
        g_dropTargetIndex = -1;
        RenderAndPresent();
        return 0;
    }

    case WM_RBUTTONUP: {
        int x = GET_X_LPARAM(lParam);
        int y = GET_Y_LPARAM(lParam);
        int hit = HitTestItem(x, y);
        POINT pt = { x, y };
        ClientToScreen(hwnd, &pt);
        ShowContextMenu(hwnd, pt.x, pt.y, hit);
        return 0;
    }

    case WM_MOUSEWHEEL: {
        int delta = GET_WHEEL_DELTA_WPARAM(wParam);
        int maxS = MaxScrollY();
        if (maxS > 0) {
            g_scrollY = std::clamp(g_scrollY - (delta / 3), 0, maxS);
            RenderAndPresent();
        }
        return 0;
    }

    case WM_SETTINGCHANGE:
    case WM_DISPLAYCHANGE:
        RebuildGlassSurface();
        RenderAndPresent();
        return 0;

    case WM_TIMER:
        if (wParam == kTimerAnim) {
            StepSpringAnim();
            return 0;
        }
        if (wParam == kTimerBg) {
            if (!g_pinnedTop) ApplyWindowLayer(hwnd);
            if (!g_movingWindow && g_resizeZone == RZ_NONE && !g_animRunning) {
                wchar_t wpPath[MAX_PATH] = {};
                SystemParametersInfoW(SPI_GETDESKWALLPAPER, MAX_PATH, wpPath, 0);
                ULONGLONG wt = (wpPath[0] != L'\0') ? GetFileWriteTime(wpPath) : 0;
                if (g_lastWpPath != wpPath || g_lastWpWriteTime != wt) {
                    RebuildGlassSurface();
                    RenderAndPresent();
                }
            }
        }
        return 0;

    case WM_DESTROY:
        KillTimer(hwnd, kTimerBg);
        KillTimer(hwnd, kTimerAnim);
        SaveState();
        for (auto& it : g_items) FreeItemCards(it);
        g_wpCrop.clear();
        g_glassPixels.clear();
        PostQuitMessage(0);
        return 0;
    }
    return DefWindowProcW(hwnd, msg, wParam, lParam);
}

// ---------- Offscreen PNG Snapshot Mode (--snap <out.png>) for Pixel-Exact Visual QA ----------
static int GetEncoderClsid(const WCHAR* format, CLSID* pClsid) {
    UINT num = 0, size = 0;
    GetImageEncodersSize(&num, &size);
    if (size == 0) return -1;
    std::vector<BYTE> buf(size);
    ImageCodecInfo* pInfo = reinterpret_cast<ImageCodecInfo*>(buf.data());
    GetImageEncoders(num, size, pInfo);
    for (UINT j = 0; j < num; ++j) {
        if (wcscmp(pInfo[j].MimeType, format) == 0) {
            *pClsid = pInfo[j].Clsid;
            return (int)j;
        }
    }
    return -1;
}

static void SaveSnapshot(const std::wstring& outPath, int hoverItemIdx) {
    if (g_winW < S(360)) g_winW = S(kVellumPadX * 2 + 4 * kVellumCellW + 3 * kVellumGapX);
    if (g_winH < S(188)) g_winH = S(kVellumPadTop + kVellumPadBot + 2 * kVellumCellH + kVellumGapY);
    RebuildGlassSurface();

    // Preview with hovered item fully fanned out!
    g_hoverIndex = hoverItemIdx;
    g_hoverSubCard = (hoverItemIdx >= 0) ? 1 : -1;
    if (hoverItemIdx >= 0 && hoverItemIdx < (int)g_items.size()) {
        g_items[hoverItemIdx].openPos = 1.0f;
        g_items[hoverItemIdx].cardLift[1] = 1.0f;
    }

    int w = g_winW, h = g_winH;
    std::vector<uint32_t> pixels((size_t)w * h, 0);
    RenderShelfToBuffer(pixels.data(), w, h);

    // Composite over wallpaper backdrop so we see exactly how it looks on desktop!
    Bitmap outBmp(w, h, PixelFormat32bppARGB);
    {
        Bitmap wpBmp(w, h, w * 4, PixelFormat32bppPARGB, (BYTE*)g_wpCrop.data());
        Bitmap shelfBmp(w, h, w * 4, PixelFormat32bppPARGB, (BYTE*)pixels.data());
        Graphics g(&outBmp);
        g.DrawImage(&wpBmp, 0, 0);
        g.DrawImage(&shelfBmp, 0, 0);
    }
    CLSID pngClsid;
    if (GetEncoderClsid(L"image/png", &pngClsid) >= 0) {
        outBmp.Save(outPath.c_str(), &pngClsid, nullptr);
    }
}

// ---------- Entry Point ----------
int WINAPI wWinMain(HINSTANCE hInstance, HINSTANCE, PWSTR cmdLine, int) {
    SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);

    GdiplusStartupInput gdipInput;
    ULONG_PTR gdipToken = 0;
    GdiplusStartup(&gdipToken, &gdipInput, nullptr);

    g_hInst = hInstance;
    InitPaths();
    LoadState();

    HDC screenDC = GetDC(nullptr);
    g_dpiScale = GetDeviceCaps(screenDC, LOGPIXELSX) / 96.0f;
    ReleaseDC(nullptr, screenDC);

    int sw = GetSystemMetrics(SM_CXSCREEN);
    if (g_vellumIcons) {
        if (g_winW < S(kMinW)) g_winW = S(kVellumPadX * 2 + 4 * kVellumCellW + 3 * kVellumGapX);
        if (g_winH < S(kMinH)) g_winH = S(kVellumPadTop + kVellumPadBot + 2 * kVellumCellH + kVellumGapY);
    } else {
        if (g_winW < S(kMinW)) g_winW = S(kClassicPadX * 2 + 5 * kClassicCellW + 4 * kClassicGapX);
        if (g_winH < S(kMinH)) g_winH = S(kClassicPadY * 2 + 2 * kClassicCellH + kClassicGapY);
    }
    if (g_winX < 0 || g_winY < 0 || g_winX > sw - 40) {
        g_winX = std::max(24, sw - g_winW - 36);
        g_winY = 36;
    }

    // Check --snap <path> mode for visual inspection
    std::wstring args = cmdLine ? cmdLine : L"";
    if (args.rfind(L"--snap ", 0) == 0) {
        std::wstring outPath = args.substr(7);
        if (!outPath.empty() && outPath.front() == L'"' && outPath.back() == L'"') {
            outPath = outPath.substr(1, outPath.size() - 2);
        }
        SaveSnapshot(outPath, g_items.empty() ? -1 : 0);
        for (auto& it : g_items) FreeItemCards(it);
        GdiplusShutdown(gdipToken);
        CoUninitialize();
        return 0;
    }

    HANDLE hMutex = CreateMutexW(nullptr, TRUE, L"Local\\MacShelf_SingleInstance_Mutex");
    if (hMutex && GetLastError() == ERROR_ALREADY_EXISTS) {
        HWND existing = FindWindowW(L"MacShelfGlassWnd", nullptr);
        if (existing) ShowWindow(existing, SW_RESTORE);
        GdiplusShutdown(gdipToken);
        CoUninitialize();
        return 0;
    }

    WNDCLASSEXW wc = {};
    wc.cbSize = sizeof(wc);
    wc.style = CS_HREDRAW | CS_VREDRAW;
    wc.lpfnWndProc = WndProc;
    wc.hInstance = hInstance;
    wc.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    wc.lpszClassName = L"MacShelfGlassWnd";
    RegisterClassExW(&wc);

    g_hwnd = CreateWindowExW(
        WS_EX_TOOLWINDOW | WS_EX_LAYERED | WS_EX_ACCEPTFILES,
        L"MacShelfGlassWnd",
        L"MacShelf",
        WS_POPUP | WS_VISIBLE,
        g_winX, g_winY, g_winW, g_winH,
        nullptr, nullptr, hInstance, nullptr
    );

    if (!g_hwnd) {
        GdiplusShutdown(gdipToken);
        CoUninitialize();
        return 1;
    }

    ApplyWindowLayer(g_hwnd);
    RebuildGlassSurface();
    RenderAndPresent();
    TrimMemory();

    MSG msg;
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }

    GdiplusShutdown(gdipToken);
    CoUninitialize();
    if (hMutex) CloseHandle(hMutex);
    return 0;
}
