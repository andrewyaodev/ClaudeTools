using PowerBIAgent.Runtime.ProjectModel;

namespace PowerBIAgent.Runtime.Core;

/// <summary>
/// Applies patch sets to project files on disk.
/// </summary>
public class PatchSetApplier : IPatchSetApplier
{
    /// <inheritdoc />
    public async Task ApplyAsync(string projectRoot, PatchSet patchSet)
    {
        foreach (var file in patchSet.TargetFiles)
        {
            var fullPath = Path.Combine(projectRoot, file.RelativePath);

            switch (file.Action)
            {
                case "create":
                case "modify":
                    var dir = Path.GetDirectoryName(fullPath);
                    if (dir != null) Directory.CreateDirectory(dir);
                    await File.WriteAllTextAsync(fullPath, file.ContentAfter);
                    break;

                case "delete":
                    if (File.Exists(fullPath))
                        File.Delete(fullPath);
                    break;

                default:
                    throw new AgentException("PBI-EXEC-002",
                        $"Unknown patch action: {file.Action}");
            }
        }
    }

    /// <inheritdoc />
    public async Task RollbackAsync(string projectRoot, PatchSet patchSet)
    {
        // Reverse in opposite order
        foreach (var file in Enumerable.Reverse(patchSet.TargetFiles))
        {
            var fullPath = Path.Combine(projectRoot, file.RelativePath);

            switch (file.Action)
            {
                case "create":
                    // Undo create → delete the file
                    if (File.Exists(fullPath))
                        File.Delete(fullPath);
                    // Clean up empty parent directories
                    var parentDir = Path.GetDirectoryName(fullPath);
                    if (parentDir != null && Directory.Exists(parentDir) && !Directory.EnumerateFileSystemEntries(parentDir).Any())
                        Directory.Delete(parentDir);
                    break;

                case "modify":
                    // Undo modify → restore ContentBefore
                    await File.WriteAllTextAsync(fullPath, file.ContentBefore);
                    break;

                case "delete":
                    // Undo delete → recreate with ContentBefore
                    var dir = Path.GetDirectoryName(fullPath);
                    if (dir != null) Directory.CreateDirectory(dir);
                    await File.WriteAllTextAsync(fullPath, file.ContentBefore);
                    break;
            }
        }
    }
}
