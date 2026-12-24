using Pharos.Domain.Crm;

namespace Pharos.Domain.Outreach;

public sealed record SendingGateInput(
    bool GlobalKillSwitchPaused,
    bool WorkspaceKillSwitchPaused,
    bool AccountExistsAndConnected,
    bool AccountOwnerConfirmed,
    bool RecipientSuppressed,
    string PermissionBasis,
    bool IsReplyToInbound,
    bool WorkspaceCorporateOutreachEnabled,
    bool IsAutomatedSequence,
    string? SenderIdentityEmail,
    string? UnsubscribeUrl,
    int DailySentCount,
    int DailyWarmUpCap,
    double RecentBounceRatePercent,
    int RecentComplaintsCount,
    bool IsWithinWorkingHoursCairo,
    bool AllowOutsideWorkingHoursManualSend,
    string PitchStatus,
    string? ApprovedContentHash,
    string CurrentVersionContentHash);

public sealed record SendingGateDecision(
    bool Allowed,
    string? BlockCode,
    string? BlockReasonAr)
{
    public static SendingGateDecision Allow() => new(true, null, null);
    public static SendingGateDecision Block(string code, string reasonAr) => new(false, code, reasonAr);
}

/// <summary>
/// 100% Deterministic C# Domain Gate (PRD Section 6 — Zero AI involvement).
/// No outbound automated email may leave PHAROSLINE Dashboards unless ALL 6 checks pass at send time.
/// </summary>
public static class SendingGate
{
    public const double MaxBounceRatePercent = 3.0;

    public static int ComputeWarmUpDailyCap(int warmUpStage, int workspaceConfiguredDailyLimit)
    {
        var stageCap = warmUpStage switch
        {
            <= 1 => 5,
            2 => 10,
            3 => 15,
            _ => 20
        };
        return Math.Max(1, Math.Min(stageCap, Math.Max(1, workspaceConfiguredDailyLimit)));
    }

