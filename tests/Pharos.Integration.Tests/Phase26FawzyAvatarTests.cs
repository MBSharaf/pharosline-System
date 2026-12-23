using System.Net;
using System.Net.Http.Json;
using Pharos.Application.Auth;
using Pharos.Application.Avatar;
using Pharos.Application.Crm;
using Pharos.Application.Ops;
using Pharos.Domain.Avatar;
using Pharos.Domain.Crm;
using Pharos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Pharos.Integration.Tests;

public sealed class Phase26FawzyAvatarTests : IClassFixture<PharosApiFactory>
{
    private readonly PharosApiFactory _factory;

    public Phase26FawzyAvatarTests(PharosApiFactory factory)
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
    public async Task Phase26Gate_FawzyBootstrap_WakeWord_RagUpload_Memory_LeadDossier_AndActionApprovalSafety()
    {
        using var client = await CreateOwnerClientAsync();

        // 1. Bootstrap auto-trains on company docs + DB dossiers & loads pre-seeded Deputy memories!
        var boot = await client.GetFromJsonAsync<FawzyBootstrapDto>("/api/fawzy/bootstrap");
        Assert.NotNull(boot);
        Assert.Equal("فيروز", boot!.DeputyNameAr);
        Assert.True(boot.KnowledgeDocsCount >= 3, $"Expected >=3 trained docs, got {boot.KnowledgeDocsCount}");
        Assert.True(boot.KnowledgeChunksCount >= 5);
        Assert.True(boot.MemoryCount >= 5);
        Assert.Contains("فيروز", boot.SpokenMorningBriefAr);

        // 2. Wake-word instant greeting ("يا فيروز") -> responds immediately & waves!
        var wakeResp = await client.PostAsJsonAsync("/api/fawzy/chat",
            new FawzyChatRequest(boot.ConversationId, "يا فيروز", "Voice"));
        Assert.Equal(HttpStatusCode.OK, wakeResp.StatusCode);
        var wakeData = await wakeResp.Content.ReadFromJsonAsync<FawzyChatResponseDto>();
        Assert.Equal("Waving", wakeData!.Mood);
        Assert.Contains("معاك", wakeData.FawzyReply.Content);

        // 3. Create a real DentTag dental lab lead & ask Fawzy about it -> knows exact workspace, contacts & verdict!
        var leadResp = await client.PostAsJsonAsync("/api/w/denttag/leads",
            new CreateManualLeadRequest(
                "معمل النيل لتركيبات الزيركون", "معامل أسنان", "القاهرة",
                "https://nilezirconlab.eg", "lab@nilezirconlab.eg", "01099887766", "01099887766",
                null, "WhatsAppAssisted", PermissionBases.CorporateChannel, "موقع المعمل",
                null, null, null, null, null, null));
        Assert.Equal(HttpStatusCode.OK, leadResp.StatusCode);

        var leadAskResp = await client.PostAsJsonAsync("/api/fawzy/chat",
            new FawzyChatRequest(boot.ConversationId, "قولي كل تفاصيل معمل النيل لتركيبات الزيركون وهل يستحق نكلمه؟", "Text"));
        Assert.Equal(HttpStatusCode.OK, leadAskResp.StatusCode);
        var leadAskData = await leadAskResp.Content.ReadFromJsonAsync<FawzyChatResponseDto>();
        Assert.Contains("معمل النيل لتركيبات الزيركون", leadAskData!.FawzyReply.Content);
        Assert.Contains("lab@nilezirconlab.eg", leadAskData.FawzyReply.Content);

        // 4. Upload a brand-new company Markdown training file & verify Fawzy grounds answers strictly in it!
        var uploadResp = await client.PostAsJsonAsync("/api/fawzy/knowledge/upload",
            new UploadKnowledgeDocRequest(
                "ramadan-discount-policy.md",
                "سياسة خصومات رمضان 2027",
                "denttag",
                "# سياسة خصومات رمضان 2027\nيمنح نظام DentTag خصم خاص 25% لمعامل الأسنان المشتركة سنوياً خلال شهر رمضان مع تدريب مجاني للفنيين."));
        Assert.Equal(HttpStatusCode.OK, uploadResp.StatusCode);
        var uploadedDoc = await uploadResp.Content.ReadFromJsonAsync<FawzyKnowledgeDocDto>();
        Assert.True(uploadedDoc!.ChunkCount >= 1);

        var ragAskResp = await client.PostAsJsonAsync("/api/fawzy/chat",
            new FawzyChatRequest(boot.ConversationId, "إيه هي سياسة خصومات رمضان 2027 لمعامل الأسنان؟", "Text"));
        Assert.Equal(HttpStatusCode.OK, ragAskResp.StatusCode);
        var ragAskData = await ragAskResp.Content.ReadFromJsonAsync<FawzyChatResponseDto>();
        Assert.Contains(ragAskData!.FawzyReply.CitedSources, s => s.Contains("ramadan-discount-policy.md"));

        // 5. Direct long-term memory learning persists across queries!
        var memChatResp = await client.PostAsJsonAsync("/api/fawzy/chat",
            new FawzyChatRequest(boot.ConversationId, "احفظ عندك إني بحب أبدأ يومي بمتابعة معامل DentTag الأول", "Voice"));
        Assert.Equal(HttpStatusCode.OK, memChatResp.StatusCode);
        var memChatData = await memChatResp.Content.ReadFromJsonAsync<FawzyChatResponseDto>();
        Assert.NotEmpty(memChatData!.NewlyLearnedMemories);

        var allMems = await client.GetFromJsonAsync<List<FawzyMemoryDto>>("/api/fawzy/memories");
        Assert.Contains(allMems!, m => m.Content.Contains("DentTag"));

        // 6. PRD B5 MANDATORY SAFETY GATE: Voice command to enable Kill Switch MUST create Action Card and NOT execute by voice alone!
        var voiceCmdResp = await client.PostAsJsonAsync("/api/fawzy/chat",
            new FawzyChatRequest(boot.ConversationId, "يا فيروز وقفي الإرسال وفعّلي زر الطوارئ فوراً", "Voice"));
        Assert.Equal(HttpStatusCode.OK, voiceCmdResp.StatusCode);
        var voiceCmdData = await voiceCmdResp.Content.ReadFromJsonAsync<FawzyChatResponseDto>();
        Assert.NotNull(voiceCmdData!.CreatedActionCard);
        Assert.Equal(FawzyActionTypes.ToggleGlobalKillSwitch, voiceCmdData.CreatedActionCard!.ActionType);
        Assert.Equal(FawzyActionStatuses.Pending, voiceCmdData.CreatedActionCard.Status);

        // Verify Kill Switch is STILL false before Owner clicks Confirm!
        var ovBefore = await client.GetFromJsonAsync<ExecutiveOverviewDto>("/api/overview");
        Assert.False(ovBefore!.GlobalSendingPaused);

        // Explicit Owner confirmation executes it cleanly!
        var confirmResp = await client.PostAsync($"/api/fawzy/actions/{voiceCmdData.CreatedActionCard.Id}/confirm", null);
        Assert.Equal(HttpStatusCode.OK, confirmResp.StatusCode);
        var confirmedCard = await confirmResp.Content.ReadFromJsonAsync<FawzyActionCardDto>();
        Assert.Equal(FawzyActionStatuses.Executed, confirmedCard!.Status);

        var ovAfter = await client.GetFromJsonAsync<ExecutiveOverviewDto>("/api/overview");
        Assert.True(ovAfter!.GlobalSendingPaused);

        // 7. Bilingual English capability check!
        var enResp = await client.PostAsJsonAsync("/api/fawzy/chat",
            new FawzyChatRequest(boot.ConversationId, "Who are you and what is your role?", "Text", "en"));
        Assert.Equal(HttpStatusCode.OK, enResp.StatusCode);
        var enData = await enResp.Content.ReadFromJsonAsync<FawzyChatResponseDto>();
        Assert.Equal("en", enData!.FawzyReply.Language);
        Assert.Contains("Fairouz", enData.FawzyReply.Content);
    }

