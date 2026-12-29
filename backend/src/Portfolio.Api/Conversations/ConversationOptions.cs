using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;

namespace Portfolio.Api.Conversations;

public sealed record ConversationOptions
{
    public const int MinimumProxyTokenLength = 32;

    public bool Enabled { get; init; }

    /// <summary>Off until incremental delivery is verified through the deployed ingress.</summary>
    public bool StreamingEnabled { get; init; }

    public int ConversationMessagesPerMinute { get; init; } = ConversationRateLimiter.ConversationMessagesPerMinute;
    public int PeerRequestsPerMinute { get; init; } = ConversationRateLimiter.PeerRequestsPerMinute;
    public int GlobalRequestsPerMinute { get; init; } = ConversationRateLimiter.GlobalRequestsPerMinute;

    public bool HasValidRateLimits => ConversationMessagesPerMinute is >= 1 and <= 1000 &&
        PeerRequestsPerMinute is >= 1 and <= 1000 && GlobalRequestsPerMinute is >= 1 and <= 10000;

    public string? ProxyToken { get; init; }

    public LanguageModelOptions LanguageModel { get; init; } = new();

    public EmbeddingOptions Embeddings { get; init; } = new();

    public ConversationRuntimeOptions Runtime { get; init; } = new();

    public bool HasValidProxyToken => ProxyToken is { Length: >= MinimumProxyTokenLength } &&
        !string.IsNullOrWhiteSpace(ProxyToken);

    public static ConversationOptions Bind(IConfiguration configuration)
    {
        var section = configuration.GetSection("Conversation");
        var runtimeDefaults = new ConversationRuntimeOptions();
        return new ConversationOptions
        {
            Enabled = section.GetValue<bool>("Enabled"),
            StreamingEnabled = section.GetValue<bool>("StreamingEnabled"),
            ConversationMessagesPerMinute = section.GetValue("ConversationMessagesPerMinute",
                ConversationRateLimiter.ConversationMessagesPerMinute),
            PeerRequestsPerMinute = section.GetValue("PeerRequestsPerMinute", ConversationRateLimiter.PeerRequestsPerMinute),
            GlobalRequestsPerMinute = section.GetValue("GlobalRequestsPerMinute", ConversationRateLimiter.GlobalRequestsPerMinute),
            ProxyToken = configuration["ConversationProxy:SharedToken"],
            LanguageModel = BindLanguageModel(section.GetSection("LanguageModel")),
            Embeddings = BindEmbeddings(section.GetSection("Embeddings")),
            Runtime = new ConversationRuntimeOptions
            {
                MaximumConcurrentConversations = section.GetValue("MaximumConcurrentConversations",
                    runtimeDefaults.MaximumConcurrentConversations),
                SessionIdleTimeout = TimeSpan.FromMinutes(section.GetValue("SessionIdleTimeoutMinutes",
                    runtimeDefaults.SessionIdleTimeout.TotalMinutes)),
                RequestTimeout = TimeSpan.FromSeconds(section.GetValue("RequestTimeoutSeconds",
                    runtimeDefaults.RequestTimeout.TotalSeconds))
            }
        };
    }

    private static LanguageModelOptions BindLanguageModel(IConfigurationSection section) => new()
    {
        Provider = section["Provider"] ?? string.Empty,
        Model = section["Model"] ?? string.Empty,
        Endpoint = section["Endpoint"],
        TimeoutSeconds = section.GetValue("TimeoutSeconds", new LanguageModelOptions().TimeoutSeconds),
        Parameters = Parameters(section.GetSection("Parameters"))
    };

    private static EmbeddingOptions BindEmbeddings(IConfigurationSection section)
    {
        var defaults = new EmbeddingOptions();
        return new EmbeddingOptions
        {
            Provider = section["Provider"] ?? string.Empty,
            Model = section["Model"] ?? string.Empty,
            ModelVersion = section["ModelVersion"] ?? string.Empty,
            Dimensions = section.GetValue<int>("Dimensions"),
            Endpoint = section["Endpoint"],
            TimeoutSeconds = section.GetValue("TimeoutSeconds", defaults.TimeoutSeconds),
            MaximumBatchSize = section.GetValue("MaximumBatchSize", defaults.MaximumBatchSize),
            Parameters = Parameters(section.GetSection("Parameters"))
        };
    }

    private static Dictionary<string, string> Parameters(IConfigurationSection section) =>
        section.GetChildren()
            .Where(child => child.Value is not null)
            .ToDictionary(child => child.Key, child => child.Value!, StringComparer.OrdinalIgnoreCase);
}
