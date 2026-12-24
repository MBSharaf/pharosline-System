using Microsoft.EntityFrameworkCore;
using Pharos.Application.Common;
using Pharos.Domain.Common;
using Pharos.Domain.Crm;
using Pharos.Domain.Integrations;
using Pharos.Domain.Outreach;
using Pharos.Domain.Pitches;

namespace Pharos.Application.Outreach;

public sealed class OutreachService(
    IAppDbContext db,
    IWorkspaceContext workspaceContext,
    IEmailTransport emailTransport,
    ISecretProtector secretProtector,
    IAuditService auditService,
    IClock clock)
{
    public async Task<Result<WorkspaceOutreachSummaryDto>> GetWorkspaceOutreachSummaryAsync(Guid? pitchId, CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue)
            return Result<WorkspaceOutreachSummaryDto>.Failure("MISSING_WORKSPACE", "مساحة العمل غير محددة.");

        var ws = await db.Workspaces.AsNoTracking().FirstOrDefaultAsync(w => w.Id == wsId.Value, ct);
        var settings = await db.WorkspaceSettings.AsNoTracking().FirstOrDefaultAsync(s => s.WorkspaceId == wsId.Value, ct);
        if (ws is null || settings is null)
            return Result<WorkspaceOutreachSummaryDto>.Failure("WORKSPACE_NOT_FOUND", "مساحة العمل غير موجودة.");

        var globalPaused = await IsGlobalKillSwitchActiveAsync(ct);
        var emailAccount = await ResolveEmailAccountAsync(wsId.Value, null, ct);

        SendingQuotaDto? todayQuota = null;
        if (emailAccount is not null)
        {
            var dateKey = CairoTime.DateKey(clock.UtcNow);
            var existingQuota = await db.SendingQuotas.AsNoTracking()
                .FirstOrDefaultAsync(q => q.WorkspaceId == wsId.Value && q.AccountId == emailAccount.Id && q.DateCairo == dateKey, ct);
            var stage = await ComputeWarmUpStageAsync(wsId.Value, emailAccount.Id, ct);
            var cap = SendingGate.ComputeWarmUpDailyCap(stage, settings.DailySendLimit);

            todayQuota = new SendingQuotaDto(
                emailAccount.Id,
                emailAccount.DisplayName,
                emailAccount.HandleOrEmail,
                emailAccount.OwnerConfirmedAt.HasValue,
                dateKey,
                existingQuota?.WarmUpStage ?? stage,
                existingQuota?.DailyLimit ?? cap,
                existingQuota?.SentCount ?? 0,
                existingQuota?.BounceCount ?? 0,
                existingQuota?.ComplaintCount ?? 0,
                existingQuota?.BounceRatePercent ?? 0,
                existingQuota?.AutoPaused ?? false);
        }

        var seq = await db.OutreachSequences.AsNoTracking()
            .Include(s => s.Steps)
            .FirstOrDefaultAsync(s => s.WorkspaceId == wsId.Value && s.IsActive, ct);

        var stepDtos = seq?.Steps
            .OrderBy(s => s.StepOrder)
            .Select(s => new OutreachSequenceStepDto(s.StepOrder, s.DelayDays, s.PromptTemplate))
            .ToList() ?? [];

        var msgQuery = db.OutreachMessages.AsNoTracking().Where(m => m.WorkspaceId == wsId.Value);
        if (pitchId.HasValue)
        {
            var pvIds = await db.PitchVersions.AsNoTracking()
                .Where(v => v.WorkspaceId == wsId.Value && v.PitchId == pitchId.Value)
                .Select(v => v.Id)
                .ToListAsync(ct);
            msgQuery = msgQuery.Where(m => pvIds.Contains(m.PitchVersionId));
        }

        var messages = await msgQuery
            .OrderByDescending(m => m.CreatedAt)
            .Take(60)
            .ToListAsync(ct);

        var contactIds = messages.Select(m => m.ContactId).Distinct().ToList();
        var contactsMap = await db.LeadContacts.AsNoTracking()
            .Where(c => contactIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Value, ct);

        var msgDtos = messages.Select(m => MapMessageDto(m, contactsMap.GetValueOrDefault(m.ContactId, ""))).ToList();

        return Result<WorkspaceOutreachSummaryDto>.Success(new WorkspaceOutreachSummaryDto(
            ws.Id,
            ws.Slug,
            globalPaused,
            settings.SendingPaused,
            settings.CorporateOutreachEnabled,
            todayQuota,
            stepDtos,
            msgDtos));
    }

    public async Task<Result<OutreachSendResponseDto>> SendApprovedPitchEmailAsync(
        string actor,
        Guid pitchId,
        SendPitchEmailRequest request,
        string? idempotencyKeyHeader,
        string publicBaseUrl,
        CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue)
            return Result<OutreachSendResponseDto>.Failure("MISSING_WORKSPACE", "مساحة العمل غير محددة.");

        var now = clock.UtcNow;
        var idemKey = string.IsNullOrWhiteSpace(idempotencyKeyHeader)
            ? $"pitch:{pitchId:N}:step1:{CairoTime.DateKey(now)}:{Guid.NewGuid():N}"
            : idempotencyKeyHeader.Trim();

        // Idempotency check BEFORE any gate or external transport call (exact single delivery on crash/retry!)
        var existingByIdem = await db.OutreachMessages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.IdempotencyKey == idemKey, ct);
        if (existingByIdem is not null)
        {
            var existingContactVal = await db.LeadContacts.IgnoreQueryFilters().AsNoTracking()
                .Where(c => c.Id == existingByIdem.ContactId)
                .Select(c => c.Value)
                .FirstOrDefaultAsync(ct) ?? "";
            var existingDto = MapMessageDto(existingByIdem, existingContactVal);
            return Result<OutreachSendResponseDto>.Success(new OutreachSendResponseDto(
                Sent: existingByIdem.Status == OutreachStatuses.Sent,
                Deduplicated: true,
                BlockCode: existingByIdem.Status switch
                {
                    OutreachStatuses.Blocked => "PREVIOUSLY_BLOCKED",
                    OutreachStatuses.Sending => "DELIVERY_UNKNOWN",
                    _ => null
                },
                BlockReasonAr: existingByIdem.Status == OutreachStatuses.Sending
                    ? "الإرسال بدأ ونتيجته غير مؤكدة: راجع «المرسل» في الإيميل قبل المحاولة مرة أخرى."
                    : existingByIdem.BlockReason,
                Message: existingDto,
                FollowUpsScheduled: 0));
        }

        var pitch = await db.Pitches
            .Include(p => p.Versions)
            .ThenInclude(v => v.Presentation)
            .FirstOrDefaultAsync(p => p.Id == pitchId && p.WorkspaceId == wsId.Value, ct);
        if (pitch is null)
            return Result<OutreachSendResponseDto>.Failure("PITCH_NOT_FOUND", "العرض غير موجود في هذه المساحة.");

        var latestVersion = pitch.Versions.OrderByDescending(v => v.Version).FirstOrDefault();
        if (latestVersion is null)
            return Result<OutreachSendResponseDto>.Failure("PITCH_VERSION_MISSING", "لا توجد نسخة قابلة للإرسال في هذا العرض.");

        var lead = await db.Leads
            .Include(l => l.Contacts)
            .ThenInclude(c => c.Permissions)
            .FirstOrDefaultAsync(l => l.Id == pitch.LeadId && l.WorkspaceId == wsId.Value, ct);
        if (lead is null)
            return Result<OutreachSendResponseDto>.Failure("LEAD_NOT_FOUND", "العميل المحتمل غير موجود.");

        var contact = request.ContactId.HasValue
            ? lead.Contacts.FirstOrDefault(c => c.Id == request.ContactId.Value)
            : lead.Contacts.FirstOrDefault(c => c.Channel.Equals("Email", StringComparison.OrdinalIgnoreCase));
        if (contact is null)
            return Result<OutreachSendResponseDto>.Failure("EMAIL_CONTACT_REQUIRED", "لا يوجد بريد إلكتروني مسجل لهذا العميل المحتمل؛ استخدم المسار المساعد (واتساب/مكالمة).");

        var settings = await db.WorkspaceSettings.FirstOrDefaultAsync(s => s.WorkspaceId == wsId.Value, ct);
        var brand = await db.BrandProfiles.AsNoTracking().FirstOrDefaultAsync(b => b.WorkspaceId == wsId.Value, ct);
        if (settings is null || brand is null)
            return Result<OutreachSendResponseDto>.Failure("WORKSPACE_CONFIG_MISSING", "إعدادات أو هوية المساحة غير مكتملة.");

        var globalPaused = await IsGlobalKillSwitchActiveAsync(ct);
        var emailAccount = await ResolveEmailAccountAsync(wsId.Value, request.AccountId, ct);

        // Global SHA-256 suppression check across ALL workspaces
        var isSuppressed = await db.Suppressions.AsNoTracking()
            .AnyAsync(s => s.NormalizedHash == contact.NormalizedHash, ct);

        var activePermission = contact.Permissions
            .Where(p => p.RevokedAt == null)
            .OrderByDescending(p => p.GrantedAt)
            .FirstOrDefault();
        var permissionBasis = activePermission?.Basis ?? PermissionBases.None;

        var dateKey = CairoTime.DateKey(now);
        SendingQuota? quota = null;
        int warmUpStage = 1;
        int dailyCap = SendingGate.ComputeWarmUpDailyCap(1, settings.DailySendLimit);
        double bounceRate = 0;
        int complaints = 0;

        if (emailAccount is not null)
        {
            warmUpStage = await ComputeWarmUpStageAsync(wsId.Value, emailAccount.Id, ct);
            dailyCap = SendingGate.ComputeWarmUpDailyCap(warmUpStage, settings.DailySendLimit);
            quota = await db.SendingQuotas
                .FirstOrDefaultAsync(q => q.WorkspaceId == wsId.Value && q.AccountId == emailAccount.Id && q.DateCairo == dateKey, ct);
            if (quota is not null)
            {
                bounceRate = quota.BounceRatePercent;
                complaints = quota.ComplaintCount;
                dailyCap = Math.Min(dailyCap, quota.DailyLimit);
            }
        }

        // RFC 8058 One-Click Unsubscribe token + URL
        var rawUnsubToken = PitchContentHasher.GeneratePublicToken();
        var unsubTokenHash = PitchContentHasher.ComputeTokenHash(rawUnsubToken);
        var cleanBase = string.IsNullOrWhiteSpace(publicBaseUrl) ? "http://127.0.0.1:5080" : publicBaseUrl.TrimEnd('/');
        var unsubscribeUrl = $"{cleanBase}/api/public/u/{rawUnsubToken}";
        var senderEmail = !string.IsNullOrWhiteSpace(emailAccount?.HandleOrEmail)
            ? emailAccount.HandleOrEmail
            : brand.OfficialEmail;

        var gateInput = new SendingGateInput(
            GlobalKillSwitchPaused: globalPaused,
            WorkspaceKillSwitchPaused: settings.SendingPaused,
            AccountExistsAndConnected: emailAccount is not null && emailAccount.Status == ConnectionStatuses.Connected,
            AccountOwnerConfirmed: emailAccount?.OwnerConfirmedAt.HasValue == true,
            RecipientSuppressed: isSuppressed,
            PermissionBasis: permissionBasis,
            IsReplyToInbound: false,
            WorkspaceCorporateOutreachEnabled: settings.CorporateOutreachEnabled,
            IsAutomatedSequence: false, // Owner explicitly clicked send on this approved pitch
            SenderIdentityEmail: senderEmail,
            UnsubscribeUrl: unsubscribeUrl,
            DailySentCount: quota?.SentCount ?? 0,
            DailyWarmUpCap: dailyCap,
            RecentBounceRatePercent: bounceRate,
            RecentComplaintsCount: complaints,
            IsWithinWorkingHoursCairo: CairoTime.IsWithinWorkingHours(now),
            AllowOutsideWorkingHoursManualSend: request.AllowOutsideWorkingHoursManualSend,
            PitchStatus: pitch.Status,
            ApprovedContentHash: pitch.ApprovedContentHash,
            CurrentVersionContentHash: latestVersion.ContentHash);

        var decision = SendingGate.Evaluate(gateInput);

        var activeSeq = await db.OutreachSequences
            .Include(s => s.Steps)
            .FirstOrDefaultAsync(s => s.WorkspaceId == wsId.Value && s.IsActive, ct);

        var outreachMsg = new OutreachMessage(
            wsId.Value,
            latestVersion.Id,
            activeSeq?.Id,
            contact.Id,
            emailAccount?.Id,
            OutreachDeliveryModes.Automated,
            "Email",
            sequenceStep: 1,
            idempotencyKey: idemKey,
            permissionBasis: permissionBasis,
            approvedContentHash: pitch.ApprovedContentHash ?? latestVersion.ContentHash,
            scheduledAt: now,
            unsubscribeTokenHash: unsubTokenHash);

        db.OutreachMessages.Add(outreachMsg);

        if (!decision.Allowed)
        {
            outreachMsg.MarkBlocked(decision.BlockReasonAr ?? "مرفوض بواسطة SendingGate");
            await db.SaveChangesAsync(ct);
            await auditService.RecordAsync(wsId.Value, actor, "outreach.blocked", "OutreachMessage", outreachMsg.Id.ToString(),
                new { decision.BlockCode, decision.BlockReasonAr, pitchId, contact = contact.Value }, ct);

            return Result<OutreachSendResponseDto>.Success(new OutreachSendResponseDto(
                Sent: false,
                Deduplicated: false,
                BlockCode: decision.BlockCode,
                BlockReasonAr: decision.BlockReasonAr,
                Message: MapMessageDto(outreachMsg, contact.Value),
                FollowUpsScheduled: 0));
        }

        // Compose final body with interactive Presentation link + clear RFC 8058 Unsubscribe footer
        string? deckUrl = null;
        if (latestVersion.Presentation is not null)
        {
            try
            {
                var deckToken = secretProtector.Unprotect(latestVersion.Presentation.PublicTokenCipherText);
                deckUrl = $"{cleanBase}/p/{deckToken}";
            }
            catch { /* keep null if unreadable */ }
        }

        var fullBody = BuildOutboundPlainText(latestVersion.BodyContent, brand, deckUrl, unsubscribeUrl);
        var fullHtml = BuildOutboundHtml(latestVersion.Subject, latestVersion.BodyContent, brand, deckUrl, unsubscribeUrl);

        // Record the attempt first: a crash between sending and saving must never cause a second email.
        outreachMsg.MarkSending(unsubTokenHash);
        await db.SaveChangesAsync(ct);

        var sendResult = await emailTransport.SendEmailAsync(new EmailSendRequest(
            WorkspaceId: wsId.Value,
            AccountId: emailAccount!.Id,
            FromEmail: senderEmail,
            FromDisplayName: brand.DisplayName,
            ToEmail: contact.Value,
            Subject: latestVersion.Subject,
            PlainTextBody: fullBody,
            HtmlBody: fullHtml,
            UnsubscribeUrl: unsubscribeUrl,
            ReplyToThreadId: null,
            IdempotencyKey: idemKey), ct);

        if (!sendResult.Succeeded)
        {
            var err = sendResult.ErrorMessage ?? "تعذّر الإرسال عبر مزود البريد (راجع إعدادات Gmail SMTP أو Composio في الخزنة).";
            outreachMsg.MarkBlocked(err);
            await db.SaveChangesAsync(ct);
            await auditService.RecordAsync(wsId.Value, actor, "outreach.transport_failed", "OutreachMessage", outreachMsg.Id.ToString(),
                new { error = err, provider = sendResult.ProviderUsed }, ct);

            return Result<OutreachSendResponseDto>.Success(new OutreachSendResponseDto(
                Sent: false,
                Deduplicated: false,
                BlockCode: "TRANSPORT_FAILED",
                BlockReasonAr: err,
                Message: MapMessageDto(outreachMsg, contact.Value),
                FollowUpsScheduled: 0));
        }

        var threadId = string.IsNullOrWhiteSpace(sendResult.ExternalThreadId)
            ? $"pharos-thread-{outreachMsg.Id:N}"
            : sendResult.ExternalThreadId;

        outreachMsg.MarkSent(now, threadId, sendResult.ExternalMessageId);

        if (quota is null)
        {
            quota = new SendingQuota(wsId.Value, emailAccount.Id, dateKey, warmUpStage, dailyCap, now);
            db.SendingQuotas.Add(quota);
        }
        quota.RecordSent(now);

        if (lead.Stage != LeadStages.Replied)
            lead.UpdateStage(LeadStages.Contacted, now);

        // Create/append Unified Inbox Conversation thread so replies correlate cleanly
        var conv = await db.Conversations
            .FirstOrDefaultAsync(c => c.WorkspaceId == wsId.Value && c.ExternalThreadId == threadId, ct);
        if (conv is null)
        {
            conv = new Conversation(
                wsId.Value,
                lead.Id,
                emailAccount.Id,
                "Email",
                threadId,
                contact.Value,
                lead.BusinessName,
                latestVersion.Subject,
                now);
            db.Conversations.Add(conv);
        }
        conv.RecordOutbound(now);

        db.Messages.Add(new Message(
            wsId.Value,
            conv.Id,
            outreachMsg.Id,
            "Outbound",
            senderEmail,
            fullBody,
            sendResult.ExternalMessageId,
            now));

        // Schedule max 2 follow-ups (PRD O7: Day +3 & Day +7, Stop-on-Reply enabled)
        var followUpsScheduled = 0;
        if (request.ScheduleFollowUps && activeSeq is not null && activeSeq.MaxFollowUps > 0)
        {
            var followSteps = activeSeq.Steps
                .Where(s => s.StepOrder is >= 2 and <= 3)
                .OrderBy(s => s.StepOrder)
                .Take(Math.Min(2, activeSeq.MaxFollowUps))
                .ToList();

            foreach (var step in followSteps)
            {
                var fuIdem = $"{idemKey}:step{step.StepOrder}";
                var fuUnsubToken = PitchContentHasher.GeneratePublicToken();
                var fuMsg = new OutreachMessage(
                    wsId.Value,
                    latestVersion.Id,
                    activeSeq.Id,
                    contact.Id,
                    emailAccount.Id,
                    OutreachDeliveryModes.Automated,
                    "Email",
                    sequenceStep: step.StepOrder,
                    idempotencyKey: fuIdem,
                    permissionBasis: permissionBasis,
                    approvedContentHash: pitch.ApprovedContentHash!,
                    scheduledAt: now.AddDays(Math.Max(1, step.DelayDays)),
                    unsubscribeTokenHash: PitchContentHasher.ComputeTokenHash(fuUnsubToken));
                db.OutreachMessages.Add(fuMsg);
                followUpsScheduled++;
            }
        }

        await AppendDealActivityIfExistsAsync(wsId.Value, lead.Id, "EmailSent",
            $"تم إرسال العرض المعتمد عبر الإيميل إلى {contact.Value} ({sendResult.ProviderUsed ?? "Email"}).", actor, now, ct);

        await db.SaveChangesAsync(ct);
        await auditService.RecordAsync(wsId.Value, actor, "outreach.sent", "OutreachMessage", outreachMsg.Id.ToString(),
            new { pitchId, to = contact.Value, provider = sendResult.ProviderUsed, followUpsScheduled }, ct);

        return Result<OutreachSendResponseDto>.Success(new OutreachSendResponseDto(
            Sent: true,
            Deduplicated: false,
            BlockCode: null,
            BlockReasonAr: null,
            Message: MapMessageDto(outreachMsg, contact.Value),
            FollowUpsScheduled: followUpsScheduled));
    }

    public async Task<Result<OutreachMessageDto>> LogAssistedOutreachAsync(
        string actor,
        Guid pitchId,
        LogAssistedOutreachRequest request,
        CancellationToken ct)
    {
        var wsId = workspaceContext.CurrentWorkspaceId;
        if (!wsId.HasValue)
            return Result<OutreachMessageDto>.Failure("MISSING_WORKSPACE", "مساحة العمل غير محددة.");

        if (!AssistedOutcomes.All.Contains(request.Outcome ?? string.Empty))
            return Result<OutreachMessageDto>.Failure("INVALID_OUTCOME", "نتيجة التواصل غير صالحة.");

        var canonicalOutcome = AssistedOutcomes.All.First(o => o.Equals(request.Outcome, StringComparison.OrdinalIgnoreCase));
        var channel = string.IsNullOrWhiteSpace(request.Channel) ? "WhatsAppAssisted" : request.Channel.Trim();

        var globalPaused = await IsGlobalKillSwitchActiveAsync(ct);
        var settings = await db.WorkspaceSettings.AsNoTracking().FirstOrDefaultAsync(s => s.WorkspaceId == wsId.Value, ct);
        if (globalPaused || settings?.SendingPaused == true)
            return Result<OutreachMessageDto>.Failure("KILL_SWITCH_ACTIVE", "زر إيقاف الطوارئ مفعّل حالياً.");

        var pitch = await db.Pitches
            .Include(p => p.Versions)
            .FirstOrDefaultAsync(p => p.Id == pitchId && p.WorkspaceId == wsId.Value, ct);
        if (pitch is null)
            return Result<OutreachMessageDto>.Failure("PITCH_NOT_FOUND", "العرض غير موجود.");

        var latestVersion = pitch.Versions.OrderByDescending(v => v.Version).FirstOrDefault();
        if (latestVersion is null)
            return Result<OutreachMessageDto>.Failure("PITCH_VERSION_MISSING", "لا توجد نسخة للعرض.");

        var lead = await db.Leads
            .Include(l => l.Contacts)
            .Include(l => l.Links)
            .FirstOrDefaultAsync(l => l.Id == pitch.LeadId && l.WorkspaceId == wsId.Value, ct);
        if (lead is null)
            return Result<OutreachMessageDto>.Failure("LEAD_NOT_FOUND", "العميل غير موجود.");

        LeadContact? contact = null;
        if (request.ContactId.HasValue)
        {
            contact = lead.Contacts.FirstOrDefault(c => c.Id == request.ContactId.Value);
        }
        else if (channel.Contains("LinkedIn", StringComparison.OrdinalIgnoreCase))
        {
            contact = lead.Contacts.FirstOrDefault(c => c.Channel.Contains("LinkedIn", StringComparison.OrdinalIgnoreCase));
            if (contact is null)
            {
                var liLink = lead.Links.FirstOrDefault(k => k.Platform.Contains("LinkedIn", StringComparison.OrdinalIgnoreCase))?.Url;
                if (!string.IsNullOrWhiteSpace(liLink))
                {
                    contact = new LeadContact(wsId.Value, lead.Id, "Company", "LinkedIn", liLink);
                    db.LeadContacts.Add(contact);
                }
            }
        }
        else if (channel.Contains("Instagram", StringComparison.OrdinalIgnoreCase))
        {
            contact = lead.Contacts.FirstOrDefault(c => c.Channel.Contains("Instagram", StringComparison.OrdinalIgnoreCase));
            if (contact is null)
            {
                var igLink = lead.Links.FirstOrDefault(k => k.Platform.Contains("Instagram", StringComparison.OrdinalIgnoreCase))?.Url;
                if (!string.IsNullOrWhiteSpace(igLink))
                {
                    contact = new LeadContact(wsId.Value, lead.Id, "Company", "Instagram", igLink);
                    db.LeadContacts.Add(contact);
                }
            }
        }

        contact ??= lead.Contacts.FirstOrDefault(c => c.Channel.Contains("WhatsApp", StringComparison.OrdinalIgnoreCase) || c.Channel.Contains("Phone", StringComparison.OrdinalIgnoreCase))
                    ?? lead.Contacts.FirstOrDefault();

        if (contact is null)
        {
            contact = new LeadContact(wsId.Value, lead.Id, "Company", channel, lead.WebsiteDomain ?? lead.BusinessName);
            db.LeadContacts.Add(contact);
        }

        // Never bypass Global Suppression List even in Assisted mode!
        var isSuppressed = await db.Suppressions.AsNoTracking()
            .AnyAsync(s => s.NormalizedHash == contact.NormalizedHash, ct);
        if (isSuppressed)
            return Result<OutreachMessageDto>.Failure("RECIPIENT_SUPPRESSED", "هذا المستلم مدرج في قائمة المنع العالمية (Suppressions) — يُمنع التواصل معه.");

        var now = clock.UtcNow;
        var idemKey = $"assisted:{pitchId:N}:{channel}:{now.ToUnixTimeMilliseconds()}:{Guid.NewGuid():N}";
        var msg = new OutreachMessage(
            wsId.Value,
            latestVersion.Id,
            sequenceId: null,
            contactId: contact.Id,
            accountId: null,
            deliveryMode: OutreachDeliveryModes.Assisted,
            channel: channel,
            sequenceStep: 1,
            idempotencyKey: idemKey,
            permissionBasis: "AssistedManual",
            approvedContentHash: pitch.ApprovedContentHash ?? latestVersion.ContentHash,
            scheduledAt: now);

        msg.MarkAssistedCompleted(canonicalOutcome, request.Notes, now);
        db.OutreachMessages.Add(msg);

        var isPositiveReply = canonicalOutcome is AssistedOutcomes.Replied or AssistedOutcomes.Interested or AssistedOutcomes.QuoteRequested;
        if (isPositiveReply)
        {
            lead.UpdateStage(LeadStages.Replied, now);
            await CancelQueuedFollowUpsForContactAsync(wsId.Value, contact.Id, "توقفت المتابعة بعد تسجيل رد العميل عبر المسار المساعد.", ct);
        }
        else if (canonicalOutcome == AssistedOutcomes.NotInterested)
        {
            await CancelQueuedFollowUpsForContactAsync(wsId.Value, contact.Id, "تم تسجيل العميل كغير مهتم في المسار المساعد.", ct);
        }
        else if (lead.Stage != LeadStages.Replied)
        {
            lead.UpdateStage(LeadStages.Contacted, now);
        }

        // Reflect assisted touch inside Unified Inbox conversation log
        var threadKey = $"assisted:{channel}:{lead.Id:N}";
        var conv = await db.Conversations
            .FirstOrDefaultAsync(c => c.WorkspaceId == wsId.Value && c.ExternalThreadId == threadKey, ct);
        if (conv is null)
        {
            conv = new Conversation(wsId.Value, lead.Id, null, channel, threadKey, contact.Value, lead.BusinessName, $"تواصل مساعد ({channel}) — {lead.BusinessName}", now);
            db.Conversations.Add(conv);
        }
        var summaryText = $"[تواصل مساعد — {channel}] النتيجة: {canonicalOutcome}" +
                          (string.IsNullOrWhiteSpace(request.Notes) ? "" : $"\nملاحظات: {request.Notes.Trim()}");
        db.Messages.Add(new Message(wsId.Value, conv.Id, msg.Id, "Outbound", actor, summaryText, null, now));
        conv.RecordOutbound(now);

        await AppendDealActivityIfExistsAsync(wsId.Value, lead.Id, channel, summaryText, actor, now, ct);
        await db.SaveChangesAsync(ct);

        await auditService.RecordAsync(wsId.Value, actor, "outreach.assisted_logged", "OutreachMessage", msg.Id.ToString(),
            new { pitchId, channel, outcome = canonicalOutcome, contact = contact.Value }, ct);

        return Result<OutreachMessageDto>.Success(MapMessageDto(msg, contact.Value));
    }

    /// <summary>
    /// RFC 8058 One-Click Unsubscribe: immediately adds recipient SHA-256 hash to Global Suppressions
    /// across ALL 3 workspaces, revokes active ContactPermissions, and cancels all pending follow-ups.
    /// </summary>
    public async Task<Result<PublicUnsubscribeResultDto>> ProcessPublicUnsubscribeAsync(string rawToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
            return Result<PublicUnsubscribeResultDto>.Failure("INVALID_TOKEN", "رابط إلغاء الاشتراك غير صالح.");

        var tokenHash = PitchContentHasher.ComputeTokenHash(rawToken);
        var matchedMsg = await db.OutreachMessages
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.UnsubscribeTokenHash == tokenHash, ct);

        if (matchedMsg is null && await db.EmailCampaignLeads.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.UnsubscribeTokenHash == tokenHash || l.FollowUpTokenHash == tokenHash, ct) is { } person)
        {
            person.MarkStopped();
            var personHash = ContactNormalizer.ComputeHash("Email", person.Email);
            if (!await db.Suppressions.AnyAsync(s => s.Channel == "Email" && s.NormalizedHash == personHash, ct))
                db.Suppressions.Add(new Suppression("Email", person.Email, "RFC 8058 One-Click Unsubscribe", person.WorkspaceId));
            await db.SaveChangesAsync(ct);
            await auditService.RecordAsync(person.WorkspaceId, "public:unsubscribe", "campaign.stopped_by_recipient", "EmailCampaignLead", person.Code, null, ct);
            return Result<PublicUnsubscribeResultDto>.Success(new PublicUnsubscribeResultDto(true, "تم إيقاف رسائلنا إليك نهائياً.", 0));
        }

        if (matchedMsg is null)
            return Result<PublicUnsubscribeResultDto>.Failure("UNSUBSCRIBE_TOKEN_NOT_FOUND", "رابط إلغاء الاشتراك غير موجود أو تم استخدامه مسبقاً.");

        var contact = await db.LeadContacts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == matchedMsg.ContactId, ct);
        if (contact is null)
            return Result<PublicUnsubscribeResultDto>.Failure("CONTACT_NOT_FOUND", "بيانات المستلم غير موجودة.");

        var now = clock.UtcNow;

        // 1. Add to Global Suppression list across ALL 3 workspaces (idempotent)
        var alreadySuppressed = await db.Suppressions.AsNoTracking()
            .AnyAsync(s => s.Channel == contact.Channel && s.NormalizedHash == contact.NormalizedHash, ct);
        if (!alreadySuppressed)
        {
            db.Suppressions.Add(new Suppression(contact.Channel, contact.Value, "RFC 8058 One-Click Unsubscribe", matchedMsg.WorkspaceId));
        }

        // 2. Find ALL matching contacts across ALL 3 workspaces by NormalizedHash
        var allMatchingContactIds = await db.LeadContacts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.NormalizedHash == contact.NormalizedHash)
            .Select(c => c.Id)
            .ToListAsync(ct);

        // 3. Revoke active ContactPermissions across ALL workspaces
        var activePerms = await db.ContactPermissions
            .IgnoreQueryFilters()
            .Where(p => allMatchingContactIds.Contains(p.ContactId) && p.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var p in activePerms) p.Revoke(now);

        // 4. Cancel ALL Queued follow-up OutreachMessages across ALL workspaces
        var queuedMessages = await db.OutreachMessages
            .IgnoreQueryFilters()
            .Where(m => allMatchingContactIds.Contains(m.ContactId) && m.Status == OutreachStatuses.Queued)
            .ToListAsync(ct);
        foreach (var q in queuedMessages)
            q.MarkCancelled("تم إلغاء الاشتراك فوراً عبر رابط RFC 8058 One-Click Unsubscribe.");

        await db.SaveChangesAsync(ct);
        await auditService.RecordAsync(matchedMsg.WorkspaceId, "public:unsubscribe", "compliance.unsubscribe.one_click",
            "Suppression", contact.NormalizedHash[..12], new { channel = contact.Channel, cancelledFollowUps = queuedMessages.Count }, ct);

        return Result<PublicUnsubscribeResultDto>.Success(new PublicUnsubscribeResultDto(
            Unsubscribed: true,
            MessageAr: "تم إلغاء اشتراكك نهائياً من جميع رسائل PHAROSLINE والمشاريع التابعة لها بنجاح.",
            CancelledFollowUpsCount: queuedMessages.Count));
    }

    /// <summary>
    /// Scheduled Hangfire processor: dispatches due queued follow-ups ONLY if every SendingGate check passes
    /// and the lead has NOT replied (Stop-on-Reply).
    /// </summary>
    public async Task<int> ProcessDueFollowUpsAsync(string publicBaseUrl, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var globalPaused = await IsGlobalKillSwitchActiveAsync(ct);
        if (globalPaused) return 0;

        var dueMessages = await db.OutreachMessages
            .IgnoreQueryFilters()
            .Where(m => m.Status == OutreachStatuses.Queued && m.DeliveryMode == OutreachDeliveryModes.Automated && m.ScheduledAt <= now)
            .OrderBy(m => m.ScheduledAt)
            .Take(20)
            .ToListAsync(ct);

        var processed = 0;
        foreach (var msg in dueMessages)
        {
            var pv = await db.PitchVersions.IgnoreQueryFilters()
                .Include(v => v.Presentation)
                .FirstOrDefaultAsync(v => v.Id == msg.PitchVersionId, ct);
            if (pv is null) { msg.MarkCancelled("النسخة غير موجودة."); continue; }

            var pitch = await db.Pitches.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == pv.PitchId, ct);
            var lead = pitch is null ? null : await db.Leads.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.Id == pitch.LeadId, ct);
            var contact = await db.LeadContacts.IgnoreQueryFilters().Include(c => c.Permissions).FirstOrDefaultAsync(c => c.Id == msg.ContactId, ct);
            if (pitch is null || lead is null || contact is null) { msg.MarkCancelled("بيانات العرض غير مكتملة."); continue; }

            // Stop-on-Reply guard
            var hasInboundReply = await db.Messages.IgnoreQueryFilters()
                .AnyAsync(x => x.WorkspaceId == msg.WorkspaceId && x.Direction == "Inbound" &&
                               db.Conversations.IgnoreQueryFilters().Any(c => c.Id == x.ConversationId && c.LeadId == lead.Id), ct);
            if (hasInboundReply || lead.Stage == LeadStages.Replied)
            {
                msg.MarkCancelled("توقفت المتابعة التلقائية بعد رد العميل (Stop-on-Reply).");
                continue;
            }

            var settings = await db.WorkspaceSettings.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(s => s.WorkspaceId == msg.WorkspaceId, ct);
            var brand = await db.BrandProfiles.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(b => b.WorkspaceId == msg.WorkspaceId, ct);
            var account = await ResolveEmailAccountAsync(msg.WorkspaceId, msg.AccountId, ct);
            if (settings is null || brand is null) continue;

            var isSuppressed = await db.Suppressions.AsNoTracking().AnyAsync(s => s.NormalizedHash == contact.NormalizedHash, ct);
            if (isSuppressed)
            {
                msg.MarkCancelled("المستلم في قائمة المنع العالمية.");
                continue;
            }

            var activePerm = contact.Permissions.Where(p => p.RevokedAt == null).OrderByDescending(p => p.GrantedAt).FirstOrDefault();
            var dateKey = CairoTime.DateKey(now);
            var stage = account is null ? 1 : await ComputeWarmUpStageAsync(msg.WorkspaceId, account.Id, ct);
            var cap = SendingGate.ComputeWarmUpDailyCap(stage, settings.DailySendLimit);
            var quota = account is null ? null : await db.SendingQuotas.IgnoreQueryFilters()
                .FirstOrDefaultAsync(q => q.WorkspaceId == msg.WorkspaceId && q.AccountId == account.Id && q.DateCairo == dateKey, ct);

            var rawUnsub = PitchContentHasher.GeneratePublicToken();
            var cleanBase = string.IsNullOrWhiteSpace(publicBaseUrl) ? "http://127.0.0.1:5080" : publicBaseUrl.TrimEnd('/');
            var unsubUrl = $"{cleanBase}/api/public/u/{rawUnsub}";
            var senderEmail = !string.IsNullOrWhiteSpace(account?.HandleOrEmail) ? account.HandleOrEmail : brand.OfficialEmail;

            var decision = SendingGate.Evaluate(new SendingGateInput(
                GlobalKillSwitchPaused: false,
                WorkspaceKillSwitchPaused: settings.SendingPaused,
                AccountExistsAndConnected: account is not null && account.Status == ConnectionStatuses.Connected,
                AccountOwnerConfirmed: account?.OwnerConfirmedAt.HasValue == true,
                RecipientSuppressed: false,
                PermissionBasis: activePerm?.Basis ?? PermissionBases.None,
                IsReplyToInbound: false,
                WorkspaceCorporateOutreachEnabled: settings.CorporateOutreachEnabled,
                IsAutomatedSequence: true,
                SenderIdentityEmail: senderEmail,
                UnsubscribeUrl: unsubUrl,
                DailySentCount: quota?.SentCount ?? 0,
                DailyWarmUpCap: quota is not null ? Math.Min(cap, quota.DailyLimit) : cap,
                RecentBounceRatePercent: quota?.BounceRatePercent ?? 0,
                RecentComplaintsCount: quota?.ComplaintCount ?? 0,
                IsWithinWorkingHoursCairo: CairoTime.IsWithinWorkingHours(now),
                AllowOutsideWorkingHoursManualSend: false,
                PitchStatus: pitch.Status,
                ApprovedContentHash: pitch.ApprovedContentHash,
                CurrentVersionContentHash: pv.ContentHash));

            if (!decision.Allowed)
            {
                // Transient deferrals stay queued; hard compliance blocks mark blocked
                if (decision.BlockCode is not ("OUTSIDE_WORKING_HOURS" or "DAILY_WARMUP_CAP_REACHED"))
                    msg.MarkBlocked(decision.BlockReasonAr ?? "موقوف بواسطة SendingGate");
                continue;
            }

            var stepTemplate = await db.OutreachSequenceSteps.AsNoTracking()
                .Where(s => s.SequenceId == msg.SequenceId && s.StepOrder == msg.SequenceStep)
                .Select(s => s.PromptTemplate)
                .FirstOrDefaultAsync(ct) ?? "متابعة لطيفة بخصوص العرض التقديمي المرسل مؤخراً.";

            var fuBody = BuildOutboundPlainText($"مرحباً {lead.BusinessName}،\n\n{stepTemplate}", brand, null, unsubUrl);
            msg.MarkSending(PitchContentHasher.ComputeTokenHash(rawUnsub));
            await db.SaveChangesAsync(ct);

            var sendRes = await emailTransport.SendEmailAsync(new EmailSendRequest(
                msg.WorkspaceId, account!.Id, senderEmail, brand.DisplayName, contact.Value,
                $"متابعة: {pv.Subject}", fuBody, null, unsubUrl, null, msg.IdempotencyKey), ct);

            if (sendRes.Succeeded)
            {
                msg.MarkSent(now, sendRes.ExternalThreadId, sendRes.ExternalMessageId);
                if (quota is null)
                {
                    quota = new SendingQuota(msg.WorkspaceId, account.Id, dateKey, stage, cap, now);
                    db.SendingQuotas.Add(quota);
                }
                quota.RecordSent(now);
                processed++;
            }
            else
            {
                msg.MarkBlocked(sendRes.ErrorMessage ?? "تعذّر إرسال المتابعة.");
            }
            await db.SaveChangesAsync(ct);
        }

        await db.SaveChangesAsync(ct);
        return processed;
    }

    private async Task CancelQueuedFollowUpsForContactAsync(Guid workspaceId, Guid contactId, string reason, CancellationToken ct)
    {
        var queued = await db.OutreachMessages
            .IgnoreQueryFilters()
            .Where(m => m.WorkspaceId == workspaceId && m.ContactId == contactId && m.Status == OutreachStatuses.Queued)
            .ToListAsync(ct);
        foreach (var q in queued) q.MarkCancelled(reason);
    }

    private async Task AppendDealActivityIfExistsAsync(Guid workspaceId, Guid leadId, string activityType, string summary, string actor, DateTimeOffset now, CancellationToken ct)
    {
        var openDeal = await db.Deals
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.WorkspaceId == workspaceId && d.LeadId == leadId && d.Stage != DealStages.ClosedWon && d.Stage != DealStages.ClosedLost, ct);
        if (openDeal is not null)
        {
            db.DealActivities.Add(new DealActivity(workspaceId, openDeal.Id, activityType, summary, actor, now));
        }
    }

    private async Task<bool> IsGlobalKillSwitchActiveAsync(CancellationToken ct)
    {
        var setting = await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "GlobalSendingPaused", ct);
        return string.Equals(setting?.Value, "true", StringComparison.OrdinalIgnoreCase);
    }

    private async Task<ConnectedAccount?> ResolveEmailAccountAsync(Guid workspaceId, Guid? requestedAccountId, CancellationToken ct)
    {
        if (requestedAccountId.HasValue)
        {
            return await db.ConnectedAccounts.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(a => a.WorkspaceId == workspaceId && a.Id == requestedAccountId.Value, ct);
        }

        var accounts = await db.ConnectedAccounts.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.WorkspaceId == workspaceId &&
                        (a.Platform == "Gmail" || a.Platform == "Email" || a.Platform == "GmailSmtp"))
            .ToListAsync(ct);

        return accounts.FirstOrDefault(a => a.OwnerConfirmedAt.HasValue && a.Status == ConnectionStatuses.Connected)
            ?? accounts.FirstOrDefault();
    }

    private async Task<int> ComputeWarmUpStageAsync(Guid workspaceId, Guid accountId, CancellationToken ct)
    {
        var activeDays = await db.SendingQuotas
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(q => q.WorkspaceId == workspaceId && q.AccountId == accountId && q.SentCount > 0)
            .CountAsync(ct);

        return activeDays switch
        {
            < 7 => 1,
            < 14 => 2,
            < 21 => 3,
            _ => 4
        };
    }

    private static string BuildOutboundPlainText(string body, Domain.Workspaces.BrandProfile brand, string? deckUrl, string unsubscribeUrl)
    {
        var lines = new List<string> { body.Trim() };
        if (!string.IsNullOrWhiteSpace(deckUrl))
        {
            lines.Add($"\nالعرض التقديمي التفاعلي المخصص لكم:\n{deckUrl}");
        }
        lines.Add($"\n—\n{brand.DisplayName} | {brand.WebsiteUrl}\n{brand.OfficialEmail} | {brand.OfficialPhone}");
        lines.Add($"لإلغاء استقبال أي رسائل لاحقة فوراً بنقرة واحدة (RFC 8058): {unsubscribeUrl}");
        return string.Join("\n", lines);
    }

    private static string BuildOutboundHtml(string subject, string body, Domain.Workspaces.BrandProfile brand, string? deckUrl, string unsubscribeUrl)
    {
        var safeBody = System.Net.WebUtility.HtmlEncode(body).Replace("\n", "<br/>");
        var safeBrand = System.Net.WebUtility.HtmlEncode(brand.DisplayName);
        var safeSubject = System.Net.WebUtility.HtmlEncode(subject);
        var deckBlock = string.IsNullOrWhiteSpace(deckUrl)
            ? ""
            : $"""<p style="margin:20px 0;"><a href="{deckUrl}" style="display:inline-block;padding:10px 20px;border-radius:10px;background:{brand.PrimaryColorHex};color:#0B0C0E;font-weight:700;text-decoration:none;">عرض التقديم التفاعلي المخصص</a></p>""";

        return $"""
            <!doctype html>
            <html dir="rtl" lang="ar">
            <body style="font-family:Segoe UI,Tahoma,Arial,sans-serif;background:#F7F5F0;color:#111317;padding:24px;line-height:1.8;">
              <div style="max-width:620px;margin:0 auto;background:#ffffff;border-radius:16px;padding:28px;border:1px solid #e5e1d8;">
                <div style="font-size:12px;color:#64748b;margin-bottom:8px;">{safeBrand}</div>
                <h2 style="margin:0 0 16px;font-size:19px;">{safeSubject}</h2>
                <div style="font-size:15px;">{safeBody}</div>
                {deckBlock}
                <hr style="border:none;border-top:1px solid #eee;margin:24px 0 12px;"/>
                <div style="font-size:12px;color:#64748b;">
                  {safeBrand} • {System.Net.WebUtility.HtmlEncode(brand.WebsiteUrl)} • {System.Net.WebUtility.HtmlEncode(brand.OfficialPhone)}<br/>
                  <a href="{unsubscribeUrl}" style="color:#64748b;">إلغاء الاشتراك فوراً بنقرة واحدة (Unsubscribe)</a>
                </div>
              </div>
            </body>
            </html>
            """;
    }

    private static OutreachMessageDto MapMessageDto(OutreachMessage m, string contactValue) => new(
        m.Id,
        m.WorkspaceId,
        m.PitchVersionId,
        m.ContactId,
        contactValue,
        m.AccountId,
        m.DeliveryMode,
        m.Channel,
        m.SequenceStep,
        m.IdempotencyKey,
        m.Status,
        m.BlockReason,
        m.PermissionBasis,
        m.AssistedOutcome,
        m.AssistedNotes,
        m.ScheduledAt,
        m.SentAt,
        m.ExternalThreadId,
        m.CreatedAt);
}
