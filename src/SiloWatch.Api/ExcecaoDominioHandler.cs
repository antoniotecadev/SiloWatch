using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SiloWatch.Application.Acesso;
using SiloWatch.Application.Comum;
using SiloWatch.Domain.Comum;

namespace SiloWatch.Api;

/// <summary>
/// Transforma excepções conhecidas em respostas HTTP com a mensagem em português
/// (em NestJS seria um ExceptionFilter global):
///   DomainException    → 400 Pedido inválido
///   ConflitoException  → 409 Conflito (o cliente pode tentar de novo)
///   AcessoNegadoException → 403 Sem acesso (unidade de outra pessoa, HU-12)
/// Qualquer outra excepção continua a ser um 500.
/// </summary>
public sealed class ExcecaoDominioHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excecao, CancellationToken ct)
    {
        var (estado, titulo) = excecao switch
        {
            DomainException => (StatusCodes.Status400BadRequest, "Pedido inválido"),
            ConflitoException => (StatusCodes.Status409Conflict, "Conflito"),
            AcessoNegadoException => (StatusCodes.Status403Forbidden, "Sem acesso"),
            _ => (0, string.Empty)
        };
        if (estado == 0)
            return false;

        contexto.Response.StatusCode = estado;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            Exception = excecao,
            ProblemDetails = new ProblemDetails
            {
                Status = estado,
                Title = titulo,
                Detail = excecao.Message
            }
        });
    }
}
