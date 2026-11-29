// RNF-13: vírgula decimal, °C e hora de Luanda, seja qual for o fuso do browser.

const FUSO = "Africa/Luanda";

export function numero(valor: number | null | undefined, casas = 1): string {
  if (valor === null || valor === undefined || Number.isNaN(valor)) return "—";
  return new Intl.NumberFormat("pt-PT", { minimumFractionDigits: casas, maximumFractionDigits: casas }).format(valor);
}

export function graus(valor: number | null | undefined): string {
  return valor === null || valor === undefined ? "—" : `${numero(valor)} °C`;
}

export function dataHora(iso: string | null | undefined): string {
  if (!iso) return "—";
  return new Intl.DateTimeFormat("pt-PT", { timeZone: FUSO, dateStyle: "short", timeStyle: "short" }).format(new Date(iso));
}

export function hora(iso: string | number): string {
  return new Intl.DateTimeFormat("pt-PT", { timeZone: FUSO, day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit" })
    .format(new Date(iso));
}

/** "há 5 min", "há 2 h", "há 3 dias". */
export function haQuanto(iso: string | null | undefined): string {
  if (!iso) return "nunca";
  const minutos = Math.max(0, Math.round((Date.now() - new Date(iso).getTime()) / 60000));
  if (minutos < 1) return "agora mesmo";
  if (minutos < 60) return `há ${minutos} min`;
  const horas = Math.round(minutos / 60);
  if (horas < 48) return `há ${horas} h`;
  return `há ${Math.round(horas / 24)} dias`;
}

export function toneladas(valor: number, casas = 0): string {
  return `${new Intl.NumberFormat("pt-PT", { maximumFractionDigits: casas, useGrouping: "always" }).format(valor)} t`;
}

/** RNF-13: kwanzas com o separador de milhares angolano (espaço), sem casas decimais. Ex.: "3 437 500 Kz". */
export function kwanzas(valor: number | null | undefined): string {
  if (valor === null || valor === undefined) return "—";
  return `${new Intl.NumberFormat("pt-PT", { maximumFractionDigits: 0, useGrouping: "always" }).format(valor)} Kz`;
}

export function data(iso: string | null | undefined): string {
  if (!iso) return "—";
  return new Intl.DateTimeFormat("pt-PT", { timeZone: FUSO, dateStyle: "short" }).format(new Date(iso));
}

/** "02h00" na hora de Luanda. */
export function horaCurta(iso: string | number): string {
  const partes = new Intl.DateTimeFormat("pt-PT", { timeZone: FUSO, hour: "2-digit", minute: "2-digit", hourCycle: "h23" })
    .formatToParts(new Date(iso));
  const h = partes.find((p) => p.type === "hour")?.value ?? "00";
  const m = partes.find((p) => p.type === "minute")?.value ?? "00";
  return `${h}h${m}`;
}

/** "hoje", "amanhã" ou a data, contando os dias em Luanda. */
export function diaRelativo(iso: string): string {
  const dia = (d: Date) => new Intl.DateTimeFormat("en-CA", { timeZone: FUSO }).format(d);
  const alvo = new Date(dia(new Date(iso)));
  const hoje = new Date(dia(new Date()));
  const diferenca = Math.round((alvo.getTime() - hoje.getTime()) / 86_400_000);
  return diferenca === 0 ? "hoje" : diferenca === 1 ? "amanhã" : diferenca === 2 ? "depois de amanhã" : data(iso);
}
