# PHAROSLINE Dashboards — AI-Powered Agency Operating System ($0 Stack)

نظام تشغيل ذكي ومتكامل لوكالة **PHAROSLINE** بثلاث مساحات عمل معزولة بالكامل:
- **PHAROSLINE Agency** (`/pharosline`)
- **SuperMalaab** (`/supermalaab`)
- **DentTag** (`/denttag`)

## المعمارية المجانية بالكامل ($0)
- **Backend:** ASP.NET Core (`.NET 11`) · Clean Architecture · EF Core (SQLite محلياً / SQL Server اختياري) · SignalR · Hangfire (LGPL).
- **Frontend:** React 19 + Vite + TypeScript + Tailwind CSS v4 + Motion + Apple Glassy Design System (Dark & Light · RTL عربي افتراضي + EN).
- **AI & Integrations Vault:** خزنة مشفّرة بـ ASP.NET Data Protection خارج قاعدة البيانات تدعم: `Ollama` المحلي، `Gemini Free`، `Groq Free`، `OpenRouter Free`، `GitHub Models Free`، `Composio Hobby ($0)` بمفتاح مستقل لكل مساحة، و`Sellbird` (`ethanplusai/sellbird`).

## التشغيل المحلي (المرحلة 2.1)

### 1. تشغيل الـ Backend API (المنفذ `5080`)
```powershell
dotnet run --project src/Pharos.Api/Pharos.Api.csproj
```

### 2. تشغيل الواجهة الأمامية (المنفذ `5173`)
```powershell
npm.cmd --prefix clients/web run dev
```

### 3. تشغيل الاختبارات
```powershell
dotnet test PharosDashboards.slnx --no-restore
```

## الوثائق الهندسية
- [01-prd.md](docs/01-prd.md) — وثيقة متطلبات المنتج (PRD)
- [02-system-design.md](docs/02-system-design.md) — التصميم الهندسي والمعماري
- [03-erd.md](docs/03-erd.md) — مخطط قاعدة البيانات الكامل
- [04-roadmap.md](docs/04-roadmap.md) — خطة التنفيذ ومتابعة التقدم
- [05-zero-cost-addendum.md](docs/05-zero-cost-addendum.md) — ملحق المعمارية المجانية ($0)
- [06-operations-runbook.md](docs/06-operations-runbook.md) — دليل التشغيل
- [08-independent-review.md](docs/08-independent-review.md) — المراجعة المستقلة والمشاكل المفتوحة
