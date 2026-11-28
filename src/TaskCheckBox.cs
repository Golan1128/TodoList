using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Theme = QuickTodo.Appearance;

namespace QuickTodo
{
    internal sealed class TaskCheckBox : CheckBox
    {
        private static readonly Color UncheckedFill = Color.FromArgb(248, 250, 247);
        private static readonly Color UncheckedOutline = Color.FromArgb(113, 135, 120);

        internal TaskCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnCheckedChanged(EventArgs e)
        {
            base.OnCheckedChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (SystemInformation.HighContrast)
            {
                base.OnPaint(e);
                return;
            }

            var graphics = e.Graphics;
            // WinForms can reuse the buffer from another control. Paint the full checkbox background.
            using (var background = new SolidBrush(BackColor))
            {
                graphics.FillRectangle(background, ClientRectangle);
            }

            int side = Theme.Px(14);
            float scale = side / 14f;
            var bounds = new RectangleF(1.5f, (ClientSize.Height - side) / 2f + 1f, side - 2f, side - 2f);
            float arc = 4f * scale;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;

            using (var shape = new GraphicsPath())
            using (var fill = new SolidBrush(Checked ? Theme.Accent : UncheckedFill))
            using (var outline = new Pen(Checked ? Theme.Accent : UncheckedOutline, scale))
            {
                shape.AddArc(bounds.Left, bounds.Top, arc, arc, 180, 90);
                shape.AddArc(bounds.Right - arc, bounds.Top, arc, arc, 270, 90);
                shape.AddArc(bounds.Right - arc, bounds.Bottom - arc, arc, arc, 0, 90);
                shape.AddArc(bounds.Left, bounds.Bottom - arc, arc, arc, 90, 90);
                shape.CloseFigure();
                graphics.FillPath(fill, shape);
                graphics.DrawPath(outline, shape);
            }

            if (Checked)
            {
                using (var mark = new Pen(Color.White, 1.6f * scale))
                {
                    mark.StartCap = LineCap.Round;
                    mark.EndCap = LineCap.Round;
                    mark.LineJoin = LineJoin.Round;
                    graphics.DrawLines(mark, new[]
                    {
                        new PointF(bounds.Left + bounds.Width * 0.24f, bounds.Top + bounds.Height * 0.51f),
                        new PointF(bounds.Left + bounds.Width * 0.44f, bounds.Top + bounds.Height * 0.70f),
                        new PointF(bounds.Left + bounds.Width * 0.77f, bounds.Top + bounds.Height * 0.32f)
                    });
                }
            }

            if (Focused && ShowFocusCues)
            {
                Rectangle focus = Rectangle.Inflate(Rectangle.Ceiling(bounds), 2, 2);
                focus.Intersect(ClientRectangle);
                ControlPaint.DrawFocusRectangle(graphics, focus);
            }
        }
    }
}
