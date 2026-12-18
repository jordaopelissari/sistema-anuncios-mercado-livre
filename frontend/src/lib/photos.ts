import alternator from "../assets-base64/alternator";
import shockAbsorber from "../assets-base64/shock-absorber";
import frontShockAbsorber from "../assets-base64/front-shock-absorber";
import battery from "../assets-base64/battery";
import fuelPump from "../assets-base64/fuel-pump";
import timingBelt from "../assets-base64/timing-belt";
import clutch from "../assets-base64/clutch";
import headlight from "../assets-base64/headlight";
import brakePad from "../assets-base64/brake-pad";
import radiator from "../assets-base64/radiator";
import mirror from "../assets-base64/mirror";
import notebook from "../assets-base64/notebook";
import gpu from "../assets-base64/gpu";
import ssd from "../assets-base64/ssd";
import monitor from "../assets-base64/monitor";
import ram from "../assets-base64/ram";

export const PHOTOS: Record<string, { src: string; label: string }> = {
  alternador: { src: alternator, label: "Alternador" },
  amortecedor: { src: shockAbsorber, label: "Amortecedor traseiro" },
  "amortecedor-diant": { src: frontShockAbsorber, label: "Amortecedor dianteiro" },
  bateria: { src: battery, label: "Bateria" },
  bomba: { src: fuelPump, label: "Bomba de combustível" },
  correia: { src: timingBelt, label: "Kit correia dentada" },
  embreagem: { src: clutch, label: "Kit embreagem" },
  farol: { src: headlight, label: "Farol" },
  pastilha: { src: brakePad, label: "Pastilha de freio" },
  radiador: { src: radiator, label: "Radiador" },
  retrovisor: { src: mirror, label: "Retrovisor" },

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
