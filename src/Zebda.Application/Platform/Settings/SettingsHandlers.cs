using System.Globalization;
using System.Text.Json;
using Zebda.Application.Abstractions;
using Zebda.Application.Common;
using Zebda.Application.Platform.Contracts;
using Zebda.Domain.Common;

namespace Zebda.Application.Platform.Settings;

/// <summary>
/// Typed access to <c>platform.app_settings</c> (D-046): a section without a row is its default (05 §3.9); values are
/// camelCase JSON. Implements the <see cref="IAppSettings"/> contract other modules read.
/// </summary>
internal sealed class AppSettings(ISettingsStore store, IOtpSettingsDefaults otpDefaults) : IAppSettings
{
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<DeliverySettings> GetDeliveryAsync(CancellationToken cancellationToken) =>
        (await ReadAsync<DeliverySettings>(store, SettingKeys.Delivery, cancellationToken)).Value ?? DeliverySettings.Default;

    public async Task<DiscountCapSettings> GetDiscountCapAsync(CancellationToken cancellationToken) =>
        (await ReadAsync<DiscountCapSettings>(store, SettingKeys.DiscountCap, cancellationToken)).Value ?? DiscountCapSettings.Default;

    public async Task<OtpSettings> GetOtpAsync(CancellationToken cancellationToken) =>
        (await ReadAsync<OtpSettings>(store, SettingKeys.Otp, cancellationToken)).Value ?? otpDefaults.Defaults;

    public async Task<RewardsSettings> GetRewardsAsync(CancellationToken cancellationToken) =>
        (await ReadAsync<RewardsSettings>(store, SettingKeys.Rewards, cancellationToken)).Value ?? RewardsSettings.Default;

    internal static async Task<(T? Value, StoredSetting? Row)> ReadAsync<T>(ISettingsStore store, string key, CancellationToken cancellationToken)
        where T : class
    {
        var row = await store.GetAsync(key, cancellationToken);
        return (row is null ? null : JsonSerializer.Deserialize<T>(row.Json, Json), row);
    }

    internal static string Version(StoredSetting? row) => (row?.Version ?? 0).ToString(CultureInfo.InvariantCulture);
}

/// <summary><c>GET /admin/settings</c>: every section, stored or default, with its version.</summary>
internal sealed class AdminGetSettingsHandler(ISettingsStore store, IOtpSettingsDefaults otpDefaults)
    : IQueryHandler<AdminGetSettingsQuery, AdminSettingsResponse>
{
    public async Task<AdminSettingsResponse> HandleAsync(AdminGetSettingsQuery query, CancellationToken cancellationToken)
    {
        var (delivery, deliveryRow) = await AppSettings.ReadAsync<DeliverySettings>(store, SettingKeys.Delivery, cancellationToken);
        var (cap, capRow) = await AppSettings.ReadAsync<DiscountCapSettings>(store, SettingKeys.DiscountCap, cancellationToken);
        var (otp, otpRow) = await AppSettings.ReadAsync<OtpSettings>(store, SettingKeys.Otp, cancellationToken);
        var (rewards, rewardsRow) = await AppSettings.ReadAsync<RewardsSettings>(store, SettingKeys.Rewards, cancellationToken);

        return new AdminSettingsResponse(
            SettingResponses.Delivery(delivery ?? DeliverySettings.Default, deliveryRow),
            SettingResponses.DiscountCap(cap ?? DiscountCapSettings.Default, capRow),
            SettingResponses.Otp(otp ?? otpDefaults.Defaults, otpRow),
            SettingResponses.Rewards(rewards ?? RewardsSettings.Default, rewardsRow));
    }
}

/// <summary><c>PUT /admin/settings/delivery</c> (<c>If-Match</c>).</summary>
internal sealed class UpdateDeliverySettingsHandler(ISettingsStore store, ICurrentActor actor)
    : ICommandHandler<UpdateSettingCommand<DeliverySettingsRequest>, Result<Versioned<DeliverySettingsResponse>>>
{
    public Task<Result<Versioned<DeliverySettingsResponse>>> HandleAsync(UpdateSettingCommand<DeliverySettingsRequest> command, CancellationToken cancellationToken) =>
        SettingResponses.SaveAsync(
            store,
            actor,
            SettingKeys.Delivery,
            new DeliverySettings(command.Request.FlatFee, command.Request.FreeThreshold, command.Request.MinOrder),
            command.ExpectedVersion,
            SettingResponses.Delivery,
            cancellationToken);
}

