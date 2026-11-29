import type { Metadata } from "next";
import { VisaoGeral } from "./visao-geral";

export const metadata: Metadata = { title: "Painel" };

/** RF-28 / HU-01: o estado de todos os silos das unidades a que o utilizador tem acesso, de um relance. */
export default function PaginaPainel() {
  return <VisaoGeral />;
}
