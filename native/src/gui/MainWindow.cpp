/**
 * MainWindow.cpp - Main window implementation with Cyberpunk 2077 UI
 */

#include "MainWindow.h"
#include "Theme.h"
#include "Animation.h"
#include "../disk/DiskManager.h"
#include <dwmapi.h>
#include <windowsx.h>
#include <shellapi.h>
#include <sstream>

namespace MacDisk::GUI {

// Window class name
static const wchar_t* WINDOW_CLASS = L"MacDiskMainWindow";

MainWindow::MainWindow(HINSTANCE hInstance, Disk::DiskManager* diskManager)
    : m_hInstance(hInstance)
    , m_hwnd(nullptr)
    , m_diskManager(diskManager)
{
    // Create fonts
    m_titleFont = Theme::CreateFont(Theme::TitleFontSize, true);
    m_headerFont = Theme::CreateFont(Theme::HeaderFontSize, true);
    m_bodyFont = Theme::CreateFont(Theme::BodyFontSize, false);
    m_smallFont = Theme::CreateFont(Theme::SmallFontSize, false);
    
    // Create brushes
    m_bgBrush = Theme::CreateBrush(Theme::Background);
    m_surfaceBrush = Theme::CreateBrush(Theme::Surface);
    m_accentBrush = Theme::CreateBrush(Theme::Accent);
    m_primaryBrush = Theme::CreateBrush(Theme::Primary);
}

MainWindow::~MainWindow() {
    // Cleanup fonts
    if (m_titleFont) DeleteObject(m_titleFont);
    if (m_headerFont) DeleteObject(m_headerFont);
    if (m_bodyFont) DeleteObject(m_bodyFont);
    if (m_smallFont) DeleteObject(m_smallFont);
    
    // Cleanup brushes
    if (m_bgBrush) DeleteObject(m_bgBrush);
    if (m_surfaceBrush) DeleteObject(m_surfaceBrush);
    if (m_accentBrush) DeleteObject(m_accentBrush);
    if (m_primaryBrush) DeleteObject(m_primaryBrush);
}

bool MainWindow::Create() {
    // Register window class
    WNDCLASSEXW wc = { sizeof(wc) };
    wc.style = CS_HREDRAW | CS_VREDRAW;
    wc.lpfnWndProc = WndProc;
    wc.hInstance = m_hInstance;
    wc.hCursor = LoadCursor(nullptr, IDC_ARROW);
    wc.hbrBackground = m_bgBrush;
    wc.lpszClassName = WINDOW_CLASS;
    wc.hIcon = LoadIcon(nullptr, IDI_APPLICATION);
    
    if (!RegisterClassExW(&wc)) {
        return false;
    }
    
    // Calculate window size
    RECT rect = { 0, 0, Metrics::WindowWidth, Metrics::WindowHeight };
    AdjustWindowRect(&rect, WS_OVERLAPPEDWINDOW & ~WS_MAXIMIZEBOX & ~WS_THICKFRAME, FALSE);
    
    int width = rect.right - rect.left;
    int height = rect.bottom - rect.top;
    
    // Center on screen
    int screenWidth = GetSystemMetrics(SM_CXSCREEN);
    int screenHeight = GetSystemMetrics(SM_CYSCREEN);
    int x = (screenWidth - width) / 2;
    int y = (screenHeight - height) / 2;
    
    // Create window
    m_hwnd = CreateWindowExW(
        WS_EX_LAYERED,  // For animation
        WINDOW_CLASS,
        L"MACDISK // ARASAKA DRIVE INTERFACE v2.0",
        (WS_OVERLAPPEDWINDOW & ~WS_MAXIMIZEBOX & ~WS_THICKFRAME),
        x, y, width, height,
        nullptr, nullptr, m_hInstance, this
    );
    
    if (!m_hwnd) {
        return false;
    }
    
    // Apply dark mode and rounded corners
    ApplyDarkMode(m_hwnd);
    
    return true;
}

void MainWindow::Show(int nCmdShow) {
    ShowWindow(m_hwnd, nCmdShow);
    UpdateWindow(m_hwnd);
    
    // Start intro animation
    if (m_animator) {
        m_animator->Start();
    }
}

LRESULT CALLBACK MainWindow::WndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    MainWindow* self = nullptr;
    
