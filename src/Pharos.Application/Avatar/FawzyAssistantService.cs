using System.Diagnostics;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.EmailCampaign;
using Pharos.Application.Outreach;
using Pharos.Application.Pipeline;
using Pharos.Application.Pitches;
using Pharos.Application.Workspaces;
using Pharos.Domain.Avatar;
using Pharos.Domain.Common;
using Pharos.Domain.Crm;
using Pharos.Domain.Outreach;
using Pharos.Domain.Pitches;

namespace Pharos.Application.Avatar;

/// <summary>
/// Fairouz (فيروز) — Executive Deputy AI Assistant Service. She was called Fawzy until Dec 2026; code, tables and routes keep that name.
/// Full live SQL access to every Lead, Daily Morning Brief, Inbox, Deals & Pitches + strict internal RAG +
/// persistent long-term memory + Claude Duet-style Action Approval Cards (voice NEVER executes sensitive actions alone).
/// </summary>
public sealed class FawzyAssistantService(
    IAppDbContext db,
    FawzyKnowledgeService knowledgeService,
    MorningBriefService morningBriefService,
    PipelineOrchestratorService pipelineService,
    PitchService pitchService,
    WorkspaceService workspaceService,
    EmailCampaignService emailCampaign,
    IFawzyAiEngine aiEngine,
    IAuditService auditService,
    AiTrace trace,
    IClock clock)
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private static readonly SemaphoreSlim AutoTrainLock = new(1, 1);

    public async Task<FawzyBootstrapDto> GetBootstrapAsync(string actor, CancellationToken ct)
    {
        // Auto-train knowledge base on first launch if empty so she knows all company files immediately!
        var docsCount = await db.FawzyKnowledgeDocuments.AsNoTracking().CountAsync(ct);
        if (docsCount == 0 || await HasOldNameCharterAsync(ct))
        {
            await AutoTrainLock.WaitAsync(ct);
            try
            {
                docsCount = await db.FawzyKnowledgeDocuments.AsNoTracking().CountAsync(ct);
                if (docsCount == 0 || await HasOldNameCharterAsync(ct))
                {
                    await knowledgeService.ReindexAllKnowledgeAsync(actor, ct);
                    _oldCharterRetrained = true;
                    docsCount = await db.FawzyKnowledgeDocuments.AsNoTracking().CountAsync(ct);
                }
            }
            finally
            {
                AutoTrainLock.Release();
            }
        }

        var chunksCount = await db.FawzyKnowledgeChunks.AsNoTracking().CountAsync(ct);
        var memoryCount = await db.FawzyMemoryEntries.AsNoTracking().CountAsync(ct);

        // Reuse the Founder's persistent main conversation thread so memory NEVER resets!
        var conv = await GetOrCreateActiveConversationAsync(ct);

        var recentMsgs = await db.FawzyMessages.AsNoTracking()
            .Where(m => m.ConversationId == conv.Id)
            .OrderByDescending(m => m.CreatedAt)
            .Take(30)
            .ToListAsync(ct);
        recentMsgs.Reverse();

        var pendingCards = await db.FawzyActionCards.AsNoTracking()
            .Where(c => c.Status == FawzyActionStatuses.Pending)
            .OrderByDescending(c => c.CreatedAt)
            .Take(10)
            .ToListAsync(ct);

        var brief = await morningBriefService.GetOrGenerateTodayBriefAsync(forceRefresh: false, ct);
        var spokenBrief = BuildEgyptianSpokenMorningBrief(brief.Metrics);

        var hasUrgent = brief.Metrics.HotRepliesTotal > 0 || brief.Metrics.PendingOwnerDecisionsTotal > 0 || pendingCards.Count > 0;

        return new FawzyBootstrapDto(
            ConversationId: conv.Id,
            DeputyNameAr: "فيروز",
            DeputyNameEn: "Fairouz",
            RollingSummary: conv.RollingSummary,
            MemoryCount: memoryCount,
            KnowledgeDocsCount: docsCount,
            KnowledgeChunksCount: chunksCount,
            SpokenMorningBriefAr: spokenBrief,
            TodayMetrics: brief.Metrics,
            RecentMessages: recentMsgs.Select(MapMessage).ToList(),
            PendingActionCards: pendingCards.Select(MapCard).ToList(),
            HasUrgentAlert: hasUrgent);
    }

    public async Task<Result<FawzyChatResponseDto>> ChatAsync(string actor, FawzyChatRequest req, CancellationToken ct)
    {
        var rawText = (req.Message ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(rawText))
            return Result<FawzyChatResponseDto>.Failure("EMPTY_MESSAGE", "اكتب أو قول رسالتك لفيروز الأول.");

        var now = clock.UtcNow;
        var conv = req.ConversationId.HasValue
            ? await db.FawzyConversations.FirstOrDefaultAsync(c => c.Id == req.ConversationId.Value, ct) ?? await GetOrCreateActiveConversationAsync(ct)
            : await GetOrCreateActiveConversationAsync(ct);

        var lang = DetectLanguage(rawText, req.PreferredLanguage);
        var inputMode = req.InputMode.Equals("Voice", StringComparison.OrdinalIgnoreCase) ? "Voice" : "Text";

        var ownerMsg = new FawzyMessage(conv.Id, "Owner", lang, inputMode, rawText, "[]", "owner");
        db.FawzyMessages.Add(ownerMsg);

        // 1. Instant Wake-Word Greeting Check ("يا فيروز" / "فيروز" / "Hey Fairouz")
        if (IsPureWakeGreeting(rawText))
        {
            var greetText = lang == "en"
                ? "I'm right here, boss! Fairouz reporting for duty — what do you want to check right now?"
                : "أيوة يا ريس أنا معاك! فيروز صاحية وسامعاك، قولّي عايزني أعملك إيه دلوقتي؟";

            var greetMsg = new FawzyMessage(conv.Id, "Fawzy", lang, "Text", greetText, """["Fawzy Wake Response"]""", "fawzy-wake-instant");
            db.FawzyMessages.Add(greetMsg);
            conv.Touch(now, 2);
            await db.SaveChangesAsync(ct);

            return Result<FawzyChatResponseDto>.Success(new FawzyChatResponseDto(
                conv.Id, MapMessage(ownerMsg), MapMessage(greetMsg), null, [], null, "Waving"));
        }

        // 2. Gather 100% Live Grounded Context directly from SQL (~3ms — ZERO redundant LLM call!)
        var total = Stopwatch.StartNew();
        var liveMetrics = await trace.TimeAsync("numbers", () => morningBriefService.ComputeLiveMetricsOnlyAsync(ct));
        var leadDossiers = await trace.TimeAsync("leads", () => BuildAllLeadDossiersAsync(rawText, ct), l => l.Count.ToString());
        var inboxHighlights = await trace.TimeAsync("inbox", () => BuildInboxHighlightsAsync(ct), i => i.Count.ToString());
        var pendingPitches = await BuildPendingPitchesAsync(ct);
        var globalPaused = await workspaceService.IsGlobalKillSwitchActiveAsync(ct);
        var ragChunks = await trace.TimeAsync("files", () => knowledgeService.RetrieveRelevantChunksAsync(rawText, maxChunks: 6, ct),
            r => string.Join("، ", r.Select(c => c.Title).Distinct().Take(4)));

        var memories = await db.FawzyMemoryEntries.AsNoTracking()
            .OrderByDescending(m => m.IsPinned)
            .ThenByDescending(m => m.Importance)
            .ThenByDescending(m => m.UpdatedAt)
            .Take(25)
            .Select(m => new FawzyMemoryDto(m.Id, m.Category, m.Key, m.Content, m.Importance, m.Source, m.IsPinned, m.UpdatedAt))
            .ToListAsync(ct);

        var recentHistory = await db.FawzyMessages.AsNoTracking()
            .Where(m => m.ConversationId == conv.Id)
            .OrderByDescending(m => m.CreatedAt)
            .Take(12)
            .ToListAsync(ct);
        recentHistory.Reverse();

        var promptCtx = new FawzyPromptContext(
            OwnerMessage: rawText,
            DetectedLanguage: lang,
            RollingSummary: conv.RollingSummary,
            RecentHistory: recentHistory.Select(m => (m.Role, m.Content)).ToList(),
            LongTermMemories: memories,
            RagChunks: ragChunks,
            LiveMetrics: liveMetrics,
            Leads: leadDossiers,
            InboxHighlights: inboxHighlights,
            PendingPitches: pendingPitches,
            GlobalKillSwitchPaused: globalPaused,
            EmailCampaignReport: await BuildCampaignReportAsync(ct));

        // 3. Deterministic Memory Learning & Action Card Detection (Never executes sensitive commands without Owner click!)
        var directLearned = TryExtractDirectOwnerMemory(rawText);
        var deterministicAction = DetectDeterministicActionCard(rawText, pendingPitches, globalPaused);
        var navTarget = DetectSafeNavigationTarget(rawText);

        // 4. Generate Deputy Reply (Free AI LLM grounded strictly on our context, or rock-solid $0 Egyptian Arabic/English engine)
        var aiReply = await aiEngine.GenerateDeputyReplyAsync(promptCtx, ct);

        // Prefer deterministic safety action card if detected, otherwise accept AI-suggested action card
        var chosenAction = deterministicAction ?? aiReply.SuggestedAction;
        if (chosenAction is not null) trace.Add("card", 0, true, chosenAction.TitleAr);
        FawzyActionCard? createdCard = null;
        if (chosenAction is not null)
        {
            createdCard = new FawzyActionCard(
                conv.Id,
                chosenAction.ActionType,
                chosenAction.TitleAr,
                chosenAction.DescriptionAr,
                chosenAction.WorkspaceSlug,
                chosenAction.PayloadJson);
            db.FawzyActionCards.Add(createdCard);
        }

        // Persist newly learned long-term memories (from direct Owner instruction or AI extraction)
        var newlySavedMemories = new List<FawzyMemoryDto>();
        var toLearn = new List<FawzyLearnedMemorySuggestion>();
        if (directLearned is not null) toLearn.Add(directLearned);
        toLearn.AddRange(aiReply.LearnedMemories);

        foreach (var lm in toLearn.Take(3))
        {
            if (string.IsNullOrWhiteSpace(lm.Key) || string.IsNullOrWhiteSpace(lm.Content)) continue;
            var keyNorm = lm.Key.Trim().ToLowerInvariant();
            var existingMem = await db.FawzyMemoryEntries.FirstOrDefaultAsync(m => m.Key == keyNorm, ct);
            if (existingMem is not null)
            {
                existingMem.Update(lm.Content, lm.Importance, existingMem.IsPinned, "auto-learned", now);
                newlySavedMemories.Add(MapMemory(existingMem));
            }
            else
            {
                var createdMem = new FawzyMemoryEntry(lm.Category, keyNorm, lm.Content, lm.Importance,
                    directLearned is not null ? "owner-direct" : "auto-learned", isPinned: lm.Importance >= 4, now);
                db.FawzyMemoryEntries.Add(createdMem);
                newlySavedMemories.Add(MapMemory(createdMem));
            }
        }

        var citedSources = new List<string> { "SQL Live Database" };
        citedSources.AddRange(ragChunks.Select(r => r.FileName).Distinct().Take(4));

        var fawzyMsg = new FawzyMessage(
            conv.Id,
            "Fawzy",
            aiReply.Language,
            "Text",
            aiReply.ReplyText,
            JsonSerializer.Serialize(citedSources, JsonOpts),
            aiReply.ModelUsed);

        db.FawzyMessages.Add(fawzyMsg);
        conv.Touch(now, 2);

        // Keep persistent rolling long-term conversation summary refreshed every 8 messages!
        if (conv.MessageCount % 8 == 0 || string.IsNullOrWhiteSpace(conv.RollingSummary))
        {
            var summaryClip = $"آخر نقاش ({CairoTime.DateKey(now)}): المؤسس سأل عن «{Truncate(rawText, 90)}» — فيروز ردت من البيانات الحية ({leadDossiers.Count} عميل، {liveMetrics.NewLeadsTodayTotal} النهاردة).";
            conv.UpdateRollingSummary(string.IsNullOrWhiteSpace(conv.RollingSummary)
                ? summaryClip
                : Truncate($"{conv.RollingSummary}\n{summaryClip}", 1400), now);
        }

        await AddTraceAsync(inputMode, rawText, aiReply.ReplyText, aiReply.ModelUsed, total.ElapsedMilliseconds, trace.Steps, ct);
        await db.SaveChangesAsync(ct);

        await auditService.RecordAsync(null, actor, "fawzy.chat", "FawzyConversation", conv.Id.ToString(),
            new { inputMode, lang = aiReply.Language, model = aiReply.ModelUsed, actionCard = createdCard?.ActionType, learned = newlySavedMemories.Count }, ct);

        var mood = createdCard is not null
            ? "Alert"
            : newlySavedMemories.Count > 0
                ? "Celebrating"
                : "Speaking";

        return Result<FawzyChatResponseDto>.Success(new FawzyChatResponseDto(
            conv.Id,
            MapMessage(ownerMsg),
            MapMessage(fawzyMsg),
            createdCard is null ? null : MapCard(createdCard),
            newlySavedMemories,
            navTarget,
            mood));
    }

    /// <summary>Adds the record behind the monitor page. The caller saves it. Contacts are hidden and a month is kept.</summary>
    internal async Task AddTraceAsync(string channel, string question, string answer, string model, long totalMs, IReadOnlyList<AiTraceStep> steps, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var oldest = now.AddDays(-30);
        await db.FawzyTraces.Where(t => t.CreatedAt < oldest).ExecuteDeleteAsync(ct);
        db.FawzyTraces.Add(new FawzyTrace(channel, AiTrace.Clip(ContactMask.Hide(question), 300), AiTrace.Clip(ContactMask.Hide(answer), 800),
            AiTrace.Clip(model, 100), FairouzExamService.IsAi(model), (int)Math.Clamp(totalMs, 0, 600_000), JsonSerializer.Serialize(steps, FairouzExamService.Json), now));
    }

    /// <summary>Puts an approval card on the screen for a request made in a call. Nothing runs until the owner confirms it.</summary>
    internal async Task<FawzyActionCardDto?> ProposeActionAsync(string action, string? workspaceSlug, CancellationToken ct)
    {
        // The same wording rules as the chat decide the card, so both make exactly the same cards
        var wording = action switch
        {
            "run_leads" => "شغل الوكلاء",
            "generate_pitches" => "جهز العروض",
            "pause_sending" => "وقف الارسال",
            "resume_sending" => "الغ زر الطوارئ",
            "approve_pitch" => "اعتمد العرض",
            _ => null
        };
        if (wording is null) return null;
        var suggested = DetectDeterministicActionCard($"{wording} {workspaceSlug}", await BuildPendingPitchesAsync(ct), await workspaceService.IsGlobalKillSwitchActiveAsync(ct));
        if (suggested is null) return null;

        var waiting = await db.FawzyActionCards.FirstOrDefaultAsync(c => c.Status == FawzyActionStatuses.Pending
            && c.ActionType == suggested.ActionType && c.WorkspaceSlug == suggested.WorkspaceSlug && c.PayloadJson == suggested.PayloadJson, ct);
        if (waiting is not null) return MapCard(waiting);

        var conv = await GetOrCreateActiveConversationAsync(ct);
        var card = new FawzyActionCard(conv.Id, suggested.ActionType, suggested.TitleAr, suggested.DescriptionAr, suggested.WorkspaceSlug, suggested.PayloadJson);
        db.FawzyActionCards.Add(card);
        await db.SaveChangesAsync(ct);
        return MapCard(card);
    }

    public async Task<Result<FawzyActionCardDto>> ConfirmActionCardAsync(string actor, Guid cardId, CancellationToken ct)
    {
        var card = await db.FawzyActionCards.FirstOrDefaultAsync(c => c.Id == cardId, ct);
        if (card is null)
            return Result<FawzyActionCardDto>.Failure("ACTION_CARD_NOT_FOUND", "كارت الموافقة غير موجود.");
        if (card.Status != FawzyActionStatuses.Pending)
            return Result<FawzyActionCardDto>.Success(MapCard(card));

        var now = clock.UtcNow;
        try
        {
            string resultAr;
            switch (card.ActionType)
            {
                case FawzyActionTypes.RunLeads:
                {
                    var slugs = string.IsNullOrWhiteSpace(card.WorkspaceSlug) ? null : new[] { card.WorkspaceSlug };
                    var runRes = await pipelineService.StartBatchAsync(actor, new StartRunBatchRequest(slugs, $"fawzy-card:{card.Id:N}", null), "FawzyConfirmed", ct);
                    if (!runRes.IsSuccess)
                    {
                        card.MarkFailed(runRes.Error?.Message ?? "تعذر تشغيل الوكلاء.", now);
                        await db.SaveChangesAsync(ct);
                        return Result<FawzyActionCardDto>.Success(MapCard(card));
                    }
                    resultAr = slugs is null
                        ? "تم تشغيل الـ 3 وكلاء بالتوازي (PHAROSLINE + SuperMalaab + DentTag) بنجاح!"
                        : $"تم تشغيل وكيل مساحة {card.WorkspaceSlug} بنجاح!";
                    break;
                }
                case FawzyActionTypes.GenerateBatchPitches:
                {
                    var genRes = await pitchService.GenerateBatchForQualifiedLeadsAsync(actor, new BatchGeneratePitchesRequest(card.WorkspaceSlug, "ar", 8), ct);
                    resultAr = genRes.IsSuccess
                        ? $"تم توليد {genRes.Value!.GeneratedCount} عرض تقديمي وإيميل مخصص من الكتالوج!"
                        : genRes.Error?.Message ?? "تعذر توليد العروض.";
                    break;
                }
                case FawzyActionTypes.ToggleGlobalKillSwitch:
                {
                    var pause = card.PayloadJson.Contains("true", StringComparison.OrdinalIgnoreCase);
                    await workspaceService.SetGlobalKillSwitchAsync(actor, new ToggleKillSwitchRequest(pause, "Fawzy Action Card Confirmed"), ct);
                    resultAr = pause ? "تم تفعيل زر إيقاف الطوارئ العام فوراً." : "تم استئناف الإرسال وإلغاء زر الطوارئ العام.";
                    break;
                }
                case FawzyActionTypes.ReindexKnowledge:
                {
                    var trained = await knowledgeService.ReindexAllKnowledgeAsync(actor, ct);
                    resultAr = $"تم تدريب فيروز على {trained.TotalDocuments} ملف ({trained.TotalChunks} فقرة معرفة) بنجاح!";
                    break;
                }
                case FawzyActionTypes.ApprovePitch:
                {
                    using var doc = JsonDocument.Parse(card.PayloadJson);
                    var pitchId = doc.RootElement.TryGetProperty("pitchId", out var pEl) && Guid.TryParse(pEl.GetString(), out var gid) ? gid : Guid.Empty;
                    if (pitchId == Guid.Empty)
                    {
                        card.MarkFailed("معرّف العرض غير موجود في كارت الموافقة.", now);
                        await db.SaveChangesAsync(ct);
                        return Result<FawzyActionCardDto>.Success(MapCard(card));
                    }
                    var appRes = await pitchService.ApprovePitchAsync(actor, pitchId, ct);
                    if (!appRes.IsSuccess)
                    {
                        card.MarkFailed(appRes.Error?.Message ?? "تعذر اعتماد العرض.", now);
                        await db.SaveChangesAsync(ct);
                        return Result<FawzyActionCardDto>.Success(MapCard(card));
                    }
                    resultAr = $"تم اعتماد العرض التقديمي وتثبيت بصمته (`ContentHash`) بنجاح!";
                    break;
                }
                default:
                    resultAr = "تم تنفيذ الأمر المعتمد بنجاح.";
                    break;
            }

            card.MarkExecuted(resultAr, now);
            db.FawzyMessages.Add(new FawzyMessage(
                card.ConversationId, "Fawzy", "ar-EG", "Text",
                $"تمام يا ريس! نفّذت الأمر بعد تأكيدك: {resultAr}",
                """["ActionCard Confirmed"]""", "fawzy-action-executor"));
            await db.SaveChangesAsync(ct);

            await auditService.RecordAsync(null, actor, "fawzy.action.confirmed", "FawzyActionCard", card.Id.ToString(),
                new { card.ActionType, card.WorkspaceSlug, resultAr }, ct);

            return Result<FawzyActionCardDto>.Success(MapCard(card));
        }
        catch (Exception ex)
        {
            card.MarkFailed($"حصل خطأ أثناء التنفيذ: {ex.Message}", now);
            await db.SaveChangesAsync(ct);
            return Result<FawzyActionCardDto>.Success(MapCard(card));
        }
    }

    public async Task<Result<FawzyActionCardDto>> CancelActionCardAsync(string actor, Guid cardId, CancellationToken ct)
    {
        var card = await db.FawzyActionCards.FirstOrDefaultAsync(c => c.Id == cardId, ct);
        if (card is null) return Result<FawzyActionCardDto>.Failure("ACTION_CARD_NOT_FOUND", "كارت الموافقة غير موجود.");
        card.Cancel(clock.UtcNow);
        await db.SaveChangesAsync(ct);
        await auditService.RecordAsync(null, actor, "fawzy.action.cancelled", "FawzyActionCard", card.Id.ToString(), new { card.ActionType }, ct);
        return Result<FawzyActionCardDto>.Success(MapCard(card));
    }

    // === Long-Term Memory CRUD ===

    public async Task<IReadOnlyList<FawzyMemoryDto>> ListMemoriesAsync(CancellationToken ct)
    {
        return await db.FawzyMemoryEntries.AsNoTracking()
            .OrderByDescending(m => m.IsPinned)
            .ThenByDescending(m => m.Importance)
            .ThenByDescending(m => m.UpdatedAt)
            .Select(m => new FawzyMemoryDto(m.Id, m.Category, m.Key, m.Content, m.Importance, m.Source, m.IsPinned, m.UpdatedAt))
            .ToListAsync(ct);
    }

    public async Task<Result<FawzyMemoryDto>> UpsertMemoryAsync(string actor, UpsertMemoryRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Key) || string.IsNullOrWhiteSpace(req.Content))
            return Result<FawzyMemoryDto>.Failure("INVALID_MEMORY", "العنوان والمحتوى مطلوبان لحفظ الذاكرة.");

        var now = clock.UtcNow;
        var normKey = req.Key.Trim().ToLowerInvariant();
        var existing = await db.FawzyMemoryEntries.FirstOrDefaultAsync(m => m.Key == normKey, ct);
        if (existing is not null)
        {
            existing.Update(req.Content, req.Importance, req.IsPinned, "owner-direct", now);
            await db.SaveChangesAsync(ct);
            await auditService.RecordAsync(null, actor, "fawzy.memory.updated", "FawzyMemoryEntry", existing.Id.ToString(), new { normKey }, ct);
            return Result<FawzyMemoryDto>.Success(MapMemory(existing));
        }

        var created = new FawzyMemoryEntry(req.Category, normKey, req.Content, req.Importance, "owner-direct", req.IsPinned, now);
        db.FawzyMemoryEntries.Add(created);
        await db.SaveChangesAsync(ct);
        await auditService.RecordAsync(null, actor, "fawzy.memory.created", "FawzyMemoryEntry", created.Id.ToString(), new { normKey }, ct);
        return Result<FawzyMemoryDto>.Success(MapMemory(created));
    }

    public async Task<Result> DeleteMemoryAsync(string actor, Guid memoryId, CancellationToken ct)
    {
        var mem = await db.FawzyMemoryEntries.FirstOrDefaultAsync(m => m.Id == memoryId, ct);
        if (mem is null) return Result.Failure("MEMORY_NOT_FOUND", "الذاكرة غير موجودة.");
        db.FawzyMemoryEntries.Remove(mem);
        await db.SaveChangesAsync(ct);
        await auditService.RecordAsync(null, actor, "fawzy.memory.deleted", "FawzyMemoryEntry", memoryId.ToString(), new { mem.Key }, ct);
        return Result.Success();
    }

    // === Deep Live SQL Lead Intelligence ===

    internal async Task<List<FawzyLeadFullDossier>> BuildAllLeadDossiersAsync(string query, CancellationToken ct)
    {
        var workspaces = await db.Workspaces.AsNoTracking().ToDictionaryAsync(w => w.Id, ct);
        var leads = await db.Leads.IgnoreQueryFilters().AsNoTracking()
            .Include(l => l.Contacts).ThenInclude(c => c.Permissions)
            .Include(l => l.Links)
            .OrderByDescending(l => l.CurrentScore ?? -1) // Postgres puts missing scores first otherwise
            .ThenByDescending(l => l.UpdatedAt)
            .Take(60)
            .ToListAsync(ct);

        if (leads.Count == 0) return [];

        var leadIds = leads.Select(l => l.Id).ToList();
        var suppressedHashes = (await db.Suppressions.AsNoTracking().Select(s => s.NormalizedHash).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var auditsByLead = (await db.LeadAudits.IgnoreQueryFilters().AsNoTracking().Where(a => leadIds.Contains(a.LeadId)).ToListAsync(ct))
            .GroupBy(a => a.LeadId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.AuditedAt).First());

        var analysesByLead = (await db.LeadAnalyses.IgnoreQueryFilters().AsNoTracking().Where(a => leadIds.Contains(a.LeadId)).ToListAsync(ct))
            .GroupBy(a => a.LeadId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.CreatedAt).First());

        var result = new List<FawzyLeadFullDossier>();
        foreach (var l in leads)
        {
            var ws = workspaces.GetValueOrDefault(l.WorkspaceId);
            var emails = l.Contacts.Where(c => c.Channel.Equals("Email", StringComparison.OrdinalIgnoreCase)).Select(c => c.Value).Distinct().ToList();
            var phones = l.Contacts.Where(c => c.Channel.Equals("Phone", StringComparison.OrdinalIgnoreCase)).Select(c => c.Value).Distinct().ToList();
            var whatsApps = l.Contacts.Where(c => c.Channel.Equals("WhatsApp", StringComparison.OrdinalIgnoreCase)).Select(c => c.Value).Distinct().ToList();
            var socials = l.Links.Select(k => $"{k.Platform}: {k.Url}").Distinct().ToList();
            var isSuppressed = l.Contacts.Any(c => suppressedHashes.Contains(c.NormalizedHash));
            var topPerm = l.Contacts.SelectMany(c => c.Permissions).Where(p => p.RevokedAt == null).OrderByDescending(p => p.GrantedAt).FirstOrDefault()?.Basis ?? PermissionBases.None;

            auditsByLead.TryGetValue(l.Id, out var audit);
            analysesByLead.TryGetValue(l.Id, out var analysis);

            var weaknesses = analysis is null ? new List<string>() : SafeDeserializeStringList(analysis.WeaknessesJson);
            var auditSummary = audit is null ? null : $"HTTPS={(audit.HasHttps ? "نعم" : "لا")}, سرعة={audit.TtfbMs}ms, موبايل={(audit.HasMobileViewport ? "نعم" : "لا")}, SEO={(audit.HasSeoMeta ? "نعم" : "لا")}";

            // Deterministic recommendation on whether this lead is worth contacting right now!
            var hasDirectContact = emails.Count > 0 || phones.Count > 0 || whatsApps.Count > 0;
            bool worthIt;
            string verdict;
            if (isSuppressed)
            {
                worthIt = false;
                verdict = "لأ يا ريس، بلاش نكلمه خالص عشان هو في قائمة المنع العالمية.";
            }
            else if (l.Stage is LeadStages.Rejected or LeadStages.Archived)
            {
                worthIt = false;
                verdict = $"ده مرفوض أو متأرشف حالياً ({l.Stage}).";
            }
            else if ((l.CurrentScore ?? 0) > 50 && hasDirectContact)
            {
                worthIt = true;
                verdict = $"آه طبعاً يستاهل نكلمه النهاردة! تقييمه جامد ({l.CurrentScore}%) وعندنا {(whatsApps.Count > 0 || phones.Count > 0 ? "رقم واتساب وتليفون مباشر" : "إيميل مباشر")}، وفرصة الشغل معاه حلوة جداً.";
            }
            else if ((l.CurrentScore ?? 0) > 50)
            {
                worthIt = true;
                verdict = $"تقييمه حلو ({l.CurrentScore}%) ويستاهل، بس نراجع موقعه أو صفحاته الأول عشان نجيبله رقم أو إيميل مباشر.";
            }
            else
            {
                worthIt = false;
                verdict = $"بص يا ريس تقييمه {l.CurrentScore ?? 0}% يعني أقل من 50% ومستني قرارك — الأفضل تراجعه بنفسك أو نركّز على اللي فوق 50% الأول.";
            }

            result.Add(new FawzyLeadFullDossier(
                l.Id, ws?.Slug ?? "pharosline", ws?.NameAr ?? "PHAROSLINE",
                l.BusinessName, l.Industry, l.City, l.Stage, l.CurrentScore, l.WebsiteUrl,
                emails, phones, whatsApps, socials, auditSummary, weaknesses,
                analysis?.RecommendedOfferName, analysis?.Rationale, isSuppressed, topPerm,
                worthIt, verdict, l.CreatedAt));
        }

        // Prioritize any leads explicitly mentioned in the user's message!
        var normQ = FawzyKnowledgeService.NormalizeText(query);
        return result
            .OrderByDescending(d => normQ.Contains(FawzyKnowledgeService.NormalizeText(d.BusinessName), StringComparison.Ordinal) ? 2 : 0)
            .ThenByDescending(d => d.Score ?? 0)
            .Take(25)
            .ToList();
    }

    /// <summary>Numbers and company names only: no person and no address.</summary>
    internal async Task<string?> BuildCampaignReportAsync(CancellationToken ct)
    {
        var project = await db.Workspaces.AsNoTracking().Where(w => w.Slug == EmailCampaignService.WorkspaceSlug).Select(w => (Guid?)w.Id).FirstOrDefaultAsync(ct);
        return project is null ? null : await emailCampaign.MorningReportAsync(project.Value, ct);
    }

    internal async Task<List<FawzyInboxItemSnapshot>> BuildInboxHighlightsAsync(CancellationToken ct)
    {
        var workspaces = await db.Workspaces.AsNoTracking().ToDictionaryAsync(w => w.Id, ct);
        var convs = await db.Conversations.IgnoreQueryFilters().AsNoTracking()
            .OrderByDescending(c => c.LastMessageAt)
            .Take(8)
            .ToListAsync(ct);

        return convs.Select(c => new FawzyInboxItemSnapshot(
            c.Id,
            workspaces.GetValueOrDefault(c.WorkspaceId)?.Slug ?? "pharosline",
            c.ParticipantName,
            c.Platform,
            c.Intent,
            c.UnreadCount,
            c.Subject)).ToList();
    }

    private async Task<List<FawzyPitchSnapshot>> BuildPendingPitchesAsync(CancellationToken ct)
    {
        var workspaces = await db.Workspaces.AsNoTracking().ToDictionaryAsync(w => w.Id, ct);
        var pitches = await db.Pitches.IgnoreQueryFilters().AsNoTracking()
            .Include(p => p.Versions)
            .Where(p => p.Status == PitchStatuses.AwaitingApproval || p.Status == PitchStatuses.Approved)
            .OrderByDescending(p => p.UpdatedAt)
            .Take(10)
            .ToListAsync(ct);

        var leadIds = pitches.Select(p => p.LeadId).Distinct().ToList();
        var leadNames = await db.Leads.IgnoreQueryFilters().AsNoTracking()
            .Where(l => leadIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.BusinessName, ct);

        return pitches.Select(p => new FawzyPitchSnapshot(
            p.Id,
            workspaces.GetValueOrDefault(p.WorkspaceId)?.Slug ?? "pharosline",
            leadNames.GetValueOrDefault(p.LeadId, "عميل"),
            p.Status,
            p.Versions.OrderByDescending(v => v.Version).FirstOrDefault()?.Subject ?? "")).ToList();
    }

    private static bool _oldCharterRetrained;

    /// <summary>The indexed copy of her charter predates her new name, so the files need one more training run (one try per start).</summary>
    private async Task<bool> HasOldNameCharterAsync(CancellationToken ct) => !_oldCharterRetrained &&
        await db.FawzyKnowledgeDocuments.AsNoTracking().AnyAsync(d => d.FileName.Contains("fawzy-executive-charter") && d.RawContent.Contains("فوزي"), ct);

    public const string WelcomeText =
        "أهلاً يا ريس! أنا «فيروز»، النائبة التنفيذية بتاعتك ورئيسة فريق وكلاء PHAROSLINE. قولي «يا فيروز» في أي وقت وأنا معاك فوراً بتقاريرك الحقيقية وتفاصيل كل عميل في كل المشاريع!";

    internal async Task<FawzyConversation> GetOrCreateActiveConversationAsync(CancellationToken ct)
    {
        var conv = await db.FawzyConversations.OrderByDescending(c => c.LastActiveAt).FirstOrDefaultAsync(ct);
        if (conv is not null) return conv;

        var now = clock.UtcNow;
        conv = new FawzyConversation("المحادثة التنفيذية المستمرة مع فيروز", now);
        db.FawzyConversations.Add(conv);
        db.FawzyMessages.Add(new FawzyMessage(
            conv.Id,
            "Fawzy",
            "ar-EG",
            "Text",
            WelcomeText,
            """["knowledge/fawzy-executive-charter.md"]""",
            "fawzy-welcome"));
        conv.Touch(now, 1);
        await db.SaveChangesAsync(ct);
        return conv;
    }

    public static string BuildEgyptianSpokenMorningBrief(MorningBriefMetrics m)
    {
        var wsSummary = string.Join("، و", m.ByWorkspace.Select(w =>
            $"{w.NameAr} جاب {w.NewLeadsToday} النهاردة من إجمالي {w.TotalLeads}"));

        return $"صباح الفل يا ريس! أنا فيروز وجايبالك ملخص النهاردة على طول. " +
               $"النهاردة جبنا {m.NewLeadsTodayTotal} عملاء جداد: {wsSummary}. " +
               $"بعتنا {m.EmailsSentTodayTotal} إيميل و{m.AssistedTouchesTodayTotal} رسالة واتساب ومكالمات. " +
               $"في صندوق الرسائل فيه {m.UnreadInboxTotal} رسالة جديدة، منهم {m.HotRepliesTotal} فرصة سخنة مستنية ردك، " +
               $"وعندك {m.PendingOwnerDecisionsTotal} عملاء مستنيين قرارك، و{m.ApprovedPitchesTotal} عرض جاهز يتبعت، و{m.OpenDealsTotal} صفقة شغالة. " +
               $"ناديني بـ يا فيروز في أي وقت وقولّي عايز نبدأ بإيه!";
    }

    public static string DetectLanguage(string text, string? preferred)
    {
        if (!string.IsNullOrWhiteSpace(preferred) && preferred.StartsWith("en", StringComparison.OrdinalIgnoreCase))
            return "en";
        var hasArabic = text.Any(c => c is >= '\u0600' and <= '\u06FF');
        return hasArabic ? "ar-EG" : "en";
    }

    private static bool IsPureWakeGreeting(string text)
    {
        var norm = FawzyKnowledgeService.NormalizeText(text).Trim('!', '؟', '?', '.', ',', '،', ' ');
        return norm is "يا فيروز" or "فيروز" or "اهلا يا فيروز" or "ازيك يا فيروز" or "السلام عليكم يا فيروز"
            or "hey fairouz" or "hi fairouz" or "fairouz" or "hello fairouz";
    }

    private static FawzyLearnedMemorySuggestion? TryExtractDirectOwnerMemory(string text)
    {
        var norm = FawzyKnowledgeService.NormalizeCommand(text);
        var triggers = new[] { "احفظ عندك", "افتكر ان", "خلي بالك ان", "اعرف عني", "remember that", "save this rule" };
        if (!triggers.Any(t => norm.Contains(t, StringComparison.Ordinal))) return null;

        var key = $"owner.note.{DateTimeOffset.UtcNow:yyyyMMddHHmmss}";
        return new FawzyLearnedMemorySuggestion(FawzyMemoryCategories.OwnerPreference, key, text.Trim(), 5);
    }

    internal static FawzySuggestedAction? DetectDeterministicActionCard(
        string text,
        IReadOnlyList<FawzyPitchSnapshot> pendingPitches,
        bool globalPaused)
    {
        var norm = FawzyKnowledgeService.NormalizeCommand(text);
        var wsHint = FawzyKnowledgeService.DetectWorkspaceSlugHint(norm);

        if (ContainsAny(norm, "شغل الوكلاء", "شغل الوكيل", "هات عملاء", "جيب عملاء", "ابدا البحث", "run leads", "start pipeline"))
        {
            var title = wsHint is null ? "تشغيل الـ 3 وكلاء بالتوازي (Run Leads)" : $"تشغيل وكيل مساحة {wsHint} فقط";
            var desc = wsHint is null
                ? "هيتم إطلاق وكلاء PHAROSLINE وSuperMalaab وDentTag بالتوازي لجلب وفحص وتقييم عملاء جدد."
                : $"هيتم تشغيل وكيل جلب وفحص العملاء لمساحة {wsHint} فقط بمعزل تام.";
            return new FawzySuggestedAction(FawzyActionTypes.RunLeads, title, desc, wsHint, "{}");
        }

        if (ContainsAny(norm, "جهز العروض", "اعمل عروض", "ولد عروض", "توليد عروض", "generate pitches"))
        {
            return new FawzySuggestedAction(
                FawzyActionTypes.GenerateBatchPitches,
                "توليد العروض التقديمية والإيميلات للمؤهلين",
                "هيتم توليد إيميلات (≤150 كلمة) وعروض 8 شرائح لكل العملاء المؤهلين (>50%) من كتالوج الأسعار الرسمي.",
                wsHint,
                "{}");
        }

        if (ContainsAny(norm, "وقف الارسال", "شغل الارسال", "زر الطوارئ", "ايقاف الطوارئ", "kill switch", "pause sending"))
        {
            var nextPause = !ContainsAny(norm, "الغ", "شغل الارسال", "استئناف", "resume");
            if (nextPause != globalPaused)
            {
                return new FawzySuggestedAction(
                    FawzyActionTypes.ToggleGlobalKillSwitch,
                    nextPause ? "تفعيل زر إيقاف الطوارئ العام" : "إلغاء إيقاف الطوارئ واستئناف الإرسال",
                    nextPause ? "سيتم إيقاف كافة الإرسالات الفورية والمجدولة عبر المساحات الثلاث." : "سيعود الإرسال للعمل وفق بوابة SendingGate.",
                    null,
                    JsonSerializer.Serialize(new { paused = nextPause }));
            }
        }

        if (ContainsAny(norm, "درب نفسك", "حدث الملفات", "حدث المعرفه", "اعاده تدريب", "reindex", "train knowledge"))
        {
            return new FawzySuggestedAction(
                FawzyActionTypes.ReindexKnowledge,
                "إعادة تدريب فيروز على كل ملفات الشركة (RAG)",
                "فحص وإعادة فهرسة كل ملفات Markdown وبيانات المشاريع والأسعار لتحديث ذاكرة فيروز.",
                null,
                "{}");
        }

        if (ContainsAny(norm, "اعتمد العرض", "وافق علي العرض", "approve pitch") && pendingPitches.FirstOrDefault(p => p.Status == PitchStatuses.AwaitingApproval) is { } firstPending)
        {
            return new FawzySuggestedAction(
                FawzyActionTypes.ApprovePitch,
                $"اعتماد عرض «{firstPending.LeadBusinessName}»",
                $"تثبيت بصمة ContentHash واعتماد العرض التقديمي الخاص بـ {firstPending.LeadBusinessName} ({firstPending.WorkspaceSlug}).",
                firstPending.WorkspaceSlug,
                JsonSerializer.Serialize(new { pitchId = firstPending.PitchId }));
        }

        return null;
    }

    private static string? DetectSafeNavigationTarget(string text)
    {
        var norm = FawzyKnowledgeService.NormalizeCommand(text);
        if (ContainsAny(norm, "افتح صندوق الرسائل", "وريني الردود", "open inbox")) return "inbox";
        if (ContainsAny(norm, "افتح العروض", "وريني العروض", "open pitches")) return "pitches";
        if (ContainsAny(norm, "افتح الوكلاء", "افتح خط الوكلاء", "open pipeline")) return "pipeline";
        if (ContainsAny(norm, "افتح الخزنه", "افتح الاعدادات", "open settings")) return "settings";
        if (ContainsAny(norm, "افتح بانتظار قراري", "open pending")) return "pending";
        return null;
    }

    // Commands are normalised before matching ("الطوارئ" becomes "الطواري"), so the phrases must be too
    private static bool ContainsAny(string haystack, params string[] needles) =>
        needles.Any(n => haystack.Contains(FawzyKnowledgeService.NormalizeText(n), StringComparison.OrdinalIgnoreCase));

    private static List<string> SafeDeserializeStringList(string json)
    {
        try { return JsonSerializer.Deserialize<List<string>>(json) ?? []; }
        catch { return []; }
    }

    private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max] + "…";

    internal static FawzyMessageDto MapMessage(FawzyMessage m) => new(
        m.Id, m.Role, m.Language, m.InputMode, m.Content,
        SafeDeserializeStringList(m.CitedSourcesJson), m.ModelUsed, m.CreatedAt);

    private static FawzyActionCardDto MapCard(FawzyActionCard c) => new(
        c.Id, c.ActionType, c.TitleAr, c.DescriptionAr, c.WorkspaceSlug, c.PayloadJson,
        c.Status, c.ExecutionResultAr, c.DecidedAt, c.CreatedAt);

    private static FawzyMemoryDto MapMemory(FawzyMemoryEntry m) => new(
        m.Id, m.Category, m.Key, m.Content, m.Importance, m.Source, m.IsPinned, m.UpdatedAt);
}
