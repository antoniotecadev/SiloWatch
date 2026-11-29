import type { Metadata } from "next";
import { DetalheSilo } from "./detalhe-silo";

export const metadata: Metadata = { title: "Silo" };

/** RF-29 / HU-03: mapa de calor do silo; ao tocar num sensor, o gráfico das últimas 72 h (RF-30). */
export default async function PaginaSilo({ params }: PageProps<"/silos/[id]">) {
  const { id } = await params;
  return <DetalheSilo id={id} />;
}
