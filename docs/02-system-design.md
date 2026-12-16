# التصميم الهندسي والمعماري — System Design & Architecture (v2.0)

**الإصدار:** 2.0 · **التاريخ:** 16 ديسمبر 2026 · **الحالة:** بانتظار موافقتك قبل بدء التطوير

---

## 1. المكدس التقني وتدقيق بيئة التطوير الفعلية

تم فحص الأدوات المثبتة فعلياً على هذا الجهاز:
- **`.NET SDK` المثبت حالياً:** `11.0.100` (في `C:\Program Files\dotnet\sdk`) — بينما `.NET 10` غير مثبت حالياً على الجهاز.
  - **حقيقة مهمة:** وفق سياسة مايكروسوفت الرسمية، **`.NET 10 LTS`** و**`.NET 11 STS`** يصلان لنهاية الدعم في **نفس اليوم تماماً (14 نوفمبر 2028)**.
  - **القرار المعماري:** إذا كان سيرفر الإنتاج يعمل حالياً بـ `.NET 10` (مثل DentTag/SuperMalaab) نثبت `.NET 10 SDK` ونستهدف `net10.0` للتوحيد؛ وإلا نستهدف `net11.0` الجاهز فوراً على الجهاز (قرار #7 في Roadmap).
- **`Node.js`:** `v26.14.0` · **`Git`:** `2.56.1` *(ملحوظة Windows PowerShell: تشغيل `npm.cmd` لتجنب قيد ExecutionPolicy على `npm.ps1`).*

| الطبقة | التقنية المختارة | المبرر الهندسي |
|---|---|---|
| **Backend** | **ASP.NET Core Web API** (`.NET 10 LTS` أو `.NET 11`) — **Modular Monolith** بـ Clean Architecture | عملية واحدة سهلة الصيانة والنشر لمؤسس فردي، مع حدود موديولات صارمة تمنع التداخل وتسمح بالفصل مستقبلاً |
| **قاعدة البيانات** | **SQL Server** + **EF Core** (LocalDB للتطوير المحلي) | موثوق، متوافق مع مشاريعك الأخرى، يدعم Composite FKs وFiltered Unique Indexes و`rowversion` |
| **المهام والجدولة** | **Hangfire** (LGPL) مع تخزين SQL Server | تشغيل يومي مجدول، توازي محكوم، Retry تلقائي، ولوحة مراقبة جاهزة بدون الحاجة لـ Redis |
| **التحديث اللحظي** | **ASP.NET Core SignalR** | تشغيل أنيميشن الـ Pipeline ومراحل المحتوى والتنبيهات اللحظية بـ WebSockets مع إعادة تزامن آمنة |
| **Frontend** | **React 19 + Vite + TypeScript + Tailwind CSS v4** | سرعة تطوير وبناء عالية، Type-safety كاملة مع OpenAPI generated client |
| **الواجهة والأنيميشن** | **shadcn/ui + Motion + Animate UI (MIT) + Vengeance UI (MIT) + Forge UI (MIT) + Uilora Free** | أسلوب Apple Glassy الحديث مع التزام تام بـ Design Tokens الخاصة بـ PHAROSLINE ودعم RTL |
| **الذكاء الاصطناعي** | **Anthropic Claude API** (C# Official SDK) بتوجيه متعدد الموديلات + Prompt Caching + Batch API | Structured JSON Outputs مضمونة، وتوفير ~85% من التكلفة |
| **التكاملات والنشر** | **Composio REST/SDK** (مفتاح مستقل مشفّر لكل مساحة) + **MailKit/SMTP Fallback** عند الحاجة لهيدرز RFC 8058 | إدارة OAuth تلقائية لـ Gmail وLinkedIn وFacebook وInstagram مع ضمان هيدرز إلغاء الاشتراك |
| **توليد PDF** | **Playwright (Headless Chromium)** من نفس صفحة العرض التفاعلي | تصميم واحد موحّد للويب والـ PDF بدعم عربي RTL وخط `Cairo` بنسبة 100% |
| **الصوت (V2)** | **Azure AI Speech** (`ar-EG-ShakirNeural` / `ar-EG-SalmaNeural` + STT `ar-EG`) | جودة ممتازة للعامية المصرية + 500 ألف حرف TTS مجاني شهرياً |

---

## 2. المخطط المعماري العام (High-Level Architecture)

```mermaid
flowchart TB
  Owner(["المالك (Owner)"])
  Prospect(["العميل المحتمل"])

  subgraph Client["واجهة المتصفح (React 19 + Tailwind v4)"]
    UI["Glassy Dashboard + Animated Pipeline + Avatar"]
  end

  subgraph Server["ASP.NET Core Modular Monolith (عملية واحدة)"]
    API["REST API + Auth/2FA + Webhooks"]
    HUB["SignalR Hub (Workspace Groups)"]
    APP["Application Layer (Use Cases + SendingGate + Scoring)"]
    AUDIT["Deterministic Digital Audit Engine (C#)"]
    JOBS["Hangfire Workers (Parallel Queues)"]
    PIPE["Agent Orchestrator (Deterministic State Machine)"]
    PUB["Public Endpoints (Presentations + Unsubscribe + WebForm)"]
  end

  DB[("SQL Server (Isolated via WorkspaceId + Composite FKs)")]
  FILES[("Private Storage (PDFs, Media, Audio)")]

  subgraph External["الخدمات الخارجية"]
    CLAUDE["Claude API (Haiku / Sonnet / Opus + Cache + Batch)"]
    COMP["Composio (3 Independent Encrypted API Keys)"]
    SMTP["Domain Mail / RFC 8058 Sender"]
    OVT["Overture Places Dataset"]
    ADAPT["Optional Sidecar Adapters (Sellbird/Hearvy, Scriber)"]
    SPEECH["Azure AI Speech (ar-EG)"]
  end

  subgraph LocalPC["جهاز المالك المحلي (V2)"]
    BRIDGE["Pharos.Bridge (Outbound Polling Worker)"]
    FLOW["Claude Code + flow-video Skill"]
  end

  Owner --> UI
  UI -->|HTTPS + Cookies| API
  HUB -->|Real-time Events| UI
  API --> APP
  APP --> DB
  APP --> FILES
  JOBS --> PIPE
  PIPE --> AUDIT
  PIPE --> APP
  PIPE --> CLAUDE
  PIPE --> OVT
  PIPE --> ADAPT
  APP --> HUB
  JOBS --> COMP
  JOBS --> SMTP
  COMP -->|Webhooks + Polling| API
  APP --> SPEECH
  BRIDGE -->|HTTPS Pull Only| API
  BRIDGE --> FLOW
  Prospect --> PUB
  PUB --> APP
  COMP -->|Email & Social| Prospect
  SMTP -->|Warm Outreach Email| Prospect
```

---

## 3. هيكلية المشروع والكود (Clean Architecture)

```text
pharosline-dashboards/
  docs/                         وثائق التخطيط والقرارات (00..04)
  assets/                       الأصول البصرية والشعار والـ Avatar والمراجع
  src/
    Pharos.Domain/              الكيانات، Value Objects، معادلة التقييم، بوابة الإرسال، آلة الحالات (صفر اعتماديات خارجية)
    Pharos.Application/         Use Cases (CQRS خفيف)، الواجهات (Ports)، Validators، DTOs، Outbox/Event Contracts
    Pharos.Infrastructure/      EF Core، SQL Server، Hangfire، Claude Client، Composio Client، Audit Engine، Sources، Speech، Crypto Vault
    Pharos.Api/                 Minimal/Controller Endpoints، SignalR Hubs، Identity+TOTP، Webhooks، Public Pages، OpenAPI
    Pharos.Bridge/              Console Worker خفيف على جهاز المالك لتنفيذ flow-video Skill (V2)
  clients/
    web/                        React 19 + Vite + TypeScript (Feature-Sliced: features/leads, pipeline, inbox, deals, content, marketing, avatar, settings)
  tests/
    Pharos.Domain.Tests/        اختبارات قواعد الدومين (التقييم، البوابة، آلة الحالات)
    Pharos.Integration.Tests/   اختبارات SQL Server حقيقي (العزل، المنع، Webhooks، Idempotency)
    e2e/                        اختبارات Playwright الشاملة (RTL، المقاسات الـ 4، الانيميشن، إعادة الاتصال)
```

---

## 4. العزل متعدد الطبقات بين المساحات (7-Layer Defense-in-Depth)

1. **EF Core Global Query Filter:** كل جدول معزول يحمل `WorkspaceId` إلزامياً ويُصفّى تلقائياً بناءً على `IWorkspaceContext`.
2. **Composite Foreign Keys في SQL Server:** جميع العلاقات بين الجداول المعزولة تستخدم `(WorkspaceId, EntityId)`، بحيث ترفض قاعدة البيانات نفسها أي محاولة ربط بين مساحتين حتى لو وُجد خطأ برمجي.
3. **مسارات API مقيدة:** جميع مسارات المساحات تأتي بصيغة `/api/w/{workspaceSlug}/...` وتُفحص ضد قائمة صلاحيات المستخدم؛ وكل Hangfire Job يشترط تمرير `WorkspaceId` صريح وإلا يفشل فوراً.
4. **مفاتيح Composio معزولة بلا Fallback:** `IComposioClientFactory.CreateForWorkspace(workspaceId)` تحمّل المفتاح المشفّر الخاص بتلك المساحة فقط؛ إذا كان ناقصاً ترفض العملية تماماً ولا تستعير مفتاح مساحة أخرى.
5. **قفل هوية الحساب الفعلي (`Account Identity Lock`):** يُحفظ `ExternalAccountId` و`DisplayName` بعد تأكيد المالك (`OwnerConfirmedAt`)، وتتحقق الطبقة قبل كل إرسال أو نشر من مطابقة الحساب الفعلي في Composio لمنع النشر على حساب خطأ.
6. **عزل SignalR Groups:** اشتراك المتصفح في مجموعات `ws:{workspaceId}` و`global:owner` لضمان عدم اختلاط الأحداث.
7. **استعلامات مجمّعة للقراءة فقط:** `Executive Overview` و`Marketing Hub` يستدعيان Queries مخصصة ترجع عدادات وخططاً مجمّعة فقط (مع اختبار آلي يثبت أنها لا تُعيد أي `Lead` أو `Contact`).

---

## 5. محرك الفحص الرقمي الحتمي (Deterministic Digital Audit Engine — إضافة v2.0)

قبل استدعاء Claude لتحليل أي شركة لها موقع إلكتروني، ينفّذ `Pharos.Infrastructure.Audit` فحصاً حتمياً سريعاً (Timeout 8 ثوانٍ، مع حماية SSRF كاملة ومنع IPs الداخلية بعد DNS Resolution):
- **الأمان والأداء:** صلاحية شهادة SSL/HTTPS، زمن TTFB، حالة HTTP والـ Redirects.
- **الموبايل وتجربة المستخدم:** وجود `<meta name="viewport">`، حجم الصفحة، وجود روابط مكسورة رئيسية.
- **الـ SEO والتحويل:** وجود `title` و`meta description` و`OpenGraph` و`Schema.org`، اكتشاف أزرار CTA (حجز/طلب أونلاين/واتساب/سلة مشتريات).
- **البصمة الاجتماعية:** استخراج الروابط الرسمية المعلنة داخل الموقع نفسه (Facebook, Instagram, LinkedIn, TikTok, Maps).
- **الناتج:** يُخزَّن في جدول `LeadAudits` وتتحول كل نتيجة سلبية تلقائياً إلى سجل `LeadFact` مرتبط بـ `SourceUrl`!
- **الفائدة المزدوجة:** (1) يخفض استهلاك Tokens بنسبة ~70% ويمنع هلوسة الـ AI، (2) يُشغِّل أداة **«فحص رقمي مجاني»** كـ Lead Magnet على `pharosline.com`!

---

## 6. آلة حالات الوكلاء والتنفيذ اللحظي (Agent Pipeline & Real-Time Flow)

### أ. آلة الحالات الحتمية (Code-Controlled Workflow)
لا يوجد وكيل حر يقرر الإرسال من تلقاء نفسه؛ الكود هو الذي يدير الانتقالات، والـ AI يؤدي خطوات الاستنتاج والصياغة ضمن JSON Schema صارم:

```mermaid
stateDiagram-v2
  [*] --> Discovered
  Discovered --> Discarded: مكرر أو في قائمة المنع
  Discovered --> Audited: الفحص الرقمي والإثراء (Scout)
  Audited --> Scored: التقييم (Filter & Scoring)
  Scored --> Pitching: التقييم أكبر من 50
  Scored --> PendingOwner: التقييم 50 أو أقل
  PendingOwner --> Pitching: موافقة المالك
  PendingOwner --> Rejected: رفض المالك
  PendingOwner --> Archived: أرشفة
  Pitching --> AwaitingApproval: العرض والإيميل جاهزان
  AwaitingApproval --> Queued: موافقة المالك
  AwaitingApproval --> Pitching: طلب إعادة صياغة
  Pitching --> Queued: موافقة تلقائية مفعلة ومسموحة قانونياً
  Queued --> Contacted: نجحت بوابة الإرسال
  Queued --> Blocked: رفضت بوابة الإرسال
  Blocked --> Queued: معالجة سبب المنع
  Contacted --> Replied: وصول رد في Inbox
  Replied --> [*]: متابعة كصفقة في CRM
```

### ب. مصفوفة توزيع الوكلاء والموديلات (توفير 85% من التكلفة)
| الوكيل / الخطوة | الموديل الافتراضي | Cache / Batch | الصلاحيات المسموحة | الممنوع تماماً |
|---|---|---|---|---|
| **Lead Scout** | كود C# + `Haiku 5.5` انتقائياً | Batch 50% للمجدول | قراءة المصادر + الفحص الرقمي + بحث ويب للشركات الناقصة | إرسال رسائل أو تعديل صفقات |
| **Filter & Scoring** | `claude-haiku-5-5` | Prompt Cache + Batch 50% | إرجاع 5 درجات (0–5) مربوطة بـ `FactId` فقط | حساب المجموع (يحسبه C#) |
| **Pitch & Presentation** | `claude-sonnet-5-5` | Prompt Cache (الكتالوج+الهوية) + Batch للمجدول | كتابة الإيميل والشرائح JSON من `LeadFacts` و`ServiceOffers` | اختراع سعر أو معلومة بلا `FactId` |
| **Outreach Engine** | **كود C# حتمي (بلا AI)** | — | فحص `SendingGate` + الإرسال عبر Composio/SMTP | تعديل النص الموافق عليه |
| **Inbox Triage** | `claude-haiku-5-5` للتصنيف + `Sonnet 5.5` للرد المقترح | Prompt Cache | تصنيف النية + مسودة رد مقترح | إرسال أي رد تلقائياً |
| **Marketing Strategist (V2)** | `Sonnet 5.5` / `Opus 5.5` للخطط الكبرى | Prompt Cache (Skills + KPIs) | توليد خطط إعلانات ومواسم موثقة المصادر | إطلاق إعلانات مدفوعة فعلياً |

### ج. تسلسل التشغيل اللحظي واستعادة الاتصال
```mermaid
sequenceDiagram
  actor O as المالك
  participant UI as React Pipeline
  participant API as ASP.NET Core API
  participant DB as SQL Server
  participant HF as Hangfire Workers
  participant AI as Claude API
  participant HUB as SignalR Hub

  O->>UI: ضغط زر Run Leads
  UI->>API: POST /api/runs (Idempotency-Key)
  API->>DB: إنشاء RunBatch + 3 AgentRuns (Transaction)
  API->>HF: جدولة 3 مهام متوازية معزولة
  API-->>UI: 202 Accepted (BatchId + RunIds)
  loop لكل Lead (حتى 4 بالتوازي داخل كل مساحة)
    HF->>DB: حفظ تغيير المرحلة + AgentEvent برقم Sequence متسلسل
    DB-->>HUB: إرسال الحدث بعد Commit
    HUB-->>UI: PipelineEvent (تحريك الكارت بالأنيميشن الحي)
    HF->>AI: طلب JSON Schema + تسجيل التكلفة في AiUsageRecords
    AI-->>HF: مخرجات مهيكلة + Token Usage
    HF->>DB: حفظ النتائج والحدث التالي + Commit
    DB-->>HUB: إرسال النتيجة والدرجة الجديدة
  end
  Note over UI,API: عند انقطاع وإعادة اتصال WebSocket
  UI->>API: GET /api/runs/{runId}/events?after=120
  API-->>UI: الأحداث الناقصة بالترتيب الدقيق بدون تكرار
```

---

## 7. عقد الـ REST API والـ SignalR (API & Real-Time Contract)

### أ. المجموعات الرئيسية للـ REST API
| المجموعة | المسارات الرئيسية |
|---|---|
| **Auth & Security** | `POST /api/auth/login` · `POST /api/auth/totp/verify` · `POST /api/auth/logout` · `GET /api/auth/me` |
| **Global Ops & Vault** | `GET /api/overview` · `POST /api/runs` · `GET /api/runs/{batchId}` · `GET /api/runs/{runId}/events?after={seq}` · `POST /api/ops/kill-switch` · `GET/PUT/POST /api/settings/credentials` (+ `/test`) · `GET /api/health/dashboard` |
| **Workspace Leads** | `GET/POST /api/w/{ws}/leads` · `POST /api/w/{ws}/leads/import-csv` · `GET /api/w/{ws}/leads/{id}` · `POST /api/w/{ws}/leads/{id}/decision` · `POST /api/w/{ws}/leads/{id}/audit` |
| **Pitches & Outreach** | `GET/PUT /api/w/{ws}/pitches/{id}` · `POST /api/w/{ws}/pitches/{id}/regenerate` · `POST /api/w/{ws}/pitches/{id}/approve` · `GET /api/w/{ws}/presentations/{id}/pdf` · `POST /api/w/{ws}/outreach/assisted-log` |
| **Inbox & Deals** | `GET /api/w/{ws}/inbox/conversations` · `POST /api/w/{ws}/inbox/{id}/reply` · `GET/POST/PATCH /api/w/{ws}/deals` · `POST /api/w/{ws}/deals/{id}/close` |
| **Content & Marketing (V2)** | `GET/POST /api/w/{ws}/content` · `POST /api/w/{ws}/content/{id}/stages/{stage}/run` · `POST /api/w/{ws}/content/{id}/schedule` · `GET/POST /api/w/{ws}/marketing/plans` · `GET /api/marketing-hub` |
| **Assistant & Bridge (V2)** | `GET /api/briefs/today` · `POST /api/assistant/chat` · `POST /api/assistant/voice` · `POST /api/approvals/{id}/decide` · `POST /api/bridge/poll` · `POST /api/bridge/jobs/{id}/complete` |
| **Public & Webhooks** | `GET /p/{publicToken}` (عرض تقديمي) · `POST /p/{publicToken}/telemetry` · `GET/POST /u/{unsubToken}` (RFC 8058) · `POST /public/w/{ws}/lead-form` · `POST /webhooks/composio/{ws}` |

### ب. أحداث SignalR Hub (`/hubs/live`)
- `pipeline.event` (`runId, workspaceId, seq, leadId, fromStage, toStage, agentName, status, score, costUsd, summary`)
- `inbox.message.received` (`workspaceId, conversationId, leadId, platform, intent, preview`)
- `content.stage.updated` (`workspaceId, contentItemId, stage, status, progressPercent`)
- `approval.requested` (`approvalId, workspaceId, actionType, summary, expiresAt`)
- `ops.alert` (`severity, type: BudgetWarning|BudgetReached|KillSwitch|ConnectionExpired|BridgeStatus, workspaceId`)

---

## 8. طبقة مصادر البيانات وتكامل `hearvy` و`scriber`

توحَّد جميع المصادر خلف واجهة `ILeadSource`:
```csharp
public interface ILeadSource
{
    string SourceKey { get; }
    bool AllowsPersistentStorage { get; }
    TimeSpan? RetentionLimit { get; }
    Task<LeadSourceHealth> CheckHealthAsync(CancellationToken ct);
    IAsyncEnumerable<RawLeadCandidate> DiscoverAsync(LeadDiscoveryRequest request, CancellationToken ct);
}
```
- **المصادر المدمجة:** `ManualCsvSource`، `PublicWebFormSource`، `OvertureEgyptSource` (تحميل دوري لملف Parquet لمنطقة مصر مع تطبيع الأسماء العربية/الفرانكو)، `DirectSiteAuditSource`، و`ClaudeWebSearchSource`.
- **Adapters مرنة لـ `hearvy` و`scriber`:**
  - تُنفَّذ كـ **Process/HTTP Sidecar Adapters** (`ExternalCliLeadSourceAdapter`) تقرأ JSON قياسياً من stdout أو Webhook محلي مع Timeout وعزل كامل عن عملية الـ API.
  - **قبل التفعيل الفعلي في المرحلة 2.3:** يُشترط (1) تأكيد روابط الريبوزيتوريز منك (`ethanplusai/sellbird` و`D4Vinci/Scrapling` أو غيرهما)، (2) فحص الرخصة والأمان، و(3) تطبيق سياسة التزام صارمة تمنع تماماً أي تجاوز لـ CAPTCHA أو حواجز Anti-Bot أو شروط استخدام المواقع.

---

## 9. معمارية الإرسال، الـ Inbox، الـ Skill Bridge، والـ AI Avatar

### أ. خط سير الإرسال الخالي من التكرار (Idempotent Delivery)
```mermaid
flowchart LR
  A["موافقة بـ ContentHash"] --> B["صف الإرسال (Queued)"]
  B --> C{"SendingGate (6 شروط)"}
  C -->|مرفوض| X["Blocked + السبب"]
  C -->|مسموح| D["حجز ذري من SendingQuotas"]
  D --> E["حفظ الحالة = Sending قبل الإرسال"]
  E --> F["Composio Gmail أو Domain SMTP (RFC 8058)"]
  F -->|نجاح| G["Sent + ExternalThreadId"]
  F -->|فشل مؤكد مؤقت| B
  F -->|Timeout غير مؤكد| U["Unknown: فحص مجلد Sent أولاً"]
  U -->|وُجدت| G
  U -->|غير موجودة| R["مراجعة المالك (بلا إعادة عمياء)"]
```

### ب. تنفيذ Marketing Skills و`flow-video` Skill Bridge (V2)
- **Marketing Skills (تعليمات نصية):** تُسجَّل وتُؤرشف في جدول `MarketingSkills` مع النسخة والرخصة والمصدر، وتُحقن داخل System Prompt لـ Claude API مع Prompt Caching — فتعمل السحابة حتى لو كان جهازك مغلقاً.
- **`flow-video` Skill (أدوات متصفح محلية):** عبر `Pharos.Bridge` — خدمة Worker خفيفة على جهازك تسحب المهام باتصال HTTPS صادر فقط (لا توجد منافذ مفتوحة على جهازك)، وتشغّل قائمة Skills مسموحاً بها فقط (Allowlist) في مجلد معزول، وترفع المخرجات للمراجعة، مع بديل يدوي فوري (توليد البرومبت ورفع الفيديو يدوياً) إذا كان الجهاز مغلقاً.

### ج. هندسة الـ AI Avatar (V2)
- معالجة الصورة `avatar-source-greenscreen.webp` مرة واحدة (Chroma Key Clean Alpha PNG/WebP + إخفاء الـ LEDs الثابتة فوق الشاشة الداكنة للوجه) ثم رسم طبقة **SVG/Canvas حية** فوق زجاج الوجه تتفاعل بـ 60fps مع حالة المحادثة ومستوى الصوت (`Web Audio API AnalyserNode`):
  - `Idle`: رمش طبيعي هادئ + تنفس ضوئي خفيف.
  - `Listening`: نبض حلقي سيان `#22D3EE` متزامن مع الميكروفون.
  - `Thinking`: مؤشر موجي ذكي على زجاج الوجه.
  - `Speaking`: حركة موجة صوتية متزامنة لحظياً مع بث Azure TTS (`ar-EG`) جملة بجملة.
  - `Alert`: توهج كهرماني `#DD9933` عند وجود فرصة ساخنة أو قرار معلق.

---

## 10. الأمان، المراقبة، والنشر المعزول

| المحور | التطبيق الفعلي |
|---|---|
| **تشفير الأسرار** | ASP.NET Core Data Protection + Key Ring خارج قاعدة البيانات وخارج مجلد النسخ الاحتياطي؛ الـ API لا يُرجع المفتاح أبداً |
| **المصادقة والويب** | `HttpOnly` + `Secure` + `SameSite=Strict` Cookies، حماية CSRF، TOTP 2FA، وRate Limiting على الدخول والـ Public Endpoints |
| **حماية SSRF وPrompt Injection** | منع نطاقات IP الخاصة (RFC1918/Loopback/Link-Local) بعد DNS وعلى كل Redirect؛ عزل بيانات الويب بوسوم غير موثوقة بدون أدوات كتابة |
| **التوقيع والروابط العامة** | التحقق من توقيع Composio Webhooks + Timestamp + `WebhookReceipts` لمنع إعادة التشغيل؛ روابط العروض بـ 128-bit Token مخزّن كـ SHA-256 Hash مع `X-Robots-Tag: noindex` |
| **العزل على السيرفر** | مستخدم OS مستقل، قاعدة بيانات مستقلة، منفذ داخلي مستقل، Nginx vhost (`app.pharosline.com`)؛ لا لمس لملفات SuperMalaab أو شهاداته |
| **المراقبة والنسخ** | `/health`، Serilog منظم بـ `RunId`/`WorkspaceId` مع Redaction للأسرار والـ PII، شاشة «صحة النظام»، ونسخ احتياطي يومي مشفر مع اختبار استرجاع |

---

## 11. استراتيجية الاختبار الشامل (بعد كل مرحلة + الاختبار النهائي)

1. **Domain Unit Tests (`xUnit`):** معادلة التقييم، حد 50 مقابل 51، جميع أسباب الرفض في `SendingGate`، آلة الحالات، وإلغاء الموافقة عند تعديل النص.
2. **Integration Tests (SQL Server حقيقي):** إثبات فشل أي محاولة تسريب أو ربط بين مساحتين، Idempotency للإرسال والنشر، Webhooks مكررة، وتسلسل `AgentEvents`.
3. **External Contract & AI Quality Tests:** Mock/Replay لردود Claude وComposio + اختبار دقة على 50 Lead مقيّمين منك (هدف ≥ 80% توافق).
4. **End-to-End & Visual QA (`Playwright`):** السيناريو الكامل على المقاسات الـ 4 (`390`، `768`، `1024`، `1440`)، وضع Dark/Light، RTL/LTR، إعادة الاتصال، وWCAG AA.
5. **Security & Audit Review:** فحص الحزم (`dotnet list package --vulnerable` و`npm audit`)، فحص تسرب الأسرار، SSRF، وPrompt Injection.
