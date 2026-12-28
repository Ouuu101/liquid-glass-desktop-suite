// 液态玻璃程序坞（纯原生 Win32 C++17 · 极致低内存 < 5MB · 实时屏幕底色自适应版）
// 特性：
//   1. 支持自由拖移（横向/纵向任意位置，靠边自动贴边并切换横纵方向，拖离边缘可自由悬浮，右键可切换横/纵）
//   2. 细长条形设计，厚度不超过一行字（28px @ 100% DPI，圆润胶囊形），精致不遮挡
//   3. OLE IDropTarget 拖入应用自动磁吸（靠近即展开、实时腾出磁吸插槽高亮、松手吸附落位）
//   4. 实时采集当前屏幕底色（WDA_EXCLUDEFROMCAPTURE 零闪烁），液态玻璃折射色散与深浅对比度随窗口/壁纸动态自适应
//   5. 不用时自动收起为极细自适应微光条，光标悬浮满 2 秒后平滑展开；后台常驻内存 < 5MB

#define UNICODE
#define _UNICODE
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN

#include <windows.h>
#include <ole2.h>
#include <shellapi.h>
#include <shlobj.h>
#include <shobjidl.h>
#include <commoncontrols.h>
#include <commdlg.h>
#include <objidl.h>
#include <gdiplus.h>

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <cstring>
#include <sstream>
#include <string>
#include <vector>

#pragma comment(lib, "user32.lib")
#pragma comment(lib, "gdi32.lib")
#pragma comment(lib, "shell32.lib")
#pragma comment(lib, "ole32.lib")
#pragma comment(lib, "uuid.lib")
#pragma comment(lib, "advapi32.lib")
#pragma comment(lib, "comdlg32.lib")
#pragma comment(lib, "gdiplus.lib")

#ifndef WDA_EXCLUDEFROMCAPTURE
#define WDA_EXCLUDEFROMCAPTURE 0x00000011
#endif

using namespace Gdiplus;

// ---------- UTF-8 / UTF-16 & File Helpers ----------
static std::wstring Utf8ToWide(const std::string& s) {
    if (s.empty()) return L"";
    int n = MultiByteToWideChar(CP_UTF8, 0, s.data(), (int)s.size(), nullptr, 0);
    if (n <= 0) return L"";
    std::wstring out(n, L'\0');
    MultiByteToWideChar(CP_UTF8, 0, s.data(), (int)s.size(), &out[0], n);
    return out;
}

static std::string WideToUtf8(const std::wstring& w) {
    if (w.empty()) return "";
    int n = WideCharToMultiByte(CP_UTF8, 0, w.data(), (int)w.size(), nullptr, 0, nullptr, nullptr);
    if (n <= 0) return "";
    std::string out(n, '\0');
    WideCharToMultiByte(CP_UTF8, 0, w.data(), (int)w.size(), &out[0], n, nullptr, nullptr);
    return out;
}

static std::wstring TrimW(const std::wstring& s) {
    size_t a = 0, b = s.size();
    while (a < b && (s[a] == L' ' || s[a] == L'\t' || s[a] == L'\r' || s[a] == L'\n')) a++;
    while (b > a && (s[b - 1] == L' ' || s[b - 1] == L'\t' || s[b - 1] == L'\r' || s[b - 1] == L'\n')) b--;
    return s.substr(a, b - a);
}

static std::wstring ToLowerW(std::wstring s) {
    for (auto& c : s) {
        if (c >= L'A' && c <= L'Z') c = (wchar_t)(c - L'A' + L'a');
    }
    return s;
}

static std::string JsonEscape(const std::wstring& ws) {
    std::string u8 = WideToUtf8(ws);
    std::string out;
    out.reserve(u8.size() + 8);
    for (unsigned char c : u8) {
        if (c == '\"') out += "\\\"";
        else if (c == '\\') out += "\\\\";
        else if (c == '\b') out += "\\b";
        else if (c == '\f') out += "\\f";
        else if (c == '\n') out += "\\n";
        else if (c == '\r') out += "\\r";
        else if (c == '\t') out += "\\t";
        else if (c < 0x20) {
            char buf[8];
            std::snprintf(buf, sizeof(buf), "\\u%04x", c);
            out += buf;
        } else {
            out.push_back((char)c);
        }
    }
    return out;
}

