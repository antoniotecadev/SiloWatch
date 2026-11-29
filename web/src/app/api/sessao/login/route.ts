import { NextResponse, type NextRequest } from "next/server";
import { API_URL, COOKIE_SESSAO } from "@/lib/config";
import type { Utilizador } from "@/lib/tipos";

/**
 * Login pelo BFF: envia as credenciais à API e guarda o token num cookie httpOnly.
 * O browser recebe só os dados do utilizador; o token nunca chega ao JavaScript (protecção contra XSS).
 */
export async function POST(pedido: NextRequest) {
  const { email, palavraPasse } = (await pedido.json().catch(() => ({}))) as { email?: string; palavraPasse?: string };

  let resposta: Response;
  try {
    resposta = await fetch(`${API_URL}/api/auth/login`, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ email, palavraPasse }),
      cache: "no-store",
    });
  } catch {
    return NextResponse.json({ erro: "A API do SiloWatch não responde. Tente daqui a pouco." }, { status: 503 });
  }

  if (!resposta.ok) {
    const problema = (await resposta.json().catch(() => null)) as { detail?: string } | null;
    return NextResponse.json({ erro: problema?.detail ?? "Não foi possível entrar." }, { status: resposta.status });
  }

  const sessao = (await resposta.json()) as { token: string; expiraEm: string; utilizador: Utilizador };
  const resultado = NextResponse.json({ utilizador: sessao.utilizador });
  resultado.cookies.set(COOKIE_SESSAO, sessao.token, {
    httpOnly: true,
    sameSite: "lax", // não é enviado em pedidos POST vindos de outros sites (CSRF)
    secure: process.env.COOKIE_SEGURO === "true" || pedido.nextUrl.protocol === "https:",
    path: "/",
    expires: new Date(sessao.expiraEm),
  });
  return resultado;
}
