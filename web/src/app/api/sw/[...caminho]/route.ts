import { NextResponse, type NextRequest } from "next/server";
import { API_URL, COOKIE_SESSAO } from "@/lib/config";

/**
 * BFF: o browser chama /api/sw/<caminho> e este handler chama a API em /api/<caminho>, juntando o token
 * que está no cookie httpOnly. A API continua a verificar tudo (perfil e unidade); aqui só se transporta.
 *
 * - As rotas dos gateways (chave X-Api-Key) e o login não passam por aqui.
 * - A resposta é passada em stream, sem a ler para memória: é assim que o SSE (/api/sw/eventos) funciona.
 */
const BLOQUEADAS = [/^gateway(\/|$)/i, /^auth\/login$/i];

type Contexto = { params: Promise<{ caminho: string[] }> };

async function encaminhar(pedido: NextRequest, { params }: Contexto) {
  const { caminho } = await params;
  if (caminho.some((s) => s === "." || s === ".." || s.includes("\\"))) {
    return NextResponse.json({ erro: "Caminho inválido." }, { status: 400 });
  }
  const rota = caminho.map(encodeURIComponent).join("/");
  if (BLOQUEADAS.some((r) => r.test(rota))) {
    return NextResponse.json({ erro: "Não encontrado." }, { status: 404 });
  }

  // CSRF: um pedido que altera dados tem de vir deste mesmo site (além do cookie SameSite=Lax).
  if (pedido.method !== "GET" && pedido.method !== "HEAD") {
    const origem = pedido.headers.get("origin");
    if (origem && new URL(origem).host !== pedido.headers.get("host")) {
      return NextResponse.json({ erro: "Origem não autorizada." }, { status: 403 });
    }
  }

  const token = pedido.cookies.get(COOKIE_SESSAO)?.value;
  if (!token) {
    return NextResponse.json({ erro: "Sessão expirada." }, { status: 401 });
  }

  const cabecalhos = new Headers({
    Authorization: `Bearer ${token}`,
    Accept: pedido.headers.get("accept") ?? "application/json",
  });
  const tipo = pedido.headers.get("content-type");
  if (tipo) cabecalhos.set("Content-Type", tipo);

  let resposta: Response;
  try {
    resposta = await fetch(new URL(`/api/${rota}${pedido.nextUrl.search}`, API_URL), {
      method: pedido.method,
      headers: cabecalhos,
      body: pedido.method === "GET" || pedido.method === "HEAD" ? undefined : await pedido.arrayBuffer(),
      cache: "no-store",
      signal: pedido.signal, // se o browser fechar a página, o pedido à API também é cancelado
    });
  } catch {
    return NextResponse.json({ erro: "A API do SiloWatch não responde." }, { status: 503 });
  }

  const devolver = new Headers();
  const tipoResposta = resposta.headers.get("content-type");
  if (tipoResposta) devolver.set("Content-Type", tipoResposta);
  // Ficheiros (ex.: o relatório PDF): o nome com que o browser o guarda.
  const anexo = resposta.headers.get("content-disposition");
  if (anexo) devolver.set("Content-Disposition", anexo);
  if (tipoResposta?.startsWith("text/event-stream")) {
    // "no-transform": o servidor do Next.js não comprime (a compressão reteria os eventos).
    devolver.set("Cache-Control", "no-cache, no-transform");
    devolver.set("X-Accel-Buffering", "no");
  } else {
    devolver.set("Cache-Control", "no-store");
  }

  return new Response(resposta.body, { status: resposta.status, headers: devolver });
}

export { encaminhar as GET, encaminhar as POST, encaminhar as PUT, encaminhar as DELETE };
