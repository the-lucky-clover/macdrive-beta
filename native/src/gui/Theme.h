/**
 * Theme.h - Cyberpunk 2077 Megacorp color scheme and styling
 */

#pragma once
#include <windows.h>

namespace MacDisk::GUI {

// Cyberpunk 2077 Megacorp Color Palette
struct Theme {
    // Background colors
    static constexpr COLORREF Background     = RGB(10, 10, 15);
    static constexpr COLORREF Surface        = RGB(18, 18, 25);
    static constexpr COLORREF SurfaceLight   = RGB(30, 30, 40);
    static constexpr COLORREF SurfaceHover   = RGB(40, 40, 55);
    
    // Accent colors (Neon)
    static constexpr COLORREF Primary        = RGB(0, 255, 255);      // Cyan neon
    static constexpr COLORREF Accent         = RGB(255, 0, 128);      // Magenta/Pink neon
    static constexpr COLORREF Success        = RGB(0, 255, 128);      // Green neon
    static constexpr COLORREF Warning        = RGB(255, 200, 0);      // Yellow neon
    static constexpr COLORREF Error          = RGB(255, 50, 50);      // Red
    
    // Text colors
    static constexpr COLORREF Text           = RGB(220, 220, 230);
    static constexpr COLORREF TextSecondary  = RGB(100, 100, 120);
    static constexpr COLORREF TextHighlight  = RGB(0, 255, 255);
    
    // Border
    static constexpr COLORREF Border         = RGB(50, 50, 70);
    static constexpr COLORREF BorderActive   = RGB(0, 255, 255);
    
    // Font settings
    static constexpr int TitleFontSize       = 32;
    static constexpr int HeaderFontSize      = 14;
    static constexpr int BodyFontSize        = 11;
    static constexpr int SmallFontSize       = 9;
    static constexpr const wchar_t* FontName = L"Consolas";
    
    // Helper to create HBRUSH
    static HBRUSH CreateBrush(COLORREF color) {
        return CreateSolidBrush(color);
    }
    
    // Helper to create HFONT
    static HFONT CreateFont(int size, bool bold = false) {
        return ::CreateFontW(
            -size, 0, 0, 0,
            bold ? FW_BOLD : FW_NORMAL,
            FALSE, FALSE, FALSE,
            DEFAULT_CHARSET,
            OUT_DEFAULT_PRECIS,
            CLIP_DEFAULT_PRECIS,
            CLEARTYPE_QUALITY,
            DEFAULT_PITCH | FF_MODERN,
            FontName
        );
    }
};

// Theme lifecycle and helpers
void InitializeTheme();
void CleanupTheme();
HBRUSH GetBackgroundBrush();
HBRUSH GetSurfaceBrush();
HBRUSH GetAccentBrush();
HBRUSH GetPrimaryBrush();
HFONT GetTitleFont();
HFONT GetHeaderFont();
HFONT GetBodyFont();
HFONT GetSmallFont();

// Enable dark mode and rounded corners for a window
void ApplyDarkMode(HWND hwnd);

// Window metrics
struct Metrics {
    static constexpr int WindowWidth    = 800;
    static constexpr int WindowHeight   = 600;
    static constexpr int Padding        = 30;
    static constexpr int HeaderHeight   = 90;
    static constexpr int ButtonHeight   = 42;
    static constexpr int ButtonPadding  = 15;
    static constexpr int ListHeight     = 220;
    static constexpr int DetailsHeight  = 70;
    static constexpr int AccentLineHeight = 4;
};

} // namespace MacDisk::GUI
