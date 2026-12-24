using Pharos.Domain.Common;

namespace Pharos.Domain.Avatar;

public static class FawzyMemoryCategories
{
    public const string DeputyIdentity = "DeputyIdentity";
    public const string OwnerPersonality = "OwnerPersonality";
    public const string OwnerPreference = "OwnerPreference";
    public const string CompanyRule = "CompanyRule";
    public const string ProjectStrategy = "ProjectStrategy";
    public const string LeadInsight = "LeadInsight";
    public const string SessionSummary = "SessionSummary";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        DeputyIdentity, OwnerPersonality, OwnerPreference, CompanyRule, ProjectStrategy, LeadInsight, SessionSummary
    };
}

public static class FawzyActionTypes
{
    public const string RunLeads = "RunLeads";
    public const string GenerateBatchPitches = "GenerateBatchPitches";
    public const string ApprovePitch = "ApprovePitch";
    public const string ToggleGlobalKillSwitch = "ToggleGlobalKillSwitch";
    public const string ToggleWorkspaceKillSwitch = "ToggleWorkspaceKillSwitch";
    public const string ReindexKnowledge = "ReindexKnowledge";
    public const string NavigateView = "NavigateView";
    public const string SaveMemory = "SaveMemory";
}

public static class FawzyActionStatuses
{
    public const string Pending = "Pending";
    public const string Executed = "Executed";
    public const string Cancelled = "Cancelled";
    public const string Failed = "Failed";
}

/// <summary>
/// Persistent long-term memory entry for Fawzy (Deputy AI Avatar).
/// Allows Fawzy to remember the Founder's personality, rules, company policies, and lead insights across all sessions.
/// </summary>
public sealed class FawzyMemoryEntry : Entity
{
    private FawzyMemoryEntry() { }

    public FawzyMemoryEntry(
        string category,
        string key,
        string content,
        int importance,
        string source,
        bool isPinned,
        DateTimeOffset now)
    {
        Category = FawzyMemoryCategories.All.FirstOrDefault(c => c.Equals(category, StringComparison.OrdinalIgnoreCase))
            ?? FawzyMemoryCategories.OwnerPreference;
        Key = key.Trim().ToLowerInvariant();
        Content = content.Trim();
        Importance = Math.Clamp(importance, 1, 5);
        Source = string.IsNullOrWhiteSpace(source) ? "owner-direct" : source.Trim();
        IsPinned = isPinned;
        UpdatedAt = now;
    }

    public string Category { get; private set; } = FawzyMemoryCategories.OwnerPreference;
    public string Key { get; private set; } = default!;
    public string Content { get; private set; } = default!;
    public int Importance { get; private set; } = 3;
    public string Source { get; private set; } = "owner-direct";
    public bool IsPinned { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public void Update(string content, int importance, bool isPinned, string source, DateTimeOffset now)
    {
        Content = content.Trim();
        Importance = Math.Clamp(importance, 1, 5);
        IsPinned = isPinned;
        if (!string.IsNullOrWhiteSpace(source)) Source = source.Trim();
        UpdatedAt = now;
    }
}

/// <summary>
/// Indexed company / project document (Markdown files, uploaded docs, brand dossiers, catalogs) for Fawzy's strict internal RAG.
/// </summary>
public sealed class FawzyKnowledgeDocument : Entity
{
    private FawzyKnowledgeDocument() { }

    public FawzyKnowledgeDocument(
        string sourceType,
        string fileName,
        string title,
        string? workspaceSlug,
        string contentHash,
        string rawContent,
        DateTimeOffset now)
    {
        SourceType = sourceType.Trim();
        FileName = fileName.Trim();
        Title = title.Trim();
        WorkspaceSlug = string.IsNullOrWhiteSpace(workspaceSlug) ? null : workspaceSlug.Trim().ToLowerInvariant();
        ContentHash = contentHash;
        RawContent = rawContent;
        ChunkCount = 0;
        LastTrainedAt = now;
    }

    public string SourceType { get; private set; } = "MarkdownFile";
    public string FileName { get; private set; } = default!;
    public string Title { get; private set; } = default!;
    public string? WorkspaceSlug { get; private set; }
    public string ContentHash { get; private set; } = default!;
    public string RawContent { get; private set; } = string.Empty;
    public int ChunkCount { get; private set; }
    public DateTimeOffset LastTrainedAt { get; private set; }

    public ICollection<FawzyKnowledgeChunk> Chunks { get; private set; } = new List<FawzyKnowledgeChunk>();

    public void UpdateTraining(string title, string contentHash, string rawContent, int chunkCount, DateTimeOffset now)
    {
        Title = title.Trim();
        ContentHash = contentHash;
        RawContent = rawContent;
        ChunkCount = Math.Max(0, chunkCount);
        LastTrainedAt = now;
    }

    public void SetChunkCount(int count) => ChunkCount = Math.Max(0, count);
}

public sealed class FawzyKnowledgeChunk : Entity
{
    private FawzyKnowledgeChunk() { }

    public FawzyKnowledgeChunk(Guid documentId, int chunkIndex, string heading, string content, string searchTerms)
    {
        DocumentId = documentId;
        ChunkIndex = Math.Max(0, chunkIndex);
        Heading = heading.Trim();
        Content = content.Trim();
        SearchTerms = searchTerms;
    }

    public Guid DocumentId { get; private set; }
    public int ChunkIndex { get; private set; }
    public string Heading { get; private set; } = string.Empty;
    public string Content { get; private set; } = default!;
    public string SearchTerms { get; private set; } = string.Empty;
}

public sealed class FawzyConversation : Entity
{
    private FawzyConversation() { }

