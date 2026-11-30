"use client";

import { createContext, use, type ReactNode } from "react";
import type { Perfil, Utilizador } from "@/lib/tipos";

const SessaoContexto = createContext<Utilizador | null>(null);

/** Disponibiliza o utilizador (lido no servidor) aos componentes do browser. */
export function SessaoProvider({ utilizador, children }: { utilizador: Utilizador; children: ReactNode }) {
  return <SessaoContexto value={utilizador}>{children}</SessaoContexto>;
}

export function useUtilizador(): Utilizador {
  const utilizador = use(SessaoContexto);
  if (!utilizador) throw new Error("useUtilizador tem de estar dentro de um SessaoProvider.");
  return utilizador;
}

// O que cada perfil pode fazer (igual às políticas da API; aqui só serve para mostrar ou esconder botões).
export const pode = {
  tratarAlertas: (p: Perfil) => ["Operador", "Gestor", "Tecnico", "Administrador"].includes(p),
  demonstracao: (p: Perfil) => ["Tecnico", "Administrador"].includes(p),
  gerirUtilizadores: (p: Perfil) => p === "Administrador",
  registarLotes: (p: Perfil) => ["Gestor", "Tecnico", "Administrador"].includes(p),
  decidirArejamento: (p: Perfil) => ["Operador", "Gestor", "Tecnico", "Administrador"].includes(p),
  verAuditoria: (p: Perfil) => ["Tecnico", "Administrador"].includes(p),
};

export const NOMES_PERFIL: Record<Perfil, string> = {
  Administrador: "Administrador",
  Director: "Director",
  Gestor: "Gestor",
  Operador: "Operador",
  Tecnico: "Técnico",
};
