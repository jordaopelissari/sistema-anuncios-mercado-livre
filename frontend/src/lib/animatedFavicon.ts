/* Animated favicon (Jordao, 2026-12-17): every FarolML mark
   rotates, favicon included. Browsers do not reliably animate an
   SVG favicon, so the lighthouse is drawn on a small canvas with
   the beam sweeping a full turn (same 9s as the on-page logo) and
   the icon link is swapped at a contained interval. Pauses while
   the tab is hidden; reduced motion keeps the static favicon. */

const SIZE = 64;
const STEP_MS = 120;
const TURN_MS = 9000;

function draw(ctx: CanvasRenderingContext2D, angle: number) {
  const s = SIZE / 96;
  ctx.clearRect(0, 0, SIZE, SIZE);
  ctx.save();
  ctx.scale(s, s);
  // Brand tile.
  ctx.beginPath();
  ctx.roundRect(0, 0, 96, 96, 20);
  ctx.fillStyle = "#ffcc00";
  ctx.fill();
  ctx.clip();
  // Rotating beams behind the tower.
  ctx.save();
  ctx.translate(48, 30);
  ctx.rotate(angle);
  for (const flip of [0, Math.PI]) {
    ctx.save();
    ctx.rotate(flip);
    const beam = ctx.createLinearGradient(0, 0, 48, 0);
    beam.addColorStop(0, "rgba(255,255,255,0.85)");
    beam.addColorStop(1, "rgba(255,255,255,0)");
    ctx.beginPath();
    ctx.moveTo(0, 0);
    ctx.lineTo(48, -16);
    ctx.lineTo(48, 16);
    ctx.closePath();
    ctx.fillStyle = beam;
    ctx.globalAlpha = 0.55;
    ctx.fill();
    ctx.restore();
  }
  ctx.restore();
  ctx.globalAlpha = 1;
  // Lamp glow.
  const glow = ctx.createRadialGradient(48, 30, 0, 48, 30, 16);
  glow.addColorStop(0, "rgba(255,255,255,0.9)");
  glow.addColorStop(1, "rgba(255,255,255,0)");
  ctx.beginPath();
  ctx.arc(48, 30, 16, 0, Math.PI * 2);
  ctx.fillStyle = glow;
  ctx.fill();
  // Crest, tower, stripe, lamp room, roof, lamp — same geometry
  // as FarolAnimated / favicon.svg.
  const ink = "#1a1a1e";
  const poly = (points: Array<[number, number]>, fill: string) => {
    ctx.beginPath();
    points.forEach(([x, y], i) =>
      i === 0 ? ctx.moveTo(x, y) : ctx.lineTo(x, y),
    );
    ctx.closePath();
    ctx.fillStyle = fill;
    ctx.fill();
  };
  poly(
    [
      [4, 88],
      [30, 66],
      [44, 78],
      [58, 64],
      [92, 88],
    ],
    ink,
  );
  poly(
    [
      [37, 88],
      [42, 38],
      [54, 38],
      [59, 88],
    ],
    ink,
  );
  poly(
    [
      [39.6, 64],
      [56.4, 64],
      [57.4, 75],
      [38.6, 75],
    ],
    "#ffcc00",
  );
  ctx.beginPath();
  ctx.roundRect(37, 21, 22, 17, 3);
  ctx.fillStyle = ink;
  ctx.fill();
  poly(
    [
      [33, 23],
      [48, 8],
      [63, 23],
    ],
    ink,
  );
  ctx.beginPath();
  ctx.arc(48, 29.5, 6.5, 0, Math.PI * 2);
  ctx.fillStyle = "#ffcc00";
  ctx.fill();
  ctx.restore();
}

export function startAnimatedFavicon() {
  try {
    if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
      return;
    }
    const canvas = document.createElement("canvas");
    canvas.width = SIZE;
    canvas.height = SIZE;
    const ctx = canvas.getContext("2d");
    if (!ctx || typeof ctx.roundRect !== "function") return;
    let link = document.querySelector<HTMLLinkElement>('link[rel~="icon"]');
    if (!link) {
      link = document.createElement("link");
      link.rel = "icon";
      document.head.appendChild(link);
    }
    const started = performance.now();
    let timer: number | undefined;
    const tick = () => {
      const angle =
        (((performance.now() - started) % TURN_MS) / TURN_MS) * Math.PI * 2;
      draw(ctx, angle);
      link.type = "image/png";
      link.href = canvas.toDataURL("image/png");
    };
    const play = () => {
      if (timer !== undefined) return;
      tick();
      timer = window.setInterval(tick, STEP_MS);
    };
    const pause = () => {
      if (timer === undefined) return;
      window.clearInterval(timer);
      timer = undefined;
    };
    document.addEventListener("visibilitychange", () =>
      document.hidden ? pause() : play(),
    );
    if (!document.hidden) play();
  } catch {
    /* favicon animation is best-effort; static icon stays */
  }
}
