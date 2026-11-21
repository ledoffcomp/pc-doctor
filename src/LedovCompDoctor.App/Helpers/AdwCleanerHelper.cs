using System;
using System.IO;
using System.Linq;
using System.Reflection;

namespace LedovCompDoctor.App.Helpers
{
    public static class AdwCleanerHelper
    {
        private static readonly object ExtractLock = new();

        /// <summary>
        /// Возвращает путь к adwcleaner.exe: сначала проверяет папку tools\ рядом с программой,
        /// а если её нет — автоматически распаковывает встроенный ресурс во временную папку.
        /// </summary>
        public static string? GetExecutablePath()
        {
            // 1. Внешний файл в tools\adwcleaner.exe имеет приоритет (если мастер обновил вручную)
            string externalPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tools", "adwcleaner.exe");
            if (File.Exists(externalPath))
                return externalPath;

            // 2. Встроенный в .exe ресурс (по умолчанию)
            lock (ExtractLock)
            {
                try
                {
                    var asm = Assembly.GetExecutingAssembly();
                    string? resName = asm.GetManifestResourceNames()
                        .FirstOrDefault(n => n.EndsWith("adwcleaner.exe", StringComparison.OrdinalIgnoreCase));

                    if (resName == null)
                        return null;

                    string cacheDir = Path.Combine(Path.GetTempPath(), "LedovCompDoctor");
                    Directory.CreateDirectory(cacheDir);
                    string targetPath = Path.Combine(cacheDir, "adwcleaner.exe");

                    using var stream = asm.GetManifestResourceStream(resName);
                    if (stream == null)
                        return null;

                    if (File.Exists(targetPath) && new FileInfo(targetPath).Length == stream.Length)
                        return targetPath;

                    using var fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write, FileShare.Read);
                    stream.CopyTo(fs);
                    return targetPath;
                }
                catch
                {
                    return null;
                }
            }
        }
    }
}
