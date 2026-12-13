// Pinch / wheel zoom and drag-pan for an SVG, in viewBox units. A drag never counts as a tap.
import { useCallback, useRef, useState } from "react";

export interface PanZoom { k: number; x: number; y: number }
const MIN = 1, MAX = 3.2;

export function usePanZoom() {
  const [t, setT] = useState<PanZoom>({ k: 1, x: 0, y: 0 });
  const pts = useRef(new Map<number, { x: number; y: number }>());
  const start = useRef<{ t: PanZoom; d: number; cx: number; cy: number } | null>(null);
  const dragged = useRef(false);
  const lastTap = useRef(0);

  const clamp = (n: PanZoom): PanZoom => {
    const k = Math.min(MAX, Math.max(MIN, n.k));
    const lim = (k - 1) * 0.5 + 0.05;                // how far the island may slide, as a fraction
    return { k, x: Math.max(-lim, Math.min(lim, n.x)), y: Math.max(-lim, Math.min(lim, n.y)) };
  };

  const centre = () => {
    const a = [...pts.current.values()];
    return { cx: a.reduce((s, p) => s + p.x, 0) / a.length, cy: a.reduce((s, p) => s + p.y, 0) / a.length,
      d: a.length > 1 ? Math.hypot(a[0].x - a[1].x, a[0].y - a[1].y) : 0 };
  };

  const onPointerDown = useCallback((e: React.PointerEvent<SVGSVGElement>) => {
    pts.current.set(e.pointerId, { x: e.clientX, y: e.clientY });
    const c = centre();
    start.current = { t, ...c };
    if (pts.current.size === 1) dragged.current = false;
  }, [t]);

  const onPointerMove = useCallback((e: React.PointerEvent<SVGSVGElement>) => {
    if (!pts.current.has(e.pointerId) || !start.current) return;
    pts.current.set(e.pointerId, { x: e.clientX, y: e.clientY });
    const r = e.currentTarget.getBoundingClientRect();
    const c = centre(), s = start.current;
    const dx = (c.cx - s.cx) / r.width, dy = (c.cy - s.cy) / r.height;
    if (Math.abs(c.cx - s.cx) + Math.abs(c.cy - s.cy) > 8 || pts.current.size > 1) dragged.current = true;
    if (!dragged.current) return;
    const k = pts.current.size > 1 && s.d > 0 ? s.t.k * (c.d / s.d) : s.t.k;
    setT(clamp({ k, x: s.t.x + dx, y: s.t.y + dy }));
  }, []);

  const onPointerUp = useCallback((e: React.PointerEvent<SVGSVGElement>) => {
    pts.current.delete(e.pointerId);
    if (pts.current.size) { start.current = { t, ...centre() }; return; }
    start.current = null;
    // Double-tap on the sea resets the view.
    const now = Date.now();
    if (!dragged.current && now - lastTap.current < 300 && (e.target as Element).tagName === "rect") setT({ k: 1, x: 0, y: 0 });
    lastTap.current = now;
  }, [t]);

  const onWheel = useCallback((e: React.WheelEvent<SVGSVGElement>) => {
    setT((cur) => clamp({ ...cur, k: cur.k * Math.exp(-e.deltaY * 0.0015) }));
  }, []);

  /** Click-capture handler: swallow the click that ends a drag. */
  const onClickCapture = useCallback((e: React.MouseEvent) => {
    if (dragged.current) { e.stopPropagation(); e.preventDefault(); dragged.current = false; }
  }, []);

  const reset = useCallback(() => setT({ k: 1, x: 0, y: 0 }), []);
  return { t, reset, handlers: { onPointerDown, onPointerMove, onPointerUp, onPointerCancel: onPointerUp, onWheel, onClickCapture } };
}