/// <summary><c>PUT /admin/settings/discount-cap</c> (<c>If-Match</c>).</summary>
internal sealed class UpdateDiscountCapSettingsHandler(ISettingsStore store, ICurrentActor actor)
    : ICommandHandler<UpdateSettingCommand<DiscountCapSettingsRequest>, Result<Versioned<DiscountCapSettingsResponse>>>
{
    public Task<Result<Versioned<DiscountCapSettingsResponse>>> HandleAsync(UpdateSettingCommand<DiscountCapSettingsRequest> command, CancellationToken cancellationToken) =>
        SettingResponses.SaveAsync(
            store,
            actor,
            SettingKeys.DiscountCap,
            new DiscountCapSettings(command.Request.MaxPercentBp),
            command.ExpectedVersion,
            SettingResponses.DiscountCap,
            cancellationToken);
}

/// <summary><c>PUT /admin/settings/otp</c> (<c>If-Match</c>); the next OTP request/verify uses the new values.</summary>
internal sealed class UpdateOtpSettingsHandler(ISettingsStore store, ICurrentActor actor)
    : ICommandHandler<UpdateSettingCommand<OtpSettingsRequest>, Result<Versioned<OtpSettingsResponse>>>
{
    public Task<Result<Versioned<OtpSettingsResponse>>> HandleAsync(UpdateSettingCommand<OtpSettingsRequest> command, CancellationToken cancellationToken) =>
        SettingResponses.SaveAsync(
            store,
            actor,
            SettingKeys.Otp,
            new OtpSettings(command.Request.TtlSeconds, command.Request.MaxAttempts, command.Request.ResendSeconds, command.Request.MaxPerHour),
            command.ExpectedVersion,
            SettingResponses.Otp,
            cancellationToken);
}

/// <summary><c>PUT /admin/settings/rewards</c> (<c>If-Match</c>); existing credit keeps its date.</summary>
internal sealed class UpdateRewardsSettingsHandler(ISettingsStore store, ICurrentActor actor)
    : ICommandHandler<UpdateSettingCommand<RewardsSettingsRequest>, Result<Versioned<RewardsSettingsResponse>>>
{
    public Task<Result<Versioned<RewardsSettingsResponse>>> HandleAsync(UpdateSettingCommand<RewardsSettingsRequest> command, CancellationToken cancellationToken) =>
        SettingResponses.SaveAsync(
            store,
            actor,
            SettingKeys.Rewards,
            new RewardsSettings(command.Request.DefaultExpiryDays),
            command.ExpectedVersion,
            SettingResponses.Rewards,
            cancellationToken);
}

internal static class SettingResponses
{
    public static readonly Error PreconditionFailed =
        Error.PreconditionFailed("common.precondition_failed", "تم تعديل البيانات من مستخدم آخر، أعد التحميل وحاول مرة أخرى");

    public static DeliverySettingsResponse Delivery(DeliverySettings value, StoredSetting? row) =>
        new(value.FlatFee, value.FreeThreshold, value.MinOrder, AppSettings.Version(row), row?.UpdatedAt.UtcDateTime);

    public static DiscountCapSettingsResponse DiscountCap(DiscountCapSettings value, StoredSetting? row) =>
        new(value.MaxPercentBp, AppSettings.Version(row), row?.UpdatedAt.UtcDateTime);

    public static OtpSettingsResponse Otp(OtpSettings value, StoredSetting? row) =>
        new(value.TtlSeconds, value.MaxAttempts, value.ResendSeconds, value.MaxPerHour, AppSettings.Version(row), row?.UpdatedAt.UtcDateTime);

    public static RewardsSettingsResponse Rewards(RewardsSettings value, StoredSetting? row) =>
        new(value.DefaultExpiryDays, AppSettings.Version(row), row?.UpdatedAt.UtcDateTime);

    public static async Task<Result<Versioned<TResponse>>> SaveAsync<TValue, TResponse>(
        ISettingsStore store,
        ICurrentActor actor,
        string key,
        TValue value,
        uint expectedVersion,
        Func<TValue, StoredSetting?, TResponse> map,
        CancellationToken cancellationToken)
    {
        var saved = await store.SaveAsync(key, JsonSerializer.Serialize(value, AppSettings.Json), expectedVersion, actor.Id ?? Guid.Empty, cancellationToken);
        return saved is null ? PreconditionFailed : new Versioned<TResponse>(map(value, saved), saved.Version);
    }
}
