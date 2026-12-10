namespace Zebda.Domain.Common;

/// <summary>
/// Excludes a property of an <see cref="IAuditable"/> entity from the audit log <c>before</c>/<c>after</c> JSON.
/// Required on secret-bearing properties (password hashes, tokens, OTP hashes) — docs/05 §3.9.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
public sealed class AuditIgnoreAttribute : Attribute;
