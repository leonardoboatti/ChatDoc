using ChatDoc.Api.Configuration;
using ChatDoc.Api.Documents;
using Microsoft.Extensions.Options;

namespace ChatDoc.Tests;

public class TextChunkerTests
{
    private static TextChunker CreateChunker(int size = 200, int overlap = 40) =>
        new(Options.Create(new RagOptions { ChunkSize = size, ChunkOverlap = overlap }));

    private static string Words(int count) =>
        string.Join(' ', Enumerable.Range(1, count).Select(i => $"palavra{i}"));

    [Fact]
    public void Texto_curto_vira_um_unico_trecho()
    {
        var chunks = CreateChunker().Split([new PageText(1, "  Política   de home office.  ")]);

        var chunk = Assert.Single(chunks);
        Assert.Equal("Política de home office.", chunk.Content);
        Assert.Equal(1, chunk.PageNumber);
    }

    [Fact]
    public void Paginas_vazias_nao_geram_trechos()
    {
        var chunks = CreateChunker().Split([new PageText(1, "   "), new PageText(2, "\n\n")]);

        Assert.Empty(chunks);
    }

    [Fact]
    public void Texto_longo_respeita_o_tamanho_maximo()
    {
        var chunks = CreateChunker(size: 200).Split([new PageText(1, Words(300))]);

        Assert.True(chunks.Count > 1);
        Assert.All(chunks, c => Assert.InRange(c.Content.Length, 1, 200));
    }

    [Fact]
    public void Trechos_nao_cortam_palavras_e_se_sobrepoem()
    {
        var text = Words(300);
        var chunks = CreateChunker(size: 200, overlap: 40).Split([new PageText(1, text)]);

        foreach (var chunk in chunks)
        {
            Assert.All(chunk.Content.Split(' '), word => Assert.Matches(@"^palavra\d+$", word));
        }

        for (var i = 1; i < chunks.Count; i++)
        {
            var lastWordOfPrevious = chunks[i - 1].Content.Split(' ')[^1];
            Assert.Contains(lastWordOfPrevious, chunks[i].Content.Split(' '));
        }
    }

    [Fact]
    public void Todo_o_texto_aparece_em_algum_trecho()
    {
        var text = Words(300);
        var chunks = CreateChunker().Split([new PageText(1, text)]);

        var words = chunks.SelectMany(c => c.Content.Split(' ')).ToHashSet();
        Assert.All(text.Split(' '), word => Assert.Contains(word, words));
    }

    [Fact]
    public void Trechos_guardam_a_pagina_e_sao_numerados_em_sequencia()
    {
        var chunks = CreateChunker().Split([new PageText(1, Words(100)), new PageText(2, Words(100))]);

        Assert.Contains(chunks, c => c.PageNumber == 1);
        Assert.Contains(chunks, c => c.PageNumber == 2);
        Assert.Equal(Enumerable.Range(0, chunks.Count), chunks.Select(c => c.ChunkIndex));
    }

    [Fact]
    public void Prefere_cortar_no_fim_do_paragrafo()
    {
        var first = new string('a', 150);
        var second = new string('b', 150);

        var chunks = CreateChunker(size: 200, overlap: 0).Split([new PageText(1, $"{first}\n{second}")]);

        Assert.Equal(first, chunks[0].Content);
    }
}
