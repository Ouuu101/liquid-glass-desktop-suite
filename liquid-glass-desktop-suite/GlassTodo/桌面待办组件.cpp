// 桌面待办组件（纯原生 Win32 C++17 · 新拟态软浮雕 / 液态玻璃凹凸版）
// 严格遵循 neumorphic-tactile-ui 规范（与 GlassCalendar 视觉 1:1 统一）：
//   - 三套纯单色质感一键切换：奶白灰（Light Ceramic）/ 炭灰（Dark Charcoal）/ 液态玻璃凹凸（Liquid Glass Hybrid）
//   - 统一 135° 左上光源：32px SDF 抗锯齿圆角 + 零白色外光晕纯黑柔和底影 + 8 层内裁切深邃凹槽 + 7 层双方向凸起浮雕
//   - 纯粹单色设计（无任何多余彩色点缀），默认标题 "To do list"
//   - 触感微动效：进度数字 380ms 两段式呼吸切换、复选框 280ms 凹凸弹跳、60fps 惯性滚轮（静止即停计时器，0% 空闲 CPU）
//   - 面板凹槽内横线原位填写（零弹窗！原生 IME 中文输入法跟随、回车连录、Ctrl+V 多行粘贴、双击原位编辑）
//   - 纯原生 C++17，零 .NET CLR，空闲自动释放壁纸缓存并回收工作集，内存占用远低于 5 MB

#define UNICODE
#define _UNICODE
#define NOMINMAX
#define WIN32_LEAN_AND_MEAN

#include <windows.h>
#include <shellapi.h>
#include <imm.h>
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
#pragma comment(lib, "advapi32.lib")
#pragma comment(lib, "imm32.lib")
#pragma comment(lib, "gdiplus.lib")

using namespace Gdiplus;

// ---------- UTF-8 / UTF-16 & JSON Helpers ----------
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
        else if (c < 0x20) { char buf[8]; std::snprintf(buf, sizeof(buf), "\\u%04x", c); out += buf; }
        else out.push_back((char)c);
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

struct JsonParser {
    const std::string& s;
    size_t pos = 0;
    JsonParser(const std::string& src) : s(src) {}
    void SkipWs() { while (pos < s.size() && (s[pos] == ' ' || s[pos] == '\t' || s[pos] == '\r' || s[pos] == '\n')) pos++; }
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
                        char h = s[pos++]; cp <<= 4;
                        if (h >= '0' && h <= '9') cp |= (h - '0');
                        else if (h >= 'a' && h <= 'f') cp |= (h - 'a' + 10);
                        else if (h >= 'A' && h <= 'F') cp |= (h - 'A' + 10);
                    }
                    out += WideToUtf8(std::wstring(1, (wchar_t)cp));
                }
            } else out.push_back(c);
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
        if (c == '\"') ParseStringRaw();
        else if (c == '{') { pos++; while (pos < s.size()) { if (Match('}')) break; ParseStringRaw(); Match(':'); SkipValue(); Match(','); } }
        else if (c == '[') { pos++; while (pos < s.size()) { if (Match(']')) break; SkipValue(); Match(','); } }
        else while (pos < s.size() && s[pos] != ',' && s[pos] != '}' && s[pos] != ']' && s[pos] != ' ' && s[pos] != '\n' && s[pos] != '\r') pos++;
    }
};

// ---------- Math & Easing Helpers ----------
static inline int ClampI(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
static inline double Clamp01(double v) { return v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v); }
static inline double ClampD(double v, double lo, double hi) { return v < lo ? lo : (v > hi ? hi : v); }

static inline double EaseOutCubic(double t) {
    if (t <= 0.0) return 0.0;
    if (t >= 1.0) return 1.0;
    double u = 1.0 - t;
    return 1.0 - u * u * u;
}

static inline double EaseInOutCubic(double t) {
    if (t <= 0.0) return 0.0;
    if (t >= 1.0) return 1.0;
    return t < 0.5 ? 4.0 * t * t * t : 1.0 - std::pow(-2.0 * t + 2.0, 3.0) / 2.0;
}

static inline double EaseOutBack(double t) {
    if (t <= 0.0) return 0.0;
    if (t >= 1.0) return 1.0;
    const double c1 = 1.50, c3 = c1 + 1.0;
    double u = t - 1.0;
    return 1.0 + c3 * u * u * u + c1 * u * u;
}

static inline Color LightenColor(Color c, int d) {
    return Color(c.GetA(), (BYTE)ClampI((int)c.GetR() + d, 0, 255), (BYTE)ClampI((int)c.GetG() + d, 0, 255), (BYTE)ClampI((int)c.GetB() + d, 0, 255));
}

static inline Color WithAlpha(Color c, int a) {
    return Color((BYTE)ClampI(a, 0, 255), c.GetR(), c.GetG(), c.GetB());
}

// ---------- Neumorphic Monochrome Palettes (No Extra Accent Colors) ----------
struct NeuPalette {
    bool isGlass = false;
    bool isDark = false;
    Color cardTop, cardBot;
    Color troughFill, innerDark, innerLight;
    Color raisedTop, raisedBot, raisedDark, raisedLight;
    Color inkPrimary, inkSecondary, inkTertiary;
    Color checkFill, checkMark;

    static NeuPalette Light() {
        NeuPalette p;
        p.isGlass = false; p.isDark = false;
        p.cardTop = Color(255, 236, 240, 244);
        p.cardBot = Color(255, 224, 230, 236);
        p.troughFill = Color(255, 214, 221, 229);
        p.innerDark = Color(255, 162, 174, 189);
        p.innerLight = Color(255, 255, 255, 255);
        p.raisedTop = Color(255, 249, 251, 253);
        p.raisedBot = Color(255, 226, 232, 239);
        p.raisedDark = Color(255, 160, 173, 189);
        p.raisedLight = Color(255, 255, 255, 255);
        p.inkPrimary = Color(255, 32, 37, 44);
        p.inkSecondary = Color(255, 108, 117, 130);
        p.inkTertiary = Color(255, 146, 156, 170);
        p.checkFill = Color(255, 44, 50, 60);
        p.checkMark = Color(255, 248, 250, 252);
        return p;
    }

    static NeuPalette Dark() {
        NeuPalette p;
        p.isGlass = false; p.isDark = true;
        p.cardTop = Color(255, 44, 48, 55);
        p.cardBot = Color(255, 32, 35, 41);
        p.troughFill = Color(255, 24, 27, 32);
        p.innerDark = Color(255, 9, 11, 14);
        p.innerLight = Color(255, 64, 70, 81);
        p.raisedTop = Color(255, 58, 63, 73);
        p.raisedBot = Color(255, 37, 41, 48);
        p.raisedDark = Color(255, 10, 12, 16);
        p.raisedLight = Color(255, 74, 81, 94);
        p.inkPrimary = Color(255, 240, 243, 248);
        p.inkSecondary = Color(255, 156, 164, 178);
        p.inkTertiary = Color(255, 102, 110, 124);
        p.checkFill = Color(255, 228, 233, 240);
        p.checkMark = Color(255, 24, 27, 32);
        return p;
    }

    static NeuPalette GlassDark() {
        NeuPalette p;
        p.isGlass = true; p.isDark = true;
        p.troughFill = Color(62, 10, 14, 22);
        p.innerDark = Color(135, 0, 0, 0);
        p.innerLight = Color(68, 255, 255, 255);
        p.raisedTop = Color(88, 255, 255, 255);
        p.raisedBot = Color(46, 255, 255, 255);
        p.raisedDark = Color(95, 0, 0, 0);
        p.raisedLight = Color(120, 255, 255, 255);
        p.inkPrimary = Color(255, 255, 255, 255);
        p.inkSecondary = Color(205, 255, 255, 255);
        p.inkTertiary = Color(145, 255, 255, 255);
        p.checkFill = Color(242, 255, 255, 255);
        p.checkMark = Color(255, 22, 28, 36);
        return p;
    }

    static NeuPalette GlassLight() {
        NeuPalette p;
        p.isGlass = true; p.isDark = false;
        p.troughFill = Color(52, 20, 30, 45);
        p.innerDark = Color(75, 15, 25, 40);
        p.innerLight = Color(135, 255, 255, 255);
        p.raisedTop = Color(158, 255, 255, 255);
        p.raisedBot = Color(105, 255, 255, 255);
        p.raisedDark = Color(62, 20, 32, 48);
        p.raisedLight = Color(190, 255, 255, 255);
        p.inkPrimary = Color(255, 16, 20, 28);
        p.inkSecondary = Color(200, 20, 26, 36);
        p.inkTertiary = Color(138, 24, 30, 42);
        p.checkFill = Color(235, 24, 28, 36);
        p.checkMark = Color(255, 250, 252, 255);
        return p;
    }
};

// ---------- Data & Settings ----------
struct WidgetSettings {
    int x = INT_MIN;
    int y = INT_MIN;
    int w = 360;
    int h = 440;
    std::wstring style = L"light"; // "light" | "dark" | "liquid"
    int fontSize = 15;             // 12..22
    bool autostart = false;
    bool dailyReset = false;

    void Load(const std::wstring& path) {
        std::string raw = ReadFileUtf8(path);
        if (raw.empty()) return;
        JsonParser p(raw);
        if (!p.Match('{')) return;
        while (p.pos < raw.size() && !p.Match('}')) {
            std::string k = p.ParseStringRaw();
            p.Match(':');
            if (k == "x") x = (int)std::llround(p.ParseNumber(INT_MIN));
            else if (k == "y") y = (int)std::llround(p.ParseNumber(INT_MIN));
            else if (k == "w") w = std::clamp((int)std::llround(p.ParseNumber(360)), 260, 760);
            else if (k == "h") h = std::clamp((int)std::llround(p.ParseNumber(440)), 220, 960);
            else if (k == "style") {
                std::string v = p.ParseStringRaw();
                if (v == "dark" || v == "liquid" || v == "light") style = Utf8ToWide(v);
                else style = L"light";
            }
            else if (k == "font_size") fontSize = std::clamp((int)std::llround(p.ParseNumber(15)), 12, 22);
            else if (k == "autostart") autostart = p.ParseBool(false);
            else if (k == "daily_reset") dailyReset = p.ParseBool(false);
            else p.SkipValue();
            p.Match(',');
        }
    }

    void Save(const std::wstring& path) const {
        std::ostringstream os;
        os << "{\"x\":" << x << ",\"y\":" << y << ",\"w\":" << w << ",\"h\":" << h
           << ",\"style\":\"" << WideToUtf8(style)
           << "\",\"font_size\":" << fontSize
           << ",\"autostart\":" << (autostart ? "true" : "false")
           << ",\"daily_reset\":" << (dailyReset ? "true" : "false") << "}";
        WriteFileUtf8(path, os.str());
    }
};

struct TodoItem {
    std::wstring id;
    std::wstring text;
    bool done = false;
    double animT = 1.0; // 0..1 check/uncheck transition
};

static std::wstring TodayDateString() {
    SYSTEMTIME st{};
    GetLocalTime(&st);
    wchar_t buf[16];
    std::swprintf(buf, 16, L"%04d-%02d-%02d", st.wYear, st.wMonth, st.wDay);
    return buf;
}

static std::wstring MakeSimpleId() {
    static uint64_t seq = 1;
    wchar_t buf[32];
    std::swprintf(buf, 32, L"%llx_%llx", (unsigned long long)GetTickCount64(), (unsigned long long)(seq++));
    return buf;
}

struct TodoData {
    std::wstring title = L"To do list";
    std::wstring lastResetDate;
    std::vector<TodoItem> items;

    int DoneCount() const {
        int n = 0;
        for (const auto& it : items) if (it.done) n++;
        return n;
    }

    void Load(const std::wstring& path) {
        items.clear();
        lastResetDate = TodayDateString();
        std::string raw = ReadFileUtf8(path);
        if (raw.empty()) return;
        JsonParser p(raw);
        if (!p.Match('{')) return;
        while (p.pos < raw.size() && !p.Match('}')) {
            std::string k = p.ParseStringRaw();
            p.Match(':');
            if (k == "title") {
                std::wstring t = TrimW(Utf8ToWide(p.ParseStringRaw()));
                if (!t.empty()) title = t;
            } else if (k == "last_reset_date") {
                std::wstring d = TrimW(Utf8ToWide(p.ParseStringRaw()));
                if (!d.empty()) lastResetDate = d;
            } else if (k == "items") {
                if (p.Match('[')) {
                    while (p.pos < raw.size() && !p.Match(']')) {
                        if (p.Match('{')) {
                            TodoItem it;
                            while (p.pos < raw.size() && !p.Match('}')) {
                                std::string ik = p.ParseStringRaw();
                                p.Match(':');
                                if (ik == "id") it.id = Utf8ToWide(p.ParseStringRaw());
                                else if (ik == "text") it.text = TrimW(Utf8ToWide(p.ParseStringRaw()));
                                else if (ik == "done") it.done = p.ParseBool(false);
                                else p.SkipValue();
                                p.Match(',');
                            }
                            if (!it.text.empty()) {
                                if (it.id.empty()) it.id = MakeSimpleId();
                                it.animT = 1.0;
                                items.push_back(std::move(it));
                            }
                        } else p.SkipValue();
                        p.Match(',');
                    }
                } else p.SkipValue();
            } else p.SkipValue();
            p.Match(',');
        }
    }

    void Save(const std::wstring& path) const {
        std::ostringstream os;
        os << "{\"title\":\"" << JsonEscape(title)
           << "\",\"last_reset_date\":\"" << JsonEscape(lastResetDate)
           << "\",\"items\":[";
        for (size_t i = 0; i < items.size(); i++) {
            if (i > 0) os << ",";
            os << "{\"id\":\"" << JsonEscape(items[i].id)
               << "\",\"text\":\"" << JsonEscape(items[i].text)
               << "\",\"done\":" << (items[i].done ? "true" : "false") << "}";
        }
        os << "]}";
        WriteFileUtf8(path, os.str());
    }
};

