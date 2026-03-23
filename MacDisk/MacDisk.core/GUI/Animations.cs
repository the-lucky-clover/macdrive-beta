using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MacDisk.App
{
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

            var opacityAnim = new DoubleAnimation(0, 1, duration)
            {
                BeginTime = beginTime,
                EasingFunction = easing
            };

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
    }
}