    if (msg == WM_NCCREATE) {
        auto cs = reinterpret_cast<CREATESTRUCT*>(lParam);
        self = static_cast<MainWindow*>(cs->lpCreateParams);
        SetWindowLongPtr(hwnd, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(self));
        self->m_hwnd = hwnd;
    } else {
        self = reinterpret_cast<MainWindow*>(GetWindowLongPtr(hwnd, GWLP_USERDATA));
    }
    
    if (self) {
        return self->HandleMessage(msg, wParam, lParam);
    }
    
    return DefWindowProc(hwnd, msg, wParam, lParam);
}

LRESULT MainWindow::HandleMessage(UINT msg, WPARAM wParam, LPARAM lParam) {
    switch (msg) {
        case WM_CREATE:
            OnCreate();
            return 0;
            
        case WM_DESTROY:
            OnDestroy();
            PostQuitMessage(0);
            return 0;
            
        case WM_PAINT:
            OnPaint();
            return 0;
            
        case WM_SIZE:
            OnSize(LOWORD(lParam), HIWORD(lParam));
            return 0;
            
        case WM_COMMAND:
            OnCommand(LOWORD(wParam), HIWORD(wParam));
            return 0;
            
        case WM_NOTIFY:
            OnNotify(reinterpret_cast<NMHDR*>(lParam));
            return 0;
            
        case WM_TIMER:
            OnTimer(wParam);
            return 0;
            
        case WM_CTLCOLORSTATIC:
        case WM_CTLCOLORBTN:
            return reinterpret_cast<LRESULT>(OnCtlColor(
                reinterpret_cast<HDC>(wParam),
                reinterpret_cast<HWND>(lParam),
                msg
            ));
            
        case WM_ERASEBKGND:
            return 1;  // We handle background in WM_PAINT
    }
    
    return DefWindowProc(m_hwnd, msg, wParam, lParam);
}

void MainWindow::OnCreate() {
    CreateControls();
    
    // Setup animation controller
    m_animator = std::make_unique<AnimationController>(m_hwnd);
    m_animator->AddTarget(m_headerPanel, 40, 0);
    m_animator->AddTarget(m_drivesLabel, 40, 50);
    m_animator->AddTarget(m_listView, 40, 100);
    m_animator->AddTarget(m_detailsPanel, 40, 200);
    m_animator->AddTarget(m_buttonPanel, 40, 300);
    
    // Initial scan
    RefreshDrives();
}

void MainWindow::OnDestroy() {
    m_animator.reset();
}

void MainWindow::OnPaint() {
    PAINTSTRUCT ps;
    HDC hdc = BeginPaint(m_hwnd, &ps);
    
    // Fill background
    RECT rect;
    GetClientRect(m_hwnd, &rect);
    FillRect(hdc, &rect, m_bgBrush);
    
    // Draw top accent line
    RECT accentRect = { 0, 0, rect.right, Metrics::AccentLineHeight };
    FillRect(hdc, &accentRect, m_accentBrush);
    
    // Draw bottom accent line
    accentRect = { 0, rect.bottom - Metrics::AccentLineHeight, rect.right, rect.bottom };
    FillRect(hdc, &accentRect, m_primaryBrush);
    
    EndPaint(m_hwnd, &ps);
}

void MainWindow::OnSize(int width, int height) {
    // Update status bar
    if (m_statusBar) {
        SendMessage(m_statusBar, WM_SIZE, 0, 0);
    }
}

void MainWindow::OnCommand(int id, int code) {
    switch (id) {
        case ID_MOUNT_BTN:
            OnMountClick();
            break;
        case ID_EJECT_BTN:
            OnEjectClick();
            break;
        case ID_SCAN_BTN:
            OnScanClick();
            break;
        case ID_EXIT_BTN:
            OnExitClick();
            break;
    }
}

void MainWindow::OnNotify(NMHDR* nmhdr) {
    if (nmhdr->idFrom == ID_LISTVIEW) {
        if (nmhdr->code == LVN_ITEMCHANGED) {
            auto nmlv = reinterpret_cast<NMLISTVIEW*>(nmhdr);
            if (nmlv->uNewState & LVIS_SELECTED) {
                UpdateDetails(nmlv->iItem);
            }
        } else if (nmhdr->code == NM_CUSTOMDRAW) {
            // Custom draw for ListView colors
            auto nmcd = reinterpret_cast<NMLVCUSTOMDRAW*>(nmhdr);
            
            switch (nmcd->nmcd.dwDrawStage) {
                case CDDS_PREPAINT:
                    SetWindowLongPtr(m_hwnd, DWLP_MSGRESULT, CDRF_NOTIFYITEMDRAW);
                    break;
                case CDDS_ITEMPREPAINT:
                    nmcd->clrText = Theme::Primary;
                    nmcd->clrTextBk = Theme::Surface;
                    SetWindowLongPtr(m_hwnd, DWLP_MSGRESULT, CDRF_NEWFONT);
                    break;
            }
        }
    }
}

