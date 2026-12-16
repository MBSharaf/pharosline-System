# ملحق المعمارية المجانية بالكامل — Zero-Cost ($0) Architecture Addendum

**التاريخ:** 16 ديسمبر 2026 · **القرار المعتمد:** تكلفة تشغيلية شهرية **\$0** + تأكيد `hearvy` = `ethanplusai/sellbird`

---

## مصفوفة الاستبدال المجاني الكامل (100% Free & Open Source Stack)

| الطبقة | البديل المجاني المعتمد (\$0) | ملاحظة هندسية وأمان |
|---|---|---|
| **Backend Runtime** | **ASP.NET Core `.NET 11` (`net11.0`)** (مثبت محلياً `11.0.100`) | مجاني ومفتوح المصدر (MIT)، مدعوم حتى 14 نوفمبر 2028 |
| **قاعدة البيانات** | **SQLite (افتراضي للتطوير والتشغيل المجاني)** + دعم **SQL Server Express** عبر `Database:Provider` | مجاني تماماً، يفعّل `PRAGMA foreign_keys = ON` لفرض Composite FKs وعزل المساحات بقوة قاعدة البيانات |
| **الجدولة والمهام** | **Hangfire** (LGPL) مع تخزين SQLite / SQL Server | مجاني بدون Redis |
| **التحديث اللحظي** | **ASP.NET Core SignalR** | مدمج ومجاني تماماً |
| **الواجهة والمكونات** | **React 19 + Vite + TypeScript + Tailwind v4 + Motion + Radix/shadcn + أنماط Animate UI / Vengeance UI / Forge UI (MIT فقط)** | استبعاد أي مكونات مدفوعة؛ كل الكود مفتوح المصدر ومجاني 100% |
| **محرك الذكاء الاصطناعي (`IAiProvider`)** | **بوابة متعددة المزودين المجانيين:**<br>1. **Ollama المحلي** (Qwen / Llama / Gemma / DeepSeek — مجاني بلا حدود)<br>2. **Groq Free Tier** / **Google Gemini API Free Tier** / **OpenRouter `:free`** / **GitHub Models Free**<br>3. **Claude / Local CLI Bridge** (عبر اشتراكك الحالي عند الرغبة) | لا ارتباط بمزود مدفوع واحد؛ تختار وتختبر المزود المجاني من خزنة الإعدادات بضغطة زر |
| **التكاملات والنشر** | **Composio Hobby (\$0)** (100K Tool Calls، 20K Managed، 50K Triggers/شهر) + **Gmail SMTP/IMAP (App Password — \$0)** كبديل مجاني لهيدرز RFC 8058 | 3 مفاتيح Composio معزولة لكل مساحة بدون أي تكلفة؛ مع حد تدفئة محافظ جداً (5–15 رسالة/يوم) لحماية حساب `@gmail.com` المجاني |
| **جلب العملاء (Lead Sourcing)** | **Overture Maps Places (\$0)** + **محرك الفحص الرقمي C# (\$0)** + **`ethanplusai/sellbird` Adapter (\$0)** + CSV & WebForm (\$0) | مجاني تماماً وبدون أي APIs مدفوعة |
| **توليد PDF للعروض** | **صفحة عرض تفاعلية + Print-to-PDF / Playwright Chromium (MIT — \$0)** | مجاني تماماً ويدعم العربية RTL |
| **الصوت والـ Avatar (V2)** | **Web Speech API / Edge-TTS (`ar-EG` مجاني بلا حدود)** + **Azure Speech Free F0 (500K حرف/شهر — \$0)** + **Whisper محلي** | صفر تكلفة شهرية حتى في المراحل الصوتية |
| **الريلز والـ Flow Skill (V2)** | **`Pharos.Bridge` المحلي** لتشغيل `flow-video` Skill على جهازك | مجاني تماماً |
