using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SiloWatch.Domain.Comum;

namespace SiloWatch.Api;

/// <summary>Transforma uma DomainException numa resposta 400 com a mensagem em português.</summary>
public sealed class ExcecaoDominioHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext contexto, Exception excecao, CancellationToken ct)
    {
        if (excecao is not DomainException)
            return false;

        contexto.Response.StatusCode = StatusCodes.Status400BadRequest;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = contexto,
            Exception = excecao,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Pedido inválido",
                Detail = excecao.Message
            }
        });
    }
}
