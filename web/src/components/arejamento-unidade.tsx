"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import useSWR, { useSWRConfig } from "swr";
import { toast } from "sonner";
import { Bar, CartesianGrid, ComposedChart, Line, ReferenceArea, ReferenceLine, XAxis, YAxis } from "recharts";
import { CloudRain, Droplets, Fan, Loader2, Thermometer } from "lucide-react";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { ChartContainer, ChartTooltip, type ChartConfig } from "@/components/ui/chart";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Label } from "@/components/ui/label";
import { Skeleton } from "@/components/ui/skeleton";
import { Textarea } from "@/components/ui/textarea";
import { AvisoActualizacaoFalhada, podeManterDadosAnteriores } from "@/components/aviso-actualizacao";
import { EstadoBadge } from "@/components/estado";
import { pode, useUtilizador } from "@/components/sessao-provider";
import { enviar } from "@/lib/cliente";
import { dataHora, diaRelativo, graus, hora, horaCurta, numero } from "@/lib/formato";
import type { ArejamentoSilo, ArejamentoUnidade, DecisaoArejamento, JanelaArejamento } from "@/lib/tipos";

const configuracao = {
  temperatura: { label: "Temperatura exterior", color: "var(--estado-critico)" },
  humidade: { label: "Humidade relativa", color: "oklch(0.6 0.12 240)" },
  chuva: { label: "Chuva", color: "oklch(0.6 0.12 240)" },
} satisfies ChartConfig;

/** RF-23 / RF-24 / HU-04: meteorologia das próximas 48 h e janelas de arejamento de cada silo. */
export function ArejamentoUnidadePainel({ unidadeId }: { unidadeId: string }) {
  const chave = `unidades/${unidadeId}/arejamento`;
  const { data, error } = useSWR<ArejamentoUnidade>(chave);
  const utilizador = useUtilizador();

  if (error && (!data || !podeManterDadosAnteriores(error))) return <Alert variant="destructive"><AlertDescription>{error.message}</AlertDescription></Alert>;
  if (!data) return <Skeleton className="h-96 w-full rounded-xl" />;

  const principal = data.silos.find((s) => s.janelas.length > 0);

  return (
    <div className="space-y-6">
      {error && <AvisoActualizacaoFalhada erro={error} />}
      <Card>
        <CardHeader className="flex flex-row flex-wrap items-start justify-between gap-3">
          <div>
            <CardTitle>Meteorologia de {data.unidade} · próximas 48 h</CardTitle>
            <CardDescription>
              Fonte: <strong>{data.fonte}</strong>
              {data.emCache && " (última previsão guardada: o serviço não respondeu)"} · actualizada {dataHora(data.obtidaEm)}
            </CardDescription>
          </div>
          {pode.demonstracao(utilizador.perfil) && <TrocarFonte chave={chave} fonte={data.fonte} />}
        </CardHeader>
        <CardContent className="space-y-4">
          {data.agora && (
            <div className="flex flex-wrap gap-4 text-sm">
              <span className="inline-flex items-center gap-1.5"><Thermometer className="size-4" aria-hidden /> Agora {graus(data.agora.temperatura)}</span>
              <span className="inline-flex items-center gap-1.5"><Droplets className="size-4" aria-hidden /> {numero(data.agora.humidadeRelativa, 0)}% de humidade</span>
              {data.agora.chuva && <span className="inline-flex items-center gap-1.5"><CloudRain className="size-4" aria-hidden /> chuva</span>}
            </div>
          )}
          <GraficoMeteo dados={data} destaque={principal} />
        </CardContent>
      </Card>

      <div className="space-y-3">
        <h2 className="text-lg font-semibold">Recomendação por silo <span className="text-sm font-normal text-muted-foreground">(maior risco primeiro)</span></h2>
        <div className="grid gap-3 lg:grid-cols-2">
          {data.silos.map((s) => <CartaoArejamento key={s.siloId} silo={s} chave={chave} />)}
        </div>
      </div>
    </div>
  );
}

