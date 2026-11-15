/* Dynamic color: builds the M3 tonal palette (OKLCH) from a seed and writes the --md-* roles.
   Seed priority: album art of the playing track (panel's --ambient) > desktop wallpaper (agent) > stylesheet default.
   Shared by the phone panel (always dark) and the settings page (follows the system scheme). */
(() => {
  const root = document.documentElement;
  const PANEL = !!document.getElementById('pager');
  const API = PANEL ? '/agent/api' : '/api';
  const dark = () => PANEL || matchMedia('(prefers-color-scheme: dark)').matches;

  // sRGB -> OKLab -> hue / chroma
  const lin = (v) => { v /= 255; return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4; };
  function hueChroma(r, g, b) {
    [r, g, b] = [lin(r), lin(g), lin(b)];
    const l = Math.cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
    const m = Math.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
    const s = Math.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
    const A = 1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s;
    const B = 0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s;
    return { h: (Math.atan2(B, A) * 180 / Math.PI + 360) % 360, c: Math.hypot(A, B) };
  }

  const ok = (L, C, H) => `oklch(${L} ${C.toFixed(4)} ${H.toFixed(1)})`;
  const clamp = (v, a, b) => Math.min(b, Math.max(a, v));

  function scheme(seed) {
    const { h, c } = hueChroma(...seed);
    const cp = clamp(c, 0.09, 0.17), cs = cp * 0.35, ct = cp * 0.55, th = (h + 60) % 360, cn = 0.012;
    const d = dark();
    const T = d
      ? { p: .80, onP: .28, pc: .38, onPc: .92, s: .80, sc: .34, onSc: .92, tc: .36, onTc: .92,
          sf: .16, low: .19, cont: .215, high: .25, highest: .285, on: .92, onv: .83, out: .65, outv: .40 }
      : { p: .46, onP: .99, pc: .91, onPc: .26, s: .46, sc: .91, onSc: .26, tc: .91, onTc: .26,
          sf: .985, low: .965, cont: .945, high: .925, highest: .905, on: .22, onv: .40, out: .55, outv: .82 };
    return {
      '--md-primary': ok(T.p, cp, h), '--md-on-primary': ok(T.onP, cp * .6, h),
      '--md-primary-container': ok(T.pc, cp * .85, h), '--md-on-primary-container': ok(T.onPc, cp * .5, h),
      '--md-secondary': ok(T.s, cs, h), '--md-secondary-container': ok(T.sc, cs, h),
      '--md-on-secondary-container': ok(T.onSc, cs * .6, h),
      '--md-tertiary': ok(T.s, ct, th), '--md-tertiary-container': ok(T.tc, ct, th),
      '--md-on-tertiary-container': ok(T.onTc, ct * .6, th),
      '--md-surface': ok(T.sf, cn, h), '--md-surface-low': ok(T.low, cn, h), '--md-surface-container': ok(T.cont, cn, h),
      '--md-surface-high': ok(T.high, cn * 1.2, h), '--md-surface-highest': ok(T.highest, cn * 1.4, h),
      '--md-on-surface': ok(T.on, cn, h), '--md-on-surface-variant': ok(T.onv, cn * 1.6, h),
      '--md-outline': ok(T.out, cn * 1.6, h), '--md-outline-variant': ok(T.outv, cn * 1.6, h),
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
