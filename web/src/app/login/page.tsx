import type { Metadata } from "next";
import { Wheat } from "lucide-react";
import { FormularioLogin } from "./formulario-login";

export const metadata: Metadata = { title: "Entrar" };

export default async function PaginaLogin({ searchParams }: PageProps<"/login">) {
  const { voltar, expirou } = await searchParams;
  const destino = typeof voltar === "string" && voltar.startsWith("/") && !voltar.startsWith("//") ? voltar : "/";

  return (
    <main className="flex min-h-svh items-center justify-center bg-muted/40 px-4">
      <div className="w-full max-w-sm space-y-6">
        <div className="flex flex-col items-center gap-2 text-center">
          <Wheat className="size-10 text-atencao" aria-hidden />
          <h1 className="text-2xl font-semibold">SiloWatch</h1>
          <p className="text-sm text-muted-foreground">Plataforma de decisão para armazenamento de grão</p>
        </div>
        <FormularioLogin destino={destino} expirou={expirou === "1"} />
        <p className="text-center text-xs text-muted-foreground">
          Demonstração: <code>gestor@moagem-exemplo.ao</code>, <code>operador@moagem-exemplo.ao</code>,{" "}
          <code>tecnico@tecnimil-exemplo.ao</code> ou <code>admin@silowatch.local</code>.
        </p>
      </div>
    </main>
  );
}
