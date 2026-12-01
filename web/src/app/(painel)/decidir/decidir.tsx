"use client";

import { useState } from "react";
import useSWR from "swr";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Skeleton } from "@/components/ui/skeleton";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { ArejamentoUnidadePainel } from "@/components/arejamento-unidade";
import { AvisoActualizacaoFalhada, podeManterDadosAnteriores } from "@/components/aviso-actualizacao";
import { EscoamentoUnidade } from "@/components/escoamento";
import type { Painel } from "@/lib/tipos";

export function Decidir({ unidadeInicial, separadorInicial }: { unidadeInicial: string | null; separadorInicial: string }) {
  const { data: painel, error } = useSWR<Painel>("painel");
  const [escolhida, setEscolhida] = useState<string | null>(unidadeInicial);

  if (error && (!painel || !podeManterDadosAnteriores(error))) return <Alert variant="destructive"><AlertDescription>{error.message}</AlertDescription></Alert>;
  if (!painel) return <Skeleton className="h-96 w-full rounded-xl" />;
  if (painel.unidades.length === 0) return <Alert><AlertDescription>Não tem acesso a nenhuma unidade.</AlertDescription></Alert>;

  const unidade = painel.unidades.find((u) => u.id === escolhida) ?? painel.unidades[0];

  return (
    <div className="space-y-6">
      {error && <AvisoActualizacaoFalhada erro={error} />}
      <div className="space-y-3">
        <div>
          <h1 className="text-2xl font-semibold">Decidir</h1>
          <p className="text-sm text-muted-foreground">Quando arejar e que silo escoar primeiro.</p>
        </div>
        {painel.unidades.length > 1 && (
          <div className="flex flex-wrap gap-2" role="group" aria-label="Unidade">
            {painel.unidades.map((u) => (
              <Button key={u.id} size="sm" variant={u.id === unidade.id ? "default" : "outline"} onClick={() => setEscolhida(u.id)}>
                {u.nome}
              </Button>
            ))}
          </div>
        )}
      </div>

      <Tabs defaultValue={separadorInicial} className="gap-4">
        <TabsList>
          <TabsTrigger value="arejamento">Arejamento</TabsTrigger>
          <TabsTrigger value="escoamento">Ordem de escoamento</TabsTrigger>
        </TabsList>
        <TabsContent value="arejamento">
          <ArejamentoUnidadePainel unidadeId={unidade.id} />
        </TabsContent>
        <TabsContent value="escoamento">
          <EscoamentoUnidade unidadeId={unidade.id} />
        </TabsContent>
      </Tabs>
    </div>
  );
}
