using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace HungerGames.MinecraftMaps
{
    /// <summary>The world from above. The player drags the middle, or the edge of the circle; the wheel zooms.</summary>
    internal sealed class MapView : Control
    {
        private Finder _finder;
        private Bitmap _picture;
        private double _scale = 1, _x, _z;
        private enum Drag { None, Middle, Edge, View }
        private Drag _drag;
        private Point _last;

        /// <summary>The player let go of the middle at a new place.</summary>
        public event Action MiddleMoved;
        public event Action RadiusChanged;
        public string Hint = "";

        public MapView()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.FromArgb(32, 36, 42);
            ForeColor = Color.Gainsboro;
            TabStop = true;
        }

        public void ShowWorld(Finder finder)
        {
            _finder = finder;
            _picture?.Dispose();
            _picture = null;
            if (finder != null)
            {
                var pixels = new int[finder.View.Length];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = finder.View[i] < 0 ? 0 : finder.View[i] | 255 << 24;
                _picture = new Bitmap(finder.Width, finder.Depth, PixelFormat.Format32bppArgb);
                BitmapData data = _picture.LockBits(new Rectangle(0, 0, finder.Width, finder.Depth), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
                _picture.UnlockBits(data);
                Frame();
            }
            Invalidate();
        }

        /// <summary>Shows the whole circle and some land around it.</summary>
        private void Frame()
        {
            _x = _finder.Plan.CentreX;
            _z = _finder.Plan.CentreZ;
            _scale = Math.Max(.1, Math.Min(Width, Height) / (_finder.Plan.Radius * 2.5));
        }

        private PointF OnScreen(double x, double z) => new PointF((float)((x - _x) * _scale + Width / 2.0), (float)((z - _z) * _scale + Height / 2.0));
        private double WorldX(int x) => (x - Width / 2.0) / _scale + _x;
        private double WorldZ(int y) => (y - Height / 2.0) / _scale + _z;

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            if (_picture == null)
            {
                TextRenderer.DrawText(g, Hint, Font, ClientRectangle, ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                return;
            }
            Plan plan = _finder.Plan;
            g.InterpolationMode = _scale < 1 ? InterpolationMode.Bilinear : InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            PointF corner = OnScreen(_finder.X0, _finder.Z0);
            g.DrawImage(_picture, corner.X, corner.Y, (float)(_finder.Width * _scale), (float)(_finder.Depth * _scale));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            PointF middle = OnScreen(plan.CentreX, plan.CentreZ);
            float r = (float)(plan.Radius * _scale);
            using (var outside = new Region(ClientRectangle))
            using (var circle = new GraphicsPath())
            using (var shade = new SolidBrush(Color.FromArgb(110, 0, 0, 0)))
            {
                circle.AddEllipse(middle.X - r, middle.Y - r, r * 2, r * 2);
                outside.Exclude(circle);
                g.FillRegion(shade, outside);
            }
            using (var pen = new Pen(Color.FromArgb(255, 214, 64), 3))
                g.DrawEllipse(pen, middle.X - r, middle.Y - r, r * 2, r * 2);
            if (!plan.Scattered)
                foreach (Place p in plan.Pedestals)
                {
                    PointF at = OnScreen(p.X + .5, p.Z + .5);
                    g.FillEllipse(Brushes.White, at.X - 3, at.Y - 3, 6, 6);
                    g.DrawEllipse(Pens.Black, at.X - 3, at.Y - 3, 6, 6);
                }
            using (var pen = new Pen(Color.FromArgb(230, 60, 50), 3))
            {
                g.DrawLine(pen, middle.X - 11, middle.Y, middle.X + 11, middle.Y);
                g.DrawLine(pen, middle.X, middle.Y - 11, middle.X, middle.Y + 11);
            }
        }

        private Drag Under(Point p)
        {
            if (_finder == null)
                return Drag.None;
            PointF middle = OnScreen(_finder.Plan.CentreX, _finder.Plan.CentreZ);
            double d = Math.Sqrt((p.X - middle.X) * (p.X - middle.X) + (p.Y - middle.Y) * (p.Y - middle.Y));
            return d < 16 ? Drag.Middle : Math.Abs(d - _finder.Plan.Radius * _scale) < 9 ? Drag.Edge : Drag.View;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            _drag = e.Button == MouseButtons.Left ? Under(e.Location) : _finder == null ? Drag.None : Drag.View;
            _last = e.Location;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            Drag now = _drag == Drag.None ? Under(e.Location) : _drag;
            Cursor = now == Drag.Middle ? Cursors.SizeAll : now == Drag.Edge ? Cursors.Hand : Cursors.Default;
            if (_drag == Drag.None)
                return;
            Plan plan = _finder.Plan;
            switch (_drag)
            {
                case Drag.Middle:
                    plan.CentreX = Math.Floor(WorldX(e.X)) + .5;
                    plan.CentreZ = Math.Floor(WorldZ(e.Y)) + .5;
                    break;
                case Drag.Edge:
                    double dx = WorldX(e.X) - plan.CentreX, dz = WorldZ(e.Y) - plan.CentreZ;
                    plan.Radius = Math.Max(Finder.SmallestRadius, Math.Min(Finder.BiggestRadius, (int)Math.Sqrt(dx * dx + dz * dz)));
                    RadiusChanged?.Invoke();
                    break;
                case Drag.View:
                    _x -= (e.X - _last.X) / _scale;
                    _z -= (e.Y - _last.Y) / _scale;
                    break;
            }
            _last = e.Location;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool moved = _drag == Drag.Middle;
            _drag = Drag.None;
            if (moved)
                MiddleMoved?.Invoke();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (_finder == null)
                return;
            double x = WorldX(e.X), z = WorldZ(e.Y);
            _scale = Math.Max(.1, Math.Min(16, _scale * (e.Delta > 0 ? 1.25 : .8)));
            _x = x - (e.X - Width / 2.0) / _scale;
            _z = z - (e.Y - Height / 2.0) / _scale;
            Invalidate();
        }
    }
}
