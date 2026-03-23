using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MacDisk.GUI
{
    /// <summary>
    /// NIKE INNOVATION KITCHEN - MOTION ENGINE
    /// Provides Framer Motion-style animations for WPF elements.
    /// </summary>
    public static class Animations
    {
        public static void FlyInScaleUp(UIElement element, double delaySeconds = 0)
        {
            FlyInScaleUp(element, delaySeconds, 0, 40, 0.84, 0.78);
        }

        public static void FlyInScaleUp(UIElement element, double delaySeconds, double offsetX, double offsetY, double startScale, double durationSeconds)
        {
            element.Opacity = 0;
            element.RenderTransform = new TransformGroup
            {
                Children = new TransformCollection
                {
                    new ScaleTransform(startScale, startScale),
                    new TranslateTransform(offsetX, offsetY)
                }
            };
            element.RenderTransformOrigin = new Point(0.5, 0.5);

            var duration = TimeSpan.FromSeconds(durationSeconds);
            var beginTime = TimeSpan.FromSeconds(delaySeconds);
            var easing = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.3 };

            // Opacity Animation
            var opacityAnim = new DoubleAnimation(0, 1, duration)
            {
                BeginTime = beginTime,
                EasingFunction = easing
            };

            // Scale Animation
            var scaleXAnim = new DoubleAnimation(startScale, 1, duration)
            {
                BeginTime = beginTime,
                EasingFunction = easing
            };
            var scaleYAnim = new DoubleAnimation(startScale, 1, duration)
            {
                BeginTime = beginTime,
                EasingFunction = easing
            };

            // Translate Animation (Fly-in)
            var translateXAnim = new DoubleAnimation(offsetX, 0, duration)
            {
                BeginTime = beginTime,
                EasingFunction = easing
            };
            var translateYAnim = new DoubleAnimation(offsetY, 0, duration)
            {
                BeginTime = beginTime,
                EasingFunction = easing
            };

            Storyboard sb = new Storyboard();
            sb.Children.Add(opacityAnim);
            sb.Children.Add(scaleXAnim);
            sb.Children.Add(scaleYAnim);
            sb.Children.Add(translateXAnim);
            sb.Children.Add(translateYAnim);

            Storyboard.SetTarget(opacityAnim, element);
            Storyboard.SetTargetProperty(opacityAnim, new PropertyPath(UIElement.OpacityProperty));

            Storyboard.SetTarget(scaleXAnim, element);
            Storyboard.SetTargetProperty(scaleXAnim, new PropertyPath("RenderTransform.Children[0].ScaleX"));

            Storyboard.SetTarget(scaleYAnim, element);
            Storyboard.SetTargetProperty(scaleYAnim, new PropertyPath("RenderTransform.Children[0].ScaleY"));

            Storyboard.SetTarget(translateXAnim, element);
            Storyboard.SetTargetProperty(translateXAnim, new PropertyPath("RenderTransform.Children[1].X"));

            Storyboard.SetTarget(translateYAnim, element);
            Storyboard.SetTargetProperty(translateYAnim, new PropertyPath("RenderTransform.Children[1].Y"));

            sb.Begin();
        }

        public static void FlyOutScaleDown(UIElement element)
        {
            var duration = TimeSpan.FromSeconds(0.5);
            var easing = new CubicEase { EasingMode = EasingMode.EaseIn };

            // Opacity Animation
            var opacityAnim = new DoubleAnimation(1, 0, duration)
            {
                EasingFunction = easing
            };

            // Scale Animation
            var scaleXAnim = new DoubleAnimation(1, 0.8, duration)
            {
                EasingFunction = easing
            };
            var scaleYAnim = new DoubleAnimation(1, 0.8, duration)
            {
                EasingFunction = easing
            };

            // Translate Animation (Fly-out)
            var translateAnim = new DoubleAnimation(0, 40, duration)
            {
                EasingFunction = easing
            };

            Storyboard sb = new Storyboard();
            sb.Children.Add(opacityAnim);
            sb.Children.Add(scaleXAnim);
            sb.Children.Add(scaleYAnim);
            sb.Children.Add(translateAnim);

            Storyboard.SetTarget(opacityAnim, element);
            Storyboard.SetTargetProperty(opacityAnim, new PropertyPath(UIElement.OpacityProperty));

            Storyboard.SetTarget(scaleXAnim, element);
            Storyboard.SetTargetProperty(scaleXAnim, new PropertyPath("RenderTransform.Children[0].ScaleX"));

            Storyboard.SetTarget(scaleYAnim, element);
            Storyboard.SetTargetProperty(scaleYAnim, new PropertyPath("RenderTransform.Children[0].ScaleY"));

            Storyboard.SetTarget(translateAnim, element);
            Storyboard.SetTargetProperty(translateAnim, new PropertyPath("RenderTransform.Children[1].Y"));

            sb.Begin();
        }

        public static void CreateProgressModal(Grid parentGrid, Action onComplete)
        {
            // Create overlay
            var overlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(180, 0, 0, 0)),
                Opacity = 0,
                IsHitTestVisible = true
            };

            // Create modal container
            var modal = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(240, 20, 20, 20)),
                CornerRadius = new CornerRadius(15),
                BorderBrush = new SolidColorBrush(Color.FromArgb(255, 206, 255, 0)),
                BorderThickness = new Thickness(1),
                Width = 400,
                Height = 200,
                Opacity = 0,
                RenderTransform = new TransformGroup
                {
                    Children = new TransformCollection
                    {
                        new ScaleTransform(0.8, 0.8),
                        new TranslateTransform(0, 100)
                    }
                }
            };

            // Create progress bar
            var progressBar = new ProgressBar
            {
                Width = 300,
                Height = 20,
                Margin = new Thickness(50, 80, 50, 0),
                Foreground = new SolidColorBrush(Color.FromArgb(255, 206, 255, 0)),
                Background = new SolidColorBrush(Color.FromArgb(255, 50, 50, 50)),
                IsIndeterminate = true
            };

            // Create status text
            var statusText = new TextBlock
            {
                Text = "SCANNING HARDWARE...",
                Foreground = Brushes.White,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 40, 0, 0)
            };

            // Add elements to modal
            var modalContent = new Grid();
            modalContent.Children.Add(progressBar);
            modalContent.Children.Add(statusText);
            modal.Child = modalContent;

            // Add to parent grid
            parentGrid.Children.Add(overlay);
            parentGrid.Children.Add(modal);

            // Position modal in center
            modal.SetValue(Canvas.LeftProperty, (parentGrid.ActualWidth - 400) / 2);
            modal.SetValue(Canvas.TopProperty, (parentGrid.ActualHeight - 200) / 2);

            // Animate in
            FlyInScaleUp(modal, 0.2);
            var overlayFade = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(0.3));
            overlay.BeginAnimation(UIElement.OpacityProperty, overlayFade);

            // Simulate progress and animate out when complete
            var timer = new System.Windows.Threading.DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(2)
            };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                FlyOutScaleDown(modal);
                overlay.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromSeconds(0.3)));
                parentGrid.Children.Remove(overlay);
                parentGrid.Children.Remove(modal);
                onComplete?.Invoke();
            };
            timer.Start();
        }
    }
}
