# مخطط قاعدة البيانات الكامل — ERD: PHAROSLINE Dashboards (v2.0)

**الإصدار:** 2.0 · **التاريخ:** 16 ديسمبر 2026 · **الحالة:** بانتظار موافقتك قبل بدء التطوير  
**المحرك:** SQL Server (مع EF Core)

---

## 1. القواعد الهندسية العامة لقاعدة البيانات

- **المفاتيح والأنواع:** كل مفتاح أساسي `Id` من نوع `uniqueidentifier` (UUID v7 متسلسل لتحسين فهرسة SQL Server). جميع التواريخ `datetimeoffset` بـ UTC. المبالغ المالية `decimal(18,2)` مع `CurrencyCode` (`EGP`/`USD`). تكاليف الـ AI بدقة `decimal(18,6)` بالدولار.
- **العزل الصارم 🔒:** كل جدول خاص بمساحة يحمل `WorkspaceId NOT NULL` + قيد `UNIQUE (WorkspaceId, Id)` + Global Query Filter في EF Core. جميع العلاقات بين الجداول المعزولة تستخدم **مفاتيح أجنبية مركّبة `(WorkspaceId, TargetId)`** بحيث تمنع قاعدة البيانات نفسها أي تداخل بين مساحتين.
- **التزامن والحالات:** جميع الحالات تُخزَّن كنص مضبوط بـ `CHECK Constraints`. الجداول القابلة للتعديل المتزامن (`Leads`, `Deals`, `OutreachMessages`, `ContentItems`) تحمل عمود `RowVer` (`rowversion`) لـ Optimistic Concurrency.
- **عدم الحذف المتسلسل العشوائي:** `ON DELETE NO ACTION` بين الكيانات الرئيسية. حذف أو إخفاء بيانات شخص يتم عبر إجراء مخصّص مسجّل في `AuditLogs`.
- **إضافات v2.0 الجديدة في الـ ERD:** أضفنا 6 جداول أساسية كانت ناقصة في v1.0: `LeadSourceConfigs`، `LeadAudits`، `OutreachSequences`، `OutreachSequenceSteps`، `PresentationViews`، و`MarketingSkills`.

---

## 2. النطاق الأول: الأساس، المساحات، الخزنة، ومصادر الـ Leads

```mermaid
erDiagram
  Users ||--o{ WorkspaceMembers : belongs_to
  Workspaces ||--o{ WorkspaceMembers : contains
  Workspaces ||--|| WorkspaceSettings : configures
  Workspaces ||--|| BrandProfiles : styled_by
  Workspaces ||--o{ ServiceOffers : sells
  Workspaces ||--o{ IcpVersions : targets
  Workspaces ||--o{ BudgetLimits : caps
  Workspaces ||--o{ IntegrationCredentials : owns
  Workspaces ||--o{ ConnectedAccounts : connects
  IntegrationCredentials ||--o{ ConnectedAccounts : authorizes
  Workspaces ||--o{ LeadSourceConfigs : enables

  Workspaces {
    uniqueidentifier Id PK
    string Slug UK
    string NameAr
    string NameEn
    string AccentHex
    bool IsActive
  }
  WorkspaceSettings {
    uniqueidentifier WorkspaceId PK
    bool ApprovalRequired
    bool CorporateOutreachEnabled
    string LegalReviewNote
    datetimeoffset LegalReviewedAt
    string DailyRunTimeCairo
    int DailyLeadLimit
    bool SendingPaused
  }
  IntegrationCredentials {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK "null للمفاتيح العامة"
    string Provider
    string CipherText
    string LastFour
    string Status
    datetimeoffset LastTestedAt
  }
  ConnectedAccounts {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier CredentialId FK
    string Platform
    string ComposioConnectionId
    string ExternalAccountId
    string DisplayName
    string AvatarUrl
    string Status
    datetimeoffset OwnerConfirmedAt
  }
  LeadSourceConfigs {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    string SourceKey "Overture او Hearvy او Scriber"
    bool IsEnabled
    string ConfigJson
    int DailyQuota
    string HealthStatus
    datetimeoffset LastRunAt
  }
  IcpVersions {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    int Version
    string CriteriaJson
    string WeightsJson
    int PassThreshold
    bool IsActive
  }
```

---

