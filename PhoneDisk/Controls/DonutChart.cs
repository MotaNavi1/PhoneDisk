using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace PhoneDisk.Controls
{
    public class ChartSegment
    {
        public string Name { get; set; }
        public double Value { get; set; }
        public Color Color { get; set; }
    }

    // Кольцевая диаграмма, нарисованная вручную (работает на Windows 7–11)
    public class DonutChart : FrameworkElement
    {
        public static readonly DependencyProperty SegmentsProperty = DependencyProperty.Register(
            "Segments", typeof(IList<ChartSegment>), typeof(DonutChart),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSegmentsChanged));

        public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
            "Progress", typeof(double), typeof(DonutChart),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public IList<ChartSegment> Segments
        {
            get { return (IList<ChartSegment>)GetValue(SegmentsProperty); }
            set { SetValue(SegmentsProperty, value); }
        }

        public double Progress
        {
            get { return (double)GetValue(ProgressProperty); }
            set { SetValue(ProgressProperty, value); }
        }

        static void OnSegmentsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var anim = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(800))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            ((DonutChart)d).BeginAnimation(ProgressProperty, anim);
        }

        protected override void OnRender(DrawingContext dc)
        {
            double size = Math.Min(ActualWidth, ActualHeight);
            if (size < 20) return;
            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            double outer = size / 2 - 4;
            double thickness = outer * 0.26;
            double r = outer - thickness / 2;

            var track = TryFindResource("LineBrush") as Brush ?? Brushes.Gray;
            dc.DrawEllipse(null, new Pen(track, thickness), center, r, r);

            var segs = Segments;
            if (segs == null) return;
            double total = 0;
            foreach (var s in segs) total += Math.Max(0, s.Value);
            if (total <= 0) return;

            double start = -90;
            double scale = 360.0 * Progress;
            foreach (var s in segs)
            {
                double sweep = Math.Max(0, s.Value) / total * scale;
                if (sweep < 0.3) { start += sweep; continue; }
                if (sweep > 359.9) sweep = 359.9;

                var p1 = Pt(center, r, start);
                var p2 = Pt(center, r, start + sweep);
                var fig = new PathFigure { StartPoint = p1, IsClosed = false };
                fig.Segments.Add(new ArcSegment(p2, new Size(r, r), 0, sweep > 180, SweepDirection.Clockwise, true));
                var geo = new PathGeometry();
                geo.Figures.Add(fig);

                var brush = new SolidColorBrush(s.Color);
                dc.DrawGeometry(null, new Pen(brush, thickness) { StartLineCap = PenLineCap.Flat, EndLineCap = PenLineCap.Flat }, geo);
                start += sweep;
            }
        }

        static Point Pt(Point c, double r, double deg)
        {
            double a = deg * Math.PI / 180.0;
            return new Point(c.X + r * Math.Cos(a), c.Y + r * Math.Sin(a));
        }
    }
}
