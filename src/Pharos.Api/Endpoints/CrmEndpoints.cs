using System.Security.Claims;
using Pharos.Application.Crm;

namespace Pharos.Api.Endpoints;

public static class CrmEndpoints
{
    public static IEndpointRouteBuilder MapCrmEndpoints(this IEndpointRouteBuilder app)
    {
        // Public Inbound WebForm Endpoint (rate-limited, explicit consent required, honeypot anti-spam)
        app.MapPost("/api/public/w/{slug}/lead-form", async (string slug, PublicWebFormLeadRequest req, LeadService leads, CancellationToken ct) =>
        {
            var res = await leads.IngestPublicWebFormAsync(slug, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        }).RequireRateLimiting("auth");

        // Global Suppressions (Do-Not-Contact shared across all 3 workspaces — SHA-256 hash only)
        var suppressions = app.MapGroup("/api/suppressions").RequireAuthorization();
        suppressions.MapGet("/", async (LeadService leads, CancellationToken ct) =>
            Results.Ok(await leads.ListSuppressionsAsync(ct)));

        suppressions.MapPost("/", async (AddSuppressionRequest req, HttpContext http, LeadService leads, CancellationToken ct) =>
        {
            var res = await leads.AddSuppressionAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // Workspace-Scoped Leads & Deals (/api/w/{slug}/...)
        var ws = app.MapGroup("/api/w/{slug}").RequireAuthorization();

        ws.MapGet("/leads", async (string? stage, string? search, LeadService leads, CancellationToken ct) =>
            Results.Ok(await leads.ListAsync(stage, search, ct)));

        ws.MapPost("/leads", async (CreateManualLeadRequest req, HttpContext http, LeadService leads, CancellationToken ct) =>
        {
            var res = await leads.CreateManualAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapGet("/leads/{id:guid}", async (Guid id, LeadService leads, CancellationToken ct) =>
        {
            var res = await leads.GetDetailAsync(id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        ws.MapPatch("/leads/{id:guid}/stage", async (Guid id, UpdateLeadStageRequest req, HttpContext http, LeadService leads, CancellationToken ct) =>
        {
            var res = await leads.UpdateStageAsync(GetActor(http), id, req.Stage, ct);
            return res.IsSuccess ? Results.Ok(new { updated = true }) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/leads/{id:guid}/contacts", async (Guid id, AddContactRequest req, HttpContext http, LeadService leads, CancellationToken ct) =>
        {
            var res = await leads.AddContactAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/leads/{id:guid}/links", async (Guid id, AddLinkRequest req, HttpContext http, LeadService leads, CancellationToken ct) =>
        {
            var res = await leads.AddLinkAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/leads/import-csv/preview", async (CsvImportRequest req, LeadService leads, CancellationToken ct) =>
            Results.Ok(await leads.PreviewCsvAsync(req.CsvText, ct)));

        ws.MapPost("/leads/import-csv/commit", async (CsvImportRequest req, HttpContext http, LeadService leads, CancellationToken ct) =>
        {
            var res = await leads.CommitCsvAsync(GetActor(http), req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        // Deals CRM Kanban
        ws.MapGet("/deals", async (DealService deals, CancellationToken ct) =>
            Results.Ok(await deals.ListAsync(ct)));

        ws.MapPost("/deals", async (CreateDealRequest req, HttpContext http, DealService deals, CancellationToken ct) =>
        {
            var res = await deals.CreateAsync(GetActor(http), req, ct);
            if (!res.IsSuccess && res.Error!.Code == "CROSS_WORKSPACE_OR_MISSING_LEAD")
                return Results.Json(res.Error, statusCode: StatusCodes.Status403Forbidden);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapGet("/deals/{id:guid}", async (Guid id, DealService deals, CancellationToken ct) =>
        {
            var res = await deals.GetDetailAsync(id, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.NotFound(res.Error);
        });

        ws.MapPatch("/deals/{id:guid}/stage", async (Guid id, MoveDealStageRequest req, HttpContext http, DealService deals, CancellationToken ct) =>
        {
            var res = await deals.MoveStageAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapPatch("/deals/{id:guid}/follow-up", async (Guid id, UpdateDealFollowUpRequest req, HttpContext http, DealService deals, CancellationToken ct) =>
        {
            var res = await deals.UpdateFollowUpAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(new { updated = true }) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/deals/{id:guid}/close", async (Guid id, CloseDealRequest req, HttpContext http, DealService deals, CancellationToken ct) =>
        {
            var res = await deals.CloseAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        ws.MapPost("/deals/{id:guid}/activities", async (Guid id, AddDealActivityRequest req, HttpContext http, DealService deals, CancellationToken ct) =>
        {
            var res = await deals.AddActivityAsync(GetActor(http), id, req, ct);
            return res.IsSuccess ? Results.Ok(res.Value) : Results.BadRequest(res.Error);
        });

        return app;
    }

    private static string GetActor(HttpContext http) =>
        http.User.FindFirstValue(ClaimTypes.Email) ?? "owner";
}