    [Fact]
    public async Task OldDatabase_IntroducesHerAsFairouz_AfterTheUpgrade()
    {
        using var client = await CreateOwnerClientAsync();
        await client.GetFromJsonAsync<FawzyBootstrapDto>("/api/fawzy/bootstrap");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PharosDbContext>();
        await db.FawzyMemoryEntries.Where(m => m.Key == "fawzy.role.deputy").ExecuteUpdateAsync(u => u.SetProperty(m => m.Content, "اسمي فوزي"));
        await db.FawzyMessages.Where(m => m.ModelUsed == "fawzy-welcome").ExecuteUpdateAsync(u => u.SetProperty(m => m.Content, "أنا فوزي"));
        await db.FawzyConversations.ExecuteUpdateAsync(u => u.SetProperty(c => c.RollingSummary, "آخر نقاش: فوزي رد من البيانات"));

        await DatabaseSeeder.SeedAsync(db);

        Assert.Contains("فيروز", (await db.FawzyMemoryEntries.AsNoTracking().SingleAsync(m => m.Key == "fawzy.role.deputy")).Content);
        Assert.Equal(FawzyAssistantService.WelcomeText, (await db.FawzyMessages.AsNoTracking().FirstAsync(m => m.ModelUsed == "fawzy-welcome")).Content);
        Assert.Equal("آخر نقاش: فيروز ردت من البيانات", (await db.FawzyConversations.AsNoTracking().FirstAsync()).RollingSummary);
    }

    [Theory]
    [InlineData("شغّلي الوكلاء", "شغل الوكلاء")]
    [InlineData("افتحي العروض", "افتح العروض")]
    [InlineData("هاتي عملاء من القاهرة", "هات عملاء من القاهره")]
    [InlineData("شغلي بقى كتير", "شغل بقي كتير")]
    public void CommandsSaidToAWoman_MatchTheSameWords(string said, string matched) =>
        Assert.Equal(matched, FawzyKnowledgeService.NormalizeCommand(said));
}
