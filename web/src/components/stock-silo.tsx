"use client";

import { useState, type FormEvent } from "react";
import useSWR, { useSWRConfig } from "swr";
import { toast } from "sonner";
import { Loader2 } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Skeleton } from "@/components/ui/skeleton";
import { pode, useUtilizador } from "@/components/sessao-provider";
import { enviar } from "@/lib/cliente";
import { data, kwanzas, numero, toneladas } from "@/lib/formato";
import type { MapaSilo, StockSilo } from "@/lib/tipos";

/** RF-12, RF-13, RF-26 / HU-07: stock do silo, valor em risco e lotes. */
export function StockSiloCartao({ siloId, mapa }: { siloId: string; mapa: MapaSilo }) {
  const chave = `silos/${siloId}/lotes`;
  const { data: stock } = useSWR<StockSilo>(chave);
  const utilizador = useUtilizador();
  const [dialogo, setDialogo] = useState<"entrada" | "saida" | null>(null);

  if (!stock) return <Skeleton className="h-48 rounded-xl" />;
  const ocupacao = stock.capacidadeToneladas > 0 ? (100 * stock.stockToneladas) / stock.capacidadeToneladas : 0;
  const activos = stock.lotes.filter((l) => l.estado === "Activo");

  return (
    <Card>
      <CardHeader>
        <CardTitle>Stock e valor em risco</CardTitle>
        <CardDescription>{activos.length} lote(s) activo(s) · preço médio {kwanzas(stock.precoMedioToneladaKz)}/t</CardDescription>
      </CardHeader>
      <CardContent className="space-y-4">
        <div>
          <div className="mb-1 flex justify-between text-sm">
            <span><strong className="tabular-nums">{toneladas(stock.stockToneladas)}</strong> de {toneladas(stock.capacidadeToneladas)}</span>
            <span className="text-muted-foreground">{toneladas(stock.capacidadeLivreToneladas)} livres</span>
          </div>
          <div className="h-2 overflow-hidden rounded-full bg-muted">
            <div className="h-full rounded-full bg-foreground/70" style={{ width: `${Math.min(100, ocupacao)}%` }} />
          </div>
        </div>

        <div className={mapa.valorRiscoKz > 0 ? "rounded-lg border border-critico/40 bg-critico/10 p-3" : "rounded-lg border p-3"}>
          <p className="text-xs text-muted-foreground">Em risco (estimativa)</p>
          <p className="text-lg font-semibold tabular-nums">
            {mapa.valorRiscoKz > 0 ? `${toneladas(mapa.toneladasRisco)} · ${kwanzas(mapa.valorRiscoKz)}` : "Nada em risco"}
          </p>
          {mapa.problema && <p className="text-sm first-letter:uppercase">{mapa.problema}</p>}
          <p className="mt-1 text-xs text-muted-foreground">Stock × sensores com problema ÷ sensores válidos × preço médio. Cada sensor representa uma fatia igual do grão.</p>
        </div>

        {pode.registarLotes(utilizador.perfil) && (
          <div className="flex gap-2">
            <Button size="sm" onClick={() => setDialogo("entrada")} disabled={stock.capacidadeLivreToneladas <= 0}>Registar entrada</Button>
            <Button size="sm" variant="outline" onClick={() => setDialogo("saida")} disabled={stock.stockToneladas <= 0}>Registar saída</Button>
          </div>
        )}

        <ul className="space-y-2 text-sm">
          {stock.lotes.slice(0, 6).map((l) => (
            <li key={l.id} className={l.estado === "Esgotado" ? "text-muted-foreground line-through decoration-1" : undefined}>
              <span className="font-medium">{data(l.dataEntrada)}</span> · {toneladas(l.toneladasActuais)} de {toneladas(l.toneladasEntrada)} ·{" "}
              {numero(l.humidadeEntrada)}% hum. · {kwanzas(l.precoToneladaKz)}/t
              {l.origem && <span className="block text-xs text-muted-foreground">{l.origem}</span>}
            </li>
          ))}
        </ul>
      </CardContent>

      {dialogo && <DialogoLote tipo={dialogo} stock={stock} chave={chave} siloId={siloId} aoFechar={() => setDialogo(null)} />}
    </Card>
  );
}

