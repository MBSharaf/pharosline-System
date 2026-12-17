using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Domain.Common;
using Pharos.Domain.Crm;

namespace Pharos.Application.Crm;

public sealed record LeadContactDto(
    Guid Id,
    string Kind,
    string Channel,
    string Value,
    string? PersonName,
    bool IsSuppressed,
    string ActivePermissionBasis,
    string? PermissionEvidence,
    DateTimeOffset? PermissionGrantedAt);

public sealed record LeadLinkDto(Guid Id, string Platform, string Url, string Label);
public sealed record LeadFactDto(Guid Id, string FactType, string Value, string SourceUrl, string SourceName, DateTimeOffset CollectedAt);

public sealed record LeadListItemDto(
    Guid Id,
    Guid WorkspaceId,
    string BusinessName,
    string Industry,
    string City,
    string? WebsiteUrl,
    string? WebsiteDomain,
    string SourceType,
    string PreferredChannel,
    string Stage,
    int? CurrentScore,
    string? PrimaryEmail,
    string? PrimaryPhone,
    string? PrimaryWhatsApp,
    string ActivePermissionBasis,
    bool HasSuppressedContact,
    string? NextAction,
    DateTimeOffset? NextActionAt,
    int LinksCount,
    DateTimeOffset CreatedAt,
    IReadOnlyList<LeadLinkDto>? Links = null);

public sealed record LeadDetailDto(
    LeadListItemDto Summary,
    string? Notes,
    string DedupeKey,
    IReadOnlyList<LeadContactDto> Contacts,
    IReadOnlyList<LeadLinkDto> Links,
    IReadOnlyList<LeadFactDto> Facts,
    IReadOnlyList<DealSummaryDto> Deals);

public sealed record CreateManualLeadRequest(
    string BusinessName,
    string Industry,
    string City,
    string? WebsiteUrl,
    string? Email,
    string? Phone,
    string? WhatsApp,
    string? DecisionMakerName,
    string? PreferredChannel,
    string? PermissionBasis,
    string? ConsentEvidence,
    string? FacebookUrl,
    string? InstagramUrl,
    string? LinkedInUrl,
    string? Notes,
    string? NextAction,
    DateTimeOffset? NextActionAt);

public sealed record PublicWebFormLeadRequest(
    string BusinessName,
    string? Industry,
    string? City,
    string? WebsiteUrl,
    string? Email,
    string? Phone,
    string? Message,
    bool ExplicitMarketingConsent,
    string ConsentText,
    string? Honeypot);

public sealed record CsvPreviewRowDto(
    int RowNumber,
    string BusinessName,
    string Industry,
    string City,
    string? NormalizedPhone,
    string? Email,
    string? WebsiteDomain,
    string DedupeKey,
    string Status, // Valid | DuplicateInCsv | DuplicateInDb | Suppressed | Invalid
    string? Issue);

public sealed record CsvPreviewResultDto(
    int TotalRows,
    int ValidCount,
    int DuplicateCount,
    int SuppressedCount,
    int InvalidCount,
    IReadOnlyList<CsvPreviewRowDto> Rows);

public sealed record CsvImportRequest(
    string CsvText,
    string? DefaultPermissionBasis,
    string? ConsentEvidence);

public sealed record CsvCommitResultDto(
    int ImportedCount,
    int SkippedDuplicates,
    int SkippedSuppressed,
    int SkippedInvalid);

public sealed record AddContactRequest(
    string Kind,
    string Channel,
    string Value,
    string? PersonName,
    string PermissionBasis,
    string? EvidenceText);

public sealed record AddLinkRequest(string Platform, string Url, string? Label);
public sealed record UpdateLeadStageRequest(string Stage);
public sealed record SuppressionDto(Guid Id, string Channel, string NormalizedHash, string Reason, Guid? SourceWorkspaceId, DateTimeOffset CreatedAt);
public sealed record AddSuppressionRequest(string Channel, string Value, string Reason, Guid? SourceWorkspaceId);

