using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Forms;
using System.Xml;

namespace QuickTodo
{
    internal static class Program
    {
        internal static readonly int ShowTasksMessage = RegisterWindowMessage("QuickTodo.ShowTasks.896F329C");

        [STAThread]
        private static void Main()
        {
            bool firstInstance;
            using (var instance = new Mutex(true, @"Local\QuickTodo.896F329C", out firstInstance))
            {
                if (!firstInstance)
                {
                    PostMessage(new IntPtr(0xFFFF), ShowTasksMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                string directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuickTodo");
                var store = new TodoStore(Path.Combine(directory, "tasks.json"));
                List<TodoItem> items;
                try
                {
                    items = store.Load();
                }
                catch (IOException error)
                {
                    ShowReadError(error);
                    return;
                }
                catch (UnauthorizedAccessException error)
                {
                    ShowReadError(error);
                    return;
                }
                catch (SerializationException error)
                {
                    ShowReadError(error);
                    return;
                }
                catch (XmlException error)
                {
                    ShowReadError(error);
                    return;
                }

                using (var context = new TodoContext(store, items))
                {
                    Application.Run(context);
                }
            }
        }

        private static void ShowReadError(Exception error)
        {
            MessageBox.Show("无法读取待办数据。\n\n" + error.Message, "待办事项",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegisterWindowMessage(string name);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);
    }

    internal sealed class TodoContext : ApplicationContext
    {
        private readonly MainWindow window;
        private readonly FloatingBall ball;
        private bool exiting;

        internal TodoContext(TodoStore store, List<TodoItem> items)
        {
            window = new MainWindow(store, items);
            ball = new FloatingBall(ToggleList, ExitApplication);
            window.FormClosing += HideOnClose;
            window.FormClosed += delegate { ball.Close(); ExitThread(); };
            window.Show();
            ball.Show();
        }

        private void ToggleList()
        {
            if (window.EditingNote)
            {
                return;
            }

            if (window.Visible && window.WindowState == FormWindowState.Normal && window.ContainsFocus)
            {
                window.Hide();
            }
            else
            {
                window.ShowTasks();
            }
        }

        private void HideOnClose(object sender, FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                window.Hide();
            }
        }

        private void ExitApplication()
        {
            exiting = true;
            window.Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ball.Dispose();
                window.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
