namespace ChatDoc.Api.Documents;

/// <summary>Texto extraído de uma página do PDF.</summary>
public sealed record PageText(int PageNumber, string Text);

/// <summary>Trecho de texto que vira um vetor no banco.</summary>
public sealed record TextChunk(int PageNumber, int ChunkIndex, string Content);

/// <summary>Erro causado pelo arquivo enviado (PDF inválido, sem texto etc.). Vira HTTP 400.</summary>
public sealed class DocumentProcessingException(string message, Exception? innerException = null)
    : Exception(message, innerException);