function GraficoMeteo({ dados, destaque }: { dados: ArejamentoUnidade; destaque?: ArejamentoSilo }) {
  const pontos = dados.previsao.map((h) => ({
    t: Date.parse(h.hora),
    temperatura: h.temperatura,
    humidade: h.humidadeRelativa,
    chuva: h.chuva ? Math.max(h.precipitacaoMm, 0.5) : 0,
  }));
  if (pontos.length === 0) return <p className="text-sm text-muted-foreground">Sem previsão.</p>;
  const limiteAr = destaque?.temperaturaGrao != null ? destaque.temperaturaGrao - destaque.deltaTMinimo : null;

  return (
    <div className="space-y-2">
      <ChartContainer config={configuracao} className="aspect-auto h-72 w-full">
        <ComposedChart data={pontos} margin={{ left: 0, right: 0, top: 8 }}>
          <CartesianGrid vertical={false} />
          <XAxis dataKey="t" type="number" scale="time" domain={["dataMin", "dataMax"]} tickFormatter={(t: number) => hora(t)} minTickGap={50} />
          <YAxis yAxisId="t" tickFormatter={(v: number) => `${v}°`} width={36} domain={["dataMin - 2", "dataMax + 2"]} />
          <YAxis yAxisId="h" orientation="right" tickFormatter={(v: number) => `${v}%`} width={40} domain={[0, 100]} />
          {destaque?.janelas.map((j) => (
            <ReferenceArea key={j.inicio} yAxisId="t" x1={Date.parse(j.inicio)} x2={Date.parse(j.fim)} fill="var(--estado-normal)" fillOpacity={0.15}
              label={{ value: `Arejar ${destaque.codigo}`, position: "insideTop", fontSize: 11, fill: "var(--estado-normal)" }} />
          ))}
          {limiteAr !== null && (
            <ReferenceLine yAxisId="t" y={limiteAr} stroke="var(--estado-normal)" strokeDasharray="6 4"
              label={{ value: `Ar abaixo de ${graus(limiteAr)} (grão do ${destaque!.codigo} − ${numero(destaque!.deltaTMinimo, 0)} °C)`, position: "insideBottomLeft", fontSize: 11, fill: "var(--estado-normal)" }} />
          )}
          <ReferenceLine yAxisId="h" y={destaque?.humidadeMaxima ?? 75} stroke="var(--color-humidade)" strokeDasharray="2 4" />
          <Bar yAxisId="h" dataKey="chuva" fill="var(--color-chuva)" fillOpacity={0.5} barSize={6} isAnimationActive={false} />
          <Line yAxisId="t" dataKey="temperatura" stroke="var(--color-temperatura)" dot={false} strokeWidth={2} isAnimationActive={false} />
          <Line yAxisId="h" dataKey="humidade" stroke="var(--color-humidade)" dot={false} strokeWidth={1.5} isAnimationActive={false} />
          <ChartTooltip
            content={({ active, payload }) => {
              const p = active ? (payload?.[0]?.payload as (typeof pontos)[number] | undefined) : undefined;
              if (!p) return null;
              return (
                <div className="rounded-md border bg-background px-3 py-2 text-xs shadow">
                  <p className="font-medium">{hora(p.t)}</p>
                  <p>{graus(p.temperatura)} · {numero(p.humidade, 0)}% de humidade{p.chuva > 0 ? " · chuva" : ""}</p>
                </div>
              );
            }}
          />
        </ComposedChart>
      </ChartContainer>
      <p className="text-xs text-muted-foreground">
        Linha vermelha: temperatura exterior. Linha azul: humidade (limite a tracejado). Barras: chuva prevista.
        {destaque && " A verde, as janelas do silo com maior risco."}
      </p>
    </div>
  );
}

function CartaoArejamento({ silo, chave }: { silo: ArejamentoSilo; chave: string }) {
  const utilizador = useUtilizador();
  const r = silo.recomendada;
  return (
    <Card className="gap-3">
      <CardHeader className="flex flex-row items-start justify-between gap-2">
        <div>
          <CardTitle><Link href={`/silos/${silo.siloId}`} className="hover:underline">Silo {silo.codigo}</Link></CardTitle>
          <CardDescription>
            Grão a {graus(silo.temperaturaGrao)} · ventiladores de {numero(silo.potenciaKw, 0)} kW · risco {silo.indiceRisco}
          </CardDescription>
        </div>
        <EstadoBadge estado={silo.estado} />
      </CardHeader>
      <CardContent className="space-y-3">
        {r ? (
          <div className="rounded-lg border border-normal/40 bg-normal/10 p-3">
            <p className="flex items-center gap-2 font-semibold text-normal">
              <Fan className="size-4" aria-hidden /> Arejar {diaRelativo(r.inicio)} das {horaCurta(r.inicio)} às {horaCurta(r.fim)}
            </p>
            <p className="text-sm">{r.horas} h · cerca de {numero(r.energiaKWh, 0)} kWh · ar {graus(r.diferencaMedia)} mais frio, {numero(r.humidadeMedia, 0)}% de humidade</p>
          </div>
        ) : (
          <Alert>
            <AlertTitle>Não arejar nas próximas 48 h</AlertTitle>
          </Alert>
        )}
        <p className="text-sm text-muted-foreground">{silo.explicacao}</p>
        {silo.janelas.length > 1 && (
          <ul className="space-y-1 text-xs text-muted-foreground">
            {silo.janelas.slice(1).map((j) => (
              <li key={j.inicio}>Também: {diaRelativo(j.inicio)} das {horaCurta(j.inicio)} às {horaCurta(j.fim)} ({j.horas} h, {numero(j.energiaKWh, 0)} kWh)</li>
            ))}
          </ul>
        )}
        {r && pode.decidirArejamento(utilizador.perfil) && <BotoesDecisao siloId={silo.siloId} janela={r} chave={chave} />}
        {silo.decisoes.length > 0 && <Decisoes siloId={silo.siloId} decisoes={silo.decisoes} chave={chave} />}
      </CardContent>
    </Card>
  );
}

