using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DiscussionBoard.Data;

//gives database access for the discussion board
public class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{

    public DbSet<Forum> Forums => Set<Forum>();

    //
    public DbSet<DiscussionThread> DiscussionThreads =>
        Set<DiscussionThread>();


    public DbSet<Post> Posts => Set<Post>();

    //Gets votes on post/replies
    public DbSet<PostVote> PostVotes => Set<PostVote>();

    //gets votes on discussion
    public DbSet<DiscussionVote> DiscussionVotes =>
        Set<DiscussionVote>();


    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>()
            .Property(user => user.DisplayName)
            .HasDefaultValue(string.Empty);

        builder.Entity<ApplicationUser>()
            .Property(user => user.AvatarId)
            .HasDefaultValue(AvatarCatalog.DefaultId);

        builder.Entity<DiscussionThread>()
            .HasOne(thread => thread.Forum)
            .WithMany(forum => forum.DiscussionThreads)
            .HasForeignKey(thread => thread.ForumId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<DiscussionThread>()
            .HasOne(thread => thread.ApplicationUser)
            .WithMany(user => user.DiscussionThreads)
            .HasForeignKey(thread => thread.ApplicationUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Post>()
            .HasOne(post => post.DiscussionThread)
            .WithMany(thread => thread.Posts)
            .HasForeignKey(post => post.DiscussionThreadId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Post>()
            .HasOne(post => post.ParentPost)
            .WithMany(post => post.Replies)
            .HasForeignKey(post => post.ParentPostId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Post>()
            .HasOne(post => post.ApplicationUser)
            .WithMany(user => user.Posts)
            .HasForeignKey(post => post.ApplicationUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<PostVote>(entity =>
        {
            entity.ToTable(table =>
                table.HasCheckConstraint(
                    "CK_PostVotes_Value",
                    "Value IN (-1, 1)"));

            entity.HasIndex(vote => new
                {
                    vote.PostId,
                    vote.ApplicationUserId
                })
                .IsUnique();

            entity.HasOne(vote => vote.Post)
                .WithMany()
                .HasForeignKey(vote => vote.PostId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(vote => vote.ApplicationUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DiscussionVote>(entity =>
        {
            entity.ToTable(table =>
                table.HasCheckConstraint(
                    "CK_DiscussionVotes_Value",
                    "Value IN (-1, 1)"));

            entity.HasIndex(vote => new
                {
                    vote.DiscussionThreadId,
                    vote.ApplicationUserId
                })
                .IsUnique();

            entity.HasOne(vote => vote.DiscussionThread)
                .WithMany()
                .HasForeignKey(vote => vote.DiscussionThreadId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(vote => vote.ApplicationUserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
