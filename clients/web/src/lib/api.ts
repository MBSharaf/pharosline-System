import { haptic } from './haptics';
export interface OwnerProfile {
  id: string;
  email: string;
  displayName: string;
  role: string;
  totpEnabled: boolean;
  preferredLanguage: 'ar' | 'en';
  preferredTheme: 'dark' | 'light';
  lastLoginAt: string | null;
}

export interface AuthBootstrap {
  needsInitialSetup: boolean;
  setupTokenRequired?: boolean;
  isAuthenticated: boolean;
  pendingTotp: boolean;
  user: OwnerProfile | null;
}

export interface WorkspaceSummary {
  id: string;
  slug: string;
  nameAr: string;
  nameEn: string;
  descriptionAr: string;
  accentHex: string;
  secondaryAccentHex: string;
  sendingPaused: boolean;
  approvalRequired: boolean;
  corporateOutreachEnabled: boolean;
  connectedAccountsCount: number;
  activeServicesCount: number;
  monthlyBudgetCapUsd: number;
  leadsCount: number;
  openDealsCount: number;
}

export interface WorkspaceSettings {
  approvalRequired: boolean;
  corporateOutreachEnabled: boolean;
  legalReviewNote: string | null;
  legalReviewedAt: string | null;
  dailyRunTimeCairo: string;
  dailyLeadLimit: number;
  dailySendLimit: number;
  sendingPaused: boolean;
  defaultLeadPassThreshold: number;
  defaultAiModelRoute: string;
}

export interface BrandProfile {
  displayName: string;
  websiteUrl: string;
  officialEmail: string;
  officialPhone: string;
  primaryColorHex: string;
  toneAr: string;
  taglineAr: string;
  whoWeAreAr: string;
  whatWeDoAr: string;
  productModulesJson: string;
  portfolioItemsJson: string;
  targetPainPointsJson: string;
}

export interface ServiceOffer {
  id: string;
  nameAr: string;
  nameEn: string;
  priceAmount: number;
  currencyCode: string;
  billingCycle: string;
  summaryAr: string;
  isActive: boolean;
}

export interface IcpVersion {
  id: string;
  version: number;
  criteriaJson: string;
  weightsJson: string;
  passThreshold: number;
  isActive: boolean;
}

export interface BudgetLimit {
  id: string;
  period: string;
  limitUsd: number;
  alertPercent: number;
}

export interface LeadSource {
  id: string;
  sourceKey: string;
  displayNameAr: string;
  isEnabled: boolean;
  dailyQuota: number;
  healthStatus: string;
  lastRunAt: string | null;
}

export interface ConnectedAccount {
  id: string;
  workspaceId: string;
  platform: string;
  externalAccountId: string;
  displayName: string;
  handleOrEmail: string | null;
  status: string;
  ownerConfirmedAt: string | null;
  lastError: string | null;
  composioConnectionId?: string | null;
  profileAvatarUrl?: string | null;
  tokenExpiresAt?: string | null;
  lastCheckedAt?: string | null;
  credentialId?: string | null;
}

export interface ComposioOAuthInitResult {
  succeeded: boolean;
  platform: string;
  redirectUrl: string | null;
  composioConnectionId: string | null;
  errorMessage: string | null;
  requiresComposioKey: boolean;
}

export interface AccountHealthCheckItem {
  accountId: string;
  platform: string;
  displayName: string;
  previousStatus: string;
  currentStatus: string;
  identityMatched: boolean;
  tokenExpiresAt: string | null;
  error: string | null;
}

export interface SocialHealthCheckReport {
  workspaceId: string;
  workspaceSlug: string;
  checkedCount: number;
  connectedCount: number;
  expiredCount: number;
  errorCount: number;
  accounts: AccountHealthCheckItem[];
  checkedAt: string;
}

export interface SocialSyncResult {
  workspaceId: string;
  workspaceSlug: string;
  accountsPolled: number;
  newMessagesIngested: number;
  deduplicatedCount: number;
  expiredDetectedCount: number;
  syncedAt: string;
}

export interface WorkspaceDetail {
  summary: WorkspaceSummary;
  settings: WorkspaceSettings;
  brand: BrandProfile;
  services: ServiceOffer[];
  activeIcp: IcpVersion | null;
  budgets: BudgetLimit[];
  leadSources: LeadSource[];
  connectedAccounts: ConnectedAccount[];
}

export interface CredentialItem {
  id: string;
  workspaceId: string | null;
  workspaceSlug: string | null;
  provider: string;
  label: string;
  lastFour: string;
  endpointUrl: string | null;
  status: string;
  lastTestMessage: string | null;
  lastTestedAt: string | null;
  createdAt: string;
  updatedAt: string | null;
}

export interface AuditLogItem {
  id: string;
  workspaceId: string | null;
  actor: string;
  action: string;
  targetType: string;
  targetId: string | null;
  detailsJson: string;
  createdAt: string;
}

export interface ExecutiveOverview {
  globalSendingPaused: boolean;
  activeZeroCostMode: string;
  totalWorkspaces: number;
  configuredCredentialsCount: number;
  healthyCredentialsCount: number;
  connectedPlatformsCount: number;
  totalLeadsCount: number;
  openDealsCount: number;
  openPipelineValueEgp: number;
  overdueFollowUpsCount: number;
  globalSuppressionsCount: number;
  pendingOwnerDecisionsCount: number;
  unreadInboxCount: number;
  workspaces: WorkspaceSummary[];
  recentAuditLogs: AuditLogItem[];
  generatedAtUtc: string;
  pulse: AgencyPulse;
}

export interface PulseDay {
  dateCairo: string;
  newLeads: number;
  dueFollowUps: number;
}

export interface FollowUpItem {
  dealId: string;
  workspaceSlug: string;
  title: string;
  businessName: string;
  stage: string;
  value: number;
  currencyCode: string;
  nextAction: string | null;
  nextActionAt: string;
  isOverdue: boolean;
}

export interface MonthFunnel {
  monthCairo: string;
  pitchesSent: number;
  conversationsWithReply: number;
  dealsWon: number;
  dealsLost: number;
}

export interface AgencyPulse {
  todayCairo: string;
  /** Last week then this week, Saturday to Friday: always 14 days. */
  days: PulseDay[];
  followUps: FollowUpItem[];
  followUpsTotal: number;
  month: MonthFunnel;
}

export interface LeadContact {
  id: string;
  kind: string;
  channel: string;
  value: string;
  personName: string | null;
  isSuppressed: boolean;
  activePermissionBasis: string;
  permissionEvidence: string | null;
  permissionGrantedAt: string | null;
}

export interface LeadLink {
  id: string;
  platform: string;
  url: string;
  label: string;
}

export interface LeadFact {
  id: string;
  factType: string;
  value: string;
  sourceUrl: string;
  sourceName: string;
  collectedAt: string;
}

export interface LeadListItem {
  id: string;
  workspaceId: string;
  businessName: string;
  industry: string;
  city: string;
  websiteUrl: string | null;
  websiteDomain: string | null;
  sourceType: string;
  preferredChannel: string;
  stage: string;
  currentScore: number | null;
  primaryEmail: string | null;
  primaryPhone: string | null;
  primaryWhatsApp: string | null;
  activePermissionBasis: string;
  hasSuppressedContact: boolean;
  nextAction: string | null;
  nextActionAt: string | null;
  linksCount: number;
  createdAt: string;
  links?: LeadLink[];
}

export interface DealSummary {
  id: string;
  leadId: string;
  leadBusinessName: string;
  serviceOfferId: string | null;
  title: string;
  stage: string;
  value: number;
  currencyCode: string;
  nextAction: string | null;
  nextActionAt: string | null;
  isOverdue: boolean;
  createdAt: string;
}

export interface DealOutcome {
  result: string;
  industry: string;
  persuasionApproach: string;
  budgetRange: string;
  finalValue: number;
  lossReason: string | null;
  closedAt: string;
}

export interface DealActivity {
  id: string;
  activityType: string;
  summary: string;
  actor: string;
  occurredAt: string;
}

export interface DealDetail {
  summary: DealSummary;
  outcome: DealOutcome | null;
  activities: DealActivity[];
}

export interface LeadDetail {
  summary: LeadListItem;
  notes: string | null;
  dedupeKey: string;
  contacts: LeadContact[];
  links: LeadLink[];
  facts: LeadFact[];
  deals: DealSummary[];
}

export interface CsvPreviewRow {
  rowNumber: number;
  businessName: string;
  industry: string;
  city: string;
  normalizedPhone: string | null;
  email: string | null;
  websiteDomain: string | null;
  dedupeKey: string;
  status: 'Valid' | 'DuplicateInCsv' | 'DuplicateInDb' | 'Suppressed' | 'Invalid';
  issue: string | null;
}

export interface CsvPreviewResult {
  totalRows: number;
  validCount: number;
  duplicateCount: number;
  suppressedCount: number;
  invalidCount: number;
  rows: CsvPreviewRow[];
}

export interface CsvCommitResult {
  importedCount: number;
  skippedDuplicates: number;
  skippedSuppressed: number;
  skippedInvalid: number;
}