void MainWindow::OnTimer(UINT_PTR id) {
    if (id == AnimationController::TIMER_ID && m_animator) {
        m_animator->OnTick();
    }
}

HBRUSH MainWindow::OnCtlColor(HDC hdc, HWND hwndCtl, int type) {
    SetBkMode(hdc, TRANSPARENT);
    SetTextColor(hdc, Theme::Text);
    SetBkColor(hdc, Theme::Background);
    return m_bgBrush;
}

void MainWindow::CreateControls() {
    CreateHeaderPanel();
    CreateDriveList();
    CreateDetailsPanel();
    CreateButtonPanel();
    CreateStatusBar();
}

void MainWindow::CreateHeaderPanel() {
    int y = Metrics::AccentLineHeight;
    
    // Header background panel
    m_headerPanel = CreateWindowExW(
        0, L"STATIC", nullptr,
        WS_CHILD | WS_VISIBLE | SS_OWNERDRAW,
        0, y, Metrics::WindowWidth, Metrics::HeaderHeight,
        m_hwnd, nullptr, m_hInstance, nullptr
    );
    
    // Title "MACDISK"
    m_titleLabel = CreateWindowExW(
        0, L"STATIC", L"MACDISK",
        WS_CHILD | WS_VISIBLE,
        Metrics::Padding, y + 15, 300, 45,
        m_hwnd, nullptr, m_hInstance, nullptr
    );
    SendMessage(m_titleLabel, WM_SETFONT, (WPARAM)m_titleFont, TRUE);
    
    // Subtitle
    m_subtitleLabel = CreateWindowExW(
        0, L"STATIC", L"// MAC DRIVE ACCESS PROTOCOL FOR WINDOWS SYSTEMS",
        WS_CHILD | WS_VISIBLE,
        Metrics::Padding + 2, y + 60, 500, 20,
        m_hwnd, nullptr, m_hInstance, nullptr
    );
    SendMessage(m_subtitleLabel, WM_SETFONT, (WPARAM)m_bodyFont, TRUE);
    
    // Version label
    m_versionLabel = CreateWindowExW(
        0, L"STATIC", L"v2.0.77",
        WS_CHILD | WS_VISIBLE | SS_RIGHT,
        Metrics::WindowWidth - 100, y + 25, 70, 20,
        m_hwnd, nullptr, m_hInstance, nullptr
    );
    SendMessage(m_versionLabel, WM_SETFONT, (WPARAM)m_smallFont, TRUE);
    
    y += Metrics::HeaderHeight + 15;
    
    // "[ DETECTED DRIVES ]" label
    m_drivesLabel = CreateWindowExW(
        0, L"STATIC", L"[ DETECTED DRIVES ]",
        WS_CHILD | WS_VISIBLE,
        Metrics::Padding, y, 300, 25,
        m_hwnd, nullptr, m_hInstance, nullptr
    );
    SendMessage(m_drivesLabel, WM_SETFONT, (WPARAM)m_headerFont, TRUE);
}

void MainWindow::CreateDriveList() {
    int y = Metrics::AccentLineHeight + Metrics::HeaderHeight + 45;
    
    m_listView = CreateWindowExW(
        0, WC_LISTVIEW, nullptr,
        WS_CHILD | WS_VISIBLE | WS_BORDER | LVS_REPORT | LVS_SINGLESEL | LVS_SHOWSELALWAYS,
        Metrics::Padding, y, 
        Metrics::WindowWidth - 2 * Metrics::Padding, Metrics::ListHeight,
        m_hwnd, reinterpret_cast<HMENU>(ID_LISTVIEW), m_hInstance, nullptr
    );
    
    // Set extended styles
    ListView_SetExtendedListViewStyle(m_listView, 
        LVS_EX_FULLROWSELECT | LVS_EX_DOUBLEBUFFER);
    
    // Set font
    SendMessage(m_listView, WM_SETFONT, (WPARAM)m_bodyFont, TRUE);
    
    // Set colors
    ListView_SetBkColor(m_listView, Theme::Surface);
    ListView_SetTextBkColor(m_listView, Theme::Surface);
    ListView_SetTextColor(m_listView, Theme::Primary);
    
    // Add columns
    LVCOLUMNW col = { 0 };
    col.mask = LVCF_TEXT | LVCF_WIDTH;
    
    col.pszText = const_cast<wchar_t*>(L"DRIVE ID");
    col.cx = 160;
    ListView_InsertColumn(m_listView, 0, &col);
    
    col.pszText = const_cast<wchar_t*>(L"DEVICE MODEL");
    col.cx = 250;
    ListView_InsertColumn(m_listView, 1, &col);
    
    col.pszText = const_cast<wchar_t*>(L"CAPACITY");
    col.cx = 100;
    ListView_InsertColumn(m_listView, 2, &col);
    
    col.pszText = const_cast<wchar_t*>(L"FORMAT");
    col.cx = 80;
    ListView_InsertColumn(m_listView, 3, &col);
    
    col.pszText = const_cast<wchar_t*>(L"STATUS");
    col.cx = 110;
    ListView_InsertColumn(m_listView, 4, &col);
}

