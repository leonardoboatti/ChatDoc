using Microsoft.Extensions.AI;

namespace ChatDoc.Tests.Fakes;

/// <summary>Devolve uma resposta fixa e guarda as mensagens recebidas para conferência.</summary>
public sealed class FakeChatClient(string answer) : IChatClient
{
    public List<ChatMessage> ReceivedMessages { get; } = [];

    public ChatOptions? ReceivedOptions { get; private set; }

    public int Calls { get; private set; }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        ReceivedMessages.AddRange(messages);
        ReceivedOptions = options;
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, answer)));
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}
