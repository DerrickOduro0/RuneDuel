// The 3D rune and form dice.

import { useCallback, useEffect, useMemo, useRef, useState } from "react";

export const vSub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]];

export const vDot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

export const vScale = (a, s) => [a[0] * s, a[1] * s, a[2] * s];

export const vCross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];

export const vNorm = (a) => { const l = Math.hypot(a[0], a[1], a[2]) || 1; return [a[0] / l, a[1] / l, a[2] / l]; };

export const qMul = (a, b) => [
  a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
  a[3] * b[1] - a[0] * b[2] + a[1] * b[3] + a[2] * b[0],
  a[3] * b[2] + a[0] * b[1] - a[1] * b[0] + a[2] * b[3],
  a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2]
];

export const qNorm = (q) => { const l = Math.hypot(q[0], q[1], q[2], q[3]) || 1; return [q[0] / l, q[1] / l, q[2] / l, q[3] / l]; };

export const qAxis = (axis, angle) => { const s = Math.sin(angle / 2); return [axis[0] * s, axis[1] * s, axis[2] * s, Math.cos(angle / 2)]; };

export const qConj = (q) => [-q[0], -q[1], -q[2], q[3]];

export const qToMat = ([x, y, z, w]) => [
  [1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
  [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
  [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]
];

export function qFromMat(m) {
  const t = m[0][0] + m[1][1] + m[2][2];
  let x, y, z, w;
  if (t > 0) { const s = Math.sqrt(t + 1) * 2; w = s / 4; x = (m[2][1] - m[1][2]) / s; y = (m[0][2] - m[2][0]) / s; z = (m[1][0] - m[0][1]) / s; }
  else if (m[0][0] > m[1][1] && m[0][0] > m[2][2]) { const s = Math.sqrt(1 + m[0][0] - m[1][1] - m[2][2]) * 2; w = (m[2][1] - m[1][2]) / s; x = s / 4; y = (m[0][1] + m[1][0]) / s; z = (m[0][2] + m[2][0]) / s; }
  else if (m[1][1] > m[2][2]) { const s = Math.sqrt(1 + m[1][1] - m[0][0] - m[2][2]) * 2; w = (m[0][2] - m[2][0]) / s; x = (m[0][1] + m[1][0]) / s; y = s / 4; z = (m[1][2] + m[2][1]) / s; }
  else { const s = Math.sqrt(1 + m[2][2] - m[0][0] - m[1][1]) * 2; w = (m[1][0] - m[0][1]) / s; x = (m[0][2] + m[2][0]) / s; y = (m[1][2] + m[2][1]) / s; z = s / 4; }
  return qNorm([x, y, z, w]);
}

/* A slight fixed camera tilt so the landed face is readable but the die still looks solid. */
export const DIE_TILT = qNorm(qMul(qAxis([1, 0, 0], -0.34), qAxis([0, 1, 0], 0.46)));

export const DIE_REST = qNorm(qMul(qAxis([1, 0, 0], -0.62), qAxis([0, 1, 0], 0.72)));

export const LIGHT = vNorm([-0.35, -0.55, 0.76]);

export function buildDieFaces(kind, size) {
  const raw = kind === "d6"
    ? [[0, 0, 1], [0, 0, -1], [1, 0, 0], [-1, 0, 0], [0, -1, 0], [0, 1, 0]]
    : [[1, 1, 1], [1, 1, -1], [-1, 1, -1], [-1, 1, 1], [1, -1, 1], [1, -1, -1], [-1, -1, -1], [-1, -1, 1]].map(vNorm);
  const dist = kind === "d6" ? size / 2 : size / Math.sqrt(6);
  return raw.map((n) => {
    // The triangle's apex must point at the octahedron's vertex on the y axis, otherwise the faces do not meet.
    const ref = kind === "d8" ? [0, n[1] > 0 ? 1 : -1, 0] : Math.abs(n[1]) > 0.99 ? [0, 0, -1] : [0, -1, 0];
    const tangentUp = vNorm(vSub(ref, vScale(n, vDot(ref, n))));
    const v = vScale(tangentUp, -1);
    const u = vCross(v, n);
    const c = vScale(n, dist);
    const css = `matrix3d(${u[0]},${u[1]},${u[2]},0,${v[0]},${v[1]},${v[2]},0,${n[0]},${n[1]},${n[2]},0,${c[0]},${c[1]},${c[2]},1)`;
    return { n, u, v, css, target: qNorm(qMul(DIE_TILT, qFromMat([u, v, n]))) };
  });
}

/* kind: "d6" | "d8"; mode: "rest" | "rolling" | "landing"; face: index of the face the server rolled (or -1) */
export function Die3D({ kind, labels, face, mode, size = 84, tone, instant = false }) {
  const faces = useMemo(() => buildDieFaces(kind, size), [kind, size]);
  const dieRef = useRef(null);
  const shadowRef = useRef(null);
  const faceRefs = useRef([]);
  const engine = useRef({ q: DIE_REST, mode: "rest", raf: 0, axis: [0, 1, 0], speed: 0, t0: 0, from: DIE_REST, axisS: [0, 1, 0], angle: 0, dur: 1200, y: 0 });
  const triH = size * 0.866;

  const paint = useCallback(() => {
    const s = engine.current;
    const el = dieRef.current;
    if (!el) return;
    const m = qToMat(s.q);
    el.style.transform = `translate3d(0,${s.y.toFixed(2)}px,0) matrix3d(${m[0][0]},${m[1][0]},${m[2][0]},0,${m[0][1]},${m[1][1]},${m[2][1]},0,${m[0][2]},${m[1][2]},${m[2][2]},0,0,0,0,1)`;
    faces.forEach((f, i) => {
      const node = faceRefs.current[i];
      if (!node) return;
      const nx = m[0][0] * f.n[0] + m[0][1] * f.n[1] + m[0][2] * f.n[2];
      const ny = m[1][0] * f.n[0] + m[1][1] * f.n[1] + m[1][2] * f.n[2];
      const nz = m[2][0] * f.n[0] + m[2][1] * f.n[1] + m[2][2] * f.n[2];
      const b = Math.max(0, Math.min(1, 0.5 + 0.5 * vDot([nx, ny, nz], LIGHT)));
      node.style.setProperty("--shade", ((1 - b) * 0.62).toFixed(3));
    });
    if (shadowRef.current) {
      const lift = Math.min(1, Math.abs(s.y) / (size * 0.6));
      shadowRef.current.style.transform = `translateX(-50%) scale(${(1 - lift * 0.45).toFixed(3)})`;
      shadowRef.current.style.opacity = (0.55 - lift * 0.3).toFixed(3);
    }
  }, [faces, size]);

  const loop = useCallback((now) => {
    const s = engine.current;
    const last = s.last || now;
    const dt = Math.min(0.05, (now - last) / 1000);
    s.last = now;
    const t = (now - s.t0) / 1000;
    if (s.mode === "tumble") {
      s.q = qNorm(qMul(qAxis(s.axis, s.speed * dt), s.q));
      s.speed += (9 - s.speed) * dt * 1.2;
      s.axis = vNorm([s.axis[0] + (Math.random() - 0.5) * dt * 6, s.axis[1] + (Math.random() - 0.5) * dt * 6, s.axis[2] + (Math.random() - 0.5) * dt * 6]);
      s.y = -Math.abs(Math.sin(t * 6.5)) * size * 0.42;
    } else if (s.mode === "settle") {
      const p = Math.min(1, (now - s.t0) / s.dur);
      const e = 1 - Math.pow(1 - p, 3.4);
      s.q = qNorm(qMul(qAxis(s.axisS, s.angle * e), s.from));
      s.y = -Math.abs(Math.sin(p * Math.PI * 2.6)) * (1 - p) * size * 0.5;
      if (p >= 1) { s.mode = "rest"; s.y = 0; s.q = s.to; }
    }
    paint();
    if (s.mode !== "rest") s.raf = requestAnimationFrame(loop);
    else { s.raf = 0; s.last = 0; }
  }, [paint, size]);

  const kick = useCallback(() => {
    const s = engine.current;
    if (!s.raf) { s.last = 0; s.raf = requestAnimationFrame(loop); }
  }, [loop]);

  useEffect(() => {
    const s = engine.current;
    const reduce = instant || (typeof window !== "undefined" && window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)").matches);
    const target = face >= 0 && faces[face] ? faces[face].target : null;
    if (mode === "rolling") {
      if (reduce) return;
      if (s.mode !== "tumble") {
        s.mode = "tumble";
        s.t0 = performance.now();
        s.speed = 15 + Math.random() * 4;
        s.axis = vNorm([Math.random() - 0.5, Math.random() - 0.5, Math.random() - 0.5]);
        kick();
      }
    } else if (mode === "landing" && target) {
      s.to = target;
      if (reduce) { s.q = target; s.y = 0; s.mode = "rest"; paint(); return; }
      const rel = qNorm(qMul(target, qConj(s.q)));
      const theta = 2 * Math.acos(Math.max(-1, Math.min(1, rel[3])));
      const sin = Math.sqrt(Math.max(0, 1 - rel[3] * rel[3]));
      s.axisS = sin < 1e-4 ? [0, 1, 0] : [rel[0] / sin, rel[1] / sin, rel[2] / sin];
      s.angle = theta + Math.PI * 2;
      s.from = s.q;
      s.dur = 1050 + Math.random() * 200;
      s.t0 = performance.now();
      s.mode = "settle";
      kick();
    } else if (mode === "rest" && s.mode === "rest") {
      s.q = target || s.q;
      paint();
    }
  }, [mode, face, faces, kick, paint, instant]);

  useEffect(() => {
    const s = engine.current;
    if (s.mode === "rest") { s.q = face >= 0 && faces[face] ? faces[face].target : DIE_REST; paint(); }
    return () => { if (s.raf) cancelAnimationFrame(s.raf); s.raf = 0; s.mode = "rest"; };
  }, [faces]);

  return <div className={`die3d die3d-${kind} ${tone || ""}`} style={{ width: size * 1.7, height: size * 1.7 }} role="img" aria-label={`${kind.toUpperCase()} ${face >= 0 ? labels[face] : "ready"}`}>
    <i className="die3d-shadow" ref={shadowRef} style={{ width: size * 1.1 }} />
    <div className="die3d-body" ref={dieRef}>
      {faces.map((f, i) => kind === "d6"
        ? <div key={i} ref={(node) => { faceRefs.current[i] = node; }} className="die3d-face d6-face3d" style={{ width: size, height: size, left: -size / 2, top: -size / 2, transform: f.css, fontSize: size * 0.56 }}><span>{labels[i]}</span></div>
        : <div key={i} ref={(node) => { faceRefs.current[i] = node; }} className="die3d-face d8-face3d" style={{ width: size, height: triH, left: -size / 2, top: -triH * 2 / 3, transformOrigin: `${size / 2}px ${triH * 2 / 3}px`, transform: f.css, fontSize: size * 0.135 }}><span>{labels[i]}</span></div>)}
    </div>
  </div>;
}

export function useDieSize() {
  const [size, setSize] = useState(84);
  useEffect(() => {
    const update = () => {
      const w = window.innerWidth;
      const h = window.innerHeight;
      setSize(w <= 760 ? 50 : h <= 760 ? 72 : w >= 1500 && h >= 880 ? 104 : 84);
    };
    update();
    window.addEventListener("resize", update);
    return () => window.removeEventListener("resize", update);
  }, []);
  return size;
}