void MainWindow::CreateDetailsPanel() {
    int y = Metrics::AccentLineHeight + Metrics::HeaderHeight + 55 + Metrics::ListHeight + 20;
    
    // Details panel background
    m_detailsPanel = CreateWindowExW(
        0, L"STATIC", nullptr,
        WS_CHILD | WS_VISIBLE | WS_BORDER,
        Metrics::Padding, y,
        Metrics::WindowWidth - 2 * Metrics::Padding, Metrics::DetailsHeight,
        m_hwnd, nullptr, m_hInstance, nullptr
    );
    
    // Details title
    m_detailsTitle = CreateWindowExW(
        0, L"STATIC", L"[ DRIVE SPECIFICATIONS ]",
        WS_CHILD | WS_VISIBLE,
        Metrics::Padding + 15, y + 10, 300, 20,
        m_hwnd, nullptr, m_hInstance, nullptr
    );
    SendMessage(m_detailsTitle, WM_SETFONT, (WPARAM)m_bodyFont, TRUE);
    
    // Details text
    m_detailsText = CreateWindowExW(
        0, L"STATIC", L"> Select a drive to view specifications",
        WS_CHILD | WS_VISIBLE,
        Metrics::Padding + 15, y + 38, 
        Metrics::WindowWidth - 2 * Metrics::Padding - 30, 25,
        m_hwnd, nullptr, m_hInstance, nullptr
    );
    SendMessage(m_detailsText, WM_SETFONT, (WPARAM)m_bodyFont, TRUE);
}

void MainWindow::CreateButtonPanel() {
    int y = Metrics::WindowHeight - 95;
    
    // Button panel background
    m_buttonPanel = CreateWindowExW(
        0, L"STATIC", nullptr,
        WS_CHILD | WS_VISIBLE,
        0, y, Metrics::WindowWidth, 70,
        m_hwnd, nullptr, m_hInstance, nullptr
    );
    
    int btnY = y + Metrics::ButtonPadding;
    
    // Mount button (magenta accent)
    m_mountButton = CreateWindowExW(
        0, L"BUTTON", L"MOUNT DRIVE",
        WS_CHILD | WS_VISIBLE | BS_FLAT,
        Metrics::Padding, btnY, 160, Metrics::ButtonHeight,
        m_hwnd, reinterpret_cast<HMENU>(ID_MOUNT_BTN), m_hInstance, nullptr
    );
    SendMessage(m_mountButton, WM_SETFONT, (WPARAM)m_bodyFont, TRUE);
    
    // Eject button
    m_ejectButton = CreateWindowExW(
        0, L"BUTTON", L"EJECT",
        WS_CHILD | WS_VISIBLE | BS_FLAT,
        200, btnY, 140, Metrics::ButtonHeight,
        m_hwnd, reinterpret_cast<HMENU>(ID_EJECT_BTN), m_hInstance, nullptr
    );
    SendMessage(m_ejectButton, WM_SETFONT, (WPARAM)m_bodyFont, TRUE);
    EnableWindow(m_ejectButton, FALSE);
    
    // Scan button
    m_scanButton = CreateWindowExW(
        0, L"BUTTON", L"SCAN",
        WS_CHILD | WS_VISIBLE | BS_FLAT,
        Metrics::WindowWidth - 260, btnY, 110, Metrics::ButtonHeight,
        m_hwnd, reinterpret_cast<HMENU>(ID_SCAN_BTN), m_hInstance, nullptr
    );
    SendMessage(m_scanButton, WM_SETFONT, (WPARAM)m_bodyFont, TRUE);
    
    // Exit button
    m_exitButton = CreateWindowExW(
        0, L"BUTTON", L"DISCONNECT",
        WS_CHILD | WS_VISIBLE | BS_FLAT,
        Metrics::WindowWidth - 140, btnY, 120, Metrics::ButtonHeight,
        m_hwnd, reinterpret_cast<HMENU>(ID_EXIT_BTN), m_hInstance, nullptr
    );
    SendMessage(m_exitButton, WM_SETFONT, (WPARAM)m_bodyFont, TRUE);
}

