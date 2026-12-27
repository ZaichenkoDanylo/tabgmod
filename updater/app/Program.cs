using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace HungerGames.Updater
{
    internal static class Program
    {
        internal static string ExePath => Assembly.GetExecutingAssembly().Location;

        [STAThread]
        private static void Main()
        {
            using (var single = new Mutex(false, "HungerGames-TABG"))
            {
                bool mine;
                try
                {
                    // After a self-update the old program may still be closing.
                    mine = single.WaitOne(5000);
                }
                catch (AbandonedMutexException)
                {
                    mine = true;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (!mine)
                {
                    MessageBox.Show("Програма вже відкрита.", "Hunger Games для TABG");
                    return;
                }
                try
                {
                    File.Delete(ExePath + ".old");
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                }
                Application.Run(new MainForm());
                single.ReleaseMutex();
            }
        }

        /// <summary>Windows lets a running program be renamed, though not overwritten.</summary>
        internal static void ReplaceSelf(byte[] program)
        {
            string old = ExePath + ".old", next = ExePath + ".new";
            File.WriteAllBytes(next, program);
            File.Delete(old);
            File.Move(ExePath, old);
            try
            {
                File.Move(next, ExePath);
            }
            catch
            {
                File.Move(old, ExePath);
                throw;
            }
        }
    }
}
