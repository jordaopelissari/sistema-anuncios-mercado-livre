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
  "01a28b99-2864-7064-8006-000000000064": { src: alternator, label: "Alternador" },
  "01a28b99-2865-7065-8006-000000000065": { src: shockAbsorber, label: "Amortecedor traseiro" },
  "01a28b99-2866-7066-8006-000000000066": { src: frontShockAbsorber, label: "Amortecedor dianteiro" },
  "01a28b99-2867-7067-8006-000000000067": { src: battery, label: "Bateria" },
  "01a28b99-2868-7068-8006-000000000068": { src: fuelPump, label: "Bomba de combustível" },
  "01a28b99-2869-7069-8006-000000000069": { src: timingBelt, label: "Kit correia dentada" },
  "01a28b99-286a-706a-8006-00000000006a": { src: clutch, label: "Kit embreagem" },
  "01a28b99-286b-706b-8006-00000000006b": { src: headlight, label: "Farol" },
  "01a28b99-286c-706c-8006-00000000006c": { src: brakePad, label: "Pastilha de freio" },
  "01a28b99-286d-706d-8006-00000000006d": { src: radiator, label: "Radiador" },
  "01a28b99-286e-706e-8006-00000000006e": { src: mirror, label: "Retrovisor" },

  "01a28b99-286f-706f-8006-00000000006f": { src: notebook, label: "Notebook" },
  "01a28b99-2870-7070-8007-000000000070": { src: gpu, label: "Placa de vídeo" },
  "01a28b99-2871-7071-8007-000000000071": { src: ssd, label: "SSD NVMe" },
  "01a28b99-2872-7072-8007-000000000072": { src: monitor, label: "Monitor" },
  "01a28b99-2873-7073-8007-000000000073": { src: ram, label: "Memória RAM" },
};

export function photoSrc(key: string | null | undefined): string | null {
  if (!key) return null;
  return PHOTOS[key]?.src ?? null;
}
