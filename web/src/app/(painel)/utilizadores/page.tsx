import type { Metadata } from "next";
import { exigirPerfil } from "@/lib/sessao";
import { GestaoUtilizadores } from "./gestao-utilizadores";

export const metadata: Metadata = { title: "Utilizadores" };

/** RF-34 / RF-35: só o Administrador gere utilizadores, perfis e unidades. */
export default async function PaginaUtilizadores() {
  const admin = await exigirPerfil("Administrador");
  return <GestaoUtilizadores unidades={admin.unidades} />;
}