## 3. النطاق الثاني: الـ Leads، الفحص الرقمي، التقييم، وخط سير الوكلاء

```mermaid
erDiagram
  RunBatches ||--|{ AgentRuns : contains
  AgentRuns ||--o{ AgentSteps : executes
  AgentRuns ||--o{ AgentEvents : emits
  AgentRuns ||--o{ Leads : discovers
  IcpVersions ||--o{ LeadScores : scored_with
  Leads ||--o{ LeadAudits : audited_by
  Leads ||--o{ LeadFacts : evidenced_by
  Leads ||--o{ LeadLinks : links_to
  Leads ||--o{ LeadContacts : reachable_at
  Leads ||--o{ LeadAnalyses : analyzed_by
  Leads ||--o{ LeadScores : scored_as
  Leads ||--o{ LeadDecisions : decided_by
  Leads ||--o{ AgentSteps : processed_in
  LeadScores ||--|{ LeadScoreItems : breaks_down
  LeadFacts |o--o{ LeadScoreItems : backs
  LeadContacts ||--o{ ContactPermissions : governed_by

  Leads {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier SourceRunId FK "null لو يدوي"
    string BusinessName
    string Industry
    string City
    string WebsiteDomain
    string DedupeKey UK
    string SourceType
    string PreferredChannel
    string Stage
    int CurrentScore "null قبل التقييم"
    datetimeoffset NextActionAt
    rowversion RowVer
  }
  LeadAudits {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier LeadId FK
    string TargetUrl
    bool HasHttps
    int HttpStatus
    int TtfbMs
    bool HasMobileViewport
    bool HasSeoMeta
    bool HasOnlineOrderingOrBooking
    string DetectedSocialJson
    string RawFindingsJson
    datetimeoffset AuditedAt
  }
  LeadFacts {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier LeadId FK
    string FactType
    string Value
    string SourceUrl
    string SourceName
    datetimeoffset CollectedAt
    datetimeoffset ExpiresAt
  }
  LeadContacts {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier LeadId FK
    string Kind "Company او Person"
    string Channel "Email او WhatsApp او Phone او LinkedIn"
    string Value
    string NormalizedHash
    string PersonName "يدوي فقط ولا يرسل للـ AI"
  }
  ContactPermissions {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier ContactId FK
    string Basis "ExplicitConsent او Inbound او Existing او Corporate او None"
    string EvidenceText
    string EvidenceUrl
    datetimeoffset GrantedAt
    datetimeoffset RevokedAt
  }
  LeadScores {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier LeadId FK
    uniqueidentifier IcpVersionId FK
    int Total "0..100 يحسبه C#"
    string Summary
    string Model
    datetimeoffset CreatedAt
  }
  LeadScoreItems {
    uniqueidentifier Id PK
    uniqueidentifier ScoreId FK
    uniqueidentifier FactId FK "null يساوي درجة صفر"
    string Criterion
    int RawScore "0..5"
    int Weight
    string Reason
  }
  AgentEvents {
    bigint Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier RunId FK
    int Sequence
    uniqueidentifier LeadId FK
    string EventType
    string PayloadJson
    datetimeoffset OccurredAt
  }
```

---

## 4. النطاق الثالث: العروض، التواصل متعدد القنوات، الـ Inbox، والصفقات

