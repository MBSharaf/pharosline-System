using System.Diagnostics;
using Pharos.Domain.Common;

namespace Pharos.Application.Avatar;

public sealed record AiTraceStep(string Name, int Ms, bool Ok, string? Detail = null);

/// <summary>Collects what happened while one question was answered: where she looked, which model replied, how long it took.</summary>
public sealed class AiTrace
{
    private readonly List<AiTraceStep> _steps = [];

    public IReadOnlyList<AiTraceStep> Steps => _steps;

    public void Add(string name, long ms, bool ok, string? detail = null) =>
        _steps.Add(new AiTraceStep(name, (int)Math.Clamp(ms, 0, int.MaxValue), ok, detail is null ? null : Clip(ContactMask.Hide(detail), 160)));

    public async Task<T> TimeAsync<T>(string name, Func<Task<T>> work, Func<T, string?>? detail = null)
    {
        var sw = Stopwatch.StartNew();
        var result = await work();
        Add(name, sw.ElapsedMilliseconds, true, detail?.Invoke(result));
        return result;
    }

    internal static string Clip(string text, int max) => text.Length <= max ? text : text[..max] + "…";
}
