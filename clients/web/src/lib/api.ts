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
  workspaces: WorkspaceSummary[];
  recentAuditLogs: AuditLogItem[];
  generatedAtUtc: string;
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

export interface LiveOpsAlert {
  severity: 'info' | 'warning' | 'critical';
  type: string;
  messageAr: string;
  workspaceId: string | null;
  occurredAt: string;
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

async function request<T>(path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers);
  if (!headers.has('Content-Type') && init.body) {
    headers.set('Content-Type', 'application/json');
  }
  headers.set('X-PHAROS-CSRF', '1');

  const response = await fetch(path, {
    ...init,
    headers,
    credentials: 'include',
  });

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

export const api = {
  // Auth & 2FA
  bootstrap: () => request<AuthBootstrap>('/api/auth/bootstrap'),
  setupOwner: (payload: { email: string; displayName: string; password: string }) =>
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
    }
  ) => request<ConnectedAccount>(`/api/w/${slug}/accounts`, { method: 'POST', body: JSON.stringify(payload) }),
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
};
