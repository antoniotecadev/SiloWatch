import { AlertTriangle, CheckCircle2, CircleDashed, OctagonAlert, Unplug } from "lucide-react";
import type { LucideIcon } from "lucide-react";
import { cn } from "@/lib/utils";
import type { EstadoSensor, EstadoSilo, Severidade } from "@/lib/tipos";

type Estado = EstadoSilo | EstadoSensor;

/** RNF-12: o estado nunca depende só da cor. Cada um tem texto e ícone. */
export const ESTADOS: Record<Estado, { texto: string; icone: LucideIcon; classe: string; fundo: string }> = {
  Normal: { texto: "Normal", icone: CheckCircle2, classe: "text-normal border-normal/40", fundo: "bg-normal/10" },
  Atencao: { texto: "Atenção", icone: AlertTriangle, classe: "text-atencao border-atencao/50", fundo: "bg-atencao/15" },
  Critico: { texto: "Crítico", icone: OctagonAlert, classe: "text-critico border-critico/50", fundo: "bg-critico/15" },
  Avariado: { texto: "Avariado", icone: Unplug, classe: "text-avariado border-avariado/40", fundo: "bg-avariado/10" },
  SemDados: { texto: "Sem dados", icone: CircleDashed, classe: "text-semdados border-semdados/40", fundo: "bg-semdados/10" },
};

export function EstadoBadge({ estado, className }: { estado: Estado; className?: string }) {
  const e = ESTADOS[estado];
  const Icone = e.icone;
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-xs font-medium whitespace-nowrap",
        e.classe,
        e.fundo,
        className,
      )}
    >
      <Icone className="size-3.5" aria-hidden />
      {e.texto}
    </span>
  );
}

export function SeveridadeBadge({ severidade, tecnico }: { severidade: Severidade; tecnico?: boolean }) {
  if (tecnico) {
    return (
      <span className="inline-flex items-center gap-1 rounded-full border border-avariado/40 bg-avariado/10 px-2 py-0.5 text-xs font-medium text-avariado">
        <Unplug className="size-3.5" aria-hidden />
        Técnico
      </span>
    );
  }
  return <EstadoBadge estado={severidade} />;
}

/** Barra do índice de risco (0–100) com o número ao lado. */
export function BarraRisco({ indice }: { indice: number }) {
  const cor = indice >= 60 ? "bg-critico" : indice >= 30 ? "bg-atencao" : "bg-normal";
  return (
    <div className="flex items-center gap-2" title={`Índice de risco ${indice} em 100`}>
      <div className="h-2 flex-1 overflow-hidden rounded-full bg-muted" role="meter" aria-valuenow={indice} aria-valuemin={0} aria-valuemax={100} aria-label="Índice de risco">
        <div className={cn("h-full rounded-full transition-all", cor)} style={{ width: `${Math.max(2, indice)}%` }} />
      </div>
      <span className="w-8 text-right text-sm font-semibold tabular-nums">{indice}</span>
    </div>
  );
}
