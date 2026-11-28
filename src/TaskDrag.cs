using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace QuickTodo
{
    internal sealed class TaskDrag : IDisposable
    {
        private const string DragFormat = "QuickTodo.TaskDrag.Row";
        private readonly FlowLayoutPanel list;
        private readonly Action<int, int> moveRow;
        private readonly Dictionary<Control, Control> rowsByHandle = new Dictionary<Control, Control>();
        private readonly Timer scrollTimer;
        private Control armedHandle;
        private Rectangle dragThreshold;
        private Control draggingRow;
        private int dropIndex = -1;
        private Point pointer;
        private int? markerY;

        internal TaskDrag(FlowLayoutPanel list, Action<int, int> moveRow)
        {
            this.list = list;
            this.moveRow = moveRow;
            scrollTimer = new Timer { Interval = 45 };
            scrollTimer.Tick += ScrollAtEdge;
            list.Paint += PaintMarker;
            SetDropTarget(list, true);
        }

        internal void Attach(Control handle, Control row)
        {
            rowsByHandle.Add(handle, row);
            handle.MouseDown += ArmDrag;
            handle.MouseMove += StartDrag;
            handle.MouseUp += CancelArm;
            handle.MouseCaptureChanged += CheckCapture;
            handle.Disposed += HandleDisposed;
            SetRowDropTargets(row, true);
        }

        public void Dispose()
        {
            ResetFeedback();
            scrollTimer.Dispose();
            list.Paint -= PaintMarker;
            SetDropTarget(list, false);
            foreach (Control handle in new List<Control>(rowsByHandle.Keys))
            {
                Detach(handle);
            }
        }

        private void SetRowDropTargets(Control control, bool attach)
        {
            SetDropTarget(control, attach);
            foreach (Control child in control.Controls)
            {
                SetRowDropTargets(child, attach);
            }
        }

        private void SetDropTarget(Control control, bool attach)
        {
            if (attach)
            {
                control.AllowDrop = true;
                control.DragEnter += OnDragOver;
                control.DragOver += OnDragOver;
                control.DragLeave += OnDragLeave;
                control.DragDrop += OnDragDrop;
            }
            else
            {
                control.DragEnter -= OnDragOver;
                control.DragOver -= OnDragOver;
                control.DragLeave -= OnDragLeave;
                control.DragDrop -= OnDragDrop;
                if (!control.IsDisposed && !control.Disposing)
                {
                    control.AllowDrop = false;
                }
            }
        }

        private void HandleDisposed(object sender, EventArgs e)
        {
            Detach((Control)sender);
        }

        private void Detach(Control handle)
        {
            SetRowDropTargets(rowsByHandle[handle], false);
            rowsByHandle.Remove(handle);
            handle.MouseDown -= ArmDrag;
            handle.MouseMove -= StartDrag;
            handle.MouseUp -= CancelArm;
            handle.MouseCaptureChanged -= CheckCapture;
            handle.Disposed -= HandleDisposed;
            if (armedHandle == handle)
            {
                armedHandle = null;
            }
        }

        private void ArmDrag(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || draggingRow != null)
            {
                return;
            }

            armedHandle = (Control)sender;
            Point origin = armedHandle.PointToScreen(e.Location);
            Size threshold = SystemInformation.DragSize;
            dragThreshold = new Rectangle(origin.X - threshold.Width / 2,
                origin.Y - threshold.Height / 2, threshold.Width, threshold.Height);
            armedHandle.Capture = true;
        }

        private void StartDrag(object sender, MouseEventArgs e)
        {
            var handle = (Control)sender;
            if (armedHandle != handle || e.Button != MouseButtons.Left ||
                dragThreshold.Contains(handle.PointToScreen(e.Location)))
            {
                return;
            }

            Control row = rowsByHandle[handle];
            armedHandle = null;
            handle.Capture = false;
            if (row.Parent != list)
            {
                return;
            }

            DragDropEffects result;
            int destination;
            draggingRow = row;
            dropIndex = -1;
            try
            {
                result = handle.DoDragDrop(new DataObject(DragFormat, "Move"), DragDropEffects.Move);
                destination = dropIndex;
            }
            finally
            {
                draggingRow = null;
                dropIndex = -1;
                ResetFeedback();
            }

            int source = list.Controls.GetChildIndex(row, false);
            if (result == DragDropEffects.Move && source >= 0 && destination >= 0 && source != destination)
            {
                moveRow(source, destination);
            }
        }

        private void CancelArm(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && armedHandle == sender)
            {
                var handle = armedHandle;
                armedHandle = null;
                handle.Capture = false;
            }
        }

        private void CheckCapture(object sender, EventArgs e)
        {
            if (armedHandle == sender && !armedHandle.Capture)
            {
                armedHandle = null;
            }
        }

        private bool IsRowDrag(DragEventArgs e)
        {
            return draggingRow != null && draggingRow.Parent == list &&
                (e.AllowedEffect & DragDropEffects.Move) != 0 && e.Data.GetDataPresent(DragFormat, false);
        }

        private void OnDragOver(object sender, DragEventArgs e)
        {
            e.Effect = DragDropEffects.None;
            if (!IsRowDrag(e))
            {
                return;
            }

            pointer = list.PointToClient(new Point(e.X, e.Y));
            if (!list.ClientRectangle.Contains(pointer))
            {
                ResetFeedback();
                return;
            }

            e.Effect = DragDropEffects.Move;
            SetMarker(GetInsertionSlot(pointer.Y));
            scrollTimer.Enabled = list.VerticalScroll.Visible && ScrollDirection() != 0;
        }

        private void OnDragLeave(object sender, EventArgs e)
        {
            ResetFeedback();
        }

        private void OnDragDrop(object sender, DragEventArgs e)
        {
            ResetFeedback();
            e.Effect = DragDropEffects.None;
            if (!IsRowDrag(e))
            {
                return;
            }

            var location = list.PointToClient(new Point(e.X, e.Y));
            if (!list.ClientRectangle.Contains(location))
            {
                return;
            }

            int source = list.Controls.GetChildIndex(draggingRow);
            int slot = GetInsertionSlot(location.Y);
            dropIndex = slot > source ? slot - 1 : slot;
            e.Effect = DragDropEffects.Move;
        }

        private int GetInsertionSlot(int y)
        {
            for (int index = 0; index < list.Controls.Count; index++)
            {
                Control row = list.Controls[index];
                if (y < row.Top + row.Height / 2)
                {
                    return index;
                }
            }
            return list.Controls.Count;
        }

        private int ScrollDirection()
        {
            int edge = Math.Min(26, list.ClientSize.Height / 4);
            if (pointer.Y < edge)
            {
                return -1;
            }
            return pointer.Y >= list.ClientSize.Height - edge ? 1 : 0;
        }

        private void ScrollAtEdge(object sender, EventArgs e)
        {
            Point current = list.AutoScrollPosition;
            int maximum = list.VerticalScroll.Maximum - list.VerticalScroll.LargeChange + 1;
            int nextY = Math.Max(0, Math.Min(maximum, -current.Y + 16 * ScrollDirection()));
            if (nextY == -current.Y)
            {
                scrollTimer.Stop();
                return;
            }

            list.AutoScrollPosition = new Point(-current.X, nextY);
            SetMarker(GetInsertionSlot(pointer.Y));
        }

        private void ResetFeedback()
        {
            scrollTimer.Stop();
            SetMarker(null);
        }

        private void SetMarker(int? slot)
        {
            int? line = null;
            if (slot.HasValue && list.Controls.Count != 0)
            {
                int index = slot.Value;
                if (index == 0)
                {
                    line = list.Controls[0].Top - 2;
                }
                else if (index == list.Controls.Count)
                {
                    line = list.Controls[index - 1].Bottom + 2;
                }
                else
                {
                    int before = list.Controls[index - 1].Bottom;
                    line = before + (list.Controls[index].Top - before) / 2;
                }
            }

            if (line != markerY)
            {
                InvalidateMarker(markerY);
                markerY = line;
                InvalidateMarker(markerY);
            }
        }

        private void InvalidateMarker(int? line)
        {
            if (line.HasValue)
            {
                list.Invalidate(new Rectangle(0, line.Value - 2, list.ClientSize.Width, 5));
            }
        }

        private void PaintMarker(object sender, PaintEventArgs e)
        {
            if (markerY.HasValue)
            {
                using (var pen = new Pen(Appearance.Accent, 2))
                {
                    e.Graphics.DrawLine(pen, 2, markerY.Value, list.ClientSize.Width - 3, markerY.Value);
                }
            }
        }
    }
}
