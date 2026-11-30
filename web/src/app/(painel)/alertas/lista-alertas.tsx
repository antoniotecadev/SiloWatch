"use client";

import Link from "next/link";
import { useState } from "react";
import useSWR from "swr";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Card, CardContent } from "@/components/ui/card";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Skeleton } from "@/components/ui/skeleton";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { SeveridadeBadge } from "@/components/estado";
import { haQuanto } from "@/lib/formato";
import type { Alerta, EstadoAlerta } from "@/lib/tipos";

export const NOMES_ESTADO_ALERTA: Record<EstadoAlerta, string> = {
  Novo: "Novo",
  Reconhecido: "Reconhecido",
  EmTratamento: "Em tratamento",
  Resolvido: "Resolvido",
};

const FILTROS = [
  { valor: "Abertos", texto: "Abertos" },
  { valor: "Novo", texto: "Novos" },
  { valor: "Reconhecido", texto: "Reconhecidos" },
  { valor: "EmTratamento", texto: "Em tratamento" },
  { valor: "Resolvido", texto: "Resolvidos" },
  { valor: "Todos", texto: "Todos" },
];

export function ListaAlertas() {
  const [estado, setEstado] = useState("Abertos");
  const [categoria, setCategoria] = useState("todas");
  const consulta = new URLSearchParams({ estado, limite: "200" });
  if (categoria !== "todas") consulta.set("categoria", categoria);
  const { data, error } = useSWR<Alerta[]>(`alertas?${consulta}`);

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold">Alertas</h1>
          <p className="text-sm text-muted-foreground">Das unidades a que tem acesso. Os mais graves primeiro.</p>
        </div>
        <div className="flex gap-2">
          <Select value={estado} onValueChange={setEstado}>
            <SelectTrigger className="w-40" aria-label="Estado"><SelectValue /></SelectTrigger>
            <SelectContent>
              {FILTROS.map((f) => <SelectItem key={f.valor} value={f.valor}>{f.texto}</SelectItem>)}
            </SelectContent>
          </Select>
          <Select value={categoria} onValueChange={setCategoria}>
            <SelectTrigger className="w-40" aria-label="Categoria"><SelectValue /></SelectTrigger>
            <SelectContent>
              <SelectItem value="todas">Todas as categorias</SelectItem>
              <SelectItem value="Operacional">Operacionais</SelectItem>
              <SelectItem value="Tecnico">Técnicos</SelectItem>
            </SelectContent>
          </Select>
        </div>
      </div>

      {error && <Alert variant="destructive"><AlertDescription>{error.message}</AlertDescription></Alert>}

      <Card className="py-0">
        <CardContent className="px-0">
          {!data ? (
            <div className="space-y-2 p-4">{Array.from({ length: 4 }, (_, i) => <Skeleton key={i} className="h-10" />)}</div>
          ) : data.length === 0 ? (
            <p className="p-8 text-center text-sm text-muted-foreground">Nenhum alerta com estes filtros.</p>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Severidade</TableHead>
                  <TableHead>Onde</TableHead>
                  <TableHead>Problema</TableHead>
                  <TableHead className="hidden lg:table-cell">Explicação</TableHead>
                  <TableHead>Estado</TableHead>
                  <TableHead className="text-right">Actualizado</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.map((a) => (
                  <TableRow key={a.id} className="cursor-pointer">
                    <TableCell><SeveridadeBadge severidade={a.severidade} tecnico={a.categoria === "Tecnico"} /></TableCell>
                    <TableCell className="whitespace-nowrap">
                      <Link href={`/alertas/${a.id}`} className="font-medium hover:underline">{a.silo} · {a.sensor}</Link>
                      <p className="text-xs text-muted-foreground">{a.unidade}</p>
                    </TableCell>
                    <TableCell>{a.titulo}</TableCell>
                    <TableCell className="hidden max-w-md truncate text-muted-foreground lg:table-cell" title={a.mensagem}>{a.mensagem}</TableCell>
                    <TableCell className="whitespace-nowrap">
                      {NOMES_ESTADO_ALERTA[a.estado]}
                      {a.nivelEscalonamento !== "Nenhum" && (
                        <span className="block text-xs font-medium text-critico">escalado ao {a.nivelEscalonamento}</span>
                      )}
                    </TableCell>
                    <TableCell className="text-right whitespace-nowrap text-muted-foreground">{haQuanto(a.actualizadoEm)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
        </CardContent>
      </Card>
    </div>
  );
}
