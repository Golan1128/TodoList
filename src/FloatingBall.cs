using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QuickTodo
{
    internal sealed class FloatingBall : Form
    {
        private const int Diameter = 54;
        private const int ScreenMargin = 24;
        private const int ToolWindow = 0x00000080;
        private const int NoActivate = 0x08000000;

        private readonly Action toggleList;
        private readonly ContextMenuStrip actions;
        private Rectangle clickArea;
        private Point dragOffset;
        private bool trackingPointer;
        private bool dragging;
        private bool hovered;

        internal FloatingBall(Action toggleList, Action exitApplication)
        {
            this.toggleList = toggleList;
            Text = "待办悬浮球";
            AccessibleName = Text;
            AccessibleDescription = "点击显示或收起待办，按住拖动可移动";
            AccessibleRole = AccessibleRole.PushButton;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Appearance.Accent;
            ClientSize = Appearance.Size(Diameter, Diameter);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;

            using (var circle = new GraphicsPath())
            {
                circle.AddEllipse(ClientRectangle);
                Region = new Region(circle);
            }

            var workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            int margin = Appearance.Px(ScreenMargin);
            Location = KeepOnScreen(
                new Point(workArea.Right - Width - margin, workArea.Bottom - Height - margin),
                workArea);

            actions = new ContextMenuStrip { Font = Appearance.Small };
            actions.Items.Add("显示或收起待办", null, delegate { this.toggleList(); });
            actions.Items.Add("退出", null, delegate { exitApplication(); });
            ContextMenuStrip = actions;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= ToolWindow | NoActivate;
                return parameters;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            var circle = new RectangleF(0.5f, 0.5f, ClientSize.Width - 1f, ClientSize.Height - 1f);
            var topColor = hovered ? Color.FromArgb(61, 119, 97) : Color.FromArgb(53, 109, 88);
            using (var fill = new LinearGradientBrush(circle, topColor, BackColor, 90f))
            {
                graphics.FillEllipse(fill, circle);
            }

            using (var border = new Pen(Color.FromArgb(36, 255, 255, 255)))
            {
                graphics.DrawEllipse(border, 1.5f, 1.5f, ClientSize.Width - 3f, ClientSize.Height - 3f);
            }

            float scale = ClientSize.Width / (float)Diameter;
            graphics.TranslateTransform((ClientSize.Width - 24 * scale) / 2f, (ClientSize.Height - 18 * scale) / 2f);
            graphics.ScaleTransform(scale, scale);
            using (var glyph = new Pen(Color.FromArgb(249, 251, 249), 2.15f))
            {
                glyph.StartCap = LineCap.Round;
                glyph.EndCap = LineCap.Round;
                glyph.LineJoin = LineJoin.Round;
                graphics.DrawLines(glyph, new[] { new PointF(1f, 4f), new PointF(4f, 7f), new PointF(8f, 2f) });
                graphics.DrawLine(glyph, 12f, 5f, 23f, 5f);
                graphics.DrawLines(glyph, new[] { new PointF(1f, 13f), new PointF(4f, 16f), new PointF(8f, 11f) });
                graphics.DrawLine(glyph, 12f, 14f, 23f, 14f);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hovered = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left)
            {
                return;
            }

            var position = PointToScreen(e.Location);
            var threshold = SystemInformation.DragSize;
            clickArea = new Rectangle(
                position.X - threshold.Width / 2,
                position.Y - threshold.Height / 2,
                threshold.Width,
                threshold.Height);
            dragOffset = new Point(position.X - Left, position.Y - Top);
            trackingPointer = true;
            dragging = false;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!trackingPointer)
            {
                return;
            }

            var position = PointToScreen(e.Location);
            if (!dragging && clickArea.Contains(position))
            {
                return;
            }

            dragging = true;
            var workArea = Screen.FromPoint(position).WorkingArea;
            Location = KeepOnScreen(new Point(position.X - dragOffset.X, position.Y - dragOffset.Y), workArea);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !trackingPointer)
            {
                return;
            }

            bool clicked = !dragging && Region.IsVisible(e.Location);
            trackingPointer = false;
            dragging = false;
            Capture = false;

            if (clicked)
            {
                toggleList();
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture)
            {
                trackingPointer = false;
                dragging = false;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && actions != null)
            {
                ContextMenuStrip = null;
                actions.Dispose();
            }

            base.Dispose(disposing);
        }

        private Point KeepOnScreen(Point origin, Rectangle workArea)
        {
            int right = Math.Max(workArea.Left, workArea.Right - Width);
            int bottom = Math.Max(workArea.Top, workArea.Bottom - Height);
            return new Point(
                Math.Max(workArea.Left, Math.Min(right, origin.X)),
                Math.Max(workArea.Top, Math.Min(bottom, origin.Y)));
        }
    }
}
