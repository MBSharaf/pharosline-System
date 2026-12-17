using Microsoft.Extensions.Configuration;
using Pharos.Application.Avatar;

namespace Pharos.Infrastructure.Avatar;

/// <summary>
/// Safely scans local company Markdown/Text files (CLAUDE.md, knowledge/*, docs/*) strictly inside repo root
/// and persists Owner-uploaded knowledge files in knowledge/.
/// </summary>
public sealed class FawzyWorkspaceFilesProvider(IConfiguration configuration) : IFawzyWorkspaceFilesProvider
{
    private const int MaxFileBytes = 256 * 1024;

    private string ResolveRepoRoot()
    {
        var configured = configuration["Fawzy:KnowledgeRoot"];
        if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured))
            return Path.GetFullPath(configured);

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "PharosDashboards.slnx")) ||
                File.Exists(Path.Combine(dir.FullName, "CLAUDE.md")))
                return dir.FullName;
            dir = dir.Parent;
        }
        return Directory.GetCurrentDirectory();
    }

    public async Task<IReadOnlyList<ProjectKnowledgeFile>> ScanProjectKnowledgeFilesAsync(CancellationToken ct)
    {
        var root = ResolveRepoRoot();
        var list = new List<ProjectKnowledgeFile>();

        async Task TryAddFileAsync(string fullPath, string relName, string sourceType)
        {
            if (!File.Exists(fullPath)) return;
            var info = new FileInfo(fullPath);
            if (info.Length == 0 || info.Length > MaxFileBytes) return;
            var text = await File.ReadAllTextAsync(fullPath, ct);
            if (string.IsNullOrWhiteSpace(text)) return;

            var firstHeading = text.Split('\n')
                .Select(l => l.Trim())
                .FirstOrDefault(l => l.StartsWith('#'))?.TrimStart('#', ' ');
            var title = string.IsNullOrWhiteSpace(firstHeading) ? Path.GetFileNameWithoutExtension(fullPath) : firstHeading;
            var wsSlug = FawzyKnowledgeService.DetectWorkspaceSlugHint(FawzyKnowledgeService.NormalizeText(relName + " " + title));

            list.Add(new ProjectKnowledgeFile(sourceType, relName.Replace('\\', '/'), title, wsSlug, text));
        }

        await TryAddFileAsync(Path.Combine(root, "CLAUDE.md"), "CLAUDE.md", "MarkdownFile");

        foreach (var folder in new[] { "knowledge", "docs" })
        {
            var dirPath = Path.Combine(root, folder);
            if (!Directory.Exists(dirPath)) continue;

            foreach (var file in Directory.EnumerateFiles(dirPath, "*.*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(file);
                if (!ext.Equals(".md", StringComparison.OrdinalIgnoreCase) &&
                    !ext.Equals(".txt", StringComparison.OrdinalIgnoreCase))
                    continue;

                var rel = Path.GetRelativePath(root, file);
                await TryAddFileAsync(file, rel, folder == "knowledge" ? "UploadedFile" : "MarkdownFile");
            }
        }

        return list;
    }

    public async Task<string> SaveUploadedKnowledgeFileAsync(string safeFileName, string content, CancellationToken ct)
    {
        var root = ResolveRepoRoot();
        var knowledgeDir = Path.Combine(root, "knowledge");
        Directory.CreateDirectory(knowledgeDir);

        var fileNameOnly = Path.GetFileName(safeFileName);
        var targetPath = Path.Combine(knowledgeDir, fileNameOnly);
        await File.WriteAllTextAsync(targetPath, content, ct);
        return $"knowledge/{fileNameOnly}";
    }
}
