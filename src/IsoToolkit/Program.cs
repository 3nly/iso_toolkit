using System;
using System.Windows.Forms;
using IsoToolkit.UI;

namespace IsoToolkit
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string screenshotDir = null;
            string selfTestOut = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--screenshots", StringComparison.OrdinalIgnoreCase))
                    screenshotDir = args[i + 1];
                if (string.Equals(args[i], "--selftest", StringComparison.OrdinalIgnoreCase))
                    selfTestOut = args[i + 1];
            }

            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (s, e) =>
            {
                MessageBox.Show("Unexpected error:\r\n\r\n" + e.Exception.Message, "ISO Toolkit",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            using (var form = new MainForm(screenshotDir, selfTestOut))
            {
                Application.Run(form);
            }
            return 0;
        }
    }
}
