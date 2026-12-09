using DiscussionBoard.Models;
using DiscussionBoard.Services;

namespace DiscussionBoard.ViewModels;

public class PostTreeVoteViewModel
{
    public Post Post { get; set; } = null!;

    public VoteSummary VoteSummary { get; set; } = new(0, 0, null);

    public List<PostTreeVoteViewModel> Replies { get; set; } = [];
}
