import "server-only";
import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { cache } from "react";
import { API_URL, COOKIE_SESSAO } from "./config";
import type { Perfil, Utilizador } from "./tipos";

/**
 * O utilizador da sessão, confirmado pela API (GET /api/auth/eu). Se o token expirou ou a conta foi
 * desactivada, devolve null. "cache" do React: uma só chamada por pedido, mesmo usada em vários sítios.
 */
export const obterUtilizador = cache(async (): Promise<Utilizador | null> => {
  const token = (await cookies()).get(COOKIE_SESSAO)?.value;
  if (!token) return null;

  try {
    const resposta = await fetch(`${API_URL}/api/auth/eu`, {
      headers: { Authorization: `Bearer ${token}` },
      cache: "no-store",
    });
    return resposta.ok ? ((await resposta.json()) as Utilizador) : null;
  } catch {
    return null; // API em baixo: tratado como sessão inválida
  }
});

/** Para páginas protegidas: sem sessão válida, vai para o login. */
export async function exigirUtilizador(): Promise<Utilizador> {
  const utilizador = await obterUtilizador();
  if (!utilizador) redirect("/login?expirou=1");
  return utilizador;
}

/** Para páginas só de alguns perfis (a API também verifica: isto só evita mostrar uma página vazia). */
export async function exigirPerfil(...perfis: Perfil[]): Promise<Utilizador> {
  const utilizador = await exigirUtilizador();
  if (!perfis.includes(utilizador.perfil)) redirect("/");
  return utilizador;
}
