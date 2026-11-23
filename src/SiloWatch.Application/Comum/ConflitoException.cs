namespace SiloWatch.Application.Comum;

/// <summary>
/// O pedido chocou com outro ao mesmo tempo (ex.: o gateway reenviou um lote que ainda estava a ser gravado).
/// A API responde 409 e o gateway volta a tentar mais tarde; da segunda vez as leituras já existem e
/// contam como duplicadas.
/// </summary>
public sealed class ConflitoException(string mensagem) : Exception(mensagem);
