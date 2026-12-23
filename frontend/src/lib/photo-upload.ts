import { api } from "../api/client";

export type StagedPhotoUpload = {
  src: string;
  exampleKey: string | null;
  file?: File | null;
};

async function fileToBase64(file: File): Promise<string> {
  const buffer = await file.arrayBuffer();
  let binary = "";
  const bytes = new Uint8Array(buffer);
  for (let i = 0; i < bytes.length; i += 0x8000)
    binary += String.fromCharCode(...bytes.subarray(i, i + 0x8000));
  return btoa(binary);
}

export async function uploadStagedPhoto(
  staged: StagedPhotoUpload[],
): Promise<string | null> {
  const first = staged[0];
  if (!first) return null;
  if (first.file) {
    const uploaded = await api.uploadPhoto({
      dataBase64: await fileToBase64(first.file),
      mimeType: first.file.type || "image/jpeg",
    });
    return uploaded.key;
  }
  const match = /^data:([^;]+);base64,(.*)$/s.exec(first.src);
  if (match) {
    const uploaded = await api.uploadPhoto({
      dataBase64: match[2]!,
      mimeType: match[1]!,
    });
    return uploaded.key;
  }
  return first.exampleKey;
}
