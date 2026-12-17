using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using Pharos.Application.Pitches;
using Pharos.Domain.Pitches;

namespace Pharos.Infrastructure.Pitches;

/// <summary>
/// Zero-Cost ($0) Agency-Grade Multi-Template Arabic RTL & English Vector PDF Renderer.
/// Supports 3 bespoke visual Design Systems inspired directly by the founder's reference decks:
/// 1. bento-modern       — Crisp Light Canvas + Obsidian Bento Containers + Vibrant Workspace Accent + Stepped Feature Bars
/// 2. editorial-proposal — Swiss White + Jet Black Dramatic Panels + 01-04 Vertical Pillar Columns + Device Mockup Frame
/// 3. liquid-glass-dark  — PHAROSLINE Luxury Obsidian Dark Glass
/// Renders real binary %PDF-1.4 vector files via local Google Chrome / Microsoft Edge Headless with flawless Arabic shaping.
/// </summary>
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

    private sealed record WorkspacePalette(string Primary, string Bright, string Deep, string SoftTint, string TextOnBright, string TextOnDeep);

    private static string? _cachedLogoDataUri;

    public async Task<PdfRenderOutput> RenderAsync(PdfRenderInput input, CancellationToken ct)
    {
        var html = BuildPrintableDeckHtml(input);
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
                cts.CancelAfter(TimeSpan.FromSeconds(12));
                await proc.WaitForExitAsync(cts.Token);

                if (File.Exists(pdfPath))
                {
                    var pdfBytes = await File.ReadAllBytesAsync(pdfPath, ct);
                    if (pdfBytes.Length > 500 && pdfBytes[0] == (byte)'%' && pdfBytes[1] == (byte)'P')
                    {
                        return new PdfRenderOutput(pdfBytes, "application/pdf", $"{safeSlug}-{input.TemplateKey}.pdf", true);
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
        return new PdfRenderOutput(htmlBytes, "text/html; charset=utf-8", $"{safeSlug}-{input.TemplateKey}.html", false);
    }

    private static WorkspacePalette ResolvePalette(string slug, string accentHex) => slug.ToLowerInvariant() switch
    {
        "supermalaab" => new("#0B6E4F", "#34D399", "#064E3B", "#ECFDF5", "#0B1210", "#FFFFFF"),
        "denttag" => new("#0F766E", "#2DD4BF", "#115E59", "#F0FDFA", "#081C1B", "#FFFFFF"),
        _ => new(string.IsNullOrWhiteSpace(accentHex) ? "#DD9933" : accentHex, "#F5C518", "#1F1B14", "#FBF5E6", "#11100E", "#FFFFFF")
    };

    private static string? GetEmbeddedLogoDataUri()
    {
        if (_cachedLogoDataUri is not null) return _cachedLogoDataUri;
        string[] paths =
        [
            Path.Combine(AppContext.BaseDirectory, "assets", "brand", "pharosline-logo.png"),
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "assets", "brand", "pharosline-logo.png")),
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "assets", "brand", "pharosline-logo.png")),
            Path.GetFullPath(Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "assets", "brand", "pharosline-logo.png"))
        ];
        var found = paths.FirstOrDefault(File.Exists);
        if (found is null) return null;
        try
        {
            var b64 = Convert.ToBase64String(File.ReadAllBytes(found));
            _cachedLogoDataUri = $"data:image/png;base64,{b64}";
            return _cachedLogoDataUri;
        }
        catch { return null; }
    }

    public static string BuildPrintableDeckHtml(PdfRenderInput input)
    {
        var template = DeckTemplates.Normalize(input.TemplateKey);
        var palette = ResolvePalette(input.WorkspaceSlug, input.AccentHex);
        var isEn = input.Language.Equals("en", StringComparison.OrdinalIgnoreCase);
        var dir = isEn ? "ltr" : "rtl";
        var lang = isEn ? "en" : "ar";
        var logoUri = GetEmbeddedLogoDataUri();

        return template switch
        {
            DeckTemplates.EditorialProposal => BuildEditorialProposalHtml(input, palette, isEn, dir, lang, logoUri),
            DeckTemplates.LiquidGlassDark => BuildLiquidGlassDarkHtml(input, palette, isEn, dir, lang, logoUri),
            _ => BuildBentoModernHtml(input, palette, isEn, dir, lang, logoUri)
        };
    }

    private static string Esc(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);

    private static string BrandMarkHtml(string workspaceNameEn, string? logoUri, string bgHex, string textHex)
    {
        if (!string.IsNullOrEmpty(logoUri))
            return $"<div class=\"brand-logo\"><img src=\"{logoUri}\" alt=\"Logo\" /></div>";
        var initial = string.IsNullOrWhiteSpace(workspaceNameEn) ? "P" : workspaceNameEn[..1].ToUpperInvariant();
        return $"<div class=\"brand-logo\" style=\"background:{bgHex};color:{textHex};\">{Esc(initial)}</div>";
    }

    // =========================================================================
    // TEMPLATE 1: BENTO MODERN (Inspired by Uploaded Reference Image 1)
    // Crisp White/Light Mist + Obsidian Rounded Hero + Vibrant Brand Bento Cards
    // =========================================================================
    private static string BuildBentoModernHtml(PdfRenderInput input, WorkspacePalette pal, bool isEn, string dir, string lang, string? logoUri)
    {
        var sb = new StringBuilder(16384);
        var year = input.CreatedAt.Year;
        var total = input.Slides.Count;

        sb.Append($$"""
            <!DOCTYPE html>
            <html lang="{{lang}}" dir="{{dir}}">
            <head>
              <meta charset="utf-8" />
              <title>{{Esc(input.PresentationTitle)}}</title>
              <style>
                @page { size: A4 landscape; margin: 0; }
                * { box-sizing: border-box; margin: 0; padding: 0; }
                body { font-family: 'Segoe UI', 'Tahoma', 'Arial', sans-serif; background: #F5F6F8; color: #111315; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
                .slide {
                  width: 297mm; height: 210mm; padding: 13mm 16mm;
                  background: #F7F8FA; display: flex; flex-direction: column; justify-content: space-between;
                  page-break-after: always; break-after: page; overflow: hidden; position: relative;
                }
                .slide:last-child { page-break-after: auto; break-after: auto; }
                .nav { display: flex; justify-content: space-between; align-items: center; font-size: 10.5px; color: #525866; padding-bottom: 8px; }
                .nav-brand { display: flex; align-items: center; gap: 8px; font-weight: 900; color: #111315; font-size: 13px; }
                .brand-logo { width: 28px; height: 28px; border-radius: 8px; background: #FFFFFF; border: 1px solid #E2E5EB; display: flex; align-items: center; justify-content: center; font-weight: 900; overflow: hidden; padding: 3px; }
                .brand-logo img { width: 100%; height: 100%; object-fit: contain; }
                .nav-links { display: flex; gap: 18px; font-weight: 600; opacity: 0.7; }
                .year-pill { background: #111315; color: #FFFFFF; padding: 4px 12px; border-radius: 999px; font-weight: 800; font-size: 10.5px; }
                .stage { flex: 1; display: flex; flex-direction: column; justify-content: center; gap: 14px; padding: 8px 0; }
                .obsidian-hero {
                  background: radial-gradient(circle at 80% 25%, {{pal.Primary}}44 0%, #111315 58%);
                  color: #FFFFFF; border-radius: 26px; padding: 26px 30px;
                  display: flex; justify-content: space-between; align-items: center; gap: 22px; min-height: 92mm;
                }
                .hero-pillars { display: flex; gap: 10px; }
                .hero-pillar {
                  width: 24mm; height: 72mm; border-radius: 18px;
                  background: linear-gradient(180deg, rgba(255,255,255,0.16) 0%, {{pal.Bright}}40 50%, rgba(255,255,255,0.06) 100%);
                  border: 1px solid rgba(255,255,255,0.15);
                }
                .bento-3 { display: grid; grid-template-columns: 1.5fr 1fr 1.1fr; gap: 12px; }
                .bento-card { border-radius: 20px; padding: 16px 20px; display: flex; flex-direction: column; justify-content: space-between; }
                .bg-bright { background: {{pal.Bright}}; color: {{pal.TextOnBright}}; }
                .bg-deep { background: {{pal.Deep}}; color: {{pal.TextOnDeep}}; }
                .bg-dark { background: #111315; color: #FFFFFF; }
                .bg-gray { background: #ECEEF2; color: #111315; }
                .bg-white { background: #FFFFFF; border: 1px solid #E4E7EC; color: #111315; }
                .title-xl { font-size: 34px; font-weight: 900; line-height: 1.2; }
                .title-lg { font-size: 28px; font-weight: 900; line-height: 1.25; color: #111315; }
                .sub { font-size: 14px; color: #4B5563; line-height: 1.55; }
                .sub-light { font-size: 14px; color: rgba(255,255,255,0.82); line-height: 1.55; }
                .pill-tag { display: inline-flex; align-items: center; gap: 6px; padding: 5px 14px; border-radius: 999px; font-size: 11px; font-weight: 800; background: {{pal.Deep}}; color: #FFFFFF; width: fit-content; }
                .dot { width: 8px; height: 8px; border-radius: 999px; background: {{pal.Bright}}; display: inline-block; }
                .agenda-grid { display: grid; grid-template-columns: repeat(3, 1fr); gap: 12px; }
                .agenda-tile { border-radius: 18px; padding: 16px 18px; min-height: 36mm; display: flex; flex-direction: column; justify-content: space-between; }
                .bar-stack { display: flex; flex-direction: column; gap: 12px; }
                .bar-row { border-radius: 16px; padding: 15px 20px; display: flex; justify-content: space-between; align-items: center; gap: 16px; }
                .footer { display: flex; justify-content: space-between; align-items: center; font-size: 10.5px; color: #6B7280; border-top: 1px solid #E5E7EB; padding-top: 8px; }
                .ltr { direction: ltr; unicode-bidi: embed; }
              </style>
            </head>
            <body>
            """);

        foreach (var sl in input.Slides)
        {
            sb.Append($$"""
              <section class="slide">
                <div class="nav">
                  <div class="nav-brand">
                    {{BrandMarkHtml(input.WorkspaceNameEn, logoUri, pal.Primary, pal.TextOnBright)}}
                    <span>{{Esc(input.WorkspaceNameAr)}} · {{Esc(input.WorkspaceNameEn)}}</span>
                  </div>
                  <div class="nav-links">
                    <span>{{Esc(input.TargetBusinessName)}}</span>
                    <span>•</span>
                    <span>{{Esc(input.TargetCity)}}</span>
                  </div>
                  <span class="year-pill">{{sl.SlideNumber}} / {{total}} · {{year}}</span>
                </div>
                <div class="stage">
            """);

            switch (sl.Kind)
            {
                case "Cover":
                    sb.Append($$"""
                      <div class="obsidian-hero">
                        <div style="flex:1;display:flex;flex-direction:column;gap:12px;">
                          <span class="pill-tag" style="background:{{pal.Bright}};color:{{pal.TextOnBright}};"><span class="dot" style="background:#111315;"></span> {{Esc(input.WorkspaceNameEn)}}</span>
                          <div class="title-xl">{{Esc(sl.Title)}}</div>
                          <div class="sub-light">{{Esc(sl.Subtitle)}}</div>
                        </div>
                        <div class="hero-pillars">
                          <div class="hero-pillar"></div>
                          <div class="hero-pillar" style="opacity:0.75;"></div>
                          <div class="hero-pillar" style="opacity:0.5;"></div>
                        </div>
                      </div>
                      <div class="bento-3">
                        <div class="bento-card bg-bright">
                          <div style="font-size:11px;font-weight:800;opacity:0.75;">{{(isEn ? "CORE FOCUS" : "المحور الرئيسي")}}</div>
                          <div style="font-size:15px;font-weight:900;margin-top:6px;">{{Esc(sl.Bullets.ElementAtOrDefault(0) ?? input.BrandTaglineAr)}}</div>
                        </div>
                        <div class="bento-card bg-white">
                          <div style="font-size:11px;font-weight:700;color:#6B7280;">{{Esc(sl.MetricLabel ?? input.WorkspaceNameAr)}}</div>
                          <div style="font-size:22px;font-weight:900;color:#111315;margin-top:6px;">{{Esc(sl.MetricValue ?? input.WorkspaceNameEn)}}</div>
                        </div>
                        <div class="bento-card bg-deep">
                          <div style="font-size:11px;font-weight:700;opacity:0.8;">{{(isEn ? "PREPARED FOR" : "عرض مخصص لـ")}}</div>
                          <div style="font-size:15px;font-weight:900;margin-top:6px;">{{Esc(input.TargetBusinessName)}}</div>
                          <div style="font-size:11px;opacity:0.85;margin-top:4px;">{{Esc(sl.Bullets.ElementAtOrDefault(2) ?? input.TargetCity)}}</div>
                        </div>
                      </div>
                    """);
                    break;

                case "Agenda":
                    sb.Append("<div class=\"agenda-grid\">");
                    for (var i = 0; i < Math.Min(6, sl.Bullets.Count); i++)
                    {
                        var cls = i == 2 ? "bg-bright" : i == 3 ? "bg-deep" : "bg-gray";
                        sb.Append($"""
                          <div class="agenda-tile {cls}">
                            <span style="font-size:11px;font-weight:900;opacity:0.65;">0{i + 1}</span>
                            <div style="font-size:15px;font-weight:800;line-height:1.45;">{Esc(sl.Bullets[i])}</div>
                          </div>
                        """);
                    }
                    sb.Append($$"""
                      </div>
                      <div style="display:flex;justify-content:space-between;align-items:flex-end;margin-top:10px;">
                        <div class="title-xl">{{Esc(sl.Title)}}</div>
                        <div class="sub" style="max-width:42%;text-align:{{(isEn ? "right" : "left")}};">{{Esc(sl.Subtitle)}}</div>
                      </div>
                    """);
                    break;

                case "ProductModules":
                case "Pricing":
                    sb.Append($$"""
                      <div style="display:grid;grid-template-columns:1fr 1.65fr;gap:22px;align-items:center;">
                        <div style="display:flex;flex-direction:column;gap:14px;">
                          <span class="pill-tag"><span class="dot"></span> {{Esc(sl.MetricLabel ?? sl.Kind)}}</span>
                          <div class="title-xl">{{Esc(sl.Title)}}</div>
                          <div class="sub">{{Esc(sl.Subtitle)}}</div>
                          <div class="bento-card bg-white" style="margin-top:6px;">
                            <div style="font-size:11px;color:#6B7280;font-weight:700;">{{Esc(sl.MetricLabel ?? "")}}</div>
                            <div style="font-size:24px;font-weight:900;color:{{pal.Primary}};margin-top:4px;">{{Esc(sl.MetricValue ?? "")}}</div>
                          </div>
                        </div>
                        <div class="bar-stack">
                    """);
                    for (var i = 0; i < sl.Bullets.Count; i++)
                    {
                        var rowCls = i == 0 ? "bg-bright" : i == 1 ? "bg-deep" : i == 2 ? "bg-dark" : "bg-gray";
                        sb.Append($"""
                          <div class="bar-row {rowCls}">
                            <div style="font-size:14px;font-weight:800;line-height:1.5;">{Esc(sl.Bullets[i])}</div>
                            <span style="font-size:13px;font-weight:900;opacity:0.75;flex-shrink:0;">0{i + 1}</span>
                          </div>
                        """);
                    }
                    sb.Append("</div></div>");
                    break;

                case "NextStep":
                    sb.Append($$"""
                      <div style="display:grid;grid-template-columns:0.85fr 1.65fr;gap:22px;align-items:stretch;min-height:132mm;">
                        <div class="bento-card bg-dark" style="padding:26px;border-radius:26px;">
                          <span class="pill-tag" style="background:{{pal.Bright}};color:{{pal.TextOnBright}};">{{Esc(input.WorkspaceNameEn)}}</span>
                          <div>
                            <div style="font-size:13px;opacity:0.75;">{{(isEn ? "DIRECT CONTACT" : "للتفعيل الفوري والتواصل المباشر")}}</div>
                            <div class="ltr" style="font-size:26px;font-weight:900;color:{{pal.Bright}};margin-top:6px;">{{Esc(input.OfficialPhone)}}</div>
                            <div class="ltr" style="font-size:12px;opacity:0.85;margin-top:8px;">{{Esc(input.OfficialEmail)}}</div>
                            <div class="ltr" style="font-size:12px;opacity:0.85;margin-top:4px;">{{Esc(input.OfficialWebsite)}}</div>
                          </div>
                        </div>
                        <div style="display:flex;flex-direction:column;justify-content:space-between;gap:14px;">
                          <div>
                            <div class="title-xl">{{Esc(sl.Title)}}</div>
                            <div class="sub" style="margin-top:8px;">{{Esc(sl.Subtitle)}}</div>
                          </div>
                          <div style="display:grid;grid-template-columns:repeat(3,1fr);gap:12px;">
                    """);
                    for (var i = 0; i < sl.Bullets.Count; i++)
                    {
                        var cls = i == 0 ? "bg-bright" : i == 1 ? "bg-gray" : "bg-white";
                        sb.Append($"""
                          <div class="bento-card {cls}" style="min-height:46mm;">
                            <span style="font-size:12px;font-weight:900;opacity:0.65;">0{i + 1}</span>
                            <div style="font-size:13px;font-weight:800;line-height:1.55;">{Esc(sl.Bullets[i])}</div>
                          </div>
                        """);
                    }
                    sb.Append("</div></div></div>");
                    break;

                default: // WhoWeAre, PainDiagnosis, PortfolioShowcase
                    sb.Append($$"""
                      <div style="display:grid;grid-template-columns:1.15fr 1.35fr;gap:22px;align-items:stretch;">
                        <div class="bento-card bg-dark" style="padding:26px;border-radius:24px;min-height:118mm;">
                          <span class="pill-tag" style="background:{{pal.Bright}};color:{{pal.TextOnBright}};">{{Esc(sl.MetricLabel ?? sl.Kind)}}</span>
                          <div>
                            <div style="font-size:26px;font-weight:900;line-height:1.3;">{{Esc(sl.Title)}}</div>
                            <div class="sub-light" style="margin-top:10px;">{{Esc(sl.Subtitle)}}</div>
                          </div>
                          <div style="font-size:20px;font-weight:900;color:{{pal.Bright}};">{{Esc(sl.MetricValue ?? input.WorkspaceNameAr)}}</div>
                        </div>
                        <div style="display:grid;grid-template-columns:1fr;gap:11px;">
                    """);
                    for (var i = 0; i < sl.Bullets.Count; i++)
                    {
                        var cls = i == 0 ? "bg-bright" : i == 1 ? "bg-white" : i == 2 ? "bg-deep" : "bg-gray";
                        sb.Append($"""
                          <div class="bento-card {cls}" style="padding:15px 18px;">
                            <div style="font-size:14px;font-weight:800;line-height:1.55;">{Esc(sl.Bullets[i])}</div>
                          </div>
                        """);
                    }
                    sb.Append("</div></div>");
                    break;
            }

            sb.Append($$"""
                </div>
                <div class="footer">
                  <span>{{Esc(input.PresentationTitle)}}</span>
                  <span class="ltr">{{Esc(input.OfficialWebsite)}} · {{Esc(input.OfficialEmail)}} · {{Esc(input.OfficialPhone)}}</span>
                </div>
              </section>
            """);
        }

        sb.Append("</body></html>");
        return sb.ToString();
    }

    // =========================================================================
    // TEMPLATE 2: EDITORIAL PROPOSAL (Inspired by Uploaded Reference Image 2)
    // Pure Swiss White + Dramatic Jet Black + High-Impact Brand Highlight + 01-04 Pillars + Phone Mockup
    // =========================================================================
    private static string BuildEditorialProposalHtml(PdfRenderInput input, WorkspacePalette pal, bool isEn, string dir, string lang, string? logoUri)
    {
        var sb = new StringBuilder(16384);
        var year = input.CreatedAt.Year;
        var total = input.Slides.Count;

        sb.Append($$"""
            <!DOCTYPE html>
            <html lang="{{lang}}" dir="{{dir}}">
            <head>
              <meta charset="utf-8" />
              <title>{{Esc(input.PresentationTitle)}}</title>
              <style>
                @page { size: A4 landscape; margin: 0; }
                * { box-sizing: border-box; margin: 0; padding: 0; }
                body { font-family: 'Segoe UI', 'Tahoma', 'Arial', sans-serif; background: #FFFFFF; color: #0D0D0D; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
                .slide {
                  width: 297mm; height: 210mm; padding: 13mm 16mm;
                  background: #FFFFFF; display: flex; flex-direction: column; justify-content: space-between;
                  page-break-after: always; break-after: page; overflow: hidden;
                }
                .slide:last-child { page-break-after: auto; break-after: auto; }
                .hdr { display: flex; justify-content: space-between; align-items: center; font-size: 10.5px; color: #525252; border-bottom: 1px solid #ECECEC; padding-bottom: 8px; }
                .brand-wrap { display: flex; align-items: center; gap: 8px; font-weight: 900; color: #0D0D0D; font-size: 13px; }
                .brand-logo { width: 26px; height: 26px; border-radius: 7px; border: 1px solid #E5E5E5; display: flex; align-items: center; justify-content: center; font-weight: 900; overflow: hidden; padding: 2px; }
                .brand-logo img { width: 100%; height: 100%; object-fit: contain; }
                .stage { flex: 1; display: flex; flex-direction: column; justify-content: center; gap: 14px; padding: 10px 0; }
                .disp { font-size: 38px; font-weight: 900; line-height: 1.15; letter-spacing: -0.5px; color: #0D0D0D; }
                .h2 { font-size: 28px; font-weight: 900; line-height: 1.25; color: #0D0D0D; }
                .muted { font-size: 14px; color: #525252; line-height: 1.55; }
                .dark-band {
                  background: radial-gradient(circle at 20% 80%, {{pal.Primary}}40 0%, #0D0D0D 62%);
                  color: #FFFFFF; border-radius: 22px; padding: 24px 28px; min-height: 74mm;
                  display: flex; justify-content: space-between; align-items: flex-end; position: relative;
                }
                .spark { font-size: 36px; font-weight: 900; color: {{pal.Bright}}; line-height: 1; }
                .pillars-4 { display: grid; grid-template-columns: repeat(4, 1fr); gap: 12px; height: 132mm; }
                .pillar-col { border-radius: 22px; padding: 20px 18px; display: flex; flex-direction: column; justify-content: space-between; }
                .pillar-num { font-size: 46px; font-weight: 900; line-height: 1; opacity: 0.9; }
                .c-accent { background: {{pal.Bright}}; color: {{pal.TextOnBright}}; }
                .c-black { background: #0D0D0D; color: #FFFFFF; }
                .c-gray { background: #EFEFEF; color: #0D0D0D; }
                .pill-row { border-radius: 18px; padding: 16px 20px; font-size: 14px; font-weight: 800; line-height: 1.5; }
                .phone-frame {
                  width: 82mm; height: 124mm; border-radius: 30px; background: #0D0D0D; color: #FFFFFF;
                  padding: 20px; display: flex; flex-direction: column; justify-content: space-between;
                  border: 5px solid #262626; position: relative;
                }
                .ftr { display: flex; justify-content: space-between; align-items: center; font-size: 10.5px; color: #737373; border-top: 1px solid #ECECEC; padding-top: 8px; }
                .ltr { direction: ltr; unicode-bidi: embed; }
              </style>
            </head>
            <body>
            """);

        foreach (var sl in input.Slides)
        {
            sb.Append($$"""
              <section class="slide">
                <div class="hdr">
                  <div class="brand-wrap">
                    {{BrandMarkHtml(input.WorkspaceNameEn, logoUri, pal.Bright, pal.TextOnBright)}}
                    <span>{{Esc(input.WorkspaceNameEn)}}</span>
                  </div>
                  <span>{{Esc(input.TargetBusinessName)}} · {{Esc(input.TargetCity)}}</span>
                  <span style="font-weight:800;color:#0D0D0D;">{{sl.SlideNumber}} / {{total}} · {{year}}</span>
                </div>
                <div class="stage">
            """);

            switch (sl.Kind)
            {
                case "Cover":
                    sb.Append($$"""
                      <div style="display:grid;grid-template-columns:0.95fr 1.55fr;gap:20px;align-items:center;">
                        <div style="display:flex;flex-direction:column;gap:14px;">
                          <div class="muted">{{Esc(sl.Subtitle)}}</div>
                          <div style="display:flex;gap:18px;padding-top:6px;">
                            <div>
                              <div style="font-size:22px;font-weight:900;">{{Esc(sl.MetricValue ?? input.WorkspaceNameEn)}}</div>
                              <div style="font-size:11px;color:#737373;">{{Esc(sl.MetricLabel ?? input.WorkspaceNameAr)}}</div>
                            </div>
                            <div>
                              <div style="font-size:22px;font-weight:900;">{{total}}</div>
                              <div style="font-size:11px;color:#737373;">{{(isEn ? "Tailored Slides" : "شرائح مخصصة")}}</div>
                            </div>
                          </div>
                        </div>
                        <div class="disp">{{Esc(sl.Title)}}</div>
                      </div>
                      <div class="dark-band">
                        <div style="max-width:75%;">
                          <span style="display:inline-block;padding:4px 12px;border-radius:999px;background:{{pal.Bright}};color:{{pal.TextOnBright}};font-size:11px;font-weight:900;margin-bottom:10px;">{{Esc(input.WorkspaceNameAr)}}</span>
                          <div style="font-size:20px;font-weight:800;line-height:1.4;">{{Esc(sl.Bullets.ElementAtOrDefault(0) ?? input.BrandTaglineAr)}}</div>
                          <div style="font-size:13px;color:rgba(255,255,255,0.75);margin-top:6px;">{{Esc(sl.Bullets.ElementAtOrDefault(2) ?? "")}}</div>
                        </div>
                        <div class="spark">*</div>
                      </div>
                    """);
                    break;

                case "Agenda":
                    sb.Append("<div class=\"pillars-4\">");
                    for (var i = 0; i < 4; i++)
                    {
                        var cls = i == 0 ? "c-accent" : i == 2 ? "c-black" : "c-gray";
                        var txt = sl.Bullets.ElementAtOrDefault(i) ?? $"0{i + 1}";
                        var extra = sl.Bullets.ElementAtOrDefault(i + 4);
                        sb.Append($"""
                          <div class="pillar-col {cls}">
                            <div>
                              <div style="font-size:16px;font-weight:900;line-height:1.45;">{Esc(txt)}</div>
                              {(extra is not null ? $"<div style=\"font-size:12px;opacity:0.75;margin-top:12px;line-height:1.5;\">{Esc(extra)}</div>" : "")}
                            </div>
                            <div class="pillar-num">0{i + 1}</div>
                          </div>
                        """);
                    }
                    sb.Append("</div>");
                    break;

                case "ProductModules":
                    sb.Append($$"""
                      <div style="display:grid;grid-template-columns:1.35fr 1fr;gap:24px;align-items:center;">
                        <div style="display:flex;flex-direction:column;gap:12px;">
                    """);
                    for (var i = 0; i < sl.Bullets.Count; i++)
                    {
                        var cls = i == 0 ? "c-black" : i == 1 ? "c-accent" : "c-gray";
                        sb.Append($"""<div class="pill-row {cls}"><span style="opacity:0.65;margin-inline-end:8px;">0{i + 1}</span>{Esc(sl.Bullets[i])}</div>""");
                    }
                    sb.Append($$"""
                        </div>
                        <div style="display:flex;flex-direction:column;gap:14px;">
                          <span style="display:inline-block;width:fit-content;padding:5px 14px;border-radius:999px;background:{{pal.Bright}};color:{{pal.TextOnBright}};font-size:11px;font-weight:900;">{{Esc(sl.MetricLabel ?? "Solution")}}</span>
                          <div class="disp">{{Esc(sl.Title)}}</div>
                          <div class="muted">{{Esc(sl.Subtitle)}}</div>
                        </div>
                      </div>
                    """);
                    break;

                case "NextStep":
                    sb.Append($$"""
                      <div style="display:grid;grid-template-columns:1.3fr 1fr;gap:24px;align-items:center;">
                        <div style="display:flex;flex-direction:column;gap:14px;">
                          <div class="disp">{{Esc(sl.Title)}}</div>
                          <div class="muted">{{Esc(sl.Subtitle)}}</div>
                          <div style="display:flex;flex-direction:column;gap:10px;margin-top:8px;">
                    """);
                    foreach (var b in sl.Bullets)
                        sb.Append($"<div class=\"pill-row c-gray\" style=\"font-size:13.5px;\">{Esc(b)}</div>");
                    sb.Append($$"""
                          </div>
                        </div>
                        <div style="display:flex;justify-content:center;">
                          <div class="phone-frame">
                            <div style="display:flex;justify-content:space-between;align-items:center;">
                              <span style="font-size:11px;font-weight:800;opacity:0.7;">{{Esc(input.WorkspaceNameEn)}}</span>
                              <span class="spark" style="font-size:22px;">*</span>
                            </div>
                            <div style="background:{{pal.Bright}};color:{{pal.TextOnBright}};border-radius:18px;padding:18px;">
                              <div style="font-size:11px;font-weight:800;opacity:0.8;">{{(isEn ? "DIRECT HOTLINE" : "تواصل مباشر للتنفيذ")}}</div>
                              <div class="ltr" style="font-size:22px;font-weight:900;margin-top:6px;">{{Esc(input.OfficialPhone)}}</div>
                            </div>
                            <div style="font-size:11.5px;color:rgba(255,255,255,0.8);line-height:1.7;" class="ltr">
                              <div>{{Esc(input.OfficialWebsite)}}</div>
                              <div>{{Esc(input.OfficialEmail)}}</div>
                            </div>
                          </div>
                        </div>
                      </div>
                    """);
                    break;

                default: // WhoWeAre, PainDiagnosis, PortfolioShowcase, Pricing
                    sb.Append($$"""
                      <div style="display:flex;justify-content:space-between;align-items:flex-end;gap:20px;">
                        <div class="disp" style="max-width:72%;">{{Esc(sl.Title)}}</div>
                        <div style="background:#0D0D0D;color:{{pal.Bright}};width:46px;height:46px;border-radius:12px;display:flex;align-items:center;justify-content:center;font-size:26px;font-weight:900;">*</div>
                      </div>
                      <div class="muted">{{Esc(sl.Subtitle)}}</div>
                      <div style="display:grid;grid-template-columns:repeat(2,1fr);gap:12px;margin-top:6px;">
                    """);
                    for (var i = 0; i < sl.Bullets.Count; i++)
                    {
                        var cls = i == 0 ? "c-accent" : i == 1 ? "c-black" : "c-gray";
                        sb.Append($"""
                          <div class="pill-row {cls}" style="padding:18px 20px;min-height:36mm;display:flex;flex-direction:column;justify-content:space-between;">
                            <span style="font-size:11px;font-weight:900;opacity:0.65;">0{i + 1}</span>
                            <div>{Esc(sl.Bullets[i])}</div>
                          </div>
                        """);
                    }
                    sb.Append("</div>");
                    break;
            }

            sb.Append($$"""
                </div>
                <div class="ftr">
                  <span>{{Esc(input.PresentationTitle)}}</span>
                  <span class="ltr">{{Esc(input.OfficialWebsite)}} · {{Esc(input.OfficialEmail)}} · {{Esc(input.OfficialPhone)}}</span>
                </div>
              </section>
            """);
        }

        sb.Append("</body></html>");
        return sb.ToString();
    }

    // =========================================================================
    // TEMPLATE 3: LIQUID GLASS DARK (PHAROSLINE Luxury Obsidian Glass)
    // =========================================================================
    private static string BuildLiquidGlassDarkHtml(PdfRenderInput input, WorkspacePalette pal, bool isEn, string dir, string lang, string? logoUri)
    {
        var sb = new StringBuilder(12288);
        var total = input.Slides.Count;

        sb.Append($$"""
            <!DOCTYPE html>
            <html lang="{{lang}}" dir="{{dir}}">
            <head>
              <meta charset="utf-8" />
              <title>{{Esc(input.PresentationTitle)}}</title>
              <style>
                @page { size: A4 landscape; margin: 0; }
                * { box-sizing: border-box; margin: 0; padding: 0; }
                body { font-family: 'Segoe UI', 'Tahoma', 'Arial', sans-serif; background: #0A0908; color: #F6F1E7; -webkit-print-color-adjust: exact; print-color-adjust: exact; }
                .slide {
                  width: 297mm; height: 210mm; padding: 15mm 18mm;
                  display: flex; flex-direction: column; justify-content: space-between;
                  background: radial-gradient(circle at 88% 12%, {{pal.Primary}}35 0%, transparent 46%), radial-gradient(circle at 10% 90%, {{pal.Bright}}1A 0%, transparent 42%), linear-gradient(145deg, #121110 0%, #080706 100%);
                  page-break-after: always; break-after: page; overflow: hidden;
                }
                .slide:last-child { page-break-after: auto; break-after: auto; }
                .topbar { display: flex; justify-content: space-between; align-items: center; border-bottom: 1px solid rgba(255,255,255,0.12); padding-bottom: 10px; }
                .brand { display: flex; align-items: center; gap: 10px; }
                .brand-logo { width: 32px; height: 32px; border-radius: 10px; background: #FFFFFF; display: flex; align-items: center; justify-content: center; padding: 4px; overflow: hidden; }
                .brand-logo img { width: 100%; height: 100%; object-fit: contain; }
                .slide-num { background: rgba(255,255,255,0.08); border: 1px solid {{pal.Bright}}66; border-radius: 999px; padding: 4px 14px; font-size: 11px; font-weight: 800; color: {{pal.Bright}}; }
                .body { flex: 1; display: flex; flex-direction: column; justify-content: center; gap: 16px; }
                h1 { font-size: 32px; font-weight: 900; color: #FFF9EE; line-height: 1.25; }
                .sub { font-size: 15px; color: #CFC7B8; line-height: 1.55; }
                .glass-grid { display: grid; grid-template-columns: 1.6fr 0.85fr; gap: 20px; align-items: stretch; }
                .glass-box { background: rgba(255,255,255,0.05); border: 1px solid rgba(255,255,255,0.14); border-radius: 20px; padding: 20px 24px; display: flex; flex-direction: column; gap: 12px; }
                .bullet { font-size: 14.5px; line-height: 1.6; padding-{{(isEn ? "left" : "right")}}: 14px; border-{{(isEn ? "left" : "right")}}: 3px solid {{pal.Bright}}; }
                .metric-box { background: linear-gradient(155deg, {{pal.Primary}}30 0%, rgba(255,255,255,0.04) 100%); border: 1px solid {{pal.Bright}}66; border-radius: 20px; padding: 22px; display: flex; flex-direction: column; justify-content: center; gap: 8px; }
                .footer { display: flex; justify-content: space-between; font-size: 11px; color: #A69D8D; border-top: 1px solid rgba(255,255,255,0.1); padding-top: 10px; }
                .ltr { direction: ltr; unicode-bidi: embed; }
              </style>
            </head>
            <body>
            """);

        foreach (var sl in input.Slides)
        {
            sb.Append($$"""
              <section class="slide">
                <div class="topbar">
                  <div class="brand">
                    {{BrandMarkHtml(input.WorkspaceNameEn, logoUri, pal.Primary, pal.TextOnBright)}}
                    <div>
                      <div style="font-weight:900;font-size:14px;">{{Esc(input.WorkspaceNameAr)}} · {{Esc(input.WorkspaceNameEn)}}</div>
                      <div style="font-size:11px;color:#BFB7A8;">{{Esc(input.TargetBusinessName)}} — {{Esc(input.TargetCity)}}</div>
                    </div>
                  </div>
                  <div class="slide-num">{{sl.SlideNumber}} / {{total}} · {{Esc(sl.Kind)}}</div>
                </div>
                <div class="body">
                  <h1>{{Esc(sl.Title)}}</h1>
                  <div class="sub">{{Esc(sl.Subtitle)}}</div>
                  <div class="glass-grid">
                    <div class="glass-box">
            """);
            foreach (var b in sl.Bullets)
                sb.Append($"<div class=\"bullet\">{Esc(b)}</div>");
            sb.Append($$"""
                    </div>
                    <div class="metric-box">
                      <div style="font-size:12px;color:#CFC7B8;font-weight:700;">{{Esc(sl.MetricLabel ?? input.WorkspaceNameAr)}}</div>
                      <div style="font-size:24px;font-weight:900;color:{{pal.Bright}};">{{Esc(sl.MetricValue ?? input.OfficialPhone)}}</div>
                    </div>
                  </div>
                </div>
                <div class="footer">
                  <span>{{Esc(input.PresentationTitle)}}</span>
                  <span class="ltr">{{Esc(input.OfficialWebsite)}} · {{Esc(input.OfficialEmail)}} · {{Esc(input.OfficialPhone)}}</span>
                </div>
              </section>
            """);
        }

        sb.Append("</body></html>");
        return sb.ToString();
    }
}
