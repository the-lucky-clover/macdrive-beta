/**
 * MacDisk Native - Windows application for mounting Mac HFS+/APFS drives
 * Cyberpunk 2077 Megacorp UI Edition
 * 
 * Copyright (c) 2025 MacDisk Project
 */

#include <windows.h>
#include <commctrl.h>
#include <dwmapi.h>
#include <shellapi.h>
#include <objbase.h>
#include <string>
#include <vector>
#include <memory>

#include "gui/MainWindow.h"
#include "gui/Theme.h"
#include "disk/DiskManager.h"

#pragma comment(lib, "comctl32.lib")
#pragma comment(lib, "dwmapi.lib")
#pragma comment(lib, "uxtheme.lib")
#pragma comment(linker,"\"/manifestdependency:type='win32' \
    name='Microsoft.Windows.Common-Controls' version='6.0.0.0' \
    processorArchitecture='*' publicKeyToken='6595b64144ccf1df' language='*'\"")

// Global instances
std::unique_ptr<MacDisk::GUI::MainWindow> g_mainWindow;
std::unique_ptr<MacDisk::Disk::DiskManager> g_diskManager;

// Check if running as administrator
bool IsRunningAsAdmin() {
    BOOL isAdmin = FALSE;
    PSID adminGroup = nullptr;
    
    SID_IDENTIFIER_AUTHORITY ntAuthority = SECURITY_NT_AUTHORITY;
    if (AllocateAndInitializeSid(&ntAuthority, 2,
        SECURITY_BUILTIN_DOMAIN_RID, DOMAIN_ALIAS_RID_ADMINS,
        0, 0, 0, 0, 0, 0, &adminGroup)) {
        CheckTokenMembership(nullptr, adminGroup, &isAdmin);
        FreeSid(adminGroup);
    }
    
    return isAdmin != FALSE;
}

// Restart with elevation
bool RestartAsAdmin() {
    wchar_t path[MAX_PATH];
    GetModuleFileNameW(nullptr, path, MAX_PATH);
    
    SHELLEXECUTEINFOW sei = { sizeof(sei) };
    sei.lpVerb = L"runas";
    sei.lpFile = path;
    sei.nShow = SW_NORMAL;
    
    return ShellExecuteExW(&sei) != FALSE;
}

int WINAPI wWinMain(HINSTANCE hInstance, HINSTANCE, LPWSTR, int nCmdShow) {
    // Check admin rights
    if (!IsRunningAsAdmin()) {
        int result = MessageBoxW(nullptr, 
            L"MacDisk requires Administrator privileges to access raw disks.\n\n"
            L"Click OK to restart with elevated permissions.",
            L"ELEVATION REQUIRED", 
            MB_OKCANCEL | MB_ICONWARNING);
        
        if (result == IDOK) {
            if (RestartAsAdmin()) {
                return 0;
            }
        }
        return 1;
    }
    
    // Initialize Common Controls
    INITCOMMONCONTROLSEX icc = { sizeof(icc), ICC_LISTVIEW_CLASSES | ICC_BAR_CLASSES };
    InitCommonControlsEx(&icc);
    
    // Initialize COM (needed for some operations)
    CoInitializeEx(nullptr, COINIT_APARTMENTTHREADED);
    
    // Create disk manager
    g_diskManager = std::make_unique<MacDisk::Disk::DiskManager>();
    
    // Create and show main window
    g_mainWindow = std::make_unique<MacDisk::GUI::MainWindow>(hInstance, g_diskManager.get());
    
    if (!g_mainWindow->Create()) {
        MessageBoxW(nullptr, L"Failed to create main window", L"Error", MB_ICONERROR);
        return 1;
    }
    
    g_mainWindow->Show(nCmdShow);
    
    // Message loop
    MSG msg;
    while (GetMessage(&msg, nullptr, 0, 0)) {
        TranslateMessage(&msg);
        DispatchMessage(&msg);
    }
    
    // Cleanup
    g_mainWindow.reset();
    g_diskManager.reset();
    CoUninitialize();
    
    return static_cast<int>(msg.wParam);
}
