using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Features;
using Portfolio.Application.Ai;
using Portfolio.Application.Conversations;

namespace Portfolio.Api.Conversations;

/// <summary>
/// Optional version 2 transport. It reports stages that really started and one validated terminal frame, never
/// partial model output. Failures known before any work starts stay ordinary HTTP problems.
/// </summary>
internal sealed class ConversationEventStream(
    ConversationService service, IConversationFailureDiagnostics diagnostics)
{
    public const string MediaType = "text/event-stream";

    public static bool IsRequested(HttpRequest request) => request.GetTypedHeaders().Accept
        .Any(accepted => accepted.MediaType.Equals(MediaType, StringComparison.OrdinalIgnoreCase));

    public async Task<IResult> SendAsync(
        HttpResponse response,
        ConversationRequest request,
        Action<ConversationResponse> onCompleted,
        CancellationToken cancellationToken)
    {
        var stages = Channel.CreateUnbounded<ConversationStage>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = true });
        var work = ExecuteAsync(request, stages.Writer, cancellationToken);
        try
        {
            if (!await stages.Reader.WaitToReadAsync(cancellationToken))
            {
                var immediate = await work;
                if (!immediate.Outcome.IsAnswerOutcome())
                {
                    onCompleted(immediate);
                    return ConversationProblem.For(immediate).ToResult(isVersionTwo: true);
                }
            }

            response.ContentType = MediaType;
            response.Headers["X-Accel-Buffering"] = "no";
            response.HttpContext.Features.Get<IHttpResponseBodyFeature>()?.DisableBuffering();
            var sequence = 0;
            await foreach (var stage in stages.Reader.ReadAllAsync(cancellationToken))
            {
                await WriteAsync(response, "progress", new { sequence = ++sequence, stage = stage.ToWireValue() },
                    cancellationToken);
            }

            await WriteTerminalAsync(response, work, sequence + 1, onCompleted, cancellationToken);
            return Results.Empty;
        }
        finally
        {
            // A disconnected visitor cancels the work; wait so that its admission is released before returning.
            await ((Task)work).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task<ConversationResponse> ExecuteAsync(
        ConversationRequest request, ChannelWriter<ConversationStage> stages, CancellationToken cancellationToken)
    {
        try
        {
            return await service.SendAsync(request, cancellationToken, stage => stages.TryWrite(stage));
        }
        finally
        {
            stages.Complete();
        }
    }

    private async Task WriteTerminalAsync(
        HttpResponse response,
        Task<ConversationResponse> work,
        int sequence,
        Action<ConversationResponse> onCompleted,
        CancellationToken cancellationToken)
    {
        ConversationResponse result;
        try
        {
            result = await work;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // The status is already sent, so an unexpected error can only be reported as a safe terminal frame.
            diagnostics.Failure(ConversationFailureStage.Request, new AiProviderFailure(AiProviderFailureKind.Unavailable));
            await WriteAsync(response, "failure", ConversationProblem.Unavailable.ToFrame(sequence), cancellationToken);
            return;
        }

        onCompleted(result);
        if (result.Outcome.IsAnswerOutcome())
        {
            await WriteAsync(response, "result", new { sequence, response = ConversationWire.VersionTwo(result) },
                cancellationToken);
        }
        else
        {
            await WriteAsync(response, "failure", ConversationProblem.For(result).ToFrame(sequence), cancellationToken);
        }
    }

    private static async Task WriteAsync(
        HttpResponse response, string name, object data, CancellationToken cancellationToken)
    {
        await response.WriteAsync(
            $"event: {name}\ndata: {JsonSerializer.Serialize(data, JsonSerializerOptions.Web)}\n\n", cancellationToken);
        await response.Body.FlushAsync(cancellationToken);
    }
}
