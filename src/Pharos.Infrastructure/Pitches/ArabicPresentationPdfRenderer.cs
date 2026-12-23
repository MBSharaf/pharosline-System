using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Logging;
using Pharos.Application.Pitches;

namespace Pharos.Infrastructure.Pitches;

/// <summary>Prints the <see cref="StudioDeck"/> page to a vector PDF with headless Chrome or Edge.</summary>
public sealed class ArabicPresentationPdfRenderer(ILogger<ArabicPresentationPdfRenderer> logger) : IPresentationPdfRenderer
{
    private static readonly string[] BrowserCandidates =
    [
        @"C:\Program Files\Google\Chrome\Application\chrome.exe",
        @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
        @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
        @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
        "/usr/bin/google-chrome",
        "/usr/bin/chromium",
        "/usr/bin/chromium-browser"
    ];

    public DeckHtml RenderHtml(PdfRenderInput input) => StudioDeck.Render(input);

    public async Task<PdfRenderOutput> RenderAsync(PdfRenderInput input, CancellationToken ct)
    {
        var html = StudioDeck.PrintDocument(input);
        var safeSlug = new string(input.TargetBusinessName
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')
            .ToArray()).Trim('-');
        if (string.IsNullOrWhiteSpace(safeSlug) || safeSlug.Length > 40)
            safeSlug = $"{input.WorkspaceSlug}-proposal";

        foreach (var browserPath in BrowserCandidates.Where(File.Exists))
        {
            var tempDir = Path.Combine(Path.GetTempPath(), $"pharos-pdf-{Guid.NewGuid():N}");
            var profileDir = Path.Combine(tempDir, "profile");
            Directory.CreateDirectory(profileDir);
            var htmlPath = Path.Combine(tempDir, "deck.html");
            var pdfPath = Path.Combine(tempDir, "deck.pdf");
            Process? proc = null;
            try
            {
                await File.WriteAllTextAsync(htmlPath, html, new UTF8Encoding(false), ct);
                var fileUri = new Uri(htmlPath).AbsoluteUri;

                proc = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = browserPath,
                        Arguments = $"--headless=new --disable-gpu --no-sandbox --disable-crash-reporter --no-first-run --user-data-dir=\"{profileDir}\" --no-pdf-header-footer --print-to-pdf=\"{pdfPath}\" \"{fileUri}\"",
                        UseShellExecute = false,
                        RedirectStandardOutput = false,
                        RedirectStandardError = false,
                        CreateNoWindow = true
                    }
                };

                proc.Start();
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(25));
                await proc.WaitForExitAsync(cts.Token);

                if (File.Exists(pdfPath))
                {
                    var pdfBytes = await File.ReadAllBytesAsync(pdfPath, ct);
                    if (pdfBytes.Length > 500 && pdfBytes[0] == (byte)'%' && pdfBytes[1] == (byte)'P')
                    {
                        return new PdfRenderOutput(pdfBytes, "application/pdf", $"{safeSlug}.pdf", true);
                    }
                }
            }
            catch (Exception ex)
            {
                try { if (proc is { HasExited: false }) proc.Kill(entireProcessTree: true); } catch { }
                logger.LogWarning(ex, "Headless browser {Browser} PDF rendering failed; trying next candidate.", browserPath);
            }
            finally
            {
                proc?.Dispose();
                try { Directory.Delete(tempDir, true); } catch { }
            }
        }

        var htmlBytes = Encoding.UTF8.GetBytes(html);
        return new PdfRenderOutput(htmlBytes, "text/html; charset=utf-8", $"{safeSlug}.html", false);
    }
}
