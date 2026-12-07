// Fotos de exemplo dos anuncios — TODAS em base64 (texto), nenhum
// arquivo binario no projeto. Cada foto e um modulo em
// src/assets-base64/<key>.ts que exporta a data URI
// "data:<mime>;base64,..."; este arquivo so monta o mapa.
//
// O MESMO base64 vive no banco: na API C# ele fica na tabela
// `arquivos` (chaves fotos/<key>, semeadas pelo database/seed.sql e
// pelo data/mock.json -> imagens.fotos_exemplo) e e servido em
// GET /arquivos/fotos/<key>; no mock TypeScript ele viaja dentro do
// proprio mock.json (imagens.fotos_exemplo) e e decodificado para os
// blobs em /blobs/fotos/<key>. O bundle guarda a copia embutida para
// o painel funcionar igual nos dois modos, sem chamada extra.
import alternador from "../assets-base64/alternador";
import amortecedor from "../assets-base64/amortecedor";
import amortecedorDiant from "../assets-base64/amortecedor-diant";
import bateria from "../assets-base64/bateria";
import bomba from "../assets-base64/bomba";
import correia from "../assets-base64/correia";
import embreagem from "../assets-base64/embreagem";
import farol from "../assets-base64/farol";
import pastilha from "../assets-base64/pastilha";
import radiador from "../assets-base64/radiador";
import retrovisor from "../assets-base64/retrovisor";
import notebook from "../assets-base64/notebook";
import gpu from "../assets-base64/gpu";
import ssd from "../assets-base64/ssd";
import monitor from "../assets-base64/monitor";
import ram from "../assets-base64/ram";

// Ads store the key; new ads can pick any of these or none.
export const PHOTOS: Record<string, { src: string; label: string }> = {
  alternador: { src: alternador, label: "Alternador" },
  amortecedor: { src: amortecedor, label: "Amortecedor traseiro" },
  "amortecedor-diant": { src: amortecedorDiant, label: "Amortecedor dianteiro" },
  bateria: { src: bateria, label: "Bateria" },
  bomba: { src: bomba, label: "Bomba de combustível" },
  correia: { src: correia, label: "Kit correia dentada" },
  embreagem: { src: embreagem, label: "Kit embreagem" },
  farol: { src: farol, label: "Farol" },
  pastilha: { src: pastilha, label: "Pastilha de freio" },
  radiador: { src: radiador, label: "Radiador" },
  retrovisor: { src: retrovisor, label: "Retrovisor" },
  // Informática — the Istranhu store's focus.
  notebook: { src: notebook, label: "Notebook" },
  gpu: { src: gpu, label: "Placa de vídeo" },
  ssd: { src: ssd, label: "SSD NVMe" },
  monitor: { src: monitor, label: "Monitor" },
  ram: { src: ram, label: "Memória RAM" },
};

export function photoSrc(key: string | null | undefined): string | null {
  if (!key) return null;
  return PHOTOS[key]?.src ?? null;
}
