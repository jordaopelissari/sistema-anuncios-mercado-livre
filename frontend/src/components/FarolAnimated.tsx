/* Animated FarolML mark (Jordao, 2026-12-17): the lighthouse beam
   rotates like a real lighthouse — two opposing light wedges sweep
   a full turn around the lamp, clipped to the brand tile, with a
   contained pulsing glow. Staged/cinematic motion in the spirit of
   HyperFrames, applied by hand with SVG + CSS only: transform and
   opacity, no dependency, no jank. Used only in hero/CTA moments;
   header, panel and favicon keep the static logo for legibility.
   Reduced motion stops the sweep and shows the finished mark. */
export function FarolAnimated(props: { size?: number; className?: string }) {
  const size = props.size ?? 88;
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 96 96"
      role="img"
      aria-label="FarolML"
      className={props.className}
    >
      <defs>
        <clipPath id="farol-tile">
          <rect width="96" height="96" rx="20" />
        </clipPath>
        <linearGradient id="farol-beam" x1="0" y1="0" x2="1" y2="0">
          <stop offset="0%" stopColor="#ffffff" stopOpacity="0.85" />
          <stop offset="100%" stopColor="#ffffff" stopOpacity="0" />
        </linearGradient>
        <radialGradient id="farol-glow">
          <stop offset="0%" stopColor="#ffffff" stopOpacity="0.9" />
          <stop offset="100%" stopColor="#ffffff" stopOpacity="0" />
        </radialGradient>
      </defs>
      <rect width="96" height="96" rx="20" fill="#ffcc00" />
      <g clipPath="url(#farol-tile)">
        {/* Rotating beams, behind the tower so the sweep passes
            behind the lighthouse like real light. */}
        <g className="farol-beams">
          <path d="M48 30 L96 14 L96 46 Z" fill="url(#farol-beam)" opacity="0.55" />
          <path d="M48 30 L0 46 L0 14 Z" fill="url(#farol-beam)" opacity="0.55" transform="rotate(180 48 30)" />
        </g>
        <circle className="farol-glow" cx="48" cy="30" r="16" fill="url(#farol-glow)" />
        <path d="M12 82 L31 67 L41 76 L55 64 L84 82 Z" fill="#1a1a1e" />
        <path d="M39 82 L44 36 L52 36 L57 82 Z" fill="#1a1a1e" />
        <path d="M42.2 56 L53.8 56 L54.7 63 L41.3 63 Z" fill="#ffcc00" />
        <path d="M40.6 70 L55.4 70 L56.2 76 L39.8 76 Z" fill="#ffcc00" />
        <rect x="39" y="23" width="18" height="14" rx="3" fill="#1a1a1e" />
        <path d="M36 24 L48 12 L60 24 Z" fill="#1a1a1e" />
        <circle className="farol-lamp" cx="48" cy="30" r="5" fill="#ffcc00" />
      </g>
    </svg>
  );
}
