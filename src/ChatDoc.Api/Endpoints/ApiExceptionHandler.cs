using ChatDoc.Api.Documents;
using Microsoft.AspNetCore.Diagnostics;

namespace ChatDoc.Api.Endpoints;

/// <summary>Converte erros conhecidos em respostas ProblemDetails com mensagens úteis para a tela.</summary>
public sealed class ApiExceptionHandler(IProblemDetailsService problemDetails, ILogger<ApiExceptionHandler> logger)
    : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, title, detail) = exception switch
        {
            DocumentProcessingException ex =>
                (StatusCodes.Status400BadRequest, "Documento inválido", ex.Message),

            HttpRequestException or TaskCanceledException when !context.RequestAborted.IsCancellationRequested =>
                (StatusCodes.Status503ServiceUnavailable, "Provedor de IA indisponível",
                    "Não foi possível falar com o provedor de IA (Ollama ou OpenAI). Verifique se ele está rodando, se os modelos foram baixados e se a chave está correta."),

            _ => (StatusCodes.Status500InternalServerError, "Erro inesperado",
                "Ocorreu um erro ao processar a requisição. Veja o log da API para detalhes.")
        };

        if (status >= 500)
        {
            logger.LogError(exception, "Erro ao processar {Path}", context.Request.Path);
        }

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails = { Status = status, Title = title, Detail = detail }
        });
    }
}
