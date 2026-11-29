// Pedidos feitos pelo browser. Passam sempre pelo BFF (/api/sw/...), que junta o token do cookie.

export class ErroApi extends Error {
  constructor(
    message: string,
    public readonly estado: number,
  ) {
    super(message);
  }
}

export async function pedir<T>(caminho: string, init?: RequestInit): Promise<T> {
  const resposta = await fetch(`/api/sw/${caminho.replace(/^\/+/, "")}`, {
    ...init,
    headers: {
      Accept: "application/json",
      ...(init?.body ? { "Content-Type": "application/json" } : {}),
      ...init?.headers,
    },
  });

  if (resposta.status === 401) {
    // Recarregamento completo de propósito: limpa a cache do SWR e o estado da sessão antiga.
    // eslint-disable-next-line @next/next/no-location-assign-relative-destination
    window.location.href = "/login?expirou=1";
    throw new ErroApi("A sessão expirou.", 401);
  }
  if (!resposta.ok) {
    // A API responde com ProblemDetails, com a explicação em português em "detail".
    const problema = (await resposta.json().catch(() => null)) as { detail?: string; title?: string; erro?: string } | null;
    const mensagem =
      problema?.detail ?? problema?.erro ?? problema?.title ??
      (resposta.status === 403 ? "Não tem permissão para fazer isto." : `Erro ${resposta.status}`);
    throw new ErroApi(mensagem, resposta.status);
  }
  if (resposta.status === 204) return undefined as T;
  return (await resposta.json()) as T;
}

/** Função de leitura para o SWR: a chave é o caminho na API (ex.: "painel", "silos/{id}/mapa"). */
export const leitor = <T>(caminho: string) => pedir<T>(caminho);

export const enviar = <T>(caminho: string, metodo: "POST" | "PUT" | "DELETE", corpo?: unknown) =>
  pedir<T>(caminho, { method: metodo, body: corpo === undefined ? undefined : JSON.stringify(corpo) });