    public FawzyConversation(string title, DateTimeOffset now)
    {
        Title = title.Trim();
        RollingSummary = string.Empty;
        MessageCount = 0;
        LastActiveAt = now;
    }

    public string Title { get; private set; } = default!;
    public string RollingSummary { get; private set; } = string.Empty;
    public int MessageCount { get; private set; }
    public DateTimeOffset LastActiveAt { get; private set; }

    public ICollection<FawzyMessage> Messages { get; private set; } = new List<FawzyMessage>();
    public ICollection<FawzyActionCard> ActionCards { get; private set; } = new List<FawzyActionCard>();

    public void Touch(DateTimeOffset now, int addedMessages = 1)
    {
        MessageCount += addedMessages;
        LastActiveAt = now;
    }

    public void UpdateRollingSummary(string summary, DateTimeOffset now)
    {
        RollingSummary = summary.Trim();
        LastActiveAt = now;
    }
}

public sealed class FawzyMessage : Entity
{
    private FawzyMessage() { }

    public FawzyMessage(
        Guid conversationId,
        string role,
        string language,
        string inputMode,
        string content,
        string citedSourcesJson,
        string modelUsed)
    {
        ConversationId = conversationId;
        Role = role; // Owner | Fawzy
        Language = string.IsNullOrWhiteSpace(language) ? "ar-EG" : language.Trim();
        InputMode = string.IsNullOrWhiteSpace(inputMode) ? "Text" : inputMode.Trim();
        Content = content.Trim();
        CitedSourcesJson = string.IsNullOrWhiteSpace(citedSourcesJson) ? "[]" : citedSourcesJson;
        ModelUsed = string.IsNullOrWhiteSpace(modelUsed) ? "fawzy-grounded" : modelUsed.Trim();
    }

    public Guid ConversationId { get; private set; }
    public string Role { get; private set; } = "Owner";
    public string Language { get; private set; } = "ar-EG";
    public string InputMode { get; private set; } = "Text";
    public string Content { get; private set; } = default!;
    public string CitedSourcesJson { get; private set; } = "[]";
    public string ModelUsed { get; private set; } = "fawzy-grounded";
}

/// <summary>
/// PRD B5 Mandatory Action Approval Card (Claude Duet style).
/// Voice alone NEVER executes sensitive actions (Run Leads, Send, Approve, Kill Switch) without an explicit Owner click!
/// </summary>
public sealed class FawzyActionCard : Entity
{
    private FawzyActionCard() { }

    public FawzyActionCard(
        Guid conversationId,
        string actionType,
        string titleAr,
        string descriptionAr,
        string? workspaceSlug,
        string payloadJson)
    {
        ConversationId = conversationId;
        ActionType = actionType;
        TitleAr = titleAr.Trim();
        DescriptionAr = descriptionAr.Trim();
        WorkspaceSlug = string.IsNullOrWhiteSpace(workspaceSlug) ? null : workspaceSlug.Trim().ToLowerInvariant();
        PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? "{}" : payloadJson;
        Status = FawzyActionStatuses.Pending;
    }

    public Guid ConversationId { get; private set; }
    public string ActionType { get; private set; } = default!;
    public string TitleAr { get; private set; } = default!;
    public string DescriptionAr { get; private set; } = default!;
    public string? WorkspaceSlug { get; private set; }
    public string PayloadJson { get; private set; } = "{}";
    public string Status { get; private set; } = FawzyActionStatuses.Pending;
    public string? ExecutionResultAr { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }

    public void MarkExecuted(string resultAr, DateTimeOffset now)
    {
        Status = FawzyActionStatuses.Executed;
        ExecutionResultAr = resultAr.Trim();
        DecidedAt = now;
    }

    public void MarkFailed(string errorAr, DateTimeOffset now)
    {
        Status = FawzyActionStatuses.Failed;
        ExecutionResultAr = errorAr.Trim();
        DecidedAt = now;
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status == FawzyActionStatuses.Pending)
        {
            Status = FawzyActionStatuses.Cancelled;
            ExecutionResultAr = "تم الإلغاء بأمر المالك.";
            DecidedAt = now;
        }
    }
}

/// <summary>How one question was answered: the steps, the model and the time. Kept for a month, without contacts.</summary>
public sealed class FawzyTrace : Entity
{
    private FawzyTrace() { }

    public FawzyTrace(string channel, string question, string answer, string model, bool usedAi, int totalMs, string stepsJson, DateTimeOffset now)
    {
        Channel = channel; // Text | Voice | Call
        Question = question;
        Answer = answer;
        Model = model;
        UsedAi = usedAi;
        TotalMs = totalMs;
        StepsJson = stepsJson;
        CreatedAt = now;
    }

    public string Channel { get; private set; } = "Text";
    public string Question { get; private set; } = "";
    public string Answer { get; private set; } = "";
    public string Model { get; private set; } = "";
    public bool UsedAi { get; private set; }
    /// <summary>Time to the full answer in the chat, and to the first sound in a call (0 when unknown).</summary>
    public int TotalMs { get; private set; }
    public string StepsJson { get; private set; } = "[]";
}

/// <summary>One sitting of Fairouz's fixed exam. The page runs it question by question, so the results arrive one at a time.</summary>
public sealed class FawzyExamRun : Entity
{
    private FawzyExamRun() { }

    public FawzyExamRun(int total, DateTimeOffset now)
    {
        Total = total;
        CreatedAt = now;
    }

    public int Total { get; private set; }
    public int Answered { get; private set; }
    public int Passed { get; private set; }
    public string ResultsJson { get; private set; } = "[]";

    public void Record(int answered, int passed, string resultsJson)
    {
        Answered = answered;
        Passed = passed;
        ResultsJson = resultsJson;
    }
}
