import type { Metadata } from "next";
import { DetalheAlerta } from "./detalhe-alerta";

export const metadata: Metadata = { title: "Alerta" };

/** HU-06: reconhecer o alerta e registar a acção feita. É também a página aberta pela ligação do email. */
export default async function PaginaAlerta({ params }: PageProps<"/alertas/[id]">) {
  const { id } = await params;
  return <DetalheAlerta id={id} />;
}
