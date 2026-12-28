using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MovieTracker.Domain.Diary;
using MovieTracker.Domain.Users;

namespace MovieTracker.Infrastructure.Persistence.Configurations;

internal sealed class DiaryShareConfiguration : IEntityTypeConfiguration<DiaryShare>
{
    public void Configure(EntityTypeBuilder<DiaryShare> builder)
    {
        builder.ToTable("diary_shares");

        builder.HasKey(share => share.Id);
        builder.Property(share => share.Id).ValueGeneratedNever();

        builder.Property(share => share.Token).HasMaxLength(ShareToken.Length);
        // Every request for a shared diary looks the token up, and no two shares may carry the same one.
        builder.HasIndex(share => share.Token).IsUnique();

        // One share per user: it covers their whole diary, so a second one would mean nothing.
        builder.HasIndex(share => share.UserId).IsUnique();

        // Cascade: deleting a user deletes their share, so the link stops working with the account.
        builder
            .HasOne<User>()
            .WithMany()
            .HasForeignKey(share => share.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
