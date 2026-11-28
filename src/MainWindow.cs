using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;

namespace QuickTodo
{
    internal sealed class MainWindow : Form
    {
        private readonly TodoStore store;
        private readonly List<TodoItem> items;
        private readonly TextBox titleInput;
        private readonly TextBox noteInput;
        private readonly FlowLayoutPanel list;
        private readonly Label empty;
        private readonly TaskDrag taskDrag;
        private readonly ToolTip dragTip = new ToolTip();

        internal MainWindow(TodoStore store, List<TodoItem> items)
        {
            this.store = store;
            this.items = items;

            Text = "待办事项";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Font = Appearance.Text;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Appearance.Background;
            ForeColor = Appearance.Ink;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Rectangle workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize = new Size(
                Math.Min(Appearance.Px(458), workArea.Width - Appearance.Px(24)),
                Math.Min(Appearance.Px(550), workArea.Height - Appearance.Px(48)));

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Appearance.Px(18)),
                ColumnCount = 1,
                RowCount = 2
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Appearance.Px(88)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Controls.Add(layout);

            var composer = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                ColumnCount = 2,
                RowCount = 2
            };
            composer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            composer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Appearance.Px(74)));
            composer.RowStyles.Add(new RowStyle(SizeType.Absolute, Appearance.Px(45)));
            composer.RowStyles.Add(new RowStyle(SizeType.Absolute, Appearance.Px(37)));
            layout.Controls.Add(composer, 0, 0);

            titleInput = CreateInput("TaskTitle", "添加待办事项", 200);
            var titleField = CreateField(titleInput, Appearance.Insets(0, 0, 0, 7));
            composer.Controls.Add(titleField, 0, 0);
            composer.SetColumnSpan(titleField, 2);

            noteInput = CreateInput("TaskNote", "备注（可选）", 2000);
            composer.Controls.Add(CreateField(noteInput, Appearance.Insets(0, 0, 8, 0)), 0, 1);

            var add = Appearance.Button("添加", true);
            add.Name = "AddTask";
            add.Dock = DockStyle.Fill;
            add.Margin = Padding.Empty;
            add.Click += AddTask;
            composer.Controls.Add(add, 1, 1);
            AcceptButton = add;
            ActiveControl = titleInput;

            var listArea = new Panel { Dock = DockStyle.Fill, Margin = Appearance.Insets(0, 12, 0, 0) };
            layout.Controls.Add(listArea, 0, 1);
            list = new FlowLayoutPanel
            {
                Name = "TaskList",
                AccessibleName = "待办列表",
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = Appearance.Insets(0, 4, 0, 4)
            };
            list.ClientSizeChanged += delegate { FitRows(); };
            listArea.Controls.Add(list);
            taskDrag = new TaskDrag(list, MoveTask);
            empty = new Label
            {
                Text = "还没有待办",
                ForeColor = Appearance.SecondaryInk,
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Fill,
                Visible = items.Count == 0
            };
            listArea.Controls.Add(empty);
            empty.BringToFront();

            list.SuspendLayout();
            foreach (TodoItem item in items)
            {
                list.Controls.Add(CreateRow(item));
            }
            list.ResumeLayout();
            FitRows();
        }

        internal bool EditingNote { get; private set; }

        internal void ShowTasks()
        {
            if (EditingNote)
            {
                return;
            }

            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == Program.ShowTasksMessage && message.Msg != 0)
            {
                ShowTasks();
            }
            base.WndProc(ref message);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (taskDrag != null)
                {
                    taskDrag.Dispose();
                }
                dragTip.Dispose();
            }
            base.Dispose(disposing);
        }

        private static TextBox CreateInput(string name, string prompt, int limit)
        {
            var input = new TextBox
            {
                Name = name,
                AccessibleName = prompt,
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                BackColor = Color.White,
                ForeColor = Appearance.Ink,
                MaxLength = limit
            };
            input.HandleCreated += delegate { SendMessage(input.Handle, 0x1501, new IntPtr(1), prompt); };
            return input;
        }

        private static Panel CreateField(TextBox input, Padding margin)
        {
            var border = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(Appearance.Px(1)),
                Margin = margin,
                BackColor = Appearance.Border
            };
            var surface = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = Appearance.Insets(10, 8, 10, 0)
            };
            border.Controls.Add(surface);
            surface.Controls.Add(input);
            surface.Click += delegate { input.Focus(); };
            return border;
        }

        private void AddTask(object sender, EventArgs e)
        {
            string title = titleInput.Text.Trim();
            if (title.Length == 0)
            {
                titleInput.Focus();
                return;
            }

            var item = new TodoItem { Title = title, Note = noteInput.Text.Trim() };
            items.Insert(0, item);
            if (!SaveItems())
            {
                items.RemoveAt(0);
                return;
            }

            empty.Hide();
            var row = CreateRow(item);
            list.Controls.Add(row);
            list.Controls.SetChildIndex(row, 0);
            FitRows();
            list.ScrollControlIntoView(row);
            titleInput.Clear();
            noteInput.Clear();
            titleInput.Focus();
        }

        private TaskRow CreateRow(TodoItem item)
        {
            var row = new TaskRow(item, SaveItems, EditNote, DeleteTask);
            taskDrag.Attach(row.DragHandle, row);
            dragTip.SetToolTip(row.DragHandle, "拖动调整顺序");
            return row;
        }

        private void DeleteTask(TaskRow row)
        {
            int index = list.Controls.GetChildIndex(row);
            TodoItem item = items[index];
            var choice = MessageBox.Show(this, "删除「" + item.Title + "」？", "删除待办",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (choice != DialogResult.Yes)
            {
                return;
            }

            items.RemoveAt(index);
            if (!SaveItems())
            {
                items.Insert(index, item);
                return;
            }

            dragTip.SetToolTip(row.DragHandle, null);
            list.Controls.Remove(row);
            row.Dispose();
            empty.Visible = items.Count == 0;
            FitRows();
        }

        private void MoveTask(int from, int to)
        {
            TodoItem item = items[from];
            items.RemoveAt(from);
            items.Insert(to, item);
            if (!SaveItems())
            {
                items.RemoveAt(to);
                items.Insert(from, item);
                return;
            }

            list.Controls.SetChildIndex(list.Controls[from], to);
            FitRows();
        }

        private void FitRows()
        {
            list.SuspendLayout();
            foreach (TaskRow row in list.Controls)
            {
                row.TabIndex = list.Controls.GetChildIndex(row);
                row.FitWidth(Math.Max(Appearance.Px(120), list.ClientSize.Width - list.Padding.Horizontal - 1));
            }
            list.ResumeLayout();
        }

        private void EditNote(TodoItem item)
        {
            using (var editor = new Form
            {
                Text = "备注",
                Font = Appearance.Text,
                AutoScaleMode = AutoScaleMode.None,
                ForeColor = Appearance.Ink,
                BackColor = Appearance.Background,
                ClientSize = Appearance.Size(365, 190),
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MinimizeBox = false,
                MaximizeBox = false,
                ShowInTaskbar = false
            })
            {
                var layout = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    Padding = new Padding(Appearance.Px(14)),
                    ColumnCount = 1,
                    RowCount = 2
                };
                layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, Appearance.Px(40)));
                editor.Controls.Add(layout);

                var input = new TextBox
                {
                    Name = "EditNote",
                    AccessibleName = "备注",
                    Text = item.Note,
                    MaxLength = 2000,
                    Multiline = true,
                    AcceptsReturn = true,
                    ScrollBars = ScrollBars.Vertical,
                    Dock = DockStyle.Fill,
                    Margin = Padding.Empty
                };
                layout.Controls.Add(input, 0, 0);

                var buttons = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.RightToLeft,
                    Margin = Appearance.Insets(0, 8, 0, 0)
                };
                layout.Controls.Add(buttons, 0, 1);
                var save = Appearance.Button("保存", true);
                save.Name = "SaveNote";
                save.Size = Appearance.Size(72, 32);
                save.Margin = Padding.Empty;
                save.Click += delegate
                {
                    string original = item.Note;
                    item.Note = input.Text.Trim();
                    if (item.Note == original || SaveItems(editor))
                    {
                        editor.DialogResult = DialogResult.OK;
                    }
                    else
                    {
                        item.Note = original;
                    }
                };
                buttons.Controls.Add(save);
                var cancel = Appearance.Button("取消", false);
                cancel.Size = save.Size;
                cancel.Margin = Appearance.Insets(0, 0, 7, 0);
                cancel.DialogResult = DialogResult.Cancel;
                buttons.Controls.Add(cancel);
                editor.AcceptButton = save;
                editor.CancelButton = cancel;
                editor.ActiveControl = input;
                editor.Shown += delegate { input.SelectionStart = input.TextLength; };

                EditingNote = true;
                try
                {
                    editor.ShowDialog(this);
                }
                finally
                {
                    EditingNote = false;
                }
            }
        }

        private bool SaveItems()
        {
            return SaveItems(this);
        }

        private bool SaveItems(IWin32Window owner)
        {
            try
            {
                store.Save(items);
                return true;
            }
            catch (IOException error)
            {
                ShowSaveError(owner, error);
            }
            catch (UnauthorizedAccessException error)
            {
                ShowSaveError(owner, error);
            }
            catch (SerializationException error)
            {
                ShowSaveError(owner, error);
            }
            return false;
        }

        private void ShowSaveError(IWin32Window owner, Exception error)
        {
            MessageBox.Show(owner, "无法保存待办。\n\n" + error.Message, Text,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, string lParam);
    }

    internal sealed class TaskRow : Panel
    {
        private readonly TodoItem item;
        private readonly Label title;
        private readonly Label note;
        private readonly Button noteButton;
        private readonly Button deleteButton;

        internal TaskRow(TodoItem item, Func<bool> save, Action<TodoItem> editNote, Action<TaskRow> delete)
        {
            this.item = item;
            BackColor = Color.White;
            Margin = Appearance.Insets(0, 0, 0, 6);

            DragHandle = new TaskDragHandle
            {
                Name = "TaskDragHandle",
                AccessibleName = "拖动调整顺序，" + item.Title,
                Location = new Point(Appearance.Px(4), Appearance.Px(6)),
                Size = Appearance.Size(26, 32)
            };
            Controls.Add(DragHandle);

            var check = new TaskCheckBox
            {
                Name = "TaskCompleted",
                AccessibleName = item.Title,
                Checked = item.Completed,
                Cursor = Cursors.Hand,
                Location = new Point(Appearance.Px(34), Appearance.Px(9)),
                Size = Appearance.Size(21, 26)
            };
            Controls.Add(check);

            title = new Label
            {
                AutoSize = true,
                Text = item.Title,
                Location = new Point(Appearance.Px(60), Appearance.Px(11)),
                UseMnemonic = false
            };
            Controls.Add(title);

            note = new Label
            {
                AutoSize = true,
                Font = Appearance.Small,
                ForeColor = Appearance.SecondaryInk,
                UseMnemonic = false
            };
            Controls.Add(note);

            noteButton = Appearance.Button("备注", false);
            noteButton.Name = "TaskNoteButton";
            noteButton.AccessibleName = "编辑备注，" + item.Title;
            noteButton.Size = Appearance.Size(46, 30);
            Controls.Add(noteButton);

            deleteButton = Appearance.Button("删除", false);
            deleteButton.Name = "DeleteTask";
            deleteButton.AccessibleName = "删除待办，" + item.Title;
            deleteButton.Size = Appearance.Size(46, 30);
            deleteButton.ForeColor = Appearance.DeleteInk;
            deleteButton.FlatAppearance.MouseOverBackColor = Color.FromArgb(250, 237, 235);
            deleteButton.Click += delegate { delete(this); };
            Controls.Add(deleteButton);

            check.CheckedChanged += delegate
            {
                if (item.Completed == check.Checked)
                {
                    return;
                }
                item.Completed = check.Checked;
                if (!save())
                {
                    item.Completed = !check.Checked;
                    check.Checked = item.Completed;
                }
                UpdateTitle();
            };

            noteButton.Click += delegate
            {
                editNote(item);
                UpdateNote();
                FitWidth(Width);
            };
            UpdateTitle();
            UpdateNote();
        }

        internal Control DragHandle { get; private set; }

        internal void FitWidth(int width)
        {
            Width = width;
            int buttonTop = Appearance.Px(7);
            deleteButton.Location = new Point(width - deleteButton.Width - Appearance.Px(5), buttonTop);
            noteButton.Location = new Point(deleteButton.Left - noteButton.Width - Appearance.Px(2), buttonTop);
            var textSize = new Size(Math.Max(Appearance.Px(20), noteButton.Left - title.Left - Appearance.Px(6)), 0);
            title.MaximumSize = textSize;
            note.MaximumSize = textSize;
            note.Location = new Point(title.Left, title.Bottom + Appearance.Px(3));
            Height = Math.Max(Appearance.Px(44), (note.Text.Length != 0 ? note.Bottom : title.Bottom) + Appearance.Px(12));
        }

        private void UpdateTitle()
        {
            title.Font = item.Completed ? Appearance.Completed : Appearance.Text;
            title.ForeColor = item.Completed ? Appearance.SecondaryInk : Appearance.Ink;
            FitWidth(Width);
        }

        private void UpdateNote()
        {
            note.Text = item.Note ?? string.Empty;
            note.Visible = note.Text.Length != 0;
        }
    }

    internal sealed class TaskDragHandle : Control
    {
        internal TaskDragHandle()
        {
            SetStyle(ControlStyles.Selectable, false);
            AccessibleRole = AccessibleRole.Grip;
            Cursor = Cursors.SizeAll;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            int step = Appearance.Px(5);
            int diameter = Appearance.Px(2);
            int left = (Width - step - diameter) / 2;
            int top = (Height - 2 * step - diameter) / 2;
            using (var ink = new SolidBrush(Appearance.SecondaryInk))
            {
                for (int row = 0; row < 3; row++)
                {
                    e.Graphics.FillEllipse(ink, left, top + row * step, diameter, diameter);
                    e.Graphics.FillEllipse(ink, left + step, top + row * step, diameter, diameter);
                }
            }
        }
    }

    internal static class Appearance
    {
        private static readonly float Scale = GetSystemDpi() / 96f;
        internal static readonly Color Background = Color.FromArgb(244, 246, 242);
        internal static readonly Color Border = Color.FromArgb(199, 210, 201);
        internal static readonly Color Accent = Color.FromArgb(45, 95, 77);
        internal static readonly Color Ink = Color.FromArgb(33, 45, 39);
        internal static readonly Color SecondaryInk = Color.FromArgb(82, 95, 87);
        internal static readonly Color DeleteInk = Color.FromArgb(145, 56, 53);
        internal static readonly Font Text = new Font("Microsoft YaHei UI", 11f);
        internal static readonly Font Small = new Font(Text.FontFamily, 10f);
        internal static readonly Font Completed = new Font(Text, FontStyle.Strikeout);

        internal static int Px(int pixels)
        {
            return (int)Math.Round(pixels * Scale, MidpointRounding.AwayFromZero);
        }

        internal static Size Size(int width, int height)
        {
            return new Size(Px(width), Px(height));
        }

        internal static Padding Insets(int left, int top, int right, int bottom)
        {
            return new Padding(Px(left), Px(top), Px(right), Px(bottom));
        }

        private static float GetSystemDpi()
        {
            using (var graphics = Graphics.FromHwnd(IntPtr.Zero))
            {
                return graphics.DpiX;
            }
        }

        internal static Button Button(string text, bool primary)
        {
            var button = new Button
            {
                Text = text,
                Font = primary ? Text : Small,
                UseVisualStyleBackColor = false,
                FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Accent : Color.White,
                ForeColor = primary ? Color.White : Accent,
                Cursor = Cursors.Hand
            };
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = primary
                ? Color.FromArgb(37, 82, 65) : Color.FromArgb(235, 242, 237);
            return button;
        }
    }
}