static std::string ReadFileUtf8(const std::wstring& path) {
    HANDLE h = CreateFileW(path.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE, nullptr, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (h == INVALID_HANDLE_VALUE) return "";
    LARGE_INTEGER sz{};
    if (!GetFileSizeEx(h, &sz) || sz.QuadPart <= 0 || sz.QuadPart > 4 * 1024 * 1024) { CloseHandle(h); return ""; }
    std::string data((size_t)sz.QuadPart, '\0');
    DWORD rd = 0;
    ReadFile(h, &data[0], (DWORD)sz.QuadPart, &rd, nullptr);
    CloseHandle(h);
    data.resize(rd);
    if (data.size() >= 3 && (unsigned char)data[0] == 0xEF && (unsigned char)data[1] == 0xBB && (unsigned char)data[2] == 0xBF)
        data.erase(0, 3);
    return data;
}

static void WriteFileUtf8(const std::wstring& path, const std::string& content) {
    HANDLE h = CreateFileW(path.c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (h == INVALID_HANDLE_VALUE) return;
    DWORD wr = 0;
    WriteFile(h, content.data(), (DWORD)content.size(), &wr, nullptr);
    CloseHandle(h);
}

// ---------- Minimal Zero-Dependency JSON Parser ----------
struct JsonParser {
    const std::string& s;
    size_t pos = 0;
    JsonParser(const std::string& src) : s(src) {}
    void SkipWs() {
        while (pos < s.size() && (s[pos] == ' ' || s[pos] == '\t' || s[pos] == '\r' || s[pos] == '\n')) pos++;
    }
    bool Match(char c) { SkipWs(); if (pos < s.size() && s[pos] == c) { pos++; return true; } return false; }
    std::string ParseStringRaw() {
        SkipWs();
        if (pos >= s.size() || s[pos] != '\"') return "";
        pos++;
        std::string out;
        while (pos < s.size()) {
            char c = s[pos++];
            if (c == '\"') break;
            if (c == '\\' && pos < s.size()) {
                char e = s[pos++];
                if (e == '\"' || e == '\\' || e == '/') out.push_back(e);
                else if (e == 'b') out.push_back('\b');
                else if (e == 'f') out.push_back('\f');
                else if (e == 'n') out.push_back('\n');
                else if (e == 'r') out.push_back('\r');
                else if (e == 't') out.push_back('\t');
                else if (e == 'u' && pos + 4 <= s.size()) {
                    unsigned int cp = 0;
                    for (int i = 0; i < 4; i++) {
                        char h = s[pos++];
                        cp <<= 4;
                        if (h >= '0' && h <= '9') cp |= (h - '0');
                        else if (h >= 'a' && h <= 'f') cp |= (h - 'a' + 10);
                        else if (h >= 'A' && h <= 'F') cp |= (h - 'A' + 10);
                    }
                    wchar_t wc = (wchar_t)cp;
                    out += WideToUtf8(std::wstring(1, wc));
                }
            } else {
                out.push_back(c);
            }
        }
        return out;
    }
    double ParseNumber(double fallback = 0) {
        SkipWs();
        size_t start = pos;
        if (pos < s.size() && (s[pos] == '-' || s[pos] == '+')) pos++;
        while (pos < s.size() && ((s[pos] >= '0' && s[pos] <= '9') || s[pos] == '.' || s[pos] == 'e' || s[pos] == 'E' || s[pos] == '-' || s[pos] == '+')) pos++;
        if (pos == start) return fallback;
        try { return std::stod(s.substr(start, pos - start)); } catch (...) { return fallback; }
    }
    bool ParseBool(bool fallback = false) {
        SkipWs();
        if (s.compare(pos, 4, "true") == 0) { pos += 4; return true; }
        if (s.compare(pos, 5, "false") == 0) { pos += 5; return false; }
        return fallback;
    }
    void SkipValue() {
        SkipWs();
        if (pos >= s.size()) return;
        char c = s[pos];
        if (c == '\"') { ParseStringRaw(); }
        else if (c == '{') {
            pos++;
            while (pos < s.size()) {
                if (Match('}')) break;
                ParseStringRaw(); Match(':'); SkipValue(); Match(',');
            }
        } else if (c == '[') {
            pos++;
            while (pos < s.size()) {
                if (Match(']')) break;
                SkipValue(); Match(',');
            }
        } else {
            while (pos < s.size() && s[pos] != ',' && s[pos] != '}' && s[pos] != ']' && s[pos] != ' ' && s[pos] != '\n' && s[pos] != '\r') pos++;
        }
    }
};

// ---------- Math & Pixel Helpers ----------
static inline int ClampI(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
static inline double Clamp01(double v) { return v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v); }
static inline double ClampD(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }

static inline uint32_t Premul(int a, int r, int g, int b) {
    if (a >= 255) return 0xFF000000u | ((uint32_t)r << 16) | ((uint32_t)g << 8) | (uint32_t)b;
    if (a <= 0) return 0u;
    return ((uint32_t)a << 24) | ((uint32_t)(r * a / 255) << 16) | ((uint32_t)(g * a / 255) << 8) | (uint32_t)(b * a / 255);
}

static inline uint32_t Bilerp(uint32_t c00, uint32_t c10, uint32_t c01, uint32_t c11, double wx, double wy) {
    double w00 = (1.0 - wx) * (1.0 - wy), w10 = wx * (1.0 - wy), w01 = (1.0 - wx) * wy, w11 = wx * wy;
    int r = (int)(((c00 >> 16) & 255) * w00 + ((c10 >> 16) & 255) * w10 + ((c01 >> 16) & 255) * w01 + ((c11 >> 16) & 255) * w11);
    int g = (int)(((c00 >> 8) & 255) * w00 + ((c10 >> 8) & 255) * w10 + ((c01 >> 8) & 255) * w01 + ((c11 >> 8) & 255) * w11);
    int b = (int)((c00 & 255) * w00 + (c10 & 255) * w10 + (c01 & 255) * w01 + (c11 & 255) * w11);
    return 0xFF000000u | ((uint32_t)r << 16) | ((uint32_t)g << 8) | (uint32_t)b;
}

static inline uint32_t SampleBilinear(const std::vector<uint32_t>& img, int w, int h, double fx, double fy) {
    int x0 = ClampI((int)std::floor(fx), 0, w - 1), x1 = ClampI(x0 + 1, 0, w - 1);
    int y0 = ClampI((int)std::floor(fy), 0, h - 1), y1 = ClampI(y0 + 1, 0, h - 1);
    return Bilerp(img[(size_t)y0 * w + x0], img[(size_t)y0 * w + x1], img[(size_t)y1 * w + x0], img[(size_t)y1 * w + x1], fx - std::floor(fx), fy - std::floor(fy));
}

static inline double RoundedRectDist(double px, double py, double hw, double hh, double r) {
    double qx = std::fabs(px) - (hw - r), qy = std::fabs(py) - (hh - r);
    if (qx > 0 && qy > 0) return r - std::sqrt(qx * qx + qy * qy);
    return r - std::max(qx, qy);
}

static inline double RoundedRectDistNorm(double px, double py, double hw, double hh, double r, double& nx, double& ny) {
    double qx = std::fabs(px) - (hw - r), qy = std::fabs(py) - (hh - r);
    double sx = (px < 0) ? -1.0 : (px > 0 ? 1.0 : 0.0);
    double sy = (py < 0) ? -1.0 : (py > 0 ? 1.0 : 0.0);
    if (qx > 0 && qy > 0) {
        double l = std::sqrt(qx * qx + qy * qy);
        if (l < 1e-6) l = 1.0;
        nx = (qx / l) * sx; ny = (qy / l) * sy;
        return r - l;
    }
    if (qx > qy) { nx = sx; ny = 0.0; return r - qx; }
    nx = 0.0; ny = sy; return r - qy;
}

static void BoxBlurH(const std::vector<uint32_t>& src, std::vector<uint32_t>& dst, int w, int h, int r) {
    int d = r * 2 + 1;
    for (int y = 0; y < h; y++) {
        int row = y * w, sr = 0, sg = 0, sb = 0;
        for (int i = -r; i <= r; i++) {
            uint32_t c = src[row + ClampI(i, 0, w - 1)];
            sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255;
        }
        for (int x = 0; x < w; x++) {
            dst[row + x] = 0xFF000000u | ((uint32_t)(sr / d) << 16) | ((uint32_t)(sg / d) << 8) | (uint32_t)(sb / d);
            uint32_t cOut = src[row + ClampI(x - r, 0, w - 1)];
            uint32_t cIn = src[row + ClampI(x + r + 1, 0, w - 1)];
            sr += (int)((cIn >> 16) & 255) - (int)((cOut >> 16) & 255);
            sg += (int)((cIn >> 8) & 255) - (int)((cOut >> 8) & 255);
            sb += (int)(cIn & 255) - (int)(cOut & 255);
        }
    }
}

static void BoxBlurV(const std::vector<uint32_t>& src, std::vector<uint32_t>& dst, int w, int h, int r) {
    int d = r * 2 + 1;
    for (int x = 0; x < w; x++) {
        int sr = 0, sg = 0, sb = 0;
        for (int i = -r; i <= r; i++) {
            uint32_t c = src[(size_t)ClampI(i, 0, h - 1) * w + x];
            sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255;
        }
        for (int y = 0; y < h; y++) {
            dst[(size_t)y * w + x] = 0xFF000000u | ((uint32_t)(sr / d) << 16) | ((uint32_t)(sg / d) << 8) | (uint32_t)(sb / d);
            uint32_t cOut = src[(size_t)ClampI(y - r, 0, h - 1) * w + x];
            uint32_t cIn = src[(size_t)ClampI(y + r + 1, 0, h - 1) * w + x];
            sr += (int)((cIn >> 16) & 255) - (int)((cOut >> 16) & 255);
            sg += (int)((cIn >> 8) & 255) - (int)((cOut >> 8) & 255);
            sb += (int)(cIn & 255) - (int)(cOut & 255);
        }
    }
}

static void AddRoundedRectPath(GraphicsPath& gp, float x, float y, float w, float h, float r) {
    float d = std::min(r * 2.0f, std::min(w, h));
    if (d <= 0.5f) { gp.AddRectangle(RectF(x, y, w, h)); return; }
    gp.AddArc(x, y, d, d, 180.0f, 90.0f);
    gp.AddArc(x + w - d, y, d, d, 270.0f, 90.0f);
    gp.AddArc(x + w - d, y + h - d, d, d, 0.0f, 90.0f);
    gp.AddArc(x, y + h - d, d, d, 90.0f, 90.0f);
    gp.CloseFigure();
}

// ---------- Tab with Concave Curved Shoulders SDF (for Flush Edge Docking) ----------
// Local space: u in [-bodyHW - shoulderR, +bodyHW + shoulderR], v in [0, bodyH] where v=0 is flush with screen edge.
static inline double EdgeTabDistNormLocal(double u, double v, double bodyHW, double bodyH, double bottomR, double shoulderR, double& nu, double& nv) {
    double au = std::fabs(u);
    double su = (u < 0.0) ? -1.0 : (u > 0.0 ? 1.0 : 0.0);

    // Outside horizontal span of shoulders
    if (au > bodyHW + shoulderR) {
        double dx = au - (bodyHW + shoulderR);
        double dy = (v < 0.0) ? -v : v;
        double l = std::sqrt(dx * dx + dy * dy);
        if (l < 1e-6) l = 1.0;
        nu = (dx / l) * su; nv = (v >= 0.0 ? dy : -dy) / l;
        return -l;
    }

    // Above flush screen edge (v < 0)
    if (v < 0.0) {
        nu = 0.0; nv = -1.0;
        return v;
    }

    // Upper shoulder zone (v <= shoulderR): concave fillet arc centered at (bodyHW + shoulderR, shoulderR)
    if (v <= shoulderR) {
        double cx = bodyHW + shoulderR, cy = shoulderR;
        double dx = au - cx, dy = v - cy;
        double l = std::sqrt(dx * dx + dy * dy);
        if (l < 1e-6) l = 1.0;
        double dArc = l - shoulderR; // > 0 inside tab, < 0 inside concave cutout
        double dBot = bodyH - v;
        if (dArc < dBot) {
            // Normal points outward from tab (toward cutout circle center)
            nu = (-dx / l) * su;
            nv = -dy / l;
            return dArc;
        }
        nu = 0.0; nv = 1.0;
        return dBot;
    }

    // Lower body zone (v > shoulderR): rounded bottom corners
    if (v > bodyH - bottomR && au > bodyHW - bottomR) {
        double dx = au - (bodyHW - bottomR);
        double dy = v - (bodyH - bottomR);
        double l = std::sqrt(dx * dx + dy * dy);
        if (l < 1e-6) l = 1.0;
        nu = (dx / l) * su; nv = dy / l;
        return bottomR - l;
    }

    double dSide = bodyHW - au;
    double dBot = bodyH - v;
    if (dSide < dBot) { nu = su; nv = 0.0; return dSide; }
    nu = 0.0; nv = 1.0; return dBot;
}

// edgeMode: 0=free capsule, 1=bottom, 2=left, 3=right, 4=top
static inline double PanelShapeDistNorm(double x, double y, int w, int h, double r, int edgeMode, double shoulderR, double& nx, double& ny) {
    if (edgeMode == 0) {
        return RoundedRectDistNorm(x - w * 0.5, y - h * 0.5, w * 0.5, h * 0.5, r, nx, ny);
    }
    double nu = 0.0, nv = 0.0, d = 0.0;
    if (edgeMode == 4) { // Top edge: v = y (0 at top)
        double bodyHW = std::max(r, w * 0.5 - shoulderR);
        d = EdgeTabDistNormLocal(x - w * 0.5, y, bodyHW, (double)h, r, shoulderR, nu, nv);
        nx = nu; ny = nv;
    } else if (edgeMode == 1) { // Bottom edge: v = h - y (0 at bottom)
        double bodyHW = std::max(r, w * 0.5 - shoulderR);
        d = EdgeTabDistNormLocal(x - w * 0.5, (double)h - y, bodyHW, (double)h, r, shoulderR, nu, nv);
        nx = nu; ny = -nv;
    } else if (edgeMode == 2) { // Left edge: v = x (0 at left)
        double bodyHW = std::max(r, h * 0.5 - shoulderR);
        d = EdgeTabDistNormLocal(y - h * 0.5, x, bodyHW, (double)w, r, shoulderR, nu, nv);
        nx = nv; ny = nu;
    } else { // Right edge (3): v = w - x (0 at right)
        double bodyHW = std::max(r, h * 0.5 - shoulderR);
        d = EdgeTabDistNormLocal(y - h * 0.5, (double)w - x, bodyHW, (double)w, r, shoulderR, nu, nv);
        nx = -nv; ny = nu;
    }
    return d;
}

// ---------- Real-Time Screen Backdrop Adaptive Liquid Glass Engine (Zero Wallpaper Cache!) ----------
class ScreenBackdropGlass {
    uint64_t _lastHash = 0;

    static bool CaptureScreenRegion(int sx, int sy, int w, int h, std::vector<uint32_t>& out) {
        if (w <= 0 || h <= 0) return false;
        HDC screenDc = GetDC(nullptr);
        if (!screenDc) return false;
        HDC memDc = CreateCompatibleDC(screenDc);
        BITMAPINFO bmi{};
        bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
        bmi.bmiHeader.biWidth = w;
        bmi.bmiHeader.biHeight = -h;
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        void* bits = nullptr;
        HBITMAP dib = CreateDIBSection(memDc, &bmi, DIB_RGB_COLORS, &bits, nullptr, 0);
        if (!dib || !bits) {
            if (dib) DeleteObject(dib);
            DeleteDC(memDc);
            ReleaseDC(nullptr, screenDc);
            return false;
        }
        HGDIOBJ old = SelectObject(memDc, dib);
        BOOL ok = BitBlt(memDc, 0, 0, w, h, screenDc, sx, sy, SRCCOPY);
        if (ok) {
            out.resize((size_t)w * h);
            const uint32_t* src = (const uint32_t*)bits;
            for (size_t i = 0; i < (size_t)w * h; i++) {
                out[i] = 0xFF000000u | (src[i] & 0x00FFFFFFu);
            }
        }
        SelectObject(memDc, old);
        DeleteObject(dib);
        DeleteDC(memDc);
        ReleaseDC(nullptr, screenDc);
        return ok != FALSE;
    }

    static uint64_t QuickHash(const std::vector<uint32_t>& px, int w, int h) {
        uint64_t hval = 1469598103934665603ULL;
        int stepX = std::max(1, w / 16);
        int stepY = std::max(1, h / 6);
        for (int y = 0; y < h; y += stepY) {
            for (int x = 0; x < w; x += stepX) {
                uint32_t c = px[(size_t)y * w + x] & 0x00F8F8F8u; // ignore 3-bit noise
                hval ^= c;
                hval *= 1099511628211ULL;
            }
        }
        return hval;
    }

public:
    void InvalidateHash() { _lastHash = 0; }

    // Fast average luma check for any tiny region (used for collapsed trigger pill)
    static double SampleRegionLuma(int sx, int sy, int w, int h) {
        std::vector<uint32_t> px;
        if (!CaptureScreenRegion(sx, sy, std::max(1, w), std::max(1, h), px) || px.empty()) return 0.35;
        double sum = 0.0;
        size_t step = std::max<size_t>(1, px.size() / 64);
        size_t cnt = 0;
        for (size_t i = 0; i < px.size(); i += step) {
            uint32_t c = px[i];
            sum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
            cnt++;
        }
        return cnt > 0 ? sum / cnt : 0.35;
    }

    // Returns true if backdrop changed and dst was updated (or if forceRender == true)
    // edgeMode: 0=free, 1=bottom, 2=left, 3=right, 4=top
    bool RenderPanel(uint32_t* dst, int fw, int fh, int panelOffX, int panelOffY, int pw, int ph,
                     int screenPanelX, int screenPanelY, int radius, int edgeMode, double shoulderR,
                     bool frosted, float dpi, double& avgLuma, bool forceRender) {
        std::vector<uint32_t> card;
        if (!CaptureScreenRegion(screenPanelX, screenPanelY, pw, ph, card)) {
            card.assign((size_t)pw * ph, 0xFF1A2430u);
        }

        uint64_t h = QuickHash(card, pw, ph);
        if (!forceRender && h == _lastHash) return false;
        _lastHash = h;

        avgLuma = frosted
            ? RenderFrosted(card, pw, ph, radius, edgeMode, shoulderR, dpi)
            : RenderLiquid(card, pw, ph, radius, edgeMode, shoulderR, dpi);

        double shOff = 4.0 * dpi, shSpread = 12.0 * dpi;
        bool isDark = avgLuma < 0.54;
        double maxSh = isDark ? 68.0 : 48.0;
        auto shadowAlpha = [maxSh](double dist, double spread) -> int {
            if (dist >= 0) return (int)maxSh;
            if (dist < -spread) return 0;
            double t = 1.0 + dist / spread;
            return (int)(t * t * maxSh);
        };

        for (int y = 0; y < fh; y++) {
            int cy = y - panelOffY;
            double shY = (y - (panelOffY + shOff)) + 0.5;
            uint32_t* row = dst + (size_t)y * fw;
            for (int x = 0; x < fw; x++) {
                int cx = x - panelOffX;
                double shX = (x - panelOffX) + 0.5;
                double dummyNx = 0, dummyNy = 0;
                if (cx >= 0 && cx < pw && cy >= 0 && cy < ph) {
                    uint32_t c = card[(size_t)cy * pw + cx];
                    int ca = (int)((c >> 24) & 255);
                    if (ca == 255) { row[x] = c; continue; }
                    int sa = shadowAlpha(PanelShapeDistNorm(shX, shY, pw, ph, radius, edgeMode, shoulderR, dummyNx, dummyNy), shSpread);
                    if (ca == 0) { row[x] = (uint32_t)sa << 24; continue; }
                    int outA = ca + sa * (255 - ca) / 255;
                    row[x] = ((uint32_t)outA << 24) | (c & 0x00FFFFFFu);
                } else {
                    int sa = shadowAlpha(PanelShapeDistNorm(shX, shY, pw, ph, radius, edgeMode, shoulderR, dummyNx, dummyNy), shSpread);
                    row[x] = (uint32_t)sa << 24;
                }
            }
        }
        return true;
    }

private:
    static double RenderFrosted(std::vector<uint32_t>& buf, int w, int h, int radius, int edgeMode, double shoulderR, float dpi) {
        std::vector<uint32_t> tmp((size_t)w * h);
        int blurR = std::max(3, (int)std::llround(8.0 * dpi));
        for (int pass = 0; pass < 2; pass++) { BoxBlurH(buf, tmp, w, h, blurR); BoxBlurV(tmp, buf, w, h, blurR); }

        double lumaSum = 0;
        for (uint32_t c : buf)
            lumaSum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
        double bgLuma = buf.empty() ? 0.35 : lumaSum / buf.size();
        bool isDark = bgLuma < 0.54;

        uint32_t seed = 2463534242u;
        for (int y = 0; y < h; y++) {
            for (int x = 0; x < w; x++) {
                uint32_t c = buf[(size_t)y * w + x];
                double r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                double sat = isDark ? 1.24 : 1.15;
                r = lum + (r - lum) * sat; g = lum + (g - lum) * sat; b = lum + (b - lum) * sat;

                if (isDark) { r = r * 0.48 + 20 * 0.52; g = g * 0.48 + 24 * 0.52; b = b * 0.48 + 32 * 0.52; }
                else { r = r * 0.42 + 246 * 0.58; g = g * 0.42 + 249 * 0.58; b = b * 0.42 + 255 * 0.58; }

                seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
                double n = ((int)(seed & 15) - 7.5) * 0.32;
                r += n; g += n; b += n;

                double nx = 0, ny = 0;
                double dist = PanelShapeDistNorm(x + 0.5, y + 0.5, w, h, radius, edgeMode, shoulderR, nx, ny);
                if (dist < -1.0) { buf[(size_t)y * w + x] = 0; continue; }
                if (dist < 0.0) {
                    double alpha = Clamp01(1.0 + dist);
                    buf[(size_t)y * w + x] = alpha <= 0 ? 0 : Premul((int)(alpha * 255), ClampI((int)r, 0, 255), ClampI((int)g, 0, 255), ClampI((int)b, 0, 255));
                    continue;
                }
                if (dist < 1.3) {
                    double dir = (-nx - ny) * 0.7071;
                    if (isDark) {
                        double rim = (1.0 - dist / 1.3) * (dir > 0 ? 0.34 : 0.14);
                        r = r * (1.0 - rim) + 255.0 * rim; g = g * (1.0 - rim) + 255.0 * rim; b = b * (1.0 - rim) + 255.0 * rim;
                    } else {
                        double rim = (1.0 - dist / 1.3) * (dir > 0 ? 0.75 : 0.18);
                        double target = dir > 0 ? 255.0 : 90.0;
                        r = r * (1.0 - rim) + target * rim; g = g * (1.0 - rim) + target * rim; b = b * (1.0 - rim) + target * rim;
                    }
                }
                buf[(size_t)y * w + x] = 0xFF000000u | ((uint32_t)ClampI((int)r, 0, 255) << 16) | ((uint32_t)ClampI((int)g, 0, 255) << 8) | (uint32_t)ClampI((int)b, 0, 255);
            }
        }
        return bgLuma;
    }

    static double RenderLiquid(std::vector<uint32_t>& src, int w, int h, int radius, int edgeMode, double shoulderR, float dpi) {
        std::vector<uint32_t> blur = src, tmp((size_t)w * h);
        int blurR = std::max(2, (int)std::llround(2.5 * dpi));
        BoxBlurH(blur, tmp, w, h, blurR);
        BoxBlurV(tmp, blur, w, h, blurR);

        double minHalf = std::min(w * 0.5, h * 0.5);
        double band = std::min(11.0 * dpi, minHalf * 0.75);
        double dispPeak = std::min(7.5 * dpi, minHalf * 0.55);

        double lumaSum = 0; int lumaCnt = 0;
        for (int y = 0; y < h; y += 2) {
            for (int x = 0; x < w; x += 2) {
                uint32_t c = blur[(size_t)y * w + x];
                lumaSum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
                lumaCnt++;
            }
        }
        double bgLuma = lumaCnt > 0 ? lumaSum / lumaCnt : 0.35;
        bool isDark = bgLuma < 0.54;
        double sheenPeak = isDark ? 0.16 : 0.24;

        for (int y = 0; y < h; y++) {
            double topRatio = (double)y / h;
            for (int x = 0; x < w; x++) {
                double nx = 0, ny = 0;
                double dist = PanelShapeDistNorm(x + 0.5, y + 0.5, w, h, radius, edgeMode, shoulderR, nx, ny);
                if (dist < -1.0) { src[(size_t)y * w + x] = 0; continue; }

                double r, g, b;
                if (dist < band && dist >= 0) {
                    double t = 1.0 - dist / band, s = t * t * (3.0 - 2.0 * t), disp = s * dispPeak;
                    uint32_t cR = SampleBilinear(blur, w, h, x - nx * disp * 0.88, y - ny * disp * 0.88);
                    uint32_t cG = SampleBilinear(blur, w, h, x - nx * disp * 1.05, y - ny * disp * 1.05);
                    uint32_t cB = SampleBilinear(blur, w, h, x - nx * disp * 1.24, y - ny * disp * 1.24);
                    r = (cR >> 16) & 255; g = (cG >> 8) & 255; b = cB & 255;
                } else {
                    uint32_t c = blur[(size_t)y * w + x];
                    r = (c >> 16) & 255; g = (c >> 8) & 255; b = c & 255;
                }

                double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                r = lum + (r - lum) * 1.26; g = lum + (g - lum) * 1.26; b = lum + (b - lum) * 1.26;

                double coreT = dist >= band ? 1.0 : std::max(0.0, dist / band);
                if (isDark) {
                    double veil = 0.10 + 0.18 * coreT;
                    r = r * (1.0 - veil) + 22.0 * veil; g = g * (1.0 - veil) + 28.0 * veil; b = b * (1.0 - veil) + 40.0 * veil;
                } else {
                    double veil = 0.14 + 0.18 * coreT;
                    r = r * (1.0 - veil) + 236.0 * veil; g = g * (1.0 - veil) + 242.0 * veil; b = b * (1.0 - veil) + 250.0 * veil;
                }

                if (topRatio < 0.42) {
                    double sh = 1.0 - topRatio / 0.42;
                    sh = sh * sh * sheenPeak;
                    r = r * (1.0 - sh) + 255.0 * sh; g = g * (1.0 - sh) + 255.0 * sh; b = b * (1.0 - sh) + 255.0 * sh;
                }
                if (dist < 7.0 * dpi && dist >= 0 && ny > 0.25) {
                    double sh = (1.0 - dist / (7.0 * dpi)) * ny * (isDark ? 0.24 : 0.16);
                    r *= (1.0 - sh); g *= (1.0 - sh); b *= (1.0 - sh);
                }
                double dir = (-nx - ny) * 0.7071;
                if (dist >= 1.6 && dist < 4.2) {
                    double bv = 1.0 - std::fabs(dist - 2.8) / 1.4;
                    if (bv > 0) {
                        double bevel = bv * bv * (dir > 0 ? 0.18 : 0.08);
                        r = r * (1.0 - bevel) + 255.0 * bevel; g = g * (1.0 - bevel) + 255.0 * bevel; b = b * (1.0 - bevel) + 255.0 * bevel;
                    }
                }
                if (dist >= 0 && dist < 1.7) {
                    double edge = 1.0 - dist / 1.7;
                    if (isDark) {
                        double spec = dir > 0 ? (0.48 + 0.50 * dir) : (0.20 + 0.34 * (-dir));
                        double e = edge * edge * spec;
                        r = r * (1.0 - e) + 255.0 * e; g = g * (1.0 - e) + 255.0 * e; b = b * (1.0 - e) + 255.0 * e;
                    } else {
                        if (dir > 0) {
                            double e = edge * edge * (0.55 + 0.40 * dir);
                            r = r * (1.0 - e) + 255.0 * e; g = g * (1.0 - e) + 255.0 * e; b = b * (1.0 - e) + 255.0 * e;
                        } else {
                            double e = edge * edge * (0.22 + 0.20 * (-dir));
                            r = r * (1.0 - e) + 70.0 * e; g = g * (1.0 - e) + 84.0 * e; b = b * (1.0 - e) + 106.0 * e;
                        }
                    }
                }
                int aa = dist < 0 ? (int)(Clamp01(1.0 + dist) * 255) : 255;
                src[(size_t)y * w + x] = Premul(aa, ClampI((int)r, 0, 255), ClampI((int)g, 0, 255), ClampI((int)b, 0, 255));
            }
        }
        return bgLuma;
    }
};

// ---------- Crisp GDI Alpha-Preserving Text Painter ----------
class GdiTextPainter {
    HDC _hdc = nullptr;
    HBITMAP _dib = nullptr, _oldBmp = nullptr;
    uint32_t* _bits = nullptr;
    int _w = 0, _h = 0;

    void DisposeSurface() {
        if (_hdc) {
            SelectObject(_hdc, _oldBmp);
            DeleteObject(_dib);
            DeleteDC(_hdc);
            _hdc = nullptr; _dib = nullptr; _oldBmp = nullptr; _bits = nullptr; _w = _h = 0;
        }
    }

public:
    ~GdiTextPainter() { DisposeSurface(); }
    void ReleaseSurface() { DisposeSurface(); }

    void EnsureSize(int w, int h) {
        w = std::max(1, w); h = std::max(1, h);
        if (_hdc && _w >= w && _h >= h) return;
        DisposeSurface();
        _w = w; _h = h;
        HDC sdc = GetDC(nullptr);
        _hdc = CreateCompatibleDC(sdc);
        ReleaseDC(nullptr, sdc);
        BITMAPINFO bmi{};
        bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
        bmi.bmiHeader.biWidth = _w;
        bmi.bmiHeader.biHeight = -_h;
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        void* p = nullptr;
        _dib = CreateDIBSection(_hdc, &bmi, DIB_RGB_COLORS, &p, nullptr, 0);
        _bits = (uint32_t*)p;
        _oldBmp = (HBITMAP)SelectObject(_hdc, _dib);
        SetBkMode(_hdc, TRANSPARENT);
        SetTextColor(_hdc, 0x00FFFFFF);
    }

    HFONT MakeFont(const wchar_t* face, int pxHeight, int weight) {
        return CreateFontW(-pxHeight, 0, 0, 0, weight, FALSE, FALSE, FALSE, DEFAULT_CHARSET,
            OUT_DEFAULT_PRECIS, CLIP_DEFAULT_PRECIS, ANTIALIASED_QUALITY, DEFAULT_PITCH, face);
    }

    int MeasureWidth(HFONT font, const std::wstring& text) {
        if (text.empty()) return 0;
        EnsureSize(64, 64);
        HGDIOBJ old = SelectObject(_hdc, font);
        SIZE sz{};
        GetTextExtentPoint32W(_hdc, text.c_str(), (int)text.size(), &sz);
        SelectObject(_hdc, old);
        return sz.cx;
    }

    void DrawTextOver(uint32_t* dstBuf, int bw, int bh, const std::wstring& text, HFONT font, RECT rc, Color col, UINT fmt) {
        if (text.empty()) return;
        EnsureSize(bw, bh);
        int x0 = std::max(0, (int)rc.left), y0 = std::max(0, (int)rc.top);
        int x1 = std::min(bw, (int)rc.right), y1 = std::min(bh, (int)rc.bottom);
        if (x1 <= x0 || y1 <= y0) return;

        for (int y = y0; y < y1; y++) {
            std::memset(_bits + (size_t)y * _w + x0, 0, (size_t)(x1 - x0) * 4);
        }

        HGDIOBJ oldF = SelectObject(_hdc, font);
        DrawTextW(_hdc, text.c_str(), (int)text.size(), &rc, fmt | DT_NOPREFIX);
        SelectObject(_hdc, oldF);

        int cr = col.GetR(), cg = col.GetG(), cb = col.GetB(), ca = col.GetA();
        for (int y = y0; y < y1; y++) {
            uint32_t* mRow = _bits + (size_t)y * _w;
            uint32_t* dRow = dstBuf + (size_t)y * bw;
            for (int x = x0; x < x1; x++) {
                int cov = (int)(mRow[x] & 255);
                if (cov == 0) continue;
                int sa = cov * ca / 255;
                if (sa == 0) continue;
                int sr = cr * sa / 255, sg = cg * sa / 255, sb = cb * sa / 255;
                uint32_t bg = dRow[x];
                int da = (int)((bg >> 24) & 255);
                if (da == 0) {
                    dRow[x] = ((uint32_t)sa << 24) | ((uint32_t)sr << 16) | ((uint32_t)sg << 8) | (uint32_t)sb;
                } else {
                    int inv = 255 - sa;
                    int oa = sa + da * inv / 255;
                    int or_ = sr + (int)((bg >> 16) & 255) * inv / 255;
                    int og = sg + (int)((bg >> 8) & 255) * inv / 255;
                    int ob = sb + (int)(bg & 255) * inv / 255;
                    dRow[x] = ((uint32_t)oa << 24) | ((uint32_t)or_ << 16) | ((uint32_t)og << 8) | (uint32_t)ob;
                }
            }
        }
    }
};

// ---------- Shell Link & High-Res Icon Extraction ----------
struct ResolvedApp {
    std::wstring name;
    std::wstring target;
    std::wstring args;
    std::wstring workDir;
    std::wstring iconPath;
    int iconIndex = 0;
};

static std::wstring FileStemName(const std::wstring& path) {
    size_t sl = path.find_last_of(L"\\/");
    std::wstring fn = (sl == std::wstring::npos) ? path : path.substr(sl + 1);
    size_t dot = fn.find_last_of(L'.');
    if (dot != std::wstring::npos && dot > 0) fn = fn.substr(0, dot);
    return fn.empty() ? path : fn;
}

static ResolvedApp ResolveDroppedPath(const std::wstring& path) {
    ResolvedApp out;
    out.name = FileStemName(path);
    out.target = path;

    std::wstring lower = ToLowerW(path);
    if (lower.size() > 4 && lower.substr(lower.size() - 4) == L".lnk") {
        IShellLinkW* psl = nullptr;
        if (SUCCEEDED(CoCreateInstance(CLSID_ShellLink, nullptr, CLSCTX_INPROC_SERVER, IID_IShellLinkW, (void**)&psl)) && psl) {
            IPersistFile* ppf = nullptr;
            if (SUCCEEDED(psl->QueryInterface(IID_IPersistFile, (void**)&ppf)) && ppf) {
                if (SUCCEEDED(ppf->Load(path.c_str(), STGM_READ))) {
                    wchar_t targetBuf[MAX_PATH]{}, argsBuf[1024]{}, dirBuf[MAX_PATH]{}, iconBuf[MAX_PATH]{};
                    int iconIdx = 0;
                    WIN32_FIND_DATAW wfd{};
                    if (SUCCEEDED(psl->GetPath(targetBuf, MAX_PATH, &wfd, SLGP_RAWPATH)) && targetBuf[0]) out.target = targetBuf;
                    if (SUCCEEDED(psl->GetArguments(argsBuf, 1024)) && argsBuf[0]) out.args = argsBuf;
                    if (SUCCEEDED(psl->GetWorkingDirectory(dirBuf, MAX_PATH)) && dirBuf[0]) out.workDir = dirBuf;
                    if (SUCCEEDED(psl->GetIconLocation(iconBuf, MAX_PATH, &iconIdx)) && iconBuf[0]) {
                        out.iconPath = iconBuf;
                        out.iconIndex = iconIdx;
                    }
                }
                ppf->Release();
            }
            psl->Release();
        }
    }
    return out;
}

static HICON ExtractHighResIcon(const std::wstring& path, const std::wstring& iconPath, int iconIndex) {
    if (!iconPath.empty()) {
        wchar_t exp[MAX_PATH]{};
        ExpandEnvironmentStringsW(iconPath.c_str(), exp, MAX_PATH);
        HICON hLarge = nullptr;
        if (ExtractIconExW(exp, iconIndex, &hLarge, nullptr, 1) > 0 && hLarge) return hLarge;
    }

    SHFILEINFOW sfi{};
    if (SHGetFileInfoW(path.c_str(), 0, &sfi, sizeof(sfi), SHGFI_SYSICONINDEX)) {
        IImageList* pImgList = nullptr;
        static const IID IID_IImageList_Local = { 0x46EB5926, 0x582E, 0x4017, { 0x9F, 0xDF, 0xE8, 0x99, 0x8D, 0xAA, 0x09, 0x50 } };
        if (SUCCEEDED(SHGetImageList(SHIL_EXTRALARGE, IID_IImageList_Local, (void**)&pImgList)) && pImgList) {
            HICON hIcon = nullptr;
            HRESULT hr = pImgList->GetIcon(sfi.iIcon, ILD_TRANSPARENT, &hIcon);
            pImgList->Release();
            if (SUCCEEDED(hr) && hIcon) return hIcon;
        }
    }

    SHFILEINFOW sfi2{};
    if (SHGetFileInfoW(path.c_str(), 0, &sfi2, sizeof(sfi2), SHGFI_ICON | SHGFI_LARGEICON) && sfi2.hIcon) return sfi2.hIcon;
    return LoadIconW(nullptr, IDI_APPLICATION);
}

static std::vector<uint32_t> IconToPixels(HICON hIcon, int size) {
    std::vector<uint32_t> pixels((size_t)size * size, 0);
    if (!hIcon) return pixels;

    HDC sdc = GetDC(nullptr);
    HDC dc = CreateCompatibleDC(sdc);
    ReleaseDC(nullptr, sdc);

    BITMAPINFO bmi{};
    bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
    bmi.bmiHeader.biWidth = size;
    bmi.bmiHeader.biHeight = -size;
    bmi.bmiHeader.biPlanes = 1;
    bmi.bmiHeader.biBitCount = 32;
    void* bits = nullptr;
    HBITMAP dib = CreateDIBSection(dc, &bmi, DIB_RGB_COLORS, &bits, nullptr, 0);
    HGDIOBJ old = SelectObject(dc, dib);

    std::memset(bits, 0, (size_t)size * size * 4);
    DrawIconEx(dc, 0, 0, hIcon, size, size, 0, nullptr, DI_NORMAL);

    bool hasAlpha = false;
    uint32_t* p = (uint32_t*)bits;
    for (int i = 0; i < size * size; i++) {
        if ((p[i] >> 24) != 0) { hasAlpha = true; break; }
    }

    if (hasAlpha) {
        for (int i = 0; i < size * size; i++) {
            uint32_t c = p[i];
            int a = (c >> 24) & 255, r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
            if (r > a || g > a || b > a) pixels[i] = Premul(a, r, g, b);
            else pixels[i] = c;
        }
    } else {
        std::vector<uint32_t> onBlack(p, p + (size_t)size * size);
        std::memset(bits, 0xFF, (size_t)size * size * 4);
        DrawIconEx(dc, 0, 0, hIcon, size, size, 0, nullptr, DI_NORMAL);
        for (int i = 0; i < size * size; i++) {
            uint32_t cb = onBlack[i] & 0x00FFFFFFu, cw = p[i] & 0x00FFFFFFu;
            pixels[i] = (cb == 0 && cw == 0x00FFFFFFu) ? 0u : (0xFF000000u | cb);
        }
    }

    SelectObject(dc, old);
    DeleteObject(dib);
    DeleteDC(dc);
    return pixels;
}

// ---------- Data Structures & Persistence ----------
enum class DockEdge { None = 0, Bottom = 1, Left = 2, Right = 3, Top = 4 };

struct DockSettings {
    DockEdge edge = DockEdge::Top;
    bool horizontal = true;            // Automatically adapted from position
    double offsetRatio = 0.5;          // Used when docked to an edge
    int freeX = INT_MIN;               // Used when free-floating (edge == None)
    int freeY = INT_MIN;
    std::wstring style = L"liquid";    // "liquid" | "frosted"
    bool autoHide = true;
    int hoverDelayMs = 500;            // 0.5s hover to wake
    bool autostart = false;

    void Load(const std::wstring& path) {
        std::string raw = ReadFileUtf8(path);
        if (raw.empty()) return;
        JsonParser p(raw);
        if (!p.Match('{')) return;
        while (p.pos < raw.size() && !p.Match('}')) {
            std::string k = p.ParseStringRaw();
            p.Match(':');
            if (k == "edge") {
                std::string v = p.ParseStringRaw();
                if (v == "none") edge = DockEdge::None;
                else if (v == "left") edge = DockEdge::Left;
                else if (v == "right") edge = DockEdge::Right;
                else if (v == "top") edge = DockEdge::Top;
                else edge = DockEdge::Bottom;
            } else if (k == "horizontal") horizontal = p.ParseBool(true);
            else if (k == "offset_ratio") offsetRatio = ClampD(p.ParseNumber(0.5), 0.0, 1.0);
            else if (k == "free_x") freeX = (int)std::llround(p.ParseNumber(INT_MIN));
            else if (k == "free_y") freeY = (int)std::llround(p.ParseNumber(INT_MIN));
            else if (k == "style") { std::string v = p.ParseStringRaw(); style = (v == "frosted") ? L"frosted" : L"liquid"; }
            else if (k == "auto_hide") autoHide = p.ParseBool(true);
            else if (k == "hover_delay_ms") hoverDelayMs = ClampI((int)std::llround(p.ParseNumber(500)), 150, 5000);
            else if (k == "autostart") autostart = p.ParseBool(false);
            else p.SkipValue();
            p.Match(',');
        }
    }

    static const char* EdgeName(DockEdge e) {
        switch (e) {
            case DockEdge::None: return "none";
            case DockEdge::Left: return "left";
            case DockEdge::Right: return "right";
            case DockEdge::Top: return "top";
            default: return "bottom";
        }
    }

    void Save(const std::wstring& path) const {
        std::ostringstream os;
        os << "{\"edge\":\"" << EdgeName(edge)
           << "\",\"horizontal\":" << (horizontal ? "true" : "false")
           << ",\"offset_ratio\":" << offsetRatio
           << ",\"free_x\":" << freeX
           << ",\"free_y\":" << freeY
           << ",\"style\":\"" << (style == L"frosted" ? "frosted" : "liquid")
           << "\",\"auto_hide\":" << (autoHide ? "true" : "false")
           << ",\"hover_delay_ms\":" << hoverDelayMs
           << ",\"autostart\":" << (autostart ? "true" : "false") << "}";
        WriteFileUtf8(path, os.str());
    }
};

struct DockItem {
    std::wstring name;
    std::wstring target;
    std::wstring args;
    std::wstring workDir;
    std::wstring iconPath;
    int iconIndex = 0;
    bool sepAfter = false;             // User-toggled divider line after this app

    std::vector<uint32_t> iconPixels; // Compact 36x36 premultiplied BGRA (~5KB per app!)
    int iconPxSize = 0;
    double hoverScale = 0.0;
    double bounce = 0.0;
};

struct DockItemsStore {
    std::vector<DockItem> items;

    void Load(const std::wstring& path) {
        items.clear();
        std::string raw = ReadFileUtf8(path);
        if (raw.empty()) return;
        JsonParser p(raw);
        if (!p.Match('{')) return;
        while (p.pos < raw.size() && !p.Match('}')) {
            std::string k = p.ParseStringRaw();
            p.Match(':');
            if (k == "items" && p.Match('[')) {
                while (p.pos < raw.size() && !p.Match(']')) {
                    if (p.Match('{')) {
                        DockItem it;
                        while (p.pos < raw.size() && !p.Match('}')) {
                            std::string ik = p.ParseStringRaw();
                            p.Match(':');
                            if (ik == "name") it.name = TrimW(Utf8ToWide(p.ParseStringRaw()));
                            else if (ik == "target") it.target = TrimW(Utf8ToWide(p.ParseStringRaw()));
                            else if (ik == "args") it.args = Utf8ToWide(p.ParseStringRaw());
                            else if (ik == "work_dir") it.workDir = Utf8ToWide(p.ParseStringRaw());
                            else if (ik == "icon_path") it.iconPath = Utf8ToWide(p.ParseStringRaw());
                            else if (ik == "icon_index") it.iconIndex = (int)std::llround(p.ParseNumber(0));
                            else if (ik == "sep") it.sepAfter = p.ParseBool(false);
                            else p.SkipValue();
                            p.Match(',');
                        }
                        if (!it.target.empty()) {
                            if (it.name.empty()) it.name = FileStemName(it.target);
                            items.push_back(std::move(it));
                        }
                    } else p.SkipValue();
                    p.Match(',');
                }
            } else p.SkipValue();
            p.Match(',');
        }
    }

    void Save(const std::wstring& path) const {
        std::ostringstream os;
        os << "{\"items\":[";
        for (size_t i = 0; i < items.size(); i++) {
            if (i > 0) os << ",";
            os << "{\"name\":\"" << JsonEscape(items[i].name)
               << "\",\"target\":\"" << JsonEscape(items[i].target)
               << "\",\"args\":\"" << JsonEscape(items[i].args)
               << "\",\"work_dir\":\"" << JsonEscape(items[i].workDir)
               << "\",\"icon_path\":\"" << JsonEscape(items[i].iconPath)
               << "\",\"icon_index\":" << items[i].iconIndex
               << ",\"sep\":" << (items[i].sepAfter ? "true" : "false") << "}";
        }
        os << "]}";
        WriteFileUtf8(path, os.str());
    }
};

// ---------- Lightweight Native Rename Prompt Dialog ----------
struct RenameDialogState {
    std::wstring result;
    bool accepted = false;
    HWND edit = nullptr;
};

static LRESULT CALLBACK RenameDlgProc(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp) {
    auto* st = (RenameDialogState*)GetWindowLongPtrW(hwnd, GWLP_USERDATA);
    switch (msg) {
        case WM_CREATE: {
            auto* cs = (CREATESTRUCTW*)lp;
            st = (RenameDialogState*)cs->lpCreateParams;
            SetWindowLongPtrW(hwnd, GWLP_USERDATA, (LONG_PTR)st);
            HFONT f = (HFONT)GetStockObject(DEFAULT_GUI_FONT);
            HWND lbl = CreateWindowW(L"STATIC", L"输入显示名称：", WS_CHILD | WS_VISIBLE, 16, 14, 260, 20, hwnd, nullptr, nullptr, nullptr);
            st->edit = CreateWindowExW(WS_EX_CLIENTEDGE, L"EDIT", st->result.c_str(), WS_CHILD | WS_VISIBLE | ES_AUTOHSCROLL, 16, 38, 268, 26, hwnd, (HMENU)101, nullptr, nullptr);
            HWND ok = CreateWindowW(L"BUTTON", L"确定", WS_CHILD | WS_VISIBLE | BS_DEFPUSHBUTTON, 128, 76, 74, 28, hwnd, (HMENU)IDOK, nullptr, nullptr);
            HWND cancel = CreateWindowW(L"BUTTON", L"取消", WS_CHILD | WS_VISIBLE, 210, 76, 74, 28, hwnd, (HMENU)IDCANCEL, nullptr, nullptr);
            SendMessageW(lbl, WM_SETFONT, (WPARAM)f, TRUE);
            SendMessageW(st->edit, WM_SETFONT, (WPARAM)f, TRUE);
            SendMessageW(ok, WM_SETFONT, (WPARAM)f, TRUE);
            SendMessageW(cancel, WM_SETFONT, (WPARAM)f, TRUE);
            SetFocus(st->edit);
            SendMessageW(st->edit, EM_SETSEL, 0, -1);
            return 0;
        }
        case WM_COMMAND:
            if (LOWORD(wp) == IDOK && st) {
                wchar_t buf[256]{};
                GetWindowTextW(st->edit, buf, 256);
                std::wstring t = TrimW(buf);
                if (!t.empty()) { st->result = t; st->accepted = true; }
                DestroyWindow(hwnd);
                return 0;
            }
            if (LOWORD(wp) == IDCANCEL) { DestroyWindow(hwnd); return 0; }
            break;
        case WM_CLOSE:
            DestroyWindow(hwnd);
            return 0;
    }
    return DefWindowProcW(hwnd, msg, wp, lp);
}

static bool ShowRenameDialog(HWND owner, HINSTANCE hInst, std::wstring& name) {
    static bool registered = false;
    if (!registered) {
        WNDCLASSEXW wc{};
        wc.cbSize = sizeof(wc);
        wc.lpfnWndProc = RenameDlgProc;
        wc.hInstance = hInst;
        wc.hCursor = LoadCursorW(nullptr, IDC_ARROW);
        wc.hbrBackground = (HBRUSH)(COLOR_BTNFACE + 1);
        wc.lpszClassName = L"LiquidGlassDockRenameDlg";
        RegisterClassExW(&wc);
        registered = true;
    }
    RenameDialogState st;
    st.result = name;
    int w = 316, h = 152;
    int sx = GetSystemMetrics(SM_CXSCREEN), sy = GetSystemMetrics(SM_CYSCREEN);
    HWND dlg = CreateWindowExW(WS_EX_TOPMOST | WS_EX_DLGMODALFRAME, L"LiquidGlassDockRenameDlg", L"重命名应用",
        WS_POPUP | WS_CAPTION | WS_SYSMENU, (sx - w) / 2, (sy - h) / 2, w, h, owner, nullptr, hInst, &st);
    ShowWindow(dlg, SW_SHOW);
    UpdateWindow(dlg);
    MSG msg;
    while (IsWindow(dlg) && GetMessageW(&msg, nullptr, 0, 0) > 0) {
        if (msg.message == WM_KEYDOWN && msg.wParam == VK_RETURN) { SendMessageW(dlg, WM_COMMAND, IDOK, 0); continue; }
        if (msg.message == WM_KEYDOWN && msg.wParam == VK_ESCAPE) { SendMessageW(dlg, WM_COMMAND, IDCANCEL, 0); continue; }
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }
    if (st.accepted) { name = st.result; return true; }
    return false;
}

class LiquidGlassDockApp;

// ---------- OLE IDropTarget for Magnetic Drag-In Snap ----------
class DockDropTarget : public IDropTarget {
    LONG _ref = 1;
    LiquidGlassDockApp* _app = nullptr;
    bool _hasFiles = false;

    static bool HasHDrop(IDataObject* pDataObj) {
        if (!pDataObj) return false;
        FORMATETC fmt{ CF_HDROP, nullptr, DVASPECT_CONTENT, -1, TYMED_HGLOBAL };
        return pDataObj->QueryGetData(&fmt) == S_OK;
    }

public:
    explicit DockDropTarget(LiquidGlassDockApp* app) : _app(app) {}

    HRESULT STDMETHODCALLTYPE QueryInterface(REFIID riid, void** ppv) override {
        if (!ppv) return E_POINTER;
        if (riid == IID_IUnknown || riid == IID_IDropTarget) {
            *ppv = static_cast<IDropTarget*>(this);
            AddRef();
            return S_OK;
        }
        *ppv = nullptr;
        return E_NOINTERFACE;
    }
    ULONG STDMETHODCALLTYPE AddRef() override { return (ULONG)InterlockedIncrement(&_ref); }
    ULONG STDMETHODCALLTYPE Release() override {
        ULONG r = (ULONG)InterlockedDecrement(&_ref);
        if (r == 0) delete this;
        return r;
    }

    HRESULT STDMETHODCALLTYPE DragEnter(IDataObject* pDataObj, DWORD, POINTL pt, DWORD* pdwEffect) override;
    HRESULT STDMETHODCALLTYPE DragOver(DWORD, POINTL pt, DWORD* pdwEffect) override;
    HRESULT STDMETHODCALLTYPE DragLeave() override;
    HRESULT STDMETHODCALLTYPE Drop(IDataObject* pDataObj, DWORD, POINTL pt, DWORD* pdwEffect) override;
};

// ---------- Main Slim Adaptive Liquid Glass Dock ----------
class LiquidGlassDockApp {
    static constexpr const wchar_t* WndClassName = L"LiquidGlassDockSlim_v2";
    static constexpr const wchar_t* AutostartKey = L"Software\\Microsoft\\Windows\\CurrentVersion\\Run";
    static constexpr const wchar_t* AutostartName = L"LiquidGlassDock";
    static constexpr UINT WM_TRAY = WM_APP + 1;
    static constexpr UINT_PTR TID_POLL = 1;     // 65ms lightweight cursor & magnetic edge monitor
    static constexpr UINT_PTR TID_ANIM = 2;     // 60fps animation timer (killed when idle)
    static constexpr UINT_PTR TID_BACKDROP = 3; // 450ms adaptive screen backdrop sync (only when expanded)
    static constexpr UINT_PTR TID_TRIM = 4;     // Aggressive memory trim timer

    enum class DockState { Hidden, Expanding, Expanded, Collapsing };

    HINSTANCE _hInst = nullptr;
    std::wstring _dir, _exePath, _itemsPath, _settingsPath;
    DockSettings _cfg;
    DockItemsStore _store;
    ScreenBackdropGlass _glass;
    GdiTextPainter _painter;

    HWND _hwnd = nullptr;
    DockDropTarget* _dropTarget = nullptr;
    HICON _trayIcon = nullptr;
    bool _trayAdded = false;

    HCURSOR _curArrow = nullptr, _curHand = nullptr, _curMove = nullptr;
    HFONT _fontTip = nullptr, _fontHint = nullptr;

    float _dpi = 1.0f;
    int _screenW = 1920, _screenH = 1080;
    bool _isDark = true;
    double _avgLuma = 0.30;
    double _pillBgLuma = 0.30;
    ULONGLONG _lastPillSampleTick = 0;

    DockState _state = DockState::Hidden;
    double _expandT = 0.0;
    ULONGLONG _hoverEdgeStartTick = 0;
    double _hoverChargeT = 0.0;
    ULONGLONG _leaveDockTick = 0;
    bool _animRunning = false;

    // Magnetic external file drag-in state
    bool _extDragOver = false;
    int _dropInsertIdx = -1;
    double _extDragGlow = 0.0;

    // Geometry (physical screen pixels) + smooth X-Y axis morphing state
    int _panelX = 0, _panelY = 0, _panelW = 240, _panelH = 28;
    int _winX = 0, _winY = 0, _winW = 280, _winH = 80;
    int _panelOffX = 20, _panelOffY = 30;
    double _orientBlend = 1.0; // 1.0 = horizontal, 0.0 = vertical
    double _morphW = 240.0, _morphH = 28.0;
    bool _morphInit = false;

    // Single glass cache + single DIBSection
    std::vector<uint32_t> _glassBuf;
    int _glassW = 0, _glassH = 0;
    HDC _frameDc = nullptr;
    HBITMAP _frameDib = nullptr, _frameOld = nullptr;
    uint32_t* _frameBits = nullptr;
    int _frameW = 0, _frameH = 0;
    ULONGLONG _lastGlassTick = 0;

    // Interaction state
    int _hoverIdx = -1; // >=0 app, -2 empty add slot, -3 grip/blank drag area
    double _anyHoverT = 0.0; // 0..1 smooth focus-dimming factor when any icon is hovered
    bool _draggingDock = false;
    bool _draggingIcon = false;
    bool _pendingIconDrag = false;
    int _dragIconIdx = -1;
    int _dragStartMouseX = 0, _dragStartMouseY = 0;
    int _dragStartPanelX = 0, _dragStartPanelY = 0;
    int _dragMouseWinX = 0, _dragMouseWinY = 0;
    bool _menuOpen = false;
    bool _dialogOpen = false;
    bool _mouseTracking = false;

    int S(double v) const { return (int)std::llround(v * _dpi); }
    bool IsHorizontal() const { return _cfg.horizontal; }

    // Slim strip dimensions: thickness <= 1 line of text (28px @ 100% DPI)!
    int BarThick() const { return S(28); }
    int IconDrawSize() const { return S(18); }
    int SlotPitch() const { return S(28); }
    int SepWidth() const { return S(10); }
    int GripSize() const { return S(14); }
    int ShoulderR() const { return (_cfg.edge == DockEdge::None) ? 0 : S(13); }
    int PanelPadEdge() const { return S(8) + ShoulderR(); }
    int EdgeMargin() const { return (_cfg.edge == DockEdge::None) ? S(6) : 0; } // Flush with screen edge for curved shoulders!
    int Radius() const { return (_cfg.edge == DockEdge::None) ? (BarThick() / 2) : S(13); }

    // Collapsed Dynamic Island micro-capsule (~56x7px @ 100% DPI)
    int PillLen() const { return S(56); }
    int PillThick() const { return S(7); }
    int PillWinLong() const { return S(84); }
    int PillWinShort() const { return S(20); }

    void DisposeFrame() {
        if (_frameDc) {
            SelectObject(_frameDc, _frameOld);
            DeleteObject(_frameDib);
            DeleteDC(_frameDc);
            _frameDc = nullptr; _frameDib = nullptr; _frameOld = nullptr; _frameBits = nullptr;
            _frameW = _frameH = 0;
        }
    }

    void EnsureFrameSize(int w, int h) {
        w = std::max(1, w); h = std::max(1, h);
        if (_frameDc && _frameW == w && _frameH == h) return;
        DisposeFrame();
        _frameW = w; _frameH = h;
        HDC sdc = GetDC(nullptr);
        _frameDc = CreateCompatibleDC(sdc);
        ReleaseDC(nullptr, sdc);
        BITMAPINFO bmi{};
        bmi.bmiHeader.biSize = sizeof(BITMAPINFOHEADER);
        bmi.bmiHeader.biWidth = w;
        bmi.bmiHeader.biHeight = -h;
        bmi.bmiHeader.biPlanes = 1;
        bmi.bmiHeader.biBitCount = 32;
        void* p = nullptr;
        _frameDib = CreateDIBSection(_frameDc, &bmi, DIB_RGB_COLORS, &p, nullptr, 0);
        _frameBits = (uint32_t*)p;
        _frameOld = (HBITMAP)SelectObject(_frameDc, _frameDib);
    }

    void TrimMemorySoon(UINT delayMs = 900) {
        if (_hwnd) SetTimer(_hwnd, TID_TRIM, delayMs, nullptr);
    }

    void PerformMemoryTrim() {
        if (_draggingDock) return;
        if (_state == DockState::Hidden) {
            std::vector<uint32_t>().swap(_glassBuf);
            _glassW = _glassH = 0;
            _painter.ReleaseSurface();
        }
        SetProcessWorkingSetSize(GetCurrentProcess(), (SIZE_T)-1, (SIZE_T)-1);
    }

    void EnsureAnimTimer() {
        if (!_animRunning && _hwnd) {
            SetTimer(_hwnd, TID_ANIM, 16, nullptr);
            _animRunning = true;
        }
    }

    void StopAnimTimer() {
        if (_animRunning && _hwnd) {
            KillTimer(_hwnd, TID_ANIM);
            _animRunning = false;
        }
    }

    void LoadItemIcon(DockItem& it) {
        int texSz = std::max(32, S(36));
        HICON hIcon = ExtractHighResIcon(it.target, it.iconPath, it.iconIndex);
        it.iconPixels = IconToPixels(hIcon, texSz);
        it.iconPxSize = texSz;
        if (hIcon) DestroyIcon(hIcon);
    }

    int CountSeparators() const {
        int n = 0;
        for (int i = 0; i + 1 < (int)_store.items.size(); i++) {
            if (_store.items[i].sepAfter) n++;
        }
        return n;
    }

    int GetSlotOffsetAlongAxis(int slotIdx) const {
        int pos = PanelPadEdge() + GripSize() + S(4);
        int pitch = SlotPitch();
        int sepW = SepWidth();
        int itemCount = (int)_store.items.size();
        for (int s = 0; s < slotIdx; s++) {
            pos += pitch;
            // Map visual slot s back to item index to check separator
            int itIdx = s;
            if (_extDragOver && _dropInsertIdx >= 0) {
                if (s == _dropInsertIdx) continue;
                if (s > _dropInsertIdx) itIdx = s - 1;
            }
            if (itIdx >= 0 && itIdx + 1 < itemCount && _store.items[itIdx].sepAfter) {
                pos += sepW;
            }
        }
        return pos + pitch / 2;
    }

    void GetTargetPanelSize(int& outW, int& outH) const {
        int count = (int)_store.items.size() + (_extDragOver ? 1 : 0);
        int itemsSpan = (count > 0) ? (count * SlotPitch() + CountSeparators() * SepWidth()) : S(190);
        int thick = BarThick();
        int minLen = S(228);
        int length = std::max(minLen, PanelPadEdge() * 2 + GripSize() + S(4) + itemsSpan);
        if (IsHorizontal()) {
            outW = std::min(_screenW - S(32), length);
            outH = thick;
        } else {
            outW = thick;
            outH = std::min(_screenH - S(32), length);
        }
    }

    void ComputeExpandedLayout() {
        int targetW = 0, targetH = 0;
        GetTargetPanelSize(targetW, targetH);
        if (!_morphInit) {
            _morphW = targetW;
            _morphH = targetH;
            _orientBlend = _cfg.horizontal ? 1.0 : 0.0;
            _morphInit = true;
        }
        _panelW = std::max(BarThick(), (int)std::llround(_morphW));
        _panelH = std::max(BarThick(), (int)std::llround(_morphH));

        // Padding for shadow + floating tooltip (zero padding on flush docked edge so shoulders touch screen edge)
        int padL = S(18), padR = S(18), padT = S(18), padB = S(18);
        int tipV = S(34), tipH = S(124);

        if (IsHorizontal()) {
            if (_cfg.edge == DockEdge::Top) { padT = 0; padB = tipV; }
            else if (_cfg.edge == DockEdge::Bottom) { padT = tipV; padB = 0; }
            else { padT = tipV; padB = S(12); }
        } else {
            if (_cfg.edge == DockEdge::Right) { padL = tipH; padR = 0; }
            else if (_cfg.edge == DockEdge::Left) { padL = 0; padR = tipH; }
            else { padR = tipH; padL = S(12); }
        }

        _panelOffX = padL;
        _panelOffY = padT;
        _winW = _panelW + padL + padR;
        _winH = _panelH + padT + padB;

        if (!_draggingDock) {
            if (_cfg.edge == DockEdge::Bottom) {
                int avail = std::max(0, _screenW - _panelW - S(24));
                _panelX = S(12) + (int)std::llround(avail * _cfg.offsetRatio);
                _panelY = _screenH - _panelH - EdgeMargin();
            } else if (_cfg.edge == DockEdge::Top) {
                int avail = std::max(0, _screenW - _panelW - S(24));
                _panelX = S(12) + (int)std::llround(avail * _cfg.offsetRatio);
                _panelY = EdgeMargin();
            } else if (_cfg.edge == DockEdge::Left) {
                int avail = std::max(0, _screenH - _panelH - S(24));
                _panelX = EdgeMargin();
                _panelY = S(12) + (int)std::llround(avail * _cfg.offsetRatio);
            } else if (_cfg.edge == DockEdge::Right) {
                int avail = std::max(0, _screenH - _panelH - S(24));
                _panelX = _screenW - _panelW - EdgeMargin();
                _panelY = S(12) + (int)std::llround(avail * _cfg.offsetRatio);
            } else {
                if (_cfg.freeX == INT_MIN || _cfg.freeY == INT_MIN) {
                    _cfg.freeX = (_screenW - _panelW) / 2;
                    _cfg.freeY = _screenH - _panelH - S(48);
                }
                _panelX = ClampI(_cfg.freeX, S(6), _screenW - _panelW - S(6));
                _panelY = ClampI(_cfg.freeY, S(6), _screenH - _panelH - S(6));
            }
        }
        _winX = _panelX - _panelOffX;
        _winY = _panelY - _panelOffY;
    }

    RECT GetTriggerZoneScreen(int extraMargin = 0) const {
        int sense = S(9) + extraMargin;
        int span = PillLen() + S(28) + extraMargin * 2;
        RECT r{};
        if (_cfg.edge == DockEdge::Bottom) {
            int cx = _panelX + _panelW / 2;
            cx = ClampI(cx, span / 2, _screenW - span / 2);
            r = { cx - span / 2, _screenH - sense, cx + span / 2, _screenH };
        } else if (_cfg.edge == DockEdge::Top) {
            int cx = _panelX + _panelW / 2;
            cx = ClampI(cx, span / 2, _screenW - span / 2);
            r = { cx - span / 2, 0, cx + span / 2, sense };
        } else if (_cfg.edge == DockEdge::Left) {
            int cy = _panelY + _panelH / 2;
            cy = ClampI(cy, span / 2, _screenH - span / 2);
            r = { 0, cy - span / 2, sense, cy + span / 2 };
        } else if (_cfg.edge == DockEdge::Right) {
            int cy = _panelY + _panelH / 2;
            cy = ClampI(cy, span / 2, _screenH - span / 2);
            r = { _screenW - sense, cy - span / 2, _screenW, cy + span / 2 };
        } else {
            // Free-floating pill centered at free position
            int cx = _panelX + _panelW / 2;
            int cy = _panelY + _panelH / 2;
            if (IsHorizontal()) {
                r = { cx - span / 2, cy - sense, cx + span / 2, cy + sense };
            } else {
                r = { cx - sense, cy - span / 2, cx + sense, cy + span / 2 };
            }
        }
        return r;
    }

    void GetPillWindowRect(int& x, int& y, int& w, int& h) const {
        RECT tz = GetTriggerZoneScreen(0);
        if (IsHorizontal()) {
            w = PillWinLong();
            h = PillWinShort();
            x = ClampI((tz.left + tz.right) / 2 - w / 2, 0, _screenW - w);
            if (_cfg.edge == DockEdge::Bottom) y = _screenH - h;
            else if (_cfg.edge == DockEdge::Top) y = 0;
            else y = ClampI((tz.top + tz.bottom) / 2 - h / 2, 0, _screenH - h);
        } else {
            w = PillWinShort();
            h = PillWinLong();
            y = ClampI((tz.top + tz.bottom) / 2 - h / 2, 0, _screenH - h);
            if (_cfg.edge == DockEdge::Left) x = 0;
            else if (_cfg.edge == DockEdge::Right) x = _screenW - w;
            else x = ClampI((tz.left + tz.right) / 2 - w / 2, 0, _screenW - w);
        }
    }

    int GetVisualSlotIndex(int itemIdx) const {
        if (_extDragOver && _dropInsertIdx >= 0 && itemIdx >= _dropInsertIdx) return itemIdx + 1;
        return itemIdx;
    }

    RECT GetSlotRectInWin(int slotIdx) const {
        int ico = IconDrawSize();
        int along = GetSlotOffsetAlongAxis(slotIdx);
        // Smoothly interpolate icon slot coordinates between vertical (0.0) and horizontal (1.0)
        double b = Clamp01(_orientBlend);
        double hx = _panelOffX + std::min((double)_panelW - ico * 0.6, (double)along);
        double hy = _panelOffY + _panelH * 0.5;
        double vx = _panelOffX + _panelW * 0.5;
        double vy = _panelOffY + std::min((double)_panelH - ico * 0.6, (double)along);
        int cx = (int)std::llround(vx + (hx - vx) * b);
        int cy = (int)std::llround(vy + (hy - vy) * b);
        return { cx - ico / 2, cy - ico / 2, cx + ico / 2, cy + ico / 2 };
    }

    RECT GetItemRectInWin(int idx) const {
        return GetSlotRectInWin(GetVisualSlotIndex(idx));
    }

    RECT GetGripRectInWin() const {
        int sr = ShoulderR();
        if (IsHorizontal()) {
            return { _panelOffX + sr + S(4), _panelOffY + S(2), _panelOffX + PanelPadEdge() + GripSize(), _panelOffY + _panelH - S(2) };
        } else {
            return { _panelOffX + S(2), _panelOffY + sr + S(4), _panelOffX + _panelW - S(2), _panelOffY + PanelPadEdge() + GripSize() };
        }
    }

    int HitTestWin(int wx, int wy) const {
        if (wx < _panelOffX || wx >= _panelOffX + _panelW || wy < _panelOffY || wy >= _panelOffY + _panelH)
            return -1;
        RECT grip = GetGripRectInWin();
        if (wx >= grip.left && wx < grip.right && wy >= grip.top && wy < grip.bottom) return -3;
        if (_store.items.empty()) return -2;
        for (int i = 0; i < (int)_store.items.size(); i++) {
            RECT r = GetItemRectInWin(i);
            int pad = S(1);
            if (wx >= r.left - pad && wx < r.right + pad && wy >= r.top - pad && wy < r.bottom + pad)
                return i;
        }
        return -3;
    }

    // Returns index i if (wx, wy) is in the gap between item i and item i+1, else -1
    int HitTestGapBetweenItems(int wx, int wy) const {
        if (_store.items.size() < 2) return -1;
        if (wx < _panelOffX || wx >= _panelOffX + _panelW || wy < _panelOffY || wy >= _panelOffY + _panelH)
            return -1;
        for (int i = 0; i + 1 < (int)_store.items.size(); i++) {
            RECT r1 = GetItemRectInWin(i);
            RECT r2 = GetItemRectInWin(i + 1);
            if (IsHorizontal()) {
                int midX = (int)(r1.right + r2.left) / 2;
                int halfSpan = std::max<int>(S(6), (int)(r2.left - r1.right) / 2 + S(3));
                if (wx >= midX - halfSpan && wx <= midX + halfSpan) return i;
            } else {
                int midY = (int)(r1.bottom + r2.top) / 2;
                int halfSpan = std::max<int>(S(6), (int)(r2.top - r1.bottom) / 2 + S(3));
                if (wy >= midY - halfSpan && wy <= midY + halfSpan) return i;
            }
        }
        return -1;
    }

    int ComputeDropInsertIndex(int screenX, int screenY) const {
        int wx = screenX - _winX;
        int wy = screenY - _winY;
        int start = PanelPadEdge() + GripSize() + S(4);
        int pitch = std::max(1, SlotPitch());
        int rel = IsHorizontal() ? (wx - (_panelOffX + start)) : (wy - (_panelOffY + start));
        int idx = (rel + pitch / 2) / pitch;
        return ClampI(idx, 0, (int)_store.items.size());
    }

    bool RebuildGlassSurface(bool forceRender = true) {
        _lastGlassTick = GetTickCount64();
        ComputeExpandedLayout();
        if (_glassW != _winW || _glassH != _winH) {
            _glassW = _winW;
            _glassH = _winH;
            _glassBuf.assign((size_t)_glassW * _glassH, 0);
            forceRender = true;
        }
        bool frosted = (_cfg.style == L"frosted");
        bool changed = _glass.RenderPanel(_glassBuf.data(), _glassW, _glassH, _panelOffX, _panelOffY,
            _panelW, _panelH, _panelX, _panelY, Radius(), (int)_cfg.edge, (double)ShoulderR(),
            frosted, _dpi, _avgLuma, forceRender);
        if (changed) _isDark = (_avgLuma < 0.54);
        return changed;
    }

    // colorMix: 0.0 = cohesive monochrome liquid glass, 1.0 = vibrant original color (Style 2)
    void BlitIconScaled(const std::vector<uint32_t>& src, int sw, int dstX, int dstY, int dw, int dh, double alphaMul = 1.0, double colorMix = 1.0) {
        if (src.empty() || sw <= 0 || dw <= 0 || dh <= 0) return;
        int x0 = std::max(0, dstX), y0 = std::max(0, dstY);
        int x1 = std::min(_frameW, dstX + dw), y1 = std::min(_frameH, dstY + dh);
        double scaleX = (double)sw / dw, scaleY = (double)sw / dh;
        double hw = dw * 0.5, hh = dh * 0.5;
        double cr = std::min(dw, dh) * 0.26; // macOS-style rounded square corner radius
        double cxF = dstX + hw, cyF = dstY + hh;
        double cm = Clamp01(colorMix);

        for (int y = y0; y < y1; y++) {
            double fy = (y - dstY + 0.5) * scaleY - 0.5;
            int sy0 = ClampI((int)std::floor(fy), 0, sw - 1), sy1 = ClampI(sy0 + 1, 0, sw - 1);
            double wy = Clamp01(fy - std::floor(fy));
            double dyC = (y + 0.5) - cyF;
            uint32_t* dRow = _frameBits + (size_t)y * _frameW;

            for (int x = x0; x < x1; x++) {
                double dxC = (x + 0.5) - cxF;
                double cDist = RoundedRectDist(dxC, dyC, hw, hh, cr);
                if (cDist <= -0.5) continue;
                double cMask = (cDist >= 0.5) ? 1.0 : Clamp01(cDist + 0.5);

                double fx = (x - dstX + 0.5) * scaleX - 0.5;
                int sx0 = ClampI((int)std::floor(fx), 0, sw - 1), sx1 = ClampI(sx0 + 1, 0, sw - 1);
                double wx = Clamp01(fx - std::floor(fx));

                uint32_t c00 = src[(size_t)sy0 * sw + sx0], c10 = src[(size_t)sy0 * sw + sx1];
                uint32_t c01 = src[(size_t)sy1 * sw + sx0], c11 = src[(size_t)sy1 * sw + sx1];
                double w00 = (1.0 - wx) * (1.0 - wy), w10 = wx * (1.0 - wy), w01 = (1.0 - wx) * wy, w11 = wx * wy;

                double saF = ((c00 >> 24) & 255) * w00 + ((c10 >> 24) & 255) * w10 + ((c01 >> 24) & 255) * w01 + ((c11 >> 24) & 255) * w11;
                if (saF <= 0.5) continue;
                double srF = ((c00 >> 16) & 255) * w00 + ((c10 >> 16) & 255) * w10 + ((c01 >> 16) & 255) * w01 + ((c11 >> 16) & 255) * w11;
                double sgF = ((c00 >> 8) & 255) * w00 + ((c10 >> 8) & 255) * w10 + ((c01 >> 8) & 255) * w01 + ((c11 >> 8) & 255) * w11;
                double sbF = (c00 & 255) * w00 + (c10 & 255) * w10 + (c01 & 255) * w01 + (c11 & 255) * w11;

                // Style 3 Dark Titanium monochrome at idle -> smooth bloom into original color on hover
                if (cm < 0.999) {
                    double invA = 255.0 / std::max(1.0, saF);
                    double ur = ClampD(srF * invA, 0.0, 255.0);
                    double ug = ClampD(sgF * invA, 0.0, 255.0);
                    double ub = ClampD(sbF * invA, 0.0, 255.0);
                    double lum = (0.2126 * ur + 0.7152 * ug + 0.0722 * ub) / 255.0;
                    // Brushed titanium silver monochrome inside dark titanium tile
                    double tone = 135.0 + 108.0 * std::pow(lum, 0.76);
                    double mr = tone * 0.95;
                    double mg = tone * 0.97;
                    double mb = std::min(255.0, tone * 1.03);
                    double fr = mr + (ur - mr) * cm;
                    double fg = mg + (ug - mg) * cm;
                    double fb = mb + (ub - mb) * cm;
                    double premulA = saF / 255.0;
                    srF = fr * premulA; sgF = fg * premulA; sbF = fb * premulA;
                }

                double mul = alphaMul * cMask;
                int sa = (int)(saF * mul);
                int sr = (int)(srF * mul);
                int sg = (int)(sgF * mul);
                int sb = (int)(sbF * mul);

                uint32_t bg = dRow[x];
                int inv = 255 - sa;
                int oa = sa + (int)((bg >> 24) & 255) * inv / 255;
                int or_ = sr + (int)((bg >> 16) & 255) * inv / 255;
                int og = sg + (int)((bg >> 8) & 255) * inv / 255;
                int ob = sb + (int)(bg & 255) * inv / 255;
                dRow[x] = ((uint32_t)ClampI(oa, 0, 255) << 24) | ((uint32_t)ClampI(or_, 0, 255) << 16) | ((uint32_t)ClampI(og, 0, 255) << 8) | (uint32_t)ClampI(ob, 0, 255);
            }
        }
    }

    void PresentHiddenPill(bool resampleBg = false) {
        if (!_hwnd) return;
        int wx, wy, ww, wh;
        GetPillWindowRect(wx, wy, ww, wh);
        ULONGLONG now = GetTickCount64();
        if (resampleBg || (now - _lastPillSampleTick > 1400)) {
            _pillBgLuma = ScreenBackdropGlass::SampleRegionLuma(wx, wy, ww, wh);
            _lastPillSampleTick = now;
        }
        bool pillDarkBg = (_pillBgLuma < 0.54);

        EnsureFrameSize(ww, wh);
        std::memset(_frameBits, 0, (size_t)ww * wh * 4);

        Graphics g(_frameDc);
        g.SetSmoothingMode(SmoothingModeAntiAlias);

        // Compact Dynamic Island liquid-glass micro-capsule (~28x7px idle, gently swells on 0.7s hover)
        double t = Clamp01(_hoverChargeT);
        double swell = 1.0 - std::pow(1.0 - t, 3.0);
        float pLen = (float)(PillLen() + S(12) * swell);
        float pThk = (float)(PillThick() + S(2) * swell);
        float px, py, pw, ph;
        if (IsHorizontal()) {
            pw = pLen; ph = pThk;
            px = (ww - pw) * 0.5f;
            if (_cfg.edge == DockEdge::Bottom) py = (float)(wh - ph - S(3));
            else if (_cfg.edge == DockEdge::Top) py = (float)S(3);
            else py = (wh - ph) * 0.5f;
        } else {
            pw = pThk; ph = pLen;
            py = (wh - ph) * 0.5f;
            if (_cfg.edge == DockEdge::Left) px = (float)S(3);
            else if (_cfg.edge == DockEdge::Right) px = (float)(ww - pw - S(3));
            else px = (ww - pw) * 0.5f;
        }

        // Soft outer luminous halo during 0.7s hover awakening
        if (t > 0.01) {
            GraphicsPath gpHalo;
            float padH = (float)S(2.2);
            AddRoundedRectPath(gpHalo, px - padH, py - padH, pw + padH * 2, ph + padH * 2, (std::min(pw, ph) + padH * 2) * 0.5f);
            Color haloCol = pillDarkBg
                ? Color((BYTE)(65 * swell), 185, 232, 255)
                : Color((BYTE)(55 * swell), 75, 145, 245);
            SolidBrush brHalo(haloCol);
            g.FillPath(&brHalo, &gpHalo);
        }

        // Liquid-glass Dynamic Island capsule body + top specular sheen + crisp glass rim
        {
            GraphicsPath gp;
            float rad = std::min(pw, ph) * 0.5f;
            AddRoundedRectPath(gp, px, py, pw, ph, rad);

            Color cTop = pillDarkBg
                ? Color((BYTE)(115 + 75 * swell), 34, 42, 56)
                : Color((BYTE)(125 + 65 * swell), 232, 238, 248);
            Color cBot = pillDarkBg
                ? Color((BYTE)(145 + 75 * swell), 16, 20, 28)
                : Color((BYTE)(145 + 65 * swell), 205, 214, 228);
            LinearGradientBrush brBody(RectF(px, py, pw, ph), cTop, cBot, 90.0f);
            g.FillPath(&brBody, &gp);

            // Subtle top specular highlight inside capsule
            GraphicsPath gpSheen;
            AddRoundedRectPath(gpSheen, px + 1.0f, py + 0.8f, std::max(2.0f, pw - 2.0f), std::max(1.5f, ph * 0.45f), rad * 0.5f);
            SolidBrush brSheen(Color((BYTE)(pillDarkBg ? (42 + 48 * swell) : (85 + 50 * swell)), 255, 255, 255));
            g.FillPath(&brSheen, &gpSheen);

            Color rimCol = pillDarkBg
                ? Color((BYTE)(125 + 125 * swell), 230, 244, 255)
                : Color((BYTE)(115 + 115 * swell), 42, 68, 108);
            Pen penRim(rimCol, (float)(0.95 + 0.35 * swell));
            g.DrawPath(&penRim, &gp);
        }

        // 3 delicate Dynamic Island micro-dots spaced comfortably apart
        {
            float cx = px + pw * 0.5f;
            float cy = py + ph * 0.5f;
            float dotD = (float)std::max(1.6, (double)S(1.6 + 0.5 * swell));
            float gap = (float)S(10.5 + 2.5 * swell);
            for (int i = -1; i <= 1; i++) {
                double thresh = (i + 1) * 0.30;
                double lit = (t > 0.01) ? Clamp01((t - thresh) / 0.32) : 0.0;
                BYTE a = (BYTE)(pillDarkBg ? (90 + 165 * lit) : (95 + 155 * lit));
                Color dc = pillDarkBg
                    ? Color(a, 245, 250, 255)
                    : Color(a, (BYTE)(35 + 15 * lit), (BYTE)(52 + 65 * lit), (BYTE)(85 + 150 * lit));
                SolidBrush brDot(dc);
                float dx = IsHorizontal() ? (cx + i * gap - dotD * 0.5f) : (cx - dotD * 0.5f);
                float dy = IsHorizontal() ? (cy - dotD * 0.5f) : (cy + i * gap - dotD * 0.5f);
                g.FillEllipse(&brDot, dx, dy, dotD, dotD);
            }
        }

        // Invisible alpha=1 catch pad so IDropTarget DragEnter works seamlessly on the capsule
        for (int y = 0; y < wh; y++) {
            for (int x = 0; x < ww; x++) {
                uint32_t& pxRef = _frameBits[(size_t)y * ww + x];
                if ((pxRef >> 24) == 0) pxRef = 0x01000000u;
            }
        }

        POINT ptSrc{ 0, 0 };
        POINT ptDst{ wx, wy };
        SIZE sz{ ww, wh };
        BLENDFUNCTION bf{ AC_SRC_OVER, 0, 255, AC_SRC_ALPHA };
        UpdateLayeredWindow(_hwnd, nullptr, &ptDst, &sz, _frameDc, &ptSrc, 0, &bf, ULW_ALPHA);
    }

    void ComposeAndPresentExpanded() {
        if (!_hwnd) return;
        if (_glassBuf.empty() || _glassW != _winW || _glassH != _winH) {
            RebuildGlassSurface(true);
        }
        EnsureFrameSize(_winW, _winH);
        std::memcpy(_frameBits, _glassBuf.data(), (size_t)_winW * _winH * 4);

        Graphics g(_frameDc);
        g.SetSmoothingMode(SmoothingModeAntiAlias);

        // Magnetic attraction rim glow when dragging a program over the dock
        if (_extDragGlow > 0.01) {
            int sr = ShoulderR();
            float gx = (float)(_panelOffX + (IsHorizontal() ? sr : 0)) + 1.0f;
            float gy = (float)(_panelOffY + (IsHorizontal() ? 0 : sr)) + 1.0f;
            float gw = (float)(_panelW - (IsHorizontal() ? sr * 2 : 0)) - 2.0f;
            float gh = (float)(_panelH - (IsHorizontal() ? 0 : sr * 2)) - 2.0f;
            GraphicsPath gpRim;
            AddRoundedRectPath(gpRim, gx, gy, std::max(4.0f, gw), std::max(4.0f, gh), (float)Radius());
            Pen penMag(Color((BYTE)(210 * _extDragGlow), 120, 195, 255), 1.8f);
            g.DrawPath(&penMag, &gpRim);
        }

        // 1. Subtle 3-dot grip handle
        {
            RECT grip = GetGripRectInWin();
            int cx = (grip.left + grip.right) / 2;
            int cy = (grip.top + grip.bottom) / 2;
            int dotR = std::max(1, S(1.2));
            int gap = S(4.2);
            BYTE gripAlpha = (_hoverIdx == -3 || _draggingDock) ? 195 : 105;
            SolidBrush brDot(_isDark ? Color(gripAlpha, 255, 255, 255) : Color(gripAlpha, 26, 34, 48));
            for (int d = -1; d <= 1; d++) {
                int x = IsHorizontal() ? (cx - dotR) : (cx + d * gap - dotR);
                int y = IsHorizontal() ? (cy + d * gap - dotR) : (cy - dotR);
                g.FillEllipse(&brDot, x, y, dotR * 2, dotR * 2);
            }
        }

        // 2. Empty state prompt ("+ 拖入程序自动吸附")
        if (_store.items.empty() && !_extDragOver) {
            int start = PanelPadEdge() + GripSize() + S(4);
            RECT rc{};
            if (IsHorizontal()) {
                rc = { _panelOffX + start, _panelOffY + S(4), _panelOffX + _panelW - PanelPadEdge(), _panelOffY + _panelH - S(4) };
            } else {
                rc = { _panelOffX + S(4), _panelOffY + start, _panelOffX + _panelW - S(4), _panelOffY + _panelH - PanelPadEdge() };
            }
            if (_hoverIdx == -2) {
                GraphicsPath gp;
                AddRoundedRectPath(gp, (float)rc.left, (float)rc.top, (float)(rc.right - rc.left), (float)(rc.bottom - rc.top), (float)S(9));
                SolidBrush brHov(_isDark ? Color(36, 255, 255, 255) : Color(40, 30, 45, 70));
                g.FillPath(&brHov, &gp);
            }
            Color txtCol = _isDark ? Color(215, 255, 255, 255) : Color(205, 24, 32, 46);
            std::wstring label = IsHorizontal() ? L"+ 拖入程序自动吸附" : L"+";
            _painter.DrawTextOver(_frameBits, _winW, _winH, label, _fontHint, rc, txtCol, DT_CENTER | DT_VCENTER | DT_SINGLELINE);
        } else {
            // 3. Draw rounded-square magnetic insertion slot if external app is being dragged over
            if (_extDragOver && _dropInsertIdx >= 0) {
                RECT sr = GetSlotRectInWin(_dropInsertIdx);
                int pad = S(1);
                float sx = (float)(sr.left - pad), sy = (float)(sr.top - pad);
                float sw = (float)(sr.right - sr.left + pad * 2), sh = (float)(sr.bottom - sr.top + pad * 2);
                GraphicsPath gpSlot;
                AddRoundedRectPath(gpSlot, sx, sy, sw, sh, sw * 0.28f);
                SolidBrush brSlot(Color(80, 110, 190, 255));
                g.FillPath(&brSlot, &gpSlot);
                Pen penSlot(Color(225, 165, 225, 255), 1.3f);
                g.DrawPath(&penSlot, &gpSlot);
            }

            // 4. Draw user-toggled partition divider lines between apps
            for (int i = 0; i + 1 < (int)_store.items.size(); i++) {
                if (!_store.items[i].sepAfter) continue;
                RECT r1 = GetItemRectInWin(i);
                RECT r2 = GetItemRectInWin(i + 1);
                Pen penSep(_isDark ? Color(105, 255, 255, 255) : Color(95, 28, 36, 52), 1.15f);
                penSep.SetStartCap(LineCapRound);
                penSep.SetEndCap(LineCapRound);
                if (IsHorizontal()) {
                    float sx = (r1.right + r2.left) * 0.5f;
                    float cy = _panelOffY + _panelH * 0.5f;
                    float halfH = (float)S(6.5);
                    g.DrawLine(&penSep, sx, cy - halfH, sx, cy + halfH);
                } else {
                    float sy = (r1.bottom + r2.top) * 0.5f;
                    float cx = _panelOffX + _panelW * 0.5f;
                    float halfW = (float)S(6.5);
                    g.DrawLine(&penSep, cx - halfW, sy, cx + halfW, sy);
                }
            }

            // 5. Draw Dark Titanium borderless rounded-square tiles (monochrome idle -> color on hover; others shrink only, no dim!)
            int icoBase = IconDrawSize();
            for (int i = 0; i < (int)_store.items.size(); i++) {
                const auto& it = _store.items[i];
                RECT r = GetItemRectInWin(i);
                double hs = it.hoverScale;
                double otherWeight = _anyHoverT * (1.0 - hs);
                double scale = 1.0 + 0.22 * hs - 0.10 * it.bounce;
                int drawSz = std::max(8, (int)std::llround(icoBase * scale));
                int cx = (r.left + r.right) / 2;
                int cy = (r.top + r.bottom) / 2;
                float iconR = drawSz * 0.26f;

                double alphaMul = (_draggingIcon && i == _dragIconIdx) ? 0.35 : 1.0;

                // Soft borderless luminous bloom behind hovered icon
                if (hs > 0.02) {
                    int bgSz = drawSz + S(6);
                    GraphicsPath gpHov;
                    AddRoundedRectPath(gpHov, (float)(cx - bgSz / 2), (float)(cy - bgSz / 2), (float)bgSz, (float)bgSz, bgSz * 0.30f);
                    SolidBrush br(_isDark ? Color((BYTE)(48 * hs), 255, 255, 255) : Color((BYTE)(40 * hs), 40, 56, 84));
                    g.FillPath(&br, &gpHov);
                }

                // Style 3 borderless Dark Space Titanium gradient tile (full icon size!)
                {
                    float tx = (float)(cx - drawSz / 2), ty = (float)(cy - drawSz / 2);
                    GraphicsPath gpTile;
                    AddRoundedRectPath(gpTile, tx, ty, (float)drawSz, (float)drawSz, iconR);
                    BYTE tileA = (BYTE)(228 * alphaMul);
                    Color cTop(tileA, 46, 50, 58);
                    Color cBot(tileA, 20, 22, 28);
                    LinearGradientBrush brTile(RectF(tx, ty, (float)drawSz, (float)drawSz), cTop, cBot, 135.0f);
                    g.FillPath(&brTile, &gpTile);
                }
                BlitIconScaled(it.iconPixels, it.iconPxSize, cx - drawSz / 2, cy - drawSz / 2, drawSz, drawSz, alphaMul, hs);
            }

            // 5. Dragged icon following cursor
            if (_draggingIcon && _dragIconIdx >= 0 && _dragIconIdx < (int)_store.items.size()) {
                int drawSz = (int)std::llround(icoBase * 1.18);
                BlitIconScaled(_store.items[_dragIconIdx].iconPixels, _store.items[_dragIconIdx].iconPxSize,
                    _dragMouseWinX - drawSz / 2, _dragMouseWinY - drawSz / 2, drawSz, drawSz, 0.92);
            }

            // 6. Floating App Name Tooltip
            if (!_draggingIcon && !_draggingDock && !_extDragOver && _hoverIdx >= 0 && _hoverIdx < (int)_store.items.size()) {
                const auto& it = _store.items[_hoverIdx];
                RECT r = GetItemRectInWin(_hoverIdx);
                int tw = std::min(S(118), _painter.MeasureWidth(_fontTip, it.name) + S(14));
                int th = S(21);
                int tx = 0, ty = 0;
                if (IsHorizontal()) {
                    tx = ClampI((r.left + r.right) / 2 - tw / 2, S(4), _winW - tw - S(4));
                    ty = (_cfg.edge == DockEdge::Top) ? (_panelOffY + _panelH + S(6)) : (_panelOffY - th - S(6));
                } else {
                    ty = ClampI((r.top + r.bottom) / 2 - th / 2, S(4), _winH - th - S(4));
                    tx = (_cfg.edge == DockEdge::Right) ? (_panelOffX - tw - S(6)) : (_panelOffX + _panelW + S(6));
                }

                GraphicsPath gpTip;
                AddRoundedRectPath(gpTip, (float)tx, (float)ty, (float)tw, (float)th, (float)S(7));
                SolidBrush brTip(_isDark ? Color(215, 22, 26, 36) : Color(230, 248, 250, 255));
                g.FillPath(&brTip, &gpTip);
                Pen penTip(_isDark ? Color(90, 255, 255, 255) : Color(140, 140, 155, 175), 1.0f);
                g.DrawPath(&penTip, &gpTip);

                RECT rcTip{ tx + S(5), ty, tx + tw - S(5), ty + th };
                Color colTip = _isDark ? Color(245, 255, 255, 255) : Color(235, 20, 26, 38);
                _painter.DrawTextOver(_frameBits, _winW, _winH, it.name, _fontTip, rcTip, colTip, DT_CENTER | DT_VCENTER | DT_SINGLELINE | DT_END_ELLIPSIS);
            }
        }

        // Slide / fade animation
        double t = Clamp01(_expandT);
        double ease = 1.0 - std::pow(1.0 - t, 3.0);
        int slideDist = BarThick() + EdgeMargin() + S(8);
        int off = (int)std::llround((1.0 - ease) * slideDist);

        int drawX = _winX, drawY = _winY;
        if (_cfg.edge == DockEdge::Bottom) drawY += off;
        else if (_cfg.edge == DockEdge::Top) drawY -= off;
        else if (_cfg.edge == DockEdge::Left) drawX -= off;
        else if (_cfg.edge == DockEdge::Right) drawX += off;

        BYTE winAlpha = (BYTE)ClampI((int)std::llround(ease * 255.0), 1, 255);
        POINT ptSrc{ 0, 0 };
        POINT ptDst{ drawX, drawY };
        SIZE sz{ _winW, _winH };
        BLENDFUNCTION bf{ AC_SRC_OVER, 0, winAlpha, AC_SRC_ALPHA };
        UpdateLayeredWindow(_hwnd, nullptr, &ptDst, &sz, _frameDc, &ptSrc, 0, &bf, ULW_ALPHA);
    }

    void StartExpand() {
        if (_state == DockState::Expanded || _state == DockState::Expanding) return;
        _state = DockState::Expanding;
        _hoverEdgeStartTick = 0;
        _hoverChargeT = 0.0;
        _leaveDockTick = 0;
        ComputeExpandedLayout();
        RebuildGlassSurface(true);
        SetWindowPos(_hwnd, HWND_TOPMOST, _winX, _winY, _winW, _winH, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        SetTimer(_hwnd, TID_BACKDROP, 450, nullptr);
        EnsureAnimTimer();
        ComposeAndPresentExpanded();
    }

    void StartCollapse() {
        if (!_cfg.autoHide) return;
        if (_state == DockState::Hidden || _state == DockState::Collapsing) return;
        _state = DockState::Collapsing;
        _hoverIdx = -1;
        _leaveDockTick = 0;
        KillTimer(_hwnd, TID_BACKDROP);
        EnsureAnimTimer();
    }

    void ForceExpandNow() {
        _state = DockState::Expanded;
        _expandT = 1.0;
        _hoverEdgeStartTick = 0;
        _hoverChargeT = 0.0;
        _leaveDockTick = 0;
        ComputeExpandedLayout();
        RebuildGlassSurface(true);
        SetWindowPos(_hwnd, HWND_TOPMOST, _winX, _winY, _winW, _winH, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        SetTimer(_hwnd, TID_BACKDROP, 450, nullptr);
        ComposeAndPresentExpanded();
        TrimMemorySoon(1200);
    }

    void FinishCollapseToPill() {
        _state = DockState::Hidden;
        _expandT = 0.0;
        _hoverIdx = -1;
        _hoverEdgeStartTick = 0;
        _hoverChargeT = 0.0;
        _extDragOver = false;
        _dropInsertIdx = -1;
        _extDragGlow = 0.0;
        KillTimer(_hwnd, TID_BACKDROP);
        for (auto& it : _store.items) { it.hoverScale = 0.0; it.bounce = 0.0; }
        PresentHiddenPill(true);
        SetWindowPos(_hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        TrimMemorySoon(500);
    }

public:
    // ---------- OLE IDropTarget Callbacks (Magnetic Auto-Snap) ----------
    void OnExtDragEnter(int screenX, int screenY) {
        _extDragOver = true;
        if (_state == DockState::Hidden || _state == DockState::Collapsing) {
            ForceExpandNow();
        }
        _dropInsertIdx = ComputeDropInsertIndex(screenX, screenY);
        RebuildGlassSurface(true);
        EnsureAnimTimer();
        ComposeAndPresentExpanded();
    }

    void OnExtDragOver(int screenX, int screenY) {
        if (!_extDragOver) { OnExtDragEnter(screenX, screenY); return; }
        _leaveDockTick = 0;
        int idx = ComputeDropInsertIndex(screenX, screenY);
        if (idx != _dropInsertIdx) {
            _dropInsertIdx = idx;
            ComposeAndPresentExpanded();
        }
    }

    void OnExtDragLeave() {
        if (!_extDragOver) return;
        _extDragOver = false;
        _dropInsertIdx = -1;
        RebuildGlassSurface(true);
        EnsureAnimTimer();
        ComposeAndPresentExpanded();
    }

    void OnExtDrop(HDROP hDrop, int screenX, int screenY) {
        int insertAt = (_dropInsertIdx >= 0) ? _dropInsertIdx : ComputeDropInsertIndex(screenX, screenY);
        _extDragOver = false;
        _dropInsertIdx = -1;

        UINT cnt = DragQueryFileW(hDrop, 0xFFFFFFFF, nullptr, 0);
        for (UINT i = 0; i < cnt; i++) {
            UINT len = DragQueryFileW(hDrop, i, nullptr, 0);
            if (len > 0) {
                std::wstring path(len, L'\0');
                DragQueryFileW(hDrop, i, &path[0], len + 1);
                if (AddPathToDock(path, insertAt)) {
                    insertAt++;
                }
            }
        }
        RebuildGlassSurface(true);
        EnsureAnimTimer();
        ComposeAndPresentExpanded();
        TrimMemorySoon(1000);
    }

private:
    // ---------- Actions ----------
    bool AddPathToDock(const std::wstring& path, int insertIdx = -1) {
        if (path.empty()) return false;
        ResolvedApp res = ResolveDroppedPath(path);
        std::wstring normNew = ToLowerW(res.target);
        for (const auto& ex : _store.items) {
            if (ToLowerW(ex.target) == normNew && ToLowerW(ex.args) == ToLowerW(res.args)) return false;
        }
        DockItem it;
        it.name = res.name;
        it.target = res.target;
        it.args = res.args;
        it.workDir = res.workDir;
        it.iconPath = res.iconPath;
        it.iconIndex = res.iconIndex;
        it.bounce = 1.0; // Gentle magnetic snap settle bounce
        LoadItemIcon(it);
        if (insertIdx >= 0 && insertIdx <= (int)_store.items.size()) {
            _store.items.insert(_store.items.begin() + insertIdx, std::move(it));
        } else {
            _store.items.push_back(std::move(it));
        }
        _store.Save(_itemsPath);
        if (_state != DockState::Hidden) {
            RebuildGlassSurface(true);
            EnsureAnimTimer();
            ComposeAndPresentExpanded();
        }
        TrimMemorySoon(1000);
        return true;
    }

    void BrowseAndAddApp() {
        _dialogOpen = true;
        wchar_t fileBuf[MAX_PATH]{};
        OPENFILENAMEW ofn{};
        ofn.lStructSize = sizeof(ofn);
        ofn.hwndOwner = _hwnd;
        ofn.lpstrFilter = L"应用程序与快捷方式 (*.exe;*.lnk;*.bat;*.cmd)\0*.exe;*.lnk;*.bat;*.cmd\0所有文件 (*.*)\0*.*\0";
        ofn.lpstrFile = fileBuf;
        ofn.nMaxFile = MAX_PATH;
        ofn.Flags = OFN_FILEMUSTEXIST | OFN_PATHMUSTEXIST | OFN_NODEREFERENCELINKS;
        if (GetOpenFileNameW(&ofn)) AddPathToDock(fileBuf);
        _dialogOpen = false;
        TrimMemorySoon(1000);
    }

    void LaunchItem(int idx, bool asAdmin = false) {
        if (idx < 0 || idx >= (int)_store.items.size()) return;
        auto& it = _store.items[idx];
        it.bounce = 1.0;
        EnsureAnimTimer();
        const wchar_t* verb = asAdmin ? L"runas" : L"open";
        const wchar_t* args = it.args.empty() ? nullptr : it.args.c_str();
        const wchar_t* dir = it.workDir.empty() ? nullptr : it.workDir.c_str();
        ShellExecuteW(nullptr, verb, it.target.c_str(), args, dir, SW_SHOWNORMAL);
    }

    void OpenItemLocation(int idx) {
        if (idx < 0 || idx >= (int)_store.items.size()) return;
        std::wstring param = L"/select,\"" + _store.items[idx].target + L"\"";
        ShellExecuteW(nullptr, L"open", L"explorer.exe", param.c_str(), nullptr, SW_SHOWNORMAL);
    }

    void RemoveItem(int idx) {
        if (idx < 0 || idx >= (int)_store.items.size()) return;
        _store.items.erase(_store.items.begin() + idx);
        _store.Save(_itemsPath);
        _hoverIdx = -1;
        if (_state != DockState::Hidden) {
            RebuildGlassSurface(true);
            ComposeAndPresentExpanded();
        }
        TrimMemorySoon(900);
    }

    void SetEdge(DockEdge edge) {
        _cfg.edge = edge;
        if (edge == DockEdge::Bottom || edge == DockEdge::Top) _cfg.horizontal = true;
        else if (edge == DockEdge::Left || edge == DockEdge::Right) _cfg.horizontal = false;
        _cfg.Save(_settingsPath);
        if (_state == DockState::Hidden) {
            ComputeExpandedLayout();
            PresentHiddenPill(true);
        } else {
            RebuildGlassSurface(true);
            ComposeAndPresentExpanded();
        }
        TrimMemorySoon(900);
    }

    void SetOrientation(bool horiz) {
        if (_cfg.horizontal == horiz) return;
        _cfg.horizontal = horiz;
        // If orientation conflicts with docked edge, detach to free-floating at current center
        if (horiz && (_cfg.edge == DockEdge::Left || _cfg.edge == DockEdge::Right)) {
            int cx = _panelX + _panelW / 2, cy = _panelY + _panelH / 2;
            _cfg.edge = DockEdge::None;
            ComputeExpandedLayout();
            _cfg.freeX = ClampI(cx - _panelW / 2, S(6), _screenW - _panelW - S(6));
            _cfg.freeY = ClampI(cy - _panelH / 2, S(6), _screenH - _panelH - S(6));
        } else if (!horiz && (_cfg.edge == DockEdge::Top || _cfg.edge == DockEdge::Bottom)) {
            int cx = _panelX + _panelW / 2, cy = _panelY + _panelH / 2;
            _cfg.edge = DockEdge::None;
            ComputeExpandedLayout();
            _cfg.freeX = ClampI(cx - _panelW / 2, S(6), _screenW - _panelW - S(6));
            _cfg.freeY = ClampI(cy - _panelH / 2, S(6), _screenH - _panelH - S(6));
        }
        _cfg.Save(_settingsPath);
        if (_state == DockState::Hidden) {
            ComputeExpandedLayout();
            PresentHiddenPill(true);
        } else {
            RebuildGlassSurface(true);
            ComposeAndPresentExpanded();
        }
        TrimMemorySoon(900);
    }

    void SetStyle(const std::wstring& style) {
        _cfg.style = (style == L"frosted") ? L"frosted" : L"liquid";
        _cfg.Save(_settingsPath);
        if (_state != DockState::Hidden) {
            RebuildGlassSurface(true);
            ComposeAndPresentExpanded();
        }
        TrimMemorySoon(900);
    }

    void SetAutoHide(bool on) {
        _cfg.autoHide = on;
        _cfg.Save(_settingsPath);
        if (!on && _state == DockState::Hidden) ForceExpandNow();
        else if (on && _state == DockState::Expanded) _leaveDockTick = GetTickCount64();
    }

    void ApplyAutostart(bool enable) {
        _cfg.autostart = enable;
        HKEY k = nullptr;
        if (RegOpenKeyExW(HKEY_CURRENT_USER, AutostartKey, 0, KEY_SET_VALUE, &k) == ERROR_SUCCESS) {
            if (enable) {
                std::wstring val = L"\"" + _exePath + L"\"";
                RegSetValueExW(k, AutostartName, 0, REG_SZ, (const BYTE*)val.c_str(), (DWORD)((val.size() + 1) * sizeof(wchar_t)));
            } else {
                RegDeleteValueW(k, AutostartName);
            }
            RegCloseKey(k);
        }
        _cfg.Save(_settingsPath);
    }

    // ---------- System Tray & Context Menu ----------
    void AddTrayIcon() {
        if (_trayAdded) return;
        Bitmap bmp(16, 16, PixelFormat32bppARGB);
        Graphics g(&bmp);
        g.SetSmoothingMode(SmoothingModeAntiAlias);
        GraphicsPath gp;
        AddRoundedRectPath(gp, 1.0f, 5.5f, 14.0f, 5.5f, 2.75f);
        SolidBrush br(Color(235, 220, 238, 255));
        g.FillPath(&br, &gp);
        Pen pen(Color(255, 80, 140, 210), 1.0f);
        g.DrawPath(&pen, &gp);
        SolidBrush dot(Color(255, 40, 105, 195));
        g.FillEllipse(&dot, 3.6f, 7.2f, 2.0f, 2.0f);
        g.FillEllipse(&dot, 7.0f, 7.2f, 2.0f, 2.0f);
        g.FillEllipse(&dot, 10.4f, 7.2f, 2.0f, 2.0f);
        bmp.GetHICON(&_trayIcon);

        NOTIFYICONDATAW nid{};
        nid.cbSize = sizeof(nid);
        nid.hWnd = _hwnd;
        nid.uID = 1;
        nid.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
        nid.uCallbackMessage = WM_TRAY;
        nid.hIcon = _trayIcon;
        wcsncpy_s(nid.szTip, L"液态玻璃程序坞", _TRUNCATE);
        Shell_NotifyIconW(NIM_ADD, &nid);
        _trayAdded = true;
    }

    void RemoveTrayIcon() {
        if (!_trayAdded) return;
        NOTIFYICONDATAW nid{};
        nid.cbSize = sizeof(nid);
        nid.hWnd = _hwnd;
        nid.uID = 1;
        Shell_NotifyIconW(NIM_DELETE, &nid);
        if (_trayIcon) { DestroyIcon(_trayIcon); _trayIcon = nullptr; }
        _trayAdded = false;
    }

    void ShowContextMenu(int sx, int sy, int itemIdx) {
        _menuOpen = true;
        HMENU menu = CreatePopupMenu();

        enum MenuId {
            ID_OPEN = 1001, ID_ADMIN, ID_LOC, ID_RENAME, ID_MOVE_PREV, ID_MOVE_NEXT, ID_REMOVE,
            ID_ADD_APP = 2001, ID_TOGGLE_SHOW, ID_STYLE_LIQUID, ID_STYLE_FROSTED,
            ID_ORIENT_H, ID_ORIENT_V,
            ID_EDGE_BOTTOM, ID_EDGE_LEFT, ID_EDGE_RIGHT, ID_EDGE_TOP,
            ID_AUTOHIDE, ID_AUTOSTART, ID_EXIT
        };

        if (itemIdx >= 0 && itemIdx < (int)_store.items.size()) {
            AppendMenuW(menu, MF_STRING, ID_OPEN, L"打开应用");
            AppendMenuW(menu, MF_STRING, ID_ADMIN, L"以管理员身份运行");
            AppendMenuW(menu, MF_STRING, ID_LOC, L"打开文件所在位置");
            AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
            AppendMenuW(menu, MF_STRING, ID_RENAME, L"重命名...");
            if (itemIdx > 0) AppendMenuW(menu, MF_STRING, ID_MOVE_PREV, IsHorizontal() ? L"向左移动" : L"向上移动");
            if (itemIdx + 1 < (int)_store.items.size()) AppendMenuW(menu, MF_STRING, ID_MOVE_NEXT, IsHorizontal() ? L"向右移动" : L"向下移动");
            AppendMenuW(menu, MF_STRING, ID_REMOVE, L"从程序坞移除");
            AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        }

        AppendMenuW(menu, MF_STRING, ID_ADD_APP, L"添加应用程序...");
        AppendMenuW(menu, MF_STRING, ID_TOGGLE_SHOW, _state == DockState::Hidden ? L"立即展开程序坞" : L"立即收起隐藏");
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);

        HMENU subStyle = CreatePopupMenu();
        AppendMenuW(subStyle, MF_STRING | (_cfg.style == L"liquid" ? MF_CHECKED : 0), ID_STYLE_LIQUID, L"真光学液态玻璃（自适应底色）");
        AppendMenuW(subStyle, MF_STRING | (_cfg.style == L"frosted" ? MF_CHECKED : 0), ID_STYLE_FROSTED, L"macOS 磨砂玻璃");
        AppendMenuW(menu, MF_POPUP, (UINT_PTR)subStyle, L"玻璃外观风格");

        HMENU subLayout = CreatePopupMenu();
        AppendMenuW(subLayout, MF_STRING | (_cfg.edge == DockEdge::Top ? MF_CHECKED : 0), ID_EDGE_TOP, L"贴附顶部");
        AppendMenuW(subLayout, MF_STRING | (_cfg.edge == DockEdge::Bottom ? MF_CHECKED : 0), ID_EDGE_BOTTOM, L"贴附底部");
        AppendMenuW(subLayout, MF_STRING | (_cfg.edge == DockEdge::Left ? MF_CHECKED : 0), ID_EDGE_LEFT, L"贴附左侧");
        AppendMenuW(subLayout, MF_STRING | (_cfg.edge == DockEdge::Right ? MF_CHECKED : 0), ID_EDGE_RIGHT, L"贴附右侧");
        AppendMenuW(menu, MF_POPUP, (UINT_PTR)subLayout, L"快速贴边位置");

        AppendMenuW(menu, MF_STRING | (_cfg.autoHide ? MF_CHECKED : 0), ID_AUTOHIDE, L"不用时自动收起（悬浮0.5秒展开）");
        AppendMenuW(menu, MF_STRING | (_cfg.autostart ? MF_CHECKED : 0), ID_AUTOSTART, L"开机自启");
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, MF_STRING, ID_EXIT, L"退出程序坞");

        SetForegroundWindow(_hwnd);
        UINT cmd = TrackPopupMenu(menu, TPM_RIGHTBUTTON | TPM_RETURNCMD, sx, sy, 0, _hwnd, nullptr);
        DestroyMenu(menu);
        _menuOpen = false;
        _leaveDockTick = 0;

        switch (cmd) {
            case ID_OPEN: LaunchItem(itemIdx, false); break;
            case ID_ADMIN: LaunchItem(itemIdx, true); break;
            case ID_LOC: OpenItemLocation(itemIdx); break;
            case ID_RENAME:
                if (itemIdx >= 0 && itemIdx < (int)_store.items.size()) {
                    _dialogOpen = true;
                    std::wstring nm = _store.items[itemIdx].name;
                    if (ShowRenameDialog(_hwnd, _hInst, nm)) {
                        _store.items[itemIdx].name = nm;
                        _store.Save(_itemsPath);
                        if (_state != DockState::Hidden) ComposeAndPresentExpanded();
                    }
                    _dialogOpen = false;
                }
                break;
            case ID_MOVE_PREV:
                if (itemIdx > 0 && itemIdx < (int)_store.items.size()) {
                    std::swap(_store.items[itemIdx], _store.items[itemIdx - 1]);
                    _store.Save(_itemsPath);
                    ComposeAndPresentExpanded();
                }
                break;
            case ID_MOVE_NEXT:
                if (itemIdx >= 0 && itemIdx + 1 < (int)_store.items.size()) {
                    std::swap(_store.items[itemIdx], _store.items[itemIdx + 1]);
                    _store.Save(_itemsPath);
                    ComposeAndPresentExpanded();
                }
                break;
            case ID_REMOVE: RemoveItem(itemIdx); break;
            case ID_ADD_APP: BrowseAndAddApp(); break;
            case ID_TOGGLE_SHOW:
                if (_state == DockState::Hidden) StartExpand();
                else StartCollapse();
                break;
            case ID_STYLE_LIQUID: SetStyle(L"liquid"); break;
            case ID_STYLE_FROSTED: SetStyle(L"frosted"); break;
            case ID_ORIENT_H: SetOrientation(true); break;
            case ID_ORIENT_V: SetOrientation(false); break;
            case ID_EDGE_BOTTOM: SetEdge(DockEdge::Bottom); break;
            case ID_EDGE_LEFT: SetEdge(DockEdge::Left); break;
            case ID_EDGE_RIGHT: SetEdge(DockEdge::Right); break;
            case ID_EDGE_TOP: SetEdge(DockEdge::Top); break;
            case ID_AUTOHIDE: SetAutoHide(!_cfg.autoHide); break;
            case ID_AUTOSTART: ApplyAutostart(!_cfg.autostart); break;
            case ID_EXIT: PostMessageW(_hwnd, WM_CLOSE, 0, 0); break;
        }
    }

    // ---------- Window Message Loop ----------
    static LRESULT CALLBACK StaticWndProc(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp) {
        auto* self = (LiquidGlassDockApp*)GetWindowLongPtrW(hwnd, GWLP_USERDATA);
        if (msg == WM_NCCREATE) {
            auto* cs = (CREATESTRUCTW*)lp;
            self = (LiquidGlassDockApp*)cs->lpCreateParams;
            SetWindowLongPtrW(hwnd, GWLP_USERDATA, (LONG_PTR)self);
        }
        return self ? self->HandleMsg(hwnd, msg, wp, lp) : DefWindowProcW(hwnd, msg, wp, lp);
    }

    LRESULT HandleMsg(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp) {
        switch (msg) {
            case WM_MOUSEACTIVATE:
                return MA_NOACTIVATE;

            case WM_LBUTTONDBLCLK: {
                if (_state == DockState::Hidden) return 0;
                int x = (short)LOWORD(lp), y = (short)HIWORD(lp);
                // Double-click in the gap between two apps to toggle a partition divider line!
                if (HitTestWin(x, y) < 0) {
                    int gapIdx = HitTestGapBetweenItems(x, y);
                    if (gapIdx >= 0 && gapIdx + 1 < (int)_store.items.size()) {
                        _store.items[gapIdx].sepAfter = !_store.items[gapIdx].sepAfter;
                        _store.Save(_itemsPath);
                        EnsureAnimTimer();
                        RebuildGlassSurface(true);
                        ComposeAndPresentExpanded();
                        return 0;
                    }
                }
                return 0;
            }

            case WM_LBUTTONDOWN: {
                if (_state == DockState::Hidden) { StartExpand(); return 0; }
                int x = (short)LOWORD(lp), y = (short)HIWORD(lp);
                int hit = HitTestWin(x, y);
                if (hit == -2) { BrowseAndAddApp(); return 0; }
                POINT pt; GetCursorPos(&pt);
                if (hit >= 0) {
                    _pendingIconDrag = true;
                    _draggingIcon = false;
                    _dragIconIdx = hit;
                    _dragStartMouseX = pt.x; _dragStartMouseY = pt.y;
                    _dragMouseWinX = x; _dragMouseWinY = y;
                    SetCapture(hwnd);
                    return 0;
                }
                if (hit == -3) {
                    _draggingDock = true;
                    _dragStartMouseX = pt.x; _dragStartMouseY = pt.y;
                    _dragStartPanelX = _panelX; _dragStartPanelY = _panelY;
                    SetCapture(hwnd);
                    SetCursor(_curMove);
                    return 0;
                }
                return 0;
            }

            case WM_MOUSEMOVE: {
                if (!_mouseTracking) {
                    TRACKMOUSEEVENT tme{ sizeof(tme), TME_LEAVE, hwnd, 0 };
                    TrackMouseEvent(&tme);
                    _mouseTracking = true;
                }
                if (_state == DockState::Hidden) return 0;

                int x = (short)LOWORD(lp), y = (short)HIWORD(lp);
                POINT pt; GetCursorPos(&pt);

                // Free dragging (both X & Y) with fully adaptive horizontal/vertical orientation & flush edge snapping
                if (_draggingDock) {
                    _panelX = _dragStartPanelX + (pt.x - _dragStartMouseX);
                    _panelY = _dragStartPanelY + (pt.y - _dragStartMouseY);

                    int dBottom = _screenH - pt.y;
                    int dTop = pt.y;
                    int dLeft = pt.x;
                    int dRight = _screenW - pt.x;
                    int snapThresh = S(40);
                    int minLR = std::min(dLeft, dRight);
                    int minTB = std::min(dTop, dBottom);
                    int minD = std::min(minLR, minTB);

                    // Automatic orientation with small hysteresis so it never jitters on diagonals
                    int hyst = S(24);
                    bool wantH = _cfg.horizontal;
                    if (_cfg.horizontal && minLR + hyst < minTB) wantH = false;
                    else if (!_cfg.horizontal && minTB + hyst < minLR) wantH = true;

                    DockEdge newEdge = DockEdge::None;
                    if (minD < snapThresh) {
                        if (minD == dTop) { newEdge = DockEdge::Top; wantH = true; }
                        else if (minD == dBottom) { newEdge = DockEdge::Bottom; wantH = true; }
                        else if (minD == dLeft) { newEdge = DockEdge::Left; wantH = false; }
                        else { newEdge = DockEdge::Right; wantH = false; }
                    }

                    bool shapeChanged = (wantH != _cfg.horizontal) || ((newEdge == DockEdge::None) != (_cfg.edge == DockEdge::None));
                    _cfg.edge = newEdge;
                    if (shapeChanged) {
                        _cfg.horizontal = wantH;
                        // Trigger silky 60fps liquid morphing instead of abrupt jump!
                        EnsureAnimTimer();
                        _dragStartMouseX = pt.x; _dragStartMouseY = pt.y;
                        _dragStartPanelX = _panelX; _dragStartPanelY = _panelY;
                    }

                    // Flush snap when near edge, completely free X & Y otherwise
                    if (newEdge == DockEdge::Bottom) _panelY = _screenH - _panelH;
                    else if (newEdge == DockEdge::Top) _panelY = 0;
                    else if (newEdge == DockEdge::Left) _panelX = 0;
                    else if (newEdge == DockEdge::Right) _panelX = _screenW - _panelW;

                    int mx = EdgeMargin();
                    _panelX = ClampI(_panelX, mx, _screenW - _panelW - mx);
                    _panelY = ClampI(_panelY, mx, _screenH - _panelH - mx);
                    _winX = _panelX - _panelOffX;
                    _winY = _panelY - _panelOffY;

                    SetCursor(_curArrow);
                    if (GetTickCount64() - _lastGlassTick >= 26) {
                        RebuildGlassSurface(true);
                        ComposeAndPresentExpanded();
                    } else {
                        SetWindowPos(hwnd, HWND_TOPMOST, _winX, _winY, _winW, _winH, SWP_NOSIZE | SWP_NOACTIVATE);
                    }
                    return 0;
                }

                // Dragging an icon to reorder
                if (_pendingIconDrag && _dragIconIdx >= 0) {
                    int dist = std::abs(pt.x - _dragStartMouseX) + std::abs(pt.y - _dragStartMouseY);
                    if (!_draggingIcon && dist >= S(7)) _draggingIcon = true;
                    if (_draggingIcon) {
                        _dragMouseWinX = x; _dragMouseWinY = y;
                        int start = PanelPadEdge() + GripSize() + S(4);
                        int pitch = std::max(1, SlotPitch());
                        int rel = IsHorizontal() ? (x - (_panelOffX + start)) : (y - (_panelOffY + start));
                        int newIdx = ClampI(rel / pitch, 0, (int)_store.items.size() - 1);
                        if (newIdx != _dragIconIdx) {
                            DockItem moved = std::move(_store.items[_dragIconIdx]);
                            _store.items.erase(_store.items.begin() + _dragIconIdx);
                            _store.items.insert(_store.items.begin() + newIdx, std::move(moved));
                            _dragIconIdx = newIdx;
                        }
                        ComposeAndPresentExpanded();
                    }
                    return 0;
                }

                int hit = HitTestWin(x, y);
                SetCursor(hit >= 0 || hit == -2 ? _curHand : _curArrow);
                if (hit != _hoverIdx) {
                    _hoverIdx = hit;
                    EnsureAnimTimer();
                    ComposeAndPresentExpanded();
                }
                return 0;
            }

            case WM_MOUSELEAVE:
                _mouseTracking = false;
                if (!_draggingDock && !_draggingIcon && _hoverIdx != -1) {
                    _hoverIdx = -1;
                    EnsureAnimTimer();
                }
                return 0;

            case WM_LBUTTONUP: {
                if (_draggingDock) {
                    _draggingDock = false;
                    ReleaseCapture();

                    // Save exact free or docked position!
                    if (_cfg.edge == DockEdge::Bottom || _cfg.edge == DockEdge::Top) {
                        int avail = std::max(1, _screenW - _panelW - S(24));
                        _cfg.offsetRatio = ClampD((double)(_panelX - S(12)) / avail, 0.0, 1.0);
                    } else if (_cfg.edge == DockEdge::Left || _cfg.edge == DockEdge::Right) {
                        int avail = std::max(1, _screenH - _panelH - S(24));
                        _cfg.offsetRatio = ClampD((double)(_panelY - S(12)) / avail, 0.0, 1.0);
                    } else {
                        _cfg.freeX = _panelX;
                        _cfg.freeY = _panelY;
                    }
                    _cfg.Save(_settingsPath);
                    ComputeExpandedLayout();
                    RebuildGlassSurface(true);
                    ComposeAndPresentExpanded();
                    TrimMemorySoon(900);
                    return 0;
                }
                if (_pendingIconDrag) {
                    bool wasDrag = _draggingIcon;
                    int idx = _dragIconIdx;
                    _pendingIconDrag = false;
                    _draggingIcon = false;
                    _dragIconIdx = -1;
                    ReleaseCapture();
                    if (wasDrag) {
                        _store.Save(_itemsPath);
                        ComposeAndPresentExpanded();
                    } else {
                        LaunchItem(idx, false);
                    }
                    return 0;
                }
                return 0;
            }

            case WM_RBUTTONUP: {
                int x = (short)LOWORD(lp), y = (short)HIWORD(lp);
                int hit = (_state == DockState::Hidden) ? -1 : HitTestWin(x, y);
                POINT pt; GetCursorPos(&pt);
                ShowContextMenu(pt.x, pt.y, hit >= 0 ? hit : -1);
                return 0;
            }

            case WM_TIMER: {
                if (wp == TID_POLL) {
                    if (_draggingDock || _draggingIcon || _menuOpen || _dialogOpen || _extDragOver) return 0;
                    POINT pt; GetCursorPos(&pt);
                    ULONGLONG now = GetTickCount64();

                    if (_state == DockState::Hidden) {
                        bool leftBtnDown = (GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0;
                        // Generous magnetic wake-up zone when dragging an app toward the dock!
                        if (leftBtnDown) {
                            RECT magZone = GetTriggerZoneScreen(S(36));
                            if (pt.x >= magZone.left && pt.x <= magZone.right && pt.y >= magZone.top && pt.y <= magZone.bottom) {
                                StartExpand();
                                return 0;
                            }
                        }

                        RECT tz = GetTriggerZoneScreen(0);
                        bool inZone = (pt.x >= tz.left && pt.x <= tz.right && pt.y >= tz.top && pt.y <= tz.bottom);
                        if (inZone) {
                            if (_hoverEdgeStartTick == 0) _hoverEdgeStartTick = now;
                            ULONGLONG elapsed = now - _hoverEdgeStartTick;
                            _hoverChargeT = Clamp01((double)elapsed / std::max(100, _cfg.hoverDelayMs));
                            PresentHiddenPill(false);
                            if (elapsed >= (ULONGLONG)_cfg.hoverDelayMs) {
                                StartExpand();
                            }
                        } else if (_hoverEdgeStartTick != 0 || _hoverChargeT > 0.0) {
                            _hoverEdgeStartTick = 0;
                            _hoverChargeT = 0.0;
                            PresentHiddenPill(false);
                        } else if (now - _lastPillSampleTick > 2000) {
                            // Periodically adapt hidden pill color to current screen backdrop
                            PresentHiddenPill(true);
                        }
                    } else if (_state == DockState::Expanded && _cfg.autoHide) {
                        RECT keep{ _panelX - S(16), _panelY - S(16), _panelX + _panelW + S(16), _panelY + _panelH + S(16) };
                        if (_cfg.edge == DockEdge::Bottom) keep.bottom = _screenH;
                        else if (_cfg.edge == DockEdge::Top) keep.top = 0;
                        else if (_cfg.edge == DockEdge::Left) keep.left = 0;
                        else if (_cfg.edge == DockEdge::Right) keep.right = _screenW;

                        bool inside = (pt.x >= keep.left && pt.x <= keep.right && pt.y >= keep.top && pt.y <= keep.bottom);
                        if (inside) _leaveDockTick = 0;
                        else {
                            if (_leaveDockTick == 0) _leaveDockTick = now;
                            else if (now - _leaveDockTick >= 550) StartCollapse();
                        }
                    }
                    return 0;
                }

                if (wp == TID_BACKDROP) {
                    if (_state == DockState::Expanded && !_draggingDock) {
                        if (RebuildGlassSurface(false)) {
                            ComposeAndPresentExpanded();
                        }
                    }
                    return 0;
                }

                if (wp == TID_ANIM) {
                    bool active = false;

                    if (_state == DockState::Expanding) {
                        _expandT = std::min(1.0, _expandT + 0.10);
                        if (_expandT >= 0.999) {
                            _expandT = 1.0;
                            _state = DockState::Expanded;
                            TrimMemorySoon(1200);
                        } else active = true;
                    } else if (_state == DockState::Collapsing) {
                        _expandT = std::max(0.0, _expandT - 0.12);
                        if (_expandT <= 0.001) {
                            FinishCollapseToPill();
                            StopAnimTimer();
                            return 0;
                        } else active = true;
                    }

                    double targetGlow = _extDragOver ? 1.0 : 0.0;
                    if (std::fabs(targetGlow - _extDragGlow) > 0.02) {
                        _extDragGlow += (targetGlow - _extDragGlow) * 0.25;
                        active = true;
                    } else _extDragGlow = targetGlow;

                    double targetAnyHover = (_hoverIdx >= 0 && !_draggingDock && !_draggingIcon) ? 1.0 : 0.0;
                    if (std::fabs(targetAnyHover - _anyHoverT) > 0.01) {
                        _anyHoverT += (targetAnyHover - _anyHoverT) * 0.28;
                        active = true;
                    } else _anyHoverT = targetAnyHover;

                    for (int i = 0; i < (int)_store.items.size(); i++) {
                        auto& it = _store.items[i];
                        double targetH = (i == _hoverIdx) ? 1.0 : 0.0;
                        if (std::fabs(targetH - it.hoverScale) > 0.01) {
                            it.hoverScale += (targetH - it.hoverScale) * 0.30;
                            active = true;
                        } else it.hoverScale = targetH;
                        if (it.bounce > 0.01) {
                            it.bounce = std::max(0.0, it.bounce - 0.12);
                            active = true;
                        } else it.bounce = 0.0;
                    }

                    // Smooth X-Y axis morphing (liquid width/height + icon flow interpolation)
                    int targetW = 0, targetH = 0;
                    GetTargetPanelSize(targetW, targetH);
                    double targetOrient = _cfg.horizontal ? 1.0 : 0.0;
                    bool morphing = false;
                    if (std::fabs(targetW - _morphW) > 0.6) { _morphW += (targetW - _morphW) * 0.24; morphing = true; }
                    else _morphW = targetW;
                    if (std::fabs(targetH - _morphH) > 0.6) { _morphH += (targetH - _morphH) * 0.24; morphing = true; }
                    else _morphH = targetH;
                    if (std::fabs(targetOrient - _orientBlend) > 0.01) { _orientBlend += (targetOrient - _orientBlend) * 0.22; morphing = true; }
                    else _orientBlend = targetOrient;

                    if (morphing && _state != DockState::Hidden) {
                        active = true;
                        int oldCx = _panelX + _panelW / 2;
                        int oldCy = _panelY + _panelH / 2;
                        ComputeExpandedLayout();
                        if (_draggingDock) {
                            POINT curPt; GetCursorPos(&curPt);
                            _panelX = curPt.x - _panelW / 2;
                            _panelY = curPt.y - _panelH / 2;
                            if (_cfg.edge == DockEdge::Bottom) _panelY = _screenH - _panelH;
                            else if (_cfg.edge == DockEdge::Top) _panelY = 0;
                            else if (_cfg.edge == DockEdge::Left) _panelX = 0;
                            else if (_cfg.edge == DockEdge::Right) _panelX = _screenW - _panelW;
                            int mx = EdgeMargin();
                            _panelX = ClampI(_panelX, mx, _screenW - _panelW - mx);
                            _panelY = ClampI(_panelY, mx, _screenH - _panelH - mx);
                            _dragStartMouseX = curPt.x; _dragStartMouseY = curPt.y;
                            _dragStartPanelX = _panelX; _dragStartPanelY = _panelY;
                            _winX = _panelX - _panelOffX;
                            _winY = _panelY - _panelOffY;
                        } else if (_cfg.edge == DockEdge::None) {
                            _panelX = ClampI(oldCx - _panelW / 2, S(6), _screenW - _panelW - S(6));
                            _panelY = ClampI(oldCy - _panelH / 2, S(6), _screenH - _panelH - S(6));
                            _winX = _panelX - _panelOffX;
                            _winY = _panelY - _panelOffY;
                        }
                        RebuildGlassSurface(true);
                    }

                    if (_state != DockState::Hidden) ComposeAndPresentExpanded();
                    if (!active) StopAnimTimer();
                    return 0;
                }

                if (wp == TID_TRIM) {
                    KillTimer(hwnd, TID_TRIM);
                    PerformMemoryTrim();
                    return 0;
                }
                return 0;
            }

            case WM_DISPLAYCHANGE:
                _screenW = GetSystemMetrics(SM_CXSCREEN);
                _screenH = GetSystemMetrics(SM_CYSCREEN);
                _glass.InvalidateHash();
                ComputeExpandedLayout();
                if (_state == DockState::Hidden) PresentHiddenPill(true);
                else { RebuildGlassSurface(true); ComposeAndPresentExpanded(); }
                TrimMemorySoon(900);
                return 0;

            case WM_TRAY:
                if (lp == WM_RBUTTONUP || lp == WM_LBUTTONUP) {
                    POINT pt; GetCursorPos(&pt);
                    ShowContextMenu(pt.x, pt.y, -1);
                }
                return 0;

            case WM_CLOSE:
                DestroyWindow(hwnd);
                return 0;

            case WM_DESTROY:
                if (_dropTarget) {
                    RevokeDragDrop(hwnd);
                    _dropTarget->Release();
                    _dropTarget = nullptr;
                }
                _cfg.Save(_settingsPath);
                _store.Save(_itemsPath);
                RemoveTrayIcon();
                PostQuitMessage(0);
                return 0;
        }
        return DefWindowProcW(hwnd, msg, wp, lp);
    }

public:
    ~LiquidGlassDockApp() {
        RemoveTrayIcon();
        if (_fontTip) DeleteObject(_fontTip);
        if (_fontHint) DeleteObject(_fontHint);
        DisposeFrame();
    }

    int Run(HINSTANCE hInst) {
        _hInst = hInst;
        SetProcessDPIAware();

        wchar_t exeBuf[MAX_PATH]{};
        GetModuleFileNameW(nullptr, exeBuf, MAX_PATH);
        _exePath = exeBuf;
        size_t sl = _exePath.find_last_of(L"\\/");
        _dir = (sl != std::wstring::npos) ? _exePath.substr(0, sl + 1) : L"";
        _itemsPath = _dir + L"dock_items.json";
        _settingsPath = _dir + L"settings.json";

        HDC sdc = GetDC(nullptr);
        int dpi = GetDeviceCaps(sdc, LOGPIXELSX);
        ReleaseDC(nullptr, sdc);
        _dpi = dpi > 0 ? dpi / 96.0f : 1.0f;
        _screenW = GetSystemMetrics(SM_CXSCREEN);
        _screenH = GetSystemMetrics(SM_CYSCREEN);

        _curArrow = LoadCursorW(nullptr, IDC_ARROW);
        _curHand = LoadCursorW(nullptr, IDC_HAND);
        _curMove = LoadCursorW(nullptr, IDC_ARROW);

        _fontTip = _painter.MakeFont(L"Microsoft YaHei UI", S(11), 500);
        _fontHint = _painter.MakeFont(L"Microsoft YaHei UI", S(12), 500);

        _cfg.Load(_settingsPath);
        _store.Load(_itemsPath);
        for (auto& it : _store.items) LoadItemIcon(it);
        if (GetFileAttributesW(_settingsPath.c_str()) == INVALID_FILE_ATTRIBUTES) _cfg.Save(_settingsPath);
        if (GetFileAttributesW(_itemsPath.c_str()) == INVALID_FILE_ATTRIBUTES) _store.Save(_itemsPath);

        WNDCLASSEXW wc{};
        wc.cbSize = sizeof(wc);
        wc.style = CS_DBLCLKS;
        wc.lpfnWndProc = StaticWndProc;
        wc.hInstance = hInst;
        wc.hCursor = _curArrow;
        wc.lpszClassName = WndClassName;
        RegisterClassExW(&wc);

        DWORD exStyle = WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE;
        _hwnd = CreateWindowExW(exStyle, WndClassName, L"液态玻璃程序坞", WS_POPUP,
            0, 0, 100, 20, nullptr, nullptr, hInst, this);

        // Exclude this dock window from screen capture so BitBlt sees real screen backdrop cleanly!
        SetWindowDisplayAffinity(_hwnd, WDA_EXCLUDEFROMCAPTURE);

        // Register OLE IDropTarget for magnetic drag-in snap
        _dropTarget = new DockDropTarget(this);
        RegisterDragDrop(_hwnd, _dropTarget);

        AddTrayIcon();
        ComputeExpandedLayout();

        if (_cfg.autoHide && !_store.items.empty()) {
            FinishCollapseToPill();
            ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
        } else {
            ForceExpandNow();
            _leaveDockTick = GetTickCount64();
        }

        SetTimer(_hwnd, TID_POLL, 65, nullptr);
        TrimMemorySoon(900);

        MSG msg;
        while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
        return 0;
    }
};

// ---------- DockDropTarget Method Implementations ----------
HRESULT STDMETHODCALLTYPE DockDropTarget::DragEnter(IDataObject* pDataObj, DWORD, POINTL pt, DWORD* pdwEffect) {
    _hasFiles = HasHDrop(pDataObj);
    if (_hasFiles && _app) {
        *pdwEffect = DROPEFFECT_COPY;
        _app->OnExtDragEnter(pt.x, pt.y);
    } else {
        *pdwEffect = DROPEFFECT_NONE;
    }
    return S_OK;
}

HRESULT STDMETHODCALLTYPE DockDropTarget::DragOver(DWORD, POINTL pt, DWORD* pdwEffect) {
    if (_hasFiles && _app) {
        *pdwEffect = DROPEFFECT_COPY;
        _app->OnExtDragOver(pt.x, pt.y);
    } else {
        *pdwEffect = DROPEFFECT_NONE;
    }
    return S_OK;
}

HRESULT STDMETHODCALLTYPE DockDropTarget::DragLeave() {
    if (_hasFiles && _app) _app->OnExtDragLeave();
    _hasFiles = false;
    return S_OK;
}

HRESULT STDMETHODCALLTYPE DockDropTarget::Drop(IDataObject* pDataObj, DWORD, POINTL pt, DWORD* pdwEffect) {
    if (!_hasFiles || !_app || !pDataObj) {
        *pdwEffect = DROPEFFECT_NONE;
        return S_OK;
    }
    FORMATETC fmt{ CF_HDROP, nullptr, DVASPECT_CONTENT, -1, TYMED_HGLOBAL };
    STGMEDIUM stg{};
    if (SUCCEEDED(pDataObj->GetData(&fmt, &stg))) {
        HDROP hDrop = (HDROP)GlobalLock(stg.hGlobal);
        if (hDrop) {
            _app->OnExtDrop(hDrop, pt.x, pt.y);
            GlobalUnlock(stg.hGlobal);
        }
        ReleaseStgMedium(&stg);
        *pdwEffect = DROPEFFECT_COPY;
    } else {
        _app->OnExtDragLeave();
        *pdwEffect = DROPEFFECT_NONE;
    }
    _hasFiles = false;
    return S_OK;
}

int WINAPI wWinMain(HINSTANCE hInst, HINSTANCE, PWSTR, int) {
    HANDLE mutex = CreateMutexW(nullptr, TRUE, L"LiquidGlassDock_SingleInstance_v2");
    if (!mutex || GetLastError() == ERROR_ALREADY_EXISTS) {
        if (mutex) CloseHandle(mutex);
        return 0;
    }

    OleInitialize(nullptr);

    GdiplusStartupInput gsi;
    ULONG_PTR gdiToken = 0;
    GdiplusStartup(&gdiToken, &gsi, nullptr);

    int rc = 0;
    {
        LiquidGlassDockApp app;
        rc = app.Run(hInst);
    }

    GdiplusShutdown(gdiToken);
    OleUninitialize();
    CloseHandle(mutex);
    return rc;
}
