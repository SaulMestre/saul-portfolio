using Npgsql;
using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;

namespace Portfolio.Api.Conversations;

/// <summary>Writes only bounded, project-owned stage and reason values to application logs.</summary>
public sealed class ConversationFailureLogger(ILogger<ConversationFailureLogger> logger)
    : IConversationFailureDiagnostics
{
    public void RetrievalFailed(ConversationFailureStage stage, Exception exception)
    {
        var reason = exception switch
        {
            PostgresException { SqlState: "42501" } => "database_permission_denied",
            PostgresException { SqlState: "28000" or "28P01" } => "database_authentication_failed",
            PostgresException { SqlState: "42P01" or "42703" or "42883" or "3F000" } =>
                "database_schema_incompatible",
            PostgresException { SqlState: "22000" or "22023" or "22P02" } => "database_data_invalid",
            PostgresException => "database_query_failed",
            NpgsqlException => "database_connection_or_transport_failed",
            TimeoutException => "retrieval_timeout",
            _ => "retrieval_failed"
        };
        logger.LogWarning("Conversation failure. Stage: {Stage}; Reason: {ReasonCode}", stage, reason);
    }

    public void Failure(ConversationFailureStage stage, AiProviderFailure failure) =>
        logger.LogWarning("Conversation failure. Stage: {Stage}; Reason: {ReasonCode}; Upstream status: {UpstreamStatus}",
            stage, failure.Kind, failure.UpstreamStatus);

    public void Unavailable(ConversationAvailability availability) =>
        logger.LogWarning("Conversation unavailable before execution. Reason: {ReasonCode}",
            !availability.IsAvailable ? availability.ReasonCode : "peer_metadata_missing");
}
