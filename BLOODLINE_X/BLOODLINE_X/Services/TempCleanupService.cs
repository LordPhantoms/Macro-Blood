using System.IO;

namespace BLOODLINE_X.Services;

public sealed class TempCleanupService
{
    public Task<(int Files, long Bytes)> CleanCurrentUserTempAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            var root = Path.GetFullPath(Path.GetTempPath());
            var rootPrefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
            var filesDeleted = 0;
            long bytesDeleted = 0;
            if (!Directory.Exists(root)) return (0, 0L);

            // Never follow junctions/symlinks: cleanup must remain inside this user's Temp folder.
            var pending = new Queue<string>();
            pending.Enqueue(root);
            while (pending.Count > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var directory = pending.Dequeue();
                try
                {
                    var currentInfo = new DirectoryInfo(directory);
                    if (currentInfo.Exists && (currentInfo.Attributes & FileAttributes.ReparsePoint) != 0) continue;

                    foreach (var subdirectory in Directory.EnumerateDirectories(directory))
                    {
                        try
                        {
                            var fullSubdirectory = Path.GetFullPath(subdirectory);
                            if (!fullSubdirectory.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                            var childInfo = new DirectoryInfo(fullSubdirectory);
                            if ((childInfo.Attributes & FileAttributes.ReparsePoint) == 0) pending.Enqueue(fullSubdirectory);
                        }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                    foreach (var file in Directory.EnumerateFiles(directory))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        try
                        {
                            var fullFile = Path.GetFullPath(file);
                            if (!fullFile.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                            var info = new FileInfo(fullFile);
                            if ((info.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                            // Keep very recent files; active installers and applications often use them.
                            if (info.LastWriteTimeUtc > DateTime.UtcNow.AddHours(-24)) continue;
                            var length = info.Length;
                            info.Delete();
                            filesDeleted++;
                            bytesDeleted += length;
                        }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return (filesDeleted, bytesDeleted);
        }, cancellationToken);
    }
}
