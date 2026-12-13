using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Zebda.Infrastructure.Persistence;

/// <summary>Row version mapped to PostgreSQL's <c>xmin</c> system column (admin <c>ETag</c>s, docs/05 §1).</summary>
internal static class RowVersion
{
    public const string PropertyName = "xmin";

    public static void MapXmin<T>(this EntityTypeBuilder<T> builder)
        where T : class =>
        builder.Property<uint>(PropertyName).IsRowVersion();
}
