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
  workspaces: WorkspaceSummary[];
  recentAuditLogs: AuditLogItem[];
  generatedAtUtc: string;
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
};
