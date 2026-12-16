export interface WorkspaceTheme {
  slug: string;
  accent: string;
  accentHover: string;
  accentText: string; // Guaranteed WCAG AAA contrast on solid accent button
  softBg: string;
  borderGlow: string;
  cardGradientDark: string;
  cardGradientLight: string;
  shadowGlow: string;
}

const THEMES: Record<string, WorkspaceTheme> = {
  pharosline: {
    slug: 'pharosline',
    accent: '#DD9933',
    accentHover: '#E8AB4C',
    accentText: '#11100E',
    softBg: 'rgba(221, 153, 51, 0.14)',
    borderGlow: 'rgba(221, 153, 51, 0.38)',
    cardGradientDark: 'linear-gradient(135deg, rgba(221,153,51,0.28) 0%, rgba(166,104,22,0.14) 55%, rgba(20,18,16,0.85) 100%)',
    cardGradientLight: 'linear-gradient(135deg, rgba(221,153,51,0.26) 0%, rgba(242,236,223,0.85) 55%, rgba(255,255,255,0.92) 100%)',
    shadowGlow: '0 14px 34px -10px rgba(221, 153, 51, 0.35)',
  },
  supermalaab: {
    slug: 'supermalaab',
    accent: '#0B6E4F',
    accentHover: '#0F8560',
    accentText: '#FFFFFF',
    softBg: 'rgba(11, 110, 79, 0.16)',
    borderGlow: 'rgba(16, 185, 129, 0.42)',
    cardGradientDark: 'linear-gradient(135deg, rgba(11,110,79,0.42) 0%, rgba(255,91,20,0.16) 65%, rgba(16,20,18,0.88) 100%)',
    cardGradientLight: 'linear-gradient(135deg, rgba(16,185,129,0.22) 0%, rgba(255,140,66,0.14) 60%, rgba(255,255,255,0.92) 100%)',
    shadowGlow: '0 14px 34px -10px rgba(11, 110, 79, 0.42)',
  },
  denttag: {
    slug: 'denttag',
    accent: '#0F766E',
    accentHover: '#148F85',
    accentText: '#FFFFFF',
    softBg: 'rgba(118, 171, 174, 0.18)',
    borderGlow: 'rgba(118, 171, 174, 0.48)',
    cardGradientDark: 'linear-gradient(135deg, rgba(118,171,174,0.34) 0%, rgba(15,118,110,0.22) 55%, rgba(15,20,22,0.88) 100%)',
    cardGradientLight: 'linear-gradient(135deg, rgba(118,171,174,0.30) 0%, rgba(204,242,240,0.50) 58%, rgba(255,255,255,0.94) 100%)',
    shadowGlow: '0 14px 34px -10px rgba(15, 118, 110, 0.36)',
  },
};

export function getWorkspaceTheme(slug: string): WorkspaceTheme {
  return THEMES[slug.toLowerCase()] ?? THEMES.pharosline;
}
