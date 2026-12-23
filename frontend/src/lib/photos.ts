import { useEffect, useState } from "react";
import { getApiBaseUrl } from "./space-sdk/client";

type SeedPhoto = {
  key: string;
  label: string;
  load: () => Promise<{ default: string }>;
};

export const SEED_PHOTOS: SeedPhoto[] = [
  { key: "01a28b99-2864-7064-8006-000000000064", label: "Alternador", load: () => import("../assets-base64/alternator") },
  { key: "01a28b99-2865-7065-8006-000000000065", label: "Amortecedor traseiro", load: () => import("../assets-base64/shock-absorber") },
  { key: "01a28b99-2866-7066-8006-000000000066", label: "Amortecedor dianteiro", load: () => import("../assets-base64/front-shock-absorber") },
  { key: "01a28b99-2867-7067-8006-000000000067", label: "Bateria", load: () => import("../assets-base64/battery") },
  { key: "01a28b99-2868-7068-8006-000000000068", label: "Bomba de combustível", load: () => import("../assets-base64/fuel-pump") },
  { key: "01a28b99-2869-7069-8006-000000000069", label: "Kit correia dentada", load: () => import("../assets-base64/timing-belt") },
  { key: "01a28b99-286a-706a-8006-00000000006a", label: "Kit embreagem", load: () => import("../assets-base64/clutch") },
  { key: "01a28b99-286b-706b-8006-00000000006b", label: "Farol", load: () => import("../assets-base64/headlight") },
  { key: "01a28b99-286c-706c-8006-00000000006c", label: "Pastilha de freio", load: () => import("../assets-base64/brake-pad") },
  { key: "01a28b99-286d-706d-8006-00000000006d", label: "Radiador", load: () => import("../assets-base64/radiator") },
  { key: "01a28b99-286e-706e-8006-00000000006e", label: "Retrovisor", load: () => import("../assets-base64/mirror") },
  { key: "01a28b99-286f-706f-8006-00000000006f", label: "Notebook", load: () => import("../assets-base64/notebook") },
  { key: "01a28b99-2870-7070-8007-000000000070", label: "Placa de vídeo", load: () => import("../assets-base64/gpu") },
  { key: "01a28b99-2871-7071-8007-000000000071", label: "SSD NVMe", load: () => import("../assets-base64/ssd") },
  { key: "01a28b99-2872-7072-8007-000000000072", label: "Monitor", load: () => import("../assets-base64/monitor") },
  { key: "01a28b99-2873-7073-8007-000000000073", label: "Memória RAM", load: () => import("../assets-base64/ram") },
];

const seedByKey = new Map(SEED_PHOTOS.map((photo) => [photo.key, photo]));
const seedSrcCache = new Map<string, string>();
const seedSrcPromises = new Map<string, Promise<string | null>>();

let apiBaseUrl: string | null = null;
let apiBasePromise: Promise<string> | null = null;

function ensureApiBaseUrl(): Promise<string> {
  if (!apiBasePromise) {
    apiBasePromise = getApiBaseUrl()
      .then((base) => {
        apiBaseUrl = base.replace(/\/+$/, "");
        return apiBaseUrl;
      })
      .catch(() => "");
  }
  return apiBasePromise;
}

void ensureApiBaseUrl();

export function isSeedPhotoKey(key: string | null | undefined): key is string {
  return !!key && seedByKey.has(key);
}

export function seedPhotoLabel(key: string | null | undefined): string | null {
  if (!key) return null;
  return seedByKey.get(key)?.label ?? null;
}

function isDirectSrc(value: string): boolean {
  return /^(?:https?:|data:|blob:)/i.test(value);
}

export function absoluteFileUrl(value: string | null | undefined): string | null {
  if (!value) return null;
  if (isDirectSrc(value)) return value;
  if (value.startsWith("/api/")) {
    return apiBaseUrl ? `${apiBaseUrl}${value}` : null;
  }
  if (value.startsWith("/")) return value;
  return apiBaseUrl
    ? `${apiBaseUrl}/api/v1/files/${encodeURIComponent(value)}`
    : null;
}

export async function resolveFileUrl(
  value: string | null | undefined,
): Promise<string | null> {
  if (!value) return null;
  if (isDirectSrc(value)) return value;
  if (value.startsWith("/") && !value.startsWith("/api/")) return value;
  const base = await ensureApiBaseUrl();
  if (!base) return null;
  return value.startsWith("/api/")
    ? `${base}${value}`
    : `${base}/api/v1/files/${encodeURIComponent(value)}`;
}

export function photoSrc(key: string | null | undefined): string | null {
  if (!key) return null;
  if (isDirectSrc(key)) return key;
  const seedSrc = seedSrcCache.get(key);
  if (seedSrc) return seedSrc;
  if (seedByKey.has(key)) return null;
  return absoluteFileUrl(key);
}

export async function resolvePhotoSrc(
  key: string | null | undefined,
): Promise<string | null> {
  if (!key) return null;
  if (isDirectSrc(key)) return key;
  const seed = seedByKey.get(key);
  if (seed) {
    const cached = seedSrcCache.get(key);
    if (cached) return cached;
    let promise = seedSrcPromises.get(key);
    if (!promise) {
      promise = seed
        .load()
        .then((module) => {
          seedSrcCache.set(key, module.default);
          return module.default;
        })
        .catch(() => null);
      seedSrcPromises.set(key, promise);
    }
    return promise;
  }
  return resolveFileUrl(key);
}

export function usePhotoSrc(key: string | null | undefined): string | null {
  const [resolved, setResolved] = useState<{
    key: string | null | undefined;
    src: string | null;
  }>(() => ({ key, src: photoSrc(key) }));

  useEffect(() => {
    let cancelled = false;
    const syncSrc = photoSrc(key);
    if (syncSrc) {
      setResolved((prev) =>
        prev.key === key && prev.src === syncSrc ? prev : { key, src: syncSrc },
      );
      return;
    }
    setResolved((prev) =>
      prev.key === key && prev.src === null ? prev : { key, src: null },
    );
    if (!key) return;
    void resolvePhotoSrc(key).then((src) => {
      if (!cancelled) setResolved({ key, src });
    });
    return () => {
      cancelled = true;
    };
  }, [key]);

  return resolved.key === key ? resolved.src : photoSrc(key);
}

export function useAbsoluteFileUrl(
  value: string | null | undefined,
): string | null {
  const [resolved, setResolved] = useState<{
    value: string | null | undefined;
    src: string | null;
  }>(() => ({ value, src: absoluteFileUrl(value) }));

  useEffect(() => {
    let cancelled = false;
    const syncSrc = absoluteFileUrl(value);
    if (syncSrc) {
      setResolved((prev) =>
        prev.value === value && prev.src === syncSrc
          ? prev
          : { value, src: syncSrc },
      );
      return;
    }
    setResolved((prev) =>
      prev.value === value && prev.src === null ? prev : { value, src: null },
    );
    if (!value) return;
    void resolveFileUrl(value).then((src) => {
      if (!cancelled) setResolved({ value, src });
    });
    return () => {
      cancelled = true;
    };
  }, [value]);

  return resolved.value === value ? resolved.src : absoluteFileUrl(value);
}
