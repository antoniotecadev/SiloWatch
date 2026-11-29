import { AppShell } from "@/components/app-shell";
import { EventosProvider } from "@/components/eventos-provider";
import { SessaoProvider } from "@/components/sessao-provider";
import { Fornecedores } from "@/components/fornecedores";
import { exigirUtilizador } from "@/lib/sessao";

/** Todas as páginas dentro de (painel) precisam de sessão. O utilizador é lido uma vez, no servidor. */
export default async function LayoutPainel({ children }: LayoutProps<"/">) {
  const utilizador = await exigirUtilizador();

  return (
    <SessaoProvider utilizador={utilizador}>
      <Fornecedores>
        <EventosProvider>
          <AppShell>{children}</AppShell>
        </EventosProvider>
      </Fornecedores>
    </SessaoProvider>
  );
}
