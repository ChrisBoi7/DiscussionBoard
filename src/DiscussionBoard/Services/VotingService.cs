using DiscussionBoard.Data;
using DiscussionBoard.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiscussionBoard.Services;

public class VotingService(
    ApplicationDbContext db,
    ILogger<VotingService> logger)
{
    //Creates Voting Service
    public VotingService(ApplicationDbContext db)
        : this(db, NullLogger<VotingService>.Instance)
    {
    }

    //Gets the vote totals
    public async Task<VoteSummary> GetDiscussionVoteSummaryAsync(
        int discussionThreadId,
        string? userId)
    {
        var votes = await db.DiscussionVotes
            .AsNoTracking()
            .Where(vote => vote.DiscussionThreadId == discussionThreadId)
            .Select(vote => new
            {
                vote.ApplicationUserId,
                vote.Value
            })
            .ToListAsync();

        return CreateSummary(
            votes.Select(vote => new VoteEntry(
                vote.ApplicationUserId,
                vote.Value)),
            userId);
    }

    //Gets vote summaries for every visible post and reply in a discussion
    public async Task<IReadOnlyDictionary<int, VoteSummary>>
        GetPostVoteSummariesAsync(int discussionThreadId, string? userId)
    {
        var votes = await db.PostVotes
            .AsNoTracking()
            .Where(vote =>
                vote.Post.DiscussionThreadId == discussionThreadId &&
                !vote.Post.IsDeleted &&
                !vote.Post.DiscussionThread.IsDeleted &&
                !vote.Post.DiscussionThread.Forum.IsDeleted)
            .Select(vote => new
            {
                vote.PostId,
                vote.ApplicationUserId,
                vote.Value
            })
            .ToListAsync();

        return votes
            .GroupBy(vote => vote.PostId)
            .ToDictionary(
                group => group.Key,
                group => CreateSummary(
                    group.Select(vote => new VoteEntry(
                        vote.ApplicationUserId,
                        vote.Value)),
                    userId));
    }

    //Adds or changes or removes a vote on a discussion
    public async Task SetDiscussionVoteAsync(
        int discussionThreadId,
        string userId,
        int value)
    {
        ValidateVote(userId, value);

        var targetExists = await db.DiscussionThreads.AnyAsync(thread =>
            thread.Id == discussionThreadId &&
            !thread.IsDeleted &&
            !thread.Forum.IsDeleted);

        if (!targetExists)
        {
            throw new InvalidOperationException("Discussion not found.");
        }

        var existingVote = await db.DiscussionVotes
            .SingleOrDefaultAsync(vote =>
                vote.DiscussionThreadId == discussionThreadId &&
                vote.ApplicationUserId == userId);

        if (value == 0)
        {
            if (existingVote is null)
            {
                return;
            }

            db.DiscussionVotes.Remove(existingVote);
        }
        else if (existingVote is null)
        {
            db.DiscussionVotes.Add(new DiscussionVote
            {
                DiscussionThreadId = discussionThreadId,
                ApplicationUserId = userId,
                Value = value
            });
        }
        else
        {
            existingVote.Value = value;
        }

        try
        {
            await db.SaveChangesAsync();
            logger.LogInformation(
                "Vote updated for discussion {DiscussionThreadId} {VoteValue}",
                discussionThreadId,
                value);
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(
                ex,
                "Could not update vote {DiscussionThreadId}",
                discussionThreadId);
            throw;
        }
    }


    public async Task SetPostVoteAsync(int postId, string userId, int value)
    {
        ValidateVote(userId, value);

        var targetExists = await db.Posts.AnyAsync(post =>
            post.Id == postId &&
            !post.IsDeleted &&
            !post.DiscussionThread.IsDeleted &&
            !post.DiscussionThread.Forum.IsDeleted);

        if (!targetExists)
        {
            throw new InvalidOperationException("Post not found.");
        }

        var existingVote = await db.PostVotes
            .SingleOrDefaultAsync(vote =>
                vote.PostId == postId &&
                vote.ApplicationUserId == userId);

        if (value == 0)
        {
            if (existingVote is null)
            {
                return;
            }

            db.PostVotes.Remove(existingVote);
        }
        else if (existingVote is null)
        {
            db.PostVotes.Add(new PostVote
            {
                PostId = postId,
                ApplicationUserId = userId,
                Value = value
            });
        }
        else
        {
            existingVote.Value = value;
        }

        try
        {
            await db.SaveChangesAsync();
            logger.LogInformation(
                "Vote updated for post {PostId} {VoteValue}",
                postId,
                value);
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Could not update vote for post {PostId}", postId);
            throw;
        }
    }

    private static void ValidateVote(string userId, int value)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("You must be signed in to upvote or downvote", nameof(userId));
        }

        if (value is not (-1 or 0 or 1))
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "Vote must be -1, 0, or 1.");
        }
    }

    private static VoteSummary CreateSummary(
        IEnumerable<VoteEntry> votes,
        string? userId)
    {
        var voteList = votes.ToList();

        var currentUserVote = userId is null
            ? null
            : voteList
                .Where(vote => vote.UserId == userId)
                .Select(vote => (int?)vote.Value)
                .FirstOrDefault();

        return new VoteSummary(
            Upvotes: voteList.Count(vote => vote.Value == 1),
            Downvotes: voteList.Count(vote => vote.Value == -1),
            CurrentUserVote: currentUserVote);
    }

    private sealed record VoteEntry(string UserId, int Value);
}
