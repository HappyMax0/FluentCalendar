using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using Windows.Foundation;

namespace CalendarWinUI3.Views.Helpers
{
    /// <summary>
    /// 轻量流式换行面板，用于展示宜忌标签、节假日日期胶囊和快捷天数按钮。
    /// </summary>
    public class WrapPanel : Panel
    {
        public static readonly DependencyProperty HorizontalSpacingProperty =
            DependencyProperty.Register(nameof(HorizontalSpacing), typeof(double), typeof(WrapPanel), new PropertyMetadata(6.0, OnSpacingChanged));

        public static readonly DependencyProperty VerticalSpacingProperty =
            DependencyProperty.Register(nameof(VerticalSpacing), typeof(double), typeof(WrapPanel), new PropertyMetadata(6.0, OnSpacingChanged));

        public double HorizontalSpacing
        {
            get => (double)GetValue(HorizontalSpacingProperty);
            set => SetValue(HorizontalSpacingProperty, value);
        }

        public double VerticalSpacing
        {
            get => (double)GetValue(VerticalSpacingProperty);
            set => SetValue(VerticalSpacingProperty, value);
        }

        private static void OnSpacingChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is WrapPanel panel) panel.InvalidateMeasure();
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            double maxWidth = double.IsInfinity(availableSize.Width) ? double.MaxValue : availableSize.Width;
            double x = 0;
            double y = 0;
            double rowHeight = 0;
            double totalWidth = 0;

            foreach (UIElement child in Children)
            {
                if (child.Visibility == Visibility.Collapsed) continue;

                child.Measure(new Size(maxWidth, availableSize.Height));
                Size desired = child.DesiredSize;

                if (x > 0 && x + HorizontalSpacing + desired.Width > maxWidth)
                {
                    totalWidth = Math.Max(totalWidth, x);
                    y += rowHeight + VerticalSpacing;
                    x = desired.Width;
                    rowHeight = desired.Height;
                }
                else
                {
                    if (x > 0) x += HorizontalSpacing;
                    x += desired.Width;
                    rowHeight = Math.Max(rowHeight, desired.Height);
                }
            }

            totalWidth = Math.Max(totalWidth, x);
            double totalHeight = y + rowHeight;
            return new Size(double.IsInfinity(availableSize.Width) ? totalWidth : Math.Min(totalWidth, availableSize.Width), totalHeight);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            double maxWidth = finalSize.Width;
            double x = 0;
            double y = 0;
            double rowHeight = 0;

            foreach (UIElement child in Children)
            {
                if (child.Visibility == Visibility.Collapsed) continue;

                Size desired = child.DesiredSize;
                if (x > 0 && x + HorizontalSpacing + desired.Width > maxWidth)
                {
                    y += rowHeight + VerticalSpacing;
                    x = 0;
                    rowHeight = 0;
                }

                if (x > 0) x += HorizontalSpacing;
                child.Arrange(new Rect(x, y, desired.Width, desired.Height));
                x += desired.Width;
                rowHeight = Math.Max(rowHeight, desired.Height);
            }

            return finalSize;
        }
    }
}