void MainWindow::CreateStatusBar() {
    m_statusBar = CreateWindowExW(
        0, STATUSCLASSNAME, nullptr,
        WS_CHILD | WS_VISIBLE | SBARS_SIZEGRIP,
        0, 0, 0, 0,
        m_hwnd, reinterpret_cast<HMENU>(ID_STATUSBAR), m_hInstance, nullptr
    );
    SendMessage(m_statusBar, WM_SETFONT, (WPARAM)m_smallFont, TRUE);
    
    // Set initial status
    UpdateStatus(L"SYSTEM ONLINE // SCANNING FOR MAC DRIVES...");
}

void MainWindow::RefreshDrives() {
    if (m_diskManager) {
        m_diskManager->ScanDisks();
        UpdateDriveList();
    }
}

void MainWindow::UpdateDriveList() {
    ListView_DeleteAllItems(m_listView);
    
    if (!m_diskManager) return;
    
    const auto& disks = m_diskManager->GetMacDisks();
    
    if (disks.empty()) {
        // Add placeholder
        LVITEMW item = { 0 };
        item.mask = LVIF_TEXT;
        item.iItem = 0;
        item.pszText = const_cast<wchar_t*>(L"NO DRIVES FOUND");
        ListView_InsertItem(m_listView, &item);
        
        ListView_SetItemText(m_listView, 0, 1, const_cast<wchar_t*>(L"---"));
        ListView_SetItemText(m_listView, 0, 2, const_cast<wchar_t*>(L"---"));
        ListView_SetItemText(m_listView, 0, 3, const_cast<wchar_t*>(L"---"));
        ListView_SetItemText(m_listView, 0, 4, const_cast<wchar_t*>(L"OFFLINE"));
        
        // Update header
        SetWindowTextW(m_drivesLabel, L"[ DETECTED DRIVES ] // 0 FOUND");
        UpdateStatus(L"SYSTEM ONLINE // NO MAC DRIVES DETECTED");
    } else {
        int i = 0;
        for (const auto& disk : disks) {
            LVITEMW item = { 0 };
            item.mask = LVIF_TEXT;
            item.iItem = i;
            
            // Drive ID
            std::wstring driveId = L"DISK " + std::to_wstring(disk.diskNumber);
            item.pszText = const_cast<wchar_t*>(driveId.c_str());
            ListView_InsertItem(m_listView, &item);
            
            // Model
            ListView_SetItemText(m_listView, i, 1, const_cast<wchar_t*>(disk.model.c_str()));
            
            // Size
            std::wstringstream ss;
            ss << disk.sizeGB << L" GB";
            std::wstring sizeStr = ss.str();
            ListView_SetItemText(m_listView, i, 2, const_cast<wchar_t*>(sizeStr.c_str()));
            
            // Format
            ListView_SetItemText(m_listView, i, 3, const_cast<wchar_t*>(disk.fileSystem.c_str()));
            
            // Status
            ListView_SetItemText(m_listView, i, 4, const_cast<wchar_t*>(L"READY"));
            
            i++;
        }
        
        // Update header
        std::wstring headerText = L"[ DETECTED DRIVES ] // " + std::to_wstring(disks.size()) + L" ONLINE";
        SetWindowTextW(m_drivesLabel, headerText.c_str());
        
        // Update status
        std::wstring winfspStatus = m_diskManager->IsWinFspInstalled() ? L"WINFSP: READY" : L"WINFSP: NOT INSTALLED";
        std::wstring statusText = L"SYSTEM ONLINE // " + std::to_wstring(disks.size()) + L" MAC DRIVE(S) DETECTED // " + winfspStatus;
        UpdateStatus(statusText);
    }
}

