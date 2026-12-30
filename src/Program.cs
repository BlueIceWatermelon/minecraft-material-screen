using System;
using System.Windows;
using System.Windows.Threading;

namespace MaterialScreen
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try
            {
                Application app = new Application
                {
                    ShutdownMode = ShutdownMode.OnMainWindowClose
                };
                app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
                {
                    MessageBox.Show("材料小屏遇到了一点问题：\n" + e.Exception.Message, "材料小屏",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    e.Handled = true;
                };

                MainWindow window = new MainWindow();
                window.EnsureFirstRunShortcut();
                app.Run(window);
            }
            catch (Exception ex)
            {
                MessageBox.Show("材料小屏启动失败：\n" + ex.Message, "材料小屏",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