export interface SuppressionItem {
  id: string;
  channel: string;
  normalizedHash: string;
  reason: string;
  sourceWorkspaceId: string | null;
  createdAt: string;
}

export interface AgentRunItem {
  id: string;
  batchId: string;
  workspaceId: string;
  workspaceSlug: string;
  status: string;
  leadsDiscovered: number;
  leadsAudited: number;
  leadsQualified: number;
  leadsPendingOwner: number;
  leadsDiscarded: number;
  error: string | null;
  startedAt: string | null;
  finishedAt: string | null;
}

export interface RunBatchItem {
  id: string;
  trigger: string;
  requestedBy: string;
  status: string;
  startedAt: string;
  finishedAt: string | null;
  runs: AgentRunItem[];
}

export interface PipelineEventItem {
  id: number;
  workspaceId: string;
  workspaceSlug: string;
  runId: string;
  sequence: number;
  leadId: string | null;
  leadName: string | null;
  fromStage: string;
  toStage: string;
  agentName: string;
  eventType: string;
  score: number | null;
  costUsd: number;
  summary: string;
  occurredAt: string;
}

export interface LeadAuditInfo {
  targetUrl: string;
  hasHttps: boolean;
  httpStatus: number;
  ttfbMs: number;
  hasMobileViewport: boolean;
  hasSeoMeta: boolean;
  hasOnlineOrderingOrBooking: boolean;
  findings: string[];
  auditedAt: string;
}

export interface LeadScoreItemInfo {
  criterion: string;
  rawScore: number;
  weight: number;
  factId: string | null;
  reason: string;
}

export interface AgentStepSummary {
  id: string;
  agent: string;
  status: string;
  modelUsed: string;
  inputTokens: number;
  outputTokens: number;
  costUsd: number;
  summary: string | null;
  startedAt: string;
  finishedAt: string | null;
}

export interface LeadEvaluationDetail {
  leadId: string;
  workspaceSlug: string;
  businessName: string;
  industry: string;
  city: string;
  stage: string;
  currentScore: number | null;
  websiteUrl: string | null;
  sourceType: string;
  weaknesses: string[];
  recommendedOfferName: string | null;
  rationale: string | null;
  model: string | null;
  audit: LeadAuditInfo | null;
  scoreBreakdown: LeadScoreItemInfo[];
  contacts: LeadContact[];
  links: LeadLink[];
  facts: LeadFact[];
  steps: AgentStepSummary[];
}

export interface PendingOwnerLead {
  leadId: string;
  workspaceId: string;
  workspaceSlug: string;
  workspaceNameAr: string;
  workspaceAccentHex: string;
  businessName: string;
  industry: string;
  city: string;
  score: number;
  websiteUrl: string | null;
  primaryPhone: string | null;
  primaryEmail: string | null;
  recommendedOfferName: string | null;
  rationale: string | null;
  weaknesses: string[];
  scoreBreakdown: LeadScoreItemInfo[];
  links: LeadLink[];
  updatedAt: string;
}

export interface PresentationSlide {
  slideNumber: number;
  kind: string;
  title: string;
  subtitle: string;
  bullets: string[];
  metricLabel: string | null;
  metricValue: string | null;
  citedFactIds: string[];
}

export interface CatalogOfferSnapshot {
  offerId: string;
  nameAr: string;
  nameEn: string;
  priceAmount: number;
  currencyCode: string;
  billingCycle: string;
  summaryAr: string;
}

export interface PitchSummary {
  pitchId: string;
  workspaceId: string;
  workspaceSlug: string;
  workspaceNameAr: string;
  workspaceAccentHex: string;
  leadId: string;
  leadBusinessName: string;
  leadIndustry: string;
  leadCity: string;
  leadScore: number | null;
  status: string;
  latestVersion: number;
  language: string;
  channel: string;
  subject: string;
  emailWordCount: number;
  offerNameAr: string | null;
  offerPriceAmount: number | null;
  offerCurrencyCode: string | null;
  presentationId: string | null;
  presentationViewCount: number;
  maxSlideReached: number;
  approvedAt: string | null;
  updatedAt: string;
}

export interface PresentationViewStat {
  id: number;
  maxSlideReached: number;
  durationSeconds: number;
  viewedAt: string;
}

export interface DeckHtml {
  css: string;
  slides: string[];
}

export interface PresentationDetail {
  deck: DeckHtml;
  id: string;
  title: string;
  themeAccentHex: string;
  publicSharePath: string;
  expiresAt: string;
  viewCount: number;
  maxSlideReached: number;
  slides: PresentationSlide[];
  recentViews: PresentationViewStat[];
}

export interface PitchVersionDetail {
  id: string;
  version: number;
  language: string;
  channel: string;
  subject: string;
  bodyContent: string;
  emailWordCount: number;
  whatsAppScript: string;
  callScript: string;
  contentHash: string;
  citedFactIds: string[];
  offerSnapshot: CatalogOfferSnapshot | null;
  modelUsed: string;
  ownerFeedbackNote: string | null;
  createdAt: string;
  presentation: PresentationDetail | null;
}

export interface PitchDetail {
  pitchId: string;
  workspaceId: string;
  workspaceSlug: string;
  workspaceNameAr: string;
  workspaceAccentHex: string;
  workspaceApprovalRequired: boolean;
  leadId: string;
  leadBusinessName: string;
  leadIndustry: string;
  leadCity: string;
  leadWebsiteUrl: string | null;
  leadScore: number | null;
  status: string;
  serviceOfferId: string | null;
  approvedVersionId: string | null;
  approvedContentHash: string | null;
  approvedAt: string | null;
  approvedBy: string | null;
  updatedAt: string;
  leadContacts: LeadContact[];
  leadLinks: LeadLink[];
  leadFacts: LeadFact[];
  versions: PitchVersionDetail[];
}

export interface PublicPresentation {
  deck: DeckHtml;
  title: string;
  targetBusinessName: string;
  targetIndustry: string;
  targetCity: string;
  workspaceSlug: string;
  workspaceNameAr: string;
  workspaceNameEn: string;
  themeAccentHex: string;
  secondaryAccentHex: string;
  brandTaglineAr: string;
  language: string;
  officialWebsite: string;
  officialEmail: string;
  officialPhone: string;
  createdAt: string;
  expiresAt: string;
  slides: PresentationSlide[];
}

export interface BatchGeneratePitchesResult {
  generatedCount: number;
  skippedCount: number;
  pitchIds: string[];
}

export interface LiveOpsAlert {
  severity: 'info' | 'warning' | 'critical';
  type: string;
  messageAr: string;
  workspaceId: string | null;
  occurredAt: string;
}

// === Phase 2.5: Outreach, SendingGate, Unified Inbox & Morning Brief ===
export interface InboxMessageReceivedEvent {
  workspaceId: string;
  workspaceSlug: string;
  conversationId: string;
  leadId: string | null;
  platform: string;
  participantName: string;
  intent: string;
  preview: string;
  occurredAt: string;
}

// === Phase 2.8: Content Studio (Posts / Carousels / Reels), 7-Stage Animation, Composio Publish & Pharos.Bridge ===
export interface ContentStageUpdatedEvent {
  workspaceId: string;
  workspaceSlug: string;
  contentItemId: string;
  kind: string;
  title: string;
  stageKey: string;
  stageOrder: number;
  stageStatus: string;
  progressPercent: number;
  itemStatus: string;
  notes: string | null;
  occurredAt: string;
}

export interface CarouselSlideItem {
  slideNumber: number;
  headline: string;
  body: string;
  visualHint: string;
}

export interface ContentStageItem {
  stageOrder: number;
  stageKey: string;
  labelAr: string;
  status: string;
  progressPercent: number;
  notes: string | null;
  startedAt: string | null;
  completedAt: string | null;
}

export interface ContentAssetItem {
  id: string;
  kind: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  source: string;
  sortOrder: number;
  downloadUrl: string;
  createdAt: string;
}

export interface ContentVersionItem {
  id: string;
  version: number;
  language: string;
  hookText: string;
  scriptOrSlidesJson: string;
  captionText: string;
  hashtagsCsv: string;
  flowVideoPrompt: string | null;
  contentHash: string;
  modelUsed: string;
  ownerFeedbackNote: string | null;
  assets: ContentAssetItem[];
  createdAt: string;
}

export interface PublishJobItem {
  id: string;
  contentItemId: string;
  contentVersionId: string;
  accountId: string;
  accountDisplayName: string;
  platform: string;
  idempotencyKey: string;
  status: string;
  scheduledAt: string;
  publishedAt: string | null;
  externalPostId: string | null;
  externalPostUrl: string | null;
  errorMessage: string | null;
  createdAt: string;
}

