using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text;
using Pharos.Application.Pitches;

namespace Pharos.Infrastructure.Pitches;

/// <summary>
/// The sales deck design: white page, one loud brand color, black panels, big type. The PDF and the web page show
/// the same HTML, so there is only one design to maintain. Every value is HTML-encoded.
/// </summary>
public static class StudioDeck
{
    private sealed record Look(string Bright, string OnBright);

    private static readonly string Css = Resource("StudioDeck.css");
    private static readonly Lazy<string> PdfFonts = new(() => string.Concat(
        FontFace("alexandria-arabic-wght-normal.woff2", "U+0600-06FF,U+0750-077F,U+0870-08FF,U+200C-200F,U+FB50-FDFF,U+FE70-FEFC"),
        FontFace("alexandria-latin-wght-normal.woff2", "U+0000-00FF,U+2000-206F,U+20AC,U+2122")));

    public static DeckHtml Render(PdfRenderInput input)
    {
        var look = LookFor(input.WorkspaceSlug);
        var slides = input.Slides.Select(s => RenderSlide(input, s, look)).ToList();
        // The logo sits in the stylesheet so eight slides do not carry eight copies.
        var logo = input.WorkspaceSlug == "pharosline" && LogoDataUri.Value is { } uri ? $".sd-logo{{background:url({uri}) center/contain no-repeat}}" : "";
        return new DeckHtml(Css + logo, slides);
    }

    public static string PrintDocument(PdfRenderInput input)
    {
        var deck = Render(input);
        var (lang, dir) = Direction(input);
        return $$"""
            <!DOCTYPE html><html lang="{{lang}}" dir="{{dir}}"><head><meta charset="utf-8"><title>{{E(input.PresentationTitle)}}</title>
            <style>{{PdfFonts.Value}}
            @page{size:1280px 720px;margin:0}
            html,body{margin:0;padding:0;width:1280px;-webkit-print-color-adjust:exact;print-color-adjust:exact}
            .sd{width:1280px;height:720px;break-after:page;overflow:hidden}.sd:last-child{break-after:auto}
            {{deck.Css}}</style></head><body>{{string.Concat(deck.Slides)}}</body></html>
            """;
    }

    private static Look LookFor(string slug) => slug.ToLowerInvariant() switch
    {
        "supermalaab" => new("#C6F24E", "#10240F"),
        "denttag" => new("#5FE3D3", "#06302C"),
        "yallabroker" => new("#65FAC3", "#0B2A20"),
        _ => new("#FFC04D", "#2A1B02")
    };

    private static string RenderSlide(PdfRenderInput input, PresentationSlideDto s, Look look)
    {
        var (_, dir) = Direction(input);
        var body = s.Kind switch
        {
            "Cover" => Cover(input, s, look),
            "PainDiagnosis" => Cards(s),
            "BeforeAfter" => Changes(input, s),
            "ProductModules" => Product(input, s, look),
            "HowItWorks" => Stairs(s),
            "PortfolioShowcase" => Proof(input, s, look),
            "Pricing" => Pricing(input, s),
            "NextStep" => Close(input, s, look),
            _ => s.Bullets.Count > 3 ? Product(input, s, look) : Cards(s)
        };
        var close = s.Kind == "NextStep" ? " sd-close" : "";
        return $"<div class=\"sd\" dir=\"{dir}\" style=\"--hi:{look.Bright};--on:{look.OnBright}\"><section class=\"sd-slide{close}\">{Top(input, s)}{body}</section></div>";
    }

    private static string Top(PdfRenderInput input, PresentationSlideDto s)
    {
        var en = IsEnglish(input);
        string[] names = en ? ["The problem", "The change", "The system", "The price", "Next step"] : ["المشكلة", "التغيير", "النظام", "السعر", "الخطوة الجاية"];
        var active = s.Kind switch { "PainDiagnosis" => 0, "BeforeAfter" => 1, "ProductModules" or "HowItWorks" or "PortfolioShowcase" => 2, "Pricing" => 3, "NextStep" => 4, _ => -1 };
        var nav = string.Concat(names.Select((n, i) => $"<span{(i == active ? " class=\"on\"" : "")}>{E(n)}</span>"));
        var name = en ? input.WorkspaceNameEn : ArabicName(input.WorkspaceNameAr);
        var logo = input.WorkspaceSlug == "pharosline" && LogoDataUri.Value is not null ? "<i class=\"sd-logo\"></i>" : $"<i>{E(input.WorkspaceNameEn[..1])}</i>";
        return $"<header class=\"sd-top\"><div class=\"sd-brand\">{logo}<span>{E(name)}</span></div><nav class=\"sd-nav\">{nav}</nav><span dir=\"ltr\">{s.SlideNumber:00} / {input.Slides.Count:00}</span></header>";
    }

