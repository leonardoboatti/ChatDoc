using Microsoft.Extensions.AI;

namespace ChatDoc.Tests.Fakes;

/// <summary>Gera vetores determinísticos a partir do texto, sem chamar nenhum modelo.</summary>
public sealed class FakeEmbeddingGenerator(int dimensions) : IEmbeddingGenerator<string, Embedding<float>>
{
    public List<string> Inputs { get; } = [];

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var embeddings = values.Select(value =>
        {
            Inputs.Add(value);
            var vector = new float[dimensions];
            for (var i = 0; i < value.Length; i++)
            {
                vector[value[i] % dimensions] += 1;
            }

            return new Embedding<float>(vector);
        });

        return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(embeddings.ToList()));
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
