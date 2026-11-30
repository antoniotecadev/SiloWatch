"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useState, type ReactNode } from "react";
import { Bell, History, LayoutDashboard, LogOut, Menu, Scale, Users, Wheat } from "lucide-react";
import { Button } from "@/components/ui/button";
import {
  DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger,
} from "@/components/ui/dropdown-menu";
import { Sheet, SheetContent, SheetHeader, SheetTitle, SheetTrigger } from "@/components/ui/sheet";
import { NOMES_PERFIL, pode, useUtilizador } from "@/components/sessao-provider";
import { useLigacaoTempoReal } from "@/components/eventos-provider";
import { cn } from "@/lib/utils";

function useLigacoes() {
  const utilizador = useUtilizador();
  return [
    { href: "/", texto: "Painel", icone: LayoutDashboard },
    { href: "/decidir", texto: "Decidir", icone: Scale },
    { href: "/alertas", texto: "Alertas", icone: Bell },
    ...(pode.verAuditoria(utilizador.perfil) ? [{ href: "/auditoria", texto: "Auditoria", icone: History }] : []),
    ...(pode.gerirUtilizadores(utilizador.perfil) ? [{ href: "/utilizadores", texto: "Utilizadores", icone: Users }] : []),
  ];
}

function Navegacao({ aoEscolher }: { aoEscolher?: () => void }) {
  const caminho = usePathname();
  const ligacoes = useLigacoes();
  return (
    <>
      {ligacoes.map(({ href, texto, icone: Icone }) => {
        const activa = href === "/" ? caminho === "/" || caminho.startsWith("/silos") : caminho.startsWith(href);
        return (
          <Link
            key={href}
            href={href}
            onClick={aoEscolher}
            className={cn(
              "flex items-center gap-2 rounded-md px-3 py-2 text-sm font-medium transition-colors hover:bg-accent",
              activa ? "bg-accent text-foreground" : "text-muted-foreground",
            )}
          >
            <Icone className="size-4" aria-hidden />
            {texto}
          </Link>
        );
      })}
    </>
  );
}

function IndicadorTempoReal() {
  const estado = useLigacaoTempoReal();
  const texto = estado === "ligado" ? "Tempo real" : estado === "a-ligar" ? "A ligar…" : "Sem tempo real";
  return (
    <span className="hidden items-center gap-1.5 text-xs text-muted-foreground sm:inline-flex" title="Actualizações automáticas do servidor">
      <span className={cn("size-2 rounded-full", estado === "ligado" ? "bg-normal" : estado === "a-ligar" ? "bg-atencao" : "bg-critico")} />
      {texto}
    </span>
  );
}

export function AppShell({ children }: { children: ReactNode }) {
  const utilizador = useUtilizador();
  const router = useRouter();
  const [menuAberto, setMenuAberto] = useState(false);

  async function sair() {
    await fetch("/api/sessao/logout", { method: "POST" });
    router.replace("/login");
    router.refresh();
  }

  return (
    <div className="flex min-h-svh flex-col">
      <header className="sticky top-0 z-40 border-b bg-background/95 backdrop-blur">
        <div className="mx-auto flex h-14 w-full max-w-7xl items-center gap-3 px-4">
          <Sheet open={menuAberto} onOpenChange={setMenuAberto}>
            <SheetTrigger asChild>
              <Button variant="ghost" size="icon" className="md:hidden" aria-label="Abrir menu">
                <Menu />
              </Button>
            </SheetTrigger>
            <SheetContent side="left" className="w-64">
              <SheetHeader>
                <SheetTitle>SiloWatch</SheetTitle>
              </SheetHeader>
              <nav className="flex flex-col gap-1 px-4">
                <Navegacao aoEscolher={() => setMenuAberto(false)} />
              </nav>
            </SheetContent>
          </Sheet>

          <Link href="/" className="flex items-center gap-2 font-semibold">
            <Wheat className="size-5 text-atencao" aria-hidden />
            SiloWatch
          </Link>

          <nav className="ml-4 hidden items-center gap-1 md:flex">
            <Navegacao />
          </nav>

          <div className="ml-auto flex items-center gap-3">
            <IndicadorTempoReal />
            <DropdownMenu>
              <DropdownMenuTrigger asChild>
                <Button variant="outline" size="sm" className="max-w-48">
                  <span className="truncate">{utilizador.nome}</span>
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end" className="w-64">
                <DropdownMenuLabel className="flex flex-col gap-0.5">
                  <span>{utilizador.nome}</span>
                  <span className="text-xs font-normal text-muted-foreground">{utilizador.email}</span>
                  <span className="text-xs font-normal text-muted-foreground">
                    {NOMES_PERFIL[utilizador.perfil]} · {utilizador.veTodasAsUnidades ? "todas as unidades" : utilizador.unidades.map((u) => u.nome).join(", ")}
                  </span>
                </DropdownMenuLabel>
                <DropdownMenuSeparator />
                <DropdownMenuItem onSelect={sair}>
                  <LogOut aria-hidden />
                  Sair
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          </div>
        </div>
      </header>

      <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6">{children}</main>

      <footer className="border-t py-4 text-center text-xs text-muted-foreground">
        SiloWatch só lê dados e nunca comanda equipamentos. A decisão é sempre do operador.
      </footer>
    </div>
  );
}
