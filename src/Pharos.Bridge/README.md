# Pharos.Bridge — جسر `flow-video` المحلي الآمن (المرحلة 2.8)

برنامج خفيف يعمل على جهاز المالك باتصال صادر فقط (Outbound Polling) — بدون فتح أي منفذ على جهازك — لتشغيل مهارة **`flow-video`** فقط (Allowlist صارمة) وبموافقة صريحة على كل خطوة من داخل الداشبورد.

## خطوات التشغيل السريعة (Windows PowerShell)
1. من داخل الداشبورد ← أي مشروع ← **استوديو المحتوى** ← اضغط **«توليد Bridge Token»** وانسخه.
2. شغّل الأمر التالي على جهازك:
```powershell
$env:PHAROS_API_URL = "http://127.0.0.1:5080"
$env:PHAROS_BRIDGE_TOKEN = "phbridge_..."
# مثال لربط أمر تشغيل flow-video Skill المحلي على جهازك (يستقبل $env:PHAROS_PROMPT_FILE ويكتب النتيجة في $env:PHAROS_OUTPUT_FILE)
$env:PHAROS_FLOW_VIDEO_CMD = "python C:\path\to\flow-video\run.py --prompt-file $env:PHAROS_PROMPT_FILE --out $env:PHAROS_OUTPUT_FILE"
dotnet run --project src/Pharos.Bridge/Pharos.Bridge.csproj
```
> **المسار اليدوي البديل:** إذا كان جهازك مغلقاً أو لم تشغّل `Pharos.Bridge`، يمكنك دائماً نسخ برومبت `flow-video` الجاهز ورفع ملف الفيديو/الصور يدوياً مباشرةً داخل استوديو المحتوى.
