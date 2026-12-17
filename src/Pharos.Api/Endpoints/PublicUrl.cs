namespace Pharos.Api.Endpoints;

public static class PublicUrl
{
    /// <summary>Links sent to customers use the configured domain; the Host header is only a fallback for local development.</summary>
    public static string PublicBaseUrl(this HttpContext http) =>
        http.RequestServices.GetRequiredService<IConfiguration>()["PublicBaseUrl"] is { Length: > 0 } configured
            ? configured.TrimEnd('/')
            : $"{http.Request.Scheme}://{http.Request.Host}";
}
