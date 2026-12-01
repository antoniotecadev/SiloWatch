"use client";

import Link from "next/link";
import { useState } from "react";
import useSWR, { useSWRConfig } from "swr";
import { toast } from "sonner";
import { ArrowLeft, Fan, FileText, FlaskConical, History, Loader2, WifiOff } from "lucide-react";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from "@/components/ui/dropdown-menu";
import { Skeleton } from "@/components/ui/skeleton";
import { AvisoActualizacaoFalhada, podeManterDadosAnteriores } from "@/components/aviso-actualizacao";
import { BarraRisco, EstadoBadge, SeveridadeBadge } from "@/components/estado";
import { GraficoSensorPainel } from "@/components/grafico-sensor";
import { MapaCalor } from "@/components/mapa-calor";
import { StockSiloCartao } from "@/components/stock-silo";
import { pode, useUtilizador } from "@/components/sessao-provider";
import { enviar } from "@/lib/cliente";
import { dataHora, diaRelativo, haQuanto, horaCurta, numero } from "@/lib/formato";
import type { Alerta, ArejamentoUnidade, MapaSilo, SensorMapa } from "@/lib/tipos";

export function DetalheSilo({ id }: { id: string }) {
  const { data: mapa, error } = useSWR<MapaSilo>(`silos/${id}/mapa`);
  const [sensor, setSensor] = useState<SensorMapa | null>(null);
  const utilizador = useUtilizador();

  if (error && (!mapa || !podeManterDadosAnteriores(error))) {
    return (
      <Alert variant="destructive">
        <AlertTitle>{error.estado === 403 ? "Sem acesso" : "Não foi possível carregar o silo"}</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (!mapa) return <Skeleton className="h-[480px] w-full rounded-xl" />;

  return (
    <div className="space-y-6">
      {error && <AvisoActualizacaoFalhada erro={error} />}
      <div className="space-y-3">
        <Link href="/" className="inline-flex items-center gap-1 text-sm text-muted-foreground hover:text-foreground">
          <ArrowLeft className="size-4" aria-hidden /> Painel
        </Link>
        <div className="flex flex-wrap items-center gap-3">
          <h1 className="text-2xl font-semibold">Silo {mapa.codigo}</h1>
          <EstadoBadge estado={mapa.estado} className="text-sm" />
          <span className="text-sm text-muted-foreground">{mapa.unidade} · {mapa.tipoGrao} · {numero(mapa.alturaMetros)} m</span>
          <div className="flex flex-wrap gap-2 sm:ml-auto">
            <BotaoRelatorio siloId={id} />
            {pode.verAuditoria(utilizador.perfil) && (
              <Button variant="outline" size="sm" asChild>
                <Link href={`/auditoria?siloId=${id}`}><History aria-hidden /> Alterações</Link>
              </Button>
            )}
          </div>
        </div>
      </div>

      {mapa.semComunicacao && (
        <Alert>
          <WifiOff aria-hidden />
          <AlertTitle>Sem dados recentes</AlertTitle>
          <AlertDescription>
            O silo não envia leituras desde {dataHora(mapa.dadosAte)}. É um problema de ligação do gateway, não dos sensores.
          </AlertDescription>
        </Alert>
      )}

      <div className="grid gap-6 lg:grid-cols-[1fr_320px]">
        <Card>
          <CardHeader>
            <CardTitle>Mapa de calor</CardTitle>
            <CardDescription>
              Toque num sensor para ver as últimas 72 h. Análise {haQuanto(mapa.calculadoEm)}.
            </CardDescription>
          </CardHeader>
          <CardContent>
            <MapaCalor mapa={mapa} seleccionado={sensor?.id} aoEscolher={setSensor} />
          </CardContent>
        </Card>

        <div className="space-y-6">
          <Card>
            <CardHeader>
              <CardTitle>Risco do silo</CardTitle>
            </CardHeader>
            <CardContent className="space-y-3">
              <BarraRisco indice={mapa.indiceRisco} />
              <p className="text-sm text-muted-foreground">
                {mapa.diasAteCritico === null
                  ? "Nenhum sensor a caminho do limite crítico."
                  : `Ao ritmo actual, o primeiro sensor chega ao crítico em ${numero(mapa.diasAteCritico)} dias.`}
              </p>
            </CardContent>
          </Card>
          <StockSiloCartao siloId={id} mapa={mapa} />
          <ArejamentoDoSilo siloId={id} unidadeId={mapa.unidadeId} />
          <AlertasDoSilo siloId={id} />
          {pode.demonstracao(utilizador.perfil) && <Demonstracao siloId={id} />}
        </div>
      </div>

      <Dialog open={sensor !== null} onOpenChange={(aberto) => !aberto && setSensor(null)}>
        <DialogContent className="sm:max-w-3xl">
          <DialogHeader>
            <DialogTitle>Sensor {sensor?.endereco}</DialogTitle>
            <DialogDescription>Média horária, limites e previsão até ao crítico.</DialogDescription>
          </DialogHeader>
          {sensor && <GraficoSensorPainel sensorId={sensor.id} />}
        </DialogContent>
      </Dialog>
    </div>
  );
}

/**
 * RF-32: relatório semanal em PDF. O browser descarrega-o pelo BFF (o cookie da sessão vai com o pedido).
 * "Últimos 7 dias", ou uma semana completa anterior (segunda a domingo).
 */
function BotaoRelatorio({ siloId }: { siloId: string }) {
  const segunda = (semanasAtras: number) => {
    const d = new Date();
    d.setDate(d.getDate() - ((d.getDay() + 6) % 7) - 7 * semanasAtras);
    return d.toISOString().slice(0, 10);
  };
  const opcoes = [
    { texto: "Últimos 7 dias", url: `/api/sw/silos/${siloId}/relatorio` },
    { texto: "Semana passada", url: `/api/sw/silos/${siloId}/relatorio?semana=${segunda(1)}` },
    { texto: "Há duas semanas", url: `/api/sw/silos/${siloId}/relatorio?semana=${segunda(2)}` },
  ];
  return (
    <DropdownMenu>
      <DropdownMenuTrigger asChild>
        <Button variant="outline" size="sm"><FileText aria-hidden /> Relatório PDF</Button>
      </DropdownMenuTrigger>
      <DropdownMenuContent align="end">
        {opcoes.map((o) => (
          <DropdownMenuItem key={o.texto} asChild>
            <a href={o.url} download>{o.texto}</a>
          </DropdownMenuItem>
        ))}
      </DropdownMenuContent>
    </DropdownMenu>
  );
}

/** A próxima janela de arejamento deste silo (RF-24); o detalhe está na página Decidir. */
function ArejamentoDoSilo({ siloId, unidadeId }: { siloId: string; unidadeId: string }) {
  const { data } = useSWR<ArejamentoUnidade>(`silos/${siloId}/arejamento`);
  const silo = data?.silos[0];
  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2"><Fan className="size-4" aria-hidden /> Arejamento</CardTitle>
        <CardDescription>{data ? `Meteorologia: ${data.fonte}` : "A calcular…"}</CardDescription>
      </CardHeader>
      <CardContent className="space-y-2 text-sm">
        {!silo ? (
          <Skeleton className="h-12" />
        ) : silo.recomendada ? (
          <p className="font-medium text-normal">
            Arejar {diaRelativo(silo.recomendada.inicio)} das {horaCurta(silo.recomendada.inicio)} às {horaCurta(silo.recomendada.fim)} ·{" "}
            {numero(silo.recomendada.energiaKWh, 0)} kWh
          </p>
        ) : (
          <p className="font-medium">Não arejar nas próximas 48 h.</p>
        )}
        {silo && <p className="text-muted-foreground">{silo.explicacao}</p>}
        <Link href={`/decidir?unidade=${unidadeId}`} className="text-sm font-medium underline-offset-4 hover:underline">
          Ver todas as janelas e decidir →
        </Link>
      </CardContent>
    </Card>
  );
}

function AlertasDoSilo({ siloId }: { siloId: string }) {
  const { data } = useSWR<Alerta[]>(`alertas?siloId=${siloId}`);
  return (
    <Card>
      <CardHeader>
        <CardTitle>Alertas abertos</CardTitle>
      </CardHeader>
      <CardContent className="space-y-2">
        {!data ? (
          <Skeleton className="h-16" />
        ) : data.length === 0 ? (
          <p className="text-sm text-muted-foreground">Nenhum alerta aberto neste silo.</p>
        ) : (
          data.map((a) => (
            <Link key={a.id} href={`/alertas/${a.id}`} className="block rounded-md border p-2 text-sm transition-colors hover:bg-accent">
              <div className="flex items-center justify-between gap-2">
                <span className="font-medium">{a.sensor}</span>
                <SeveridadeBadge severidade={a.severidade} tecnico={a.categoria === "Tecnico"} />
              </div>
              <p className="text-muted-foreground">{a.titulo}</p>
            </Link>
          ))
        )}
      </CardContent>
    </Card>
  );
}

/** Só Técnico e Administrador: encena problemas no simulador (guião da demonstração). */
function Demonstracao({ siloId }: { siloId: string }) {
  const { mutate } = useSWRConfig();
  const [aCorrer, setACorrer] = useState<string | null>(null);

  async function correr(nome: string, accao: () => Promise<unknown>) {
    setACorrer(nome);
    try {
      await accao();
      toast.success(nome, { description: "Feito. O mapa e os alertas já estão actualizados." });
      await mutate((k) => typeof k === "string" && (k.includes(siloId) || k.startsWith("alertas") || k === "painel" || k.startsWith("sensores/")));
    } catch (e) {
      toast.error("Não foi possível", { description: (e as Error).message });
    } finally {
      setACorrer(null);
    }
  }

  const botoes = [
    { nome: "Ponto quente (6 dias)", accao: () => enviar(`demo/silos/${siloId}/cenario`, "POST", { tipo: "PontoQuente" }) },
    { nome: "Ponto quente piora (8 dias)", accao: () => enviar(`demo/silos/${siloId}/cenario`, "POST", { tipo: "PontoQuente", diasDesdeInicio: 8 }) },
    { nome: "Sensor avariado", accao: () => enviar(`demo/silos/${siloId}/cenario`, "POST", { tipo: "SensorAvariado", avaria: "ValoresAbsurdos" }) },
    { nome: "Repor silo saudável", accao: () => enviar(`demo/silos/${siloId}/cenario`, "DELETE") },
  ];

  return (
    <Card className="border-dashed">
      <CardHeader>
        <CardTitle className="flex items-center gap-2"><FlaskConical className="size-4" aria-hidden /> Demonstração</CardTitle>
        <CardDescription>Encena um problema no simulador, já com dias de histórico.</CardDescription>
      </CardHeader>
      <CardContent className="grid gap-2">
        {botoes.map((b) => (
          <Button key={b.nome} variant="outline" size="sm" disabled={aCorrer !== null} onClick={() => correr(b.nome, b.accao)}>
            {aCorrer === b.nome && <Loader2 className="animate-spin" aria-hidden />}
            {b.nome}
          </Button>
        ))}
      </CardContent>
    </Card>
  );
}
