# التشغيل الحقيقي على السيرفر

## الصورة

| الجزء | المكان |
|---|---|
| النظام (API + الواجهة + المهام المجدولة) | حاوية واحدة `pharos-app` على السيرفر، `127.0.0.1:5180` ورا nginx وHTTPS |
| قاعدة البيانات | Supabase (باريس، الخطة المجانية)، schema اسمها `pharos`، والمهام في `pharos_jobs`. الـ Data API مقفول |
| مفاتيح التشفير والملفات | `/opt/pharos/data` على السيرفر |
| الأسرار | `/opt/pharos/secrets` (root بس). مفيش أي سر في الريبو |
| النسخ الاحتياطي | `/opt/pharos/server-backup.sh` كل يوم 3:30 صباحاً، مشفر، آخر 14 يوم في `/opt/pharos/backups` |

SuperMalaab وDentTag وn8n وpharosline.com على نفس السيرفر ومستقلين تماماً. ممنوع لمس ملفاتهم.

## النشر

من جذر المشروع في Git Bash:

```bash
bash deploy/deploy.sh
```

بيبني على جهازك، ويرفع، ويبني الحاوية، ويستنى `/api/health`. الـ Migrations بتشتغل لوحدها مع التشغيل.

الرجوع للنسخة السابقة (لو مفيش Migration جديدة اتضافت):

```bash
ssh root@SERVER 'docker tag pharos-app:previous pharos-app:latest && cd /opt/pharos/build && docker compose up -d --no-build --force-recreate'
```

## تعديل قاعدة البيانات

1. عدّل الكيان و`PharosDbContext`.
2. `dotnet ef migrations add اسم_واضح -p src/Pharos.Infrastructure -s src/Pharos.Infrastructure -o Persistence/Migrations`
3. ضيف المقابل لـ SQLite المحلي في `DatabaseSeeder.cs`.
4. شغّل الاختبارات على Postgres كمان: متغير `PHAROS_TEST_POSTGRES` بعنوان سيرفر Postgres للتجربة.

## استرجاع نسخة احتياطية

```bash
openssl enc -d -aes-256-cbc -pbkdf2 -iter 210000 -pass file:/opt/pharos/secrets/backup_passphrase -in BACKUP.enc | tar -xz -C /tmp/restore
```

جواها `pharos.sql` (قاعدة البيانات) و`data.tar` (مفاتيح التشفير والملفات). من غير `data/keys` المفاتيح المحفوظة في الخزنة مابتتفكش، فالاتنين لازم يرجعوا مع بعض. و`backup_passphrase` لازم يكون منه نسخة برّه السيرفر.

## ربط Claude

الإعدادات والخزنة ← ربط Claude ← إنشاء مفتاح. العنوان `/mcp`. الأدوات: قراءة، ورسالة بصوت فيروز (`tell_owner`)، واقتراح (`propose_lead_run`). مفيش أداة إرسال أو نشر أو تعديل إعدادات، وأسماء الأشخاص وإيميلاتهم وأرقامهم مابتخرجش.

## المكالمة الحية مع فيروز

المتصفح بيكلم جوجل مباشرة بتصريح لمرة واحدة بيطلعه السيرفر (`/api/fawzy/call/start`)، ومفتاح `GeminiFree` مابيخرجش من السيرفر. صوت المالك وأسماء الشركات اللي فيروز بتقولها بيوصلوا لجوجل، والإيميلات والأرقام لأ. المكالمة بتقفل لوحدها بعد 3 دقايق سكوت.

تجربة مكالمة حقيقية من الاختبار: `E2E_ONLY=call-e2e.mjs` مع `E2E_LIVE_TICKETS` (ملف فيه رد `call/start` في سطر) و`E2E_MIC_WAV` (تسجيل wav فيه الأسئلة).

## حدود معروفة

- باقة Gemini المجانية ليها حد استخدام. لما يخلص، المكالمة بترجع للكلام بالدور والصوت لـ Edge.

- Supabase المجاني بيوقف المشروع بعد أسبوع من غير نشاط. النظام بيكلم القاعدة كل دقيقتين، فطول ما السيرفر شغال القاعدة نشطة.
- الاتصال بالقاعدة مشفر (TLS) من غير تثبيت شهادة Supabase.
- الـ Bridge بتاع `flow-video` بيشتغل على جهاز المالك بس.
