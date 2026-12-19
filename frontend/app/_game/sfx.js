// Game sounds, made in code with the Web Audio API: no sound files to download.
// The on/off switch and volume are kept on this device (localStorage), since speakers differ per device.
// Browsers only allow sound after the player has touched the page, so the audio starts on the first tap.

const PREF_KEY = "runeduel.sound";
let ctx = null;
let master = null;
let noiseBuffer = null;
let prefs = { on: true, volume: 0.7 };

if (typeof window !== "undefined") {
  try { prefs = { ...prefs, ...JSON.parse(localStorage.getItem(PREF_KEY) || "{}") }; } catch { /* keep defaults */ }
  const unlock = () => { ensure(); if (ctx?.state === "suspended") ctx.resume().catch(() => {}); };
  window.addEventListener("pointerdown", unlock, { passive: true });
  window.addEventListener("keydown", unlock);
}

export function soundPrefs() { return { ...prefs }; }

export function setSoundPrefs(next) {
  prefs = { ...prefs, ...next };
  try { localStorage.setItem(PREF_KEY, JSON.stringify(prefs)); } catch { /* private mode */ }
  if (master) master.gain.value = prefs.on ? prefs.volume : 0;
}

function ensure() {
  if (ctx || typeof window === "undefined") return ctx;
  const Ctx = window.AudioContext || window.webkitAudioContext;
  if (!Ctx) return null;
  ctx = new Ctx();
  master = ctx.createGain();
  master.gain.value = prefs.on ? prefs.volume : 0;
  // A gentle limiter so stacked sounds never clip.
  const limiter = ctx.createDynamicsCompressor();
  limiter.threshold.value = -10;
  limiter.ratio.value = 8;
  master.connect(limiter).connect(ctx.destination);
  noiseBuffer = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
  const data = noiseBuffer.getChannelData(0);
  for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
  return ctx;
}

// Every sound is a short sequence of tones and noise bursts; `at` is seconds from now.
function ready() {
  if (!prefs.on || prefs.volume <= 0) return null;
  const c = ensure();
  if (!c || c.state !== "running") return null;
  return c;
}

function tone(c, { at = 0, freq = 440, to, type = "sine", dur = 0.2, gain = 0.2, attack = 0.005, filter }) {
  const t = c.currentTime + at;
  const osc = c.createOscillator();
  osc.type = type;
  osc.frequency.setValueAtTime(freq, t);
  if (to) osc.frequency.exponentialRampToValueAtTime(Math.max(20, to), t + dur);
  const g = c.createGain();
  g.gain.setValueAtTime(0.0001, t);
  g.gain.exponentialRampToValueAtTime(gain, t + attack);
  g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  let node = osc.connect(g);
  if (filter) { const f = c.createBiquadFilter(); f.type = "lowpass"; f.frequency.value = filter; node = node.connect(f); }
  node.connect(master);
  osc.start(t);
  osc.stop(t + dur + 0.05);
}

function noise(c, { at = 0, dur = 0.15, gain = 0.2, type = "lowpass", freq = 1200, to, q = 0.8, attack = 0.003 }) {
  const t = c.currentTime + at;
  const src = c.createBufferSource();
  src.buffer = noiseBuffer;
  src.loop = true;
  const f = c.createBiquadFilter();
  f.type = type;
  f.Q.value = q;
  f.frequency.setValueAtTime(freq, t);
  if (to) f.frequency.exponentialRampToValueAtTime(to, t + dur);
  const g = c.createGain();
  g.gain.setValueAtTime(0.0001, t);
  g.gain.exponentialRampToValueAtTime(gain, t + attack);
  g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
  src.connect(f).connect(g).connect(master);
  src.start(t, Math.random() * 0.5);
  src.stop(t + dur + 0.05);
}

const play = (fn) => (...args) => { const c = ready(); if (c) fn(c, ...args); };

