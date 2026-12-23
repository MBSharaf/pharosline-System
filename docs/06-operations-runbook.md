# دليل التشغيل الموجز — PHAROSLINE Dashboards Operations Runbook

**الإصدار:** 2.11 (الإصدار الإنتاجي المكتمل — `$0` Stack) · **التاريخ:** 17 ديسمبر 2026

---

## 1. تشغيل المنظومة محلياً (Windows)

افتح نافذتي PowerShell داخل مجلد المشروع `d:\pharosline dashboard`:

### أ. تشغيل الخادم الخلفي (`ASP.NET Core .NET 11` — المنفذ `5080`)
```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet run --project src/Pharos.Api/Pharos.Api.csproj --launch-profile http
```
- رابط الصحة الفوري: `http://127.0.0.1:5080/api/health`
- لوحة مهام Hangfire المجدولة (محمية بدخول المالك فقط): `http://127.0.0.1:5080/hangfire`

### ب. تشغيل الواجهة الأمامية (`React 19 + Vite` — المنفذ `5173`)
```powershell
npm.cmd --prefix clients/web run dev
```
- افتح المتصفح على: `http://localhost:5173`

### ج. تشغيل عامل `Pharos.Bridge` المحلي (اختياري — لمهارة `flow-video` فقط)
```powershell
$env:PHAROS_BRIDGE_API_URL = 'http://127.0.0.1:5080'
$env:PHAROS_BRIDGE_TOKEN   = '<التوكن المولّد من شاشة استوديو المحتوى>'
dotnet run --project src/Pharos.Bridge/Pharos.Bridge.csproj
```
> لا يفتح `Pharos.Bridge` أي منافذ واردة على جهازك؛ يتصل للخارج فقط ويلتزم بقائمة Allowlist محصورة في `flow-video` بعد موافقتك على كل خطوة.

---

## 2. المهام المجدولة التلقائية (Hangfire — بتوقيت القاهرة)

| المهمة | التوقيت | الوظيفة |
|---|---|---|
| `daily-leads-run` | 07:00 صباحاً يومياً | تشغيل الوكلاء الثلاثة بالتوازي وبعزل تام (`PHAROSLINE`, `SuperMalaab`, `DentTag`) |
| `daily-morning-brief` | 08:00 صباحاً يومياً | توليد التقرير الصباحي الموثق 100% بأرقام SQL |
| `egypt-seasonal-alerts` | 08:15 صباحاً يومياً | فحص تقويم مواسم مصر وإرسال تنبيهات SignalR قبل 60 يوماً |
| `outreach-followups` | كل 15 دقيقة | معالجة رسائل المتابعة المجدولة (`Day +3 / +7`) مع `SendingGate` و`Stop-on-Reply` |
| `social-health-and-inbox-sync` | كل 10 دقائق | فحص صلاحية توكنات السوشيال (`Expired`) ومزامنة الـ Inbox الاحتياطية |
| `content-publish-scheduler` | كل دقيقتين | نشر المنشورات/الريلز المجدولة والمعتمدة عبر Composio مرة واحدة فقط (`Idempotency-Key`) |

---

## 3. النسخ الاحتياطي المشفر والاسترجاع (`AES-256 + HMAC-SHA256`)

جميع البيانات الحساسة موجودة في `.secrets/pharos-dev.db` ومفاتيح التشفير في `.secrets/dataprotection-keys/` وملفات معرفة فيروز في `knowledge/`.

### أخذ نسخة احتياطية مشفّرة (أثناء تشغيل السيرفر بأمان عبر SQLite Online Backup API)
```powershell
powershell -ExecutionPolicy Bypass -File scripts/backup-restore.ps1 -Mode Backup -Passphrase "ضع_كلمة_مرور_قوية_من_12_حرفاً_على_الأقل"
```
تُحفظ النسخة المشفّرة في `.secrets/backups/pharos-backup-YYYYMMDD-HHMMSS.enc`.

### استرجاع نسخة احتياطية والتحقق من بصمات SHA-256 وسلامة SQLite
```powershell
powershell -ExecutionPolicy Bypass -File scripts/backup-restore.ps1 -Mode Restore -BackupFile ".secrets\backups\<filename>.enc" -RestoreDir ".\restore-staging" -Passphrase "نفس_كلمة_المرور"
```
بعد التأكد من نجاح التحقق (`dbIntegrity: ok`, `fkViolations: 0`), أوقف `Pharos.Api` ثم انقل `pharos-dev.db` ومجلد `dataprotection-keys` إلى `.secrets/`.

### تشغيل بروفة تحقق كاملة بدون لمس قاعدة البيانات الحية
```powershell
powershell -ExecutionPolicy Bypass -File scripts/backup-restore.ps1 -Mode Drill -Passphrase "PharosDrill!2026#Audit"
```

---

## 4. تشغيل جميع الاختبارات (للتحقق بعد أي تحديث)

```powershell
# 1. اختبارات الباك اند الكاملة (39 Domain + 11 Integration)
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet test PharosDashboards.slnx --no-restore -m:1 --disable-build-servers

# 2. بناء الواجهة الأمامية وفحص TypeScript
npm.cmd --prefix clients/web run build

# 3. اختبار Playwright الشامل (17 شاشة + 4 مقاسات + RTL/LTR + WCAG 2.2 AA)
npm.cmd --prefix clients/web run e2e
```

---

## 5. استكشاف الأعطال السريع وإجراءات الطوارئ

1. **إيقاف الإرسال الفوري (Kill Switch):** اضغط زر الطوارئ العام في شاشة **الرئيسية التنفيذية** أو زر طوارئ المساحة داخل المشروع المعني — يتوقف كل إرسال آلي ومجدول فوراً.
2. **انتهاء صلاحية حساب سوشيال (`Expired`):** افتح تبويب **السوشيال والحسابات** في المشروع، اضغط **«إعادة التوثيق»** عبر مفتاح Composio الخاص بنفس المساحة، ثم أكّد قفل الهوية (`Account Identity Lock`).
3. **عدم استجابة الصوت في «فيروز»:** تأكد من صلاحية المايك في المتصفح ووجود مفتاح `GroqFree` صالح داخل **الإعدادات والخزنة** (وأن `edge-tts` متاح لصوت العامية المصرية المجاني).
4. **قاعدة البيانات المقفولة أثناء التحديث (`dotnet test`):** أوقف نافذة `Pharos.Api` الحية قبل تشغيل `dotnet test`، ثم أعد تشغيلها بعد انتهاء الاختبارات.
