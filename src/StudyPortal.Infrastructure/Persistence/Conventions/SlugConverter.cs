using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

using StudyPortal.Domain.Common;

namespace StudyPortal.Infrastructure.Persistence.Conventions;

internal sealed class SlugConverter() : ValueConverter<Slug, string>(
    slug => slug.Value,
    value => Slug.From(value));