using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Common;
using Pharos.Application.Crm;
using Pharos.Domain.Common;
using Pharos.Domain.Crm;
using Pharos.Domain.Pipeline;

namespace Pharos.Application.Pipeline;

public sealed class PipelineOrchestratorService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    IEnumerable<ILeadSource> leadSources,
    IDigitalAuditEngine auditEngine,
    IFreeAiGateway aiGateway,
    IPipelineJobScheduler scheduler,
    ILiveEventPublisher liveEvents,
    IAuditService audit,
    IClock clock,
    ILogger<PipelineOrchestratorService> logger)
{
    public async Task<Result<RunBatchDto>> StartBatchAsync(
        string actor,
        StartRunBatchRequest req,
        string trigger,
        CancellationToken ct)
    {
        var idempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey)
            ? $"run:{DateTimeOffset.UtcNow:yyyyMMddHHmmss}:{Guid.NewGuid():N}"
            : req.IdempotencyKey.Trim();

        var existingBatch = await db.RunBatches
            .Include(b => b.Runs)
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.IdempotencyKey == idempotencyKey, ct);

        if (existingBatch is not null)
            return Result<RunBatchDto>.Success(MapBatch(existingBatch));

        var slugFilter = req.WorkspaceSlugs is { Length: > 0 }
            ? req.WorkspaceSlugs.Select(s => s.Trim().ToLowerInvariant()).ToHashSet()
            : null;

        var workspaces = await db.Workspaces
            .AsNoTracking()
            .Where(w => w.IsActive && (slugFilter == null || slugFilter.Contains(w.Slug)))
            .OrderBy(w => w.SortOrder)
            .ToListAsync(ct);

        if (workspaces.Count == 0)
            return Result<RunBatchDto>.Failure("NO_WORKSPACES", "لا توجد مساحات عمل نشطة للتشغيل.");

        // Prevent duplicate concurrent running jobs in same workspace
        var runningWsIds = await db.AgentRuns
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(r => r.Status == AgentRunStatuses.Running || r.Status == AgentRunStatuses.Queued)
            .Select(r => r.WorkspaceId)
            .ToHashSetAsync(ct);

        var eligible = workspaces.Where(w => !runningWsIds.Contains(w.Id)).ToList();
        if (eligible.Count == 0)
            return Result<RunBatchDto>.Failure("RUN_ALREADY_ACTIVE", "يوجد تشغيل وكلاء نشط بالفعل لهذه المساحات.");

        var batch = new RunBatch(trigger, actor, idempotencyKey);
        foreach (var ws in eligible)
        {
            batch.Runs.Add(new AgentRun(batch.Id, ws.Id, ws.Slug, trigger));
        }

        db.RunBatches.Add(batch);
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(null, actor, "Pipeline.RunBatchStarted", "RunBatch", batch.Id.ToString(), new { trigger, Workspaces = eligible.Select(w => w.Slug) }, ct);

        // Enqueue parallel isolated workers (one Hangfire job per workspace)
        foreach (var run in batch.Runs)
        {
            scheduler.EnqueueWorkspaceRun(run.Id, run.WorkspaceId);
        }

        return Result<RunBatchDto>.Success(MapBatch(batch));
    }

    /// <summary>
    /// Isolated per-workspace execution worker invoked in parallel by Hangfire (or directly in tests).
    /// Failures here NEVER impact other workspaces.
    /// </summary>
    public async Task ExecuteWorkspaceRunAsync(Guid runId, Guid workspaceId, int maxLeadsOverride = 0, CancellationToken ct = default)
    {
        var ws = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == workspaceId, ct);
        if (ws is null) return;

        // Lock EF Core Global Query Filters strictly to this single WorkspaceId!
        workspaceContext.SetWorkspace(ws.Id, ws.Slug);

        var run = await db.AgentRuns.FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null) return;

        var seq = 0;
        var now = clock.UtcNow;
        run.Start(now);
        await db.SaveChangesAsync(ct);

        await EmitEventAsync(ws.Id, ws.Slug, run.Id, ++seq, null, null, "Idle", "Scout", "LeadScout", "RunStarted", null, 0m,
            $"انطلاق وكيل {ws.NameAr} بمعزل تام...", new { run.Trigger }, ct);

        try
        {
            var settings = await db.WorkspaceSettings.AsNoTracking().FirstAsync(ct);
            var icp = await db.IcpVersions.AsNoTracking().FirstAsync(i => i.IsActive, ct);
            var catalog = await db.ServiceOffers.AsNoTracking().Where(s => s.IsActive).ToListAsync(ct);
            var enabledSourceKeys = await db.LeadSourceConfigs
                .AsNoTracking()
                .Where(s => s.IsEnabled)
                .Select(s => s.SourceKey)
                .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, ct);

            // Budget cap enforcement (when Monthly cap > 0, check spent USD; $0 means free-only zero-cost mode!)
            var monthlyCap = await db.BudgetLimits.AsNoTracking().FirstOrDefaultAsync(b => b.Period == "Monthly", ct);
            var monthStart = new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
            var spentMonth = await db.AiUsageRecords
                .AsNoTracking()
                .Where(u => u.RecordedAt >= monthStart)
                .SumAsync(u => u.CostUsd, ct);

            if (monthlyCap is not null && monthlyCap.LimitUsd > 0 && spentMonth >= monthlyCap.LimitUsd)
            {
                run.PauseForBudget($"تم بلوغ سقف الميزانية الشهري (${monthlyCap.LimitUsd}).", clock.UtcNow);
                await db.SaveChangesAsync(ct);
                await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert("warning", "BudgetReached", $"توقف وكيل {ws.NameAr} لبلوغ سقف الإنفاق الشهري.", ws.Id, clock.UtcNow), ct);
                return;
            }

            var targetLimit = maxLeadsOverride > 0 ? maxLeadsOverride : Math.Min(settings.DailyLeadLimit, 6);
            var suppressedHashes = await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToHashSetAsync(ct);
            var existingKeys = await db.Leads.AsNoTracking().Select(l => l.DedupeKey).ToHashSetAsync(ct);

            // 1. Collect existing unscored 'Discovered' backlog leads in this workspace first
            var leadsToProcess = await db.Leads
                .Include(l => l.Contacts)
                .Include(l => l.Links)
                .Include(l => l.Facts)
                .Where(l => l.Stage == LeadStages.Discovered)
                .OrderByDescending(l => l.CreatedAt)
                .Take(targetLimit)
                .ToListAsync(ct);

            // 2. Discover new leads via enabled ILeadSource adapters (OvertureEgypt, Sellbird, etc.)
            var needed = Math.Max(0, targetLimit - leadsToProcess.Count);
            if (needed > 0)
            {
                var discoveryReq = new LeadDiscoveryRequest(ws.Id, ws.Slug, icp.CriteriaJson, needed);
                foreach (var source in leadSources.Where(s => enabledSourceKeys.Contains(s.SourceKey)))
                {
                    if (leadsToProcess.Count >= targetLimit) break;

                    IReadOnlyList<RawLeadCandidate> candidates;
                    try
                    {
                        candidates = await source.DiscoverAsync(discoveryReq, ct);
                    }
                    catch (Exception srcEx)
                    {
                        logger.LogWarning(srcEx, "Lead source {SourceKey} failed for workspace {Slug}", source.SourceKey, ws.Slug);
                        await EmitEventAsync(ws.Id, ws.Slug, run.Id, ++seq, null, null, "Scout", "Scout", source.SourceKey, "SourceWarning", null, 0m,
                            $"تنبيه مصدر {source.SourceKey}: تعذر الجلب مؤقتاً، تم المتابعة بباقي المصادر.", new { Error = srcEx.Message }, ct);
                        continue;
                    }

                    foreach (var cand in candidates)
                    {
                        if (leadsToProcess.Count >= targetLimit) break;

                        var normPhone = string.IsNullOrWhiteSpace(cand.WhatsApp ?? cand.Phone)
                            ? null
                            : ContactNormalizer.NormalizePhone((cand.WhatsApp ?? cand.Phone)!);

                        var dedupeKey = ContactNormalizer.BuildDedupeKey(cand.WebsiteUrl, normPhone, cand.BusinessName, cand.City);
                        var isSuppressed =
                            (!string.IsNullOrWhiteSpace(cand.Email) && suppressedHashes.Contains(ContactNormalizer.ComputeHash("Email", cand.Email))) ||
                            (!string.IsNullOrWhiteSpace(normPhone) && (suppressedHashes.Contains(ContactNormalizer.ComputeHash("Phone", normPhone)) || suppressedHashes.Contains(ContactNormalizer.ComputeHash("WhatsApp", normPhone))));

                        if (isSuppressed || !existingKeys.Add(dedupeKey))
                        {
                            run.IncrementDiscarded();
                            continue;
                        }

                        var preferredChannel = !string.IsNullOrWhiteSpace(normPhone) ? "WhatsAppAssisted" : "Email";
                        var lead = new Lead(ws.Id, cand.BusinessName, cand.Industry, cand.City, cand.WebsiteUrl, normPhone, cand.SourceName, preferredChannel);

                        if (!string.IsNullOrWhiteSpace(cand.Email))
                        {
                            var c = new LeadContact(ws.Id, lead.Id, "Company", "Email", cand.Email);
                            c.Permissions.Add(new ContactPermission(ws.Id, c.Id, PermissionBases.CorporateChannel, $"مصدر عام: {cand.SourceName}", cand.SourceUrl, clock.UtcNow));
                            lead.Contacts.Add(c);
                        }
                        if (!string.IsNullOrWhiteSpace(normPhone))
                        {
                            var c = new LeadContact(ws.Id, lead.Id, "Company", "WhatsApp", normPhone);
                            c.Permissions.Add(new ContactPermission(ws.Id, c.Id, PermissionBases.None, $"رقم عام معلن في {cand.SourceName}", cand.SourceUrl, clock.UtcNow));
                            lead.Contacts.Add(c);
                        }
                        if (!string.IsNullOrWhiteSpace(cand.WebsiteUrl))
                            lead.Links.Add(new LeadLink(ws.Id, lead.Id, "Website", cand.WebsiteUrl, "الموقع الإلكتروني"));
                        if (!string.IsNullOrWhiteSpace(cand.FacebookUrl))
                            lead.Links.Add(new LeadLink(ws.Id, lead.Id, "Facebook", cand.FacebookUrl, "فيسبوك"));
                        if (!string.IsNullOrWhiteSpace(cand.InstagramUrl))
                            lead.Links.Add(new LeadLink(ws.Id, lead.Id, "Instagram", cand.InstagramUrl, "إنستجرام"));
                        if (!string.IsNullOrWhiteSpace(cand.LinkedInUrl))
                            lead.Links.Add(new LeadLink(ws.Id, lead.Id, "LinkedIn", cand.LinkedInUrl, "لينكدإن"));
                        if (!string.IsNullOrWhiteSpace(cand.SourceUrl) && cand.SourceUrl.Contains("google.com/maps", StringComparison.OrdinalIgnoreCase))
                        {
                            lead.Links.Add(new LeadLink(ws.Id, lead.Id, "GoogleMaps", cand.SourceUrl, "خرائط جوجل"));
                        }
                        else
                        {
                            var mapsQuery = Uri.EscapeDataString($"{cand.BusinessName} {cand.City} Egypt");
                            lead.Links.Add(new LeadLink(ws.Id, lead.Id, "GoogleMaps", $"https://www.google.com/maps/search/?api=1&query={mapsQuery}", "خرائط جوجل"));
                        }

                        lead.Facts.Add(new LeadFact(
                            ws.Id,
                            lead.Id,
                            "DiscoveryProfile",
                            cand.SummaryFact ?? $"{cand.BusinessName} — قطاع {cand.Industry} في {cand.City}",
                            cand.SourceUrl,
                            cand.SourceName,
                            clock.UtcNow));

                        db.Leads.Add(lead);
                        run.IncrementDiscovered();
                        leadsToProcess.Add(lead);
                    }
                }
                await db.SaveChangesAsync(ct);
            }

            var weights = ParseWeights(icp.WeightsJson);

            // 3. Process each lead sequentially through Scout -> DigitalAudit -> Filter & Scoring with real-time events!
            foreach (var lead in leadsToProcess)
            {
                await ProcessSingleLeadAsync(ws.Id, ws.Slug, ws.NameAr, run, lead, icp, weights, settings.DefaultLeadPassThreshold, catalog, () => ++seq, ct);
            }

            run.Complete(clock.UtcNow);
            await db.SaveChangesAsync(ct);

            await EmitEventAsync(ws.Id, ws.Slug, run.Id, ++seq, null, null, "Scoring", "Done", "Orchestrator", "RunCompleted", null, 0m,
                $"اكتمل تشغيل {ws.NameAr}: {run.LeadsQualified} مؤهل (>50%) · {run.LeadsPendingOwner} بانتظار قرارك (≤50%).",
                new { run.LeadsDiscovered, run.LeadsQualified, run.LeadsPendingOwner }, ct);

            await TryCompleteBatchAsync(run.BatchId, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "AgentRun {RunId} failed for workspace {Slug}", runId, ws.Slug);
            run.Fail(ex.Message, clock.UtcNow);
            await db.SaveChangesAsync(ct);

            await EmitEventAsync(ws.Id, ws.Slug, run.Id, ++seq, null, null, "Error", "Failed", "Orchestrator", "RunFailed", null, 0m,
                $"فشل وكيل {ws.NameAr}: {ex.Message}", new { ex.Message }, ct);

            await TryCompleteBatchAsync(run.BatchId, ct);
        }
    }

    public async Task<Result<LeadEvaluationDetailDto>> AuditAndScoreSingleLeadNowAsync(string actor, Guid leadId, CancellationToken ct)
    {
        if (!workspaceContext.CurrentWorkspaceId.HasValue || string.IsNullOrWhiteSpace(workspaceContext.CurrentWorkspaceSlug))
            return Result<LeadEvaluationDetailDto>.Failure("NO_WORKSPACE_SCOPE", "يجب تحديد مساحة العمل.");

        var wsId = workspaceContext.CurrentWorkspaceId.Value;
        var slug = workspaceContext.CurrentWorkspaceSlug;
        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == wsId, ct);
        var lead = await db.Leads.Include(l => l.Contacts).Include(l => l.Links).Include(l => l.Facts).FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null)
            return Result<LeadEvaluationDetailDto>.Failure("LEAD_NOT_FOUND", "العميل غير موجود في هذه المساحة.");

        var settings = await db.WorkspaceSettings.AsNoTracking().FirstAsync(ct);
        var icp = await db.IcpVersions.AsNoTracking().FirstAsync(i => i.IsActive, ct);
        var catalog = await db.ServiceOffers.AsNoTracking().Where(s => s.IsActive).ToListAsync(ct);

        var batch = new RunBatch("SingleLeadAudit", actor, $"single:{lead.Id}:{clock.UtcNow.ToUnixTimeMilliseconds()}");
        var run = new AgentRun(batch.Id, wsId, slug, "SingleLeadAudit");
        run.Start(clock.UtcNow);
        batch.Runs.Add(run);
        db.RunBatches.Add(batch);
        await db.SaveChangesAsync(ct);

        var seq = 0;
        await ProcessSingleLeadAsync(wsId, slug, ws.NameAr, run, lead, icp, ParseWeights(icp.WeightsJson), settings.DefaultLeadPassThreshold, catalog, () => ++seq, ct);
        run.Complete(clock.UtcNow);
        batch.MarkCompleted(clock.UtcNow, false);
        await db.SaveChangesAsync(ct);

        return await GetLeadEvaluationDetailAsync(lead.Id, ct);
    }

    private async Task ProcessSingleLeadAsync(
        Guid wsId,
        string wsSlug,
        string wsNameAr,
        AgentRun run,
        Lead lead,
        Domain.Workspaces.IcpVersion icp,
        ScoringWeights weights,
        int passThreshold,
        List<Domain.Workspaces.ServiceOffer> catalog,
        Func<int> nextSeq,
        CancellationToken ct)
    {
        // Step A: Scout confirmed
        await EmitEventAsync(wsId, wsSlug, run.Id, nextSeq(), lead.Id, lead.BusinessName, "Scout", "DigitalAudit", "LeadScout", "LeadMoved", null, 0m,
            $"اكتشاف وتجهيز {lead.BusinessName} للفحص الرقمي", new { lead.Industry, lead.City }, ct);

        // Step B: Deterministic Digital Audit Engine
        var auditStep = new AgentStep(wsId, run.Id, lead.Id, "DigitalAudit", "csharp-deterministic-audit");
        db.AgentSteps.Add(auditStep);
        LeadAudit? leadAudit = null;

        if (!string.IsNullOrWhiteSpace(lead.WebsiteUrl))
        {
            var auditOut = await auditEngine.AuditWebsiteAsync(lead.WebsiteUrl, ct);
            leadAudit = new LeadAudit(
                wsId,
                lead.Id,
                auditOut.TargetUrl,
                auditOut.HasHttps,
                auditOut.HttpStatus,
                auditOut.TtfbMs,
                auditOut.HasMobileViewport,
                auditOut.HasSeoMeta,
                auditOut.HasOnlineOrderingOrBooking,
                JsonSerializer.Serialize(auditOut.SocialLinks),
                JsonSerializer.Serialize(auditOut.Findings),
                clock.UtcNow);
            db.LeadAudits.Add(leadAudit);

            foreach (var finding in auditOut.Findings)
            {
                var fact = new LeadFact(wsId, lead.Id, "DigitalAuditFinding", finding, auditOut.TargetUrl, "DigitalAuditEngine", clock.UtcNow);
                lead.Facts.Add(fact);
                db.LeadFacts.Add(fact);
            }

            foreach (var soc in auditOut.SocialLinks)
            {
                if (!lead.Links.Any(x => x.Url.Equals(soc.Url, StringComparison.OrdinalIgnoreCase) || x.Platform.Equals(soc.Platform, StringComparison.OrdinalIgnoreCase)))
                {
                    var label = soc.Platform switch
                    {
                        "Facebook" => "فيسبوك",
                        "Instagram" => "إنستجرام",
                        "LinkedIn" => "لينكدإن",
                        "TikTok" => "تيك توك",
                        "YouTube" => "يوتيوب",
                        "WhatsApp" => "واتساب",
                        _ => soc.Platform
                    };
                    var link = new LeadLink(wsId, lead.Id, soc.Platform, soc.Url, label);
                    lead.Links.Add(link);
                    db.LeadLinks.Add(link);
                }
            }

            if (!string.IsNullOrWhiteSpace(auditOut.MetaDescription))
            {
                var descFact = new LeadFact(wsId, lead.Id, "BusinessProfile", auditOut.MetaDescription, auditOut.TargetUrl, "WebsiteMeta", clock.UtcNow);
                lead.Facts.Add(descFact);
                db.LeadFacts.Add(descFact);
            }

            foreach (var emailFound in auditOut.ExtractedEmails ?? [])
            {
                if (!lead.Contacts.Any(c => c.Channel == "Email" && c.Value.Equals(emailFound, StringComparison.OrdinalIgnoreCase)))
                {
                    var contact = new LeadContact(wsId, lead.Id, "Company", "Email", emailFound);
                    var perm = new ContactPermission(wsId, contact.Id, PermissionBases.CorporateChannel, "مستخرج من موقع الشركة الرسمي", auditOut.TargetUrl, clock.UtcNow);
                    contact.Permissions.Add(perm);
                    lead.Contacts.Add(contact);
                    db.LeadContacts.Add(contact);
                    db.ContactPermissions.Add(perm);
                }
            }

            foreach (var phoneFound in auditOut.ExtractedPhones ?? [])
            {
                var norm = ContactNormalizer.NormalizePhone(phoneFound);
                var channel = norm.StartsWith("+201", StringComparison.Ordinal) ? "WhatsApp" : "Phone";
                if (!lead.Contacts.Any(c => c.Channel is "WhatsApp" or "Phone" && c.Value == norm))
                {
                    var contact = new LeadContact(wsId, lead.Id, "Company", channel, norm);
                    var perm = new ContactPermission(wsId, contact.Id, PermissionBases.None, "رقم معلن على موقع الشركة الرسمي", auditOut.TargetUrl, clock.UtcNow);
                    contact.Permissions.Add(perm);
                    lead.Contacts.Add(contact);
                    db.LeadContacts.Add(contact);
                    db.ContactPermissions.Add(perm);
                }
            }

            auditStep.Complete(
                $"فحص الموقع ({auditOut.Findings.Count} ملاحظة · {lead.Contacts.Count} تواصل · {lead.Links.Count} رابط)",
                0, 0, 0m, clock.UtcNow);
        }
        else
        {
            var noWebFact = new LeadFact(wsId, lead.Id, "DigitalGap", "لا يمتلك موقعاً إلكترونياً مستقلاً (يعتمد على السوشيال أو الهاتف فقط)", lead.Links.FirstOrDefault()?.Url ?? "https://pharosline.com/audit", "DigitalAuditEngine", clock.UtcNow);
            lead.Facts.Add(noWebFact);
            db.LeadFacts.Add(noWebFact);
            auditStep.Complete("لا يوجد موقع إلكتروني — فجوة رقمية موثقة", 0, 0, 0m, clock.UtcNow);
        }

        // Ensure at least one reachability fact exists when contact exists
        if (lead.Contacts.Count > 0 && !lead.Facts.Any(f => f.FactType == "Reachability"))
        {
            var reachFact = new LeadFact(
                wsId,
                lead.Id,
                "Reachability",
                $"قنوات تواصل متاحة: {string.Join("، ", lead.Contacts.Select(c => c.Channel).Distinct())}",
                lead.WebsiteUrl ?? lead.Links.FirstOrDefault()?.Url ?? "https://pharosline.com/crm",
                "LeadScout",
                clock.UtcNow);
            lead.Facts.Add(reachFact);
            db.LeadFacts.Add(reachFact);
        }

        lead.UpdateStage(LeadStages.Audited, clock.UtcNow);
        run.IncrementAudited();
        await db.SaveChangesAsync(ct);

        await EmitEventAsync(wsId, wsSlug, run.Id, nextSeq(), lead.Id, lead.BusinessName, "DigitalAudit", "FilterScoring", "DigitalAudit", "LeadAudited", null, 0m,
            $"اكتمل الفحص الرقمي لـ {lead.BusinessName} ({lead.Facts.Count} حقيقة موثقة)", new { FactsCount = lead.Facts.Count }, ct);

        // Step C: Filter & Scoring Agent (AI assesses 0..5 with FactIds -> C# LeadScoringCalculator computes final 0..100)
        var scoreStep = new AgentStep(wsId, run.Id, lead.Id, "FilterScoring", "pending");
        db.AgentSteps.Add(scoreStep);

        var aiEval = await aiGateway.EvaluateLeadAsync(
            new AiLeadEvaluationInput(wsSlug, wsNameAr, icp.CriteriaJson, lead, leadAudit, lead.Facts, catalog),
            ct);

        var computed = LeadScoringCalculator.Calculate(aiEval.Assessments, weights, passThreshold);

        var scoreEntity = new LeadScore(wsId, lead.Id, icp.Id, computed.TotalScore, aiEval.Rationale, aiEval.Model);
        foreach (var item in computed.Items)
        {
            scoreEntity.Items.Add(new LeadScoreItem(scoreEntity.Id, item.FactId, item.Criterion, item.EffectiveRawScore, item.Weight, item.Reason));
        }

        var analysisEntity = new LeadAnalysis(
            wsId,
            lead.Id,
            JsonSerializer.Serialize(aiEval.Weaknesses),
            aiEval.RecommendedOfferId,
            aiEval.RecommendedOfferName,
            aiEval.Rationale,
            aiEval.Model);

        lead.SetScore(computed.TotalScore, clock.UtcNow);
        lead.UpdateStage(computed.NextStage, clock.UtcNow);

        scoreStep.Complete($"التقييم النهائي: {computed.TotalScore}% ← {computed.NextStage}", aiEval.InputTokens, aiEval.OutputTokens, aiEval.CostUsd, clock.UtcNow);
        db.LeadScores.Add(scoreEntity);
        db.LeadAnalyses.Add(analysisEntity);
        db.AiUsageRecords.Add(new AiUsageRecord(wsId, scoreStep.Id, "LeadScoring", aiEval.Provider, aiEval.Model, aiEval.InputTokens, aiEval.OutputTokens, aiEval.CostUsd));

        if (computed.PassedThreshold)
            run.IncrementQualified();
        else
            run.IncrementPendingOwner();

        await db.SaveChangesAsync(ct);

        var targetStation = computed.PassedThreshold ? "Pitching" : "PendingOwner";
        await EmitEventAsync(wsId, wsSlug, run.Id, nextSeq(), lead.Id, lead.BusinessName, "FilterScoring", targetStation, "FilterScoring", "LeadScored",
            computed.TotalScore, aiEval.CostUsd,
            computed.PassedThreshold
                ? $"تأهل {lead.BusinessName} بنسبة {computed.TotalScore}% (الخدمة المقترحة: {aiEval.RecommendedOfferName})"
                : $"حُوّل {lead.BusinessName} ({computed.TotalScore}%) لقائمة بانتظار قرار المالك",
            new { computed.TotalScore, aiEval.RecommendedOfferName, computed.PassedThreshold }, ct);
    }

    public async Task<RunBatchDto?> GetLatestBatchAsync(CancellationToken ct)
    {
        var batch = await db.RunBatches
            .IgnoreQueryFilters()
            .Include(b => b.Runs)
            .AsNoTracking()
            .OrderByDescending(b => b.StartedAt)
            .FirstOrDefaultAsync(ct);

        return batch is null ? null : MapBatch(batch);
    }

    public async Task<IReadOnlyList<PipelineEventDto>> GetRunEventsAfterAsync(Guid runId, int afterSeq, CancellationToken ct)
    {
        var run = await db.AgentRuns.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(r => r.Id == runId, ct);
        if (run is null) return [];

        return await db.AgentEvents
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e => e.RunId == runId && e.Sequence > afterSeq &&
                        (e.LeadId == null || db.Leads.IgnoreQueryFilters().Any(l => l.Id == e.LeadId.Value)))
            .OrderBy(e => e.Sequence)
            .Take(200)
            .Select(e => new PipelineEventDto(
                e.Id, e.WorkspaceId, run.WorkspaceSlug, e.RunId, e.Sequence, e.LeadId, e.LeadName,
                e.FromStage, e.ToStage, e.AgentName, e.EventType, e.Score, e.CostUsd, e.Summary, e.OccurredAt))
            .ToListAsync(ct);
    }

    public async Task<Result<LeadEvaluationDetailDto>> GetLeadEvaluationDetailAsync(Guid leadId, CancellationToken ct)
    {
        var lead = await db.Leads
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(l => l.Contacts)
            .ThenInclude(c => c.Permissions)
            .Include(l => l.Links)
            .Include(l => l.Facts)
            .FirstOrDefaultAsync(l => l.Id == leadId, ct);

        if (lead is null)
            return Result<LeadEvaluationDetailDto>.Failure("LEAD_NOT_FOUND", "العميل غير موجود.");

        if (workspaceContext.CurrentWorkspaceId.HasValue && lead.WorkspaceId != workspaceContext.CurrentWorkspaceId.Value)
            return Result<LeadEvaluationDetailDto>.Failure("CROSS_WORKSPACE_DENIED", "غير مصرح بعرض بيانات مساحة أخرى.");

        var wsSlug = await db.Workspaces.AsNoTracking().Where(w => w.Id == lead.WorkspaceId).Select(w => w.Slug).FirstAsync(ct);
        var auditRow = await db.LeadAudits.IgnoreQueryFilters().AsNoTracking().Where(a => a.LeadId == leadId).OrderByDescending(a => a.AuditedAt).FirstOrDefaultAsync(ct);
        var analysis = await db.LeadAnalyses.IgnoreQueryFilters().AsNoTracking().Where(a => a.LeadId == leadId).OrderByDescending(a => a.CreatedAt).FirstOrDefaultAsync(ct);
        var score = await db.LeadScores.IgnoreQueryFilters().AsNoTracking().Include(s => s.Items).Where(s => s.LeadId == leadId).OrderByDescending(s => s.CreatedAt).FirstOrDefaultAsync(ct);
        var steps = await db.AgentSteps.IgnoreQueryFilters().AsNoTracking().Where(s => s.LeadId == leadId).OrderByDescending(s => s.StartedAt).Take(10).ToListAsync(ct);
        var suppressedHashes = (await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var weaknesses = analysis is null ? [] : JsonSerializer.Deserialize<List<string>>(analysis.WeaknessesJson) ?? [];
        var auditDto = auditRow is null
            ? null
            : new LeadAuditDto(
                auditRow.TargetUrl, auditRow.HasHttps, auditRow.HttpStatus, auditRow.TtfbMs,
                auditRow.HasMobileViewport, auditRow.HasSeoMeta, auditRow.HasOnlineOrderingOrBooking,
                JsonSerializer.Deserialize<List<string>>(auditRow.FindingsJson) ?? [], auditRow.AuditedAt);

        var contactDtos = lead.Contacts.Select(c =>
        {
            var latestPerm = c.Permissions.Where(p => p.RevokedAt == null).OrderByDescending(p => p.GrantedAt).FirstOrDefault();
            return new LeadContactDto(
                c.Id, c.Kind, c.Channel, c.Value, c.PersonName,
                suppressedHashes.Contains(c.NormalizedHash),
                latestPerm?.Basis ?? PermissionBases.None,
                latestPerm?.EvidenceText,
                latestPerm?.GrantedAt);
        }).ToList();

        return Result<LeadEvaluationDetailDto>.Success(new LeadEvaluationDetailDto(
            lead.Id,
            wsSlug,
            lead.BusinessName,
            lead.Industry,
            lead.City,
            lead.Stage,
            lead.CurrentScore,
            lead.WebsiteUrl,
            lead.SourceType,
            weaknesses,
            analysis?.RecommendedOfferName,
            analysis?.Rationale,
            score?.Model ?? analysis?.Model,
            auditDto,
            score?.Items.Select(i => new LeadScoreItemDto(i.Criterion, i.RawScore, i.Weight, i.FactId, i.Reason)).ToList() ?? [],
            contactDtos,
            lead.Links.Select(k => new LeadLinkDto(k.Id, k.Platform, k.Url, k.Label)).ToList(),
            lead.Facts.OrderByDescending(f => f.CollectedAt).Select(f => new LeadFactDto(f.Id, f.FactType, f.Value, f.SourceUrl, f.SourceName, f.CollectedAt)).ToList(),
            steps.Select(s => new AgentStepSummaryDto(s.Id, s.Agent, s.Status, s.ModelUsed, s.InputTokens, s.OutputTokens, s.CostUsd, s.Summary, s.StartedAt, s.FinishedAt)).ToList()));
    }

    public async Task<IReadOnlyList<PendingOwnerLeadDto>> ListPendingOwnerDecisionsAsync(string? workspaceSlug, CancellationToken ct)
    {
        var workspaces = await db.Workspaces.AsNoTracking().ToDictionaryAsync(w => w.Id, ct);
        Guid? filterWsId = null;
        if (!string.IsNullOrWhiteSpace(workspaceSlug) && !workspaceSlug.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            filterWsId = workspaces.Values.FirstOrDefault(w => w.Slug.Equals(workspaceSlug.Trim(), StringComparison.OrdinalIgnoreCase))?.Id;
            if (!filterWsId.HasValue) return [];
        }

        var query = db.Leads
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(l => l.Contacts)
            .Include(l => l.Links)
            .Where(l => l.Stage == LeadStages.PendingOwner);

        if (filterWsId.HasValue)
            query = query.Where(l => l.WorkspaceId == filterWsId.Value);

        var leads = await query.OrderByDescending(l => l.CurrentScore).ThenByDescending(l => l.UpdatedAt).Take(150).ToListAsync(ct);
        var leadIds = leads.Select(l => l.Id).ToList();

        var latestAnalyses = (await db.LeadAnalyses.IgnoreQueryFilters().AsNoTracking().Where(a => leadIds.Contains(a.LeadId)).ToListAsync(ct))
            .GroupBy(a => a.LeadId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedAt).First());

        var latestScores = (await db.LeadScores.IgnoreQueryFilters().AsNoTracking().Include(s => s.Items).Where(s => leadIds.Contains(s.LeadId)).ToListAsync(ct))
            .GroupBy(s => s.LeadId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedAt).First());

        return leads.Select(l =>
        {
            var ws = workspaces[l.WorkspaceId];
            latestAnalyses.TryGetValue(l.Id, out var an);
            latestScores.TryGetValue(l.Id, out var sc);
            var weaknesses = an is null ? [] : JsonSerializer.Deserialize<List<string>>(an.WeaknessesJson) ?? [];
            var breakdown = sc?.Items.Select(i => new LeadScoreItemDto(i.Criterion, i.RawScore, i.Weight, i.FactId, i.Reason)).ToList() ?? [];

            return new PendingOwnerLeadDto(
                l.Id,
                ws.Id,
                ws.Slug,
                ws.NameAr,
                ws.AccentHex,
                l.BusinessName,
                l.Industry,
                l.City,
                l.CurrentScore ?? 0,
                l.WebsiteUrl,
                l.Contacts.FirstOrDefault(c => c.Channel is "WhatsApp" or "Phone")?.Value,
                l.Contacts.FirstOrDefault(c => c.Channel == "Email")?.Value,
                an?.RecommendedOfferName,
                an?.Rationale,
                weaknesses,
                breakdown,
                l.Links.Select(k => new LeadLinkDto(k.Id, k.Platform, k.Url, k.Label)).ToList(),
                l.UpdatedAt);
        }).ToList();
    }

    public async Task<Result> DecidePendingLeadAsync(string actor, Guid leadId, LeadDecisionRequest req, CancellationToken ct)
    {
        if (!LeadDecisionTypes.All.Contains(req.Decision))
            return Result.Failure("INVALID_DECISION", "القرار يجب أن يكون Approved أو Rejected أو Archived.");

        var lead = await db.Leads.FirstOrDefaultAsync(l => l.Id == leadId, ct);
        if (lead is null)
            return Result.Failure("LEAD_NOT_FOUND", "العميل غير موجود في هذه المساحة.");

        var canonical = LeadDecisionTypes.All.First(d => d.Equals(req.Decision, StringComparison.OrdinalIgnoreCase));
        var targetStage = canonical switch
        {
            LeadDecisionTypes.Approved => LeadStages.Pitching,
            LeadDecisionTypes.Rejected => LeadStages.Rejected,
            _ => LeadStages.Archived
        };

        var now = clock.UtcNow;
        lead.UpdateStage(targetStage, now);
        db.LeadDecisions.Add(new LeadDecision(lead.WorkspaceId, lead.Id, canonical, req.Reason, actor, now));
        await db.SaveChangesAsync(ct);

        await audit.RecordAsync(lead.WorkspaceId, actor, $"Leads.Decision.{canonical}", "Lead", lead.Id.ToString(), new { canonical, req.Reason, targetStage }, ct);
        return Result.Success();
    }

    public async Task<Result<int>> DecidePendingBulkAsync(string actor, BulkLeadDecisionRequest req, CancellationToken ct)
    {
        if (!LeadDecisionTypes.All.Contains(req.Decision) || req.LeadIds.Length == 0)
            return Result<int>.Failure("INVALID_BULK_REQUEST", "يرجى اختيار عملاء وقرار صحيح.");

        var count = 0;
        foreach (var id in req.LeadIds.Distinct())
        {
            var res = await DecidePendingLeadAsync(actor, id, new LeadDecisionRequest(req.Decision, req.Reason), ct);
            if (res.IsSuccess) count++;
        }

        return Result<int>.Success(count);
    }

    private async Task EmitEventAsync(
        Guid workspaceId,
        string workspaceSlug,
        Guid runId,
        int sequence,
        Guid? leadId,
        string? leadName,
        string fromStage,
        string toStage,
        string agentName,
        string eventType,
        int? score,
        decimal costUsd,
        string summary,
        object payload,
        CancellationToken ct)
    {
        var now = clock.UtcNow;
        var entity = new AgentEvent(
            workspaceId, runId, sequence, leadId, leadName,
            fromStage, toStage, agentName, eventType, score, costUsd, summary,
            JsonSerializer.Serialize(payload), now);

        db.AgentEvents.Add(entity);
        await db.SaveChangesAsync(ct);

        await liveEvents.PublishPipelineEventAsync(new PipelineEventDto(
            entity.Id, workspaceId, workspaceSlug, runId, sequence, leadId, leadName,
            fromStage, toStage, agentName, eventType, score, costUsd, summary, now), ct);
    }

    private async Task TryCompleteBatchAsync(Guid batchId, CancellationToken ct)
    {
        var batch = await db.RunBatches.IgnoreQueryFilters().Include(b => b.Runs).FirstOrDefaultAsync(b => b.Id == batchId, ct);
        if (batch is null) return;

        var allDone = batch.Runs.All(r => r.Status is AgentRunStatuses.Completed or AgentRunStatuses.Failed or AgentRunStatuses.PausedBudget);
        if (allDone)
        {
            batch.MarkCompleted(clock.UtcNow, batch.Runs.Any(r => r.Status == AgentRunStatuses.Failed));
            await db.SaveChangesAsync(ct);
        }
    }

    private static ScoringWeights ParseWeights(string weightsJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(weightsJson);
            var root = doc.RootElement;
            int Get(string prop, int fallback) => root.TryGetProperty(prop, out var el) && el.TryGetInt32(out var v) ? v : fallback;
            return new ScoringWeights(Get("icpFit", 30), Get("digitalNeed", 25), Get("buyingPower", 20), Get("reachability", 15), Get("timing", 10));
        }
        catch
        {
            return new ScoringWeights();
        }
    }

    private static RunBatchDto MapBatch(RunBatch b) => new(
        b.Id,
        b.Trigger,
        b.RequestedBy,
        b.Status,
        b.StartedAt,
        b.FinishedAt,
        b.Runs.OrderBy(r => r.WorkspaceSlug).Select(r => new AgentRunDto(
            r.Id, r.BatchId, r.WorkspaceId, r.WorkspaceSlug, r.Status,
            r.LeadsDiscovered, r.LeadsAudited, r.LeadsQualified, r.LeadsPendingOwner, r.LeadsDiscarded,
            r.Error, r.StartedAt, r.FinishedAt)).ToList());
}
