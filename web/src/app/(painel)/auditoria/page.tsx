import type { Metadata } from "next";
import { exigirPerfil } from "@/lib/sessao";
import { RegistoAuditoriaLista } from "./registo-auditoria";

export const metadata: Metadata = { title: "Auditoria" };

/** RF-36: quem mudou o quê e quando. Só para o Técnico e o Administrador. */
export default async function PaginaAuditoria({ searchParams }: PageProps<"/auditoria">) {
  await exigirPerfil("Tecnico", "Administrador");
  const { siloId } = await searchParams;
  return <RegistoAuditoriaLista siloId={typeof siloId === "string" ? siloId : null} />;
}
