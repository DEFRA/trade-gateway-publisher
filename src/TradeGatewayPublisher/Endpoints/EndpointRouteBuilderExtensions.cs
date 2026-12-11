using System.Diagnostics.CodeAnalysis;
using System.Net;
using Defra.TradeImports.Messaging.Publishing;
using Infrastructure;
using Infrastructure.Activity;
using Infrastructure.Messaging;
using Infrastructure.Messaging.Extensions;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Trade.Gateway.Api.Client.Clients;
using Trade.Gateway.Api.Contract.Certificate;
using TradeGatewayPublisher.Config;

namespace TradeGatewayPublisher.Endpoints;

public static class EndpointRouteBuilderExtensions
{
    [ExcludeFromCodeCoverage(Justification = "Covered by integration tests")]
    public static void MapEndpoints(this IEndpointRouteBuilder app)
    {
        const string groupName = "Jobs";

        app.MapGet("ched/{chedId}", PublishChed)
            .WithName("ForceChedPublish")
            .WithTags(groupName)
            .WithSummary("Forces a publish of a ched")
            .WithDescription("Forces a publish of a ched")
            .ProducesProblem(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        app.MapGet("itahc/{itahcId}", PublishItahc)
            .WithName("ForceItahcPublish")
            .WithTags(groupName)
            .WithSummary("Forces a publish of an itahc (intra)")
            .WithDescription("Forces a publish of an itahc (intra)")
            .ProducesProblem(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status500InternalServerError);

        app.MapGet("health/activity", GetActivity).AllowAnonymous();
    }

    /// <param name="chedId"></param>
    /// <param name="gatewayChedClient"></param>
    /// <param name="snsPublisher"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet]
    internal static async Task<IResult> PublishChed(
        [FromRoute] string chedId,
        [FromServices] ITracesGatewayChedClient gatewayChedClient,
        [FromServices] ISnsPublisher snsPublisher,
        [FromServices] IOptions<TracesUpdatePublisherOptions> options,
        CancellationToken cancellationToken
    )
    {
        var apiResponse = await gatewayChedClient.GetChedCertification(chedId, cancellationToken);
        if (apiResponse.StatusCode == HttpStatusCode.NotFound)
        {
            return Results.NotFound();
        }

        if (apiResponse.IsSuccessful)
        {
            await snsPublisher.PublishAsync(
                options.Value.ChedInternalTopicArn,
                new DefraUNVTDCHEDSummaryProfileItem()
                {
                    Id = chedId,
                    Origin = "Force",
                    Created = DateTimeOffset.UtcNow,
                    Updated = DateTimeOffset.UtcNow,
                }.ToJson(),
                cancellationToken: cancellationToken,
                duplicationId: apiResponse.GetDuplicationId()
            );

            return Results.Ok();
        }

        return Results.Problem(
            new ProblemDetails()
            {
                Title = "Error retrieving ched",
                Status = apiResponse.StatusCode.HasValue ? (int)apiResponse.StatusCode.Value : 500,
                Detail = apiResponse.Error.Message,
            }
        );
    }

    /// <param name="itahcId"></param>
    /// <param name="gatewayIntraClient"></param>
    /// <param name="snsPublisher"></param>
    /// <param name="options"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    [HttpGet]
    internal static async Task<IResult> PublishItahc(
        [FromRoute] string itahcId,
        [FromServices] ITracesGatewayIntraClient gatewayIntraClient,
        [FromServices] ISnsPublisher snsPublisher,
        [FromServices] IOptions<TracesUpdatePublisherOptions> options,
        CancellationToken cancellationToken
    )
    {
        var apiResponse = await gatewayIntraClient.GetIntraCertification(itahcId, cancellationToken);
        if (apiResponse.StatusCode == HttpStatusCode.NotFound)
        {
            return Results.NotFound();
        }

        if (apiResponse.IsSuccessful)
        {
            // The intra certificate has no last-updated date, so de-duplicate on the summary item
            // (id + timestamp of this force), the same way the polling job does.
            var item = new DefraUNVTDINTRASummaryProfileItem()
            {
                Id = itahcId,
                Origin = "Force",
                Created = DateTimeOffset.UtcNow,
                Updated = DateTimeOffset.UtcNow,
            };

            await snsPublisher.PublishAsync(
                options.Value.IntraInternalTopicArn,
                item.ToJson(),
                cancellationToken: cancellationToken,
                duplicationId: item.GetDuplicationId()
            );

            return Results.Ok();
        }

        return Results.Problem(
            new ProblemDetails()
            {
                Title = "Error retrieving itahc",
                Status = apiResponse.StatusCode.HasValue ? (int)apiResponse.StatusCode.Value : 500,
                Detail = apiResponse.Error.Message,
            }
        );
    }

    internal static async Task<Ok<ActivityResponse>> GetActivity(
        [FromServices] IPollActivityStore pollActivityStore,
        [FromServices] IPublishActivityStore publishActivityStore,
        [FromServices] IOptions<TracesServiceBusOptions> asbOptions,
        CancellationToken cancellationToken
    )
    {
        var names = PublishingNames(asbOptions.Value);

        var polling = (await pollActivityStore.GetAllAsync(cancellationToken))
            .OrderBy(x => x.Id, StringComparer.Ordinal)
            .Select(x => new PollActivityView(x.Id, x.LastPolledAt, x.LastRetrievedAt, x.LastFailedAt))
            .ToList();

        var publishing = (await publishActivityStore.GetAllAsync(cancellationToken))
            .OrderBy(x => x.Id, StringComparer.Ordinal)
            .Select(x => new PublishActivityView(
                names.GetValueOrDefault(x.Id) ?? x.Id,
                x.Id,
                x.Transport.ToString().ToLowerInvariant(),
                x.LastPublishedAt,
                x.LastFailedAt
            ))
            .ToList();

        return TypedResults.Ok(new ActivityResponse(polling, publishing));
    }

    private static Dictionary<string, string> PublishingNames(TracesServiceBusOptions asb) =>
        asb.Topics()
            .Where(topic => topic.Name is not null)
            .ToDictionary(topic => topic.TopicName.ToTopicKey(), topic => topic.Name!);

    internal sealed record ActivityResponse(
        IReadOnlyList<PollActivityView> Polling,
        IReadOnlyList<PublishActivityView> Publishing
    );

    internal sealed record PollActivityView(
        string DataType,
        DateTime? LastPolledAt,
        DateTime? LastRetrievedAt,
        DateTime? LastFailedAt
    );

    internal sealed record PublishActivityView(
        string Name,
        string QueueOrTopicName,
        string Transport,
        DateTime? LastPublishedAt,
        DateTime? LastFailedAt
    );
}
