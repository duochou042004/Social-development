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
    public DbSet<Group> Groups { get; set; } = null!;
    public DbSet<UserGroup> UserGroups { get; set; } = null!;
    public DbSet<GroupSettings> GroupSettings { get; set; } = null!;
    public DbSet<GroupInviteLink> GroupInviteLinks { get; set; } = null!;
    public DbSet<PinnedMessage> PinnedMessages { get; set; } = null!;
    public DbSet<Channel> Channels { get; set; } = null!;
    public DbSet<UserChannel> UserChannels { get; set; } = null!;
    public DbSet<WebPushSubscription> WebPushSubscriptions { get; set; } = null!;
    public DbSet<MediaAsset> MediaAssets { get; set; } = null!;

    // The conversation rows that give access, by the rule of MessageService.CanAccessConversationAsync (keep both
    // the same): in a group or channel, a row left behind by a banned, pending or rejected member does not count
    // (F-34, F-35). Code that adds or removes rows uses UserConversations, which has one row per user and conversation.
    public IQueryable<UserConversation> ActiveUserConversations => UserConversations.Where(uc =>
        (uc.Conversation.Type != "Group" && uc.Conversation.Type != "Channel")
        || Groups.Any(g => g.ConversationId == uc.ConversationId && !g.IsDeleted
            && !g.UserGroups.Any(ug => ug.UserId == uc.UserId && ug.IsBanned)
            && (g.UserGroups.Any(ug => ug.UserId == uc.UserId && ug.IsApproved)
                || (uc.Conversation.Type == "Channel"
                    && UserChannels.Any(s => s.ChannelId == g.Id && s.UserId == uc.UserId)))));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // User configuration
        modelBuilder.Entity<User>(entity =>
        {
            // Email is the auth identifier. Filtered unique index so legacy rows
            // with a NULL email do not collide.
            entity.HasIndex(u => u.Email)
                .IsUnique()
                .HasFilter("[Email] IS NOT NULL");
            // Phone is now optional; only enforce uniqueness on non-empty values so
            // the many email-registered users (empty phone) do not collide.
            entity.HasIndex(u => u.PhoneNumber)
                .IsUnique()
                .HasFilter("[PhoneNumber] <> ''");
            entity.Property(u => u.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
        });

        modelBuilder.Entity<MediaAsset>(entity =>
        {
            entity.HasIndex(asset => asset.OwnerId);
            entity.HasIndex(asset => asset.StorageKey).IsUnique();
            entity.Property(asset => asset.CreatedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(asset => asset.Owner)
                .WithMany()
                .HasForeignKey(asset => asset.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WebPushSubscription>(entity =>
        {
            entity.HasIndex(subscription => subscription.EndpointHash)
                .IsUnique();
            entity.HasIndex(subscription => subscription.UserId);
            entity.Property(subscription => subscription.CreatedAt)
                .HasDefaultValueSql("GETUTCDATE()");
            entity.Property(subscription => subscription.LastUsedAt)
                .HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(subscription => subscription.User)
                .WithMany()
                .HasForeignKey(subscription => subscription.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Group configuration
        modelBuilder.Entity<Group>(entity =>
        {
            entity.HasIndex(g => g.ConversationId).IsUnique();
            entity.HasIndex(g => g.OwnerId);
            entity.Property(g => g.Type).HasDefaultValue("Group");
            entity.Property(g => g.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(g => g.IsDeleted).HasDefaultValue(false);

            entity.HasOne(g => g.Conversation)
                .WithOne()
                .HasForeignKey<Group>(g => g.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(g => g.Owner)
                .WithMany()
                .HasForeignKey(g => g.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // UserGroup configuration
        modelBuilder.Entity<UserGroup>(entity =>
        {
            entity.HasIndex(ug => new { ug.UserId, ug.GroupId }).IsUnique();
            entity.HasIndex(ug => ug.GroupId);
            entity.Property(ug => ug.Role).HasDefaultValue("Member");
            entity.Property(ug => ug.JoinedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(ug => ug.UnreadCount).HasDefaultValue(0);

            entity.HasOne(ug => ug.User)
                .WithMany()
                .HasForeignKey(ug => ug.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(ug => ug.Group)
                .WithMany(g => g.UserGroups)
                .HasForeignKey(ug => ug.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // GroupSettings configuration
        modelBuilder.Entity<GroupSettings>(entity =>
        {
            entity.Property(gs => gs.WhoCanSendMessage).HasDefaultValue("AllMembers");
            entity.Property(gs => gs.WhoCanAddMember).HasDefaultValue("OnlyAdmins");
            entity.Property(gs => gs.WhoCanEditInfo).HasDefaultValue("OnlyAdmins");

            entity.HasOne(gs => gs.Group)
                .WithOne(g => g.Settings)
                .HasForeignKey<GroupSettings>(gs => gs.GroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // GroupInviteLink configuration
        modelBuilder.Entity<GroupInviteLink>(entity =>
        {
            entity.HasIndex(link => link.Token).IsUnique();
            entity.HasIndex(link => link.GroupId);
            entity.Property(link => link.CreatedAt).HasDefaultValueSql("GETUTCDATE()");
            entity.Property(link => link.UsedCount).HasDefaultValue(0);
            entity.Property(link => link.IsRevoked).HasDefaultValue(false);

            entity.HasOne(link => link.Group)
                .WithMany(g => g.InviteLinks)
                .HasForeignKey(link => link.GroupId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(link => link.CreatedBy)
                .WithMany()
                .HasForeignKey(link => link.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // PinnedMessage configuration
        modelBuilder.Entity<PinnedMessage>(entity =>
        {
            entity.HasIndex(pin => new { pin.GroupId, pin.MessageId }).IsUnique();
            entity.Property(pin => pin.PinnedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(pin => pin.Group)
                .WithMany(g => g.PinnedMessages)
                .HasForeignKey(pin => pin.GroupId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(pin => pin.PinnedBy)
                .WithMany()
                .HasForeignKey(pin => pin.PinnedById)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Channel configuration
        modelBuilder.Entity<Channel>(entity =>
        {
            entity.HasKey(channel => channel.Id);
            entity.Property(channel => channel.SubscriberCount).HasDefaultValue(0);
            entity.Property(channel => channel.PostCount).HasDefaultValue(0);

            entity.HasOne(channel => channel.Group)
                .WithOne(group => group.Channel)
                .HasForeignKey<Channel>(channel => channel.Id)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // UserChannel configuration
        modelBuilder.Entity<UserChannel>(entity =>
        {
            entity.HasIndex(uc => new { uc.UserId, uc.ChannelId }).IsUnique();
            entity.Property(uc => uc.NotificationSetting).HasDefaultValue("All");
            entity.Property(uc => uc.SubscribedAt).HasDefaultValueSql("GETUTCDATE()");

            entity.HasOne(uc => uc.User)
                .WithMany()
                .HasForeignKey(uc => uc.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(uc => uc.Channel)
                .WithMany(c => c.UserChannels)
                .HasForeignKey(uc => uc.ChannelId)
                .OnDelete(DeleteBehavior.Cascade);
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
            entity.Property(uc => uc.IsArchived).HasDefaultValue(false);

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
            entity.HasIndex(rt => rt.FamilyId);
            entity.HasIndex(rt => rt.ExpiresAt);
            entity.Property(rt => rt.IsRevoked).IsConcurrencyToken();
            // The default also serves a rolled-back version, which inserts rows without a family.
            entity.Property(rt => rt.FamilyId).HasDefaultValueSql("NEWID()");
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
