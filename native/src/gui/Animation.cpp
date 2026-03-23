/**
 * Animation.cpp - Animation implementation
 */

#include "Animation.h"

namespace MacDisk::GUI {

AnimationController* g_animator = nullptr;

AnimationController::AnimationController(HWND mainWindow)
    : m_mainWindow(mainWindow)
    , m_startTime(0)
    , m_running(false)
{
}

AnimationController::~AnimationController() {
    Stop();
}

void AnimationController::AddTarget(HWND hwnd, int offsetY, DWORD delayMs) {
    if (!hwnd) return;
    
    RECT rect;
    GetWindowRect(hwnd, &rect);
    
    // Get position relative to parent
    POINT pt = { rect.left, rect.top };
    ScreenToClient(GetParent(hwnd), &pt);
    
    AnimationTarget target;
    target.hwnd = hwnd;
    target.originalX = pt.x;
    target.originalY = pt.y;
    target.offsetY = offsetY;
    target.delayMs = delayMs;
    target.complete = false;
    
    // Set initial position (offset down)
    SetWindowPos(hwnd, nullptr, pt.x, pt.y + offsetY, 0, 0, 
                 SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    
    m_targets.push_back(target);
}

void AnimationController::Start() {
    if (m_running) return;
    
    // Start with window invisible
    SetLayeredWindowAttributes(m_mainWindow, 0, 0, LWA_ALPHA);
    SetWindowLongPtr(m_mainWindow, GWL_EXSTYLE, 
                     GetWindowLongPtr(m_mainWindow, GWL_EXSTYLE) | WS_EX_LAYERED);
    
    m_startTime = GetTickCount();
    m_running = true;
    
    // Start timer
    SetTimer(m_mainWindow, TIMER_ID, TIMER_INTERVAL, nullptr);
}

void AnimationController::Stop() {
    if (!m_running) return;
    
    KillTimer(m_mainWindow, TIMER_ID);
    m_running = false;
    
    // Ensure window is fully visible
    SetLayeredWindowAttributes(m_mainWindow, 0, 255, LWA_ALPHA);
    
    // Reset all positions
    for (auto& target : m_targets) {
        SetWindowPos(target.hwnd, nullptr, target.originalX, target.originalY, 0, 0,
                     SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }
}

void AnimationController::OnTick() {
    if (!m_running) return;
    
    DWORD elapsed = GetTickCount() - m_startTime;
    
    UpdateFade();
    UpdateSlides();
    
    // Check if all animations complete
    bool allComplete = (elapsed >= FADE_DURATION);
    for (const auto& target : m_targets) {
        if (!target.complete) {
            allComplete = false;
            break;
        }
    }
    
    if (allComplete) {
        Stop();
    }
}

void AnimationController::UpdateFade() {
    DWORD elapsed = GetTickCount() - m_startTime;
    
    if (elapsed < FADE_DURATION) {
        double progress = static_cast<double>(elapsed) / FADE_DURATION;
        double eased = Easing::EaseOutCubic(progress);
        BYTE alpha = static_cast<BYTE>(255 * eased);
        SetLayeredWindowAttributes(m_mainWindow, 0, alpha, LWA_ALPHA);
    } else {
        SetLayeredWindowAttributes(m_mainWindow, 0, 255, LWA_ALPHA);
    }
}

void AnimationController::UpdateSlides() {
    DWORD elapsed = GetTickCount() - m_startTime;
    
    for (auto& target : m_targets) {
        if (target.complete) continue;
        
        // Apply delay
        if (elapsed < target.delayMs) continue;
        
        DWORD slideElapsed = elapsed - target.delayMs;
        
        if (slideElapsed < SLIDE_DURATION) {
            double progress = static_cast<double>(slideElapsed) / SLIDE_DURATION;
            double eased = Easing::EaseOutCubic(progress);
            
            int currentY = target.originalY + target.offsetY - 
                           static_cast<int>(target.offsetY * eased);
            
            SetWindowPos(target.hwnd, nullptr, target.originalX, currentY, 0, 0,
                         SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        } else {
            SetWindowPos(target.hwnd, nullptr, target.originalX, target.originalY, 0, 0,
                         SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            target.complete = true;
        }
    }
}

} // namespace MacDisk::GUI
