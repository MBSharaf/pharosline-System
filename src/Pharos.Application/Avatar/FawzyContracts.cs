using Pharos.Application.Outreach;

namespace Pharos.Application.Avatar;

public sealed record ProjectKnowledgeFile(
    string SourceType,
    string FileName,
    string Title,
    string? WorkspaceSlug,
    string Content);

public interface IFawzyWorkspaceFilesProvider
{
    Task<IReadOnlyList<ProjectKnowledgeFile>> ScanProjectKnowledgeFilesAsync(CancellationToken ct);
    Task<string> SaveUploadedKnowledgeFileAsync(string safeFileName, string content, CancellationToken ct);
}

public sealed record FawzyRagChunkMatch(
    string FileName,
    string Title,
    string? WorkspaceSlug,
    string Heading,
    string Content,
    double Score);

public sealed record FawzyLeadFullDossier(
    Guid LeadId,
    string WorkspaceSlug,
    string WorkspaceNameAr,
    string BusinessName,
    string Industry,
    string City,
    string Stage,
    int? Score,
    string? WebsiteUrl,
    IReadOnlyList<string> Emails,
    IReadOnlyList<string> Phones,
    IReadOnlyList<string> WhatsApps,
    IReadOnlyList<string> SocialLinks,
    string? AuditSummary,
    IReadOnlyList<string> Weaknesses,
    string? RecommendedOffer,
    string? Rationale,
    bool IsSuppressed,
    string PermissionBasis,
    bool WorthContactingNow,
    string WorthContactingReasonAr,
    DateTimeOffset CreatedAt);

public sealed record FawzyInboxItemSnapshot(
    Guid ConversationId,
    string WorkspaceSlug,
    string ParticipantName,
    string Platform,
    string Intent,
    int UnreadCount,
    string Preview);

public sealed record FawzyPitchSnapshot(
    Guid PitchId,
    string WorkspaceSlug,
    string LeadBusinessName,
    string Status,
    string Subject);

public sealed record FawzyLearnedMemorySuggestion(
    string Category,
    string Key,
    string Content,
    int Importance);

public sealed record FawzySuggestedAction(
    string ActionType,
    string TitleAr,
    string DescriptionAr,
    string? WorkspaceSlug,
    string PayloadJson);

public sealed record FawzyPromptContext(
    string OwnerMessage,
    string DetectedLanguage,
    string RollingSummary,
    IReadOnlyList<(string Role, string Content)> RecentHistory,
    IReadOnlyList<FawzyMemoryDto> LongTermMemories,
    IReadOnlyList<FawzyRagChunkMatch> RagChunks,
    MorningBriefMetrics LiveMetrics,
    IReadOnlyList<FawzyLeadFullDossier> Leads,
    IReadOnlyList<FawzyInboxItemSnapshot> InboxHighlights,
    IReadOnlyList<FawzyPitchSnapshot> PendingPitches,
    bool GlobalKillSwitchPaused,
    string? EmailCampaignReport = null);

public sealed record FawzyAiReply(
    string ReplyText,
    string Language,
    string ModelUsed,
    IReadOnlyList<FawzyLearnedMemorySuggestion> LearnedMemories,
    FawzySuggestedAction? SuggestedAction);

public interface IFawzyAiEngine
{
    Task<FawzyAiReply> GenerateDeputyReplyAsync(FawzyPromptContext context, CancellationToken ct);
}

public sealed record FawzyAudioResult(
    bool Succeeded,
    byte[] AudioBytes,
    string ContentType,
    string EngineUsed,
    string? ErrorMessage);

public interface IFawzyVoiceSynthesizer
{
    Task<FawzyAudioResult> SynthesizeSpeechAsync(string text, string language, CancellationToken ct);
}

public sealed record FawzySttResult(
    bool Succeeded,
    string Transcript,
    string DetectedLanguage,
    string EngineUsed,
    string? ErrorMessage);

public interface IFawzySpeechRecognizer
{
    Task<FawzySttResult> TranscribeAsync(Stream audioStream, string fileName, string contentType, string? languageHint, CancellationToken ct);
}

// === API Request & Response DTOs ===

public sealed record FawzyMessageDto(
    Guid Id,
    string Role,
    string Language,
    string InputMode,
    string Content,
    IReadOnlyList<string> CitedSources,
    string ModelUsed,
    DateTimeOffset CreatedAt);

public sealed record FawzyActionCardDto(
    Guid Id,
    string ActionType,
    string TitleAr,
    string DescriptionAr,
    string? WorkspaceSlug,
    string PayloadJson,
    string Status,
    string? ExecutionResultAr,
    DateTimeOffset? DecidedAt,
    DateTimeOffset CreatedAt);

public sealed record FawzyMemoryDto(
    Guid Id,
    string Category,
    string Key,
    string Content,
    int Importance,
    string Source,
    bool IsPinned,
    DateTimeOffset UpdatedAt);

public sealed record FawzyKnowledgeDocDto(
    Guid Id,
    string SourceType,
    string FileName,
    string Title,
    string? WorkspaceSlug,
    int ChunkCount,
    DateTimeOffset LastTrainedAt);

public sealed record FawzyTrainingResultDto(
    int DocumentsScanned,
    int DocumentsUpdated,
    int TotalDocuments,
    int TotalChunks,
    DateTimeOffset TrainedAt);

public sealed record FawzyBootstrapDto(
    Guid ConversationId,
    string DeputyNameAr,
    string DeputyNameEn,
    string RollingSummary,
    int MemoryCount,
    int KnowledgeDocsCount,
    int KnowledgeChunksCount,
    string SpokenMorningBriefAr,
    MorningBriefMetrics TodayMetrics,
    IReadOnlyList<FawzyMessageDto> RecentMessages,
    IReadOnlyList<FawzyActionCardDto> PendingActionCards,
    bool HasUrgentAlert);

public sealed record FawzyChatRequest(
    Guid? ConversationId,
    string Message,
    string InputMode = "Text",
    string? PreferredLanguage = null);

public sealed record FawzyChatResponseDto(
    Guid ConversationId,
    FawzyMessageDto OwnerMessage,
    FawzyMessageDto FawzyReply,
    FawzyActionCardDto? CreatedActionCard,
    IReadOnlyList<FawzyMemoryDto> NewlyLearnedMemories,
    string? NavigateTarget,
    string Mood);

public sealed record UploadKnowledgeDocRequest(
    string FileName,
    string Title,
    string? WorkspaceSlug,
    string Content);

public sealed record UpsertMemoryRequest(
    string Category,
    string Key,
    string Content,
    int Importance = 4,
    bool IsPinned = true);

public sealed record FawzyTtsRequest(
    string Text,
    string Language = "ar-EG");
