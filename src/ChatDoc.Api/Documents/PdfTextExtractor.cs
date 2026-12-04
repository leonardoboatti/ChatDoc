using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace ChatDoc.Api.Documents;

/// <summary>Extrai o texto de cada página de um PDF usando o PdfPig.</summary>
public sealed class PdfTextExtractor
{
    public IReadOnlyList<PageText> Extract(byte[] pdf)
    {
        try
        {
            using var document = PdfDocument.Open(pdf);

            return document.GetPages()
                .Select(page => new PageText(page.Number, ContentOrderTextExtractor.GetText(page)))
                .ToList();
        }
        catch (Exception ex) when (ex is not DocumentProcessingException)
        {
            throw new DocumentProcessingException("Não foi possível ler o PDF. Verifique se o arquivo não está corrompido ou protegido por senha.", ex);
        }
    }
}
