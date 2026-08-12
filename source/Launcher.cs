using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

internal static class Launcher
{
    [STAThread]
    private static void Main()
    {
        try
        {
            string dir = Path.GetDirectoryName(typeof(Launcher).Assembly.Location);
            string gui = Path.Combine(dir, "bin", "UnlockerGUI.exe");
            if (File.Exists(gui) == false)
            {
                MessageBox.Show("Не найден bin\\UnlockerGUI.exe рядом с программой.", "AutoUnlock",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = gui,
                WorkingDirectory = Path.GetDirectoryName(gui),
                UseShellExecute = false,
            });
        }
        catch (Exception ex)
        {
            try
            {
                MessageBox.Show(ex.Message, "AutoUnlock", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch
            {
            }
        }
    }
}
