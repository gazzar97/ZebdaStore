namespace Zebda.Application.Cart;

/// <summary><c>PUT /cart/items/{variantId}</c> body: the new quantity (1–999).</summary>
public sealed record SetCartItemRequest(int Quantity);

/// <summary><c>POST /cart/quote</c> body; <c>promoCode</c> null/empty = none, <c>useCredit</c> defaults to <c>true</c>.</summary>
public sealed record CartQuoteRequest(string? PromoCode = null, bool? UseCredit = null);

public sealed record SetCartItemCommand(Guid CustomerId, Guid VariantId, int Quantity);

public sealed record RemoveCartItemCommand(Guid CustomerId, Guid VariantId);

public sealed record ClearCartCommand(Guid CustomerId);

/// <summary><c>GET /cart</c> (no code, credit on) and <c>POST /cart/quote</c>.</summary>
public sealed record QuoteCartQuery(Guid CustomerId, string? PromoCode = null, bool UseCredit = true);
