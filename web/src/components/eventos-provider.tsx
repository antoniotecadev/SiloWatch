"use client";

import { createContext, use, useEffect, useState, type ReactNode } from "react";
import { useSWRConfig } from "swr";
import { toast } from "sonner";
import type { EventoSiloWatch } from "@/lib/tipos";

type EstadoLigacao = "a-ligar" | "ligado" | "desligado";
const EventosContexto = createContext<EstadoLigacao>("a-ligar");

/**
 * Tempo real (RNF-11): abre uma ligação Server-Sent Events ao BFF (/api/sw/eventos → API /api/eventos).
 * Cada evento faz o SWR voltar a pedir os dados afectados (painel, silo, alertas), sem recarregar a página.
 * Se a ligação cair, o EventSource volta a ligar sozinho. Um alerta crítico novo aparece também num aviso.
 */
export function EventosProvider({ children }: { children: ReactNode }) {
  const { mutate } = useSWRConfig();
  const [estado, setEstado] = useState<EstadoLigacao>("a-ligar");

  useEffect(() => {
    const fonte = new EventSource("/api/sw/eventos");
    fonte.onopen = () => setEstado("ligado");
    fonte.onerror = () => setEstado("desligado");

    const actualizar = (evento: EventoSiloWatch) =>
      mutate(
        (chave) =>
          typeof chave === "string" &&
          (chave === "painel" || chave.startsWith("alertas") || chave.startsWith("escoamento") || chave.includes("arejamento") ||
            chave.includes(evento.siloId) ||
            (evento.alertaId !== null && chave.includes(evento.alertaId)) || chave.startsWith("sensores/")),
        undefined,
        { revalidate: true },
      );

    const aoAnalisar = (m: MessageEvent<string>) => actualizar(JSON.parse(m.data) as EventoSiloWatch);
    const aoAlertar = (m: MessageEvent<string>) => {
      const evento = JSON.parse(m.data) as EventoSiloWatch;
      actualizar(evento);
      if (evento.severidade === "Critico") toast.error("Alerta crítico", { description: "Há um alerta crítico novo ou que piorou. Veja a lista de alertas." });
      else toast.warning("Alerta actualizado", { description: "Um alerta foi criado ou mudou de estado." });
    };

    fonte.addEventListener("analise", aoAnalisar);
    fonte.addEventListener("alerta", aoAlertar);
    return () => fonte.close();
  }, [mutate]);

  return <EventosContexto value={estado}>{children}</EventosContexto>;
}

export function useLigacaoTempoReal(): EstadoLigacao {
  return use(EventosContexto);
}
