namespace DiscussionBoard.Models;

//Stores one users vote on a discussion
public class DiscussionVote
{
    //Gets or sets the vote's database id
    public int Id { get; set; }


    public int DiscussionThreadId { get; set; }


    public DiscussionThread DiscussionThread { get; set; } = null!;


    public string ApplicationUserId { get; set; } = string.Empty;


    public int Value { get; set; }
}
