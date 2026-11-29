using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace FokusZeit
{
    /// <summary>Runder Zeit-Dial: 270°-Bogen von 135° nach 405°, y-weist-unten (screen coords).
    /// Fraction 0..1 entspricht 0..120 Minuten; Draggen rastert auf 5-Minuten-Schritte.</summary>
    public class DialControl : FrameworkElement
    {
        public const double StartDeg = 135, SweepDeg = 270;
        double _fraction;
        bool _dragging;

        public event Action<double>? FractionChanged;

        public double Fraction
        {
            get => _fraction;
            set { _fraction = Math.Clamp(value, 0, 1); InvalidateVisual(); }
        }

        public int Minutes
        {
            get => (int)Math.Round(Fraction * 120);
            set => Fraction = Math.Clamp(value, 5, 120) / 120.0;
        }

        public bool Interactive { get; set; } = true;

        Pen TrackPen() => new Pen(new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)), 15)
        { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

        Pen FillPen()
        {
            var g = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1),
                MappingMode = BrushMappingMode.RelativeToBoundingBox
            };
            g.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x9E, 0x0A), 0));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(0xFF, 0x37, 0x5E), 0.55));
            g.GradientStops.Add(new GradientStop(Color.FromRgb(0xBF, 0x59, 0xF2), 1));
            if (g.CanFreeze) g.Freeze();
            return new Pen(g, 15) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        }

        static Point OnCircle(double cx, double cy, double r, double deg)
        {
            double rad = deg * Math.PI / 180.0;
            return new Point(cx + r * Math.Cos(rad), cy + r * Math.Sin(rad));
        }

        Geometry ArcGeom(double cx, double cy, double r, double fromDeg, double sweepDeg)
        {
            var sg = new StreamGeometry();
            using (var c = sg.Open())
            {
                c.BeginFigure(OnCircle(cx, cy, r, fromDeg), false, false);
                c.ArcTo(OnCircle(cx, cy, r, fromDeg + sweepDeg), new Size(r, r),
                        0, sweepDeg > 180, SweepDirection.Clockwise, true, false);
            }
            sg.Freeze();
            return sg;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = RenderSize.Width, h = RenderSize.Height;
            if (w < 40 || h < 40) return;
            double cx = w / 2, cy = h / 2, r = Math.Min(cx, cy) - 18;

            dc.DrawGeometry(null, TrackPen(), ArcGeom(cx, cy, r, StartDeg, SweepDeg));

            if (_fraction > 0.004)
            {
                double sweep = Math.Max(0.8, _fraction * SweepDeg);
                dc.DrawGeometry(null, FillPen(), ArcGeom(cx, cy, r, StartDeg, sweep));

                var pos = OnCircle(cx, cy, r, StartDeg + _fraction * SweepDeg);
                dc.DrawEllipse(Brushes.White, null, pos, 12, 12);
                var kg = new RadialGradientBrush(Color.FromRgb(0xFF, 0x9E, 0x0A), Color.FromRgb(0xFF, 0x37, 0x5E));
                dc.DrawEllipse(kg, null, pos, 6.5, 6.5);
            }
        }

        void UpdateFromPoint(Point p)
        {
            double cx = RenderSize.Width / 2, cy = RenderSize.Height / 2;
            double dx = p.X - cx, dy = p.Y - cy;
            if (Math.Sqrt(dx * dx + dy * dy) < 20) return;
            double deg = Math.Atan2(dy, dx) * 180.0 / Math.PI;
            double t = (deg - StartDeg + 720) % 360;
            if (t > SweepDeg) t = t < SweepDeg + 45 ? SweepDeg : 0;
            double frac = t / SweepDeg;
            int minutes = (int)Math.Round(frac * 120 / 5.0) * 5;
            minutes = Math.Clamp(minutes, 5, 120);
            if (minutes / 120.0 != _fraction)
            {
                Minutes = minutes;
                FractionChanged?.Invoke(_fraction);
            }
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (!Interactive) return;
            _dragging = true; CaptureMouse();
            UpdateFromPoint(e.GetPosition(this));
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging && Interactive) UpdateFromPoint(e.GetPosition(this));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            _dragging = false; ReleaseMouseCapture();
        }
    }
}
