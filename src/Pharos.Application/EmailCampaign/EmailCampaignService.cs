using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Pharos.Application.Common;
using Pharos.Application.Notifications;
using Pharos.Application.Outreach;
using Pharos.Domain.Common;
using Pharos.Domain.Crm;
using Pharos.Domain.EmailCampaign;
using Pharos.Domain.Integrations;
using Pharos.Domain.Outreach;
using Pharos.Domain.Pitches;

namespace Pharos.Application.EmailCampaign;

/// <summary>
/// Sends the messages the team reviewed in its Google sheet, one at a time, and one follow-up to whoever does not answer.
/// It never sends while stopped, and no text here is written by or shown to a language model.
/// </summary>
public sealed partial class EmailCampaignService(
    IAppDbContext db,
    ITeamSheetReader sheets,
    ICampaignMailbox mailbox,
    IEmailTransport transport,
    InboxService inbox,
    IOwnerNotifier notifier,
    IAuditService audit,
    IClock clock,
    ILogger<EmailCampaignService> logger)
{
    public const string WorkspaceSlug = "yallabroker";
    private const string PushTag = "email-campaign";

    // The jobs and the owner's buttons touch the same rows; one server runs them all.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    // ---- page

    public async Task<EmailCampaignDto> GetAsync(Guid workspaceId, CancellationToken ct)
    {
        var state = await StateAsync(workspaceId, ct, create: false);
        var leads = await LeadsAsync(workspaceId, tracked: false, ct);
        var facts = await FactsAsync(workspaceId, leads, ct);
        return new EmailCampaignDto(
            state.IsRunning, state.StartedAt, state.StopReason, await BlockersAsync(state, ct),
            state.SheetSource, state.LastSyncAt, state.LastSyncError, state.LastChangeAt, state.LastChangeSummary,
            state.LastMailboxCheckAt, state.LastMailboxError, state.LastSentCode, facts.Next, facts.Numbers, Report(state, leads, facts),
            [.. leads.Where(l => l.InSheet || l.SentAt is not null).Select(Map)]);
    }

    private static CampaignLeadDto Map(EmailCampaignLead l) => new(
        l.Id, l.Code, l.Country, l.Company, l.PersonName, l.JobTitle, l.Department, l.Email, l.EmailStatus, l.Phone, l.LinkedIn, l.Website,
        l.Subject, l.Body, l.FollowUp, l.Review, l.IsApproved, l.ChangedAfterApproval, l.Status, l.SentAt, l.FollowUpDueAt, l.FollowUpSentAt, l.RepliedAt, l.LastError);

    // ---- owner's buttons

    public async Task<Result> StartAsync(string actor, Guid workspaceId, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var state = await StateAsync(workspaceId, ct);
            var blockers = await BlockersAsync(state, ct);
            if (blockers.Count > 0)
                return Result.Failure("CAMPAIGN_NOT_READY", "لسه ناقص: " + string.Join(" · ", blockers.Select(b => b.TextAr)));
            state.Start(clock.UtcNow);
            await db.SaveChangesAsync(ct);
            await audit.RecordAsync(workspaceId, actor, "campaign.started", "EmailCampaign", state.Id.ToString(), null, ct);
            return Result.Success();
        }
        finally { Gate.Release(); }
    }

    public async Task StopAsync(string actor, Guid workspaceId, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var state = await StateAsync(workspaceId, ct);
            state.Stop("إنت وقفتها.");
            await db.SaveChangesAsync(ct);
            await audit.RecordAsync(workspaceId, actor, "campaign.stopped", "EmailCampaign", state.Id.ToString(), null, ct);
        }
        finally { Gate.Release(); }
    }

    public async Task<Result> RetryAsync(string actor, Guid workspaceId, Guid id, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var lead = await db.EmailCampaignLeads.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.WorkspaceId == workspaceId && l.Id == id, ct);
            if (lead is null) return Result.Failure("NOT_FOUND", "الشخص ده مش موجود.");
            var result = lead.Retry();
            if (!result.IsSuccess) return result;
            await db.SaveChangesAsync(ct);
            await audit.RecordAsync(workspaceId, actor, "campaign.retry", "EmailCampaignLead", lead.Code, null, ct);
            return result;
        }
        finally { Gate.Release(); }
    }

    // ---- sheet

    public async Task SyncAsync(Guid workspaceId, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var state = await StateAsync(workspaceId, ct);
            try
            {
                var snapshot = await sheets.ReadAsync(workspaceId, ct);
                if (snapshot is null) return;
                var changes = await ApplySheetAsync(workspaceId, TeamSheetParser.Parse(snapshot), ct);
                state.RecordSync(snapshot.Live ? "google" : "file", changes, clock.UtcNow);
            }
            catch (SheetUnavailableException ex)
            {
                state.RecordSyncError(ex.Message);
            }
            await db.SaveChangesAsync(ct);
        }
        finally { Gate.Release(); }
    }

    private async Task<string?> ApplySheetAsync(Guid workspaceId, IReadOnlyList<SheetRow> rows, CancellationToken ct)
    {
        var known = (await LeadsAsync(workspaceId, tracked: true, ct)).ToDictionary(l => l.Code);
        int added = 0, approved = 0, edited = 0, heldBack = 0, removed = 0;
        foreach (var row in rows)
        {
            if (!known.TryGetValue(row.Code, out var lead))
            {
                lead = new EmailCampaignLead(workspaceId, row.Code);
                lead.Apply(row);
                db.EmailCampaignLeads.Add(lead);
                known.Add(row.Code, lead);
                added++;
                continue;
            }
            var (wasApproved, wasHeld) = (lead.IsApproved, lead.ChangedAfterApproval);
            if (!lead.Apply(row)) continue;
            if (lead.IsApproved && !wasApproved) approved++;
            else if (lead.ChangedAfterApproval && !wasHeld) heldBack++;
            else edited++;
        }
        var codes = rows.Select(r => r.Code).ToHashSet();
        foreach (var gone in known.Values.Where(l => l.InSheet && !codes.Contains(l.Code)))
        {
            gone.MarkMissing();
            removed++;
        }
        await LinkCompaniesAsync(workspaceId, [.. known.Values.Where(l => l.InSheet)], ct);

        List<string> parts = [];
        if (added > 0) parts.Add($"{added} شخص جديد");
        if (approved > 0) parts.Add($"{approved} رسالة اتراجعت");
        if (heldBack > 0) parts.Add($"{heldBack} رسالة اتعدلت بعد المراجعة ووقفت");
        if (edited > 0) parts.Add($"{edited} تعديل");
        if (removed > 0) parts.Add($"{removed} اتشالوا من الشيت");
        return parts.Count == 0 ? null : string.Join("، ", parts);
    }

    /// <summary>Every company of the sheet is also a normal lead, so replies, deals and the leads page work as usual.</summary>
    private async Task LinkCompaniesAsync(Guid workspaceId, List<EmailCampaignLead> people, CancellationToken ct)
    {
        var companies = await db.Leads.IgnoreQueryFilters().Include(l => l.Contacts).Include(l => l.Links)
            .Where(l => l.WorkspaceId == workspaceId).ToListAsync(ct);
        var byKey = companies.ToDictionary(l => l.DedupeKey);
        var byId = companies.ToDictionary(l => l.Id);

        foreach (var group in people.GroupBy(p => (p.Country, p.Company)))
        {
            var linked = group.FirstOrDefault(p => p.LeadId is not null)?.LeadId;
            if (linked is null || !byId.TryGetValue(linked.Value, out var company))
            {
                var website = group.Select(p => p.Website).FirstOrDefault(w => w.Length > 0);
                var created = new Lead(workspaceId, Clip(group.Key.Company, 200), "تطوير عقاري", Clip(group.Key.Country, 100), website,
                    group.Select(p => p.Phone).FirstOrDefault(p => p.Length > 0), "TeamSheet", "Email");
                // Two people can come from one website under two spellings of the company
                if (!byKey.TryGetValue(created.DedupeKey, out company))
                {
                    company = created;
                    company.UpdateStage(LeadStages.Queued, clock.UtcNow); // keeps the scout from writing its own pitch to them
                    db.Leads.Add(company);
                    byKey.Add(company.DedupeKey, company);
                    byId.Add(company.Id, company);
                }
            }
            foreach (var person in group)
            {
                if (person.LeadId != company.Id) person.LinkTo(company.Id);
                AddContact(company, "Person", "Email", person.Email, person.PersonName);
                AddContact(company, "Company", "Phone", person.Phone, null);
                if (person.LinkedIn.Length > 0 && company.Links.All(l => l.Url != person.LinkedIn))
                {
                    var link = new LeadLink(workspaceId, company.Id, "LinkedIn", person.LinkedIn, person.PersonName);
                    company.Links.Add(link);
                    db.LeadLinks.Add(link);
                }
            }
        }

        void AddContact(Lead company, string kind, string channel, string value, string? name)
        {
            if (value.Length == 0) return;
            var contact = new LeadContact(workspaceId, company.Id, kind, channel, value, name);
            if (company.Contacts.Any(c => c.NormalizedHash == contact.NormalizedHash)) return;
            company.Contacts.Add(contact);
            db.LeadContacts.Add(contact);
        }
    }

    // ---- sending

    /// <summary>Sends at most one message. The schedule calls it every few minutes, which also spreads the day's messages.</summary>
    /// <returns>The code of the person it wrote to, or null.</returns>
    public async Task<string?> SendNextAsync(Guid workspaceId, string publicBaseUrl, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var state = await StateAsync(workspaceId, ct);
            var now = clock.UtcNow;
            if (!state.IsRunning || !CampaignRules.IsSendingTime(CairoTime.ToCairo(now))) return null;
            if ((await BlockersAsync(state, ct)).Count > 0) return null;

            var settings = await db.WorkspaceSettings.IgnoreQueryFilters().AsNoTracking().FirstAsync(s => s.WorkspaceId == workspaceId, ct);
            var brand = await db.BrandProfiles.IgnoreQueryFilters().AsNoTracking().FirstAsync(b => b.WorkspaceId == workspaceId, ct);
            var account = (await AccountAsync(workspaceId, ct))!;
            var leads = await LeadsAsync(workspaceId, tracked: true, ct);
            var today = CairoTime.DateKey(now);
            var quota = await db.SendingQuotas.IgnoreQueryFilters().FirstOrDefaultAsync(q => q.WorkspaceId == workspaceId && q.AccountId == account.Id && q.DateCairo == today, ct);
            var limit = await DailyLimitAsync(workspaceId, account.Id, leads, today, ct);

            if (CampaignRules.TooManyBounces(leads.Count(l => l.SentAt is not null), leads.Count(l => l.BouncedAt is not null)))
            {
                await StopByItselfAsync(state, "إيميلات كتير رجعت من غير ما توصل. راجع العناوين الأول.", ct);
                return null;
            }

            foreach (var lead in Candidates(leads, now))
            {
                var hash = ContactNormalizer.ComputeHash("Email", lead.Email);
                if (await db.Suppressions.AsNoTracking().AnyAsync(s => s.NormalizedHash == hash, ct))
                {
                    lead.MarkStopped();
                    await db.SaveChangesAsync(ct);
                    continue;
                }

                var followUp = lead.Status == CampaignLeadStatuses.Sent;
                var token = PitchContentHasher.GeneratePublicToken();
                var unsubscribeUrl = $"{publicBaseUrl.TrimEnd('/')}/api/public/u/{token}";
                // The visible link opens a page: mail scanners that only fetch links must not unsubscribe people
                var stopPage = $"{publicBaseUrl.TrimEnd('/')}/u/{token}";
                var sender = string.IsNullOrWhiteSpace(account.HandleOrEmail) ? brand.OfficialEmail : account.HandleOrEmail;
                var decision = SendingGate.Evaluate(new SendingGateInput(
                    GlobalKillSwitchPaused: await GlobalPauseAsync(ct),
                    WorkspaceKillSwitchPaused: settings.SendingPaused,
                    AccountExistsAndConnected: account.Status == ConnectionStatuses.Connected,
                    AccountOwnerConfirmed: account.OwnerConfirmedAt.HasValue,
                    RecipientSuppressed: false,
                    PermissionBasis: PermissionBases.ReviewedDecisionMaker,
                    IsReplyToInbound: false,
                    WorkspaceCorporateOutreachEnabled: settings.CorporateOutreachEnabled,
                    IsAutomatedSequence: true,
                    SenderIdentityEmail: sender,
                    UnsubscribeUrl: unsubscribeUrl,
                    DailySentCount: quota?.SentCount ?? 0,
                    DailyWarmUpCap: limit,
                    RecentBounceRatePercent: 0, // one bounce in five is 20%; the campaign has its own rule above
                    RecentComplaintsCount: quota?.ComplaintCount ?? 0,
                    IsWithinWorkingHoursCairo: CairoTime.IsWithinWorkingHours(now),
                    AllowOutsideWorkingHoursManualSend: false,
                    PitchStatus: lead.Review == SheetReview.Approved ? PitchStatuses.Approved : lead.Review,
                    ApprovedContentHash: lead.ApprovedHash,
                    CurrentVersionContentHash: lead.ContentHash));
                if (!decision.Allowed) return null;

                // Saved first: a crash between sending and saving must never cause a second email.
                lead.MarkSending(followUp, PitchContentHasher.ComputeTokenHash(token));
                await db.SaveChangesAsync(ct);

                var text = followUp ? lead.FollowUp : lead.Body;
                var result = await transport.SendEmailAsync(new EmailSendRequest(
                    workspaceId, account.Id, sender, brand.DisplayName, lead.Email,
                    followUp ? $"Re: {lead.Subject}" : lead.Subject,
                    $"{text}\n\n—\nلإيقاف الرسائل: {stopPage}", Html(text, stopPage), unsubscribeUrl,
                    followUp ? lead.MessageId : null, $"campaign:{lead.Id:N}:{(followUp ? 2 : 1)}"), ct);

                if (!result.Succeeded)
                {
                    lead.MarkFailed(result.ErrorMessage ?? "تعذّر الإرسال.");
                    state.RecordFailure();
                    if (state.FailuresInARow >= 2)
                        await StopByItselfAsync(state, $"رسالتين ورا بعض ما اتبعتوش. {result.ErrorMessage}", ct);
                    await db.SaveChangesAsync(ct);
                    return null;
                }

                lead.MarkSent(followUp, result.ExternalMessageId, now);
                state.RecordSent(lead.Code);
                if (quota is null)
                {
                    quota = new SendingQuota(workspaceId, account.Id, today, 1, limit, now);
                    db.SendingQuotas.Add(quota);
                }
                quota.RecordSent(now);
                if (lead.LeadId is { } companyId && await db.Leads.IgnoreQueryFilters().FirstOrDefaultAsync(l => l.WorkspaceId == workspaceId && l.Id == companyId, ct) is { Stage: LeadStages.Queued } company)
                    company.UpdateStage(LeadStages.Contacted, now);
                await db.SaveChangesAsync(ct);
                await audit.RecordAsync(workspaceId, "system:campaign", followUp ? "campaign.follow_up_sent" : "campaign.sent", "EmailCampaignLead", lead.Code, null, ct);
                return lead.Code;
            }
            return null;
        }
        finally { Gate.Release(); }
    }

    /// <summary>Follow-ups that are due come first, then new people in the order of the sheet.</summary>
    private static IEnumerable<EmailCampaignLead> Candidates(IReadOnlyList<EmailCampaignLead> leads, DateTimeOffset now)
    {
        var written = leads.Where(l => l.Status != CampaignLeadStatuses.Waiting).Select(l => l.Email).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var open = leads.Where(l => l.InSheet && l.HasEmail && l.IsApproved).ToList();
        return open.Where(l => l.FollowUp.Length > 0 && l.FollowUpDueAt <= now).OrderBy(l => l.SentAt)
            .Concat(open.Where(l => l.Status == CampaignLeadStatuses.Waiting && l.Subject.Length > 0 && l.Body.Length > 0 && !written.Contains(l.Email)).OrderBy(l => l.Position));
    }

    private async Task StopByItselfAsync(EmailCampaignState state, string reason, CancellationToken ct)
    {
        state.Stop(reason);
        await db.SaveChangesAsync(ct);
        logger.LogWarning("Email campaign stopped itself: {Reason}", reason);
        notifier.Notify(new OwnerNotification("وقفت إرسال الإيميلات", reason, "/?open=campaign", PushTag, Urgent: true));
    }

    private static string Html(string text, string unsubscribeUrl)
    {
        var body = LinkRegex().Replace(WebUtility.HtmlEncode(text), m => $"<a href=\"{m.Value}\">{m.Value}</a>").Replace("\n", "<br>");
        return $"""<div dir="rtl" style="font-family:Tahoma,Arial,sans-serif;font-size:15px;line-height:1.8;color:#1b1f27">{body}<p style="margin-top:28px;font-size:12px;color:#6b7280"><a href="{unsubscribeUrl}" style="color:#6b7280">إيقاف الرسائل</a></p></div>""";
    }

    [GeneratedRegex(@"https?://[^\s<&]+")]
    private static partial Regex LinkRegex();

    // ---- replies

    public async Task CheckMailboxAsync(Guid workspaceId, CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        try
        {
            var state = await StateAsync(workspaceId, ct);
            var leads = (await LeadsAsync(workspaceId, tracked: true, ct)).Where(l => l.SentAt is not null || l.Status == CampaignLeadStatuses.Sending).ToList();
            var byAddress = leads.GroupBy(l => l.Email, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var byMessage = leads.SelectMany(l => new[] { (l.MessageId, l), (l.FollowUpMessageId, l) }).Where(x => x.Item1 is not null)
                .GroupBy(x => Bare(x.Item1!)).ToDictionary(g => g.Key, g => g.First().l);

            EmailCampaignLead? Find(string from, string subject, IReadOnlyList<string> references) =>
                byAddress.GetValueOrDefault(from)
                ?? references.Select(r => byMessage.GetValueOrDefault(Bare(r))).FirstOrDefault(l => l is not null)
                // An assistant answering from the same company
                ?? leads.FirstOrDefault(l => subject.Contains(l.Subject, StringComparison.OrdinalIgnoreCase) && Domain(l.Email) == Domain(from));

            IReadOnlyList<MailboxMessage>? mail;
            try
            {
                // Two days of overlap: messages already handled are recognised by their id
                var since = (state.LastMailboxCheckAt ?? clock.UtcNow).AddDays(-2);
                mail = await mailbox.ReadAsync(workspaceId, since,
                    h => h.IsDeliveryFailure ? leads.Count > 0 : Find(h.From, h.Subject, h.References) is not null, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "The campaign mailbox could not be read");
                state.RecordMailboxError("مقدرتش أقرا الجيميل. راجع كلمة مرور التطبيقات وإن IMAP شغال.");
                await db.SaveChangesAsync(ct);
                return;
            }
            if (mail is null) return;

            foreach (var message in mail.OrderBy(m => m.Date))
            {
                foreach (var address in message.FailedRecipients)
                    if (byAddress.TryGetValue(address, out var failed) && failed.BouncedAt is null && failed.RepliedAt is null)
                        failed.MarkBounced(clock.UtcNow);
                if (message.FailedRecipients.Count > 0 || message.IsAutomatic) continue;
                if (Find(message.From, message.Subject, message.References) is { } lead)
                    await RecordReplyAsync(workspaceId, lead, message, ct);
            }
            state.RecordMailboxCheck(clock.UtcNow);
            await db.SaveChangesAsync(ct);
        }
        finally { Gate.Release(); }
    }

    private async Task RecordReplyAsync(Guid workspaceId, EmailCampaignLead lead, MailboxMessage message, CancellationToken ct)
    {
        if (await db.Messages.IgnoreQueryFilters().AnyAsync(m => m.WorkspaceId == workspaceId && m.ExternalMessageId == message.MessageId, ct)) return;

        // Before anything else can fail: whoever answered never gets a follow-up
        lead.MarkReplied(clock.UtcNow);
        await db.SaveChangesAsync(ct);

        var text = WithoutQuote(message.Text);
        var saved = await inbox.IngestInboundMessageAsync(workspaceId, new InboundReplyInput(
            "Email", lead.MessageId ?? message.MessageId, message.From, message.FromName.Length > 0 ? message.FromName : lead.PersonName,
            message.Subject, text.Length > 0 ? text : "(رد من غير نص)", message.MessageId, lead.LeadId, RulesOnly: true), ct);
        if (saved.Value?.Summary.Intent == ReplyIntents.Unsubscribe)
        {
            await SuppressAsync(workspaceId, lead, "رد وطلب إيقاف الرسائل", ct);
            return;
        }
        notifier.Notify(new OwnerNotification("رد جديد على حملة الإيميلات", $"{lead.Company} ردوا على رسالتنا.", "/?open=inbox", $"campaign-reply-{lead.Code}", Urgent: true));
    }

    private async Task SuppressAsync(Guid workspaceId, EmailCampaignLead lead, string reason, CancellationToken ct)
    {
        lead.MarkStopped();
        var hash = ContactNormalizer.ComputeHash("Email", lead.Email);
        if (!await db.Suppressions.AnyAsync(s => s.Channel == "Email" && s.NormalizedHash == hash, ct))
            db.Suppressions.Add(new Suppression("Email", lead.Email, reason, workspaceId));
        await db.SaveChangesAsync(ct);
        await audit.RecordAsync(workspaceId, "public:unsubscribe", "campaign.stopped_by_recipient", "EmailCampaignLead", lead.Code, null, ct);
    }

    /// <summary>Our own message ends with "answer with the word stop", so the quoted part must not be read as the answer.</summary>
    public static string WithoutQuote(string text)
    {
        List<string> kept = [];
        foreach (var line in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (QuoteStartRegex().IsMatch(line)) break;
            if (!line.TrimStart().StartsWith('>')) kept.Add(line);
        }
        return string.Join('\n', kept).Trim();
    }

    [GeneratedRegex(@"^\s*(On .{5,200}wrote:|On .{5,80}\d{4}.*|.{0,200}كتب(ت)?( .{0,200})?:\s*$|في .{5,200}(كتب|كتبت)\b.*|-{3,}.*|_{10,}|From:\s.*|من:\s.*|\*From:\*.*|«يلا بروكر» منصة.*)", RegexOptions.IgnoreCase)]
    private static partial Regex QuoteStartRegex();

    private static string Bare(string messageId) => messageId.Trim().Trim('<', '>').ToLowerInvariant();
    private static string Domain(string email) => email[(email.IndexOf('@') + 1)..].Trim().ToLowerInvariant();

    // ---- morning report

    /// <summary>The owner's daily report. Null when there is no campaign to report on.</summary>
    public async Task<string?> MorningReportAsync(Guid workspaceId, CancellationToken ct)
    {
        var leads = await LeadsAsync(workspaceId, tracked: false, ct);
        if (leads.Count == 0) return null;
        return Report(await StateAsync(workspaceId, ct, create: false), leads, await FactsAsync(workspaceId, leads, ct));
    }

    public async Task SendMorningReportAsync(Guid workspaceId, CancellationToken ct)
    {
        if (await MorningReportAsync(workspaceId, ct) is { } report)
            notifier.Notify(new OwnerNotification("صباح الخير يا ريس، تقرير الإيميلات", report, "/?open=campaign", PushTag));
    }

    private sealed record Facts(CampaignNumbersDto Numbers, IReadOnlyList<CampaignNextDto> Next);

    private async Task<Facts> FactsAsync(Guid workspaceId, IReadOnlyList<EmailCampaignLead> leads, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = CairoTime.DateKey(now);
        var account = await AccountAsync(workspaceId, ct);
        var limit = account is null ? CampaignRules.FirstDailyLimit : await DailyLimitAsync(workspaceId, account.Id, leads, today, ct);
        var sentToday = leads.Count(l => OnDay(l.SentAt, today)) + leads.Count(l => OnDay(l.FollowUpSentAt, today));
        var queue = Candidates(leads, now).ToList();
        var open = leads.Where(l => l.InSheet).ToList();
        return new Facts(
            new CampaignNumbersDto(
                open.Count, open.Select(l => (l.Country, l.Company)).Distinct().Count(), open.Count(l => l.HasEmail), open.Count(l => l.IsApproved),
                queue.Count(l => l.Status == CampaignLeadStatuses.Waiting),
                open.Count(l => l.Review is not (SheetReview.Approved or SheetReview.NeedsEdit)), open.Count(l => l.Review == SheetReview.NeedsEdit), open.Count(l => l.ChangedAfterApproval),
                leads.Count(l => l.SentAt is not null), leads.Count(l => l.FollowUpSentAt is not null), leads.Count(l => l.RepliedAt is not null),
                leads.Count(l => l.BouncedAt is not null), leads.Count(l => l.Status == CampaignLeadStatuses.Stopped),
                leads.Count(l => l.Status is CampaignLeadStatuses.Failed or CampaignLeadStatuses.Sending), sentToday, limit,
                leads.SelectMany(l => new[] { l.SentAt, l.FollowUpSentAt }).Where(d => d is not null).Select(d => CairoTime.DateKey(d!.Value)).Distinct().Count()),
            [.. queue.Take(Math.Max(0, limit - sentToday)).Select(l => new CampaignNextDto(l.Code, l.Company, l.Status == CampaignLeadStatuses.Sent))]);
    }

    private string Report(EmailCampaignState state, IReadOnlyList<EmailCampaignLead> leads, Facts facts)
    {
        var now = clock.UtcNow;
        var cairo = CairoTime.ToCairo(now);
        var yesterday = CairoTime.DateKey(now.AddDays(-1));
        var n = facts.Numbers;
        List<string> lines = [];

        var newYesterday = leads.Count(l => OnDay(l.SentAt, yesterday));
        var followedYesterday = leads.Count(l => OnDay(l.FollowUpSentAt, yesterday));
        var answered = leads.Where(l => OnDay(l.RepliedAt, yesterday)).Select(l => l.Company).Distinct().ToList();
        lines.Add(newYesterday + followedYesterday == 0 ? "إمبارح: ما بعتناش حاجة." : $"إمبارح: بعتنا {newYesterday} رسالة جديدة و{followedYesterday} متابعة.");
        lines.Add(answered.Count == 0 ? "ردود إمبارح: مفيش." : $"ردود إمبارح: {answered.Count} ({string.Join("، ", answered.Take(5))}).");
        lines.Add($"من البداية: {n.Sent} رسالة، {n.FollowUpsSent} متابعة، {n.Replied} رد، {n.Bounced} رجعت.");
        if (state.LastSentCode is not null) lines.Add($"آخر واحد وقفنا عنده: {state.LastSentCode}.");

        if (!state.IsRunning)
            lines.Add(state.StopReason is null ? "الإرسال مقفول ومستني أمرك." : $"الإرسال واقف: {state.StopReason}");
        else if (cairo.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
            lines.Add("النهاردة إجازة، فمش هنبعت.");
        else if (facts.Next.Count == 0)
            lines.Add("النهاردة: مفيش رسايل متراجعة تتبعت.");
        else
            lines.Add($"النهاردة هنبعت {facts.Next.Count} من {n.DailyLimit}: {string.Join("، ", facts.Next.Take(5).Select(x => x.IsFollowUp ? $"{x.Company} (متابعة)" : x.Company))}{(facts.Next.Count > 5 ? " وغيرهم" : "")}.");

        lines.Add($"المراجعة: {n.ReadyToSend} جاهزة للإرسال، {n.NotReviewed} لسه، {n.NeedsEdit} محتاجة تعديل{(n.ChangedAfterApproval > 0 ? $"، و{n.ChangedAfterApproval} اتعدلت بعد المراجعة ومستنية تتراجع تاني" : "")}.");
        if (n.Failed > 0) lines.Add($"{n.Failed} رسالة وقفت على خطأ ومحتاجة تبص عليها.");
        if (state.LastSyncError is not null) lines.Add($"الشيت: {state.LastSyncError}");
        else if (state.LastChangeAt is { } changed && now - changed < TimeSpan.FromDays(1)) lines.Add($"جديد الشيت: {state.LastChangeSummary}.");
        if (state.LastMailboxError is not null) lines.Add(state.LastMailboxError);
        return string.Join('\n', lines);
    }

    private static bool OnDay(DateTimeOffset? moment, string dateKey) => moment is { } m && CairoTime.DateKey(m) == dateKey;

    // ---- shared

    /// <summary>Everything the owner still has to connect or fix. The campaign neither starts nor sends while one remains.</summary>
    private async Task<IReadOnlyList<CampaignBlockerDto>> BlockersAsync(EmailCampaignState state, CancellationToken ct)
    {
        var now = clock.UtcNow;
        List<CampaignBlockerDto> list = [];
        var settings = await db.WorkspaceSettings.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(s => s.WorkspaceId == state.WorkspaceId, ct);

        if (state.SheetSource != "google") list.Add(new("SHEET_NOT_CONNECTED", "الشيت لسه مش متوصل بمفتاح Google."));
        else if (state.LastSyncError is not null || now - state.LastSyncAt > CampaignRules.MaxSheetAge) list.Add(new("SHEET_STALE", state.LastSyncError ?? "الشيت ما اتقراش من أكتر من ساعة."));

        var hasMail = await db.IntegrationCredentials.AsNoTracking().AnyAsync(c => c.WorkspaceId == state.WorkspaceId && c.Provider == CredentialProviders.GmailSmtp, ct);
        var account = await AccountAsync(state.WorkspaceId, ct);
        if (!hasMail) list.Add(new("GMAIL_NOT_CONNECTED", "جيميل الشركة لسه مش متوصل في الخزنة."));
        else if (state.LastMailboxError is not null || state.LastMailboxCheckAt is null || now - state.LastMailboxCheckAt > CampaignRules.MaxMailboxAge)
            list.Add(new("MAILBOX_STALE", state.LastMailboxError ?? "لسه ما قريتش الردود من الجيميل. هجرّب خلال 10 دقايق."));
        if (account is null || account.OwnerConfirmedAt is null || account.Status != ConnectionStatuses.Connected)
            list.Add(new("ACCOUNT_NOT_CONFIRMED", "أكّد حساب الجيميل في «السوشيال والحسابات»."));

        if (settings?.CorporateOutreachEnabled != true) list.Add(new("LEGAL_REVIEW_REQUIRED", "سجّل رأي المحامي في إعدادات يلا بروكر."));
        if (settings?.SendingPaused == true || await GlobalPauseAsync(ct)) list.Add(new("KILL_SWITCH", "زر إيقاف الطوارئ شغال."));
        return list;
    }

    private async Task<int> DailyLimitAsync(Guid workspaceId, Guid accountId, IReadOnlyList<EmailCampaignLead> leads, string today, CancellationToken ct)
    {
        var days = await db.SendingQuotas.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(q => q.WorkspaceId == workspaceId && q.AccountId == accountId && q.SentCount > 0 && q.DateCairo != today, ct);
        return CampaignRules.DailyLimit(days, leads.Count(l => l.SentAt is not null), leads.Count(l => l.BouncedAt is not null));
    }

    private async Task<EmailCampaignState> StateAsync(Guid workspaceId, CancellationToken ct, bool create = true)
    {
        var state = await db.EmailCampaignStates.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.WorkspaceId == workspaceId, ct);
        if (state is not null) return state;
        state = new EmailCampaignState(workspaceId);
        if (!create) return state;
        db.EmailCampaignStates.Add(state);
        await db.SaveChangesAsync(ct);
        return state;
    }

    private async Task<List<EmailCampaignLead>> LeadsAsync(Guid workspaceId, bool tracked, CancellationToken ct)
    {
        var query = db.EmailCampaignLeads.IgnoreQueryFilters().Where(l => l.WorkspaceId == workspaceId).OrderBy(l => l.Position);
        return await (tracked ? query : query.AsNoTracking()).ToListAsync(ct);
    }

    private async Task<ConnectedAccount?> AccountAsync(Guid workspaceId, CancellationToken ct)
    {
        var accounts = await db.ConnectedAccounts.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.WorkspaceId == workspaceId && (a.Platform == "Gmail" || a.Platform == "Email" || a.Platform == "GmailSmtp")).ToListAsync(ct);
        return accounts.FirstOrDefault(a => a.OwnerConfirmedAt.HasValue && a.Status == ConnectionStatuses.Connected) ?? accounts.FirstOrDefault();
    }

    private async Task<bool> GlobalPauseAsync(CancellationToken ct) =>
        string.Equals((await db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "GlobalSendingPaused", ct))?.Value, "true", StringComparison.OrdinalIgnoreCase);

    private static string Clip(string text, int max) => text.Length > max ? text[..max] : text;
}
