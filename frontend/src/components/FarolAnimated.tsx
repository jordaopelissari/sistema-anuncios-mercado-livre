/* Animated FarolML mark (Jordao, 2026-12-17): the lighthouse beam
   rotates like a real lighthouse — two opposing light wedges sweep
   a full turn around the lamp, clipped to the brand tile, with a
   contained pulsing glow. Staged/cinematic motion in the spirit of
   HyperFrames, applied by hand with SVG + CSS only: transform and
   opacity, no dependency, no jank. Every FarolML mark rotates
   (Jordao, 2026-12-17): header, footer, panel, hero and CTA; the
   favicon spins via canvas (lib/animatedFavicon). The client
   store logo never rotates — only the FarolML brand. Reduced
   motion stops the sweep and shows the finished mark. */
import { useId } from "react";

export function FarolAnimated(props: {
  size?: number;
  className?: string;
  decorative?: boolean;
}) {
  const size = props.size ?? 88;
  const uid = useId().replace(/[^a-zA-Z0-9]/g, "");
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 96 96"
      role={props.decorative ? undefined : "img"}
      aria-label={props.decorative ? undefined : "FarolML"}
      aria-hidden={props.decorative || undefined}
      className={props.className}
    >
      <defs>
        <clipPath id={`farol-tile-${uid}`}>
          <rect width="96" height="96" rx="20" />
        </clipPath>
        <linearGradient id={`farol-beam-${uid}`} x1="0" y1="0" x2="1" y2="0">
          <stop offset="0%" stopColor="#ffffff" stopOpacity="0.85" />
          <stop offset="100%" stopColor="#ffffff" stopOpacity="0" />
        </linearGradient>
        <radialGradient id={`farol-glow-${uid}`}>
          <stop offset="0%" stopColor="#ffffff" stopOpacity="0.9" />
          <stop offset="100%" stopColor="#ffffff" stopOpacity="0" />
        </radialGradient>
      </defs>
      <rect width="96" height="96" rx="20" fill="#ffcc00" />
      <g clipPath={`url(#farol-tile-${uid})`}>
        {/* Rotating beams, behind the tower so the sweep passes
            behind the lighthouse like real light. */}
        <g className="farol-beams">
          <path d="M48 30 L96 14 L96 46 Z" fill={`url(#farol-beam-${uid})`} opacity="0.55" />
          <path d="M48 30 L0 46 L0 14 Z" fill={`url(#farol-beam-${uid})`} opacity="0.55" transform="rotate(180 48 30)" />
        </g>
        <circle className="farol-glow" cx="48" cy="30" r="16" fill={`url(#farol-glow-${uid})`} />
        <path d="M4 88 L30 66 L44 78 L58 64 L92 88 Z" fill="#1a1a1e" />
        <path d="M37 88 L42 38 L54 38 L59 88 Z" fill="#1a1a1e" />
        <path d="M39.6 64 L56.4 64 L57.4 75 L38.6 75 Z" fill="#ffcc00" />
        <rect x="37" y="21" width="22" height="17" rx="3" fill="#1a1a1e" />
        <path d="M33 23 L48 8 L63 23 Z" fill="#1a1a1e" />
        <circle className="farol-lamp" cx="48" cy="29.5" r="6.5" fill="#ffcc00" />
      </g>
    </svg>
  );
}
