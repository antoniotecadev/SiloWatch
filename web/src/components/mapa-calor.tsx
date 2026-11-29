"use client";

import { ESTADOS } from "@/components/estado";
import { Tooltip, TooltipContent, TooltipTrigger } from "@/components/ui/tooltip";
import { graus, numero } from "@/lib/formato";
import type { Limites, MapaSilo, SensorMapa } from "@/lib/tipos";
import { cn } from "@/lib/utils";

/**
 * Cor de uma temperatura: verde bem abaixo do limite de atenção, âmbar no limite de atenção, vermelho no
 * crítico. Interpolação em OKLCH (tom 150 → 75 → 27).
 */
export function corTemperatura(t: number, limites: Limites): string {
  const inicio = limites.temperaturaAtencao - 6;
  const f = Math.min(1, Math.max(0, (t - inicio) / (limites.temperaturaCritica - inicio)));
  const meio = (limites.temperaturaAtencao - inicio) / (limites.temperaturaCritica - inicio);
  const tom = f <= meio ? 150 - (75 * f) / meio : 75 - (48 * (f - meio)) / (1 - meio);
  const luz = 0.9 - 0.2 * f;
  const croma = 0.06 + 0.14 * f;
  return `oklch(${luz} ${croma} ${tom})`;
}

/**
 * Mapa de calor (RF-29, HU-03): cabos em colunas, níveis em linhas (o topo do silo em cima), com o valor
 * de cada sensor. Um sensor avariado aparece às riscas com "sem dados válidos"; o estado vem sempre com
 * ícone, não só com a cor (RNF-12).
 */
export function MapaCalor({ mapa, seleccionado, aoEscolher }: {
  mapa: MapaSilo;
  seleccionado?: string | null;
  aoEscolher: (sensor: SensorMapa) => void;
}) {
  const niveis = Array.from({ length: mapa.numeroNiveis }, (_, i) => mapa.numeroNiveis - i);
  const altura = (nivel: number) => mapa.cabos.flatMap((c) => c.sensores).find((s) => s.nivel === nivel)?.alturaMetros;

  return (
    <div className="overflow-x-auto">
      <table className="w-full border-separate border-spacing-1 text-center">
        <thead>
          <tr>
            <th className="w-20 text-left text-xs font-normal text-muted-foreground">Nível</th>
            {mapa.cabos.map((c) => (
              <th key={c.numero} className="text-xs font-medium text-muted-foreground">Cabo {c.numero}</th>
            ))}
          </tr>
        </thead>
        <tbody>
          {niveis.map((nivel) => (
            <tr key={nivel}>
              <th scope="row" className="text-left text-xs font-normal whitespace-nowrap text-muted-foreground">
                N{nivel} <span className="hidden sm:inline">· {numero(altura(nivel) ?? 0)} m</span>
              </th>
              {mapa.cabos.map((cabo) => {
                const sensor = cabo.sensores.find((s) => s.nivel === nivel);
                return (
                  <td key={cabo.numero} className="p-0">
                    {sensor ? (
                      <Celula sensor={sensor} limites={mapa.limites} activa={seleccionado === sensor.id} aoEscolher={aoEscolher} />
                    ) : (
                      <div className="h-12 rounded-md bg-muted/40" />
                    )}
                  </td>
                );
              })}
            </tr>
          ))}
        </tbody>
      </table>
      <Legenda limites={mapa.limites} />
    </div>
  );
}

function Celula({ sensor, limites, activa, aoEscolher }: {
  sensor: SensorMapa;
  limites: Limites;
  activa: boolean;
  aoEscolher: (s: SensorMapa) => void;
}) {
  const estado = ESTADOS[sensor.estado];
  const Icone = estado.icone;
  const valido = sensor.temperatura !== null && sensor.estado !== "Avariado";

  return (
    <Tooltip>
      <TooltipTrigger asChild>
        <button
          type="button"
          onClick={() => aoEscolher(sensor)}
          aria-label={`${sensor.endereco}: ${valido ? graus(sensor.temperatura) : "sem dados válidos"}, ${estado.texto}`}
          className={cn(
            "relative flex h-12 w-full min-w-14 flex-col items-center justify-center rounded-md border text-sm font-semibold tabular-nums text-neutral-900 transition",
            "hover:ring-2 hover:ring-ring focus-visible:ring-2 focus-visible:ring-ring focus-visible:outline-none",
            activa && "ring-2 ring-foreground",
            sensor.estado === "Avariado" && "padrao-avariado border-avariado/50 text-avariado",
            sensor.estado === "SemDados" && "border-dashed bg-muted text-muted-foreground",
            sensor.estado === "Critico" && "border-critico border-2",
            sensor.estado === "Atencao" && "border-atencao border-2",
          )}
          style={valido ? { backgroundColor: corTemperatura(sensor.temperatura!, limites) } : undefined}
        >
          {valido ? numero(sensor.temperatura) : <span className="text-[10px] leading-tight font-normal">sem dados válidos</span>}
          {sensor.estado !== "Normal" && sensor.estado !== "SemDados" && (
            <Icone className="absolute top-0.5 right-0.5 size-3" aria-hidden />
          )}
        </button>
      </TooltipTrigger>
      <TooltipContent className="max-w-72">
        <p className="font-medium">{sensor.endereco} · {estado.texto}</p>
        {valido && <p>{graus(sensor.temperatura)}{sensor.velocidadeGrausDia !== null && ` · ${numero(sensor.velocidadeGrausDia, 2)} °C/dia`}</p>}
        {sensor.motivo && <p className="mt-1 opacity-90">{sensor.motivo}</p>}
      </TooltipContent>
    </Tooltip>
  );
}

function Legenda({ limites }: { limites: Limites }) {
  const pontos = [limites.temperaturaAtencao - 6, limites.temperaturaAtencao - 3, limites.temperaturaAtencao, limites.temperaturaCritica];
  return (
    <div className="mt-3 flex flex-wrap items-center gap-x-4 gap-y-2 text-xs text-muted-foreground">
      {pontos.map((t) => (
        <span key={t} className="inline-flex items-center gap-1.5">
          <span className="size-3 rounded-sm border" style={{ backgroundColor: corTemperatura(t, limites) }} />
          {graus(t)}
        </span>
      ))}
      <span className="inline-flex items-center gap-1.5">
        <span className="padrao-avariado size-3 rounded-sm border" /> avariado
      </span>
      <span>Atenção a partir de {graus(limites.temperaturaAtencao)}; crítico a partir de {graus(limites.temperaturaCritica)}.</span>
    </div>
  );
}
