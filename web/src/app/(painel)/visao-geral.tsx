"use client";

import Link from "next/link";
import useSWR from "swr";
import { Bell, Coins, OctagonAlert, Radio, Scale, Unplug, WifiOff } from "lucide-react";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Skeleton } from "@/components/ui/skeleton";
import { AvisoActualizacaoFalhada, podeManterDadosAnteriores } from "@/components/aviso-actualizacao";
import { BarraRisco, EstadoBadge } from "@/components/estado";
import { haQuanto, kwanzas, numero, toneladas } from "@/lib/formato";
import type { Painel, PainelGateway, PainelSilo } from "@/lib/tipos";
import { cn } from "@/lib/utils";

export function VisaoGeral() {
  const { data: painel, error } = useSWR<Painel>("painel");

  if (error && (!painel || !podeManterDadosAnteriores(error))) {
    return (
      <Alert variant="destructive">
        <AlertTitle>Não foi possível carregar o painel</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (!painel) return <CarregarPainel />;

  return (
    <div className="space-y-8">
      {error && <AvisoActualizacaoFalhada erro={error} />}
      <div className="flex flex-wrap items-end justify-between gap-4">
        <div>
          <h1 className="text-2xl font-semibold">Painel</h1>
          <p className="text-sm text-muted-foreground">Estado de cada silo, calculado pelo motor de análise.</p>
        </div>
        <div className="flex flex-wrap gap-2">
        <div className="flex items-center gap-2 rounded-lg border px-4 py-2" title="Estimativa: stock × sensores com problema ÷ sensores válidos × preço médio">
          <Coins className="size-4 text-atencao" aria-hidden />
          <span className="text-sm">
            <strong className="tabular-nums">{kwanzas(painel.valorRiscoKz)}</strong> em risco
            <span className="text-muted-foreground"> ({toneladas(painel.toneladasRisco)}, estimativa)</span>
          </span>
        </div>
        <Link href="/alertas" className="flex items-center gap-4 rounded-lg border px-4 py-2 transition-colors hover:bg-accent">
          <span className="flex items-center gap-1.5 text-sm">
            <Bell className="size-4" aria-hidden /> <strong className="tabular-nums">{painel.alertasAbertos}</strong> alertas abertos
          </span>
          {painel.alertasCriticos > 0 && (
            <span className="flex items-center gap-1.5 text-sm font-medium text-critico">
              <OctagonAlert className="size-4" aria-hidden /> {painel.alertasCriticos} críticos
            </span>
          )}
        </Link>
        </div>
      </div>

      {painel.unidades.length === 0 && (
        <Alert>
          <AlertDescription>Ainda não tem acesso a nenhuma unidade. Peça ao administrador.</AlertDescription>
        </Alert>
      )}

      <p className="text-xs text-muted-foreground">
        O valor em risco é uma estimativa (RN-07): assume que cada sensor representa uma fatia igual do grão.
      </p>

      {painel.unidades.map((unidade) => (
        <section key={unidade.id} className="space-y-3">
          <div className="flex flex-wrap items-center gap-x-3 gap-y-2">
            <h2 className="text-lg font-semibold">{unidade.nome}</h2>
            <span className="text-sm text-muted-foreground">
              {unidade.localidade} · {unidade.cliente}
            </span>
            <EstadoBadge estado={unidade.piorEstado} />
            <span className="text-sm">
              {toneladas(unidade.stockToneladas)} em stock ·{" "}
              <span className={unidade.valorRiscoKz > 0 ? "font-medium text-critico" : "text-muted-foreground"}>
                {kwanzas(unidade.valorRiscoKz)} em risco
              </span>
            </span>
            <Link href={`/decidir?unidade=${unidade.id}`} className="inline-flex items-center gap-1 text-sm font-medium underline-offset-4 hover:underline">
              <Scale className="size-4" aria-hidden /> Arejamento e escoamento
            </Link>
            <div className="flex flex-wrap gap-2 sm:ml-auto">
              {unidade.gateways.length === 0 ? (
                <span className="text-xs text-muted-foreground">Sem gateway</span>
              ) : (
                unidade.gateways.map((g) => <EstadoGateway key={g.id} gateway={g} />)
              )}
            </div>
          </div>
          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            {unidade.silos.map((silo) => (
              <CartaoSilo key={silo.id} silo={silo} />
            ))}
          </div>
        </section>
      ))}
    </div>
  );
}

function CartaoSilo({ silo }: { silo: PainelSilo }) {
  return (
    <Link href={`/silos/${silo.id}`} className="group rounded-xl focus-visible:outline-2">
      <Card
        className={cn(
          "h-full gap-3 border-l-4 transition-shadow group-hover:shadow-md",
          silo.estado === "Critico" ? "border-l-critico" : silo.estado === "Atencao" ? "border-l-atencao"
            : silo.estado === "Normal" ? "border-l-normal" : "border-l-semdados",
        )}
      >
        <CardHeader className="flex flex-row items-start justify-between gap-2">
          <div>
            <CardTitle className="text-lg">Silo {silo.codigo}</CardTitle>
            <p className="text-xs text-muted-foreground">
              {silo.tipoGrao} · {toneladas(silo.capacidadeToneladas)}
            </p>
          </div>
          <EstadoBadge estado={silo.estado} />
        </CardHeader>
        <CardContent className="space-y-3">
          <div>
            <p className="mb-1 text-xs text-muted-foreground">Índice de risco</p>
            <BarraRisco indice={silo.indiceRisco} />
          </div>
          <dl className="grid grid-cols-2 gap-x-2 gap-y-1 text-xs">
            <dt className="text-muted-foreground">Stock</dt>
            <dd className="text-right font-medium tabular-nums">
              {toneladas(silo.stockToneladas)} <span className="font-normal text-muted-foreground">/ {toneladas(silo.capacidadeToneladas)}</span>
            </dd>
            <dt className="text-muted-foreground">Valor em risco</dt>
            <dd className={cn("text-right font-medium tabular-nums", silo.valorRiscoKz > 0 && "text-critico")}>
              {silo.valorRiscoKz > 0 ? kwanzas(silo.valorRiscoKz) : "—"}
            </dd>
            <dt className="text-muted-foreground">Crítico previsto</dt>
            <dd className="text-right font-medium tabular-nums">
              {silo.diasAteCritico === null ? "—" : `${numero(silo.diasAteCritico)} dias`}
            </dd>
            <dt className="text-muted-foreground">Sensores com problema</dt>
            <dd className="text-right font-medium tabular-nums">
              {silo.sensoresAtencao + silo.sensoresCriticos} / {silo.totalSensores}
            </dd>
            <dt className="text-muted-foreground">Alertas abertos</dt>
            <dd className={cn("text-right font-medium tabular-nums", silo.alertasCriticos > 0 && "text-critico")}>
              {silo.alertasAbertos}
            </dd>
          </dl>
          {(silo.sensoresAvariados > 0 || silo.semComunicacao) && (
            <div className="flex flex-wrap gap-2 text-xs text-avariado">
              {silo.sensoresAvariados > 0 && (
                <span className="inline-flex items-center gap-1">
                  <Unplug className="size-3.5" aria-hidden /> {silo.sensoresAvariados} avariado(s)
                </span>
              )}
              {silo.semComunicacao && (
                <span className="inline-flex items-center gap-1">
                  <WifiOff className="size-3.5" aria-hidden /> sem dados desde {haQuanto(silo.dadosAte)}
                </span>
              )}
            </div>
          )}
        </CardContent>
      </Card>
    </Link>
  );
}

function EstadoGateway({ gateway }: { gateway: PainelGateway }) {
  const online = gateway.estado === "Online";
  const texto = online ? "online" : gateway.estado === "NuncaLigou" ? "nunca ligou" : "sem ligação";
  return (
    <span
      className={cn(
        "inline-flex items-center gap-1.5 rounded-full border px-2 py-0.5 text-xs",
        online ? "border-normal/40 text-normal" : "border-critico/40 text-critico",
      )}
      title={`Último contacto: ${haQuanto(gateway.ultimoContactoEm)}. Leituras por enviar: ${gateway.leiturasPendentes}.`}
    >
      {online ? <Radio className="size-3.5" aria-hidden /> : <WifiOff className="size-3.5" aria-hidden />}
      {gateway.nome}: {texto}
      {gateway.leiturasPendentes > 0 && ` · ${gateway.leiturasPendentes} por enviar`}
    </span>
  );
}

function CarregarPainel() {
  return (
    <div className="space-y-4">
      <Skeleton className="h-8 w-40" />
      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
        {Array.from({ length: 4 }, (_, i) => (
          <Skeleton key={i} className="h-48 rounded-xl" />
        ))}
      </div>
    </div>
  );
}
