"use client";

import Link from "next/link";
import useSWR from "swr";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Card, CardContent } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { AvisoActualizacaoFalhada, podeManterDadosAnteriores } from "@/components/aviso-actualizacao";
import { EstadoBadge } from "@/components/estado";
import { data, kwanzas, numero, toneladas } from "@/lib/formato";
import type { PosicaoEscoamento } from "@/lib/tipos";

const CRITERIOS: Record<PosicaoEscoamento["criterio"], string> = {
  Risco: "decidido pelo índice de risco",
  DiasAteCritico: "decidido pelos dias até ao crítico",
  Humidade: "decidido pela humidade à entrada",
  DataEntrada: "decidido pela data de entrada (FIFO)",
};

/**
 * RF-27 / HU-05: ordem de escoamento sugerida (RN-08), com a justificação de cada posição.
 * Critérios, por ordem: índice de risco, dias até ao crítico, humidade à entrada, data de entrada.
 */
export function EscoamentoUnidade({ unidadeId }: { unidadeId: string }) {
  const { data: ordem, error } = useSWR<PosicaoEscoamento[]>(`escoamento?unidadeId=${unidadeId}`);

  if (error && (!ordem || !podeManterDadosAnteriores(error))) return <Alert variant="destructive"><AlertDescription>{error.message}</AlertDescription></Alert>;
  if (!ordem) return <Skeleton className="h-64 w-full rounded-xl" />;
  if (ordem.length === 0) return <Alert><AlertDescription>Nenhum silo com stock nesta unidade.</AlertDescription></Alert>;

  return (
    <div className="space-y-3">
      {error && <AvisoActualizacaoFalhada erro={error} />}
      <p className="text-sm text-muted-foreground">
        Para vender ou moer primeiro o grão mais arriscado. Ordem: índice de risco, depois dias até ao crítico, depois
        humidade à entrada e, por fim, o mais antigo primeiro.
      </p>
      <ol className="space-y-3">
        {ordem.map((p) => (
          <li key={p.siloId}>
            <Card className="gap-0 py-4">
              <CardContent className="flex gap-4">
                <span className="flex size-10 shrink-0 items-center justify-center rounded-full bg-muted text-lg font-semibold tabular-nums">
                  {p.posicao}
                </span>
                <div className="min-w-0 flex-1 space-y-2">
                  <div className="flex flex-wrap items-center gap-2">
                    <Link href={`/silos/${p.siloId}`} className="text-base font-semibold hover:underline">Silo {p.codigo}</Link>
                    <EstadoBadge estado={p.estado} />
                    <span className="text-xs text-muted-foreground">{CRITERIOS[p.criterio]}</span>
                  </div>
                  <p>{p.justificacao}</p>
                  <dl className="flex flex-wrap gap-x-5 gap-y-1 text-xs text-muted-foreground">
                    <div><dt className="inline">Stock: </dt><dd className="inline font-medium text-foreground">{toneladas(p.stockToneladas)}</dd></div>
                    <div><dt className="inline">Risco: </dt><dd className="inline font-medium text-foreground">{p.indiceRisco}</dd></div>
                    <div><dt className="inline">Crítico em: </dt><dd className="inline font-medium text-foreground">{p.diasAteCritico === null ? "—" : `${numero(p.diasAteCritico)} dias`}</dd></div>
                    <div><dt className="inline">Humidade à entrada: </dt><dd className="inline font-medium text-foreground">{p.humidadeEntrada === null ? "—" : `${numero(p.humidadeEntrada)}%`}</dd></div>
                    <div><dt className="inline">Lote mais antigo: </dt><dd className="inline font-medium text-foreground">{data(p.dataEntrada)}</dd></div>
                    {p.valorRiscoKz > 0 && (
                      <div><dt className="inline">Em risco: </dt><dd className="inline font-medium text-critico">{toneladas(p.toneladasRisco)} · {kwanzas(p.valorRiscoKz)}</dd></div>
                    )}
                  </dl>
                </div>
              </CardContent>
            </Card>
          </li>
        ))}
      </ol>
      <p className="text-xs text-muted-foreground">Os valores em risco são estimativas (RN-07).</p>
    </div>
  );
}
