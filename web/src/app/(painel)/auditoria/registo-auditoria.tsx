"use client";

import Link from "next/link";
import { useState } from "react";
import useSWR from "swr";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Skeleton } from "@/components/ui/skeleton";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { dataHora } from "@/lib/formato";
import type { RegistoAuditoria } from "@/lib/tipos";

const ACCOES: Record<RegistoAuditoria["accao"], string> = { Criado: "criou", Alterado: "alterou", Removido: "removeu" };

/** RF-36: o registo de auditoria, o mais recente primeiro, com filtros. */
export function RegistoAuditoriaLista({ siloId }: { siloId: string | null }) {
  const [entidade, setEntidade] = useState("todas");
  const [texto, setTexto] = useState("");
  const consulta = new URLSearchParams({ limite: "300" });
  if (siloId) consulta.set("siloId", siloId);
  if (entidade !== "todas") consulta.set("entidade", entidade);
  if (texto.trim().length >= 2) consulta.set("texto", texto.trim());

  const { data, error } = useSWR<RegistoAuditoria[]>(`auditoria?${consulta}`);
  const { data: entidades } = useSWR<string[]>("auditoria/entidades");

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold">Auditoria</h1>
          <p className="text-sm text-muted-foreground">
            Quem mudou o quê e quando: parâmetros, conectores, gateways, utilizadores, entradas e saídas de grão.
            {siloId && <> A mostrar só um silo. <Link href="/auditoria" className="underline">Ver tudo</Link></>}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Input placeholder="Procurar (ex.: S3, TemperaturaCritica)" value={texto} onChange={(e) => setTexto(e.target.value)} className="w-64" />
          <Select value={entidade} onValueChange={setEntidade}>
            <SelectTrigger className="w-52" aria-label="Tipo"><SelectValue /></SelectTrigger>
            <SelectContent>
              <SelectItem value="todas">Todos os tipos</SelectItem>
              {(entidades ?? []).map((e) => <SelectItem key={e} value={e}>{e}</SelectItem>)}
            </SelectContent>
          </Select>
        </div>
      </div>

      {error && <Alert variant="destructive"><AlertDescription>{error.message}</AlertDescription></Alert>}

      <Card className="py-0">
        <CardContent className="px-0">
          {!data ? (
            <div className="space-y-2 p-4">{Array.from({ length: 5 }, (_, i) => <Skeleton key={i} className="h-10" />)}</div>
          ) : data.length === 0 ? (
            <p className="p-8 text-center text-sm text-muted-foreground">Nenhuma alteração com estes filtros.</p>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Quando</TableHead>
                  <TableHead>Quem</TableHead>
                  <TableHead>O quê</TableHead>
                  <TableHead>Antes</TableHead>
                  <TableHead>Depois</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.map((r) => (
                  <TableRow key={r.id}>
                    <TableCell className="whitespace-nowrap align-top">{dataHora(r.dataHora)}</TableCell>
                    <TableCell className="align-top">
                      <p className="font-medium">{r.utilizador}</p>
                      {r.perfil && <p className="text-xs text-muted-foreground">{r.perfil}</p>}
                    </TableCell>
                    <TableCell className="align-top">
                      <p>{ACCOES[r.accao]} <span className="font-medium">{r.alvo}</span></p>
                      <p className="text-xs text-muted-foreground">{r.entidade}{r.campo && ` · ${r.campo}`}</p>
                    </TableCell>
                    <TableCell className="max-w-xs align-top text-muted-foreground break-words whitespace-normal">{r.valorAnterior ?? "—"}</TableCell>
                    <TableCell className="max-w-xs align-top break-words whitespace-normal">{r.valorNovo ?? "—"}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
        </CardContent>
      </Card>
      <p className="text-xs text-muted-foreground">O registo não pode ser alterado nem apagado. Palavras-passe e chaves nunca aparecem aqui.</p>
    </div>
  );
}
