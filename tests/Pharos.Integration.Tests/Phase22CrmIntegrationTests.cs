using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Pharos.Application.Auth;
using Pharos.Application.Crm;
using Pharos.Application.Workspaces;
using Pharos.Domain.Crm;
using Pharos.Infrastructure.Persistence;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class Phase22CrmIntegrationTests : IClassFixture<PharosApiFactory>
{
    private readonly PharosApiFactory _factory;

    public Phase22CrmIntegrationTests(PharosApiFactory factory)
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
            var resp = await client.PostAsJsonAsync("/api/auth/setup",
                new SetupOwnerRequest("owner@pharosline.com", "PHAROSLINE Founder", "StrongPass!2026#"));
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        }
        else
        {
            var resp = await client.PostAsJsonAsync("/api/auth/login",
                new LoginRequest("owner@pharosline.com", "StrongPass!2026#"));
            Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        }

        return client;
    }

    [Fact]
    public async Task Phase22Gate_100RowArabicCsv_WebFormConsent_DealsKanban_GlobalSuppression_AndIsolation()
    {
        using var client = await CreateOwnerClientAsync();

        // 1. Add a Global Suppression from PHAROSLINE — must block across DentTag too!
        var suppResp = await client.PostAsJsonAsync("/api/suppressions",
            new AddSuppressionRequest("Phone", "01099998888", "طلب عدم التواصل", null));
        Assert.Equal(HttpStatusCode.OK, suppResp.StatusCode);
        var supp = await suppResp.Content.ReadFromJsonAsync<SuppressionDto>();
        Assert.NotNull(supp);
        Assert.DoesNotContain("01099998888", supp!.NormalizedHash);

        // 2. Build a 100-row CSV with Arabic names, mixed Egyptian phone formats, duplicates, 1 suppressed, and 1 invalid row
        var sb = new StringBuilder();
        sb.AppendLine("اسم الشركة,القطاع,المدينة,الموقع,الإيميل,الموبايل,ملاحظات");
        // 90 unique valid Arabic dental labs
        for (var i = 1; i <= 90; i++)
        {
            var phone = i % 3 == 0 ? $"+20 100 000 {i:D4}" : i % 3 == 1 ? $"0100000{i:D4}" : $"20100000{i:D4}";
            sb.AppendLine($"\"معمل أسنان رقم {i}\",معامل أسنان,القاهرة,,lab{i}@example.com,\"{phone}\",\"ملاحظة عربية، مع فاصلة\"");
        }
        // 8 duplicate rows (matching earlier phone numbers in alternate formats!)
        for (var i = 1; i <= 8; i++)
        {
            sb.AppendLine($"\"معمل مكرر {i}\",معامل أسنان,الجيزة,,dup{i}@example.com,\"0020100000{i:D4}\",مكرر");
        }
        // 1 globally suppressed row (in alternate format +20...)
        sb.AppendLine("\"معمل ممنوع\",معامل أسنان,القاهرة,,blocked@example.com,\"+20 109 999 8888\",ممنوع");
        // 1 invalid row (missing business name)
        sb.AppendLine(",معامل أسنان,القاهرة,,noname@example.com,01112223334,ناقص");

        var csvText = sb.ToString();

        // Preview 100 rows
        var previewResp = await client.PostAsJsonAsync("/api/w/denttag/leads/import-csv/preview",
            new CsvImportRequest(csvText, PermissionBases.None, "عينة 100 معمل"));
        Assert.Equal(HttpStatusCode.OK, previewResp.StatusCode);
        var preview = await previewResp.Content.ReadFromJsonAsync<CsvPreviewResultDto>();
        Assert.NotNull(preview);
        Assert.Equal(100, preview!.TotalRows);
        Assert.Equal(90, preview.ValidCount);
        Assert.Equal(8, preview.DuplicateCount);
        Assert.Equal(1, preview.SuppressedCount);
        Assert.Equal(1, preview.InvalidCount);

        // Commit CSV
        var commitResp = await client.PostAsJsonAsync("/api/w/denttag/leads/import-csv/commit",
            new CsvImportRequest(csvText, PermissionBases.None, "استيراد 100 صف"));
        Assert.Equal(HttpStatusCode.OK, commitResp.StatusCode);
        var commit = await commitResp.Content.ReadFromJsonAsync<CsvCommitResultDto>();
        Assert.Equal(90, commit!.ImportedCount);
        Assert.Equal(8, commit.SkippedDuplicates);
        Assert.Equal(1, commit.SkippedSuppressed);
        Assert.Equal(1, commit.SkippedInvalid);

        // 3. Public Inbound WebForm with PDPL Explicit Consent
        using var anonClient = _factory.CreateClient();
        var badConsent = await anonClient.PostAsJsonAsync("/api/public/w/pharosline/lead-form",
            new PublicWebFormLeadRequest("شركة الأمل", "تجارة", "القاهرة", "https://alamal-eg.com", "info@alamal-eg.com", "01223344556", "محتاج ERP", false, "", null));
        Assert.Equal(HttpStatusCode.BadRequest, badConsent.StatusCode);

        var okWebForm = await anonClient.PostAsJsonAsync("/api/public/w/pharosline/lead-form",
            new PublicWebFormLeadRequest("شركة الأمل", "تجارة", "القاهرة", "https://alamal-eg.com", "info@alamal-eg.com", "01223344556", "محتاج ERP", true, "أوافق على تواصل PHAROSLINE", null));
        Assert.Equal(HttpStatusCode.OK, okWebForm.StatusCode);
        var webLead = await okWebForm.Content.ReadFromJsonAsync<LeadListItemDto>();
        Assert.Equal(PermissionBases.ExplicitConsent, webLead!.ActivePermissionBasis);

        // 4. Cross-Workspace Isolation on Leads & Deals (API + Database Composite FK)
        var dentTagLeads = await client.GetFromJsonAsync<List<LeadListItemDto>>("/api/w/denttag/leads");
        Assert.DoesNotContain(dentTagLeads!, l => l.Id == webLead.Id);

        // DentTag MUST be blocked (403) from creating a Deal linked to PHAROSLINE's Lead
        var crossDealResp = await client.PostAsJsonAsync("/api/w/denttag/deals",
            new CreateDealRequest(webLead.Id, null, "صفقة مخالفة", 20000m, "EGP", "مكالمة", DateTimeOffset.UtcNow.AddDays(1)));
        Assert.Equal(HttpStatusCode.Forbidden, crossDealResp.StatusCode);

        // Database Composite FK MUST ALSO physically reject cross-workspace Deal->Lead link
        var workspaces = await client.GetFromJsonAsync<List<WorkspaceSummaryDto>>("/api/workspaces");
        var dentTagWsId = workspaces!.Single(w => w.Slug == "denttag").Id;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<PharosDbContext>();
            db.Deals.Add(new Deal(dentTagWsId, webLead.Id, null, "Illegal Cross Deal", 10000m, "EGP", null, null));
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        // 5. Full Deal Lifecycle: New -> Qualified -> Contacted -> Replied -> Negotiation -> ClosedWon
        var createDealResp = await client.PostAsJsonAsync("/api/w/pharosline/deals",
            new CreateDealRequest(webLead.Id, null, "نظام ERP لشركة الأمل", 35000m, "EGP", "اجتماع عرض", DateTimeOffset.UtcNow.AddDays(1)));
        Assert.Equal(HttpStatusCode.OK, createDealResp.StatusCode);
        var deal = await createDealResp.Content.ReadFromJsonAsync<DealSummaryDto>();
        Assert.Equal(DealStages.New, deal!.Stage);

        foreach (var stage in new[] { DealStages.Qualified, DealStages.Contacted, DealStages.Replied, DealStages.Negotiation })
        {
            var moveResp = await client.PatchAsJsonAsync($"/api/w/pharosline/deals/{deal.Id}/stage", new MoveDealStageRequest(stage, "تقدم"));
            Assert.Equal(HttpStatusCode.OK, moveResp.StatusCode);
        }

        var closeResp = await client.PostAsJsonAsync($"/api/w/pharosline/deals/{deal.Id}/close",
            new CloseDealRequest(true, "تجارة وتوزيع", "فحص رقمي + ديمو مخصص", "30-40 ألف ج", 35000m, null));
        Assert.Equal(HttpStatusCode.OK, closeResp.StatusCode);
        var outcome = await closeResp.Content.ReadFromJsonAsync<DealOutcomeDto>();
        Assert.Equal("Won", outcome!.Result);
        Assert.Equal(35000m, outcome.FinalValue);
    }
}
