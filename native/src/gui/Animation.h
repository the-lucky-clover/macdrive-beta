/**
 * Animation.h - Intro animation system (fade-in, slide-up)
 */

#pragma once
#include <windows.h>
#include <vector>
#include <functional>

namespace MacDisk::GUI {

// Animation easing functions
namespace Easing {
    // Ease out cubic - fast start, slow end
    inline double EaseOutCubic(double t) {
        t = t - 1.0;
        return t * t * t + 1.0;
    }
    
    // Ease out quart - even smoother
    inline double EaseOutQuart(double t) {
        t = t - 1.0;
        return 1.0 - t * t * t * t;
    }
    
    // Ease out back - slight overshoot
    inline double EaseOutBack(double t) {
        const double c1 = 1.70158;
        const double c3 = c1 + 1.0;
        return 1.0 + c3 * pow(t - 1.0, 3) + c1 * pow(t - 1.0, 2);
    }
}

// Animation target for a control
struct AnimationTarget {
    HWND hwnd;
    int originalX;
    int originalY;
    int offsetY;      // Starting offset for slide
    DWORD delayMs;    // Stagger delay
    bool complete;
};

class AnimationController {
public:
    static constexpr DWORD FADE_DURATION = 400;    // ms
    static constexpr DWORD SLIDE_DURATION = 500;   // ms
    static constexpr DWORD TIMER_INTERVAL = 16;    // ~60 FPS
    static constexpr UINT_PTR TIMER_ID = 1001;
    
    AnimationController(HWND mainWindow);
    ~AnimationController();
    
    // Add a control to animate
    void AddTarget(HWND hwnd, int offsetY = 40, DWORD delayMs = 0);
    
    // Start the intro animation
    void Start();
    
    // Stop and cleanup
    void Stop();
    
    // Called by timer
    void OnTick();
    
    // Check if animation is running
    bool IsRunning() const { return m_running; }

private:
    HWND m_mainWindow;
    std::vector<AnimationTarget> m_targets;
    DWORD m_startTime;
    bool m_running;
    
    void UpdateFade();
    void UpdateSlides();
};

// Global animation controller
extern AnimationController* g_animator;

} // namespace MacDisk::GUI
