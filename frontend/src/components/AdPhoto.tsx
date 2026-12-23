import { useState, type ReactNode } from "react";
import { usePhotoSrc } from "../lib/photos";

export function AdPhoto(props: {
  photoKey: string | null | undefined;
  alt: string;
  className: string;
  fallback?: ReactNode;
  loading?: "lazy" | "eager";
}) {
  const src = usePhotoSrc(props.photoKey);
  const [failedSrc, setFailedSrc] = useState<string | null>(null);

  if (!src || failedSrc === src) return <>{props.fallback ?? null}</>;

  return (
    <img
      src={src}
      alt={props.alt}
      className={props.className}
      loading={props.loading ?? "lazy"}
      decoding="async"
      onError={() => setFailedSrc(src)}
    />
  );
}
