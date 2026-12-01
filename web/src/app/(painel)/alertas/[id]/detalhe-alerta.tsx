"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import useSWR from "swr";
import { toast } from "sonner";
import { ArrowLeft, Loader2 } from "lucide-react";
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, DialogTrigger } from "@/components/ui/dialog";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Skeleton } from "@/components/ui/skeleton";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { Textarea } from "@/components/ui/textarea";
import { AvisoActualizacaoFalhada, podeManterDadosAnteriores } from "@/components/aviso-actualizacao";
import { SeveridadeBadge } from "@/components/estado";
import { pode, useUtilizador } from "@/components/sessao-provider";
import { enviar } from "@/lib/cliente";
import { dataHora, graus, numero } from "@/lib/formato";
import type { Alerta, AlertaDetalhe, TipoAccao } from "@/lib/tipos";
import { NOMES_ESTADO_ALERTA } from "../lista-alertas";

const ACCOES: { valor: TipoAccao; texto: string }[] = [
  { valor: "Arejamento", texto: "Arejamento" },
  { valor: "Transilagem", texto: "Transilagem" },
  { valor: "Escoamento", texto: "Escoamento" },
  { valor: "Inspeccao", texto: "Inspecção" },
  { valor: "Outra", texto: "Outra" },
];

export function DetalheAlerta({ id }: { id: string }) {
  const chave = `alertas/${id}`;
  const { data, error, mutate } = useSWR<AlertaDetalhe>(chave);
  const utilizador = useUtilizador();
  const [aCorrer, setACorrer] = useState(false);

  if (error && (!data || !podeManterDadosAnteriores(error))) {
    return (
      <Alert variant="destructive">
        <AlertTitle>{error.estado === 404 ? "Alerta não encontrado" : error.estado === 403 ? "Sem acesso" : "Erro"}</AlertTitle>
        <AlertDescription>{error.message}</AlertDescription>
      </Alert>
    );
  }
  if (!data) return <Skeleton className="h-96 w-full rounded-xl" />;
  const a = data.alerta;
  const podeTratar = pode.tratarAlertas(utilizador.perfil) && a.estado !== "Resolvido";

  async function operar(caminho: string, corpo?: unknown, sucesso?: string) {
    setACorrer(true);
    try {
      await enviar<Alerta>(`alertas/${id}/${caminho}`, "POST", corpo);
      toast.success(sucesso ?? "Feito");
      await mutate();
    } catch (e) {
      toast.error("Não foi possível", { description: (e as Error).message });
    } finally {
      setACorrer(false);
    }
  }

  return (
    <div className="space-y-6">
      {error && <AvisoActualizacaoFalhada erro={error} />}
      <Link href="/alertas" className="inline-flex items-center gap-1 text-sm text-muted-foreground hover:text-foreground">
        <ArrowLeft className="size-4" aria-hidden /> Alertas
      </Link>

      <div className="flex flex-wrap items-center gap-3">
        <SeveridadeBadge severidade={a.severidade} tecnico={a.categoria === "Tecnico"} />
        <h1 className="text-2xl font-semibold first-letter:uppercase">{a.titulo}</h1>
        <span className="rounded-full bg-muted px-2 py-0.5 text-xs font-medium">{NOMES_ESTADO_ALERTA[a.estado]}</span>
        {a.nivelEscalonamento !== "Nenhum" && (
          <span className="rounded-full border border-critico/50 px-2 py-0.5 text-xs font-medium text-critico">
            Escalado ao {a.nivelEscalonamento}
          </span>
        )}
      </div>

      {a.severidade === "Critico" && a.estado === "Novo" && a.categoria === "Operacional" && (
        <Alert variant="destructive">
          <AlertTitle>Alerta crítico por reconhecer</AlertTitle>
          <AlertDescription>
            Se ninguém o reconhecer, é enviado ao Gestor ao fim de 2 h e ao Director ao fim de 6 h (RN-11).
            {a.criticoDesde && ` Crítico desde ${dataHora(a.criticoDesde)}.`}
          </AlertDescription>
        </Alert>
      )}

      <div className="grid gap-6 lg:grid-cols-[1fr_340px]">
        <div className="space-y-6">
          <Card>
            <CardHeader>
              <CardTitle>
                <Link href={`/silos/${a.siloId}`} className="hover:underline">Silo {a.silo}</Link> · sensor {a.sensor}
                <span className="block text-sm font-normal text-muted-foreground">{a.unidade}</span>
              </CardTitle>
            </CardHeader>
            <CardContent className="space-y-4">
              <p>{a.mensagem}</p>
              <dl className="grid grid-cols-2 gap-3 sm:grid-cols-4">
                <Dado titulo="Temperatura" valor={graus(a.temperatura)} />
                <Dado titulo="Velocidade" valor={a.velocidadeGrausDia === null ? "—" : `${numero(a.velocidadeGrausDia, 2)} °C/dia`} />
                <Dado titulo="Dias até ao crítico" valor={numero(a.diasAteCritico)} />
                <Dado titulo="Média dos vizinhos" valor={graus(a.mediaVizinhos)} />
              </dl>
              {a.condicaoNormalDesde && a.estado !== "Resolvido" && (
                <p className="text-sm text-muted-foreground">
                  A situação está normal desde {dataHora(a.condicaoNormalDesde)}. Se continuar assim 24 h, o alerta resolve-se sozinho.
                </p>
              )}
            </CardContent>
          </Card>

          <Card>
            <CardHeader><CardTitle>Notificações enviadas</CardTitle></CardHeader>
            <CardContent className="px-0">
              {data.notificacoes.length === 0 ? (
                <p className="px-6 text-sm text-muted-foreground">Nenhuma.</p>
              ) : (
                <Table>
                  <TableHeader>
                    <TableRow><TableHead>Canal</TableHead><TableHead>Destino</TableHead><TableHead>Estado</TableHead><TableHead className="text-right">Quando</TableHead></TableRow>
                  </TableHeader>
                  <TableBody>
                    {data.notificacoes.map((n, i) => (
                      <TableRow key={i}>
                        <TableCell>{n.canal}</TableCell>
                        <TableCell className="break-all">{n.destino}</TableCell>
                        <TableCell title={n.erro ?? undefined} className={n.estado === "Falhou" ? "text-critico" : undefined}>{n.estado}</TableCell>
                        <TableCell className="text-right whitespace-nowrap">{dataHora(n.enviadaEm)}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              )}
            </CardContent>
          </Card>
        </div>

        <div className="space-y-6">
          {podeTratar && (
            <Card>
              <CardHeader><CardTitle>O que fazer</CardTitle></CardHeader>
              <CardContent className="grid gap-2">
                {a.estado === "Novo" && (
                  <Button disabled={aCorrer} onClick={() => operar("reconhecer", undefined, "Alerta reconhecido")}>
                    {aCorrer && <Loader2 className="animate-spin" aria-hidden />} Reconhecer
                  </Button>
                )}
                {(a.estado === "Novo" || a.estado === "Reconhecido") && (
                  <Button variant="outline" disabled={aCorrer} onClick={() => operar("tratamento", undefined, "Alerta em tratamento")}>
                    Começar a tratar
                  </Button>
                )}
                <DialogoResolver aCorrer={aCorrer} aoResolver={(accao, descricao) => operar("resolver", { accao, descricao }, "Alerta resolvido")} />
              </CardContent>
            </Card>
          )}

          <Card>
            <CardHeader><CardTitle>Histórico</CardTitle></CardHeader>
            <CardContent>
              <ol className="space-y-3 border-l pl-4 text-sm">
                <Passo titulo="Criado pelo SiloWatch" quando={a.criadoEm} />
                {a.criticoDesde && a.criticoDesde !== a.criadoEm && <Passo titulo="Passou a Crítico" quando={a.criticoDesde} />}
                {a.escaladoEm && a.nivelEscalonamento !== "Nenhum" && (
                  <Passo
                    titulo={`Escalado ao ${a.nivelEscalonamento} (ninguém o reconheceu a tempo)`}
                    quando={a.escaladoEm}
                    detalhe={a.nivelEscalonamento === "Director" ? "Antes, ao fim de 2 h, tinha sido escalado ao Gestor." : undefined}
                  />
                )}
                {a.reconhecidoEm && <Passo titulo={`Reconhecido por ${a.reconhecidoPor}`} quando={a.reconhecidoEm} />}
                {a.tratamentoEm && <Passo titulo={`Em tratamento por ${a.tratamentoPor}`} quando={a.tratamentoEm} />}
                {a.resolvidoEm && (
                  <Passo
                    titulo={`Resolvido por ${a.resolvidoPor}`}
                    quando={a.resolvidoEm}
                    detalhe={[a.accao ? ACCOES.find((x) => x.valor === a.accao)?.texto : null, a.accaoDescricao].filter(Boolean).join(": ")}
                  />
                )}
                <Passo titulo="Última actualização" quando={a.actualizadoEm} />
              </ol>
            </CardContent>
          </Card>
        </div>
      </div>
    </div>
  );
}

function DialogoResolver({ aCorrer, aoResolver }: { aCorrer: boolean; aoResolver: (accao: TipoAccao, descricao: string) => Promise<void> }) {
  const [aberto, setAberto] = useState(false);
  const [accao, setAccao] = useState<TipoAccao>("Arejamento");

  async function submeter(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const descricao = String(new FormData(evento.currentTarget).get("descricao") ?? "");
    await aoResolver(accao, descricao);
    setAberto(false);
  }

  return (
    <Dialog open={aberto} onOpenChange={setAberto}>
      <DialogTrigger asChild>
        <Button variant="secondary" disabled={aCorrer}>Resolver…</Button>
      </DialogTrigger>
      <DialogContent>
        <form onSubmit={submeter} className="space-y-4">
          <DialogHeader>
            <DialogTitle>Resolver o alerta</DialogTitle>
            <DialogDescription>Para resolver, registe a acção feita (RN-09).</DialogDescription>
          </DialogHeader>
          <div className="space-y-2">
            <Label>Acção</Label>
            <Select value={accao} onValueChange={(v) => setAccao(v as TipoAccao)}>
              <SelectTrigger className="w-full"><SelectValue /></SelectTrigger>
              <SelectContent>
                {ACCOES.map((x) => <SelectItem key={x.valor} value={x.valor}>{x.texto}</SelectItem>)}
              </SelectContent>
            </Select>
          </div>
          <div className="space-y-2">
            <Label htmlFor="descricao">Descrição</Label>
            <Textarea id="descricao" name="descricao" placeholder="Ex.: arejamento das 02h00 às 06h00." maxLength={500} required />
          </div>
          <DialogFooter>
            <Button type="submit" disabled={aCorrer}>{aCorrer && <Loader2 className="animate-spin" aria-hidden />} Resolver</Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}

function Dado({ titulo, valor }: { titulo: string; valor: string }) {
  return (
    <div className="rounded-lg border p-3">
      <dt className="text-xs text-muted-foreground">{titulo}</dt>
      <dd className="font-semibold tabular-nums">{valor}</dd>
    </div>
  );
}

function Passo({ titulo, quando, detalhe }: { titulo: string; quando: string; detalhe?: string }) {
  return (
    <li className="relative">
      <span className="absolute top-1.5 -left-[21px] size-2.5 rounded-full border-2 border-background bg-foreground" />
      <p className="font-medium">{titulo}</p>
      <p className="text-xs text-muted-foreground">{dataHora(quando)}</p>
      {detalhe && <p className="mt-1 text-muted-foreground">{detalhe}</p>}
    </li>
  );
}
