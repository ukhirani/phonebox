/* Dynamic color: builds the M3 scheme (material-color-utilities) from a seed and writes the --md-* roles.
   Seed priority: album art of the playing track (panel's --ambient) > desktop wallpaper (agent) > stylesheet default.
   Shared by the phone panel (always dark) and the settings page (follows the system scheme). */
(() => {
  const root = document.documentElement;
  const PANEL = !!document.getElementById('pager');
  const API = PANEL ? '/agent/api' : '/api';
  const dark = () => PANEL || matchMedia('(prefers-color-scheme: dark)').matches;

  // Palettes come from material-color-utilities (HCT + tonal palettes), bundled in mcu.js.
  const { Hct, SchemeTonalSpot, SchemeContent, TonalPalette, argbFromRgb, MaterialDynamicColors } = window.MCU;
  const hex6 = (argb) => '#' + (argb & 0xffffff).toString(16).padStart(6, '0');

  function scheme(seed) {
    const src = Hct.fromInt(argbFromRgb(...seed));
    // the panel is monotone: every surface and text tone comes from the seed's own palettes (like the Claude cards)
    if (PANEL) {
      const s = new SchemeContent(src, true, 0), P = s.primaryPalette, S = TonalPalette.fromHueAndChroma(src.hue, Math.min(22, Math.max(4, src.chroma * .3)));
      const t = (pal, n) => hex6(pal.tone(n));
      return {
        '--md-primary': t(P, 85), '--md-on-primary': t(P, 20),
        '--md-primary-container': t(P, 45), '--md-on-primary-container': t(P, 95),
        '--md-secondary': t(S, 85), '--md-secondary-container': t(S, 40),
        '--md-on-secondary-container': t(S, 95),
        '--md-tertiary': t(S, 85), '--md-tertiary-container': t(P, 45),
        '--md-on-tertiary-container': t(S, 95),
        '--md-surface': t(S, 18), '--md-surface-low': t(S, 22), '--md-surface-container': t(S, 26),
        '--md-surface-high': t(S, 31), '--md-surface-highest': t(S, 36),
        '--md-on-surface': t(S, 95), '--md-on-surface-variant': t(S, 80),
        '--md-outline': t(S, 65), '--md-outline-variant': t(S, 40),
      };
    }
    const s = new SchemeTonalSpot(src, dark(), 0), m = new MaterialDynamicColors();
    const c = (n) => hex6(m[n]().getArgb(s));
    return {
      '--md-primary': c('primary'), '--md-on-primary': c('onPrimary'),
      '--md-primary-container': c('primaryContainer'), '--md-on-primary-container': c('onPrimaryContainer'),
      '--md-secondary': c('secondary'), '--md-secondary-container': c('secondaryContainer'),
      '--md-on-secondary-container': c('onSecondaryContainer'),
      '--md-tertiary': c('tertiary'), '--md-tertiary-container': c('tertiaryContainer'),
      '--md-on-tertiary-container': c('onTertiaryContainer'),
      '--md-surface': c('surface'), '--md-surface-low': c('surfaceContainerLow'), '--md-surface-container': c('surfaceContainer'),
      '--md-surface-high': c('surfaceContainerHigh'), '--md-surface-highest': c('surfaceContainerHighest'),
      '--md-on-surface': c('onSurface'), '--md-on-surface-variant': c('onSurfaceVariant'),
      '--md-outline': c('outline'), '--md-outline-variant': c('outlineVariant'),
    };
  }

  let ready = false;
  function register(names) {
    if (ready) return;
    ready = true;
    try { names.forEach((n) => CSS.registerProperty({ name: n, syntax: '<color>', inherits: true, initialValue: 'transparent' })); } catch (_) {}
    root.style.transition = names.map((n) => `${n} 900ms cubic-bezier(.31,.94,.34,1)`).join(',');
  }

  let seed = null, key = '';
  function apply() {
    if (!seed) return;
    const k = seed.join() + dark();
    if (k === key) return;
    key = k;
    const s = scheme(seed);
    register(Object.keys(s));
    for (const [n, v] of Object.entries(s)) root.style.setProperty(n, v);
  }

  // ---- seed sources
  let wall = null, art = null;
  const triple = (s) => { const m = /(\d+)\D+(\d+)\D+(\d+)/.exec(s || ''); return m ? [+m[1], +m[2], +m[3]] : null; };
  const hex = (s) => { const m = /^#?([0-9a-f]{6})$/i.exec(s || ''); if (!m) return null; const n = parseInt(m[1], 16); return [n >> 16, (n >> 8) & 255, n & 255]; };

  function readArt() {
    if (!PANEL) return null;
    const amb = triple(root.style.getPropertyValue('--ambient')), acc = triple(root.style.getPropertyValue('--accent'));
    // --ambient equals --accent when nothing is playing (or art tint is off)
    return amb && acc && amb.join() !== acc.join() ? amb : null;
  }
  function pick() {
    art = readArt();
    const next = art || wall || (PANEL ? triple(root.style.getPropertyValue('--accent')) : null);
    if (next) { seed = next; apply(); }
  }

  async function loadWall() {
    try {
      const r = await fetch(API + '/wallpaper-color', { cache: 'no-store', headers: { 'X-PhoneBox-Panel': '1' } });
      wall = hex((await r.json()).color);
    } catch (_) {}
    pick();
  }

  new MutationObserver(() => { if (PANEL) pick(); }).observe(root, { attributes: true, attributeFilter: ['style'] });
  if (!PANEL) matchMedia('(prefers-color-scheme: dark)').addEventListener('change', () => { key = ''; apply(); });
  loadWall();
  setInterval(loadWall, 10 * 60 * 1000);
})();