function DialogoLote({ tipo, stock, chave, siloId, aoFechar }: {
  tipo: "entrada" | "saida";
  stock: StockSilo;
  chave: string;
  siloId: string;
  aoFechar: () => void;
}) {
  const { mutate } = useSWRConfig();
  const [aGravar, setAGravar] = useState(false);

  async function gravar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const d = new FormData(evento.currentTarget);
    const n = (campo: string) => Number(String(d.get(campo) ?? "").replace(",", "."));
    setAGravar(true);
    try {
      if (tipo === "entrada") {
        await enviar(`silos/${siloId}/lotes`, "POST", {
          toneladas: n("toneladas"), humidadeEntrada: n("humidade"), impurezas: n("impurezas"),
          origem: String(d.get("origem") ?? "") || null, precoToneladaKz: n("preco"),
        });
      } else {
        await enviar(`silos/${siloId}/saidas`, "POST", { toneladas: n("toneladas"), destino: String(d.get("destino") ?? "") });
      }
      toast.success(tipo === "entrada" ? "Entrada registada" : "Saída registada", { description: "O valor em risco é recalculado em segundos." });
      await mutate(chave);
      await mutate((k) => typeof k === "string" && (k.includes(siloId) || k === "painel" || k.startsWith("escoamento")));
      aoFechar();
    } catch (e) {
      toast.error("Não foi possível", { description: (e as Error).message });
    } finally {
      setAGravar(false);
    }
  }

  return (
    <Dialog open onOpenChange={(aberto) => !aberto && aoFechar()}>
      <DialogContent>
        <form onSubmit={gravar} className="space-y-4">
          <DialogHeader>
            <DialogTitle>{tipo === "entrada" ? `Registar entrada no silo ${stock.codigo}` : `Registar saída do silo ${stock.codigo}`}</DialogTitle>
            <DialogDescription>
              {tipo === "entrada"
                ? `Capacidade livre: ${toneladas(stock.capacidadeLivreToneladas)}.`
                : `Stock: ${toneladas(stock.stockToneladas)}. Sai primeiro dos lotes mais antigos; todo o stock = saída total.`}
            </DialogDescription>
          </DialogHeader>
          <div className="grid gap-4 sm:grid-cols-2">
            <Campo nome="toneladas" rotulo="Toneladas" max={tipo === "entrada" ? stock.capacidadeLivreToneladas : stock.stockToneladas} />
            {tipo === "entrada" ? (
              <>
                <Campo nome="humidade" rotulo="Humidade à entrada (%)" max={40} />
                <Campo nome="impurezas" rotulo="Impurezas (%)" max={100} />
                <Campo nome="preco" rotulo="Preço por tonelada (Kz)" />
                <div className="space-y-2 sm:col-span-2">
                  <Label htmlFor="origem">Origem</Label>
                  <Input id="origem" name="origem" maxLength={200} placeholder="Ex.: Cooperativa do Huambo" />
                </div>
              </>
            ) : (
              <div className="space-y-2">
                <Label htmlFor="destino">Destino</Label>
                <Input id="destino" name="destino" required maxLength={200} placeholder="Ex.: moagem, venda" />
              </div>
            )}
          </div>
          <DialogFooter>
            <Button type="button" variant="ghost" onClick={aoFechar}>Cancelar</Button>
            <Button type="submit" disabled={aGravar}>{aGravar && <Loader2 className="animate-spin" aria-hidden />} Gravar</Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}

function Campo({ nome, rotulo, max }: { nome: string; rotulo: string; max?: number }) {
  return (
    <div className="space-y-2">
      <Label htmlFor={nome}>{rotulo}</Label>
      <Input id={nome} name={nome} type="number" step="any" min={0} max={max} required inputMode="decimal" />
    </div>
  );
}