```mermaid
erDiagram
  Leads ||--o{ Pitches : receives
  Pitches ||--|{ PitchVersions : versioned_as
  PitchVersions ||--o| Presentations : presents
  Presentations ||--o{ PresentationViews : viewed_in
  Workspaces ||--o{ OutreachSequences : defines
  OutreachSequences ||--|{ OutreachSequenceSteps : steps
  OutreachSequences |o--o{ OutreachMessages : drives
  PitchVersions ||--o{ OutreachMessages : sends
  ConnectedAccounts |o--o{ OutreachMessages : sent_from
  ConnectedAccounts ||--o{ SendingQuotas : capped_by
  LeadContacts ||--o{ OutreachMessages : sent_to
  Leads |o--o{ Conversations : chats_in
  ConnectedAccounts ||--o{ Conversations : hosts
  Conversations ||--|{ Messages : holds
  OutreachMessages |o--o| Messages : logged_as
  Messages ||--o{ MessageAttachments : attaches
  Leads ||--o{ Deals : converts_to
  Deals ||--|{ DealStageHistory : transitions
  Deals ||--o| DealOutcomes : closes_with
  Deals ||--o{ Activities : logs

  PitchVersions {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier PitchId FK
    int Version
    string Language
    string Channel "Email او WhatsApp او CallScript او LinkedIn"
    string Subject
    string BodyContent
    string ContentHash
    string EvidenceFactIdsJson
  }
  Presentations {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier PitchVersionId FK
    string SlidesJson
    string PdfStorageKey
    string PublicTokenHash UK
    datetimeoffset ExpiresAt
    int ViewCount
  }
  PresentationViews {
    bigint Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier PresentationId FK
    string SessionFingerprintHash
    int MaxSlideReached
    int DurationSeconds
    datetimeoffset ViewedAt
  }
  OutreachSequences {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    string Name
    string Channel
    int MaxFollowUps "الحد الاقصى 2"
    bool StopOnReply
    bool IsActive
  }
  OutreachSequenceSteps {
    uniqueidentifier Id PK
    uniqueidentifier SequenceId FK
    int StepOrder
    int DelayDays
    string PromptTemplate
  }
  OutreachMessages {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier PitchVersionId FK
    uniqueidentifier SequenceId FK
    uniqueidentifier ContactId FK
    uniqueidentifier AccountId FK "null للتواصل المساعد"
    string DeliveryMode "Automated او Assisted"
    int SequenceStep
    string IdempotencyKey UK
    string Status
    string BlockReason
    string PermissionBasis
    string ApprovedContentHash
    datetimeoffset ScheduledAt
    datetimeoffset SentAt
    string ExternalThreadId
    rowversion RowVer
  }
  Conversations {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier LeadId FK "null لو مرسل جديد"
    uniqueidentifier AccountId FK
    string Platform
    string ExternalThreadId
    string Intent
    string Status
    datetimeoffset ReplyWindowEndsAt
  }
  Deals {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier LeadId FK
    uniqueidentifier ServiceOfferId FK
    string Stage
    decimal Value
    string CurrencyCode
    string NextAction
    datetimeoffset NextActionAt
    rowversion RowVer
  }
  DealOutcomes {
    uniqueidentifier DealId PK
    uniqueidentifier WorkspaceId FK
    string Result "Won او Lost"
    string Industry
    string PersuasionApproach
    string BudgetRange
    decimal FinalValue
    string LossReason
    string LeadSnapshotJson
    datetimeoffset ClosedAt
  }
```

---

## 5. النطاق الرابع: استوديو المحتوى، التسويق والـ Skills، والتعلم الذاتي

```mermaid
erDiagram
  Workspaces ||--o{ ContentItems : produces
  Campaigns |o--o{ ContentItems : includes
  ContentItems ||--|{ ContentStages : tracks
  ContentItems ||--o{ ContentVersions : versions
  ContentVersions ||--o{ ContentAssets : holds
  ContentVersions ||--o{ PublishJobs : schedules
  ConnectedAccounts ||--o{ PublishJobs : publishes_via
  PublishJobs ||--o{ SocialComments : receives
  PublishJobs ||--o{ PostMetrics : measures
  Workspaces ||--o{ MarketingPlans : builds
  MarketingPlans ||--o{ Campaigns : runs
  SeasonalEvents |o--o{ Campaigns : triggers
  MarketingSkills ||--o{ MarketingPlans : guides
  Workspaces ||--o{ IcpChangeProposals : evolves
  IcpVersions ||--o{ IcpChangeProposals : updates
  IcpChangeProposals ||--|{ ProposalEvidence : cites
  DealOutcomes ||--o{ ProposalEvidence : proves

  ContentItems {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier CampaignId FK
    string Kind "Post او Carousel او Reel"
    string CurrentStage
    string Status
    datetimeoffset PlannedAt
    rowversion RowVer
  }
  PublishJobs {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier VersionId FK
    uniqueidentifier AccountId FK
    string IdempotencyKey UK
    string Status
    datetimeoffset ScheduledAt
    string ExternalPostId
    string ExternalUrl
  }
  MarketingSkills {
    uniqueidentifier Id PK
    string Slug UK
    string Name
    string Category
    string Version
    string SourceRef
    string License
    string InstructionsMarkdown
    bool IsActive
  }
  MarketingPlans {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier PrimarySkillId FK
    string PlanType "PaidAds او Growth90d او Seasonal"
    string ContentJson
    string SkillsUsedJson
    string Status
    datetimeoffset CreatedAt
  }
  SeasonalEvents {
    uniqueidentifier Id PK
    string NameAr
    date StartsOn
    date EndsOn
    bool IsDateEstimated
    int AlertDaysBefore "افتراضي 60"
  }
  IcpChangeProposals {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier BaseVersionId FK
    string DiffJson
    int SampleSize
    int WonCount
    string Status
    datetimeoffset DecidedAt
  }
```