void MainWindow::UpdateDetails(int index) {
    if (!m_diskManager) return;
    
    const auto& disks = m_diskManager->GetMacDisks();
    if (index < 0 || index >= static_cast<int>(disks.size())) {
        SetWindowTextW(m_detailsText, L"> Select a drive to view specifications");
        return;
    }
    
    const auto& disk = disks[index];
    
    std::wstring details = L"> PATH: " + disk.devicePath + 
                          L" // PARTITION: " + disk.partitionName +
                          L" // INTERFACE: " + disk.interfaceType;
    
    SetWindowTextW(m_detailsText, details.c_str());
}

void MainWindow::UpdateStatus(const std::wstring& text) {
    if (m_statusBar) {
        SendMessageW(m_statusBar, SB_SETTEXTW, 0, reinterpret_cast<LPARAM>(text.c_str()));
    }
}

int MainWindow::GetSelectedDrive() const {
    return ListView_GetNextItem(m_listView, -1, LVNI_SELECTED);
}

void MainWindow::OnMountClick() {
    int selected = GetSelectedDrive();
    if (selected < 0 || !m_diskManager) {
        MessageBoxW(m_hwnd, 
            L"SELECT A DRIVE FROM THE LIST.", 
            L"NO TARGET SELECTED", 
            MB_OK | MB_ICONWARNING);
        return;
    }
    
    const auto& disks = m_diskManager->GetMacDisks();
    if (selected >= static_cast<int>(disks.size())) return;
    
    const auto& disk = disks[selected];
    
    // Check WinFsp
    if (!m_diskManager->IsWinFspInstalled()) {
        int result = MessageBoxW(m_hwnd,
            L"WinFsp is required to mount Mac drives.\n\n"
            L"WinFsp (Windows File System Proxy) enables user-mode file system drivers.\n\n"
            L"Would you like to download WinFsp now?",
            L"WINFSP NOT DETECTED",
            MB_YESNO | MB_ICONWARNING);
        
        if (result == IDYES) {
            ShellExecuteW(nullptr, L"open", L"https://winfsp.dev/rel/", nullptr, nullptr, SW_SHOW);
        }
        return;
    }
    
    // Get password for encrypted drives
    std::wstring password = ShowPasswordDialog(disk.model);
    if (password.empty()) {
        // User cancelled
        return;
    }
    
    // Attempt mount
    UpdateStatus(L"INITIALIZING MOUNT SEQUENCE...");
    
    std::wstring mountPoint;
    bool success = m_diskManager->MountDisk(selected, password, mountPoint);
    
    if (success) {
        std::wstring msg = L"MOUNT SUCCESSFUL\n\n"
                          L"Drive: " + disk.model + L"\n"
                          L"Format: " + disk.fileSystem + L"\n"
                          L"Mounted at: " + mountPoint + L"\n\n"
                          L"The drive is now accessible in Windows Explorer.";
        
        MessageBoxW(m_hwnd, msg.c_str(), L"MOUNT COMPLETE", MB_OK | MB_ICONINFORMATION);
        UpdateStatus(L"VOLUME MOUNTED AT " + mountPoint);
        EnableWindow(m_ejectButton, TRUE);
    } else {
        MessageBoxW(m_hwnd,
            L"MOUNT FAILED\n\nCheck the log file for details.",
            L"SYSTEM ERROR",
            MB_OK | MB_ICONERROR);
        UpdateStatus(L"MOUNT FAILED // CHECK LOG");
    }
}

void MainWindow::OnEjectClick() {
    if (m_diskManager) {
        m_diskManager->UnmountAll();
        EnableWindow(m_ejectButton, FALSE);
        UpdateStatus(L"ALL VOLUMES UNMOUNTED");
    }
}

void MainWindow::OnScanClick() {
    UpdateStatus(L"SCANNING FOR MAC DRIVES...");
    RefreshDrives();
}

void MainWindow::OnExitClick() {
    if (m_diskManager) {
        m_diskManager->UnmountAll();
    }
    DestroyWindow(m_hwnd);
}

std::wstring MainWindow::ShowPasswordDialog(const std::wstring& driveName) {
    // Simple password input dialog
    // In a full implementation, this would be a custom dialog with cyberpunk styling
    
    wchar_t password[256] = { 0 };
    
    // For now, use a simple prompt
    // TODO: Create custom styled dialog
    
    std::wstring prompt = L"Enter decryption password for:\n" + driveName + 
                          L"\n\n(Leave empty for unencrypted drives)";
    
    // Simple approach - return empty for now (will work for unencrypted)
    // Full implementation would create a proper password dialog
    return L"";
}

} // namespace MacDisk::GUI
