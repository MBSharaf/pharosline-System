using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Application.Integrations;
using Pharos.Domain.Common;
using Pharos.Domain.Crm;
using Pharos.Domain.Integrations;
using Pharos.Domain.Outreach;
using Pharos.Domain.Pitches;

namespace Pharos.Application.Outreach;

public sealed class InboxService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    IInboxTriageAi triageAi,
    IEmailTransport emailTransport,
    IComposioSocialClient socialClient,
    ISecretProtector secretProtector,
    ILiveEventPublisher liveEvents,
    IAuditService auditService,
    IClock clock)
{
    public async Task<Result<ConversationDetailDto>> IngestInboundMessageAsync(
        Guid workspaceId,
        InboundReplyInput input,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.BodyText) || string.IsNullOrWhiteSpace(input.SenderAddress))
            return Result<ConversationDetailDto>.Failure("INVALID_INBOUND_MESSAGE", "عنوان المرسل ونص الرسالة مطلوبان.");

        // Webhook + 10-minute backup polling deduplication by ExternalMessageId
        if (!string.IsNullOrWhiteSpace(input.ExternalMessageId))
        {
            var extId = input.ExternalMessageId.Trim();
            var existingMsg = await db.Messages.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(m => m.WorkspaceId == workspaceId && m.ExternalMessageId == extId, ct);
            if (existingMsg is not null)
                return await GetConversationDetailAsync(existingMsg.ConversationId, ct);
        }

        var ws = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == workspaceId, ct);
        var brand = await db.BrandProfiles.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(b => b.WorkspaceId == workspaceId, ct);
        if (ws is null || brand is null)
            return Result<ConversationDetailDto>.Failure("WORKSPACE_NOT_FOUND", "مساحة العمل غير موجودة.");

        var now = clock.UtcNow;
        var platform = string.IsNullOrWhiteSpace(input.Platform) ? "Email" : input.Platform.Trim();
        var senderNormHash = ContactNormalizer.ComputeHash(platform == "Email" ? "Email" : "Phone", input.SenderAddress);

        // 1. Match Lead by explicit LeadId or by normalized sender contact hash inside this workspace
        Lead? lead = null;
        if (input.LeadId.HasValue)
        {
            lead = await db.Leads.IgnoreQueryFilters()
                .Include(l => l.Contacts)
                .FirstOrDefaultAsync(l => l.WorkspaceId == workspaceId && l.Id == input.LeadId.Value, ct);
        }

        if (lead is null)
        {
            var matchedContact = await db.LeadContacts.IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.WorkspaceId == workspaceId && c.NormalizedHash == senderNormHash, ct);
            if (matchedContact is not null)
            {
                lead = await db.Leads.IgnoreQueryFilters()
                    .Include(l => l.Contacts)
                    .FirstOrDefaultAsync(l => l.WorkspaceId == workspaceId && l.Id == matchedContact.LeadId, ct);
            }
        }

        // 2. Match existing Conversation by thread or by (workspace + lead + platform)
        var threadId = string.IsNullOrWhiteSpace(input.ExternalThreadId)
            ? $"inbound:{platform.ToLowerInvariant()}:{senderNormHash[..12]}"
            : input.ExternalThreadId.Trim();

        var conv = await db.Conversations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.WorkspaceId == workspaceId && c.ExternalThreadId == threadId, ct);

        if (conv is null && lead is not null)
        {
            conv = await db.Conversations.IgnoreQueryFilters()
                .OrderByDescending(c => c.LastMessageAt)
                .FirstOrDefaultAsync(c => c.WorkspaceId == workspaceId && c.LeadId == lead.Id && c.Platform == platform, ct);
        }

        if (conv is null)
        {
            conv = new Conversation(
                workspaceId,
                lead?.Id,
                input.AccountId,
                platform,
                threadId,
                input.SenderAddress,
                string.IsNullOrWhiteSpace(input.SenderName) ? (lead?.BusinessName ?? input.SenderAddress) : input.SenderName,
                string.IsNullOrWhiteSpace(input.Subject) ? $"رد من {lead?.BusinessName ?? input.SenderAddress}" : input.Subject,
                now);
            db.Conversations.Add(conv);
        }

        // Pull latest pitch summary for grounded AI triage + reply drafting
        string? prevPitchSummary = null;
        if (lead is not null)
        {
            var lastPv = await db.PitchVersions.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(v => v.WorkspaceId == workspaceId &&
                            db.Pitches.IgnoreQueryFilters().Any(p => p.Id == v.PitchId && p.LeadId == lead.Id))
                .OrderByDescending(v => v.CreatedAt)
                .FirstOrDefaultAsync(ct);
            if (lastPv is not null)
                prevPitchSummary = $"{lastPv.Subject} — {lastPv.BodyContent}";
        }

        // 3. AI Reply Triage + Drafted Reply (NEVER auto-sent!)
        var triage = await triageAi.TriageAndDraftReplyAsync(new InboxTriageInput(
            ws.Slug,
            ws.NameAr,
            brand.DisplayName,
            brand.ToneAr,
            lead?.BusinessName,
            lead?.Industry,
            platform,
            conv.Subject,
            input.BodyText,
            prevPitchSummary,
            input.RulesOnly), ct);

        // 4. Persist inbound message & update conversation state
        db.Messages.Add(new Message(
            workspaceId,
            conv.Id,
            outreachMessageId: null,
            direction: "Inbound",
            senderAddress: input.SenderAddress,
            bodyText: input.BodyText,
            externalMessageId: input.ExternalMessageId,
            sentOrReceivedAt: now));

        conv.RecordInbound(triage.Intent, triage.DraftReplyText, now);

        // 5. STOP-ON-REPLY (PRD O7): immediately cancel ALL queued follow-ups for this Lead/Contact!
        if (lead is not null)
        {
            var leadContactIds = lead.Contacts.Select(c => c.Id).ToList();
            if (leadContactIds.Count > 0)
            {
                var queuedFollowUps = await db.OutreachMessages.IgnoreQueryFilters()
                    .Where(m => m.WorkspaceId == workspaceId && leadContactIds.Contains(m.ContactId) && m.Status == OutreachStatuses.Queued)
                    .ToListAsync(ct);
                foreach (var q in queuedFollowUps)
                    q.MarkCancelled("توقفت المتابعة التلقائية فور وصول رد العميل (Stop-on-Reply).");
            }

            if (triage.Intent is not (ReplyIntents.Unsubscribe or ReplyIntents.AutoReply))
                lead.UpdateStage(LeadStages.Replied, now);
        }

        // 6. Auto-Suppress if recipient asked to Unsubscribe in reply text
        if (triage.Intent == ReplyIntents.Unsubscribe)
        {
            var channelForSup = platform == "Email" ? "Email" : platform;
            var existsSup = await db.Suppressions.AsNoTracking()
                .AnyAsync(s => s.Channel == channelForSup && s.NormalizedHash == senderNormHash, ct);
            if (!existsSup)
            {
                db.Suppressions.Add(new Suppression(channelForSup, input.SenderAddress, "Inbound Unsubscribe Reply", workspaceId));
            }
            var matchingContactIds = await db.LeadContacts.IgnoreQueryFilters()
                .Where(c => c.NormalizedHash == senderNormHash)
                .Select(c => c.Id)
                .ToListAsync(ct);
            var activePerms = await db.ContactPermissions.IgnoreQueryFilters()
                .Where(p => matchingContactIds.Contains(p.ContactId) && p.RevokedAt == null)
                .ToListAsync(ct);
            foreach (var p in activePerms) p.Revoke(now);
        }

        await db.SaveChangesAsync(ct);

        await auditService.RecordAsync(workspaceId, "inbox:ingest", "inbox.inbound_received", "Conversation", conv.Id.ToString(),
            new { platform, intent = triage.Intent, sender = input.SenderAddress, model = triage.ModelUsed }, ct);

        // 7. Broadcast live SignalR event so Unified Inbox & Sidebar badge update in real time!
        var preview = input.BodyText.Length > 120 ? input.BodyText[..120] + "…" : input.BodyText;
        await liveEvents.PublishInboxEventAsync(new InboxMessageReceivedEventDto(
            workspaceId,
            ws.Slug,
            conv.Id,
            lead?.Id,
            platform,
            conv.ParticipantName,
            triage.Intent,
            preview,
            now), ct);

        return await GetConversationDetailAsync(conv.Id, ct);
    }

    public async Task<IReadOnlyList<ConversationListItemDto>> ListConversationsAsync(
        string? workspaceSlug,
        string? intentFilter,
        bool unreadOnly,
        CancellationToken ct,
        string? platformFilter = null)
    {
        var workspaces = await db.Workspaces.AsNoTracking().ToDictionaryAsync(w => w.Id, ct);
        var now = clock.UtcNow;

        Guid? filterWsId = null;
        if (!string.IsNullOrWhiteSpace(workspaceSlug))
        {
            var slugNorm = workspaceSlug.Trim().ToLowerInvariant();
            var matchWs = workspaces.Values.FirstOrDefault(w => w.Slug == slugNorm);
            if (matchWs is null) return [];
            filterWsId = matchWs.Id;
        }

        var query = db.Conversations.IgnoreQueryFilters().AsNoTracking().AsQueryable();
        if (filterWsId.HasValue)
            query = query.Where(c => c.WorkspaceId == filterWsId.Value);
        if (!string.IsNullOrWhiteSpace(intentFilter) && !intentFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
            query = query.Where(c => c.Intent == intentFilter);
        if (!string.IsNullOrWhiteSpace(platformFilter) && !platformFilter.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            var pf = platformFilter.Trim();
            if (pf.Equals("WhatsApp", StringComparison.OrdinalIgnoreCase))
                query = query.Where(c => c.Platform == "WhatsApp" || c.Platform == "WhatsAppAssisted");
            else if (pf.Equals("LinkedIn", StringComparison.OrdinalIgnoreCase))
                query = query.Where(c => c.Platform == "LinkedIn" || c.Platform == "LinkedInAssisted");
            else if (pf.Equals("Instagram", StringComparison.OrdinalIgnoreCase))
                query = query.Where(c => c.Platform == "Instagram" || c.Platform == "InstagramAssisted");
            else
                query = query.Where(c => c.Platform == pf);
        }
        if (unreadOnly)
            query = query.Where(c => c.UnreadCount > 0);

        var conversations = await query
            .OrderByDescending(c => c.LastMessageAt)
            .Take(100)
            .ToListAsync(ct);

        if (conversations.Count == 0) return [];

        var convIds = conversations.Select(c => c.Id).ToList();
        var leadIds = conversations.Where(c => c.LeadId.HasValue).Select(c => c.LeadId!.Value).Distinct().ToList();

        var leadsMap = await db.Leads.IgnoreQueryFilters().AsNoTracking()
            .Where(l => leadIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.BusinessName, ct);

        var latestMessages = await db.Messages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => convIds.Contains(m.ConversationId))
            .OrderByDescending(m => m.SentOrReceivedAt)
            .ToListAsync(ct);

        var previewByConv = latestMessages
            .GroupBy(m => m.ConversationId)
            .ToDictionary(g => g.Key, g =>
            {
                var body = g.First().BodyText;
                return body.Length > 130 ? body[..130] + "…" : body;
            });

        return conversations.Select(c =>
        {
            var ws = workspaces.GetValueOrDefault(c.WorkspaceId);
            return new ConversationListItemDto(
                c.Id,
                c.WorkspaceId,
                ws?.Slug ?? "pharosline",
                ws?.NameAr ?? "PHAROSLINE",
                ws?.AccentHex ?? "#DD9933",
                c.LeadId,
                c.LeadId.HasValue ? leadsMap.GetValueOrDefault(c.LeadId.Value) : null,
                c.Platform,
                c.ParticipantAddress,
                c.ParticipantName,
                c.Subject,
                c.Intent,
                c.Status,
                c.DraftReplyText,
                c.UnreadCount,
                previewByConv.GetValueOrDefault(c.Id, ""),
                c.LastMessageAt,
                c.LastInboundAt,
                c.MetaWindowExpiresAt,
                c.IsMetaWindowExpired(now),
                c.GetMetaWindowRemainingSeconds(now));
        }).ToList();
    }

    public async Task<Result<ConversationDetailDto>> GetConversationDetailAsync(Guid conversationId, CancellationToken ct)
    {
        var conv = await db.Conversations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.Id == conversationId, ct);
        if (conv is null)
            return Result<ConversationDetailDto>.Failure("CONVERSATION_NOT_FOUND", "المحادثة غير موجودة.");

        if (conv.UnreadCount > 0)
        {
            conv.MarkRead();
            await db.SaveChangesAsync(ct);
        }

        var ws = await db.Workspaces.AsNoTracking().FirstAsync(w => w.Id == conv.WorkspaceId, ct);
        var msgs = await db.Messages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.ConversationId == conv.Id)
            .OrderBy(m => m.SentOrReceivedAt)
            .Select(m => new MessageDto(m.Id, m.Direction, m.SenderAddress, m.BodyText, m.ExternalMessageId, m.SentOrReceivedAt))
            .ToListAsync(ct);

        ConversationLeadContextDto? leadCtx = null;
        if (conv.LeadId.HasValue)
        {
            var lead = await db.Leads.IgnoreQueryFilters().AsNoTracking()
                .Include(l => l.Contacts)
                .Include(l => l.Links)
                .FirstOrDefaultAsync(l => l.Id == conv.LeadId.Value, ct);
            if (lead is not null)
            {
                // Fetch Presentation Views telemetry for this lead's latest pitch presentation!
                var latestPres = await db.Presentations.IgnoreQueryFilters().AsNoTracking()
                    .Include(pr => pr.Views)
                    .Where(pr => pr.WorkspaceId == conv.WorkspaceId &&
                                 db.PitchVersions.IgnoreQueryFilters().Any(v => v.Id == pr.PitchVersionId &&
                                     db.Pitches.IgnoreQueryFilters().Any(p => p.Id == v.PitchId && p.LeadId == lead.Id)))
                    .OrderByDescending(pr => pr.CreatedAt)
                    .FirstOrDefaultAsync(ct);

                var maxSlide = latestPres?.Views.Count > 0 ? latestPres.Views.Max(v => v.MaxSlideReached) : 0;
                DateTimeOffset? lastViewed = latestPres?.Views.Count > 0 ? latestPres.Views.Max(v => v.ViewedAt) : null;

                leadCtx = new ConversationLeadContextDto(
                    lead.Id,
                    lead.BusinessName,
                    lead.Industry,
                    lead.City,
                    lead.Stage,
                    lead.CurrentScore,
                    lead.WebsiteUrl,
                    lead.Contacts.Select(c => $"{c.Channel}: {c.Value}").ToList(),
                    lead.Links.Select(k => new KeyValuePair<string, string>(k.Platform, k.Url)).ToList(),
                    latestPres?.Title,
                    latestPres?.ViewCount ?? 0,
                    maxSlide,
                    lastViewed);
            }
        }

        var lastPreview = msgs.LastOrDefault()?.BodyText ?? "";
        if (lastPreview.Length > 130) lastPreview = lastPreview[..130] + "…";

        var now = clock.UtcNow;
        var summary = new ConversationListItemDto(
            conv.Id,
            conv.WorkspaceId,
            ws.Slug,
            ws.NameAr,
            ws.AccentHex,
            conv.LeadId,
            leadCtx?.BusinessName,
            conv.Platform,
            conv.ParticipantAddress,
            conv.ParticipantName,
            conv.Subject,
            conv.Intent,
            conv.Status,
            conv.DraftReplyText,
            conv.UnreadCount,
            lastPreview,
            conv.LastMessageAt,
            conv.LastInboundAt,
            conv.MetaWindowExpiresAt,
            conv.IsMetaWindowExpired(now),
            conv.GetMetaWindowRemainingSeconds(now));

        return Result<ConversationDetailDto>.Success(new ConversationDetailDto(summary, msgs, leadCtx));
    }

    public async Task<Result<ConversationDetailDto>> SendOwnerApprovedReplyAsync(
        string actor,
        Guid conversationId,
        SendInboxReplyRequest request,
        CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue)
            return Result<ConversationDetailDto>.Failure("MISSING_WORKSPACE", "مساحة العمل غير محددة.");
        if (string.IsNullOrWhiteSpace(request.BodyText))
            return Result<ConversationDetailDto>.Failure("REPLY_EMPTY", "نص الرد مطلوب.");

        var globalSetting = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "GlobalSendingPaused", ct);
        var wsSettings = await db.WorkspaceSettings.AsNoTracking().FirstOrDefaultAsync(s => s.WorkspaceId == wsId.Value, ct);
        if (string.Equals(globalSetting?.Value, "true", StringComparison.OrdinalIgnoreCase) || wsSettings?.SendingPaused == true)
            return Result<ConversationDetailDto>.Failure("KILL_SWITCH_ACTIVE", "زر إيقاف الطوارئ مفعّل — لا يمكن إرسال ردود حالياً.");

        var conv = await db.Conversations.FirstOrDefaultAsync(c => c.Id == conversationId && c.WorkspaceId == wsId.Value, ct);
        if (conv is null)
            return Result<ConversationDetailDto>.Failure("CONVERSATION_NOT_FOUND", "المحادثة غير موجودة في هذه المساحة.");

        var participantHash = ContactNormalizer.ComputeHash(conv.Platform == "Email" ? "Email" : "Phone", conv.ParticipantAddress);
        var isSuppressed = await db.Suppressions.AsNoTracking().AnyAsync(s => s.NormalizedHash == participantHash, ct);
        if (isSuppressed)
            return Result<ConversationDetailDto>.Failure("RECIPIENT_SUPPRESSED", "هذا المستلم في قائمة المنع العالمية (Suppressions) — يُمنع الرد عليه.");

        var brand = await db.BrandProfiles.AsNoTracking().FirstAsync(b => b.WorkspaceId == wsId.Value, ct);
        var now = clock.UtcNow;
        string? extMsgId = null;
        string senderLabel = brand.OfficialEmail;

        if (conv.Platform.Equals("Email", StringComparison.OrdinalIgnoreCase) && !request.ManualAssistedOnly)
        {
            var replySend = await emailTransport.SendEmailAsync(new EmailSendRequest(
                wsId.Value,
                conv.AccountId,
                brand.OfficialEmail,
                brand.DisplayName,
                conv.ParticipantAddress,
                conv.Subject.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? conv.Subject : $"Re: {conv.Subject}",
                request.BodyText.Trim(),
                null,
                null,
                conv.ExternalThreadId,
                $"reply:{conv.Id:N}:{now.ToUnixTimeMilliseconds()}"), ct);

            if (!replySend.Succeeded)
                return Result<ConversationDetailDto>.Failure("TRANSPORT_FAILED",
                    replySend.ErrorMessage ?? "تعذّر إرسال الرد عبر البريد — أضف Gmail SMTP في الخزنة أو سجّله كرد يدوي مساعد.");

            extMsgId = replySend.ExternalMessageId;
        }
        else if (conv.RequiresMeta24HourWindow() && !request.ManualAssistedOnly)
        {
            // 1. Strict Meta 24-Hour Messaging Window Rule (Facebook & Instagram)
            if (conv.IsMetaWindowExpired(now))
            {
                return Result<ConversationDetailDto>.Failure(
                    "META_24H_WINDOW_EXPIRED",
                    "انتهت نافذة الـ 24 ساعة الخاصة بـ Meta (Facebook/Instagram) — لا يمكن إرسال رد مباشر بعد 24 ساعة من آخر رسالة واردة من العميل. يمكنك تسجيل متابعة يدوية أو انتظار رد جديد.");
            }

            // 2. Account Identity Lock + Expiry Guard (strictly scoped to THIS workspace)
            var socialAccount = conv.AccountId.HasValue
                ? await db.ConnectedAccounts.FirstOrDefaultAsync(a => a.WorkspaceId == wsId.Value && a.Id == conv.AccountId.Value, ct)
                : await db.ConnectedAccounts
                    .OrderByDescending(a => a.OwnerConfirmedAt != null)
                    .ThenByDescending(a => a.Status == ConnectionStatuses.Connected)
                    .FirstOrDefaultAsync(a => a.WorkspaceId == wsId.Value && a.Platform == conv.Platform, ct);

            if (socialAccount is null)
            {
                return Result<ConversationDetailDto>.Failure(
                    "ACCOUNT_NOT_CONNECTED",
                    $"لا يوجد حساب {conv.Platform} مربوط في مساحة العمل هذه. اربط الحساب وأكّد هويته أولاً من تبويب «الحسابات والسوشيال».");
            }

            if (socialAccount.IsTokenExpired(now))
            {
                socialAccount.MarkExpired("انتهت صلاحية التوكن تلقائياً قبل إرسال الرد — يرجى إعادة الربط عبر Composio.", now);
                await db.SaveChangesAsync(ct);
                await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert(
                    "warning",
                    "ConnectionExpired",
                    $"انتهت صلاحية حساب {socialAccount.Platform} ({socialAccount.DisplayName}) — تعذّر إرسال الرد.",
                    wsId.Value,
                    now), ct);
                return Result<ConversationDetailDto>.Failure(
                    "ACCOUNT_EXPIRED",
                    $"حساب {socialAccount.Platform} ({socialAccount.DisplayName}) منتهي الصلاحية (Expired) — يرجى إعادة التوثيق عبر Composio أولاً.");
            }

            if (string.Equals(socialAccount.Status, ConnectionStatuses.Expired, StringComparison.OrdinalIgnoreCase))
            {
                return Result<ConversationDetailDto>.Failure(
                    "ACCOUNT_EXPIRED",
                    $"حساب {socialAccount.Platform} ({socialAccount.DisplayName}) منتهي الصلاحية (Expired) — يرجى إعادة التوثيق عبر Composio أولاً.");
            }

            if (!socialAccount.OwnerConfirmedAt.HasValue || !string.Equals(socialAccount.Status, ConnectionStatuses.Connected, StringComparison.OrdinalIgnoreCase))
            {
                return Result<ConversationDetailDto>.Failure(
                    "ACCOUNT_NOT_CONFIRMED",
                    $"حساب {socialAccount.Platform} غير مؤكّد الهوية بعد (Account Identity Lock). اضغط «تأكيد الحساب» من تبويب السوشيال أولاً.");
            }

            // 3. Strict Workspace-Isolated Composio Credential
            var composioCred = await db.IntegrationCredentials.AsNoTracking()
                .FirstOrDefaultAsync(c => c.WorkspaceId == wsId.Value && c.Provider == CredentialProviders.Composio, ct);
            if (composioCred is null)
            {
                return Result<ConversationDetailDto>.Failure(
                    "COMPOSIO_KEY_MISSING",
                    "لم يتم حفظ مفتاح Composio مستقل لهذه المساحة في الخزنة بعد — أضفه أولاً أو سجّل الرد يدوياً.");
            }

            if (socialAccount.CredentialId.HasValue && socialAccount.CredentialId.Value != composioCred.Id)
            {
                var ownsBound = await db.IntegrationCredentials.AsNoTracking()
                    .AnyAsync(c => c.Id == socialAccount.CredentialId.Value && c.WorkspaceId == wsId.Value, ct);
                if (!ownsBound)
                    return Result<ConversationDetailDto>.Failure("CROSS_WORKSPACE_CREDENTIAL", "تم إيقاف الإرسال: مفتاح الحساب لا ينتمي لهذه المساحة.");
            }

            var apiKey = secretProtector.Unprotect(composioCred.CipherText);
            var socialRes = await socialClient.SendReplyAsync(
                apiKey,
                composioCred.EndpointUrl,
                socialAccount,
                conv.ParticipantAddress,
                conv.ExternalThreadId,
                request.BodyText.Trim(),
                ct);

            if (socialRes.TokenExpired)
            {
                socialAccount.MarkExpired(socialRes.ErrorMessage ?? "انتهت صلاحية رمز اتصال Composio.", now);
                await db.SaveChangesAsync(ct);
                await liveEvents.PublishOpsAlertAsync(new LiveOpsAlert(
                    "warning",
                    "ConnectionExpired",
                    $"رفض Composio الإرسال بسبب انتهاء صلاحية حساب {socialAccount.Platform} ({socialAccount.DisplayName}).",
                    wsId.Value,
                    now), ct);
                return Result<ConversationDetailDto>.Failure(
                    "ACCOUNT_EXPIRED",
                    socialRes.ErrorMessage ?? "انتهت صلاحية حساب السوشيال — يرجى إعادة الربط عبر Composio.");
            }

            if (!socialRes.Succeeded)
            {
                return Result<ConversationDetailDto>.Failure(
                    "SOCIAL_TRANSPORT_FAILED",
                    socialRes.ErrorMessage ?? $"تعذّر إرسال رد {conv.Platform} عبر Composio — يمكنك تسجيله كرد يدوي.");
            }

            extMsgId = socialRes.ExternalMessageId;
            senderLabel = socialAccount.HandleOrEmail ?? socialAccount.DisplayName;
        }

        db.Messages.Add(new Message(
            wsId.Value,
            conv.Id,
            outreachMessageId: null,
            direction: "Outbound",
            senderAddress: senderLabel,
            bodyText: request.BodyText.Trim(),
            externalMessageId: extMsgId,
            sentOrReceivedAt: now));

        conv.RecordOutbound(now);
        await db.SaveChangesAsync(ct);

        await auditService.RecordAsync(wsId.Value, actor, "inbox.reply.sent", "Conversation", conv.Id.ToString(),
            new { platform = conv.Platform, manualAssisted = request.ManualAssistedOnly }, ct);

        return await GetConversationDetailAsync(conv.Id, ct);
    }
}