---

## 6. النطاق الخامس: المساعد التفاعلي (Avatar)، الـ Bridge، والتشغيل

```mermaid
erDiagram
  Users ||--o{ AssistantThreads : chats
  AssistantThreads ||--o{ AssistantMessages : stores
  Users ||--o{ DailyBriefs : receives
  Users ||--o{ ApprovalRequests : approves
  Users ||--o{ Notifications : sees
  SkillBridges ||--o{ SkillJobs : runs
  Workspaces ||--o{ SkillJobs : enqueues
  Workspaces ||--o{ AiUsageRecords : accounts
  AgentSteps |o--o{ AiUsageRecords : spends

  DailyBriefs {
    uniqueidentifier Id PK
    date BriefDate UK
    string MetricsJson
    string TextAr
    bool NumbersVerified
    string AudioStorageKey
    datetimeoffset GeneratedAt
  }
  ApprovalRequests {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    string ActionType
    string TargetType
    uniqueidentifier TargetId
    string ContentHash
    string Status
    datetimeoffset ExpiresAt
    datetimeoffset DecidedAt
  }
  SkillJobs {
    uniqueidentifier Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier BridgeId FK
    string SkillName
    string InputJson
    string OutputJson
    string Status
    datetimeoffset LeaseExpiresAt
  }
  AiUsageRecords {
    bigint Id PK
    uniqueidentifier WorkspaceId FK
    uniqueidentifier StepId FK
    string Purpose
    string Model
    bool UsedBatchApi
    int InputTokens
    int OutputTokens
    int CachedTokens
    decimal CostUsd
    datetimeoffset RecordedAt
  }
```

---

## 7. الفهرس الكامل للجداول (56 جدولاً منظماً)

| النطاق | الجداول |
|---|---|
| **عام (Global)** | `Users`، `Workspaces`، `WorkspaceMembers`، `SeasonalEvents`، `MarketingSkills`، `Suppressions`، `SkillBridges`، `RunBatches`، `DailyBriefs`، `AssistantThreads`، `AssistantMessages`، `Notifications` |
| **هجين (`WorkspaceId` اختياري)** | `IntegrationCredentials`، `AuditLogs`، `WebhookReceipts`، `OutboxMessages`، `AiUsageRecords`، `ApprovalRequests` |
| **🔒 إعدادات المساحة** | `WorkspaceSettings`، `BrandProfiles`، `ServiceOffers`، `IcpVersions`، `ConnectedAccounts`، `BudgetLimits`، `LeadSourceConfigs` |
| **🔒 الوكلاء والـ Bridge** | `AgentRuns`، `AgentSteps`، `AgentEvents`، `SkillJobs` |
| **🔒 الـ Leads والتقييم** | `Leads`، `LeadAudits`، `LeadFacts`، `LeadLinks`، `LeadContacts`، `ContactPermissions`، `LeadAnalyses`، `LeadScores`، `LeadScoreItems`، `LeadDecisions` |
| **🔒 العروض والإرسال** | `Pitches`، `PitchVersions`، `Presentations`، `PresentationViews`، `OutreachSequences`، `OutreachSequenceSteps`، `OutreachMessages`، `SendingQuotas` |
| **🔒 المحادثات والصفقات** | `Conversations`، `Messages`، `MessageAttachments`، `Deals`، `DealStageHistory`، `DealOutcomes`، `Activities` |
| **🔒 المحتوى والتسويق والتعلم** | `ContentItems`، `ContentStages`، `ContentVersions`، `ContentAssets`، `PublishJobs`، `SocialComments`، `PostMetrics`، `MarketingPlans`، `Campaigns`، `IcpChangeProposals`، `ProposalEvidence` |