// ---------- Optical SDF & Neumorphic Card Surface Engine ----------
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
            uint32_t c = src[ClampI(i, 0, h - 1) * w + x];
            sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255;
        }
        for (int y = 0; y < h; y++) {
            dst[y * w + x] = 0xFF000000u | ((uint32_t)(sr / d) << 16) | ((uint32_t)(sg / d) << 8) | (uint32_t)(sb / d);
            uint32_t cOut = src[ClampI(y - r, 0, h - 1) * w + x];
            uint32_t cIn = src[ClampI(y + r + 1, 0, h - 1) * w + x];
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

// Halo-free solid Neumorphic card base (identical to GlassCalendar FillCardBase)
static void FillNeumorphicCardBase(uint32_t* dst, int fw, int fh, int pad, int pw, int ph, int radius, float dpi, const NeuPalette& pal) {
    double hw = pw * 0.5, hh = ph * 0.5;
    double cTopR = pal.cardTop.GetR(), cTopG = pal.cardTop.GetG(), cTopB = pal.cardTop.GetB();
    double cBotR = pal.cardBot.GetR(), cBotG = pal.cardBot.GetG(), cBotB = pal.cardBot.GetB();
    double maxShA = pal.isDark ? 0.34 : 0.22;
    double shOff = 5.0 * dpi;
    double shSpread = 13.0 * dpi;

    for (int y = 0; y < fh; y++) {
        uint32_t* row = dst + (size_t)y * fw;
        double py = y + 0.5 - pad - hh;
        double gy = Clamp01((double)(y - pad) / std::max(1, ph));
        for (int x = 0; x < fw; x++) {
            double px = x + 0.5 - pad - hw;
            double nx = 0, ny = 0;
            double dist = RoundedRectDistNorm(px, py, hw, hh, radius, nx, ny);
            if (dist >= 0.0) {
                double gx = Clamp01((double)(x - pad) / std::max(1, pw));
                double t = gx * 0.30 + gy * 0.70;
                double r = cTopR + (cBotR - cTopR) * t;
                double g = cTopG + (cBotG - cTopG) * t;
                double b = cTopB + (cBotB - cTopB) * t;
                if (dist < 1.5) {
                    double dir = (-nx - ny) * 0.7071;
                    if (dir > 0.0) {
                        double rim = (1.0 - dist / 1.5) * dir * (pal.isDark ? 0.16 : 0.55);
                        r = r * (1.0 - rim) + 255.0 * rim;
                        g = g * (1.0 - rim) + 255.0 * rim;
                        b = b * (1.0 - rim) + 255.0 * rim;
                    } else {
                        double rim = (1.0 - dist / 1.5) * (-dir) * (pal.isDark ? 0.22 : 0.08);
                        r *= (1.0 - rim); g *= (1.0 - rim); b *= (1.0 - rim);
                    }
                }
                row[x] = 0xFF000000u | ((uint32_t)ClampI((int)r, 0, 255) << 16) | ((uint32_t)ClampI((int)g, 0, 255) << 8) | (uint32_t)ClampI((int)b, 0, 255);
                continue;
            }

            // Clean pure-black downward drop shadow (ZERO outer white halo!)
            double dSh = RoundedRectDist(px, py - shOff, hw, hh, radius);
            int sa = 0;
            if (dSh >= 0.0) sa = (int)(maxShA * 255.0);
            else if (dSh > -shSpread) {
                double u = 1.0 + dSh / shSpread;
                sa = (int)(u * u * u * maxShA * 255.0);
            }

            if (dist > -1.0) {
                double ca = 1.0 + dist;
                double gx = Clamp01((double)(x - pad) / std::max(1, pw));
                double t = gx * 0.30 + gy * 0.70;
                double cr = cTopR + (cBotR - cTopR) * t;
                double cg = cTopG + (cBotG - cTopG) * t;
                double cb = cTopB + (cBotB - cTopB) * t;
                int caI = (int)(ca * 255.0);
                int outA = caI + sa * (255 - caI) / 255;
                row[x] = ((uint32_t)outA << 24) | ((uint32_t)ClampI((int)(cr * ca), 0, 255) << 16) | ((uint32_t)ClampI((int)(cg * ca), 0, 255) << 8) | (uint32_t)ClampI((int)(cb * ca), 0, 255);
            } else {
                row[x] = (uint32_t)sa << 24;
            }
        }
    }
}

// 8-layer clipped recessed trough (identical to GlassCalendar DrawRecessed)
static void DrawRecessed(Graphics& g, const RectF& rc, float radius, const NeuPalette& pal, float scale = 1.0f) {
    GraphicsPath path;
    AddRoundedRectPath(path, rc.X, rc.Y, rc.Width, rc.Height, radius);
    SolidBrush fill(pal.troughFill);
    g.FillPath(&fill, &path);

    Region oldClip;
    g.GetClip(&oldClip);
    g.SetClip(&path, CombineModeIntersect);

    int steps = pal.isGlass ? 5 : 8;
    for (int i = steps; i >= 1; i--) {
        float w = i * (pal.isGlass ? 2.0f : 2.3f) * scale;
        float ratio = (float)(steps - i + 1) / (float)steps;
        int aDark = (int)(pal.isGlass ? (10 + ratio * 38) : (18 + ratio * 66));
        int aLight = (int)(pal.isGlass ? (8 + ratio * 28) : (16 + ratio * 62));
        Pen pDark(WithAlpha(pal.innerDark, aDark), w);
        Pen pLight(WithAlpha(pal.innerLight, aLight), w);
        GraphicsPath dp, lp;
        AddRoundedRectPath(dp, rc.X + i * 0.72f * scale, rc.Y + i * 0.85f * scale, rc.Width, rc.Height, radius);
        AddRoundedRectPath(lp, rc.X - i * 0.62f * scale, rc.Y - i * 0.70f * scale, rc.Width, rc.Height, radius);
        g.DrawPath(&pDark, &dp);
        g.DrawPath(&pLight, &lp);
    }
    g.SetClip(&oldClip, CombineModeReplace);

    Pen rim(WithAlpha(pal.innerLight, pal.isGlass ? 52 : (pal.isDark ? 40 : 120)), 0.9f);
    g.DrawPath(&rim, &path);
}

// 7-layer dual-direction raised pill / button (identical to GlassCalendar DrawRaised)
static void DrawRaised(Graphics& g, const RectF& rc, float radius, const NeuPalette& pal, bool hovered = false, float depthScale = 1.0f) {
    int steps = pal.isGlass ? 5 : 7;
    for (int i = steps; i >= 1; i--) {
        float ratio = (float)(steps - i + 1) / (float)steps;
        int aDark = (int)(pal.isGlass ? (8 + ratio * 32) : (14 + ratio * 54));
        int aLight = (int)(pal.isGlass ? (6 + ratio * 22) : (12 + ratio * 48));
        SolidBrush brD(WithAlpha(pal.raisedDark, aDark));
        SolidBrush brL(WithAlpha(pal.raisedLight, aLight));
        GraphicsPath dp, lp;
        AddRoundedRectPath(dp, rc.X + i * 0.90f * depthScale, rc.Y + i * 1.15f * depthScale, rc.Width, rc.Height, radius);
        AddRoundedRectPath(lp, rc.X - i * 0.68f * depthScale, rc.Y - i * 0.75f * depthScale, rc.Width, rc.Height, radius);
        g.FillPath(&brD, &dp);
        if (!pal.isGlass || !pal.isDark) g.FillPath(&brL, &lp);
    }
    GraphicsPath path;
    AddRoundedRectPath(path, rc.X, rc.Y, rc.Width, rc.Height, radius);
    LinearGradientBrush br(rc,
        hovered ? LightenColor(pal.raisedTop, 8) : pal.raisedTop,
        hovered ? LightenColor(pal.raisedBot, 5) : pal.raisedBot, 55.0f);
    g.FillPath(&br, &path);
    Pen rim(WithAlpha(pal.raisedLight, pal.isGlass ? 115 : (pal.isDark ? 55 : 190)), 1.0f);
    g.DrawPath(&rim, &path);
}

class WallpaperSampler {
    std::vector<uint32_t> _pixels;
    int _bw = 0, _bh = 0, _screenW = 1920, _screenH = 1080;
    uint32_t _solid = 0xFF1A222E;
    std::wstring _lastSig;

    static std::wstring RegGetStr(HKEY root, const wchar_t* sub, const wchar_t* val) {
        HKEY k = nullptr;
        if (RegOpenKeyExW(root, sub, 0, KEY_READ, &k) != ERROR_SUCCESS) return L"";
        wchar_t buf[1024]{};
        DWORD sz = sizeof(buf), type = 0;
        std::wstring res;
        if (RegQueryValueExW(k, val, nullptr, &type, (LPBYTE)buf, &sz) == ERROR_SUCCESS && type == REG_SZ) res = buf;
        RegCloseKey(k);
        return res;
    }

    static bool GetFileInfoSimple(const std::wstring& path, uint64_t& mtime, uint64_t& size) {
        WIN32_FILE_ATTRIBUTE_DATA fad{};
        if (!GetFileAttributesExW(path.c_str(), GetFileExInfoStandard, &fad)) return false;
        mtime = ((uint64_t)fad.ftLastWriteTime.dwHighDateTime << 32) | fad.ftLastWriteTime.dwLowDateTime;
        size = ((uint64_t)fad.nFileSizeHigh << 32) | fad.nFileSizeLow;
        return true;
    }

    static std::wstring ReadMeta(std::wstring& regPath, std::wstring& style, std::wstring& bg, std::wstring& chosen) {
        regPath = RegGetStr(HKEY_CURRENT_USER, L"Control Panel\\Desktop", L"WallPaper");
        style = RegGetStr(HKEY_CURRENT_USER, L"Control Panel\\Desktop", L"WallpaperStyle");
        if (style.empty()) style = L"10";
        bg = RegGetStr(HKEY_CURRENT_USER, L"Control Panel\\Colors", L"Background");

        wchar_t appData[MAX_PATH]{};
        GetEnvironmentVariableW(L"APPDATA", appData, MAX_PATH);
        std::wstring transcoded = std::wstring(appData) + L"\\Microsoft\\Windows\\Themes\\TranscodedWallpaper";

        uint64_t tM = 0, tS = 0, rM = 0, rS = 0;
        bool hasT = GetFileInfoSimple(transcoded, tM, tS);
        bool hasR = !regPath.empty() && GetFileInfoSimple(regPath, rM, rS);
        if (hasT && hasR) chosen = (tM >= rM) ? transcoded : regPath;
        else if (hasT) chosen = transcoded;
        else if (hasR) chosen = regPath;
        else chosen.clear();

        uint64_t cm = 0, cs = 0;
        if (!chosen.empty()) GetFileInfoSimple(chosen, cm, cs);
        return regPath + L"|" + style + L"|" + bg + L"|" + chosen + L"|" + std::to_wstring(cm) + L"|" + std::to_wstring(cs);
    }

public:
    bool HasChanged() const {
        std::wstring rp, st, bg, ch;
        return ReadMeta(rp, st, bg, ch) != _lastSig;
    }

    void ReleaseCache() {
        std::vector<uint32_t>().swap(_pixels);
        _bw = 0; _bh = 0;
    }

    void EnsureLoaded(int screenW, int screenH) {
        if (!_pixels.empty() && _screenW == screenW && _screenH == screenH) return;
        Reload(screenW, screenH);
    }

    void Reload(int screenW, int screenH) {
        _screenW = std::max(1, screenW);
        _screenH = std::max(1, screenH);
        int tw = std::max(1, (int)std::llround(_screenW * 0.40));
        int th = std::max(1, (int)std::llround(_screenH * 0.40));

        std::wstring rp, style, bg, chosen;
        _lastSig = ReadMeta(rp, style, bg, chosen);

        if (!chosen.empty()) {
            Bitmap src(chosen.c_str());
            if (src.GetLastStatus() == Ok && src.GetWidth() > 0 && src.GetHeight() > 0) {
                Bitmap scaled(tw, th, PixelFormat32bppARGB);
                Graphics g(&scaled);
                g.SetInterpolationMode(InterpolationModeHighQualityBilinear);
                g.SetPixelOffsetMode(PixelOffsetModeHighQuality);
                if (style == L"2") g.DrawImage(&src, Rect(0, 0, tw, th));
                else {
                    double s = std::max((double)tw / src.GetWidth(), (double)th / src.GetHeight());
                    int cw = std::min((int)src.GetWidth(), (int)std::llround(tw / s));
                    int ch = std::min((int)src.GetHeight(), (int)std::llround(th / s));
                    g.DrawImage(&src, Rect(0, 0, tw, th), ((int)src.GetWidth() - cw) / 2, ((int)src.GetHeight() - ch) / 2, cw, ch, UnitPixel);
                }
                BitmapData bd{};
                Rect rc(0, 0, tw, th);
                if (scaled.LockBits(&rc, ImageLockModeRead, PixelFormat32bppARGB, &bd) == Ok) {
                    _pixels.resize((size_t)tw * th);
                    for (int y = 0; y < th; y++)
                        std::memcpy(&_pixels[(size_t)y * tw], (const uint8_t*)bd.Scan0 + y * bd.Stride, (size_t)tw * 4);
                    scaled.UnlockBits(&bd);
                    _bw = tw; _bh = th;
                    return;
                }
            }
        }

        ReleaseCache();
        if (!bg.empty()) {
            int r = 26, g = 34, b = 46;
            if (std::swscanf(bg.c_str(), L"%d %d %d", &r, &g, &b) == 3)
                _solid = 0xFF000000u | ((uint32_t)ClampI(r, 0, 255) << 16) | ((uint32_t)ClampI(g, 0, 255) << 8) | (uint32_t)ClampI(b, 0, 255);
        }
    }

    void RenderLiquidCard(uint32_t* dst, int fw, int fh, int pad, int pw, int ph, int panelX, int panelY, int radius, float dpi, double& avgLuma) {
        EnsureLoaded(_screenW, _screenH);
        std::vector<uint32_t> card((size_t)pw * ph);
        if (_pixels.empty()) {
            std::fill(card.begin(), card.end(), _solid);
        } else {
            double sx = (double)_bw / _screenW, sy = (double)_bh / _screenH;
            for (int y = 0; y < ph; y++) {
                double fy = (panelY + y) * sy;
                int y0 = ClampI((int)std::floor(fy), 0, _bh - 1), y1 = ClampI(y0 + 1, 0, _bh - 1);
                double wy = Clamp01(fy - y0);
                int row0 = y0 * _bw, row1 = y1 * _bw;
                for (int x = 0; x < pw; x++) {
                    double fx = (panelX + x) * sx;
                    int x0 = ClampI((int)std::floor(fx), 0, _bw - 1), x1 = ClampI(x0 + 1, 0, _bw - 1);
                    double wx = Clamp01(fx - x0);
                    card[(size_t)y * pw + x] = Bilerp(_pixels[row0 + x0], _pixels[row0 + x1], _pixels[row1 + x0], _pixels[row1 + x1], wx, wy);
                }
            }
        }

        std::vector<uint32_t> blur = card, tmp((size_t)pw * ph);
        int blurR = std::max(2, (int)std::llround(3.0 * dpi));
        BoxBlurH(blur, tmp, pw, ph, blurR);
        BoxBlurV(tmp, blur, pw, ph, blurR);

        double hw = pw * 0.5, hh = ph * 0.5;
        double band = 15.0 * dpi, dispPeak = 10.5 * dpi;
        double lumaSum = 0; int lumaCnt = 0;
        for (int y = 0; y < ph; y += 2) {
            for (int x = 0; x < pw; x += 2) {
                if (RoundedRectDist(x + 0.5 - hw, y + 0.5 - hh, hw, hh, radius) >= band) {
                    uint32_t c = blur[(size_t)y * pw + x];
                    lumaSum += (0.2126 * ((c >> 16) & 255) + 0.7152 * ((c >> 8) & 255) + 0.0722 * (c & 255)) / 255.0;
                    lumaCnt++;
                }
            }
        }
        avgLuma = lumaCnt > 0 ? lumaSum / lumaCnt : 0.35;
        bool isDark = avgLuma < 0.52;
        double sheenPeak = isDark ? 0.11 : 0.17;

        for (int y = 0; y < ph; y++) {
            double py = y + 0.5 - hh, topRatio = (double)y / ph;
            for (int x = 0; x < pw; x++) {
                double px = x + 0.5 - hw, nx = 0, ny = 0;
                double dist = RoundedRectDistNorm(px, py, hw, hh, radius, nx, ny);
                if (dist < -1.0) { card[(size_t)y * pw + x] = 0; continue; }

                double r, g, b;
                if (dist < band && dist >= 0) {
                    double t = 1.0 - dist / band, s = t * t * (3.0 - 2.0 * t), disp = s * dispPeak;
                    uint32_t cR = SampleBilinear(blur, pw, ph, x - nx * disp * 0.90, y - ny * disp * 0.90);
                    uint32_t cG = SampleBilinear(blur, pw, ph, x - nx * disp * 1.05, y - ny * disp * 1.05);
                    uint32_t cB = SampleBilinear(blur, pw, ph, x - nx * disp * 1.22, y - ny * disp * 1.22);
                    r = (cR >> 16) & 255; g = (cG >> 8) & 255; b = cB & 255;
                } else {
                    uint32_t c = blur[(size_t)y * pw + x];
                    r = (c >> 16) & 255; g = (c >> 8) & 255; b = c & 255;
                }

                double lum = 0.2126 * r + 0.7152 * g + 0.0722 * b;
                r = lum + (r - lum) * 1.22; g = lum + (g - lum) * 1.22; b = lum + (b - lum) * 1.22;

                if (topRatio < 0.34) {
                    double sh = 1.0 - topRatio / 0.34;
                    sh = sh * sh * sheenPeak;
                    r = r * (1.0 - sh) + 255.0 * sh; g = g * (1.0 - sh) + 255.0 * sh; b = b * (1.0 - sh) + 255.0 * sh;
                }
                if (dist < 10.0 * dpi && dist >= 0 && ny > 0.3) {
                    double sh = (1.0 - dist / (10.0 * dpi)) * ny * (isDark ? 0.20 : 0.12);
                    r *= (1.0 - sh); g *= (1.0 - sh); b *= (1.0 - sh);
                }
                double dir = (-nx - ny) * 0.7071;
                if (dist >= 2.0 && dist < 5.5) {
                    double bv = 1.0 - std::fabs(dist - 3.5) / 2.0;
                    if (bv > 0) {
                        double bevel = bv * bv * (dir > 0 ? 0.15 : 0.07);
                        r = r * (1.0 - bevel) + 255.0 * bevel; g = g * (1.0 - bevel) + 255.0 * bevel; b = b * (1.0 - bevel) + 255.0 * bevel;
                    }
                }
                if (dist >= 0 && dist < 2.0) {
                    double spec = dir > 0 ? (0.42 + 0.54 * dir) : (0.18 + 0.36 * (-dir));
                    double edge = 1.0 - dist / 2.0;
                    edge = edge * edge * spec;
                    r = r * (1.0 - edge) + 255.0 * edge; g = g * (1.0 - edge) + 255.0 * edge; b = b * (1.0 - edge) + 255.0 * edge;
                }
                int aa = dist < 0 ? (int)(Clamp01(1.0 + dist) * 255) : 255;
                card[(size_t)y * pw + x] = Premul(aa, ClampI((int)r, 0, 255), ClampI((int)g, 0, 255), ClampI((int)b, 0, 255));
            }
        }

        // Halo-free tight downward shadow
        double maxShA = isDark ? 0.34 : 0.22;
        double shOff = 5.0 * dpi, shSpread = 13.0 * dpi;
        for (int y = 0; y < fh; y++) {
            int cy = y - pad;
            double pySh = y - (pad + shOff) + 0.5 - hh;
            uint32_t* row = dst + (size_t)y * fw;
            for (int x = 0; x < fw; x++) {
                int cx = x - pad;
                double dSh = RoundedRectDist(x + 0.5 - pad - hw, pySh, hw, hh, radius);
                int sa = 0;
                if (dSh >= 0.0) sa = (int)(maxShA * 255.0);
                else if (dSh > -shSpread) { double u = 1.0 + dSh / shSpread; sa = (int)(u * u * u * maxShA * 255.0); }

                if (cx >= 0 && cx < pw && cy >= 0 && cy < ph) {
                    uint32_t c = card[(size_t)cy * pw + cx];
                    int ca = (int)((c >> 24) & 255);
                    if (ca == 255) { row[x] = c; continue; }
                    if (ca == 0) { row[x] = (uint32_t)sa << 24; continue; }
                    int outA = ca + sa * (255 - ca) / 255;
                    row[x] = ((uint32_t)outA << 24) | (c & 0x00FFFFFFu);
                } else {
                    row[x] = (uint32_t)sa << 24;
                }
            }
        }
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

    void DrawTextOver(uint32_t* dstBuf, int bw, int bh, const std::wstring& text, HFONT font, RECT rc, Color col, UINT fmt, Color shadowCol, int shadowOffY) {
        if (text.empty() || col.GetA() == 0) return;
        if (shadowCol.GetA() > 0 && shadowOffY != 0) {
            RECT sh = rc; sh.top += shadowOffY; sh.bottom += shadowOffY;
            DrawCore(dstBuf, bw, bh, text, font, sh, shadowCol, fmt);
        }
        DrawCore(dstBuf, bw, bh, text, font, rc, col, fmt);
    }

private:
    void DrawCore(uint32_t* dstBuf, int bw, int bh, const std::wstring& text, HFONT font, RECT rc, Color col, UINT fmt) {
        EnsureSize(bw, bh);
        int x0 = std::max(0, (int)rc.left), y0 = std::max(0, (int)rc.top);
        int x1 = std::min(bw, (int)rc.right), y1 = std::min(bh, (int)rc.bottom);
        if (x1 <= x0 || y1 <= y0) return;

        for (int y = y0; y < y1; y++)
            std::memset(_bits + (size_t)y * _w + x0, 0, (size_t)(x1 - x0) * 4);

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

// ---------- Layout & Edit Structures ----------
enum class EditMode { None, NewItem, EditItem, EditTitle };

struct WrappedLine {
    std::wstring text;
    int startIndex = 0;
    int length = 0;
    int y = 0;
    int width = 0;
};

struct TodoRowLayout {
    int index = -1;
    int top = 0;
    int height = 0;
    RECT cbRect{};
    RECT editRect{};
    RECT delRect{};
    std::vector<WrappedLine> lines;
    int Bottom() const { return top + height; }
};

static bool PtInRc(const RECT& r, int x, int y) {
    return x >= r.left && x < r.right && y >= r.top && y < r.bottom;
}

// ---------- Main Native Neumorphic Todo Widget ----------
class TodoWidgetApp {
    static constexpr const wchar_t* WndClassName = L"NeuTactileTodoWidgetCpp_v4";
    static constexpr const wchar_t* AutostartKey = L"Software\\Microsoft\\Windows\\CurrentVersion\\Run";
    static constexpr const wchar_t* AutostartName = L"DesktopTodoWidget";
    static constexpr UINT WM_TRAY = WM_APP + 1;
    static constexpr UINT_PTR TID_ANIM = 1;
    static constexpr UINT_PTR TID_WATCH = 2;
    static constexpr UINT_PTR TID_TRIM = 3;
    static constexpr UINT_PTR TID_CARET = 4;
    static constexpr int MinCardW = 260, MaxCardW = 760, MinCardH = 220, MaxCardH = 960;
    static constexpr double FontScale = 0.90; // 10% smaller typography

    std::wstring _dir, _exePath, _dataPath, _settingsPath;
    WidgetSettings _cfg;
    TodoData _data;
    NeuPalette _pal = NeuPalette::Light();
    WallpaperSampler _sampler;
    GdiTextPainter _painter;

    HWND _hwnd = nullptr;
    HICON _trayIcon = nullptr;
    bool _trayAdded = false;

    HCURSOR _curArrow = nullptr, _curHand = nullptr, _curIBeam = nullptr;
    HCURSOR _curSizeNS = nullptr, _curSizeWE = nullptr, _curSizeNWSE = nullptr, _curSizeNESW = nullptr;
    HFONT _fontTitle = nullptr, _fontCounter = nullptr, _fontItem = nullptr, _fontPlaceholder = nullptr;

    float _dpi = 1.0f;
    int _screenW = 1920, _screenH = 1080;
    int _cardX = 0, _cardY = 0, _cardW = 360, _cardH = 440;
    double _avgLuma = 0.35;

    // Pre-rendered static card + recessed trough surface
    std::vector<uint32_t> _baseBuf;
    HDC _frameDc = nullptr;
    HBITMAP _frameDib = nullptr, _frameOld = nullptr;
    uint32_t* _frameBits = nullptr;
    int _frameW = 0, _frameH = 0;
    ULONGLONG _lastBaseTick = 0;

    std::vector<TodoRowLayout> _rows;
    TodoRowLayout _newRow;
    int _totalContentH = 0;
    double _scrollY = 0, _targetScrollY = 0, _scrollBarAlpha = 0;
    ULONGLONG _lastScrollTick = 0;
    bool _animRunning = false;

    // 380ms 2-stage breath animation for progress counter (done/total)
    std::wstring _curCounterStr = L"0/0";
    std::wstring _prevCounterStr = L"0/0";
    double _counterAnimT = 1.0;
    ULONGLONG _counterAnimStart = 0;
    ULONGLONG _lastAnimTick = 0;

    // Inline editing state
    EditMode _editMode = EditMode::None;
    int _editIndex = -1;
    std::wstring _editText, _imeComp;
    int _editCaret = 0, _editSelStart = 0;
    bool _caretVisible = true;
    int _lastCaretWinX = 0, _lastCaretWinY = 0;

    bool _windowHovered = false, _mouseTracking = false;
    int _hoverHeaderBtn = -1;
    int _hoverRow = -2, _hoverRowAction = 0;
    RECT _rcAddBtn{}, _rcStyleBtn{}, _rcCounterPill{}, _rcTitleHit{}, _rcThumb{};

    bool _draggingWin = false, _draggingThumb = false;
    int _resizeZone = 0;
    int _dragStartMouseX = 0, _dragStartMouseY = 0;
    int _dragStartCardX = 0, _dragStartCardY = 0, _dragStartCardW = 0, _dragStartCardH = 0;
    int _thumbDragStartY = 0;
    double _thumbDragStartScroll = 0;

    int S(double v) const { return (int)std::llround(v * _dpi); }
    int Pad() const { return S(22); }
    int Radius() const { return S(30); }
    int HeaderH() const { return S(60); }
    int TroughMarginX() const { return S(16); }
    int TroughMarginBot() const { return S(16); }
    int TroughRadius() const { return S(18); }
    int TroughLeft() const { return Pad() + TroughMarginX(); }
    int TroughTop() const { return Pad() + HeaderH(); }
    int TroughW() const { return std::max(80, _cardW - TroughMarginX() * 2); }
    int TroughH() const { return std::max(60, _cardH - HeaderH() - TroughMarginBot()); }
    int ViewLeft() const { return TroughLeft() + S(4); }
    int ViewTop() const { return TroughTop() + S(6); }
    int ViewW() const { return std::max(60, TroughW() - S(8)); }
    int ViewH() const { return std::max(40, TroughH() - S(12)); }
    int WinX() const { return _cardX - Pad(); }
    int WinY() const { return _cardY - Pad(); }
    int WinW() const { return _cardW + Pad() * 2; }
    int WinH() const { return _cardH + Pad() * 2; }
    double MaxScroll() const { return std::max(0.0, (double)_totalContentH - ViewH()); }
    int LineH() const { return S((_cfg.fontSize * FontScale) * 1.50 + 2.5); }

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

    void DeleteFonts() {
        if (_fontTitle) { DeleteObject(_fontTitle); _fontTitle = nullptr; }
        if (_fontCounter) { DeleteObject(_fontCounter); _fontCounter = nullptr; }
        if (_fontItem) { DeleteObject(_fontItem); _fontItem = nullptr; }
        if (_fontPlaceholder) { DeleteObject(_fontPlaceholder); _fontPlaceholder = nullptr; }
    }

    void RebuildFonts() {
        DeleteFonts();
        int fs = _cfg.fontSize;
        _fontTitle = _painter.MakeFont(L"Segoe UI", S((fs + 4.5) * FontScale), 700);
        _fontCounter = _painter.MakeFont(L"Segoe UI", S((fs + 1.0) * FontScale), 600);
        _fontItem = _painter.MakeFont(L"Microsoft YaHei UI", S((fs + 1.0) * FontScale), 400);
        _fontPlaceholder = _painter.MakeFont(L"Microsoft YaHei UI", S((fs + 0.5) * FontScale), 400);
    }

    void ClampCardToScreen() {
        _cardW = ClampI(_cardW, S(MinCardW), S(MaxCardW));
        _cardH = ClampI(_cardH, S(MinCardH), S(MaxCardH));
        _cardX = ClampI(_cardX, -_cardW + S(80), _screenW - S(80));
        _cardY = ClampI(_cardY, 0, _screenH - S(80));
    }

    void SaveSettings() {
        _cfg.x = _cardX; _cfg.y = _cardY;
        _cfg.w = (int)std::llround(_cardW / _dpi);
        _cfg.h = (int)std::llround(_cardH / _dpi);
        _cfg.Save(_settingsPath);
    }

    std::wstring MakeCounterString() const {
        return std::to_wstring(_data.DoneCount()) + L"/" + std::to_wstring(_data.items.size());
    }

    void NotifyCounterChanged() {
        std::wstring next = MakeCounterString();
        if (next != _curCounterStr) {
            _prevCounterStr = _curCounterStr;
            _curCounterStr = next;
            _counterAnimT = 0.0;
            _counterAnimStart = GetTickCount64();
            EnsureAnimTimer();
        }
    }

    void UpdateHeaderButtons() {
        int btnSz = S(26);
        int topY = Pad() + (HeaderH() - btnSz) / 2;
        int pillH = S(26);
        int counterW = _painter.MeasureWidth(_fontCounter, _curCounterStr);
        int pillW = std::max(S(44), counterW + S(20));
        int rightEdge = Pad() + _cardW - TroughMarginX();

        _rcCounterPill = { rightEdge - pillW, Pad() + (HeaderH() - pillH) / 2, rightEdge, Pad() + (HeaderH() + pillH) / 2 };
        _rcStyleBtn = { _rcCounterPill.left - S(10) - btnSz, topY, _rcCounterPill.left - S(10), topY + btnSz };
        _rcAddBtn = { _rcStyleBtn.left - S(8) - btnSz, topY, _rcStyleBtn.left - S(8), topY + btnSz };

        int titleRight = (_windowHovered && _editMode != EditMode::EditTitle)
            ? (_rcAddBtn.left - S(10))
            : (_rcCounterPill.left - S(12));
        _rcTitleHit = { Pad() + S(22), Pad() + S(15), std::max(Pad() + S(82), titleRight), Pad() + HeaderH() - S(15) };
    }

    std::wstring GetDisplayTextWithIme() const {
        if (_imeComp.empty()) return _editText;
        int pos = ClampI(_editCaret, 0, (int)_editText.size());
        std::wstring res = _editText;
        res.insert((size_t)pos, _imeComp);
        return res;
    }

    static bool IsAsciiWord(wchar_t c) {
        return (c >= L'a' && c <= L'z') || (c >= L'A' && c <= L'Z') || (c >= L'0' && c <= L'9') || c == L'-' || c == L'_';
    }

    std::vector<WrappedLine> WrapTextIndexed(const std::wstring& text, HFONT font, int maxW) {
        std::vector<WrappedLine> res;
        if (text.empty()) return res;
        int start = 0, len = (int)text.size();
        while (start < len) {
            int best = start + 1, lo = start + 1, hi = len;
            while (lo <= hi) {
                int mid = (lo + hi) / 2;
                int w = _painter.MeasureWidth(font, text.substr(start, mid - start));
                if (w <= maxW) { best = mid; lo = mid + 1; }
                else hi = mid - 1;
            }
            if (best < len && IsAsciiWord(text[best - 1]) && IsAsciiWord(text[best])) {
                int back = best - 1;
                while (back > start && IsAsciiWord(text[back])) back--;
                if (back > start) best = back + 1;
            }
            std::wstring seg = text.substr(start, best - start);
            res.push_back({ seg, start, best - start, 0, _painter.MeasureWidth(font, seg) });
            start = best;
        }
        return res;
    }

    TodoRowLayout BuildRowLayout(int index, const std::wstring& text, int topY, int padX, int cbSize, int textMaxW, int lineH, int rowPadV) {
        TodoRowLayout row;
        row.index = index;
        row.top = topY;
        row.lines = WrapTextIndexed(text, _fontItem, textMaxW);
        if (row.lines.empty()) row.lines.push_back({ L"", 0, 0, topY + rowPadV, 0 });
        int curY = topY + rowPadV;
        for (auto& ln : row.lines) { ln.y = curY; curY += lineH; }
        row.height = std::max(rowPadV * 2 + lineH, (curY - topY) + rowPadV - S(2));
        int cbTop = topY + rowPadV + std::max(0, (lineH - cbSize) / 2) - S(1);
        row.cbRect = { padX, cbTop, padX + cbSize, cbTop + cbSize };
        int btnSz = S(20);
        int btnY = topY + (row.height - btnSz) / 2;
        row.delRect = { ViewW() - S(12) - btnSz, btnY, ViewW() - S(12), btnY + btnSz };
        row.editRect = { row.delRect.left - btnSz - S(5), btnY, row.delRect.left - S(5), btnY + btnSz };
        return row;
    }

    void RelayoutRows() {
        UpdateHeaderButtons();
        _rows.clear();
        int padX = S(14), cbSize = S(17), cbGap = S(11);
        int textX = padX + cbSize + cbGap;
        int textMaxW = std::max(S(60), ViewW() - textX - S(16));
        int lineH = LineH(), rowPadV = S(11);

        int y = S(4);
        for (int i = 0; i < (int)_data.items.size(); i++) {
            bool editingThis = (_editMode == EditMode::EditItem && _editIndex == i);
            std::wstring txt = editingThis ? GetDisplayTextWithIme() : _data.items[i].text;
            TodoRowLayout row = BuildRowLayout(i, txt, y, padX, cbSize, textMaxW, lineH, rowPadV);
            _rows.push_back(std::move(row));
            y += _rows.back().height;
        }

        std::wstring newTxt = (_editMode == EditMode::NewItem) ? GetDisplayTextWithIme() : L"";
        _newRow = BuildRowLayout(-1, newTxt, y, padX, cbSize, textMaxW, lineH, rowPadV);
        y += _newRow.height;

        _totalContentH = y + S(8);
        _scrollY = ClampD(_scrollY, 0.0, MaxScroll());
        _targetScrollY = ClampD(_targetScrollY, 0.0, MaxScroll());
    }

    void RebuildBaseSurface() {
        _lastBaseTick = GetTickCount64();
        int fw = WinW(), fh = WinH();
        _baseBuf.assign((size_t)fw * fh, 0);

        if (_cfg.style == L"liquid") {
            _sampler.RenderLiquidCard(_baseBuf.data(), fw, fh, Pad(), _cardW, _cardH, _cardX, _cardY, Radius(), _dpi, _avgLuma);
            _pal = (_avgLuma < 0.52) ? NeuPalette::GlassDark() : NeuPalette::GlassLight();
        } else {
            _pal = (_cfg.style == L"dark") ? NeuPalette::Dark() : NeuPalette::Light();
            FillNeumorphicCardBase(_baseBuf.data(), fw, fh, Pad(), _cardW, _cardH, Radius(), _dpi, _pal);
        }

        // Bake the sculpted main Recessed Trough directly into _baseBuf (60fps zero-cost redraws!)
        Bitmap baseWrap(fw, fh, fw * 4, PixelFormat32bppPARGB, (BYTE*)_baseBuf.data());
        Graphics g(&baseWrap);
        g.SetSmoothingMode(SmoothingModeAntiAlias);
        RectF troughRc((float)TroughLeft(), (float)TroughTop(), (float)TroughW(), (float)TroughH());
        DrawRecessed(g, troughRc, (float)TroughRadius(), _pal, _dpi);
    }

    void ComposeAndPresent() {
        if (!_hwnd || _baseBuf.empty()) return;
        int fw = WinW(), fh = WinH();
        EnsureFrameSize(fw, fh);
        std::memcpy(_frameBits, _baseBuf.data(), (size_t)fw * fh * 4);

        {
            Bitmap frameWrap(fw, fh, fw * 4, PixelFormat32bppPARGB, (BYTE*)_frameBits);
            Graphics g(&frameWrap);
            g.SetSmoothingMode(SmoothingModeAntiAlias);

            DrawHeader(g, fw, fh);
            DrawTodoList(g);
            DrawScrollbar(g);
        }

        HDC sdc = GetDC(nullptr);
        POINT dstPt = { WinX(), WinY() };
        SIZE sz = { fw, fh };
        POINT srcPt = { 0, 0 };
        BLENDFUNCTION bf = { AC_SRC_OVER, 0, 255, AC_SRC_ALPHA };
        UpdateLayeredWindow(_hwnd, sdc, &dstPt, &sz, _frameDc, &srcPt, 0, &bf, ULW_ALPHA);
        ReleaseDC(nullptr, sdc);

        if (_editMode != EditMode::None) UpdateImePosition();
    }

    void DrawHeader(Graphics& g, int fw, int fh) {
        Color titleCol = _pal.inkPrimary;
        Color shadow = (_pal.isGlass && _pal.isDark) ? Color(70, 0, 0, 0) : Color(0, 0, 0, 0);

        if (_editMode == EditMode::EditTitle) {
            std::wstring disp = GetDisplayTextWithIme();
            int selA = std::min(_editCaret, _editSelStart), selB = std::max(_editCaret, _editSelStart);
            if (selB > selA && _imeComp.empty()) {
                int x1 = _rcTitleHit.left + _painter.MeasureWidth(_fontTitle, _editText.substr(0, selA));
                int x2 = _rcTitleHit.left + _painter.MeasureWidth(_fontTitle, _editText.substr(0, selB));
                SolidBrush sb(WithAlpha(_pal.inkPrimary, 42));
                g.FillRectangle(&sb, x1, (int)_rcTitleHit.top + S(3), std::max(2, x2 - x1), (int)(_rcTitleHit.bottom - _rcTitleHit.top) - S(6));
            }
            _painter.DrawTextOver(_frameBits, fw, fh, disp, _fontTitle, _rcTitleHit, titleCol, DT_LEFT | DT_VCENTER | DT_SINGLELINE, shadow, shadow.GetA() > 0 ? 1 : 0);

            int caretVis = ClampI(_editCaret, 0, (int)_editText.size()) + (int)_imeComp.size();
            int caretX = _rcTitleHit.left + _painter.MeasureWidth(_fontTitle, disp.substr(0, std::min(caretVis, (int)disp.size())));
            _lastCaretWinX = std::min((int)_rcTitleHit.right, caretX);
            _lastCaretWinY = _rcTitleHit.bottom;

            if (!_imeComp.empty()) {
                int ix = _rcTitleHit.left + _painter.MeasureWidth(_fontTitle, _editText.substr(0, ClampI(_editCaret, 0, (int)_editText.size())));
                int iw = _painter.MeasureWidth(_fontTitle, _imeComp);
                Pen up(WithAlpha(_pal.inkPrimary, 175), 1.2f);
                up.SetDashStyle(DashStyleDot);
                g.DrawLine(&up, ix, (int)_rcTitleHit.bottom - S(3), ix + iw, (int)_rcTitleHit.bottom - S(3));
            }
            if (_caretVisible) {
                Pen cp(_pal.inkPrimary, std::max(1.4f, 1.5f * _dpi));
                g.DrawLine(&cp, _lastCaretWinX, (int)_rcTitleHit.top + S(4), _lastCaretWinX, (int)_rcTitleHit.bottom - S(4));
            }
            Pen ul(WithAlpha(_pal.inkPrimary, 130), std::max(1.2f, 1.4f * _dpi));
            g.DrawLine(&ul, (int)_rcTitleHit.left, (int)_rcTitleHit.bottom + S(1), (int)_rcTitleHit.right, (int)_rcTitleHit.bottom + S(1));
        } else {
            _painter.DrawTextOver(_frameBits, fw, fh, _data.title, _fontTitle, _rcTitleHit, titleCol,
                DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_END_ELLIPSIS, shadow, shadow.GetA() > 0 ? 1 : 0);
        }

        // Raised Neumorphic Progress Pill (done/total) with 380ms 2-stage breath animation
        RectF pillRc((float)_rcCounterPill.left, (float)_rcCounterPill.top,
            (float)(_rcCounterPill.right - _rcCounterPill.left), (float)(_rcCounterPill.bottom - _rcCounterPill.top));
        DrawRaised(g, pillRc, pillRc.Height * 0.5f, _pal, false, 0.72f * _dpi);

        if (_counterAnimT >= 1.0) {
            _painter.DrawTextOver(_frameBits, fw, fh, _curCounterStr, _fontCounter, _rcCounterPill, _pal.inkPrimary,
                DT_CENTER | DT_VCENTER | DT_SINGLELINE, shadow, shadow.GetA() > 0 ? 1 : 0);
        } else if (_counterAnimT < 0.36) {
            // Stage 1: old value slides -8px up & fades out
            double p = EaseInOutCubic(_counterAnimT / 0.36);
            int dy = -(int)std::llround(S(8) * p);
            int alpha = (int)std::llround(255.0 * (1.0 - p));
            RECT rc = _rcCounterPill; rc.top += dy; rc.bottom += dy;
            _painter.DrawTextOver(_frameBits, fw, fh, _prevCounterStr, _fontCounter, rc, WithAlpha(_pal.inkPrimary, alpha),
                DT_CENTER | DT_VCENTER | DT_SINGLELINE, Color(0, 0, 0, 0), 0);
        } else if (_counterAnimT >= 0.50) {
            // Stage 3: new value glides in from +8px (after 0.36..0.50 ~55ms breath pause)
            double p = EaseOutCubic((_counterAnimT - 0.50) / 0.50);
            int dy = (int)std::llround(S(8) * (1.0 - p));
            int alpha = (int)std::llround(255.0 * p);
            RECT rc = _rcCounterPill; rc.top += dy; rc.bottom += dy;
            _painter.DrawTextOver(_frameBits, fw, fh, _curCounterStr, _fontCounter, rc, WithAlpha(_pal.inkPrimary, alpha),
                DT_CENTER | DT_VCENTER | DT_SINGLELINE, Color(0, 0, 0, 0), 0);
        }

        // Hover-revealed Raised Circular Buttons (+ Add, Theme Cycle)
        if (_windowHovered && _editMode != EditMode::EditTitle) {
            DrawHeaderRaisedButton(g, _rcAddBtn, _hoverHeaderBtn == 0, true);
            DrawHeaderRaisedButton(g, _rcStyleBtn, _hoverHeaderBtn == 1, false);
        }
    }

    void DrawHeaderRaisedButton(Graphics& g, const RECT& rc, bool hovered, bool isAdd) {
        RectF rcf((float)rc.left, (float)rc.top, (float)(rc.right - rc.left), (float)(rc.bottom - rc.top));
        DrawRaised(g, rcf, rcf.Width * 0.5f, _pal, hovered, 0.65f * _dpi);

        Color iconCol = hovered ? _pal.inkPrimary : _pal.inkSecondary;
        float cx = rcf.X + rcf.Width * 0.5f, cy = rcf.Y + rcf.Height * 0.5f;
        float r = rcf.Width * 0.22f;
        Pen pen(iconCol, std::max(1.3f, 1.45f * _dpi));
        pen.SetStartCap(LineCapRound); pen.SetEndCap(LineCapRound);
        if (isAdd) {
            g.DrawLine(&pen, cx - r, cy, cx + r, cy);
            g.DrawLine(&pen, cx, cy - r, cx, cy + r);
        } else if (_cfg.style == L"liquid") {
            // Liquid drop icon
            GraphicsPath gp;
            float dh = rcf.Height * 0.38f, dw = rcf.Width * 0.26f;
            gp.AddBezier(cx, cy - dh * 0.62f, cx + dw * 1.15f, cy + dh * 0.05f, cx + dw * 0.9f, cy + dh * 0.65f, cx, cy + dh * 0.65f);
            gp.AddBezier(cx, cy + dh * 0.65f, cx - dw * 0.9f, cy + dh * 0.65f, cx - dw * 1.15f, cy + dh * 0.05f, cx, cy - dh * 0.62f);
            gp.CloseFigure();
            SolidBrush fb(iconCol);
            g.FillPath(&fb, &gp);
        } else {
            // Contrast half-moon circle icon for Light/Dark Ceramic Neumorphic
            float cr = rcf.Width * 0.24f;
            g.DrawEllipse(&pen, cx - cr, cy - cr, cr * 2.0f, cr * 2.0f);
            SolidBrush fb(iconCol);
            g.FillPie(&fb, cx - cr, cy - cr, cr * 2.0f, cr * 2.0f, _cfg.style == L"dark" ? 90.0f : -90.0f, 180.0f);
        }
    }

    void DrawTodoList(Graphics& g) {
        int vw = ViewW(), vh = ViewH();
        std::vector<uint32_t> layerBuf((size_t)vw * vh, 0);
        Bitmap layerWrap(vw, vh, vw * 4, PixelFormat32bppPARGB, (BYTE*)layerBuf.data());
        Graphics lg(&layerWrap);
        lg.SetSmoothingMode(SmoothingModeAntiAlias);

        int scroll = (int)std::llround(_scrollY);
        Color textNormal = _pal.inkPrimary;
        Color textDone = WithAlpha(_pal.inkSecondary, _pal.isDark ? 165 : 155);
        Color placeholderCol = _pal.inkTertiary;
        Color strikeCol = WithAlpha(_pal.inkSecondary, _pal.isDark ? 185 : 175);
        Color dividerCol = _pal.isDark ? Color(22, 255, 255, 255) : Color(26, 40, 52, 68);
        Color activeLineCol = WithAlpha(_pal.inkPrimary, _pal.isDark ? 165 : 145);
        Color hoverBg = _pal.isDark ? Color(18, 255, 255, 255) : Color(28, 255, 255, 255);
        Color shadow = (_pal.isGlass && _pal.isDark) ? Color(55, 0, 0, 0) : Color(0, 0, 0, 0);

        int lineH = LineH();
        int textX = S(14) + S(17) + S(11);

        for (int i = 0; i < (int)_rows.size(); i++) {
            const auto& row = _rows[i];
            int ry = row.top - scroll;
            if (ry + row.height < -S(10) || ry > vh + S(10)) continue;

            const auto& item = _data.items[i];
            bool editingThis = (_editMode == EditMode::EditItem && _editIndex == i);
            bool isRowHovered = _windowHovered && _hoverRow == i && !editingThis;

            if (isRowHovered) {
                GraphicsPath gp;
                AddRoundedRectPath(gp, (float)S(6), (float)(ry + S(2)), (float)(vw - S(12)), (float)(row.height - S(4)), (float)S(10));
                SolidBrush hb(hoverBg);
                lg.FillPath(&hb, &gp);
            }

            RECT cbRc = { row.cbRect.left, row.cbRect.top - scroll, row.cbRect.right, row.cbRect.bottom - scroll };
            DrawTactileCheckbox(lg, cbRc, item.done, item.animT, isRowHovered && _hoverRowAction == 1);

            if (editingThis) {
                DrawEditableRowLines(lg, layerBuf.data(), vw, vh, row, scroll, textX, lineH, textNormal, shadow);
            } else {
                Color txtCol = item.done ? textDone : textNormal;
                for (const auto& ln : row.lines) {
                    int ly = ln.y - scroll;
                    RECT trc = { textX, ly, vw - S(14), ly + lineH };
                    _painter.DrawTextOver(layerBuf.data(), vw, vh, ln.text, _fontItem, trc, txtCol,
                        DT_LEFT | DT_VCENTER | DT_SINGLELINE, shadow, shadow.GetA() > 0 ? 1 : 0);
                    if (item.done && ln.width > 0) {
                        double p = EaseOutCubic(item.animT);
                        float sy = ly + lineH * 0.50f;
                        int mw = (int)std::llround(std::min(ln.width, vw - textX - S(16)) * p);
                        if (mw > 1) {
                            Pen sp(strikeCol, std::max(1.2f, 1.3f * _dpi));
                            lg.DrawLine(&sp, (float)textX, sy, (float)(textX + mw), sy);
                        }
                    }
                }
                if (isRowHovered) {
                    RECT eRc = { row.editRect.left, row.editRect.top - scroll, row.editRect.right, row.editRect.bottom - scroll };
                    RECT dRc = { row.delRect.left, row.delRect.top - scroll, row.delRect.right, row.delRect.bottom - scroll };
                    DrawRowActionIcon(lg, eRc, _hoverRowAction == 2, false);
                    DrawRowActionIcon(lg, dRc, _hoverRowAction == 3, true);
                }
            }

            int divY = ry + row.height - 1;
            Pen dp(editingThis ? activeLineCol : dividerCol, editingThis ? std::max(1.2f, 1.35f * _dpi) : 1.0f);
            lg.DrawLine(&dp, S(14), divY, vw - S(14), divY);
        }

        // Inline new-todo horizontal line inside the trough
        int ry = _newRow.top - scroll;
        if (ry + _newRow.height >= -S(10) && ry <= vh + S(10)) {
            bool editingNew = (_editMode == EditMode::NewItem);
            bool hoveringNew = _windowHovered && _hoverRow == -1 && !editingNew;

            if (hoveringNew) {
                GraphicsPath gp;
                AddRoundedRectPath(gp, (float)S(6), (float)(ry + S(2)), (float)(vw - S(12)), (float)(_newRow.height - S(4)), (float)S(10));
                SolidBrush hb(hoverBg);
                lg.FillPath(&hb, &gp);
            }

            RECT cbRc = { _newRow.cbRect.left, _newRow.cbRect.top - scroll, _newRow.cbRect.right, _newRow.cbRect.bottom - scroll };
            DrawNewRowIcon(lg, cbRc, editingNew || hoveringNew);

            if (editingNew) {
                if (_editText.empty() && _imeComp.empty()) {
                    RECT phRc = { textX, _newRow.lines[0].y - scroll, vw - S(16), _newRow.lines[0].y - scroll + lineH };
                    _painter.DrawTextOver(layerBuf.data(), vw, vh, L"输入待办内容，回车添加…", _fontPlaceholder, phRc, placeholderCol,
                        DT_LEFT | DT_VCENTER | DT_SINGLELINE, Color(0, 0, 0, 0), 0);
                }
                DrawEditableRowLines(lg, layerBuf.data(), vw, vh, _newRow, scroll, textX, lineH, textNormal, shadow);
            } else {
                std::wstring ph = _data.items.empty() ? L"点击此处直接填写待办…" : L"添加待办…";
                Color phCol = (_data.items.empty() || hoveringNew) ? placeholderCol : WithAlpha(_pal.inkTertiary, 160);
                RECT phRc = { textX, _newRow.lines[0].y - scroll, vw - S(16), _newRow.lines[0].y - scroll + lineH };
                _painter.DrawTextOver(layerBuf.data(), vw, vh, ph, _fontPlaceholder, phRc, phCol,
                    DT_LEFT | DT_VCENTER | DT_SINGLELINE, Color(0, 0, 0, 0), 0);
            }

            int divY = ry + _newRow.height - 1;
            Color lineCol = editingNew ? activeLineCol : (hoveringNew ? WithAlpha(_pal.inkSecondary, 110) : dividerCol);
            Pen lp(lineCol, editingNew ? std::max(1.2f, 1.4f * _dpi) : 1.0f);
            lg.DrawLine(&lp, S(14), divY, vw - S(14), divY);
        }

        // Pixel-level top & bottom fade inside trough
        int topFade = _scrollY > 1.0 ? S(12) : 0;
        int botFade = (_scrollY < MaxScroll() - 1.0) ? S(18) : 0;
        if (topFade > 0 || botFade > 0) {
            for (int y = 0; y < vh; y++) {
                double f = 1.0;
                if (topFade > 0 && y < topFade) f = std::min(f, (double)y / topFade);
                if (botFade > 0 && y >= vh - botFade) f = std::min(f, (double)(vh - 1 - y) / botFade);
                if (f >= 0.999) continue;
                int sc = (int)(f * 256);
                uint32_t* row = layerBuf.data() + (size_t)y * vw;
                for (int x = 0; x < vw; x++) {
                    uint32_t c = row[x];
                    if (c == 0) continue;
                    int a = ((c >> 24) & 255) * sc >> 8;
                    int r = ((c >> 16) & 255) * sc >> 8;
                    int gr = ((c >> 8) & 255) * sc >> 8;
                    int b = (c & 255) * sc >> 8;
                    row[x] = ((uint32_t)a << 24) | ((uint32_t)r << 16) | ((uint32_t)gr << 8) | (uint32_t)b;
                }
            }
        }

        g.DrawImage(&layerWrap, ViewLeft(), ViewTop());
    }

    // Tactile Checkbox: Unchecked = mini recessed well; Checked = raised monochrome pill + spring checkmark
    void DrawTactileCheckbox(Graphics& g, const RECT& rc, bool done, double animT, bool hovered) {
        RectF rcf((float)rc.left, (float)rc.top, (float)(rc.right - rc.left), (float)(rc.bottom - rc.top));
        float rad = (float)S(5.0);

        if (done) {
            double pop = EaseOutBack(animT);
            float scale = (float)(0.86 + 0.14 * pop);
            float dw = rcf.Width * (1.0f - scale) * 0.5f;
            float dh = rcf.Height * (1.0f - scale) * 0.5f;
            RectF prc(rcf.X + dw, rcf.Y + dh, rcf.Width - dw * 2.0f, rcf.Height - dh * 2.0f);

            // Subtle raised drop shadow for physical pop
            for (int i = 3; i >= 1; i--) {
                GraphicsPath dp;
                AddRoundedRectPath(dp, prc.X + i * 0.65f * _dpi, prc.Y + i * 0.85f * _dpi, prc.Width, prc.Height, rad);
                SolidBrush sb(WithAlpha(_pal.raisedDark, 22 + (4 - i) * 16));
                g.FillPath(&sb, &dp);
            }

            GraphicsPath gp;
            AddRoundedRectPath(gp, prc.X, prc.Y, prc.Width, prc.Height, rad);
            SolidBrush fb(_pal.checkFill);
            g.FillPath(&fb, &gp);

            Pen cp(_pal.checkMark, std::max(1.6f, 1.85f * _dpi));
            cp.SetStartCap(LineCapRound); cp.SetEndCap(LineCapRound); cp.SetLineJoin(LineJoinRound);
            PointF pts[3] = {
                { prc.X + prc.Width * 0.24f, prc.Y + prc.Height * 0.52f },
                { prc.X + prc.Width * 0.43f, prc.Y + prc.Height * 0.72f },
                { prc.X + prc.Width * 0.77f, prc.Y + prc.Height * 0.30f }
            };
            g.DrawLines(&cp, pts, 3);
        } else {
            // Crisp sculpted recessed mini-well waiting to be pressed
            GraphicsPath gp;
            AddRoundedRectPath(gp, rcf.X, rcf.Y, rcf.Width, rcf.Height, rad);
            SolidBrush well(_pal.isGlass
                ? Color(hovered ? 48 : 30, 0, 0, 0)
                : (_pal.isDark ? Color(255, hovered ? 32 : 20, hovered ? 36 : 23, hovered ? 42 : 28)
                               : Color(255, hovered ? 222 : 204, hovered ? 228 : 212, hovered ? 236 : 222)));
            g.FillPath(&well, &gp);

            // Inner dark top-left & light bottom-right bevel for true debossed feel
            Region oldClip; g.GetClip(&oldClip);
            g.SetClip(&gp, CombineModeIntersect);
            for (int i = 2; i >= 1; i--) {
                Pen pD(WithAlpha(_pal.innerDark, _pal.isDark ? 95 : 85), i * 1.4f * _dpi);
                Pen pL(WithAlpha(_pal.innerLight, _pal.isDark ? 55 : 135), i * 1.4f * _dpi);
                GraphicsPath dp, lp;
                AddRoundedRectPath(dp, rcf.X + i * 0.7f * _dpi, rcf.Y + i * 0.8f * _dpi, rcf.Width, rcf.Height, rad);
                AddRoundedRectPath(lp, rcf.X - i * 0.6f * _dpi, rcf.Y - i * 0.7f * _dpi, rcf.Width, rcf.Height, rad);
                g.DrawPath(&pD, &dp);
                g.DrawPath(&pL, &lp);
            }
            g.SetClip(&oldClip, CombineModeReplace);

            Pen rim(WithAlpha(hovered ? _pal.inkPrimary : _pal.inkSecondary, hovered ? 165 : 105), std::max(1.0f, 1.15f * _dpi));
            g.DrawPath(&rim, &gp);
        }
    }

    void DrawEditableRowLines(Graphics& lg, uint32_t* layerBuf, int vw, int vh, const TodoRowLayout& row, int scroll, int textX, int lineH, Color textCol, Color shadow) {
        int selA = std::min(_editCaret, _editSelStart), selB = std::max(_editCaret, _editSelStart);
        int caretVis = ClampI(_editCaret, 0, (int)_editText.size()) + (int)_imeComp.size();
        int imeStart = ClampI(_editCaret, 0, (int)_editText.size());
        int imeEnd = imeStart + (int)_imeComp.size();

        // Pure monochrome selection & IME underline (no extra colors)
        SolidBrush selBrush(WithAlpha(_pal.inkPrimary, 44));
        Pen imePen(WithAlpha(_pal.inkPrimary, 175), 1.2f);
        imePen.SetDashStyle(DashStyleDot);
        Pen caretPen(_pal.inkPrimary, std::max(1.3f, 1.45f * _dpi));

        bool caretPlaced = false;
        for (size_t li = 0; li < row.lines.size(); li++) {
            const auto& ln = row.lines[li];
            int ly = ln.y - scroll;
            int lnStart = ln.startIndex, lnEnd = ln.startIndex + ln.length;

            if (selB > selA && _imeComp.empty()) {
                int s0 = std::max(selA, lnStart), s1 = std::min(selB, lnEnd);
                if (s1 > s0) {
                    int x1 = textX + _painter.MeasureWidth(_fontItem, ln.text.substr(0, s0 - lnStart));
                    int x2 = textX + _painter.MeasureWidth(_fontItem, ln.text.substr(0, s1 - lnStart));
                    lg.FillRectangle(&selBrush, x1, ly + S(2), std::max(2, x2 - x1), lineH - S(4));
                }
            }

            if (!ln.text.empty()) {
                RECT trc = { textX, ly, vw - S(14), ly + lineH };
                _painter.DrawTextOver(layerBuf, vw, vh, ln.text, _fontItem, trc, textCol,
                    DT_LEFT | DT_VCENTER | DT_SINGLELINE, shadow, shadow.GetA() > 0 ? 1 : 0);
            }

            if (!_imeComp.empty()) {
                int u0 = std::max(imeStart, lnStart), u1 = std::min(imeEnd, lnEnd);
                if (u1 > u0) {
                    int x1 = textX + _painter.MeasureWidth(_fontItem, ln.text.substr(0, u0 - lnStart));
                    int x2 = textX + _painter.MeasureWidth(_fontItem, ln.text.substr(0, u1 - lnStart));
                    lg.DrawLine(&imePen, x1, ly + lineH - S(2), x2, ly + lineH - S(2));
                }
            }

            bool isLast = (li == row.lines.size() - 1);
            if (!caretPlaced && ((caretVis >= lnStart && caretVis < lnEnd) || (isLast && caretVis >= lnStart))) {
                int localIdx = ClampI(caretVis - lnStart, 0, (int)ln.text.size());
                int cx = textX + _painter.MeasureWidth(_fontItem, ln.text.substr(0, localIdx));
                _lastCaretWinX = ViewLeft() + cx;
                _lastCaretWinY = ViewTop() + ly + lineH;
                caretPlaced = true;
                if (_caretVisible) lg.DrawLine(&caretPen, cx, ly + S(2), cx, ly + lineH - S(3));
            }
        }
    }

    void DrawNewRowIcon(Graphics& g, const RECT& rc, bool active) {
        Color col = active ? _pal.inkPrimary : _pal.inkTertiary;
        float cx = (rc.left + rc.right) * 0.5f, cy = (rc.top + rc.bottom) * 0.5f;
        float r = (rc.right - rc.left) * 0.28f;
        Pen pen(col, std::max(1.3f, 1.45f * _dpi));
        pen.SetStartCap(LineCapRound); pen.SetEndCap(LineCapRound);
        g.DrawLine(&pen, cx - r, cy, cx + r, cy);
        g.DrawLine(&pen, cx, cy - r, cx, cy + r);
    }

    void DrawRowActionIcon(Graphics& g, const RECT& rc, bool hovered, bool isDelete) {
        // Pure monochrome raised/flat micro-buttons (no red/blue accents)
        RectF rcf((float)rc.left, (float)rc.top, (float)(rc.right - rc.left), (float)(rc.bottom - rc.top));
        if (hovered) {
            DrawRaised(g, rcf, rcf.Width * 0.5f, _pal, true, 0.40f * _dpi);
        } else {
            SolidBrush b(WithAlpha(_pal.inkPrimary, _pal.isDark ? 24 : 18));
            g.FillEllipse(&b, rcf);
        }
        Color fg = hovered ? _pal.inkPrimary : _pal.inkSecondary;
        float cx = rcf.X + rcf.Width * 0.5f, cy = rcf.Y + rcf.Height * 0.5f;
        float r = rcf.Width * 0.22f;
        Pen p(fg, std::max(1.2f, 1.3f * _dpi));
        p.SetStartCap(LineCapRound); p.SetEndCap(LineCapRound);
        if (isDelete) {
            g.DrawLine(&p, cx - r, cy - r, cx + r, cy + r);
            g.DrawLine(&p, cx + r, cy - r, cx - r, cy + r);
        } else {
            g.DrawLine(&p, cx - r * 0.9f, cy + r * 0.9f, cx + r * 0.9f, cy - r * 0.9f);
            g.DrawLine(&p, cx - r * 0.9f, cy + r * 0.9f, cx - r * 0.3f, cy + r * 0.9f);
        }
    }

    void DrawScrollbar(Graphics& g) {
        _rcThumb = { 0, 0, 0, 0 };
        if (MaxScroll() <= 0) return;
        double alpha = std::max(_scrollBarAlpha, _draggingThumb ? 1.0 : 0.0);
        if (alpha <= 0.02) return;

        int trackH = std::max(20, ViewH() - S(12));
        int thumbH = std::max(S(28), (int)std::llround(trackH * ((double)ViewH() / _totalContentH)));
        int travel = std::max(1, trackH - thumbH);
        int thumbY = ViewTop() + S(6) + (int)std::llround(travel * (_scrollY / MaxScroll()));
        int thumbW = std::max(3, S(3.5));
        int thumbX = TroughLeft() + TroughW() - S(6) - thumbW;
        _rcThumb = { thumbX - S(4), thumbY, thumbX + thumbW + S(4), thumbY + thumbH };

        int a = (int)(alpha * (_pal.isDark ? 120 : 95));
        SolidBrush sb(WithAlpha(_pal.inkPrimary, a));
        GraphicsPath gp;
        AddRoundedRectPath(gp, (float)thumbX, (float)thumbY, (float)thumbW, (float)thumbH, thumbW * 0.5f);
        g.FillPath(&sb, &gp);
    }

    // ---------- Inline Editing ----------
    void SetNoActivate(bool na) {
        if (!_hwnd) return;
        LONG_PTR ex = GetWindowLongPtrW(_hwnd, GWL_EXSTYLE);
        if (na) ex |= WS_EX_NOACTIVATE; else ex &= ~WS_EX_NOACTIVATE;
        SetWindowLongPtrW(_hwnd, GWL_EXSTYLE, ex);
    }

    void BeginInlineEdit(EditMode mode, int itemIdx = -1) {
        if (_editMode != EditMode::None) CommitInlineEdit(false);
        _editMode = mode;
        _editIndex = itemIdx;
        _imeComp.clear();
        if (mode == EditMode::NewItem) _editText.clear();
        else if (mode == EditMode::EditItem && itemIdx >= 0 && itemIdx < (int)_data.items.size()) _editText = _data.items[itemIdx].text;
        else if (mode == EditMode::EditTitle) _editText = _data.title;
        else { _editMode = EditMode::None; return; }

        _editCaret = (int)_editText.size();
        _editSelStart = (mode == EditMode::EditTitle) ? 0 : _editCaret;
        _caretVisible = true;

        SetNoActivate(false);
        SetForegroundWindow(_hwnd);
        SetFocus(_hwnd);
        PinToBottom();

        RelayoutRows();
        if (mode == EditMode::NewItem) { _targetScrollY = MaxScroll(); _scrollY = MaxScroll(); }
        else if (mode == EditMode::EditItem && itemIdx >= 0 && itemIdx < (int)_rows.size()) EnsureRowVisible(_rows[itemIdx]);

        SetTimer(_hwnd, TID_CARET, 520, nullptr);
        ComposeAndPresent();
    }

    void CommitInlineEdit(bool keepAdding) {
        if (_editMode == EditMode::None) return;
        EditMode prev = _editMode;
        int prevIdx = _editIndex;
        std::wstring trimmed = TrimW(_editText);
        _imeComp.clear();

        if (prev == EditMode::NewItem) {
            if (!trimmed.empty()) {
                _data.items.push_back({ MakeSimpleId(), trimmed, false, 1.0 });
                _data.Save(_dataPath);
                NotifyCounterChanged();
            }
            if (keepAdding && !trimmed.empty()) {
                _editText.clear(); _editCaret = 0; _editSelStart = 0; _caretVisible = true;
                RelayoutRows();
                _targetScrollY = MaxScroll(); _scrollY = MaxScroll();
                ComposeAndPresent();
                return;
            }
        } else if (prev == EditMode::EditItem && prevIdx >= 0 && prevIdx < (int)_data.items.size()) {
            if (trimmed.empty()) { _data.items.erase(_data.items.begin() + prevIdx); NotifyCounterChanged(); }
            else _data.items[prevIdx].text = trimmed;
            _data.Save(_dataPath);
        } else if (prev == EditMode::EditTitle) {
            if (!trimmed.empty()) { _data.title = trimmed; _data.Save(_dataPath); }
        }
        EndInlineEditCore();
    }

    void EndInlineEditCore() {
        _editMode = EditMode::None;
        _editIndex = -1;
        _editText.clear(); _imeComp.clear();
        _editCaret = 0; _editSelStart = 0;
        KillTimer(_hwnd, TID_CARET);
        SetNoActivate(true);
        RelayoutRows();
        ComposeAndPresent();
        PinToBottom();
        TrimMemorySoon();
    }

    void EnsureRowVisible(const TodoRowLayout& row) {
        if (row.top < _scrollY) { _scrollY = row.top; _targetScrollY = row.top; }
        else if (row.Bottom() > _scrollY + ViewH()) {
            double ny = ClampD(row.Bottom() - ViewH() + S(8), 0.0, MaxScroll());
            _scrollY = ny; _targetScrollY = ny;
        }
    }

    void ResetCaretBlink() {
        _caretVisible = true;
        if (_editMode != EditMode::None) SetTimer(_hwnd, TID_CARET, 520, nullptr);
    }

    void UpdateImePosition() {
        HIMC himc = ImmGetContext(_hwnd);
        if (himc) {
            COMPOSITIONFORM cf{};
            cf.dwStyle = CFS_POINT;
            cf.ptCurrentPos = { _lastCaretWinX, _lastCaretWinY + S(2) };
            ImmSetCompositionWindow(himc, &cf);
            ImmReleaseContext(_hwnd, himc);
        }
    }

    void DeleteSelectedOrChar(bool forward) {
        int a = std::min(_editCaret, _editSelStart), b = std::max(_editCaret, _editSelStart);
        if (b > a) { _editText.erase((size_t)a, (size_t)(b - a)); _editCaret = _editSelStart = a; }
        else if (!forward && _editCaret > 0) { _editText.erase((size_t)(_editCaret - 1), 1); _editCaret--; _editSelStart = _editCaret; }
        else if (forward && _editCaret < (int)_editText.size()) _editText.erase((size_t)_editCaret, 1);
    }

    void InsertTextAtCaret(const std::wstring& ins) {
        if (ins.empty()) return;
        int a = std::min(_editCaret, _editSelStart), b = std::max(_editCaret, _editSelStart);
        if (b > a) { _editText.erase((size_t)a, (size_t)(b - a)); _editCaret = a; }
        _editText.insert((size_t)_editCaret, ins);
        _editCaret += (int)ins.size();
        _editSelStart = _editCaret;
    }

    void SetClipboardText(const std::wstring& txt) {
        if (!OpenClipboard(_hwnd)) return;
        EmptyClipboard();
        HGLOBAL hg = GlobalAlloc(GMEM_MOVEABLE, (txt.size() + 1) * sizeof(wchar_t));
        if (hg) {
            void* p = GlobalLock(hg);
            std::memcpy(p, txt.c_str(), (txt.size() + 1) * sizeof(wchar_t));
            GlobalUnlock(hg);
            SetClipboardData(CF_UNICODETEXT, hg);
        }
        CloseClipboard();
    }

    std::wstring GetClipboardText() {
        std::wstring out;
        if (!OpenClipboard(_hwnd)) return out;
        HANDLE h = GetClipboardData(CF_UNICODETEXT);
        if (h) { const wchar_t* p = (const wchar_t*)GlobalLock(h); if (p) out = p; GlobalUnlock(h); }
        CloseClipboard();
        return out;
    }

    void HandlePaste() {
        std::wstring clip = GetClipboardText();
        if (clip.empty()) return;
        std::vector<std::wstring> lines;
        std::wstring cur;
        for (size_t i = 0; i < clip.size(); i++) {
            if (clip[i] == L'\r') continue;
            if (clip[i] == L'\n') { lines.push_back(cur); cur.clear(); }
            else cur.push_back(clip[i]);
        }
        lines.push_back(cur);

        if (_editMode == EditMode::NewItem && lines.size() > 1) {
            bool added = false;
            for (size_t i = 0; i < lines.size(); i++) {
                std::wstring t = TrimW(i == 0 ? (_editText + lines[i]) : lines[i]);
                if (!t.empty()) { _data.items.push_back({ MakeSimpleId(), t, false, 1.0 }); added = true; }
            }
            if (added) {
                _data.Save(_dataPath);
                NotifyCounterChanged();
                _editText.clear(); _editCaret = _editSelStart = 0;
                RelayoutRows();
                _targetScrollY = MaxScroll(); _scrollY = MaxScroll();
                ComposeAndPresent();
            }
            return;
        }

        std::wstring single;
        for (wchar_t c : clip) single.push_back((c == L'\r' || c == L'\n') ? L' ' : c);
        InsertTextAtCaret(single);
        ResetCaretBlink();
        RelayoutRows();
        if (_editMode == EditMode::NewItem) { _targetScrollY = MaxScroll(); _scrollY = MaxScroll(); }
        ComposeAndPresent();
    }

    void HandleInlineKeyDown(WPARAM vk) {
        bool ctrl = (GetKeyState(VK_CONTROL) & 0x8000) != 0;
        bool shift = (GetKeyState(VK_SHIFT) & 0x8000) != 0;

        if (vk == VK_RETURN) { CommitInlineEdit(_editMode == EditMode::NewItem); return; }
        if (vk == VK_ESCAPE) { EndInlineEditCore(); return; }
        if (ctrl && vk == 'A') { _editSelStart = 0; _editCaret = (int)_editText.size(); ResetCaretBlink(); ComposeAndPresent(); return; }
        if (ctrl && vk == 'C') {
            int a = std::min(_editCaret, _editSelStart), b = std::max(_editCaret, _editSelStart);
            if (b > a) SetClipboardText(_editText.substr(a, b - a));
            return;
        }
        if (ctrl && vk == 'X') {
            int a = std::min(_editCaret, _editSelStart), b = std::max(_editCaret, _editSelStart);
            if (b > a) { SetClipboardText(_editText.substr(a, b - a)); DeleteSelectedOrChar(false); ResetCaretBlink(); RelayoutRows(); ComposeAndPresent(); }
            return;
        }
        if (ctrl && vk == 'V') { HandlePaste(); return; }
        if (vk == VK_BACK) { DeleteSelectedOrChar(false); ResetCaretBlink(); RelayoutRows(); ComposeAndPresent(); return; }
        if (vk == VK_DELETE) { DeleteSelectedOrChar(true); ResetCaretBlink(); RelayoutRows(); ComposeAndPresent(); return; }
        if (vk == VK_LEFT) {
            if (!shift && _editCaret != _editSelStart) _editCaret = std::min(_editCaret, _editSelStart);
            else if (_editCaret > 0) _editCaret--;
            if (!shift) _editSelStart = _editCaret;
            ResetCaretBlink(); ComposeAndPresent(); return;
        }
        if (vk == VK_RIGHT) {
            if (!shift && _editCaret != _editSelStart) _editCaret = std::max(_editCaret, _editSelStart);
            else if (_editCaret < (int)_editText.size()) _editCaret++;
            if (!shift) _editSelStart = _editCaret;
            ResetCaretBlink(); ComposeAndPresent(); return;
        }
        if (vk == VK_HOME) { _editCaret = 0; if (!shift) _editSelStart = 0; ResetCaretBlink(); ComposeAndPresent(); return; }
        if (vk == VK_END) { _editCaret = (int)_editText.size(); if (!shift) _editSelStart = _editCaret; ResetCaretBlink(); ComposeAndPresent(); return; }
    }

    // ---------- Hit Testing ----------
    int HitTestResizeZone(int x, int y) const {
        int g = S(9), l = Pad(), r = Pad() + _cardW, t = Pad(), b = Pad() + _cardH;
        if (x < l - S(5) || x > r + S(5) || y < t - S(5) || y > b + S(5)) return 0;
        int z = 0;
        if (x <= l + g) z |= 1; else if (x >= r - g) z |= 2;
        if (y <= t + g) z |= 4; else if (y >= b - g) z |= 8;
        return z;
    }

    int HitTestHeaderBtn(int x, int y) const {
        if (!_windowHovered || _editMode == EditMode::EditTitle) return -1;
        if (PtInRc(_rcAddBtn, x, y)) return 0;
        if (PtInRc(_rcStyleBtn, x, y)) return 1;
        return -1;
    }

    void HitTestRow(int x, int y, int& rowIdx, int& action) const {
        rowIdx = -2; action = 0;
        if (x < ViewLeft() || x > ViewLeft() + ViewW() || y < ViewTop() || y > ViewTop() + ViewH()) return;
        int lx = x - ViewLeft(), docY = (y - ViewTop()) + (int)std::llround(_scrollY);
        for (int i = 0; i < (int)_rows.size(); i++) {
            const auto& r = _rows[i];
            if (docY >= r.top && docY < r.Bottom()) {
                rowIdx = i;
                RECT cbHit = { r.cbRect.left - S(6), r.cbRect.top - S(6), r.cbRect.right + S(6), r.cbRect.bottom + S(6) };
                if (PtInRc(r.delRect, lx, docY)) action = 3;
                else if (PtInRc(r.editRect, lx, docY)) action = 2;
                else if (PtInRc(cbHit, lx, docY)) action = 1;
                else action = 0;
                return;
            }
        }
        if (docY >= _newRow.top && docY < _newRow.Bottom() + S(28)) { rowIdx = -1; action = 0; }
    }

    HCURSOR CursorForZone(int z) const {
        if (z == 5 || z == 10) return _curSizeNWSE;
        if (z == 6 || z == 9) return _curSizeNESW;
        if (z & 3) return _curSizeWE;
        if (z & 12) return _curSizeNS;
        return _curArrow;
    }

    // ---------- Actions ----------
    void ToggleTodo(int idx) {
        if (idx < 0 || idx >= (int)_data.items.size()) return;
        _data.items[idx].done = !_data.items[idx].done;
        _data.items[idx].animT = 0.0;
        _data.Save(_dataPath);
        NotifyCounterChanged();
        UpdateHeaderButtons();
        EnsureAnimTimer();
        ComposeAndPresent();
    }

    void DeleteTodo(int idx) {
        if (idx < 0 || idx >= (int)_data.items.size()) return;
        _data.items.erase(_data.items.begin() + idx);
        _data.Save(_dataPath);
        _hoverRow = -2;
        NotifyCounterChanged();
        RelayoutRows();
        ComposeAndPresent();
    }

    void MoveTodo(int idx, int delta) {
        int t = idx + delta;
        if (idx < 0 || idx >= (int)_data.items.size() || t < 0 || t >= (int)_data.items.size()) return;
        std::swap(_data.items[idx], _data.items[t]);
        _data.Save(_dataPath);
        RelayoutRows();
        ComposeAndPresent();
    }

    void ResetAllChecks() {
        for (auto& it : _data.items) { it.done = false; it.animT = 1.0; }
        _data.lastResetDate = TodayDateString();
        _data.Save(_dataPath);
        NotifyCounterChanged();
        UpdateHeaderButtons();
        ComposeAndPresent();
    }

    void ClearCompleted() {
        _data.items.erase(std::remove_if(_data.items.begin(), _data.items.end(), [](const TodoItem& it) { return it.done; }), _data.items.end());
        _data.Save(_dataPath);
        NotifyCounterChanged();
        RelayoutRows();
        ComposeAndPresent();
    }

    void CheckDailyReset(bool redraw) {
        std::wstring today = TodayDateString();
        if (_cfg.dailyReset && _data.lastResetDate != today) {
            for (auto& it : _data.items) { it.done = false; it.animT = 1.0; }
            _data.lastResetDate = today;
            _data.Save(_dataPath);
            if (redraw) { NotifyCounterChanged(); UpdateHeaderButtons(); ComposeAndPresent(); }
        }
    }

    void CycleStyle() {
        if (_cfg.style == L"light") SetStyle(L"dark");
        else if (_cfg.style == L"dark") SetStyle(L"liquid");
        else SetStyle(L"light");
    }

    void SetStyle(const std::wstring& st) {
        if (_cfg.style == st) return;
        _cfg.style = st;
        SaveSettings();
        RebuildBaseSurface();
        ComposeAndPresent();
        TrimMemorySoon();
    }

    void SetFontSize(int sz) {
        sz = ClampI(sz, 12, 22);
        if (_cfg.fontSize == sz) return;
        _cfg.fontSize = sz;
        SaveSettings();
        RebuildFonts();
        RelayoutRows();
        ComposeAndPresent();
        TrimMemorySoon();
    }

    void ToggleAutostart() {
        _cfg.autostart = !_cfg.autostart;
        HKEY k = nullptr;
        if (RegOpenKeyExW(HKEY_CURRENT_USER, AutostartKey, 0, KEY_SET_VALUE, &k) == ERROR_SUCCESS) {
            if (_cfg.autostart) {
                std::wstring val = L"\"" + _exePath + L"\"";
                RegSetValueExW(k, AutostartName, 0, REG_SZ, (const BYTE*)val.c_str(), (DWORD)((val.size() + 1) * sizeof(wchar_t)));
            } else RegDeleteValueW(k, AutostartName);
            RegCloseKey(k);
        }
        SaveSettings();
    }

    void ResetPosAndSize() {
        _cardW = S(360); _cardH = S(440);
        RECT wa{}; SystemParametersInfoW(SPI_GETWORKAREA, 0, &wa, 0);
        int re = wa.right > 0 ? wa.right : _screenW;
        _cardX = std::max(S(24), re - _cardW - S(420));
        _cardY = (wa.top >= 0 ? wa.top : 0) + S(56);
        ClampCardToScreen();
        RelayoutRows();
        RebuildBaseSurface();
        ComposeAndPresent();
        SaveSettings();
        PinToBottom();
        TrimMemorySoon();
    }

    void ShowContextMenu(int sx, int sy, int targetRow) {
        if (_editMode != EditMode::None) CommitInlineEdit(false);
        HMENU menu = CreatePopupMenu();
        if (targetRow >= 0 && targetRow < (int)_data.items.size()) {
            AppendMenuW(menu, MF_STRING, 201, L"原位编辑此项");
            AppendMenuW(menu, targetRow > 0 ? MF_STRING : MF_GRAYED, 202, L"上移此项");
            AppendMenuW(menu, targetRow < (int)_data.items.size() - 1 ? MF_STRING : MF_GRAYED, 203, L"下移此项");
            AppendMenuW(menu, MF_STRING, 204, L"删除此项");
            AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        }
        AppendMenuW(menu, MF_STRING, 101, L"＋ 在面板填写新待办");
        AppendMenuW(menu, MF_STRING, 103, L"修改清单标题");
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, _data.DoneCount() > 0 ? MF_STRING : MF_GRAYED, 104, L"重置全部勾选");
        AppendMenuW(menu, _data.DoneCount() > 0 ? MF_STRING : MF_GRAYED, 105, L"清除已完成项");
        AppendMenuW(menu, MF_STRING | (_cfg.dailyReset ? MF_CHECKED : 0), 106, L"每日零点自动重置勾选");
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, MF_STRING | (_cfg.style == L"light" ? MF_CHECKED : 0), 110, L"奶白灰（浅色新拟态）");
        AppendMenuW(menu, MF_STRING | (_cfg.style == L"dark" ? MF_CHECKED : 0), 111, L"炭灰（深色新拟态）");
        AppendMenuW(menu, MF_STRING | (_cfg.style == L"liquid" ? MF_CHECKED : 0), 112, L"液态玻璃凹凸");
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, MF_STRING | (_cfg.fontSize <= 13 ? MF_CHECKED : 0), 120, L"字号：小");
        AppendMenuW(menu, MF_STRING | (_cfg.fontSize >= 14 && _cfg.fontSize <= 16 ? MF_CHECKED : 0), 121, L"字号：中（默认）");
        AppendMenuW(menu, MF_STRING | (_cfg.fontSize >= 17 ? MF_CHECKED : 0), 122, L"字号：大");
        AppendMenuW(menu, MF_SEPARATOR, 0, nullptr);
        AppendMenuW(menu, MF_STRING | (_cfg.autostart ? MF_CHECKED : 0), 130, L"开机自启");
        AppendMenuW(menu, MF_STRING, 131, L"重置位置与大小");
        AppendMenuW(menu, MF_STRING, 199, L"退出");

        SetForegroundWindow(_hwnd);
        int cmd = TrackPopupMenuEx(menu, TPM_RETURNCMD | TPM_RIGHTBUTTON, sx, sy, _hwnd, nullptr);
        DestroyMenu(menu);
        PinToBottom();

        switch (cmd) {
            case 201: BeginInlineEdit(EditMode::EditItem, targetRow); break;
            case 202: MoveTodo(targetRow, -1); break;
            case 203: MoveTodo(targetRow, 1); break;
            case 204: DeleteTodo(targetRow); break;
            case 101: BeginInlineEdit(EditMode::NewItem); break;
            case 103: BeginInlineEdit(EditMode::EditTitle); break;
            case 104: ResetAllChecks(); break;
            case 105: ClearCompleted(); break;
            case 106: _cfg.dailyReset = !_cfg.dailyReset; SaveSettings(); break;
            case 110: SetStyle(L"light"); break;
            case 111: SetStyle(L"dark"); break;
            case 112: SetStyle(L"liquid"); break;
            case 120: SetFontSize(13); break;
            case 121: SetFontSize(15); break;
            case 122: SetFontSize(18); break;
            case 130: ToggleAutostart(); break;
            case 131: ResetPosAndSize(); break;
            case 199: DestroyWindow(_hwnd); break;
        }
    }

    void AddTrayIcon() {
        Bitmap bmp(32, 32, PixelFormat32bppARGB);
        Graphics g(&bmp);
        g.SetSmoothingMode(SmoothingModeAntiAlias);
        GraphicsPath gp; AddRoundedRectPath(gp, 2, 2, 28, 28, 8);
        LinearGradientBrush br(Point(0, 0), Point(32, 32), Color(54, 60, 70), Color(28, 32, 38));
        g.FillPath(&br, &gp);
        Pen pen(Color(245, 248, 252), 2.8f);
        pen.SetStartCap(LineCapRound); pen.SetEndCap(LineCapRound); pen.SetLineJoin(LineJoinRound);
        PointF pts[3] = { {9, 16.5f}, {14, 21.5f}, {23.5f, 11} };
        g.DrawLines(&pen, pts, 3);
        bmp.GetHICON(&_trayIcon);

        NOTIFYICONDATAW nid{};
        nid.cbSize = sizeof(nid);
        nid.hWnd = _hwnd;
        nid.uID = 1;
        nid.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP;
        nid.uCallbackMessage = WM_TRAY;
        nid.hIcon = _trayIcon;
        wcsncpy_s(nid.szTip, L"To do list 桌面待办（右键管理）", _TRUNCATE);
        _trayAdded = Shell_NotifyIconW(NIM_ADD, &nid) != FALSE;
    }

    void RemoveTrayIcon() {
        if (_trayAdded) {
            NOTIFYICONDATAW nid{}; nid.cbSize = sizeof(nid); nid.hWnd = _hwnd; nid.uID = 1;
            Shell_NotifyIconW(NIM_DELETE, &nid);
            _trayAdded = false;
        }
        if (_trayIcon) { DestroyIcon(_trayIcon); _trayIcon = nullptr; }
    }

    void PinToBottom() {
        if (_hwnd) SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    void EnsureAnimTimer() {
        if (!_animRunning && _hwnd) {
            _animRunning = true;
            _lastAnimTick = GetTickCount64();
            SetTimer(_hwnd, TID_ANIM, 16, nullptr);
        }
    }

    void TrimMemorySoon() {
        if (_hwnd) SetTimer(_hwnd, TID_TRIM, 1500, nullptr);
    }

    static LRESULT CALLBACK StaticWndProc(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp) {
        TodoWidgetApp* self = (TodoWidgetApp*)GetWindowLongPtrW(hwnd, GWLP_USERDATA);
        if (msg == WM_NCCREATE) {
            auto* cs = (CREATESTRUCTW*)lp;
            self = (TodoWidgetApp*)cs->lpCreateParams;
            SetWindowLongPtrW(hwnd, GWLP_USERDATA, (LONG_PTR)self);
        }
        return self ? self->HandleMsg(hwnd, msg, wp, lp) : DefWindowProcW(hwnd, msg, wp, lp);
    }

    LRESULT HandleMsg(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp) {
        switch (msg) {
            case WM_MOUSEACTIVATE:
                return (_editMode != EditMode::None) ? MA_ACTIVATE : MA_NOACTIVATE;

            case WM_WINDOWPOSCHANGING: {
                auto* wpos = (WINDOWPOS*)lp;
                wpos->hwndInsertAfter = HWND_BOTTOM;
                wpos->flags &= ~SWP_NOZORDER;
                return 0;
            }

            case WM_KILLFOCUS:
                if (_editMode != EditMode::None) CommitInlineEdit(false);
                return 0;

            case WM_KEYDOWN:
                if (_editMode != EditMode::None) { HandleInlineKeyDown(wp); return 0; }
                break;

            case WM_CHAR:
                if (_editMode != EditMode::None) {
                    wchar_t ch = (wchar_t)wp;
                    if (ch >= 32) {
                        InsertTextAtCaret(std::wstring(1, ch));
                        ResetCaretBlink();
                        RelayoutRows();
                        if (_editMode == EditMode::NewItem) { _targetScrollY = MaxScroll(); _scrollY = MaxScroll(); }
                        ComposeAndPresent();
                    }
                    return 0;
                }
                break;

            case WM_IME_STARTCOMPOSITION:
                if (_editMode != EditMode::None) { UpdateImePosition(); return 0; }
                break;

            case WM_IME_COMPOSITION:
                if (_editMode != EditMode::None) {
                    if (lp & GCS_RESULTSTR) {
                        _imeComp.clear();
                    } else if (lp & GCS_COMPSTR) {
                        HIMC himc = ImmGetContext(hwnd);
                        if (himc) {
                            LONG bytes = ImmGetCompositionStringW(himc, GCS_COMPSTR, nullptr, 0);
                            if (bytes > 0) {
                                std::wstring buf((size_t)bytes / sizeof(wchar_t), L'\0');
                                ImmGetCompositionStringW(himc, GCS_COMPSTR, &buf[0], (DWORD)bytes);
                                _imeComp = buf;
                            } else _imeComp.clear();
                            ImmReleaseContext(hwnd, himc);
                        }
                        RelayoutRows();
                        ComposeAndPresent();
                    }
                    return DefWindowProcW(hwnd, msg, wp, lp);
                }
                break;

            case WM_IME_ENDCOMPOSITION:
                if (_editMode != EditMode::None) { _imeComp.clear(); RelayoutRows(); ComposeAndPresent(); return 0; }
                break;

            case WM_LBUTTONDBLCLK: {
                int x = (short)LOWORD(lp), y = (short)HIWORD(lp);
                if (HitTestHeaderBtn(x, y) >= 0) return 0;
                if (PtInRc(_rcTitleHit, x, y)) { BeginInlineEdit(EditMode::EditTitle); return 0; }
                int rIdx, act; HitTestRow(x, y, rIdx, act);
                if (rIdx >= 0 && act != 1) BeginInlineEdit(EditMode::EditItem, rIdx);
                else if (rIdx == -1) BeginInlineEdit(EditMode::NewItem);
                return 0;
            }

            case WM_LBUTTONDOWN: {
                int x = (short)LOWORD(lp), y = (short)HIWORD(lp);
                int hBtn = HitTestHeaderBtn(x, y);
                if (hBtn == 0) { BeginInlineEdit(EditMode::NewItem); return 0; }
                if (hBtn == 1) { CycleStyle(); return 0; }

                if (_rcThumb.right > _rcThumb.left && PtInRc(_rcThumb, x, y) && MaxScroll() > 0) {
                    POINT pt; GetCursorPos(&pt);
                    _draggingThumb = true; _thumbDragStartY = pt.y; _thumbDragStartScroll = _scrollY;
                    _scrollBarAlpha = 1.0; SetCapture(hwnd); return 0;
                }

                int rz = HitTestResizeZone(x, y);
                if (rz != 0) {
                    if (_editMode != EditMode::None) CommitInlineEdit(false);
                    POINT pt; GetCursorPos(&pt);
                    _resizeZone = rz; _dragStartMouseX = pt.x; _dragStartMouseY = pt.y;
                    _dragStartCardX = _cardX; _dragStartCardY = _cardY; _dragStartCardW = _cardW; _dragStartCardH = _cardH;
                    SetCapture(hwnd); return 0;
                }

                if (_editMode == EditMode::EditTitle && PtInRc(_rcTitleHit, x, y)) {
                    _editCaret = _editSelStart = (int)_editText.size(); ResetCaretBlink(); ComposeAndPresent(); return 0;
                }

                int rIdx, act; HitTestRow(x, y, rIdx, act);
                if (rIdx == -1) {
                    if (_editMode != EditMode::NewItem) BeginInlineEdit(EditMode::NewItem);
                    else { _editCaret = _editSelStart = (int)_editText.size(); ResetCaretBlink(); ComposeAndPresent(); }
                    return 0;
                }
                if (rIdx >= 0) {
                    if (_editMode == EditMode::EditItem && _editIndex == rIdx && act != 1) {
                        _editCaret = _editSelStart = (int)_editText.size(); ResetCaretBlink(); ComposeAndPresent(); return 0;
                    }
                    if (_editMode != EditMode::None) CommitInlineEdit(false);
                    if (act == 3) { DeleteTodo(rIdx); return 0; }
                    if (act == 2) { BeginInlineEdit(EditMode::EditItem, rIdx); return 0; }
                    ToggleTodo(rIdx); return 0;
                }

                if (_editMode != EditMode::None) CommitInlineEdit(false);
                if (x >= Pad() && x <= Pad() + _cardW && y >= Pad() && y <= Pad() + _cardH) {
                    POINT pt; GetCursorPos(&pt);
                    _draggingWin = true; _dragStartMouseX = pt.x; _dragStartMouseY = pt.y;
                    _dragStartCardX = _cardX; _dragStartCardY = _cardY;
                    SetCapture(hwnd);
                }
                return 0;
            }

            case WM_MOUSEMOVE: {
                if (!_mouseTracking) {
                    TRACKMOUSEEVENT tme{ sizeof(tme), TME_LEAVE, hwnd, 0 };
                    TrackMouseEvent(&tme); _mouseTracking = true;
                }
                bool needRedraw = false;
                if (!_windowHovered) { _windowHovered = true; needRedraw = true; }

                if (_draggingThumb && MaxScroll() > 0) {
                    POINT pt; GetCursorPos(&pt);
                    int trackH = std::max(20, ViewH() - S(12));
                    int thumbH = std::max(S(28), (int)std::llround(trackH * ((double)ViewH() / _totalContentH)));
                    int travel = std::max(1, trackH - thumbH);
                    double ratio = (double)(pt.y - _thumbDragStartY) / travel;
                    _scrollY = ClampD(_thumbDragStartScroll + ratio * MaxScroll(), 0.0, MaxScroll());
                    _targetScrollY = _scrollY;
                    ComposeAndPresent(); return 0;
                }
                if (_resizeZone != 0) {
                    POINT pt; GetCursorPos(&pt);
                    int dx = pt.x - _dragStartMouseX, dy = pt.y - _dragStartMouseY;
                    int l = _dragStartCardX, t = _dragStartCardY, r = _dragStartCardX + _dragStartCardW, b = _dragStartCardY + _dragStartCardH;
                    int minW = S(MinCardW), maxW = S(MaxCardW), minH = S(MinCardH), maxH = S(MaxCardH);
                    if (_resizeZone & 1) l = ClampI(l + dx, r - maxW, r - minW);
                    if (_resizeZone & 2) r = ClampI(r + dx, l + minW, l + maxW);
                    if (_resizeZone & 4) t = ClampI(t + dy, b - maxH, b - minH);
                    if (_resizeZone & 8) b = ClampI(b + dy, t + minH, t + maxH);
                    bool wChanged = (r - l) != _cardW;
                    _cardX = l; _cardY = t; _cardW = r - l; _cardH = b - t;
                    if (GetTickCount64() - _lastBaseTick >= 28) {
                        if (wChanged) RelayoutRows(); else UpdateHeaderButtons();
                        RebuildBaseSurface(); ComposeAndPresent();
                    }
                    return 0;
                }
                if (_draggingWin) {
                    POINT pt; GetCursorPos(&pt);
                    _cardX = _dragStartCardX + (pt.x - _dragStartMouseX);
                    _cardY = _dragStartCardY + (pt.y - _dragStartMouseY);
                    if (_cfg.style == L"liquid" && GetTickCount64() - _lastBaseTick >= 26) {
                        RebuildBaseSurface(); ComposeAndPresent();
                    } else {
                        SetWindowPos(hwnd, HWND_BOTTOM, WinX(), WinY(), WinW(), WinH(), SWP_NOSIZE | SWP_NOACTIVATE);
                    }
                    return 0;
                }

                int x = (short)LOWORD(lp), y = (short)HIWORD(lp);
                int hBtn = HitTestHeaderBtn(x, y), rIdx, act;
                HitTestRow(x, y, rIdx, act);
                int rz = (hBtn >= 0) ? 0 : HitTestResizeZone(x, y);

                HCURSOR cur = _curArrow;
                if (rz != 0) cur = CursorForZone(rz);
                else if (hBtn >= 0) cur = _curHand;
                else if (rIdx == -1 || (_editMode == EditMode::EditItem && _editIndex == rIdx && act != 1) || (_editMode == EditMode::EditTitle && PtInRc(_rcTitleHit, x, y)))
                    cur = _curIBeam;
                else if (rIdx >= 0) cur = _curHand;
                SetCursor(cur);

                if (hBtn != _hoverHeaderBtn) { _hoverHeaderBtn = hBtn; needRedraw = true; }
                if (rIdx != _hoverRow || act != _hoverRowAction) { _hoverRow = rIdx; _hoverRowAction = act; needRedraw = true; }
                if (needRedraw) ComposeAndPresent();
                return 0;
            }

            case WM_MOUSELEAVE:
                _mouseTracking = false;
                if (!_draggingWin && !_draggingThumb && _resizeZone == 0) {
                    _windowHovered = false; _hoverHeaderBtn = -1; _hoverRow = -2; _hoverRowAction = 0;
                    ComposeAndPresent();
                }
                return 0;

            case WM_LBUTTONUP:
                if (_draggingThumb) {
                    _draggingThumb = false; ReleaseCapture(); _lastScrollTick = GetTickCount64(); EnsureAnimTimer(); ComposeAndPresent();
                } else if (_resizeZone != 0) {
                    _resizeZone = 0; ReleaseCapture(); RelayoutRows(); RebuildBaseSurface(); ComposeAndPresent();
                    SaveSettings(); PinToBottom(); TrimMemorySoon();
                } else if (_draggingWin) {
                    _draggingWin = false; ReleaseCapture();
                    if (_cfg.style == L"liquid") { RebuildBaseSurface(); ComposeAndPresent(); }
                    SaveSettings(); PinToBottom(); TrimMemorySoon();
                }
                return 0;

            case WM_RBUTTONUP: {
                int x = (short)LOWORD(lp), y = (short)HIWORD(lp), rIdx, act;
                HitTestRow(x, y, rIdx, act);
                POINT pt; GetCursorPos(&pt);
                ShowContextMenu(pt.x, pt.y, rIdx >= 0 ? rIdx : -1);
                return 0;
            }

            case WM_MOUSEWHEEL: {
                short delta = GET_WHEEL_DELTA_WPARAM(wp);
                if (LOWORD(wp) & MK_CONTROL) { SetFontSize(_cfg.fontSize + (delta > 0 ? 1 : -1)); return 0; }
                if (MaxScroll() > 0) {
                    _targetScrollY = ClampD(_targetScrollY - S(68) * (delta / 120.0), 0.0, MaxScroll());
                    _scrollBarAlpha = 1.0; _lastScrollTick = GetTickCount64(); EnsureAnimTimer();
                }
                return 0;
            }

            case WM_TIMER:
                if (wp == TID_CARET) {
                    if (_editMode != EditMode::None) { _caretVisible = !_caretVisible; ComposeAndPresent(); }
                    else KillTimer(hwnd, TID_CARET);
                } else if (wp == TID_ANIM) {
                    ULONGLONG now = GetTickCount64();
                    double dt = std::min(0.05, std::max(0.008, (now - _lastAnimTick) / 1000.0));
                    _lastAnimTick = now;

                    bool anyActive = false;
                    bool changed = false;

                    // 1. Scroll inertia
                    double diff = _targetScrollY - _scrollY;
                    if (std::fabs(diff) > 0.35) { _scrollY += diff * 0.26; changed = true; anyActive = true; }
                    else if (_scrollY != _targetScrollY) { _scrollY = _targetScrollY; changed = true; }

                    if (!_draggingThumb && now - _lastScrollTick > 850 && _scrollBarAlpha > 0) {
                        _scrollBarAlpha = std::max(0.0, _scrollBarAlpha - 0.08);
                        changed = true;
                        if (_scrollBarAlpha > 0) anyActive = true;
                    } else if (_scrollBarAlpha > 0 && !_draggingThumb) {
                        anyActive = true;
                    }

                    // 2. Progress counter 380ms 2-stage breath animation
                    if (_counterAnimT < 1.0) {
                        _counterAnimT = Clamp01((now - _counterAnimStart) / 380.0);
                        changed = true;
                        if (_counterAnimT < 1.0) anyActive = true;
                    }

                    // 3. Checkbox 280ms tactile spring animation
                    for (auto& it : _data.items) {
                        if (it.animT < 1.0) {
                            it.animT = Clamp01(it.animT + dt / 0.28);
                            changed = true;
                            if (it.animT < 1.0) anyActive = true;
                        }
                    }

                    if (changed) ComposeAndPresent();
                    if (!anyActive) { KillTimer(hwnd, TID_ANIM); _animRunning = false; }
                } else if (wp == TID_WATCH) {
                    CheckDailyReset(true);
                    if (_cfg.style == L"liquid" && _sampler.HasChanged()) {
                        _sampler.Reload(_screenW, _screenH); RebuildBaseSurface(); ComposeAndPresent(); TrimMemorySoon();
                    }
                } else if (wp == TID_TRIM) {
                    KillTimer(hwnd, TID_TRIM);
                    if (!_draggingWin && _resizeZone == 0) _sampler.ReleaseCache();
                    SetProcessWorkingSetSize(GetCurrentProcess(), (SIZE_T)-1, (SIZE_T)-1);
                }
                return 0;

            case WM_SETTINGCHANGE:
                if (_cfg.style == L"liquid" && (wp == SPI_SETDESKWALLPAPER || _sampler.HasChanged())) {
                    _sampler.Reload(_screenW, _screenH); RebuildBaseSurface(); ComposeAndPresent(); TrimMemorySoon();
                }
                return 0;

            case WM_DISPLAYCHANGE:
            case WM_POWERBROADCAST:
                if (msg == WM_DISPLAYCHANGE || wp == PBT_APMRESUMEAUTOMATIC) {
                    _screenW = GetSystemMetrics(SM_CXSCREEN); _screenH = GetSystemMetrics(SM_CYSCREEN);
                    ClampCardToScreen();
                    if (_cfg.style == L"liquid") _sampler.Reload(_screenW, _screenH);
                    RebuildBaseSurface(); ComposeAndPresent(); PinToBottom(); TrimMemorySoon();
                }
                return 0;

            case WM_TRAY:
                if (lp == WM_RBUTTONUP || lp == WM_LBUTTONUP) { POINT pt; GetCursorPos(&pt); ShowContextMenu(pt.x, pt.y, -1); }
                return 0;

            case WM_CLOSE:
                DestroyWindow(hwnd); return 0;

            case WM_DESTROY:
                if (_editMode != EditMode::None) CommitInlineEdit(false);
                SaveSettings(); RemoveTrayIcon(); PostQuitMessage(0); return 0;
        }
        return DefWindowProcW(hwnd, msg, wp, lp);
    }

public:
    ~TodoWidgetApp() {
        RemoveTrayIcon();
        DeleteFonts();
        DisposeFrame();
    }

    int Run(HINSTANCE hInst) {
        SetProcessDPIAware();
        wchar_t exeBuf[MAX_PATH]{};
        GetModuleFileNameW(nullptr, exeBuf, MAX_PATH);
        _exePath = exeBuf;
        size_t sl = _exePath.find_last_of(L"\\/");
        _dir = (sl != std::wstring::npos) ? _exePath.substr(0, sl + 1) : L"";
        _dataPath = _dir + L"data.json";
        _settingsPath = _dir + L"settings.json";

        HDC sdc = GetDC(nullptr);
        int dpi = GetDeviceCaps(sdc, LOGPIXELSX);
        ReleaseDC(nullptr, sdc);
        _dpi = dpi > 0 ? dpi / 96.0f : 1.0f;
        _screenW = GetSystemMetrics(SM_CXSCREEN);
        _screenH = GetSystemMetrics(SM_CYSCREEN);

        _curArrow = LoadCursorW(nullptr, IDC_ARROW);
        _curIBeam = LoadCursorW(nullptr, IDC_IBEAM);
        _curHand = LoadCursorW(nullptr, IDC_HAND);
        _curSizeNWSE = LoadCursorW(nullptr, IDC_SIZENWSE);
        _curSizeNESW = LoadCursorW(nullptr, IDC_SIZENESW);
        _curSizeWE = LoadCursorW(nullptr, IDC_SIZEWE);
        _curSizeNS = LoadCursorW(nullptr, IDC_SIZENS);

        _cfg.Load(_settingsPath);
        _data.Load(_dataPath);
        if (GetFileAttributesW(_dataPath.c_str()) == INVALID_FILE_ATTRIBUTES) _data.Save(_dataPath);
        CheckDailyReset(false);
        _curCounterStr = _prevCounterStr = MakeCounterString();

        _cardW = S(_cfg.w); _cardH = S(_cfg.h);
        if (_cfg.x == INT_MIN || _cfg.y == INT_MIN) {
            RECT wa{}; SystemParametersInfoW(SPI_GETWORKAREA, 0, &wa, 0);
            int re = wa.right > 0 ? wa.right : _screenW;
            _cardX = std::max(S(24), re - _cardW - S(420));
            _cardY = (wa.top >= 0 ? wa.top : 0) + S(56);
        } else {
            _cardX = _cfg.x; _cardY = _cfg.y;
        }
        ClampCardToScreen();

        if (_cfg.style == L"liquid") _sampler.Reload(_screenW, _screenH);
        RebuildFonts();
        RelayoutRows();
        RebuildBaseSurface();

        WNDCLASSEXW wc{};
        wc.cbSize = sizeof(wc);
        wc.style = CS_DBLCLKS;
        wc.lpfnWndProc = StaticWndProc;
        wc.hInstance = hInst;
        wc.hCursor = _curArrow;
        wc.lpszClassName = WndClassName;
        RegisterClassExW(&wc);

        DWORD exStyle = WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        _hwnd = CreateWindowExW(exStyle, WndClassName, L"To do list", WS_POPUP,
            WinX(), WinY(), WinW(), WinH(), nullptr, nullptr, hInst, this);

        AddTrayIcon();
        ComposeAndPresent();
        SetWindowPos(_hwnd, HWND_BOTTOM, WinX(), WinY(), WinW(), WinH(), SWP_SHOWWINDOW | SWP_NOACTIVATE);
        SetTimer(_hwnd, TID_WATCH, 5000, nullptr);
        TrimMemorySoon();

        MSG msg;
        while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }
        return 0;
    }
};

int WINAPI wWinMain(HINSTANCE hInst, HINSTANCE, PWSTR, int) {
    HANDLE mutex = CreateMutexW(nullptr, TRUE, L"NeuTactileDesktopTodoWidget_SingleInstance_v4");
    if (!mutex || GetLastError() == ERROR_ALREADY_EXISTS) {
        if (mutex) CloseHandle(mutex);
        return 0;
    }

    GdiplusStartupInput gsi;
    ULONG_PTR gdiToken = 0;
    GdiplusStartup(&gdiToken, &gsi, nullptr);

    int rc = 0;
    {
        TodoWidgetApp app;
        rc = app.Run(hInst);
    }

    GdiplusShutdown(gdiToken);
    CloseHandle(mutex);
    return rc;
}
