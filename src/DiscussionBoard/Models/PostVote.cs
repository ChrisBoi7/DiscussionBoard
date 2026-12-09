namespace DiscussionBoard.Models;

//Stores  users active vote on a post/reply
public class PostVote
{
    //sets the votes database id
    public int Id { get; set; }


    public int PostId { get; set; }


    public Post Post { get; set; } = null!;


    public string ApplicationUserId { get; set; } = string.Empty;


    public int Value { get; set; }
}