    private static string Cover(PdfRenderInput input, PresentationSlideDto s, Look look)
    {
        var label = string.IsNullOrWhiteSpace(s.MetricValue) ? (IsEnglish(input) ? "Prepared for" : "مُعد لـ") : s.MetricLabel;
        return $"""
            <div class="sd-body sd-cover"><div class="sd-head"><h2{(s.Title.Length > 26 ? " class=\"long\"" : "")}>{E(s.Title)}</h2><p>{E(s.Subtitle)}</p></div>
            <div class="sd-art">{Art(input.WorkspaceSlug, look)}<div class="sd-card"><p>{E(label)}</p><h3>{E(input.TargetBusinessName)}</h3><p>{E(input.TargetCity)}</p></div><span class="sd-tag" style="position:relative;align-self:flex-start">{input.CreatedAt.Year}</span></div></div>
            """;
    }

    private static string Cards(PresentationSlideDto s)
    {
        string[] tone = ["", " sd-hi", " sd-ink"];
        var cards = string.Concat(s.Bullets.Take(3).Select((b, i) =>
        {
            var (title, text) = Split(b);
            return $"<div class=\"sd-card{tone[i % 3]}\"><span class=\"sd-num\">{i + 1:00}</span><h3 class=\"sd-end\">{E(title)}</h3><p>{E(text)}</p></div>";
        }));
        return $"<div class=\"sd-body sd-row\"><div class=\"sd-cols\">{cards}</div><div class=\"sd-head\"><h2>{E(s.Title)}</h2><p>{E(s.Subtitle)}</p></div></div>";
    }

    private static string Changes(PdfRenderInput input, PresentationSlideDto s)
    {
        var (now, later) = IsEnglish(input) ? ("Now", "After") : ("دلوقتي", "بعد كده");
        var rows = string.Concat(s.Bullets.Take(3).Select(b =>
        {
            var p = Parts(b);
            return $"<div class=\"sd-swap\"><div class=\"sd-card\"><small>{now}</small><h3>{E(p[0])}</h3></div>{Arrow}<div class=\"sd-card sd-hi\"><small>{later}</small><h3>{E(p.ElementAtOrDefault(1))}</h3></div></div>";
        }));
        return $"<div class=\"sd-body sd-change\"><div class=\"sd-side\"><h2>{E(s.Title)}</h2>{Arrow}</div><div class=\"sd-rows\">{rows}</div></div>";
    }

    private static string Product(PdfRenderInput input, PresentationSlideDto s, Look look)
    {
        string[] tone = [" sd-ink", " sd-hi", "", ""];
        var rows = string.Concat(s.Bullets.Take(4).Select((b, i) =>
        {
            var (title, text) = Split(b);
            return $"<div class=\"sd-card{tone[i]}\"><span class=\"sd-num\">{i + 1:00}</span><div><h3>{E(title)}</h3><p>{E(text)}</p></div></div>";
        }));
        return $"<div class=\"sd-body sd-prod\"><div class=\"sd-side\"><h2>{E(s.Title)}</h2><p>{E(s.Subtitle)}</p></div><div class=\"sd-art\">{Art(input.WorkspaceSlug, look)}</div><div class=\"sd-rows\">{rows}</div></div>";
    }

    private static string Stairs(PresentationSlideDto s)
    {
        var items = s.Bullets.Take(4).ToList();
        var cols = string.Concat(items.Select((b, i) =>
        {
            var (title, text) = Split(b);
            var height = 58 + 42 * i / Math.Max(1, items.Count - 1);
            var tone = i == items.Count - 1 ? " sd-hi" : i == items.Count - 2 ? " sd-ink" : "";
            return $"<div class=\"sd-card{tone}\" style=\"--h:{height}%\"><span class=\"sd-num\">{i + 1:00}</span><h3 class=\"sd-end\">{E(title)}</h3><p>{E(text)}</p></div>";
        }));
        return $"<div class=\"sd-body sd-stairs\"><div class=\"sd-side\"><h2>{E(s.Title)}</h2><p>{E(s.Subtitle)}</p></div><div class=\"sd-cols\">{cols}</div></div>";
    }

    private static string Proof(PdfRenderInput input, PresentationSlideDto s, Look look)
    {
        string[] tone = ["", " sd-hi", ""];
        var rows = string.Concat(s.Bullets.Take(3).Select((b, i) =>
        {
            var (title, text) = Split(b);
            return $"<div class=\"sd-card{tone[i]}\" style=\"justify-content:center\"><h3>{E(title)}</h3><p>{E(text)}</p></div>";
        }));
        return $"<div class=\"sd-body sd-proof\"><div class=\"sd-side\"><h2>{E(s.Title)}</h2><p>{E(Shorten(s.Subtitle, 190))}</p><div class=\"sd-art\">{Art(input.WorkspaceSlug, look)}</div></div><div class=\"sd-rows\">{rows}</div></div>";
    }

