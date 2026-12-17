using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Outreach;
using Pharos.Domain.Common;
using Pharos.Domain.Content;
using Pharos.Domain.Crm;
using Pharos.Domain.Marketing;

namespace Pharos.Application.Marketing;

public sealed class MarketingService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    IMarketingAiStrategist aiStrategist,
    IAuditService audit,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    // === Marketing Skills Registry ===

    public async Task<IReadOnlyList<MarketingSkillDto>> ListSkillsAsync(CancellationToken ct)
    {
        var list = await db.MarketingSkills.AsNoTracking().OrderBy(s => s.Category).ThenBy(s => s.Name).ToListAsync(ct);
        return list.Select(MapSkill).ToList();
    }

    public async Task<Result<MarketingSkillDto>> CreateSkillAsync(string actor, CreateMarketingSkillRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || string.IsNullOrWhiteSpace(req.InstructionsMarkdown))
            return Result<MarketingSkillDto>.Failure("SKILL_INVALID", "اسم المهارة وتعليماتها (Markdown) مطلوبان.");

        var now = clock.UtcNow;
        var candidate = new MarketingSkill(req.Slug, req.Name, req.Category, req.Version, req.SourceRef, req.License, req.InstructionsMarkdown, now);
        var exists = await db.MarketingSkills.AsNoTracking().AnyAsync(s => s.Slug == candidate.Slug, ct);
        if (exists)
            return Result<MarketingSkillDto>.Failure("SKILL_DUPLICATE", $"توجد مهارة مسجلة بنفس المعرف ({candidate.Slug}).");

        db.MarketingSkills.Add(candidate);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, actor, "Marketing.SkillCreated", "MarketingSkill", candidate.Id.ToString(), new { candidate.Slug, candidate.Version }, ct);
        return Result<MarketingSkillDto>.Success(MapSkill(candidate));
    }

    public async Task<Result<MarketingSkillDto>> ToggleSkillAsync(string actor, Guid id, bool isActive, CancellationToken ct)
    {
        var sk = await db.MarketingSkills.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (sk is null) return Result<MarketingSkillDto>.Failure("SKILL_NOT_FOUND", "المهارة غير موجودة.");

        sk.SetActive(isActive, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, actor, "Marketing.SkillToggled", "MarketingSkill", sk.Id.ToString(), new { sk.Slug, isActive }, ct);
        return Result<MarketingSkillDto>.Success(MapSkill(sk));
    }

    public async Task<Result> DeleteSkillAsync(string actor, Guid id, CancellationToken ct)
    {
        var sk = await db.MarketingSkills.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (sk is null) return Result.Failure("SKILL_NOT_FOUND", "المهارة غير موجودة.");

        db.MarketingSkills.Remove(sk);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, actor, "Marketing.SkillDeleted", "MarketingSkill", id.ToString(), new { sk.Slug }, ct);
        return Result.Success();
    }

    // === Egypt Seasonal Calendar ===

    public async Task<IReadOnlyList<SeasonalEventDto>> ListSeasonalEventsAsync(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(CairoTime.ToCairo(clock.UtcNow).DateTime);
        var list = await db.SeasonalEvents.AsNoTracking().OrderBy(s => s.StartsOn).ToListAsync(ct);
        return list.Select(s => MapSeason(s, today)).ToList();
    }

    public async Task<Result<SeasonalEventDto>> CreateSeasonalEventAsync(string actor, UpsertSeasonalEventRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.NameAr))
            return Result<SeasonalEventDto>.Failure("SEASON_NAME_REQUIRED", "اسم الموسم بالعربية مطلوب.");

        var slug = string.IsNullOrWhiteSpace(req.Slug)
            ? $"season-{req.StartsOn:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..4]}"
            : req.Slug.Trim().ToLowerInvariant();

        if (await db.SeasonalEvents.AsNoTracking().AnyAsync(s => s.Slug == slug, ct))
            return Result<SeasonalEventDto>.Failure("SEASON_DUPLICATE", "يوجد موسم بنفس المعرف.");

        var now = clock.UtcNow;
        var ev = new SeasonalEvent(slug, req.NameAr, req.NameEn, req.Category, req.StartsOn, req.EndsOn, req.IsDateEstimated, req.AlertDaysBefore, req.NotesAr ?? "", now);
        db.SeasonalEvents.Add(ev);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, actor, "Marketing.SeasonCreated", "SeasonalEvent", ev.Id.ToString(), new { ev.Slug, ev.StartsOn }, ct);

        var today = DateOnly.FromDateTime(CairoTime.ToCairo(now).DateTime);
        return Result<SeasonalEventDto>.Success(MapSeason(ev, today));
    }

    public async Task<Result<SeasonalEventDto>> UpdateSeasonalEventAsync(string actor, Guid id, UpsertSeasonalEventRequest req, CancellationToken ct)
    {
        var ev = await db.SeasonalEvents.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (ev is null) return Result<SeasonalEventDto>.Failure("SEASON_NOT_FOUND", "الموسم غير موجود.");

        var now = clock.UtcNow;
        ev.UpdateDates(req.NameAr, req.StartsOn, req.EndsOn, req.IsDateEstimated, req.AlertDaysBefore, req.NotesAr ?? "", now);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(null, actor, "Marketing.SeasonUpdated", "SeasonalEvent", ev.Id.ToString(), new { ev.Slug, ev.StartsOn, ev.EndsOn }, ct);

        var today = DateOnly.FromDateTime(CairoTime.ToCairo(now).DateTime);
        return Result<SeasonalEventDto>.Success(MapSeason(ev, today));
    }

    // === Workspace-Isolated Marketing Agent & Plans ===

    public async Task<Result<IReadOnlyList<MarketingPlanDto>>> ListWorkspacePlansAsync(CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        var wsSlug = workspaceContext.CurrentWorkspaceSlug;
        if (!wsId.HasValue || string.IsNullOrWhiteSpace(wsSlug))
            return Result<IReadOnlyList<MarketingPlanDto>>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var seasonsMap = await db.SeasonalEvents.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.NameAr, ct);
        var plans = await db.MarketingPlans.AsNoTracking()
            .Where(p => p.WorkspaceId == wsId.Value && p.Status != MarketingPlanStatuses.Archived)
            .OrderByDescending(p => p.CreatedAt)
            .Take(50)
            .ToListAsync(ct);

        return Result<IReadOnlyList<MarketingPlanDto>>.Success(plans.Select(p => MapPlan(p, wsSlug, seasonsMap)).ToList());
    }

    public async Task<Result<MarketingPlanDto>> GenerateWorkspacePlanAsync(
        string actor,
        GenerateMarketingPlanRequest req,
        CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        var wsSlug = workspaceContext.CurrentWorkspaceSlug;
        if (!wsId.HasValue || string.IsNullOrWhiteSpace(wsSlug))
            return Result<MarketingPlanDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == wsId.Value, ct);
        var brand = await db.BrandProfiles.AsNoTracking().FirstAsync(b => b.WorkspaceId == wsId.Value, ct);
        var services = await db.ServiceOffers.AsNoTracking().Where(s => s.WorkspaceId == wsId.Value && s.IsActive).ToListAsync(ct);

        // Gather strict workspace-scoped SQL aggregates (NO cross-workspace reads!)
        var totalLeads = await db.Leads.AsNoTracking().CountAsync(l => l.WorkspaceId == wsId.Value, ct);
        var qualifiedLeads = await db.Leads.AsNoTracking().CountAsync(l => l.WorkspaceId == wsId.Value && l.CurrentScore != null && l.CurrentScore > 50, ct);
        var openDeals = await db.Deals.AsNoTracking().CountAsync(d => d.WorkspaceId == wsId.Value && d.Stage != DealStages.ClosedWon && d.Stage != DealStages.ClosedLost, ct);
        var wonOutcomes = await db.DealOutcomes.AsNoTracking().Where(o => o.WorkspaceId == wsId.Value && o.Result == "Won").Select(o => o.FinalValue).ToListAsync(ct);
        var publishedContent = await db.ContentItems.AsNoTracking().CountAsync(c => c.WorkspaceId == wsId.Value && c.Status == ContentItemStatuses.Published, ct);

        var stats = new WorkspaceMarketingStatsSnapshot(
            TotalLeadsCount: totalLeads,
            QualifiedLeadsCount: qualifiedLeads,
            OpenDealsCount: openDeals,
            ClosedWonDealsCount: wonOutcomes.Count,
            ClosedWonValueEgp: wonOutcomes.Sum(),
            PublishedContentCount: publishedContent,
            ActiveServicesCount: services.Count,
            ServicesCatalogSummary: string.Join(" | ", services.Select(s => $"{s.NameAr}: {s.PriceAmount:N0} {s.CurrencyCode}")));

        SeasonalEvent? season = null;
        if (req.SeasonalEventId.HasValue)
        {
            season = await db.SeasonalEvents.AsNoTracking().FirstOrDefaultAsync(s => s.Id == req.SeasonalEventId.Value, ct);
        }
        else if (MarketingPlanTypes.Normalize(req.PlanType) == MarketingPlanTypes.Seasonal)
        {
            var today = DateOnly.FromDateTime(CairoTime.ToCairo(clock.UtcNow).DateTime);
            season = await db.SeasonalEvents.AsNoTracking().Where(s => s.EndsOn >= today).OrderBy(s => s.StartsOn).FirstOrDefaultAsync(ct);
        }

        // Resolve requested Marketing Skills (or all active relevant skills)
        var allActiveSkills = await db.MarketingSkills.AsNoTracking().Where(s => s.IsActive).ToListAsync(ct);
        var chosenSkills = req.SkillIds is { Count: > 0 }
            ? allActiveSkills.Where(s => req.SkillIds.Contains(s.Id)).ToList()
            : allActiveSkills.Where(s =>
                s.Category.Equals(MarketingPlanTypes.Normalize(req.PlanType), StringComparison.OrdinalIgnoreCase) ||
                s.Category is "Positioning" or "Creatives").ToList();

        if (chosenSkills.Count == 0 && allActiveSkills.Count > 0)
            chosenSkills = allActiveSkills.Take(2).ToList();

        var planType = MarketingPlanTypes.Normalize(req.PlanType);
        var objective = string.IsNullOrWhiteSpace(req.TargetObjective)
            ? $"زيادة العملاء المحتملين وإغلاق صفقات جديدة لمشروع {ws.NameAr}"
            : req.TargetObjective.Trim();

        var aiOut = await aiStrategist.GeneratePlanAsync(new MarketingAiPlanInput(
            ws.Slug, ws.NameAr, brand.DisplayName, brand.TaglineAr, brand.WhoWeAreAr, brand.WhatWeDoAr, brand.ToneAr,
            stats, planType, objective, Math.Max(0m, req.BudgetEgp),
            season?.NameAr, season?.StartsOn, season?.EndsOn, season?.NotesAr,
            chosenSkills.Select(s => (s.Slug, s.Name, s.InstructionsMarkdown)).ToList()), ct);

        // Enforce deterministic Metric Provenance Guarantee: ALWAYS include verified `YourData` metrics + normalize every AI metric tag!
        var verifiedMetrics = new List<MarketingMetricItem>
        {
            new("إجمالي الـ Leads المسجّلة بالمشروع", $"{stats.TotalLeadsCount} عميل ({stats.QualifiedLeadsCount} مؤهل >50%)", MetricProvenanceTags.YourData, "محسوب مباشرة من جدول Leads لهذه المساحة"),
            new("الصفقات المغلقة (Closed Won)", $"{stats.ClosedWonDealsCount} صفقة ({stats.ClosedWonValueEgp:N0} EGP)", MetricProvenanceTags.YourData, "محسوب مباشرة من DealOutcomes لهذه المساحة"),
            new("الخدمات النشطة والمحتوى المنشور", $"{stats.ActiveServicesCount} باقة · {stats.PublishedContentCount} منشور", MetricProvenanceTags.YourData, "محسوب مباشرة من ServiceOffers وContentItems"),
        };

        foreach (var m in aiOut.Content.Metrics)
        {
            var normProv = MetricProvenanceTags.Normalize(m.Provenance);
            // Never allow LLM to falsely label a guessed external/target figure as `YourData` if it wasn't our SQL metric
            if (normProv == MetricProvenanceTags.YourData &&
                !m.LabelAr.Contains("Leads", StringComparison.OrdinalIgnoreCase) &&
                !m.LabelAr.Contains("صفق", StringComparison.OrdinalIgnoreCase))
            {
                normProv = MetricProvenanceTags.Assumption;
            }
            verifiedMetrics.Add(m with { Provenance = normProv });
        }

        var normalizedChannels = aiOut.Content.ChannelsAndBudget
            .Select(c => c with { Provenance = MetricProvenanceTags.Normalize(c.Provenance) })
            .ToList();

        var finalContent = aiOut.Content with
        {
            Metrics = verifiedMetrics,
            ChannelsAndBudget = normalizedChannels
        };

        var skillRefs = chosenSkills.Select(s => new MarketingSkillRefDto(s.Id, s.Slug, s.Name, s.Version)).ToList();
        var now = clock.UtcNow;

        var plan = new MarketingPlan(
            wsId.Value,
            chosenSkills.FirstOrDefault()?.Id,
            season?.Id,
            planType,
            aiOut.Title,
            objective,
            req.BudgetEgp,
            JsonSerializer.Serialize(finalContent, JsonOpts),
            JsonSerializer.Serialize(skillRefs, JsonOpts),
            aiOut.ModelUsed,
            now);

        db.MarketingPlans.Add(plan);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(wsId.Value, actor, "Marketing.PlanGenerated", "MarketingPlan", plan.Id.ToString(),
            new { plan.PlanType, plan.Title, plan.BudgetEgp, skillsCount = skillRefs.Count, season = season?.Slug }, ct);

        var seasonsMap = season is null ? new Dictionary<Guid, string>() : new Dictionary<Guid, string> { [season.Id] = season.NameAr };
        return Result<MarketingPlanDto>.Success(MapPlan(plan, wsSlug, seasonsMap));
    }

    public async Task<Result<MarketingPlanDto>> ApprovePlanAsync(string actor, Guid planId, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        var wsSlug = workspaceContext.CurrentWorkspaceSlug;
        if (!wsId.HasValue || string.IsNullOrWhiteSpace(wsSlug))
            return Result<MarketingPlanDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var plan = await db.MarketingPlans.FirstOrDefaultAsync(p => p.Id == planId && p.WorkspaceId == wsId.Value, ct);
        if (plan is null) return Result<MarketingPlanDto>.Failure("PLAN_NOT_FOUND", "الخطة غير موجودة.");

        plan.Approve(actor, clock.UtcNow);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(wsId.Value, actor, "Marketing.PlanApproved", "MarketingPlan", plan.Id.ToString(), new { plan.Title }, ct);

        var seasonsMap = await db.SeasonalEvents.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.NameAr, ct);
        return Result<MarketingPlanDto>.Success(MapPlan(plan, wsSlug, seasonsMap));
    }

    public async Task<Result> ArchivePlanAsync(string actor, Guid planId, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue) return Result.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var plan = await db.MarketingPlans.FirstOrDefaultAsync(p => p.Id == planId && p.WorkspaceId == wsId.Value, ct);
        if (plan is null) return Result.Failure("PLAN_NOT_FOUND", "الخطة غير موجودة.");

        plan.Archive(clock.UtcNow);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // === Workspace-Isolated Campaigns ===

    public async Task<Result<IReadOnlyList<CampaignDto>>> ListWorkspaceCampaignsAsync(CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue)
            return Result<IReadOnlyList<CampaignDto>>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == wsId.Value, ct);
        var seasonsMap = await db.SeasonalEvents.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.NameAr, ct);
        var list = await db.Campaigns.AsNoTracking()
            .Where(c => c.WorkspaceId == wsId.Value)
            .OrderBy(c => c.StartsOn)
            .ToListAsync(ct);

        return Result<IReadOnlyList<CampaignDto>>.Success(list.Select(c => MapCampaign(c, ws.Slug, ws.NameAr, ws.AccentHex, seasonsMap)).ToList());
    }

    public async Task<Result<CampaignDto>> CreateCampaignAsync(string actor, CreateCampaignRequest req, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue) return Result<CampaignDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");
        if (string.IsNullOrWhiteSpace(req.Name)) return Result<CampaignDto>.Failure("CAMPAIGN_NAME_REQUIRED", "اسم الحملة مطلوب.");

        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == wsId.Value, ct);
        if (req.MarketingPlanId.HasValue)
        {
            var planOwned = await db.MarketingPlans.AsNoTracking().AnyAsync(p => p.Id == req.MarketingPlanId.Value && p.WorkspaceId == wsId.Value, ct);
            if (!planOwned)
                return Result<CampaignDto>.Failure("CROSS_WORKSPACE_PLAN", "لا يمكن ربط حملة بخطة تخص مساحة عمل أخرى.");
        }

        var anglesJson = JsonSerializer.Serialize(req.CreativeAngles ?? [], JsonOpts);
        var camp = new Campaign(
            wsId.Value,
            req.MarketingPlanId,
            req.SeasonalEventId,
            req.Name,
            req.Channel,
            string.IsNullOrWhiteSpace(req.Objective) ? req.Name : req.Objective,
            req.StartsOn,
            req.EndsOn,
            req.BudgetEgp,
            anglesJson,
            req.OfferDiscountAr ?? "",
            clock.UtcNow);

        db.Campaigns.Add(camp);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(wsId.Value, actor, "Marketing.CampaignCreated", "Campaign", camp.Id.ToString(),
            new { camp.Name, camp.StartsOn, camp.EndsOn, camp.BudgetEgp }, ct);

        var seasonsMap = await db.SeasonalEvents.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.NameAr, ct);
        return Result<CampaignDto>.Success(MapCampaign(camp, ws.Slug, ws.NameAr, ws.AccentHex, seasonsMap));
    }

    public async Task<Result<CampaignDto>> UpdateCampaignAsync(string actor, Guid campaignId, UpdateCampaignRequest req, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue) return Result<CampaignDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var camp = await db.Campaigns.FirstOrDefaultAsync(c => c.Id == campaignId && c.WorkspaceId == wsId.Value, ct);
        if (camp is null) return Result<CampaignDto>.Failure("CAMPAIGN_NOT_FOUND", "الحملة غير موجودة في هذه المساحة.");

        camp.Update(req.Name, req.Channel, req.Objective, req.StartsOn, req.EndsOn, req.BudgetEgp, req.OfferDiscountAr ?? "", req.Status, clock.UtcNow);
        await db.SaveChangesAsync(ct);

        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == wsId.Value, ct);
        var seasonsMap = await db.SeasonalEvents.AsNoTracking().ToDictionaryAsync(s => s.Id, s => s.NameAr, ct);
        return Result<CampaignDto>.Success(MapCampaign(camp, ws.Slug, ws.NameAr, ws.AccentHex, seasonsMap));
    }

    public async Task<Result> DeleteCampaignAsync(string actor, Guid campaignId, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue) return Result.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var camp = await db.Campaigns.FirstOrDefaultAsync(c => c.Id == campaignId && c.WorkspaceId == wsId.Value, ct);
        if (camp is null) return Result.Failure("CAMPAIGN_NOT_FOUND", "الحملة غير موجودة.");

        db.Campaigns.Remove(camp);
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(wsId.Value, actor, "Marketing.CampaignDeleted", "Campaign", campaignId.ToString(), new { camp.Name }, ct);
        return Result.Success();
    }

    internal static MarketingSkillDto MapSkill(MarketingSkill s) =>
        new(s.Id, s.Slug, s.Name, s.Category, s.Version, s.SourceRef, s.License, s.InstructionsMarkdown, s.IsActive, s.UpdatedAt);

    internal static SeasonalEventDto MapSeason(SeasonalEvent s, DateOnly today) =>
        new(s.Id, s.Slug, s.NameAr, s.NameEn, s.Category, s.StartsOn, s.EndsOn, s.IsDateEstimated,
            s.AlertDaysBefore, s.DaysUntilStart(today), s.IsWithinAlertWindow(today), s.IsOngoing(today), s.NotesAr);

    internal static CampaignDto MapCampaign(Campaign c, string slug, string nameAr, string accentHex, Dictionary<Guid, string> seasonsMap)
    {
        List<string> angles;
        try { angles = JsonSerializer.Deserialize<List<string>>(c.CreativeAnglesJson, JsonOpts) ?? []; }
        catch { angles = []; }

        return new CampaignDto(
            c.Id, c.WorkspaceId, slug, nameAr, accentHex,
            c.MarketingPlanId, c.SeasonalEventId,
            c.SeasonalEventId.HasValue ? seasonsMap.GetValueOrDefault(c.SeasonalEventId.Value) : null,
            c.Name, c.Channel, c.Objective, c.StartsOn, c.EndsOn, c.BudgetEgp,
            angles, c.OfferDiscountAr, c.Status, c.UpdatedAt);
    }

    private static MarketingPlanDto MapPlan(MarketingPlan p, string wsSlug, Dictionary<Guid, string> seasonsMap)
    {
        StructuredMarketingPlanContent content;
        try
        {
            content = JsonSerializer.Deserialize<StructuredMarketingPlanContent>(p.ContentJson, JsonOpts)
                      ?? new StructuredMarketingPlanContent("", "", [], [], [], [], []);
        }
        catch
        {
            content = new StructuredMarketingPlanContent("", "", [], [], [], [], []);
        }

        List<MarketingSkillRefDto> skills;
        try { skills = JsonSerializer.Deserialize<List<MarketingSkillRefDto>>(p.SkillsUsedJson, JsonOpts) ?? []; }
        catch { skills = []; }

        return new MarketingPlanDto(
            p.Id, p.WorkspaceId, wsSlug, p.PlanType, p.Title, p.TargetObjective, p.BudgetEgp,
            p.SeasonalEventId,
            p.SeasonalEventId.HasValue ? seasonsMap.GetValueOrDefault(p.SeasonalEventId.Value) : null,
            content, skills, p.Status, p.ModelUsed, p.ApprovedAt, p.CreatedAt, p.UpdatedAt);
    }
}