function BotoesDecisao({ siloId, janela, chave }: { siloId: string; janela: JanelaArejamento; chave: string }) {
  const { mutate } = useSWRConfig();
  const [aCorrer, setACorrer] = useState(false);
  const [rejeitar, setRejeitar] = useState(false);

  async function decidir(aceitar: boolean, nota?: string) {
    setACorrer(true);
    try {
      await enviar(`silos/${siloId}/arejamento/decisoes`, "POST", { inicio: janela.inicio, fim: janela.fim, energiaKWh: janela.energiaKWh, aceitar, nota });
      toast.success(aceitar ? "Recomendação aceite" : "Recomendação rejeitada");
      setRejeitar(false);
      await mutate(chave);
    } catch (e) {
      toast.error("Não foi possível", { description: (e as Error).message });
    } finally {
      setACorrer(false);
    }
  }

  async function submeterRejeicao(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    await decidir(false, String(new FormData(evento.currentTarget).get("nota") ?? ""));
  }

  return (
    <div className="flex gap-2">
      <Button size="sm" disabled={aCorrer} onClick={() => decidir(true)}>
        {aCorrer && <Loader2 className="animate-spin" aria-hidden />} Aceitar
      </Button>
      <Button size="sm" variant="outline" disabled={aCorrer} onClick={() => setRejeitar(true)}>Rejeitar…</Button>
      <Dialog open={rejeitar} onOpenChange={setRejeitar}>
        <DialogContent>
          <form onSubmit={submeterRejeicao} className="space-y-4">
            <DialogHeader>
              <DialogTitle>Rejeitar a recomendação</DialogTitle>
              <DialogDescription>Indique o motivo (fica registado, RF-25).</DialogDescription>
            </DialogHeader>
            <div className="space-y-2">
              <Label htmlFor="nota">Motivo</Label>
              <Textarea id="nota" name="nota" required maxLength={500} placeholder="Ex.: ventiladores em manutenção." />
            </div>
            <DialogFooter><Button type="submit" disabled={aCorrer}>Rejeitar</Button></DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  );
}

function Decisoes({ siloId, decisoes, chave }: { siloId: string; decisoes: DecisaoArejamento[]; chave: string }) {
  const { mutate } = useSWRConfig();
  const utilizador = useUtilizador();
  async function executada(id: string) {
    try {
      await enviar(`silos/${siloId}/arejamento/decisoes/${id}/executada`, "POST");
      toast.success("Arejamento marcado como executado");
      await mutate(chave);
    } catch (e) {
      toast.error("Não foi possível", { description: (e as Error).message });
    }
  }
  return (
    <div className="space-y-1 border-t pt-2">
      <p className="text-xs font-medium">Decisões recentes</p>
      {decisoes.map((d) => (
        <div key={d.id} className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted-foreground">
          <span>
            {d.estado} por {d.executadaPor ?? d.registadaPor} · {horaCurta(d.inicio)}–{horaCurta(d.fim)} de {diaRelativo(d.inicio)}
            {d.nota && ` · ${d.nota}`}
          </span>
          {d.estado === "Aceite" && pode.decidirArejamento(utilizador.perfil) && (
            <Button size="sm" variant="ghost" className="h-6 px-2" onClick={() => executada(d.id)}>Marcar executada</Button>
          )}
        </div>
      ))}
    </div>
  );
}

/** Só Técnico e Administrador: alterna entre a meteorologia real e a de demonstração. */
function TrocarFonte({ chave, fonte }: { chave: string; fonte: string }) {
  const { mutate } = useSWRConfig();
  const [aCorrer, setACorrer] = useState(false);
  const real = !fonte.startsWith("Demonstração");

  async function trocar() {
    setACorrer(true);
    try {
      await enviar("demo/meteorologia", "PUT", { fonte: real ? "Demonstracao" : "Real" });
      await mutate((k) => typeof k === "string" && (k.includes("arejamento") || k.includes("meteorologia")));
      await mutate(chave);
    } catch (e) {
      toast.error("Não foi possível", { description: (e as Error).message });
    } finally {
      setACorrer(false);
    }
  }

  return (
    <Button size="sm" variant="outline" disabled={aCorrer} onClick={trocar} title="Demonstração: alterna a fonte da meteorologia">
      {aCorrer && <Loader2 className="animate-spin" aria-hidden />}
      {real ? "Usar previsão de demonstração" : "Usar meteorologia real"}
    </Button>
  );
}
