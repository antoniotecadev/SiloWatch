"use client";

import type { ReactNode } from "react";
import { SWRConfig } from "swr";
import { TooltipProvider } from "@/components/ui/tooltip";
import { leitor } from "@/lib/cliente";

/**
 * Configuração do SWR: a chave de cada pedido é o caminho na API (ex.: "painel"). Volta a pedir os dados
 * quando a janela recupera o foco e, por segurança, de minuto a minuto (o tempo real faz o resto).
 */
export function Fornecedores({ children }: { children: ReactNode }) {
  return (
    <SWRConfig value={{ fetcher: leitor, refreshInterval: 60_000, revalidateOnFocus: true, shouldRetryOnError: false }}>
      <TooltipProvider>{children}</TooltipProvider>
    </SWRConfig>
  );
}