    private static string Pricing(PdfRenderInput input, PresentationSlideDto s)
    {
        var plans = s.Bullets.Take(3).Select(Parts).ToList();
        // Decks written before this design store "name — price: details" in one string.
        var cards = string.Concat(plans.Select((p, i) =>
        {
            var (name, price, cycle, text) = p.Length >= 4 ? (p[0], p[1], p[2], p[3]) : (Split(p[0]).Title, i == 0 ? s.MetricValue ?? "" : "", "", Split(p[0]).Text);
            var words = price.Any(char.IsDigit) ? "" : " words";
            var tag = i == 0 ? $"<span class=\"sd-tag\">{(IsEnglish(input) ? "Our pick for you" : "ترشيحنا ليكم")}</span>" : "";
            return $"<div class=\"sd-card{(i == 0 ? " sd-ink" : "")}\">{tag}<h3>{E(name)}</h3><div class=\"sd-end\"><div class=\"sd-amount{words}\">{E(price)}</div><p>{E(cycle)}</p></div><p>{E(text)}</p></div>";
        }));
        var count = plans.Count == 1 ? " one" : plans.Count == 2 ? " two" : "";
        return $"<div class=\"sd-body sd-price\"><div class=\"sd-side\"><h2>{E(s.Title)}</h2><p>{E(s.Subtitle)}</p></div><div class=\"sd-plans{count}\">{cards}</div></div>";
    }

    private static string Close(PdfRenderInput input, PresentationSlideDto s, Look look)
    {
        var en = IsEnglish(input);
        (string Label, string Value)[] ways =
        [
            (en ? "Phone and WhatsApp" : "تليفون وواتساب", input.OfficialPhone),
            (en ? "Email" : "إيميل", input.OfficialEmail),
            (en ? "Website" : "الموقع", input.OfficialWebsite.Replace("https://", "").TrimEnd('/'))
        ];
        var rows = string.Concat(ways.Where(w => !string.IsNullOrWhiteSpace(w.Value)).Select(w => $"<div><span>{w.Label}</span><b>{E(w.Value)}</b></div>"));
        return $"<div class=\"sd-body\"><div class=\"sd-side\"><h2>{E(s.Title)}</h2><p>{E(s.Subtitle)}</p><div class=\"sd-contact\">{rows}</div></div><div class=\"sd-art\">{Art(input.WorkspaceSlug, look)}</div></div>";
    }

    private const string Arrow = "<span class=\"sd-arrow\"><svg viewBox=\"0 0 24 24\"><path d=\"M4 12h16M13 5l7 7-7 7\"/></svg></span>";