export const sfx = {
  // A soft click for buttons and the ring.
  tap: play((c) => { tone(c, { freq: 720, to: 480, dur: 0.07, gain: 0.12, type: "triangle" }); }),
  // A state sealed: a short rising two-note chime.
  seal: play((c) => {
    tone(c, { freq: 523, dur: 0.18, gain: 0.12, type: "triangle" });
    tone(c, { at: 0.07, freq: 784, dur: 0.3, gain: 0.12, type: "triangle" });
  }),
  // Dice tumbling: a run of small wooden knocks.
  roll: play((c) => {
    let at = 0;
    for (let i = 0; i < 7; i++) {
      at += 0.04 + Math.random() * 0.07;
      noise(c, { at, dur: 0.05, gain: 0.16 - i * 0.012, type: "bandpass", freq: 1800 + Math.random() * 1400, q: 3 });
      tone(c, { at, freq: 260 + Math.random() * 120, dur: 0.05, gain: 0.05, type: "square", filter: 900 });
    }
  }),
  // Dice landing: a firm knock on the table.
  land: play((c) => {
    tone(c, { freq: 180, to: 70, dur: 0.12, gain: 0.25 });
    noise(c, { dur: 0.07, gain: 0.14, type: "bandpass", freq: 1400, q: 2 });
  }),
  // Both states fly in.
  whoosh: play((c) => { noise(c, { dur: 0.32, gain: 0.16, type: "bandpass", freq: 400, to: 2600, q: 1.2, attack: 0.18 }); }),
  // The two states meet.
  slam: play((c) => {
    tone(c, { freq: 110, to: 38, dur: 0.45, gain: 0.5 });
    noise(c, { dur: 0.35, gain: 0.32, freq: 2400, to: 300 });
    tone(c, { freq: 1320, to: 1250, dur: 0.6, gain: 0.05, type: "triangle" });
  }),
  // Your state won the clash.
  clashWon: play((c) => {
    [523, 659, 784, 1047].forEach((f, i) => tone(c, { at: i * 0.06, freq: f, dur: 0.35, gain: 0.1, type: "triangle" }));
  }),
  // Your state lost the clash.
  clashLost: play((c) => {
    tone(c, { freq: 392, to: 196, dur: 0.5, gain: 0.12, type: "sawtooth", filter: 1100 });
    tone(c, { at: 0.08, freq: 370, to: 185, dur: 0.5, gain: 0.08, type: "sawtooth", filter: 900 });
  }),
  // Same state on both sides: a ringing standoff.
  clashEven: play((c) => {
    tone(c, { freq: 660, dur: 0.7, gain: 0.08 });
    tone(c, { freq: 667, dur: 0.7, gain: 0.08 });
  }),
  // A class's spell leaving the caster.
  cast: play((c, cls) => {
    const k = String(cls || "").toLowerCase();
    if (k === "flamecaller") {
      noise(c, { dur: 0.45, gain: 0.26, type: "bandpass", freq: 300, to: 1800, q: 0.7, attack: 0.06 });
      tone(c, { freq: 90, to: 160, dur: 0.4, gain: 0.12, type: "sawtooth", filter: 400 });
    } else if (k === "frostwarden") {
      [2093, 2637, 3136, 2349].forEach((f, i) => tone(c, { at: i * 0.045, freq: f, dur: 0.25, gain: 0.05 }));
      noise(c, { dur: 0.3, gain: 0.08, type: "highpass", freq: 5000 });
    } else if (k === "fateweaver") {
      tone(c, { freq: 330, to: 660, dur: 0.4, gain: 0.1, type: "triangle" });
      tone(c, { freq: 333, to: 990, dur: 0.45, gain: 0.07 });
    } else {
      tone(c, { freq: 70, to: 45, dur: 0.6, gain: 0.25, type: "sawtooth", filter: 300 });
      noise(c, { dur: 0.5, gain: 0.08, type: "bandpass", freq: 600, to: 200, q: 4 });
    }
  }),
  // A spell landing on a mage; stronger hits are heavier.
  hit: play((c, amount = 3) => {
    const big = amount >= 6;
    tone(c, { freq: big ? 150 : 200, to: 40, dur: big ? 0.4 : 0.22, gain: big ? 0.55 : 0.35 });
    noise(c, { dur: big ? 0.3 : 0.16, gain: big ? 0.35 : 0.22, freq: 3500, to: 400 });
    if (big) noise(c, { at: 0.03, dur: 0.25, gain: 0.15, type: "bandpass", freq: 900, q: 6 });
  }),
  heal: play((c) => { [659, 880, 1175].forEach((f, i) => tone(c, { at: i * 0.07, freq: f, dur: 0.4, gain: 0.07 })); }),
  shield: play((c) => {
    tone(c, { freq: 1200, dur: 0.35, gain: 0.07, type: "triangle" });
    tone(c, { freq: 1800, dur: 0.25, gain: 0.05 });
  }),
  coin: play((c) => {
    tone(c, { freq: 1976, dur: 0.08, gain: 0.07, type: "square", filter: 4000 });
    tone(c, { at: 0.06, freq: 2637, dur: 0.18, gain: 0.07, type: "square", filter: 4000 });
  }),
  victory: play((c) => {
    [523, 659, 784].forEach((f, i) => tone(c, { at: i * 0.12, freq: f, dur: 0.3, gain: 0.12, type: "triangle" }));
    [523, 659, 784, 1047].forEach((f) => tone(c, { at: 0.38, freq: f, dur: 1.4, gain: 0.08, type: "triangle", attack: 0.02 }));
    tone(c, { at: 0.38, freq: 131, dur: 1.4, gain: 0.15, attack: 0.02 });
  }),
  defeat: play((c) => {
    [392, 349, 311, 262].forEach((f, i) => tone(c, { at: i * 0.22, freq: f, dur: 0.5, gain: 0.1, type: "triangle", filter: 1500 }));
    tone(c, { at: 0.66, freq: 65, dur: 1.4, gain: 0.18, attack: 0.05 });
  })
};
