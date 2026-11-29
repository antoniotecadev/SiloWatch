import type { Metadata } from "next";
import { ListaAlertas } from "./lista-alertas";

export const metadata: Metadata = { title: "Alertas" };

export default function PaginaAlertas() {
  return <ListaAlertas />;
}
