using System.Text.RegularExpressions;
using ChatDoc.Api.Configuration;
using Microsoft.Extensions.Options;

namespace ChatDoc.Api.Documents;

/// <summary>
/// Divide o texto das páginas em trechos de até <see cref="RagOptions.ChunkSize"/> caracteres,
/// com sobreposição entre trechos vizinhos para não cortar uma ideia no meio.
/// Cada trecho guarda a página de origem, usada depois para citar a fonte.
/// </summary>
public sealed partial class TextChunker(IOptions<RagOptions> options)
{
    private readonly int _size = options.Value.ChunkSize;
    private readonly int _overlap = options.Value.ChunkOverlap;

    public IReadOnlyList<TextChunk> Split(IEnumerable<PageText> pages)
    {
        var chunks = new List<TextChunk>();

        foreach (var page in pages)
        {
            var text = Normalize(page.Text);
            var start = 0;

            while (start < text.Length)
            {
                var end = Math.Min(start + _size, text.Length);
                if (end < text.Length)
                {
                    end = FindBreak(text, start, end);
                }

                var content = text[start..end].Trim();
                if (content.Length > 0)
                {
                    chunks.Add(new TextChunk(page.PageNumber, chunks.Count, content));
                }

                if (end >= text.Length)
                {
                    break;
                }

                start = NextStart(text, start, end);
            }
        }

        return chunks;
    }

    /// <summary>Procura o melhor ponto de corte na segunda metade do trecho: parágrafo, frase ou palavra.</summary>
    private int FindBreak(string text, int start, int end)
    {
        var minimum = start + (_size / 2);
        var window = text[minimum..end];

        var paragraph = window.LastIndexOf('\n');
        if (paragraph >= 0)
        {
            return minimum + paragraph + 1;
        }

        var sentence = window.LastIndexOf(". ", StringComparison.Ordinal);
        if (sentence >= 0)
        {
            return minimum + sentence + 2;
        }

        var word = window.LastIndexOf(' ');
        return word >= 0 ? minimum + word + 1 : end;
    }

    /// <summary>Volta <see cref="_overlap"/> caracteres e avança até o começo de uma palavra.</summary>
    private int NextStart(string text, int start, int end)
    {
        var next = end - _overlap;
        if (next <= start)
        {
            return end;
        }

        var space = text.IndexOf(' ', next, end - next);
        return space >= 0 ? space + 1 : end;
    }

    private static string Normalize(string text)
    {
        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n')
            .Select(line => Spaces().Replace(line, " ").Trim())
            .Where(line => line.Length > 0);

        return string.Join('\n', lines);
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();
}
