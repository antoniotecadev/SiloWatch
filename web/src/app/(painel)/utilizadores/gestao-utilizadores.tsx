"use client";

import { useState, type FormEvent } from "react";
import useSWR from "swr";
import { toast } from "sonner";
import { Loader2, Plus } from "lucide-react";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Checkbox } from "@/components/ui/checkbox";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { Skeleton } from "@/components/ui/skeleton";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { NOMES_PERFIL } from "@/components/sessao-provider";
import { enviar } from "@/lib/cliente";
import type { Perfil, UnidadeAcesso, Utilizador } from "@/lib/tipos";

const PERFIS: Perfil[] = ["Administrador", "Director", "Gestor", "Operador", "Tecnico"];
const veTudo = (p: Perfil) => p === "Administrador" || p === "Tecnico";

export function GestaoUtilizadores({ unidades }: { unidades: UnidadeAcesso[] }) {
  const { data, mutate } = useSWR<Utilizador[]>("utilizadores");
  const [editar, setEditar] = useState<Utilizador | "novo" | null>(null);

  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-semibold">Utilizadores</h1>
          <p className="text-sm text-muted-foreground">
            Director, Gestor e Operador vêem só as unidades atribuídas. Técnico e Administrador vêem todas.
          </p>
        </div>
        <Button onClick={() => setEditar("novo")}><Plus aria-hidden /> Novo utilizador</Button>
      </div>

      <Card className="py-0">
        <CardContent className="px-0">
          {!data ? (
            <div className="space-y-2 p-4">{Array.from({ length: 4 }, (_, i) => <Skeleton key={i} className="h-10" />)}</div>
          ) : (
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Nome</TableHead>
                  <TableHead>Perfil</TableHead>
                  <TableHead className="hidden md:table-cell">Unidades</TableHead>
                  <TableHead>Conta</TableHead>
                  <TableHead />
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.map((u) => (
                  <TableRow key={u.id}>
                    <TableCell>
                      <p className="font-medium">{u.nome}</p>
                      <p className="text-xs text-muted-foreground">{u.email}</p>
                    </TableCell>
                    <TableCell>{NOMES_PERFIL[u.perfil]}</TableCell>
                    <TableCell className="hidden md:table-cell text-muted-foreground">
                      {u.veTodasAsUnidades ? "Todas" : u.unidades.map((x) => x.nome).join(", ")}
                    </TableCell>
                    <TableCell className={u.activo ? undefined : "text-critico"}>{u.activo ? "Activa" : "Desactivada"}</TableCell>
                    <TableCell className="text-right">
                      <Button variant="ghost" size="sm" onClick={() => setEditar(u)}>Editar</Button>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          )}
        </CardContent>
      </Card>

      {editar && (
        <FormularioUtilizador
          utilizador={editar === "novo" ? null : editar}
          unidades={unidades}
          aoFechar={() => setEditar(null)}
          aoGravar={async () => {
            setEditar(null);
            await mutate();
          }}
        />
      )}
    </div>
  );
}

function FormularioUtilizador({ utilizador, unidades, aoFechar, aoGravar }: {
  utilizador: Utilizador | null;
  unidades: UnidadeAcesso[];
  aoFechar: () => void;
  aoGravar: () => Promise<void>;
}) {
  const novo = utilizador === null;
  const [perfil, setPerfil] = useState<Perfil>(utilizador?.perfil ?? "Operador");
  const [activo, setActivo] = useState(utilizador?.activo ?? true);
  const [escolhidas, setEscolhidas] = useState<string[]>(utilizador?.veTodasAsUnidades ? [] : utilizador?.unidades.map((u) => u.id) ?? []);
  const [aGravar, setAGravar] = useState(false);

  async function gravar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const dados = new FormData(evento.currentTarget);
    const comum = {
      nome: String(dados.get("nome") ?? ""),
      perfil,
      telefone: String(dados.get("telefone") ?? "") || null,
      unidades: veTudo(perfil) ? [] : escolhidas,
    };
    setAGravar(true);
    try {
      if (novo) {
        await enviar("utilizadores", "POST", { ...comum, email: dados.get("email"), palavraPasse: dados.get("palavraPasse") });
      } else {
        await enviar(`utilizadores/${utilizador.id}`, "PUT", { ...comum, activo });
        const nova = String(dados.get("palavraPasse") ?? "");
        if (nova) await enviar(`utilizadores/${utilizador.id}/palavra-passe`, "POST", { palavraPasse: nova });
      }
      toast.success(novo ? "Utilizador criado" : "Utilizador actualizado");
      await aoGravar();
    } catch (e) {
      toast.error("Não foi possível gravar", { description: (e as Error).message });
    } finally {
      setAGravar(false);
    }
  }

  return (
    <Dialog open onOpenChange={(aberto) => !aberto && aoFechar()}>
      <DialogContent className="max-h-[90svh] overflow-y-auto">
        <form onSubmit={gravar} className="space-y-4">
          <DialogHeader>
            <DialogTitle>{novo ? "Novo utilizador" : `Editar ${utilizador.nome}`}</DialogTitle>
            <DialogDescription>
              A palavra-passe precisa de 8+ caracteres, com maiúscula, minúscula, número e símbolo.
            </DialogDescription>
          </DialogHeader>
          <div className="space-y-2">
            <Label htmlFor="nome">Nome</Label>
            <Input id="nome" name="nome" defaultValue={utilizador?.nome} required maxLength={100} />
          </div>
          {novo && (
            <div className="space-y-2">
              <Label htmlFor="email">Email</Label>
              <Input id="email" name="email" type="email" required />
            </div>
          )}
          <div className="space-y-2">
            <Label htmlFor="palavraPasse">{novo ? "Palavra-passe" : "Nova palavra-passe (opcional)"}</Label>
            <Input id="palavraPasse" name="palavraPasse" type="password" autoComplete="new-password" required={novo} />
          </div>
          <div className="grid gap-4 sm:grid-cols-2">
            <div className="space-y-2">
              <Label>Perfil</Label>
              <Select value={perfil} onValueChange={(v) => setPerfil(v as Perfil)}>
                <SelectTrigger className="w-full"><SelectValue /></SelectTrigger>
                <SelectContent>{PERFIS.map((p) => <SelectItem key={p} value={p}>{NOMES_PERFIL[p]}</SelectItem>)}</SelectContent>
              </Select>
            </div>
            <div className="space-y-2">
              <Label htmlFor="telefone">Telefone (SMS e WhatsApp)</Label>
              <Input id="telefone" name="telefone" defaultValue={utilizador?.telefone ?? ""} placeholder="+244 9…" />
            </div>
          </div>
          {!veTudo(perfil) && (
            <fieldset className="space-y-2">
              <legend className="text-sm font-medium">Unidades a que tem acesso</legend>
              {unidades.map((u) => (
                <label key={u.id} className="flex items-center gap-2 text-sm">
                  <Checkbox
                    checked={escolhidas.includes(u.id)}
                    onCheckedChange={(v) => setEscolhidas((actual) => (v ? [...actual, u.id] : actual.filter((x) => x !== u.id)))}
                  />
                  {u.nome}
                </label>
              ))}
            </fieldset>
          )}
          {!novo && (
            <label className="flex items-center gap-2 text-sm">
              <Checkbox checked={activo} onCheckedChange={(v) => setActivo(v === true)} />
              Conta activa (desmarcar impede o login)
            </label>
          )}
          <DialogFooter>
            <Button type="button" variant="ghost" onClick={aoFechar}>Cancelar</Button>
            <Button type="submit" disabled={aGravar}>{aGravar && <Loader2 className="animate-spin" aria-hidden />} Gravar</Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}
