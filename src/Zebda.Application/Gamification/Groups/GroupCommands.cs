namespace Zebda.Application.Gamification.Groups;

/// <summary>Moves the caller's cart into a new group; returns its id.</summary>
public sealed record CreateGroupOrderCommand(Guid CustomerId, Guid SessionId, string? Ip, Guid CampaignId);

/// <summary>Returns the id of the group.</summary>
/// <param name="Code">The invite code as typed.</param>
public sealed record JoinGroupOrderCommand(Guid CustomerId, Guid SessionId, string? Ip, string Code);

/// <summary>The caller's own line.</summary>
public sealed record SetGroupItemCommand(Guid CustomerId, Guid GroupOrderId, Guid VariantId, int Quantity);

/// <summary>The caller's own line.</summary>
public sealed record RemoveGroupItemCommand(Guid CustomerId, Guid GroupOrderId, Guid VariantId);

public sealed record LeaveGroupOrderCommand(Guid CustomerId, Guid GroupOrderId);

/// <summary>By the organiser.</summary>
public sealed record RemoveGroupMemberCommand(Guid CustomerId, Guid GroupOrderId, Guid MemberId);

/// <summary>By the organiser: a line of any person of the group.</summary>
public sealed record RemoveGroupMemberItemCommand(Guid CustomerId, Guid GroupOrderId, Guid MemberId, Guid VariantId);

/// <summary>By the organiser.</summary>
public sealed record CancelGroupOrderCommand(Guid CustomerId, Guid GroupOrderId);
