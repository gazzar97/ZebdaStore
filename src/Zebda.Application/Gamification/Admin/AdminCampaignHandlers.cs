using Zebda.Application.Abstractions;
using Zebda.Application.Common;
using Zebda.Domain.Common;
using Zebda.Domain.Gamification;
using Zebda.Domain.Gamification.Campaigns;

namespace Zebda.Application.Gamification.Admin;

internal sealed class AdminGetCampaignHandler(ICampaignAdminReader reader)
    : IQueryHandler<AdminGetCampaignQuery, Result<Versioned<AdminCampaignResponse>>>
{
    public async Task<Result<Versioned<AdminCampaignResponse>>> HandleAsync(AdminGetCampaignQuery query, CancellationToken cancellationToken) =>
        await reader.GetAsync(query.Id, cancellationToken) is { } campaign ? campaign : GamificationErrors.NotFound;
}

/// <summary><c>POST /admin/campaigns/validate</c>: the checks of a new campaign, the warnings and the summary; writes nothing.</summary>
internal sealed class ValidateCampaignHandler(CampaignChecker checker, ICampaignType campaignType, TimeProvider timeProvider)
    : IQueryHandler<ValidateCampaignQuery, CampaignValidationResponse>
{
    public async Task<CampaignValidationResponse> HandleAsync(ValidateCampaignQuery query, CancellationToken cancellationToken)
    {
        var values = query.Request.ToValues();
        var check = await checker.CheckAsync(values, timeProvider.GetUtcNow(), cancellationToken);
        var rulesAreValid = !check.Errors.Any(e => e.Field.StartsWith("rules", StringComparison.Ordinal));
        return new(GamificationErrors.ToDictionary(check.Errors), check.Warnings, rulesAreValid ? campaignType.Summarise(values.Rules!) : null);
    }
}

/// <summary><c>POST /admin/campaigns</c>: a new <c>Draft</c>.</summary>
internal sealed class CreateCampaignHandler(
    IUnitOfWork unitOfWork,
    ICampaignRepository campaigns,
    CampaignChecker checker,
    ICampaignType campaignType,
    ICampaignAdminReader reader,
    ICurrentActor actor,
    TimeProvider timeProvider) : ICommandHandler<CampaignRequest, Result<Versioned<AdminCampaignResponse>>>
{
    public async Task<Result<Versioned<AdminCampaignResponse>>> HandleAsync(CampaignRequest command, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var values = command.ToValues();
        var check = await checker.CheckAsync(values, now, cancellationToken);
        if (check.Errors.Count > 0)
        {
            return GamificationErrors.Fields(check.Errors);
        }

        var campaign = Campaign.Create(campaignType.Type, values, actor.Id ?? Guid.Empty, now);
        campaigns.Add(campaign);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return (await reader.GetAsync(campaign.Id, cancellationToken))!;
    }
}

/// <summary>
/// <c>PUT /admin/campaigns/{id}</c> (<c>If-Match</c>): 404, then missing rules (400), then locked fields (409), then field
/// errors (400), then a stale version (412). The rules are checked only while they may change.
/// </summary>
internal sealed class UpdateCampaignHandler(
    IUnitOfWork unitOfWork,
    ICampaignRepository campaigns,
    CampaignChecker checker,
    ICampaignAdminReader reader,
    TimeProvider timeProvider) : ICommandHandler<UpdateCampaignCommand, Result<Versioned<AdminCampaignResponse>>>
{
    public async Task<Result<Versioned<AdminCampaignResponse>>> HandleAsync(UpdateCampaignCommand command, CancellationToken cancellationToken)
    {
        var campaign = await campaigns.GetByIdAsync(command.Id, cancellationToken);
        if (campaign is null)
        {
            return GamificationErrors.NotFound;
        }

        var values = command.Request.ToValues();
        if (values.Rules is null)
        {
            return GamificationErrors.Fields([CampaignChecker.RulesMissing]);
        }

        var editable = campaign.CheckEditable(values);
        if (editable.IsFailure)
        {
            return editable.Error;
        }

        var now = timeProvider.GetUtcNow();
        var errors = campaign.HasOpenRules
            ? (await checker.CheckAsync(values, now, cancellationToken)).Errors
            : await checker.CheckFieldsAsync(values, now, cancellationToken);
        if (errors.Count > 0)
        {
            return GamificationErrors.Fields(errors);
        }

        campaigns.SetExpectedVersion(campaign, command.ExpectedVersion);
        var updated = campaign.Update(values, now);
        if (updated.IsFailure)
        {
            return updated.Error;
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            return GamificationErrors.PreconditionFailed;
        }

        return (await reader.GetAsync(campaign.Id, cancellationToken))!;
    }
}

/// <summary>
/// <c>POST /admin/campaigns/{id}/activate|pause|resume|end</c> (no <c>If-Match</c>). The row is locked first, so a
/// parallel admin or checkout can only delay the call, never fail it; repeating the state saves nothing.
/// </summary>
internal sealed class SetCampaignStatusHandler(IUnitOfWork unitOfWork, ICampaignRepository campaigns, TimeProvider timeProvider)
    : ICommandHandler<SetCampaignStatusCommand, Result>
{
    public async Task<Result> HandleAsync(SetCampaignStatusCommand command, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var campaign = await campaigns.GetForUpdateAsync(command.Id, cancellationToken);
        if (campaign is null)
        {
            return GamificationErrors.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        var changed = command.Action switch
        {
            CampaignAction.Activate => campaign.Activate(now),
            CampaignAction.Pause => campaign.Pause(now),
            CampaignAction.Resume => campaign.Resume(now),
            _ => campaign.End(now),
        };
        if (changed.IsFailure)
        {
            return changed.Error;
        }

        if (changed.Value)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        return Result.Success();
    }
}
