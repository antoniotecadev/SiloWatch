/** Endereço da API .NET, visto pelo servidor Next.js (nunca pelo browser). */
export const API_URL = process.env.SILOWATCH_API_URL ?? "http://localhost:5080";

/** Cookie httpOnly onde o BFF guarda o token (JWT) da API. O JavaScript do browser não o consegue ler. */
export const COOKIE_SESSAO = "sw_sessao";
