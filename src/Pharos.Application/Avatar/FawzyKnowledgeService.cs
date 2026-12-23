using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Domain.Avatar;
using Pharos.Domain.Common;

namespace Pharos.Application.Avatar;

/// <summary>
/// 100% Zero-Cost ($0) Internal RAG & Self-Training Engine for Fawzy.
/// Trains strictly on local Markdown/Text company files + live BrandDossiers, ServiceOffers & ICPs.
/// Zero external web data, zero paid vector databases!
/// </summary>
public sealed partial class FawzyKnowledgeService(
    IAppDbContext db,
    IFawzyWorkspaceFilesProvider filesProvider,
    IAuditService auditService,
    IClock clock)
{
    public async Task<FawzyTrainingResultDto> ReindexAllKnowledgeAsync(string actor, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var candidates = new List<ProjectKnowledgeFile>();

        // 1. Scan all project Markdown & knowledge/ files
        var diskFiles = await filesProvider.ScanProjectKnowledgeFilesAsync(ct);
        candidates.AddRange(diskFiles);

        // 2. Synthesize live structured company knowledge from SQL (Brands, Services, ICPs)
        candidates.AddRange(await BuildLiveDatabaseKnowledgeDocsAsync(ct));

        var existingDocs = await db.FawzyKnowledgeDocuments
            .Include(d => d.Chunks)
            .ToDictionaryAsync(d => d.FileName, StringComparer.OrdinalIgnoreCase, ct);

        var updatedCount = 0;
        foreach (var file in candidates)
        {
            if (string.IsNullOrWhiteSpace(file.Content)) continue;
            var hash = ComputeSha256(file.Content);

            if (existingDocs.TryGetValue(file.FileName, out var doc))
            {
                if (string.Equals(doc.ContentHash, hash, StringComparison.Ordinal) && doc.ChunkCount > 0)
                    continue;

                var oldChunks = await db.FawzyKnowledgeChunks.Where(c => c.DocumentId == doc.Id).ToListAsync(ct);
                if (oldChunks.Count > 0) db.FawzyKnowledgeChunks.RemoveRange(oldChunks);

                var newChunks = ChunkMarkdown(doc.Id, file.Title, file.Content);
                db.FawzyKnowledgeChunks.AddRange(newChunks);
                doc.UpdateTraining(file.Title, hash, file.Content, newChunks.Count, now);
                updatedCount++;
            }
            else
            {
                var created = new FawzyKnowledgeDocument(
                    file.SourceType, file.FileName, file.Title, file.WorkspaceSlug, hash, file.Content, now);
                var newChunks = ChunkMarkdown(created.Id, file.Title, file.Content);
                created.SetChunkCount(newChunks.Count);
                db.FawzyKnowledgeDocuments.Add(created);
                db.FawzyKnowledgeChunks.AddRange(newChunks);
                existingDocs[file.FileName] = created;
                updatedCount++;
            }
        }

        await db.SaveChangesAsync(ct);

        var totalDocs = await db.FawzyKnowledgeDocuments.AsNoTracking().CountAsync(ct);
        var totalChunks = await db.FawzyKnowledgeChunks.AsNoTracking().CountAsync(ct);

        if (updatedCount > 0)
        {
            await auditService.RecordAsync(null, actor, "fawzy.knowledge.trained", "FawzyKnowledge", null,
                new { scanned = candidates.Count, updated = updatedCount, totalDocs, totalChunks }, ct);
        }

        return new FawzyTrainingResultDto(candidates.Count, updatedCount, totalDocs, totalChunks, now);
    }

    public async Task<Result<FawzyKnowledgeDocDto>> UploadKnowledgeDocumentAsync(
        string actor,
        UploadKnowledgeDocRequest req,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.FileName) || string.IsNullOrWhiteSpace(req.Content))
            return Result<FawzyKnowledgeDocDto>.Failure("INVALID_DOC", "اسم الملف والمحتوى مطلوبان لتدريب فيروز.");

        var safeName = SanitizeFileName(req.FileName);
        var savedRelPath = await filesProvider.SaveUploadedKnowledgeFileAsync(safeName, req.Content.Trim(), ct);
        var now = clock.UtcNow;
        var hash = ComputeSha256(req.Content.Trim());
        var title = string.IsNullOrWhiteSpace(req.Title) ? Path.GetFileNameWithoutExtension(safeName) : req.Title.Trim();

        var existing = await db.FawzyKnowledgeDocuments.FirstOrDefaultAsync(d => d.FileName == savedRelPath, ct);
        if (existing is not null)
        {
            var oldChunks = await db.FawzyKnowledgeChunks.Where(c => c.DocumentId == existing.Id).ToListAsync(ct);
            if (oldChunks.Count > 0) db.FawzyKnowledgeChunks.RemoveRange(oldChunks);
            var newChunks = ChunkMarkdown(existing.Id, title, req.Content.Trim());
            db.FawzyKnowledgeChunks.AddRange(newChunks);
            existing.UpdateTraining(title, hash, req.Content.Trim(), newChunks.Count, now);
            await db.SaveChangesAsync(ct);

            await auditService.RecordAsync(null, actor, "fawzy.knowledge.uploaded", "FawzyKnowledgeDocument", existing.Id.ToString(),
                new { savedRelPath, chunks = newChunks.Count }, ct);

            return Result<FawzyKnowledgeDocDto>.Success(MapDoc(existing));
        }

        var doc = new FawzyKnowledgeDocument("UploadedFile", savedRelPath, title, req.WorkspaceSlug, hash, req.Content.Trim(), now);
        var chunks = ChunkMarkdown(doc.Id, title, req.Content.Trim());
        doc.SetChunkCount(chunks.Count);
        db.FawzyKnowledgeDocuments.Add(doc);
        db.FawzyKnowledgeChunks.AddRange(chunks);
        await db.SaveChangesAsync(ct);

        await auditService.RecordAsync(null, actor, "fawzy.knowledge.uploaded", "FawzyKnowledgeDocument", doc.Id.ToString(),
            new { savedRelPath, chunks = chunks.Count }, ct);

        return Result<FawzyKnowledgeDocDto>.Success(MapDoc(doc));
    }

    public async Task<IReadOnlyList<FawzyKnowledgeDocDto>> ListDocumentsAsync(CancellationToken ct)
    {
        return await db.FawzyKnowledgeDocuments.AsNoTracking()
            .OrderByDescending(d => d.LastTrainedAt)
            .Select(d => new FawzyKnowledgeDocDto(d.Id, d.SourceType, d.FileName, d.Title, d.WorkspaceSlug, d.ChunkCount, d.LastTrainedAt))
            .ToListAsync(ct);
    }

    public async Task<Result> DeleteDocumentAsync(string actor, Guid docId, CancellationToken ct)
    {
        var doc = await db.FawzyKnowledgeDocuments.FirstOrDefaultAsync(d => d.Id == docId, ct);
        if (doc is null) return Result.Failure("DOC_NOT_FOUND", "الملف غير موجود.");
        var chunks = await db.FawzyKnowledgeChunks.Where(c => c.DocumentId == docId).ToListAsync(ct);
        db.FawzyKnowledgeChunks.RemoveRange(chunks);
        db.FawzyKnowledgeDocuments.Remove(doc);
        await db.SaveChangesAsync(ct);
        await auditService.RecordAsync(null, actor, "fawzy.knowledge.deleted", "FawzyKnowledgeDocument", docId.ToString(), new { doc.FileName }, ct);
        return Result.Success();
    }

    public async Task<IReadOnlyList<FawzyRagChunkMatch>> RetrieveRelevantChunksAsync(string query, int maxChunks, CancellationToken ct)
    {
        var queryTokens = TokenizeNormalized(query);
        var docs = await db.FawzyKnowledgeDocuments.AsNoTracking().ToDictionaryAsync(d => d.Id, ct);
        var chunks = await db.FawzyKnowledgeChunks.AsNoTracking().ToListAsync(ct);
        if (chunks.Count == 0) return [];

        var normQuery = NormalizeText(query);
        var wsHint = DetectWorkspaceSlugHint(normQuery);

        var scored = new List<FawzyRagChunkMatch>();
        foreach (var ch in chunks)
        {
            if (!docs.TryGetValue(ch.DocumentId, out var doc)) continue;
            double score = 0;

            var termSet = ch.SearchTerms.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var normHeading = NormalizeText(ch.Heading);
            var normTitle = NormalizeText(doc.Title);

            foreach (var qt in queryTokens)
            {
                if (qt.Length < 2) continue;
                var hits = termSet.Count(t => t == qt || (qt.Length >= 4 && t.Contains(qt, StringComparison.Ordinal)));
                if (hits > 0) score += 2.0 + Math.Min(hits, 4) * 0.6;
                if (normHeading.Contains(qt, StringComparison.Ordinal)) score += 2.5;
                if (normTitle.Contains(qt, StringComparison.Ordinal)) score += 2.0;
            }

            if (wsHint is not null && string.Equals(doc.WorkspaceSlug, wsHint, StringComparison.OrdinalIgnoreCase))
                score += 3.5;

            if (doc.FileName.Contains("fawzy-executive-charter", StringComparison.OrdinalIgnoreCase))
                score += 0.4;

            if (score > 0.5)
            {
                scored.Add(new FawzyRagChunkMatch(doc.FileName, doc.Title, doc.WorkspaceSlug, ch.Heading, ch.Content, score));
            }
        }

        if (scored.Count == 0)
        {
            // Return executive charter & brand dossier baseline chunks so Fawzy stays strictly grounded
            return chunks
                .Where(c => docs.TryGetValue(c.DocumentId, out var d) &&
                            (d.FileName.Contains("charter", StringComparison.OrdinalIgnoreCase) || d.SourceType == "BrandDossier"))
                .Take(maxChunks)
                .Select(c =>
                {
                    var d = docs[c.DocumentId];
                    return new FawzyRagChunkMatch(d.FileName, d.Title, d.WorkspaceSlug, c.Heading, c.Content, 1.0);
                })
                .ToList();
        }

        return scored
            .OrderByDescending(x => x.Score)
            .Take(maxChunks)
            .ToList();
    }

    private async Task<List<ProjectKnowledgeFile>> BuildLiveDatabaseKnowledgeDocsAsync(CancellationToken ct)
    {
        var result = new List<ProjectKnowledgeFile>();
        var workspaces = await db.Workspaces.AsNoTracking().OrderBy(w => w.SortOrder).ToListAsync(ct);
        var brands = await db.BrandProfiles.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var offers = await db.ServiceOffers.IgnoreQueryFilters().AsNoTracking().Where(s => s.IsActive).ToListAsync(ct);
        var icps = await db.IcpVersions.IgnoreQueryFilters().AsNoTracking().Where(i => i.IsActive).ToListAsync(ct);

        foreach (var ws in workspaces)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# ملف مشروع {ws.NameAr} ({ws.NameEn})");
            sb.AppendLine($"- المعرف المعزول: `{ws.Slug}`");
            sb.AppendLine($"- الوصف: {ws.DescriptionAr}");

            var brand = brands.FirstOrDefault(b => b.WorkspaceId == ws.Id);
            if (brand is not null)
            {
                sb.AppendLine($"\n## الهوية والمنتج وسابقة الأعمال");
                sb.AppendLine($"- الشعار: {brand.TaglineAr}");
                sb.AppendLine($"- من نحن: {brand.WhoWeAreAr}");
                sb.AppendLine($"- ماذا نقدم: {brand.WhatWeDoAr}");
                sb.AppendLine($"- الموقع الرسمي: {brand.WebsiteUrl} | الإيميل: {brand.OfficialEmail} | الهاتف: {brand.OfficialPhone}");
                sb.AppendLine($"- أسلوب التواصل: {brand.ToneAr}");
                sb.AppendLine($"- الوحدات والمميزات: {brand.ProductModulesJson}");
                sb.AppendLine($"- سابقة الأعمال والمنتجات الفعلية: {brand.PortfolioItemsJson}");
                sb.AppendLine($"- المشاكل التي نحلها للعميل المستهدف: {brand.TargetPainPointsJson}");
            }

            var wsOffers = offers.Where(o => o.WorkspaceId == ws.Id).ToList();
            if (wsOffers.Count > 0)
            {
                sb.AppendLine($"\n## كتالوج الخدمات والأسعار الرسمية");
                foreach (var o in wsOffers)
                {
                    sb.AppendLine($"- **{o.NameAr}** ({o.NameEn}): {o.PriceAmount:N0} {o.CurrencyCode} ({o.BillingCycle}) — {o.SummaryAr}");
                }
            }

            var icp = icps.FirstOrDefault(i => i.WorkspaceId == ws.Id);
            if (icp is not null)
            {
                sb.AppendLine($"\n## الجمهور المستهدف (ICP v{icp.Version} — حد التأهيل > {icp.PassThreshold}%)");
                sb.AppendLine(icp.CriteriaJson);
            }

            result.Add(new ProjectKnowledgeFile(
                SourceType: "BrandDossier",
                FileName: $"db://workspace/{ws.Slug}/dossier.md",
                Title: $"ملف مشروع {ws.NameAr} والأسعار والـ ICP",
                WorkspaceSlug: ws.Slug,
                Content: sb.ToString()));
        }

        return result;
    }

    private static List<FawzyKnowledgeChunk> ChunkMarkdown(Guid docId, string fallbackTitle, string markdown)
    {
        var chunks = new List<FawzyKnowledgeChunk>();
        var lines = markdown.Replace("\r\n", "\n").Split('\n');
        var currentHeading = fallbackTitle;
        var buf = new StringBuilder();
        var chunkIdx = 0;

        void Flush()
        {
            var text = buf.ToString().Trim();
            if (text.Length < 25) { buf.Clear(); return; }
            var terms = string.Join(' ', TokenizeNormalized(currentHeading + " " + text).Distinct());
            chunks.Add(new FawzyKnowledgeChunk(docId, chunkIdx++, currentHeading, text, terms));
            buf.Clear();
        }

        foreach (var line in lines)
        {
            if (line.StartsWith('#'))
            {
                if (buf.Length > 140) Flush();
                currentHeading = line.TrimStart('#', ' ').Trim();
                if (string.IsNullOrWhiteSpace(currentHeading)) currentHeading = fallbackTitle;
                continue;
            }

            buf.AppendLine(line);
            if (buf.Length >= 750)
            {
                Flush();
            }
        }
        Flush();

        if (chunks.Count == 0 && !string.IsNullOrWhiteSpace(markdown))
        {
            var clip = markdown.Length > 1000 ? markdown[..1000] : markdown;
            chunks.Add(new FawzyKnowledgeChunk(docId, 0, fallbackTitle, clip, string.Join(' ', TokenizeNormalized(clip).Distinct())));
        }

        return chunks;
    }

    public static string NormalizeText(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var s = input.ToLowerInvariant()
            .Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا')
            .Replace('ى', 'ي').Replace('ة', 'ه').Replace('ؤ', 'و').Replace('ئ', 'ي');
        // Strip Arabic diacritics (tashkeel)
        s = TashkeelRegex().Replace(s, "");
        return s;
    }

    /// <summary>The owner may address her as a woman ("شغلي", "افتحي"): commands are matched in one form.</summary>
    public static string NormalizeCommand(string input) => FeminineImperativeRegex().Replace(NormalizeText(input), "$1");

    [GeneratedRegex(@"\b(شغل|هات|جيب|ابدا|جهز|اعمل|ولد|وقف|الغ|درب|حدث|اعتمد|وافق|افتح|احفظ|افتكر|اعرف|انت)ي\b")]
    private static partial Regex FeminineImperativeRegex();

    public static List<string> TokenizeNormalized(string input)
    {
        var norm = NormalizeText(input);
        return TokenSplitRegex()
            .Split(norm)
            .Where(t => t.Length >= 2)
            .ToList();
    }

    public static string? DetectWorkspaceSlugHint(string normText)
    {
        if (normText.Contains("yallabroker") || normText.Contains("yalla broker") || normText.Contains("يلا بروكر") || normText.Contains("بروكر") || normText.Contains("مطور") || normText.Contains("عقار"))
            return "yallabroker";
        if (normText.Contains("denttag") || normText.Contains("دنت") || normText.Contains("معمل") || normText.Contains("معامل") || normText.Contains("اسنان"))
            return "denttag";
        if (normText.Contains("supermalaab") || normText.Contains("سوبر ملعب") || normText.Contains("ملعب") || normText.Contains("ملاعب") || normText.Contains("بادل") || normText.Contains("padel"))
            return "supermalaab";
        if (normText.Contains("pharosline") || normText.Contains("فاروس") || normText.Contains("الوكاله"))
            return "pharosline";
        return null;
    }

    private static string SanitizeFileName(string name)
    {
        var clean = Path.GetFileName(name.Trim());
        foreach (var ch in Path.GetInvalidFileNameChars()) clean = clean.Replace(ch, '_');
        if (!clean.EndsWith(".md", StringComparison.OrdinalIgnoreCase) && !clean.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
            clean += ".md";
        return clean;
    }

    private static string ComputeSha256(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    private static FawzyKnowledgeDocDto MapDoc(FawzyKnowledgeDocument d) =>
        new(d.Id, d.SourceType, d.FileName, d.Title, d.WorkspaceSlug, d.ChunkCount, d.LastTrainedAt);

    [GeneratedRegex(@"[\u064B-\u065F\u0670]")]
    private static partial Regex TashkeelRegex();

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex TokenSplitRegex();
}
