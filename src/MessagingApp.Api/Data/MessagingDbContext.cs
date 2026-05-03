using Microsoft.EntityFrameworkCore;
using MessagingApp.Api.Models;

namespace MessagingApp.Api.Data;

public class MessagingDbContext : DbContext
{
    public MessagingDbContext(DbContextOptions<MessagingDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users { get; set; } = null!;
    public DbSet<Conversation> Conversations { get; set; } = null!;
    public DbSet<UserConversation> UserConversations { get; set; } = null!;
    public DbSet<RefreshToken> RefreshTokens { get; set; } = null!;
    public DbSet<StickerPack> StickerPacks { get; set; } = null!;
    public DbSet<Sticker> Stickers { get; set; } = null!;
    public DbSet<UserStickerPack> UserStickerPacks { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // User configuration
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.PhoneNumber).IsUnique();
            entity.Property(u => u.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        });

        // Conversation configuration
        modelBuilder.Entity<Conversation>(entity =>
        {
            entity.Property(c => c.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        });

        // UserConversation configuration
        modelBuilder.Entity<UserConversation>(entity =>
        {
            entity.HasIndex(uc => new { uc.UserId, uc.ConversationId }).IsUnique();
            entity.Property(uc => uc.JoinedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(uc => uc.UnreadCount).HasDefaultValue(0);

            entity.HasOne(uc => uc.User)
                .WithMany(u => u.UserConversations)
                .HasForeignKey(uc => uc.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(uc => uc.Conversation)
                .WithMany(c => c.UserConversations)
                .HasForeignKey(uc => uc.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // RefreshToken configuration
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasIndex(rt => rt.Token);
            entity.Property(rt => rt.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(rt => rt.User)
                .WithMany()
                .HasForeignKey(rt => rt.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // StickerPack configuration
        modelBuilder.Entity<StickerPack>(entity =>
        {
            entity.Property(sp => sp.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(sp => sp.IsDefault).HasDefaultValue(false);
        });

        // Sticker configuration
        modelBuilder.Entity<Sticker>(entity =>
        {
            entity.Property(s => s.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(s => s.Order).HasDefaultValue(0);

            entity.HasOne(s => s.StickerPack)
                .WithMany(sp => sp.Stickers)
                .HasForeignKey(s => s.StickerPackId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // UserStickerPack configuration
        modelBuilder.Entity<UserStickerPack>(entity =>
        {
            entity.HasKey(usp => new { usp.UserId, usp.StickerPackId });
            entity.Property(usp => usp.AddedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(usp => usp.Order).HasDefaultValue(0);

            entity.HasOne(usp => usp.User)
                .WithMany()
                .HasForeignKey(usp => usp.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(usp => usp.StickerPack)
                .WithMany(sp => sp.UserStickerPacks)
                .HasForeignKey(usp => usp.StickerPackId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
