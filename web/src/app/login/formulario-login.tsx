"use client";

import { useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";
import { Loader2 } from "lucide-react";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";

export function FormularioLogin({ destino, expirou }: { destino: string; expirou: boolean }) {
  const router = useRouter();
  const [erro, setErro] = useState<string | null>(expirou ? "A sessão expirou. Entre de novo." : null);
  const [aEntrar, setAEntrar] = useState(false);

  async function entrar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const dados = new FormData(evento.currentTarget);
    setAEntrar(true);
    setErro(null);

    const resposta = await fetch("/api/sessao/login", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ email: dados.get("email"), palavraPasse: dados.get("palavraPasse") }),
    });

    if (resposta.ok) {
      router.replace(destino);
      router.refresh();
      return;
    }
    const corpo = (await resposta.json().catch(() => null)) as { erro?: string } | null;
    setErro(corpo?.erro ?? "Não foi possível entrar.");
    setAEntrar(false);
  }

  return (
    <Card>
      <CardContent>
        <form onSubmit={entrar} className="space-y-4">
          {erro && (
            <Alert variant="destructive">
              <AlertDescription>{erro}</AlertDescription>
            </Alert>
          )}
          <div className="space-y-2">
            <Label htmlFor="email">Email</Label>
            <Input id="email" name="email" type="email" autoComplete="username" required autoFocus />
          </div>
          <div className="space-y-2">
            <Label htmlFor="palavraPasse">Palavra-passe</Label>
            <Input id="palavraPasse" name="palavraPasse" type="password" autoComplete="current-password" required />
          </div>
          <Button type="submit" className="w-full" disabled={aEntrar}>
            {aEntrar && <Loader2 className="animate-spin" aria-hidden />}
            Entrar
          </Button>
        </form>
      </CardContent>
    </Card>
  );
}
