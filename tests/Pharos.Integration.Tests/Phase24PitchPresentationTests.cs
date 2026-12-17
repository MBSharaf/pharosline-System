using System.Net;
using System.Net.Http.Json;
using Pharos.Application.Auth;
using Pharos.Application.Crm;
using Pharos.Application.Pitches;
using Pharos.Application.Workspaces;
using Pharos.Domain.Crm;
using Pharos.Domain.Pitches;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class Phase24PitchPresentationTests : IClassFixture<PharosApiFactory>
{
    private readonly PharosApiFactory _factory;

    public Phase24PitchPresentationTests(PharosApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateOwnerClientAsync()
    {
        var client = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        client.DefaultRequestHeaders.Add("X-PHAROS-CSRF", "1");

        var boot = await client.GetFromJsonAsync<AuthBootstrapDto>("/api/auth/bootstrap");
        if (boot!.NeedsInitialSetup)
        {
            await client.PostAsJsonAsync("/api/auth/setup",
                new SetupOwnerRequest("owner@pharosline.com", "PHAROSLINE Founder", "StrongPass!2026#"));
        }
        else
        {
            await client.PostAsJsonAsync("/api/auth/login",
                new LoginRequest("owner@pharosline.com", "StrongPass!2026#"));
        }

        return client;
    }

    [Fact]
    public async Task Phase24Gate_CatalogCrud_GroundedPitch_ApprovalInvalidation_PublicDeckTelemetry_AndPdf()
    {
        using var client = await CreateOwnerClientAsync();

        // 1. Service Catalog CRUD inside pharosline workspace
        var createOfferResp = await client.PostAsJsonAsync("/api/w/pharosline/services",
            new CreateServiceOfferRequest("حزمة الذكاء الاصطناعي للمطاعم", "Restaurant AI Suite", 28500m, "EGP", "OneTime", "أتمتة طلبات واتساب وموقع حجز"));
        Assert.Equal(HttpStatusCode.OK, createOfferResp.StatusCode);
        var createdOffer = await createOfferResp.Content.ReadFromJsonAsync<ServiceOfferDto>();
        Assert.NotNull(createdOffer);

        var updOfferResp = await client.PutAsJsonAsync($"/api/w/pharosline/services/{createdOffer!.Id}",
            new UpdateServiceOfferRequest("حزمة الذكاء الاصطناعي المطوّرة", "Restaurant AI Pro", 31000m, "EGP", "OneTime", "أتمتة كاملة مع CRM", true));
        Assert.Equal(HttpStatusCode.OK, updOfferResp.StatusCode);
        var updatedOffer = await updOfferResp.Content.ReadFromJsonAsync<ServiceOfferDto>();
        Assert.Equal(31000m, updatedOffer!.PriceAmount);

        // 2. Create a Lead with verified fact inside pharosline
        var leadResp = await client.PostAsJsonAsync("/api/w/pharosline/leads",
            new CreateManualLeadRequest(
                "مطاعم النيل الذهبي", "مطاعم وكافيهات", "القاهرة الجديدة",
                "https://nilegolden.eg", "info@nilegolden.eg", "01012345678", "01012345678",
                "أ. كريم منصور", "WhatsAppAssisted", PermissionBases.ExplicitConsent, "استمارة الموقع",
                "https://facebook.com/nilegolden", null, null, "يحتاج نظام طلبات أونلاين", null, null));
        Assert.Equal(HttpStatusCode.OK, leadResp.StatusCode);
        var lead = await leadResp.Content.ReadFromJsonAsync<LeadListItemDto>();
        Assert.NotNull(lead);

        // 3. Generate Grounded Pitch + 7-Slide Presentation using the newly updated catalog offer
        var genResp = await client.PostAsJsonAsync($"/api/w/pharosline/leads/{lead!.Id}/pitch",
            new GeneratePitchRequest(updatedOffer.Id, "ar", "Email"));
        Assert.Equal(HttpStatusCode.OK, genResp.StatusCode);
        var pitch = await genResp.Content.ReadFromJsonAsync<PitchDetailDto>();
        Assert.NotNull(pitch);
        Assert.Equal(PitchStatuses.AwaitingApproval, pitch!.Status);
        Assert.Single(pitch.Versions);

        var v1 = pitch.Versions[0];
        Assert.True(v1.EmailWordCount <= 150, $"Email exceeded 150 words: {v1.EmailWordCount}");
        Assert.NotNull(v1.OfferSnapshot);
        Assert.Equal(31000m, v1.OfferSnapshot!.PriceAmount);
        Assert.NotNull(v1.Presentation);
        Assert.Equal(8, v1.Presentation!.Slides.Count);
        Assert.Contains(v1.Presentation.Slides, s => s.Kind == "Pricing" && (s.MetricValue?.Contains("31,000") == true || s.MetricValue?.Contains("31000") == true));
        Assert.StartsWith("/p/", v1.Presentation.PublicSharePath);

        // 3b. Switch PDF presentation template dynamically (Bento Modern / Editorial Proposal / Liquid Glass)
        var tplResp = await client.PatchAsJsonAsync($"/api/w/pharosline/pitches/{pitch.PitchId}/template", new UpdatePitchTemplateRequest(DeckTemplates.BentoModern));
        Assert.Equal(HttpStatusCode.OK, tplResp.StatusCode);
        var tplUpdated = await tplResp.Content.ReadFromJsonAsync<PitchDetailDto>();
        Assert.Equal(DeckTemplates.BentoModern, tplUpdated!.Versions[0].Presentation!.TemplateKey);

        // 4. Cross-workspace isolation: DentTag MUST NOT read or edit PHAROSLINE's pitch!
        var crossGet = await client.GetAsync($"/api/w/denttag/pitches/{pitch.PitchId}");
        Assert.Equal(HttpStatusCode.NotFound, crossGet.StatusCode);

        // 5. Approve v1 -> then edit text -> verify approval is AUTOMATICALLY invalidated!
        var approveResp = await client.PostAsync($"/api/w/pharosline/pitches/{pitch.PitchId}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveResp.StatusCode);
        var approved = await approveResp.Content.ReadFromJsonAsync<PitchDetailDto>();
        Assert.Equal(PitchStatuses.Approved, approved!.Status);
        Assert.Equal(v1.ContentHash, approved.ApprovedContentHash);

        var editResp = await client.PutAsJsonAsync($"/api/w/pharosline/pitches/{pitch.PitchId}",
            new UpdatePitchContentRequest(
                v1.Subject + " (معدل)",
                v1.BodyContent + "\nملاحظة إضافية بعد الموافقة.",
                v1.WhatsAppScript,
                v1.CallScript));
        Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);
        var edited = await editResp.Content.ReadFromJsonAsync<PitchDetailDto>();
        Assert.Equal(PitchStatuses.AwaitingApproval, edited!.Status);
        Assert.Null(edited.ApprovedVersionId);
        Assert.Null(edited.ApprovedContentHash);
        Assert.NotEqual(v1.ContentHash, edited.Versions[0].ContentHash);

        // 6. Regenerate with Owner feedback note -> creates Version 2 cleanly
        var regenResp = await client.PostAsJsonAsync($"/api/w/pharosline/pitches/{pitch.PitchId}/regenerate",
            new RegeneratePitchRequest("اختصر المقدمة وركز على زيادة طلبات التوصيل", updatedOffer.Id, "ar"));
        Assert.Equal(HttpStatusCode.OK, regenResp.StatusCode);
        var regenerated = await regenResp.Content.ReadFromJsonAsync<PitchDetailDto>();
        Assert.Equal(2, regenerated!.Versions.Count);
        Assert.Equal(2, regenerated.Versions[0].Version);
        Assert.Equal("اختصر المقدمة وركز على زيادة طلبات التوصيل", regenerated.Versions[0].OwnerFeedbackNote);

        // 7. Public Presentation Deck (/api/public/p/{token}) — Unauthenticated client, ZERO Lead PII, Live Telemetry!
        var rawToken = regenerated.Versions[0].Presentation!.PublicSharePath.Replace("/p/", "");
        using var anonClient = _factory.CreateClient();
        var pubResp = await anonClient.GetAsync($"/api/public/p/{rawToken}");
        Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);
        var pubRawJson = await pubResp.Content.ReadAsStringAsync();
        Assert.DoesNotContain("info@nilegolden.eg", pubRawJson);
        Assert.DoesNotContain("01012345678", pubRawJson);
        Assert.DoesNotContain("كريم منصور", pubRawJson);

        var telResp = await anonClient.PostAsJsonAsync($"/api/public/p/{rawToken}/telemetry", new PresentationTelemetryRequest(5, 42));
        Assert.Equal(HttpStatusCode.Accepted, telResp.StatusCode);

        var afterView = await client.GetFromJsonAsync<PitchDetailDto>($"/api/pitches/{pitch.PitchId}");
        Assert.Equal(1, afterView!.Versions[0].Presentation!.ViewCount);
        Assert.Equal(5, afterView.Versions[0].Presentation!.MaxSlideReached);

        // 8. Arabic PDF / Printable Deck Export endpoint returns valid non-empty Arabic document
        var pdfResp = await client.GetAsync($"/api/w/pharosline/presentations/{regenerated.Versions[0].Presentation!.Id}/pdf");
        Assert.Equal(HttpStatusCode.OK, pdfResp.StatusCode);
        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync();
        Assert.True(pdfBytes.Length > 500);
        var mediaType = pdfResp.Content.Headers.ContentType?.MediaType;
        Assert.True(mediaType is "application/pdf" or "text/html", $"Unexpected content type: {mediaType}");
    }
}
