import { NextResponse, type NextRequest } from "next/server";
import { COOKIE_SESSAO } from "@/lib/config";

/**
 * Verificação rápida (no Next.js 16, o "middleware" chama-se "proxy"): sem cookie de sessão, vai para o login.
 * É só uma conveniência. A verificação a sério é feita pela API em cada pedido (token, perfil e unidade).
 */
export function proxy(pedido: NextRequest) {
  if (!pedido.cookies.has(COOKIE_SESSAO)) {
    const login = new URL("/login", pedido.url);
    if (pedido.nextUrl.pathname !== "/") login.searchParams.set("voltar", pedido.nextUrl.pathname);
    return NextResponse.redirect(login);
  }
  return NextResponse.next();
}

export const config = {
  // Tudo menos o login, as rotas /api (o BFF responde 401 sozinho) e os ficheiros estáticos.
  matcher: ["/((?!login|api|_next|favicon.ico|.*\\..*).*)"],
};