    public static SendingGateDecision Evaluate(SendingGateInput input)
    {
        // Rule 1: Kill Switches (Global + Workspace) & Confirmed Connected Account
        if (input.GlobalKillSwitchPaused)
            return SendingGateDecision.Block("GLOBAL_KILL_SWITCH", "زر إيقاف الطوارئ العام مفعّل — جميع الإرسالات متوقفة.");
        if (input.WorkspaceKillSwitchPaused)
            return SendingGateDecision.Block("WORKSPACE_KILL_SWITCH", "زر إيقاف الطوارئ لهذه المساحة مفعّل — الإرسال متوقف.");
        if (!input.AccountExistsAndConnected || !input.AccountOwnerConfirmed)
            return SendingGateDecision.Block("ACCOUNT_NOT_CONFIRMED", "حساب البريد غير متصل أو لم يتم تأكيد هويته (Account Identity Lock).");

        // Rule 2: Global SHA-256 Suppression List (PDPL across ALL 3 workspaces)
        if (input.RecipientSuppressed)
            return SendingGateDecision.Block("RECIPIENT_SUPPRESSED", "المستلم مدرج في قائمة المنع العالمية (Suppressions) — يُمنع التواصل نهائياً.");

        // Rule 3: Egypt PDPL Law 151/2020 Permission Basis
        var basis = input.PermissionBasis ?? PermissionBases.None;
        if (basis == PermissionBases.None)
            return SendingGateDecision.Block("NO_PERMISSION_BASIS", "لا يوجد أساس تواصل قانوني (PermissionBasis = None) — يُمنع الإرسال الآلي؛ استخدم المسار المساعد فقط.");

        if (basis == PermissionBases.ExistingRelationship && input.IsAutomatedSequence)
            return SendingGateDecision.Block("EXISTING_REQUIRES_APPROVAL", "العلاقة القائمة لا تسمح بالإرسال الأوتوماتيكي الكامل — يتطلب موافقة يدوية.");

        if (basis == PermissionBases.CorporateChannel)
        {
            if (input.IsAutomatedSequence)
                return SendingGateDecision.Block("CORPORATE_NO_AUTOPILOT", "قنوات الشركات العامة لا تسمح بالإرسال الأوتوماتيكي — بموافقة المالك فقط.");
            if (!input.WorkspaceCorporateOutreachEnabled)
                return SendingGateDecision.Block("LEGAL_REVIEW_REQUIRED", "التواصل مع إيميلات الشركات العامة مقفول لحين توثيق رأي المحامي (قانون 151/2020) في إعدادات المساحة.");
        }

        if (basis == PermissionBases.ReviewedDecisionMaker && !input.WorkspaceCorporateOutreachEnabled)
            return SendingGateDecision.Block("LEGAL_REVIEW_REQUIRED", "مراسلة أصحاب القرار مقفولة لحين تسجيل رأي المحامي في إعدادات المشروع (قانون 151/2020).");

        if (basis == PermissionBases.InboundInitiated && input.IsAutomatedSequence && !input.IsReplyToInbound)
            return SendingGateDecision.Block("INBOUND_REPLY_ONLY", "أساس InboundInitiated يسمح بالرد في نفس الموضوع فقط.");

        // Rule 4: Sender Identity & RFC 8058 One-Click Unsubscribe Header/Link
        if (string.IsNullOrWhiteSpace(input.SenderIdentityEmail) || !input.SenderIdentityEmail.Contains('@'))
            return SendingGateDecision.Block("MISSING_SENDER_IDENTITY", "هوية المرسل الرسمية غير مكتملة.");
        if (string.IsNullOrWhiteSpace(input.UnsubscribeUrl))
            return SendingGateDecision.Block("MISSING_UNSUBSCRIBE_LINK", "رابط وهيدر إلغاء الاشتراك الفوري (RFC 8058) إلزامي لكل رسالة.");

        // Rule 5: Daily Warm-up Quota, Bounce/Complaint Circuit Breaker & Working Hours
        if (input.RecentComplaintsCount > 0)
            return SendingGateDecision.Block("SPAM_COMPLAINT_PAUSE", "تم إيقاف الإرسال تلقائياً بسبب تسجيل شكوى Spam — يرجى المراجعة.");
        if (input.RecentBounceRatePercent > MaxBounceRatePercent)
            return SendingGateDecision.Block("BOUNCE_RATE_EXCEEDED", $"نسبة ارتداد الرسائل ({input.RecentBounceRatePercent:F1}%) تجاوزت الحد الآمن 3% — تم الإيقاف تلقائياً.");
        if (input.DailySentCount >= input.DailyWarmUpCap)
            return SendingGateDecision.Block("DAILY_WARMUP_CAP_REACHED", $"تم الوصول للحد اليومي للتدفئة الآمنة ({input.DailySentCount}/{input.DailyWarmUpCap}) لحماية سمعة الإيميل.");
        if (!input.IsWithinWorkingHoursCairo && !input.AllowOutsideWorkingHoursManualSend)
            return SendingGateDecision.Block("OUTSIDE_WORKING_HOURS", "الإرسال المجدول مسموح داخل أوقات العمل بتوقيت القاهرة (09:00–19:00) فقط.");

        // Rule 6: Exact Approved ContentHash Match (Zero Tampering / Unreviewed Edits!)
        if (!string.Equals(input.PitchStatus, Pitches.PitchStatuses.Approved, StringComparison.Ordinal))
            return SendingGateDecision.Block("PITCH_NOT_APPROVED", "العرض لم يحصل على موافقة المالك بعد — لا يمكن الإرسال.");
        if (string.IsNullOrWhiteSpace(input.ApprovedContentHash) ||
            !string.Equals(input.ApprovedContentHash, input.CurrentVersionContentHash, StringComparison.Ordinal))
            return SendingGateDecision.Block("CONTENT_HASH_MISMATCH", "تم تعديل نص العرض بعد الموافقة (عدم تطابق ContentHash) — أعد الموافقة أولاً.");

        return SendingGateDecision.Allow();
    }
}