*(بالإضافة إلى جداول ASP.NET Identity وHangfire التي تُنشئها المكتبات رسمياً).*

### تفصيل الجداول التشغيلية المساعدة
- **`Suppressions`:** `NormalizedHash` + `Channel` (`UNIQUE`)، `Reason`، `SourceWorkspaceId`، `CreatedAt` *(يخزن SHA-256 Hash فقط بدون تخزين الإيميل أو الهاتف كنص صريح بعد الإلغاء)*.
- **`SendingQuotas`:** `(AccountId, QuotaDate)` (`UNIQUE`)، `DailyLimit`، `Reserved`، `Sent`، `Bounced`، `Complaints`.
- **`SocialComments`:** `PublishJobId`، `ExternalCommentId` (`UNIQUE`)، `AuthorHandle`، `BodyText`، `SuggestedReply`، `RepliedAt`، `Status`.
- **`AuditLogs`:** `Actor`، `WorkspaceId`، `Action`، `TargetType`، `TargetId`، `DetailsJson`، `OccurredAt` *(Append-only بلا تعديل أو حذف)*.
- **`OutboxMessages`:** `Id`، `Type`، `PayloadJson`، `CreatedAt`، `DispatchedAt`، `Attempts` *(لضمان إرسال SignalR والـ Jobs بعد الـ Commit)*.

---

## 8. القيود الحرجة والفهارس (Integrity & Performance Constraints)

| الضمان | التنفيذ في SQL Server |
|---|---|
| منع تكرار الـ Lead داخل المساحة | `UNIQUE (WorkspaceId, DedupeKey)` |
| منع تكرار إرسال أي رسالة أو نشر أي منشور | `UNIQUE (IdempotencyKey)` على `OutreachMessages` و`PublishJobs` |
| منع تكرار الردود الواردة | `UNIQUE (ConversationId, ExternalMessageId)` و`UNIQUE (AccountId, ExternalThreadId)` |
| تسلسل أحداث الـ Pipeline بلا فجوات | `UNIQUE (RunId, Sequence)` |
| منع تشغيلين متزامنين لنفس المساحة | Filtered `UNIQUE (WorkspaceId) WHERE Status = 'Running'` على `AgentRuns` |
| نسخة ICP نشطة واحدة فقط لكل مساحة | Filtered `UNIQUE (WorkspaceId) WHERE IsActive = 1` على `IcpVersions` |
| سلامة نطاق الدرجات والحد اليومي | `CHECK (Total BETWEEN 0 AND 100)` · `CHECK (RawScore BETWEEN 0 AND 5)` · `CHECK (Reserved <= DailyLimit)` |
| عزل بيانات الأشخاص الطبيعيين عن الـ Scout | `CHECK (Kind = 'Person' OR PersonName IS NULL)` + تحقق في Application Layer |
| فهارس القوائم السريعة | `(WorkspaceId, Stage, CurrentScore DESC)` · `(WorkspaceId, NextActionAt)` · `(Status, ScheduledAt)` |

---

## 9. سياسة الاحتفاظ بالبيانات (Data Retention — متوافقة مع قانون 151/2020)

| نوع البيانات | مدة الاحتفاظ | الإجراء بعد الانتهاء |
|---|---|---|
| الـ Leads المرفوضة أو المؤرشفة | **90 يوماً** | إخفاء التفاصيل والاحتفاظ بـ `DedupeKey` وسبب القرار فقط لمنع إعادة استكشافها |
| `LeadFacts` و`LeadAudits` | **180 يوماً** (أو مدة ترخيص المصدر أيهما أقصر) | حذف تلقائي مجدول |
| `ContactPermissions` وإثباتات الموافقة | **3 سنوات** من آخر تواصل | حفظ للأغراض القانونية (المادة 18 من اللائحة) |
| `AgentEvents` و`PresentationViews` | **30 يوماً** / **90 يوماً** | تنظيف تلقائي |
| `WebhookReceipts` | **14 يوماً** | تنظيف تلقائي |
| `AuditLogs` و`AiUsageRecords` | **سنتان** | أرشفة باردة مشفرة |
