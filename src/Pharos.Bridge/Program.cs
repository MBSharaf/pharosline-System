using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

// PHAROSLINE Local Skill Bridge (Phase 2.8)
// - Outbound-only HTTPS/HTTP polling (ZERO listening ports on your PC!)
// - Strict Skill Allowlist: ONLY "flow-video" can ever be executed
// - Isolated per-job temp working directory + per-step Owner approval enforced by API

var apiBaseUrl = (Environment.GetEnvironmentVariable("PHAROS_API_URL") ?? "http://127.0.0.1:5080").TrimEnd('/');
var bridgeToken = Environment.GetEnvironmentVariable("PHAROS_BRIDGE_TOKEN")?.Trim();
var workerName = Environment.GetEnvironmentVariable("PHAROS_BRIDGE_WORKER") ?? $"{Environment.MachineName}-bridge";
var flowVideoCommand = Environment.GetEnvironmentVariable("PHAROS_FLOW_VIDEO_CMD")?.Trim();
var pollIntervalSeconds = int.TryParse(Environment.GetEnvironmentVariable("PHAROS_BRIDGE_POLL_SEC"), out var sec) ? Math.Clamp(sec, 3, 60) : 8;

var allowedSkills = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "flow-video" };
var jsonOpts = new JsonSerializerOptions(JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

Console.WriteLine("============================================================");
Console.WriteLine("  PHAROSLINE Local Skill Bridge (Pharos.Bridge v2.8)");
Console.WriteLine($"  API Endpoint : {apiBaseUrl}");
Console.WriteLine($"  Worker Name  : {workerName}");
Console.WriteLine($"  Allowlist    : {string.Join(", ", allowedSkills)}");
Console.WriteLine("  Listening    : NONE (Outbound-Only Polling)");
Console.WriteLine("============================================================");

if (string.IsNullOrWhiteSpace(bridgeToken))
{
    Console.Error.WriteLine("[ERROR] PHAROS_BRIDGE_TOKEN is not set.");
    Console.Error.WriteLine("Generate a Bridge Token inside PHAROSLINE Dashboards -> Content Studio -> Pharos.Bridge, then set:");
    Console.Error.WriteLine("  $env:PHAROS_BRIDGE_TOKEN = \"phbridge_...\"");
    return 1;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
    Console.WriteLine("\nShutting down Pharos.Bridge cleanly...");
};

using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
http.DefaultRequestHeaders.Add("X-Pharos-Bridge-Token", bridgeToken);
http.DefaultRequestHeaders.Add("X-Pharos-Bridge-Worker", workerName);

while (!cts.IsCancellationRequested)
{
    try
    {
        using var pollResp = await http.PostAsync($"{apiBaseUrl}/api/bridge/poll", null, cts.Token);
        if (pollResp.StatusCode == HttpStatusCode.Unauthorized)
        {
            Console.Error.WriteLine($"[{DateTime.Now:HH:mm:ss}] Unauthorized — verify PHAROS_BRIDGE_TOKEN.");
            await Task.Delay(TimeSpan.FromSeconds(15), cts.Token);
            continue;
        }

        if (pollResp.StatusCode == HttpStatusCode.NoContent)
        {
            await Task.Delay(TimeSpan.FromSeconds(pollIntervalSeconds), cts.Token);
            continue;
        }

        if (!pollResp.IsSuccessStatusCode)
        {
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] API returned {(int)pollResp.StatusCode}; retrying...");
            await Task.Delay(TimeSpan.FromSeconds(pollIntervalSeconds), cts.Token);
            continue;
        }

        var job = await pollResp.Content.ReadFromJsonAsync<BridgeJobPayload>(jsonOpts, cts.Token);
        if (job is null) continue;

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Claimed approved job {job.Id} ({job.WorkspaceSlug} / {job.SkillName}): {job.ContentTitle}");

        // Local double-check of strict skill allowlist
        if (!allowedSkills.Contains(job.SkillName))
        {
            await ReportCompletionAsync(http, apiBaseUrl, job.Id, false, null, null, null, null,
                $"Local Pharos.Bridge refused non-allowlisted skill '{job.SkillName}'.", cts.Token);
            continue;
        }

        var workDir = Path.Combine(Path.GetTempPath(), "pharos-bridge-jobs", job.Id.ToString("N"));
        Directory.CreateDirectory(workDir);
        try
        {
            var promptFile = Path.Combine(workDir, "prompt.txt");
            var paramsFile = Path.Combine(workDir, "params.json");
            var outputFile = Path.Combine(workDir, "output.mp4");

            await File.WriteAllTextAsync(promptFile, job.PromptText, cts.Token);
            await File.WriteAllTextAsync(paramsFile, job.ParametersJson, cts.Token);

            if (string.IsNullOrWhiteSpace(flowVideoCommand))
            {
                Console.WriteLine($"[INFO] PHAROS_FLOW_VIDEO_CMD is not configured. Prompt saved to: {promptFile}");
                Console.WriteLine("[INFO] Reporting helpful status back to Dashboard so you can upload the video manually or set PHAROS_FLOW_VIDEO_CMD.");
                await ReportCompletionAsync(http, apiBaseUrl, job.Id, false, null, null, null,
                    $"Prompt exported to {promptFile}",
                    "لم يتم تعيين متغير PHAROS_FLOW_VIDEO_CMD على جهازك لتشغيل flow-video تلقائياً — يمكنك تعيينه أو رفع الفيديو من المسار اليدوي.",
                    cts.Token);
                continue;
            }

            var psi = new ProcessStartInfo
            {
                FileName = "powershell",
                ArgumentList = { "-NoProfile", "-Command", flowVideoCommand },
                WorkingDirectory = workDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            psi.Environment["PHAROS_PROMPT_FILE"] = promptFile;
            psi.Environment["PHAROS_PARAMS_FILE"] = paramsFile;
            psi.Environment["PHAROS_OUTPUT_FILE"] = outputFile;
            psi.Environment["PHAROS_WORKSPACE_SLUG"] = job.WorkspaceSlug;

            using var proc = Process.Start(psi)!;
            var stdout = await proc.StandardOutput.ReadToEndAsync(cts.Token);
            var stderr = await proc.StandardError.ReadToEndAsync(cts.Token);
            await proc.WaitForExitAsync(cts.Token);

            if (proc.ExitCode == 0 && File.Exists(outputFile))
            {
                var videoBytes = await File.ReadAllBytesAsync(outputFile, cts.Token);
                var b64 = Convert.ToBase64String(videoBytes);
                await ReportCompletionAsync(http, apiBaseUrl, job.Id, true,
                    $"flow-video-{job.WorkspaceSlug}-{job.Id.ToString("N")[..6]}.mp4",
                    "video/mp4",
                    b64,
                    stdout.Trim(),
                    null,
                    cts.Token);
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Uploaded flow-video output ({videoBytes.Length:N0} bytes) successfully!");
            }
            else
            {
                await ReportCompletionAsync(http, apiBaseUrl, job.Id, false, null, null, null,
                    stdout.Trim(),
                    string.IsNullOrWhiteSpace(stderr) ? $"flow-video exited with code {proc.ExitCode}." : stderr.Trim(),
                    cts.Token);
            }
        }
        finally
        {
            try { if (Directory.Exists(workDir)) Directory.Delete(workDir, true); } catch { }
        }
    }
    catch (OperationCanceledException)
    {
        break;
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Poll error: {ex.Message}");
        try { await Task.Delay(TimeSpan.FromSeconds(pollIntervalSeconds), cts.Token); } catch { break; }
    }
}

return 0;

static async Task ReportCompletionAsync(
    HttpClient http,
    string apiBaseUrl,
    Guid jobId,
    bool succeeded,
    string? fileName,
    string? contentType,
    string? base64,
    string? log,
    string? error,
    CancellationToken ct)
{
    var resp = await http.PostAsJsonAsync($"{apiBaseUrl}/api/bridge/jobs/{jobId}/complete", new
    {
        succeeded,
        outputFileName = fileName,
        outputContentType = contentType,
        outputBase64 = base64,
        outputLog = log,
        errorMessage = error
    }, ct);
    if (!resp.IsSuccessStatusCode)
    {
        Console.Error.WriteLine($"[WARN] Failed to report completion for job {jobId}: {(int)resp.StatusCode}");
    }
}

sealed record BridgeJobPayload(
    Guid Id,
    Guid WorkspaceId,
    string WorkspaceSlug,
    Guid ContentItemId,
    string ContentTitle,
    Guid ContentVersionId,
    string SkillName,
    string Status,
    string PromptText,
    string ParametersJson);
