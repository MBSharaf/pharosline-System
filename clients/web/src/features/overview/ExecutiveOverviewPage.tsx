import { Activity, ArrowUpLeft, Briefcase, CheckCircle2, ShieldAlert, Sparkles, Users, Wallet } from 'lucide-react';
import { GlassCard, StatusBadge } from '../../components/ui/GlassPrimitives';
import type { ExecutiveOverview, LiveOpsAlert } from '../../lib/api';
import type { WsTab } from '../workspaces/WorkspaceDetailPage';

interface ExecutiveOverviewPageProps {
  overview: ExecutiveOverview;
  liveAlerts: LiveOpsAlert[];
  onSelectWorkspace: (slug: string, tab?: WsTab) => void;
  onOpenVault: () => void;
  onToggleGlobalKillSwitch: () => void;
}

export function ExecutiveOverviewPage({
  overview,
  liveAlerts,
  onSelectWorkspace,
  onOpenVault,
  onToggleGlobalKillSwitch,
}: ExecutiveOverviewPageProps) {
  return (
    <div className="space-y-6">
      {/* Hero Bento Card (Inspired by Ref-3 Dark Bento + Ref-2 Glass Header in PHAROSLINE Ink & Amber) */}
      <div className="grid grid-cols-1 gap-4 xl:grid-cols-12">
        <GlassCard strong className="xl:col-span-8">
          <div className="flex flex-col justify-between gap-5 sm:flex-row sm:items-center">
            <div>
              <div className="mb-2 inline-flex items-center gap-2 rounded-full border border-[var(--pharos-amber)]/35 bg-[var(--pharos-amber-soft)] px-3 py-1 text-xs font-bold text-[var(--pharos-amber)]">
                <Sparkles className="h-3.5 w-3.5" />
                <span>المرحلة 2.2 نشطة (CRM + Leads + Kanban) · المعمارية المجانية ($0)</span>
              </div>
              <h2 className="text-2xl font-extrabold sm:text-3xl">مركز قيادة PHAROSLINE Dashboards</h2>
              <p className="mt-1.5 max-w-2xl text-sm text-[var(--text-secondary)]">
                ثلاث مساحات عمل معزولة على مستوى قاعدة البيانات والـ API ومفاتيح Composio، مع حماية قانونية مدمجة وسجل تدقيق لحظي.
              </p>
            </div>

            <div className="flex shrink-0 flex-wrap gap-2.5">
              <button
                onClick={onOpenVault}
                className="rounded-2xl bg-[var(--pharos-amber)] px-4 py-2.5 text-sm font-bold text-[#121110] shadow-md transition hover:brightness-110"
              >
                إدارة المفاتيح والخزنة
              </button>
              <button
                onClick={onToggleGlobalKillSwitch}
                className={`flex items-center gap-2 rounded-2xl border px-4 py-2.5 text-sm font-bold transition ${
                  overview.globalSendingPaused
                    ? 'border-red-500/50 bg-red-500/20 text-red-300'
                    : 'border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] text-[var(--text-primary)] hover:border-red-500/40'
                }`}
              >
                <ShieldAlert className="h-4 w-4" />
                {overview.globalSendingPaused ? 'إيقاف الطوارئ العام: مُفعَّل' : 'زر إيقاف الطوارئ العام'}
              </button>
            </div>
          </div>

          <div className="mt-6 grid grid-cols-2 gap-3 sm:grid-cols-4">
            <div className="glass-pill rounded-2xl p-3.5">
              <div className="flex items-center justify-between text-xs text-[var(--text-secondary)]">
                <span>إجمالي الـ Leads</span>
                <Users className="h-4 w-4 text-[var(--pharos-amber)]" />
              </div>
              <div className="ltr-value mt-2 text-2xl font-extrabold">{overview.totalLeadsCount}</div>
            </div>
            <div className="glass-pill rounded-2xl p-3.5">
              <div className="flex items-center justify-between text-xs text-[var(--text-secondary)]">
                <span>الصفقات المفتوحة</span>
                <Briefcase className="h-4 w-4 text-emerald-400" />
              </div>
              <div className="ltr-value mt-2 text-2xl font-extrabold">{overview.openDealsCount}</div>
              <div className="ltr-value text-[10px] text-[var(--text-muted)]">
                {overview.openPipelineValueEgp.toLocaleString()} EGP
              </div>
            </div>
            <div className="glass-pill rounded-2xl p-3.5">
              <div className="flex items-center justify-between text-xs text-[var(--text-secondary)]">
                <span>الحسابات والمنصات</span>
                <CheckCircle2 className="h-4 w-4 text-[var(--ai-cyan)]" />
              </div>
              <div className="ltr-value mt-2 text-2xl font-extrabold">{overview.connectedPlatformsCount}</div>
              <div className="ltr-value text-[10px] text-[var(--text-muted)]">
                Keys: {overview.configuredCredentialsCount} · Blocked: {overview.globalSuppressionsCount}
              </div>
            </div>
            <div className="glass-pill rounded-2xl p-3.5">
              <div className="flex items-center justify-between text-xs text-[var(--text-secondary)]">
                <span>التكلفة التشغيلية</span>
                <Wallet className="h-4 w-4 text-[var(--pharos-amber)]" />
              </div>
              <div className="ltr-value mt-2 text-2xl font-extrabold text-emerald-400">$0</div>
              <div className="text-[10px] text-[var(--text-muted)]">متابعات متأخرة: {overview.overdueFollowUpsCount}</div>
            </div>
          </div>
        </GlassCard>

        {/* Live SignalR & AI Readiness Card */}
        <GlassCard className="flex flex-col justify-between xl:col-span-4">
          <div className="flex items-center justify-between">
            <div className="flex items-center gap-2">
              <span className="ai-pulse-ring flex h-9 w-9 items-center justify-center rounded-2xl bg-[var(--ai-cyan)]/15 text-[var(--ai-cyan)]">
                <Activity className="h-4 w-4" />
              </span>
              <div>
                <h3 className="text-sm font-bold">التنبيهات الحية (SignalR)</h3>
                <p className="text-[11px] text-[var(--text-muted)]">السيان مخصص لنشاط الـ AI والحالة الحية فقط</p>
              </div>
            </div>
            <StatusBadge status="Healthy" label="حي" />
          </div>

          <div className="my-4 space-y-2">
            {liveAlerts.length === 0 ? (
              <div className="rounded-2xl border border-dashed border-[var(--glass-border)] p-4 text-center text-xs text-[var(--text-muted)]">
                النظام هادئ ولا توجد تنبيهات طوارئ حالياً. جرّب تبديل زر الطوارئ لمشاهدة البث اللحظي عبر SignalR.
              </div>
            ) : (
              liveAlerts.slice(0, 3).map((a, idx) => (
                <div
                  key={`${a.occurredAt}-${idx}`}
                  className="rounded-2xl border border-[var(--glass-border)] bg-[var(--glass-surface-subtle)] p-3 text-xs"
                >
                  <div className="flex items-center justify-between">
                    <span className="font-bold">{a.type}</span>
                    <StatusBadge status={a.severity} />
                  </div>
                  <p className="mt-1 text-[var(--text-secondary)]">{a.messageAr}</p>
                </div>
              ))
            )}
          </div>

          <div className="flex items-center justify-between border-t border-[var(--glass-border)] pt-3 text-[11px] text-[var(--text-muted)]">
            <span>قريباً في 2.3: زر Run Leads المتوازي</span>
            <span className="ltr-value">3 Isolated Agents</span>
          </div>
        </GlassCard>
      </div>

      {/* 3 Isolated Workspace Cards (Ref-2 Company Cards + Ref-4 Side Strip) */}
      <div>
        <div className="mb-3 flex items-center justify-between">
          <h3 className="text-lg font-bold">مساحات العمل المعزولة</h3>
          <span className="text-xs text-[var(--text-secondary)]">
            عزل كامل للبيانات ومفاتيح Composio وحسابات السوشيال لكل مشروع
          </span>
        </div>

        <div className="grid grid-cols-1 gap-4 md:grid-cols-3">
          {overview.workspaces.map((ws) => (
            <GlassCard
              key={ws.id}
              accentColor={ws.accentHex}
              onClick={() => onSelectWorkspace(ws.slug)}
              className="ps-6"
            >
              <div className="flex items-start justify-between gap-2">
                <div>
                  <span
                    className="ltr-value inline-block rounded-full px-2.5 py-0.5 text-[11px] font-bold"
                    style={{ backgroundColor: `${ws.accentHex}22`, color: ws.accentHex }}
                  >
                    /{ws.slug}
                  </span>
                  <h4 className="mt-2 text-lg font-extrabold">{ws.nameAr}</h4>
                  <p className="mt-1 text-xs leading-relaxed text-[var(--text-secondary)]">{ws.descriptionAr}</p>
                </div>
                <ArrowUpLeft className="h-5 w-5 shrink-0 text-[var(--text-muted)]" />
              </div>

              <div className="mt-4 flex flex-wrap gap-2">
                <StatusBadge
                  status={ws.sendingPaused ? 'Paused' : 'Ready'}
                  label={ws.sendingPaused ? 'متوقف مؤقتاً' : 'جاهز للتشغيل'}
                />
                <StatusBadge
                  status={ws.approvalRequired ? 'Connected' : 'Warning'}
                  label={ws.approvalRequired ? 'بموافقة المالك' : 'تلقائي'}
                />
              </div>

              <div className="mt-4 grid grid-cols-3 gap-2 border-t border-[var(--glass-border)] pt-3 text-center">
                <div>
                  <div className="ltr-value text-sm font-extrabold">{ws.leadsCount}</div>
                  <div className="text-[10px] text-[var(--text-muted)]">Leads</div>
                </div>
                <div>
                  <div className="ltr-value text-sm font-extrabold">{ws.openDealsCount}</div>
                  <div className="text-[10px] text-[var(--text-muted)]">صفقات</div>
                </div>
                <div>
                  <div className="ltr-value text-sm font-extrabold">{ws.connectedAccountsCount}</div>
                  <div className="text-[10px] text-[var(--text-muted)]">حسابات سوشيال</div>
                </div>
              </div>

              <div className="mt-3 flex flex-wrap gap-1.5" onClick={(e) => e.stopPropagation()}>
                <button
                  onClick={() => onSelectWorkspace(ws.slug, 'leads')}
                  className="glass-pill flex-1 rounded-xl py-1.5 text-[11px] font-bold hover:border-[var(--pharos-amber)]"
                >
                  الـ Leads
                </button>
                <button
                  onClick={() => onSelectWorkspace(ws.slug, 'deals')}
                  className="glass-pill flex-1 rounded-xl py-1.5 text-[11px] font-bold hover:border-[var(--pharos-amber)]"
                >
                  الصفقات
                </button>
                <button
                  onClick={() => onSelectWorkspace(ws.slug, 'connections')}
                  className="glass-pill flex-1 rounded-xl py-1.5 text-[11px] font-bold hover:border-[var(--pharos-amber)]"
                >
                  السوشيال والحسابات
                </button>
              </div>
            </GlassCard>
          ))}
        </div>
      </div>

      {/* Immutable Audit Log */}
      <GlassCard>
        <div className="mb-4 flex items-center justify-between">
          <div>
            <h3 className="text-base font-bold">سجل التدقيق الأمني (Immutable Audit Log)</h3>
            <p className="text-xs text-[var(--text-muted)]">
              يُسجِّل كل تغيير حساس أو دخول أو حفظ مفتاح مع حجب تلقائي لأي أسرار أو كلمات مرور.
            </p>
          </div>
          <span className="ltr-value text-xs text-[var(--text-muted)]">{overview.recentAuditLogs.length} events</span>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-start text-xs">
            <thead>
              <tr className="border-b border-[var(--glass-border)] text-[var(--text-muted)]">
                <th className="py-2.5 text-start font-semibold">الإجراء</th>
                <th className="py-2.5 text-start font-semibold">الفاعل</th>
                <th className="py-2.5 text-start font-semibold">الهدف</th>
                <th className="py-2.5 text-start font-semibold">التوقيت (UTC)</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[var(--glass-border)]">
              {overview.recentAuditLogs.map((log) => (
                <tr key={log.id} className="hover:bg-[var(--glass-surface-subtle)]">
                  <td className="ltr-value py-2.5 font-semibold text-[var(--pharos-amber)]">{log.action}</td>
                  <td className="ltr-value py-2.5 text-[var(--text-secondary)]">{log.actor}</td>
                  <td className="ltr-value py-2.5 text-[var(--text-muted)]">{log.targetType}</td>
                  <td className="ltr-value py-2.5 text-[var(--text-muted)]">
                    {new Date(log.createdAt).toLocaleString('en-GB', { hour12: false })}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </GlassCard>
    </div>
  );
}
