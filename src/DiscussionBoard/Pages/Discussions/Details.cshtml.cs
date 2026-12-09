using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using DiscussionBoard.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DiscussionBoard.Pages.Discussions;

public class DetailsModel(
    DiscussionThreadService threads,
    PostService posts,
    VotingService voting) : PageModel
{
    public class ReplyInput
    {
        [Required, MaxLength(10000)]
        public string Content { get; set; } = "";

        public int? ParentPostId { get; set; }
    }

    [BindProperty]
    public ReplyInput Input { get; set; } = new();

    public DiscussionThread Thread { get; private set; } = null!;

    public VoteSummary DiscussionVoteSummary { get; private set; } =
        new(0, 0, null);

    public List<PostTreeVoteViewModel> PostTree { get; private set; } = [];

    private async Task<bool> LoadAsync(int id)
    {
        var thread = await threads.GetAsync(id);

        if (thread is null)
        {
            return false;
        }

        Thread = thread;

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        DiscussionVoteSummary =
            await voting.GetDiscussionVoteSummaryAsync(id, userId);

        var postVoteSummaries =
            await voting.GetPostVoteSummariesAsync(id, userId);

        var postsForThread = await posts.GetForThreadAsync(id);

        PostTree = PostTreeBuilder.Build(postsForThread)
            .Select(node => BuildPostNode(node, postVoteSummaries))
            .ToList();

        return true;
    }

    public async Task<IActionResult> OnGetAsync(int threadId) =>
        await LoadAsync(threadId) ? Page() : NotFound();

    public async Task<IActionResult> OnPostReplyAsync(int threadId)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Challenge();
        }

        if (!await LoadAsync(threadId))
        {
            return NotFound();
        }

        var postsForThread = await posts.GetForThreadAsync(threadId);

        if (Input.ParentPostId.HasValue &&
            !postsForThread.Any(post => post.Id == Input.ParentPostId.Value))
        {
            ModelState.AddModelError(
                "Input.ParentPostId",
                "Parent reply was not found.");
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        await posts.AddAsync(new Post
        {
            DiscussionThreadId = threadId,
            ParentPostId = Input.ParentPostId,
            Title = "Reply",
            Content = Input.Content,
            ApplicationUserId = userId
        });

        return RedirectToPage(new { threadId });
    }

    public async Task<IActionResult> OnPostVoteDiscussionAsync(
        int threadId,
        int? value)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Challenge();
        }

        if (value is not (-1 or 0 or 1))
        {
            return BadRequest();
        }

        if (!await LoadAsync(threadId))
        {
            return NotFound();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        await voting.SetDiscussionVoteAsync(threadId, userId, value.Value);

        return RedirectToPage(new { threadId });
    }

    public async Task<IActionResult> OnPostVotePostAsync(
        int threadId,
        int postId,
        int? value)
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Challenge();
        }

        if (value is not (-1 or 0 or 1))
        {
            return BadRequest();
        }

        if (!await LoadAsync(threadId))
        {
            return NotFound();
        }

        var post = await posts.GetAsync(postId);

        if (post is null || post.DiscussionThreadId != threadId)
        {
            return NotFound();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
        {
            return Challenge();
        }

        await voting.SetPostVoteAsync(postId, userId, value.Value);

        return RedirectToPage(new { threadId });
    }

    private static PostTreeVoteViewModel BuildPostNode(
        PostTreeBuilder.Node node,
        IReadOnlyDictionary<int, VoteSummary> summaries)
    {
        var summary = summaries.TryGetValue(node.Post.Id, out var found)
            ? found
            : new VoteSummary(0, 0, null);

        return new PostTreeVoteViewModel
        {
            Post = node.Post,
            VoteSummary = summary,
            Replies = node.Replies
                .Select(reply => BuildPostNode(reply, summaries))
                .ToList()
        };
    }
}
