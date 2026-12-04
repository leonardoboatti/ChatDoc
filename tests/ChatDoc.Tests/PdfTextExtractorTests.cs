using ChatDoc.Api.Documents;

namespace ChatDoc.Tests;

public class PdfTextExtractorTests
{
    [Fact]
    public void Extrai_o_texto_de_cada_pagina()
    {
        var pdf = TestPdf.Create(
            ["Politica de Home Office", "O trabalho remoto e permitido duas vezes por semana."],
            ["Reembolso de despesas", "O limite mensal e de 150 reais."]);

        var pages = new PdfTextExtractor().Extract(pdf);

        Assert.Equal(2, pages.Count);
        Assert.Equal(1, pages[0].PageNumber);
        Assert.Contains("duas vezes por semana", pages[0].Text);
        Assert.Equal(2, pages[1].PageNumber);
        Assert.Contains("150 reais", pages[1].Text);
    }

    [Fact]
    public void Arquivo_invalido_gera_erro_de_documento()
    {
        var notPdf = "%PDF-1.7 isto nao e um pdf de verdade"u8.ToArray();

        Assert.Throws<DocumentProcessingException>(() => new PdfTextExtractor().Extract(notPdf));
    }
}
