using System.ComponentModel.DataAnnotations;

namespace DiscussionBoard.Pages.Forums;

public class ForumInput
{
    [Required, MaxLength(200)]
    public string Name {get; set;} = "";

    [MaxLength(2000)]
    public string Description {get; set;} = "";
}
