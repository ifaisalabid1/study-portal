using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

using StudyPortal.Domain.Questions;

namespace StudyPortal.Infrastructure.Persistence.Configurations;

internal sealed class QuestionConfiguration : IEntityTypeConfiguration<Question>
{
    public void Configure(EntityTypeBuilder<Question> builder)
    {
        builder.Property(q => q.StemHtml).HasMaxLength(Question.StemMaxLength).IsRequired();
        builder.Property(q => q.ExplanationHtml).HasMaxLength(Question.ExplanationMaxLength);
        builder.Property(q => q.Source).HasMaxLength(Question.SourceMaxLength);

        builder.HasOne(q => q.Category)
            .WithMany()
            .HasForeignKey(q => q.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(q => q.Options)
            .WithOne()
            .HasForeignKey(o => o.QuestionId)
            .OnDelete(DeleteBehavior.Cascade);

        // MCQ practice page: published questions of one chapter.
        builder.HasIndex(q => new { q.CategoryId, q.Status });
    }
}