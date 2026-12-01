"use client";

import useSWR from "swr";
import { Area, CartesianGrid, ComposedChart, Line, ReferenceLine, XAxis, YAxis } from "recharts";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { ChartContainer, ChartTooltip, type ChartConfig } from "@/components/ui/chart";
import { Skeleton } from "@/components/ui/skeleton";
import { AvisoActualizacaoFalhada, podeManterDadosAnteriores } from "@/components/aviso-actualizacao";
import { EstadoBadge } from "@/components/estado";
import { dataHora, graus, hora, numero } from "@/lib/formato";
import type { GraficoSensor } from "@/lib/tipos";

const configuracao = {
  media: { label: "Média horária", color: "var(--foreground)" },
  faixa: { label: "Mínimo–máximo", color: "var(--muted-foreground)" },
  previsao: { label: "Previsão", color: "var(--estado-critico)" },
} satisfies ChartConfig;

type Ponto = { t: number; media?: number; faixa?: [number, number]; previsao?: number };

/**
 * Gráfico de um sensor (RF-30): média horária com a faixa mínimo–máximo das últimas 72 h, as linhas dos
 * limites de atenção e crítico e a previsão (a recta da velocidade de subida prolongada até ao crítico).
 */
export function GraficoSensorPainel({ sensorId }: { sensorId: string }) {
  const { data, error } = useSWR<GraficoSensor>(`sensores/${sensorId}/grafico?horas=72`);

  if (error && (!data || !podeManterDadosAnteriores(error))) return <Alert variant="destructive"><AlertDescription>{error.message}</AlertDescription></Alert>;
  if (!data) return <Skeleton className="h-80 w-full" />;

  const pontos: Ponto[] = [
    ...data.historico.map((h) => ({ t: Date.parse(h.hora) + 30 * 60_000, media: h.media, faixa: [h.minimo, h.maximo] as [number, number] })),
    ...data.previsao.map((p) => ({ t: Date.parse(p.dataHora), previsao: p.temperatura })),
  ].sort((a, b) => a.t - b.t);

  const valores = pontos.flatMap((p) => [p.media, p.previsao, ...(p.faixa ?? [])]).filter((v): v is number => v !== undefined);
  const minimo = Math.floor(Math.min(...valores, data.limites.temperaturaAtencao - 6));
  const maximo = Math.ceil(Math.max(...valores, data.limites.temperaturaCritica + 1));

  return (
    <div className="space-y-4">
      {error && <AvisoActualizacaoFalhada erro={error} />}
      <div className="flex flex-wrap items-center gap-2">
        <EstadoBadge estado={data.estado} />
        <span className="text-sm text-muted-foreground">
          Cabo {data.cabo}, nível {data.nivel} ({numero(data.alturaMetros)} m)
        </span>
      </div>

      <dl className="grid grid-cols-2 gap-3 sm:grid-cols-4">
        <Valor titulo="Temperatura actual" valor={graus(data.temperatura)} />
        <Valor titulo="Velocidade (72 h)" valor={data.velocidadeGrausDia === null ? "—" : `${numero(data.velocidadeGrausDia, 2)} °C/dia`} />
        <Valor titulo="Dias até ao crítico" valor={data.diasAteCritico === null ? "—" : numero(data.diasAteCritico)} />
        <Valor titulo="Crítico previsto" valor={data.criticoPrevistoEm ? dataHora(data.criticoPrevistoEm) : "—"} />
      </dl>

      {data.motivo && (
        <Alert>
          <AlertDescription>{data.motivo}</AlertDescription>
        </Alert>
      )}

      {pontos.length === 0 ? (
        <p className="py-10 text-center text-sm text-muted-foreground">Sem leituras nas últimas 72 h.</p>
      ) : (
        <ChartContainer config={configuracao} className="aspect-auto h-80 w-full">
          <ComposedChart data={pontos} margin={{ left: 0, right: 12, top: 8 }}>
            <CartesianGrid vertical={false} />
            <XAxis dataKey="t" type="number" scale="time" domain={["dataMin", "dataMax"]} tickFormatter={(t: number) => hora(t)} minTickGap={40} />
            <YAxis domain={[minimo, maximo]} tickFormatter={(v: number) => `${v}°`} width={40} />
            <ChartTooltip
              content={({ active, payload }) => {
                const p = active ? (payload?.[0]?.payload as Ponto | undefined) : undefined;
                if (!p) return null;
                return (
                  <div className="rounded-md border bg-background px-3 py-2 text-xs shadow">
                    <p className="font-medium">{hora(p.t)}</p>
                    {p.media !== undefined && <p>Média: {graus(p.media)} (mín. {graus(p.faixa?.[0])}, máx. {graus(p.faixa?.[1])})</p>}
                    {p.previsao !== undefined && <p className="text-critico">Previsão: {graus(p.previsao)}</p>}
                  </div>
                );
              }}
            />
            <ReferenceLine y={data.limites.temperaturaAtencao} stroke="var(--estado-atencao)" strokeDasharray="6 4"
              label={{ value: `Atenção ${graus(data.limites.temperaturaAtencao)}`, position: "insideTopLeft", fontSize: 11, fill: "var(--estado-atencao)" }} />
            <ReferenceLine y={data.limites.temperaturaCritica} stroke="var(--estado-critico)" strokeDasharray="6 4"
              label={{ value: `Crítico ${graus(data.limites.temperaturaCritica)}`, position: "insideTopLeft", fontSize: 11, fill: "var(--estado-critico)" }} />
            <ReferenceLine x={Date.parse(data.ate)} stroke="var(--muted-foreground)" label={{ value: "agora", position: "top", fontSize: 11 }} />
            <Area dataKey="faixa" stroke="none" fill="var(--color-faixa)" fillOpacity={0.15} isAnimationActive={false} connectNulls />
            <Line dataKey="media" stroke="var(--color-media)" dot={false} strokeWidth={2} isAnimationActive={false} connectNulls />
            <Line dataKey="previsao" stroke="var(--color-previsao)" strokeDasharray="5 5" dot={false} strokeWidth={2} isAnimationActive={false} connectNulls />
          </ComposedChart>
        </ChartContainer>
      )}
      <p className="text-xs text-muted-foreground">
        A previsão prolonga a velocidade de subida actual. É uma estimativa: muda se a tendência mudar.
      </p>
    </div>
  );
}

function Valor({ titulo, valor }: { titulo: string; valor: string }) {
  return (
    <div className="rounded-lg border p-3">
      <dt className="text-xs text-muted-foreground">{titulo}</dt>
      <dd className="text-base font-semibold tabular-nums">{valor}</dd>
    </div>
  );
}
