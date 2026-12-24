import {
  Activity,
  Ban,
  Bell,
  Briefcase,
  Compass,
  Film,
  Inbox,
  KeyRound,
  LayoutDashboard,
  Link2,
  Mail,
  Megaphone,
  Package,
  Presentation,
  Radar,
  SlidersHorizontal,
  Sparkles,
  Users,
} from 'lucide-react';
import type { ExecutiveOverview } from '../../lib/api';
import type { WsTab } from '../workspaces/WorkspaceDetailPage';

export type Lang = 'ar' | 'en';
export type ScreenKind = 'overview' | 'pipeline' | 'pitches' | 'inbox' | 'pending' | 'marketing-hub' | 'fairouz' | 'suppressions' | 'settings';
export type NavView = { kind: ScreenKind } | { kind: 'workspace'; slug: string; tab: WsTab };

interface Screen {
  kind: ScreenKind;
  /** Short name for the header. */
  title: Record<Lang, string>;
  /** Full name for the side menu and the search. */
  label: Record<Lang, string>;
  icon: typeof Users;
  /** Shown as a link in the desktop header; the rest sit behind its round buttons. */
  primary: boolean;
}

export const SCREENS: Screen[] = [
  { kind: 'overview', title: { ar: 'الرئيسية', en: 'Home' }, label: { ar: 'الرئيسية التنفيذية', en: 'Executive Overview' }, icon: LayoutDashboard, primary: true },
  { kind: 'pipeline', title: { ar: 'الوكلاء', en: 'Agents' }, label: { ar: 'خط الوكلاء الحي (Run Leads)', en: 'Live Agent Pipeline' }, icon: Radar, primary: true },
  { kind: 'pitches', title: { ar: 'العروض', en: 'Pitches' }, label: { ar: 'العروض والإرسال (PDF)', en: 'Pitches & Outreach' }, icon: Presentation, primary: true },
  { kind: 'inbox', title: { ar: 'الرسائل', en: 'Inbox' }, label: { ar: 'صندوق الرسائل (Inbox)', en: 'Unified Inbox' }, icon: Inbox, primary: true },
  { kind: 'pending', title: { ar: 'القرارات', en: 'Decisions' }, label: { ar: 'بانتظار قرارك (≤50%)', en: 'Pending Decisions' }, icon: Bell, primary: true },
  { kind: 'marketing-hub', title: { ar: 'التسويق', en: 'Marketing' }, label: { ar: 'Marketing Hub', en: 'Marketing Hub' }, icon: Compass, primary: true },
  { kind: 'fairouz', title: { ar: 'مراقبة فيروز', en: 'Fairouz' }, label: { ar: 'مراقبة وامتحان فيروز', en: 'Fairouz Monitor' }, icon: Activity, primary: false },
  { kind: 'suppressions', title: { ar: 'قائمة المنع', en: 'Suppressions' }, label: { ar: 'قائمة المنع (PDPL)', en: 'Suppressions' }, icon: Ban, primary: false },
  { kind: 'settings', title: { ar: 'الإعدادات', en: 'Settings' }, label: { ar: 'الإعدادات والخزنة', en: 'Settings & Vault' }, icon: KeyRound, primary: false },
];

export const WORKSPACE_TABS: Array<{ key: WsTab; label: Record<Lang, string>; icon: typeof Users }> = [
  { key: 'leads', label: { ar: 'الـ Leads', en: 'Leads' }, icon: Users },
  { key: 'emails', label: { ar: 'حملة الإيميلات', en: 'Email Campaign' }, icon: Mail },
  { key: 'pitches', label: { ar: 'العروض التقديمية', en: 'Pitches' }, icon: Presentation },
  { key: 'deals', label: { ar: 'الصفقات', en: 'Deals' }, icon: Briefcase },
  { key: 'content', label: { ar: 'استوديو المحتوى', en: 'Content Studio' }, icon: Film },
  { key: 'marketing', label: { ar: 'التسويق الذكي', en: 'Marketing' }, icon: Megaphone },
  { key: 'connections', label: { ar: 'السوشيال والحسابات', en: 'Social & Accounts' }, icon: Link2 },
  { key: 'catalog', label: { ar: 'الخدمات', en: 'Catalog' }, icon: Package },
  { key: 'overview', label: { ar: 'ICP والمصادر', en: 'ICP' }, icon: Sparkles },
  { key: 'settings', label: { ar: 'الإعدادات', en: 'Settings' }, icon: SlidersHorizontal },
];

/** The email campaign belongs to YallaBroker only. */
export const workspaceTabs = (slug: string) => WORKSPACE_TABS.filter((tab) => tab.key !== 'emails' || slug === 'yallabroker');

export function screenBadge(kind: ScreenKind, overview: ExecutiveOverview | null) {
  if (kind === 'inbox') return overview?.unreadInboxCount ?? 0;
  if (kind === 'pending') return overview?.pendingOwnerDecisionsCount ?? 0;
  return 0;
}

/** Everything the headers and the side menu need from the app. */
export interface ShellProps {
  view: NavView;
  lang: Lang;
  isDark: boolean;
  overview: ExecutiveOverview | null;
  connected: boolean;
  listening: boolean;
  onNavigate: (view: NavView) => void;
  onToggleMic: () => void;
  onToggleTheme: () => void;
  onToggleLang: () => void;
  onToggleKillSwitch: () => void;
  onLogout: () => void;
}
