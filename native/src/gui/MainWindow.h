/**
 * MainWindow.h - Main application window
 */

#pragma once
#include <windows.h>
#include <commctrl.h>
#include <string>
#include <vector>
#include <memory>

namespace MacDisk::Disk {
    class DiskManager;
    struct MacDisk;
}

namespace MacDisk::GUI {

class AnimationController;

class MainWindow {
public:
    MainWindow(HINSTANCE hInstance, Disk::DiskManager* diskManager);
    ~MainWindow();
    
    bool Create();
    void Show(int nCmdShow);
    HWND GetHandle() const { return m_hwnd; }
    
    // Refresh drive list
    void RefreshDrives();
    
    // Get selected drive index
    int GetSelectedDrive() const;
    
private:
    // Window procedure
    static LRESULT CALLBACK WndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam);
    LRESULT HandleMessage(UINT msg, WPARAM wParam, LPARAM lParam);
    
    // Message handlers
    void OnCreate();
    void OnDestroy();
    void OnPaint();
    void OnSize(int width, int height);
    void OnCommand(int id, int code);
    void OnNotify(NMHDR* nmhdr);
    void OnTimer(UINT_PTR id);
    HBRUSH OnCtlColor(HDC hdc, HWND hwndCtl, int type);
    
    // UI creation
    void CreateControls();
    void CreateHeaderPanel();
    void CreateDriveList();
    void CreateDetailsPanel();
    void CreateButtonPanel();
    void CreateStatusBar();
    
    // Actions
    void OnMountClick();
    void OnEjectClick();
    void OnScanClick();
    void OnExitClick();
    
    // Password dialog
    std::wstring ShowPasswordDialog(const std::wstring& driveName);
    
    // Update UI
    void UpdateDriveList();
    void UpdateDetails(int index);
    void UpdateStatus(const std::wstring& text);
    
private:
    HINSTANCE m_hInstance;
    HWND m_hwnd;
    Disk::DiskManager* m_diskManager;
    std::unique_ptr<AnimationController> m_animator;
    
    // Control handles
    HWND m_headerPanel;
    HWND m_titleLabel;
    HWND m_subtitleLabel;
    HWND m_versionLabel;
    HWND m_drivesLabel;
    HWND m_listView;
    HWND m_detailsPanel;
    HWND m_detailsTitle;
    HWND m_detailsText;
    HWND m_buttonPanel;
    HWND m_mountButton;
    HWND m_ejectButton;
    HWND m_scanButton;
    HWND m_exitButton;
    HWND m_statusBar;
    HWND m_topAccent;
    HWND m_bottomAccent;
    
    // Fonts and brushes
    HFONT m_titleFont;
    HFONT m_headerFont;
    HFONT m_bodyFont;
    HFONT m_smallFont;
    HBRUSH m_bgBrush;
    HBRUSH m_surfaceBrush;
    HBRUSH m_accentBrush;
    HBRUSH m_primaryBrush;
    
    // Control IDs
    enum ControlID {
        ID_LISTVIEW = 1001,
        ID_MOUNT_BTN,
        ID_EJECT_BTN,
        ID_SCAN_BTN,
        ID_EXIT_BTN,
        ID_STATUSBAR
    };
};

} // namespace MacDisk::GUI