export interface BridgeJobItem {
  id: string;
  workspaceId: string;
  workspaceSlug: string;
  contentItemId: string;
  contentTitle: string;
  contentVersionId: string;
  skillName: string;
  status: string;
  promptText: string;
  parametersJson: string;
  ownerApprovedStepAt: string | null;
  claimedByWorker: string | null;
  outputAssetId: string | null;
  outputLog: string | null;
  errorMessage: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface ContentItemSummary {
  id: string;
  workspaceId: string;
  workspaceSlug: string;
  kind: 'Post' | 'Carousel' | 'Reel' | string;
  title: string;
  topic: string;
  targetPlatform: string;
  currentStage: string;
  status: string;
  plannedAt: string | null;
  completedStagesCount: number;
  latestVersion: number;
  assetsCount: number;
  isApproved: boolean;
  latestPublishStatus: string | null;
  updatedAt: string;
}

export interface ContentItemDetail {
  summary: ContentItemSummary;
  stages: ContentStageItem[];
  versions: ContentVersionItem[];
  publishJobs: PublishJobItem[];
  bridgeJobs: BridgeJobItem[];
}

export interface SchedulePublishResponse {
  published: boolean;
  scheduled: boolean;
  deduplicated: boolean;
  blockCode: string | null;
  blockReasonAr: string | null;
  job: PublishJobItem | null;
  item: ContentItemDetail | null;
}

export interface BridgeStatus {
  hasTokenConfigured: boolean;
  workerOnline: boolean;
  lastWorkerName: string | null;
  lastHeartbeatAt: string | null;
  allowedSkills: string[];
  pendingApprovalCount: number;
  queuedCount: number;
}

export interface BridgeTokenRotated {
  plaintextTokenOnce: string;
  rotatedAt: string;
  instructionsAr: string;
}

// === Phase 2.9: Smart Marketing, MarketingSkills, Egypt Seasonal Calendar & Zero-PII Unified Marketing Hub ===
export interface MarketingMetricItem {
  labelAr: string;
  valueText: string;
  provenance: 'YourData' | 'Source' | 'Assumption' | string;
  evidenceNote: string;
}

export interface MarketingChannelBudgetItem {
  channel: string;
  allocationEgp: number;
  percentShare: number;
  objectiveAr: string;
  provenance: string;
}

export interface MarketingCreativeIdea {
  titleAr: string;
  format: string;
  hookAr: string;
  angleAr: string;
}

export interface MarketingOfferDiscountItem {
  offerNameAr: string;
  discountOrIncentiveAr: string;
  targetSegmentAr: string;
  validityAr: string;
}

export interface MarketingTimelineWeek {
  weekLabel: string;
  phaseAr: string;
  actionsAr: string[];
}

export interface StructuredMarketingPlanContent {
  executiveSummaryAr: string;
  targetAudienceAr: string;
  metrics: MarketingMetricItem[];
  channelsAndBudget: MarketingChannelBudgetItem[];
  creativeIdeas: MarketingCreativeIdea[];
  offersAndDiscounts: MarketingOfferDiscountItem[];
  timelineWeeks: MarketingTimelineWeek[];
}

export interface MarketingSkillItem {
  id: string;
  slug: string;
  name: string;
  category: string;
  version: string;
  sourceRef: string;
  license: string;
  instructionsMarkdown: string;
  isActive: boolean;
  updatedAt: string;
}

export interface SeasonalEventItem {
  id: string;
  slug: string;
  nameAr: string;
  nameEn: string;
  category: string;
  startsOn: string;
  endsOn: string;
  isDateEstimated: boolean;
  alertDaysBefore: number;
  daysUntilStart: number;
  isWithinAlertWindow: boolean;
  isOngoing: boolean;
  notesAr: string;
}

export interface MarketingSkillRef {
  id: string;
  slug: string;
  name: string;
  version: string;
}

export interface MarketingPlanItem {
  id: string;
  workspaceId: string;
  workspaceSlug: string;
  planType: 'PaidAds' | 'Growth90d' | 'Seasonal' | string;
  title: string;
  targetObjective: string;
  budgetEgp: number;
  seasonalEventId: string | null;
  seasonalEventNameAr: string | null;
  content: StructuredMarketingPlanContent;
  skillsUsed: MarketingSkillRef[];
  status: string;
  modelUsed: string;
  approvedAt: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface CampaignItem {
  id: string;
  workspaceId: string;
  workspaceSlug: string;
  workspaceNameAr: string;
  workspaceAccentHex: string;
  marketingPlanId: string | null;
  seasonalEventId: string | null;
  seasonalEventNameAr: string | null;
  name: string;
  channel: string;
  objective: string;
  startsOn: string;
  endsOn: string;
  budgetEgp: number;
  creativeAngles: string[];
  offerDiscountAr: string;
  status: string;
  updatedAt: string;
}

export interface MarketingConflictItem {
  code: string;
  severity: 'warning' | 'critical' | string;
  titleAr: string;
  descriptionAr: string;
  affectedWorkspaceSlugs: string[];
  affectedCampaignIds: string[];
}

export interface WorkspaceHubStrategicSummary {
  workspaceId: string;
  slug: string;
  nameAr: string;
  nameEn: string;
  accentHex: string;
  plansCount: number;
  approvedPlansCount: number;
  activeOrPlannedCampaignsCount: number;
  totalPlannedBudgetEgp: number;
}

export interface UnifiedMarketingHub {
  todayCairo: string;
  totalPlannedBudgetAllWorkspacesEgp: number;
  totalActiveOrPlannedCampaigns: number;
  upcomingAlertSeasonsCount: number;
  conflictsCount: number;
  workspaces: WorkspaceHubStrategicSummary[];
  unifiedCampaigns: CampaignItem[];
  seasonalEvents: SeasonalEventItem[];
  conflicts: MarketingConflictItem[];
  skills: MarketingSkillItem[];
}

export interface SeasonalAlertCheckResult {
  todayCairo: string;
  alertsTriggeredCount: number;
  alertedSeasonSlugs: string[];
}

// === Phase 2.10: ICP Self-Learning Loop, Version Diff & 1-Click Rollback ===
export interface IcpVersionHistoryItem {
  id: string;
  version: number;
  criteriaJson: string;
  weightsJson: string;
  passThreshold: number;
  isActive: boolean;
  createdAt: string;
}

export interface IcpWeightDiffItem {
  criterion: string;
  labelAr: string;
  oldWeight: number;
  newWeight: number;
  delta: number;
  wonAvgSignal: number;
  lostAvgSignal: number;
  reasonAr: string;
}

export interface ProposalEvidenceItem {
  id: string;
  dealId: string;
  result: 'Won' | 'Lost' | string;
  industry: string;
  city: string;
  finalValue: number;
  persuasionApproach: string;
  signalSummaryAr: string;
}

export interface IcpChangeProposalItem {
  id: string;
  workspaceId: string;
  baseVersionId: string;
  baseVersionNumber: number;
  appliedVersionId: string | null;
  appliedVersionNumber: number | null;
  sampleSize: number;
  wonCount: number;
  lostCount: number;
  explorationBudgetPercent: number;
  proposedWeightsJson: string;
  proposedCriteriaJson: string;
  weightDiffs: IcpWeightDiffItem[];
  summaryAr: string;
  status: 'Pending' | 'Approved' | 'Rejected' | 'RolledBack' | string;
  decidedBy: string | null;
  decidedAt: string | null;
  createdAt: string;
  evidences: ProposalEvidenceItem[];
}

export interface IcpLearningOverview {
  workspaceId: string;
  workspaceSlug: string;
  minimumClosedDeals: number;
  minimumWonDeals: number;
  maxWeightDelta: number;
  explorationBudgetPercent: number;
  closedDealsCount: number;
  wonDealsCount: number;
  lostDealsCount: number;
  isEligibleForProposal: boolean;
  ineligibilityReasonAr: string | null;
  activeVersion: IcpVersionHistoryItem | null;
  versionHistory: IcpVersionHistoryItem[];
  proposals: IcpChangeProposalItem[];
}

export interface GenerateIcpProposalResponse {
  created: boolean;
  blockCode: string | null;
  blockReasonAr: string | null;
  sampleSize: number;
  wonCount: number;
  proposal: IcpChangeProposalItem | null;
}

export interface OutreachMessageItem {
  id: string;
  workspaceId: string;
  pitchVersionId: string;
  contactId: string;
  contactValue: string;
  accountId: string | null;
  deliveryMode: 'Automated' | 'Assisted' | string;
  channel: string;
  sequenceStep: number;
  idempotencyKey: string;
  status: string;
  blockReason: string | null;
  permissionBasis: string;
  assistedOutcome: string | null;
  assistedNotes: string | null;
  scheduledAt: string;
  sentAt: string | null;
  externalThreadId: string | null;
  createdAt: string;
}

export interface SendingQuotaInfo {
  accountId: string | null;
  accountDisplayName: string | null;
  handleOrEmail: string | null;
  accountOwnerConfirmed: boolean;
  dateCairo: string;
  warmUpStage: number;
  dailyLimit: number;
  sentCount: number;
  bounceCount: number;
  complaintCount: number;
  bounceRatePercent: number;
  autoPaused: boolean;
}

export interface OutreachSequenceStep {
  stepOrder: number;
  delayDays: number;
  promptTemplate: string;
}

export interface WorkspaceOutreachSummary {
  workspaceId: string;
  workspaceSlug: string;
  globalKillSwitchPaused: boolean;
  workspaceKillSwitchPaused: boolean;
  corporateOutreachEnabled: boolean;
  todayQuota: SendingQuotaInfo | null;
  defaultSequenceSteps: OutreachSequenceStep[];
  messages: OutreachMessageItem[];
}

export interface OutreachSendResponse {
  sent: boolean;
  deduplicated: boolean;
  blockCode: string | null;
  blockReasonAr: string | null;
  message: OutreachMessageItem;
  followUpsScheduled: number;
}

export interface PublicUnsubscribeResult {
  unsubscribed: boolean;
  messageAr: string;
  cancelledFollowUpsCount: number;
}

export interface ConversationListItem {
  id: string;
  workspaceId: string;
  workspaceSlug: string;
  workspaceNameAr: string;
  workspaceAccentHex: string;
  leadId: string | null;
  leadBusinessName: string | null;
  platform: string;
  participantAddress: string;
  participantName: string;
  subject: string;
  intent: string;
  status: string;
  draftReplyText: string | null;
  unreadCount: number;
  lastMessagePreview: string;
  lastMessageAt: string;
  lastInboundAt?: string | null;
  metaWindowExpiresAt?: string | null;
  metaWindowExpired?: boolean;
  metaWindowRemainingSeconds?: number | null;
}

export interface ConversationMessage {
  id: string;
  direction: 'Outbound' | 'Inbound' | string;
  senderAddress: string;
  bodyText: string;
  externalMessageId: string | null;
  sentOrReceivedAt: string;
}

export interface ConversationLeadContext {
  leadId: string;
  businessName: string;
  industry: string;
  city: string;
  stage: string;
  currentScore: number | null;
  websiteUrl: string | null;
  contactSummary: string[];
  links: Array<{ key: string; value: string }>;
  latestPresentationTitle: string | null;
  presentationViewCount: number;
  presentationMaxSlideReached: number;
  presentationLastViewedAt: string | null;
}

export interface ConversationDetail {
  summary: ConversationListItem;
  messages: ConversationMessage[];
  leadContext: ConversationLeadContext | null;
}

export interface WorkspaceMorningMetric {
  workspaceId: string;
  slug: string;
  nameAr: string;
  newLeadsToday: number;
  totalLeads: number;
  emailsSentToday: number;
  assistedTouchesToday: number;
  unreadReplies: number;
  pendingDecisions: number;
}

export interface MorningBriefMetrics {
  dateCairo: string;
  newLeadsTodayTotal: number;
  emailsSentTodayTotal: number;
  assistedTouchesTodayTotal: number;
  unreadInboxTotal: number;
  hotRepliesTotal: number;
  pendingOwnerDecisionsTotal: number;
  approvedPitchesTotal: number;
  presentationViewsTodayTotal: number;
  openDealsTotal: number;
  byWorkspace: WorkspaceMorningMetric[];
}

export interface CampaignLead {
  id: string;
  code: string;
  country: string;
  company: string;
  personName: string;
  jobTitle: string;
  department: string;
  email: string;
  emailStatus: string;
  phone: string;
  linkedIn: string;
  website: string;
  subject: string;
  body: string;
  followUp: string;
  review: string;
  isApproved: boolean;
  changedAfterApproval: boolean;
  status: 'Waiting' | 'Sending' | 'Sent' | 'FollowedUp' | 'Replied' | 'Bounced' | 'Stopped' | 'Failed';
  sentAt: string | null;
  followUpDueAt: string | null;
  followUpSentAt: string | null;
  repliedAt: string | null;
  lastError: string | null;
}

export interface EmailCampaign {
  isRunning: boolean;
  stopReason: string | null;
  blockers: { code: string; textAr: string }[];
  sheetSource: 'google' | 'file' | null;
  lastSyncAt: string | null;
  lastSyncError: string | null;
  lastChangeAt: string | null;
  lastChangeSummary: string | null;
  lastSentCode: string | null;
  next: { code: string; company: string; isFollowUp: boolean }[];
  numbers: {
    total: number;
    companies: number;
    readyToSend: number;
    notReviewed: number;
    sent: number;
    followUpsSent: number;
    replied: number;
    sentToday: number;
    dailyLimit: number;
  };
  reportAr: string;
  leads: CampaignLead[];
}

export interface DailyBriefItem {
  id: string;
  dateCairo: string;
  metrics: MorningBriefMetrics;
  summaryAr: string;
  verifiedMatch: boolean;
  generatedBy: string;
  generatedAt: string;
}

// === Phase 2.6: Fawzy Executive Deputy Avatar, RAG Knowledge, Memory & Action Cards ===
export interface FawzyMessageItem {
  id: string;
  role: 'Owner' | 'Fawzy' | string;
  language: string;
  inputMode: string;
  content: string;
  citedSources: string[];
  modelUsed: string;
  createdAt: string;
}

export interface FawzyActionCardItem {
  id: string;
  actionType: string;
  titleAr: string;
  descriptionAr: string;
  workspaceSlug: string | null;
  payloadJson: string;
  status: 'Pending' | 'Executed' | 'Cancelled' | 'Failed' | string;
  executionResultAr: string | null;
  decidedAt: string | null;
  createdAt: string;
}

export interface FawzyMemoryItem {
  id: string;
  category: string;
  key: string;
  content: string;
  importance: number;
  source: string;
  isPinned: boolean;
  updatedAt: string;
}

export interface FawzyKnowledgeDocItem {
  id: string;
  sourceType: string;
  fileName: string;
  title: string;
  workspaceSlug: string | null;
  chunkCount: number;
  lastTrainedAt: string;
}

export interface FawzyTrainingResult {
  documentsScanned: number;
  documentsUpdated: number;
  totalDocuments: number;
  totalChunks: number;
  trainedAt: string;
}

export interface FawzyBootstrap {
  conversationId: string;
  deputyNameAr: string;
  deputyNameEn: string;
  rollingSummary: string;
  memoryCount: number;
  knowledgeDocsCount: number;
  knowledgeChunksCount: number;
  spokenMorningBriefAr: string;
  todayMetrics: MorningBriefMetrics;
  recentMessages: FawzyMessageItem[];
  pendingActionCards: FawzyActionCardItem[];
  hasUrgentAlert: boolean;
}

export interface CallTurnTool {
  name: string;
  ms: number;
  ok: boolean;
}

export interface FairouzTrace {
  id: string;
  createdAt: string;
  channel: 'Text' | 'Voice' | 'Call';
  question: string;
  answer: string;
  model: string;
  usedAi: boolean;
  totalMs: number;
  steps: { name: string; ms: number; ok: boolean; detail: string | null }[];
}

export interface ExamCase {
  id: string;
  group: 'Answers' | 'Orders' | 'Files';
  question: string;
  expects: string;
}

export interface ExamResult {
  caseId: string;
  passed: boolean;
  reason: string;
  answer: string;
  model: string;
  usedAi: boolean;
  ms: number;
}

export interface ExamRun {
  id: string;
  createdAt: string;
  total: number;
  answered: number;
  passed: number;
  results: ExamResult[];
}

export interface FairouzMonitor {
  questions: number;
  withoutAi: number;
  withFailedStep: number;
  medianChatMs: number | null;
  medianCallMs: number | null;
  traces: FairouzTrace[];
  examRuns: ExamRun[];
  examCases: ExamCase[];
}

export interface FawzyChatResponse {
  conversationId: string;
  ownerMessage: FawzyMessageItem;
  fawzyReply: FawzyMessageItem;
  createdActionCard: FawzyActionCardItem | null;
  newlyLearnedMemories: FawzyMemoryItem[];
  navigateTarget: string | null;
  mood: string;
}

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly code: string,
    message: string
  ) {
    super(message);
  }
}

