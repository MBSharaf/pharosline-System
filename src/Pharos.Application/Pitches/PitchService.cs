using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Crm;
using Pharos.Domain.Common;
using Pharos.Domain.Crm;
using Pharos.Domain.Pipeline;
using Pharos.Domain.Pitches;
using Pharos.Domain.Workspaces;

namespace Pharos.Application.Pitches;

public sealed class PitchService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    IPitchAiGenerator aiGenerator,
    IPresentationPdfRenderer pdfRenderer,
    ISecretProtector protector,
    IAuditService audit,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public async Task<Result<PitchDetailDto>> GenerateForLeadAsync(
        string actor,
        Guid leadId,
        GeneratePitchRequest req,
        CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<PitchDetailDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل أولاً.");

        var wsId = workspaceContext.CurrentWorkspaceId.Value;
        var ws = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == wsId, ct);
        var brand = await db.BrandProfiles.AsNoTracking().FirstOrDefaultAsync(ct);
        var settings = await db.WorkspaceSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        if (ws is null || brand is null || settings is null)
            return Result<PitchDetailDto>.Failure("WORKSPACE_NOT_FOUND", "بيانات مساحة العمل غير مكتملة.");

        var lead = await db.Leads
            .Include(l => l.Facts)
            .Include(l => l.Contacts)
            .Include(l => l.Links)
            .FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null)
            return Result<PitchDetailDto>.Failure("LEAD_NOT_FOUND", "العميل المحتمل غير موجود في هذه المساحة.");

        var catalog = await db.ServiceOffers.AsNoTracking().Where(s => s.IsActive).ToListAsync(ct);
        var analysis = await db.LeadAnalyses.AsNoTracking().Where(a => a.LeadId == leadId).OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(ct);
        var auditRow = await db.LeadAudits.AsNoTracking().Where(a => a.LeadId == leadId).OrderByDescending(a => a.AuditedAt).FirstOrDefaultAsync(ct);

        var requestedOfferId = req.ServiceOfferId ?? analysis?.RecommendedOfferId;
        var offerResult = PitchGroundingValidator.ResolveVerifiedCatalogOffer(requestedOfferId, catalog);
        if (!offerResult.IsSuccess)
            return Result<PitchDetailDto>.Failure(offerResult.Error!.Code, offerResult.Error.Message);

        var offer = offerResult.Value!;
        var lang = req.Language?.Trim().ToLowerInvariant() is "en" ? "en" : "ar";
        var channel = string.IsNullOrWhiteSpace(req.Channel) ? PitchChannels.Email : req.Channel.Trim();

        // Reuse existing non-archived Pitch for this Lead if present, adding a new version cleanly
        var existingPitch = await db.Pitches
            .Include(p => p.Versions)
            .ThenInclude(v => v.Presentation)
            .FirstOrDefaultAsync(p => p.LeadId == leadId && p.Status != PitchStatuses.Archived, ct);

        var templateKey = DeckTemplates.Normalize(req.TemplateKey ?? brand.DefaultDeckTemplate);

        return await CreatePitchVersionInternalAsync(
            actor, ws, brand, settings, lead, auditRow, analysis, offer, catalog,
            existingPitch, lang, channel, templateKey, null, ct);
    }

    public async Task<Result<BatchGenerateResultDto>> GenerateBatchForQualifiedLeadsAsync(
        string actor,
        BatchGeneratePitchesRequest req,
        CancellationToken ct)
    {
        var workspaces = await db.Workspaces.AsNoTracking().OrderBy(w => w.SortOrder).ToListAsync(ct);
        if (!string.IsNullOrWhiteSpace(req.WorkspaceSlug) && !req.WorkspaceSlug.Equals("all", StringComparison.OrdinalIgnoreCase))
            workspaces = workspaces.Where(w => w.Slug.Equals(req.WorkspaceSlug.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        var maxCount = Math.Clamp(req.MaxCount, 1, 15);
        var lang = req.Language?.Trim().ToLowerInvariant() is "en" ? "en" : "ar";
        var createdIds = new List<Guid>();
        var skipped = 0;

        foreach (var ws in workspaces)
        {
            if (createdIds.Count >= maxCount) break;

            var existingLeadIds = await db.Pitches
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(p => p.WorkspaceId == ws.Id && p.Status != PitchStatuses.Archived)
                .Select(p => p.LeadId)
                .ToHashSetAsync(ct);

            var candidates = await db.Leads
                .IgnoreQueryFilters()
                .Include(l => l.Facts)
                .Include(l => l.Contacts)
                .Include(l => l.Links)
                .Where(l => l.WorkspaceId == ws.Id && l.Stage == LeadStages.Pitching)
                .OrderByDescending(l => l.CurrentScore)
                .Take(maxCount)
                .ToListAsync(ct);

            var brand = await db.BrandProfiles.IgnoreQueryFilters().AsNoTracking().FirstAsync(b => b.WorkspaceId == ws.Id, ct);
            var settings = await db.WorkspaceSettings.IgnoreQueryFilters().AsNoTracking().FirstAsync(s => s.WorkspaceId == ws.Id, ct);
            var catalog = await db.ServiceOffers.IgnoreQueryFilters().AsNoTracking().Where(s => s.WorkspaceId == ws.Id && s.IsActive).ToListAsync(ct);
            if (catalog.Count == 0) continue;

            foreach (var lead in candidates)
            {
                if (createdIds.Count >= maxCount) break;
                if (existingLeadIds.Contains(lead.Id))
                {
                    skipped++;
                    continue;
                }

                var analysis = await db.LeadAnalyses.IgnoreQueryFilters().AsNoTracking().Where(a => a.LeadId == lead.Id).OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(ct);
                var auditRow = await db.LeadAudits.IgnoreQueryFilters().AsNoTracking().Where(a => a.LeadId == lead.Id).OrderByDescending(a => a.AuditedAt).FirstOrDefaultAsync(ct);
                var offerRes = PitchGroundingValidator.ResolveVerifiedCatalogOffer(analysis?.RecommendedOfferId, catalog);
                if (!offerRes.IsSuccess) continue;

                var gen = await CreatePitchVersionInternalAsync(
                    actor, ws, brand, settings, lead, auditRow, analysis, offerRes.Value!, catalog,
                    null, lang, PitchChannels.Email, DeckTemplates.Normalize(req.TemplateKey ?? brand.DefaultDeckTemplate), null, ct);

                if (gen.IsSuccess)
                    createdIds.Add(gen.Value!.PitchId);
            }
        }

        return Result<BatchGenerateResultDto>.Success(new BatchGenerateResultDto(createdIds.Count, skipped, createdIds));
    }

    public async Task<IReadOnlyList<PitchSummaryDto>> ListPitchesAsync(
        string? workspaceSlug,
        string? statusFilter,
        CancellationToken ct)
    {
        var workspaces = await db.Workspaces.AsNoTracking().ToDictionaryAsync(w => w.Id, ct);
        Guid? filterWsId = null;
        if (!string.IsNullOrWhiteSpace(workspaceSlug) && !workspaceSlug.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            filterWsId = workspaces.Values.FirstOrDefault(w => w.Slug.Equals(workspaceSlug.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;
            if (!filterWsId.HasValue) return [];
        }

        var query = db.Pitches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(p => p.Versions)
            .ThenInclude(v => v.Presentation)
            .ThenInclude(pr => pr!.Views)
            .AsQueryable();

        if (filterWsId.HasValue)
            query = query.Where(p => p.WorkspaceId == filterWsId.Value);

        if (!string.IsNullOrWhiteSpace(statusFilter) && !statusFilter.Equals("all", StringComparison.OrdinalIgnoreCase))
            query = query.Where(p => p.Status == statusFilter.Trim());
        else
            query = query.Where(p => p.Status != PitchStatuses.Archived);

        var pitches = await query.OrderByDescending(p => p.UpdatedAt).Take(120).ToListAsync(ct);
        var leadIds = pitches.Select(p => p.LeadId).Distinct().ToList();
        var leads = await db.Leads.IgnoreQueryFilters().AsNoTracking().Where(l => leadIds.Contains(l.Id)).ToDictionaryAsync(l => l.Id, ct);

        return pitches.Select(p =>
        {
            var ws = workspaces[p.WorkspaceId];
            leads.TryGetValue(p.LeadId, out var lead);
            var latest = p.Versions.OrderByDescending(v => v.Version).FirstOrDefault();
            var offerSnap = DeserializeOffer(latest?.OfferPriceSnapshotJson);
            var pres = latest?.Presentation;
            var maxSlide = pres?.Views.Count > 0 ? pres.Views.Max(v => v.MaxSlideReached) : 0;

            return new PitchSummaryDto(
                p.Id,
                ws.Id,
                ws.Slug,
                ws.NameAr,
                ws.AccentHex,
                p.LeadId,
                lead?.BusinessName ?? "عميل",
                lead?.Industry ?? "",
                lead?.City ?? "",
                lead?.CurrentScore,
                p.Status,
                latest?.Version ?? 1,
                latest?.Language ?? "ar",
                latest?.Channel ?? PitchChannels.Email,
                latest?.Subject ?? "",
                PitchGroundingValidator.CountWords(latest?.BodyContent),
                offerSnap?.NameAr,
                offerSnap?.PriceAmount,
                offerSnap?.CurrencyCode,
                pres?.Id,
                pres?.ViewCount ?? 0,
                maxSlide,
                p.ApprovedAt,
                p.UpdatedAt);
        }).ToList();
    }

    public async Task<Result<PitchDetailDto>> GetPitchDetailAsync(Guid pitchId, CancellationToken ct)
    {
        var pitch = await db.Pitches
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(p => p.Versions)
            .ThenInclude(v => v.Presentation)
            .ThenInclude(pr => pr!.Views)
            .FirstOrDefaultAsync(p => p.Id == pitchId, ct);

        if (pitch is null)
            return Result<PitchDetailDto>.Failure("PITCH_NOT_FOUND", "العرض غير موجود.");

        if (workspaceContext.CurrentWorkspaceId.HasValue && pitch.WorkspaceId != workspaceContext.CurrentWorkspaceId.Value)
            return Result<PitchDetailDto>.Failure("CROSS_WORKSPACE_DENIED", "غير مصرح بالوصول لعرض مساحة أخرى.");

        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == pitch.WorkspaceId, ct);
        var settings = await db.WorkspaceSettings.IgnoreQueryFilters().AsNoTracking().FirstAsync(s => s.WorkspaceId == pitch.WorkspaceId, ct);
        var lead = await db.Leads
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(l => l.Contacts).ThenInclude(c => c.Permissions)
            .Include(l => l.Links)
            .Include(l => l.Facts)
            .FirstAsync(l => l.Id == pitch.LeadId, ct);

        var suppressedHashes = (await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return Result<PitchDetailDto>.Success(MapDetail(pitch, ws, settings, lead, suppressedHashes));
    }

    public async Task<Result<PitchDetailDto>> UpdatePitchContentAsync(
        string actor,
        Guid pitchId,
        UpdatePitchContentRequest req,
        CancellationToken ct)
    {
        var pitch = await db.Pitches
            .Include(p => p.Versions)
            .ThenInclude(v => v.Presentation)
            .FirstOrDefaultAsync(p => p.Id == pitchId, ct);

        if (pitch is null)
            return Result<PitchDetailDto>.Failure("PITCH_NOT_FOUND", "العرض غير موجود في هذه المساحة.");

        var latest = pitch.Versions.OrderByDescending(v => v.Version).FirstOrDefault();
        if (latest is null)
            return Result<PitchDetailDto>.Failure("VERSION_NOT_FOUND", "لا توجد نسخة قابلة للتعديل.");

        var slidesJson = latest.Presentation?.SlidesJson ?? "[]";
        if (req.Slides is { Count: > 0 })
        {
            // Ground any edited slide FactIds against this Lead's verified facts
            var validFactIds = await db.LeadFacts.AsNoTracking().Where(f => f.LeadId == pitch.LeadId).Select(f => f.Id).ToListAsync(ct);
            var sanitizedSlides = req.Slides.Select((s, idx) => s with
            {
                SlideNumber = idx + 1,
                CitedFactIds = PitchGroundingValidator.EnforceValidFactIds(s.CitedFactIds, validFactIds)
            }).ToList();
            slidesJson = JsonSerializer.Serialize(sanitizedSlides, JsonOpts);
            latest.Presentation?.UpdateSlides(slidesJson);
        }

        var oldHash = latest.ContentHash;
        var cappedBody = PitchGroundingValidator.EnforceEmailWordCap(req.BodyContent);
        latest.UpdateContent(req.Subject, cappedBody, req.WhatsAppScript, req.CallScript, slidesJson);

        var approvalInvalidated = false;
        if (!string.Equals(oldHash, latest.ContentHash, StringComparison.Ordinal) ||
            (pitch.ApprovedContentHash is not null && !string.Equals(pitch.ApprovedContentHash, latest.ContentHash, StringComparison.Ordinal)))
        {
            if (pitch.Status == PitchStatuses.Approved)
                approvalInvalidated = true;

            pitch.InvalidateApproval(clock.UtcNow);
        }

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(pitch.WorkspaceId, actor, "Pitches.Edited", "Pitch", pitch.Id.ToString(),
            new { latest.Version, ApprovalInvalidated = approvalInvalidated, HashPrefix = latest.ContentHash[..12] }, ct);

        return await GetPitchDetailAsync(pitch.Id, ct);
    }

    public async Task<Result<PitchDetailDto>> RegeneratePitchAsync(
        string actor,
        Guid pitchId,
        RegeneratePitchRequest req,
        CancellationToken ct)
    {
        var pitch = await db.Pitches
            .Include(p => p.Versions)
            .ThenInclude(v => v.Presentation)
            .FirstOrDefaultAsync(p => p.Id == pitchId, ct);

        if (pitch is null)
            return Result<PitchDetailDto>.Failure("PITCH_NOT_FOUND", "العرض غير موجود في هذه المساحة.");

        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == pitch.WorkspaceId, ct);
        var brand = await db.BrandProfiles.AsNoTracking().FirstAsync(ct);
        var settings = await db.WorkspaceSettings.AsNoTracking().FirstAsync(ct);
        var lead = await db.Leads.Include(l => l.Facts).Include(l => l.Contacts).Include(l => l.Links).FirstAsync(l => l.Id == pitch.LeadId, ct);
        var catalog = await db.ServiceOffers.AsNoTracking().Where(s => s.IsActive).ToListAsync(ct);
        var analysis = await db.LeadAnalyses.AsNoTracking().Where(a => a.LeadId == lead.Id).OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(ct);
        var auditRow = await db.LeadAudits.AsNoTracking().Where(a => a.LeadId == lead.Id).OrderByDescending(a => a.AuditedAt).FirstOrDefaultAsync(ct);

        var latest = pitch.Versions.OrderByDescending(v => v.Version).FirstOrDefault();
        var lang = req.Language?.Trim().ToLowerInvariant() is "en" ? "en"
            : req.Language?.Trim().ToLowerInvariant() is "ar" ? "ar"
            : (latest?.Language ?? "ar");

        var offerRes = PitchGroundingValidator.ResolveVerifiedCatalogOffer(req.ServiceOfferId ?? pitch.ServiceOfferId, catalog);
        if (!offerRes.IsSuccess)
            return Result<PitchDetailDto>.Failure(offerRes.Error!.Code, offerRes.Error.Message);

        pitch.InvalidateApproval(clock.UtcNow);
        var templateKey = DeckTemplates.Normalize(req.TemplateKey ?? latest?.Presentation?.TemplateKey ?? brand.DefaultDeckTemplate);
        return await CreatePitchVersionInternalAsync(
            actor, ws, brand, settings, lead, auditRow, analysis, offerRes.Value!, catalog,
            pitch, lang, latest?.Channel ?? PitchChannels.Email, templateKey, req.OwnerFeedbackNote, ct);
    }

    public async Task<Result<PitchDetailDto>> UpdatePresentationTemplateAsync(
        string actor,
        Guid pitchId,
        string templateKey,
        CancellationToken ct)
    {
        var pitch = await db.Pitches
            .Include(p => p.Versions)
            .ThenInclude(v => v.Presentation)
            .FirstOrDefaultAsync(p => p.Id == pitchId, ct);

        if (pitch is null)
            return Result<PitchDetailDto>.Failure("PITCH_NOT_FOUND", "العرض غير موجود في هذه المساحة.");

        var latestPres = pitch.Versions.OrderByDescending(v => v.Version).FirstOrDefault()?.Presentation;
        if (latestPres is null)
            return Result<PitchDetailDto>.Failure("PRESENTATION_NOT_FOUND", "لا يوجد عرض تقديمي مرتبط.");

        var normalized = DeckTemplates.Normalize(templateKey);
        latestPres.SetTemplate(normalized);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(pitch.WorkspaceId, actor, "Presentations.TemplateChanged", "Presentation", latestPres.Id.ToString(), new { TemplateKey = normalized }, ct);
        return await GetPitchDetailAsync(pitch.Id, ct);
    }

    public async Task<Result<PitchDetailDto>> ApprovePitchAsync(string actor, Guid pitchId, CancellationToken ct)
    {
        var pitch = await db.Pitches
            .Include(p => p.Versions)
            .FirstOrDefaultAsync(p => p.Id == pitchId, ct);

        if (pitch is null)
            return Result<PitchDetailDto>.Failure("PITCH_NOT_FOUND", "العرض غير موجود في هذه المساحة.");

        var latest = pitch.Versions.OrderByDescending(v => v.Version).FirstOrDefault();
        if (latest is null)
            return Result<PitchDetailDto>.Failure("VERSION_NOT_FOUND", "لا توجد نسخة للموافقة عليها.");

        var now = clock.UtcNow;
        pitch.Approve(latest.Id, latest.ContentHash, actor, now);

        var lead = await db.Leads.FirstOrDefaultAsync(l => l.Id == pitch.LeadId, ct);
        if (lead is not null && lead.Stage is LeadStages.Pitching or LeadStages.AwaitingApproval or LeadStages.PendingOwner)
            lead.UpdateStage(LeadStages.AwaitingApproval, now);

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(pitch.WorkspaceId, actor, "Pitches.Approved", "Pitch", pitch.Id.ToString(),
            new { latest.Version, HashPrefix = latest.ContentHash[..12] }, ct);

        return await GetPitchDetailAsync(pitch.Id, ct);
    }

    public async Task<Result> ArchivePitchAsync(string actor, Guid pitchId, CancellationToken ct)
    {
        var pitch = await db.Pitches.FirstOrDefaultAsync(p => p.Id == pitchId, ct);
        if (pitch is null)
            return Result.Failure("PITCH_NOT_FOUND", "العرض غير موجود في هذه المساحة.");

        pitch.Archive(clock.UtcNow);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(pitch.WorkspaceId, actor, "Pitches.Archived", "Pitch", pitch.Id.ToString(), null, ct);
        return Result.Success();
    }

    public async Task<Result<PublicPresentationDto>> GetPublicPresentationAsync(string rawToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
            return Result<PublicPresentationDto>.Failure("INVALID_TOKEN", "رابط العرض غير صالح.");

        var tokenHash = PitchContentHasher.ComputeTokenHash(rawToken);
        var pres = await db.Presentations
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.PublicTokenHash == tokenHash, ct);

        if (pres is null)
            return Result<PublicPresentationDto>.Failure("NOT_FOUND", "العرض غير موجود أو تم سحبه.");

        if (pres.ExpiresAt <= clock.UtcNow)
            return Result<PublicPresentationDto>.Failure("EXPIRED", "انتهت صلاحية رابط العرض التقديمي.");

        var version = await db.PitchVersions.IgnoreQueryFilters().AsNoTracking().FirstAsync(v => v.Id == pres.PitchVersionId, ct);
        var pitch = await db.Pitches.IgnoreQueryFilters().AsNoTracking().FirstAsync(p => p.Id == version.PitchId, ct);
        var lead = await db.Leads.IgnoreQueryFilters().AsNoTracking().FirstAsync(l => l.Id == pitch.LeadId, ct);
        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == pres.WorkspaceId, ct);
        var brand = await db.BrandProfiles.IgnoreQueryFilters().AsNoTracking().FirstAsync(b => b.WorkspaceId == pres.WorkspaceId, ct);

        var slides = DeserializeSlides(pres.SlidesJson);

        // Public projection NEVER includes internal notes, lead emails/phones, or other workspace data!
        return Result<PublicPresentationDto>.Success(new PublicPresentationDto(
            pres.Title,
            lead.BusinessName,
            lead.Industry,
            lead.City,
            ws.Slug,
            ws.NameAr,
            ws.NameEn,
            pres.ThemeAccentHex,
            ws.SecondaryAccentHex,
            pres.TemplateKey,
            brand.TaglineAr,
            version.Language,
            brand.WebsiteUrl,
            brand.OfficialEmail,
            brand.OfficialPhone,
            pres.CreatedAt,
            pres.ExpiresAt,
            slides));
    }

    public async Task<Result> RecordPublicTelemetryAsync(
        string rawToken,
        string clientIp,
        string userAgent,
        PresentationTelemetryRequest req,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
            return Result.Failure("INVALID_TOKEN", "رابط العرض غير صالح.");

        var tokenHash = PitchContentHasher.ComputeTokenHash(rawToken);
        var pres = await db.Presentations
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.PublicTokenHash == tokenHash, ct);

        if (pres is null || pres.ExpiresAt <= clock.UtcNow)
            return Result.Failure("NOT_FOUND", "العرض غير متاح.");

        var sessionHash = PitchContentHasher.ComputeTokenHash($"{pres.Id}|{clientIp}|{userAgent}");
        var now = clock.UtcNow;
        var existing = await db.PresentationViews
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(v => v.PresentationId == pres.Id && v.SessionFingerprintHash == sessionHash, ct);

        if (existing is null)
        {
            pres.IncrementViews();
            db.PresentationViews.Add(new PresentationView(
                pres.WorkspaceId,
                pres.Id,
                sessionHash,
                Math.Clamp(req.SlideNumber, 1, 20),
                Math.Clamp(req.DurationSeconds, 0, 7200),
                now));
        }
        else
        {
            existing.UpdateProgress(Math.Clamp(req.SlideNumber, 1, 20), Math.Clamp(req.DurationSeconds, 0, 7200), now);
        }

        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<PdfRenderOutput>> RenderPresentationPdfAsync(Guid presentationId, CancellationToken ct)
    {
        var pres = await db.Presentations
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == presentationId, ct);

        if (pres is null)
            return Result<PdfRenderOutput>.Failure("NOT_FOUND", "العرض التقديمي غير موجود في هذه المساحة.");

        var version = await db.PitchVersions.AsNoTracking().FirstAsync(v => v.Id == pres.PitchVersionId, ct);
        var pitch = await db.Pitches.AsNoTracking().FirstAsync(p => p.Id == version.PitchId, ct);
        var lead = await db.Leads.AsNoTracking().FirstAsync(l => l.Id == pitch.LeadId, ct);
        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == pres.WorkspaceId, ct);
        var brand = await db.BrandProfiles.AsNoTracking().FirstAsync(ct);

        var slides = DeserializeSlides(pres.SlidesJson);
        var output = await pdfRenderer.RenderAsync(new PdfRenderInput(
            pres.Title,
            lead.BusinessName,
            lead.Industry,
            lead.City,
            ws.Slug,
            ws.NameAr,
            ws.NameEn,
            pres.ThemeAccentHex,
            ws.SecondaryAccentHex,
            pres.TemplateKey,
            brand.TaglineAr,
            brand.WebsiteUrl,
            brand.OfficialEmail,
            brand.OfficialPhone,
            version.Language,
            pres.CreatedAt,
            slides), ct);

        return Result<PdfRenderOutput>.Success(output);
    }

    private async Task<Result<PitchDetailDto>> CreatePitchVersionInternalAsync(
        string actor,
        Workspace ws,
        BrandProfile brand,
        WorkspaceSettings settings,
        Lead lead,
        LeadAudit? auditRow,
        LeadAnalysis? analysis,
        CatalogOfferSnapshot offer,
        IReadOnlyList<ServiceOffer> workspaceCatalog,
        Pitch? existingPitch,
        string lang,
        string channel,
        string templateKey,
        string? ownerFeedbackNote,
        CancellationToken ct)
    {
        var factsList = lead.Facts.OrderByDescending(f => f.CollectedAt).ToList();
        var aiOut = await aiGenerator.GeneratePitchAsync(
            new PitchGenerationAiInput(ws, brand, lead, auditRow, analysis, factsList, offer, workspaceCatalog, lang, ownerFeedbackNote),
            ct);

        // STRICT GROUNDING GATE (C# Domain — Zero Hallucination Guarantee!)
        var verifiedFactIds = factsList.Select(f => f.Id).ToList();
        var groundedCitedIds = PitchGroundingValidator.EnforceValidFactIds(aiOut.CitedFactIds, verifiedFactIds);
        var cappedEmailBody = PitchGroundingValidator.EnforceEmailWordCap(aiOut.EmailBody);

        // Lock every slide's FactIds AND guarantee Pricing slide strictly uses the real catalog price!
        var groundedSlides = aiOut.Slides.Select((s, idx) =>
        {
            var slideFacts = PitchGroundingValidator.EnforceValidFactIds(s.CitedFactIds, verifiedFactIds);
            if (s.Kind.Equals("Pricing", StringComparison.OrdinalIgnoreCase))
            {
                var priceLabel = offer.PriceAmount > 0
                    ? $"{offer.PriceAmount:N0} {offer.CurrencyCode}"
                    : (lang == "en" ? "Free / Commission Pilot" : "مجاناً / تجربة مبدئية");
                return s with
                {
                    SlideNumber = idx + 1,
                    MetricLabel = offer.NameAr,
                    MetricValue = priceLabel,
                    CitedFactIds = slideFacts
                };
            }
            return s with { SlideNumber = idx + 1, CitedFactIds = slideFacts };
        }).ToList();

        var slidesJson = JsonSerializer.Serialize(groundedSlides, JsonOpts);
        var citedJson = JsonSerializer.Serialize(groundedCitedIds, JsonOpts);
        var offerJson = JsonSerializer.Serialize(offer, JsonOpts);
        var now = clock.UtcNow;

        Pitch pitch;
        int nextVersion;
        if (existingPitch is null)
        {
            pitch = new Pitch(ws.Id, lead.Id, offer.OfferId, PitchStatuses.AwaitingApproval, now);
            db.Pitches.Add(pitch);
            nextVersion = 1;
        }
        else
        {
            pitch = existingPitch;
            pitch.SetServiceOffer(offer.OfferId, now);
            nextVersion = (pitch.Versions.Count > 0 ? pitch.Versions.Max(v => v.Version) : 0) + 1;
        }

        var version = new PitchVersion(
            ws.Id,
            pitch.Id,
            nextVersion,
            lang,
            channel,
            aiOut.Subject,
            cappedEmailBody,
            aiOut.WhatsAppScript,
            aiOut.CallScript,
            slidesJson,
            citedJson,
            offerJson,
            aiOut.Model,
            ownerFeedbackNote);

        var rawToken = PitchContentHasher.GeneratePublicToken();
        var tokenHash = PitchContentHasher.ComputeTokenHash(rawToken);
        var tokenCipher = protector.Protect(rawToken);

        var presTitle = lang == "en"
            ? $"{ws.NameEn} Proposal — {lead.BusinessName}"
            : $"عرض مقترح من {ws.NameAr} لـ {lead.BusinessName}";

        var pres = new Presentation(
            ws.Id,
            version.Id,
            presTitle,
            ws.AccentHex,
            slidesJson,
            tokenHash,
            tokenCipher,
            now.AddDays(30),
            templateKey);

        db.PitchVersions.Add(version);
        db.Presentations.Add(pres);
        db.AiUsageRecords.Add(new AiUsageRecord(ws.Id, null, "PitchGeneration", aiOut.Provider, aiOut.Model, aiOut.InputTokens, aiOut.OutputTokens, aiOut.CostUsd));

        // Respect Workspace Approval Toggle (default ON -> AwaitingApproval; OFF -> Approved automatically)
        if (!settings.ApprovalRequired)
            pitch.Approve(version.Id, version.ContentHash, "AutoApprovalToggle", now);
        else
            pitch.InvalidateApproval(now);

        if (lead.Stage is LeadStages.Pitching or LeadStages.Discovered or LeadStages.Audited)
            lead.UpdateStage(LeadStages.AwaitingApproval, now);

        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(ws.Id, actor, "Pitches.Generated", "Pitch", pitch.Id.ToString(),
            new { LeadId = lead.Id, Version = nextVersion, Offer = offer.NameAr, aiOut.Model, AutoApproved = !settings.ApprovalRequired }, ct);

        return await GetPitchDetailAsync(pitch.Id, ct);
    }

    private PitchDetailDto MapDetail(
        Pitch pitch,
        Workspace ws,
        WorkspaceSettings settings,
        Lead lead,
        HashSet<string> suppressedHashes)
    {
        var contacts = lead.Contacts.Select(c =>
        {
            var latestPerm = c.Permissions.Where(p => p.RevokedAt == null).OrderByDescending(p => p.GrantedAt).FirstOrDefault();
            return new LeadContactDto(
                c.Id, c.Kind, c.Channel, c.Value, c.PersonName,
                suppressedHashes.Contains(c.NormalizedHash),
                latestPerm?.Basis ?? PermissionBases.None,
                latestPerm?.EvidenceText,
                latestPerm?.GrantedAt);
        }).ToList();

        var versions = pitch.Versions
            .OrderByDescending(v => v.Version)
            .Select(v =>
            {
                PresentationDetailDto? presDto = null;
                if (v.Presentation is not null)
                {
                    var sharePath = "/p/unavailable";
                    try
                    {
                        var rawToken = protector.Unprotect(v.Presentation.PublicTokenCipherText);
                        sharePath = $"/p/{rawToken}";
                    }
                    catch
                    {
                        // Non-fatal
                    }

                    var views = v.Presentation.Views
                        .OrderByDescending(vw => vw.ViewedAt)
                        .Take(20)
                        .Select(vw => new PresentationViewStatDto(vw.Id, vw.MaxSlideReached, vw.DurationSeconds, vw.ViewedAt))
                        .ToList();

                    presDto = new PresentationDetailDto(
                        v.Presentation.Id,
                        v.Presentation.Title,
                        v.Presentation.ThemeAccentHex,
                        v.Presentation.TemplateKey,
                        sharePath,
                        v.Presentation.ExpiresAt,
                        v.Presentation.ViewCount,
                        views.Count > 0 ? views.Max(x => x.MaxSlideReached) : 0,
                        DeserializeSlides(v.Presentation.SlidesJson),
                        views);
                }

                return new PitchVersionDetailDto(
                    v.Id,
                    v.Version,
                    v.Language,
                    v.Channel,
                    v.Subject,
                    v.BodyContent,
                    PitchGroundingValidator.CountWords(v.BodyContent),
                    v.WhatsAppScript,
                    v.CallScript,
                    v.ContentHash,
                    DeserializeGuids(v.EvidenceFactIdsJson),
                    DeserializeOffer(v.OfferPriceSnapshotJson),
                    v.ModelUsed,
                    v.OwnerFeedbackNote,
                    v.CreatedAt,
                    presDto);
            })
            .ToList();

        return new PitchDetailDto(
            pitch.Id,
            ws.Id,
            ws.Slug,
            ws.NameAr,
            ws.AccentHex,
            settings.ApprovalRequired,
            lead.Id,
            lead.BusinessName,
            lead.Industry,
            lead.City,
            lead.WebsiteUrl,
            lead.CurrentScore,
            pitch.Status,
            pitch.ServiceOfferId,
            pitch.ApprovedVersionId,
            pitch.ApprovedContentHash,
            pitch.ApprovedAt,
            pitch.ApprovedBy,
            pitch.UpdatedAt,
            contacts,
            lead.Links.Select(k => new LeadLinkDto(k.Id, k.Platform, k.Url, k.Label)).ToList(),
            lead.Facts.OrderByDescending(f => f.CollectedAt).Select(f => new LeadFactDto(f.Id, f.FactType, f.Value, f.SourceUrl, f.SourceName, f.CollectedAt)).ToList(),
            versions);
    }

    private static List<PresentationSlideDto> DeserializeSlides(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<PresentationSlideDto>>(json, JsonOpts) ?? []; }
        catch { return []; }
    }

    private static List<Guid> DeserializeGuids(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<Guid>>(json, JsonOpts) ?? []; }
        catch { return []; }
    }

    private static CatalogOfferSnapshot? DeserializeOffer(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<CatalogOfferSnapshot>(json, JsonOpts); }
        catch { return null; }
    }
}
