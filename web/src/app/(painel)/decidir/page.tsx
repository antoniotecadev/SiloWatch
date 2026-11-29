import type { Metadata } from "next";
import { Decidir } from "./decidir";

export const metadata: Metadata = { title: "Decidir" };

/** Semana 5: arejamento (RF-24, HU-04) e ordem de escoamento (RF-27, HU-05) de cada unidade. */
export default async function PaginaDecidir({ searchParams }: PageProps<"/decidir">) {
  const { unidade, separador } = await searchParams;
  return (
    <Decidir
      unidadeInicial={typeof unidade === "string" ? unidade : null}
      separadorInicial={separador === "escoamento" ? "escoamento" : "arejamento"}
    />
  );
}