    // One drawing per project, built from lines so it stays sharp in print.
    private static string Art(string slug, Look look)
    {
        var sb = new StringBuilder("<svg viewBox=\"0 0 800 500\" preserveAspectRatio=\"xMidYMid slice\" fill=\"none\" aria-hidden=\"true\">");
        var c = look.Bright;
        string N(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);
        switch (slug.ToLowerInvariant())
        {
            case "yallabroker":
                int[] heights = [170, 250, 330, 210, 400, 290, 360, 230, 310, 180];
                for (var i = 0; i < heights.Length; i++)
                {
                    var x = i * 82 - 10;
                    var y = 500 - heights[i];
                    var lit = i == 4;
                    sb.Append($"<rect x=\"{x}\" y=\"{y}\" width=\"74\" height=\"{heights[i]}\" rx=\"8\" fill=\"{(lit ? c : "#24262b")}\"/>");
                    for (var row = 0; row < heights[i] / 34 - 1; row++)
                        for (var col = 0; col < 3; col++)
                            sb.Append($"<rect x=\"{x + 12 + col * 19}\" y=\"{y + 16 + row * 34}\" width=\"12\" height=\"18\" rx=\"3\" fill=\"{(lit ? "#131416" : (i * 7 + row * 5 + col * 3) % 6 == 0 ? c : "#3a3d45")}\"/>");
                }
                break;
            case "supermalaab":
                for (var i = 0; i < 8; i++) sb.Append($"<path d=\"M{i * 115 - 60} 500 L{i * 60 + 130} 120 h60 L{i * 115 - 2} 500Z\" fill=\"{(i % 2 == 0 ? "#1c2a1b" : "#223522")}\"/>");
                sb.Append($"<g stroke=\"{c}\" stroke-width=\"5\"><path d=\"M130 120H670L850 500H-50Z\"/><path d=\"M60 270H740\"/><ellipse cx=\"400\" cy=\"270\" rx=\"110\" ry=\"46\"/><path d=\"M290 120l-14 48h248l-14-48\"/></g><path d=\"M190 430C250 250 370 190 500 206\" stroke=\"#fff\" stroke-width=\"4\" stroke-dasharray=\"4 16\" stroke-linecap=\"round\"/><circle cx=\"528\" cy=\"206\" r=\"34\" fill=\"#fff\"/><path d=\"M528 190l15 11-6 17h-18l-6-17z\" fill=\"#131416\"/>");
                break;
            case "denttag":
                for (var i = 0; i < 26; i++) sb.Append($"<path d=\"M{i * 34 - 20} 0V500\" stroke=\"#22252a\" stroke-width=\"2\"/>");
                const string tooth = "M400 120c-40-34-128-34-146 40-14 60 24 98 34 160 8 50 14 110 46 110 34 0 26-104 66-104s32 104 66 104c32 0 38-60 46-110 10-62 48-100 34-160-18-74-106-74-146-40Z";
                for (var i = 4; i >= 1; i--) sb.Append($"<path d=\"{tooth}\" stroke=\"{c}\" stroke-opacity=\"{N(0.42 - i * 0.08)}\" stroke-width=\"3\" transform=\"translate({N(-400 * i * 0.13)} {N(-270 * i * 0.13)}) scale({N(1 + i * 0.13)})\"/>");
                sb.Append($"<path d=\"{tooth}\" fill=\"{c}\"/><path d=\"M300 200c14-34 48-44 74-34\" stroke=\"#fff\" stroke-width=\"12\" stroke-linecap=\"round\"/><path d=\"M130 290H670\" stroke=\"#fff\" stroke-width=\"4\" stroke-dasharray=\"2 14\" stroke-linecap=\"round\"/>");
                break;
            default:
                for (var i = 0; i < 9; i++) sb.Append($"<circle cx=\"400\" cy=\"170\" r=\"{70 + i * 62}\" stroke=\"#2a2c31\" stroke-width=\"2\"/>");
                sb.Append($"<path d=\"M400 170L-80 10V330Z\" fill=\"{c}\" fill-opacity=\".9\"/><path d=\"M400 170L880 40V300Z\" fill=\"{c}\" fill-opacity=\".28\"/>");
                sb.Append("<path d=\"M362 210h76l26 290H336z\" fill=\"#fff\"/><path d=\"M355 290h90l6 62H349zM343 418h114l6 62H337z\" fill=\"#131416\"/><path d=\"M350 196h100v16H350z\" fill=\"#fff\"/><path d=\"M400 96l38 38v64h-76v-64z\" fill=\"#fff\"/>");
                sb.Append($"<circle cx=\"400\" cy=\"170\" r=\"22\" fill=\"{c}\"/>");
                break;
        }
        return sb.Append("</svg>").ToString();
    }

    private static readonly Lazy<string?> LogoDataUri = new(() =>
    {
        var path = new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory(), Path.Combine(Directory.GetCurrentDirectory(), "..", "..") }
            .Select(root => Path.Combine(root, "assets", "brand", "pharosline-logo.png")).FirstOrDefault(File.Exists);
        return path is null ? null : $"data:image/png;base64,{Convert.ToBase64String(File.ReadAllBytes(path))}";
    });

    private static bool IsEnglish(PdfRenderInput input) => input.Language.Equals("en", StringComparison.OrdinalIgnoreCase);
    private static (string Lang, string Dir) Direction(PdfRenderInput input) => IsEnglish(input) ? ("en", "ltr") : ("ar", "rtl");
    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");
    private static string[] Parts(string bullet) => bullet.Split('|', StringSplitOptions.TrimEntries);
    private static string ArabicName(string name) => name.Split('(')[0].Trim();
    private static string Shorten(string s, int max) => s.Length <= max ? s : s[..s.LastIndexOf(' ', max)] + "…";

    private static (string Title, string Text) Split(string bullet)
    {
        foreach (var mark in new[] { ": ", " — " })
        {
            var i = bullet.IndexOf(mark, StringComparison.Ordinal);
            if (i is > 0 and < 70) return (bullet[..i], bullet[(i + mark.Length)..]);
        }
        return (bullet, "");
    }

    private static string FontFace(string file, string range)
    {
        using var stream = Open(file);
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return $"@font-face{{font-family:'Alexandria Variable';font-weight:100 900;src:url(data:font/woff2;base64,{Convert.ToBase64String(ms.ToArray())}) format('woff2');unicode-range:{range}}}";
    }

    private static string Resource(string name)
    {
        using var reader = new StreamReader(Open(name));
        return reader.ReadToEnd();
    }

    private static Stream Open(string name) => Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
        ?? throw new InvalidOperationException($"Missing embedded file {name}");
}
