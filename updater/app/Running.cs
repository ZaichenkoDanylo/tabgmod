using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace HungerGames.Updater
{
    /// <summary>Finds running programs by their name and folder.</summary>
    public static class Running
    {
        /// <summary>Those started from this folder, and those whose folder can't be seen when <paramref name="orUnknown"/>.</summary>
        public static List<Process> From(string folder, string name, bool orUnknown)
        {
            string root = Path.GetFullPath(folder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            var found = new List<Process>();
            foreach (Process process in Process.GetProcessesByName(name))
            {
                bool here = orUnknown;
                try
                {
                    here = process.MainModule.FileName.StartsWith(root, StringComparison.OrdinalIgnoreCase);
                }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException || e is NullReferenceException)
                {
                }
                if (here)
                    found.Add(process);
                else
                    process.Dispose();
            }
            return found;
        }

        public static bool Any(string folder, string name, bool orUnknown)
        {
            List<Process> found = From(folder, name, orUnknown);
            found.ForEach(p => p.Dispose());
            return found.Count > 0;
        }
    }

    /// <summary>Starts and stops the dedicated server.</summary>
    public static class GameServer
    {
        public const string ProcessName = "TABG";

        /// <summary>Also a server whose folder can't be seen, such as one started as administrator: a second one beside it would only confuse.</summary>
        public static bool IsRunning(string folder) => Running.Any(folder, ProcessName, true);

        public static void Start(string folder)
        {
            if (IsRunning(folder))
                return;
            string exe = Path.Combine(folder, ProcessName + ".exe");
            if (!File.Exists(exe))
                throw new UserException("Немає файлу " + exe);
            // Through the shell, so that the server gets its own window, as when it is opened by hand.
            Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = folder, UseShellExecute = true })?.Dispose();
        }

        /// <summary>It keeps nothing that has to be saved.</summary>
        public static void Stop(string folder)
        {
            foreach (Process process in Running.From(folder, ProcessName, true))
                using (process)
                {
                    try
                    {
                        if (process.CloseMainWindow() && process.WaitForExit(5000))
                            continue;
                        process.Kill();
                        process.WaitForExit(10000);
                    }
                    catch (InvalidOperationException)
                    {
                        // It ended by itself.
                    }
                    catch (System.ComponentModel.Win32Exception e)
                    {
                        throw new UserException("Windows не дає зупинити сервер. Закрий його вікно сам.", e);
                    }
                }
        }
    }
}
