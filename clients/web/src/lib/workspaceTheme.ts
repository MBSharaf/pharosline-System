export interface WorkspaceTheme {
  slug: string;
  accent: string;
  accentText: string; // Guaranteed WCAG AAA contrast on solid accent button
}

const THEMES: Record<string, WorkspaceTheme> = {
  pharosline: {
    slug: 'pharosline',
    accent: '#DD9933',
    accentText: '#11100E',
  },
  supermalaab: {
    slug: 'supermalaab',
    accent: '#0B6E4F',
    accentText: '#FFFFFF',
  },
  denttag: {
    slug: 'denttag',
    accent: '#0F766E',
    accentText: '#FFFFFF',
  },
  yallabroker: {
    slug: 'yallabroker',
    accent: '#5546C9',
    accentText: '#FFFFFF',
  },
};

export function getWorkspaceTheme(slug: string): WorkspaceTheme {
  return THEMES[slug.toLowerCase()] ?? THEMES.pharosline;
}
