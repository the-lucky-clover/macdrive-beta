/**
 * Theme.cpp - Theme implementation
 */

#include "Theme.h"
#include <dwmapi.h>

namespace MacDisk::GUI {

// Theme resources that need initialization
static HBRUSH s_backgroundBrush = nullptr;
static HBRUSH s_surfaceBrush = nullptr;
static HBRUSH s_accentBrush = nullptr;
static HBRUSH s_primaryBrush = nullptr;
static HFONT s_titleFont = nullptr;
static HFONT s_headerFont = nullptr;
static HFONT s_bodyFont = nullptr;
static HFONT s_smallFont = nullptr;

void InitializeTheme() {
    s_backgroundBrush = Theme::CreateBrush(Theme::Background);
    s_surfaceBrush = Theme::CreateBrush(Theme::Surface);
    s_accentBrush = Theme::CreateBrush(Theme::Accent);
    s_primaryBrush = Theme::CreateBrush(Theme::Primary);
    
    s_titleFont = Theme::CreateFont(Theme::TitleFontSize, true);
    s_headerFont = Theme::CreateFont(Theme::HeaderFontSize, true);
    s_bodyFont = Theme::CreateFont(Theme::BodyFontSize, false);
    s_smallFont = Theme::CreateFont(Theme::SmallFontSize, false);
}

void CleanupTheme() {
    if (s_backgroundBrush) DeleteObject(s_backgroundBrush);
    if (s_surfaceBrush) DeleteObject(s_surfaceBrush);
    if (s_accentBrush) DeleteObject(s_accentBrush);
    if (s_primaryBrush) DeleteObject(s_primaryBrush);
    if (s_titleFont) DeleteObject(s_titleFont);
    if (s_headerFont) DeleteObject(s_headerFont);
    if (s_bodyFont) DeleteObject(s_bodyFont);
    if (s_smallFont) DeleteObject(s_smallFont);
}

HBRUSH GetBackgroundBrush() { return s_backgroundBrush; }
HBRUSH GetSurfaceBrush() { return s_surfaceBrush; }
HBRUSH GetAccentBrush() { return s_accentBrush; }
HBRUSH GetPrimaryBrush() { return s_primaryBrush; }
HFONT GetTitleFont() { return s_titleFont; }
HFONT GetHeaderFont() { return s_headerFont; }
HFONT GetBodyFont() { return s_bodyFont; }
HFONT GetSmallFont() { return s_smallFont; }

// Enable dark mode and rounded corners for a window
void ApplyDarkMode(HWND hwnd) {
    // Dark mode attribute (Windows 10 1809+)
    BOOL darkMode = TRUE;
    DwmSetWindowAttribute(hwnd, 20, &darkMode, sizeof(darkMode)); // DWMWA_USE_IMMERSIVE_DARK_MODE
    
    // Rounded corners (Windows 11+)
    int cornerPref = 2; // DWMWCP_ROUND
    DwmSetWindowAttribute(hwnd, 33, &cornerPref, sizeof(cornerPref)); // DWMWA_WINDOW_CORNER_PREFERENCE
    
    // Border color
    COLORREF borderColor = Theme::Primary;
    DwmSetWindowAttribute(hwnd, 34, &borderColor, sizeof(borderColor)); // DWMWA_BORDER_COLOR
    
    // Caption color
    COLORREF captionColor = Theme::Surface;
    DwmSetWindowAttribute(hwnd, 35, &captionColor, sizeof(captionColor)); // DWMWA_CAPTION_COLOR
    
    // Text color
    COLORREF textColor = Theme::Primary;
    DwmSetWindowAttribute(hwnd, 36, &textColor, sizeof(textColor)); // DWMWA_TEXT_COLOR
}

} // namespace MacDisk::GUI
