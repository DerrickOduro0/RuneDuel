"use client";

import { useEffect, useRef, useState } from "react";

// Shapes a picture can be cut to. out: the size saved, in pixels.
export const CROP_SHAPES = {
  square: { label: "Square", out: [512, 512] },
  tall: { label: "Tall (talisman)", out: [300, 512] },
  wide: { label: "Wide (background)", out: [1600, 900] },
  map: { label: "World map (tall)", out: [1000, 2600] },
  phone: { label: "Phone screen", out: [1080, 1920] }
};

// The shape that fits each kind of picture on the Pictures tab.
export function shapeFor(kind, key) {
  if (kind === "scene" && key === "world") return "phone";
  if (kind === "talisman" || (kind === "building" && key === "tower")) return "tall";
  if (["scene", "mode", "floor", "chapter"].includes(kind)) return "wide";
  return "square";
}

// The longest side of the frame on screen: 320px, or less on a narrow phone so the window still fits.
const viewSize = () => (typeof window === "undefined" ? 320 : Math.max(180, Math.min(320, window.innerWidth - 84)));

// Lets the admin drag and zoom a picture inside a frame, then saves exactly what is in the frame.
// Zooming out further than "fill" leaves see-through edges, so a whole picture can fit inside the square.
export function ImageCropper({ file, shape: startShape = "square", onCancel, onDone }) {
  const [shape, setShape] = useState(startShape);
  const [img, setImg] = useState(null);
  const [zoom, setZoom] = useState(1);   // 1 = the picture just covers the frame
  const [pos, setPos] = useState({ x: 0, y: 0 }); // centre offset in frame pixels
  const [saving, setSaving] = useState(false);
  const drag = useRef(null);
  const frameRef = useRef(null);
  const [view] = useState(viewSize);

  const [outW, outH] = CROP_SHAPES[shape].out;
  const scaleView = view / Math.max(outW, outH);
  const frameW = Math.round(outW * scaleView);
  const frameH = Math.round(outH * scaleView);

  useEffect(() => {
    const url = URL.createObjectURL(file);
    const image = new Image();
    image.onload = () => setImg(image);
    image.src = url;
    return () => URL.revokeObjectURL(url);
  }, [file]);

  // The picture's size on screen at this zoom. Cover = the smallest size with no gaps in the frame.
  const cover = img ? Math.max(frameW / img.naturalWidth, frameH / img.naturalHeight) : 1;
  const contain = img ? Math.min(frameW / img.naturalWidth, frameH / img.naturalHeight) : 1;
  const minZoom = img ? contain / cover : 0.2;
  const shownW = img ? img.naturalWidth * cover * zoom : 0;
  const shownH = img ? img.naturalHeight * cover * zoom : 0;

  // Keep the picture over the frame: no gap on a side unless the picture is smaller than the frame there.
  const clamp = (p, w = shownW, h = shownH) => {
    const limitX = Math.abs(w - frameW) / 2;
    const limitY = Math.abs(h - frameH) / 2;
    return { x: Math.max(-limitX, Math.min(limitX, p.x)), y: Math.max(-limitY, Math.min(limitY, p.y)) };
  };

  // A new shape or picture starts filled and centred.
  useEffect(() => { setZoom(1); setPos({ x: 0, y: 0 }); }, [shape, img]);
  useEffect(() => { setPos((p) => clamp(p)); }, [zoom]); // eslint-disable-line react-hooks/exhaustive-deps

  const setZoomTo = (z) => setZoom(Math.max(minZoom, Math.min(4, z)));

  function onPointerDown(e) {
    e.currentTarget.setPointerCapture(e.pointerId);
    drag.current = { x: e.clientX, y: e.clientY, start: pos };
  }
  function onPointerMove(e) {
    if (!drag.current) return;
    const d = drag.current;
    setPos(clamp({ x: d.start.x + e.clientX - d.x, y: d.start.y + e.clientY - d.y }));
  }
  const onPointerUp = () => { drag.current = null; };

  // The mouse wheel zooms; the page does not scroll while the pointer is over the frame.
  useEffect(() => {
    const el = frameRef.current;
    if (!el) return;
    const onWheel = (e) => { e.preventDefault(); setZoom((z) => Math.max(minZoom, Math.min(4, z * (e.deltaY < 0 ? 1.08 : 1 / 1.08)))); };
    el.addEventListener("wheel", onWheel, { passive: false });
    return () => el.removeEventListener("wheel", onWheel);
  }, [minZoom]);

  function onKey(e) {
    const step = e.shiftKey ? 10 : 2;
    const moves = { ArrowLeft: [-step, 0], ArrowRight: [step, 0], ArrowUp: [0, -step], ArrowDown: [0, step] };
    if (moves[e.key]) { e.preventDefault(); setPos((p) => clamp({ x: p.x + moves[e.key][0], y: p.y + moves[e.key][1] })); }
    if (e.key === "+" || e.key === "=") setZoomTo(zoom * 1.1);
    if (e.key === "-") setZoomTo(zoom / 1.1);
    if (e.key === "Escape") onCancel();
  }

  async function save() {
    if (!img) return;
    setSaving(true);
    const canvas = document.createElement("canvas");
    canvas.width = outW; canvas.height = outH;
    const ctx = canvas.getContext("2d");
    ctx.imageSmoothingQuality = "high";
    // Screen frame pixels to saved pixels.
    const k = outW / frameW;
    const w = shownW * k, h = shownH * k;
    const x = (outW - w) / 2 + pos.x * k, y = (outH - h) / 2 + pos.y * k;
    ctx.drawImage(img, x, y, w, h);
    const toBlob = (type, quality) => new Promise((resolve) => canvas.toBlob(resolve, type, quality));
    // PNG keeps see-through edges; a big result falls back to WebP so it stays under the size limit.
    let blob = await toBlob("image/png");
    let name = "picture.png";
    if (blob && blob.size > 950 * 1024) { blob = await toBlob("image/webp", 0.9); name = "picture.webp"; }
    setSaving(false);
    if (blob) onDone(new File([blob], name, { type: blob.type }));
  }

  return <div className="adm-crop-scrim" role="dialog" aria-modal="true" aria-label="Crop the picture" onKeyDown={onKey}>
    <div className="adm-crop">
      <h3>Fit the picture</h3>
      <p className="adm-muted">Drag to move it. Zoom with the slider or the mouse wheel. Zoom out to fit the whole picture with see-through edges.</p>
      <div className="adm-crop-shapes" role="group" aria-label="Shape">
        {Object.entries(CROP_SHAPES).map(([key, s]) => <button type="button" key={key} className={shape === key ? "on" : "ghost"} aria-pressed={shape === key} onClick={() => setShape(key)}>{s.label}</button>)}
      </div>
      <div ref={frameRef} className="adm-crop-frame" tabIndex={0} style={{ width: frameW, height: frameH }}
        onPointerDown={onPointerDown} onPointerMove={onPointerMove} onPointerUp={onPointerUp} onPointerCancel={onPointerUp}>
        {img ? <img src={img.src} alt="" draggable={false} style={{ width: shownW, height: shownH, transform: `translate(calc(-50% + ${pos.x}px), calc(-50% + ${pos.y}px))` }} /> : <span className="adm-muted">Loading…</span>}
      </div>
      <div className="adm-crop-zoom">
        <button type="button" className="ghost" onClick={() => setZoomTo(zoom / 1.15)} aria-label="Zoom out">−</button>
        <input type="range" min={minZoom} max={4} step={0.01} value={zoom} onChange={(e) => setZoomTo(Number(e.target.value))} aria-label="Zoom" />
        <button type="button" className="ghost" onClick={() => setZoomTo(zoom * 1.15)} aria-label="Zoom in">+</button>
      </div>
      <div className="adm-crop-quick">
        <button type="button" className="ghost" onClick={() => { setZoom(1); setPos({ x: 0, y: 0 }); }}>Fill the frame</button>
        <button type="button" className="ghost" onClick={() => { setZoom(minZoom); setPos({ x: 0, y: 0 }); }}>Show the whole picture</button>
      </div>
      <p className="adm-muted">Saved as {outW} × {outH}.</p>
      <div className="adm-actions">
        <button type="button" className="ghost" onClick={onCancel}>Cancel</button>
        <button type="button" className="ghost" disabled={saving} onClick={() => onDone(file)} title="Upload the file exactly as it is">Use original</button>
        <button type="button" disabled={!img || saving} onClick={save}>{saving ? "Saving…" : "Save picture"}</button>
      </div>
    </div>
  </div>;
}
