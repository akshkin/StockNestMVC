using System.ComponentModel.DataAnnotations;

namespace StockNestMVC.DTOs.Ai;

public class AiChatMessageDto
{
    [Required]
    public string Role { get; set; }   // "user" or "assistant"

    [Required]
    [MaxLength(500)]
    public string Text { get; set; }
}

public class AiProposeRequestDto
{
    [Required]
    [MinLength(1)]
    [MaxLength(10)]
    public List<AiChatMessageDto> Messages { get; set; }
}