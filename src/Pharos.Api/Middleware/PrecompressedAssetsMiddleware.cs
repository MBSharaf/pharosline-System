using Microsoft.AspNetCore.StaticFiles;

namespace Pharos.Api.Middleware;

/// <summary>Serves the .br / .gz copy that the web build writes next to each text file, when the browser accepts it.</summary>
public sealed class PrecompressedAssetsMiddleware(RequestDelegate next, IWebHostEnvironment environment)
{
    private static readonly FileExtensionContentTypeProvider ContentTypes = new();
    private static readonly (string Encoding, string Extension)[] Variants = [("br", ".br"), ("gzip", ".gz")];

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value;
        if (path is null || !context.Request.Path.StartsWithSegments("/static") ||
            !HttpMethods.IsGet(context.Request.Method) ||
            !ContentTypes.TryGetContentType(path, out var contentType))
        {
            await next(context);
            return;
        }

        var accepted = context.Request.Headers.AcceptEncoding.ToString();
        foreach (var (encoding, extension) in Variants)
        {
            if (!accepted.Contains(encoding, StringComparison.OrdinalIgnoreCase)) continue;
            if (!environment.WebRootFileProvider.GetFileInfo(path + extension).Exists) continue;

            context.Request.Path = path + extension;
            context.Response.OnStarting(() =>
            {
                if (context.Response.StatusCode is StatusCodes.Status200OK or StatusCodes.Status206PartialContent)
                {
                    context.Response.ContentType = contentType;
                    context.Response.Headers.ContentEncoding = encoding;
                }
                context.Response.Headers.Vary = "Accept-Encoding";
                return Task.CompletedTask;
            });
            break;
        }

        await next(context);
    }
}
