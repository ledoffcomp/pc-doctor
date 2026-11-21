using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using LedovCompDoctor.App.Models;

namespace LedovCompDoctor.App.Services
{
    public class QuarantineService
    {
        private static readonly Regex ManifestLineRegex = new(
            @"^\[(?<ts>[^\]]+)\]\s*Исходный путь:\s*(?<orig>.+?)\s*->\s*Карантин:\s*(?<quar>.+)$",
            RegexOptions.Compiled);

        public static string SystemDriveRoot =>
            Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";

        public static string QuarantineRootDir =>
            Path.Combine(SystemDriveRoot, "LedovComp_Quarantine");

        public static string BackupsRootDir =>
            Path.Combine(SystemDriveRoot, "LedovComp_Doctor_Backups");

        public List<QuarantineItem> LoadQuarantineItems()
        {
            var items = new List<QuarantineItem>();
            if (!Directory.Exists(QuarantineRootDir))
                return items;

            try
            {
                foreach (var sessionDir in Directory.EnumerateDirectories(QuarantineRootDir)
                    .OrderByDescending(d => d))
                {
                    string sessionId = Path.GetFileName(sessionDir);
                    string manifestPath = Path.Combine(sessionDir, "quarantine_manifest.txt");
                    if (!File.Exists(manifestPath)) continue;

                    foreach (var line in File.ReadAllLines(manifestPath))
                    {
                        var match = ManifestLineRegex.Match(line.Trim());
                        if (!match.Success) continue;

                        string orig = match.Groups["orig"].Value.Trim();
                        string quar = match.Groups["quar"].Value.Trim();

                        items.Add(new QuarantineItem
                        {
                            SessionId = sessionId,
                            Timestamp = match.Groups["ts"].Value.Trim(),
                            FileName = Path.GetFileName(orig),
                            OriginalPath = orig,
                            QuarantinePath = quar,
                            ExistsInQuarantine = File.Exists(quar)
                        });
                    }
                }
            }
            catch { }

            return items;
        }

        public (bool Success, string Message) RestoreItem(QuarantineItem item)
        {
            if (item == null)
                return (false, "Элемент не выбран.");

            if (!File.Exists(item.QuarantinePath))
                return (false, "Файл уже отсутствует в карантине.");

            try
            {
                string? destDir = Path.GetDirectoryName(item.OriginalPath);
                if (!string.IsNullOrEmpty(destDir) && !Directory.Exists(destDir))
                {
                    Directory.CreateDirectory(destDir);
                }

                string targetPath = item.OriginalPath;
                if (File.Exists(targetPath))
                {
                    string dir = destDir ?? SystemDriveRoot;
                    string nameWithoutExt = Path.GetFileNameWithoutExtension(targetPath);
                    string ext = Path.GetExtension(targetPath);
                    targetPath = Path.Combine(dir, $"{nameWithoutExt}_restored_{DateTime.Now:HHmmss}{ext}");
                }

                File.Move(item.QuarantinePath, targetPath);
                item.ExistsInQuarantine = false;
                return (true, $"Файл успешно восстановлен: {targetPath}");
            }
            catch (Exception ex)
            {
                return (false, $"Ошибка восстановления файла: {ex.Message}");
            }
        }

        public List<string> ListBackupSessions()
        {
            if (!Directory.Exists(BackupsRootDir))
                return new List<string>();

            try
            {
                return Directory.EnumerateDirectories(BackupsRootDir)
                    .OrderByDescending(d => d)
                    .ToList();
            }
            catch
            {
                return new List<string>();
            }
        }
    }
}
