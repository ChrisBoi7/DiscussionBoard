namespace DiscussionBoard.Services;

//Contains vote totals
public sealed record VoteSummary(
    int Upvotes,
    int Downvotes,
    int? CurrentUserVote)
{
    //Gets the total score of upvotes - downvotes
    public int NetScore => Upvotes - Downvotes;
}