/** What the owner did himself, not what the page or Fairouz sends on its own. */
const byOwner = (path: string, method = 'GET') => method !== 'GET' && !path.startsWith('/api/fawzy') && navigator.userActivation?.isActive === true;

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers);
  if (!headers.has('Content-Type') && init.body) {
    headers.set('Content-Type', 'application/json');
  }
  headers.set('X-PHAROS-CSRF', '1');

  const answerable = byOwner(path, init.method);
  const response = await fetch(path, {
    ...init,
    headers,
    credentials: 'include',
  });

  if (answerable) haptic(response.ok ? 'success' : 'error');
  if (!response.ok) {
    let code = 'HTTP_ERROR';
    let message = `خطأ في الاتصال (${response.status})`;
    try {
      const data = await response.json();
      code = data.code ?? code;
      message = data.message ?? message;
    } catch {
      // ignore non-JSON body
    }
    throw new ApiError(response.status, code, message);
  }

  return response.json() as Promise<T>;
}

export interface OwnerDeviceItem {
  id: string;
  label: string;
  createdAt: string;
  lastDeliveredAt: string | null;
}

export interface AgentAccess {
  url: string;
  status: { enabled: boolean; keyCreatedAt: string | null; lastUsedAt: string | null };
}

export const api = {
  // Phone notifications & Claude access
  listDevices: () => request<{ publicKey: string; devices: OwnerDeviceItem[] }>('/api/devices'),
  registerDevice: (payload: { endpoint: string; p256dh: string; auth: string; label: string }) =>
    request<OwnerDeviceItem>('/api/devices', { method: 'POST', body: JSON.stringify(payload) }),
  removeDevice: (id: string) => request<{ removed: boolean }>(`/api/devices/${id}`, { method: 'DELETE' }),
  testDevices: () => request<{ queued: boolean }>('/api/devices/test', { method: 'POST' }),
  getAgentAccess: () => request<AgentAccess>('/api/agent-access'),
  rotateAgentKey: () => request<{ key: string }>('/api/agent-access/key', { method: 'POST' }),
  revokeAgentKey: () => request<{ revoked: boolean }>('/api/agent-access/key', { method: 'DELETE' }),

  // Auth & 2FA
  bootstrap: () => request<AuthBootstrap>('/api/auth/bootstrap'),
  setupOwner: (payload: { email: string; displayName: string; password: string; setupToken?: string }) =>
    request<OwnerProfile>('/api/auth/setup', { method: 'POST', body: JSON.stringify(payload) }),
  login: (payload: { email: string; password: string }) =>
    request<{ requiresTotp: boolean; user?: OwnerProfile }>('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  verifyTotpLogin: (code: string) =>
    request<{ user: OwnerProfile }>('/api/auth/totp/verify-login', {
      method: 'POST',
      body: JSON.stringify({ code }),
    }),
  beginTotpSetup: () =>
    request<{ manualSecret: string; otpAuthUri: string }>('/api/auth/totp/setup', { method: 'POST' }),
  confirmTotpSetup: (code: string) =>
    request<{ totpEnabled: boolean }>('/api/auth/totp/confirm', {
      method: 'POST',
      body: JSON.stringify({ code }),
    }),
  disableTotp: (password: string) =>
    request<{ totpEnabled: boolean }>('/api/auth/totp/disable', {
      method: 'POST',
      body: JSON.stringify({ password }),
    }),
  updatePreferences: (language: 'ar' | 'en', theme: 'dark' | 'light') =>
    request<OwnerProfile>('/api/auth/preferences', {
      method: 'PATCH',
      body: JSON.stringify({ language, theme }),
    }),
  logout: () => request<{ signedOut: boolean }>('/api/auth/logout', { method: 'POST' }),

  // Global Ops
  getOverview: () => request<ExecutiveOverview>('/api/overview'),
  setGlobalKillSwitch: (paused: boolean, reason?: string) =>
    request<{ globalSendingPaused: boolean }>('/api/ops/kill-switch', {
      method: 'POST',
      body: JSON.stringify({ paused, reason }),
    }),

  // Central Vault
  listCredentials: (workspaceId?: string) =>
    request<CredentialItem[]>(
      workspaceId ? `/api/settings/credentials?workspaceId=${encodeURIComponent(workspaceId)}` : '/api/settings/credentials'
    ),
  saveCredential: (payload: {
    workspaceId: string | null;
    provider: string;
    label: string;
    secretValue: string;
    endpointUrl: string | null;
    metadataJson: string | null;
  }) => request<CredentialItem>('/api/settings/credentials', { method: 'POST', body: JSON.stringify(payload) }),
  testCredential: (id: string) =>
    request<CredentialItem>(`/api/settings/credentials/${id}/test`, { method: 'POST' }),
  deleteCredential: (id: string) =>
    request<{ deleted: boolean }>(`/api/settings/credentials/${id}`, { method: 'DELETE' }),

  // Workspace Scoped (/api/w/{slug})
  getWorkspaceDetail: (slug: string) => request<WorkspaceDetail>(`/api/w/${slug}/detail`),
  updateWorkspaceSettings: (
    slug: string,
    payload: {
      approvalRequired: boolean;
      dailyRunTimeCairo: string;
      dailyLeadLimit: number;
      dailySendLimit: number;
      passThreshold: number;
      defaultAiModelRoute: string;
    }
  ) => request<WorkspaceSettings>(`/api/w/${slug}/settings`, { method: 'PUT', body: JSON.stringify(payload) }),
  recordLegalReview: (slug: string, legalReviewNote: string, enableCorporateOutreach: boolean) =>
    request<{ recorded: boolean }>(`/api/w/${slug}/legal-review`, {
      method: 'POST',
      body: JSON.stringify({ legalReviewNote, enableCorporateOutreach }),
    }),
  setWorkspaceKillSwitch: (slug: string, paused: boolean, reason?: string) =>
    request<{ sendingPaused: boolean }>(`/api/w/${slug}/kill-switch`, {
      method: 'POST',
      body: JSON.stringify({ paused, reason }),
    }),
  createServiceOffer: (
    slug: string,
    payload: {
      nameAr: string;
      nameEn: string;
      priceAmount: number;
      currencyCode: string;
      billingCycle: string;
      summaryAr: string;
    }
  ) => request<ServiceOffer>(`/api/w/${slug}/services`, { method: 'POST', body: JSON.stringify(payload) }),
  connectAccount: (
    slug: string,
    payload: {
      credentialId: string | null;
      platform: string;
      externalAccountId: string;
      displayName: string;
      handleOrEmail: string | null;
      composioConnectionId: string | null;
      profileAvatarUrl?: string | null;
      tokenExpiresAt?: string | null;
    }
  ) => request<ConnectedAccount>(`/api/w/${slug}/accounts`, { method: 'POST', body: JSON.stringify(payload) }),
  startSocialOAuth: (slug: string, platform: string, redirectUrl?: string | null) =>
    request<ComposioOAuthInitResult>(`/api/w/${slug}/social/oauth-start`, {
      method: 'POST',
      body: JSON.stringify({ platform, redirectUrl: redirectUrl ?? null }),
    }),
  checkSocialHealth: (slug: string) =>
    request<SocialHealthCheckReport>(`/api/w/${slug}/social/health-check`, { method: 'POST' }),
  syncSocialInbox: (slug: string) =>
    request<SocialSyncResult>(`/api/w/${slug}/social/sync-inbox`, { method: 'POST' }),
  confirmAccount: (slug: string, id: string) =>
    request<ConnectedAccount>(`/api/w/${slug}/accounts/${id}/confirm`, { method: 'POST' }),
  disconnectAccount: (slug: string, id: string) =>
    request<{ disconnected: boolean }>(`/api/w/${slug}/accounts/${id}/disconnect`, { method: 'POST' }),

  // Phase 2.2: CRM Leads, CSV, Deals & Global Suppressions
  listLeads: (slug: string, stage?: string, search?: string) => {
    const params = new URLSearchParams();
    if (stage && stage !== 'all') params.set('stage', stage);
    if (search) params.set('search', search);
    const qs = params.toString();
    return request<LeadListItem[]>(`/api/w/${slug}/leads${qs ? `?${qs}` : ''}`);
  },
  getLeadDetail: (slug: string, id: string) => request<LeadDetail>(`/api/w/${slug}/leads/${id}`),
  createManualLead: (
    slug: string,
    payload: {
      businessName: string;
      industry: string;
      city: string;
      websiteUrl: string | null;
      email: string | null;
      phone: string | null;
      whatsApp: string | null;
      decisionMakerName: string | null;
      preferredChannel: string;
      permissionBasis: string;
      consentEvidence: string | null;
      facebookUrl: string | null;
      instagramUrl: string | null;
      linkedInUrl: string | null;
      notes: string | null;
      nextAction: string | null;
      nextActionAt: string | null;
    }
  ) => request<LeadListItem>(`/api/w/${slug}/leads`, { method: 'POST', body: JSON.stringify(payload) }),
  previewCsvImport: (slug: string, csvText: string) =>
    request<CsvPreviewResult>(`/api/w/${slug}/leads/import-csv/preview`, {
      method: 'POST',
      body: JSON.stringify({ csvText, defaultPermissionBasis: 'None', consentEvidence: null }),
    }),
  commitCsvImport: (slug: string, csvText: string, defaultPermissionBasis: string, consentEvidence: string) =>
    request<CsvCommitResult>(`/api/w/${slug}/leads/import-csv/commit`, {
      method: 'POST',
      body: JSON.stringify({ csvText, defaultPermissionBasis, consentEvidence }),
    }),
  updateLeadStage: (slug: string, id: string, stage: string) =>
    request<{ updated: boolean }>(`/api/w/${slug}/leads/${id}/stage`, {
      method: 'PATCH',
      body: JSON.stringify({ stage }),
    }),
  addLeadLink: (slug: string, id: string, platform: string, url: string, label: string) =>
    request<LeadLink>(`/api/w/${slug}/leads/${id}/links`, {
      method: 'POST',
      body: JSON.stringify({ platform, url, label }),
    }),

  listDeals: (slug: string) => request<DealSummary[]>(`/api/w/${slug}/deals`),
  getDealDetail: (slug: string, id: string) => request<DealDetail>(`/api/w/${slug}/deals/${id}`),
  createDeal: (
    slug: string,
    payload: {
      leadId: string;
      serviceOfferId: string | null;
      title: string;
      value: number;
      currencyCode: string;
      nextAction: string | null;
      nextActionAt: string | null;
    }
  ) => request<DealSummary>(`/api/w/${slug}/deals`, { method: 'POST', body: JSON.stringify(payload) }),
  moveDealStage: (slug: string, id: string, toStage: string, note?: string) =>
    request<DealSummary>(`/api/w/${slug}/deals/${id}/stage`, {
      method: 'PATCH',
      body: JSON.stringify({ toStage, note }),
    }),
  closeDeal: (
    slug: string,
    id: string,
    payload: {
      won: boolean;
      industry: string;
      persuasionApproach: string;
      budgetRange: string;
      finalValue: number;
      lossReason: string | null;
    }
  ) => request<DealOutcome>(`/api/w/${slug}/deals/${id}/close`, { method: 'POST', body: JSON.stringify(payload) }),
  addDealActivity: (slug: string, id: string, activityType: string, summary: string) =>
    request<DealActivity>(`/api/w/${slug}/deals/${id}/activities`, {
      method: 'POST',
      body: JSON.stringify({ activityType, summary }),
    }),

  listSuppressions: () => request<SuppressionItem[]>('/api/suppressions'),
  addSuppression: (channel: string, value: string, reason: string, sourceWorkspaceId?: string) =>
    request<SuppressionItem>('/api/suppressions', {
      method: 'POST',
      body: JSON.stringify({ channel, value, reason, sourceWorkspaceId: sourceWorkspaceId ?? null }),
    }),

  // Phase 2.3: Parallel 3-Agent Pipeline, Digital Audit & Pending Owner Decisions
  startRunBatch: (workspaceSlugs?: string[], maxLeadsPerWorkspace?: number) =>
    request<RunBatchItem>('/api/runs', {
      method: 'POST',
      headers: { 'Idempotency-Key': `ui-run-${Date.now()}-${Math.random().toString(36).slice(2, 8)}` },
      body: JSON.stringify({ workspaceSlugs: workspaceSlugs ?? null, maxLeadsPerWorkspace: maxLeadsPerWorkspace ?? null }),
    }),
  getLatestBatch: () => request<RunBatchItem | null>('/api/runs/latest'),
  getRunEventsAfter: (runId: string, afterSeq: number) =>
    request<PipelineEventItem[]>(`/api/runs/${runId}/events?after=${afterSeq}`),
  getLeadEvaluation: (leadId: string) => request<LeadEvaluationDetail>(`/api/leads/${leadId}/evaluation`),
  auditLeadNow: (slug: string, leadId: string) =>
    request<LeadEvaluationDetail>(`/api/w/${slug}/leads/${leadId}/audit-now`, { method: 'POST' }),
  listPendingDecisions: (workspaceSlug?: string) =>
    request<PendingOwnerLead[]>(
      workspaceSlug && workspaceSlug !== 'all'
        ? `/api/pending-decisions?workspaceSlug=${encodeURIComponent(workspaceSlug)}`
        : '/api/pending-decisions'
    ),
  decidePendingLead: (slug: string, leadId: string, decision: 'Approved' | 'Rejected' | 'Archived', reason?: string) =>
    request<{ decided: boolean }>(`/api/w/${slug}/leads/${leadId}/decision`, {
      method: 'POST',
      body: JSON.stringify({ decision, reason: reason ?? null }),
    }),
  decidePendingBulk: (slug: string, leadIds: string[], decision: 'Approved' | 'Rejected' | 'Archived', reason?: string) =>
    request<{ processedCount: number }>(`/api/w/${slug}/leads/decisions/bulk`, {
      method: 'POST',
      body: JSON.stringify({ leadIds, decision, reason: reason ?? null }),
    }),

  // Phase 2.4: Service Catalog CRUD, Grounded Pitches, Presentations, Arabic PDF & Public Deck
  updateService: (
    slug: string,
    id: string,
    payload: { nameAr: string; nameEn: string; priceAmount: number; currencyCode: string; billingCycle: string; summaryAr: string; isActive: boolean }
  ) => request<ServiceOffer>(`/api/w/${slug}/services/${id}`, { method: 'PUT', body: JSON.stringify(payload) }),
  deleteService: (slug: string, id: string) =>
    request<{ deleted: boolean }>(`/api/w/${slug}/services/${id}`, { method: 'DELETE' }),

  listPitches: (workspaceSlug?: string, status?: string) => {
    const params = new URLSearchParams();
    if (workspaceSlug && workspaceSlug !== 'all') params.set('workspace', workspaceSlug);
    if (status && status !== 'all') params.set('status', status);
    const qs = params.toString();
    return request<PitchSummary[]>(`/api/pitches${qs ? `?${qs}` : ''}`);
  },
  generateBatchPitches: (workspaceSlug?: string, language: 'ar' | 'en' = 'ar', maxCount = 8) =>
    request<BatchGeneratePitchesResult>('/api/pitches/generate-batch', {
      method: 'POST',
      body: JSON.stringify({ workspaceSlug: workspaceSlug && workspaceSlug !== 'all' ? workspaceSlug : null, language, maxCount }),
    }),
  getPitchDetail: (pitchId: string) => request<PitchDetail>(`/api/pitches/${pitchId}`),
  generateLeadPitch: (slug: string, leadId: string, serviceOfferId?: string | null, language: 'ar' | 'en' = 'ar') =>
    request<PitchDetail>(`/api/w/${slug}/leads/${leadId}/pitch`, {
      method: 'POST',
      body: JSON.stringify({ serviceOfferId: serviceOfferId ?? null, language, channel: 'Email' }),
    }),
  updatePitchContent: (
    slug: string,
    pitchId: string,
    payload: { subject: string; bodyContent: string; whatsAppScript: string; callScript: string; slides?: PresentationSlide[] }
  ) => request<PitchDetail>(`/api/w/${slug}/pitches/${pitchId}`, { method: 'PUT', body: JSON.stringify(payload) }),
  regeneratePitch: (
    slug: string,
    pitchId: string,
    payload: { ownerFeedbackNote: string; serviceOfferId?: string | null; language?: 'ar' | 'en' }
  ) => request<PitchDetail>(`/api/w/${slug}/pitches/${pitchId}/regenerate`, { method: 'POST', body: JSON.stringify(payload) }),
  approvePitch: (slug: string, pitchId: string) =>
    request<PitchDetail>(`/api/w/${slug}/pitches/${pitchId}/approve`, { method: 'POST' }),
  archivePitch: (slug: string, pitchId: string) =>
    request<{ archived: boolean }>(`/api/w/${slug}/pitches/${pitchId}/archive`, { method: 'POST' }),
  updateBrandProfile: (
    slug: string,
    payload: Omit<BrandProfile, 'primaryColorHex'>
  ) => request<BrandProfile>(`/api/w/${slug}/brand`, { method: 'PUT', body: JSON.stringify(payload) }),
  getPresentationPdfUrl: (slug: string, presentationId: string) =>
    `/api/w/${slug}/presentations/${presentationId}/pdf`,
  getPublicPresentation: (token: string) =>
    request<PublicPresentation>(`/api/public/p/${encodeURIComponent(token)}`),
  sendPresentationTelemetry: (token: string, slideNumber: number, durationSeconds: number) =>
    fetch(`/api/public/p/${encodeURIComponent(token)}/telemetry`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ slideNumber, durationSeconds }),
      keepalive: true,
    }).catch(() => {}),

  // Phase 2.5: Outreach, SendingGate, Assisted Playbooks, Unified Inbox & Daily Morning Brief
  getWorkspaceOutreach: (slug: string, pitchId?: string) =>
    request<WorkspaceOutreachSummary>(
      pitchId ? `/api/w/${slug}/outreach?pitchId=${encodeURIComponent(pitchId)}` : `/api/w/${slug}/outreach`
    ),
  sendPitchEmail: async (
    slug: string,
    pitchId: string,
    payload: { contactId?: string | null; accountId?: string | null; scheduleFollowUps?: boolean; allowOutsideWorkingHoursManualSend?: boolean },
    idempotencyKey?: string
  ): Promise<OutreachSendResponse> => {
    const headers: Record<string, string> = {
      'Content-Type': 'application/json',
      'X-PHAROS-CSRF': '1',
    };
    if (idempotencyKey) headers['Idempotency-Key'] = idempotencyKey;

    const resp = await fetch(`/api/w/${slug}/pitches/${pitchId}/send-email`, {
      method: 'POST',
      headers,
      credentials: 'include',
      body: JSON.stringify(payload),
    });

    if (resp.status === 200 || resp.status === 422) {
      return resp.json() as Promise<OutreachSendResponse>;
    }

    let code = 'HTTP_ERROR';
    let message = `خطأ في الاتصال (${resp.status})`;
    try {
      const data = await resp.json();
      code = data.code ?? code;
      message = data.message ?? message;
    } catch {
      // ignore
    }
    throw new ApiError(resp.status, code, message);
  },
  logAssistedOutreach: (
    slug: string,
    pitchId: string,
    payload: { contactId?: string | null; channel: string; outcome: string; notes?: string | null }
  ) =>
    request<OutreachMessageItem>(`/api/w/${slug}/pitches/${pitchId}/outreach/assisted-log`, {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  listInboxConversations: (workspace?: string, intent?: string, unreadOnly = false, platform?: string) => {
    const params = new URLSearchParams();
    if (workspace && workspace !== 'all') params.set('workspace', workspace);
    if (intent && intent !== 'All') params.set('intent', intent);
    if (platform && platform !== 'All') params.set('platform', platform);
    if (unreadOnly) params.set('unreadOnly', 'true');
    const qs = params.toString();
    return request<ConversationListItem[]>(`/api/inbox/conversations${qs ? `?${qs}` : ''}`);
  },
  getInboxConversationDetail: (conversationId: string) =>
    request<ConversationDetail>(`/api/inbox/conversations/${conversationId}`),
  sendInboxReply: (slug: string, conversationId: string, bodyText: string, manualAssistedOnly = false) =>
    request<ConversationDetail>(`/api/w/${slug}/inbox/${conversationId}/reply`, {
      method: 'POST',
      body: JSON.stringify({ bodyText, manualAssistedOnly }),
    }),
  ingestInboundReply: (
    slug: string,
    payload: {
      platform: string;
      externalThreadId: string;
      senderAddress: string;
      senderName: string;
      subject: string;
      bodyText: string;
      leadId?: string | null;
    }
  ) =>
    request<ConversationDetail>(`/api/w/${slug}/inbox/ingest-reply`, {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  getTodayMorningBrief: () => request<DailyBriefItem>('/api/briefs/today'),
  refreshTodayMorningBrief: () => request<DailyBriefItem>('/api/briefs/today/refresh', { method: 'POST' }),
  unsubscribePublic: (token: string) =>
    request<PublicUnsubscribeResult>(`/api/public/u/${encodeURIComponent(token)}`, { method: 'POST' }),

  // Phase 2.6: Fawzy Executive Deputy Avatar, RAG, Memory & Neural Voice ($0)
  getFawzyBootstrap: () => request<FawzyBootstrap>('/api/fawzy/bootstrap'),
  chatWithFawzy: (payload: {
    conversationId?: string | null;
    message: string;
    inputMode?: 'Text' | 'Voice';
    preferredLanguage?: string | null;
  }) =>
    request<FawzyChatResponse>('/api/fawzy/chat', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  confirmFawzyAction: (cardId: string) =>
    request<FawzyActionCardItem>(`/api/fawzy/actions/${cardId}/confirm`, { method: 'POST' }),
  cancelFawzyAction: (cardId: string) =>
    request<FawzyActionCardItem>(`/api/fawzy/actions/${cardId}/cancel`, { method: 'POST' }),
  listFawzyMemories: () => request<FawzyMemoryItem[]>('/api/fawzy/memories'),
  upsertFawzyMemory: (payload: {
    category: string;
    key: string;
    content: string;
    importance?: number;
    isPinned?: boolean;
  }) =>
    request<FawzyMemoryItem>('/api/fawzy/memories', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  deleteFawzyMemory: (id: string) =>
    request<{ deleted: boolean }>(`/api/fawzy/memories/${id}`, { method: 'DELETE' }),
  listFawzyKnowledge: () => request<FawzyKnowledgeDocItem[]>('/api/fawzy/knowledge'),
  reindexFawzyKnowledge: () =>
    request<FawzyTrainingResult>('/api/fawzy/knowledge/reindex', { method: 'POST' }),
  uploadFawzyKnowledge: (payload: {
    fileName: string;
    title: string;
    workspaceSlug?: string | null;
    content: string;
  }) =>
    request<FawzyKnowledgeDocItem>('/api/fawzy/knowledge/upload', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  deleteFawzyKnowledge: (id: string) =>
    request<{ deleted: boolean }>(`/api/fawzy/knowledge/${id}`, { method: 'DELETE' }),
  /** A one-use pass for a live call; the voice key stays on the server. */
  startCall: (resumeHandle: string | null) =>
    request<{ url: string; model: string; expiresAt: string }>('/api/fawzy/call/start', { method: 'POST', body: JSON.stringify({ resumeHandle }) }),
  runCallTool: (name: string, args: Record<string, unknown>) =>
    request<{ result: unknown; actionCard: FawzyActionCardItem | null }>('/api/fawzy/call/tool', { method: 'POST', body: JSON.stringify({ name, args }) }),
  saveCallTurn: (turn: { ownerText: string; replyText: string; firstSoundMs: number | null; tools: CallTurnTool[] }) =>
    request<FawzyMessageItem[]>('/api/fawzy/call/turn', { method: 'POST', body: JSON.stringify(turn), keepalive: true }),
  getEmailCampaign: (slug: string) => request<EmailCampaign>(`/api/w/${slug}/email-campaign`),
  syncEmailCampaign: (slug: string) => request<EmailCampaign>(`/api/w/${slug}/email-campaign/sync`, { method: 'POST' }),
  startEmailCampaign: (slug: string) => request<EmailCampaign>(`/api/w/${slug}/email-campaign/start`, { method: 'POST' }),
  stopEmailCampaign: (slug: string) => request<EmailCampaign>(`/api/w/${slug}/email-campaign/stop`, { method: 'POST' }),
  retryCampaignLead: (slug: string, id: string) => request<EmailCampaign>(`/api/w/${slug}/email-campaign/people/${id}/retry`, { method: 'POST' }),
  getFairouzMonitor: () => request<FairouzMonitor>('/api/fawzy/monitor'),
  startFairouzExam: () => request<{ runId: string; cases: ExamCase[] }>('/api/fawzy/exam/runs', { method: 'POST' }),
  runFairouzExamCase: (runId: string, caseId: string) =>
    request<ExamResult>(`/api/fawzy/exam/runs/${runId}/cases/${caseId}`, { method: 'POST' }),
  synthesizeFawzySpeech: async (text: string, language: string): Promise<Blob | null> => {
    try {
      const resp = await fetch('/api/fawzy/tts', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json', 'X-PHAROS-CSRF': '1' },
        credentials: 'include',
        body: JSON.stringify({ text, language }),
      });
      if (resp.status === 200) {
        return await resp.blob();
      }
      return null;
    } catch {
      return null;
    }
  },
  transcribeFawzyAudio: async (
    audioBlob: Blob,
    languageHint: string
  ): Promise<{ succeeded: boolean; transcript: string; detectedLanguage: string; error?: string }> => {
    const fd = new FormData();
    const ext = audioBlob.type.includes('ogg') ? 'ogg' : audioBlob.type.includes('mp4') ? 'm4a' : 'webm';
    fd.append('audio', audioBlob, `fawzy.${ext}`);
    fd.append('lang', languageHint);

    const resp = await fetch('/api/fawzy/stt', {
      method: 'POST',
      headers: { 'X-PHAROS-CSRF': '1' },
      credentials: 'include',
      body: fd,
    });

    if (resp.ok) {
      const data = (await resp.json()) as {
        succeeded: boolean;
        transcript: string;
        detectedLanguage: string;
        errorMessage?: string;
      };
      return {
        succeeded: data.succeeded,
        transcript: data.transcript ?? '',
        detectedLanguage: data.detectedLanguage ?? languageHint,
        error: data.errorMessage,
      };
    }

    let errMsg = `تعذر تفريغ الصوت (${resp.status})`;
    try {
      const d = await resp.json();
      if (d.message) errMsg = d.message;
    } catch {
      // ignore
    }
    return { succeeded: false, transcript: '', detectedLanguage: languageHint, error: errMsg };
  },

  // Phase 2.8: Content Studio, 7-Stage Pipeline, Drag & Drop Calendar, Composio Publishing & Pharos.Bridge
  listContentItems: (slug: string, kind?: string, status?: string) => {
    const params = new URLSearchParams();
    if (kind && kind !== 'All') params.set('kind', kind);
    if (status && status !== 'All') params.set('status', status);
    const qs = params.toString();
    return request<ContentItemSummary[]>(`/api/w/${slug}/content${qs ? `?${qs}` : ''}`);
  },
  createContentItem: (
    slug: string,
    payload: {
      kind: 'Post' | 'Carousel' | 'Reel';
      title: string;
      topic: string;
      targetPlatform: string;
      language?: 'ar' | 'en';
      plannedAt?: string | null;
      autoGenerateDraft?: boolean;
    }
  ) =>
    request<ContentItemDetail>(`/api/w/${slug}/content`, {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  getContentDetail: (slug: string, itemId: string) =>
    request<ContentItemDetail>(`/api/w/${slug}/content/${itemId}`),
  generateContentDraft: (slug: string, itemId: string, language: 'ar' | 'en' = 'ar', ownerFeedbackNote?: string | null) =>
    request<ContentItemDetail>(`/api/w/${slug}/content/${itemId}/generate`, {
      method: 'POST',
      body: JSON.stringify({ language, ownerFeedbackNote: ownerFeedbackNote ?? null }),
    }),
  updateContentVersion: (
    slug: string,
    itemId: string,
    payload: {
      hookText: string;
      scriptOrSlidesJson: string;
      captionText: string;
      hashtagsCsv: string;
      flowVideoPrompt: string | null;
      title?: string;
      topic?: string;
      targetPlatform?: string;
    }
  ) =>
    request<ContentItemDetail>(`/api/w/${slug}/content/${itemId}`, {
      method: 'PUT',
      body: JSON.stringify(payload),
    }),
  uploadContentAsset: async (slug: string, itemId: string, file: File, kind?: string): Promise<ContentItemDetail> => {
    const fd = new FormData();
    fd.append('file', file);
    if (kind) fd.append('kind', kind);
    const resp = await fetch(`/api/w/${slug}/content/${itemId}/assets`, {
      method: 'POST',
      headers: { 'X-PHAROS-CSRF': '1' },
      credentials: 'include',
      body: fd,
    });
    if (!resp.ok) {
      let msg = `تعذّر رفع الملف (${resp.status})`;
      let code = 'UPLOAD_FAILED';
      try {
        const d = await resp.json();
        msg = d.message ?? msg;
        code = d.code ?? code;
      } catch {
        // ignore
      }
      throw new ApiError(resp.status, code, msg);
    }
    return resp.json() as Promise<ContentItemDetail>;
  },
  approveContentItem: (slug: string, itemId: string) =>
    request<ContentItemDetail>(`/api/w/${slug}/content/${itemId}/approve`, { method: 'POST' }),
  rescheduleContentItem: (slug: string, itemId: string, plannedAtIso: string) =>
    request<ContentItemDetail>(`/api/w/${slug}/content/${itemId}/reschedule`, {
      method: 'PATCH',
      body: JSON.stringify({ plannedAt: plannedAtIso }),
    }),
  publishOrScheduleContent: async (
    slug: string,
    itemId: string,
    payload: { accountId: string; scheduledAt?: string | null; publishNow: boolean },
    idempotencyKey?: string
  ): Promise<SchedulePublishResponse> => {
    const headers: Record<string, string> = {
      'Content-Type': 'application/json',
      'X-PHAROS-CSRF': '1',
    };
    if (idempotencyKey) headers['Idempotency-Key'] = idempotencyKey;
    const resp = await fetch(`/api/w/${slug}/content/${itemId}/publish`, {
      method: 'POST',
      headers,
      credentials: 'include',
      body: JSON.stringify(payload),
    });
    if (resp.status === 200 || resp.status === 422) {
      return resp.json() as Promise<SchedulePublishResponse>;
    }
    let code = 'HTTP_ERROR';
    let msg = `خطأ في النشر (${resp.status})`;
    try {
      const d = await resp.json();
      code = d.code ?? code;
      msg = d.message ?? msg;
    } catch {
      // ignore
    }
    throw new ApiError(resp.status, code, msg);
  },
  archiveContentItem: (slug: string, itemId: string) =>
    request<{ archived: boolean }>(`/api/w/${slug}/content/${itemId}/archive`, { method: 'POST' }),
  createBridgeJob: (slug: string, itemId: string, payload: { skillName: string; customPrompt?: string | null; parametersJson?: string | null }) =>
    request<BridgeJobItem>(`/api/w/${slug}/content/${itemId}/bridge-jobs`, {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  approveBridgeJob: (slug: string, jobId: string) =>
    request<BridgeJobItem>(`/api/w/${slug}/content/bridge-jobs/${jobId}/approve`, { method: 'POST' }),
  cancelBridgeJob: (slug: string, jobId: string) =>
    request<BridgeJobItem>(`/api/w/${slug}/content/bridge-jobs/${jobId}/cancel`, { method: 'POST' }),
  getBridgeStatus: () => request<BridgeStatus>('/api/bridge/status'),
  rotateBridgeToken: () => request<BridgeTokenRotated>('/api/bridge/token/rotate', { method: 'POST' }),

  // Phase 2.9: Smart Marketing, MarketingSkills, Egypt Seasonal Calendar & Zero-PII Unified Marketing Hub
  getUnifiedMarketingHub: () => request<UnifiedMarketingHub>('/api/marketing-hub'),
  listMarketingSkills: () => request<MarketingSkillItem[]>('/api/marketing/skills'),
  createMarketingSkill: (payload: {
    slug: string;
    name: string;
    category: string;
    version: string;
    sourceRef: string;
    license: string;
    instructionsMarkdown: string;
  }) => request<MarketingSkillItem>('/api/marketing/skills', { method: 'POST', body: JSON.stringify(payload) }),
  toggleMarketingSkill: (id: string, isActive: boolean) =>
    request<MarketingSkillItem>(`/api/marketing/skills/${id}/toggle`, {
      method: 'PATCH',
      body: JSON.stringify({ isActive }),
    }),
  deleteMarketingSkill: (id: string) =>
    request<{ deleted: boolean }>(`/api/marketing/skills/${id}`, { method: 'DELETE' }),
  listSeasonalEvents: () => request<SeasonalEventItem[]>('/api/marketing/seasons'),
  createSeasonalEvent: (payload: {
    slug?: string | null;
    nameAr: string;
    nameEn: string;
    category: string;
    startsOn: string;
    endsOn: string;
    isDateEstimated: boolean;
    alertDaysBefore: number;
    notesAr: string;
  }) => request<SeasonalEventItem>('/api/marketing/seasons', { method: 'POST', body: JSON.stringify(payload) }),
  updateSeasonalEvent: (
    id: string,
    payload: {
      slug?: string | null;
      nameAr: string;
      nameEn: string;
      category: string;
      startsOn: string;
      endsOn: string;
      isDateEstimated: boolean;
      alertDaysBefore: number;
      notesAr: string;
    }
  ) => request<SeasonalEventItem>(`/api/marketing/seasons/${id}`, { method: 'PUT', body: JSON.stringify(payload) }),
  checkSeasonalAlerts: (force = false) =>
    request<SeasonalAlertCheckResult>(`/api/marketing/seasons/check-alerts?force=${force ? 'true' : 'false'}`, {
      method: 'POST',
    }),
  listWorkspaceMarketingPlans: (slug: string) =>
    request<MarketingPlanItem[]>(`/api/w/${slug}/marketing/plans`),
  generateWorkspaceMarketingPlan: (
    slug: string,
    payload: {
      planType: 'PaidAds' | 'Growth90d' | 'Seasonal';
      targetObjective: string;
      budgetEgp: number;
      seasonalEventId?: string | null;
      skillIds?: string[] | null;
    }
  ) =>
    request<MarketingPlanItem>(`/api/w/${slug}/marketing/plans/generate`, {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  approveWorkspaceMarketingPlan: (slug: string, planId: string) =>
    request<MarketingPlanItem>(`/api/w/${slug}/marketing/plans/${planId}/approve`, { method: 'POST' }),
  archiveWorkspaceMarketingPlan: (slug: string, planId: string) =>
    request<{ archived: boolean }>(`/api/w/${slug}/marketing/plans/${planId}/archive`, { method: 'POST' }),
  listWorkspaceCampaigns: (slug: string) =>
    request<CampaignItem[]>(`/api/w/${slug}/marketing/campaigns`),
  createWorkspaceCampaign: (
    slug: string,
    payload: {
      marketingPlanId?: string | null;
      seasonalEventId?: string | null;
      name: string;
      channel: string;
      objective: string;
      startsOn: string;
      endsOn: string;
      budgetEgp: number;
      creativeAngles?: string[];
      offerDiscountAr: string;
    }
  ) =>
    request<CampaignItem>(`/api/w/${slug}/marketing/campaigns`, {
      method: 'POST',
      body: JSON.stringify(payload),
    }),
  updateWorkspaceCampaign: (
    slug: string,
    campaignId: string,
    payload: {
      name: string;
      channel: string;
      objective: string;
      startsOn: string;
      endsOn: string;
      budgetEgp: number;
      offerDiscountAr: string;
      status: string;
    }
  ) =>
    request<CampaignItem>(`/api/w/${slug}/marketing/campaigns/${campaignId}`, {
      method: 'PUT',
      body: JSON.stringify(payload),
    }),
  deleteWorkspaceCampaign: (slug: string, campaignId: string) =>
    request<{ deleted: boolean }>(`/api/w/${slug}/marketing/campaigns/${campaignId}`, { method: 'DELETE' }),

  // Phase 2.10: ICP Self-Learning Loop & Version Rollback
  getWorkspaceLearningOverview: (slug: string) =>
    request<IcpLearningOverview>(`/api/w/${slug}/learning`),
  evaluateIcpLearning: async (slug: string): Promise<GenerateIcpProposalResponse> => {
    const response = await fetch(`/api/w/${slug}/learning/proposals/evaluate`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-PHAROS-CSRF': '1' },
      credentials: 'include',
    });
    const data = await response.json();
    if (!response.ok && response.status !== 422) {
      throw new ApiError(response.status, data?.code ?? 'HTTP_ERROR', data?.message ?? `خطأ في الاتصال (${response.status})`);
    }
    return data as GenerateIcpProposalResponse;
  },
  approveIcpProposal: (slug: string, proposalId: string) =>
    request<IcpLearningOverview>(`/api/w/${slug}/learning/proposals/${proposalId}/approve`, { method: 'POST' }),
  rejectIcpProposal: (slug: string, proposalId: string) =>
    request<IcpLearningOverview>(`/api/w/${slug}/learning/proposals/${proposalId}/reject`, { method: 'POST' }),
  rollbackIcpVersion: (slug: string, versionId: string) =>
    request<IcpLearningOverview>(`/api/w/${slug}/learning/versions/${versionId}/rollback`, { method: 'POST' }),
};