public sealed class LeadService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    ILiveEventPublisher liveEvents,
    IAuditService audit,
    IClock clock)
{
    public async Task<IReadOnlyList<LeadListItemDto>> ListAsync(string? stage, string? search, CancellationToken ct)
    {
        var query = db.Leads
            .AsNoTracking()
            .Include(l => l.Contacts)
                .ThenInclude(c => c.Permissions)
            .Include(l => l.Links)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(stage) && !string.Equals(stage, "all", StringComparison.OrdinalIgnoreCase))
            query = query.Where(l => l.Stage == stage);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(l =>
                l.BusinessName.ToLower().Contains(term) ||
                l.Industry.ToLower().Contains(term) ||
                l.City.ToLower().Contains(term) ||
                (l.WebsiteDomain != null && l.WebsiteDomain.ToLower().Contains(term)));
        }

        var leads = await query.OrderByDescending(l => l.CreatedAt).Take(250).ToListAsync(ct);
        var suppressedHashes = await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToHashSetAsync(ct);

        return leads.Select(l => MapListItem(l, suppressedHashes)).ToList();
    }

    public async Task<Result<LeadDetailDto>> GetDetailAsync(Guid leadId, CancellationToken ct)
    {
        var lead = await db.Leads
            .AsNoTracking()
            .Include(l => l.Contacts)
                .ThenInclude(c => c.Permissions)
            .Include(l => l.Links)
            .Include(l => l.Facts)
            .FirstOrDefaultAsync(l => l.Id == leadId, ct);

        if (lead is null)
            return Result<LeadDetailDto>.Failure("LEAD_NOT_FOUND", "العميل المحتمل غير موجود في هذه المساحة.");

        var suppressedHashes = await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToHashSetAsync(ct);
        var deals = await db.Deals
            .AsNoTracking()
            .Where(d => d.LeadId == leadId)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(ct);

        var now = clock.UtcNow;
        var summary = MapListItem(lead, suppressedHashes);
        var contacts = lead.Contacts.Select(c =>
        {
            var activePerm = c.Permissions.Where(p => p.RevokedAt == null).OrderByDescending(p => p.GrantedAt).FirstOrDefault();
            return new LeadContactDto(
                c.Id,
                c.Kind,
                c.Channel,
                c.Value,
                c.PersonName,
                suppressedHashes.Contains(c.NormalizedHash),
                activePerm?.Basis ?? PermissionBases.None,
                activePerm?.EvidenceText,
                activePerm?.GrantedAt);
        }).ToList();

        var links = lead.Links.Select(x => new LeadLinkDto(x.Id, x.Platform, x.Url, x.Label)).ToList();
        var facts = lead.Facts.OrderByDescending(f => f.CollectedAt).Select(f => new LeadFactDto(f.Id, f.FactType, f.Value, f.SourceUrl, f.SourceName, f.CollectedAt)).ToList();
        var dealDtos = deals.Select(d => new DealSummaryDto(d.Id, d.LeadId, lead.BusinessName, d.ServiceOfferId, d.Title, d.Stage, d.Value, d.CurrencyCode, d.NextAction, d.NextActionAt, d.IsOverdue(now), d.CreatedAt)).ToList();

        return Result<LeadDetailDto>.Success(new LeadDetailDto(summary, lead.Notes, lead.DedupeKey, contacts, links, facts, dealDtos));
    }

    public async Task<Result<LeadListItemDto>> CreateManualAsync(string actor, CreateManualLeadRequest req, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<LeadListItemDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        if (string.IsNullOrWhiteSpace(req.BusinessName))
            return Result<LeadListItemDto>.Failure("BUSINESS_NAME_REQUIRED", "اسم الشركة أو النشاط مطلوب.");

        var wsId = workspaceContext.CurrentWorkspaceId.Value;
        var primaryPhone = !string.IsNullOrWhiteSpace(req.WhatsApp) ? req.WhatsApp : req.Phone;
        var dedupeKey = ContactNormalizer.BuildDedupeKey(req.WebsiteUrl, primaryPhone, req.BusinessName, req.City);

        if (await db.Leads.AnyAsync(l => l.DedupeKey == dedupeKey, ct))
            return Result<LeadListItemDto>.Failure("DUPLICATE_LEAD", "هذا العميل مسجّل بالفعل في هذه المساحة (تطابق الدومين أو الهاتف أو الاسم).");

        var now = clock.UtcNow;
        var lead = new Lead(
            wsId,
            req.BusinessName,
            req.Industry,
            req.City,
            req.WebsiteUrl,
            primaryPhone,
            "Manual",
            req.PreferredChannel ?? "WhatsAppAssisted",
            req.Notes);

        if (!string.IsNullOrWhiteSpace(req.NextAction) || req.NextActionAt.HasValue)
            lead.UpdateFollowUp(req.NextAction, req.NextActionAt, req.Notes, now);

        var basis = req.PermissionBasis ?? PermissionBases.None;
        var evidence = string.IsNullOrWhiteSpace(req.ConsentEvidence) ? "إدخال يدوي من المالك" : req.ConsentEvidence;

        AddInitialContactsAndLinks(lead, wsId, req.Email, req.Phone, req.WhatsApp, req.DecisionMakerName, basis, evidence, req.FacebookUrl, req.InstagramUrl, req.LinkedInUrl, now);

        db.Leads.Add(lead);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(wsId, actor, "Leads.CreatedManual", "Lead", lead.Id.ToString(), new { lead.BusinessName, lead.DedupeKey }, ct);

        var suppressedHashes = await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToHashSetAsync(ct);
        return Result<LeadListItemDto>.Success(MapListItem(lead, suppressedHashes));
    }

    public async Task<Result<LeadListItemDto>> IngestPublicWebFormAsync(string workspaceSlug, PublicWebFormLeadRequest req, CancellationToken ct)
    {
        // Anti-spam honeypot
        if (!string.IsNullOrWhiteSpace(req.Honeypot))
            return Result<LeadListItemDto>.Failure("SPAM_REJECTED", "تم رفض الطلب.");

        if (string.IsNullOrWhiteSpace(req.BusinessName))
            return Result<LeadListItemDto>.Failure("BUSINESS_NAME_REQUIRED", "الاسم أو النشاط مطلوب.");

        if (string.IsNullOrWhiteSpace(req.Email) && string.IsNullOrWhiteSpace(req.Phone))
            return Result<LeadListItemDto>.Failure("CONTACT_REQUIRED", "يرجى إدخال الإيميل أو رقم الهاتف.");

        if (!req.ExplicitMarketingConsent || string.IsNullOrWhiteSpace(req.ConsentText))
            return Result<LeadListItemDto>.Failure("CONSENT_REQUIRED", "الموافقة الصريحة على التواصل مطلوبة وفق قانون حماية البيانات 151/2020.");

        var ws = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Slug == workspaceSlug.Trim().ToLowerInvariant(), ct);
        if (ws is null)
            return Result<LeadListItemDto>.Failure("WORKSPACE_NOT_FOUND", "مساحة العمل غير موجودة.");

        workspaceContext.SetWorkspace(ws.Id, ws.Slug);
        var now = clock.UtcNow;
        var dedupeKey = ContactNormalizer.BuildDedupeKey(req.WebsiteUrl, req.Phone, req.BusinessName, req.City);

        var existing = await db.Leads
            .Include(l => l.Contacts)
                .ThenInclude(c => c.Permissions)
            .Include(l => l.Links)
            .FirstOrDefaultAsync(l => l.DedupeKey == dedupeKey, ct);

        if (existing is not null)
        {
            existing.UpdateFollowUp("متابعة طلب جديد من فورم الموقع", now.AddHours(2), req.Message ?? existing.Notes, now);
            await db.SaveChangesAsync(ct);
            var supp = await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToHashSetAsync(ct);
            return Result<LeadListItemDto>.Success(MapListItem(existing, supp));
        }

        var lead = new Lead(
            ws.Id,
            req.BusinessName,
            req.Industry ?? "Inbound WebForm",
            req.City ?? "مصر",
            req.WebsiteUrl,
            req.Phone,
            "WebForm",
            !string.IsNullOrWhiteSpace(req.Phone) ? "WhatsAppAssisted" : "Email",
            req.Message);
        lead.UpdateFollowUp("رد سريع على Inbound WebForm (< ساعتين)", now.AddHours(2), req.Message, now);

        AddInitialContactsAndLinks(
            lead,
            ws.Id,
            req.Email,
            req.Phone,
            req.Phone,
            null,
            PermissionBases.ExplicitConsent,
            $"WebForm Consent ({now:yyyy-MM-dd HH:mm} UTC): {req.ConsentText}",
            null,
            null,
            null,
            now);

        db.Leads.Add(lead);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(ws.Id, "public:webform", "Leads.InboundWebForm", "Lead", lead.Id.ToString(), new { lead.BusinessName, Basis = PermissionBases.ExplicitConsent }, ct);
        await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert("info", "InboundLead", $"عميل Inbound جديد من فورم الموقع: {lead.BusinessName}", ws.Id, now), ct);

        var suppressedHashes = await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToHashSetAsync(ct);
        return Result<LeadListItemDto>.Success(MapListItem(lead, suppressedHashes));
    }

    public async Task<CsvPreviewResultDto> PreviewCsvAsync(string csvText, CancellationToken ct)
    {
        var parsed = CsvLeadParser.Parse(csvText);
        var existingKeys = await db.Leads.AsNoTracking().Select(l => l.DedupeKey).ToHashSetAsync(ct);
        var suppressedHashes = await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToHashSetAsync(ct);

        var seenInBatch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var previewRows = new List<CsvPreviewRowDto>(parsed.Count);

        foreach (var row in parsed)
        {
            if (string.IsNullOrWhiteSpace(row.BusinessName))
            {
                previewRows.Add(new CsvPreviewRowDto(row.RowNumber, "", row.Industry, row.City, null, row.Email, null, "", "Invalid", "اسم الشركة مفقود"));
                continue;
            }

            var rawPhone = !string.IsNullOrWhiteSpace(row.WhatsApp) ? row.WhatsApp : row.Phone;
            var normPhone = string.IsNullOrWhiteSpace(rawPhone) ? null : ContactNormalizer.NormalizePhone(rawPhone);
            var normDomain = ContactNormalizer.NormalizeDomain(row.WebsiteUrl);
            var dedupeKey = ContactNormalizer.BuildDedupeKey(row.WebsiteUrl, normPhone, row.BusinessName, row.City);

            var isSuppressed =
                (!string.IsNullOrWhiteSpace(row.Email) && suppressedHashes.Contains(ContactNormalizer.ComputeHash("Email", row.Email))) ||
                (!string.IsNullOrWhiteSpace(normPhone) && (suppressedHashes.Contains(ContactNormalizer.ComputeHash("Phone", normPhone)) || suppressedHashes.Contains(ContactNormalizer.ComputeHash("WhatsApp", normPhone))));

            string status;
            string? issue = null;

            if (isSuppressed)
            {
                status = "Suppressed";
                issue = "مدرج في قائمة المنع العالمية";
            }
            else if (existingKeys.Contains(dedupeKey))
            {
                status = "DuplicateInDb";
                issue = "موجود مسبقاً في قاعدة البيانات";
            }
            else if (!seenInBatch.Add(dedupeKey))
            {
                status = "DuplicateInCsv";
                issue = "مكرر داخل نفس ملف الـ CSV";
            }
            else
            {
                status = "Valid";
            }

            previewRows.Add(new CsvPreviewRowDto(row.RowNumber, row.BusinessName, row.Industry, row.City, normPhone, row.Email, normDomain, dedupeKey, status, issue));
        }

        return new CsvPreviewResultDto(
            previewRows.Count,
            previewRows.Count(r => r.Status == "Valid"),
            previewRows.Count(r => r.Status is "DuplicateInCsv" or "DuplicateInDb"),
            previewRows.Count(r => r.Status == "Suppressed"),
            previewRows.Count(r => r.Status == "Invalid"),
            previewRows);
    }

    public async Task<Result<CsvCommitResultDto>> CommitCsvAsync(string actor, CsvImportRequest req, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue)
            return Result<CsvCommitResultDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var wsId = workspaceContext.CurrentWorkspaceId.Value;
        var parsed = CsvLeadParser.Parse(req.CsvText);
        var existingKeys = await db.Leads.AsNoTracking().Select(l => l.DedupeKey).ToHashSetAsync(ct);
        var suppressedHashes = await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToHashSetAsync(ct);

        var seenInBatch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var now = clock.UtcNow;
        var basis = req.DefaultPermissionBasis ?? PermissionBases.None;
        var evidence = string.IsNullOrWhiteSpace(req.ConsentEvidence) ? "استيراد CSV بواسطة المالك" : req.ConsentEvidence;

        int imported = 0, skippedDup = 0, skippedSupp = 0, skippedInvalid = 0;

        foreach (var row in parsed)
        {
            if (string.IsNullOrWhiteSpace(row.BusinessName))
            {
                skippedInvalid++;
                continue;
            }

            var rawPhone = !string.IsNullOrWhiteSpace(row.WhatsApp) ? row.WhatsApp : row.Phone;
            var normPhone = string.IsNullOrWhiteSpace(rawPhone) ? null : ContactNormalizer.NormalizePhone(rawPhone);
            var dedupeKey = ContactNormalizer.BuildDedupeKey(row.WebsiteUrl, normPhone, row.BusinessName, row.City);

            var isSuppressed =
                (!string.IsNullOrWhiteSpace(row.Email) && suppressedHashes.Contains(ContactNormalizer.ComputeHash("Email", row.Email))) ||
                (!string.IsNullOrWhiteSpace(normPhone) && (suppressedHashes.Contains(ContactNormalizer.ComputeHash("Phone", normPhone)) || suppressedHashes.Contains(ContactNormalizer.ComputeHash("WhatsApp", normPhone))));

            if (isSuppressed)
            {
                skippedSupp++;
                continue;
            }

            if (existingKeys.Contains(dedupeKey) || !seenInBatch.Add(dedupeKey))
            {
                skippedDup++;
                continue;
            }

            var preferred = !string.IsNullOrWhiteSpace(normPhone) ? "WhatsAppAssisted" : "Email";
            var lead = new Lead(wsId, row.BusinessName, row.Industry, row.City, row.WebsiteUrl, normPhone, "CsvImport", preferred, row.Notes);
            AddInitialContactsAndLinks(lead, wsId, row.Email, row.Phone, row.WhatsApp ?? row.Phone, null, basis, evidence, row.FacebookUrl, row.InstagramUrl, row.LinkedInUrl, now);

            db.Leads.Add(lead);
            imported++;
        }

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(wsId, actor, "Leads.CsvImported", "LeadBatch", null, new { imported, skippedDup, skippedSupp, skippedInvalid }, ct);

        return Result<CsvCommitResultDto>.Success(new CsvCommitResultDto(imported, skippedDup, skippedSupp, skippedInvalid));
    }

    public async Task<Result> UpdateStageAsync(string actor, Guid leadId, string stage, CancellationToken ct)
    {
        var lead = await db.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null)
            return Result.Failure("LEAD_NOT_FOUND", "العميل غير موجود في هذه المساحة.");

        var res = lead.UpdateStage(stage, clock.UtcNow);
        if (!res.IsSuccess) return res;

        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(lead.WorkspaceId, actor, "Leads.StageChanged", "Lead", lead.Id.ToString(), new { stage }, ct);
        return Result.Success();
    }

    public async Task<Result<LeadContactDto>> AddContactAsync(string actor, Guid leadId, AddContactRequest req, CancellationToken ct)
    {
        var lead = await db.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null)
            return Result<LeadContactDto>.Failure("LEAD_NOT_FOUND", "العميل غير موجود.");

        if (string.IsNullOrWhiteSpace(req.Value))
            return Result<LeadContactDto>.Failure("CONTACT_VALUE_REQUIRED", "قيمة وسيلة التواصل مطلوبة.");

        var now = clock.UtcNow;
        var contact = new LeadContact(lead.WorkspaceId, lead.Id, req.Kind, req.Channel, req.Value, req.PersonName);
        var perm = new ContactPermission(lead.WorkspaceId, contact.Id, req.PermissionBasis, req.EvidenceText ?? "إضافة يدوية", null, now);

        db.LeadContacts.Add(contact);
        db.ContactPermissions.Add(perm);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(lead.WorkspaceId, actor, "Leads.ContactAdded", "LeadContact", contact.Id.ToString(), new { contact.Channel, contact.Kind, perm.Basis }, ct);
        var suppressed = await db.Suppressions.AsNoTracking().AnyAsync(s => s.NormalizedHash == contact.NormalizedHash, ct);

        return Result<LeadContactDto>.Success(new LeadContactDto(contact.Id, contact.Kind, contact.Channel, contact.Value, contact.PersonName, suppressed, perm.Basis, perm.EvidenceText, perm.GrantedAt));
    }

    public async Task<Result<LeadLinkDto>> AddLinkAsync(string actor, Guid leadId, AddLinkRequest req, CancellationToken ct)
    {
        var lead = await db.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null)
            return Result<LeadLinkDto>.Failure("LEAD_NOT_FOUND", "العميل غير موجود.");

        if (!Uri.TryCreate(req.Url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return Result<LeadLinkDto>.Failure("INVALID_URL", "يرجى إدخال رابط HTTP/HTTPS صحيح.");

        var link = new LeadLink(lead.WorkspaceId, lead.Id, req.Platform, req.Url, req.Label);
        db.LeadLinks.Add(link);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(lead.WorkspaceId, actor, "Leads.LinkAdded", "LeadLink", link.Id.ToString(), new { link.Platform }, ct);

        return Result<LeadLinkDto>.Success(new LeadLinkDto(link.Id, link.Platform, link.Url, link.Label));
    }

    public async Task<IReadOnlyList<SuppressionDto>> ListSuppressionsAsync(CancellationToken ct) =>
        await db.Suppressions
            .AsNoTracking()
            .OrderByDescending(s => s.CreatedAt)
            .Take(200)
            .Select(s => new SuppressionDto(s.Id, s.Channel, s.NormalizedHash, s.Reason, s.SourceWorkspaceId, s.CreatedAt))
            .ToListAsync(ct);

    public async Task<Result<SuppressionDto>> AddSuppressionAsync(string actor, AddSuppressionRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Channel) || string.IsNullOrWhiteSpace(req.Value))
            return Result<SuppressionDto>.Failure("INVALID_SUPPRESSION", "القناة والقيمة مطلوبتان للإضافة لقائمة المنع.");

        var hash = ContactNormalizer.ComputeHash(req.Channel, req.Value);
        var existing = await db.Suppressions.FirstOrDefaultAsync(s => s.Channel == req.Channel && s.NormalizedHash == hash, ct);
        if (existing is not null)
            return Result<SuppressionDto>.Success(new SuppressionDto(existing.Id, existing.Channel, existing.NormalizedHash, existing.Reason, existing.SourceWorkspaceId, existing.CreatedAt));

        var entry = new Suppression(req.Channel, req.Value, req.Reason, req.SourceWorkspaceId ?? workspaceContext.CurrentWorkspaceId);
        db.Suppressions.Add(entry);
        await db.SaveChangesAsync(ct);

        // Log ONLY the hash — never plaintext PII
        await audit.RecordAsync(entry.SourceWorkspaceId, actor, "Compliance.GlobalSuppressionAdded", "Suppression", entry.Id.ToString(), new { entry.Channel, HashPrefix = entry.NormalizedHash[..12], entry.Reason }, ct);
        return Result<SuppressionDto>.Success(new SuppressionDto(entry.Id, entry.Channel, entry.NormalizedHash, entry.Reason, entry.SourceWorkspaceId, entry.CreatedAt));
    }

    private static void AddInitialContactsAndLinks(
        Lead lead,
        Guid wsId,
        string? email,
        string? phone,
        string? whatsapp,
        string? decisionMakerName,
        string basis,
        string evidence,
        string? facebookUrl,
        string? instagramUrl,
        string? linkedInUrl,
        DateTimeOffset now)
    {
        if (!string.IsNullOrWhiteSpace(email))
        {
            var isPerson = !string.IsNullOrWhiteSpace(decisionMakerName);
            var c = new LeadContact(wsId, lead.Id, isPerson ? "Person" : "Company", "Email", email, decisionMakerName);
            c.Permissions.Add(new ContactPermission(wsId, c.Id, basis, evidence, null, now));
            lead.Contacts.Add(c);
        }

        if (!string.IsNullOrWhiteSpace(phone))
        {
            var isPerson = !string.IsNullOrWhiteSpace(decisionMakerName);
            var c = new LeadContact(wsId, lead.Id, isPerson ? "Person" : "Company", "Phone", phone, decisionMakerName);
            c.Permissions.Add(new ContactPermission(wsId, c.Id, basis, evidence, null, now));
            lead.Contacts.Add(c);
        }

        if (!string.IsNullOrWhiteSpace(whatsapp))
        {
            var c = new LeadContact(wsId, lead.Id, "Company", "WhatsApp", whatsapp, null);
            c.Permissions.Add(new ContactPermission(wsId, c.Id, basis, evidence, null, now));
            lead.Contacts.Add(c);
        }

        if (!string.IsNullOrWhiteSpace(lead.WebsiteUrl))
            lead.Links.Add(new LeadLink(wsId, lead.Id, "Website", lead.WebsiteUrl, "الموقع الإلكتروني"));
        if (!string.IsNullOrWhiteSpace(facebookUrl))
            lead.Links.Add(new LeadLink(wsId, lead.Id, "Facebook", facebookUrl, "صفحة فيسبوك"));
        if (!string.IsNullOrWhiteSpace(instagramUrl))
            lead.Links.Add(new LeadLink(wsId, lead.Id, "Instagram", instagramUrl, "حساب إنستجرام"));
        if (!string.IsNullOrWhiteSpace(linkedInUrl))
            lead.Links.Add(new LeadLink(wsId, lead.Id, "LinkedIn", linkedInUrl, "صفحة لينكدإن"));
    }

    private static LeadListItemDto MapListItem(Lead l, HashSet<string> suppressedHashes)
    {
        var email = l.Contacts.FirstOrDefault(c => c.Channel.Equals("Email", StringComparison.OrdinalIgnoreCase))?.Value;
        var wa = l.Contacts.FirstOrDefault(c => c.Channel.Equals("WhatsApp", StringComparison.OrdinalIgnoreCase))?.Value;
        var phone = l.Contacts.FirstOrDefault(c => c.Channel.Equals("Phone", StringComparison.OrdinalIgnoreCase))?.Value ?? wa;
        wa ??= phone;
        var basis = l.Contacts
            .SelectMany(c => c.Permissions)
            .Where(p => p.RevokedAt == null)
            .OrderByDescending(p => p.GrantedAt)
            .Select(p => p.Basis)
            .FirstOrDefault() ?? PermissionBases.None;
        var hasSuppressed = l.Contacts.Any(c => suppressedHashes.Contains(c.NormalizedHash));
        var links = l.Links.Select(k => new LeadLinkDto(k.Id, k.Platform, k.Url, k.Label)).ToList();

        return new LeadListItemDto(
            l.Id, l.WorkspaceId, l.BusinessName, l.Industry, l.City, l.WebsiteUrl, l.WebsiteDomain,
            l.SourceType, l.PreferredChannel, l.Stage, l.CurrentScore, email, phone, wa,
            basis, hasSuppressed, l.NextAction, l.NextActionAt, links.Count, l.CreatedAt, links);
    }
}
